using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What the outline of a room is remembered by.</summary>
	public enum RoomSilhouette
	{
		/// <summary>A plain rectangle.</summary>
		Straight,
		/// <summary>Corners in and out: an L, a T, a cross, a broken edge.</summary>
		Angled,
		/// <summary>Corners cut off.</summary>
		Cut,
		/// <summary>Round walls.</summary>
		Round,
	}

	/// <summary>The figures of one room.</summary>
	public sealed class RoomFigures
	{
		public RoomSilhouette Silhouette;
		/// <summary>Whether its outline is an exact rectangle.</summary>
		public bool Rectangle;
		/// <summary>How much of the rectangle round it the room takes up, 0 to 1.</summary>
		public float BoxShare;
		/// <summary>Every floor cell one can stand on, and how many storeys have some.</summary>
		public int FloorCells, Levels;
		/// <summary>Those that can be come to from the middle without stairs: where a fight goes.</summary>
		public int FightCells;
		/// <summary>How much of the fight's floor is out of sight of somebody in its middle, 0 to 1.</summary>
		public float HiddenShare;
		/// <summary>The most cells anybody in the fight is from a place out of that sight; -1 when there is none.</summary>
		public int CoverFar;
		/// <summary>The cells with such a place in them, and the one farthest from any; in the cells of the layout that was measured.</summary>
		public readonly List<Cell> Cover = new List<Cell>();
		public Cell Farthest;
		/// <summary>How many different round trips there are, past the middle and past what stands in the way; and how many of those are two cells wide all the way.</summary>
		public int Loops, WideLoops;
		/// <summary>Cells that must be passed to get from one part of the room to another.</summary>
		public int Chokes;
		/// <summary>Floors of different height, steps not counted.</summary>
		public int Heights;
		/// <summary>Stretches of wall where players may come in, how many storeys those are on, and whether there is a place for the way out after the boss.</summary>
		public int WaysIn, WaysInLevels;
		public bool WayOut;
		/// <summary>Piers up to the ceiling where the fight is.</summary>
		public int Piers;
		/// <summary>How much of the middle of the fight (two fifths of its width) is flat and empty, 0 to 1.</summary>
		public float MiddleClear;
		/// <summary>How wide the fight's floor is the narrower way, and how high the room is over it, in metres.</summary>
		public float Across, High;
		/// <summary>Cells above the fight where players can stand and something two cells wide cannot come near.</summary>
		public int OutOfReach;
	}

	/// <summary>Something to better about a room, in a sentence.</summary>
	public struct RoomAdvice
	{
		public string Text;
		/// <summary>It would make the fight unfair: the room should not be used for this as it is. The rest are only hints.</summary>
		public bool Unfair;
		/// <summary>It misses what every room for a champion or a boss is held to; without this it is a matter of taste.</summary>
		public bool Rule;

		public override string ToString() => Text;
	}

	/// <summary>The figures of a whole dungeon.</summary>
	public sealed class DungeonFigures
	{
		public int Rooms, BuiltRooms, Corridors;
		/// <summary>Shares, 0 to 1: of the built rooms, those that are exact rectangles and those with floors at more than one height; of the floor, what is corridor.</summary>
		public float Rectangles, ManyHeights, CorridorShare;
		/// <summary>Rooms that look like another of the same dungeon.</summary>
		public int Repeats;
		/// <summary>Rooms that follow each other and differ neither in outline nor in height, of how many pairs.</summary>
		public int Alike, Pairs;
		/// <summary>The longest stretch of corridor without a bend, in cells.</summary>
		public int LongestStraight;
	}

	/// <summary>
	/// Measures rooms and dungeons: whether they are more than boxes, and whether a fight in them has cover, heights and ways
	/// round. For the editor and the checks; nothing the game builds depends on it.
	/// </summary>
	public static class DungeonShapeMetrics
	{
		/// <summary>Metres: how high somebody's eyes are, and the middle of the body they look for.</summary>
		private const float Eye = 1.6f, Body = 1f;
		/// <summary>Metres: half a pier's width, and how high a short pier and a low wall are.</summary>
		private const float PierHalf = 0.9f, ShortPier = 1.4f, LowWall = 1.1f;
		private const float Size = DungeonPlan.CellSize, Storey = DungeonPlan.StoreyHeight, Slab = 0.5f;

		public static RoomFigures Of(RoomPreset preset) => Of(preset.Lay(0, 0, 0));

		public static RoomFigures Of(RoomLayout layout)
		{
			var figures = new RoomFigures();
			Outline(figures, layout.SizeX, layout.SizeZ, layout.Levels, c => layout.At(c).Use, c => layout.At(c).Cut);
			var ground = new RoomGround(layout);
			figures.FloorCells = ground.Floors.Count;
			if (ground.Floors.Count == 0)
			{
				return figures;
			}
			Heights(figures, ground);
			Doors(figures, layout);
			int middle = Middle(ground, out bool[] fight);
			Fight(figures, ground, middle, fight);
			Sight(figures, ground, middle, fight);
			figures.Loops = Loops(ground, out figures.WideLoops, out bool[] wide, middle);
			figures.Chokes = Chokes(ground);
			OutOfReach(figures, ground, middle, wide);
			return figures;
		}

		/// <summary>What is wrong with a room for a use, against what rooms for champions and bosses are held to. Adds nothing for other rooms.</summary>
		public static void Advise(RoomFigures figures, RoomRole role, List<RoomAdvice> into)
		{
			bool boss = role == RoomRole.Boss;
			if (!boss && role != RoomRole.MiniBoss)
			{
				return;
			}
			string who = boss ? "a boss" : "a champion";
			int least = boss ? 25 : 12, most = boss ? 70 : 30;
			if (figures.FightCells < least)
			{
				Say($"There are {figures.FightCells} cells to fight on; {who} wants at least {least}.", figures.FightCells < least / 2, true);
			}
			else if (figures.FightCells > most)
			{
				Say($"There are {figures.FightCells} cells to fight on; more than {most} is too far to run with {who}.", false, true);
			}
			int hidden = Percent(figures.HiddenShare), leastHidden = boss ? 8 : 20, mostHidden = boss ? 25 : 45;
			if (hidden < leastHidden)
			{
				Say($"Only {hidden}% of the floor is out of sight from the middle; {who} wants {leastHidden} to {mostHidden}%. Add piers, a corner or a raised floor.", false, true);
			}
			else if (hidden > mostHidden)
			{
				Say($"{hidden}% of the floor is out of sight from the middle; with {who} more than {mostHidden}% is a chase. Take piers away or open a wall.", hidden > 60, true);
			}
			int far = boss ? 3 : 2;
			if (figures.CoverFar < 0 || figures.CoverFar > far)
			{
				Say(figures.CoverFar < 0 ? "There is nothing to stand behind." : $"Somewhere the nearest cover is {figures.CoverFar} cells away; it should be {far} at most.", false, true);
			}
			int trips = boss ? 2 : 1;
			if (figures.Loops < trips)
			{
				Say(figures.Loops == 0 ? "There is no way round: whoever runs ends in a corner. Put something in the middle to run round." : "There is only one way round; a boss wants two.", figures.Loops == 0 && boss, true);
			}
			if (boss && figures.WideLoops < 1)
			{
				Say("No way round is two cells wide all along, so a large boss cannot follow.", false, true);
			}
			if (figures.Heights < 2 && (boss || figures.Chokes == 0))
			{
				Say(boss ? "All of the floor is at one height; raise some of it." : "All of the floor is at one height and nothing narrows it; raise some of it, or pinch it to one cell.", false, true);
			}
			if (boss && figures.WaysIn > 1)
			{
				// Only a hint: a dungeon opens one of them, and finds a place for the room the sooner the more there are.
				Say($"The way in may be at any of {figures.WaysIn} walls. Draw \"D\" where it should be, if the room is meant to be seen from one side.", false, false);
			}
			if (figures.OutOfReach > 0 && boss)
			{
				Say($"{figures.OutOfReach} cells above the fight can be shot from and not be come near by a large boss: lower them, make them one cell deep, or give them stairs two cells wide.", true, true);
			}
			if (boss && !figures.WayOut)
			{
				Say("There is no place for the way out after the boss; draw \"E\" where it is.", false, false);
			}
			if (boss && figures.Across < 20f)
			{
				Say($"It is {figures.Across:0} m across; five players want 20 to 25 m.", false, false);
			}
			if (boss && figures.High < 10f)
			{
				Say($"It is {figures.High:0} m high; a boss's room wants two storeys at least.", false, false);
			}
			if (boss && figures.MiddleClear < 0.7f)
			{
				Say("The middle is cluttered or uneven; keep two fifths of the width flat and empty.", false, false);
			}

			void Say(string text, bool unfair, bool rule) => into.Add(new RoomAdvice { Text = text, Unfair = unfair, Rule = rule });
		}

		public static List<RoomAdvice> Advise(RoomPreset preset)
		{
			var advice = new List<RoomAdvice>();
			RoomFigures figures = Of(preset);
			foreach (RoomRole role in preset.Roles)
			{
				Advise(figures, role, advice);
			}
			return advice;
		}

		private static int Percent(float share) => (int)Math.Round(share * 100f);

		/// <summary>The outline a room leaves on the ground, all its storeys on top of one another.</summary>
		private static void Outline(RoomFigures figures, int sizeX, int sizeZ, int levels, Func<Cell, CellUse> use, Func<Cell, CellCut> cut)
		{
			int cells = 0, minX = sizeX, minZ = sizeZ, maxX = -1, maxZ = -1;
			bool round = false, slanted = false;
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					bool any = false;
					for (int y = 0; y < levels; y++)
					{
						var c = new Cell(x, y, z);
						if (use(c) != CellUse.Empty)
						{
							any = true;
							CellCut corner = cut(c);
							round |= corner == CellCut.Arc;
							slanted |= corner != CellCut.None && corner != CellCut.Arc;
						}
					}
					if (any)
					{
						cells++;
						minX = Math.Min(minX, x);
						maxX = Math.Max(maxX, x);
						minZ = Math.Min(minZ, z);
						maxZ = Math.Max(maxZ, z);
					}
				}
			}
			int box = (maxX - minX + 1) * (maxZ - minZ + 1);
			figures.BoxShare = box > 0 ? (float)cells / box : 0f;
			figures.Silhouette = round ? RoomSilhouette.Round : slanted ? RoomSilhouette.Cut : cells < box ? RoomSilhouette.Angled : RoomSilhouette.Straight;
			figures.Rectangle = figures.Silhouette == RoomSilhouette.Straight;
		}

		private static void Heights(RoomFigures figures, RoomGround ground)
		{
			var at = new int[ground.Layout.Levels * 4];
			var on = new bool[ground.Layout.Levels];
			foreach (Cell c in ground.Floors)
			{
				RoomCell cell = ground.Layout.At(c);
				on[c.Y] = true;
				if (cell.Use == CellUse.Floor)
				{
					at[c.Y * 4 + cell.Rise]++;
				}
			}
			figures.Heights = Array.FindAll(at, count => count > 0).Length;
			figures.Levels = Array.FindAll(on, level => level).Length;
		}

		private static void Doors(RoomFigures figures, RoomLayout layout)
		{
			var levels = new bool[layout.Levels];
			for (int i = 0; i < layout.SizeX * layout.SizeZ * layout.Levels; i++)
			{
				var c = new Cell(i % layout.SizeX, i / (layout.SizeX * layout.SizeZ), i / layout.SizeX % layout.SizeZ);
				figures.WayOut |= layout.At(c).Exit;
				for (int side = 0; side < 4; side++)
				{
					// Counted where a stretch of wall begins.
					if (layout.DoorSide(c, side) && !layout.DoorSide(c.Step(side + 3 & 3), side))
					{
						figures.WaysIn++;
						levels[c.Y] = true;
					}
				}
			}
			figures.WaysInLevels = Array.FindAll(levels, level => level).Length;
			if (layout.NamedDoors)
			{
				figures.WaysIn = Gates(layout);
			}
		}

		/// <summary>Places drawn for doors that touch are one gate, whichever way they look.</summary>
		private static int Gates(RoomLayout layout)
		{
			var joins = new List<(int, int)>();
			var doors = new bool[layout.SizeX * layout.SizeZ * layout.Levels];
			for (int i = 0; i < doors.Length; i++)
			{
				var c = new Cell(i % layout.SizeX, i / (layout.SizeX * layout.SizeZ), i / layout.SizeX % layout.SizeZ);
				doors[i] = layout.At(c).Door;
				Cell west = c.Step(3), south = c.Step(2);
				if (doors[i] && layout.Inside(west) && layout.At(west).Door)
				{
					joins.Add((i, i - 1));
				}
				if (doors[i] && layout.Inside(south) && layout.At(south).Door)
				{
					joins.Add((i, i - layout.SizeX));
				}
			}
			return Parts(doors.Length, joins, doors, out _);
		}

		/// <summary>Where the boss stands, or the floor nearest the middle of the largest stretch of floor without stairs; and that stretch.</summary>
		private static int Middle(RoomGround ground, out bool[] fight)
		{
			fight = null;
			int most = 0;
			var seen = new bool[ground.Floors.Count];
			int marked = -1;
			foreach (RoomMark mark in ground.Layout.Marks)
			{
				marked = mark.Kind == RoomMarkKind.Boss && marked < 0 ? ground.Of(mark.Cell) : marked;
			}
			if (marked >= 0)
			{
				fight = Level(ground, marked, out _);
				return marked;
			}
			for (int i = 0; i < seen.Length; i++)
			{
				if (seen[i])
				{
					continue;
				}
				bool[] part = Level(ground, i, out int count);
				for (int n = 0; n < part.Length; n++)
				{
					seen[n] |= part[n];
				}
				if (count > most)
				{
					most = count;
					fight = part;
				}
			}
			long sumX = 0, sumZ = 0;
			for (int i = 0; i < fight.Length; i++)
			{
				if (fight[i])
				{
					sumX += ground.Floors[i].X;
					sumZ += ground.Floors[i].Z;
				}
			}
			int best = -1;
			long nearest = long.MaxValue;
			for (int i = 0; i < fight.Length; i++)
			{
				if (fight[i] && ground.Layout.At(ground.Floors[i]).Use == CellUse.Floor)
				{
					long x = ground.Floors[i].X * most - sumX, z = ground.Floors[i].Z * most - sumZ, distance = x * x + z * z;
					if (distance < nearest)
					{
						nearest = distance;
						best = i;
					}
				}
			}
			return Math.Max(best, 0);
		}

		/// <summary>The floors joined to one without stairs.</summary>
		private static bool[] Level(RoomGround ground, int from, out int count)
		{
			var part = new bool[ground.Floors.Count];
			var queue = new int[part.Length];
			count = 1;
			queue[0] = from;
			part[from] = true;
			for (int at = 0; at < count; at++)
			{
				for (int side = 0; side < 4; side++)
				{
					int to = ground.Beside(queue[at], side);
					if (to >= 0 && !part[to])
					{
						part[to] = true;
						queue[count++] = to;
					}
				}
			}
			return part;
		}

		private static void Fight(RoomFigures figures, RoomGround ground, int middle, bool[] fight)
		{
			RoomLayout layout = ground.Layout;
			Cell at = ground.Floors[middle];
			int minX = int.MaxValue, maxX = 0, minZ = int.MaxValue, maxZ = 0;
			for (int i = 0; i < fight.Length; i++)
			{
				if (fight[i])
				{
					Cell c = ground.Floors[i];
					figures.FightCells++;
					minX = Math.Min(minX, c.X);
					maxX = Math.Max(maxX, c.X);
					minZ = Math.Min(minZ, c.Z);
					maxZ = Math.Max(maxZ, c.Z);
				}
			}
			int wide = Math.Min(maxX - minX, maxZ - minZ) + 1;
			figures.Across = wide * Size;
			int storeys = 1;
			while (layout.Use(at.Up(storeys)) == CellUse.Air)
			{
				storeys++;
			}
			figures.High = storeys * Storey - layout.At(at).Rise * DungeonPlan.Quarter;
			foreach (DungeonPier pier in layout.Piers)
			{
				int by = ground.Of(pier.Corner);
				figures.Piers += !pier.Low && by >= 0 && fight[by] ? 1 : 0;
			}
			// Two fifths of the width: so many cells to each side of the middle one.
			int reach = Math.Max(1, (int)(wide * 0.2f)), all = 0, clear = 0;
			for (int x = -reach; x <= reach; x++)
			{
				for (int z = -reach; z <= reach; z++)
				{
					var c = new Cell(at.X + x, at.Y, at.Z + z);
					all++;
					bool stands = x > -reach && z > -reach && layout.Piers.Exists(pier => pier.Corner == c);
					clear += ground.Of(c) >= 0 && !stands && layout.At(c).Use == CellUse.Floor && layout.At(c).Rise == layout.At(at).Rise ? 1 : 0;
				}
			}
			figures.MiddleClear = (float)clear / all;
		}

		/// <summary>What can be seen from the middle, four places to a cell, and how far it is to what cannot.</summary>
		private static void Sight(RoomFigures figures, RoomGround ground, int middle, bool[] fight)
		{
			Vector3 eye = Stand(ground, middle);
			eye.y += Eye;
			int all = 0, hidden = 0;
			var far = new int[fight.Length];
			for (int i = 0; i < fight.Length; i++)
			{
				far[i] = int.MaxValue;
				if (!fight[i])
				{
					continue;
				}
				Cell c = ground.Floors[i];
				int own = 0, places = 0;
				for (int n = 0; n < 4; n++)
				{
					var to = new Vector3((c.X + ((n & 1) == 0 ? 0.25f : 0.75f)) * Size, 0f, (c.Z + (n < 2 ? 0.25f : 0.75f)) * Size);
					to.y = Floor(ground.Layout, c, to) + 0.05f;
					if (Solid(ground.Layout, to))
					{
						// Behind a slanting or round wall, or in a pier.
						continue;
					}
					to.y += Body;
					places++;
					own += Sees(ground.Layout, eye, to) ? 0 : 1;
				}
				all += places;
				hidden += own;
				// A quarter of a cell is room enough to stand in.
				if (own > 0)
				{
					far[i] = 0;
					figures.Cover.Add(c);
				}
			}
			figures.HiddenShare = all > 0 ? (float)hidden / all : 0f;
			figures.CoverFar = -1;
			if (figures.Cover.Count == 0)
			{
				return;
			}
			// In half cells: two to go straight, three to go across a corner where nothing is in the way.
			for (bool changed = true; changed;)
			{
				changed = false;
				for (int i = 0; i < far.Length; i++)
				{
					// Off a tier's edge is a way as well, for whoever is up there.
					foreach (int to in ground.Ways[i])
					{
						changed |= far[to] != int.MaxValue && Nearer(i, far[to] + 2);
					}
					for (int side = 0; side < 4; side++)
					{
						int next = side + 1 & 3, ahead = ground.Beside(i, side), beside = ground.Beside(i, next), across = ground.Beside(ahead, next);
						if (across >= 0 && ground.Beside(beside, side) == across)
						{
							changed |= far[i] != int.MaxValue && Nearer(across, far[i] + 3) | far[across] != int.MaxValue && Nearer(i, far[across] + 3);
						}
					}
				}
			}
			int most = -1;
			for (int i = 0; i < far.Length; i++)
			{
				// Nobody stops on steps, or in the way out: it is shut.
				RoomCell cell = ground.Layout.At(ground.Floors[i]);
				if (fight[i] && far[i] != int.MaxValue && far[i] > most && !cell.Exit && cell.Use == CellUse.Floor)
				{
					most = far[i];
					figures.Farthest = ground.Floors[i];
				}
			}
			figures.CoverFar = (most + 1) / 2;

			bool Nearer(int to, int distance)
			{
				if (!fight[to] || far[to] <= distance)
				{
					return false;
				}
				far[to] = distance;
				return true;
			}
		}

		private static Vector3 Stand(RoomGround ground, int floor)
		{
			Cell c = ground.Floors[floor];
			var at = new Vector3((c.X + 0.5f) * Size, 0f, (c.Z + 0.5f) * Size);
			at.y = Floor(ground.Layout, c, at);
			return at;
		}

		/// <summary>How high the floor of a cell is at a place in it.</summary>
		private static float Floor(RoomLayout layout, Cell c, Vector3 at)
		{
			RoomCell cell = layout.At(c);
			float height = c.Y * Storey + cell.Rise * DungeonPlan.Quarter;
			return cell.Use == CellUse.Step ? height + cell.Climb * DungeonPlan.Quarter * Along(c, cell.StepSide, at) : height;
		}

		/// <summary>How far through a cell a place is, going to one side: 0 to 1.</summary>
		private static float Along(Cell c, int side, Vector3 at)
		{
			float x = at.x / Size - c.X, z = at.z / Size - c.Z;
			return Mathf.Clamp01(side == 0 ? z : side == 1 ? x : side == 2 ? 1f - z : 1f - x);
		}

		private static bool Sees(RoomLayout layout, Vector3 from, Vector3 to)
		{
			Vector3 way = to - from;
			int steps = Mathf.CeilToInt(way.magnitude / 0.2f);
			Cell last = CellOf(from);
			for (int i = 1; i < steps; i++)
			{
				Vector3 at = from + way * ((float)i / steps);
				Cell c = CellOf(at);
				if (Solid(layout, at))
				{
					return false;
				}
				if (c != last)
				{
					foreach (RoomLow low in layout.Lows)
					{
						Cell other = low.Cell.Step(low.Side);
						if (at.y < low.Cell.Y * Storey + layout.At(low.Cell).Rise * DungeonPlan.Quarter + LowWall && (low.Cell == c && other == last || low.Cell == last && other == c))
						{
							return false;
						}
					}
					last = c;
				}
			}
			return true;
		}

		private static Cell CellOf(Vector3 at) => new Cell(Mathf.FloorToInt(at.x / Size), Mathf.FloorToInt(at.y / Storey), Mathf.FloorToInt(at.z / Size));

		/// <summary>Whether a place is inside a wall, a floor, a stair or something that stands there.</summary>
		private static bool Solid(RoomLayout layout, Vector3 at)
		{
			Cell c = CellOf(at);
			if (layout.Use(c) == CellUse.Empty)
			{
				return true;
			}
			RoomCell cell = layout.At(c);
			float x = at.x / Size - c.X, z = at.z / Size - c.Z, up = at.y - c.Y * Storey;
			if (cell.Cut != CellCut.None)
			{
				if (cell.Cut == CellCut.Arc)
				{
					foreach (DungeonArc arc in layout.Arcs)
					{
						int alongX = Math.Abs(c.X - arc.Inner.X), alongZ = Math.Abs(c.Z - arc.Inner.Z);
						if (alongX < arc.Radius && alongZ < arc.Radius && c.Y >= arc.Inner.Y && c.Y < arc.Inner.Y + arc.Storeys && arc.At(alongX, alongZ).Up(c.Y - arc.Inner.Y) == c)
						{
							bool east = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast, north = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest;
							float offX = alongX + (east ? x : 1f - x), offZ = alongZ + (north ? z : 1f - z);
							if (offX * offX + offZ * offZ > arc.Radius * arc.Radius)
							{
								return true;
							}
						}
					}
				}
				else
				{
					float toEast = cell.Cut == CellCut.NorthEast || cell.Cut == CellCut.SouthEast ? x : 1f - x, toNorth = cell.Cut == CellCut.NorthEast || cell.Cut == CellCut.NorthWest ? z : 1f - z;
					if (toEast + toNorth > 1f)
					{
						return true;
					}
				}
			}
			if (up > Storey - Slab)
			{
				CellUse over = layout.Use(c.Up());
				if (over != CellUse.Air && over != CellUse.StairAir && over != CellUse.Hole)
				{
					return true;
				}
			}
			if (DungeonPlan.IsFloor(cell.Use) && at.y < Floor(layout, c, at))
			{
				return true;
			}
			if (cell.Use == CellUse.Stair)
			{
				foreach (RoomStair stair in layout.Stairs)
				{
					for (int i = 0; i < 2; i++)
					{
						if (stair.Run(i) == c && up < (i + Along(c, stair.Side, at)) * Storey * 0.5f)
						{
							return true;
						}
					}
				}
			}
			foreach (DungeonPier pier in layout.Piers)
			{
				if (Mathf.Abs(at.x - pier.Corner.X * Size) > PierHalf || Mathf.Abs(at.z - pier.Corner.Z * Size) > PierHalf || c.Y < pier.Corner.Y)
				{
					continue;
				}
				if (pier.Low ? at.y < pier.Corner.Y * Storey + layout.At(pier.Corner).Rise * DungeonPlan.Quarter + ShortPier : !SlabBetween(layout, pier.Corner, c.Y))
				{
					return true;
				}
			}
			foreach (DungeonLandmark land in layout.Landmarks)
			{
				float half = 0.6f * land.Scale;
				if (land.Cell == c && land.Piece != "Altar" && land.Piece != "Sarcophagus" && Mathf.Abs(x - 0.5f) * Size < half && Mathf.Abs(z - 0.5f) * Size < half && at.y < Floor(layout, c, at) + 2.5f * land.Scale)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether a pier from one storey ends under a floor before it comes to another.</summary>
		private static bool SlabBetween(RoomLayout layout, Cell corner, int level)
		{
			for (int y = corner.Y + 1; y <= level; y++)
			{
				if (layout.Use(new Cell(corner.X, y, corner.Z)) != CellUse.Air)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// The round trips: of single cells, and of squares of two by two, which is how something large walks. Counted as the
		/// holes in the floor and the ways over other storeys. <paramref name="wide"/>: the floors a large body can be on, going out from the middle.
		/// </summary>
		private static int Loops(RoomGround ground, out int wideLoops, out bool[] wide, int middle)
		{
			int count = ground.Floors.Count;
			// A square of four floors joined on all sides, by its south-west one, with nothing standing on the corner between them.
			var square = new bool[count];
			var corners = new int[count * 4];
			int ways = 0, squares = 0;
			for (int i = 0; i < count; i++)
			{
				int east = ground.Beside(i, 1), north = ground.Beside(i, 0), far = ground.Beside(east, 0);
				ways += (east >= 0 ? 1 : 0) + (north >= 0 ? 1 : 0);
				if (east < 0 || north < 0 || far < 0 || ground.Beside(north, 1) != far || ground.Layout.Piers.Exists(pier => pier.Corner == ground.Floors[far]))
				{
					continue;
				}
				square[i] = true;
				squares++;
				corners[i * 4] = i;
				corners[i * 4 + 1] = east;
				corners[i * 4 + 2] = north;
				corners[i * 4 + 3] = far;
			}
			var joins = new List<(int, int)>();
			for (int i = 0; i < count; i++)
			{
				for (int side = 0; side < 2; side++)
				{
					int to = ground.Beside(i, side);
					if (to >= 0)
					{
						joins.Add((i, to));
					}
				}
			}
			foreach (RoomStair stair in ground.Layout.Stairs)
			{
				int foot = ground.Of(stair.Foot), head = ground.Of(stair.Head);
				if (foot >= 0 && head >= 0)
				{
					ways++;
					joins.Add((foot, head));
				}
			}
			int loops = ways - count - squares + Parts(count, joins, null, out _);

			joins.Clear();
			int faces = 0, nodes = 0;
			for (int i = 0; i < count; i++)
			{
				if (!square[i])
				{
					continue;
				}
				nodes++;
				int east = ground.Beside(i, 1), north = ground.Beside(i, 0);
				if (square[east])
				{
					joins.Add((i, east));
				}
				if (square[north])
				{
					joins.Add((i, north));
				}
				faces += square[east] && square[north] && square[corners[i * 4 + 3]] ? 1 : 0;
			}
			// Two flights side by side, from the squares both feet are in to those of both heads.
			foreach (RoomStair stair in ground.Layout.Stairs)
			{
				RoomStair other = ground.Layout.Stairs.Find(s => s.Side == stair.Side && s.Foot == stair.Foot.Step(stair.Side + 1 & 3));
				if (other.Foot == stair.Foot || other.Side != stair.Side || other.Foot != stair.Foot.Step(stair.Side + 1 & 3))
				{
					continue;
				}
				int below = SquareOf(ground.Of(stair.Foot), ground.Of(other.Foot)), above = SquareOf(ground.Of(stair.Head), ground.Of(other.Head));
				if (below >= 0 && above >= 0)
				{
					joins.Add((below, above));
				}
			}
			wideLoops = joins.Count - nodes - faces + Parts(count, joins, square, out int[] part);
			wide = new bool[count];
			int own = -1;
			for (int i = 0; i < count && own < 0; i++)
			{
				own = square[i] && Array.IndexOf(corners, middle, i * 4, 4) >= 0 ? part[i] : -1;
			}
			for (int i = 0; i < count; i++)
			{
				for (int n = 0; n < 4 && square[i] && part[i] == own; n++)
				{
					wide[corners[i * 4 + n]] = true;
				}
			}
			return loops;

			int SquareOf(int a, int b)
			{
				for (int i = 0; i < count; i++)
				{
					if (square[i] && Array.IndexOf(corners, a, i * 4, 4) >= 0 && Array.IndexOf(corners, b, i * 4, 4) >= 0)
					{
						return i;
					}
				}
				return -1;
			}
		}

		/// <summary>How many separate parts there are, and which one each is in.</summary>
		private static int Parts(int count, List<(int, int)> joins, bool[] only, out int[] part)
		{
			part = new int[count];
			int parts = 0;
			for (int i = 0; i < count; i++)
			{
				part[i] = i;
				parts += only == null || only[i] ? 1 : 0;
			}
			foreach ((int a, int b) in joins)
			{
				int from = part[a], to = part[b];
				if (from == to)
				{
					continue;
				}
				parts--;
				for (int i = 0; i < count; i++)
				{
					part[i] = part[i] == from ? to : part[i];
				}
			}
			return parts;
		}

		/// <summary>Cells and single stairs without which the floor falls into two parts of three cells or more.</summary>
		private static int Chokes(RoomGround ground)
		{
			int count = ground.Floors.Count, chokes = 0;
			for (int without = 0; without < count; without++)
			{
				chokes += Parted(without, -1, -1) ? 1 : 0;
			}
			foreach (RoomStair stair in ground.Layout.Stairs)
			{
				chokes += Parted(-1, ground.Of(stair.Foot), ground.Of(stair.Head)) ? 1 : 0;
			}
			return chokes;

			bool Parted(int without, int foot, int head)
			{
				var seen = new bool[count];
				var queue = new int[count];
				int parts = 0;
				for (int from = 0; from < count; from++)
				{
					if (seen[from] || from == without)
					{
						continue;
					}
					int found = 1;
					queue[0] = from;
					seen[from] = true;
					for (int at = 0; at < found; at++)
					{
						foreach (int to in ground.Ways[queue[at]])
						{
							bool both = ground.Ways[to].Contains(queue[at]);
							bool gone = to == without || queue[at] == foot && to == head || queue[at] == head && to == foot;
							if (both && !gone && !seen[to])
							{
								seen[to] = true;
								queue[found++] = to;
							}
						}
					}
					parts += found >= 3 ? 1 : 0;
				}
				return parts > 1;
			}
		}

		/// <summary>Counts what a large body can neither walk to nor reach up to: one cell in, and no more than half a storey up. Doorways are let off: they shut.</summary>
		private static void OutOfReach(RoomFigures figures, RoomGround ground, int middle, bool[] wide)
		{
			RoomLayout layout = ground.Layout;
			int floor = Height(middle);
			for (int i = 0; i < wide.Length; i++)
			{
				Cell c = ground.Floors[i];
				if (wide[i] || Height(i) <= floor || layout.At(c).Door || layout.At(c).Exit)
				{
					continue;
				}
				bool near = false;
				for (int n = 0; n < wide.Length && !near; n++)
				{
					Cell o = ground.Floors[n];
					near = wide[n] && Math.Abs(o.X - c.X) + Math.Abs(o.Z - c.Z) <= 1 && Height(i) - Height(n) <= 2;
				}
				figures.OutOfReach += near ? 0 : 1;
			}

			int Height(int i) => ground.Floors[i].Y * 4 + layout.At(ground.Floors[i]).Rise;
		}

		/// <summary>The figures of a whole dungeon.</summary>
		public static DungeonFigures Of(DungeonPlan plan)
		{
			var figures = new DungeonFigures();
			int rectangles = 0, heights = 0, corridor = 0, floor = 0;
			var looks = new string[plan.Spaces.Count];
			var outlines = new RoomFigures[plan.Spaces.Count];
			var cells = new List<Cell>[plan.Spaces.Count];
			for (int i = 0; i < cells.Length; i++)
			{
				cells[i] = new List<Cell>();
			}
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Space < 0)
				{
					continue;
				}
				cells[s.Space].Add(c);
				if (DungeonPlan.IsFloor(s.Use) || s.Use == CellUse.Stair)
				{
					floor++;
					corridor += plan.Spaces[s.Space].IsRoom ? 0 : 1;
				}
			}
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (!space.IsRoom)
				{
					figures.Corridors++;
					figures.LongestStraight = Math.Max(figures.LongestStraight, Straight(plan, cells[space.Id]));
					continue;
				}
				figures.Rooms++;
				RoomFigures room = outlines[space.Id] = new RoomFigures();
				Outline(room, plan, space.Id, cells[space.Id]);
				if (space.Form == SpaceForm.Built)
				{
					figures.BuiltRooms++;
					rectangles += room.Rectangle ? 1 : 0;
					heights += room.Heights > 1 ? 1 : 0;
				}
				looks[space.Id] = space.Preset ?? $"{space.Shape} {Math.Min(space.SizeX, space.SizeZ)} {Math.Max(space.SizeX, space.SizeZ)} {space.Height}";
				figures.Repeats += Array.IndexOf(looks, looks[space.Id]) < space.Id ? 1 : 0;
			}
			figures.Rectangles = figures.BuiltRooms > 0 ? (float)rectangles / figures.BuiltRooms : 0f;
			figures.ManyHeights = figures.BuiltRooms > 0 ? (float)heights / figures.BuiltRooms : 0f;
			figures.CorridorShare = floor > 0 ? (float)corridor / floor : 0f;
			Neighbours(figures, plan, outlines);
			return figures;
		}

		private static void Outline(RoomFigures room, DungeonPlan plan, int space, List<Cell> cells)
		{
			if (cells.Count == 0)
			{
				return;
			}
			int minX = int.MaxValue, minZ = int.MaxValue, maxX = 0, maxZ = 0, high = 0;
			var at = new bool[plan.SizeY * 4];
			foreach (Cell c in cells)
			{
				minX = Math.Min(minX, c.X);
				minZ = Math.Min(minZ, c.Z);
				maxX = Math.Max(maxX, c.X);
				maxZ = Math.Max(maxZ, c.Z);
				high = Math.Max(high, c.Y);
				if (plan[c].Use == CellUse.Floor)
				{
					at[c.Y * 4 + plan[c].Rise] = true;
					room.FloorCells++;
				}
			}
			room.Heights = Array.FindAll(at, some => some).Length;
			Outline(room, maxX - minX + 1, maxZ - minZ + 1, high + 1, c => Of(c).Space == space ? Of(c).Use : CellUse.Empty, c => Of(c).Cut);

			CellState Of(Cell c) => plan[new Cell(c.X + minX, c.Y, c.Z + minZ)];
		}

		/// <summary>Pairs of rooms joined by a door or by one corridor.</summary>
		private static void Neighbours(DungeonFigures figures, DungeonPlan plan, RoomFigures[] outlines)
		{
			var beside = new List<int>[plan.Spaces.Count];
			for (int i = 0; i < beside.Length; i++)
			{
				beside[i] = new List<int>();
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				int a = plan[door.From].Space, b = plan[door.To].Space;
				if (a >= 0 && b >= 0 && a != b)
				{
					beside[a].Add(b);
					beside[b].Add(a);
				}
			}
			var seen = new bool[plan.Spaces.Count * plan.Spaces.Count];
			for (int i = 0; i < beside.Length; i++)
			{
				foreach (int to in beside[i])
				{
					if (plan.Spaces[i].IsRoom && plan.Spaces[to].IsRoom)
					{
						Pair(i, to);
					}
				}
				for (int a = 0; a < beside[i].Count && !plan.Spaces[i].IsRoom; a++)
				{
					for (int b = 0; b < a; b++)
					{
						if (beside[i][a] != beside[i][b] && plan.Spaces[beside[i][a]].IsRoom && plan.Spaces[beside[i][b]].IsRoom)
						{
							Pair(beside[i][a], beside[i][b]);
						}
					}
				}
			}

			void Pair(int a, int b)
			{
				int at = Math.Min(a, b) * plan.Spaces.Count + Math.Max(a, b);
				if (seen[at])
				{
					return;
				}
				seen[at] = true;
				figures.Pairs++;
				RoomFigures one = outlines[a], other = outlines[b];
				figures.Alike += one.Silhouette == other.Silhouette && one.Heights == other.Heights && plan.Spaces[a].Height == plan.Spaces[b].Height ? 1 : 0;
			}
		}

		/// <summary>The longest straight run of a corridor's floor with nothing beside it.</summary>
		private static int Straight(DungeonPlan plan, List<Cell> cells)
		{
			int longest = 0;
			foreach (Cell c in cells)
			{
				for (int side = 0; side < 2; side++)
				{
					if (Goes(c, side + 2))
					{
						continue;
					}
					int run = 0;
					for (Cell at = c; Narrow(at, side); at = at.Step(side))
					{
						run++;
						if (!Goes(at, side))
						{
							break;
						}
					}
					longest = Math.Max(longest, run);
				}
			}
			return longest;

			bool Goes(Cell c, int side) => plan[c].Use == CellUse.Floor && plan[c][side] == EdgeKind.Open && plan[c.Step(side)].Use == CellUse.Floor && plan[c.Step(side)].Space == plan[c].Space;
			bool Narrow(Cell c, int side) => plan[c].Use == CellUse.Floor && !Goes(c, side + 1 & 3) && !Goes(c, side + 3 & 3);
		}
	}
}
