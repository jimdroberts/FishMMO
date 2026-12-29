#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The dungeon in three dimensions on the page: the building the game makes, seen from above as a doll's house, since walls
	/// and ceilings are only drawn from inside. Drag turns it, the wheel comes nearer, the right button moves it.
	/// </summary>
	public sealed class DungeonBuildingView : VisualElement
	{
		private const float FieldOfView = 34f, Nearest = 6f, Farthest = 6000f;

		private readonly Image picture;
		private readonly Label words;
		private PreviewRenderUtility stage;
		private DungeonPreview shown;
		private Vector3 centre;
		private float yaw = 32f, pitch = 52f, distance = 100f;
		private int highest = int.MaxValue;
		private bool drawAsked, dragging;
		private int button;
		private Vector2 last;

		public DungeonBuildingView()
		{
			AddToClassList("dungeons-map");
			style.overflow = Overflow.Hidden;
			focusable = true;
			picture = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
			picture.style.position = Position.Absolute;
			picture.style.left = picture.style.top = picture.style.right = picture.style.bottom = 0f;
			Add(picture);
			words = new Label { pickingMode = PickingMode.Ignore };
			words.AddToClassList("dungeons-map-empty");
			Add(words);
			RegisterCallback<GeometryChangedEvent>(_ => AskDraw());
			RegisterCallback<WheelEvent>(evt =>
			{
				distance = Mathf.Clamp(distance * Mathf.Pow(1.1f, Mathf.Clamp(evt.delta.y, -4f, 4f)), Nearest, Farthest);
				AskDraw();
				evt.StopPropagation();
			});
			RegisterCallback<PointerDownEvent>(evt =>
			{
				dragging = true;
				button = evt.shiftKey ? 1 : evt.button;
				last = evt.localPosition;
				this.CapturePointer(evt.pointerId);
				Focus();
			});
			RegisterCallback<PointerMoveEvent>(evt =>
			{
				if (!dragging)
				{
					return;
				}
				Vector2 now = evt.localPosition, by = now - last;
				last = now;
				if (button == 0)
				{
					yaw += by.x * 0.4f;
					pitch = Mathf.Clamp(pitch + by.y * 0.3f, 8f, 89f);
				}
				else
				{
					float metres = 2f * distance * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, contentRect.height);
					centre += Quaternion.Euler(0f, yaw, 0f) * new Vector3(-by.x * metres, 0f, by.y * metres);
				}
				AskDraw();
			});
			RegisterCallback<PointerUpEvent>(evt =>
			{
				dragging = false;
				this.ReleasePointer(evt.pointerId);
			});
			RegisterCallback<KeyDownEvent>(evt =>
			{
				if (evt.keyCode == KeyCode.F)
				{
					Fit();
					evt.StopPropagation();
				}
			});
			RegisterCallback<AttachToPanelEvent>(_ => AssemblyReloadEvents.beforeAssemblyReload += Close);
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				AssemblyReloadEvents.beforeAssemblyReload -= Close;
				Close();
			});
		}

		/// <summary>Whether a building stands in it.</summary>
		public bool Any => shown != null;

		/// <summary>Shows a dungeon, which is this view's from now on, and takes the last one down. The view stays where it was with <paramref name="keepView"/>.</summary>
		public void Show(DungeonPreview preview, bool keepView)
		{
			bool had = shown != null;
			TakeDown();
			shown = preview;
			words.text = string.Empty;
			if (stage == null)
			{
				stage = new PreviewRenderUtility();
				stage.camera.fieldOfView = FieldOfView;
				stage.camera.clearFlags = CameraClearFlags.SolidColor;
				stage.camera.backgroundColor = DungeonMapColours.Back;
				stage.lights[0].intensity = 1.5f;
				stage.lights[1].intensity = 0.7f;
				stage.ambientColor = new Color(0.55f, 0.55f, 0.6f);
			}
			preview.Stand(Vector3.zero, stage.AddSingleGO);
			Cut(highest);
			if (!keepView || !had)
			{
				Fit();
			}
			AskDraw();
		}

		/// <summary>Empties it and says why.</summary>
		public void ShowNothing(string why)
		{
			TakeDown();
			picture.image = null;
			words.text = why;
		}

		/// <summary>Shows only the floors up to a level, to look into a lower one.</summary>
		public void Cut(int level)
		{
			highest = level;
			DungeonBuilding building = shown?.Building;
			ModularShape shape = building != null ? building.Shape : null;
			Transform look = building != null ? building.transform.Find("Look") : null;
			if (shape == null || look == null)
			{
				return;
			}
			if (building.ShowParts(part => part.Box.min.y < (level + 1) * DungeonPlan.StoreyHeight - 0.1f))
			{
				// What hangs loose is all that has no part of its own.
				foreach (Transform child in look)
				{
					if (!child.name.StartsWith(ModularStream.PartName, System.StringComparison.Ordinal))
					{
						child.gameObject.SetActive(child.localPosition.y + 0.1f < (level + 1) * DungeonPlan.StoreyHeight);
					}
				}
				shown.ShowFigures(level);
				AskDraw();
				return;
			}
			// The building stands a child for every mesh it has, in their order, and what hangs loose after them.
			List<DungeonSpace> spaces = shown.Plan.Spaces;
			for (int i = 0; i < look.childCount; i++)
			{
				Transform child = look.GetChild(i);
				int group = i < shape.Meshes.Count ? shape.Meshes[i].Group : -1;
				int floor = group >= 0 && group < spaces.Count ? spaces[group].Level : Mathf.FloorToInt((child.localPosition.y + 0.1f) / DungeonPlan.StoreyHeight);
				child.gameObject.SetActive(floor <= level);
			}
			shown.ShowFigures(level);
			AskDraw();
		}

		/// <summary>Brings all of it into view.</summary>
		public void Fit()
		{
			if (shown == null)
			{
				return;
			}
			Bounds bounds = shown.Bounds;
			centre = bounds.center;
			distance = Mathf.Clamp(bounds.extents.magnitude / Mathf.Sin(FieldOfView * 0.5f * Mathf.Deg2Rad) * 0.82f, Nearest, Farthest);
			AskDraw();
		}

		private void AskDraw()
		{
			if (drawAsked || shown == null)
			{
				return;
			}
			drawAsked = true;
			schedule.Execute(Draw);
		}

		private void Draw()
		{
			drawAsked = false;
			Rect area = contentRect;
			if (shown == null || stage == null || !(area.width > 8f) || !(area.height > 8f))
			{
				return;
			}
			Camera camera = stage.camera;
			Quaternion turn = Quaternion.Euler(pitch, yaw, 0f);
			camera.transform.SetPositionAndRotation(centre - turn * Vector3.forward * distance, turn);
			camera.nearClipPlane = Mathf.Max(0.1f, distance * 0.01f);
			camera.farClipPlane = distance + shown.Bounds.size.magnitude * 2f;
			// The light turns with the eye, so no side of it is ever dark.
			stage.lights[0].transform.rotation = turn * Quaternion.Euler(10f, 35f, 0f);
			stage.lights[1].transform.rotation = turn * Quaternion.Euler(-15f, -50f, 0f);
			stage.BeginPreview(new Rect(0f, 0f, area.width, area.height), GUIStyle.none);
			try
			{
				stage.Render(true);
			}
			finally
			{
				picture.image = stage.EndPreview();
			}
			picture.MarkDirtyRepaint();
		}

		private void TakeDown()
		{
			shown?.Dispose();
			shown = null;
		}

		private void Close()
		{
			TakeDown();
			picture.image = null;
			stage?.Cleanup();
			stage = null;
		}
	}
}
#endif
