using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What a building in a great area has on the outside of its walls, and what its rooms are furnished with.
	public sealed partial class AreaWorks
	{
		private readonly List<Vector3> carpets = new List<Vector3>();
		/// <summary>How many bays, long banners and heads of stone a building has at most: each is seen from all over the hall.</summary>
		private const int MostOriels = 60, MostWallBanners = 40, MostHeads = 70;
		private int oriels, wallBanners, heads;
		/// <summary>Where there is a window, a bay or a banner already: a wall may be there in two parts, one before the other.</summary>
		private readonly HashSet<(Cell, int)> faced = new HashSet<(Cell, int)>();

		/// <summary>Piers and windows on one wall of the outside, the same way all along it.</summary>
		/// <returns>Whether its foot is taken by a pier.</returns>
		private bool Front(in Thing like, AreaSites.Wall wall, Cell c, int style, DungeonRandom random)
		{
			int storeys = wall.High - wall.Low + 1, at = Turns((wall.Side & 1) == 0 ? wall.X : wall.Z, 4);
			if (Building == MonumentKind.Pyramid)
			{
				Heads(like, wall, random);
				return false;
			}
			if (storeys < 2)
			{
				return false;
			}
			bool Runs(int hand, int y)
			{
				Cell beside = new Cell(wall.X, y, wall.Z).Step(wall.Side + hand & 3);
				return sites.Mine(beside) && !sites.Mine(beside.Step(wall.Side));
			}
			if (at == 0 && Building != MonumentKind.Temple && storeys >= 3 && !wall.Door && (!wall.Walk || Wider(c, wall.Side)) && Runs(-1, wall.Low) && Runs(1, wall.Low) && Runs(-1, wall.High) && Runs(1, wall.High))
			{
				Thing pier = like;
				pier.Piece = AreaPieces.Buttress;
				things.Add(pier);
				return true;
			}
			void Face(int low, int high)
			{
				for (int k = low; k <= high; k++)
				{
					faced.Add((new Cell(wall.X, wall.Low + k, wall.Z), wall.Side));
				}
			}
			bool castle = Building == MonumentKind.Castle || Building == MonumentKind.Tower, tall = castle && storeys >= 7;
			if ((at & 1) != 0 && !tall)
			{
				return false;
			}
			// Nobody walks right before it, and one sees it from further off.
			bool Clear(int y)
			{
				var before = new Cell(wall.X, y, wall.Z);
				return plan[before].Use == CellUse.Air && plan[before.Step(wall.Side + 2 & 3)].Use == CellUse.Air;
			}
			int from = 0, to = -1;
			if (tall && at == 0)
			{
				// Bays between flat piers, from over the heads of those below up to the battlements.
				int first = 2, last = first;
				while (first < 4 && !(Runs(-1, wall.Low + first) && Runs(1, wall.Low + first) && Clear(wall.Low + first) && Clear(wall.Low + first - 1)))
				{
					first++;
				}
				for (last = first; last < storeys - 1 && Runs(-1, wall.Low + last) && Runs(1, wall.Low + last) && Clear(wall.Low + last); last++)
				{
				}
				if (last - first >= 3)
				{
					Thing shaft = like;
					shaft.Piece = AreaPieces.WallShaft;
					shaft.Wall.Low = wall.Low + first;
					shaft.Wall.High = wall.Low + last - 1;
					shaft.Wall.Walk = false;
					shaft.At.y = shaft.Wall.Low * Storey;
					shaft.High = (last - first) * Storey;
					shaft.Wide = 1f;
					shaft.To = Vector3.zero;
					things.Add(shaft);
					(from, to) = (first, last - 1);
					Face(from, to);
				}
			}
			if (castle && at == 2 && storeys >= 5 && wallBanners < MostWallBanners && random.Chance(tall ? 0.5f : 0.35f))
			{
				// A long banner between the piers, out of reach from below, instead of the windows there.
				int long_ = Mathf.Min(random.Range(2, 4), storeys - 3), first = random.Range(2, storeys - 1 - long_);
				bool free = true;
				for (int k = first; k < first + long_ && free; k++)
				{
					free = !faced.Contains((new Cell(wall.X, wall.Low + k, wall.Z), wall.Side)) && Runs(-1, wall.Low + k) && Runs(1, wall.Low + k) && Clear(wall.Low + k);
				}
				if (free)
				{
					(from, to) = (first, first + long_ - 1);
					Thing banner = like;
					banner.Piece = AreaPieces.WallBanner;
					banner.Wall.Low = wall.Low + from;
					banner.Wall.High = wall.Low + to;
					banner.Wall.Walk = false;
					banner.At.y = banner.Wall.Low * Storey;
					banner.High = long_ * Storey;
					banner.Wide = 1f;
					banner.To = Vector3.zero;
					banner.Seed = random.Range(0, 99999);
					things.Add(banner);
					wallBanners++;
					Face(from, to);
				}
			}
			// The uppermost storey of a castle's wall has the brackets of its battlements.
			int most = Building != MonumentKind.Temple && Mathf.RoundToInt(like.To.z) % 2 == 1 ? storeys - 1 : storeys;
			for (int k = 1; k < most; k++)
			{
				int y = wall.Low + k;
				// Every other storey, and higher up in a tall wall more of them.
				if (k >= from && k <= to || ((y + style) & 1) != 0 || faced.Contains((new Cell(wall.X, y, wall.Z), wall.Side)) || !Runs(-1, y) || !Runs(1, y) || random.Chance(at == 0 ? 0.45f : tall && at != 2 ? 0.3f : 0.1f))
				{
					continue;
				}
				Thing window = like;
				window.Piece = AreaPieces.LitWindow;
				window.Wall.Low = window.Wall.High = y;
				window.Wall.Walk = false;
				window.At.y = y * Storey;
				window.High = Storey;
				window.Wide = at == 0 ? 0.85f : 1.25f;
				window.To = Vector3.zero;
				window.Seed = random.Range(0, 99999);
				if (tall && at == 2 && k >= 2 && k + 1 < most && oriels < MostOriels && Clear(y) && Clear(y - 1) && Clear(y + 1) && random.Chance(0.55f))
				{
					window.Piece = AreaPieces.Oriel;
					window.Wide = 1f;
					oriels++;
				}
				faced.Add((new Cell(wall.X, y, wall.Z), wall.Side));
				things.Add(window);
			}
			return false;
		}

		/// <summary>The heads of serpents along the terraces of a pyramid, one over every fourth place, where no stairs go up before it.</summary>
		private void Heads(in Thing like, AreaSites.Wall wall, DungeonRandom random)
		{
			if (heads >= MostHeads || wall.Door || Turns((wall.Side & 1) == 0 ? wall.X : wall.Z, 4) != 2)
			{
				return;
			}
			var before = new Cell(wall.X, wall.High, wall.Z);
			for (int hand = -1; hand <= 1; hand++)
			{
				Cell beside = hand == 0 ? before : before.Step(wall.Side + hand & 3);
				if (!sites.Mine(beside) || sites.Mine(beside.Step(wall.Side)) || plan[beside].Use != CellUse.Air && plan[beside].Use != CellUse.Floor || plan[beside].Rise != 0)
				{
					return;
				}
			}
			Thing head = like;
			head.Piece = AreaPieces.SerpentHead;
			head.Wall.Low = wall.High;
			head.Wall.Walk = false;
			head.At.y = wall.High * Storey;
			head.High = Storey;
			head.Wide = 1f;
			head.To = Vector3.zero;
			head.Seed = random.Range(0, 99999);
			things.Add(head);
			heads++;
		}

		/// <summary>A small round tower on a corner of the outside, held up by the wall, where nobody walks past.</summary>
		private void CornerTower(AreaSites.Wall wall, bool open, int style)
		{
			if (!open || wall.High - wall.Low < 2 || Building != MonumentKind.Castle && Building != MonumentKind.Tower)
			{
				return;
			}
			var c = new Cell(wall.X, wall.High, wall.Z);
			Cell beside = c.Step(wall.Side + 3 & 3), past = beside.Step(wall.Side);
			if (!sites.Mine(beside) || !sites.Mine(past))
			{
				return;
			}
			for (int y = -2; y <= 1; y++)
			{
				foreach (Cell one in new[] { c, beside, past })
				{
					CellUse use = plan[one.Up(y)].Use;
					if (use == CellUse.Floor || use == CellUse.Step)
					{
						return;
					}
				}
			}
			Vector3 out_ = Sides.Out(wall.Side + 3 & 3) - Sides.Out(wall.Side);
			Vector3 at = new Vector3((wall.X + 0.5f) * Size, (wall.High + 1) * Storey, (wall.Z + 0.5f) * Size) + (Sides.Out(wall.Side + 3 & 3) + Sides.Out(wall.Side)) * Half;
			things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.CornerTower, At = at + out_ * 0.85f, Way = out_.normalized, High = 8.5f, Wide = 1f, Seed = style });
		}

		/// <summary>What carries the ceilings: joists where people lived, stone ribs elsewhere.</summary>
		private void Ceilings(int style)
		{
			void Over_(Cell deck)
			{
				int high = Over(deck);
				if (high <= 8 && Indoors(deck))
				{
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Ceiling, At = new Vector3((deck.X + 0.5f) * Size, CeilingOver(deck, high), (deck.Z + 0.5f) * Size), Way = Vector3.forward, High = 0.4f, Wide = Building == MonumentKind.Castle || Building == MonumentKind.Tower ? 1f : 2f, Seed = style });
				}
			}
			foreach (Cell deck in sites.MadeDecks)
			{
				Over_(deck);
			}
			foreach (Cell step in sites.MadeSteps)
			{
				Over_(step);
			}
		}

		/// <summary>A carpet from a door into the room behind it.</summary>
		private void Carpet(Cell deck, int side, List<Vector3> laid, DungeonRandom random)
		{
			int into = side + 2 & 3, far = 0;
			float rise = plan[deck].Rise;
			while (far < 5)
			{
				Cell c = deck.Step(into, far);
				if (!sites.Mine(c) || plan[c].Use != CellUse.Floor || plan[c].Rise != rise || plan[c].Wet || !Indoors(c) || !sites.Mine(c.Step(side + 1 & 3)) || !sites.Mine(c.Step(side + 3 & 3)))
				{
					break;
				}
				far++;
			}
			if (far < 3 || laid.Count > 90 || !random.Chance(0.7f))
			{
				return;
			}
			Vector3 way = Sides.Out(into), from = plan.Stand(deck) - way * (Half - 0.9f);
			float long_ = far * Size - 1.8f;
			things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Runner, At = from + way * (long_ * 0.5f), Way = way, High = 0.1f, Wide = long_, Seed = 1 });
			for (int k = 0; k < far; k++)
			{
				laid.Add(plan.Stand(deck.Step(into, k)));
			}
		}

		/// <summary>Shelves or arms against some of the walls inside.</summary>
		private void Against(in Thing like, AreaSites.Wall wall, DungeonRandom random)
		{
			bool lived = Building == MonumentKind.Castle || Building == MonumentKind.Tower;
			if (!lived || !wall.Walk || wall.Door || like.High < 4.4f || !random.Chance(0.16f))
			{
				return;
			}
			Thing thing = like;
			thing.Piece = random.Chance(Building == MonumentKind.Tower ? 0.75f : 0.4f) ? AreaPieces.Bookcase : AreaPieces.Armoury;
			thing.To = Vector3.zero;
			thing.Seed = random.Range(0, 99999);
			things.Add(thing);
		}

		/// <summary>What stands in the middle of the rooms, and the candles over it.</summary>
		private void Furnish(HashSet<Cell> decks, List<Vector3> busy, DungeonRandom random)
		{
			bool lived = Building == MonumentKind.Castle || Building == MonumentKind.Tower;
			var hung = new List<Vector3>();
			var stood = new List<Vector3>();
			bool Near(List<Vector3> of, Vector3 at, float apart)
			{
				foreach (Vector3 other in of)
				{
					if (Mathf.Abs(other.y - at.y) < Storey && (other - at).sqrMagnitude < apart * apart)
					{
						return true;
					}
				}
				return false;
			}
			var order = new List<Cell>(sites.MadeDecks);
			random.Shuffle(order);
			foreach (Cell deck in order)
			{
				int high = Over(deck);
				if (high > 12 || plan[deck].Wet || !Indoors(deck))
				{
					continue;
				}
				bool room = true;
				for (int k = 0; k < 9 && room; k++)
				{
					var c = new Cell(deck.X + k % 3 - 1, deck.Y, deck.Z + k / 3 - 1);
					room = decks.Contains(c) && plan[c].Rise == plan[deck].Rise;
				}
				if (!room)
				{
					continue;
				}
				Vector3 at = plan.Stand(deck);
				if (high >= 2 && lived && hung.Count < 26 && !Near(hung, at, 17f))
				{
					hung.Add(at);
					float ceiling = CeilingOver(deck, high), under = ceiling - at.y;
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.CandleHoop, At = new Vector3(at.x, ceiling, at.z), Way = Vector3.forward, High = under - Mathf.Clamp(under * 0.52f, 4.2f, 9f), Wide = high >= 3 ? 1.5f : 1.05f, Seed = random.Range(0, 99999) });
				}
				if (stood.Count >= 26 || Near(stood, at, 15f) || Near(busy, at, 7f) || Near(carpets, at, 4.6f))
				{
					continue;
				}
				bool marked = false;
				foreach (DungeonRoomMark mark in plan.RoomMarks)
				{
					marked |= (plan.Stand(mark.Cell) - at).sqrMagnitude < 49f;
				}
				if (marked)
				{
					continue;
				}
				stood.Add(at);
				busy.Add(at);
				var thing = new Thing { Kind = WorkKind.Piece, At = at, Way = Sides.Out(random.Range(0, 3)), High = 2f, Wide = 1f, Seed = random.Range(0, 99999) };
				if (lived)
				{
					thing.Piece = AreaPieces.LongTable;
				}
				else if (random.Chance(0.6f))
				{
					thing.Piece = AreaPieces.Sarcophagus;
					thing.Wide = 1.1f;
				}
				else
				{
					thing.Kind = WorkKind.Statues;
					// A figure looks against its way.
					thing.Way = -Toward(at);
					thing.High = 1f;
					thing.Wide = high >= 2 ? 1.7f : 0.8f;
				}
				things.Add(thing);
			}
		}
	}
}
