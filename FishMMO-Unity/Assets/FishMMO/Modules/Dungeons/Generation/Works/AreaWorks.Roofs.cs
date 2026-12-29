using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The roofs of a castle: a gable of slates on every house in its yard, a spire on every corner that stands by itself. A temple's
	// high hall has a low one of marble, with a pediment at both ends.
	public sealed partial class AreaWorks
	{
		private void Gables(DungeonRandom random)
		{
			if (Building != MonumentKind.Castle && Building != MonumentKind.Pyramid && Building != MonumentKind.Temple)
			{
				return;
			}
			// What walls end under, with nobody on it.
			bool Top(Cell c) => sites.Mine(c) && plan[c].Use == CellUse.Air && !sites.Mine(c.Up(-1));
			var tops = new List<Cell>();
			var seen = new HashSet<Cell>();
			foreach (AreaSites.Wall wall in sites.MadeWalls)
			{
				Cell c = new Cell(wall.X, wall.High + 1, wall.Z).Step(wall.Side);
				if (Top(c) && seen.Add(c))
				{
					tops.Add(c);
				}
			}
			if (Building == MonumentKind.Pyramid)
			{
				// Only its topmost house has something over it.
				int most = 0;
				foreach (Cell top in tops)
				{
					most = Mathf.Max(most, top.Y);
				}
				tops.RemoveAll(top => top.Y < most);
			}
			seen.Clear();
			foreach (Cell from in tops)
			{
				if (!seen.Add(from))
				{
					continue;
				}
				var edge = new Queue<Cell>();
				edge.Enqueue(from);
				int count = 0, minX = from.X, maxX = from.X, minZ = from.Z, maxZ = from.Z;
				while (edge.Count > 0 && count < 90)
				{
					Cell c = edge.Dequeue();
					count++;
					minX = Mathf.Min(minX, c.X);
					maxX = Mathf.Max(maxX, c.X);
					minZ = Mathf.Min(minZ, c.Z);
					maxZ = Mathf.Max(maxZ, c.Z);
					for (int side = 0; side < 4; side++)
					{
						Cell n = c.Step(side);
						if (Top(n) && seen.Add(n))
						{
							edge.Enqueue(n);
						}
					}
				}
				int wide = maxX - minX + 1, deep = maxZ - minZ + 1;
				bool temple = Building == MonumentKind.Temple, spire = count == 1 && !temple;
				if (count != wide * deep || !spire && (wide < 3 || deep < 3 || wide > 8 || deep > (temple ? 16 : 8)))
				{
					continue;
				}
				// As many storeys as are free over it and one cell round it.
				int storeys = 0;
				for (bool free = true; free && storeys < 5; storeys += free ? 1 : 0)
				{
					for (int z = minZ - 1; z <= maxZ + 1 && free; z++)
					{
						for (int x = minX - 1; x <= maxX + 1 && free; x++)
						{
							var c = new Cell(x, from.Y + storeys, z);
							// Beside a spire one may walk.
							free = spire && (x != from.X || z != from.Z) || sites.Mine(c) && plan[c].Use == CellUse.Air;
						}
					}
				}
				bool along = deep >= wide;
				if (Building == MonumentKind.Pyramid)
				{
					// Across the way one looks at it from the head of the great stairs.
					if (storeys >= 2)
					{
						things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.RoofComb, At = new Vector3((minX + maxX + 1) * Half, from.Y * Storey, (minZ + maxZ + 1) * Half), Way = Vector3.back, High = Mathf.Min(storeys * Storey - 2.4f, wide * Half * 1.15f + 2f), Wide = wide * Half - 1f, Seed = random.Range(0, 99999) });
					}
					return;
				}
				float across = (along ? wide : deep) * Half, high = Mathf.Min(storeys * Storey - 0.8f, spire ? 9.5f : across * (temple ? 0.46f : 0.98f));
				if (high < (spire ? 5f : across * (temple ? 0.3f : 0.5f)))
				{
					continue;
				}
				things.Add(new Thing
				{
					Kind = WorkKind.Piece,
					Piece = spire ? AreaPieces.Spire : temple ? AreaPieces.Pediment : AreaPieces.Gable,
					At = new Vector3((minX + maxX + 1) * Half, from.Y * Storey, (minZ + maxZ + 1) * Half),
					To = new Vector3((along ? deep : wide) * Half, 0f, 0f),
					Way = along ? Vector3.forward : Vector3.right,
					High = high,
					Wide = across,
					Seed = random.Range(0, 99999)
				});
			}
		}
	}
}
