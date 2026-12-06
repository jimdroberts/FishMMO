using System;
using System.Runtime.CompilerServices;

namespace FishMMO.Core
{
	/// <summary>
	/// A flat map from an int key to a <typeparamref name="T"/> cell: open addressing over two plain arrays, so a lookup is
	/// a multiply and a short probe, with no comparer, no buckets and no per-entry objects.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it is for.</b> State kept per pair where one side owns a map and the other side is named by id: a viewer's
	/// record of each object it ranked, held in view or fought. One map replaces a set of per-pair dictionaries and hash
	/// sets (one probe answers every question about the pair), and the cells are unmanaged, so an engine adapter can hand
	/// <see cref="Keys"/> and <see cref="Values"/> to native jobs.
	/// </para>
	/// <para>
	/// <b>Indices.</b> <see cref="IndexOf"/> and <see cref="GetOrAdd"/> return a cell's index, valid until the map next
	/// grows (an add past <see cref="EnsureCapacity"/>) or removes. Call <see cref="EnsureCapacity"/> for every add to come
	/// and indices taken meanwhile stay valid across those adds.
	/// </para>
	/// <para>
	/// <b>Removal</b> shifts later cells of the same probe run back (no tombstones), so a walk over the slots that removes
	/// as it goes must look at the same index again after <see cref="RemoveAt"/>: a later cell may have moved into it. A
	/// cell from the start of the array may be moved in too and so be seen twice.
	/// </para>
	/// <para>
	/// <b>Threads.</b> One writer at a time; any number of readers while nobody writes. Nothing locks.
	/// </para>
	/// </remarks>
	/// <typeparam name="T">The cell. A new cell starts as default.</typeparam>
	public sealed class CellMap<T> where T : unmanaged
	{
		/// <summary>The key an empty slot holds; never a valid key.</summary>
		public const int EmptyKey = int.MinValue;

		private int[] keys;
		private T[] values;
		private int mask;
		private int shift;

		/// <summary>An empty map with room for <paramref name="capacity"/> cells before it grows.</summary>
		public CellMap(int capacity = 8)
		{
			Allocate(SlotsFor(Math.Max(1, capacity)));
		}

		/// <summary>Cells held.</summary>
		public int Count { get; private set; }

		/// <summary>Slots, the empty ones included: every index is below this.</summary>
		public int SlotCount => keys.Length;

		/// <summary>Each slot's key; <see cref="EmptyKey"/> for an empty one. Replaced when the map grows.</summary>
		public int[] Keys => keys;

		/// <summary>Each slot's cell. Replaced when the map grows.</summary>
		public T[] Values => values;

		/// <summary>True when slot <paramref name="index"/> holds a cell.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsOccupied(int index) => keys[index] != EmptyKey;

		/// <summary>The key of slot <paramref name="index"/>.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public int KeyAt(int index) => keys[index];

		/// <summary>The cell in slot <paramref name="index"/>.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public ref T At(int index) => ref values[index];

		/// <summary>The slot holding <paramref name="key"/>, or -1.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public int IndexOf(int key)
		{
			int[] k = keys;
			int i = Home(key);
			while (true)
			{
				int held = k[i];
				if (held == key)
				{
					return key == EmptyKey ? -1 : i;
				}
				if (held == EmptyKey)
				{
					return -1;
				}
				i = (i + 1) & mask;
			}
		}

		/// <summary>True when <paramref name="key"/> has a cell.</summary>
		public bool ContainsKey(int key) => IndexOf(key) >= 0;

		/// <summary>
		/// The slot of <paramref name="key"/>'s cell, adding a default one when it has none (<paramref name="added"/>).
		/// </summary>
		public int GetOrAdd(int key, out bool added)
		{
			if (key == EmptyKey)
			{
				throw new ArgumentOutOfRangeException(nameof(key), "int.MinValue is the empty-slot marker.");
			}
			int index = IndexOf(key);
			if (index >= 0)
			{
				added = false;
				return index;
			}
			if ((Count + 1) * 2 > keys.Length)
			{
				Rehash(keys.Length * 2);
			}
			added = true;
			index = Home(key);
			while (keys[index] != EmptyKey)
			{
				index = (index + 1) & mask;
			}
			keys[index] = key;
			values[index] = default;
			Count++;
			return index;
		}

		/// <summary>Makes room for <paramref name="cells"/> cells in all, so that many adds neither grow the map nor move a cell.</summary>
		public void EnsureCapacity(int cells)
		{
			int slots = SlotsFor(cells);
			if (slots > keys.Length)
			{
				Rehash(slots);
			}
		}

		/// <summary>Removes <paramref name="key"/>'s cell; false when it had none.</summary>
		public bool Remove(int key)
		{
			int index = IndexOf(key);
			if (index < 0)
			{
				return false;
			}
			RemoveAt(index);
			return true;
		}

		/// <summary>
		/// Removes the cell in slot <paramref name="index"/>, moving later cells of its probe run back so every key stays
		/// reachable. Look at <paramref name="index"/> again after: another cell may now be there.
		/// </summary>
		public void RemoveAt(int index)
		{
			if (keys[index] == EmptyKey)
			{
				return;
			}
			int hole = index;
			int next = (hole + 1) & mask;
			while (keys[next] != EmptyKey)
			{
				int home = Home(keys[next]);
				// The cell at next may fill the hole when its home is not in (hole, next], cyclically.
				bool movable = hole <= next ? (home <= hole || home > next) : (home <= hole && home > next);
				if (movable)
				{
					keys[hole] = keys[next];
					values[hole] = values[next];
					hole = next;
				}
				next = (next + 1) & mask;
			}
			keys[hole] = EmptyKey;
			values[hole] = default;
			Count--;
		}

		/// <summary>Removes every cell, keeping the slots.</summary>
		public void Clear()
		{
			if (Count == 0)
			{
				return;
			}
			Array.Fill(keys, EmptyKey);
			Array.Clear(values, 0, values.Length);
			Count = 0;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private int Home(int key) => (int)(((uint)key * 2654435769u) >> shift);

		/// <summary>Slots for <paramref name="cells"/> cells at no more than half full, a power of two.</summary>
		private static int SlotsFor(int cells)
		{
			int slots = 8;
			while (slots < cells * 2)
			{
				slots <<= 1;
			}
			return slots;
		}

		private void Allocate(int slots)
		{
			keys = new int[slots];
			Array.Fill(keys, EmptyKey);
			values = new T[slots];
			mask = slots - 1;
			int bits = 0;
			while ((1 << bits) < slots)
			{
				bits++;
			}
			shift = 32 - bits;
		}

		private void Rehash(int slots)
		{
			int[] oldKeys = keys;
			T[] oldValues = values;
			Allocate(slots);
			for (int i = 0; i < oldKeys.Length; i++)
			{
				int key = oldKeys[i];
				if (key == EmptyKey)
				{
					continue;
				}
				int index = Home(key);
				while (keys[index] != EmptyKey)
				{
					index = (index + 1) & mask;
				}
				keys[index] = key;
				values[index] = oldValues[i];
			}
		}
	}
}
