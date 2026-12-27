using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// The Factions window's affinity cloud: every faction drawn as a point at its place in affinity space (Order..Chaos,
	/// Civilised..Wild, Light..Dark), with the character's own faction drawn as a gold star. Points take their standing's
	/// colour, non-race factions are diamonds, and depth fades the far side.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Rotation.</b> With a faction in focus (selected or hovered in the list) the view turns, easing a fixed share of
	/// the way each frame along the shortest arc, until the line from the star to that faction lies across the screen to
	/// the right and tipped a little toward the viewer: drawn at nearly its true length, so how far a faction sits from
	/// your own reads straight off the screen. With nothing in focus it drifts about the vertical. A drag orbits by hand
	/// and holds the view until the focus changes.
	/// </para>
	/// <para>
	/// <b>Framing.</b> The view looks at a pivot, the point of affinity space drawn mid-frame. Fitted, that is the
	/// star, the character's own faction: how far anything lies from the middle is how far it is from you, and the frame is
	/// sized to the furthest faction, so nothing falls outside it. The axes cross there too and reach across the frame, so each
	/// reads as a direction from you (more Order than your people, more Chaos). With no star it is the middle of the cloud. The wheel zooms about
	/// the pointer (the pivot moves to what is under it, so a turn then orbits that), a right or middle drag moves the view,
	/// and a faction selected while zoomed in is brought to the middle. The pivot is held within a reach that shrinks to
	/// nothing as the zoom returns to 1, so zooming out always ends at the fitted view.
	/// </para>
	/// <para>
	/// <b>Names.</b> Kin names, and from <see cref="NamesZoom"/> faction names, are placed in a fixed priority and left out
	/// where they would cover one already placed.
	/// </para>
	/// <para>
	/// <b>Cost.</b> Everything per point lives in arrays sized when the data is set; a frame projects, insertion-sorts a
	/// nearly sorted index array by depth and repaints, allocating nothing. Drawn with <see cref="Painter2D"/>, no textures.
	/// </para>
	/// </remarks>
	public sealed class FactionCloudView : VisualElement
	{
		/// <summary>USS class of the element itself.</summary>
		public const string USS_CLASS = "faction-cloud";

		/// <summary>USS class of the axis end labels.</summary>
		public const string AXIS_LABEL_CLASS = "faction-cloud__axis";

		/// <summary>USS class of the kin group labels.</summary>
		public const string KIN_LABEL_CLASS = "faction-cloud__kin";

		/// <summary>USS class of the faction names shown when zoomed in.</summary>
		public const string NAME_LABEL_CLASS = "faction-cloud__name";

		/// <summary>USS class of the label naming the faction in focus.</summary>
		public const string FOCUS_LABEL_CLASS = "faction-cloud__focus";

		/// <summary>Share of the remaining turn taken each frame while easing toward the focus.</summary>
		public const float Ease = 0.12f;

		/// <summary>How fast the view drifts with nothing in focus.</summary>
		public const float DriftDegreesPerSecond = 7f;

		/// <summary>How far toward the viewer the line to the focus is tipped: enough to read as depth, little enough to keep its length.</summary>
		public const float TowardViewerDegrees = 16f;

		/// <summary>Degrees the view turns per pixel dragged.</summary>
		public const float DragDegreesPerPixel = 0.45f;

		/// <summary>Pixels a press must move before it is a drag rather than a click.</summary>
		private const float DragThresholdPixels = 4f;

		/// <summary>How close a click must land to a point to pick it.</summary>
		private const float PickRadiusPixels = 10f;

		/// <summary>Space kept clear around the cloud for the axis labels.</summary>
		private const float MarginPixels = 22f;

		/// <summary>Eye distance in units of the cloud's radius: a mild perspective, enough to tell near from far.</summary>
		private const float EyeDistance = 4.5f;

		/// <summary>The closest zoom: enough to part the tightest groups.</summary>
		public const float MaxZoom = 12f;

		/// <summary>The zoom of one wheel notch, and of one press of a zoom button.</summary>
		public const float WheelZoomStep = 1.18f;
		public const float ButtonZoomStep = 1.5f;

		/// <summary>The scroll amount UI Toolkit reports for a wheel notch.</summary>
		private const float WheelNotch = 3f;

		/// <summary>The zoom from which factions are named one by one.</summary>
		public const float NamesZoom = 2.2f;

		/// <summary>Above this the view counts as zoomed in: it no longer drifts, or turns for a hover.</summary>
		private const float ZoomedIn = 1.05f;

		/// <summary>How near the pointer a point must be for a zoom to close in on it.</summary>
		private const float AnchorRadiusPixels = 60f;

		/// <summary>The most faction names shown at once.</summary>
		private const int NamePool = 48;

		/// <summary>Raised when a click lands on a point (the star included).</summary>
		public Action<FactionTemplate> Picked;

		private static readonly Color StarFill = new Color(1f, 0.80f, 0.25f, 1f);
		private static readonly Color StarEdge = new Color(0.35f, 0.22f, 0f, 1f);
		private static readonly Color AxisColor = new Color(0.50f, 0.64f, 0.72f, 0.22f);
		private static readonly Color FocusLine = new Color(1f, 0.85f, 0.40f, 0.85f);

		/// <summary>How far each axis line, and the label beyond it, runs from the fitted view's middle, in shares of the cloud's reach.</summary>
		private const float AxisLength = 0.84f;
		private const float AxisLabelAt = 0.93f;

		/// <summary>The direction of each axis end, in the order of <see cref="AxisNames"/>.</summary>
		private static readonly Vector3[] AxisEnds =
		{
			new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f),
			new Vector3(0f, 1f, 0f), new Vector3(0f, -1f, 0f),
			new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -1f),
		};

		private static readonly string[] AxisNames = { "Order", "Chaos", "Civilised", "Wild", "Light", "Dark" };

		private FactionTemplate[] factions = Array.Empty<FactionTemplate>();
		private Vector3[] positions = Array.Empty<Vector3>();
		private Color[] colors = Array.Empty<Color>();
		private bool[] diamonds = Array.Empty<bool>();
		private bool[] dimmed = Array.Empty<bool>();
		private Vector2[] screen = Array.Empty<Vector2>();
		private float[] depth = Array.Empty<float>();
		private int[] order = Array.Empty<int>();
		private int count;

		private readonly Vector2[] axisScreen = new Vector2[AxisEnds.Length];
		private readonly float[] axisDepth = new float[AxisEnds.Length];
		private readonly Label[] axisLabels = new Label[AxisEnds.Length];

		private readonly List<Label> kinLabels = new List<Label>();
		private readonly List<Vector3> kinCentres = new List<Vector3>();
		private readonly List<int> kinMembers = new List<int>();

		/// <summary>The faction names: what each label names (-1 for none), and per faction whether it is named.</summary>
		private readonly Label[] nameLabels = new Label[NamePool];
		private readonly int[] nameIndex = new int[NamePool];
		private bool[] named = Array.Empty<bool>();

		/// <summary>The rectangles labels already take this frame.</summary>
		private readonly List<Rect> taken = new List<Rect>(NamePool + 40);

		private readonly Label focusLabel;
		private readonly Label hoverLabel;

		private FactionTemplate star;
		private int starIndex = -1;
		private Vector3 starPosition;
		private Vector2 starScreen;

		/// <summary>What the fitted view looks at (the star, or the middle of the cloud without one), and the furthest anything drawn lies from it.</summary>
		private Vector3 home;
		private float extent = 1f;

		/// <summary>The point of affinity space mid-frame, the zoom (1 fits everything), and where the pivot is easing to.</summary>
		private Vector3 pivot;
		private float zoom = 1f;
		private Vector3 pivotTarget;
		private bool hasPivotTarget;
		private bool fitting;

		private int focusIndex = -1;
		private int hoverIndex = -1;
		private bool focusSelected;
		private FactionTemplate lastSelected;

		private Quaternion rotation = Quaternion.AngleAxis(-22f, Vector3.right) * Quaternion.AngleAxis(-35f, Vector3.up);
		private Quaternion target = Quaternion.identity;
		private bool hasTarget;
		private bool autoRotate = true;

		private Vector2 centre;

		/// <summary>Pixels per unit of affinity space mid-frame; 0 until the element has a size.</summary>
		private float scale;
		private float time;

		private bool pressed;
		private bool panning;
		private bool dragging;
		private int pressPointer = -1;
		private Vector2 pressPosition;
		private Vector2 lastPointer;

		public FactionCloudView()
		{
			AddToClassList(USS_CLASS);
			pickingMode = PickingMode.Position;
			generateVisualContent += Draw;

			for (int i = 0; i < axisLabels.Length; ++i)
			{
				Label label = NewOverlayLabel(AxisNames[i], AXIS_LABEL_CLASS);
				axisLabels[i] = label;
				Add(label);
			}

			for (int i = 0; i < NamePool; ++i)
			{
				Label label = NewOverlayLabel(string.Empty, NAME_LABEL_CLASS);
				label.style.display = DisplayStyle.None;
				nameLabels[i] = label;
				nameIndex[i] = -1;
				Add(label);
			}

			hoverLabel = NewOverlayLabel(string.Empty, FOCUS_LABEL_CLASS);
			hoverLabel.style.display = DisplayStyle.None;
			Add(hoverLabel);

			focusLabel = NewOverlayLabel(string.Empty, FOCUS_LABEL_CLASS);
			focusLabel.style.display = DisplayStyle.None;
			Add(focusLabel);

			RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
			RegisterCallback<PointerDownEvent>(OnPointerDown);
			RegisterCallback<PointerMoveEvent>(OnPointerMove);
			RegisterCallback<PointerUpEvent>(OnPointerUp);
			RegisterCallback<PointerCaptureOutEvent>(OnPointerCaptureOut);
			RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
			RegisterCallback<WheelEvent>(OnWheel);
		}

		/// <summary>The faction drawn as the star (the character's baseline faction), or null.</summary>
		public FactionTemplate Star => star;

		/// <summary>The faction in focus, or null.</summary>
		public FactionTemplate FocusedFaction => focusIndex >= 0 && focusIndex < count ? factions[focusIndex] : null;

		/// <summary>True while the view eases toward the focus or drifts; false once a drag has taken it over.</summary>
		public bool AutoRotating => autoRotate;

		/// <summary>The current view rotation (affinity space to view space).</summary>
		public Quaternion Rotation => rotation;

		/// <summary>The zoom: 1 fits the whole cloud, up to <see cref="MaxZoom"/>.</summary>
		public float Zoom => zoom;

		/// <summary>The point of affinity space drawn mid-frame.</summary>
		public Vector3 Pivot => pivot;

		/// <summary>The rotation the view is easing toward, when there is a focus to turn to.</summary>
		public bool TryGetTarget(out Quaternion rotationTarget)
		{
			rotationTarget = target;
			return hasTarget;
		}

		private static Label NewOverlayLabel(string text, string className)
		{
			Label label = new Label(text);
			label.AddToClassList(className);
			label.pickingMode = PickingMode.Ignore;
			label.enableRichText = false;
			label.style.position = Position.Absolute;
			label.style.left = 0f;
			label.style.top = 0f;
			return label;
		}

		/// <summary>
		/// Sets the factions drawn and the star among them. Allocates the per-point arrays only when the count grows;
		/// called when the roster or the character changes, not per frame.
		/// </summary>
		/// <param name="all">Every faction to draw (the star's own included or not).</param>
		/// <param name="baseline">The faction drawn as the star; null draws no star.</param>
		public void SetData(IReadOnlyList<FactionTemplate> all, FactionTemplate baseline)
		{
			FactionTemplate previousFocus = FocusedFaction;
			count = all != null ? all.Count : 0;
			if (factions.Length < count)
			{
				factions = new FactionTemplate[count];
				positions = new Vector3[count];
				colors = new Color[count];
				diamonds = new bool[count];
				dimmed = new bool[count];
				screen = new Vector2[count];
				depth = new float[count];
				order = new int[count];
				named = new bool[count];
			}
			ReleaseNames();
			SetHover(-1);

			bool sameStar = ReferenceEquals(star, baseline);
			star = baseline;
			starIndex = -1;
			starPosition = baseline != null ? AffinityOf(baseline) : Vector3.zero;

			// With no star, the middle of affinity space, moved only by factions beyond its ends.
			Vector3 min = -Vector3.one;
			Vector3 max = Vector3.one;
			for (int i = 0; i < count; ++i)
			{
				FactionTemplate faction = all[i];
				factions[i] = faction;
				positions[i] = faction != null ? AffinityOf(faction) : Vector3.zero;
				colors[i] = ColorVision.Neutral;
				diamonds[i] = faction != null && faction.Kind == FactionKind.NonRace;
				dimmed[i] = false;
				order[i] = i;
				if (ReferenceEquals(faction, baseline))
				{
					starIndex = i;
				}
				min = Vector3.Min(min, positions[i]);
				max = Vector3.Max(max, positions[i]);
			}
			for (int i = count; i < factions.Length; ++i)
			{
				factions[i] = null;
			}

			home = baseline != null ? starPosition : (min + max) * 0.5f;
			// Never less than an axis' own length, so a handful of close factions are not blown up to fill the frame.
			float farthest = 1f;
			for (int i = 0; i < count; ++i)
			{
				farthest = Mathf.Max(farthest, (positions[i] - home).magnitude);
			}
			extent = farthest;
			if (!sameStar)
			{
				// Another character: start from the fitted view.
				zoom = 1f;
				fitting = false;
				hasPivotTarget = false;
				lastSelected = null;
			}
			ClampPivot();

			RebuildKinLabels();

			focusIndex = IndexOf(previousFocus);
			RetargetFocus();
			UpdateFocusLabel();
			Project();
		}

		/// <summary>Drops every point, the star and the focus.</summary>
		public void ClearData()
		{
			SetData(null, null);
			focusIndex = -1;
			hasTarget = false;
			autoRotate = true;
			UpdateFocusLabel();
			MarkDirtyRepaint();
		}

		/// <summary>How many factions are drawn.</summary>
		public int Count => count;

		/// <summary>The faction at an index of the list given to <see cref="SetData"/>.</summary>
		public FactionTemplate FactionAt(int index) => index >= 0 && index < count ? factions[index] : null;

		/// <summary>Where a point is drawn now, in the element's own coordinates.</summary>
		public Vector2 ScreenAt(int index) => index >= 0 && index < count ? screen[index] : Vector2.zero;

		/// <summary>How many axis ends there are: each axis' two, one after the other.</summary>
		public static int AxisEndCount => AxisEnds.Length;

		/// <summary>Where an axis end is drawn now, in the element's own coordinates.</summary>
		public Vector2 AxisEndAt(int end) => axisScreen[end];

		/// <summary>The colour a point is drawn in.</summary>
		public Color ColorAt(int index) => index >= 0 && index < count ? colors[index] : Color.clear;

		/// <summary>Whether a point is dimmed.</summary>
		public bool IsDimmedAt(int index) => index >= 0 && index < count && dimmed[index];

		/// <summary>Sets the colour (its standing's) of the point at an index of the list given to <see cref="SetData"/>.</summary>
		public void SetColorAt(int index, Color color)
		{
			if (index >= 0 && index < count && colors[index] != color)
			{
				colors[index] = color;
				MarkDirtyRepaint();
			}
		}

		/// <summary>Dims the point at an index (one the list's search leaves out) or restores it.</summary>
		public void SetDimmedAt(int index, bool dim)
		{
			if (index >= 0 && index < count && dimmed[index] != dim)
			{
				dimmed[index] = dim;
				MarkDirtyRepaint();
			}
		}

		/// <summary>
		/// Puts a faction in focus (null for none): the view starts turning toward it, and a drag's hold is released.
		/// </summary>
		/// <param name="faction">The faction to turn toward.</param>
		/// <param name="selected">True for the selection, false for a hover preview (drawn lighter).</param>
		public void SetFocus(FactionTemplate faction, bool selected)
		{
			int index = IndexOf(faction);
			bool changed = index != focusIndex;
			bool chosen = selected && index >= 0 && !ReferenceEquals(lastSelected, faction);
			if (selected)
			{
				lastSelected = faction;
			}
			focusIndex = index;
			focusSelected = selected;
			if (changed)
			{
				RetargetFocus();
				UpdateFocusLabel();
				if (zoom <= ZoomedIn)
				{
					autoRotate = true;
				}
			}
			if (chosen && zoom > ZoomedIn)
			{
				// Zoomed in, only a new selection moves the view (a hover passing over the list must not): it comes to the middle.
				autoRotate = true;
				fitting = false;
				pivotTarget = positions[index];
				hasPivotTarget = true;
			}
			MarkDirtyRepaint();
		}

		/// <summary>
		/// One animation frame: eases toward the focus (or drifts), projects, places the labels and repaints.
		/// </summary>
		/// <param name="deltaSeconds">Seconds since the last frame.</param>
		public void Step(float deltaSeconds)
		{
			time += deltaSeconds;
			if (autoRotate && !pressed)
			{
				if (hasTarget)
				{
					rotation = Quaternion.Slerp(rotation, target, Ease);
				}
				else if (zoom <= ZoomedIn)
				{
					rotation = Quaternion.AngleAxis(DriftDegreesPerSecond * deltaSeconds, Vector3.up) * rotation;
				}
				rotation = Normalized(rotation);
			}
			if (fitting)
			{
				zoom = Mathf.Lerp(zoom, 1f, Ease);
				pivot = Vector3.Lerp(pivot, home, Ease);
				if (zoom < 1.005f)
				{
					zoom = 1f;
					fitting = false;
				}
				ClampPivot();
			}
			else if (hasPivotTarget && !pressed)
			{
				pivot = Vector3.Lerp(pivot, pivotTarget, Ease);
				ClampPivot();
				hasPivotTarget = (pivotTarget - pivot).sqrMagnitude > 1e-6f;
			}
			Project();
		}

		// ── Zoom ────────────────────────────────────────────────────────────────

		/// <summary>Zooms by a factor about the middle of the frame.</summary>
		public void ZoomBy(float factor) => ZoomAt(centre, factor);

		/// <summary>Eases back to the whole cloud, and back to turning toward the focus.</summary>
		public void Fit()
		{
			fitting = true;
			hasPivotTarget = false;
			autoRotate = true;
		}

		/// <summary>
		/// Zooms by a factor, keeping what is under a point of the element under it. Zooming in also brings the pivot to the
		/// depth of the faction nearest that point, so turning the view then orbits what was zoomed in on.
		/// </summary>
		public void ZoomAt(Vector2 local, float factor)
		{
			float before = zoom;
			float after = Mathf.Clamp(zoom * factor, 1f, MaxZoom);
			fitting = false;
			hasPivotTarget = false;
			if (Mathf.Approximately(before, after))
			{
				return;
			}

			float oldScale = scale;
			float newScale = scale * (after / before);
			zoom = after;
			if (oldScale > 0f)
			{
				int near = NearestTo(local, AnchorRadiusPixels);
				Vector2 at = near >= 0 ? screen[near] : local;
				Vector2 offset = at - centre;
				Quaternion back = Quaternion.Inverse(rotation);
				// The anchor: the nearby faction, or the pivot's own plane under the pointer.
				Vector3 anchor = near >= 0 ? positions[near] : pivot + back * new Vector3(offset.x / oldScale, -offset.y / oldScale, 0f);
				float ahead = (rotation * (anchor - pivot)).z;
				if (after > before)
				{
					ahead *= before / after;
				}
				float s = newScale * Perspective(ahead / extent);
				pivot = anchor - back * new Vector3(offset.x / s, -offset.y / s, ahead);
				scale = newScale;
			}
			ClampPivot();
			Project();
		}

		/// <summary>Moves the view by a drag across the screen.</summary>
		public void PanBy(Vector2 delta)
		{
			if (scale <= 0f)
			{
				return;
			}
			fitting = false;
			hasPivotTarget = false;
			pivot -= Quaternion.Inverse(rotation) * new Vector3(delta.x / scale, -delta.y / scale, 0f);
			ClampPivot();
			Project();
		}

		/// <summary>Holds the pivot near enough to the middle that the cloud stays in the frame: exactly on it at zoom 1.</summary>
		private void ClampPivot()
		{
			pivot = home + Vector3.ClampMagnitude(pivot - home, extent * (1f - 1f / zoom));
		}

		/// <summary>The index of the point drawn nearest a place within a radius, or -1.</summary>
		private int NearestTo(Vector2 local, float radius)
		{
			int best = -1;
			float bestSquared = radius * radius;
			for (int i = 0; i < count; ++i)
			{
				float d2 = (screen[i] - local).sqrMagnitude;
				if (d2 <= bestSquared)
				{
					bestSquared = d2;
					best = i;
				}
			}
			return best;
		}

		/// <summary>Snaps straight to the focus rotation (no easing), for a view opened with a selection already made.</summary>
		public void SnapToTarget()
		{
			if (hasTarget)
			{
				rotation = target;
				Project();
			}
		}

		/// <summary>
		/// The rotation that lays the line from <paramref name="from"/> to <paramref name="to"/> (affinity space) across the
		/// screen to the right, tipped <see cref="TowardViewerDegrees"/> toward the viewer, with affinity "up" (Civilised)
		/// kept as near screen-up as that allows. False when the two coincide.
		/// </summary>
		/// <remarks>
		/// The view frame is x right, y up, z toward the viewer. The rotation maps the unit direction to
		/// (cos e, 0, sin e) and the part of world-up square to it onto screen-up; the one remaining freedom (a turn about
		/// the line itself) is spent keeping the cloud the right way up. A line almost straight up or down has no such part,
		/// so Light..Dark stands in for up.
		/// </remarks>
		public static bool TryFaceToward(Vector3 from, Vector3 to, out Quaternion facing)
		{
			Vector3 d = to - from;
			if (d.sqrMagnitude < 1e-8f)
			{
				facing = Quaternion.identity;
				return false;
			}
			Vector3 a = d.normalized;
			Vector3 b = Vector3.up - Vector3.Dot(Vector3.up, a) * a;
			if (b.sqrMagnitude < 1e-4f)
			{
				b = Vector3.forward - Vector3.Dot(Vector3.forward, a) * a;
			}
			b.Normalize();
			Vector3 c = Vector3.Cross(a, b);
			// LookRotation(forward, up) sends +Z to forward, +Y to up and +X to up x forward: here a, b and c.
			Quaternion world = Quaternion.LookRotation(c, b);

			float e = TowardViewerDegrees * Mathf.Deg2Rad;
			Vector3 t = new Vector3(Mathf.Cos(e), 0f, Mathf.Sin(e));
			Quaternion view = Quaternion.LookRotation(Vector3.Cross(t, Vector3.up), Vector3.up);

			facing = Normalized(view * Quaternion.Inverse(world));
			return true;
		}

		/// <summary>A faction's place in affinity space, each axis scaled to -1..1.</summary>
		public static Vector3 AffinityOf(FactionTemplate faction)
		{
			Vector3Int a = faction.Affinity;
			return new Vector3(a.x / 100f, a.y / 100f, a.z / 100f);
		}

		private static Quaternion Normalized(Quaternion q)
		{
			float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
			return m > 1e-6f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
		}

		private int IndexOf(FactionTemplate faction)
		{
			if (faction == null)
			{
				return -1;
			}
			for (int i = 0; i < count; ++i)
			{
				if (ReferenceEquals(factions[i], faction))
				{
					return i;
				}
			}
			return -1;
		}

		private void RetargetFocus()
		{
			hasTarget = focusIndex >= 0 && TryFaceToward(starPosition, positions[focusIndex], out target);
		}

		private void RebuildKinLabels()
		{
			for (int i = 0; i < kinLabels.Count; ++i)
			{
				kinLabels[i].RemoveFromHierarchy();
			}
			kinLabels.Clear();
			kinCentres.Clear();
			kinMembers.Clear();

			for (int i = 0; i < count; ++i)
			{
				FactionKinTemplate kin = factions[i] != null ? factions[i].Kin : null;
				if (kin == null)
				{
					continue;
				}
				bool seen = false;
				for (int k = 0; k < kinLabels.Count; ++k)
				{
					if (ReferenceEquals(kinLabels[k].userData, kin))
					{
						seen = true;
						++kinMembers[k];
						break;
					}
				}
				if (seen)
				{
					continue;
				}
				Label label = NewOverlayLabel(kin.Name, KIN_LABEL_CLASS);
				label.userData = kin;
				Color color = kin.Color;
				color.a = 1f;
				label.style.color = color;
				kinLabels.Add(label);
				kinMembers.Add(1);
				kinCentres.Add(new Vector3(kin.Centre.x / 100f, kin.Centre.y / 100f, kin.Centre.z / 100f));
				// Behind the axis labels and the focus label: the kin names are the faintest layer.
				Insert(0, label);
			}

			// The largest groups first: where two names collide, the larger keeps its place.
			for (int i = 1; i < kinLabels.Count; ++i)
			{
				for (int j = i; j > 0 && kinMembers[j] > kinMembers[j - 1]; --j)
				{
					(kinMembers[j], kinMembers[j - 1]) = (kinMembers[j - 1], kinMembers[j]);
					(kinLabels[j], kinLabels[j - 1]) = (kinLabels[j - 1], kinLabels[j]);
					(kinCentres[j], kinCentres[j - 1]) = (kinCentres[j - 1], kinCentres[j]);
				}
			}
		}

		private void OnGeometryChanged(GeometryChangedEvent evt)
		{
			Project();
		}

		/// <summary>Projects every point, axis end and label for the current rotation and size, and asks for a repaint.</summary>
		private void Project()
		{
			Rect rect = contentRect;
			if (float.IsNaN(rect.width) || rect.width < 2f || rect.height < 2f)
			{
				return;
			}
			centre = rect.center;
			float half = Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * 0.5f - MarginPixels);
			// Perspective swells a ball's outline by E / sqrt(E² - 1): divided out so the fitted cloud stays inside the frame.
			scale = half / extent * Mathf.Sqrt(EyeDistance * EyeDistance - 1f) / EyeDistance * zoom;

			for (int i = 0; i < count; ++i)
			{
				ProjectPoint(positions[i], out screen[i], out depth[i]);
			}
			SortByDepth();
			ProjectPoint(starPosition, out starScreen, out _);

			taken.Clear();
			if (focusIndex >= 0)
			{
				PlaceLabel(focusLabel, screen[focusIndex] + new Vector2(0f, -16f), 1f);
				taken.Add(LabelRect(focusLabel, screen[focusIndex] + new Vector2(0f, -16f)));
			}
			if (hoverIndex >= 0)
			{
				PlaceLabel(hoverLabel, screen[hoverIndex] + new Vector2(0f, -16f), 1f);
				taken.Add(LabelRect(hoverLabel, screen[hoverIndex] + new Vector2(0f, -16f)));
			}

			for (int a = 0; a < AxisEnds.Length; ++a)
			{
				ProjectPoint(home + AxisEnds[a] * (extent * AxisLength), out axisScreen[a], out _);
				// The label sits a little beyond the end of its axis.
				ProjectPoint(home + AxisEnds[a] * (extent * AxisLabelAt), out Vector2 labelAt, out float labelDepth);
				PlaceIfClear(axisLabels[a], labelAt, Mathf.Lerp(0.45f, 0.9f, Near(labelDepth)));
			}

			for (int k = 0; k < kinLabels.Count; ++k)
			{
				ProjectPoint(kinCentres[k], out Vector2 at, out float d);
				PlaceIfClear(kinLabels[k], at, Mathf.Lerp(0.4f, 0.85f, Near(d)));
			}

			PlaceNames(rect);
			MarkDirtyRepaint();
		}

		private void ProjectPoint(Vector3 world, out Vector2 at, out float d)
		{
			Vector3 v = rotation * (world - pivot);
			d = v.z / extent;
			at = centre + new Vector2(v.x, -v.y) * (scale * Perspective(d));
		}

		/// <summary>How much nearer things are magnified, at a depth in units of the cloud's radius from the pivot (at most 2 either way).</summary>
		private static float Perspective(float d) => EyeDistance / (EyeDistance - Mathf.Clamp(d, -2f, 2f));

		/// <summary>A depth as a share of the way from the far side (0) to the near one (1).</summary>
		private static float Near(float d) => Mathf.Clamp01((d + 1f) * 0.5f);

		// ── Names ───────────────────────────────────────────────────────────────

		/// <summary>
		/// Names the factions in view, once zoomed in. A faction keeps its name while there is room for it, so names do not
		/// trade places as the view turns; free labels go to the nearest unnamed factions.
		/// </summary>
		private void PlaceNames(Rect rect)
		{
			if (zoom < NamesZoom)
			{
				ReleaseNames();
				return;
			}
			for (int n = 0; n < NamePool; ++n)
			{
				int i = nameIndex[n];
				if (i >= 0 && !TryPlaceName(nameLabels[n], i, rect))
				{
					ReleaseName(n);
				}
			}
			int free = 0;
			for (int k = count - 1; k >= 0; --k)
			{
				while (free < NamePool && nameIndex[free] >= 0)
				{
					++free;
				}
				if (free >= NamePool)
				{
					return;
				}
				int i = order[k];
				if (named[i] || factions[i] == null || !TryPlaceName(nameLabels[free], i, rect))
				{
					continue;
				}
				nameLabels[free].text = factions[i].Name;
				nameLabels[free].style.display = DisplayStyle.Flex;
				nameIndex[free] = i;
				named[i] = true;
			}
		}

		private bool TryPlaceName(Label label, int i, Rect rect)
		{
			if (i == focusIndex || i == hoverIndex || dimmed[i] || !rect.Contains(screen[i]))
			{
				return false;
			}
			Vector2 at = screen[i] + new Vector2(0f, PointRadius(depth[i]) + 8f);
			Rect box = TextRect(factions[i].Name, at);
			if (!IsClear(box))
			{
				return false;
			}
			taken.Add(box);
			// By the measured box rather than the label's layout, which is a frame behind its text.
			label.style.width = box.width;
			label.style.translate = new Translate(box.x, box.y);
			label.style.opacity = Mathf.Lerp(0.5f, 1f, Near(depth[i]));
			return true;
		}

		private void ReleaseName(int n)
		{
			int i = nameIndex[n];
			if (i < 0)
			{
				return;
			}
			if (i < named.Length)
			{
				named[i] = false;
			}
			nameIndex[n] = -1;
			nameLabels[n].style.display = DisplayStyle.None;
		}

		private void ReleaseNames()
		{
			for (int n = 0; n < NamePool; ++n)
			{
				ReleaseName(n);
			}
		}

		/// <summary>How many factions are named now.</summary>
		public int NamedCount
		{
			get
			{
				int shown = 0;
				for (int n = 0; n < NamePool; ++n)
				{
					shown += nameIndex[n] >= 0 ? 1 : 0;
				}
				return shown;
			}
		}

		/// <summary>Places a label unless it would cover one already placed, in which case it is hidden.</summary>
		private void PlaceIfClear(Label label, Vector2 at, float opacity)
		{
			Rect box = LabelRect(label, at);
			if (!IsClear(box))
			{
				label.style.opacity = 0f;
				return;
			}
			taken.Add(box);
			PlaceLabel(label, at, opacity);
		}

		private bool IsClear(Rect box)
		{
			for (int i = 0; i < taken.Count; ++i)
			{
				if (taken[i].Overlaps(box))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The rectangle a label takes centred on a point: its layout, or an estimate before it has one.</summary>
		private static Rect LabelRect(Label label, Vector2 at)
		{
			Rect layout = label.layout;
			if (float.IsNaN(layout.width) || layout.width < 1f)
			{
				return TextRect(label.text, at);
			}
			return new Rect(at.x - layout.width * 0.5f, at.y - layout.height * 0.5f, layout.width, layout.height);
		}

		/// <summary>A faction name's box centred on a point: an estimate, a little generous, at the name labels' font size.</summary>
		private static Rect TextRect(string text, Vector2 at)
		{
			float w = (text != null ? text.Length : 0) * 6.2f + 6f;
			return new Rect(at.x - w * 0.5f, at.y - 6.5f, w, 13f);
		}

		/// <summary>The radius a point is drawn at: larger near the viewer, and a little larger as the view closes in.</summary>
		private float PointRadius(float d) => Mathf.Lerp(2f, 4.6f, Near(d)) * Mathf.Min(1.9f, Mathf.Sqrt(zoom));

		/// <summary>Far points first. Insertion sort: the order barely changes between frames, so this is nearly linear.</summary>
		private void SortByDepth()
		{
			for (int i = 1; i < count; ++i)
			{
				int item = order[i];
				float key = depth[item];
				int j = i - 1;
				while (j >= 0 && depth[order[j]] > key)
				{
					order[j + 1] = order[j];
					--j;
				}
				order[j + 1] = item;
			}
		}

		private static void PlaceLabel(Label label, Vector2 at, float opacity)
		{
			Rect layout = label.layout;
			float w = float.IsNaN(layout.width) ? 0f : layout.width;
			float h = float.IsNaN(layout.height) ? 0f : layout.height;
			label.style.translate = new Translate(at.x - w * 0.5f, at.y - h * 0.5f);
			label.style.opacity = opacity;
		}

		private void UpdateFocusLabel()
		{
			FactionTemplate focus = FocusedFaction;
			if (focus == null)
			{
				focusLabel.style.display = DisplayStyle.None;
				return;
			}
			if (hoverIndex == focusIndex)
			{
				SetHover(-1);
			}
			focusLabel.text = focus.Name;
			focusLabel.style.display = DisplayStyle.Flex;
		}

		// ── Drawing ─────────────────────────────────────────────────────────────

		private void Draw(MeshGenerationContext context)
		{
			Painter2D painter = context.painter2D;
			painter.lineCap = LineCap.Round;
			painter.lineJoin = LineJoin.Round;

			// Axes: faint lines crossing at the star, the middle of the fitted view.
			painter.lineWidth = 1f;
			painter.strokeColor = AxisColor;
			for (int a = 0; a < AxisEnds.Length; a += 2)
			{
				painter.BeginPath();
				painter.MoveTo(axisScreen[a]);
				painter.LineTo(axisScreen[a + 1]);
				painter.Stroke();
			}

			bool hasFocus = focusIndex >= 0 && focusIndex != starIndex;
			if (hasFocus)
			{
				// Under the points, so the focus point's own ring is drawn over the end of its line.
				painter.lineWidth = focusSelected ? 2f : 1.5f;
				Color line = FocusLine;
				line.a = focusSelected ? FocusLine.a : FocusLine.a * 0.6f;
				painter.strokeColor = line;
				painter.BeginPath();
				painter.MoveTo(starScreen);
				painter.LineTo(screen[focusIndex]);
				painter.Stroke();
			}

			for (int k = 0; k < count; ++k)
			{
				int i = order[k];
				if (i == starIndex)
				{
					continue;
				}
				if (!contentRect.Contains(screen[i]))
				{
					continue;
				}
				float near = Near(depth[i]);
				float radius = PointRadius(depth[i]);
				Color color = colors[i];
				color.a = Mathf.Lerp(0.22f, 1f, near) * (dimmed[i] ? 0.25f : 1f);
				painter.fillColor = color;
				Vector2 p = screen[i];
				painter.BeginPath();
				if (diamonds[i])
				{
					float r = radius * 1.35f;
					painter.MoveTo(new Vector2(p.x, p.y - r));
					painter.LineTo(new Vector2(p.x + r, p.y));
					painter.LineTo(new Vector2(p.x, p.y + r));
					painter.LineTo(new Vector2(p.x - r, p.y));
					painter.ClosePath();
				}
				else
				{
					painter.Arc(p, radius, 0f, 360f);
				}
				painter.Fill();
			}

			if (hasFocus)
			{
				Vector2 p = screen[focusIndex];
				float baseRadius = PointRadius(depth[focusIndex]) + 3f;
				Color ring = colors[focusIndex];

				painter.lineWidth = focusSelected ? 2f : 1.25f;
				ring.a = 1f;
				painter.strokeColor = ring;
				painter.BeginPath();
				painter.Arc(p, baseRadius + 1.2f * Mathf.Sin(time * 5f), 0f, 360f);
				painter.Stroke();

				if (focusSelected)
				{
					// A pulse that spreads and fades, so the selection is found at a glance among three hundred points.
					float phase = time * 0.9f - Mathf.Floor(time * 0.9f);
					ring.a = 0.7f * (1f - phase);
					painter.lineWidth = 1.5f;
					painter.strokeColor = ring;
					painter.BeginPath();
					painter.Arc(p, baseRadius + 10f * phase, 0f, 360f);
					painter.Stroke();
				}
			}

			if (star != null)
			{
				DrawStar(painter, starScreen, 8f);
			}
		}

		private static void DrawStar(Painter2D painter, Vector2 at, float outer)
		{
			float inner = outer * 0.45f;
			painter.fillColor = StarFill;
			painter.strokeColor = StarEdge;
			painter.lineWidth = 1.25f;
			painter.BeginPath();
			for (int i = 0; i < 10; ++i)
			{
				float angle = (-90f + i * 36f) * Mathf.Deg2Rad;
				float r = (i & 1) == 0 ? outer : inner;
				Vector2 p = new Vector2(at.x + Mathf.Cos(angle) * r, at.y + Mathf.Sin(angle) * r);
				if (i == 0)
				{
					painter.MoveTo(p);
				}
				else
				{
					painter.LineTo(p);
				}
			}
			painter.ClosePath();
			painter.Fill();
			painter.Stroke();
		}

		// ── Pointer ─────────────────────────────────────────────────────────────

		private void OnPointerDown(PointerDownEvent evt)
		{
			if (pressed)
			{
				return;
			}
			pressed = true;
			// The left button turns the view; the others move it.
			panning = evt.button != 0;
			dragging = false;
			SetHover(-1);
			pressPointer = evt.pointerId;
			pressPosition = evt.localPosition;
			lastPointer = pressPosition;
			this.CapturePointer(evt.pointerId);
			evt.StopPropagation();
		}

		private void OnPointerMove(PointerMoveEvent evt)
		{
			if (!pressed)
			{
				SetHover(IndexAt(evt.localPosition));
				return;
			}
			if (evt.pointerId != pressPointer)
			{
				return;
			}
			Vector2 at = evt.localPosition;
			if (!dragging && (at - pressPosition).sqrMagnitude < DragThresholdPixels * DragThresholdPixels)
			{
				return;
			}
			dragging = true;
			// A hand on the cloud holds it: no easing back until the focus changes.
			autoRotate = false;
			Vector2 delta = at - lastPointer;
			lastPointer = at;
			if (panning)
			{
				PanBy(delta);
				evt.StopPropagation();
				return;
			}
			rotation = Normalized(Quaternion.AngleAxis(delta.x * DragDegreesPerPixel, Vector3.up) *
				Quaternion.AngleAxis(delta.y * DragDegreesPerPixel, Vector3.right) * rotation);
			Project();
			evt.StopPropagation();
		}

		private void OnPointerUp(PointerUpEvent evt)
		{
			if (!pressed || evt.pointerId != pressPointer)
			{
				return;
			}
			bool click = !dragging && !panning;
			EndPress();
			if (click)
			{
				FactionTemplate picked = PickAt(evt.localPosition);
				if (picked != null)
				{
					Picked?.Invoke(picked);
				}
			}
			evt.StopPropagation();
		}

		private void OnPointerCaptureOut(PointerCaptureOutEvent evt)
		{
			pressed = false;
			dragging = false;
			pressPointer = -1;
		}

		private void OnPointerLeave(PointerLeaveEvent evt) => SetHover(-1);

		private void OnWheel(WheelEvent evt)
		{
			if (evt.delta.y != 0f)
			{
				// At most one notch an event: browsers and platforms scale the amount very differently. A trackpad's small
				// steps stay small.
				float notches = Mathf.Clamp(evt.delta.y / WheelNotch, -1f, 1f);
				ZoomAt(evt.localMousePosition, Mathf.Pow(WheelZoomStep, -notches));
			}
			evt.StopPropagation();
		}

		/// <summary>Names the point under the pointer; the view does not turn for it.</summary>
		private void SetHover(int index)
		{
			if (index == hoverIndex)
			{
				return;
			}
			hoverIndex = index;
			bool show = index >= 0 && index < count && index != focusIndex && factions[index] != null;
			if (!show)
			{
				hoverIndex = -1;
			}
			else
			{
				hoverLabel.text = factions[index].Name;
			}
			hoverLabel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
		}

		private void EndPress()
		{
			int pointer = pressPointer;
			pressed = false;
			dragging = false;
			pressPointer = -1;
			if (pointer >= 0 && this.HasPointerCapture(pointer))
			{
				this.ReleasePointer(pointer);
			}
		}

		/// <summary>The faction drawn nearest a point within <see cref="PickRadiusPixels"/>, nearer the viewer winning a tie; or null.</summary>
		public FactionTemplate PickAt(Vector2 local)
		{
			if (star != null && (local - starScreen).sqrMagnitude <= PickRadiusPixels * PickRadiusPixels)
			{
				return star;
			}
			int best = IndexAt(local);
			return best >= 0 ? factions[best] : null;
		}

		private int IndexAt(Vector2 local)
		{
			int best = -1;
			float bestScore = float.MaxValue;
			for (int i = 0; i < count; ++i)
			{
				float d2 = (screen[i] - local).sqrMagnitude;
				if (d2 > PickRadiusPixels * PickRadiusPixels)
				{
					continue;
				}
				// A pixel of distance outweighs most of the depth range, so the point under the cursor wins.
				float score = d2 - depth[i] * 4f;
				if (score < bestScore)
				{
					bestScore = score;
					best = i;
				}
			}
			return best;
		}
	}
}
