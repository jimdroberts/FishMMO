using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The part of the builder that knows about kits: who builds what, and the shapes of caves and open ground.</summary>
	internal sealed partial class DungeonBuilder
	{
		/// <summary>Open ground is this many cells across, about.</summary>
		private const int LeastOpen = 6, MostOpen = 12;

		private bool mixed;
		private DungeonStretches stretches;
		private int openRooms;
		// By main room.
		private int[] zoneOf, levels;
		private KitStretch[] stretchOf;
		private bool[] openMain;
		// By space: the stretch it belongs to, and for a corridor between two the one at its far end.
		private readonly List<KitStretch> looks = new List<KitStretch>();
		private readonly Dictionary<int, KitStretch> farLooks = new Dictionary<int, KitStretch>();
		private List<KitStretch> secretKits = new List<KitStretch>(), left = new List<KitStretch>();
		private int leftTries;
		/// <summary>The stretch the next room is built in, whether it lies under the sky, and which stretch's corridors may be tapped for it (null: any).</summary>
		private KitStretch now, reuse;
		private bool nowOpen;
		/// <summary>The air over open ground, kept free until everything is laid.</summary>
		private readonly List<(int space, Cell cell)> held = new List<(int, Cell)>();

		/// <summary>How much of the mix did not find a place.</summary>
		public int Missing { get; private set; }

		/// <summary>The floor, the lock and the kit of every main room, before the first is laid.</summary>
		private void MainStretches(ulong seed)
		{
			int count = settings.MainRooms, zones = settings.LockedDoors + 1;
			zoneOf = new int[count];
			levels = new int[count];
			float phase = random.Value() * 2f;
			for (int i = 0; i < count; i++)
			{
				zoneOf[i] = i == 0 ? 0 : (i - 1) * zones / (count - 1);
				levels[i] = LevelAt(i / (float)(count - 1), phase);
			}
			mixed = settings.Mix != null && settings.Mix.Any;
			if (!mixed)
			{
				now = new KitStretch();
				stretchOf = new KitStretch[count];
				openMain = new bool[count];
				for (int i = 0; i < count; i++)
				{
					stretchOf[i] = now;
				}
				return;
			}
			stretches = new DungeonStretches(settings.Mix, levels, zoneOf, new DungeonRandom(seed));
			stretchOf = stretches.Of;
			openMain = stretches.Open;
			secretKits = stretches.Secret;
			left = stretches.Left;
			leftTries = left.Count * 3;
			foreach (bool open in openMain)
			{
				openRooms += open ? 1 : 0;
			}
			foreach (KitStretch one in left)
			{
				openRooms += one.Roofed ? 0 : 1;
			}
		}

		/// <summary>The stretch a cell belongs to.</summary>
		private KitStretch LookAt(Cell c)
		{
			int space = plan[c].Space;
			return plan.OtherKits.ContainsKey(c) ? farLooks[space] : looks[space];
		}

		/// <summary>A cell added beside another is built as that one is.</summary>
		private void SameKit(Cell from, Cell added)
		{
			if (plan.OtherKits.TryGetValue(from, out int kit))
			{
				plan.OtherKits[added] = kit;
			}
		}

		// ── Side rooms ────────────────────────────────────────────────

		/// <summary>The next kit still without a room, or null.</summary>
		private KitStretch NextLeft()
		{
			if (left.Count == 0 || leftTries <= 0)
			{
				return null;
			}
			leftTries--;
			KitStretch next = left[0];
			left.RemoveAt(0);
			return next;
		}

		private void SideLook(KitStretch wanted, DungeonSpace parent, ref RoomRole role)
		{
			KitStretch beside = looks[parent.Id].Indoors;
			now = wanted ?? beside;
			reuse = wanted == null ? beside : null;
			nowOpen = false;
			if (wanted != null)
			{
				wanted.Beside = beside;
				nowOpen = !wanted.Roofed;
				role = RoomRole.Normal;
			}
			else if (now.Open && role == RoomRole.Normal)
			{
				nowOpen = !now.Roofed || random.Chance(0.12f);
			}
		}

		// ── Corridors from one kit to another ─────────────────────────

		/// <summary>Decides whose a new corridor is: its two ends', changing at one side in its middle, or one end's when it is too short to change.</summary>
		private void LookOver(DungeonSpace corridor, Route route)
		{
			if (!mixed)
			{
				return;
			}
			// Open ground has no corridors of its own: the one that leads there belongs to the other end.
			KitStretch near = LookAt(route.Start.Inside), far = LookAt(route.End.Inside);
			KitStretch a = near.Roofed ? near : far.Roofed ? far : near.Indoors, b = far.Roofed ? far : a;
			looks[corridor.Id] = a;
			corridor.Kit = a.Kit;
			corridor.Form = corridor.OtherForm = a.Inside;
			if (a.Kit == b.Kit && a.Inside == b.Inside)
			{
				return;
			}
			int at = -1, best = int.MaxValue, last = route.Flats.Count - 2;
			for (int i = 0; i <= last; i++)
			{
				if (route.Climbs[i] != 0)
				{
					continue;
				}
				// Halfway if it can be, and rather not right at a stair.
				bool stair = i > 0 && route.Climbs[i - 1] != 0 || i < last && route.Climbs[i + 1] != 0;
				int cost = Math.Abs(i * 2 - last) * 2 + (stair ? 5 : 0);
				if (cost < best)
				{
					best = cost;
					at = i;
				}
			}
			if (at < 0)
			{
				return;
			}
			farLooks[corridor.Id] = b;
			corridor.OtherForm = b.Inside;
			plan.Seams.Add(new DungeonSeam { Cell = route.Flats[at], Side = route.Steps[at] });
			for (int i = at + 1; i <= last + 1; i++)
			{
				Cell c = route.Flats[i];
				plan.OtherKits[c] = b.Kit;
				if (i <= last && route.Climbs[i] != 0)
				{
					Cell low = route.Climbs[i] > 0 ? c : c.Up(-1);
					for (int k = 1; k <= 2; k++)
					{
						plan.OtherKits[low.Step(route.Steps[i], k)] = b.Kit;
						plan.OtherKits[low.Step(route.Steps[i], k).Up()] = b.Kit;
					}
				}
			}
		}

		// ── Open ground ───────────────────────────────────────────────

		private void ShapeOpen(RoomRole role, bool small, int level, out RoomShape shape, out int sizeX, out int sizeZ, out int height)
		{
			int least = role == RoomRole.Boss ? 8 : role == RoomRole.Hub || role == RoomRole.MiniBoss ? 7 : 6;
			int a = random.Range(least, least + 3), b = random.Range(least, least + 3);
			float scale = small ? Mathf.Min(settings.RoomScale, 0.85f) : settings.RoomScale;
			sizeX = Mathf.Clamp(Mathf.RoundToInt((float)(a * scale)), LeastOpen, MostOpen);
			sizeZ = Mathf.Clamp(Mathf.RoundToInt((float)(b * scale)), LeastOpen, MostOpen);
			if (role == RoomRole.Boss)
			{
				sizeX = Math.Max(sizeX, bossCells);
				sizeZ = Math.Max(sizeZ, bossCells);
			}
			// A boss that needs all the ground gets it level.
			bool terrace = level + 1 < settings.Floors && !(role == RoomRole.Boss && bossCells > 0) && random.Chance(role == RoomRole.Start ? 0.25f : 0.5f);
			shape = terrace ? RoomShape.Gallery : RoomShape.Hall;
			// Two storeys of cliff over the highest ground.
			height = terrace ? 3 : 2;
		}

		/// <summary>Higher ground along the side away from the way in, solid underneath, with a flight or two up to it.</summary>
		private void Terrace(DungeonSpace room, int entrySide)
		{
			int side = Sides.Back(entrySide);
			bool alongX = (side & 1) == 0;
			int depth = alongX ? room.SizeZ : room.SizeX, width = alongX ? room.SizeX : room.SizeZ;
			int rows = depth >= 8 ? random.Range(1, 3) : random.Range(1, 2);
			for (int back = 0; back < rows; back++)
			{
				for (int u = 0; u < width; u++)
				{
					Cell under = Along(room, side, u, back, 0), top = under.Up();
					plan.At(under) = new CellState { Space = -1, Stair = -1 };
					room.Floors.Remove(under);
					plan.At(top).Use = CellUse.Floor;
					room.Floors.Add(top);
				}
			}
			int first = random.Range(0, width - 1);
			Flight(room, Along(room, side, first, rows + 2, 0), side);
			int second = random.Range(0, width - 1);
			if (Math.Abs(first - second) >= 3)
			{
				Flight(room, Along(room, side, second, rows + 2, 0), side);
			}
		}

		/// <summary>Takes the corners and bits of the edge off a room, so it is not a rectangle. It stays in one piece.</summary>
		private void Erode(DungeonSpace room, Cell? keep)
		{
			int take = room.Floors.Count * (room.Form == SpaceForm.Open ? 14 : 22) / 100;
			for (int t = take * 8; t > 0 && take > 0; t--)
			{
				Cell c = random.Pick(room.Floors);
				if (c.Y != room.Level || c == keep || plan[c].Use != CellUse.Floor || IsFlightEnd(c) || plan[c.Up()].Space == room.Id && plan[c.Up()].Use != CellUse.Air)
				{
					continue;
				}
				if (room.Role == RoomRole.Boss && bossCells > 0 && DungeonBodies.Across(plan, room, bossStoreys, c) < bossCells)
				{
					continue;
				}
				int bare = 0;
				bool thin = false;
				for (int side = 0; side < 4; side++)
				{
					Cell n = c.Step(side);
					if (plan[n].Space != room.Id)
					{
						bare++;
						continue;
					}
					// Not beside a flight, whose foot needs its floor, nor down to a strip one cell wide in the open.
					thin |= plan[n].Use != CellUse.Floor || room.Form == SpaceForm.Open && Neighbours(n, room.Id) < 3;
				}
				if (thin || bare == 0 || bare == 1 && random.Chance(0.7f) || !StaysWhole(room, c))
				{
					continue;
				}
				for (int up = 0; up < room.Height; up++)
				{
					plan.At(c.Up(up)) = new CellState { Space = -1, Stair = -1 };
				}
				room.Floors.Remove(c);
				take--;
			}
		}

		private int Neighbours(Cell c, int space)
		{
			int count = 0;
			for (int side = 0; side < 4; side++)
			{
				count += plan[c.Step(side)].Space == space ? 1 : 0;
			}
			return count;
		}

		/// <summary>Keeps the sky over open ground free: the whole height above its cliffs, and a cell round it so nothing stands on their edge.</summary>
		private void Hold(DungeonSpace room)
		{
			for (int y = room.Level + room.Height; y < plan.SizeY; y++)
			{
				for (int z = room.MinZ - 1; z <= room.MinZ + room.SizeZ; z++)
				{
					for (int x = room.MinX - 1; x <= room.MinX + room.SizeX; x++)
					{
						var c = new Cell(x, y, z);
						if (plan.IsEmpty(c))
						{
							ref CellState s = ref plan.At(c);
							s.Use = CellUse.Air;
							s.Space = room.Id;
							held.Add((room.Id, c));
						}
					}
				}
			}
		}

		/// <summary>Gives the held air back: one room's, or all of it.</summary>
		private void LetGo(int space = -1)
		{
			while (held.Count > 0 && (space < 0 || held[held.Count - 1].space == space))
			{
				plan.At(held[held.Count - 1].cell) = new CellState { Space = -1, Stair = -1 };
				held.RemoveAt(held.Count - 1);
			}
		}

		// ── Caves ─────────────────────────────────────────────────────

		/// <summary>Nooks and bulges off caves, wherever there is rock beside them.</summary>
		private void Roughen()
		{
			if (!mixed)
			{
				return;
			}
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (!space.IsRoom)
				{
					RoughenCorridor(space);
				}
				else if (space.Form == SpaceForm.Cave)
				{
					RoughenRoom(space);
				}
			}
		}

		private bool CanHollow(Cell c, int side)
		{
			Cell n = c.Step(side);
			return CanWiden(c, side) && n.X >= 2 && n.Z >= 2 && n.X < plan.SizeX - 2 && n.Z < plan.SizeZ - 2;
		}

		/// <summary>Whether a cell of rock is a wall that somebody built: nothing falls out of it as it does out of a cave's.</summary>
		private bool OfABuilding(Cell c)
		{
			for (int side = 0; side < 4; side++)
			{
				if (plan[c.Step(side)].Made)
				{
					return true;
				}
			}
			return plan[c.Up()].Made || plan[c.Up(-1)].Made;
		}

		private void RoughenRoom(DungeonSpace room)
		{
			int add = Math.Max(1, room.Floors.Count / 4);
			for (int t = add * 5; t > 0 && add > 0; t--)
			{
				Cell c = random.Pick(room.Floors);
				int side = random.Range(0, 3);
				if (!CanHollow(c, side) || room.Preset != null && (Stands(c) || !Plainly(room, c.Step(side)) || OfABuilding(c.Step(side))))
				{
					continue;
				}
				Cell n = c.Step(side);
				plan.At(n).Use = CellUse.Floor;
				plan.At(n).Space = room.Id;
				room.Floors.Add(n);
				// As high as the room, or a low nook.
				for (int up = 1; c.Y + up < room.Level + room.Height && plan[c.Up(up)].Space == room.Id && plan[c.Up(up)].Use == CellUse.Air && plan.IsEmpty(n.Up(up)) && random.Chance(0.6f); up++)
				{
					plan.At(n.Up(up)).Use = CellUse.Air;
					plan.At(n.Up(up)).Space = room.Id;
				}
				Reach(room, n);
				add--;
			}
		}

		/// <summary>Whether a drawn room has nothing but level floor or air beside a cell it does not have yet: a nook would spoil a slanting wall or a step.</summary>
		private bool Plainly(DungeonSpace room, Cell nook)
		{
			for (Cell c = nook; c.Y < room.Level + room.Height; c = c.Up())
			{
				for (int side = 0; side < 4; side++)
				{
					CellState s = plan[c.Step(side)];
					if (s.Space == room.Id && (s.Use != CellUse.Floor && s.Use != CellUse.Air || s.Rise != 0 || s.Cut != CellCut.None))
					{
						return false;
					}
				}
			}
			return true;
		}

		private void RoughenCorridor(DungeonSpace corridor)
		{
			foreach (Cell c in new List<Cell>(corridor.Floors))
			{
				if (LookAt(c).Inside != SpaceForm.Cave)
				{
					continue;
				}
				int side = random.Range(0, 3);
				if (!random.Chance(0.45f) || !CanHollow(c, side))
				{
					continue;
				}
				Cell n = c.Step(side);
				plan.At(n).Use = CellUse.Floor;
				plan.At(n).Space = corridor.Id;
				corridor.Floors.Add(n);
				SameKit(c, n);
				plan.SetEdge(c, side, EdgeKind.Open);
				Reach(corridor, n);
				for (int along = 0; along < 4; along++)
				{
					// Never past the side where the kits meet, which would then have a second one.
					Cell m = n.Step(along);
					if (plan[m].Space == corridor.Id && plan[m].Use == CellUse.Floor && plan[n][along] == EdgeKind.Undecided && !IsFlightEnd(m) && LookAt(m) == LookAt(n) && random.Chance(0.6f))
					{
						plan.SetEdge(n, along, EdgeKind.Open);
					}
				}
			}
		}

		/// <summary>Widens a space's bounds to take in a cell.</summary>
		private static void Reach(DungeonSpace space, Cell c)
		{
			int maxX = Math.Max(space.MinX + space.SizeX - 1, c.X), maxZ = Math.Max(space.MinZ + space.SizeZ - 1, c.Z);
			space.MinX = Math.Min(space.MinX, c.X);
			space.MinZ = Math.Min(space.MinZ, c.Z);
			space.SizeX = maxX - space.MinX + 1;
			space.SizeZ = maxZ - space.MinZ + 1;
		}

		// ── What the mix got ──────────────────────────────────────────

		/// <summary>Says which kits found no place.</summary>
		private void CheckMix()
		{
			if (!mixed)
			{
				return;
			}
			DungeonMix mix = settings.Mix;
			var used = new bool[mix.Kits.Count];
			var open = new bool[mix.Kits.Count];
			for (int i = 0; i < plan.Spaces.Count; i++)
			{
				if (plan.Spaces[i].IsRoom)
				{
					used[looks[i].Line] = true;
					open[looks[i].Line] |= plan.Spaces[i].Form == SpaceForm.Open;
				}
			}
			bool roofed = false;
			foreach (KitStretch stretch in stretchOf)
			{
				roofed |= stretch.Roofed;
			}
			for (int i = 0; i < used.Length; i++)
			{
				if (mix.Kits[i].Share <= 0f)
				{
					continue;
				}
				string name = mix.NameOf(i);
				bool wantsSky = mix.Kits[i].Forms.Contains(SpaceForm.Open) && mix.Kits[i].Where != MixPlace.Secret;
				if (!used[i])
				{
					// Another try helps only when there could be a room for it at all.
					bool hidden = mix.Kits[i].Where == MixPlace.Secret;
					Missing += hidden && secretKits.Count > settings.SecretRooms || !hidden && settings.SideRooms == 0 && left.Count > 0 ? 0 : 10;
					plan.Notes.Add(hidden ? $"{name} is only for hidden rooms, and there are none for it." : $"There was no room for {name}.");
				}
				else if (wantsSky && !open[i])
				{
					Missing++;
					plan.Notes.Add($"There was no open ground to be had for {name}.");
				}
				if (used[i] && !IsWhere(mix.Kits[i].Where, mix.KitOf(i), out string where))
				{
					Missing += shelf != null ? 3 : 0;
					plan.Notes.Add($"{name} did not come to lie {where}: another kit is there.");
				}
			}
			if (!roofed)
			{
				plan.Notes.Add("None of the kits on the way to the boss is made for corridors, so one made for open ground builds them.");
			}
		}

		/// <summary>Whether a kit is found on the way to the boss where it was asked for.</summary>
		private bool IsWhere(MixPlace place, int kit, out string where)
		{
			int low = int.MaxValue, high = int.MinValue, last = main.Count - 1;
			foreach (DungeonSpace room in main)
			{
				low = Math.Min(low, room.Level);
				high = Math.Max(high, room.Level);
			}
			where = place == MixPlace.Start ? "at the entrance" : place == MixPlace.End ? "round the boss" : place == MixPlace.Middle ? "halfway" : place == MixPlace.Deep ? "deep down" : "high up";
			bool found = place == MixPlace.Anywhere || place == MixPlace.Secret;
			for (int i = 0; i <= last; i++)
			{
				if (main[i].Kit == kit)
				{
					found |= place == MixPlace.Start && i == 0 || place == MixPlace.End && i == last || place == MixPlace.Middle && i * 4 >= last && i * 4 <= last * 3
						|| place == MixPlace.Deep && main[i].Level == low || place == MixPlace.High && main[i].Level == high;
				}
			}
			return found;
		}
	}
}
