#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The map of a dungeon: one floor from above, or every floor at once. Drag to move it, the wheel zooms, pointing at a
	/// thing says what it is, a click on a stair or a hole goes where it leads.
	/// </summary>
	public sealed class DungeonMapView : VisualElement
	{
		private const float FitMargin = 26f;

		private DungeonMapModel model;
		private DungeonTour tour;
		private DungeonMapProjection view;
		private int level;
		private bool whole;
		private bool framed;

		private readonly VisualElement canvas, names, over;
		private readonly Label hoverBox;
		private readonly List<Label> labels = new List<Label>();
		private int labelsUsed;
		private readonly Label empty;

		private DungeonMapHit hover;
		private bool pressed, moved;
		private Vector2 pressedAt, panAtPress;

		private bool walking;
		private float walked;
		private double lastTick;
		private IVisualElementScheduledItem ticker;

		/// <summary>The floor shown changed, by a click on a stair or by the walker.</summary>
		public event Action FloorChanged;
		/// <summary>The walk started, moved on or stopped.</summary>
		public event Action WalkChanged;

		private bool byKit;

		/// <summary>Whether floors are in the colour of the kit they are built from instead of what the room is for.</summary>
		public bool ByKit
		{
			get => byKit;
			set
			{
				byKit = value;
				Redraw();
			}
		}

		private bool showWay;

		/// <summary>Whether the way to the boss and the way back out are drawn over the map.</summary>
		public bool ShowWay
		{
			get => showWay;
			set
			{
				showWay = value;
				over.MarkDirtyRepaint();
			}
		}

		public int Level => level;
		public bool Whole => whole;
		public bool Walking => walking;
		public DungeonTour Tour => tour;
		/// <summary>How far the walker is, metres.</summary>
		public float Walked => walked;

		public DungeonMapView()
		{
			AddToClassList("dungeons-map");
			style.overflow = Overflow.Hidden;
			focusable = true;

			canvas = Layer();
			canvas.generateVisualContent += DrawMap;
			over = Layer();
			over.generateVisualContent += DrawOver;
			names = Layer();
			hoverBox = new Label { pickingMode = PickingMode.Ignore };
			hoverBox.AddToClassList("dungeons-hover");
			hoverBox.style.display = DisplayStyle.None;
			Add(hoverBox);
			empty = new Label { pickingMode = PickingMode.Ignore };
			empty.AddToClassList("dungeons-map-empty");
			Add(empty);

			RegisterCallback<GeometryChangedEvent>(evt =>
			{
				if (!framed || evt.oldRect.size != evt.newRect.size)
				{
					Fit();
				}
			});
			RegisterCallback<WheelEvent>(evt =>
			{
				if (model == null)
				{
					return;
				}
				view = view.Zoomed(Mathf.Pow(1.12f, -Mathf.Clamp(evt.delta.y, -4f, 4f)), evt.localMousePosition);
				Redraw();
				evt.StopPropagation();
			});
			RegisterCallback<PointerDownEvent>(OnPointerDown);
			RegisterCallback<PointerMoveEvent>(OnPointerMove);
			RegisterCallback<PointerUpEvent>(OnPointerUp);
			RegisterCallback<PointerLeaveEvent>(_ => SetHover(default, Vector2.zero));
			RegisterCallback<KeyDownEvent>(evt =>
			{
				if (evt.keyCode == KeyCode.F)
				{
					Fit();
					evt.StopPropagation();
				}
			});
			RegisterCallback<DetachFromPanelEvent>(_ => StopWalk());
		}

		private VisualElement Layer()
		{
			var layer = new VisualElement { pickingMode = PickingMode.Ignore };
			layer.style.position = Position.Absolute;
			layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0f;
			Add(layer);
			return layer;
		}

		/// <summary>Shows a plan. The place looked at is kept when <paramref name="keepView"/> is set and the floor still exists.</summary>
		public void Show(DungeonMapModel plan, DungeonTour way, bool keepView)
		{
			bool had = model != null;
			model = plan;
			tour = way;
			walked = 0f;
			if (walking)
			{
				StopWalk();
			}
			hover = new DungeonMapHit { Space = -1, GoesTo = -1 };
			hoverBox.style.display = DisplayStyle.None;
			empty.style.display = DisplayStyle.None;
			if (!had || !keepView || !model.Levels.Contains(level))
			{
				level = model.Plan.Spaces[model.Plan.StartSpace].Level;
			}
			Fit();
			FloorChanged?.Invoke();
		}

		/// <summary>Shows nothing but a sentence saying what to do.</summary>
		public void ShowNothing(string words)
		{
			model = null;
			tour = null;
			StopWalk();
			empty.text = words;
			empty.style.display = DisplayStyle.Flex;
			hoverBox.style.display = DisplayStyle.None;
			Redraw();
			FloorChanged?.Invoke();
		}

		public void ShowFloor(int floor)
		{
			bool wasWhole = whole;
			whole = false;
			level = floor;
			if (wasWhole)
			{
				Fit();
			}
			Redraw();
			FloorChanged?.Invoke();
		}

		public void ShowWhole()
		{
			whole = true;
			Fit();
			FloorChanged?.Invoke();
		}

		/// <summary>Brings the whole dungeon into view.</summary>
		public void Fit()
		{
			Vector2 area = contentRect.size;
			framed = model != null && area.x > 1f && area.y > 1f;
			if (framed)
			{
				view = DungeonMapProjection.Fit(model.Plan, whole, model.Levels, area, FitMargin);
			}
			Redraw();
		}

		private void Redraw()
		{
			PlaceNames();
			canvas.MarkDirtyRepaint();
			over.MarkDirtyRepaint();
		}

		// ── The walk ──

		public void StartWalk()
		{
			if (tour == null)
			{
				return;
			}
			if (walked >= tour.Metres - 0.1f)
			{
				walked = 0f;
			}
			walking = true;
			lastTick = UnityEditor.EditorApplication.timeSinceStartup;
			ticker?.Pause();
			ticker = schedule.Execute(Tick).Every(16);
			FollowWalker();
			WalkChanged?.Invoke();
		}

		public void StopWalk()
		{
			ticker?.Pause();
			ticker = null;
			if (!walking)
			{
				return;
			}
			walking = false;
			over.MarkDirtyRepaint();
			WalkChanged?.Invoke();
		}

		/// <summary>Puts the walker so many metres from the entrance.</summary>
		public void SetWalked(float metres)
		{
			if (tour == null)
			{
				return;
			}
			walked = Mathf.Clamp(metres, 0f, tour.Metres);
			FollowWalker();
			over.MarkDirtyRepaint();
			WalkChanged?.Invoke();
		}

		private void Tick()
		{
			double now = UnityEditor.EditorApplication.timeSinceStartup;
			float passed = Mathf.Min((float)(now - lastTick), 0.1f);
			lastTick = now;
			// Any dungeon's visit is watched in ten to thirty seconds.
			float seconds = Mathf.Clamp(tour.Metres / 70f, 10f, 30f);
			SetWalked(walked + tour.Metres / seconds * passed);
			if (walked >= tour.Metres)
			{
				StopWalk();
			}
		}

		private void FollowWalker()
		{
			if (whole || tour == null)
			{
				return;
			}
			int floor = Mathf.RoundToInt(tour.At(walked).y);
			if (floor != level && model.Levels.Contains(floor))
			{
				ShowFloor(floor);
			}
		}

		// ── The pointer ──

		private void OnPointerDown(PointerDownEvent evt)
		{
			if (model == null || evt.button == 1)
			{
				return;
			}
			pressed = true;
			moved = false;
			pressedAt = evt.localPosition;
			panAtPress = view.Pan;
			this.CapturePointer(evt.pointerId);
			Focus();
			evt.StopPropagation();
		}

		private void OnPointerMove(PointerMoveEvent evt)
		{
			if (model == null)
			{
				return;
			}
			Vector2 at = evt.localPosition;
			if (pressed)
			{
				moved |= (at - pressedAt).sqrMagnitude > 16f;
				if (moved)
				{
					view.Pan = panAtPress + at - pressedAt;
					SetHover(default, at);
					Redraw();
				}
				return;
			}
			SetHover(model.HitAt(view, level, at), at);
		}

		private void OnPointerUp(PointerUpEvent evt)
		{
			if (!pressed)
			{
				return;
			}
			pressed = false;
			this.ReleasePointer(evt.pointerId);
			if (moved || model == null)
			{
				return;
			}
			DungeonMapHit hit = model.HitAt(view, level, evt.localPosition);
			if (hit.GoesTo >= 0)
			{
				ShowFloor(hit.GoesTo);
				SetHover(model.HitAt(view, level, evt.localPosition), evt.localPosition);
			}
		}

		/// <summary>Points at a place of the map, as the mouse would.</summary>
		public void PointAt(Vector2 at) => SetHover(model != null ? model.HitAt(view, level, at) : default, at);

		/// <summary>Where a cell's middle is on the map.</summary>
		public Vector2 PositionOf(Cell c) => view.Project(c.X + 0.5f, c.Y, c.Z + 0.5f);

		private void SetHover(DungeonMapHit hit, Vector2 at)
		{
			bool other = hit.Any != hover.Any || hit.Space != hover.Space || hit.Cell != hover.Cell;
			hover = hit;
			if (other)
			{
				over.MarkDirtyRepaint();
			}
			if (!hit.Any)
			{
				hoverBox.style.display = DisplayStyle.None;
				return;
			}
			hoverBox.text = hit.Words;
			hoverBox.style.display = DisplayStyle.Flex;
			Vector2 size = hoverBox.MeasureTextSize(hit.Words, 0f, MeasureMode.Undefined, 0f, MeasureMode.Undefined) + new Vector2(20f, 14f);
			Rect area = contentRect;
			float left = at.x + 16f, top = at.y + 16f;
			if (left + size.x > area.width - 4f)
			{
				left = at.x - 12f - size.x;
			}
			if (top + size.y > area.height - 4f)
			{
				top = at.y - 10f - size.y;
			}
			hoverBox.style.left = Mathf.Max(4f, left);
			hoverBox.style.top = Mathf.Max(4f, top);
		}

		// ── Names and numbers ──

		private void PlaceNames()
		{
			labelsUsed = 0;
			if (model != null && framed)
			{
				DungeonPlan plan = model.Plan;
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (!space.IsRoom || space.Floors.Count == 0 || !Shown(space.Level))
					{
						continue;
					}
					string name = ShortName(space, out bool important);
					Vector2 at = view.Project(space.MinX + space.SizeX * 0.5f, space.Level, space.MinZ + space.SizeZ * 0.5f);
					float wide = space.SizeX * view.Zoom * (whole ? 1.5f : 1f);
					if (space.Key >= 0)
					{
						at.y += KeyRadius + 7f;
					}
					if (name != null && (important || wide > name.Length * 7f + 6f))
					{
						Name(name, at, important ? "dungeons-map-name--strong" : null);
					}
					if (space.Key >= 0)
					{
						Name((space.Key + 1).ToString(), KeyPlace(space), "dungeons-map-number");
					}
				}
				foreach (DungeonDoor door in plan.Doors)
				{
					if (door.Kind == EdgeKind.Locked && Shown(door.From.Y))
					{
						Name((door.Lock + 1).ToString(), DoorPlace(door), "dungeons-map-number");
					}
				}
				if (whole)
				{
					foreach (int y in model.Levels)
					{
						Name(DungeonFacts.FloorName(plan, y), new Vector2(64f, LeftEnd(y).y), "dungeons-map-floor");
					}
				}
			}
			for (int i = labelsUsed; i < labels.Count; i++)
			{
				labels[i].style.display = DisplayStyle.None;
			}
		}

		/// <summary>The left end of a floor in the whole view, where its name goes.</summary>
		private Vector2 LeftEnd(int y)
		{
			var best = new Vector2(float.MaxValue, 0f);
			foreach (DungeonMapModel.Strip strip in model.Floors[y].Strips)
			{
				Vector2 at = view.Project(strip.X, y, strip.Z);
				if (at.x < best.x)
				{
					best = at;
				}
			}
			return best;
		}

		private static string ShortName(DungeonSpace space, out bool important)
		{
			AreaDesign area = AreaDesign.OfPreset(space.Preset);
			important = area != null || space.Role == RoomRole.Start || space.Role == RoomRole.Boss;
			if (area != null)
			{
				return area.Name;
			}
			switch (space.Role)
			{
				case RoomRole.Start: return "Entrance";
				case RoomRole.Boss: return "Boss";
				case RoomRole.Hub: return "Great hall";
				case RoomRole.Treasure: return "Treasure";
				case RoomRole.MiniBoss: return "Strong enemy";
				case RoomRole.Rest: return "Shrine";
				case RoomRole.Secret: return "Hidden";
				default: return null;
			}
		}

		private void Name(string text, Vector2 at, string look)
		{
			if (labelsUsed == labels.Count)
			{
				var made = new Label { pickingMode = PickingMode.Ignore };
				names.Add(made);
				labels.Add(made);
			}
			Label label = labels[labelsUsed++];
			label.ClearClassList();
			label.AddToClassList("dungeons-map-name");
			if (look != null)
			{
				label.AddToClassList(look);
			}
			label.text = text;
			label.style.display = DisplayStyle.Flex;
			label.style.left = Mathf.Round(at.x - 60f);
			label.style.top = Mathf.Round(at.y - 9f);
		}

		private bool Shown(int y) => whole || y == level;
		private float KeyRadius => Mathf.Clamp(view.Zoom * 0.42f, 7f, 12f);
		private Vector2 KeyPlace(DungeonSpace space) => view.Project(space.MinX + space.SizeX * 0.5f, space.Level, space.MinZ + space.SizeZ * 0.5f);

		private Vector2 DoorPlace(DungeonDoor door)
		{
			Vector3 at = DungeonTour.Middle(door.From) + Sides.Out(door.Side) * 0.5f;
			return view.Project(at);
		}

		// ── Drawing ──

		private void DrawMap(MeshGenerationContext context)
		{
			if (model == null || !framed)
			{
				return;
			}
			if (!whole)
			{
				// The floor below shows through a little, to see how floors lie over each other.
				int below = level - 1;
				if (below >= 0)
				{
					Fills(context, below, 0.11f, false);
				}
				Fills(context, level, 1f, false);
				Marks(context.painter2D, level);
				return;
			}
			for (int i = model.Levels.Count - 1; i >= 0; i--)
			{
				int y = model.Levels[i];
				Fills(context, y, 0.94f, true);
				Marks(context.painter2D, y);
				Joins(context.painter2D, y);
			}
		}

		private readonly List<Vertex> vertices = new List<Vertex>();
		private readonly List<ushort> indices = new List<ushort>();

		private void Fills(MeshGenerationContext context, int y, float strength, bool raised)
		{
			vertices.Clear();
			indices.Clear();
			DungeonMapModel.Floor floor = model.Floors[y];
			foreach (DungeonMapModel.Strip strip in floor.Strips)
			{
				if (strip.Cut == CellCut.Arc || strip.Use == CellUse.Clipped)
				{
					// The round corners are drawn whole, below.
					continue;
				}
				if (!TryColour(strip, strength, raised, out Color shown))
				{
					continue;
				}
				if (raised)
				{
					Edges(strip, y, Color.Lerp(shown, Color.black, 0.45f));
				}
				Vector2 sw = view.Project(strip.X, y, strip.Z), nw = view.Project(strip.X, y, strip.Z + 1), ne = view.Project(strip.X + strip.Length, y, strip.Z + 1), se = view.Project(strip.X + strip.Length, y, strip.Z);
				switch (strip.Cut)
				{
					case CellCut.NorthEast: AddQuad(sw, nw, se, se, shown); break;
					case CellCut.NorthWest: AddQuad(sw, ne, se, se, shown); break;
					case CellCut.SouthEast: AddQuad(sw, nw, ne, ne, shown); break;
					case CellCut.SouthWest: AddQuad(nw, ne, se, se, shown); break;
					default: Quad(context, sw, nw, ne, se, shown); break;
				}
			}
			foreach (DungeonArc arc in floor.Arcs)
			{
				Cell inner = arc.At(0, 0);
				inner = new Cell(inner.X, y, inner.Z);
				CellState s = model.Plan[inner];
				var strip = new DungeonMapModel.Strip { Space = s.Space, Kit = model.Plan.KitAt(inner), Use = s.Use, Rise = s.Rise, Wet = s.Wet };
				if (s.Use == CellUse.Empty || !TryColour(strip, strength, raised, out Color shown))
				{
					continue;
				}
				Vector2 middle = view.Project(ArcMiddle(arc, y));
				for (int i = 0; i < ArcParts; i++)
				{
					Vector2 to = view.Project(ArcPoint(arc, y, i + 1));
					AddQuad(middle, view.Project(ArcPoint(arc, y, i)), to, to, shown);
				}
			}
			Flush(context);
		}

		/// <summary>What a strip of floor is painted in; false for what is left out in this view.</summary>
		private bool TryColour(in DungeonMapModel.Strip strip, float strength, bool raised, out Color shown)
		{
			DungeonSpace space = strip.Space >= 0 ? model.Plan.Spaces[strip.Space] : null;
			Color colour = byKit ? space == null || space.IsRoom ? DungeonMapColours.Kit(strip.Kit) : Color.Lerp(DungeonMapColours.Kit(strip.Kit), DungeonMapColours.Back, 0.34f)
				: space != null ? DungeonMapColours.Floor(space) : DungeonMapColours.Corridor;
			if (strip.Use == CellUse.Air || strip.Use == CellUse.StairAir)
			{
				if (raised && strip.Use == CellUse.Air)
				{
					shown = default;
					return false;
				}
				colour = Color.Lerp(colour, DungeonMapColours.Back, 0.74f);
			}
			else if (strip.Use == CellUse.Hole)
			{
				colour = Color.Lerp(colour, DungeonMapColours.Back, 0.45f);
			}
			else
			{
				// A step lies between the floors it joins.
				colour = DungeonMapColours.Raised(colour, strip.Rise + strip.Climb * 0.5f, strip.Wet);
			}
			shown = strength >= 0.5f ? colour : Color.Lerp(DungeonMapColours.Back, colour, strength);
			return true;
		}

		/// <summary>How many straight pieces a round corner is drawn in.</summary>
		private const int ArcParts = 10;

		/// <summary>The middle of a round corner's circle, in cells.</summary>
		private static Vector3 ArcMiddle(DungeonArc arc, int y)
		{
			bool east = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast, north = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest;
			return new Vector3(arc.Inner.X + (east ? 0f : 1f), y, arc.Inner.Z + (north ? 0f : 1f));
		}

		/// <summary>A point of the round wall, in cells: 0 and <see cref="ArcParts"/> are its ends.</summary>
		private static Vector3 ArcPoint(DungeonArc arc, int y, int part)
		{
			float turn = part * Mathf.PI * 0.5f / ArcParts;
			bool east = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast, north = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest;
			return ArcMiddle(arc, y) + new Vector3(Mathf.Cos(turn) * arc.Radius * (east ? 1f : -1f), 0f, Mathf.Sin(turn) * arc.Radius * (north ? 1f : -1f));
		}

		/// <summary>In the whole view a floor has a thickness, on the two sides that face the eye.</summary>
		private void Edges(DungeonMapModel.Strip strip, int y, Color colour)
		{
			float thick = 0.42f / Mathf.Max(view.Storey, 0.01f);
			for (int i = 0; i < strip.Length; i++)
			{
				var c = new Cell(strip.X + i, y, strip.Z);
				if (model.Plan[c.Step(2)].Use == CellUse.Empty)
				{
					AddQuad(view.Project(c.X, y, c.Z), view.Project(c.X + 1, y, c.Z), view.Project(c.X + 1, y - thick, c.Z), view.Project(c.X, y - thick, c.Z), colour);
				}
				if (model.Plan[c.Step(1)].Use == CellUse.Empty)
				{
					AddQuad(view.Project(c.X + 1, y, c.Z), view.Project(c.X + 1, y, c.Z + 1), view.Project(c.X + 1, y - thick, c.Z + 1), view.Project(c.X + 1, y - thick, c.Z), colour);
				}
			}
		}

		private void Quad(MeshGenerationContext context, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
		{
			AddQuad(a, b, c, d, colour);
			if (vertices.Count > 60000)
			{
				Flush(context);
			}
		}

		private void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
		{
			// Clockwise on the screen, whichever way the corners were given.
			float turn = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
			if (turn < 0f)
			{
				(b, d) = (d, b);
			}
			var first = (ushort)vertices.Count;
			foreach (Vector2 p in new[] { a, b, c, d })
			{
				vertices.Add(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = colour });
			}
			indices.Add(first);
			indices.Add((ushort)(first + 1));
			indices.Add((ushort)(first + 2));
			indices.Add(first);
			indices.Add((ushort)(first + 2));
			indices.Add((ushort)(first + 3));
		}

		private void Flush(MeshGenerationContext context)
		{
			if (vertices.Count == 0)
			{
				return;
			}
			MeshWriteData mesh = context.Allocate(vertices.Count, indices.Count);
			mesh.SetAllVertices(vertices.ToArray());
			mesh.SetAllIndices(indices.ToArray());
			vertices.Clear();
			indices.Clear();
		}

		private void Marks(Painter2D painter, int y)
		{
			float wall = Mathf.Clamp(view.Zoom * 0.13f, 1.2f, 3f) * (whole ? 0.8f : 1f);
			painter.lineCap = LineCap.Round;
			painter.lineJoin = LineJoin.Round;
			Steps(painter, y);
			ShortSteps(painter, y);
			Strokes(painter, y, EdgeKind.Rail, DungeonMapColours.Rail, wall * 0.5f, true);
			Ledges(painter, y, wall * 0.6f);
			Strokes(painter, y, EdgeKind.Low, DungeonMapColours.Pier, wall * 0.8f, false);
			Strokes(painter, y, EdgeKind.Wall, DungeonMapColours.Wall, wall, false);
			RoundWalls(painter, y, wall);
			Windows(painter, y, wall);
			Piers(painter, y);
			Landmarks(painter, y);
			Strokes(painter, y, EdgeKind.Vista, DungeonMapColours.View, wall * 1.5f, false);
			Strokes(painter, y, EdgeKind.Secret, DungeonMapColours.HiddenDoor, wall * 1.5f, true);
			Rays(painter, y);
			Holes(painter, y);
			TrapMarks(painter, y);
			Doors(painter, y, wall);
			foreach (DungeonSpace space in model.Plan.Spaces)
			{
				if (space.Key >= 0 && space.Level == y)
				{
					Disc(painter, KeyPlace(space), KeyRadius, DungeonMapColours.Lock(space.Key), true);
				}
			}
		}

		private void Strokes(Painter2D painter, int y, EdgeKind kind, Color colour, float width, bool dashed)
		{
			painter.strokeColor = colour;
			painter.lineWidth = width;
			painter.BeginPath();
			bool any = false;
			foreach (DungeonMapModel.Line line in model.Floors[y].Lines)
			{
				// Pulled apart, the outline of a tall room's upper part would float over nothing.
				if (line.Kind != kind || line.Upper && whole)
				{
					continue;
				}
				any = true;
				Vector2 a = view.Project(line.X0, y, line.Z0), b = view.Project(line.X1, y, line.Z1);
				if (!dashed)
				{
					painter.MoveTo(a);
					painter.LineTo(b);
					continue;
				}
				// Four dashes to a cell.
				int dashes = Mathf.Max(1, Mathf.RoundToInt((Mathf.Abs(line.X1 - line.X0) + Mathf.Abs(line.Z1 - line.Z0)) * 4f));
				for (int i = 0; i < dashes; i++)
				{
					painter.MoveTo(Vector2.Lerp(a, b, (i + 0.2f) / dashes));
					painter.LineTo(Vector2.Lerp(a, b, (i + 0.7f) / dashes));
				}
			}
			if (any)
			{
				painter.Stroke();
			}
		}

		/// <summary>A barred window is a thin wall with bars across it.</summary>
		private void Windows(Painter2D painter, int y, float width)
		{
			Strokes(painter, y, EdgeKind.Window, DungeonMapColours.Wall, width * 0.5f, false);
			painter.strokeColor = DungeonMapColours.Window;
			painter.lineWidth = Mathf.Max(1f, width * 0.6f);
			painter.BeginPath();
			bool any = false;
			foreach (DungeonMapModel.Line line in model.Floors[y].Lines)
			{
				if (line.Kind != EdgeKind.Window || line.Upper && whole)
				{
					continue;
				}
				any = true;
				bool alongX = Mathf.Abs(line.X1 - line.X0) > Mathf.Abs(line.Z1 - line.Z0);
				for (int i = 1; i <= 4; i++)
				{
					float x = Mathf.Lerp(line.X0, line.X1, i / 5f), z = Mathf.Lerp(line.Z0, line.Z1, i / 5f);
					painter.MoveTo(view.Project(alongX ? x : x - 0.13f, y, alongX ? z - 0.13f : z));
					painter.LineTo(view.Project(alongX ? x : x + 0.13f, y, alongX ? z + 0.13f : z));
				}
			}
			if (any)
			{
				painter.Stroke();
			}
		}

		private void RoundWalls(Painter2D painter, int y, float width)
		{
			foreach (DungeonArc arc in model.Floors[y].Arcs)
			{
				if (whole && model.Plan[new Cell(arc.Inner.X, y, arc.Inner.Z)].Use == CellUse.Air)
				{
					continue;
				}
				painter.strokeColor = DungeonMapColours.Wall;
				painter.lineWidth = width;
				painter.BeginPath();
				painter.MoveTo(view.Project(ArcPoint(arc, y, 0)));
				for (int i = 1; i <= ArcParts; i++)
				{
					painter.LineTo(view.Project(ArcPoint(arc, y, i)));
				}
				painter.Stroke();
			}
		}

		/// <summary>A ledge is a line with teeth towards the side one drops to.</summary>
		private void Ledges(Painter2D painter, int y, float width)
		{
			painter.strokeColor = DungeonMapColours.Down;
			painter.lineWidth = width;
			painter.BeginPath();
			bool any = false;
			foreach (DungeonMapModel.Line line in model.Floors[y].Lines)
			{
				if (line.Kind != EdgeKind.Ledge)
				{
					continue;
				}
				any = true;
				Vector3 from = new Vector3(line.X0, y, line.Z0), to = new Vector3(line.X1, y, line.Z1);
				Vector3 down = (line.Z0 == line.Z1 ? Vector3.forward : Vector3.right) * (line.DropsForward ? 0.16f : -0.16f);
				painter.MoveTo(view.Project(from));
				painter.LineTo(view.Project(to));
				for (int i = 0; i < 3; i++)
				{
					Vector3 at = Vector3.Lerp(from, to, (i + 0.5f) / 3f);
					painter.MoveTo(view.Project(at));
					painter.LineTo(view.Project(at + down));
				}
			}
			if (any)
			{
				painter.Stroke();
			}
		}

		/// <summary>One-cell steps: a few lines across, closer together the higher they are.</summary>
		private void ShortSteps(Painter2D painter, int y)
		{
			painter.strokeColor = new Color(1f, 1f, 1f, 0.45f);
			painter.lineWidth = 1f;
			painter.BeginPath();
			bool any = false;
			foreach (Cell c in model.Floors[y].Steps)
			{
				any = true;
				CellState s = model.Plan[c];
				Vector3 along = Sides.Out(s.StepSide), right = Sides.Right(s.StepSide), middle = DungeonTour.Middle(c);
				int lines = s.Climb * 2 + 1;
				for (int i = 0; i < lines; i++)
				{
					Vector3 at = middle + along * ((i + 0.5f) / lines - 0.5f);
					// Narrower towards the top, so one sees which way it climbs.
					float half = Mathf.Lerp(0.42f, 0.22f, (i + 0.5f) / lines);
					painter.MoveTo(view.Project(at - right * half));
					painter.LineTo(view.Project(at + right * half));
				}
			}
			if (any)
			{
				painter.Stroke();
			}
		}

		private void Piers(Painter2D painter, int y)
		{
			float radius = Mathf.Max(1.6f, view.Zoom * 0.15f);
			foreach (DungeonPier pier in model.Plan.Piers)
			{
				if (pier.Corner.Y != y)
				{
					continue;
				}
				painter.BeginPath();
				painter.Arc(view.Project(pier.Corner.X, y, pier.Corner.Z), pier.Low ? radius * 0.8f : radius, 0f, 360f);
				painter.ClosePath();
				if (pier.Low)
				{
					painter.strokeColor = DungeonMapColours.Pier;
					painter.lineWidth = Mathf.Max(1f, radius * 0.45f);
					painter.Stroke();
				}
				else
				{
					painter.fillColor = DungeonMapColours.Pier;
					painter.Fill();
				}
			}
		}

		private void Landmarks(Painter2D painter, int y)
		{
			foreach (DungeonLandmark landmark in model.Plan.Landmarks)
			{
				if (landmark.Cell.Y == y)
				{
					Diamond(painter, view.Project(DungeonTour.Middle(landmark.Cell)), Mathf.Clamp(view.Zoom * 0.3f * Mathf.Clamp(landmark.Scale, 0.7f, 1.6f), 3f, 14f));
				}
			}
		}

		/// <summary>The sign for a statue, an altar or the like.</summary>
		internal static void Diamond(Painter2D painter, Vector2 at, float r)
		{
			painter.fillColor = DungeonMapColours.Landmark;
			painter.strokeColor = DungeonMapColours.Back;
			painter.lineWidth = 1f;
			painter.BeginPath();
			painter.MoveTo(at + new Vector2(0f, -r));
			painter.LineTo(at + new Vector2(r * 0.7f, 0f));
			painter.LineTo(at + new Vector2(0f, r));
			painter.LineTo(at + new Vector2(-r * 0.7f, 0f));
			painter.ClosePath();
			painter.Fill();
			painter.Stroke();
		}

		/// <summary>Short rays out of a broken wall, to tell a view from a wall.</summary>
		private void Rays(Painter2D painter, int y)
		{
			painter.strokeColor = new Color(DungeonMapColours.View.r, DungeonMapColours.View.g, DungeonMapColours.View.b, 0.55f);
			painter.lineWidth = 1.2f;
			painter.BeginPath();
			bool any = false;
			foreach (DungeonVista vista in model.Plan.Vistas)
			{
				Vector3 outward = Sides.Out(vista.Side), right = Sides.Right(vista.Side);
				foreach (Cell c in vista.Cells)
				{
					if (c.Y != y || whole && model.Plan[c].Use != CellUse.Floor)
					{
						continue;
					}
					any = true;
					Vector3 middle = DungeonTour.Middle(c) + outward * 0.62f;
					for (int i = -1; i <= 1; i++)
					{
						Vector3 from = middle + right * (i * 0.32f);
						painter.MoveTo(view.Project(from));
						painter.LineTo(view.Project(from + outward * 0.34f));
					}
				}
			}
			if (any)
			{
				painter.Stroke();
			}
		}

		private void Steps(Painter2D painter, int y)
		{
			foreach (DungeonStair stair in model.Plan.Stairs)
			{
				bool lower = stair.Foot.Y == y;
				if (!lower && stair.Head.Y != y)
				{
					continue;
				}
				Vector3 along = Sides.Out(stair.Side), right = Sides.Right(stair.Side);
				Vector3 from = DungeonTour.Middle(stair.Foot) + along * 0.5f;
				from.y = y;
				float fade = lower ? 0.85f : 0.4f;
				painter.strokeColor = new Color(1f, 1f, 1f, fade * 0.4f);
				painter.lineWidth = 1f;
				painter.BeginPath();
				for (int i = 0; i <= 8; i++)
				{
					Vector3 at = from + along * (i * 0.25f);
					painter.MoveTo(view.Project(at - right * 0.4f));
					painter.LineTo(view.Project(at + right * 0.4f));
				}
				painter.Stroke();
				// The arrow says where the stairs lead from this floor: up from their foot, down from their head.
				Vector3 tail = from + along * (lower ? 0.35f : 1.65f), tip = from + along * (lower ? 1.65f : 0.35f);
				Arrow(painter, view.Project(tail), view.Project(tip), lower ? Color.white : DungeonMapColours.Down, Mathf.Clamp(view.Zoom * 0.1f, 1.4f, 2.4f), Mathf.Clamp(view.Zoom * 0.34f, 5f, 10f));
			}
		}

		private static void Arrow(Painter2D painter, Vector2 from, Vector2 to, Color colour, float width, float head)
		{
			Vector2 along = (to - from).normalized, across = new Vector2(-along.y, along.x);
			painter.strokeColor = colour;
			painter.lineWidth = width;
			painter.BeginPath();
			painter.MoveTo(from);
			painter.LineTo(to - along * (head * 0.6f));
			painter.Stroke();
			painter.fillColor = colour;
			painter.BeginPath();
			painter.MoveTo(to);
			painter.LineTo(to - along * head + across * (head * 0.55f));
			painter.LineTo(to - along * head - across * (head * 0.55f));
			painter.ClosePath();
			painter.Fill();
		}

		private void Holes(Painter2D painter, int y)
		{
			float radius = view.Zoom * 0.36f;
			foreach (DungeonHole hole in model.Plan.Holes)
			{
				if (hole.Top.Y == y)
				{
					Vector2 at = view.Project(DungeonTour.Middle(hole.Top));
					painter.fillColor = DungeonMapColours.Hole;
					painter.strokeColor = DungeonMapColours.HoleRim;
					painter.lineWidth = Mathf.Clamp(view.Zoom * 0.1f, 1.2f, 2.4f);
					painter.BeginPath();
					painter.Arc(at, radius, 0f, 360f);
					painter.ClosePath();
					painter.Fill();
					painter.Stroke();
				}
				if (hole.Landing.Y == y)
				{
					Vector2 at = view.Project(DungeonTour.Middle(hole.Landing));
					painter.strokeColor = DungeonMapColours.HoleRim;
					painter.lineWidth = Mathf.Clamp(view.Zoom * 0.08f, 1f, 2f);
					for (int i = 0; i < 6; i++)
					{
						painter.BeginPath();
						painter.Arc(at, radius, i * 60f, i * 60f + 34f);
						painter.Stroke();
					}
				}
			}
		}

		private void TrapMarks(Painter2D painter, int y)
		{
			float r = Mathf.Clamp(view.Zoom * 0.24f, 3f, 8f);
			painter.fillColor = DungeonMapColours.Trap;
			painter.BeginPath();
			bool any = false;
			foreach (DungeonTrap trap in model.Plan.Traps)
			{
				if (trap.Cell.Y != y)
				{
					continue;
				}
				any = true;
				Vector2 at = view.Project(DungeonTour.Middle(trap.Cell));
				painter.MoveTo(at + new Vector2(0f, -r));
				painter.LineTo(at + new Vector2(r, r * 0.8f));
				painter.LineTo(at + new Vector2(-r, r * 0.8f));
				painter.ClosePath();
			}
			if (any)
			{
				painter.Fill();
			}
		}

		private void Doors(Painter2D painter, int y, float wall)
		{
			foreach (DungeonDoor door in model.Plan.Doors)
			{
				if (door.From.Y != y)
				{
					continue;
				}
				Vector3 outward = Sides.Out(door.Side), right = Sides.Right(door.Side), middle = DungeonTour.Middle(door.From) + outward * 0.5f;
				Vector2 a = view.Project(middle - right * 0.5f), b = view.Project(middle + right * 0.5f);
				switch (door.Kind)
				{
					case EdgeKind.Arch:
						// An opening with a post at each side.
						painter.strokeColor = DungeonMapColours.Wall;
						painter.lineWidth = wall;
						painter.BeginPath();
						painter.MoveTo(a);
						painter.LineTo(Vector2.Lerp(a, b, 0.2f));
						painter.MoveTo(Vector2.Lerp(a, b, 0.8f));
						painter.LineTo(b);
						painter.Stroke();
						break;
					case EdgeKind.Locked:
						painter.strokeColor = DungeonMapColours.Lock(door.Lock);
						painter.lineWidth = wall * 2.2f;
						painter.BeginPath();
						painter.MoveTo(a);
						painter.LineTo(b);
						painter.Stroke();
						Disc(painter, (a + b) * 0.5f, KeyRadius, DungeonMapColours.Lock(door.Lock), false);
						break;
					case EdgeKind.OneWay:
						painter.strokeColor = DungeonMapColours.OneWay;
						painter.lineWidth = wall * 1.4f;
						painter.BeginPath();
						painter.MoveTo(a);
						painter.LineTo(b);
						painter.Stroke();
						Arrow(painter, view.Project(middle - outward * 0.42f), view.Project(middle + outward * 0.5f), DungeonMapColours.OneWay,
							Mathf.Clamp(view.Zoom * 0.1f, 1.4f, 2.4f), Mathf.Clamp(view.Zoom * 0.36f, 5f, 10f));
						break;
				}
			}
		}

		/// <summary>A round badge its number is written on: a key is round, a lock square.</summary>
		private static void Disc(Painter2D painter, Vector2 at, float radius, Color colour, bool round)
		{
			painter.fillColor = colour;
			painter.strokeColor = DungeonMapColours.Back;
			painter.lineWidth = 1.5f;
			painter.BeginPath();
			if (round)
			{
				painter.Arc(at, radius, 0f, 360f);
			}
			else
			{
				float r = radius * 0.9f;
				painter.MoveTo(at + new Vector2(-r, -r));
				painter.LineTo(at + new Vector2(r, -r));
				painter.LineTo(at + new Vector2(r, r));
				painter.LineTo(at + new Vector2(-r, r));
			}
			painter.ClosePath();
			painter.Fill();
			painter.Stroke();
		}

		/// <summary>In the whole view, thin lines from each stair and hole of a floor to the floor under it.</summary>
		private void Joins(Painter2D painter, int y)
		{
			painter.lineWidth = 1.6f;
			foreach (DungeonStair stair in model.Plan.Stairs)
			{
				if (stair.Head.Y == y)
				{
					Dashes(painter, view.Project(DungeonTour.Middle(stair.Head)), view.Project(DungeonTour.Middle(stair.Foot)), new Color(1f, 1f, 1f, 0.6f));
				}
			}
			foreach (DungeonHole hole in model.Plan.Holes)
			{
				if (hole.Top.Y == y)
				{
					Dashes(painter, view.Project(DungeonTour.Middle(hole.Top)), view.Project(DungeonTour.Middle(hole.Landing)), DungeonMapColours.HoleRim);
				}
			}
		}

		private static void Dashes(Painter2D painter, Vector2 a, Vector2 b, Color colour)
		{
			painter.strokeColor = colour;
			int count = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 7f));
			painter.BeginPath();
			for (int i = 0; i < count; i++)
			{
				painter.MoveTo(Vector2.Lerp(a, b, (i + 0.2f) / count));
				painter.LineTo(Vector2.Lerp(a, b, (i + 0.7f) / count));
			}
			painter.Stroke();
		}

		private void DrawOver(MeshGenerationContext context)
		{
			if (model == null || !framed)
			{
				return;
			}
			Painter2D painter = context.painter2D;
			if (hover.Any && hover.Space >= 0)
			{
				Outline(painter, hover.Space);
			}
			if (showWay && tour != null && !walking && walked <= 0f)
			{
				painter.lineJoin = LineJoin.Round;
				painter.lineCap = LineCap.Round;
				// The way out first: where both go the same way, the way in is what one looks for.
				TrailPart(painter, tour.MetresToBoss, tour.Metres, DungeonMapColours.WayOut, 2f, 0.12f);
				TrailPart(painter, 0f, tour.MetresToBoss, DungeonMapColours.WayIn, 2.5f, -0.12f);
			}
			if (tour == null || !walking && walked <= 0f)
			{
				return;
			}
			painter.lineJoin = LineJoin.Round;
			painter.lineCap = LineCap.Round;
			Color faint = DungeonMapColours.Trail;
			faint.a = 0.28f;
			TrailPart(painter, 0f, tour.Metres, faint, 2f);
			TrailPart(painter, 0f, walked, DungeonMapColours.Trail, 3f);
			Vector3 at = tour.At(walked);
			if (whole || Mathf.RoundToInt(at.y) == level)
			{
				Vector2 spot = view.Project(at);
				painter.fillColor = Color.white;
				painter.strokeColor = DungeonMapColours.Back;
				painter.lineWidth = 2f;
				painter.BeginPath();
				painter.Arc(spot, 6f, 0f, 360f);
				painter.ClosePath();
				painter.Fill();
				painter.Stroke();
			}
		}

		/// <param name="aside">Cells it is drawn beside the middle of the way, so that two ways along one corridor are both seen.</param>
		private void TrailPart(Painter2D painter, float from, float to, Color colour, float width, float aside = 0f)
		{
			var beside = new Vector3(aside, 0f, aside);
			painter.strokeColor = colour;
			painter.lineWidth = width;
			painter.BeginPath();
			bool drawing = false, any = false;
			int last = tour.Segment(to);
			for (int i = tour.Segment(from); i <= last && i < tour.Points.Count - 1; i++)
			{
				Vector3 a = tour.Points[i] + beside, b = (i == last ? tour.At(to) : tour.Points[i + 1]) + beside;
				if (!whole && Mathf.Abs((a.y + b.y) * 0.5f - level) > 0.51f)
				{
					drawing = false;
					continue;
				}
				if (!drawing)
				{
					painter.MoveTo(view.Project(a));
					drawing = true;
				}
				painter.LineTo(view.Project(b));
				any = true;
			}
			if (any)
			{
				painter.Stroke();
			}
		}

		/// <summary>A bright line round the room under the pointer.</summary>
		private void Outline(Painter2D painter, int space)
		{
			painter.strokeColor = new Color(1f, 1f, 1f, 0.9f);
			painter.lineWidth = 2f;
			painter.lineCap = LineCap.Round;
			painter.BeginPath();
			bool any = false;
			int y = hover.Cell.Y;
			foreach (DungeonMapModel.Strip strip in model.Floors[y].Strips)
			{
				if (strip.Space != space)
				{
					continue;
				}
				for (int i = 0; i < strip.Length; i++)
				{
					var c = new Cell(strip.X + i, y, strip.Z);
					for (int side = 0; side < 4; side++)
					{
						if (model.Plan[c.Step(side)].Space == space)
						{
							continue;
						}
						Vector3 middle = DungeonTour.Middle(c) + Sides.Out(side) * 0.5f, right = Sides.Right(side) * 0.5f;
						painter.MoveTo(view.Project(middle - right));
						painter.LineTo(view.Project(middle + right));
						any = true;
					}
				}
			}
			if (any)
			{
				painter.Stroke();
			}
		}
	}
}
#endif
