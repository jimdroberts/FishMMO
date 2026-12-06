namespace FishMMO.Core
{
	/// <summary>Reads the tick recorded in one entry of a <see cref="HitPoseRing"/>, wherever the ring's entries are held.</summary>
	/// <remarks>
	/// The ring's rules walk ticks through this so the same rules serve a ring held in managed arrays and one held in the
	/// engine's native rows (read on a job worker). Implement it on a struct: the rules take it as a constrained generic, so
	/// nothing is boxed and a compiled job calls it directly.
	/// </remarks>
	public interface IHitPoseRingTicks
	{
		/// <summary>The tick recorded at <paramref name="index"/>: 0 to the ring's <see cref="HitPoseRing.Capacity"/> - 1.</summary>
		uint TickAt(int index);
	}

	/// <summary>
	/// The bookkeeping of one character's ring of recorded hit poses, one entry per recorded tick: how long it is, where the
	/// next entry goes and how many are held. The entries themselves (a tick and a pose each) live beside it, indexed
	/// 0 to <see cref="Capacity"/> - 1.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Written beside the position ring, resolved the same way.</b> The server records where a character stood on a tick
	/// and the pose its observers' bodies showed on it; a rewind to a tick finds both, so the two rings must agree about
	/// which entry a tick names. <see cref="HitPoseRingRules.TryResolve"/> is the position ring's rule: the present or the
	/// future is the newest, a little older than the window clamps to the oldest, and a tick far older than any latency
	/// (a tick-domain error) is refused.
	/// </para>
	/// <para>
	/// Plain numbers, so a ring header can sit in a component row or a native array a job steps.
	/// </para>
	/// </remarks>
	public struct HitPoseRing
	{
		/// <summary>Entries the ring holds at most; 0 for a ring not yet sized (it records nothing).</summary>
		public int Capacity;

		/// <summary>The entry the next record writes.</summary>
		public int Write;

		/// <summary>Entries held, up to <see cref="Capacity"/>.</summary>
		public int Count;
	}

	/// <summary>Sizing, writing and resolving a <see cref="HitPoseRing"/>. Pure.</summary>
	public static class HitPoseRingRules
	{
		/// <summary>The shortest ring: two entries, so a rewind always has a tick either side to blend.</summary>
		public const int MinimumCapacity = 2;

		/// <summary>The length a ring asked for <paramref name="capacity"/> entries gets: at least <see cref="MinimumCapacity"/>.</summary>
		public static int CapacityFor(int capacity) => capacity < MinimumCapacity ? MinimumCapacity : capacity;

		/// <summary>Sizes <paramref name="ring"/> for <paramref name="capacity"/> entries (<see cref="CapacityFor"/>) and empties it.</summary>
		public static void Size(ref HitPoseRing ring, int capacity)
		{
			ring.Capacity = CapacityFor(capacity);
			Clear(ref ring);
		}

		/// <summary>Empties <paramref name="ring"/>, keeping its length: the next record starts it afresh.</summary>
		public static void Clear(ref HitPoseRing ring)
		{
			ring.Write = 0;
			ring.Count = 0;
		}

		/// <summary>
		/// Takes the entry the next record writes and moves the ring on past it, dropping the oldest once full: the caller
		/// writes the tick and the pose there. -1 for a ring not yet sized, which records nothing.
		/// </summary>
		public static int Record(ref HitPoseRing ring)
		{
			if (ring.Capacity <= 0)
			{
				return -1;
			}
			int index = ring.Write;
			ring.Write = (ring.Write + 1) % ring.Capacity;
			if (ring.Count < ring.Capacity)
			{
				ring.Count++;
			}
			return index;
		}

		/// <summary>The newest entry's index; meaningful only while <see cref="HitPoseRing.Count"/> is above zero.</summary>
		public static int Newest(in HitPoseRing ring) => (ring.Write - 1 + ring.Capacity) % ring.Capacity;

		/// <summary>The oldest entry's index; meaningful only while <see cref="HitPoseRing.Count"/> is above zero.</summary>
		public static int Oldest(in HitPoseRing ring) => (ring.Write - ring.Count + ring.Capacity) % ring.Capacity;

		/// <summary>
		/// The entry recorded on <paramref name="tick"/>, or on the newest tick before it: the newest for the present or the
		/// future, the oldest for a tick a little older than the window.
		/// </summary>
		/// <param name="ring">The ring.</param>
		/// <param name="ticks">The tick of each entry.</param>
		/// <param name="tick">The tick asked for.</param>
		/// <param name="refuseAge">
		/// How far behind the newest tick a request older than the window may be and still clamp to the oldest entry; past it
		/// the request is a tick-domain error, not a latency, and is refused.
		/// </param>
		/// <param name="index">The entry, when the method returns true.</param>
		/// <returns>False when nothing is held, or the request is refused.</returns>
		public static bool TryResolve<TTicks>(in HitPoseRing ring, ref TTicks ticks, uint tick, uint refuseAge, out int index)
			where TTicks : struct, IHitPoseRingTicks
		{
			index = -1;
			if (ring.Count <= 0 || ring.Capacity <= 0)
			{
				return false;
			}
			int newestIndex = Newest(in ring);
			int oldestIndex = Oldest(in ring);
			uint newest = ticks.TickAt(newestIndex);
			if (tick >= newest)
			{
				index = newestIndex;
				return true;
			}
			if (tick < ticks.TickAt(oldestIndex))
			{
				if (newest - tick > refuseAge)
				{
					return false;
				}
				index = oldestIndex;
				return true;
			}
			for (int i = 1; i <= ring.Count; i++)
			{
				int at = (ring.Write - i + ring.Capacity) % ring.Capacity;
				if (ticks.TickAt(at) <= tick)
				{
					index = at;
					return true;
				}
			}
			return false;
		}
	}
}
