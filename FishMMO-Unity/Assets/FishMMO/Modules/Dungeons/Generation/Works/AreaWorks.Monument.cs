using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// How a building in a great area is dressed: blocks or bark on its walls, a coping or battlements along its edges, flags on
	// its floors, treads on its flights, frames round its doors, fires beside them, caps and crowns on what grew.
	public sealed partial class AreaWorks
	{
		/// <summary>What stands here, for the pieces it is made of.</summary>
		public MonumentKind Building => Design.Monument;

		/// <summary>
		/// Whether a thing is of the building's own stone and not of the rock around it: all that belongs to a building of stone,
		/// and whatever a hand has cut that stands about it.
		/// </summary>
		public bool Hewn(int index)
		{
			if (Building == MonumentKind.None)
			{
				return false;
			}
			Thing thing = things[index];
			switch (thing.Kind)
			{
				case WorkKind.Piece:
					return !System.Array.Exists(Design.Works, work => work.Piece == thing.Piece);
				case WorkKind.Arcades:
				case WorkKind.Bowls:
				case WorkKind.Fronts:
				case WorkKind.Giants:
				case WorkKind.Kings:
				case WorkKind.Obelisks:
				case WorkKind.Slabs:
				case WorkKind.Statues:
				case WorkKind.Tombs:
				case WorkKind.Urns:
					return Building != MonumentKind.Trees && Building != MonumentKind.Mushrooms;
				default:
					return false;
			}
		}

		private void Masonry(DungeonRandom random)
		{
			int style = random.Range(0, 7);
			bool grown = Building == MonumentKind.Mushrooms || Building == MonumentKind.Trees;
			var low = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
			Vector3 high = -low;
			foreach (Cell deck in sites.MadeDecks)
			{
				Vector3 at = plan.Stand(deck);
				low = Vector3.Min(low, at);
				high = Vector3.Max(high, at);
			}
			LandmarkAt = new Vector3((low.x + high.x) * 0.5f, low.y, (low.z + high.z) * 0.5f);
			LandmarkHigh = high.y - low.y + Storey * 2f;
			LandmarkWide = Mathf.Max(high.x - low.x, high.z - low.z) * 0.5f + Size;
			var fires = new List<Vector3>();
			MadeWalls(style, grown, random);
			Doorways(style, fires, random);
			MadeFloors(style, grown, random);
			foreach (Cell step in sites.MadeSteps)
			{
				Vector3 at = DungeonPlan.World(step) + Vector3.up * (plan[step].Rise * DungeonPlan.Quarter);
				bool Bare(int side)
				{
					Cell n = step.Step(side);
					return sites.Mine(n) && plan[n].Use != CellUse.Step;
				}
				int up = plan[step].StepSide;
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Treads, At = at, Way = Sides.Out(up), To = new Vector3(Bare(up + 3 & 3) ? 1f : 0f, Bare(up + 1 & 3) ? 1f : 0f, 0f), High = plan[step].Climb * DungeonPlan.Quarter, Wide = 1f, Seed = style });
			}
			if (grown)
			{
				Tops(random);
			}
			else
			{
				Ceilings(style);
				Gables(random);
			}
			var busy = new List<Vector3>();
			Halls(style, grown, busy, random);
			Fires(fires, busy, random);
			if (!grown)
			{
				Terraces(random);
			}
		}

		/// <summary>Whether a place of the building has a ceiling of its own over it.</summary>
		private bool Indoors(Cell c)
		{
			while (sites.Mine(c))
			{
				c = c.Up(1);
				if (sites.Mine(c) && plan[c].Use != CellUse.Air && Building != MonumentKind.Mushrooms && Building != MonumentKind.Trees)
				{
					// Another floor right over it.
					return true;
				}
			}
			return c.Y <= Surface.Roof(c.X, c.Z);
		}

		private void MadeWalls(int style, bool grown, DungeonRandom random)
		{
			int carved = 0;
			foreach (AreaSites.Wall wall in sites.MadeWalls)
			{
				var c = new Cell(wall.X, wall.Low, wall.Z);
				float rise = plan[c].Rise * DungeonPlan.Quarter;
				bool inside = Indoors(c), way = AreaSites.Way(plan[c][wall.Side]);
				if (way)
				{
					continue;
				}
				// Where the wall ends at a corner that stands out into the open, its blocks go round it.
				float Ends(int hand)
				{
					Cell beside = c.Step(wall.Side + hand & 3);
					return sites.Mine(beside) && sites.Mine(beside.Step(wall.Side)) ? 1f : 0f;
				}
				// Where it meets the next wall in a corner, a pier of blocks stands in it: so many storeys high, under 0.
				float Meets()
				{
					float ends = Ends(1);
					int storeys = 0;
					while (ends < 0.5f && wall.Low + storeys <= wall.High && !sites.Mine(new Cell(wall.X, wall.Low + storeys, wall.Z).Step(wall.Side + 1 & 3)))
					{
						storeys++;
					}
					return ends - storeys;
				}
				var over = new Cell(wall.X, wall.High + 1, wall.Z);
				bool open = sites.Mine(over) && sites.Mine(over.Step(wall.Side));
				Vector3 at = new Vector3((wall.X + 0.5f + Sides.X[wall.Side] * 0.5f) * Size, wall.Low * Storey + rise, (wall.Z + 0.5f + Sides.Z[wall.Side] * 0.5f) * Size);
				var thing = new Thing { Kind = WorkKind.Piece, OnWall = true, Wall = wall, At = at, Way = -Sides.Out(wall.Side), High = (wall.High - wall.Low + 1) * Storey - rise, Wide = 1f, To = new Vector3(Ends(-1), Meets(), (open ? 1f : 0f) + (inside ? 2f : 0f)), Seed = random.Range(0, 12000) * 8 + style };
				if (grown)
				{
					// Within, a stem shows its flesh, and a trunk is lined with boards.
					thing.Piece = inside && Building == MonumentKind.Trees ? AreaPieces.Lining : AreaPieces.Bark;
					things.Add(thing);
					continue;
				}
				int along = wall.X + wall.Z + style;
				bool bay = inside && wall.Walk && thing.High > 4.5f && (along & 1) == 0 && Wider(c, wall.Side);
				if (bay && carved < 60 && random.Chance(Building == MonumentKind.Temple ? 0.8f : 0.45f))
				{
					carved++;
					thing.Piece = AreaPieces.CarvedWall;
					thing.To = Vector3.zero;
					thing.Wide = 1 + (along >> 1) % 3;
					thing.Seed = random.Range(0, 12000) * 24 + style % 3 * 8;
					things.Add(thing);
					if (thing.High > Storey + 2.4f)
					{
						// The blocks go on over it.
						wall_(thing, Storey - rise);
					}
					continue;
				}
				thing.Piece = AreaPieces.Ashlar;
				things.Add(thing);
				void wall_(Thing own, float up)
				{
					own.Wall.Low++;
					own.Wall.Walk = false;
					own.At += Vector3.up * up;
					own.High -= up;
					own.To = new Vector3(0f, 0f, 2f);
					own.Wide = 1f;
					own.Piece = AreaPieces.Ashlar;
					things.Add(own);
				}
				if (!inside)
				{
					CornerTower(wall, open, style);
				}
				if (inside)
				{
					Against(thing, wall, random);
				}
				else if (Front(thing, wall, c, style, random))
				{
					continue;
				}
				if (!inside && !wall.Walk && Turns((wall.Side & 1) == 0 ? wall.X : wall.Z, 4) == 1 && wall.High - wall.Low >= 2 && (Building == MonumentKind.Castle || Building == MonumentKind.Tower) && random.Chance(0.45f))
				{
					thing.Kind = WorkKind.Banners;
					thing.Piece = null;
					thing.Wide = 1.25f;
					things.Add(thing);
				}
			}
		}

		/// <summary>Whether there is more before a wall than a passage: the cell opposite is open as well.</summary>
		private bool Wider(Cell c, int side) => sites.Mine(c.Step(side + 2 & 3)) && sites.Mine(c.Step(side + 2 & 3, 2));

		/// <summary>A frame wherever one goes from something wide into something narrow.</summary>
		private void Doorways(int style, List<Vector3> fires, DungeonRandom random)
		{
			foreach (Cell deck in sites.MadeDecks)
			{
				for (int side = 0; side < 4; side++)
				{
					Cell n = deck.Step(side);
					if (!sites.Mine(n) || plan[n].Use != CellUse.Floor || plan[n].Rise != plan[deck].Rise || sites.Mine(n.Step(side + 1 & 3)) || sites.Mine(n.Step(side + 3 & 3)))
					{
						continue;
					}
					bool right = sites.Mine(deck.Step(side + 1 & 3)), left = sites.Mine(deck.Step(side + 3 & 3));
					int storeys = 0;
					while (sites.Mine(n.Up(storeys)))
					{
						storeys++;
					}
					if (!right && !left || storeys > 3)
					{
						continue;
					}
					float rise = plan[deck].Rise * DungeonPlan.Quarter;
					Vector3 out_ = Sides.Out(side), at = plan.Stand(deck) + out_ * Half;
					var wall = new AreaSites.Wall { X = deck.X, Z = deck.Z, Side = side, Low = deck.Y, High = deck.Y + storeys - 1, Walk = true, Made = true };
					// Whether there is wall over it for its lintel.
					bool over = sites.Mine(deck.Up(storeys));
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Doorway, OnWall = true, Wall = wall, At = at, Way = -out_, High = storeys * Storey - rise, Wide = over ? 2f : 1f, To = new Vector3(left ? 1f : 0f, right ? 1f : 0f, 0f), Seed = random.Range(0, 12000) * 8 + style });
					if (left && right)
					{
						Carpet(deck, side, carpets, random);
					}
					// Fires on both sides of the doors one comes to from outside, and of some of the others.
					if (left && right && (!Indoors(deck) || random.Chance(0.35f)))
					{
						fires.Add(at - out_ * 0.95f + Sides.Right(side) * 3.4f);
						fires.Add(at - out_ * 0.95f - Sides.Right(side) * 3.4f);
					}
				}
			}
		}

		private void MadeFloors(int style, bool grown, DungeonRandom random)
		{
			foreach (Cell deck in sites.MadeDecks)
			{
				CellState own = plan[deck];
				Vector3 at = plan.Stand(deck);
				if (!own.Wet)
				{
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = grown ? AreaPieces.Planks : AreaPieces.Flags, At = at, Way = (deck.Y & 1) == 0 ? Vector3.forward : Vector3.right, High = 0.1f, Wide = Building == MonumentKind.Castle ? 0f : ((deck.X & 1) + (deck.Z & 1) * 2 + 1), Seed = random.Range(0, 12000) * 8 + style });
				}
				for (int side = 0; side < 4; side++)
				{
					Cell n = deck.Step(side);
					CellState there = plan[n];
					if (own[side] == EdgeKind.Rail || own[side] == EdgeKind.Low || !sites.Mine(n) || there.Use != CellUse.Air && (there.Use != CellUse.Floor || there.Rise >= own.Rise))
					{
						continue;
					}
					// Not where a flight comes up to it.
					CellState under = plan[n.Up(-1)];
					if (there.Use == CellUse.Air && under.Use == CellUse.Step && under.Space == own.Space)
					{
						continue;
					}
					Vector3 out_ = Sides.Out(side);
					bool Goes(int hand)
					{
						Cell beside = deck.Step(side + hand & 3), past = beside.Step(side);
						return sites.Mine(beside) && plan[beside].Use == CellUse.Floor && sites.Mine(past) && plan[past].Use == CellUse.Air;
					}
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = grown ? AreaPieces.Ropes : Building == MonumentKind.Castle || Building == MonumentKind.Tower && !Indoors(deck) ? AreaPieces.Battlement : AreaPieces.Coping, At = at + out_ * Half, Way = out_, High = 1f, Wide = 1f, To = new Vector3(Goes(-1) ? 1f : 0f, Goes(1) ? 1f : 0f, 0f), Seed = random.Range(0, 12000) * 8 + style });
					if (Building == MonumentKind.Pyramid && !Indoors(deck) && there.Use == CellUse.Air)
					{
						things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Merlon, At = at + out_ * Half, Way = out_, High = 1.4f, Wide = 1f, Seed = random.Range(0, 99999) });
					}
				}
			}
		}

		/// <summary>Fires where they were wanted, then in corners as far from one another as light carries, and figures in some of the rest.</summary>
		private void Fires(List<Vector3> wanted, List<Vector3> busy, DungeonRandom random)
		{
			var lit = new List<Vector3>();
			var figures = new List<Vector3>();
			bool Near(List<Vector3> of, Vector3 at, float apart)
			{
				foreach (Vector3 other in of)
				{
					Vector3 to = other - at;
					// Through a floor no light falls.
					if (to.x * to.x + to.z * to.z + to.y * to.y * 9f < apart * apart)
					{
						return true;
					}
				}
				return false;
			}
			void Fire(Vector3 at)
			{
				lit.Add(at);
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = Building == MonumentKind.Mushrooms || Building == MonumentKind.Trees ? AreaPieces.Lantern : AreaPieces.FireStand, At = at, Way = Toward(at), High = 2f, Wide = 1f, Seed = random.Range(0, 99999) });
			}
			foreach (Vector3 at in wanted)
			{
				if (lit.Count < 60 && !Near(lit, at, 5f) && !Near(busy, at, 6f) && !Near(pillars, at, 2.6f))
				{
					Fire(at);
				}
			}
			var decks = new List<Cell>(sites.MadeDecks);
			random.Shuffle(decks);
			foreach (Cell deck in decks)
			{
				int corner = random.Range(0, 3);
				if (!sites.Corner(deck, corner, out Vector3 at, out Vector3 out_) || Near(busy, at, 7f) || Near(pillars, at, 2.6f))
				{
					continue;
				}
				bool inside = Indoors(deck), corners = !sites.Mine(deck.Step(corner)) && !sites.Mine(deck.Step(corner + 1 & 3));
				if (lit.Count < 100 && !Near(lit, at, inside ? 14f : 24f))
				{
					Fire(at);
				}
				else if (corners && figures.Count < 24 && !Near(figures, at, 26f) && !Near(lit, at, 4f) && Building != MonumentKind.Trees)
				{
					figures.Add(at);
					things.Add(new Thing { Kind = WorkKind.Statues, At = at, Way = out_, High = 1f, Wide = Over(deck) == 1 ? 0.76f : 1f, Seed = random.Range(0, 99999) });
				}
			}
		}

		/// <summary>A cap or a crown on every stem: a stem is what stands free of everything else a little over the building's ground.</summary>
		private void Tops(DungeonRandom random)
		{
			var stems = new Dictionary<(int X, int Z), int>();
			for (int y = Surface.Bottom; y <= Surface.Top; y++)
			{
				var left = new HashSet<(int X, int Z)>(Inside(y));
				while (left.Count > 0)
				{
					var edge = new Queue<(int X, int Z)>();
					(int X, int Z) from = default;
					foreach ((int X, int Z) one in left)
					{
						from = one;
						break;
					}
					edge.Enqueue(from);
					left.Remove(from);
					int minX = from.X, maxX = from.X, minZ = from.Z, maxZ = from.Z;
					while (edge.Count > 0)
					{
						(int x, int z) = edge.Dequeue();
						minX = Mathf.Min(minX, x);
						maxX = Mathf.Max(maxX, x);
						minZ = Mathf.Min(minZ, z);
						maxZ = Mathf.Max(maxZ, z);
						for (int k = 0; k < 9; k++)
						{
							(int, int) to = (x + k % 3 - 1, z + k / 3 - 1);
							if (left.Remove(to))
							{
								edge.Enqueue(to);
							}
						}
					}
					var middle = new Cell((minX + maxX) / 2, y, (minZ + maxZ) / 2);
					// Five cells wide, with a wall of the building's outside it.
					if (maxX - minX == 4 && maxZ - minZ == 4 && (plan[middle.Step(0, 3)].Made || plan[middle.Step(1, 3)].Made))
					{
						stems[(middle.X, middle.Z)] = y;
					}
				}
			}
			var order = new List<(int X, int Z)>(stems.Keys);
			order.Sort();
			foreach ((int x, int z) in order)
			{
				int top = stems[(x, z)], wide = 3;
				// The uppermost deck says how far it reaches.
				for (int r = 3; r < 12; r++)
				{
					for (int side = 0; side < 4; side++)
					{
						for (int y = top; y >= top - 3; y--)
						{
							Cell c = new Cell(x, y, z).Step(side, r);
							wide = sites.Mine(c) && plan[c].Made && plan[c].Use == CellUse.Floor ? r : wide;
						}
					}
				}
				var at = new Vector3((x + 0.5f) * Size, (top + 1) * Storey, (z + 0.5f) * Size);
				float broad = (wide + 0.5f) * Size, tall = Mathf.Max(6f, Mathf.Min(RoofOver(at) - at.y - 2f, 22f));
				if (Building != MonumentKind.Trees)
				{
					broad = Mathf.Max(broad * 0.6f, Mathf.Min(broad, FreeOfPaths(plan, sites, x, top, z, wide, tall)));
				}
				caps.Add(new Vector4(at.x, at.y, at.z, (wide + 1f) * Size * 1.2f));
				things.Add(new Thing { Kind = WorkKind.Piece, Piece = Building == MonumentKind.Trees ? AreaPieces.TreeCrown : AreaPieces.MushroomCap, At = at, Way = Vector3.forward, High = tall, Wide = broad, Seed = random.Range(0, 99999) });
			}
		}

		/// <summary>How broad a cap may be before its rim reaches a path on the cliffs around it, where one would walk about inside it.</summary>
		private static float FreeOfPaths(DungeonPlan plan, AreaSites sites, int x, int top, int z, int deck, float tall)
		{
			float free = float.MaxValue;
			int far = (int)(deck * 1.4f) + 3;
			for (int y = top - 2; y <= top + 1 + (int)(tall / Storey); y++)
			{
				float up = Mathf.Clamp01(((y - top - 1) * Storey - 3f) / tall), share = Mathf.Sqrt(Mathf.Max(0.04f, 1f - up * up));
				for (int dx = -far; dx <= far; dx++)
				{
					for (int dz = -far; dz <= far; dz++)
					{
						float away = Mathf.Sqrt(dx * dx + dz * dz);
						var c = new Cell(x + dx, y, z + dz);
						if (away > deck + 1.5f && sites.Mine(c) && plan[c].Use == CellUse.Floor)
						{
							free = Mathf.Min(free, (away * Size - 7f) / (1.19f * share));
						}
					}
				}
			}
			return free;
		}
	}
}
