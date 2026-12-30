using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Makes a dungeon plan from settings and a seed. The way to the boss is laid first, room by room and stretch by
	/// stretch: each stretch ends at a key, and the key's door leads on to the next. Side rooms, loops, ways back, broken
	/// floors, hidden rooms, traps and views are added to it after, and only where they cannot spoil it.
	/// </summary>
	/// <remarks>
	/// With room presets it follows one of its style's flows (<see cref="DungeonFlow"/>); without them, or when no flow finds
	/// room, it lays plain halls along corridors.
	/// </remarks>
	public static class DungeonGenerator
	{
		private const int Attempts = 60;
		/// <summary>How many playable dungeons are looked at, at the most, for one that has everything its mix asks for.</summary>
		private const int MixChoices = 12;
		/// <summary>The same for dungeons made of room presets; from the second number on their stretches are plain ones.</summary>
		private const int FlowAttempts = 24, FlowPlain = 14, FlowChoices = 5;
		/// <summary>After how many dungeons that came to nothing the great areas are laid anew.</summary>
		private const int SameAreas = 5;

		/// <summary>Whether a plan can be played. A lift is only ever a second way: one that is in the way of something goes, and not the dungeon.</summary>
		private static DungeonReport Checked(DungeonPlan plan)
		{
			// What moves needs its ends as they were laid.
			plan.Movers.RemoveAll(mover => !DungeonMovers.Works(plan, mover, out _));
			DungeonReport report = DungeonValidator.Check(plan);
			return !report.Ok && plan.Landmarks.RemoveAll(DungeonLifts.Is) > 0 ? DungeonValidator.Check(plan) : report;
		}

		/// <summary>The dungeon for these settings and this seed; always the same one, and always one that can be played.</summary>
		/// <exception cref="InvalidOperationException">No playable dungeon was found, which no tested settings do.</exception>
		public static DungeonPlan Generate(DungeonSettings settings, ulong seed)
		{
			DungeonSettings wanted = (settings ?? new DungeonSettings()).Clamped();
			string last = null;
			DungeonPlan best = null;
			int bestMissing = int.MaxValue, bestLacks = 0, seen = 0;
			RoomShelf shelf = wanted.Presets > 0f ? new RoomShelf(wanted, seed) : null;
			List<DungeonFlow> flows = DungeonFlow.For(wanted.Style);
			int from = (int)(DungeonRandom.Mix(seed, 0x466C6F77) % (ulong)flows.Count);
			int refused = 0;
			for (int attempt = 0; attempt < FlowAttempts && shelf != null && shelf.Any; attempt++)
			{
				if (refused >= SameAreas)
				{
					// It may be the great areas themselves that nothing can be built round.
					shelf.NewAreas();
					refused = 0;
				}
				DungeonSettings s = wanted.Clone();
				if (attempt >= FlowPlain)
				{
					s.RoomScale = Mathf.Min(s.RoomScale, 0.85f);
				}
				var builder = new DungeonBuilder(s, DungeonRandom.Mix(seed, 0x10000 + (ulong)attempt), shelf, flows[(from + attempt / 3) % flows.Count], attempt >= FlowPlain);
				DungeonPlan plan = builder.Build();
				if (plan == null)
				{
					last = builder.Failure;
					refused++;
					continue;
				}
				plan.Seed = seed;
				plan.Settings = wanted;
				DungeonReport report = Checked(plan);
				refused += !report.Ok || builder.Missing >= DungeonBuilder.NoArea ? 1 : 0;
				if (!report.Ok)
				{
					last = report.Errors[0];
					continue;
				}
				int lacks = DungeonAddOn.MissingFrom(plan), missing = builder.Missing + lacks;
				if (missing < bestMissing)
				{
					best = plan;
					bestMissing = missing;
					bestLacks = lacks;
				}
				// A dungeon of great areas without any is none, nor is one without what the game wants in it: rather look on.
				if (bestMissing == 0 || ++seen >= FlowChoices && bestMissing < DungeonBuilder.NoArea && bestLacks == 0)
				{
					return best;
				}
			}
			if (best != null)
			{
				return best;
			}
			for (int attempt = 0; attempt < Attempts; attempt++)
			{
				DungeonSettings s = wanted.Clone();
				if (attempt >= Attempts / 2)
				{
					// Hard wishes for the room there is: ask for smaller rooms, then fewer of them.
					s.RoomScale = Mathf.Min(s.RoomScale, 0.85f);
					s.SideRooms = Mathf.Min(s.SideRooms, 6);
				}
				var builder = new DungeonBuilder(s, DungeonRandom.Mix(seed, (ulong)attempt));
				DungeonPlan plan = builder.Build();
				if (plan == null)
				{
					last = builder.Failure;
					continue;
				}
				plan.Seed = seed;
				plan.Settings = wanted;
				DungeonReport report = Checked(plan);
				if (report.Ok)
				{
					if (builder.Missing < bestMissing)
					{
						best = plan;
						bestMissing = builder.Missing;
					}
					if (bestMissing == 0 || ++seen >= MixChoices)
					{
						return best;
					}
					continue;
				}
				last = report.Errors[0];
			}
			if (best != null)
			{
				return best;
			}
			throw new InvalidOperationException($"No playable dungeon was found for seed {seed}: {last}");
		}
	}

	/// <summary>One try at a dungeon.</summary>
	internal sealed partial class DungeonBuilder
	{
		private readonly DungeonSettings settings;
		private DungeonRandom random;
		private DungeonPlan plan;
		private DungeonRouter router;
		private readonly List<RouteEnd> starts = new List<RouteEnd>(), ends = new List<RouteEnd>();
		private readonly List<DungeonSpace> main = new List<DungeonSpace>();
		private readonly List<(int a, int b)> joins = new List<(int, int)>();
		private DungeonSpace hub;

		public string Failure { get; private set; }

		/// <param name="shelf">The room presets it may be made of; null for plain halls along corridors.</param>
		/// <param name="flow">How it hangs together, when there are presets.</param>
		/// <param name="straight">Whether its stretches are plain ones, whatever the flow says: easier to find room for.</param>
		public DungeonBuilder(DungeonSettings settings, ulong seed, RoomShelf shelf = null, DungeonFlow flow = null, bool straight = false)
		{
			this.settings = settings;
			this.seed = seed;
			this.shelf = shelf;
			this.flow = flow;
			this.straight = straight;
			random = new DungeonRandom(seed);
			ownFloors = settings.Floors;
			AreaHeights();
			MainStretches(DungeonRandom.Mix(seed, 0x4D6978));
			BossSize();
			if (shelf != null)
			{
				// Rooms wall to wall and over one another, each about eight cells square.
				int rooms = settings.MainRooms + settings.SideRooms + settings.SecretRooms / 2 + (int)((float)(settings.MainRooms * settings.Passages)) + 1;
				float ground = (float)((float)((float)(rooms * 78f) * settings.RoomScale) / (float)Mathf.Max(1f, (float)(ownFloors * 0.6f)));
				ground = (float)(ground + (float)(openRooms * 60f));
				foreach (int storeys in areaHeights)
				{
					ground = (float)(ground + AreaGround(settings, storeys));
				}
				if (OwnFights)
				{
					ground = (float)(ground + (float)(260f + (float)(settings.MiniBosses * 90f)));
				}
				int edge = Mathf.Clamp(Mathf.CeilToInt((float)(Mathf.Sqrt(ground) * 1.25f)) + 12, 30, 76 + settings.Areas * 16);
				int high = settings.Floors + 3;
				foreach (int storeys in areaHeights)
				{
					high = Math.Max(high, storeys);
				}
				plan = new DungeonPlan(edge, high, edge);
				router = new DungeonRouter(plan, settings.Floors);
				return;
			}
			// Each step is cut to a float by name: left to itself a runtime may keep more digits, and round up where another rounds down.
			float area = (float)((settings.MainRooms + settings.SideRooms) * 46f);
			area = (float)((float)(area * settings.RoomScale) * settings.RoomScale);
			area = (float)(area / Mathf.Max(1f, settings.Floors * 0.75f)) + openRooms * 150f;
			int side = Mathf.Clamp(Mathf.CeilToInt((float)(Mathf.Sqrt(area) * 1.35f)) + 10, 26, openRooms > 0 ? 92 : 72);
			plan = new DungeonPlan(side, settings.Floors + 3, side);
			router = new DungeonRouter(plan, settings.Floors);
		}

		public DungeonPlan Build()
		{
			if (shelf != null)
			{
				return BuildFlow();
			}
			if (!LayMainWay())
			{
				return null;
			}
			SideRooms();
			UnderRooms();
			Shortcuts();
			Loops();
			SecretRooms();
			Widen();
			Roughen();
			Holes();
			LetGo();
			plan.Resolve();
			Vistas();
			Traps();
			Depths();
			CheckMix();
			CheckBoss();
			Lifts();
			return Crop();
		}

		// ── The main way ──────────────────────────────────────────────

		private bool LayMainWay()
		{
			int count = settings.MainRooms;
			int miniLeft = settings.MiniBosses;
			for (int i = 0; i < count; i++)
			{
				int zone = zoneOf[i];
				bool first = i > 0 && zoneOf[i - 1] != zone;
				bool lastOfZone = i == count - 1 || zoneOf[i + 1] != zone;
				RoomRole role = i == 0 ? RoomRole.Start
					: i == count - 1 ? RoomRole.Boss
					: lastOfZone ? RoomRole.Key
					: i == 1 && count >= 6 ? RoomRole.Hub
					: i == count - 2 && !first ? RoomRole.Rest
					: RoomRole.Normal;
				if (role == RoomRole.Normal && miniLeft > 0 && i * 2 >= count - miniLeft)
				{
					role = RoomRole.MiniBoss;
					miniLeft--;
				}
				bool open = openMain[i];
				KitStretch stretch = stretchOf[i];
				DungeonSpace room;
				do
				{
					room = LayMain(i, role, zone, first, stretch, open);
					if (room == null && open)
					{
						// No room under the sky: under a roof, then.
						room = LayMain(i, role, zone, first, stretch.Indoors, false);
					}
					// Nor for all of a great boss: for as much of it as there is.
				}
				while (room == null && role == RoomRole.Boss && SmallerBoss());
				if (room == null)
				{
					Failure = $"There was no room for main room {i + 1}.";
					return false;
				}
				room.MainIndex = i;
				if (role == RoomRole.Key)
				{
					room.Key = zone;
				}
				if (role == RoomRole.Hub)
				{
					hub = room;
				}
				main.Add(room);
			}
			plan.StartSpace = main[0].Id;
			plan.BossSpace = main[count - 1].Id;
			if (miniLeft > 0)
			{
				// Too short a way for them all: the keys' rooms are guarded instead.
				for (int i = count - 2; i > 0 && miniLeft > 0; i--)
				{
					if (main[i].Role == RoomRole.Key)
					{
						main[i].Role = RoomRole.MiniBoss;
						miniLeft--;
					}
				}
			}
			return true;
		}

		private DungeonSpace LayMain(int i, RoomRole role, int zone, bool first, KitStretch stretch, bool open)
		{
			now = stretch;
			nowOpen = open;
			reuse = i > 0 && looks[main[i - 1].Id].Indoors == stretch.Indoors ? stretch.Indoors : null;
			DungeonSpace room = null;
			for (int retry = 0; retry < 3 && room == null; retry++)
			{
				Shape(role, retry > 0, levels[i], out RoomShape shape, out int sizeX, out int sizeZ, out int height);
				if (i == 0)
				{
					room = PlaceFirst(shape, sizeX, sizeZ, height, levels[i]);
					continue;
				}
				List<DungeonSpace> parents = Parents(i, zone, first, stretch);
				room = Place(role, shape, sizeX, sizeZ, height, levels[i], zone, parents, first ? zone - 1 : -1, true, 90);
			}
			return room;
		}

		private int LevelAt(float p, float phase)
		{
			int top = settings.Floors - 1;
			switch (settings.Direction)
			{
				case DungeonDirection.Up:
					return Mathf.RoundToInt((float)(top * p));
				case DungeonDirection.Down:
					return Mathf.RoundToInt((float)(top * (float)(1f - p)));
				default:
					float t = Mathf.Repeat((float)(p * 2f + phase), 2f);
					return Mathf.RoundToInt((float)(top * (t > 1f ? (float)(2f - t) : t)));
			}
		}

		/// <summary>
		/// The spaces a main room may be reached from, best first. A new stretch's door is in the hub or in an earlier room of
		/// the stretch before, and only when nothing else fits in the room its key lies in.
		/// </summary>
		private List<DungeonSpace> Parents(int index, int zone, bool first, KitStretch stretch)
		{
			var parents = new List<DungeonSpace>();
			if (!first)
			{
				parents.Add(main[index - 1]);
				return parents;
			}
			var others = new List<DungeonSpace>();
			for (int i = 0; i < index - 1; i++)
			{
				if (zoneOf[i] == zone - 1 && main[i].Role != RoomRole.Start)
				{
					others.Add(main[i]);
				}
			}
			random.Shuffle(others);
			if (hub != null && hub.Zone == zone - 1)
			{
				others.Remove(hub);
				others.Insert(0, hub);
			}
			if (mixed && looks[main[index - 1].Id] == stretch)
			{
				// A stretch that goes on is not broken in two for the sake of a door further from its key.
				others.RemoveAll(o => looks[o.Id] != stretch);
			}
			parents.AddRange(others);
			parents.Add(main[index - 1]);
			return parents;
		}

		private void Shape(RoomRole role, bool small, int level, out RoomShape shape, out int sizeX, out int sizeZ, out int height)
		{
			if (nowOpen)
			{
				ShapeOpen(role, small, level, out shape, out sizeX, out sizeZ, out height);
				return;
			}
			shape = RoomShape.Hall;
			height = 1;
			int a, b;
			switch (role)
			{
				case RoomRole.Start:
					a = 3; b = random.Range(3, 4);
					break;
				case RoomRole.Hub:
					a = random.Range(5, 6); b = random.Range(5, 7);
					height = 2;
					shape = settings.Floors > 1 ? RoomShape.Gallery : RoomShape.Hall;
					break;
				case RoomRole.Boss:
					a = random.Range(5, 7); b = random.Range(6, 7);
					height = random.Range(2, 3);
					shape = random.Chance(0.6f) ? RoomShape.Round : RoomShape.Hall;
					break;
				case RoomRole.MiniBoss:
					a = random.Range(4, 5); b = random.Range(4, 5);
					height = random.Chance(0.5f) ? 2 : 1;
					shape = random.Chance(0.4f) ? RoomShape.Round : RoomShape.Hall;
					break;
				case RoomRole.Key:
					a = 3; b = random.Range(3, 4);
					break;
				case RoomRole.Rest:
					a = 2; b = random.Range(2, 3);
					break;
				case RoomRole.Treasure:
					a = 2; b = random.Range(2, 3);
					break;
				case RoomRole.Secret:
					a = random.Range(1, 2); b = 2;
					break;
				default:
					a = random.Range(2, 5); b = random.Range(3, 5);
					float pick = random.Value();
					if (a >= 4 && b >= 4)
					{
						shape = pick < 0.25f ? RoomShape.Corner : pick < 0.45f ? RoomShape.Cross : pick < 0.6f ? RoomShape.Round
							: pick < 0.8f && settings.Floors > 1 ? RoomShape.Gallery : RoomShape.Hall;
					}
					if (shape == RoomShape.Gallery || random.Chance(0.2f) && a * b >= 12)
					{
						height = 2;
					}
					break;
			}
			if (role != RoomRole.Secret && role != RoomRole.Treasure && role != RoomRole.Rest)
			{
				int least = shape == RoomShape.Gallery ? 4 : shape == RoomShape.Hall ? 2 : 4;
				float scale = small ? Mathf.Min(settings.RoomScale, 0.85f) : settings.RoomScale;
				a = Mathf.Clamp(Mathf.RoundToInt((float)(a * scale)), least, 9);
				b = Mathf.Clamp(Mathf.RoundToInt((float)(b * scale)), least, 9);
				if (role == RoomRole.Boss)
				{
					a = Math.Max(a, bossCells);
					b = Math.Max(b, bossCells);
					height = Math.Max(height, bossStoreys);
				}
			}
			if (random.Chance(0.5f))
			{
				(a, b) = (b, a);
			}
			sizeX = a;
			sizeZ = b;
		}

		// ── Placing a room ────────────────────────────────────────────

		private DungeonSpace PlaceFirst(RoomShape shape, int sizeX, int sizeZ, int height, int level)
		{
			// The entrance is on the outer edge of the plot, so the rest of the dungeon lies before it.
			int x = (plan.SizeX - sizeX) / 2 + random.Range(-3, 3), z = random.Range(3, 5) + inland;
			return Carve(RoomRole.Start, shape, x, z, sizeX, sizeZ, height, level, 0, 2);
		}

		private DungeonSpace Place(RoomRole role, RoomShape shape, int sizeX, int sizeZ, int height, int level, int zone,
			List<DungeonSpace> parents, int lockIndex, bool main, int tries)
		{
			for (int t = 0; t < tries; t++)
			{
				DungeonSpace parent = parents[Mathf.Min(parents.Count - 1, t * parents.Count / tries)];
				int y = level;
				if (t * 3 > tries)
				{
					y += random.Range(-1, 1);
				}
				if (y < 0 || y >= settings.Floors)
				{
					continue;
				}
				// Rooms on another floor stand further off, for the stairs to fit between.
				int climb = Math.Abs(y - parent.Level);
				int gap = random.Range(2, 4 + t / 30) + Math.Min(climb, 2) * 2;
				int side = random.Range(0, 3);
				int reach = random.Range(-Math.Max(sizeX, sizeZ), Math.Max(parent.SizeX, parent.SizeZ));
				if (settings.ShortWays > 0f && random.Chance(settings.ShortWays))
				{
					// One cell of corridor, or just enough for the flights, and the rooms face to face.
					gap = climb == 0 ? random.Range(1, 2) : 4 * Math.Min(climb, 2);
					reach = (side & 1) == 0 ? random.Range(1 - sizeX, parent.SizeX - 1) : random.Range(1 - sizeZ, parent.SizeZ - 1);
				}
				int x, z;
				if ((side & 1) == 0)
				{
					x = parent.MinX + reach;
					z = side == 0 ? parent.MinZ + parent.SizeZ + gap : parent.MinZ - gap - sizeZ;
				}
				else
				{
					z = parent.MinZ + reach;
					x = side == 1 ? parent.MinX + parent.SizeX + gap : parent.MinX - gap - sizeX;
				}
				if (!Fits(shape, x, z, sizeX, sizeZ, height, y))
				{
					continue;
				}
				DungeonSpace room = Connect(role, shape, x, z, sizeX, sizeZ, height, y, zone, Sides.Back(side), parent, lockIndex, main);
				if (room == null)
				{
					continue;
				}
				return room;
			}
			return null;
		}

		/// <summary>Carves a room and digs the corridor to it from its parent; nothing is left when no corridor can be dug.</summary>
		private DungeonSpace Connect(RoomRole role, RoomShape shape, int x, int z, int sizeX, int sizeZ, int height, int level, int zone,
			int entrySide, DungeonSpace parent, int lockIndex, bool main)
		{
			DungeonSpace room = Carve(role, shape, x, z, sizeX, sizeZ, height, level, zone, entrySide);
			starts.Clear();
			ends.Clear();
			Ends(parent, starts);
			if (lockIndex < 0 && !main || lockIndex < 0 && random.Chance(0.35f))
			{
				CorridorEnds(parent.Zone, starts);
			}
			Ends(room, ends);
			Route route = router.Find(starts, ends, 26 + Math.Abs(level - parent.Level) * 8);
			if (route == null)
			{
				Uncarve(room);
				return null;
			}
			// A lock is on the door out of the old stretch, or on the door into the new one.
			bool lockAtEnd = lockIndex >= 0 && random.Chance(0.5f);
			DungeonSpace corridor = Dig(route, lockIndex >= 0 && lockAtEnd ? parent.Zone : zone);
			Door(route.Start, lockIndex >= 0 && !lockAtEnd ? EdgeKind.Locked : EdgeKind.Arch, lockIndex);
			Door(route.End, lockAtEnd ? EdgeKind.Locked : EdgeKind.Arch, lockIndex);
			joins.Add((plan[route.Start.Inside].Space, corridor.Id));
			joins.Add((corridor.Id, room.Id));
			return room;
		}

		private bool InMask(RoomShape shape, int x, int z, int sizeX, int sizeZ, int corner)
		{
			switch (shape)
			{
				case RoomShape.Corner:
				{
					int cutX = sizeX / 2, cutZ = sizeZ / 2;
					bool right = (corner & 1) != 0, top = (corner & 2) != 0;
					return !((right ? x >= sizeX - cutX : x < cutX) && (top ? z >= sizeZ - cutZ : z < cutZ));
				}
				case RoomShape.Cross:
				{
					int cutX = Math.Max(1, sizeX / 4), cutZ = Math.Max(1, sizeZ / 4);
					return !((x < cutX || x >= sizeX - cutX) && (z < cutZ || z >= sizeZ - cutZ));
				}
				case RoomShape.Round:
				{
					bool edgeX = x == 0 || x == sizeX - 1, edgeZ = z == 0 || z == sizeZ - 1;
					return !(edgeX && edgeZ);
				}
				default:
					return true;
			}
		}

		private bool Fits(RoomShape shape, int x, int z, int sizeX, int sizeZ, int height, int level)
		{
			if (x < 2 || z < 2 || x + sizeX > plan.SizeX - 2 || z + sizeZ > plan.SizeZ - 2 || level + height > plan.SizeY)
			{
				return false;
			}
			for (int y = level; y < (nowOpen ? plan.SizeY : level + height); y++)
			{
				for (int dz = -1; dz <= sizeZ; dz++)
				{
					for (int dx = -1; dx <= sizeX; dx++)
					{
						var c = new Cell(x + dx, y, z + dz);
						if (plan.IsEmpty(c))
						{
							continue;
						}
						bool inside = dx >= 0 && dz >= 0 && dx < sizeX && dz < sizeZ;
						if (inside || y >= level + height || plan.SpaceAt(c).IsRoom)
						{
							return false;
						}
					}
				}
			}
			return true;
		}

		private DungeonSpace Carve(RoomRole role, RoomShape shape, int x, int z, int sizeX, int sizeZ, int height, int level, int zone, int entrySide, Cell? keep = null)
		{
			var room = new DungeonSpace
			{
				Kit = now.Kit, Form = nowOpen ? SpaceForm.Open : now.Inside,
				Id = plan.Spaces.Count, IsRoom = true, Role = role, Shape = shape, Zone = zone, Level = level, Height = height,
				MinX = x, MinZ = z, SizeX = sizeX, SizeZ = sizeZ,
			};
			plan.Spaces.Add(room);
			looks.Add(now);
			int corner = random.Range(0, 3);
			for (int dz = 0; dz < sizeZ; dz++)
			{
				for (int dx = 0; dx < sizeX; dx++)
				{
					if (!InMask(shape, dx, dz, sizeX, sizeZ, corner))
					{
						continue;
					}
					for (int y = 0; y < height; y++)
					{
						var c = new Cell(x + dx, level + y, z + dz);
						ref CellState s = ref plan.At(c);
						s.Space = room.Id;
						s.Use = y == 0 ? CellUse.Floor : CellUse.Air;
						if (y == 0)
						{
							room.Floors.Add(c);
						}
					}
				}
			}
			if (shape == RoomShape.Gallery && nowOpen)
			{
				Terrace(room, entrySide);
			}
			else if (shape == RoomShape.Gallery)
			{
				Gallery(room, entrySide);
			}
			if (room.Form != SpaceForm.Built)
			{
				Erode(room, keep);
			}
			if (nowOpen)
			{
				Hold(room);
			}
			return room;
		}

		/// <summary>A gallery along the side away from the way in, and a flight up to it along a side wall.</summary>
		private void Gallery(DungeonSpace room, int entrySide)
		{
			int side = Sides.Back(entrySide);
			bool alongX = (side & 1) == 0;
			int depth = alongX ? room.SizeZ : room.SizeX, width = alongX ? room.SizeX : room.SizeZ;
			if (depth < 4)
			{
				side = (side + 1) & 3;
				alongX = !alongX;
				(depth, width) = (width, depth);
			}
			Cell At(int u, int back, int up) => Along(room, side, u, back, up);
			for (int u = 0; u < width; u++)
			{
				Cell c = At(u, 0, 1);
				plan.At(c).Use = CellUse.Floor;
				room.Floors.Add(c);
			}
			int flightU = random.Chance(0.5f) ? 0 : width - 1;
			Flight(room, At(flightU, 3, 0), side);
			if (width >= 6 && random.Chance(0.5f))
			{
				Flight(room, At(width - 1 - flightU, 3, 0), side);
			}
		}

		/// <summary>A cell of a room counted from one of its sides: <paramref name="u"/> from left to right when facing that side, <paramref name="back"/> away from it.</summary>
		private static Cell Along(DungeonSpace room, int side, int u, int back, int up)
		{
			int right = (side + 1) & 3;
			int baseX = Sides.X[side] > 0 || Sides.X[right] < 0 ? room.MinX + room.SizeX - 1 : room.MinX;
			int baseZ = Sides.Z[side] > 0 || Sides.Z[right] < 0 ? room.MinZ + room.SizeZ - 1 : room.MinZ;
			return new Cell(baseX + Sides.X[right] * u - Sides.X[side] * back, room.Level + up, baseZ + Sides.Z[right] * u - Sides.Z[side] * back);
		}

		private void Flight(DungeonSpace space, Cell foot, int side)
		{
			var stair = new DungeonStair { Id = plan.Stairs.Count, Space = space.Id, Foot = foot, Side = side };
			plan.Stairs.Add(stair);
			for (int i = 0; i < 2; i++)
			{
				ref CellState run = ref plan.At(stair.Run(i));
				run.Use = CellUse.Stair;
				run.Space = space.Id;
				run.Stair = stair.Id;
				space.Floors.Remove(stair.Run(i));
				ref CellState air = ref plan.At(stair.Run(i).Up());
				air.Use = CellUse.StairAir;
				air.Space = space.Id;
				air.Stair = stair.Id;
			}
		}

		private void Uncarve(DungeonSpace room)
		{
			while (plan.Stairs.Count > 0 && plan.Stairs[plan.Stairs.Count - 1].Space == room.Id)
			{
				plan.Stairs.RemoveAt(plan.Stairs.Count - 1);
			}
			for (int y = room.Level; y < room.Level + room.Height; y++)
			{
				for (int z = room.MinZ; z < room.MinZ + room.SizeZ; z++)
				{
					for (int x = room.MinX; x < room.MinX + room.SizeX; x++)
					{
						ref CellState s = ref plan.At(new Cell(x, y, z));
						if (s.Space == room.Id)
						{
							s = new CellState { Space = -1, Stair = -1 };
						}
					}
				}
			}
			LetGo(room.Id);
			Strip(room);
			plan.Spaces.RemoveAt(plan.Spaces.Count - 1);
			looks.RemoveAt(looks.Count - 1);
		}

		// ── Doors and corridors ───────────────────────────────────────

		private bool IsFlightEnd(Cell c)
		{
			foreach (DungeonStair stair in plan.Stairs)
			{
				if (stair.Foot == c || stair.Head == c)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Where a door may go in a room: any outer side of a floor cell, not beside another door.</summary>
		private void Ends(DungeonSpace room, List<RouteEnd> into)
		{
			if (doorSides.TryGetValue(room.Id, out List<RouteEnd> drawn))
			{
				AddFree(drawn, into);
				return;
			}
			foreach (Cell c in room.Floors)
			{
				if (plan[c].Use != CellUse.Floor)
				{
					continue;
				}
				for (int side = 0; side < 4; side++)
				{
					if (!plan.IsEmpty(c.Step(side)) || plan[c][side] != EdgeKind.Undecided)
					{
						continue;
					}
					int along = (side + 1) & 3;
					if (Taken(c.Step(along), side) || Taken(c.Step(along, -1), side))
					{
						continue;
					}
					// Doors in the middle of a wall look meant; those in its corners do not.
					bool nearCorner = !Undecided(c.Step(along), side, room.Id) || !Undecided(c.Step(along, -1), side, room.Id);
					into.Add(new RouteEnd { Inside = c, Side = side, Cost = DungeonCost.Add(nearCorner ? DungeonCost.Of(1.5f) : 0, DungeonCost.Of(random.Value())) });
				}
			}
		}

		private bool Taken(Cell c, int side) => plan[c][side] != EdgeKind.Undecided && plan[c][side] != EdgeKind.Wall;
		private bool Undecided(Cell c, int side, int space) => plan[c].Space == space && plan.IsEmpty(c.Step(side));

		/// <summary>Where a side way may leave a corridor of the same stretch.</summary>
		private void CorridorEnds(int zone, List<RouteEnd> into)
		{
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.IsRoom || space.Zone != zone)
				{
					continue;
				}
				foreach (Cell c in space.Floors)
				{
					if (IsFlightEnd(c))
					{
						continue;
					}
					for (int side = 0; side < 4; side++)
					{
						if (plan.IsEmpty(c.Step(side)) && plan[c][side] == EdgeKind.Undecided && (reuse == null || LookAt(c) == reuse))
						{
							into.Add(new RouteEnd { Inside = c, Side = side, Cost = DungeonCost.Add(3 * DungeonCost.One, 4 * DungeonCost.Of(random.Value())) });
						}
					}
				}
			}
		}

		private void Door(in RouteEnd end, EdgeKind kind, int lockIndex)
		{
			// Two corridors that meet simply run into each other.
			if (kind == EdgeKind.Arch && !plan.SpaceAt(end.Inside).IsRoom)
			{
				kind = EdgeKind.Open;
			}
			plan.SetEdge(end.Inside, end.Side, kind);
			if (kind != EdgeKind.Open)
			{
				plan.Doors.Add(new DungeonDoor { Kind = kind, From = end.Inside, Side = end.Side, Lock = kind == EdgeKind.Locked ? lockIndex : -1 });
			}
		}

		private DungeonSpace Dig(Route route, int zone)
		{
			var corridor = new DungeonSpace { Id = plan.Spaces.Count, IsRoom = false, Zone = zone, Level = int.MaxValue };
			plan.Spaces.Add(corridor);
			looks.Add(now);
			for (int i = 0; i < route.Flats.Count; i++)
			{
				Cell c = route.Flats[i];
				ref CellState s = ref plan.At(c);
				s.Use = CellUse.Floor;
				s.Space = corridor.Id;
				corridor.Floors.Add(c);
				corridor.Level = Math.Min(corridor.Level, c.Y);
				if (i == 0)
				{
					continue;
				}
				Cell previous = route.Flats[i - 1];
				int side = route.Steps[i - 1], climb = route.Climbs[i - 1];
				if (climb == 0)
				{
					plan.SetEdge(previous, side, EdgeKind.Open);
					continue;
				}
				Cell foot = climb > 0 ? previous : c;
				int up = climb > 0 ? side : Sides.Back(side);
				Flight(corridor, foot, up);
				plan.SetEdge(foot, up, EdgeKind.Open);
				plan.SetEdge(foot.Step(up), up, EdgeKind.Open);
				plan.SetEdge(foot.Step(up).Up(), up, EdgeKind.Open);
				plan.SetEdge(foot.Step(up, 2).Up(), up, EdgeKind.Open);
			}
			int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
			foreach (Cell c in corridor.Floors)
			{
				minX = Math.Min(minX, c.X); maxX = Math.Max(maxX, c.X);
				minZ = Math.Min(minZ, c.Z); maxZ = Math.Max(maxZ, c.Z);
			}
			corridor.MinX = minX;
			corridor.MinZ = minZ;
			corridor.SizeX = maxX - minX + 1;
			corridor.SizeZ = maxZ - minZ + 1;
			LookOver(corridor, route);
			return corridor;
		}

		// ── Off the main way ──────────────────────────────────────────

		private void SideRooms()
		{
			int placed = 0;
			for (int i = 0; i < settings.SideRooms; i++)
			{
				RoomRole role = i % 3 == 0 ? RoomRole.Treasure : i % 5 == 4 ? RoomRole.Rest : RoomRole.Normal;
				// Off any room but the boss's and the start; now and then off another side room, for a deeper branch.
				var parents = new List<DungeonSpace>();
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.IsRoom && space.Id != plan.BossSpace && space.Id != plan.StartSpace && space.Role != RoomRole.Treasure)
					{
						parents.Add(space);
					}
				}
				random.Shuffle(parents);
				if (parents.Count > 5)
				{
					parents.RemoveRange(5, parents.Count - 5);
				}
				bool done = false;
				KitStretch wanted = NextLeft();
				foreach (DungeonSpace parent in parents)
				{
					SideLook(wanted, parent, ref role);
					Shape(role, true, parent.Level, out RoomShape shape, out int sizeX, out int sizeZ, out int height);
					var one = new List<DungeonSpace> { parent };
					if (Place(role, shape, sizeX, sizeZ, height, parent.Level + (random.Chance(0.4f) ? random.Range(-1, 1) : 0), parent.Zone, one, -1, false, 24) != null)
					{
						done = true;
						break;
					}
				}
				if (done)
				{
					placed++;
				}
				else if (wanted != null)
				{
					left.Add(wanted);
				}
			}
			if (placed < settings.SideRooms)
			{
				plan.Notes.Add($"{placed} of {settings.SideRooms} side rooms fitted.");
			}
		}

		/// <summary>Rooms put beneath other rooms, for a broken floor to drop into, each with its own way back up.</summary>
		private void UnderRooms()
		{
			if (settings.Holes <= 0 || settings.Floors < 2)
			{
				return;
			}
			nowOpen = false;
			var hosts = new List<DungeonSpace>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.Level > 0 && CanBreak(space) && space.SizeX * space.SizeZ >= 9)
				{
					hosts.Add(space);
				}
			}
			random.Shuffle(hosts);
			int left = settings.Holes;
			foreach (DungeonSpace host in hosts)
			{
				if (left <= 0)
				{
					return;
				}
				var parents = new List<DungeonSpace>();
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.IsRoom && space.Zone <= host.Zone && space.Zone >= host.Zone - 1 && space != host && space.Role != RoomRole.Treasure && !Private(space))
					{
						parents.Add(space);
					}
				}
				DungeonCost.Sort(parents, a => Quarters(a, host) + Math.Abs(a.Level - host.Level + 1) * 36);
				DungeonSpace room = null;
				for (int t = 0; t < 14 && room == null; t++)
				{
					int sizeX = random.Range(3, 4), sizeZ = random.Range(3, 4);
					int x = host.MinX + random.Range(-sizeX + 2, host.SizeX - 2), z = host.MinZ + random.Range(-sizeZ + 2, host.SizeZ - 2);
					if (!Fits(RoomShape.Hall, x, z, sizeX, sizeZ, 1, host.Level - 1))
					{
						continue;
					}
					for (int k = 0; k < Math.Min(4, parents.Count) && room == null; k++)
					{
						now = reuse = looks[parents[k].Id].Indoors;
						room = Connect(RoomRole.Normal, RoomShape.Hall, x, z, sizeX, sizeZ, 1, host.Level - 1, parents[k].Zone, random.Range(0, 3), parents[k], -1, false);
					}
				}
				if (room != null)
				{
					left--;
				}
			}
		}

		private static bool CanBreak(DungeonSpace room)
		{
			return room.IsRoom && room.Role != RoomRole.Secret && room.Role != RoomRole.Start && room.Role != RoomRole.Boss && room.Role != RoomRole.Treasure;
		}

		/// <summary>How far apart two spaces' middles are: the square of it, in quarters of a cell's.</summary>
		private static int Quarters(DungeonSpace a, DungeonSpace b)
		{
			int x = a.MinX * 2 + a.SizeX - b.MinX * 2 - b.SizeX, y = (a.Level - b.Level) * 2, z = a.MinZ * 2 + a.SizeZ - b.MinZ * 2 - b.SizeZ;
			return x * x + y * y + z * z;
		}

		/// <summary>Steps between two spaces, over the ways laid so far.</summary>
		private int Apart(int a, int b)
		{
			var distance = new Dictionary<int, int> { [a] = 0 };
			var queue = new Queue<int>();
			queue.Enqueue(a);
			while (queue.Count > 0)
			{
				int at = queue.Dequeue();
				if (at == b)
				{
					return distance[at];
				}
				foreach ((int from, int to) in joins)
				{
					int other = from == at ? to : to == at ? from : -1;
					if (other >= 0 && !distance.ContainsKey(other))
					{
						distance[other] = distance[at] + 1;
						queue.Enqueue(other);
					}
				}
			}
			return int.MaxValue;
		}

		private bool Join(DungeonSpace far, DungeonSpace near, int maxCost, bool oneWay)
		{
			starts.Clear();
			ends.Clear();
			Ends(far, starts);
			Ends(near, ends);
			Route route = shelf != null ? Path(maxCost) : router.Find(starts, ends, maxCost);
			if (route == null)
			{
				return false;
			}
			DungeonSpace corridor = Dig(route, far.Zone);
			Door(route.Start, EdgeKind.Arch, -1);
			if (oneWay)
			{
				// The bar is on the corridor's side: it is lifted by someone who came the long way round.
				Cell last = route.End.Outside;
				int side = Sides.Back(route.End.Side);
				plan.SetEdge(last, side, EdgeKind.OneWay);
				plan.Doors.Add(new DungeonDoor { Kind = EdgeKind.OneWay, From = last, Side = side });
			}
			else
			{
				Door(route.End, EdgeKind.Arch, -1);
			}
			joins.Add((far.Id, corridor.Id));
			joins.Add((corridor.Id, near.Id));
			return true;
		}

		private void Shortcuts()
		{
			int left = settings.Shortcuts;
			if (left <= 0)
			{
				return;
			}
			// The boss's own way out first, to the start or the hub; then the keys' rooms back to where their doors are.
			DungeonSpace boss = plan.Spaces[plan.BossSpace], start = plan.Spaces[plan.StartSpace];
			var wishes = new List<(DungeonSpace far, DungeonSpace near)> { (boss, start) };
			if (hub != null)
			{
				wishes.Add((boss, hub));
			}
			for (int i = main.Count - 2; i > 1; i--)
			{
				if (main[i].Key >= 0)
				{
					if (hub != null && hub != main[i])
					{
						wishes.Add((main[i], hub));
					}
					wishes.Add((main[i], start));
				}
			}
			bool bossDone = false;
			var used = new HashSet<int>();
			foreach ((DungeonSpace far, DungeonSpace near) in wishes)
			{
				if (left <= 0)
				{
					break;
				}
				if (far == boss && bossDone || used.Contains(far.Id) || Apart(far.Id, near.Id) < 5)
				{
					continue;
				}
				if (Join(far, near, 44, true))
				{
					left--;
					used.Add(far.Id);
					bossDone |= far == boss;
				}
			}
			if (left > 0)
			{
				plan.Notes.Add($"{settings.Shortcuts - left} of {settings.Shortcuts} ways back fitted.");
			}
		}

		private void Loops()
		{
			int left = settings.Loops;
			if (left <= 0)
			{
				return;
			}
			var pairs = new List<(DungeonSpace a, DungeonSpace b, long distance)>();
			foreach (DungeonSpace a in plan.Spaces)
			{
				foreach (DungeonSpace b in plan.Spaces)
				{
					if (a.Id >= b.Id || !a.IsRoom || !b.IsRoom || a.Zone != b.Zone || Private(a) || Private(b))
					{
						continue;
					}
					int apart = Quarters(a, b);
					if (apart < 18 * 18 * 4 && Apart(a.Id, b.Id) >= 4)
					{
						pairs.Add((a, b, DungeonCost.Add(DungeonCost.RootOfQuarters(apart), DungeonCost.Times(DungeonCost.Of(random.Value()), 6))));
					}
				}
			}
			DungeonCost.Sort(pairs, p => p.distance);
			foreach ((DungeonSpace a, DungeonSpace b, long _) in pairs)
			{
				if (left <= 0)
				{
					return;
				}
				if (Apart(a.Id, b.Id) >= 4 && Join(a, b, 30, false))
				{
					left--;
				}
			}
			if (left > 0)
			{
				plan.Notes.Add($"{settings.Loops - left} of {settings.Loops} loops fitted.");
			}
		}

		private bool Private(DungeonSpace space) => space.Role == RoomRole.Boss || space.Role == RoomRole.Treasure || space.Role == RoomRole.Start;

		private void SecretRooms()
		{
			int left = settings.SecretRooms;
			nowOpen = false;
			for (int t = 0; t < 400 && left > 0; t++)
			{
				DungeonSpace host = plan.Spaces[random.Range(0, plan.Spaces.Count - 1)];
				if (host.Role == RoomRole.Boss || host.Role == RoomRole.Start || host.Role == RoomRole.Secret || host.Floors.Count == 0)
				{
					continue;
				}
				Cell c = random.Pick(host.Floors);
				int side = random.Range(0, 3);
				if (plan[c].Use != CellUse.Floor || IsFlightEnd(c) || !plan.IsEmpty(c.Step(side)) || plan[c][side] != EdgeKind.Undecided || plan[c].Rise != 0 || plan[c].Cut != CellCut.None || Stands(c))
				{
					continue;
				}
				Shape(RoomRole.Secret, false, c.Y, out _, out int sizeX, out int sizeZ, out _);
				Cell n = c.Step(side);
				int shift = random.Range(0, ((side & 1) == 0 ? sizeX : sizeZ) - 1);
				int x = (side & 1) == 0 ? n.X - shift : side == 1 ? n.X : n.X - sizeX + 1;
				int z = (side & 1) == 1 ? n.Z - shift : side == 0 ? n.Z : n.Z - sizeZ + 1;
				bool free = x >= 2 && z >= 2 && x + sizeX <= plan.SizeX - 2 && z + sizeZ <= plan.SizeZ - 2;
				for (int dz = 0; dz < sizeZ && free; dz++)
				{
					for (int dx = 0; dx < sizeX && free; dx++)
					{
						free = plan.IsEmpty(new Cell(x + dx, c.Y, z + dz));
					}
				}
				if (!free)
				{
					continue;
				}
				now = secretKits.Count > 0 ? secretKits[left % secretKits.Count] : LookAt(c).Indoors;
				DungeonSpace secret = Carve(RoomRole.Secret, RoomShape.Hall, x, z, sizeX, sizeZ, 1, c.Y, host.Zone, Sides.Back(side), n);
				plan.SetEdge(c, side, EdgeKind.Secret);
				plan.Doors.Add(new DungeonDoor { Kind = EdgeKind.Secret, From = c, Side = side });
				joins.Add((host.Id, secret.Id));
				left--;
			}
			if (left > 0)
			{
				plan.Notes.Add($"{settings.SecretRooms - left} of {settings.SecretRooms} hidden rooms fitted.");
			}
		}

		/// <summary>Alcoves and pillared stretches along the corridors, so they are not all one width.</summary>
		private void Widen()
		{
			foreach (DungeonSpace corridor in plan.Spaces)
			{
				if (corridor.IsRoom)
				{
					continue;
				}
				var flats = new List<Cell>(corridor.Floors);
				int i = 0;
				while (i < flats.Count)
				{
					int side = random.Range(0, 3);
					int run = 0;
					while (i + run < flats.Count && run < 5 && CanWiden(flats[i + run], side) && LookAt(flats[i + run]) == LookAt(flats[i]) && (run == 0 || flats[i + run - 1].Step((side + 1) & 3) == flats[i + run] || flats[i + run - 1].Step((side + 3) & 3) == flats[i + run]))
					{
						run++;
					}
					if (run >= 3 && random.Chance(0.5f) || run >= 1 && random.Chance(0.12f))
					{
						int take = run >= 3 ? run : 1;
						for (int k = 0; k < take; k++)
						{
							Cell c = flats[i + k].Step(side);
							ref CellState s = ref plan.At(c);
							s.Use = CellUse.Floor;
							s.Space = corridor.Id;
							corridor.Floors.Add(c);
							SameKit(flats[i + k], c);
							plan.SetEdge(flats[i + k], side, EdgeKind.Open);
							if (k > 0)
							{
								Cell previous = flats[i + k - 1].Step(side);
								for (int along = 0; along < 4; along++)
								{
									if (previous.Step(along) == c)
									{
										plan.SetEdge(previous, along, EdgeKind.Open);
									}
								}
							}
						}
						i += take + 2;
						continue;
					}
					i++;
				}
			}
		}

		private bool CanWiden(Cell c, int side)
		{
			return plan[c].Use == CellUse.Floor && !IsFlightEnd(c) && plan.IsEmpty(c.Step(side)) && plan[c][side] == EdgeKind.Undecided;
		}

		private void Holes()
		{
			int left = settings.Holes - plan.Holes.Count;
			if (left <= 0)
			{
				return;
			}
			var candidates = new List<(Cell top, Cell landing)>();
			foreach (DungeonSpace room in plan.Spaces)
			{
				if (!CanBreak(room))
				{
					continue;
				}
				foreach (Cell c in room.Floors)
				{
					if (Drops(room, c))
					{
						candidates.Add((c, c.Up(-1)));
					}
				}
			}
			random.Shuffle(candidates);
			var used = new Dictionary<int, int>();
			foreach ((Cell top, Cell landing) in candidates)
			{
				if (left <= 0)
				{
					break;
				}
				int space = plan[top].Space;
				used.TryGetValue(space, out int already);
				if (already >= 1 || shelf != null && !Drops(plan.Spaces[space], top) || !(plan.Spaces[space].Preset != null ? Whole(plan.Spaces[space], top) : StaysWhole(plan.Spaces[space], top)))
				{
					continue;
				}
				used[space] = already + 1;
				Drop(top);
				left--;
			}
			if (left > 0)
			{
				plan.Notes.Add($"{settings.Holes - left} of {settings.Holes} broken floors had a room below them.");
			}
		}

		private bool HasDoor(Cell c)
		{
			for (int side = 0; side < 4; side++)
			{
				EdgeKind kind = plan[c][side];
				if (kind != EdgeKind.Undecided && kind != EdgeKind.Wall && kind != EdgeKind.Ledge && kind != EdgeKind.Low && !(kind == EdgeKind.Open && plan[c.Step(side)].Space == plan[c].Space))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether a room's floors still join, floor by floor, with one of them gone.</summary>
		private bool StaysWhole(DungeonSpace room, Cell gone)
		{
			var level = new HashSet<Cell>();
			var queue = new Queue<Cell>();
			foreach (Cell c in room.Floors)
			{
				if (c.Y == gone.Y && c != gone && plan[c].Use == CellUse.Floor && level.Add(c) && queue.Count == 0)
				{
					queue.Enqueue(c);
				}
			}
			if (level.Count < 3)
			{
				return false;
			}
			level.Remove(queue.Peek());
			while (queue.Count > 0)
			{
				Cell c = queue.Dequeue();
				for (int side = 0; side < 4; side++)
				{
					if (level.Remove(c.Step(side)))
					{
						queue.Enqueue(c.Step(side));
					}
				}
			}
			return level.Count == 0;
		}

		// ── Views, traps, the last touches ────────────────────────────

		/// <summary>How clear the view out of a side is: 0 blocked, 1 nothing but sky and land to the edge of the plot.</summary>
		private long Outlook(Cell c, int side)
		{
			int right = (side + 1) & 3, seen = 0, clear = 0;
			for (int k = 1; k < 80; k++)
			{
				Cell far = c.Step(side, k);
				if (far.X < 0 || far.Z < 0 || far.X >= plan.SizeX || far.Z >= plan.SizeZ)
				{
					break;
				}
				int half = Math.Min(6, 1 + k / 2);
				for (int u = -half; u <= half; u++)
				{
					for (int up = 0; up <= (k > 4 ? 1 : 0); up++)
					{
						Cell n = far.Step(right, u).Up(up);
						if (!plan.Inside(n))
						{
							continue;
						}
						seen++;
						if (plan.IsEmpty(n))
						{
							clear++;
						}
						else if (Math.Abs(u) <= 1)
						{
							return 0;
						}
					}
				}
			}
			// Anything under a half is as good as blocked.
			return seen == 0 ? DungeonCost.One : clear * 2 < seen ? 0 : DungeonCost.Share(clear, seen);
		}

		/// <summary>Whether a space of a dungeon with great areas lies under the ground, where no wall opens on the sky: all but what is as high up as its way in.</summary>
		private bool Deep(DungeonSpace space)
		{
			if (areasLaid == 0)
			{
				return false;
			}
			if (space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss)
			{
				return true;
			}
			int entry = int.MaxValue;
			foreach (DungeonSpace other in plan.Spaces)
			{
				if (other.Role == RoomRole.Start && other.IsRoom)
				{
					foreach (Cell c in other.Floors)
					{
						entry = Math.Min(entry, c.Y);
					}
				}
			}
			foreach (Cell c in space.Floors)
			{
				if (c.Y < entry)
				{
					return true;
				}
			}
			return false;
		}

		private void Vistas()
		{
			int left = settings.Vistas;
			if (left <= 0)
			{
				return;
			}
			long clearEnough = DungeonCost.Of(0.72f);
			var runs = new List<(DungeonVista vista, long score)>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.Role == RoomRole.Secret && space.IsRoom || space.Form == SpaceForm.Open || AreaDesign.OfPreset(space.Preset) != null || Deep(space))
				{
					// A great area is deep under the ground: it has views of its own.
					continue;
				}
				for (int side = 0; side < 4; side++)
				{
					int right = (side + 1) & 3;
					var open = new Dictionary<Cell, long>();
					var inOrder = new List<Cell>();
					foreach (Cell c in space.Floors)
					{
						// Nor over the roof of a room right outside, which would be the view, nor under the floor of one: nothing covers it.
						if (plan[c].Use == CellUse.Floor && plan[c].Rise == 0 && plan[c].Cut == CellCut.None && plan[c][side] == EdgeKind.Wall && plan[c.Step(side)].Use == CellUse.Empty && plan[c.Step(side).Up(-1)].Use == CellUse.Empty && plan[c.Step(side).Up()].Use == CellUse.Empty)
						{
							long outlook = Outlook(c, side);
							if (outlook > clearEnough)
							{
								open[c] = outlook;
								inOrder.Add(c);
							}
						}
					}
					foreach (Cell c in inOrder)
					{
						if (open.ContainsKey(c.Step(right, -1)))
						{
							continue;
						}
						var vista = new DungeonVista { Space = space.Id, Side = side };
						long total = 0;
						int most = space.IsRoom ? space.Role == RoomRole.Boss ? 4 : 3 : 4;
						for (Cell at = c; open.TryGetValue(at, out long outlook) && vista.Cells.Count < most; at = at.Step(right))
						{
							vista.Cells.Add(at);
							total = DungeonCost.Add(total, outlook);
						}
						long score = DungeonCost.Add(DungeonCost.Share(total, vista.Cells.Count * DungeonCost.One), vista.Cells.Count * DungeonCost.Of(0.25f));
						score = DungeonCost.Add(score, space.IsRoom ? DungeonCost.Of(0.35f) : 0);
						score = DungeonCost.Add(score, space.Role == RoomRole.Boss || space.Role == RoomRole.Hub ? DungeonCost.Of(0.8f) : 0);
						score = DungeonCost.Add(score, space.Role == RoomRole.Start ? DungeonCost.Of(0.3f) : 0);
						score = DungeonCost.Add(score, DungeonCost.Times(DungeonCost.Of(0.08f), c.Y));
						score = DungeonCost.Add(score, DungeonCost.Of(random.Value()) / 2);
						runs.Add((vista, score));
					}
				}
			}
			DungeonCost.Sort(runs, a => -a.score);
			var used = new HashSet<int>();
			foreach ((DungeonVista vista, long _) in runs)
			{
				if (left <= 0)
				{
					break;
				}
				if (!used.Add(vista.Space))
				{
					continue;
				}
				foreach (Cell c in vista.Cells)
				{
					plan.SetEdge(c, vista.Side, EdgeKind.Vista);
					// A tall room is broken open to its full height, or to where another room stands against it.
					for (int up = 1; plan[c.Up(up)].Space == vista.Space && plan[c.Up(up)].Use == CellUse.Air && plan[c.Up(up)].Cut == CellCut.None && plan[c.Up(up)][vista.Side] == EdgeKind.Wall && plan[c.Up(up).Step(vista.Side)].Use == CellUse.Empty; up++)
					{
						plan.SetEdge(c.Up(up), vista.Side, EdgeKind.Vista);
					}
				}
				plan.Vistas.Add(vista);
				left--;
			}
			if (left > 0)
			{
				plan.Notes.Add($"{settings.Vistas - left} of {settings.Vistas} outer walls could look out.");
			}
		}

		private void Traps()
		{
			if (settings.Traps <= 0f)
			{
				return;
			}
			var landings = new HashSet<Cell>();
			foreach (DungeonHole hole in plan.Holes)
			{
				landings.Add(hole.Landing);
			}
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.IsRoom && space.Role != RoomRole.Normal && space.Role != RoomRole.Treasure || space.Floors.Count < 3)
				{
					continue;
				}
				int tries = Mathf.Max(1, space.Floors.Count / (space.Form == SpaceForm.Open ? 20 : 7));
				for (int i = 0; i < tries; i++)
				{
					if (!random.Chance(settings.Traps))
					{
						continue;
					}
					Cell c = random.Pick(space.Floors);
					if (plan[c].Use != CellUse.Floor || IsFlightEnd(c) || HasDoor(c) || landings.Contains(c) || plan[c].Rise != 0 || plan[c].Cut != CellCut.None || Stands(c) || plan.Traps.Exists(t => t.Cell == c))
					{
						continue;
					}
					// Darts and fire come from a wall.
					int side = -1;
					for (int k = 0, from = random.Range(0, 3); k < 4 && side < 0; k++)
					{
						if (plan[c][(from + k) & 3] == EdgeKind.Wall)
						{
							side = (from + k) & 3;
						}
					}
					TrapKind kind = side < 0 ? random.Chance(0.6f) ? TrapKind.Spikes : TrapKind.Falling : (TrapKind)random.Range(0, 3);
					if (kind == TrapKind.Falling && space.Form == SpaceForm.Open)
					{
						// Nothing overhead to fall.
						kind = TrapKind.Spikes;
					}
					plan.Traps.Add(new DungeonTrap { Kind = kind, Cell = c, Side = Math.Max(0, side) });
				}
			}
		}

		/// <summary>Pillars that rise to a gallery, where a room has one and nothing else is in the way: spread over the rooms before one gets a second.</summary>
		private void Lifts()
		{
			if (settings.Lifts <= 0)
			{
				return;
			}
			// Numbers of its own: asking for a lift changes nothing else about a dungeon.
			var dice = new DungeonRandom(DungeonRandom.Mix(seed, 0x4C696674));
			var taken = new HashSet<Cell>();
			foreach (DungeonTrap trap in plan.Traps)
			{
				taken.Add(trap.Cell);
			}
			foreach (DungeonHole hole in plan.Holes)
			{
				taken.Add(hole.Landing);
			}
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				taken.Add(mark.Cell);
			}
			var rooms = new List<List<(Cell foot, int side)>>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (!space.IsRoom || space.Role == RoomRole.Start || space.Role == RoomRole.Boss)
				{
					continue;
				}
				var places = new List<(Cell, int)>();
				foreach (Cell c in space.Floors)
				{
					for (int side = 0; side < 4; side++)
					{
						if (DungeonLifts.TryRead(plan, c, side, out DungeonLift lift, out _) && Bare(c) && Bare(lift.Head) && !HasDoor(c) && StaysWhole(space, c))
						{
							places.Add((c, side));
						}
					}
				}
				if (places.Count > 0)
				{
					dice.Shuffle(places);
					rooms.Add(places);
				}
			}
			bool Bare(Cell c) => !taken.Contains(c) && !Stands(c) && !IsFlightEnd(c) && !plan[c].Wet && !plan[c].Rubble;
			dice.Shuffle(rooms);
			int left = settings.Lifts;
			for (int turn = 0; left > 0 && rooms.Count > 0; turn++)
			{
				int at = turn % rooms.Count;
				List<(Cell foot, int side)> places = rooms[at];
				(Cell foot, int side) = places[places.Count - 1];
				places.RemoveAt(places.Count - 1);
				DungeonLifts.TryRead(plan, foot, side, out DungeonLift lift, out _);
				if (Bare(foot) && Bare(lift.Head) && StaysWhole(plan.SpaceAt(foot), foot))
				{
					plan.Landmarks.Add(new DungeonLandmark { Space = plan[foot].Space, Cell = foot, Side = side, Piece = DungeonLifts.Piece });
					// Neither another lift nor anything else where one steps off.
					taken.Add(lift.Head);
					left--;
				}
				rooms.RemoveAll(all => all.Count == 0);
			}
			if (left > 0)
			{
				plan.Notes.Add($"{settings.Lifts - left} of {settings.Lifts} lifts have a gallery to rise to.");
			}
		}

		private void Depths()
		{
			string[] labels = plan.Labels();
			foreach (DungeonSpace space in plan.Spaces)
			{
				space.Depth = Apart(plan.StartSpace, space.Id);
				space.Label = labels[space.Id];
			}
		}

		/// <summary>The same plan on a grid no larger than it needs, with one empty cell around it.</summary>
		private DungeonPlan Crop()
		{
			int minX = int.MaxValue, minZ = int.MaxValue, maxX = 0, maxZ = 0, maxY = 0;
			foreach (Cell c in plan.AllCells())
			{
				if (plan.IsEmpty(c))
				{
					continue;
				}
				minX = Math.Min(minX, c.X); maxX = Math.Max(maxX, c.X);
				minZ = Math.Min(minZ, c.Z); maxZ = Math.Max(maxZ, c.Z);
				maxY = Math.Max(maxY, c.Y);
			}
			int moveX = 1 - minX, moveZ = 1 - minZ;
			Cell Move(Cell c) => new Cell(c.X + moveX, c.Y, c.Z + moveZ);
			var result = new DungeonPlan(maxX - minX + 3, maxY + 1, maxZ - minZ + 3) { StartSpace = plan.StartSpace, BossSpace = plan.BossSpace };
			foreach (Cell c in plan.AllCells())
			{
				Cell to = Move(c);
				if (result.Inside(to))
				{
					result.At(to) = plan[c];
				}
			}
			foreach (DungeonSpace space in plan.Spaces)
			{
				for (int i = space.Floors.Count - 1; i >= 0; i--)
				{
					if (plan[space.Floors[i]].Use != CellUse.Floor)
					{
						space.Floors.RemoveAt(i);
					}
					else
					{
						space.Floors[i] = Move(space.Floors[i]);
					}
				}
				space.MinX += moveX;
				space.MinZ += moveZ;
				result.Spaces.Add(space);
			}
			foreach (DungeonStair stair in plan.Stairs)
			{
				stair.Foot = Move(stair.Foot);
				result.Stairs.Add(stair);
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				door.From = Move(door.From);
				result.Doors.Add(door);
			}
			foreach (DungeonHole hole in plan.Holes)
			{
				hole.Top = Move(hole.Top);
				hole.Landing = Move(hole.Landing);
				result.Holes.Add(hole);
			}
			foreach (DungeonTrap trap in plan.Traps)
			{
				trap.Cell = Move(trap.Cell);
				result.Traps.Add(trap);
			}
			foreach (DungeonVista vista in plan.Vistas)
			{
				for (int i = 0; i < vista.Cells.Count; i++)
				{
					vista.Cells[i] = Move(vista.Cells[i]);
				}
				result.Vistas.Add(vista);
			}
			foreach (DungeonSeam seam in plan.Seams)
			{
				result.Seams.Add(new DungeonSeam { Cell = Move(seam.Cell), Side = seam.Side });
			}
			foreach (DungeonArc arc in plan.Arcs)
			{
				result.Arcs.Add(new DungeonArc { Inner = Move(arc.Inner), Radius = arc.Radius, Corner = arc.Corner, Storeys = arc.Storeys });
			}
			foreach (DungeonPier pier in plan.Piers)
			{
				result.Piers.Add(new DungeonPier { Corner = Move(pier.Corner), Space = pier.Space, Low = pier.Low });
			}
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				landmark.Cell = Move(landmark.Cell);
				result.Landmarks.Add(landmark);
			}
			foreach (DungeonMover mover in plan.Movers)
			{
				DungeonMover own = mover;
				own.From = Move(mover.From);
				result.Movers.Add(own);
			}
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				result.RoomMarks.Add(new DungeonRoomMark { Space = mark.Space, Cell = Move(mark.Cell), Kind = mark.Kind });
			}
			foreach (KeyValuePair<Cell, int> other in plan.OtherKits)
			{
				result.OtherKits[Move(other.Key)] = other.Value;
			}
			result.Notes.AddRange(plan.Notes);
			if (shelf != null)
			{
				// A corridor at the very edge of the plot got a new row beyond it.
				result.Resolve();
			}
			return result;
		}
	}
}
