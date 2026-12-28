using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Where the random dungeons of one server stand. Copies of a scene share its coordinates, and the creatures of every copy
	/// find their way over one navigation mesh: harmless while the copies are alike, but two random dungeons are not. Each
	/// takes a place of its own and gives it back when it closes.
	/// </summary>
	/// <remarks>
	/// They stand below height 0 because a scene's height is its altitude to the climate: the air cools from 0 up and is the
	/// place's own below, so the biome of the design decides and not the slot. The server sends each dungeon's origin to its
	/// players; nobody else works it out.
	/// </remarks>
	public sealed class RandomDungeonSlots
	{
		/// <summary>From one place to the next, metres: more than the widest dungeon.</summary>
		public const float Spacing = 512f;
		/// <summary>Places along each side of the square they lie in.</summary>
		public const int PerSide = 7;
		public const int Count = PerSide * PerSide;
		/// <summary>The height of the lowest floor. The tallest dungeon stays under height 0.</summary>
		public const float FloorHeight = -400f;
		/// <summary>The widest and the highest a dungeon may be, metres of the world: apart from its neighbours, and under the scene's own small floor.</summary>
		public const float Widest = Spacing - 16f, Highest = 280f;

		private readonly SortedSet<int> free = new SortedSet<int>();

		public RandomDungeonSlots()
		{
			for (int i = 0; i < Count; i++)
			{
				free.Add(i);
			}
		}

		public int Free => free.Count;

		/// <summary>The lowest free place.</summary>
		public bool TryTake(out int slot)
		{
			if (free.Count == 0)
			{
				slot = -1;
				return false;
			}
			slot = free.Min;
			free.Remove(slot);
			return true;
		}

		public void Give(int slot)
		{
			if (slot >= 0 && slot < Count)
			{
				free.Add(slot);
			}
		}

		/// <summary>The middle of a place at the height of the lowest floor; the first is the nearest to the scene's middle.</summary>
		public static Vector3 Middle(int slot)
		{
			// Outward ring by ring: positions near the middle are the most exact.
			int x = 0, z = 0, step = 1, side = 0, left = 1, turns = 0;
			for (int i = 0; i < slot; i++)
			{
				switch (side)
				{
					case 0: x++; break;
					case 1: z++; break;
					case 2: x--; break;
					default: z--; break;
				}
				if (--left == 0)
				{
					side = (side + 1) & 3;
					if (++turns == 2)
					{
						turns = 0;
						step++;
					}
					left = step;
				}
			}
			return new Vector3(x * Spacing, FloorHeight, z * Spacing);
		}

		/// <summary>Where the corner of a plan's grid stands so that the dungeon fills the middle of its place.</summary>
		public static Vector3 Origin(int slot, DungeonPlan plan)
		{
			// Whole metres, so that every wall lies on a coordinate a float holds exactly.
			float half = DungeonPlan.CellSize * DungeonScale.Of(plan.Settings) * 0.5f;
			return Middle(slot) - new Vector3(Mathf.Floor(plan.SizeX * half), 0f, Mathf.Floor(plan.SizeZ * half));
		}

		/// <summary>Why a dungeon does not go into a place at the size it is built, in plain words, or null when it does.</summary>
		public static string TooLarge(DungeonPlan plan)
		{
			float scale = DungeonScale.Of(plan.Settings);
			float wide = Mathf.Max(plan.SizeX, plan.SizeZ) * DungeonPlan.CellSize * scale, high = plan.SizeY * DungeonPlan.StoreyHeight * scale;
			return wide > Widest ? $"it is {wide:0} m wide, and a random dungeon has room for {Widest:0}"
				: high > Highest ? $"it is {high:0} m high, and a random dungeon has room for {Highest:0}" : null;
		}
	}
}
