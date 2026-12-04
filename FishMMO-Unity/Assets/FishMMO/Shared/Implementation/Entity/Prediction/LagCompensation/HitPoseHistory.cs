namespace FishMMO.Shared
{
	/// <summary>
	/// A character's recent poses, one <see cref="HitPoseKey"/> per recorded tick, in a ring the same length as its
	/// <see cref="CharacterPositionHistory"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Written beside the position, read the same way.</b> The position history records a tick and this records the
	/// pose the body showed on it, so a rewind to a tick finds both. Resolution follows
	/// <see cref="CharacterPositionHistory.TryResolve(uint, out CharacterPositionHistory.Snapshot)"/> on purpose: the
	/// present or future is the newest, a little older than the window clamps to the oldest, a tick-domain error (far
	/// older) is refused. A pose that disagreed with the position about which tick it was would put the bones of one moment
	/// on the root of another.
	/// </para>
	/// <para>
	/// <b>Fixed memory.</b> Two arrays sized once (a pooled character keeps them); a key is about 48 bytes, so the default
	/// window of 15 ticks is under a kilobyte a character.
	/// </para>
	/// </remarks>
	public sealed class HitPoseHistory
	{
		private uint[] ticks;
		private HitPoseKey[] keys;
		private int writeIndex;
		private int count;

		/// <summary>Ticks held.</summary>
		public int Count => count;

		/// <summary>Ring length.</summary>
		public int Capacity => keys?.Length ?? 0;

		/// <summary>Sizes the ring (reusing the arrays when the length already fits) and empties it.</summary>
		public void Allocate(int capacity)
		{
			int length = capacity < 2 ? 2 : capacity;
			if (keys == null || keys.Length != length)
			{
				keys = new HitPoseKey[length];
				ticks = new uint[length];
			}
			Clear();
		}

		/// <summary>Empties the ring; the next record starts it afresh.</summary>
		public void Clear()
		{
			writeIndex = 0;
			count = 0;
		}

		/// <summary>Records the pose shown on <paramref name="tick"/>.</summary>
		public void Record(uint tick, in HitPoseKey key)
		{
			if (keys == null)
			{
				return;
			}
			ticks[writeIndex] = tick;
			keys[writeIndex] = key;
			writeIndex = (writeIndex + 1) % keys.Length;
			if (count < keys.Length)
			{
				count++;
			}
		}

		/// <summary>The newest pose, for a query that runs in the present.</summary>
		public bool TryLatest(out HitPoseKey key)
		{
			key = default;
			if (count == 0)
			{
				return false;
			}
			key = keys[(writeIndex - 1 + keys.Length) % keys.Length];
			return true;
		}

		/// <summary>
		/// The poses either side of <paramref name="target"/> and how far between them it sits, by the same bounds the
		/// position history interpolates with (<see cref="RewindTarget.GetBounds"/>).
		/// </summary>
		/// <returns>False when nothing is held, or the target is a tick-domain error rather than a latency.</returns>
		public bool TryResolve(RewindTarget target, out HitPoseKey older, out HitPoseKey newer, out float alpha)
		{
			older = newer = default;
			alpha = 1f;
			if (!target.IsValid)
			{
				return TryLatest(out older) && TryLatest(out newer);
			}
			target.GetBounds(out uint olderTick, out uint newerTick, out alpha);
			if (!TryResolve(newerTick, out newer))
			{
				return false;
			}
			if (olderTick == newerTick)
			{
				older = newer;
				return true;
			}
			if (!TryResolve(olderTick, out older))
			{
				older = newer;
				alpha = 1f;
			}
			return true;
		}

		/// <summary>The pose recorded on <paramref name="tick"/>, or on the newest tick before it.</summary>
		public bool TryResolve(uint tick, out HitPoseKey key)
		{
			key = default;
			if (count == 0)
			{
				return false;
			}
			int newestIndex = (writeIndex - 1 + keys.Length) % keys.Length;
			int oldestIndex = (writeIndex - count + keys.Length) % keys.Length;
			uint newest = ticks[newestIndex];
			if (tick >= newest)
			{
				key = keys[newestIndex];
				return true;
			}
			if (tick < ticks[oldestIndex])
			{
				// Same rule, same bound as the position ring: a little older clamps, a domain error is refused.
				if (newest - tick > LagCompensationTick.MaximumCompensationTicks * 2u)
				{
					return false;
				}
				key = keys[oldestIndex];
				return true;
			}
			for (int i = 1; i <= count; i++)
			{
				int index = (writeIndex - i + keys.Length) % keys.Length;
				if (ticks[index] <= tick)
				{
					key = keys[index];
					return true;
				}
			}
			return false;
		}
	}
}
