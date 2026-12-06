using FishMMO.Core;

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
	/// <see cref="CharacterPositionHistory.TryResolve(uint, out CharacterPositionHistory.Snapshot)"/> on purpose
	/// (<see cref="HitPoseRingRules.TryResolve"/>): the present or future is the newest, a little older than the window
	/// clamps to the oldest, a tick-domain error (far older) is refused. A pose that disagreed with the position about which
	/// tick it was would put the bones of one moment on the root of another.
	/// </para>
	/// <para>
	/// <b>A view of a row.</b> The ring lives in a slot of <see cref="HitPoseRows"/>, where the recording pass's step job
	/// writes it: a tracker's history views its tracker's slot; one made on its own rents a slot when it is first sized.
	/// Every read and write first finishes a running step job (<see cref="HitPoseBatch.Complete"/>, a flag test when none
	/// runs).
	/// </para>
	/// <para>
	/// <b>Fixed memory.</b> Sized once (a pooled character keeps its slot's space); a key is about 48 bytes, so the default
	/// window of 15 ticks is under a kilobyte a character.
	/// </para>
	/// </remarks>
	public sealed class HitPoseHistory
	{
		/// <summary>The row the ring lives in, or -1 while none.</summary>
		private int slot = -1;

		/// <summary>True when this history rented <see cref="slot"/> itself (one made on its own).</summary>
		private bool ownsSlot;

		/// <summary>A history of its own: it rents a row when first sized (<see cref="Allocate"/>).</summary>
		public HitPoseHistory()
		{
		}

		/// <summary>The row this history views, or -1.</summary>
		internal int Slot => slot;

		/// <summary>Views <paramref name="row"/>'s ring (a tracker's own slot).</summary>
		internal void Attach(int row)
		{
			slot = row;
			ownsSlot = false;
		}

		/// <summary>Stops viewing a row (its tracker gave it back); a history that rented its own gives it back.</summary>
		internal void Detach()
		{
			if (ownsSlot && slot >= 0)
			{
				HitPoseRows.Release(slot);
			}
			slot = -1;
			ownsSlot = false;
		}

		private HitPoseRing Ring
		{
			get
			{
				HitPoseBatch.Complete();
				return slot >= 0 ? HitPoseRows.Rings[slot] : default;
			}
		}

		/// <summary>Ticks held.</summary>
		public int Count => Ring.Count;

		/// <summary>Ring length.</summary>
		public int Capacity => Ring.Capacity;

		/// <summary>Sizes the ring (rows keep their space) and empties it; a history of its own rents its row first.</summary>
		public void Allocate(int capacity)
		{
			if (slot < 0)
			{
				slot = HitPoseRows.Rent();
				ownsSlot = true;
			}
			HitPoseRows.SizeRing(slot, capacity);
		}

		/// <summary>Empties the ring; the next record starts it afresh.</summary>
		public void Clear()
		{
			HitPoseBatch.Complete();
			if (slot < 0)
			{
				return;
			}
			HitPoseRing ring = HitPoseRows.Rings[slot];
			HitPoseRingRules.Clear(ref ring);
			HitPoseRows.Rings[slot] = ring;
		}

		/// <summary>Records the pose shown on <paramref name="tick"/>.</summary>
		public void Record(uint tick, in HitPoseKey key)
		{
			HitPoseBatch.Complete();
			if (slot < 0)
			{
				return;
			}
			HitPoseRing ring = HitPoseRows.Rings[slot];
			int at = HitPoseRingRules.Record(ref ring);
			if (at < 0)
			{
				return;
			}
			int entry = slot * HitPoseRows.RingStride + at;
			HitPoseRows.RingTicks[entry] = tick;
			HitPoseRows.RingKeys[entry] = key;
			HitPoseRows.Rings[slot] = ring;
		}

		/// <summary>The newest pose, for a query that runs in the present.</summary>
		public bool TryLatest(out HitPoseKey key)
		{
			key = default;
			HitPoseRing ring = Ring;
			if (ring.Count <= 0)
			{
				return false;
			}
			key = HitPoseRows.RingKeys[slot * HitPoseRows.RingStride + HitPoseRingRules.Newest(in ring)];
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
			HitPoseRing ring = Ring;
			if (ring.Count <= 0)
			{
				return false;
			}
			HitPoseRows.RingTicksOf ticks = HitPoseRows.TicksOf(slot);
			// Same rule, same bound as the position ring: a little older clamps, a domain error is refused.
			if (!HitPoseRingRules.TryResolve(in ring, ref ticks, tick, LagCompensationTick.MaximumCompensationTicks * 2u, out int index))
			{
				return false;
			}
			key = HitPoseRows.RingKeys[slot * HitPoseRows.RingStride + index];
			return true;
		}
	}
}
