using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// How a chamber between two rooms is dressed: every wall one walks along in tiers, piers with shafts at their corners,
	// kerbs along the drops, ribs under the roof, and what its kind has in its middle.
	public sealed partial class AreaWorks
	{
		private void Carved(DungeonRandom random)
		{
			// One workshop made all of it: the same trade throughout, and now and then another motif.
			int style = random.Range(0, 2), turn = random.Range(0, 2), tiers = random.Range(1, 2);
			Dictionary<int, HashSet<(int X, int Z)>> piers = new Dictionary<int, HashSet<(int X, int Z)>>();
			bool Pier(Cell c)
			{
				if (!piers.TryGetValue(c.Y, out HashSet<(int X, int Z)> inner))
				{
					piers.Add(c.Y, inner = Inside(c.Y));
				}
				return inner.Contains((c.X, c.Z));
			}
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				var c = new Cell(wall.X, wall.Low, wall.Z);
				bool way = AreaSites.Way(plan[c][wall.Side]);
				float rise = plan[c].Rise * DungeonPlan.Quarter, high = (wall.High - wall.Low + 1) * Storey - rise;
				int seed = random.Range(0, 12000) * 24 + style * 8 + random.Range(0, 7);
				if (wall.Foot && !wall.Walk || high < 2.4f)
				{
					continue;
				}
				// Beside a door, and over it, what is over one's head only.
				bool pier = Pier(c.Step(wall.Side));
				int along = wall.X + wall.Z + turn;
				// A pier has work on all of its sides. Of a wall every other bay is only framed, and here and there one is bare.
				int kind = way || !wall.Walk ? 0 : pier || (along & 1) == 0 ? random.Chance(0.2f) ? random.Range(1, 3) : 1 + (along >> 1) % 3 : 4;
				if (kind == 0 && !way && !pier || kind != 0 && !pier && random.Chance(0.1f))
				{
					continue;
				}
				float over = way ? Storey : 0f;
				if (high - over + rise >= 2.4f)
				{
					AreaSites.Wall own = wall;
					if (way)
					{
						own.Low++;
						own.Walk = false;
						rise = 0f;
						high = (own.High - own.Low + 1) * Storey;
					}
					Vector3 at = new Vector3((wall.X + 0.5f + Sides.X[wall.Side] * 0.5f) * Size, own.Low * Storey + rise, (wall.Z + 0.5f + Sides.Z[wall.Side] * 0.5f) * Size);
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.CarvedWall, OnWall = true, Wall = own, At = at, Way = -Sides.Out(wall.Side), To = new Vector3(random.Chance(0.15f) ? tiers - 1 : tiers, 0f, 0f), High = high, Wide = pier && (Design.Link == LinkKind.Shrine || high < 16f) ? kind + 8 : kind, Seed = seed });
				}
				if (way && wall.Walk)
				{
					// A fire on each side of a way out: from afar one sees where it goes on.
					Vector3 foot = plan.Stand(c) + Sides.Out(wall.Side) * (Half - 0.95f);
					for (int hand = -1; hand <= 1; hand += 2)
					{
						things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.FireStand, At = foot + Sides.Right(wall.Side) * (hand * (Half - 0.45f)), Way = -Sides.Out(wall.Side), High = 2f, Wide = 1f, Seed = seed + hand });
					}
				}
			}
			Corners(Pier, random);
			Kerbs(random);
			Ribs(random);
			Middles(random);
		}

		/// <summary>The solid columns on a storey that have the chamber all round them.</summary>
		private HashSet<(int X, int Z)> Inside(int y)
		{
			var solid = new HashSet<(int X, int Z)>();
			var edge = new Queue<(int X, int Z)>();
			for (int z = Surface.FromZ - 1; z <= Surface.FromZ + Surface.CountZ; z++)
			{
				for (int x = Surface.FromX - 1; x <= Surface.FromX + Surface.CountX; x++)
				{
					if (!sites.Mine(new Cell(x, y, z)))
					{
						solid.Add((x, z));
					}
				}
			}
			edge.Enqueue((Surface.FromX - 1, Surface.FromZ - 1));
			solid.Remove(edge.Peek());
			while (edge.Count > 0)
			{
				(int x, int z) = edge.Dequeue();
				for (int side = 0; side < 4; side++)
				{
					(int, int) to = (x + Sides.X[side], z + Sides.Z[side]);
					if (solid.Remove(to))
					{
						edge.Enqueue(to);
					}
				}
			}
			return solid;
		}

		/// <summary>A bundle of shafts, or one who pours, at every corner of a pier.</summary>
		private void Corners(System.Predicate<Cell> pier, DungeonRandom random)
		{
			var done = new HashSet<(int X, int Z)>();
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				var c = new Cell(wall.X, wall.Low, wall.Z);
				// Not where it only carries a stair.
				if (!wall.Walk || !wall.Roof || !pier(c.Step(wall.Side)))
				{
					continue;
				}
				for (int hand = -1; hand <= 1; hand += 2)
				{
					int side = wall.Side + hand & 3;
					Cell beside = c.Step(side), past = beside.Step(wall.Side);
					if (!sites.Mine(beside) || !sites.Mine(past))
					{
						continue;
					}
					// The corner lies between the cell, the pier and the two past it.
					Vector3 at = new Vector3((c.X + 0.5f + (Sides.X[wall.Side] + Sides.X[side]) * 0.5f) * Size, 0f, (c.Z + 0.5f + (Sides.Z[wall.Side] + Sides.Z[side]) * 0.5f) * Size);
					if (!done.Add((Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.z))))
					{
						continue;
					}
					Vector3 out_ = (Sides.Out(side) - Sides.Out(wall.Side)).normalized;
					int low = int.MaxValue, under = int.MaxValue;
					bool wet = false;
					foreach (Cell near in new[] { c, beside, past })
					{
						int y = Surface.Bottom;
						while (y < wall.High && !sites.Mine(new Cell(near.X, y, near.Z)))
						{
							y++;
						}
						low = Mathf.Min(low, y * 4 + plan[new Cell(near.X, y, near.Z)].Rise);
						under = Mathf.Min(under, Surface.Roof(near.X, near.Z));
						wet |= plan[new Cell(near.X, y, near.Z)].Wet;
					}
					at.y = low * DungeonPlan.Quarter;
					float high = (under + 1) * Storey - at.y;
					at += out_ * 0.22f;
					if (high < 3f)
					{
						continue;
					}
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.PierShaft, At = at, Way = out_, High = high, Wide = Design.Link == LinkKind.Shrine ? 1.5f : 1f, Seed = random.Range(0, 99999) });
					if (Design.Link == LinkKind.Shrine)
					{
						things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Pourer, At = at + out_ * 1.25f, To = wet ? Vector3.up : Vector3.zero, Way = out_, High = Mathf.Min(high, 5.2f), Wide = 1f, Seed = random.Range(0, 99999) });
					}
				}
			}
		}

		/// <summary>Along every drop that has no railing.</summary>
		private void Kerbs(DungeonRandom random)
		{
			foreach (Cell deck in sites.Decks)
			{
				for (int side = 0; side < 4; side++)
				{
					Cell n = deck.Step(side);
					if (plan[deck][side] == EdgeKind.Rail || plan[deck][side] == EdgeKind.Low || !sites.Mine(n) || plan[n].Use == CellUse.Step || plan[n].Use == CellUse.Floor && plan[n].Rise >= plan[deck].Rise)
					{
						continue;
					}
					// Nor where a flight comes up to it.
					CellState under = plan[n.Up(-1)];
					if (plan[n].Use == CellUse.Air && under.Use == CellUse.Step && under.StepSide == Sides.Back(side) && under.Rise + under.Climb - 4 == plan[deck].Rise)
					{
						continue;
					}
					if (plan[n].Use != CellUse.Floor && plan[n].Use != CellUse.Air || random.Chance(0.07f))
					{
						continue;
					}
					Vector3 out_ = Sides.Out(side), at = DungeonPlan.World(deck) + Vector3.up * (plan[deck].Rise * DungeonPlan.Quarter) + out_ * Half;
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Kerb, At = at, Way = out_, High = 0.6f, Wide = 1f, Seed = random.Range(0, 99999) });
				}
			}
		}

		/// <summary>Across the roof the short way, over the middle of every other cell.</summary>
		private void Ribs(DungeonRandom random)
		{
			int side = Surface.CountX <= Surface.CountZ ? 1 : 0;
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				if (wall.Side != side || !wall.Roof || (side == 1 ? wall.Z : wall.X) % 2 != 0)
				{
					continue;
				}
				var c = new Cell(wall.X, wall.High, wall.Z);
				int cells = 0;
				bool even = true;
				while (cells < 9 && sites.Mine(c) && even)
				{
					even = Surface.Roof(c.X, c.Z) == wall.High;
					cells++;
					c = c.Step(side + 2 & 3);
				}
				if (!even || cells < 2 || cells >= 9 || (wall.High - wall.Low + 1) * Storey < 7f)
				{
					continue;
				}
				Vector3 out_ = Sides.Out(side), at = new Vector3((wall.X + 0.5f) * Size, (wall.High + 1) * Storey - 0.35f, (wall.Z + 0.5f) * Size) + out_ * (Half - 0.4f);
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Rib, At = at, To = at - out_ * (cells * Size - 0.8f), Way = -out_, High = Mathf.Min(3.4f, (wall.High - wall.Low + 1) * Storey * 0.3f), Wide = 1f, Seed = random.Range(0, 99999) });
			}
		}

		/// <summary>What one remembers of it, over a floor that is wide enough.</summary>
		private void Middles(DungeonRandom random)
		{
			int x = Surface.FromX + Surface.CountX / 2, z = Surface.FromZ + Surface.CountZ / 2, y = Surface.Bottom;
			while (y <= Surface.Roof(x, z) && !(sites.Mine(new Cell(x, y, z)) && plan[new Cell(x, y, z)].Use == CellUse.Floor))
			{
				y++;
			}
			var c = new Cell(x, y, z);
			LandmarkAt = sites.Middle;
			LandmarkHigh = (Surface.Top - Surface.Bottom + 1) * Storey * 0.6f;
			if (y > Surface.Roof(x, z))
			{
				return;
			}
			Vector3 at = plan.Stand(c);
			float room = 0f;
			for (int up = y; sites.Mine(new Cell(x, up, z)); up++)
			{
				room += Storey;
			}
			bool level = true;
			for (int dz = -1; dz <= 1; dz++)
			{
				for (int dx = -1; dx <= 1; dx++)
				{
					var n = new Cell(x + dx, y, z + dz);
					level &= sites.Mine(n) && plan[n].Use == CellUse.Floor && plan[n].Rise == plan[c].Rise;
				}
			}
			if (level && room > 9f && (Design.Link == LinkKind.Causeway || Design.Link == LinkKind.Cloister))
			{
				LandmarkAt = at;
				LandmarkHigh = Mathf.Min(room - 0.6f, 12f);
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Pavilion, At = at, Way = Toward(at) is Vector3 way && Mathf.Abs(way.x) > Mathf.Abs(way.z) ? Vector3.right : Vector3.forward, High = LandmarkHigh, Wide = 1f, Seed = random.Range(0, 99999) });
			}
			else if (Design.Link == LinkKind.Shrine || Design.Link == LinkKind.Descent || Design.Link == LinkKind.Cloister)
			{
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.LightWell, At = at, Way = Vector3.forward, High = 3f, Wide = 1f, Seed = random.Range(0, 99999) });
			}
		}
	}
}
