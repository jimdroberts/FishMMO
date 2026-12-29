using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What stands on the terraces and in the courts of a building, under the open cavern: along the walls, and at the edges
	// where they are broad enough to walk past it.
	public sealed partial class AreaWorks
	{
		/// <summary>The most of them a building has: each is a thing to stop at, and to draw.</summary>
		private const int MostOnTerraces = 90;

		private void Terraces(DungeonRandom random)
		{
			bool war = Building == MonumentKind.Castle || Building == MonumentKind.Tower, stair = Building == MonumentKind.Pyramid;
			var taken = new List<Vector3>();
			foreach (Thing thing in things)
			{
				if (thing.Kind != WorkKind.Piece || thing.Piece == AreaPieces.Doorway || thing.Piece == AreaPieces.FireStand || thing.Piece == AreaPieces.Kiosk || thing.Piece == AreaPieces.Tent || thing.Piece == AreaPieces.CornerTower)
				{
					taken.Add(thing.At);
				}
			}
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				taken.Add(plan.Stand(mark.Cell));
			}
			foreach (Cell step in sites.MadeSteps)
			{
				taken.Add(DungeonPlan.World(step));
			}
			int count = 0;
			bool Free(Vector3 at, float apart)
			{
				foreach (Vector3 other in taken)
				{
					if (Mathf.Abs(other.y - at.y) < 3.5f && new Vector2(other.x - at.x, other.z - at.z).sqrMagnitude < apart * apart)
					{
						return false;
					}
				}
				return true;
			}
			void Stand(AreaPiece piece, Vector3 at, Vector3 way, float wide)
			{
				count++;
				taken.Add(at);
				// It takes the place of the merlons it would stand in.
				things.RemoveAll(other => other.Piece == AreaPieces.Merlon && (other.At - at).sqrMagnitude < 6.3f);
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = piece, At = at, Way = way, High = 4f, Wide = wide, Seed = random.Range(0, 99999) });
			}
			bool Outside(Cell c) => !plan[c].Wet && plan[c].Use == CellUse.Floor && Over(c) >= 2 && !Indoors(c);
			var edges = new List<Cell>(sites.MadeDecks);
			random.Shuffle(edges);
			foreach (Cell deck in edges)
			{
				if (count >= MostOnTerraces / 2 || !Outside(deck))
				{
					continue;
				}
				for (int side = 0; side < 4; side++)
				{
					Cell past = deck.Step(side), back = deck.Step(side + 2 & 3);
					if (!sites.Mine(past) || plan[past].Use != CellUse.Air || !sites.Mine(back) || plan[back].Use != CellUse.Floor || plan[back].Rise != plan[deck].Rise)
					{
						continue;
					}
					Vector3 at = plan.Stand(deck) + Sides.Out(side) * (Half - (stair ? 1.5f : 1f));
					if (Free(at, stair ? 13f : 11f))
					{
						Stand(stair ? AreaPieces.StoneBeast : war ? AreaPieces.Standard : AreaPieces.Trough, at, war ? -Sides.Out(side) : Sides.Out(side), random.Range(0.9f, 1.15f));
						break;
					}
				}
			}
			var walls = new List<AreaSites.Wall>(sites.MadeWalls);
			random.Shuffle(walls);
			foreach (AreaSites.Wall wall in walls)
			{
				var c = new Cell(wall.X, wall.Low, wall.Z);
				if (count >= MostOnTerraces || !wall.Walk || wall.High - wall.Low < 1 && !stair || AreaSites.Way(plan[c][wall.Side]) || !Outside(c))
				{
					continue;
				}
				Vector3 out_ = Sides.Out(wall.Side), at = plan.Stand(c) + out_ * (Half - 1.05f);
				if (!Free(at, stair ? 9f : 7.5f))
				{
					continue;
				}
				float pick = random.Range(0f, 1f);
				AreaPiece piece = stair ? pick < 0.72f ? AreaPieces.Stela : AreaPieces.StoneBeast : war ? pick < 0.45f ? AreaPieces.Stores : pick < 0.7f ? AreaPieces.Trough : AreaPieces.Standard : pick < 0.42f ? AreaPieces.Stela : AreaPieces.Trough;
				Stand(piece, at, -out_, random.Range(0.92f, 1.1f));
			}
		}
	}
}
