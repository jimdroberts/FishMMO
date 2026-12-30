using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The part of the builder that lays a dungeon after a flow (<see cref="DungeonFlow"/>): which rooms there are and what
	/// joins them is settled first, and then a place is found for one after another, a stretch's extra ways as soon as both
	/// their ends stand.
	/// </summary>
	internal sealed partial class DungeonBuilder
	{
		/// <summary>One room of the way to the boss, before it has a place.</summary>
		private sealed class FlowNode
		{
			public RoomRole Role;
			/// <summary>Which stretch of the settings' it is in, and how many locks lie before it.</summary>
			public int Stretch, Zone;
			/// <summary>The key found in it, or -1.</summary>
			public int Key = -1;
			/// <summary>Whether a stretch begins with it, and whether it lies behind a lock then.</summary>
			public bool First, Locked;
			public DungeonSpace Space;
		}

		/// <summary>Each stage draws from its own numbers, so that changing one leaves the others as they were.</summary>
		private enum Stage : ulong
		{
			Graph = 0x464C4F01,
			Rooms,
			Sides,
			Loops,
			Hidden,
			Details,
		}

		/// <summary>How far a way home may be, in steps: a minute's walk.</summary>
		private const int HomeSteps = 48;

		private readonly ulong seed;
		private readonly DungeonFlow flow;
		private readonly bool straight;
		private readonly List<FlowNode> nodes = new List<FlowNode>();
		private FlowStretch[] stretchArcs;
		private int sidesLeft, homesLeft, loopsLeft, minisLeft, around;
		/// <summary>The stretch whose loops there are most of: loops lie together, and the rest is a tree.</summary>
		private readonly List<int> loopZones = new List<int>();

		private void Begin(Stage stage) => random = new DungeonRandom(DungeonRandom.Mix(seed, (ulong)stage));

		private DungeonPlan BuildFlow()
		{
			Begin(Stage.Graph);
			Graph();
			Begin(Stage.Rooms);
			if (!LayNodes())
			{
				return null;
			}
			AfterTheBoss();
			Begin(Stage.Sides);
			leaping = true;
			SideWays();
			Missing += areas.Count > 0 && areasLaid == 0 ? NoArea : 0;
			AreaDoors();
			FightDoors();
			Begin(Stage.Loops);
			Homes();
			Rings();
			Begin(Stage.Hidden);
			nowOpen = false;
			if (settings.Holes > 0 && Under() < settings.Holes)
			{
				UnderRooms();
			}
			SecretRooms();
			Begin(Stage.Details);
			Widen();
			Bend();
			Roughen();
			Break();
			Holes();
			LetGo();
			plan.Resolve();
			Vistas();
			Windows();
			Traps();
			Order();
			Depths();
			CheckMix();
			CheckBoss();
			Lifts();
			return Crop();
		}

		// ── What there is ─────────────────────────────────────────────

		/// <summary>The rooms of the way to the boss and how its stretches hang together.</summary>
		private void Graph()
		{
			int count = settings.MainRooms, zones = settings.LockedDoors + 1;
			sidesLeft = settings.SideRooms;
			homesLeft = settings.Shortcuts;
			loopsLeft = settings.Loops;
			minisLeft = settings.MiniBosses;
			around = random.Range(0, 1) * 2 - 1;
			var sizes = new int[zones];
			foreach (int zone in zoneOf)
			{
				sizes[zone]++;
			}
			// Which way each stretch is laid: one that was taken already less often.
			stretchArcs = new FlowStretch[zones];
			var used = new List<string>();
			var zoneFor = new int[zones];
			var branch = new bool[zones];
			for (int zone = 0; zone < zones; zone++)
			{
				zoneFor[zone] = zone;
				if (stretchArcs[zone] != null)
				{
					continue;
				}
				FlowStretch pick = DungeonFlow.Stretch("plain");
				for (int t = 0; t < 8 && !straight; t++)
				{
					FlowStretch one = DungeonFlow.Stretch(flow.Stretches[random.Range(0, flow.Stretches.Length - 1)]);
					// Two keys at the ends of two branches need two locks one after the other, and a room behind them.
					bool can = sizes[zone] >= one.Least && (!one.Branches || zone + 2 < zones && sizes[zone] >= 3 && sizes[zone + 1] >= 2);
					if (can && (!used.Contains(one.Name) || t > 4))
					{
						pick = one;
						break;
					}
				}
				used.Add(pick.Name);
				stretchArcs[zone] = pick;
				if (pick.Branches)
				{
					stretchArcs[zone + 1] = pick;
					branch[zone + 1] = true;
				}
			}
			// More than used to be possible stand all along the way, not only on its second half.
			bool many = settings.MiniBosses > 4;
			for (int i = 0; i < count; i++)
			{
				int zone = zoneOf[i];
				bool first = i > 0 && zoneOf[i - 1] != zone, last = i == count - 1 || zoneOf[i + 1] != zone;
				var node = new FlowNode
				{
					Stretch = zone,
					// The second branch hangs in the same stretch as the first, with no lock before it.
					Zone = branch[zone] ? zone - 1 : zone,
					First = first,
					Locked = first && !branch[zone],
					Role = i == 0 ? RoomRole.Start
						: i == count - 1 ? RoomRole.Boss
						: last ? RoomRole.Key
						: i == 1 && count >= 6 ? RoomRole.Hub
						: i == count - 2 && !first ? RoomRole.Rest
						: RoomRole.Normal,
				};
				node.Key = last && i < count - 1 ? zone : -1;
				if (!many && node.Role == RoomRole.Normal && minisLeft > 0 && i * 2 >= count - minisLeft)
				{
					node.Role = RoomRole.MiniBoss;
					minisLeft--;
				}
				nodes.Add(node);
			}
			for (int k = 0; many && k < settings.MiniBosses; k++)
			{
				// As evenly as can be, the last of them before the boss's own door.
				FlowNode guarded = nodes[Math.Max(1, (2 * (k + 1) * (count - 2) + settings.MiniBosses) / (2 * settings.MiniBosses))];
				minisLeft -= guarded.Role == RoomRole.MiniBoss ? 0 : 1;
				guarded.Role = RoomRole.MiniBoss;
			}
			for (int i = count - 2; i > 0 && minisLeft > 0; i--)
			{
				// Too short a way for them all: the keys' rooms are guarded instead.
				if (nodes[i].Role == RoomRole.Key)
				{
					nodes[i].Role = RoomRole.MiniBoss;
					minisLeft--;
				}
			}
			ChooseAreas();
		}

		// ── Where it is ───────────────────────────────────────────────

		private bool LayNodes()
		{
			nowTiered = mixed && settings.Mix.Kits.Exists(kit => kit.Share > 0f && (kit.Where == MixPlace.Deep || kit.Where == MixPlace.High));
			for (int i = 0; i < nodes.Count; i++)
			{
				if (!LayNode(i))
				{
					Failure = $"There was no room for main room {i + 1}.";
					return false;
				}
				if (i > 0 && (i == nodes.Count - 1 || nodes[i + 1].First))
				{
					ExtraWays(nodes[i].Stretch);
				}
			}
			nowTiered = false;
			plan.StartSpace = nodes[0].Space.Id;
			plan.BossSpace = nodes[nodes.Count - 1].Space.Id;
			return true;
		}

		private bool LayNode(int i)
		{
			FlowNode node = nodes[i];
			bool open = openMain[i];
			KitStretch stretch = stretchOf[i];
			DungeonSpace room;
			do
			{
				room = LayAt(i, stretch, open);
				if (room == null && open)
				{
					room = LayAt(i, stretch.Indoors, false);
				}
			}
			while (room == null && node.Role == RoomRole.Boss && SmallerBoss());
			if (room == null)
			{
				return false;
			}
			node.Space = room;
			room.MainIndex = i;
			room.Key = node.Key;
			if (node.Role == RoomRole.Hub)
			{
				hub = room;
			}
			main.Add(room);
			return true;
		}

		private DungeonSpace LayAt(int i, KitStretch stretch, bool open)
		{
			FlowNode node = nodes[i];
			now = stretch;
			nowOpen = open;
			reuse = null;
			bool drawn = random.Chance(settings.Presets);
			if (i == 0)
			{
				DungeonSpace first = drawn ? AttachFirst() : null;
				if (first == null)
				{
					Shape(RoomRole.Start, false, levels[0], out RoomShape hall, out int width, out int depth, out int tall);
					first = PlaceFirst(hall, width, depth, tall, levels[0]);
				}
				Forecourt(first);
				return first;
			}
			List<DungeonSpace> parents = node.First ? Gates(node) : new List<DungeonSpace> { nodes[i - 1].Space };
			int zone = node.Zone, behind = node.Locked ? node.Zone - 1 : -1;
			if (node.Locked && node.Zone >= 2 && nodes.Exists(n => n.Key == node.Zone - 2 && n.Zone == node.Zone - 2) && nodes.Exists(n => n.Key == node.Zone - 1 && n.Zone == node.Zone - 2))
			{
				// Both keys lie before the first of two locks: a small room stands between them.
				DungeonSpace between = Any(RoomRole.Passage, levels[i], zone - 1, parents, zone - 2, Toward(i), 2, drawn);
				if (between == null)
				{
					return null;
				}
				parents = new List<DungeonSpace> { between };
			}
			else if (drawn && !node.First && node.Role != RoomRole.Hub && random.Chance((float)(settings.Passages * (float)(1f - settings.ShortWays))) && shelf.For(RoomRole.Passage, open ? SpaceForm.Open : now.Inside).Count > 0)
			{
				// Something worth crossing on the way there.
				DungeonSpace passage = null;
				if (!open && settings.Links > 0f && random.Chance(settings.Links))
				{
					linking = true;
					passage = Attach(new Wish { Role = RoomRole.Passage, Level = levels[i], Zone = zone, Parents = parents, Toward = Toward(i), Pull = Pull(i), Tries = 120 });
					linking = false;
				}
				passage = passage ?? Attach(new Wish { Role = RoomRole.Passage, Level = levels[i], Zone = zone, Parents = parents, Toward = Toward(i), Pull = Pull(i) });
				if (passage != null)
				{
					parents.Insert(0, passage);
				}
			}
			DungeonSpace room = null;
			if (open && drawn && !node.First && parents.Count > 1)
			{
				// Open ground is wide and finds few places: behind the passage first, or it would lead nowhere.
				room = Attach(new Wish { Role = node.Role, Level = levels[i], Zone = zone, Lock = behind, Parents = new List<DungeonSpace> { parents[0] }, Toward = Toward(i), Pull = Pull(i), Tries = node.Role == RoomRole.Boss ? 260 : 70 });
			}
			if (room == null && areas.Contains(i))
			{
				areaNow = i;
				KitStretch before = now;
				now = Hollowed(areaKinds[areas.IndexOf(i)].Form, i);
				// It has walls and a roof of its own even where the way to it is under the sky.
				nowOpen = false;
				for (areaSize = 0; areaSize < 3 && room == null; areaSize++)
				{
					room = Attach(new Wish { Role = node.Role, Level = 0, Zone = zone, Lock = behind, Parents = parents, Toward = Toward(i), Pull = 1, Tries = 300 });
				}
				areaNow = -1;
				now = before;
				nowOpen = open;
				Missing += room == null ? 3 : 0;
				areasLaid += room == null ? 0 : 1;
			}
			room = room ?? Any(node.Role, levels[i], zone, parents, behind, Toward(i), Pull(i), drawn);
			if (room != null && parents.Count > 1 && !node.First && parents[0].Role == RoomRole.Passage && !joins.Contains((parents[0].Id, room.Id)) && Apart(parents[0].Id, room.Id) > 2)
			{
				// Not on the way after all.
				parents[0].Role = RoomRole.Normal;
			}
			return room;
		}

		/// <summary>A room from a preset, or a plain one when none fits.</summary>
		private DungeonSpace Any(RoomRole role, int level, int zone, List<DungeonSpace> parents, int lockIndex, Cell toward, int pull, bool drawn)
		{
			var wish = new Wish { Role = role, Level = level, Zone = zone, Lock = lockIndex, Parents = parents, Toward = toward, Pull = pull, Tries = role == RoomRole.Boss || role == RoomRole.Hub ? 260 : 70 };
			DungeonSpace room = null;
			if (drawn && OwnFights && !nowOpen && (role == RoomRole.Boss || role == RoomRole.MiniBoss))
			{
				fighting = true;
				wish.Tries = 260;
				room = Attach(wish);
				fighting = false;
				wish.Tries = role == RoomRole.Boss ? 260 : 70;
				// After great areas a small old room would be a poor end: rather another way of laying it all.
				Missing += room == null && settings.Areas > 0 ? role == RoomRole.Boss ? 2 : 1 : 0;
			}
			room = room ?? (drawn ? Attach(wish) : null);
			if (drawn && room == null && role == RoomRole.Boss && shelf.For(role, now.Inside).Count > 0)
			{
				// The room everything leads up to had better not be a plain hall.
				Missing += 2;
			}
			for (int more = 0; more < 3 && drawn && room == null && shelf.HasOwn(role); more++)
			{
				// The game's own rooms are few, and the next ones asked for are no smaller: looked for longer, and a storey off as well.
				wish.Tries = 420;
				wish.Level = more == 0 ? level : Math.Max(0, Math.Min(settings.Floors - 1, level + (more == 1 ? -1 : 1)));
				room = Attach(wish);
			}
			// Nor one that the game has rooms of its own for.
			Missing += room == null && shelf.HasOwn(role) ? 4 : 0;
			RoomRole plain = role == RoomRole.Passage ? RoomRole.Rest : role;
			for (int retry = 0; retry < 3 && room == null; retry++)
			{
				Shape(plain, retry > 0, level, out RoomShape shape, out int sizeX, out int sizeZ, out int height);
				room = Place(role, shape, sizeX, sizeZ, height, level, zone, parents, lockIndex, true, 60);
			}
			return room;
		}

		/// <summary>The rooms a new stretch may begin from, best first: the great room, then the first rooms of the stretch before, so that its door is seen long before its key; the key's own room last.</summary>
		private List<DungeonSpace> Gates(FlowNode node)
		{
			var gates = new List<DungeonSpace>();
			int zone = node.Locked ? node.Zone - 1 : node.Zone;
			if (node.Locked && node.Zone >= 2 && nodes.Exists(n => n.Key == node.Zone - 1 && n.Zone == node.Zone - 2))
			{
				// Behind two locks, one after the other.
				zone = node.Zone - 2;
			}
			DungeonSpace last = null;
			foreach (FlowNode other in nodes)
			{
				if (other.Space == null || other.Zone != zone || other.Role == RoomRole.Start)
				{
					continue;
				}
				if (other.Key >= 0)
				{
					last = other.Space;
				}
				else if (other.Role == RoomRole.Hub)
				{
					gates.Insert(0, other.Space);
				}
				else
				{
					gates.Add(other.Space);
				}
			}
			if (last != null)
			{
				gates.Add(last);
			}
			if (gates.Count == 0)
			{
				gates.Add(nodes[0].Space);
			}
			return gates;
		}

		private static readonly int[] RoundX = { 0, 1, 1, 1, 0, -1, -1, -1 }, RoundZ = { -1, -1, 0, 1, 1, 1, 0, -1 };

		private Cell Toward(int i)
		{
			int last = Math.Max(1, nodes.Count - 1), middle = plan.SizeX / 2;
			FlowNode node = nodes[i];
			if (node.Key >= 0 && hub != null && node.Zone == hub.Zone && !straight)
			{
				// The key's room lies near where its stretch began, so that the way back is short.
				return Middle(hub);
			}
			switch (flow.Path)
			{
				case FlowPath.Round:
				case FlowPath.Winding:
				{
					bool winds = flow.Path == FlowPath.Winding;
					if (i == last || !winds && node.Role == RoomRole.Hub)
					{
						return new Cell(middle, 0, middle);
					}
					int eighth = winds ? i * 11 / last : i, far = winds ? (middle - 4) * (last - i) / last : 8 + i / 8 * 5;
					int at = (eighth * around & 7) % 8, slant = (at & 1) != 0 ? 7 : 10;
					return new Cell(middle + RoundX[at] * far * slant / 10, 0, middle + RoundZ[at] * far * slant / 10);
				}
				case FlowPath.Along:
					return new Cell(middle + ((i / 2 & 1) * 2 - 1) * around * middle / 3, 0, 6 + (plan.SizeZ - 12) * i / last);
				default:
					return hub != null ? Middle(hub) : new Cell(middle, 0, middle);
			}
		}

		private int Pull(int i) => flow.Path == FlowPath.Free || straight ? 1 : flow.Path == FlowPath.Stacked ? 3 : 2;

		private static Cell Middle(DungeonSpace space) => new Cell(space.MinX + space.SizeX / 2, space.Level, space.MinZ + space.SizeZ / 2);

		/// <summary>The first room from a preset: at the edge of the plot, with an outer wall the way in can come through.</summary>
		private DungeonSpace AttachFirst()
		{
			var blocks = new List<RoomBlock>();
			for (int t = 0; t < 4; t++)
			{
				Choose(RoomRole.Start, null, blocks);
				foreach (RoomBlock block in blocks)
				{
					if (!Fronts(block, out _))
					{
						continue;
					}
					int middle = plan.SizeX / 2, x = middle - block.Layout.SizeX / 2 + random.Range(-3, 3);
					var at = new Cell(x, levels[0], random.Range(3, 5) + inland);
					if (FitsBlock(block, at))
					{
						return CarveBlock(block, RoomRole.Start, at, 0);
					}
				}
			}
			return null;
		}

		/// <summary>Whether a room has a straight outer wall to the south, a cell to each side of it and nothing in front.</summary>
		private static bool Fronts(RoomBlock block, out Cell at)
		{
			foreach (Cell c in block.Doors[2])
			{
				if (c.Y != 0)
				{
					continue;
				}
				bool free = true;
				foreach (Cell other in block.Cells)
				{
					free &= other.Z >= c.Z || Math.Abs(other.X - c.X) > 1;
				}
				if (free)
				{
					at = c;
					return true;
				}
			}
			at = default;
			return false;
		}

		/// <summary>Keeps the ground before the entrance free until everything is laid.</summary>
		private void Forecourt(DungeonSpace start)
		{
			for (int x = start.MinX - 1; x <= start.MinX + start.SizeX; x++)
			{
				int front = start.MinZ;
				while (front < start.MinZ + start.SizeZ && !Column(x, front) && !Column(x - 1, front) && !Column(x + 1, front))
				{
					front++;
				}
				for (int z = 0; z < front; z++)
				{
					for (int y = 0; y < plan.SizeY; y++)
					{
						var c = new Cell(x, y, z);
						if (plan.IsEmpty(c))
						{
							plan.At(c).Use = CellUse.Air;
							plan.At(c).Space = start.Id;
							held.Add((start.Id, c));
						}
					}
				}
			}
		}

		private bool Column(int x, int z)
		{
			for (int y = 0; y < plan.SizeY; y++)
			{
				if (!plan.IsEmpty(new Cell(x, y, z)))
				{
					return true;
				}
			}
			return false;
		}

		// ── The extra ways of a stretch ───────────────────────────────

		private void ExtraWays(int stretch)
		{
			var rooms = new List<DungeonSpace>();
			foreach (FlowNode node in nodes)
			{
				if (node.Space != null && node.Stretch == stretch && node.Role != RoomRole.Start)
				{
					rooms.Add(node.Space);
				}
			}
			foreach (FlowArc arc in stretchArcs[stretch].Arcs)
			{
				int last = rooms.Count - 1, from = (arc.From * last + 50) / 100, to = (arc.To * last + 50) / 100;
				if (last < 2 || from == to || rooms[from].Role == RoomRole.Boss || rooms[to].Role == RoomRole.Boss || rooms[from].Zone != rooms[to].Zone)
				{
					continue;
				}
				DungeonSpace a = rooms[from], b = rooms[to];
				now = looks[a.Id].Indoors;
				reuse = now;
				nowOpen = false;
				switch (arc.Kind)
				{
					case FlowArcKind.Loop:
						if (loopsLeft > 0 && Close(a, b, false, 22))
						{
							Ringed(a.Zone);
							loopsLeft--;
						}
						break;
					case FlowArcKind.Home:
						if (homesLeft > 0 && Close(a, b, true, 26))
						{
							Ringed(a.Zone);
							homesLeft--;
						}
						break;
					case FlowArcKind.Chest:
						Way(a, b, RoomRole.Treasure, true, 1);
						break;
					case FlowArcKind.Guarded:
						Way(a, b, RoomRole.Normal, false, 1);
						break;
					case FlowArcKind.Long:
						Way(a, b, RoomRole.Rest, false, 2);
						break;
				}
			}
		}

		private void Ringed(int zone)
		{
			if (!loopZones.Contains(zone))
			{
				loopZones.Add(zone);
			}
		}

		/// <summary>A way from one room to another through rooms of its own; the rooms stay as a side way when the end is not reached.</summary>
		private void Way(DungeonSpace a, DungeonSpace b, RoomRole role, bool home, int length)
		{
			DungeonSpace at = a;
			for (int i = 0; i < length && sidesLeft > 0; i++)
			{
				DungeonSpace next = Attach(new Wish { Role = i == 0 ? role : RoomRole.Normal, Level = b.Level, Zone = a.Zone, Parents = new List<DungeonSpace> { at }, Toward = Middle(b), Pull = 4 });
				if (next == null)
				{
					break;
				}
				sidesLeft--;
				at = next;
			}
			if (at != a && Close(at, b, home, 18))
			{
				Ringed(a.Zone);
			}
		}

		/// <summary>Joins two rooms that stand: by a door where they touch, else by a corridor that costs no more than <paramref name="most"/>.</summary>
		private bool Close(DungeonSpace far, DungeonSpace near, bool oneWay, int most)
		{
			if (far == near || joins.Contains((far.Id, near.Id)) || joins.Contains((near.Id, far.Id)))
			{
				return false;
			}
			if (Touch(far, near, out Cell at, out int side))
			{
				EdgeKind kind = oneWay ? EdgeKind.OneWay : EdgeKind.Arch;
				plan.SetEdge(at, side, kind);
				plan.Doors.Add(new DungeonDoor { Kind = kind, From = at, Side = side });
				joins.Add((far.Id, near.Id));
				return true;
			}
			return Join(far, near, most, oneWay);
		}

		/// <summary>The best place for a door between two rooms that stand wall to wall.</summary>
		private bool Touch(DungeonSpace far, DungeonSpace near, out Cell at, out int side)
		{
			at = default;
			side = -1;
			int best = int.MaxValue;
			foreach (Cell c in far.Floors)
			{
				for (int k = 0; k < 4; k++)
				{
					Cell n = c.Step(k);
					if (plan[n].Space != near.Id || !Doorway(far, c, k) || !Doorway(near, n, Sides.Back(k)))
					{
						continue;
					}
					int along = (k + 1) & 3;
					if (Taken(c.Step(along), k) || Taken(c.Step(along, -1), k))
					{
						continue;
					}
					int cost = random.Range(0, 9);
					if (cost < best)
					{
						best = cost;
						at = c;
						side = k;
					}
				}
			}
			return side >= 0;
		}

		/// <summary>Whether a door may be on that side of a room's cell, whatever lies behind.</summary>
		private bool Doorway(DungeonSpace room, Cell c, int side)
		{
			if (plan[c].Use != CellUse.Floor || plan[c][side] != EdgeKind.Undecided)
			{
				return false;
			}
			if (!doorSides.TryGetValue(room.Id, out List<RouteEnd> doors))
			{
				return true;
			}
			foreach (RouteEnd end in doors)
			{
				if (end.Inside == c && end.Side == side)
				{
					return true;
				}
			}
			return false;
		}

		// ── After the boss ────────────────────────────────────────────

		/// <summary>Out of the boss's room by another door, to what it guarded, and from there straight back to where one came from.</summary>
		private void AfterTheBoss()
		{
			DungeonSpace boss = plan.Spaces[plan.BossSpace], start = plan.Spaces[plan.StartSpace];
			var homes = new List<DungeonSpace> { start };
			if (hub != null)
			{
				homes.Insert(Quarters(boss, hub) <= Quarters(boss, start) ? 0 : 1, hub);
			}
			now = looks[boss.Id].Indoors;
			reuse = now;
			nowOpen = false;
			bool exits = exitSides.TryGetValue(boss.Id, out List<RouteEnd> sides) && sides.Count > 0;
			var wish = new Wish { Role = RoomRole.Treasure, Level = boss.Level, Zone = boss.Zone, Parents = new List<DungeonSpace> { boss }, Toward = Middle(homes[0]), Pull = 3, Exit = exits, Tries = 200 };
			DungeonSpace reward = Attach(wish);
			if (reward == null && exits)
			{
				// By another door, then.
				wish.Exit = false;
				reward = Attach(wish);
			}
			if (reward == null)
			{
				Shape(RoomRole.Treasure, true, boss.Level, out RoomShape shape, out int sizeX, out int sizeZ, out int height);
				reward = Place(RoomRole.Treasure, shape, sizeX, sizeZ, height, boss.Level, boss.Zone, wish.Parents, -1, true, 60);
			}
			bool home = false;
			foreach (DungeonSpace to in homes)
			{
				// Right behind the boss's door already.
				home = home || Distances(boss.Id)[to.Id] <= 2;
			}
			foreach (DungeonSpace to in homes)
			{
				home = home || Close(reward ?? boss, to, true, HomeSteps - 4);
			}
			if (reward != null && !home)
			{
				// Not from there: from the boss's own room, then, as it always was.
				foreach (DungeonSpace to in homes)
				{
					home = home || Close(boss, to, true, HomeSteps);
				}
			}
			foreach (DungeonSpace to in homes)
			{
				// A long way back is better than all of the way back.
				home = home || Close(reward ?? boss, to, true, HomeSteps * 2) || Close(boss, to, true, HomeSteps * 2);
			}
			if (home)
			{
				homesLeft--;
			}
			if (reward == null)
			{
				Missing += 4;
				plan.Notes.Add("There was no room for a chest behind the boss.");
			}
			if (!home)
			{
				Missing += 8;
				plan.Notes.Add("There is no short way back from the boss.");
			}
		}

		// ── Off the way ───────────────────────────────────────────────

		private void SideWays()
		{
			int wanted = sidesLeft, placed = 0;
			for (int i = 0; i < wanted; i++)
			{
				RoomRole role = i % 3 == 0 ? RoomRole.Treasure : i % 5 == 4 ? RoomRole.Rest : RoomRole.Normal;
				var parents = new List<DungeonSpace>();
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.IsRoom && space.Id != plan.BossSpace && space.Id != plan.StartSpace && space.Role != RoomRole.Treasure)
					{
						parents.Add(space);
					}
				}
				random.Shuffle(parents);
				if (areas.Count > 0 && random.Chance(0.6f))
				{
					// A great area has more doors than any room, and every one that leads somewhere is worth climbing to.
					AreasFirst(parents);
				}
				if (parents.Count > 5)
				{
					parents.RemoveRange(5, parents.Count - 5);
				}
				bool done = false;
				KitStretch kit = NextLeft();
				foreach (DungeonSpace parent in parents)
				{
					SideLook(kit, parent, ref role);
					var one = new List<DungeonSpace> { parent };
					bool great = AreaDesign.OfPreset(parent.Preset) != null;
					// Off a great area at any height it has gates.
					int level = parent.Level + (great ? random.Range(0, parent.Height * 3 / 4) : random.Chance(0.4f) ? random.Range(-1, 1) : 0);
					DungeonSpace room = random.Chance(settings.Presets) ? Attach(new Wish { Role = role, Level = level, Zone = parent.Zone, Parents = one, Toward = Middle(parent), Pull = 1, Tries = great ? 120 : 40 }) : null;
					if (room == null)
					{
						Shape(role, true, parent.Level, out RoomShape shape, out int sizeX, out int sizeZ, out int height);
						room = Place(role, shape, sizeX, sizeZ, height, level, parent.Zone, one, -1, false, 16);
					}
					if (room != null)
					{
						done = true;
						break;
					}
				}
				if (done)
				{
					placed++;
				}
				else if (kit != null)
				{
					left.Add(kit);
				}
			}
			if (placed < wanted)
			{
				plan.Notes.Add($"{settings.SideRooms - wanted + placed} of {settings.SideRooms} side rooms fitted.");
			}
		}

		/// <summary>More ways back that open from their far end, from the keys' rooms.</summary>
		private void Homes()
		{
			for (int i = nodes.Count - 2; i > 1 && homesLeft > 0; i--)
			{
				if (nodes[i].Key < 0)
				{
					continue;
				}
				DungeonSpace far = nodes[i].Space, near = hub != null && hub != far ? hub : nodes[0].Space;
				if (near.Zone <= far.Zone && Apart(far.Id, near.Id) >= 4 && Close(far, near, true, 30))
				{
					homesLeft--;
				}
			}
			if (homesLeft > 0)
			{
				plan.Notes.Add($"{settings.Shortcuts - homesLeft} of {settings.Shortcuts} ways back fitted.");
			}
		}

		/// <summary>Loops: one in every stretch large enough for it, and what else was asked for where there are some already.</summary>
		private void Rings()
		{
			if (settings.Loops <= 0)
			{
				return;
			}
			var counts = new int[settings.LockedDoors + 1];
			foreach (DungeonSpace space in plan.Spaces)
			{
				counts[space.Zone] += space.IsRoom && space.Role != RoomRole.Secret ? 1 : 0;
			}
			for (int zone = 0; zone < counts.Length; zone++)
			{
				if (counts[zone] >= 4 && !loopZones.Contains(zone) && Ring(zone, 36))
				{
					loopsLeft--;
					Ringed(zone);
				}
			}
			for (int i = 0; i < loopZones.Count && loopsLeft > 0; i++)
			{
				// Two knots of loops, no more: elsewhere one can tell the way.
				while (i < 2 && loopsLeft > 0 && Ring(loopZones[i]))
				{
					loopsLeft--;
				}
			}
			for (int zone = 0; zone < counts.Length && loopsLeft > 0; zone++)
			{
				while (loopsLeft > 0 && Ring(zone))
				{
					loopsLeft--;
				}
			}
			if (loopsLeft > 0)
			{
				plan.Notes.Add($"{settings.Loops - loopsLeft} of {settings.Loops} loops fitted.");
			}
		}

		/// <summary>One loop more in a stretch, between the two rooms that it saves the most walking for what it costs.</summary>
		private bool Ring(int zone, int most = 16)
		{
			var pairs = new List<(DungeonSpace a, DungeonSpace b, long cost)>();
			foreach (DungeonSpace a in plan.Spaces)
			{
				if (!a.IsRoom || a.Zone != zone || Private(a) || a.Role == RoomRole.Secret)
				{
					continue;
				}
				int[] far = Distances(a.Id);
				foreach (DungeonSpace b in plan.Spaces)
				{
					if (b.Id <= a.Id || !b.IsRoom || b.Zone != zone || Private(b) || b.Role == RoomRole.Secret)
					{
						continue;
					}
					int apart = Quarters(a, b), steps = far[b.Id];
					if (apart < 14 * 14 * 4 && steps >= 2)
					{
						bool touch = Touch(a, b, out _, out _);
						if (steps >= (touch ? 2 : 3))
						{
							pairs.Add((a, b, (touch ? 0 : 400 + apart) - Math.Min(steps, 9) * 12 + random.Range(0, 30)));
						}
					}
				}
			}
			DungeonCost.Sort(pairs, p => p.cost);
			for (int i = 0; i < Math.Min(most / 2, pairs.Count); i++)
			{
				if (Close(pairs[i].a, pairs[i].b, false, most))
				{
					return true;
				}
			}
			return false;
		}

		// ── The last touches ──────────────────────────────────────────

		/// <summary>A cell beside every long straight corridor, halfway, so that none is a mere tube.</summary>
		private void Bend()
		{
			foreach (DungeonSpace corridor in plan.Spaces)
			{
				if (corridor.IsRoom)
				{
					continue;
				}
				var flats = new List<Cell>(corridor.Floors);
				int from = 0;
				for (int i = 1; i <= flats.Count; i++)
				{
					if (i < flats.Count && i > from && Follows(flats, i) && (i - from < 2 || Heading(flats[i - 1], flats[i]) == Heading(flats[i - 2], flats[i - 1])) && Narrow(corridor, flats[i], Heading(flats[i - 1], flats[i])))
					{
						continue;
					}
					if (i - from > 5)
					{
						Widen(corridor, flats, from, i);
					}
					from = i;
				}
			}
		}

		private static bool Follows(List<Cell> cells, int i) => Heading(cells[i - 1], cells[i]) >= 0;

		private static int Heading(Cell a, Cell b)
		{
			for (int side = 0; side < 4; side++)
			{
				if (a.Step(side) == b)
				{
					return side;
				}
			}
			return -1;
		}

		private bool Narrow(DungeonSpace corridor, Cell c, int side)
		{
			int right = (side + 1) & 3;
			return plan[c.Step(right)].Space != corridor.Id && plan[c.Step(right, -1)].Space != corridor.Id;
		}

		private void Widen(DungeonSpace corridor, List<Cell> flats, int from, int to)
		{
			int middle = (from + to) / 2;
			for (int k = 0; k < to - from; k++)
			{
				int i = middle + ((k & 1) == 0 ? k / 2 : -k / 2 - 1);
				if (i <= from || i >= to - 1)
				{
					continue;
				}
				int side = (Heading(flats[i - 1], flats[i]) + (random.Range(0, 1) == 0 ? 1 : 3)) & 3;
				for (int both = 0; both < 2; both++, side ^= 2)
				{
					if (!CanWiden(flats[i], side))
					{
						continue;
					}
					Cell c = flats[i].Step(side);
					plan.At(c).Use = CellUse.Floor;
					plan.At(c).Space = corridor.Id;
					corridor.Floors.Add(c);
					SameKit(flats[i], c);
					plan.SetEdge(flats[i], side, EdgeKind.Open);
					Reach(corridor, c);
					return;
				}
			}
		}

		/// <summary>How many broken floors would have a room under them already.</summary>
		private int Under()
		{
			int found = 0;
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
						found++;
						break;
					}
				}
			}
			return found;
		}

		/// <summary>Whether a floor cell may be broken: it is not a way in or a stair's end, and there is a floor to land on in a room one may be in already.</summary>
		private bool Drops(DungeonSpace room, Cell c)
		{
			CellState s = plan[c];
			if (c.Y == 0 || s.Use != CellUse.Floor || s.Rise != 0 || s.Cut != CellCut.None || IsFlightEnd(c) || HasDoor(c) || Stands(c))
			{
				return false;
			}
			if (room.Preset != null)
			{
				for (int side = 0; side < 4; side++)
				{
					// Not at either end of a step, nor on the way off one.
					Cell n = c.Step(side);
					if (plan[n].Use == CellUse.Step || plan[n.Up(-1)].Use == CellUse.Step || plan[n].Space == room.Id && plan[n].Rise > 0)
					{
						return false;
					}
					for (Cell up = n.Up(); plan[up].Space == room.Id; up = up.Up())
					{
						// Nor where one lands from a ledge.
						if (DungeonPlan.IsFloor(plan[up].Use))
						{
							return false;
						}
					}
				}
				foreach (DungeonPier pier in plan.Piers)
				{
					if (pier.Corner.Y == c.Y && (pier.Corner.X == c.X || pier.Corner.X == c.X + 1) && (pier.Corner.Z == c.Z || pier.Corner.Z == c.Z + 1))
					{
						return false;
					}
				}
			}
			Cell below = c.Up(-1);
			DungeonSpace lower = plan.SpaceAt(below);
			if (lower == null || !lower.IsRoom || lower == room || lower.Role == RoomRole.Boss || lower.Role == RoomRole.Secret || lower.Role == RoomRole.Start || lower.Zone > room.Zone)
			{
				return false;
			}
			for (int i = 0; i < plan.Holes.Count && shelf != null; i++)
			{
				if (plan.Holes[i].Landing == c)
				{
					return false;
				}
			}
			// Only down to a floor one storey below: a longer fall is a death, not a way.
			return plan[below].Use == CellUse.Floor && plan[below].Cut == CellCut.None && !IsFlightEnd(below) && !HasDoor(below) && !Stands(below);
		}

		/// <summary>The holes the presets draw, where a room has come to lie under them.</summary>
		private void Break()
		{
			foreach (Cell c in broken)
			{
				DungeonSpace room = plan.SpaceAt(c);
				if (settings.Holes > plan.Holes.Count && Drops(room, c) && Whole(room, c))
				{
					Drop(c);
				}
			}
		}

		private void Drop(Cell c)
		{
			plan.At(c).Use = CellUse.Hole;
			plan.Holes.Add(new DungeonHole { Top = c, Landing = c.Up(-1) });
			for (int i = plan.RoomMarks.Count - 1; i >= 0; i--)
			{
				if (plan.RoomMarks[i].Cell == c)
				{
					plan.RoomMarks.RemoveAt(i);
				}
			}
		}

		/// <summary>How many windows into other rooms a dungeon has at the most.</summary>
		private const int MostWindows = 2;

		/// <summary>
		/// Where rooms stand wall to wall, one looks from the first of them into those one has yet to come to: the boss's
		/// before any other, then the great room, then what lies behind the next lock.
		/// </summary>
		private void Windows()
		{
			var found = new List<(Cell at, int side, int run, int score)>();
			int half = nodes.Count / 2;
			foreach (DungeonSpace room in plan.Spaces)
			{
				if (!room.IsRoom || room.Role == RoomRole.Secret || room.Id == plan.BossSpace)
				{
					continue;
				}
				// A room off the way counts as the middle of the stretch it is off.
				int i = nodes.FindIndex(node => node.Space == room);
				i = i >= 0 ? i : room.Zone * 2 < settings.LockedDoors ? half - 1 : half;
				foreach (Cell c in room.Floors)
				{
					for (int side = 0; side < 4; side++)
					{
						int score = Seen(room, i, half, plan.SpaceAt(c.Step(side)));
						int along = (side + 1) & 3, run = 0;
						bool Can(Cell at) => plan[at].Space == room.Id && plan[at.Step(side)].Space == plan[c.Step(side)].Space && plan[at][side] == EdgeKind.Wall
							&& !Stands(at) && !Stands(at.Step(side)) && DungeonValidator.CanWindow(plan, at, side);
						if (score < 0 || !Can(c))
						{
							continue;
						}
						while (run < DungeonValidator.LongestWindow && Can(c.Step(along, run)))
						{
							run++;
						}
						// Best from above, over the whole of the room, and wide.
						found.Add((c, side, run, score + (plan[c.Step(side)].Use == CellUse.Air ? 6 : 0) + run * 3 + random.Range(0, 4)));
					}
				}
			}
			DungeonCost.Sort(found, one => -one.score);
			var from = new List<int>();
			var into = new List<int>();
			foreach ((Cell at, int side, int run, int _) in found)
			{
				int here = plan[at].Space, there = plan[at.Step(side)].Space;
				if (from.Count == MostWindows)
				{
					break;
				}
				if (from.Contains(here) || into.Contains(there))
				{
					continue;
				}
				int along = (side + 1) & 3;
				bool free = plan[at.Step(along, -1)][side] != EdgeKind.Window && plan[at.Step(along, run)][side] != EdgeKind.Window;
				for (int k = 0; k < run; k++)
				{
					free &= DungeonValidator.CanWindow(plan, at.Step(along, k), side);
				}
				if (!free)
				{
					continue;
				}
				for (int k = 0; k < run; k++)
				{
					plan.SetEdge(at.Step(along, k), side, EdgeKind.Window);
				}
				from.Add(here);
				into.Add(there);
			}
		}

		/// <summary>How much it is worth to see one room from another on the way; below 0 for nothing.</summary>
		private int Seen(DungeonSpace from, int place, int half, DungeonSpace to)
		{
			if (to == null || to == from || !to.IsRoom || to.Role == RoomRole.Secret || to.Role == RoomRole.Start)
			{
				return -1;
			}
			if (to.Id == plan.BossSpace)
			{
				return place < half ? 60 : 20;
			}
			if (joins.Contains((from.Id, to.Id)) || joins.Contains((to.Id, from.Id)))
			{
				// One is about to walk in there.
				return -1;
			}
			return to == hub && place < half ? 40 : to.Zone > from.Zone ? 25 : to.Role == RoomRole.Treasure ? 15 : -1;
		}

		/// <summary>Numbers the rooms on the way as they are come to, those between two others among them.</summary>
		private void Order()
		{
			var way = new List<DungeonSpace>();
			for (int i = 0; i < nodes.Count; i++)
			{
				if (i > 0)
				{
					foreach (DungeonSpace space in plan.Spaces)
					{
						if (space.Role == RoomRole.Passage && !way.Contains(space) && space.Id < nodes[i].Space.Id && space.Id > nodes[i - 1].Space.Id)
						{
							way.Add(space);
						}
					}
				}
				way.Add(nodes[i].Space);
			}
			for (int i = 0; i < way.Count; i++)
			{
				way[i].MainIndex = i;
			}
		}
	}
}
