#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The map one draws a room on: one level at a time, a cell wider on every side than the room, so that it can grow. Pressing
	/// and pulling uses the tool in hand, the right button takes away. Columns and rows have their numbers at the edge; pressing
	/// one asks what is to be done with it.
	/// </summary>
	public sealed class RoomCanvas : VisualElement
	{
		private const float Head = 22f, LargestCell = 64f;

		public readonly RoomBrush Brush = new RoomBrush();
		private readonly Label[] numbers = new Label[(RoomPreset.MostCells + 2) * 2];
		private readonly Label words;
		private RoomDraft room;
		private int level;
		private Vector2 origin;
		private float cell = 20f;
		/// <summary>The cell under the pointer and where in it, and the one said to be wrong; -9 for none.</summary>
		private Vector2Int over = new Vector2Int(-9, -9), wrong = new Vector2Int(-9, -9);
		private Vector2 within;
		private int wrongLevel;
		private RoomTool held;
		private bool drawing;

		/// <summary>Before the first change of a stroke, with its name for undo; after each change; and when one could not be made, why.</summary>
		public Action<string> Begins;
		public Action Changed;
		public Action<string> Refused;
		/// <summary>A column's (true) or a row's number was pressed.</summary>
		public Action<bool, int, Rect> LinePressed;

		public RoomCanvas()
		{
			AddToClassList("dungeons-map");
			AddToClassList("dungeons-canvas");
			style.overflow = Overflow.Hidden;
			focusable = true;
			generateVisualContent += Draw;
			for (int i = 0; i < numbers.Length; i++)
			{
				bool column = i < numbers.Length / 2;
				int line = i % (numbers.Length / 2);
				Label number = numbers[i] = new Label { tooltip = "Press it to lay it more than once, to put another beside it or to take it out." };
				number.AddToClassList("dungeons-canvas__line");
				number.RegisterCallback<PointerDownEvent>(evt =>
				{
					LinePressed?.Invoke(column, line, number.worldBound);
					evt.StopPropagation();
				});
				Add(number);
			}
			words = new Label { pickingMode = PickingMode.Ignore };
			words.AddToClassList("dungeons-canvas__words");
			Add(words);
			RegisterCallback<GeometryChangedEvent>(_ => Settle());
			RegisterCallback<PointerDownEvent>(Down);
			RegisterCallback<PointerMoveEvent>(evt =>
			{
				Vector2Int was = over;
				Point(evt.localPosition);
				if (drawing && over != was)
				{
					Use(false);
				}
				MarkDirtyRepaint();
			});
			RegisterCallback<PointerLeaveEvent>(_ =>
			{
				over = new Vector2Int(-9, -9);
				words.text = string.Empty;
				MarkDirtyRepaint();
			});
			RegisterCallback<PointerUpEvent>(evt => Stop(evt.pointerId));
			RegisterCallback<PointerCaptureOutEvent>(evt => Stop(evt.pointerId));
		}

		/// <summary>Shows a level of a room; the cell said to be wrong stays until it is told otherwise.</summary>
		public void Show(RoomDraft shown, int shownLevel)
		{
			room = shown;
			level = shownLevel;
			if (!drawing)
			{
				Settle();
			}
			PlaceNumbers();
			MarkDirtyRepaint();
		}

		/// <summary>Marks a cell something is wrong with, or none with a column of -9.</summary>
		public void Wrong(int atLevel, int column, int row)
		{
			wrongLevel = atLevel;
			wrong = new Vector2Int(column, row);
			MarkDirtyRepaint();
		}

		/// <summary>Uses the tool on a cell, as pressing its middle does.</summary>
		public void Press(int column, int row, float x = 0.5f, float y = 0.5f)
		{
			over = new Vector2Int(column, row);
			within = new Vector2(x, y);
			Begins?.Invoke(Brush.Tool.ToString());
			Use(true);
		}

		// ── Drawing with it ───────────────────────────────────────────

		private void Down(PointerDownEvent evt)
		{
			Focus();
			if (drawing || evt.button > 1 || room == null)
			{
				return;
			}
			Point(evt.localPosition);
			if (over.x < -1 || over.y < -1 || over.x > room.Columns || over.y > room.Rows)
			{
				return;
			}
			held = Brush.Tool;
			if (evt.button == 1)
			{
				Brush.Tool = RoomTool.Erase;
			}
			drawing = true;
			this.CapturePointer(evt.pointerId);
			Begins?.Invoke(evt.button == 1 ? "Take away" : "Draw a room");
			Use(true);
			evt.StopPropagation();
		}

		private void Stop(int pointer)
		{
			if (!drawing)
			{
				return;
			}
			drawing = false;
			Brush.Tool = held;
			if (this.HasPointerCapture(pointer))
			{
				this.ReleasePointer(pointer);
			}
			Settle();
			PlaceNumbers();
			MarkDirtyRepaint();
		}

		private void Use(bool first)
		{
			string why = Brush.Use(room, level, over.x, over.y, within.x, within.y, first, out int right, out int down);
			// The map stays under the pointer when it grows at the west or the north.
			origin -= new Vector2(right, down) * cell;
			over += new Vector2Int(right, down);
			if (why != null)
			{
				Refused?.Invoke(why);
				return;
			}
			Changed?.Invoke();
		}

		private void Point(Vector2 at)
		{
			Vector2 cells = (at - origin) / cell;
			over = new Vector2Int(Mathf.FloorToInt(cells.x), Mathf.FloorToInt(cells.y));
			within = cells - over;
			words.text = room == null || !room.Inside(over.x, over.y) ? string.Empty : $"Column {over.x}, row {over.y}: {Words(room, level, over.x, over.y)}";
		}

		/// <summary>What is drawn in a cell, in words.</summary>
		public static string Words(RoomDraft room, int level, int column, int row)
		{
			char c = room[level, column, row];
			switch (c)
			{
				case RoomDraft.Nothing: return "not part of the room";
				case RoomDraft.Air: return "open air";
				case RoomDraft.Water: return "floor under water";
				case RoomDraft.Door: return "floor, a door may be here";
				case RoomDraft.Exit: return "floor, the way out after the boss";
				case RoomDraft.Hole: return "a hole to the floor below";
				case RoomDraft.Open: return "floor, its drops have no railing";
				case RoomDraft.Rubble: return "floor with rubble";
			}
			int rise = RoomDraft.Rise(c);
			return RoomDraft.IsFlight(c) ? "a stair to the next level" : RoomDraft.IsStep(c) ? "steps" : RoomDraft.IsCut(c) ? "floor with its corner cut off"
				: RoomDraft.IsRound(c) ? "a round corner" : rise > 0 ? $"floor raised by {rise} of 4" : "floor";
		}

		// ── Where it all is ───────────────────────────────────────────

		private void Settle()
		{
			Vector2 area = contentRect.size;
			if (room == null || !(area.x > 40f) || !(area.y > 40f))
			{
				return;
			}
			int columns = room.Columns + 2, rows = room.Rows + 2;
			cell = Mathf.Min((area.x - Head) / columns, (area.y - Head) / rows, LargestCell);
			origin = new Vector2(Head + (area.x - Head - columns * cell) * 0.5f + cell, Head + (area.y - Head - rows * cell) * 0.5f + cell);
			PlaceNumbers();
		}

		private void PlaceNumbers()
		{
			int half = numbers.Length / 2;
			for (int i = 0; i < numbers.Length; i++)
			{
				bool column = i < half;
				int line = i % half;
				Label number = numbers[i];
				bool there = room != null && line < (column ? room.Columns : room.Rows);
				number.style.display = there ? DisplayStyle.Flex : DisplayStyle.None;
				if (!there)
				{
					continue;
				}
				int stretch = room.StretchOf(column, line);
				number.text = stretch > 0 ? $"{line} +{stretch}" : line.ToString();
				number.EnableInClassList("dungeons-canvas__line--more", stretch > 0);
				number.style.left = column ? origin.x + line * cell : origin.x - cell - Head;
				number.style.top = column ? origin.y - cell - Head : origin.y + line * cell;
				number.style.width = column ? cell : Head + cell * 0.6f;
				number.style.height = column ? Head : cell;
			}
		}

		// ── The picture ───────────────────────────────────────────────

		private void Draw(MeshGenerationContext context)
		{
			if (room == null || !(contentRect.width > 40f))
			{
				return;
			}
			Painter2D painter = context.painter2D;
			RoomDrawing.Level(painter, room, level, origin, cell);
			painter.lineWidth = 1f;
			painter.strokeColor = new Color(1f, 1f, 1f, 0.09f);
			painter.BeginPath();
			for (int c = -1; c <= room.Columns + 1; c++)
			{
				painter.MoveTo(origin + new Vector2(c, -1) * cell);
				painter.LineTo(origin + new Vector2(c, room.Rows + 1) * cell);
			}
			for (int r = -1; r <= room.Rows + 1; r++)
			{
				painter.MoveTo(origin + new Vector2(-1, r) * cell);
				painter.LineTo(origin + new Vector2(room.Columns + 1, r) * cell);
			}
			painter.Stroke();
			if (wrong.x > -9 && wrongLevel == level)
			{
				Frame(painter, wrong, new Color(1f, 0.36f, 0.32f), 3f);
			}
			if (over.x >= -1 && over.y >= -1 && over.x <= room.Columns && over.y <= room.Rows)
			{
				Hint(painter);
			}
		}

		/// <summary>Shows what the tool would touch: a cell, a corner of the grid or a side.</summary>
		private void Hint(Painter2D painter)
		{
			var colour = new Color(1f, 1f, 1f, 0.8f);
			Vector2 at = origin + (Vector2)over * cell;
			switch (Brush.Tool)
			{
				case RoomTool.Pier:
				case RoomTool.LowPier:
					painter.strokeColor = colour;
					painter.lineWidth = 1.5f;
					painter.BeginPath();
					painter.Arc(at + new Vector2(within.x > 0.5f ? cell : 0f, within.y > 0.5f ? cell : 0f), cell * 0.2f, 0f, 360f);
					painter.Stroke();
					return;
				case RoomTool.LowWall:
				{
					int side = RoomBrush.NearestSide(within.x, within.y);
					Vector2 from = at + new Vector2(side == 1 ? cell : 0f, side == 2 ? cell : 0f);
					painter.strokeColor = colour;
					painter.lineWidth = 3f;
					painter.BeginPath();
					painter.MoveTo(from);
					painter.LineTo(from + ((side & 1) == 0 ? new Vector2(cell, 0f) : new Vector2(0f, cell)));
					painter.Stroke();
					return;
				}
				case RoomTool.Stair:
				{
					Vector2 along = RoomDrawing.Out(Brush.Side);
					Frame(painter, over, colour, 1.5f);
					Frame(painter, over + new Vector2Int(Mathf.RoundToInt(along.x), Mathf.RoundToInt(along.y)), colour, 1.5f);
					break;
				}
				default: Frame(painter, over, colour, 1.5f); break;
			}
			if (RoomBrush.Turns(Brush.Tool))
			{
				Vector2 middle = at + Vector2.one * (cell * 0.5f), along = RoomDrawing.Out(Brush.Side) * (cell * 0.32f), across = new Vector2(-along.y, along.x) * 0.6f;
				painter.strokeColor = colour;
				painter.lineWidth = 2f;
				painter.BeginPath();
				painter.MoveTo(middle - along);
				painter.LineTo(middle + along);
				painter.LineTo(middle + across);
				painter.MoveTo(middle + along);
				painter.LineTo(middle - across);
				painter.Stroke();
			}
		}

		private void Frame(Painter2D painter, Vector2Int at, Color colour, float width)
		{
			Vector2 corner = origin + (Vector2)at * cell;
			painter.strokeColor = colour;
			painter.lineWidth = width;
			painter.BeginPath();
			painter.MoveTo(corner);
			painter.LineTo(corner + new Vector2(cell, 0f));
			painter.LineTo(corner + new Vector2(cell, cell));
			painter.LineTo(corner + new Vector2(0f, cell));
			painter.ClosePath();
			painter.Stroke();
		}
	}
}
#endif
