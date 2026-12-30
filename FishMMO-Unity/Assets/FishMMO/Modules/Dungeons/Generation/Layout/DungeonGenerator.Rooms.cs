using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A room preset turned and stretched one way, with what is asked of it over and over while a place for it is looked for.</summary>
	internal sealed class RoomBlock
	{
		public readonly RoomPreset Preset;
		public readonly int Turn, ExtraX, ExtraZ;
		public readonly RoomLayout Layout;
		/// <summary>In storeys, with the open air over a place under the sky.</summary>
		public readonly int Height;
		/// <summary>Every cell it takes, and of these the air that is not drawn but goes with a place under the sky.</summary>
		public readonly List<Cell> Cells = new List<Cell>(), Sky = new List<Cell>();
		/// <summary>Where doors may be, by the side they are on.</summary>
		public readonly List<Cell>[] Doors = { new List<Cell>(), new List<Cell>(), new List<Cell>(), new List<Cell>() };
		public readonly int DoorCount, TopFloor;
		public readonly bool Exits, Open;
		/// <summary>What one would call its outline from inside: straight, angled, cut or round.</summary>
		public readonly int Outline;

		public RoomBlock(RoomPreset preset, int turn, int extraX, int extraZ, bool open)
		{
			Preset = preset;
			Turn = turn;
			ExtraX = extraX;
			ExtraZ = extraZ;
			Open = open;
			Layout = preset.Lay(turn, extraX, extraZ);
			int ground = 0;
			bool cut = false;
			for (int y = 0; y < Layout.Levels; y++)
			{
				for (int z = 0; z < Layout.SizeZ; z++)
				{
					for (int x = 0; x < Layout.SizeX; x++)
					{
						var c = new Cell(x, y, z);
						RoomCell cell = Layout.At(c);
						if (cell.Use == CellUse.Empty)
						{
							continue;
						}
						Cells.Add(c);
						ground += Layout.Use(c.Up(-1)) == CellUse.Empty ? 1 : 0;
						cut |= cell.Cut != CellCut.None;
						if (cell.Use != CellUse.Floor)
						{
							continue;
						}
						TopFloor = y;
						for (int side = 0; side < 4; side++)
						{
							Exits |= Layout.ExitSide(c, side);
							if (Layout.DoorSide(c, side) && !Taken(c))
							{
								Doors[side].Add(c);
								DoorCount++;
							}
						}
					}
				}
			}
			Height = Layout.Levels;
			if (open)
			{
				// Two storeys of cliff over the highest ground, and nothing but air between.
				Height = Math.Max(Layout.Levels, TopFloor + 2);
				for (int i = 0, drawn = Cells.Count; i < drawn; i++)
				{
					for (Cell up = Cells[i].Up(); up.Y < Height && Layout.Use(up) == CellUse.Empty; up = up.Up())
					{
						Sky.Add(up);
					}
				}
				Cells.AddRange(Sky);
			}
			Outline = Layout.Arcs.Count > 0 ? 3 : cut ? 2 : ground * 100 < Layout.SizeX * Layout.SizeZ * 85 ? 1 : 0;
		}

		private bool Taken(Cell c)
		{
			foreach (DungeonLandmark landmark in Layout.Landmarks)
			{
				if (landmark.Cell == c)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>How many cells across, both ways, a level and empty piece of its floor is with so many storeys over it: what a boss has to turn in.</summary>
		public int Across(int storeys)
		{
			int best = 0;
			bool Free(Cell c, int rise)
			{
				if (Layout.Use(c) != CellUse.Floor)
				{
					return false;
				}
				RoomCell cell = Layout.At(c);
				if (cell.Rise != rise || cell.Cut != CellCut.None || Taken(c))
				{
					return false;
				}
				for (int up = 1; up < storeys + (rise > 0 ? 1 : 0); up++)
				{
					if (Layout.Use(c.Up(up)) != CellUse.Air && !Open)
					{
						return false;
					}
				}
				return true;
			}
			int Run(Cell c, int side, int rise)
			{
				int run = 0;
				for (Cell n = c.Step(side); Free(n, rise); n = n.Step(side))
				{
					run++;
				}
				return run;
			}
			foreach (Cell c in Cells)
			{
				int rise = Layout.Inside(c) ? Layout.At(c).Rise : 0;
				if (Free(c, rise))
				{
					best = Math.Max(best, Math.Min(1 + Run(c, 0, rise) + Run(c, 2, rise), 1 + Run(c, 1, rise) + Run(c, 3, rise)));
				}
			}
			return best;
		}
	}

	/// <summary>The rooms one dungeon may be made of, each way of laying them worked out once. Not for more than one thread.</summary>
	internal sealed class RoomShelf
	{
		private readonly RoomLibrary library;
		private readonly DungeonStyle style;
		private readonly Dictionary<(string, int), RoomBlock> blocks = new Dictionary<(string, int), RoomBlock>();
		private readonly Dictionary<int, List<RoomPreset>> lists = new Dictionary<int, List<RoomPreset>>();

		private readonly Dictionary<string, RoomPreset> areas = new Dictionary<string, RoomPreset>();

		/// <summary>The dungeon's own number.</summary>
		public readonly ulong Seed;

		public RoomShelf(DungeonSettings settings, ulong seed)
		{
			Seed = seed;
			library = RoomLibrary.Shared.With(settings.OwnRooms);
			style = settings.Style;
		}

		/// <summary>Whether there is a single room in it.</summary>
		public bool Any => library.All.Count > 0;

		public List<RoomPreset> For(RoomRole role, SpaceForm form)
		{
			int key = (int)role * 4 + (int)form;
			if (!lists.TryGetValue(key, out List<RoomPreset> list))
			{
				lists[key] = list = new List<RoomPreset>();
				library.For(role, style, form, list);
			}
			return list;
		}

		/// <summary>Whether the game has rooms of its own for a use in this dungeon.</summary>
		public bool HasOwn(RoomRole role) => DungeonAddOn.HasOwn(library, role);

		/// <summary>These rooms, or null.</summary>
		public List<RoomPreset> Own(RoomRole role, SpaceForm form, List<string> used) => HasOwn(role) ? DungeonAddOn.Current.Rooms(library, role, form, used) : null;

		/// <summary>How often the great areas have been laid anew.</summary>
		private int version;

		/// <summary>Has every great area asked for from now on laid differently.</summary>
		public void NewAreas()
		{
			version++;
			areas.Clear();
		}

		/// <summary>A great area of a kind and a size, or null when these numbers give none. Laid once.</summary>
		public RoomPreset Area(AreaDesign design, in AreaWish wish, ulong seed)
		{
			seed = version == 0 ? seed : DungeonRandom.Mix(seed, (ulong)version);
			string key = $"{design.PresetName} {wish.SizeX}x{wish.SizeZ}x{wish.Levels} {seed}";
			if (!areas.TryGetValue(key, out RoomPreset area))
			{
				RoomLayout layout = AreaPlanner.Lay(design, wish, seed, out _);
				areas[key] = area = layout != null ? RoomPreset.Of(design, key, layout) : null;
			}
			return area;
		}

		private readonly Dictionary<(bool, int, int, int), List<RoomPreset>> arenas = new Dictionary<(bool, int, int, int), List<RoomPreset>>();

		/// <summary>How many rooms for bosses, or for champions, are laid for one dungeon to choose from.</summary>
		private const int Arenas = 6;

		/// <summary>Rooms for bosses or for champions that this dungeon alone has.</summary>
		/// <param name="levels">How many storeys high they are at the most, and which storey their galleries are on at the most.</param>
		/// <param name="room">How many cells across the one who waits there needs, 0 for as many as anybody.</param>
		public List<RoomPreset> Fights(bool boss, int levels, int highest, int room)
		{
			(bool, int, int, int) key = (boss, levels, highest, room);
			if (!arenas.TryGetValue(key, out List<RoomPreset> list))
			{
				arenas[key] = list = new List<RoomPreset>();
				ulong own = DungeonRandom.Mix(Seed, boss ? 0xA4F0UL : 0xA4F1UL);
				var numbers = new DungeonRandom(own);
				for (int i = 0; i < Arenas * 5 && list.Count < Arenas; i++)
				{
					ArenaWish wish = ArenaWish.Of(boss, levels, highest, room, numbers);
					RoomLayout layout = AreaPlanner.Lay(wish, DungeonRandom.Mix(own, (ulong)i));
					if (layout != null && !list.Exists(other => other.Id == wish.Name))
					{
						list.Add(RoomPreset.Of(wish.Name, $"{wish.Name} {boss} {levels} {highest} {i}", layout));
					}
				}
			}
			return list;
		}

		private readonly Dictionary<(int, int), List<RoomPreset>> links = new Dictionary<(int, int), List<RoomPreset>>();

		/// <summary>How many of each kind of linking chamber are laid for one dungeon to choose from.</summary>
		private const int LinksOfAKind = 2;

		/// <summary>Chambers between two rooms that this dungeon alone has.</summary>
		/// <param name="kinds">Their numbers; empty for all.</param>
		public List<RoomPreset> Links(List<int> kinds, int levels, int highest)
		{
			if (!links.TryGetValue((levels, highest), out List<RoomPreset> list))
			{
				links[(levels, highest)] = list = new List<RoomPreset>();
				ulong own = DungeonRandom.Mix(Seed, 0x117BUL);
				for (int k = LinkWish.First; k <= LinkWish.Last; k++)
				{
					if (kinds.Count > 0 && !kinds.Contains(k) || !LinkWish.Fits((LinkKind)k, levels, highest))
					{
						continue;
					}
					var numbers = new DungeonRandom(DungeonRandom.Mix(own, (ulong)k));
					for (int i = 0, laid = 0; i < LinksOfAKind * 5 && laid < LinksOfAKind; i++)
					{
						LinkWish wish = LinkWish.Of((LinkKind)k, levels, highest, numbers);
						RoomLayout layout = LinkPlanner.Lay(wish, DungeonRandom.Mix(own, (ulong)(k * 64 + i)));
						if (layout != null)
						{
							list.Add(RoomPreset.Of(wish.Name, $"{wish.Name} {levels} {highest} {i}", layout));
							laid++;
						}
					}
				}
			}
			return list;
		}

		public RoomBlock Block(RoomPreset preset, int turn, int extraX, int extraZ, bool open)
		{
			(string, int) key = (preset.Key, ((extraX * 64 + extraZ) * 8 + turn) * 2 + (open ? 1 : 0));
			if (!blocks.TryGetValue(key, out RoomBlock block))
			{
				blocks[key] = block = new RoomBlock(preset, turn, extraX, extraZ, open);
			}
			return block;
		}
	}

	/// <summary>The part of the builder that puts rooms drawn from presets into the plan.</summary>
	internal sealed partial class DungeonBuilder
	{
		/// <summary>What is wanted of a room, and where.</summary>
		private sealed class Wish
		{
			public RoomRole Role;
			public int Level, Zone, Lock = -1;
			public List<DungeonSpace> Parents;
			/// <summary>What it should be near, in cells, and how much that matters.</summary>
			public Cell Toward;
			public int Pull;
			/// <summary>Only through the way out after the boss.</summary>
			public bool Exit;
			public int Tries = 70;
		}

		/// <summary>A place found for a room.</summary>
		private struct Spot
		{
			public int Score;
			public RoomBlock Block;
			public Cell At;
			public DungeonSpace Parent;
			public Cell Out;
			public int Side, Gap;
		}

		/// <summary>How much less often a preset is taken again next to one that was not used yet.</summary>
		private const int Again = 64;
		private const int Chosen = 6, Kept = 5;

		private readonly RoomShelf shelf;
		/// <summary>By space, for rooms from presets: where doors may be, where the way out after the boss may be, and the storey it was entered on. Only ever asked.</summary>
		private readonly Dictionary<int, List<RouteEnd>> doorSides = new Dictionary<int, List<RouteEnd>>(), exitSides = new Dictionary<int, List<RouteEnd>>();
		private readonly Dictionary<int, int> entered = new Dictionary<int, int>(), outlines = new Dictionary<int, int>();
		private readonly List<string> usedPresets = new List<string>();
		/// <summary>Holes that need a room under them, which is not there yet.</summary>
		private readonly List<Cell> broken = new List<Cell>();
		private readonly List<Spot> spots = new List<Spot>();
		private readonly List<RouteEnd> outs = new List<RouteEnd>();
		/// <summary>Whether a room of the way to the boss is being laid whose kit is wanted high up or deep down: it keeps to the storey planned for it, and so do the others.</summary>
		private bool nowTiered;
		private int moversBefore, arcsBefore, piersBefore, landmarksBefore, marksBefore, holesBefore, brokenBefore;

		// ── Choosing ──────────────────────────────────────────────────

		/// <summary>Ways of laying a few of the presets for a use, the likeliest first: not used yet, and not like the room before.</summary>
		private void Choose(RoomRole role, DungeonSpace beside, List<RoomBlock> into)
		{
			into.Clear();
			if (areaNow >= 0)
			{
				AreaBlocks(into);
				return;
			}
			if (linking)
			{
				Links(into);
				return;
			}
			if ((role == RoomRole.Boss || role == RoomRole.MiniBoss) && !nowOpen)
			{
				Fights(role == RoomRole.Boss, into);
				if (fighting)
				{
					return;
				}
			}
			SpaceForm form = nowOpen ? SpaceForm.Open : now.Inside;
			List<RoomPreset> left = shelf.Own(role, form, usedPresets) ?? new List<RoomPreset>(shelf.For(role, form));
			int before = beside != null && outlines.TryGetValue(beside.Id, out int outline) ? outline : -1;
			for (int i = 0; i < Chosen && left.Count > 0; i++)
			{
				long all = 0;
				var weights = new long[left.Count];
				for (int k = 0; k < left.Count; k++)
				{
					long weight = Math.Max(1L, (long)((double)left[k].Weight * 65536.0));
					if (settings.Style != DungeonStyle.Any && left[k].Suits(settings.Style))
					{
						// The style's own before those that go anywhere.
						weight *= 3;
					}
					foreach (string used in usedPresets)
					{
						weight = used == left[k].Id ? Math.Max(1L, weight / Again) : weight;
					}
					weights[k] = weight;
					all += weight;
				}
				long at = (long)(random.NextULong() % (ulong)all);
				int pick = 0;
				while (at >= weights[pick])
				{
					at -= weights[pick++];
				}
				RoomPreset preset = left[pick];
				left.RemoveAt(pick);
				for (int k = 0; k < 2; k++)
				{
					RoomBlock block = shelf.Block(preset, random.Range(0, 7), Extra(preset.MostX), Extra(preset.MostZ), nowOpen);
					if (role == RoomRole.Boss && bossCells > 0 && block.Across(bossStoreys) < bossCells)
					{
						// As large as it goes, then.
						block = shelf.Block(preset, random.Range(0, 7), preset.MostX, preset.MostZ, nowOpen);
						if (block.Across(bossStoreys) < bossCells)
						{
							break;
						}
					}
					if (block.DoorCount > 0 && (block.Outline != before || into.Count == 0 || i >= Chosen / 2))
					{
						into.Add(block);
					}
				}
			}
		}

		/// <summary>Whether only rooms laid for this dungeon alone are looked at just now.</summary>
		private bool fighting;

		/// <summary>Whether bosses and champions wait in such rooms: always where there are great areas, else in every other dungeon.</summary>
		private bool OwnFights => !shelf.HasOwn(RoomRole.Boss) && (settings.Areas > 0 || (shelf.Seed >> 7 & 1) == 0);

		private void Fights(bool boss, List<RoomBlock> into)
		{
			if (!OwnFights)
			{
				return;
			}
			var left = new List<RoomPreset>(shelf.Fights(boss, Math.Min(13, settings.Floors + 2), settings.Floors - 1, boss ? bossCells : 0));
			random.Shuffle(left);
			foreach (RoomPreset preset in left)
			{
				RoomBlock block = shelf.Block(preset, random.Range(0, 7), 0, 0, false);
				if (into.Count < Chosen / 2 && !usedPresets.Contains(preset.Id) && (!boss || bossCells == 0 || block.Across(bossStoreys) >= bossCells))
				{
					into.Add(block);
				}
			}
		}

		/// <summary>Whether only chambers laid to lead from room to room are looked at just now.</summary>
		private bool linking;

		private void Links(List<RoomBlock> into)
		{
			var left = new List<RoomPreset>(shelf.Links(settings.LinkKinds, Math.Min(9, settings.Floors + 2), settings.Floors - 1));
			random.Shuffle(left);
			// Of a kind that was not there yet, as long as there is one.
			for (int times = 0; times < 24 && into.Count < Chosen; times++)
			{
				foreach (RoomPreset preset in left)
				{
					if (into.Count >= Chosen || usedPresets.FindAll(used => used == preset.Id).Count != times)
					{
						continue;
					}
					RoomBlock block = shelf.Block(preset, random.Range(0, 7), 0, 0, false);
					if (block.DoorCount > 1)
					{
						into.Add(block);
					}
				}
			}
		}

		/// <summary>How many columns or rows more than it has at least: fewer in a cramped dungeon, more in a grand one.</summary>
		private int Extra(int most)
		{
			if (most <= 0)
			{
				return 0;
			}
			int extra = random.Range(0, most);
			if (settings.RoomScale < 0.95f)
			{
				extra = Math.Min(extra, random.Range(0, most));
			}
			else if (settings.RoomScale > 1.1f)
			{
				extra = Math.Max(extra, random.Range(0, most));
			}
			return extra;
		}

		// ── Finding a place ───────────────────────────────────────────

		private bool FitsBlock(RoomBlock block, Cell at)
		{
			if (block.Preset.Area != null && at.Y != 0)
			{
				// It goes down as far as the dungeon does: nothing can lie under what one falls into.
				return false;
			}
			// The floors of a building in a great hall go on over its highest gate: that is what rooms are joined at, not them.
			if (at.Y < 0 || at.Y + block.Height > plan.SizeY || block.Preset.Area == null && at.Y + block.TopFloor > Math.Max(1, settings.Floors)
				|| at.X < 2 || at.Z < 2 || at.X + block.Layout.SizeX > plan.SizeX - 2 || at.Z + block.Layout.SizeZ > plan.SizeZ - 2)
			{
				return false;
			}
			foreach (Cell c in block.Cells)
			{
				if (!plan.IsEmpty(new Cell(at.X + c.X, at.Y + c.Y, at.Z + c.Z)))
				{
					return false;
				}
			}
			if (!nowOpen)
			{
				return true;
			}
			// Nothing over open ground, nor on the edge of its cliffs.
			for (int y = at.Y + block.Height; y < plan.SizeY; y++)
			{
				for (int z = -1; z <= block.Layout.SizeZ; z++)
				{
					for (int x = -1; x <= block.Layout.SizeX; x++)
					{
						if (!plan.IsEmpty(new Cell(at.X + x, y, at.Z + z)))
						{
							return false;
						}
					}
				}
			}
			return true;
		}

		/// <summary>Where a way may go out of a room, without the sides that are taken.</summary>
		private void Outs(DungeonSpace room, bool exit, List<RouteEnd> into)
		{
			into.Clear();
			if (!exit)
			{
				Ends(room, into);
			}
			else if (exitSides.TryGetValue(room.Id, out List<RouteEnd> exits))
			{
				AddFree(exits, into);
			}
		}

		/// <summary>The doors one gets to only by leaping, and whether what is being laid may lie behind one: nothing on the way to the boss does.</summary>
		private readonly HashSet<Cell> hard = new HashSet<Cell>();
		private bool leaping;

		private void AddFree(List<RouteEnd> from, List<RouteEnd> into)
		{
			foreach (RouteEnd end in from)
			{
				int along = (end.Side + 1) & 3;
				if ((leaping || !hard.Contains(end.Inside)) && plan.IsEmpty(end.Outside) && plan[end.Inside][end.Side] == EdgeKind.Undecided && plan[end.Inside].Use == CellUse.Floor
					&& !Taken(end.Inside.Step(along), end.Side) && !Taken(end.Inside.Step(along, -1), end.Side))
				{
					// Through a tall room means up or down in it, when there is a way out on another storey.
					int cost = entered.TryGetValue(plan[end.Inside].Space, out int storey) && storey == end.Inside.Y ? 2 : 0;
					RouteEnd open = end;
					open.Cost = DungeonCost.Add(cost * DungeonCost.One, DungeonCost.Of(random.Value()));
					into.Add(open);
				}
			}
		}

		/// <summary>Whether a room was entered on a storey and has doors on another.</summary>
		private bool Leads(DungeonSpace room, int storey)
		{
			if (!entered.TryGetValue(room.Id, out int own) || own != storey || !doorSides.TryGetValue(room.Id, out List<RouteEnd> all))
			{
				return false;
			}
			foreach (RouteEnd end in all)
			{
				if (end.Inside.Y != storey)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Puts a room where it is wished for and joins it to one of its parents; null when no preset finds a place.</summary>
		private DungeonSpace Attach(Wish wish)
		{
			spots.Clear();
			var blocks = new List<RoomBlock>();
			DungeonSpace parent = null;
			int joined = flow.Joined + (int)((float)((100 - flow.Joined) * settings.ShortWays));
			bool wall = random.Range(1, 100) <= joined;
			for (int t = 0; t < wish.Tries; t++)
			{
				DungeonSpace next = wish.Parents[t * wish.Parents.Count / wish.Tries];
				if (next != parent)
				{
					if (spots.Count >= Kept)
					{
						break;
					}
					parent = next;
					Outs(parent, wish.Exit, outs);
					Choose(wish.Role, parent, blocks);
				}
				if (outs.Count == 0 || blocks.Count == 0)
				{
					continue;
				}
				RoomBlock block = blocks[t % blocks.Count];
				RouteEnd from = outs[random.Range(0, outs.Count - 1)];
				List<Cell> doors = Facing(block, from);
				for (int k = 1; k < 4 && doors.Count == 0; k++)
				{
					// Turned so that one of its doors faces the way in.
					RoomBlock turned = shelf.Block(block.Preset, block.Turn & 4 | block.Turn + k & 3, block.ExtraX, block.ExtraZ, nowOpen);
					doors = Facing(turned, from);
					block = doors.Count > 0 ? turned : block;
				}
				if (doors.Count == 0)
				{
					continue;
				}
				Cell door = random.Pick(doors);
				// Wall to wall, or a corridor of a few cells, with a flight in it when the storeys ask for one.
				bool close = t * 3 < wish.Tries * 2 ? wall : !wall;
				int gap = 0, climb = 0, aside = 0;
				if (!close)
				{
					int off = wish.Level - (from.Inside.Y - door.Y);
					climb = nowTiered || block.Preset.Area != null || random.Chance(0.6f) ? Math.Max(-1, Math.Min(1, off)) : 0;
					gap = climb != 0 ? random.Range(4, 6) : random.Range(1, 4 + t * 4 / wish.Tries);
					aside = random.Range(-4 - t * 4 / wish.Tries, 4 + t * 4 / wish.Tries);
				}
				Cell to = from.Outside.Step(from.Side, gap).Step((from.Side + 1) & 3, aside).Up(climb);
				var at = new Cell(to.X - door.X, to.Y - door.Y, to.Z - door.Z);
				if (!close && to.Y >= settings.Floors || !FitsBlock(block, at) || t * 6 < wish.Tries * 5 && Twin(block, at, parent))
				{
					continue;
				}
				int score = Math.Abs(at.Y - wish.Level) * (nowTiered ? 45 : 10) + gap * 3 + random.Range(0, 7) + (Leads(parent, from.Inside.Y) ? 12 : 0);
				// The first one drawn, if it can be: small rooms find a place more easily, and would be everywhere.
				score += t % blocks.Count * (wish.Role == RoomRole.Boss || wish.Role == RoomRole.Hub || areaNow >= 0 ? 14 : 3);
				if (wish.Role == RoomRole.Boss || wish.Role == RoomRole.Hub || block.Preset.Area != null)
				{
					// Into the greatest rooms from above, where they can be.
					score += (block.TopFloor - door.Y) * 6;
				}
				if (wish.Role == RoomRole.Boss && !nowOpen && Overlooked(block, at))
				{
					// Where one can look into it long before one gets there.
					score -= 25;
				}
				if (wish.Pull > 0)
				{
					int far = Math.Abs(at.X * 2 + block.Layout.SizeX - wish.Toward.X * 2) + Math.Abs(at.Z * 2 + block.Layout.SizeZ - wish.Toward.Z * 2);
					score += far * wish.Pull / 2;
				}
				Keep(new Spot { Score = score, Block = block, At = at, Parent = parent, Out = from.Inside, Side = from.Side, Gap = gap });
			}
			for (int i = 0; i < spots.Count; i++)
			{
				DungeonSpace room = Settle(spots[i], wish);
				if (room != null)
				{
					return room;
				}
			}
			return null;
		}

		/// <summary>The doors of a room that a way out of another can lead to: for a great area, whose depth is settled, those near its height.</summary>
		private static List<Cell> Facing(RoomBlock block, in RouteEnd from)
		{
			List<Cell> doors = block.Doors[Sides.Back(from.Side)];
			int high = from.Inside.Y;
			return block.Preset.Area == null ? doors : doors.FindAll(door => Math.Abs(door.Y - high) <= 1 && !block.Layout.At(door).Far);
		}

		/// <summary>Whether a room would lie wall to wall with one of the first half of the way, with a wall long enough for a window.</summary>
		private bool Overlooked(RoomBlock block, Cell at)
		{
			for (int i = 1; i * 2 < nodes.Count; i++)
			{
				DungeonSpace room = nodes[i].Space;
				int x = Math.Min(at.X + block.Layout.SizeX, room.MinX + room.SizeX) - Math.Max(at.X, room.MinX);
				int z = Math.Min(at.Z + block.Layout.SizeZ, room.MinZ + room.SizeZ) - Math.Max(at.Z, room.MinZ);
				bool level = at.Y < room.Level + room.Height && room.Level < at.Y + block.Height;
				if (level && room.Form == SpaceForm.Built && (x == 0 && z >= 3 || z == 0 && x >= 3))
				{
					return true;
				}
			}
			return false;
		}

		private int[] distances = new int[0];
		private readonly List<int> reached = new List<int>();
		private int distancesFrom = -1, distancesJoins = -1, distancesSpaces = -1;

		/// <summary>How many spaces along the ways laid so far every space is from one; the last answer is kept until something is joined.</summary>
		private int[] Distances(int from)
		{
			if (distancesFrom == from && distancesJoins == joins.Count && distancesSpaces == plan.Spaces.Count)
			{
				return distances;
			}
			distancesFrom = from;
			distancesJoins = joins.Count;
			distancesSpaces = plan.Spaces.Count;
			if (distances.Length < plan.Spaces.Count)
			{
				distances = new int[plan.Spaces.Count * 2];
			}
			for (int i = 0; i < distances.Length; i++)
			{
				distances[i] = int.MaxValue;
			}
			reached.Clear();
			reached.Add(from);
			distances[from] = 0;
			for (int i = 0; i < reached.Count; i++)
			{
				int at = reached[i];
				foreach ((int a, int b) in joins)
				{
					int other = a == at ? b : b == at ? a : -1;
					if (other >= 0 && other < distances.Length && distances[other] == int.MaxValue)
					{
						distances[other] = distances[at] + 1;
						reached.Add(other);
					}
				}
			}
			return distances;
		}

		/// <summary>Whether the same room would stand close by already: next to it, or no more than three spaces along the way.</summary>
		private bool Twin(RoomBlock block, Cell at, DungeonSpace parent)
		{
			if (!usedPresets.Contains(block.Preset.Id))
			{
				return false;
			}
			int[] along = Distances(parent.Id);
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.Preset != block.Preset.Id)
				{
					continue;
				}
				bool beside = at.X <= space.MinX + space.SizeX + 2 && space.MinX <= at.X + block.Layout.SizeX + 2
					&& at.Z <= space.MinZ + space.SizeZ + 2 && space.MinZ <= at.Z + block.Layout.SizeZ + 2;
				if (beside || along[space.Id] < 3)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Keeps the best few places, the best first.</summary>
		private void Keep(Spot spot)
		{
			int at = spots.Count;
			while (at > 0 && spots[at - 1].Score > spot.Score)
			{
				at--;
			}
			if (at < Kept)
			{
				spots.Insert(at, spot);
				if (spots.Count > Kept)
				{
					spots.RemoveAt(Kept);
				}
			}
		}

		private DungeonSpace Settle(Spot spot, Wish wish)
		{
			DungeonSpace room = CarveBlock(spot.Block, wish.Role, spot.At, wish.Zone);
			EdgeKind kind = wish.Lock >= 0 ? EdgeKind.Locked : EdgeKind.Arch;
			if (spot.Gap == 0)
			{
				Door(new RouteEnd { Inside = spot.Out, Side = spot.Side }, kind, wish.Lock);
				joins.Add((spot.Parent.Id, room.Id));
				entered[room.Id] = spot.Out.Y;
				return room;
			}
			starts.Clear();
			ends.Clear();
			Outs(spot.Parent, wish.Exit, starts);
			Ends(room, ends);
			Route route = Path(16 + Math.Abs(spot.Out.Y - room.Level) * 6);
			if (route == null)
			{
				Uncarve(room);
				return null;
			}
			bool lockAtEnd = wish.Lock >= 0 && random.Chance(0.3f);
			DungeonSpace corridor = Dig(route, lockAtEnd ? spot.Parent.Zone : wish.Zone);
			Door(route.Start, lockAtEnd ? EdgeKind.Arch : kind, wish.Lock);
			Door(route.End, lockAtEnd ? kind : EdgeKind.Arch, wish.Lock);
			joins.Add((spot.Parent.Id, corridor.Id));
			joins.Add((corridor.Id, room.Id));
			entered[room.Id] = route.End.Inside.Y;
			return room;
		}

		/// <summary>The longest a corridor goes on in one line, in cells.</summary>
		private const int Straight = 7;

		/// <summary>The cheapest way from <see cref="starts"/> to <see cref="ends"/> that does not go on and on in one line; the straight one when there is no other.</summary>
		private Route Path(int most)
		{
			Route first = router.Find(starts, ends, most), route = first;
			var closed = new List<Cell>();
			while (route != null && closed.Count < 4 && Tube(route, out Cell middle))
			{
				// Round about there, then.
				plan.At(middle).Use = CellUse.Clipped;
				closed.Add(middle);
				route = router.Find(starts, ends, most + 6);
			}
			foreach (Cell c in closed)
			{
				plan.At(c).Use = CellUse.Empty;
			}
			return route != null && !Tube(route, out _) ? route : first;
		}

		/// <summary>Whether a way goes on and on in one line, and the cell halfway along that.</summary>
		private static bool Tube(Route route, out Cell middle)
		{
			middle = default;
			for (int i = 0, from = 0, run = 1; i < route.Steps.Count; i++)
			{
				if (i > 0 && route.Steps[i] != route.Steps[i - 1])
				{
					from = i;
					run = 1;
				}
				run += route.Climbs[i] != 0 ? 3 : 1;
				if (run > Straight)
				{
					middle = route.Flats[(from + i + 1) / 2];
					return true;
				}
			}
			return false;
		}

		// ── Carving ───────────────────────────────────────────────────

		private DungeonSpace CarveBlock(RoomBlock block, RoomRole role, Cell at, int zone)
		{
			RoomLayout layout = block.Layout;
			var room = new DungeonSpace
			{
				Kit = now.Kit, Form = nowOpen ? SpaceForm.Open : now.Inside,
				Id = plan.Spaces.Count, IsRoom = true, Role = role, Shape = RoomShape.Preset, Zone = zone, Level = at.Y, Height = block.Height,
				MinX = at.X, MinZ = at.Z, SizeX = layout.SizeX, SizeZ = layout.SizeZ, Preset = block.Preset.Id, Turn = block.Turn,
			};
			plan.Spaces.Add(room);
			looks.Add(now);
			arcsBefore = plan.Arcs.Count;
			piersBefore = plan.Piers.Count;
			landmarksBefore = plan.Landmarks.Count;
			marksBefore = plan.RoomMarks.Count;
			moversBefore = plan.Movers.Count;
			holesBefore = plan.Holes.Count;
			brokenBefore = broken.Count;
			Cell In(Cell c) => new Cell(at.X + c.X, at.Y + c.Y, at.Z + c.Z);
			int drawn = block.Cells.Count - block.Sky.Count;
			for (int i = 0; i < block.Cells.Count; i++)
			{
				Cell c = In(block.Cells[i]);
				ref CellState s = ref plan.At(c);
				s.Space = room.Id;
				if (i >= drawn)
				{
					s.Use = CellUse.Air;
					s.Cut = plan[c.Up(-1)].Cut;
					continue;
				}
				RoomCell cell = layout.At(block.Cells[i]);
				s.Use = cell.Use;
				s.Rise = cell.Rise;
				s.Climb = cell.Climb;
				s.StepSide = cell.StepSide;
				s.Cut = cell.Cut;
				s.Wet = cell.Wet;
				s.Rubble = cell.Rubble;
				s.Made = cell.Made;
				if (cell.Use == CellUse.Floor)
				{
					room.Floors.Add(c);
				}
			}
			foreach (RoomStair stair in layout.Stairs)
			{
				Flight(room, In(stair.Foot), stair.Side);
			}
			foreach (DungeonHole hole in layout.Holes)
			{
				if (hole.Landing.Y >= 0)
				{
					plan.Holes.Add(new DungeonHole { Top = In(hole.Top), Landing = In(hole.Landing) });
					continue;
				}
				// Whole until there is something under it.
				plan.At(In(hole.Top)).Use = CellUse.Floor;
				room.Floors.Add(In(hole.Top));
				broken.Add(In(hole.Top));
			}
			foreach (DungeonArc arc in layout.Arcs)
			{
				DungeonArc own = arc;
				own.Inner = In(arc.Inner);
				// Under the sky the cliff goes on up, unless a gallery's own begins there.
				Cell far = own.At(arc.Radius - 1, arc.Radius - 1);
				while (block.Open && plan[far.Up(own.Storeys)].Space == room.Id && plan[far.Up(own.Storeys)].Cut == CellCut.Arc
					&& !layout.Arcs.Exists(other => other.Inner == arc.Inner.Up(own.Storeys)))
				{
					own.Storeys++;
				}
				plan.Arcs.Add(own);
			}
			foreach (RoomLow low in layout.Lows)
			{
				plan.SetEdge(In(low.Cell), low.Side, EdgeKind.Low);
			}
			foreach (DungeonLandmark landmark in layout.Landmarks)
			{
				plan.Landmarks.Add(new DungeonLandmark { Space = room.Id, Cell = In(landmark.Cell), Side = landmark.Side, Piece = landmark.Piece, Scale = landmark.Scale });
			}
			for (int i = 0; i < drawn; i++)
			{
				if (layout.At(block.Cells[i]).Use == CellUse.Floor)
				{
					Edge(room, In(block.Cells[i]), layout.At(block.Cells[i]).Open);
				}
			}
			foreach (DungeonMover mover in layout.Movers)
			{
				DungeonMover own = mover;
				own.Space = room.Id;
				own.From = In(mover.From);
				plan.Movers.Add(own);
			}
			foreach (RoomMark mark in layout.Marks)
			{
				Cell c = In(mark.Cell);
				if (plan[c].Use == CellUse.Floor && !Stands(c))
				{
					plan.RoomMarks.Add(new DungeonRoomMark { Space = room.Id, Cell = c, Kind = mark.Kind });
				}
			}
			foreach (DungeonPier pier in layout.Piers)
			{
				var own = new DungeonPier { Corner = In(pier.Corner), Space = room.Id, Low = pier.Low };
				if (DungeonValidator.CanPier(plan, own.Corner, room.Id) && (role != RoomRole.Boss || BossPasses(layout, pier.Corner)))
				{
					plan.Piers.Add(own);
				}
			}
			var doors = new List<RouteEnd>();
			var exits = new List<RouteEnd>();
			for (int side = 0; side < 4; side++)
			{
				foreach (Cell c in block.Doors[side])
				{
					doors.Add(new RouteEnd { Inside = In(c), Side = side });
					if (layout.At(c).Far)
					{
						hard.Add(In(c));
					}
				}
				for (int i = 0; i < drawn && block.Exits; i++)
				{
					if (layout.ExitSide(block.Cells[i], side) && !Stands(In(block.Cells[i])))
					{
						exits.Add(new RouteEnd { Inside = In(block.Cells[i]), Side = side });
					}
				}
			}
			doorSides[room.Id] = doors;
			exitSides[room.Id] = exits;
			outlines[room.Id] = block.Outline;
			usedPresets.Add(block.Preset.Id);
			if (nowOpen)
			{
				Hold(room);
			}
			return room;
		}

		/// <summary>Takes back what <see cref="CarveBlock"/> put in the plan's lists for the last room.</summary>
		private void Strip(DungeonSpace room)
		{
			if (room.Preset == null)
			{
				return;
			}
			hard.RemoveWhere(c => plan[c].Space == room.Id);
			plan.Arcs.RemoveRange(arcsBefore, plan.Arcs.Count - arcsBefore);
			plan.Piers.RemoveRange(piersBefore, plan.Piers.Count - piersBefore);
			plan.Landmarks.RemoveRange(landmarksBefore, plan.Landmarks.Count - landmarksBefore);
			plan.Movers.RemoveRange(moversBefore, plan.Movers.Count - moversBefore);
			plan.RoomMarks.RemoveRange(marksBefore, plan.RoomMarks.Count - marksBefore);
			plan.Holes.RemoveRange(holesBefore, plan.Holes.Count - holesBefore);
			broken.RemoveRange(brokenBefore, broken.Count - brokenBefore);
			usedPresets.RemoveAt(usedPresets.Count - 1);
			doorSides.Remove(room.Id);
			exitSides.Remove(room.Id);
			outlines.Remove(room.Id);
			entered.Remove(room.Id);
		}

		/// <summary>The drops round a floor cell: open where they are drawn so, and railed where somebody would land on a statue.</summary>
		private void Edge(DungeonSpace room, Cell c, bool open)
		{
			for (int side = 0; side < 4; side++)
			{
				Cell n = c.Step(side);
				if (plan[n].Space != room.Id || plan[c][side] != EdgeKind.Undecided || plan.Over(c, side, out _))
				{
					continue;
				}
				EdgeKind kind = plan.Decide(c, side);
				if (kind == EdgeKind.Rail && open && plan.Bottomless(n))
				{
					plan.SetEdge(c, side, EdgeKind.Ledge);
					continue;
				}
				if (kind != EdgeKind.Ledge && kind != EdgeKind.Rail || !plan.Under(n, out Cell landing) || landing.Y * 4 + plan[landing].Rise >= plan.Brink(c, side))
				{
					continue;
				}
				if (kind == EdgeKind.Ledge ? Stands(landing) : open && !Stands(landing) && plan[n].Use != CellUse.Step)
				{
					plan.SetEdge(c, side, kind == EdgeKind.Ledge ? EdgeKind.Rail : EdgeKind.Ledge);
				}
			}
		}

		/// <summary>Whether a statue or the like stands in a cell.</summary>
		private bool Stands(Cell c)
		{
			for (int i = plan.Landmarks.Count - 1; i >= 0; i--)
			{
				if (plan.Landmarks[i].Cell == c)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether a boss wider than the doors gets past a pier on every side there is floor on.</summary>
		private bool BossPasses(RoomLayout layout, Cell corner)
		{
			if (settings.BossFits <= 0f)
			{
				return true;
			}
			int wide = (int)((double)(float)(DungeonScale.WidthOf(settings.BossFits) / DungeonScale.Of(settings)) * 1000.0) * 11 / 10;
			for (int side = 0; side < 4; side++)
			{
				int run = 0;
				bool pier = false, wall = false;
				while (!pier && !wall)
				{
					// The two cells beside the line from one corner of the grid to the next.
					Cell a = corner.Step(side, side < 2 ? run : run + 1), b = (side & 1) == 0 ? new Cell(a.X - 1, a.Y, a.Z) : new Cell(a.X, a.Y, a.Z - 1);
					wall = layout.Use(a) == CellUse.Empty || layout.Use(b) == CellUse.Empty;
					run += wall ? 0 : 1;
					foreach (DungeonPier other in layout.Piers)
					{
						pier |= !wall && other.Corner == corner.Step(side, run);
					}
				}
				// Between two piers a cell apart lie 3.4 m, between a pier and a wall 3.9 m.
				if (run * DungeonScale.Cell - (pier ? 1600 : 1100) < wide)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Whether all of a room can still be come to and left, up and down its own stairs, with one of its cells gone.</summary>
		private bool Whole(DungeonSpace room, Cell gone)
		{
			foreach (DungeonStair stair in plan.Stairs)
			{
				if (stair.Foot == gone || stair.Head == gone)
				{
					return false;
				}
			}
			var seen = new HashSet<Cell>();
			var queue = new Queue<Cell>();
			int all = 0, found = 0;
			foreach (Cell c in room.Floors)
			{
				if (c == gone || plan[c].Use != CellUse.Floor || Stands(c))
				{
					continue;
				}
				all++;
				if (queue.Count == 0)
				{
					queue.Enqueue(c);
					seen.Add(c);
				}
			}
			void Add(Cell n)
			{
				if (n != gone && plan[n].Space == room.Id && !Stands(n) && seen.Add(n))
				{
					queue.Enqueue(n);
				}
			}
			while (queue.Count > 0)
			{
				Cell c = queue.Dequeue();
				found += plan[c].Use == CellUse.Floor ? 1 : 0;
				for (int side = 0; side < 4; side++)
				{
					if (!plan.Over(c, side, out Cell n))
					{
						continue;
					}
					Cell from = n.Y > c.Y ? c.Up() : c;
					EdgeKind kind = plan[from][side] == EdgeKind.Undecided ? plan.Decide(from, side) : plan[from][side];
					if (kind == EdgeKind.Open)
					{
						Add(n);
					}
				}
				foreach (DungeonStair stair in plan.Stairs)
				{
					if (stair.Space == room.Id && stair.Foot == c)
					{
						Add(stair.Head);
					}
					else if (stair.Space == room.Id && stair.Head == c)
					{
						Add(stair.Foot);
					}
				}
			}
			return all > 1 && found == all;
		}
	}
}
