using System;
using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>
	/// One-shot timers on the network tick, keyed by small integer handles: "wake this one at tick N".
	/// </summary>
	/// <remarks>
	/// <para>
	/// A hashed timing wheel. A timer lives in the slot <c>dueTick % slots</c>, chained through packed arrays, so
	/// scheduling, rescheduling and cancelling are O(1) and allocate nothing. <see cref="Advance"/> visits only the slots
	/// of the ticks that passed, so the per-tick cost follows the timers that are due (plus any parked a whole revolution
	/// or more ahead in the same slot), not the number of timers held. A timer further away than one revolution stays in
	/// its slot and is passed over until its own tick comes round, which keeps the wheel correct for any delay up to
	/// half the tick range.
	/// </para>
	/// <para>
	/// Handles are ids below <see cref="Capacity"/> that the owner assigns (a member index, a slot index). The arrays are
	/// sized at construction and grow only through <see cref="EnsureCapacity"/>, which the owner calls when its own
	/// membership grows, never from a tick: like Core's tables, a warm wheel allocates nothing.
	/// </para>
	/// <para>
	/// Ticks wrap: every comparison is a signed difference, as in the rest of the tick code. A timer whose tick has
	/// already passed when it is scheduled fires on the next <see cref="Advance"/>.
	/// </para>
	/// </remarks>
	public sealed class TimerWheel
	{
		private const int None = -1;

		private readonly int[] heads;
		private readonly int slotMask;
		private int[] next;
		private int[] previous;
		private int[] slotOf;
		private uint[] dueTicks;
		private uint currentTick;

		/// <summary>Makes a wheel of at least <paramref name="slots"/> slots for handles below <paramref name="capacity"/>.</summary>
		/// <param name="slots">Slots in one revolution, rounded up to a power of two. Delays shorter than this cost one visit.</param>
		/// <param name="capacity">One more than the largest handle the wheel holds until <see cref="EnsureCapacity"/> grows it.</param>
		/// <param name="startTick">The tick the wheel stands on: timers due at or before it fire on the first advance.</param>
		public TimerWheel(int slots, int capacity, uint startTick)
		{
			if (slots < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(slots), "A wheel needs at least one slot.");
			}
			if (capacity < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(capacity));
			}
			int size = 1;
			while (size < slots)
			{
				size <<= 1;
			}
			heads = new int[size];
			for (int i = 0; i < size; i++)
			{
				heads[i] = None;
			}
			slotMask = size - 1;
			next = new int[capacity];
			previous = new int[capacity];
			slotOf = new int[capacity];
			dueTicks = new uint[capacity];
			for (int i = 0; i < capacity; i++)
			{
				slotOf[i] = None;
			}
			currentTick = startTick;
		}

		/// <summary>Slots in one revolution.</summary>
		public int Slots => heads.Length;

		/// <summary>One more than the largest handle the wheel can hold.</summary>
		public int Capacity => next.Length;

		/// <summary>Timers scheduled.</summary>
		public int Count { get; private set; }

		/// <summary>The last tick <see cref="Advance"/> reached (or the start tick).</summary>
		public uint CurrentTick => currentTick;

		/// <summary>Grows the handle range to at least <paramref name="capacity"/>. Allocates only when it grows.</summary>
		/// <param name="capacity">One more than the largest handle the owner will use.</param>
		public void EnsureCapacity(int capacity)
		{
			int old = next.Length;
			if (capacity <= old)
			{
				return;
			}
			int size = Math.Max(capacity, old * 2);
			Array.Resize(ref next, size);
			Array.Resize(ref previous, size);
			Array.Resize(ref slotOf, size);
			Array.Resize(ref dueTicks, size);
			for (int i = old; i < size; i++)
			{
				slotOf[i] = None;
			}
		}

		/// <summary>True when <paramref name="handle"/> has a timer.</summary>
		/// <param name="handle">A handle.</param>
		/// <returns>Whether it is scheduled.</returns>
		public bool IsScheduled(int handle) => handle >= 0 && handle < slotOf.Length && slotOf[handle] != None;

		/// <summary>The tick <paramref name="handle"/> is due at, when it is scheduled.</summary>
		/// <param name="handle">A handle.</param>
		/// <param name="dueTick">Its due tick.</param>
		/// <returns>False when it has no timer.</returns>
		public bool TryGetDue(int handle, out uint dueTick)
		{
			if (!IsScheduled(handle))
			{
				dueTick = 0u;
				return false;
			}
			dueTick = dueTicks[handle];
			return true;
		}

		/// <summary>Sets <paramref name="handle"/>'s timer to <paramref name="dueTick"/>, replacing any it had.</summary>
		/// <param name="handle">A handle below the capacity.</param>
		/// <param name="dueTick">The tick it fires on; one already passed fires on the next advance.</param>
		/// <returns>False when the handle is out of range.</returns>
		public bool Schedule(int handle, uint dueTick)
		{
			if (handle < 0 || handle >= next.Length)
			{
				return false;
			}
			if (slotOf[handle] != None)
			{
				Unlink(handle);
			}
			else
			{
				Count++;
			}
			// A tick already reached would sit in a slot the wheel has passed; the next tick's slot fires it.
			uint slotTick = (int)(dueTick - currentTick) > 0 ? dueTick : currentTick + 1u;
			int slot = (int)(slotTick & (uint)slotMask);
			dueTicks[handle] = dueTick;
			slotOf[handle] = slot;
			previous[handle] = None;
			next[handle] = heads[slot];
			if (next[handle] != None)
			{
				previous[next[handle]] = handle;
			}
			heads[slot] = handle;
			return true;
		}

		/// <summary>Drops <paramref name="handle"/>'s timer.</summary>
		/// <param name="handle">A handle.</param>
		/// <returns>True when it had one.</returns>
		public bool Cancel(int handle)
		{
			if (!IsScheduled(handle))
			{
				return false;
			}
			Unlink(handle);
			Count--;
			return true;
		}

		/// <summary>Drops every timer and stands the wheel on <paramref name="tick"/>.</summary>
		/// <param name="tick">The tick to stand on.</param>
		public void Clear(uint tick)
		{
			for (int i = 0; i < heads.Length; i++)
			{
				int handle = heads[i];
				while (handle != None)
				{
					int following = next[handle];
					slotOf[handle] = None;
					handle = following;
				}
				heads[i] = None;
			}
			Count = 0;
			currentTick = tick;
		}

		/// <summary>
		/// Moves the wheel on to <paramref name="tick"/>, adding to <paramref name="fired"/> every handle due by then, and
		/// unscheduling them.
		/// </summary>
		/// <remarks>Each tick passed costs one slot visit; a jump of a revolution or more visits every slot once. The
		/// handles come out slot by slot, in tick order for a jump shorter than a revolution. A tick not after the last one
		/// reached fires nothing.</remarks>
		/// <param name="tick">The tick now.</param>
		/// <param name="fired">Where the due handles go; not cleared first. Allocation-free while it has room.</param>
		/// <returns>How many handles fired.</returns>
		public int Advance(uint tick, List<int> fired)
		{
			int span = (int)(tick - currentTick);
			if (span <= 0)
			{
				return 0;
			}
			int before = Count;
			if (Count > 0)
			{
				if (span >= heads.Length)
				{
					for (int slot = 0; slot < heads.Length; slot++)
					{
						FireSlot(slot, tick, fired);
					}
				}
				else
				{
					for (uint t = currentTick + 1u; (int)(tick - t) >= 0; t++)
					{
						FireSlot((int)(t & (uint)slotMask), tick, fired);
						if (Count == 0)
						{
							break;
						}
					}
				}
			}
			currentTick = tick;
			return before - Count;
		}

		private void FireSlot(int slot, uint tick, List<int> fired)
		{
			int handle = heads[slot];
			while (handle != None)
			{
				int following = next[handle];
				if ((int)(dueTicks[handle] - tick) <= 0)
				{
					Unlink(handle);
					Count--;
					fired.Add(handle);
				}
				handle = following;
			}
		}

		private void Unlink(int handle)
		{
			int slot = slotOf[handle];
			int before = previous[handle];
			int after = next[handle];
			if (before != None)
			{
				next[before] = after;
			}
			else
			{
				heads[slot] = after;
			}
			if (after != None)
			{
				previous[after] = before;
			}
			slotOf[handle] = None;
		}
	}
}
