using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Large spaces cut into blocks of about eight cells each way. Every block has its own meshes and colliders, so what is far
	/// from a player need not be there in full, and nothing ever has to be worked out for a whole chamber at once.
	/// </summary>
	/// <remarks>Numbered from the plan alone: a space that is not cut keeps its own number, the blocks of the others come after the last space.</remarks>
	public sealed class DungeonSectors
	{
		/// <summary>About how many cells or storeys a block has each way, and up to how many a space is left whole.</summary>
		public const int Edge = 8, Whole = 12;

		/// <summary>One block of a space, from its lowest cell to before the other.</summary>
		public struct Sector
		{
			public int Space;
			public Cell From, To;
		}

		private struct Block
		{
			public Cell Low, Count;
			public int X, Y, Z, First;
		}

		private readonly Block[] blocks;
		private readonly List<Sector> sectors = new List<Sector>();

		public DungeonSectors(DungeonPlan plan)
		{
			int spaces = plan.Spaces.Count;
			var low = new Cell[spaces];
			var high = new Cell[spaces];
			for (int i = 0; i < spaces; i++)
			{
				low[i] = new Cell(int.MaxValue, int.MaxValue, int.MaxValue);
				high[i] = new Cell(-1, -1, -1);
			}
			foreach (Cell c in plan.AllCells())
			{
				int space = plan[c].Space;
				if (space >= 0 && space < spaces)
				{
					low[space] = new Cell(Math.Min(low[space].X, c.X), Math.Min(low[space].Y, c.Y), Math.Min(low[space].Z, c.Z));
					high[space] = new Cell(Math.Max(high[space].X, c.X), Math.Max(high[space].Y, c.Y), Math.Max(high[space].Z, c.Z));
				}
			}
			blocks = new Block[spaces];
			for (int i = 0; i < spaces; i++)
			{
				if (high[i].X < 0)
				{
					low[i] = new Cell(0, 0, 0);
				}
				var count = new Cell(high[i].X - low[i].X + 1, high[i].Y - low[i].Y + 1, high[i].Z - low[i].Z + 1);
				blocks[i] = new Block { Low = low[i], Count = count, X = Parts(count.X), Y = Parts(count.Y), Z = Parts(count.Z), First = i };
				sectors.Add(new Sector { Space = i, From = low[i], To = new Cell(low[i].X + count.X, low[i].Y + count.Y, low[i].Z + count.Z) });
			}
			for (int i = 0; i < spaces; i++)
			{
				Block block = blocks[i];
				if (block.X * block.Y * block.Z == 1)
				{
					continue;
				}
				blocks[i].First = sectors.Count;
				for (int y = 0; y < block.Y; y++)
				{
					for (int z = 0; z < block.Z; z++)
					{
						for (int x = 0; x < block.X; x++)
						{
							sectors.Add(new Sector { Space = i, From = At(block, x, y, z), To = At(block, x + 1, y + 1, z + 1) });
						}
					}
				}
			}
		}

		private static int Parts(int count) => count <= Whole ? 1 : (count + Edge / 2) / Edge;

		private static Cell At(in Block block, int x, int y, int z) => new Cell(block.Low.X + block.Count.X * x / block.X, block.Low.Y + block.Count.Y * y / block.Y, block.Low.Z + block.Count.Z * z / block.Z);

		/// <summary>One more than the highest number of a sector.</summary>
		public int Count => sectors.Count;

		public Sector this[int sector] => sectors[sector];

		/// <summary>Whether any space is cut into several.</summary>
		public bool Any => sectors.Count > blocks.Length;

		/// <summary>Every block that is one, with its place.</summary>
		public List<ModularPart> Parts()
		{
			var all = new List<ModularPart>();
			for (int i = 0; i < sectors.Count; i++)
			{
				Sector sector = sectors[i];
				if (i < blocks.Length && Cut(i) || sector.To.X <= sector.From.X)
				{
					continue;
				}
				Vector3 low = new Vector3(sector.From.X * DungeonPlan.CellSize, sector.From.Y * DungeonPlan.StoreyHeight, sector.From.Z * DungeonPlan.CellSize), high = new Vector3(sector.To.X * DungeonPlan.CellSize, sector.To.Y * DungeonPlan.StoreyHeight, sector.To.Z * DungeonPlan.CellSize);
				all.Add(new ModularPart { Part = i, Group = sector.Space, Box = new Bounds((low + high) * 0.5f, high - low) });
			}
			return all;
		}

		/// <summary>Whether a space is cut into several.</summary>
		public bool Cut(int space) => blocks[space].First != space;

		/// <summary>The numbers of a space's blocks: from the first, so many.</summary>
		public (int First, int Count) Of(int space) => (blocks[space].First, blocks[space].X * blocks[space].Y * blocks[space].Z);

		/// <summary>The block of a space a place in metres is in, or the nearest to it.</summary>
		public int Of(int space, Vector3 at)
		{
			if (space < 0 || space >= blocks.Length)
			{
				return Mathf.Max(space, 0);
			}
			Block block = blocks[space];
			if (block.First == space)
			{
				return space;
			}
			int x = Part(at.x / DungeonPlan.CellSize, block.Low.X, block.Count.X, block.X), y = Part((at.y + 0.5f) / DungeonPlan.StoreyHeight, block.Low.Y, block.Count.Y, block.Y), z = Part(at.z / DungeonPlan.CellSize, block.Low.Z, block.Count.Z, block.Z);
			return block.First + (y * block.Z + z) * block.X + x;
		}

		private static int Part(float at, int low, int count, int parts)
		{
			int cell = Mathf.Clamp(Mathf.FloorToInt(at) - low, 0, count - 1), part = Mathf.Min(parts - 1, cell * parts / count + 1);
			while (part > 0 && count * part / parts > cell)
			{
				part--;
			}
			return part;
		}
	}
}
