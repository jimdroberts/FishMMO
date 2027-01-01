using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Everything that stands in one great area besides its rock and its ways: cliffs of columns, colossal figures, house
	/// fronts, falls. The plan's seed decides where each is and what it is like, so a dungeon's bytes hold none of it, a server
	/// and its players have the same, and another seed gives another place.
	/// </summary>
	/// <remarks>
	/// First everything is given its place, from whole cells only (<see cref="Of"/>); that is quick, and all the light needs. The
	/// shapes are made after that, piece by piece, on any thread.
	/// </remarks>
	public sealed partial class AreaWorks
	{
		private const float Size = DungeonPlan.CellSize, Storey = DungeonPlan.StoreyHeight, Half = Size * 0.5f;

		/// <summary>One thing with its place.</summary>
		private struct Thing
		{
			public WorkKind Kind;
			public AreaMark Mark;
			/// <summary>Its foot, or where it hangs from.</summary>
			public Vector3 At;
			/// <summary>Which way it faces, or leans.</summary>
			public Vector3 Way;
			public float High, Wide;
			public int Seed;
			/// <summary>On a cliff: which.</summary>
			public AreaSites.Wall Wall;
			public bool OnWall;
			/// <summary>Its other end, of what goes across.</summary>
			public Vector3 To;
			public AreaPiece Piece;
		}

		public readonly AreaSurface Surface;
		public readonly AreaDesign Design;
		private readonly DungeonPlan plan;
		private readonly AreaSites sites;
		private readonly List<Thing> things = new List<Thing>();

		/// <summary>The corners of the walks something stands in already: a boulder never lies on a bowl of fire.</summary>
		private readonly List<Vector3> cornered = new List<Vector3>();
		private const float CornerApart = 1.6f;
		private readonly int salt;

		/// <summary>The works of a great area; none of them made yet.</summary>
		public static AreaWorks Of(AreaSurface surface) => new AreaWorks(surface);

		/// <summary>The same things for somebody else to make at the same time.</summary>
		public AreaWorks Twin() => (AreaWorks)MemberwiseClone();

		public int Count => things.Count;

		/// <summary>What one is called, for whoever counts them.</summary>
		public string NameOf(int index) => things[index].Piece?.Name ?? things[index].Kind.ToString();

		/// <summary>Where one stands or hangs.</summary>
		public Vector3 PlaceOf(int index) => things[index].At;

		private AreaWorks(AreaSurface surface)
		{
			Surface = surface;
			Design = surface.Design;
			plan = surface.Plan;
			sites = new AreaSites(surface);
			salt = (int)(DungeonRandom.Mix(plan.Seed, (ulong)(surface.Space.Id * 977 + Design.Number)) & 0xFFFFF);
			Broken();
			Mark();
			int number = 0;
			if (Design.Rubble > 0f)
			{
				Place(new AreaWork(WorkKind.Rubble, Design.Rubble), new DungeonRandom(DungeonRandom.Mix(plan.Seed, (ulong)(surface.Space.Id * 131 + 11))));
			}
			Winds();
			foreach (AreaWork work in Design.Works)
			{
				Place(work, new DungeonRandom(DungeonRandom.Mix(plan.Seed, (ulong)(surface.Space.Id * 131 + ++number * 17 + (int)work.Kind))));
			}
		}

		/// <summary>What is seen of the winds that carry one up.</summary>
		private void Winds()
		{
			foreach (DungeonMover mover in plan.Movers)
			{
				if (mover.Space == Surface.Space.Id && mover.Kind == MoverKinds.Draft)
				{
					Vector3 at = DungeonMovers.Wind(plan, mover, out float high);
					things.Add(new Thing { Kind = WorkKind.Piece, Piece = AreaPieces.Updraft, At = at, Way = Vector3.forward, High = high, Wide = DungeonMovers.DraftReach, Seed = mover.From.X * 31 + mover.From.Z * 7 + mover.From.Y });
				}
			}
		}

		// ── Where ─────────────────────────────────────────────────────

		private float Bottom => Surface.Height;

		/// <summary>The roof over a column, at its lowest.</summary>
		private float RoofOver(Vector3 at) => (Surface.Roof(Mathf.FloorToInt(at.x / Size), Mathf.FloorToInt(at.z / Size)) + 1) * Storey;

		/// <summary>Where its landmark stands or hangs, and how high that may be; nothing when it has none, or found no room.</summary>
		public Vector3? LandmarkAt { get; private set; }
		public float LandmarkHigh { get; private set; }
		/// <summary>How far a building reaches from there to each side; 0 for anything smaller.</summary>
		public float LandmarkWide { get; private set; }

		private void Mark()
		{
			if (Design.Link != 0)
			{
				Carved(new DungeonRandom(DungeonRandom.Mix(plan.Seed, (ulong)(Surface.Space.Id * 131 + 7))));
				return;
			}
			if (Design.Walk == AreaWalk.Monument && sites.MadeDecks.Count > 0)
			{
				Masonry(new DungeonRandom(DungeonRandom.Mix(plan.Seed, (ulong)(Surface.Space.Id * 131 + 5))));
				return;
			}
			if (Design.Mark == AreaMark.None && Design.Landmark == null)
			{
				return;
			}
			WorkKind kind = Design.Landmark != null ? WorkKind.Piece : default;
			AreaMark mark = Design.Landmark != null ? AreaMark.None : Design.Mark;
			var random = new DungeonRandom(DungeonRandom.Mix(plan.Seed, (ulong)(Surface.Space.Id * 131 + 7)));
			bool hangs = Design.Mark == AreaMark.Pyramid || Design.Mark == AreaMark.Bell || Design.Mark == AreaMark.Tower || Design.Mark == AreaMark.Orb;
			hangs = Design.Landmark != null ? Design.Landmark.Hangs : hangs;
			if (DungeonAddOn.Current != null && DungeonAddOn.Current.Furnish(this, random))
			{
				return;
			}
			if (Design.IsRoom)
			{
				MarkRoom(kind, mark, hangs, random);
				return;
			}
			int most = Math.Max(2, Surface.Top - Surface.Bottom);
			// As large as there is room for: the widest place that is free to near the roof, then lower ones. Where one walks on the
			// bottom it is kept out of the way, unless there is no such place.
			for (int turn = Dry ? 0 : 1; turn < 2; turn++)
			{
				for (int round = 3; round >= 0; round--)
				{
					for (int storeys = most; storeys >= Math.Max(2, most / 2); storeys--)
					{
						if (!sites.Take(storeys, round, sites.Middle, random, 0f, out Vector3 at, out int high, turn == 0))
						{
							continue;
						}
						at.y = Bottom;
						float room = Mathf.Min(high * Storey - Design.Surface - 1f, RoofOver(at) - Bottom - 3f);
						float wide = (round + 0.5f) * Size * 0.92f;
						LandmarkAt = at;
						LandmarkHigh = room;
						sites.Stand(Mathf.FloorToInt(at.x / Size), Mathf.FloorToInt(at.z / Size), round);
						things.Add(new Thing { Kind = kind, Piece = Design.Landmark, Mark = mark, At = at, High = room, Wide = wide, Way = Toward(at), Seed = random.Range(0, 99999) });
						return;
					}
				}
			}
			// Nowhere free: over the middle place, if it can hang.
			if (hangs)
			{
				MarkOver(kind, mark, sites.Middle, random);
			}
		}

		/// <summary>Hangs the landmark over the place that is nearest to where it was wanted.</summary>
		private void MarkOver(WorkKind kind, AreaMark mark, Vector3 near, DungeonRandom random)
		{
			Cell best = default;
			float least = float.MaxValue;
			foreach (Cell deck in sites.Decks)
			{
				float far = (plan.Stand(deck) - near).sqrMagnitude;
				if (far < least && Surface.Roof(deck.X, deck.Z) - deck.Y >= 4)
				{
					least = far;
					best = deck;
				}
			}
			if (least < float.MaxValue)
			{
				Vector3 at = DungeonPlan.World(best) + Vector3.up * 6f;
				LandmarkAt = at;
				LandmarkHigh = RoofOver(at) - at.y - 2f;
				things.Add(new Thing { Kind = kind, Piece = Design.Landmark, Mark = mark, At = at, High = RoofOver(at) - at.y - 2f, Wide = 4.6f, Way = Toward(at), Seed = random.Range(0, 99999) });
			}
		}

		/// <summary>Puts a piece somewhere, for a game's own furnishing (<see cref="DungeonAddOn.Furnish"/>).</summary>
		/// <param name="landmark">Whether it is what one sees first there.</param>
		public void Put(AreaPiece piece, Vector3 at, float high, float wide, Vector3 way, int seed, bool landmark)
		{
			if (landmark)
			{
				LandmarkAt = at;
				LandmarkHigh = high;
			}
			things.Add(new Thing { Kind = WorkKind.Piece, Piece = piece, At = at, High = high, Wide = wide, Way = way, Seed = seed });
		}

		/// <summary>The landmark of a boss's room: in the alcove behind him, with a fire on each side of it, or over his head where there is none.</summary>
		private void MarkRoom(WorkKind kind, AreaMark mark, bool hangs, DungeonRandom random)
		{
			var shelf = new Dictionary<(int X, int Z), int>();
			for (int z = Surface.FromZ; z < Surface.FromZ + Surface.CountZ; z++)
			{
				for (int x = Surface.FromX; x < Surface.FromX + Surface.CountX; x++)
				{
					int y = Surface.Bottom;
					while (y <= Surface.Roof(x, z) && !sites.Mine(new Cell(x, y, z)))
					{
						y++;
					}
					if (y <= Surface.Bottom || y > Surface.Roof(x, z) || !AreaSurface.IsShelf(plan, new Cell(x, y, z)))
					{
						continue;
					}
					shelf[(x, z)] = y;
				}
			}
			(int minX, int minZ, int maxX, int maxZ) = Largest(shelf);
			int low = -1, high = int.MaxValue;
			for (int z = minZ; z <= maxZ; z++)
			{
				for (int x = minX; x <= maxX; x++)
				{
					low = Math.Max(low, shelf[(x, z)]);
					high = Math.Min(high, Surface.Roof(x, z));
				}
			}
			Vector3 seat = Seat();
			// Lamps round the place one fights in, low enough to see each other by.
			for (int k = 0; k < 4; k++)
			{
				Vector3 lamp = seat + new Vector3((k & 1) == 0 ? -7.5f : 7.5f, 0f, k < 2 ? -7.5f : 7.5f);
				float under = RoofOver(lamp) - seat.y;
				if (under > 9f)
				{
					things.Add(new Thing { Kind = WorkKind.Lamps, At = new Vector3(lamp.x, RoofOver(lamp), lamp.z), Way = Vector3.down, High = under - 6f, Wide = 1.4f, Seed = random.Range(0, 99999) });
				}
			}
			if (maxX < 0)
			{
				if (hangs)
				{
					MarkOver(kind, mark, seat, random);
				}
				return;
			}
			Vector3 at = new Vector3((minX + maxX + 1) * 0.5f * Size, low * Storey, (minZ + maxZ + 1) * 0.5f * Size), way = seat - at;
			way = Mathf.Abs(way.x) > Mathf.Abs(way.z) ? new Vector3(Mathf.Sign(way.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(way.z));
			bool alongX = way.z != 0f;
			float across = (alongX ? maxX - minX + 1 : maxZ - minZ + 1) * Size, deep = (alongX ? maxZ - minZ + 1 : maxX - minX + 1) * Size, room = (high - low + 1) * Storey - 1.6f;
			LandmarkAt = at;
			LandmarkHigh = room;
			things.Add(new Thing { Kind = kind, Piece = Design.Landmark, Mark = mark, At = at, High = room, Wide = Mathf.Min(across, deep + 2f) * 0.44f, Way = way, Seed = random.Range(0, 99999) });
			Vector3 side = new Vector3(-way.z, 0f, way.x);
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 bowl = at + way * (deep * 0.5f - 0.9f) + side * (k * (across * 0.5f - 1f));
				cornered.Add(bowl);
				things.Add(new Thing { Kind = WorkKind.Bowls, At = bowl, Way = way, High = 1.3f, Wide = 1.3f, Seed = random.Range(0, 99999) });
			}
		}

		/// <summary>The largest oblong that is shelf all over, the squarest of equal ones; its far corner is -1 where there is no shelf.</summary>
		private static (int MinX, int MinZ, int MaxX, int MaxZ) Largest(Dictionary<(int X, int Z), int> shelf)
		{
			(int, int, int, int) best = (0, 0, -1, -1);
			int most = 0;
			// Every shelf cell is tried as the near corner, and from there each depth with the breadth that is left for it.
			foreach ((int x, int z) in shelf.Keys)
			{
				int broad = int.MaxValue;
				for (int deep = 1; shelf.ContainsKey((x, z + deep - 1)); deep++)
				{
					int along = 1;
					while (along < broad && shelf.ContainsKey((x + along, z + deep - 1)))
					{
						along++;
					}
					broad = along;
					int worth = broad * deep * 1000 + Math.Min(broad, deep);
					var here = (x, z, x + broad - 1, z + deep - 1);
					if (worth > most || worth == most && here.CompareTo(best) < 0)
					{
						most = worth;
						best = here;
					}
				}
			}
			return best;
		}

		/// <summary>Where the one who waits in a room stands.</summary>
		private Vector3 Seat()
		{
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				if (mark.Space == Surface.Space.Id && mark.Kind == RoomMarkKind.Boss)
				{
					return plan.Stand(mark.Cell);
				}
			}
			return sites.Middle;
		}

		/// <summary>From a place towards the way in, along the ground: whatever has a face turns it there.</summary>
		private Vector3 Toward(Vector3 at)
		{
			Vector3 to = sites.Middle;
			int highest = -1;
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				if (wall.Door && wall.Walk && wall.Low > highest)
				{
					highest = wall.Low;
					to = new Vector3((wall.X + 0.5f) * Size, 0f, (wall.Z + 0.5f) * Size);
				}
			}
			to -= at;
			to.y = 0f;
			return to.sqrMagnitude > 1f ? to.normalized : Vector3.forward;
		}

		/// <summary>Whether a kind grows here: things come in groves, with bare places between them.</summary>
		private bool Grove(float x, float z, float much, int kind, float every = 0.09f)
		{
			return SculptNoise.Flat(x * every + 3f, z * every + 8f, salt + kind * 13) < 0.22f + 0.5f * much;
		}

		private void Place(AreaWork work, DungeonRandom random)
		{
			switch (work.Kind)
			{
				case WorkKind.Columns:
				case WorkKind.Fans:
				case WorkKind.Fronts:
				case WorkKind.Arcades:
				case WorkKind.Shelves:
				case WorkKind.Wheels:
				case WorkKind.Banners:
					OnWalls(work, random);
					break;
				case WorkKind.Teeth:
				case WorkKind.Strands:
				case WorkKind.Roots:
				case WorkKind.Drapes:
					Hanging(work, random);
					break;
				case WorkKind.Crystals:
				case WorkKind.Fungi:
					Growing(work, random);
					break;
				case WorkKind.Boulders:
				case WorkKind.Obelisks:
				case WorkKind.Bowls:
				case WorkKind.Slabs:
				case WorkKind.Candles:
				case WorkKind.Urns:
				case WorkKind.Statues:
				case WorkKind.Weapons:
				case WorkKind.Books:
				case WorkKind.Gold:
				case WorkKind.Tombs:
					OnCorners(work, random);
					break;
				case WorkKind.Chains:
				case WorkKind.Lamps:
				case WorkKind.Cages:
					OnChains(work, random);
					break;
				case WorkKind.Rubble:
				case WorkKind.Tufts:
				case WorkKind.Bones:
					Strewn(work, random);
					break;
				case WorkKind.Falls:
					Falling(work, random);
					break;
				case WorkKind.Beams:
					Beaming(work, random);
					break;
				case WorkKind.Piece:
					Pieces(work, random);
					break;
				default:
					Free(work, random);
					break;
			}
		}

		private void OnWalls(in AreaWork work, DungeonRandom random)
		{
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				int high = wall.High - wall.Low + 1;
				float x = (wall.X + 0.5f + Sides.X[wall.Side] * 0.5f) * Size, z = (wall.Z + 0.5f + Sides.Z[wall.Side] * 0.5f) * Size;
				bool good;
				switch (work.Kind)
				{
					case WorkKind.Columns:
						good = (high >= 2 || !wall.Walk) && Grove(x, z, work.Much, 1);
						break;
					case WorkKind.Fans:
						good = high >= 2 && Grove(x, z, work.Much, 2, 0.16f) && random.Chance(0.7f);
						break;
					case WorkKind.Wheels:
						good = high >= 3 && !wall.Door && random.Chance(0.10f * work.Much);
						break;
					case WorkKind.Banners:
						good = high >= 2 && !wall.Foot && random.Chance(0.2f * work.Much);
						break;
					case WorkKind.Shelves:
						good = !(wall.Walk && wall.Door) && Grove(x, z, work.Much + 0.35f, 3, 0.05f);
						break;
					default:
						// Whole streets of it, and gaps where it fell.
						good = Grove(x, z, work.Much + 0.3f, 4, 0.06f);
						break;
				}
				if (good)
				{
					things.Add(new Thing { Kind = work.Kind, OnWall = true, Wall = wall, At = new Vector3(x, wall.Low * Storey, z), Way = -Sides.Out(wall.Side), High = high * Storey, Wide = work.Size, Seed = random.Range(0, 99999) });
				}
			}
		}

		private void Hanging(in AreaWork work, DungeonRandom random)
		{
			float share = work.Kind == WorkKind.Teeth ? 0.55f : work.Kind == WorkKind.Strands ? 0.3f : 0.12f;
			bool grove = work.Kind != WorkKind.Drapes;
			foreach (AreaSites.Head head in sites.Heads)
			{
				float x = (head.X + random.Range(0.15f, 0.85f)) * Size, z = (head.Z + random.Range(0.15f, 0.85f)) * Size;
				if (head.Clear < 2 || head.Built || UnderCap(x, z) || !random.Chance(share * work.Much) || grove && !Grove(x, z, work.Much, 10 + (int)work.Kind, 0.11f))
				{
					continue;
				}
				float room = head.Clear * Storey - 3.6f, high = work.Kind == WorkKind.Teeth ? random.Range(1.6f, 3.5f) + random.Value() * random.Value() * 11f * work.Size : room * random.Range(0.35f, 1f);
				things.Add(new Thing { Kind = work.Kind, At = new Vector3(x, (head.Storey + 1) * Storey, z), Way = Vector3.down, High = Mathf.Min(room, high), Wide = work.Size, Seed = random.Range(0, 99999) });
			}
			foreach (Cell isle in sites.Isles)
			{
				int clear = 0;
				for (Cell c = isle.Up(-1); sites.Mine(c) && plan[c].Use == CellUse.Air; c = c.Up(-1))
				{
					clear++;
				}
				if (clear < 2 || !random.Chance(share * 0.9f * work.Much))
				{
					continue;
				}
				float x = (isle.X + random.Range(0.2f, 0.8f)) * Size, z = (isle.Z + random.Range(0.2f, 0.8f)) * Size, room = clear * Storey - Design.Surface - 2.5f;
				things.Add(new Thing { Kind = work.Kind, At = new Vector3(x, isle.Y * Storey - 0.7f, z), Way = Vector3.down, High = Mathf.Min(room, random.Range(2f, 4f) + random.Value() * 6f * work.Size), Wide = work.Size * 0.8f, Seed = random.Range(0, 99999) });
			}
		}

		private void Growing(in AreaWork work, DungeonRandom random)
		{
			// At the foot of cliffs, where one walks and where one does not.
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				if (wall.Door && wall.Walk || !random.Chance((wall.Walk ? 0.16f : 0.12f) * work.Much))
				{
					continue;
				}
				Vector3 out_ = Sides.Out(wall.Side), foot = new Vector3((wall.X + 0.5f) * Size, wall.Low * Storey, (wall.Z + 0.5f) * Size) + out_ * 1.55f + Sides.Right(wall.Side) * random.Range(-1.6f, 1.6f);
				bool grown = work.Kind == WorkKind.Fungi;
				if (grown && !wall.Walk)
				{
					continue;
				}
				if (!wall.Walk && !wall.Foot)
				{
					foot.y += random.Range(0.4f, 0.9f) * (wall.High - wall.Low + 1) * Storey;
				}
				things.Add(new Thing { Kind = work.Kind, At = foot, Way = wall.Walk || wall.Foot ? (Vector3.up * 1.5f - out_).normalized : (Vector3.up * random.Range(-0.4f, 0.7f) - out_).normalized, High = (wall.Walk ? random.Range(1.4f, 3.2f) : random.Range(2.5f, 6.5f)) * work.Size, Wide = work.Size, Seed = random.Range(0, 99999) });
			}
			// Large ones out of the depth, and out of the roof.
			int large = Design.IsRoom ? 0 : Mathf.RoundToInt(sites.Heads.Count * 0.012f * work.Much);
			for (int i = 0; i < large; i++)
			{
				Vector3 near = sites.Middle + new Vector3(random.Range(-60f, 60f), 0f, random.Range(-60f, 60f));
				if (sites.Take(2, 0, near, random, 10f, out Vector3 at, out int free))
				{
					things.Add(new Thing { Kind = work.Kind, At = at, Way = new Vector3(random.Range(-0.25f, 0.25f), 1f, random.Range(-0.25f, 0.25f)).normalized, High = Mathf.Min(free * Storey - 4f, random.Range(6f, 13f) * work.Size), Wide = work.Size * 1.6f, Seed = random.Range(0, 99999) });
				}
			}
			if (work.Kind != WorkKind.Crystals)
			{
				return;
			}
			foreach (AreaSites.Head head in sites.Heads)
			{
				if (head.Clear >= 3 && !head.Built && random.Chance(0.035f * work.Much))
				{
					things.Add(new Thing { Kind = work.Kind, At = new Vector3((head.X + 0.5f) * Size, (head.Storey + 1) * Storey - 0.8f, (head.Z + 0.5f) * Size), Way = Vector3.down, High = random.Range(3f, 7f) * work.Size, Wide = work.Size * 1.3f, Seed = random.Range(0, 99999) });
				}
			}
		}

		/// <summary>On the walks themselves, small enough to be walked over.</summary>
		private void Strewn(in AreaWork work, DungeonRandom random)
		{
			foreach (Cell deck in sites.Decks)
			{
				float x = (deck.X + 0.5f) * Size, z = (deck.Z + 0.5f) * Size;
				float grows = SculptNoise.Flat(x * 0.13f + 3f, z * 0.13f + 8f, salt + (int)work.Kind * 13);
				bool good = work.Kind == WorkKind.Rubble || (work.Kind == WorkKind.Tufts ? grows < 0.3f + 0.45f * work.Much : random.Chance(0.09f * work.Much));
				if (good)
				{
					Vector3 at = DungeonPlan.World(deck) + Vector3.up * (plan[deck].Rise * DungeonPlan.Quarter);
					things.Add(new Thing { Kind = work.Kind, At = at, Way = Vector3.up, High = work.Much * (work.Kind == WorkKind.Tufts ? Mathf.Clamp(1.5f - grows * 1.6f, 0.35f, 1.4f) : 0.4f + 1.2f * grows), Wide = work.Size, Seed = random.Range(0, 99999) });
				}
			}
		}

		/// <summary>As many cells one can walk on are furnished as thickly as a design asks for; more of them share the same number of things.</summary>
		private const float MostDecks = 2000f;

		/// <summary>A great building brings walls, doors and furniture of its own, so less is strewn about it.</summary>
		private float Thinned => Mathf.Min(1f, (Building == MonumentKind.None ? MostDecks : MostDecks * 0.42f) / Mathf.Max(1f, sites.Decks.Count));

		private void OnCorners(in AreaWork work, DungeonRandom random)
		{
			float share, apart;
			switch (work.Kind)
			{
				case WorkKind.Boulders: share = 0.3f; apart = 9f; break;
				case WorkKind.Obelisks: share = 0.16f; apart = 80f; break;
				case WorkKind.Slabs: share = 0.12f; apart = 24f; break;
				case WorkKind.Candles: share = 0.10f; apart = 70f; break;
				case WorkKind.Urns:
				case WorkKind.Books:
				case WorkKind.Weapons: share = 0.12f; apart = 20f; break;
				case WorkKind.Gold: share = 0.2f; apart = 12f; break;
				case WorkKind.Statues: share = 0.07f; apart = 130f; break;
				case WorkKind.Tombs: share = 0.12f; apart = 60f; break;
				default: share = 0.09f; apart = 80f; break;
			}
			// Where walks lie over walks, as in a labyrinth, there would be too much for a server to hold and too many fires to light.
			share *= Thinned;
			var last = new List<Vector3>();
			foreach (Cell deck in sites.Decks)
			{
				for (int corner = 0; corner < 4; corner++)
				{
					if (!random.Chance(share * work.Much * (sites.Rim(deck, corner) == (work.Kind != WorkKind.Tombs && work.Kind != WorkKind.Books) ? 1.7f : 0.5f)) || !sites.Corner(deck, corner, out Vector3 at, out Vector3 out_))
					{
						continue;
					}
					bool close = false;
					foreach (Vector3 other in last)
					{
						close |= (other - at).sqrMagnitude < apart;
					}
					foreach (Vector3 other in cornered)
					{
						close |= (other - at).sqrMagnitude < CornerApart * CornerApart;
					}
					if (close)
					{
						continue;
					}
					last.Add(at);
					cornered.Add(at);
					things.Add(new Thing { Kind = work.Kind, At = at, Way = out_, High = work.Size, Wide = work.Size, Seed = random.Range(0, 99999) });
				}
			}
		}

		private void OnChains(in AreaWork work, DungeonRandom random)
		{
			var last = new List<Vector3>();
			foreach (AreaSites.Head head in sites.Heads)
			{
				int under = head.Storey - head.Clear;
				var foot = new Cell(head.X, under, head.Z);
				bool deck = sites.Mine(foot) && DungeonPlan.IsFloor(plan[foot].Use);
				bool chain = work.Kind == WorkKind.Chains;
				// In a building hang its own candles, and nothing hangs from the cavern's roof in front of one.
				if (Building != MonumentKind.None && (plan[foot].Made || head.Clear > 8))
				{
					continue;
				}
				// Chains hold the isles up by their rims; lamps hang anywhere over the walks and beside them.
				if (head.Clear < 3 || head.Built && (chain || head.Clear > 5) || UnderCap((head.X + 0.5f) * Size, (head.Z + 0.5f) * Size) || !random.Chance((chain ? deck ? 0.3f : 0.03f : deck ? 0.16f : 0.05f) * work.Much))
				{
					continue;
				}
				Vector3 at = new Vector3((head.X + 0.5f) * Size, (head.Storey + 1) * Storey, (head.Z + 0.5f) * Size), down = at;
				float high;
				if (chain && deck)
				{
					if (!sites.Corner(foot, random.Range(0, 3), out down, out Vector3 _))
					{
						continue;
					}
					at = new Vector3(down.x, at.y, down.z);
					high = at.y - down.y;
				}
				else
				{
					high = chain ? random.Range(0.3f, 0.7f) * head.Clear * Storey : head.Clear * Storey - random.Range(3.4f, 6f);
				}
				bool close = false;
				foreach (Vector3 other in last)
				{
					close |= new Vector2(other.x - at.x, other.z - at.z).sqrMagnitude < (chain ? 60f : 130f);
				}
				if (close || high < 3f)
				{
					continue;
				}
				last.Add(at);
				things.Add(new Thing { Kind = work.Kind, At = at, Way = Vector3.down, High = high, Wide = work.Size, Seed = random.Range(0, 99999) });
			}
		}

		private void Falling(in AreaWork work, DungeonRandom random)
		{
			var able = new List<AreaSites.Wall>();
			foreach (AreaSites.Wall wall in sites.Walls)
			{
				if (wall.Foot && !wall.Walk && wall.High - wall.Low >= 2 && Level(wall))
				{
					able.Add(wall);
				}
			}
			random.Shuffle(able);
			int wanted = Mathf.Max(1, Mathf.RoundToInt(able.Count * 0.06f * work.Much));
			var last = new List<Vector3>();
			foreach (AreaSites.Wall wall in able)
			{
				if (wanted <= 0)
				{
					break;
				}
				Vector3 at = new Vector3((wall.X + 0.5f + Sides.X[wall.Side] * 0.5f) * Size, 0f, (wall.Z + 0.5f + Sides.Z[wall.Side] * 0.5f) * Size);
				bool close = false;
				foreach (Vector3 other in last)
				{
					close |= (other - at).sqrMagnitude < 170f;
				}
				if (close)
				{
					continue;
				}
				last.Add(at);
				wanted--;
				int storeys = wall.High - wall.Low + 1;
				float high = (random.Range(0.55f, 0.95f) * storeys) * Storey - Design.Surface;
				at.y = Bottom + high;
				things.Add(new Thing { Kind = WorkKind.Falls, OnWall = true, Wall = wall, At = at, Way = -Sides.Out(wall.Side), High = high + 0.4f, Wide = random.Range(1.6f, 3.6f) * work.Size, Seed = random.Range(0, 99999) });
			}
		}

		/// <summary>Whether nothing stands before a cliff's foot, so that what falls there falls free.</summary>
		private bool Level(in AreaSites.Wall wall) => sites.Free(wall.X - Sides.X[wall.Side], wall.Z - Sides.Z[wall.Side]) >= 2;

		/// <summary>The most shafts of daylight round a building.</summary>
		private const int MostShafts = 4;

		private void Beaming(in AreaWork work, DungeonRandom random)
		{
			int wanted = Mathf.Max(1, Mathf.RoundToInt(sites.Heads.Count * 0.008f * work.Much));
			float apart = 260f;
			if (Building != MonumentKind.None)
			{
				// One sees a building by a few of them, and not at all behind many.
				wanted = Mathf.Min(wanted, MostShafts);
				apart = 2400f;
			}
			var last = new List<Vector3>();
			for (int i = 0; i < wanted * 6 && last.Count < wanted && sites.Heads.Count > 0; i++)
			{
				AreaSites.Head head = random.Pick(sites.Heads);
				var at = new Vector3((head.X + 0.5f) * Size, (head.Storey + 1) * Storey - 0.5f, (head.Z + 0.5f) * Size);
				bool close = head.Clear < 4 || head.Storey != Surface.Roof(head.X, head.Z);
				foreach (Vector3 other in last)
				{
					close |= new Vector2(other.x - at.x, other.z - at.z).sqrMagnitude < apart;
				}
				if (close)
				{
					continue;
				}
				last.Add(at);
				// The higher the roof, the more of it has fallen in, where it is even enough all round.
				bool even = true;
				for (int k = 0; k < 9; k++)
				{
					even &= Surface.Roof(head.X + k % 3 - 1, head.Z + k / 3 - 1) == head.Storey;
				}
				float wide = random.Range(1.2f, 2.8f) * work.Size * (even ? 1f + Mathf.Min(1.6f, head.Clear * 0.06f) : 1f);
				if (Building != MonumentKind.None)
				{
					// The roof has come down there: a great hole, not a chink.
					wide = Mathf.Max(wide, random.Range(3.6f, 5.2f));
				}
				things.Add(new Thing { Kind = WorkKind.Beams, At = at, Way = new Vector3(0.16f, -1f, 0.1f).normalized, High = head.Clear * Storey, Wide = wide, Seed = random.Range(0, 99999) });
			}
		}

		private void Free(in AreaWork work, DungeonRandom random)
		{
			float area = sites.Heads.Count;
			int wanted, storeys = 3, round = 0;
			switch (work.Kind)
			{
				case WorkKind.Spires: wanted = Mathf.RoundToInt(area * 0.045f * work.Much); storeys = 2; break;
				case WorkKind.Adrift: wanted = Mathf.RoundToInt(area * 0.09f * work.Much); storeys = 2; break;
				case WorkKind.Giants: wanted = Mathf.RoundToInt(area * 0.022f * work.Much); storeys = 4; break;
				case WorkKind.Kings: wanted = Mathf.RoundToInt(area * 0.011f * work.Much); storeys = 4; round = 1; break;
				case WorkKind.Ribs: wanted = Mathf.Max(1, Mathf.RoundToInt(area * 0.005f * work.Much)); storeys = 3; round = 1; break;
				default: wanted = Mathf.Max(1, Mathf.RoundToInt(area * 0.008f * work.Much)); storeys = 3; round = 1; break;
			}
			bool stands = Dry && work.Kind == WorkKind.Spires;
			for (int i = 0; i < wanted; i++)
			{
				Vector3 near = sites.Middle + new Vector3(random.Range(-0.5f, 0.5f) * Surface.CountX * Size, 0f, random.Range(-0.5f, 0.5f) * Surface.CountZ * Size);
				if (!sites.Take(storeys, round, near, random, 12f, out Vector3 at, out int high, stands) && (round == 0 || !sites.Take(storeys, 0, near, random, 12f, out at, out high, stands)))
				{
					continue;
				}
				at.y = Bottom;
				float room = high * Storey - Design.Surface;
				bool roof = Surface.Roof(Mathf.FloorToInt(at.x / Size), Mathf.FloorToInt(at.z / Size)) - Surface.Bottom + 1 <= high;
				var thing = new Thing { Kind = work.Kind, At = at, Way = Toward(at), High = room, Wide = work.Size, Seed = random.Range(0, 99999) };
				switch (work.Kind)
				{
					case WorkKind.Spires:
						thing.High = Mathf.Min(room - 3.5f, random.Range(2.5f, 6f) + random.Value() * random.Value() * 16f * work.Size);
						break;
					case WorkKind.Adrift:
						thing.At.y += random.Range(0.25f, 0.85f) * room;
						thing.High = random.Range(0.8f, 1.9f) * work.Size;
						break;
					case WorkKind.Giants:
						thing.High = roof && random.Chance(0.72f) ? room + 0.5f : Mathf.Min(room - 4f, random.Range(0.35f, 0.8f) * room);
						break;
					case WorkKind.Kings:
						thing.High = Mathf.Min(room - 1.5f, random.Range(17f, 24f) * work.Size);
						break;
					case WorkKind.Hoops:
						thing.At.y += random.Range(0.4f, 0.75f) * room;
						thing.High = random.Range(3f, 5.5f) * work.Size;
						break;
				}
				things.Add(thing);
			}
		}

		/// <summary>How many of the windows of a building give light, at the least where it has them.</summary>
		private const int MostPanes = 110;

		// ── Their light ───────────────────────────────────────────────

		/// <summary>The light of what shines here, as far as there may be more lights.</summary>
		public void Glows(List<DungeonFlame> into)
		{
			// More of them the more there is to light.
			int left = Mathf.Clamp(sites.Heads.Count * (Surface.Top - Surface.Bottom + 1) / 90, 90, 260), windows = 0;
			Color own = Magic;
			void Add(Vector3 at, Color colour, float reach, bool lamp = false)
			{
				var c = new Cell(Mathf.FloorToInt(at.x / Size), Mathf.FloorToInt(at.y / Storey), Mathf.FloorToInt(at.z / Size));
				if (left <= 0 || !sites.Mine(c))
				{
					return;
				}
				left--;
				into.Add(new DungeonFlame { Space = Surface.Space.Id, Glow = true, Lamp = lamp, Standing = true, Colour = colour, Reach = reach, Position = at });
			}
			// What falls gives light all the way down.
			void Down(Vector3 from, float high, Color colour)
			{
				for (float at = 3f; at < high; at += 8f)
				{
					Add(from + Vector3.down * at, colour, 30f);
				}
			}
			foreach (Thing thing in things)
			{
				if (thing.Mark != AreaMark.None)
				{
					if (thing.Mark == AreaMark.Column)
					{
						Color pours = FallColour(FallOf(Design));
						if (pours.maxColorComponent > 0.3f)
						{
							Down(thing.At + Vector3.up * thing.High, thing.High, pours * 1.5f);
						}
					}
					else if (thing.Mark == AreaMark.Anvil)
					{
						// The iron on it is white hot: it lights the smith's side of the hall and the roof over it.
						float size = AnvilSize(thing.High, thing.Wide);
						Vector3 iron = thing.At + Vector3.up * (size * 1.75f);
						Add(iron + thing.Way * (size * 0.6f), HotIron, 34f);
						Add(iron - thing.Way * (size * 0.6f), HotIron, 28f);
					}
					else if (Shines(thing.Mark))
					{
						Add(thing.At + Vector3.up * (thing.High * 0.5f), own * 1.5f, 30f);
						Add(thing.At + Vector3.up * (thing.High * 0.5f) + thing.Way * thing.Wide, own * 1.2f, 26f);
					}
					continue;
				}
				switch (thing.Kind)
				{
					case WorkKind.Crystals:
						if (thing.High > 2.2f)
						{
							Add(thing.At + thing.Way * Mathf.Min(thing.High + 0.6f, 5f), own * 0.8f, 7f + thing.High * 1.4f, true);
						}
						break;
					case WorkKind.Fungi:
						if ((thing.Seed & 1) == 0)
						{
							Add(thing.At + Vector3.up * Mathf.Max(0.8f, thing.High * 0.55f) - thing.Way * 0.2f, own * 0.7f, 9f + thing.High);
						}
						break;
					case WorkKind.Bowls:
						into.Add(new DungeonFlame { Space = Surface.Space.Id, Standing = true, Colour = LampLight, Reach = 27f, Position = thing.At + Vector3.up * 1.15f });
						break;
					case WorkKind.Candles:
						Add(thing.At + Vector3.up * 1.1f, LampLight, 10f, true);
						break;
					case WorkKind.Lamps:
						Add(thing.At + Vector3.down * (thing.High + 0.4f), LampLight * 1.1f, 26f, true);
						break;
					case WorkKind.Falls:
						Color falls = FallColour(FallOf(Design));
						if (falls.maxColorComponent > 0.3f)
						{
							Down(thing.At + thing.Way * 3.4f, thing.High, falls * 0.85f);
						}
						break;
					case WorkKind.Beams:
						Color day = Design.Air.Over * (1f / Mathf.Max(0.01f, Design.Air.Over.maxColorComponent));
						Add(thing.At + thing.Way * (thing.High * 0.84f), day * 1.25f, 24f);
						Add(thing.At + thing.Way * (thing.High * 0.3f), day * 0.8f, 20f);
						break;
					case WorkKind.Hoops:
						Add(thing.At, own * 0.8f, 16f);
						break;
					case WorkKind.Piece when thing.Piece == AreaPieces.LitWindow || thing.Piece == AreaPieces.Oriel:
						windows++;
						break;
					case WorkKind.Piece:
						thing.Piece.Light?.Invoke(new PieceSpot(thing.At, thing.To, thing.Way, thing.High, thing.Wide, thing.Seed, thing.Wall), this, (at, colour, reach) => Add(at, colour, reach, true));
						break;
				}
			}
			// Behind the panes somebody has a fire: it lies on the wall round some of them, as many as there may be.
			left = Mathf.Max(left, Mathf.Min(windows, MostPanes));
			int every = left > 0 ? Mathf.Max(1, (windows + left - 1) / left) : 0, count = 0;
			for (int i = 0; i < things.Count && every > 0 && windows > 0; i++)
			{
				Thing thing = things[i];
				if (thing.Kind != WorkKind.Piece || thing.Piece != AreaPieces.LitWindow && thing.Piece != AreaPieces.Oriel || AreaPieces.Dark(thing.Seed) || count++ % every != 0)
				{
					continue;
				}
				Add(thing.At + thing.Way * 2.1f + Vector3.up * 2.2f, LampLight * 0.8f, 11f, true);
			}
		}

		/// <summary>
		/// All that gives light through the whole of the area (<see cref="AreaWash"/>): where, how much of the light over what lies
		/// below or of the full day it gives to its cell, and whether it is the day.
		/// </summary>
		internal void Shines(Action<Vector3, float, bool> into)
		{
			bool bright = FallColour(FallOf(Design)).maxColorComponent > 0.3f;
			void Down(Vector3 from, float high, float much)
			{
				for (float at = 1f; at < high && bright; at += Storey)
				{
					into(from + Vector3.down * at, much, false);
				}
			}
			foreach (Thing thing in things)
			{
				if (thing.Mark == AreaMark.Column)
				{
					Down(thing.At + Vector3.up * thing.High, thing.High, 0.5f);
				}
				else if (thing.Mark == AreaMark.None && thing.Kind == WorkKind.Falls)
				{
					Down(thing.At + thing.Way * 3f, thing.High, 0.09f * thing.Wide);
				}
				else if (thing.Mark == AreaMark.None && thing.Kind == WorkKind.Beams)
				{
					// Through a great hole the day comes from much of the sky, and falls aslant into every corner.
					int round = Building != MonumentKind.None ? 4 : 0;
					for (int z = -round; z <= round; z++)
					{
						for (int x = -round; x <= round; x++)
						{
							into(thing.At + new Vector3(x * Size, 0f, z * Size), 0.9f * thing.Wide * thing.Wide, true);
						}
					}
				}
			}
		}

		private static readonly Color LampLight = new Color(1f, 0.62f, 0.28f), HotIron = new Color(1.9f, 0.78f, 0.2f);

		/// <summary>How large the anvil of a forge stands in the room it has.</summary>
		private static float AnvilSize(float high, float wide) => Mathf.Min(wide * 0.8f, high * 0.3f);

		private static bool Shines(AreaMark mark) => mark == AreaMark.Crystal || mark == AreaMark.Orb || mark == AreaMark.Column || mark == AreaMark.Portal || mark == AreaMark.Hourglass || mark == AreaMark.Tree;

		/// <summary>What the falls of a design are of.</summary>
		public static FallKind FallOf(AreaDesign design)
		{
			if (design.Fall != FallKind.Own)
			{
				return design.Fall;
			}
			switch (design.Below)
			{
				case AreaBelow.Lava: return FallKind.Lava;
				case AreaBelow.Spirit: return FallKind.Magic;
				case AreaBelow.Blight: return FallKind.Rot;
				case AreaBelow.Abyss: return FallKind.Mist;
				default: return FallKind.Water;
			}
		}

		private Color FallColour(FallKind kind)
		{
			switch (kind)
			{
				case FallKind.Lava: return new Color(1.25f, 0.42f, 0.09f);
				case FallKind.Magic:
				case FallKind.Rot: return Design.Air.Under;
				default: return Color.black;
			}
		}
	}
}
