#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Draws a room as a small map: floors in colours that go from dark and cool at the bottom to light and warm at the top,
	/// stairs with an arrow up, walls where the room ends. The room library, the designer and the styles' tiles all use it.
	/// </summary>
	public static class RoomDrawing
	{
		private static readonly Color Low = new Color32(58, 82, 112, 255), Middle = new Color32(112, 128, 128, 255), High = new Color32(222, 190, 128, 255);

		/// <summary>The colour of a floor so many quarters of a storey over the room's lowest, of <paramref name="most"/>.</summary>
		public static Color Height(float quarters, int most)
		{
			float at = most > 0 ? Mathf.Clamp01(quarters / most) : 0f;
			return at < 0.5f ? Color.Lerp(Low, Middle, at * 2f) : Color.Lerp(Middle, High, at * 2f - 1f);
		}

		private static int Most(RoomDraft room) => Mathf.Max(4, (room.Levels - 1) * 4);

		/// <summary>One level with its north-west corner at <paramref name="at"/>, <paramref name="cell"/> pixels to a cell.</summary>
		/// <param name="under">Whether what lies under open air shows through.</param>
		public static void Level(Painter2D painter, RoomDraft room, int level, Vector2 at, float cell, bool under = true)
		{
			painter.lineCap = LineCap.Butt;
			painter.lineJoin = LineJoin.Miter;
			Floors(painter, room, level, at, cell, under);
			Flights(painter, room, level, at, cell);
			Sides(painter, room, level, at, cell);
			Things(painter, room, level, at, cell);
		}

		// ── Floors ────────────────────────────────────────────────────

		private static void Floors(Painter2D painter, RoomDraft room, int level, Vector2 at, float cell, bool under)
		{
			int most = Most(room);
			// First: inside a round corner there may be other floors, drawn over it.
			foreach ((int column, int row, int radius, CellCut corner) in room.Arcs(level))
			{
				Vector2 middle = ArcMiddle(at, cell, column, row, corner);
				painter.fillColor = Colour(room, level, column, row, most, under);
				painter.BeginPath();
				painter.MoveTo(middle);
				painter.Arc(middle, radius * cell, ArcFrom(corner), ArcFrom(corner) + 90f);
				painter.ClosePath();
				painter.Fill();
			}
			for (int row = 0; row < room.Rows; row++)
			{
				for (int column = 0; column < room.Columns; column++)
				{
					char what = room[level, column, row];
					if (what == RoomDraft.Nothing || room.IsRoundAt(level, column, row))
					{
						continue;
					}
					Vector2 corner = at + new Vector2(column, row) * cell;
					Color colour = Colour(room, level, column, row, most, under);
					Vector2 nw = corner, ne = corner + new Vector2(cell, 0f), se = corner + new Vector2(cell, cell), sw = corner + new Vector2(0f, cell);
					switch (room.CutOf(level, column, row))
					{
						case CellCut.NorthEast: Fill(painter, colour, nw, se, sw); break;
						case CellCut.NorthWest: Fill(painter, colour, ne, se, sw); break;
						case CellCut.SouthEast: Fill(painter, colour, nw, ne, sw); break;
						case CellCut.SouthWest: Fill(painter, colour, nw, ne, se); break;
						default: Fill(painter, colour, nw, ne, se, sw); break;
					}
					if (what == RoomDraft.Hole)
					{
						painter.fillColor = DungeonMapColours.Hole;
						painter.strokeColor = DungeonMapColours.HoleRim;
						painter.lineWidth = Mathf.Max(1f, cell * 0.08f);
						painter.BeginPath();
						painter.Arc(corner + Vector2.one * (cell * 0.5f), cell * 0.32f, 0f, 360f);
						painter.ClosePath();
						painter.Fill();
						painter.Stroke();
					}
					else if (what == RoomDraft.Rubble)
					{
						Color stone = Color.Lerp(colour, Color.black, 0.5f);
						Fill(painter, stone, corner + new Vector2(0.2f, 0.7f) * cell, corner + new Vector2(0.4f, 0.35f) * cell, corner + new Vector2(0.6f, 0.72f) * cell);
						Fill(painter, stone, corner + new Vector2(0.55f, 0.6f) * cell, corner + new Vector2(0.72f, 0.4f) * cell, corner + new Vector2(0.85f, 0.65f) * cell);
					}
				}
			}
		}

		/// <summary>What one sees looking down into a cell: its floor, or through air the floor under it, darker.</summary>
		private static Color Colour(RoomDraft room, int level, int column, int row, int most, bool under)
		{
			int down = 0;
			char what = room[level, column, row];
			while (what == RoomDraft.Air && level > 0)
			{
				level--;
				down++;
				what = room[level, column, row];
			}
			Color colour = Height(level * 4 + RoomDraft.Rise(what) + (RoomDraft.IsFlight(what) ? 2f : RoomDraft.IsStep(what) ? 0.5f : 0f), most);
			if (what == RoomDraft.Water)
			{
				colour = Color.Lerp(colour, DungeonMapColours.Water, 0.7f);
			}
			return down == 0 && what != RoomDraft.Air ? colour : Color.Lerp(DungeonMapColours.Back, colour, under ? 0.3f : 0.12f);
		}

		private static Vector2 ArcMiddle(Vector2 at, float cell, int column, int row, CellCut corner)
		{
			bool east = corner == CellCut.NorthEast || corner == CellCut.SouthEast, north = corner == CellCut.NorthEast || corner == CellCut.NorthWest;
			return at + new Vector2(column + (east ? 0 : 1), row + (north ? 1 : 0)) * cell;
		}

		/// <summary>Degrees clockwise from the right, as the painter counts them.</summary>
		private static float ArcFrom(CellCut corner) => corner == CellCut.SouthEast ? 0f : corner == CellCut.SouthWest ? 90f : corner == CellCut.NorthWest ? 180f : 270f;

		// ── Stairs ────────────────────────────────────────────────────

		private static void Flights(Painter2D painter, RoomDraft room, int level, Vector2 at, float cell)
		{
			for (int row = 0; row < room.Rows; row++)
			{
				for (int column = 0; column < room.Columns; column++)
				{
					char here = room[level, column, row], below = level > 0 ? room[level - 1, column, row] : RoomDraft.Nothing;
					Vector2 middle = at + new Vector2(column + 0.5f, row + 0.5f) * cell;
					int step = RoomDraft.Steps.IndexOf(here);
					if (step >= 0)
					{
						Treads(painter, middle, step, cell, 4, 0.55f);
						Head(painter, middle, step, cell * 0.2f, new Color(1f, 1f, 1f, 0.85f));
						continue;
					}
					// Seen from above, a flight leads down from its head.
					bool lower = RoomDraft.IsFlight(here);
					int side = RoomDraft.Flights.IndexOf(lower ? here : below);
					if (side < 0 || !lower && here != RoomDraft.Air)
					{
						continue;
					}
					Treads(painter, middle, side, cell, 5, lower ? 0.5f : 0.25f);
					int c = column, r = row;
					RoomDraft.Move(side, ref c, ref r);
					bool first = room[lower ? level : level - 1, c, r] == (lower ? here : below), flat = lower;
					if (first == flat)
					{
						continue;
					}
					// One arrow for the two cells, on the one it points out of.
					Head(painter, middle, flat ? side : (side + 2) & 3, cell * 0.3f, flat ? Color.white : DungeonMapColours.Down);
				}
			}
		}

		private static void Treads(Painter2D painter, Vector2 middle, int side, float cell, int count, float strength)
		{
			Vector2 along = Out(side), across = new Vector2(-along.y, along.x);
			painter.strokeColor = new Color(1f, 1f, 1f, strength);
			painter.lineWidth = 1f;
			painter.BeginPath();
			for (int i = 0; i < count; i++)
			{
				Vector2 at = middle + along * (((i + 0.5f) / count - 0.5f) * cell);
				painter.MoveTo(at - across * (cell * 0.42f));
				painter.LineTo(at + across * (cell * 0.42f));
			}
			painter.Stroke();
		}

		private static void Head(Painter2D painter, Vector2 middle, int side, float size, Color colour)
		{
			Vector2 along = Out(side), across = new Vector2(-along.y, along.x);
			Fill(painter, colour, middle + along * size, middle - along * (size * 0.5f) + across * (size * 0.8f), middle - along * (size * 0.5f) - across * (size * 0.8f));
		}

		/// <summary>A side's direction on the page, where north is up.</summary>
		public static Vector2 Out(int side) => new Vector2(side == 1 ? 1f : side == 3 ? -1f : 0f, side == 0 ? -1f : side == 2 ? 1f : 0f);

		// ── What stands on the sides ──────────────────────────────────

		private static void Sides(Painter2D painter, RoomDraft room, int level, Vector2 at, float cell)
		{
			float wall = Mathf.Clamp(cell * 0.14f, 1f, 4f);
			var walls = new List<Vector2>();
			var rails = new List<Vector2>();
			var ledges = new List<Vector2>();
			var teeth = new List<Vector2>();
			var doors = new List<(Vector2 a, Vector2 b, bool exit)>();
			for (int row = 0; row < room.Rows; row++)
			{
				for (int column = 0; column < room.Columns; column++)
				{
					char here = room[level, column, row];
					if (here == RoomDraft.Nothing)
					{
						continue;
					}
					Vector2 middle = at + new Vector2(column + 0.5f, row + 0.5f) * cell;
					CellCut cut = room.CutOf(level, column, row);
					if (cut != CellCut.None)
					{
						float half = cell * 0.5f;
						bool falls = cut == CellCut.NorthEast || cut == CellCut.SouthWest;
						walls.Add(middle + new Vector2(-half, falls ? -half : half));
						walls.Add(middle + new Vector2(half, falls ? half : -half));
					}
					for (int side = 0; side < 4; side++)
					{
						Vector2 along = Out(side), across = new Vector2(-along.y, along.x);
						Vector2 a = middle + (along - across) * (cell * 0.5f), b = middle + (along + across) * (cell * 0.5f);
						char there = room.Beside(level, column, row, side);
						if (there == RoomDraft.Nothing)
						{
							if (room.IsCutOff(level, column, row, side))
							{
								continue;
							}
							walls.Add(a);
							walls.Add(b);
							if (here == RoomDraft.Door || here == RoomDraft.Exit)
							{
								doors.Add((Vector2.Lerp(a, b, 0.18f), Vector2.Lerp(a, b, 0.82f), here == RoomDraft.Exit));
							}
							continue;
						}
						switch (Drop(room, level, column, row, side))
						{
							case 1:
								rails.Add(a);
								rails.Add(b);
								break;
							case 2:
								ledges.Add(a);
								ledges.Add(b);
								for (int i = 0; i < 3; i++)
								{
									Vector2 from = Vector2.Lerp(a, b, (i + 0.5f) / 3f);
									teeth.Add(from);
									teeth.Add(from + along * (cell * 0.16f));
								}
								break;
						}
					}
				}
			}
			Lines(painter, rails, DungeonMapColours.Rail, wall * 0.5f);
			Lines(painter, ledges, DungeonMapColours.Down, wall * 0.6f);
			Lines(painter, teeth, DungeonMapColours.Down, wall * 0.6f);
			Lines(painter, walls, DungeonMapColours.Wall, wall);
			foreach ((int column, int row, int radius, CellCut corner) in room.Arcs(level))
			{
				painter.strokeColor = DungeonMapColours.Wall;
				painter.lineWidth = wall;
				painter.BeginPath();
				painter.Arc(ArcMiddle(at, cell, column, row, corner), radius * cell, ArcFrom(corner), ArcFrom(corner) + 90f);
				painter.Stroke();
			}
			foreach ((Vector2 a, Vector2 b, bool exit) in doors)
			{
				Lines(painter, new List<Vector2> { a, b }, exit ? DungeonMapColours.WayOut : DungeonMapColours.WayIn, wall * 1.5f);
			}
		}

		/// <summary>What is at the edge of a floor towards something lower: 0 nothing, 1 a railing, 2 a ledge one can jump off.</summary>
		private static int Drop(RoomDraft room, int level, int column, int row, int side)
		{
			char here = room[level, column, row], there = room.Beside(level, column, row, side);
			if (!RoomDraft.IsFloor(here) || RoomDraft.IsRound(here) && RoomDraft.IsRound(there))
			{
				return 0;
			}
			if (there == RoomDraft.Air)
			{
				int c = column, r = row;
				RoomDraft.Move(side, ref c, ref r);
				char below = level > 0 ? room[level - 1, c, r] : RoomDraft.Nothing;
				// The head of a flight is no edge.
				if (RoomDraft.Flights.IndexOf(below) == ((side + 2) & 3) && below != RoomDraft.Nothing)
				{
					return 0;
				}
				return here == RoomDraft.Open ? 2 : 1;
			}
			if (RoomDraft.IsStep(here) || RoomDraft.IsStep(there) || !RoomDraft.IsFloor(there))
			{
				return 0;
			}
			return RoomDraft.Rise(here) > RoomDraft.Rise(there) ? 2 : 0;
		}

		// ── What stands in it ─────────────────────────────────────────

		private static void Things(Painter2D painter, RoomDraft room, int level, Vector2 at, float cell)
		{
			foreach (RoomDraftThing thing in room.Things)
			{
				if (room.LevelOf(thing) != level)
				{
					continue;
				}
				Vector2 corner = at + new Vector2(thing.Column, thing.Row) * cell, middle = corner + Vector2.one * (cell * 0.5f);
				switch (thing.Kind)
				{
					case RoomDraftThing.Sort.Pier: Disc(painter, corner, Mathf.Max(1.5f, cell * 0.17f), DungeonMapColours.Pier, true); break;
					case RoomDraftThing.Sort.LowPier: Disc(painter, corner, Mathf.Max(1.5f, cell * 0.14f), DungeonMapColours.Pier, false); break;
					case RoomDraftThing.Sort.LowWall:
					{
						Vector2 along = Out(thing.Side), across = new Vector2(-along.y, along.x);
						Lines(painter, new List<Vector2> { middle + (along - across * 0.86f) * (cell * 0.5f), middle + (along + across * 0.86f) * (cell * 0.5f) }, DungeonMapColours.Pier, Mathf.Clamp(cell * 0.12f, 1f, 3.5f));
						break;
					}
					case RoomDraftThing.Sort.Landmark: DungeonMapView.Diamond(painter, middle, cell * 0.32f * Mathf.Clamp(thing.Scale, 0.7f, 1.6f)); break;
					default: Mark(painter, thing.Mark, middle, cell * 0.24f); break;
				}
			}
		}

		/// <summary>The sign for somebody or something that is wanted in a place.</summary>
		public static void Mark(Painter2D painter, RoomMarkKind kind, Vector2 at, float size)
		{
			switch (kind)
			{
				case RoomMarkKind.Boss:
					Disc(painter, at, size * 1.35f, DungeonMapColours.Role(RoomRole.Boss), true);
					Disc(painter, at, size * 1.35f, Color.white, false);
					break;
				case RoomMarkKind.Foe: Disc(painter, at, size, DungeonMapColours.Trap, true); break;
				case RoomMarkKind.Guard: Fill(painter, DungeonMapColours.Trap, at + new Vector2(-size, -size), at + new Vector2(size, -size), at + new Vector2(size, size), at + new Vector2(-size, size)); break;
				case RoomMarkKind.Lookout: Fill(painter, DungeonMapColours.Trap, at + new Vector2(0f, -size * 1.2f), at + new Vector2(size, size), at + new Vector2(-size, size)); break;
				case RoomMarkKind.Key: Disc(painter, at, size, DungeonMapColours.Lock(0), true); break;
				case RoomMarkKind.View:
					// An eye.
					Disc(painter, at, size * 1.2f, Color.white, false);
					Disc(painter, at, size * 0.5f, Color.white, true);
					break;
				default:
					Fill(painter, DungeonMapColours.Role(RoomRole.Treasure), at + new Vector2(-size * 1.2f, -size * 0.8f), at + new Vector2(size * 1.2f, -size * 0.8f), at + new Vector2(size * 1.2f, size * 0.8f), at + new Vector2(-size * 1.2f, size * 0.8f));
					break;
			}
		}

		// ── Strokes ───────────────────────────────────────────────────

		private static void Disc(Painter2D painter, Vector2 at, float radius, Color colour, bool full)
		{
			painter.BeginPath();
			painter.Arc(at, radius, 0f, 360f);
			painter.ClosePath();
			if (full)
			{
				painter.fillColor = colour;
				painter.Fill();
				return;
			}
			painter.strokeColor = colour;
			painter.lineWidth = Mathf.Max(1f, radius * 0.4f);
			painter.Stroke();
		}

		/// <summary>Separate lines, two points each.</summary>
		private static void Lines(Painter2D painter, List<Vector2> points, Color colour, float width)
		{
			if (points.Count == 0)
			{
				return;
			}
			painter.strokeColor = colour;
			painter.lineWidth = width;
			painter.BeginPath();
			for (int i = 0; i + 1 < points.Count; i += 2)
			{
				painter.MoveTo(points[i]);
				painter.LineTo(points[i + 1]);
			}
			painter.Stroke();
		}

		private static void Fill(Painter2D painter, Color colour, params Vector2[] corners)
		{
			painter.fillColor = colour;
			painter.BeginPath();
			painter.MoveTo(corners[0]);
			for (int i = 1; i < corners.Length; i++)
			{
				painter.LineTo(corners[i]);
			}
			painter.ClosePath();
			painter.Fill();
		}
	}

	/// <summary>A room with all its levels side by side, the lowest at the left, as large as there is room for.</summary>
	public sealed class RoomPicture : VisualElement
	{
		private const float Gap = 1.2f, LargestCell = 22f;

		private RoomDraft room;
		private int only = -1;

		public RoomPicture()
		{
			AddToClassList("dungeons-room__picture");
			pickingMode = PickingMode.Ignore;
			generateVisualContent += Draw;
		}

		/// <param name="level">One level alone, or -1 for all of them.</param>
		public void Show(RoomDraft shown, int level = -1)
		{
			room = shown;
			only = level;
			MarkDirtyRepaint();
		}

		private void Draw(MeshGenerationContext context)
		{
			Vector2 area = contentRect.size;
			if (room == null || area.x < 4f || area.y < 4f)
			{
				return;
			}
			int count = only >= 0 ? 1 : room.Levels;
			// Three levels in a row are read at once, more go on in a second row.
			int across = Mathf.Min(count, 3), rows = (count + across - 1) / across;
			float cell = Mathf.Min((area.x - 6f) / (across * room.Columns + (across - 1) * Gap), (area.y - 6f) / (rows * room.Rows + (rows - 1) * Gap), LargestCell);
			var step = new Vector2((room.Columns + Gap) * cell, (room.Rows + Gap) * cell);
			Vector2 from = (area - new Vector2(across * step.x - Gap * cell, rows * step.y - Gap * cell)) * 0.5f;
			for (int i = 0; i < count; i++)
			{
				RoomDrawing.Level(context.painter2D, room, only >= 0 ? only : i, from + new Vector2(i % across * step.x, i / across * step.y), cell);
			}
		}
	}
}
#endif
