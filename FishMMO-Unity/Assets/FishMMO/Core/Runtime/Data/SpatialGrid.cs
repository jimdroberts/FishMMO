using System;
using System.Collections.Generic;

namespace FishMMO.Core
{
	/// <summary>
	/// A fixed-capacity grid of items on the ground plane (x and z), for "what is within this many metres of here".
	/// </summary>
	/// <remarks>
	/// <para>
	/// Items are small integer ids below the capacity (an entity index, a slot index). Each lives in one cell; cells are
	/// chained lists through packed arrays, so adding, moving and removing an item is O(1) and allocates nothing once the
	/// cell table has seen the cells in use. Sized once from baked numbers; an id at or past the capacity is refused.
	/// </para>
	/// <para>
	/// The parking system keeps one per scene instance for parked spawn slots and asks it, for each player, which slots lie
	/// within the wake distance: the cost follows players and the cells around them, not the number of slots.
	/// </para>
	/// </remarks>
	public sealed class SpatialGrid
	{
		private const int None = -1;

		private readonly float cellSize;
		private readonly float inverseCellSize;
		private readonly int[] next;
		private readonly int[] previous;
		private readonly long[] cellOf;
		private readonly float[] xs;
		private readonly float[] zs;
		private readonly bool[] present;
		private readonly int[] layers;
		private readonly Dictionary<long, int> heads;

		/// <summary>Makes a grid of <paramref name="cellSize"/>-metre cells for ids below <paramref name="capacity"/>.</summary>
		/// <param name="cellSize">The side of a cell, in metres.</param>
		/// <param name="capacity">One more than the largest id the grid will hold.</param>
		public SpatialGrid(float cellSize, int capacity)
		{
			if (!(cellSize > 0f))
			{
				throw new ArgumentOutOfRangeException(nameof(cellSize), "A cell must have a positive size.");
			}
			if (capacity < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(capacity));
			}
			this.cellSize = cellSize;
			inverseCellSize = 1f / cellSize;
			next = new int[capacity];
			previous = new int[capacity];
			cellOf = new long[capacity];
			xs = new float[capacity];
			zs = new float[capacity];
			present = new bool[capacity];
			layers = new int[capacity];
			heads = new Dictionary<long, int>(Math.Min(capacity, 4096));
		}

		/// <summary>The side of a cell, in metres.</summary>
		public float CellSize => cellSize;

		/// <summary>One more than the largest id the grid can hold.</summary>
		public int Capacity => next.Length;

		/// <summary>Items in the grid.</summary>
		public int Count { get; private set; }

		/// <summary>True when <paramref name="id"/> is in the grid.</summary>
		/// <param name="id">An item id.</param>
		/// <returns>Whether it is present.</returns>
		public bool Contains(int id) => id >= 0 && id < present.Length && present[id];

		/// <summary>Puts <paramref name="id"/> at (<paramref name="x"/>, <paramref name="z"/>) on <paramref name="layer"/>, moving it if it is already in.</summary>
		/// <param name="id">An id below the capacity.</param>
		/// <param name="x">Position across.</param>
		/// <param name="z">Position along.</param>
		/// <param name="layer">Which space the item is in, such as a scene instance; queries see one layer at a time.</param>
		/// <returns>False when the id is out of range.</returns>
		public bool Set(int id, float x, float z, int layer = 0)
		{
			if (id < 0 || id >= next.Length)
			{
				return false;
			}
			long cell = Key(Cell(x), Cell(z), layer);
			if (present[id])
			{
				if (cellOf[id] == cell && layers[id] == layer)
				{
					xs[id] = x;
					zs[id] = z;
					return true;
				}
				Unlink(id);
			}
			else
			{
				present[id] = true;
				Count++;
			}
			xs[id] = x;
			zs[id] = z;
			layers[id] = layer;
			cellOf[id] = cell;
			previous[id] = None;
			next[id] = heads.TryGetValue(cell, out int head) ? head : None;
			if (next[id] != None)
			{
				previous[next[id]] = id;
			}
			heads[cell] = id;
			return true;
		}

		/// <summary>Takes <paramref name="id"/> out of the grid.</summary>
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

		/// <summary>Empties the grid.</summary>
		public void Clear()
		{
			heads.Clear();
			Array.Clear(present, 0, present.Length);
			Count = 0;
		}

		/// <summary>
		/// Adds to <paramref name="results"/> every item within <paramref name="radius"/> metres of
		/// (<paramref name="x"/>, <paramref name="z"/>) across the ground.
		/// </summary>
		/// <param name="x">Centre across.</param>
		/// <param name="z">Centre along.</param>
		/// <param name="radius">The radius, in metres.</param>
		/// <param name="results">Where the ids go; not cleared first.</param>
		/// <param name="layer">The layer to look in.</param>
		/// <returns>How many ids were added.</returns>
		public int QueryCircle(float x, float z, float radius, List<int> results, int layer = 0)
		{
			if (Count == 0 || !(radius >= 0f))
			{
				return 0;
			}
			float radiusSquared = radius * radius;
			int x0 = Cell(x - radius), x1 = Cell(x + radius), z0 = Cell(z - radius), z1 = Cell(z + radius);
			int added = 0;
			for (int cx = x0; cx <= x1; cx++)
			{
				for (int cz = z0; cz <= z1; cz++)
				{
					if (!heads.TryGetValue(Key(cx, cz, layer), out int id))
					{
						continue;
					}
					for (; id != None; id = next[id])
					{
						float dx = xs[id] - x, dz = zs[id] - z;
						if (layers[id] == layer && dx * dx + dz * dz <= radiusSquared)
						{
							results.Add(id);
							added++;
						}
					}
				}
			}
			return added;
		}

		/// <summary>True when any item lies within <paramref name="radius"/> metres of (<paramref name="x"/>, <paramref name="z"/>).</summary>
		/// <param name="x">Centre across.</param>
		/// <param name="z">Centre along.</param>
		/// <param name="radius">The radius, in metres.</param>
		/// <param name="layer">The layer to look in.</param>
		/// <returns>Whether one does.</returns>
		public bool AnyWithin(float x, float z, float radius, int layer = 0)
		{
			if (Count == 0 || !(radius >= 0f))
			{
				return false;
			}
			float radiusSquared = radius * radius;
			int x0 = Cell(x - radius), x1 = Cell(x + radius), z0 = Cell(z - radius), z1 = Cell(z + radius);
			for (int cx = x0; cx <= x1; cx++)
			{
				for (int cz = z0; cz <= z1; cz++)
				{
					if (!heads.TryGetValue(Key(cx, cz, layer), out int id))
					{
						continue;
					}
					for (; id != None; id = next[id])
					{
						float dx = xs[id] - x, dz = zs[id] - z;
						if (layers[id] == layer && dx * dx + dz * dz <= radiusSquared)
						{
							return true;
						}
					}
				}
			}
			return false;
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
				heads[cellOf[id]] = after;
			}
			else
			{
				heads.Remove(cellOf[id]);
			}
			if (after != None)
			{
				previous[after] = before;
			}
		}

		private int Cell(float value) => (int)Math.Floor(value * inverseCellSize);

		// 21 bits of cell across, 21 along, 22 of layer: a key mixes only far-apart cells (millions of metres), and the
		// queries check each item's own layer and distance anyway.
		private static long Key(int x, int z, int layer) =>
			((long)(x & 0x1FFFFF) << 43) | ((long)(z & 0x1FFFFF) << 22) | (uint)(layer & 0x3FFFFF);
	}
}
