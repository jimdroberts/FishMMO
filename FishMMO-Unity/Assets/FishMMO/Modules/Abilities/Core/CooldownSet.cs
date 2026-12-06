using System;
using System.Collections.Generic;

namespace FishMMO.Abilities
{
	/// <summary>
	/// One cooldown in a <see cref="CooldownSet"/>: what it is on (an ability or consumable id), the tick it started, its
	/// length in ticks, and the tick length its seconds are read with.
	/// </summary>
	public struct CooldownEntry
	{
		/// <summary>The ability or consumable template id the cooldown is on.</summary>
		public long Id;

		/// <summary>The tick the cooldown started on.</summary>
		public uint StartTick;

		/// <summary>The cooldown's length in ticks.</summary>
		public uint DurationTicks;

		/// <summary>Seconds per tick, for reading the cooldown in seconds.</summary>
		public float TickDelta;
	}

	/// <summary>
	/// A character's cooldowns, as a component on its Core entity (the Abilities module gives one to every player and NPC):
	/// the entries sorted by id in one array, a change count, and what the last expiry walk proved.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Sorted by id so a lookup is a binary search and every walk (expiry, the reconcile snapshot, the spawn payload) visits
	/// the entries in the order a sorted dictionary did, which the reconcile's delta encoding and the tests depend on.
	/// </para>
	/// <para>
	/// Change it only through <see cref="CooldownSetRules"/>: each change raises <see cref="Version"/>, which is what makes
	/// <see cref="Quiet"/> stale.
	/// </para>
	/// </remarks>
	public struct CooldownSet
	{
		/// <summary>The entries, sorted by <see cref="CooldownEntry.Id"/>; the first <see cref="Count"/> are in use.</summary>
		public CooldownEntry[] Entries;

		/// <summary>Entries in use.</summary>
		public int Count;

		/// <summary>Raised by every change to the set.</summary>
		public uint Version;

		/// <summary>What the last full expiry walk proved (<see cref="CooldownRules.IsQuiet"/>).</summary>
		public CooldownQuiet Quiet;

		/// <summary>An empty set with room for <paramref name="capacity"/> entries before it grows.</summary>
		public static CooldownSet Create(int capacity = 8) =>
			new CooldownSet { Entries = new CooldownEntry[Math.Max(1, capacity)] };
	}

	/// <summary>The operations on a <see cref="CooldownSet"/>. Pure and allocation-free except when the set grows.</summary>
	public static class CooldownSetRules
	{
		/// <summary>The index of <paramref name="id"/>'s entry, or -1.</summary>
		public static int IndexOf(in CooldownSet set, long id)
		{
			int low = 0;
			int high = set.Count - 1;
			CooldownEntry[] entries = set.Entries;
			while (low <= high)
			{
				int middle = (low + high) >> 1;
				long held = entries[middle].Id;
				if (held == id)
				{
					return middle;
				}
				if (held < id)
				{
					low = middle + 1;
				}
				else
				{
					high = middle - 1;
				}
			}
			return -1;
		}

		/// <summary>True when <paramref name="id"/> has an entry.</summary>
		public static bool Contains(in CooldownSet set, long id) => IndexOf(in set, id) >= 0;

		/// <summary><paramref name="id"/>'s entry, or false when it has none.</summary>
		public static bool TryGet(in CooldownSet set, long id, out CooldownEntry entry)
		{
			int index = IndexOf(in set, id);
			if (index < 0)
			{
				entry = default;
				return false;
			}
			entry = set.Entries[index];
			return true;
		}

		/// <summary>True while <paramref name="id"/> has an entry still running at <paramref name="tick"/>.</summary>
		public static bool IsOnCooldown(in CooldownSet set, long id, uint tick)
		{
			int index = IndexOf(in set, id);
			return index >= 0 && CooldownRules.IsOnCooldown(set.Entries[index].StartTick, set.Entries[index].DurationTicks, tick);
		}

		/// <summary>Adds <paramref name="entry"/>, or replaces the entry with its id; true when one was replaced.</summary>
		public static bool Set(ref CooldownSet set, in CooldownEntry entry)
		{
			set.Version++;
			int low = 0;
			int high = set.Count - 1;
			while (low <= high)
			{
				int middle = (low + high) >> 1;
				long held = set.Entries[middle].Id;
				if (held == entry.Id)
				{
					set.Entries[middle] = entry;
					return true;
				}
				if (held < entry.Id)
				{
					low = middle + 1;
				}
				else
				{
					high = middle - 1;
				}
			}
			EnsureRoom(ref set, set.Count + 1);
			if (low < set.Count)
			{
				Array.Copy(set.Entries, low, set.Entries, low + 1, set.Count - low);
			}
			set.Entries[low] = entry;
			set.Count++;
			return false;
		}

		/// <summary>Removes <paramref name="id"/>'s entry; false when it had none. The set counts as changed once either way.</summary>
		public static bool Remove(ref CooldownSet set, long id)
		{
			int index = IndexOf(in set, id);
			if (index < 0)
			{
				set.Version++;
				return false;
			}
			RemoveAt(ref set, index);
			return true;
		}

		/// <summary>Removes the entry at <paramref name="index"/>, keeping the rest in order.</summary>
		public static void RemoveAt(ref CooldownSet set, int index)
		{
			set.Version++;
			int after = set.Count - index - 1;
			if (after > 0)
			{
				Array.Copy(set.Entries, index + 1, set.Entries, index, after);
			}
			set.Count--;
			set.Entries[set.Count] = default;
		}

		/// <summary>Removes every entry. The set counts as changed.</summary>
		public static void Clear(ref CooldownSet set)
		{
			set.Version++;
			if (set.Entries != null && set.Count > 0)
			{
				Array.Clear(set.Entries, 0, set.Count);
			}
			set.Count = 0;
		}

		/// <summary>
		/// Appends the ids of the entries expired at <paramref name="tick"/> to <paramref name="expired"/>, in id order, and
		/// proves a quiet window over the ones still running; nothing when the window from the last walk still holds.
		/// The entries are not removed.
		/// </summary>
		/// <returns>How many ids were appended.</returns>
		public static int CollectExpired(ref CooldownSet set, uint tick, List<long> expired)
		{
			if (set.Count == 0 || CooldownRules.IsQuiet(in set.Quiet, set.Version, tick))
			{
				return 0;
			}
			int found = 0;
			CooldownRules.BeginQuiet(ref set.Quiet, set.Version, tick);
			CooldownEntry[] entries = set.Entries;
			for (int i = 0; i < set.Count; i++)
			{
				if (!CooldownRules.IsOnCooldown(entries[i].StartTick, entries[i].DurationTicks, tick))
				{
					expired.Add(entries[i].Id);
					found++;
				}
				else
				{
					CooldownRules.Include(ref set.Quiet, entries[i].StartTick, entries[i].DurationTicks);
				}
			}
			return found;
		}

		/// <summary>
		/// Removes the entries expired at <paramref name="tick"/> in place, keeping the rest in order, and proves a quiet window
		/// over the survivors; nothing when the window from the last walk still holds. Leaves the set exactly as
		/// <see cref="CollectExpired"/> then <see cref="Remove"/> of each id would (each removal one change), with the proof
		/// still standing. Allocates nothing; safe on a worker for a set no other thread touches.
		/// </summary>
		/// <returns>How many entries were removed.</returns>
		public static int RemoveExpired(ref CooldownSet set, uint tick)
		{
			if (set.Count == 0 || CooldownRules.IsQuiet(in set.Quiet, set.Version, tick))
			{
				return 0;
			}
			CooldownRules.BeginQuiet(ref set.Quiet, set.Version, tick);
			CooldownEntry[] entries = set.Entries;
			int count = set.Count;
			int write = 0;
			for (int read = 0; read < count; read++)
			{
				if (!CooldownRules.IsOnCooldown(entries[read].StartTick, entries[read].DurationTicks, tick))
				{
					continue;
				}
				CooldownRules.Include(ref set.Quiet, entries[read].StartTick, entries[read].DurationTicks);
				if (write != read)
				{
					entries[write] = entries[read];
				}
				write++;
			}
			int removed = count - write;
			if (removed == 0)
			{
				return 0;
			}
			Array.Clear(entries, write, removed);
			set.Count = write;
			set.Version = unchecked(set.Version + (uint)removed);
			set.Quiet.Version = set.Version;
			return removed;
		}

		/// <summary>Moves every entry of <paramref name="from"/> into <paramref name="into"/> (replacing same ids) and empties it.</summary>
		public static void MoveAll(ref CooldownSet from, ref CooldownSet into)
		{
			if (from.Count == 0)
			{
				return;
			}
			if (into.Count == 0)
			{
				EnsureRoom(ref into, from.Count);
				Array.Copy(from.Entries, into.Entries, from.Count);
				into.Count = from.Count;
				into.Version++;
			}
			else
			{
				for (int i = 0; i < from.Count; i++)
				{
					Set(ref into, in from.Entries[i]);
				}
			}
			Clear(ref from);
		}

		private static void EnsureRoom(ref CooldownSet set, int count)
		{
			if (set.Entries == null)
			{
				set.Entries = new CooldownEntry[Math.Max(8, count)];
				return;
			}
			if (count > set.Entries.Length)
			{
				Array.Resize(ref set.Entries, Math.Max(count, set.Entries.Length * 2));
			}
		}
	}
}
