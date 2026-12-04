using System;
using System.Collections.Generic;

namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>
	/// Slot ids by observer grid cell and scene instance: "which objects stand in this cell".
	/// </summary>
	/// <remarks>
	/// <para>
	/// The cells are given, not worked out here: they are FishNet's hash grid cells (<see cref="SceneObjectParkingRules.GridCell"/>),
	/// which are not a plain floor of the position (the cell either side of zero is twice as wide), so a metre grid could
	/// not answer "within so many observer cells" exactly.
	/// </para>
	/// <para>
	/// Fixed memory: chained lists through packed arrays sized once from the capacity, and a head table made big enough
	/// for one cell per id, so it never grows. Adding, moving and removing an id is O(1) and allocates nothing; an id at or
	/// past the capacity is refused.
	/// </para>
	/// </remarks>
	public sealed class SceneObjectCellIndex
	{
		/// <summary>No id: the end of a cell's chain.</summary>
		public const int None = -1;

		private const int AxisBits = 20;
		private const int AxisOffset = 1 << (AxisBits - 1);
		private const long AxisMask = (1L << AxisBits) - 1;

		private readonly int[] next;
		private readonly int[] previous;
		private readonly long[] keyOf;
		private readonly bool[] present;
		private readonly Dictionary<long, int> heads;

		/// <summary>Makes an index for ids below <paramref name="capacity"/>.</summary>
		/// <param name="capacity">One more than the largest id.</param>
		public SceneObjectCellIndex(int capacity)
		{
			if (capacity < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(capacity));
			}
			next = new int[capacity];
			previous = new int[capacity];
			keyOf = new long[capacity];
			present = new bool[capacity];
			heads = new Dictionary<long, int>(Math.Max(1, capacity));
		}

		/// <summary>One more than the largest id the index holds.</summary>
		public int Capacity => next.Length;

		/// <summary>Ids in the index.</summary>
		public int Count { get; private set; }

		/// <summary>True when <paramref name="id"/> is in the index.</summary>
		/// <param name="id">An id.</param>
		/// <returns>Whether it is present.</returns>
		public bool Contains(int id) => id >= 0 && id < present.Length && present[id];

		/// <summary>The key of a cell in a layer (a scene instance).</summary>
		/// <param name="x">Cell across.</param>
		/// <param name="z">Cell along.</param>
		/// <param name="layer">The layer.</param>
		/// <returns>A key no other cell or layer shares while cells stay within half a million of zero.</returns>
		public static long Key(int x, int z, int layer) =>
			((long)layer << (2 * AxisBits)) | (((x + AxisOffset) & AxisMask) << AxisBits) | ((z + AxisOffset) & AxisMask);

		/// <summary>Puts <paramref name="id"/> in a cell, moving it if it is already in.</summary>
		/// <param name="id">An id below the capacity.</param>
		/// <param name="x">Cell across.</param>
		/// <param name="z">Cell along.</param>
		/// <param name="layer">The scene instance.</param>
		/// <returns>False when the id is out of range.</returns>
		public bool Set(int id, int x, int z, int layer)
		{
			if (id < 0 || id >= next.Length)
			{
				return false;
			}
			long key = Key(x, z, layer);
			if (present[id])
			{
				if (keyOf[id] == key)
				{
					return true;
				}
				Unlink(id);
			}
			else
			{
				present[id] = true;
				Count++;
			}
			keyOf[id] = key;
			previous[id] = None;
			next[id] = heads.TryGetValue(key, out int head) ? head : None;
			if (next[id] != None)
			{
				previous[next[id]] = id;
			}
			heads[key] = id;
			return true;
		}

		/// <summary>Takes <paramref name="id"/> out.</summary>
		/// <param name="id">The id.</param>
		/// <returns>True when it was in.</returns>
		public bool Remove(int id)
		{
			if (!Contains(id))
			{
				return false;
			}
			Unlink(id);
			present[id] = false;
			Count--;
			return true;
		}

		/// <summary>The first id in a cell, or <see cref="None"/>; walk on with <see cref="Next"/>.</summary>
		/// <param name="x">Cell across.</param>
		/// <param name="z">Cell along.</param>
		/// <param name="layer">The scene instance.</param>
		/// <returns>An id or <see cref="None"/>.</returns>
		public int First(int x, int z, int layer) => Count > 0 && heads.TryGetValue(Key(x, z, layer), out int id) ? id : None;

		/// <summary>The id after <paramref name="id"/> in its cell, or <see cref="None"/>.</summary>
		/// <param name="id">An id in the index.</param>
		/// <returns>An id or <see cref="None"/>.</returns>
		public int Next(int id) => next[id];

		/// <summary>Empties the index.</summary>
		public void Clear()
		{
			heads.Clear();
			Array.Clear(present, 0, present.Length);
			Count = 0;
		}

		private void Unlink(int id)
		{
			int before = previous[id], after = next[id];
			if (before != None)
			{
				next[before] = after;
			}
			else if (after != None)
			{
				heads[keyOf[id]] = after;
			}
			else
			{
				heads.Remove(keyOf[id]);
			}
			if (after != None)
			{
				previous[after] = before;
			}
		}
	}
}
