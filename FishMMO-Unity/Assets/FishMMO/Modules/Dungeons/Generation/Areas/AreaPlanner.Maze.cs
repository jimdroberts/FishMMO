using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// A labyrinth in the depth of a great area: passages a cell wide, and rooms of all sizes among them. Its highest floor lies
	// open under the hall, between walls a few storeys high: from the walks above one sees how it goes, down in it one does not.
	// The floors under that one are roofed (AreaPlanner.MazeFloors.cs).
	internal sealed partial class AreaPlanner
	{
		/// <summary>The columns a wall of the labyrinth stands in: nobody walks on them, and there is air over them.</summary>
		private bool[] mazeWall;

		/// <summary>Those where its highest floor has a hole down to the floors under it.</summary>
		private bool[] mazeWell;

		/// <summary>The storey of its highest floor.</summary>
		private int mazeFoot;

		private bool Walled(int column) => mazeWall != null && mazeWall[column];

		/// <summary>The floor of the labyrinth, before the ways: they come down onto it and go on along it.</summary>
		private void MazeGround()
		{
			for (int i = 0; mazeWall != null && i < decks.Length; i++)
			{
				if (lowest[i] >= 0 && !mazeWall[i] && !OfMonument(i))
				{
					MazeGround(i);
				}
			}
		}

		private void MazeGround(int column) => decks[column].Insert(0, new Deck { High = lowest[column] * 4, Bare = !design.Has(AreaWays.Rails) });

		/// <summary>
		/// Makes one level floor of the bottom of the hollow, as wide as it is a few storeys up, and says at which storey: what
		/// lies lower is filled, and what is hollow little higher goes down to it.
		/// </summary>
		/// <param name="least">The lowest storey it may be, for what lies under it.</param>
		private int Level(int tall, int least)
		{
			int plane = sizeX * sizeZ, most = 0, foot = 0;
			var wide = new int[Math.Max(1, Math.Min(levels, Top / 3 + 1))];
			for (int y = 0; y < wide.Length; y++)
			{
				for (int i = 0; i < plane; i++)
				{
					wide[y] += hollow[y * plane + i] ? 1 : 0;
				}
				most = Math.Max(most, wide[y]);
			}
			while (wide[foot] * 10 < most * 6)
			{
				foot++;
			}
			foot = Math.Max(foot, least);
			for (int i = 0; i < plane; i++)
			{
				bool over = foot + tall + 1 < levels && hollow[(foot + tall + 1) * plane + i];
				for (int y = 0; y <= foot + tall; y++)
				{
					hollow[y * plane + i] = y >= foot && over;
				}
			}
			OnePiece();
			return foot;
		}

		/// <summary>Fills the lowest storeys of the hollow with a labyrinth: its highest floor here, the others when all else is laid.</summary>
		private void Maze()
		{
			if (design.Walk != AreaWalk.Labyrinth)
			{
				return;
			}
			var numbers = new DungeonRandom(DungeonRandom.Mix((ulong)seed, 0xA4ED));
			int plane = sizeX * sizeZ, tall = Math.Min(5, Math.Max(2, Top / 5)), under = Top >= 32 ? 3 : Top >= 16 ? 2 : Top >= 9 ? 1 : 0;
			mazeFoot = Level(tall, under * MazeStorey);
			// Only where it is hollow from its floor to over the walls.
			var whole = new bool[plane];
			int nodes = 0;
			for (int i = 0; i < plane; i++)
			{
				int x = i % sizeX, z = i / sizeX;
				whole[i] = x > 0 && z > 0 && x < sizeX - 1 && z < sizeZ - 1;
				for (int y = mazeFoot; y <= mazeFoot + tall && whole[i]; y++)
				{
					whole[i] = Air(x, z, y);
				}
				nodes += whole[i] && (x & z & 1) == 1 ? 1 : 0;
			}
			if (nodes < 20)
			{
				mazeFoot = 0;
				return;
			}
			MazeFloors(whole, under, nodes, numbers);
			MazeFloor top = mazeFloors[under];
			mazeWall = new bool[plane];
			mazeWell = new bool[plane];
			for (int i = 0; i < plane; i++)
			{
				int x = i % sizeX, z = i / sizeX;
				if (top.Hole[i])
				{
					// No floor, and none is laid right over it.
					mazeWell[i] = mazeWall[i] = true;
					continue;
				}
				if (top.Open[i] || !Air(x, z, mazeFoot))
				{
					continue;
				}
				// Not all of one height: a storey more or less from quarter to quarter.
				int high = Math.Max(2, tall - (SculptNoise.Whole(x * 16, z * 16, 150, seed + 50) * 2 >> 16));
				if (!Air(x, z, mazeFoot + high + 1))
				{
					high = levels;
				}
				for (int y = mazeFoot; y < Math.Min(levels, mazeFoot + high); y++)
				{
					hollow[y * plane + i] = false;
				}
				mazeWall[i] = high < levels;
			}
		}
	}
}
