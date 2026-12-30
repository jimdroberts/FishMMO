using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The part of the builder that lays a dungeon round great areas: which rooms of the way they are, and which kinds.</summary>
	internal sealed partial class DungeonBuilder
	{
		/// <summary>How many cells wide an area of the usual size is, at the least and at the most.</summary>
		private const int AreaLeast = 25, AreaMost = 36;
		/// <summary>How many storeys high one is, at the least and at the most.</summary>
		private const int AreaLow = 16, AreaHigh = 100;

		/// <summary>Which rooms of the way to the boss are great areas, and the kind each is of.</summary>
		private readonly List<int> areas = new List<int>();
		private readonly List<AreaDesign> areaKinds = new List<AreaDesign>();
		/// <summary>The one a place is being looked for, or -1.</summary>
		private int areaNow = -1;
		private int areasLaid;
		/// <summary>How many storeys high each area is and which storey its highest gate is on, in the order one comes to them.</summary>
		private const int MonumentLow = 28;
		/// <summary>How many storeys high a cavern is: a tenth to a quarter of what it measures across, and never lower than a hall.</summary>
		private int CavernHigh(DungeonRandom numbers) => Math.Max(MonumentLow, Math.Min(60, Cavern * numbers.Range(16, 30) / 100));
		/// <summary>How many cells wide the one cavern is, or 0 when it has great areas of the usual size.</summary>
		private int Cavern => (int)(settings.Cavern / DungeonPlan.CellSize);
		private int[] areaHeights = new int[0], areaTops = new int[0];
		/// <summary>The storey one comes into each area on, and after them the one the last is left on: the rooms between two areas lie on it, and both have a gate there.</summary>
		private int[] areaPasses = new int[0];

		/// <summary>
		/// Settles how high the areas are and at what height one goes from each to the next, and lets the rooms round them use as
		/// many floors. On the way down every area lies lower than the one before, on the way up higher.
		/// </summary>
		private void AreaHeights()
		{
			if (settings.Areas == 0 || shelf == null)
			{
				return;
			}
			// The same for every try at this dungeon, so that an area is laid once.
			var numbers = new DungeonRandom(DungeonRandom.Mix(shelf.Seed, 0xA4E9UL));
			int count = settings.Areas;
			areaHeights = new int[count];
			for (int i = 0; i < count; i++)
			{
				// Any height there is, the greatest least often.
				areaHeights[i] = Math.Max(settings.Floors + 3, Math.Min(numbers.Range(AreaLow, AreaHigh), numbers.Range(AreaLow, AreaHigh)));
				if (Cavern > 0)
				{
					areaHeights[i] = Math.Max(settings.Floors + 3, CavernHigh(numbers));
				}
				if (settings.AreaKinds.Count > 0 && settings.AreaKinds.TrueForAll(kind => AreaDesigns.Get(kind)?.Walk == AreaWalk.Monument))
				{
					areaHeights[i] = Math.Max(areaHeights[i], MonumentLow + numbers.Range(0, 8));
				}
			}
			Array.Sort(areaHeights);
			if (settings.Direction != DungeonDirection.Up)
			{
				Array.Reverse(areaHeights);
			}
			areaTops = new int[count];
			int most = 0;
			for (int i = 0; i < count; i++)
			{
				// A fifth to well over a third of it is vault over the highest gate.
				areaTops[i] = areaHeights[i] - 1 - Math.Max(3, areaHeights[i] * numbers.Range(20, 38) / 100);
				most = Math.Max(most, areaTops[i]);
			}
			areaPasses = new int[count + 1];
			for (int i = 0; i <= count; i++)
			{
				int before = i == 0 ? areaTops[0] : areaTops[i - 1], after = i == count ? areaTops[count - 1] : areaTops[i], both = Math.Min(before, after);
				switch (settings.Direction)
				{
					case DungeonDirection.Down:
						areaPasses[i] = i == 0 ? areaTops[0] : i == count ? numbers.Range(0, Math.Max(1, both / 6)) : Math.Min(both, areaPasses[i - 1] * numbers.Range(45, 80) / 100);
						break;
					case DungeonDirection.Up:
						areaPasses[i] = i == 0 ? numbers.Range(0, Math.Max(1, both / 6)) : before;
						break;
					default:
						areaPasses[i] = numbers.Range(both / 6, both);
						break;
				}
			}
			settings.Floors = most + 1;
		}

		/// <summary>The storey the rooms round the areas lie on.</summary>
		private void AreaLevels()
		{
			for (int i = 0, passed = 0; i < levels.Length && areas.Count > 0; i++)
			{
				passed += i > 0 && areas.Contains(i - 1) ? 1 : 0;
				levels[i] = Math.Max(0, Math.Min(settings.Floors - 1, areaPasses[passed] + (i == 0 || areas.Contains(i + 1) ? 0 : random.Range(-1, 1))));
			}
		}

		/// <summary>How many floors were asked for, before the areas made it more.</summary>
		private int ownFloors;

		private static void AreasFirst(List<DungeonSpace> parents)
		{
			var first = parents.FindAll(space => AreaDesign.OfPreset(space.Preset) != null);
			parents.RemoveAll(first.Contains);
			parents.InsertRange(0, first);
		}

		/// <summary>More ways into the great areas, from rooms that are there already.</summary>
		private void AreaDoors()
		{
			foreach (int at in areas)
			{
				DungeonSpace area = nodes[at].Space;
				if (area == null || AreaDesign.OfPreset(area.Preset) == null)
				{
					continue;
				}
				now = looks[area.Id].Indoors;
				reuse = now;
				nowOpen = false;
				var near = plan.Spaces.FindAll(space => space.IsRoom && space != area && space.Zone == area.Zone && space.Role != RoomRole.Treasure && space.Role != RoomRole.Boss && space.Role != RoomRole.Secret);
				random.Shuffle(near);
				int wanted = 2 + area.Height / 7;
				for (int i = 0; i < near.Count && i < 10 && wanted > 0; i++)
				{
					wanted -= Close(area, near[i], false, 26) ? 1 : 0;
				}
			}
		}

		/// <summary>
		/// More ways into the rooms of the boss and the champions, from rooms before the same lock: from a gallery one sees who
		/// waits there, and whoever comes by another door comes at him from behind.
		/// </summary>
		private void FightDoors()
		{
			if (!OwnFights)
			{
				return;
			}
			foreach (DungeonSpace fight in plan.Spaces.FindAll(space => space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss))
			{
				now = looks[fight.Id].Indoors;
				reuse = now;
				nowOpen = false;
				var near = plan.Spaces.FindAll(space => space.IsRoom && space != fight && space.Zone == fight.Zone && !Private(space) && space.Role != RoomRole.Secret && !After(space));
				near.Sort((a, b) => Quarters(fight, a) != Quarters(fight, b) ? Quarters(fight, a).CompareTo(Quarters(fight, b)) : a.Id.CompareTo(b.Id));
				AreasFirst(near);
				int wanted = fight.Role == RoomRole.Boss ? 2 : 1, fitted = 0;
				for (int i = 0; i < near.Count && i < 9 && fitted < wanted; i++)
				{
					fitted += Close(near[i], fight, false, 30) ? 1 : 0;
				}
				// One further way there has to be, though it be a long one; a dungeon without it is taken only when no other is better.
				for (int i = 0; i < near.Count && fitted == 0; i++)
				{
					fitted += Close(near[i], fight, false, 80) ? 1 : 0;
				}
				Missing += fitted == 0 ? OneDoor : 0;
			}
		}

		/// <summary>Whether a room lies behind the boss's: there one comes only when he is dead.</summary>
		private bool After(DungeonSpace space)
		{
			int boss = plan.BossSpace;
			return space.Id != boss && !Leads(space.Id, boss);
		}

		/// <summary>Whether one gets from the start to a room without going through another.</summary>
		private bool Leads(int to, int without)
		{
			var seen = new HashSet<int> { plan.StartSpace };
			var open = new Queue<int>(seen);
			while (open.Count > 0)
			{
				int at = open.Dequeue();
				if (at == to)
				{
					return true;
				}
				foreach ((int a, int b) in joins)
				{
					int other = a == at ? b : b == at ? a : -1;
					if (other >= 0 && other != without && seen.Add(other))
					{
						open.Enqueue(other);
					}
				}
			}
			return false;
		}

		/// <summary>How much wider than another a hall is that a building stands in, in hundredths: there is room to walk round it.</summary>
		private static int Wider(AreaDesign design) => design.Walk != AreaWalk.Monument ? 100 : design.Monument == MonumentKind.Castle ? 160 : 135;

		/// <summary>The ground one takes up, in cells.</summary>
		private static float AreaGround(DungeonSettings settings, int height)
		{
			float wide = settings.Cavern > 0 ? (float)(settings.Cavern / DungeonPlan.CellSize) : (float)(((AreaLeast + AreaMost) / 2 + height / 12 + 4) * settings.RoomScale);
			return (float)(wide * wide);
		}

		private void ChooseAreas()
		{
			areas.Clear();
			areaKinds.Clear();
			var kinds = new List<AreaDesign>();
			foreach (AreaDesign design in AreaDesigns.All)
			{
				if (settings.AreaKinds.Count == 0 || settings.AreaKinds.Contains(design.Number))
				{
					kinds.Add(design);
				}
			}
			if (settings.Areas == 0 || kinds.Count == 0)
			{
				return;
			}
			if (settings.AreaKinds.Count == 0 && settings.Mix?.Kits != null)
			{
				// Nobody said which: those of the lands it is built from, when there are any.
				List<AreaDesign> suit = kinds.FindAll(design => settings.Mix.Kits.Exists(kit => design.Suits(kit.Kit)));
				kinds = suit.Count > 0 ? suit : kinds;
			}
			// The hub first, since most ways begin there; then as far apart along the way as there are.
			var rooms = new List<int>();
			for (int i = 1; i < nodes.Count - 1; i++)
			{
				if (nodes[i].Key < 0 && nodes[i].Role != RoomRole.MiniBoss)
				{
					rooms.Add(i);
				}
			}
			new DungeonRandom(DungeonRandom.Mix(shelf.Seed, 0xA4E8UL)).Shuffle(kinds);
			int before = nodes.Count - 2;
			if (settings.Areas > 1 && rooms.Contains(before) && nodes[before].Stretch == nodes[nodes.Count - 1].Stretch)
			{
				// The last of them right before the boss: from there one sees his gate, and goes in by more than one.
				rooms.Remove(before);
				areas.Add(before);
			}
			while (areas.Count < settings.Areas && rooms.Count > 0)
			{
				int best = rooms[0], far = -1;
				foreach (int room in rooms)
				{
					int near = nodes[room].Role == RoomRole.Hub ? 1000 : 500;
					foreach (int other in areas)
					{
						near = Math.Min(near, Math.Abs(other - room));
					}
					// And in every land the way goes through, when it goes through more than one.
					near += areas.Count > 0 && !areas.Exists(other => LandAt(other) == LandAt(room)) ? 8 : 0;
					if (near > far)
					{
						far = near;
						best = room;
					}
				}
				rooms.Remove(best);
				areas.Add(best);
			}
			// In the order one comes to them.
			areas.Sort();
			foreach (int room in areas)
			{
				areaKinds.Add(KindFor(room, kinds));
			}
			AreaLevels();
			Broaden();
		}

		/// <summary>
		/// Wider ground for a dungeon with a building's hall in it. The way in lies in the middle of one edge: the hall has to go
		/// to either side of it, with the rooms before it in between, and as its gates are in the middle of its walls, half of it
		/// lies further out than the room one comes from. Nothing is laid yet.
		/// </summary>
		private void Broaden()
		{
			int widest = 0;
			for (int i = 0; i < areaKinds.Count; i++)
			{
				if (areaKinds[i].Walk == AreaWalk.Monument)
				{
					widest = Math.Max(widest, (int)((double)settings.RoomScale * 100.0) * (AreaMost + areaHeights[i] / 12) * Wider(areaKinds[i]) / 10000);
				}
			}
			int edge = Math.Min(160, widest * 2 + 24);
			if (Cavern > 0)
			{
				widest = Cavern;
				edge = widest * 3 / 2 + 48;
			}
			if (widest > 0 && edge > plan.SizeX)
			{
				plan = new DungeonPlan(edge, plan.SizeY, edge);
				router = new DungeonRouter(plan, settings.Floors);
			}
			inland = widest / 2;
		}

		/// <summary>How many cells further in than usual the first room lies.</summary>
		private int inland;

		/// <summary>
		/// The kind of area for a room of the way: one at home in the land the dungeon is built from there, so that a way from a
		/// forge down into a mountain of fire goes from halls of the one to chambers of the other. Never one it had already while
		/// there is another.
		/// </summary>
		private AreaDesign KindFor(int room, List<AreaDesign> kinds)
		{
			KitStretch stretch = stretchOf[room];
			string kit = mixed ? settings.Mix.Names()[stretch.Kit] : null, land = LandAt(room);
			var numbers = new DungeonRandom(DungeonRandom.Mix(shelf.Seed, 0xA4E700UL + (ulong)room));
			AreaDesign best = kinds[0];
			int most = int.MinValue;
			for (int i = 0; i < kinds.Count; i++)
			{
				bool made = stretch.Roofed && stretch.Inside == kinds[i].Form;
				// At home only where that land has a kit to make it of.
				bool home = kinds[i].Suits(kit) && (made || Array.Exists(stretchOf, one => one.Roofed && one.Inside == kinds[i].Form && AreaDesign.LandOf(settings.Mix.Names()[one.Kit]) == land));
				// There is a labyrinth for every land, and a building, but not one in every dungeon.
				int maze = kinds[i].Walk == AreaWalk.Labyrinth && numbers.Chance(0.75f) || kinds[i].Walk == AreaWalk.Monument && numbers.Chance(0.4f) ? 700 : 0;
				// Under a low roof there is no room for one.
				maze += kinds[i].Walk == AreaWalk.Monument && areaHeights[areaKinds.Count] < MonumentLow ? 6000 : 0;
				int score = -i - maze - (areaKinds.Contains(kinds[i]) ? 1000 : 0) + (home ? 4000 : 0) + (made ? 500 : 0);
				if (score > most)
				{
					(most, best) = (score, kinds[i]);
				}
			}
			return best;
		}

		/// <summary>The land the way goes through at one of its rooms, or null when nobody said.</summary>
		private string LandAt(int room) => mixed ? AreaDesign.LandOf(settings.Mix.Names()[stretchOf[room].Kit]) : null;

		/// <summary>The stretch a great area belongs to: the one it lies in when that is made as the area wants, or else the nearest one that is, of the same land if there is one; failing that any kit of the mix.</summary>
		private KitStretch Hollowed(SpaceForm form, int room)
		{
			if (!mixed || now.Roofed && now.Inside == form)
			{
				return now;
			}
			KitStretch best = null;
			int least = int.MaxValue;
			for (int i = 0; i < stretchOf.Length; i++)
			{
				int far = Math.Abs(i - room) + (LandAt(i) == LandAt(room) ? 0 : 1000);
				if (stretchOf[i].Roofed && stretchOf[i].Inside == form && far < least)
				{
					least = far;
					best = stretchOf[i];
				}
			}
			return best ?? stretches.For(form) ?? now.Indoors;
		}

		/// <summary>The great area that is being looked for a place for, in one of three sizes: 0 the largest.</summary>
		private void AreaBlocks(List<RoomBlock> into)
		{
			int order = areas.IndexOf(areaNow), scale = (int)((double)settings.RoomScale * 100.0) * (100 - areaSize * 16);
			ulong own = DungeonRandom.Mix(shelf.Seed, 0xA4EA00UL + (ulong)order);
			var numbers = new DungeonRandom(own);
			// The higher the wider, though not as much: 100 m high it is a hall, 500 m high a gulf.
			int height = areaHeights[order], more = height / 12, sizeX = numbers.Range(AreaLeast, AreaMost) + more, sizeZ = numbers.Range(AreaLeast, AreaMost) + more;
			if (areaKinds[order].Plan != AreaPlan.Own)
			{
				// Of a cross or a horseshoe much is rock: it gets more ground, for as much air.
				sizeX = sizeX * 118 / 100;
				sizeZ = sizeZ * 118 / 100;
			}
			sizeX = sizeX * Wider(areaKinds[order]) / 100;
			sizeZ = sizeZ * Wider(areaKinds[order]) / 100;
			if (Cavern > 0)
			{
				// Not quite as wide as it is long, and that size whatever the scale of the rooms.
				sizeX = Cavern * 100 / (100 - areaSize * 16) * (100 - areaSize * 6) / 100;
				sizeZ = sizeX * numbers.Range(80, 100) / 100;
				scale = 100 * (100 - areaSize * 16);
			}
			int least = areaKinds[order].Walk == AreaWalk.Monument ? areaKinds[order].Monument == MonumentKind.Castle ? areaSize < 2 ? 41 : 38 : 38 : 14;
			var wish = new AreaWish { SizeX = Math.Max(least, sizeX * scale / 10000), SizeZ = Math.Max(least, sizeZ * scale / 10000), Levels = height, Top = areaTops[order], Gates = Cavern > 0 ? Math.Min(48, 12 + Cavern / 6) : Math.Min(26, 7 + height / 4), In = areaPasses[order], Out = areaPasses[order + 1], Moving = (int)(settings.Moving * 100f + 0.5f) };
			RoomPreset area = shelf.Area(areaKinds[order], wish, DungeonRandom.Mix(own, (ulong)areaSize));
			for (int turn = 0; turn < 8 && area != null; turn += 4)
			{
				into.Add(shelf.Block(area, turn + random.Range(0, 3), 0, 0, false));
			}
		}

		/// <summary>Which of its three sizes the area looked for has.</summary>
		private int areaSize;

		/// <summary>What a dungeon lacks that was to have great areas and has none.</summary>
		internal const int NoArea = 100;
		/// <summary>What it weighs that a boss or a champion is come to by one door only.</summary>
		private const int OneDoor = 4;
	}
}
