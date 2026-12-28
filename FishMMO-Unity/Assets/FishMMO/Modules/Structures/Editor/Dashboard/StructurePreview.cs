using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// The building in 3D on the page: drag to turn, right-drag to slide, scroll to come closer, click a piece to choose it.
	/// </summary>
	public sealed class StructurePreview : VisualElement
	{
		private readonly StructureSession session;
		private readonly IMGUIContainer view;
		private PreviewRenderUtility preview;
		private Material ground, chosen, mark;
		private Mesh cube, plane;

		private float yaw = 30f, tilt = 18f, distance = 24f;
		private Vector3 target = new Vector3(0f, 3.5f, 0f);
		private Vector2 pressed;
		private bool moved;

		/// <summary>The highest floor drawn; the roof is one above the last.</summary>
		public int TopStorey { get; private set; } = 99;

		/// <summary>True to draw where a player can walk.</summary>
		public bool ShowWalk { get; private set; }

		/// <summary>Raised by a click: the piece under it (−1 for none), the point, and the ray's own direction.</summary>
		public event Action<int, Vector3> Clicked;

		public StructurePreview(StructureSession session)
		{
			this.session = session;
			AddToClassList("structures-preview");
			view = new IMGUIContainer(Draw);
			view.StretchToParentSize();
			view.pickingMode = PickingMode.Ignore;
			Add(view);
			RegisterCallback<PointerDownEvent>(Down);
			RegisterCallback<PointerMoveEvent>(Drag);
			RegisterCallback<PointerUpEvent>(Up);
			RegisterCallback<WheelEvent>(Wheel);
			RegisterCallback<DetachFromPanelEvent>(_ => Close());
		}

		/// <summary>Shows the floors up to one; a large number shows the whole building.</summary>
		public void Cut(int topStorey)
		{
			TopStorey = topStorey;
			Redraw();
		}

		public void Walk(bool shown)
		{
			ShowWalk = shown;
			Redraw();
		}

		/// <summary>Steps back far enough to see the whole building.</summary>
		public void Frame()
		{
			if (session.Built == null) return;
			Bounds size = session.Size;
			target = size.center;
			distance = size.size.magnitude * 1.15f + 2f;
			Redraw();
		}

		public void Redraw() => view.MarkDirtyRepaint();

		private void Close()
		{
			preview?.Cleanup();
			preview = null;
			foreach (UnityEngine.Object made in new UnityEngine.Object[] { ground, chosen, mark, cube, plane })
			{
				if (made != null) UnityEngine.Object.DestroyImmediate(made);
			}
			ground = chosen = mark = null;
			cube = plane = null;
		}

		// ── The pointer ──

		private void Down(PointerDownEvent e)
		{
			pressed = e.localPosition;
			moved = false;
			this.CapturePointer(e.pointerId);
			e.StopPropagation();
		}

		private void Drag(PointerMoveEvent e)
		{
			if (!this.HasPointerCapture(e.pointerId)) return;
			if (((Vector2)e.localPosition - pressed).sqrMagnitude > 16f) moved = true;
			if (!moved) return;
			bool slide = (e.pressedButtons & 6) != 0 || e.shiftKey;
			if (slide)
			{
				Quaternion turn = Quaternion.Euler(tilt, yaw + 180f, 0f);
				target += turn * new Vector3(-e.deltaPosition.x, e.deltaPosition.y, 0f) * (distance * 0.0016f);
			}
			else
			{
				yaw += e.deltaPosition.x * 0.4f;
				tilt = Mathf.Clamp(tilt + e.deltaPosition.y * 0.3f, -10f, 89f);
			}
			Redraw();
		}

		private void Up(PointerUpEvent e)
		{
			if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
			if (moved || e.button != 0 || preview == null) return;
			Rect area = contentRect;
			if (area.width < 1f || area.height < 1f) return;
			int hit = session.Pick(RayAt(e.localPosition, area), TopStorey, out Vector3 point);
			Clicked?.Invoke(hit, point);
		}

		private void Wheel(WheelEvent e)
		{
			distance = Mathf.Clamp(distance * (1f + e.delta.y * 0.04f), 1f, 220f);
			Redraw();
			e.StopPropagation();
		}

		private Ray RayAt(Vector2 at, Rect area)
		{
			Camera camera = preview.camera;
			float high = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
			float x = (at.x / area.width * 2f - 1f) * high * area.width / area.height, y = (1f - at.y / area.height * 2f) * high;
			Transform eye = camera.transform;
			return new Ray(eye.position, (eye.forward + eye.right * x + eye.up * y).normalized);
		}

		// ── Drawing ──

		private void Open()
		{
			preview = new PreviewRenderUtility();
			preview.camera.fieldOfView = 40f;
			preview.camera.nearClipPlane = 0.1f;
			preview.camera.farClipPlane = 600f;
			preview.camera.clearFlags = CameraClearFlags.SolidColor;
			preview.camera.backgroundColor = new Color(0.55f, 0.66f, 0.76f);
			preview.lights[0].transform.rotation = Quaternion.Euler(48f, 150f, 0f);
			preview.lights[0].intensity = 1.5f;
			preview.lights[0].color = new Color(1f, 0.95f, 0.86f);
			preview.lights[1].transform.rotation = Quaternion.Euler(30f, -40f, 0f);
			preview.lights[1].intensity = 0.55f;
			preview.ambientColor = new Color(0.42f, 0.45f, 0.5f);
			Shader lit = Shader.Find("Universal Render Pipeline/Lit");
			ground = new Material(lit) { hideFlags = HideFlags.HideAndDontSave };
			ground.SetColor("_BaseColor", new Color(0.33f, 0.42f, 0.22f));
			ground.SetFloat("_Smoothness", 0f);
			chosen = new Material(lit) { hideFlags = HideFlags.HideAndDontSave };
			chosen.SetColor("_BaseColor", new Color(1f, 0.62f, 0.1f));
			chosen.EnableKeyword("_EMISSION");
			chosen.SetColor("_EmissionColor", new Color(0.8f, 0.42f, 0.05f));
			mark = new Material(lit) { hideFlags = HideFlags.HideAndDontSave };
			mark.SetColor("_BaseColor", new Color(0.2f, 0.85f, 0.45f));
			mark.EnableKeyword("_EMISSION");
			mark.SetColor("_EmissionColor", new Color(0.05f, 0.4f, 0.15f));
			cube = Slab(0.5f, 0.5f);
			// The lawn: ten metres a side, its top at street level.
			plane = Slab(5f, 0f);
		}

		private static Mesh Slab(float half, float top)
		{
			var builder = new PieceBuilder(2, 1);
			builder.Use(Surface.Plaster).Box(-half, -0.5f, -half, half, top, half);
			Mesh mesh = KitGenerator.ToMesh(builder.Model, "Slab", out _);
			mesh.hideFlags = HideFlags.HideAndDontSave;
			return mesh;
		}

		private void Draw()
		{
			if (Event.current.type != EventType.Repaint) return;
			var area = new Rect(0f, 0f, contentRect.width, contentRect.height);
			if (area.width < 8f || area.height < 8f || session.Built == null || session.Models == null) return;
			// Whoever cleans up the editor's own objects may take these with them.
			if (preview != null && (preview.camera == null || ground == null || chosen == null || mark == null || plane == null || cube == null)) Close();
			if (preview == null) Open();
			preview.BeginPreview(area, GUIStyle.none);
			Quaternion turn = Quaternion.Euler(tilt, yaw + 180f, 0f);
			preview.camera.transform.SetPositionAndRotation(target - turn * Vector3.forward * distance, turn);
			Submit();
			preview.Render(true, false);
			GUI.DrawTexture(area, preview.EndPreview(), ScaleMode.StretchToFill, false);
		}

		private void Submit()
		{
			Vector2 lot = session.Built.Lot;
			Vector3 middle = session.Size.center;
			middle.y = 0f;
			// Nothing lies under a ship or an island in the sky, and a hole in the ground has to be seen into.
			if (!session.Built.Afloat && session.Built.Lowered.Count == 0) preview.DrawMesh(plane, Matrix4x4.TRS(middle, Quaternion.identity, new Vector3(lot.x * 0.1f, 1f, lot.y * 0.1f)), ground, 0);
			for (int i = 0; i < session.Pieces.Count; i++)
			{
				StructurePiece piece = session.Pieces[i];
				if (!StructureSession.Shown(piece, TopStorey)) continue;
				Matrix4x4 place = KitModels.Place(piece);
				bool picked = i == session.Selected;
				foreach (KitMesh part in session.Models.Meshes(piece, 0))
				{
					for (int s = 0; s < part.Mesh.subMeshCount; s++)
					{
						Material material = part.Materials.Length > 0 ? part.Materials[Mathf.Min(s, part.Materials.Length - 1)] : null;
						if (material == null) continue;
						preview.DrawMesh(part.Mesh, place * part.Place, picked ? chosen : session.Worn(material), s);
					}
				}
			}
			StructureReport report = session.Report;
			if (report == null) return;
			if (ShowWalk)
			{
				int first = session.Plan?.Ground ?? 0;
				float ceiling = TopStorey > session.TopStorey ? float.MaxValue : StructureMeasures.Plinth + (TopStorey - first + 1) * StructureMeasures.Storey - 0.3f;
				for (int i = 0; i < report.Walked.Count; i += 2)
				{
					if (report.Walked[i].y < ceiling) preview.DrawMesh(cube, Matrix4x4.TRS(report.Walked[i] + new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.12f, 0.03f, 0.12f)), mark, 0);
				}
			}
			foreach (Vector3 spot in report.Spots) preview.DrawMesh(cube, Matrix4x4.TRS(spot, Quaternion.Euler(45f, 45f, 0f), Vector3.one * 0.45f), chosen, 0);
		}
	}
}
