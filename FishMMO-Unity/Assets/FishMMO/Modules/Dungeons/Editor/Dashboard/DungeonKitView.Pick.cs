#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared.Modular;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Clicking on a wall in the open scene to come to it here.</summary>
	public sealed partial class DungeonKitView
	{
		private readonly Dictionary<ModularDesign, List<ModularPiece>> unpacked = new Dictionary<ModularDesign, List<ModularPiece>>();
		private Button picker;
		private bool picking;

		private void Pick(bool on)
		{
			if (on == picking)
			{
				return;
			}
			picking = on;
			unpacked.Clear();
			picker.EnableInClassList("dungeons-tab--on", on);
			SceneView.duringSceneGui -= OnScene;
			if (on)
			{
				SceneView.duringSceneGui += OnScene;
				page.Say(null, "Click on a wall, a pillar or anything else of a dungeon in the Scene window. Escape stops.", null);
			}
			SceneView.RepaintAll();
		}

		private void OnScene(SceneView view)
		{
			Event now = Event.current;
			if (now.type == EventType.Layout)
			{
				// The click is for this, not for selecting what is under it.
				HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
			}
			else if (now.type == EventType.KeyDown && now.keyCode == KeyCode.Escape)
			{
				now.Use();
				Pick(false);
			}
			else if (now.type == EventType.MouseDown && now.button == 0 && !now.alt)
			{
				Ray ray = HandleUtility.GUIPointToWorldRay(now.mousePosition);
				now.Use();
				if (Find(ray, out DungeonKit kit, out ModularPiece piece))
				{
					Pick(false);
					Open(KitRecipe.AddressOf(kit.name));
					Reach((DungeonRole)piece.Slot, piece.Variant);
				}
				else
				{
					page.Say("dungeons-notice--bad", "There is no piece of a kit there. Rock and the carved parts of great caverns are made in one and have none.", null);
				}
			}
		}

		/// <summary>Shows one line of the kit that is open.</summary>
		public void Reach(DungeonRole role, int number)
		{
			slotSearch.SetValueWithoutNotify(string.Empty);
			ShowMiddle(Shows.Pieces);
			FillSlots();
			int at = rows.FindIndex(row => row.Role == role && row.Variants.Contains(number));
			if (at < 0)
			{
				return;
			}
			Choose(rows[at], number);
			slotList.ScrollToItem(at);
		}

		/// <summary>The nearest piece of any dungeon standing in the open scenes that a ray meets.</summary>
		private bool Find(Ray ray, out DungeonKit kit, out ModularPiece found)
		{
			kit = null;
			found = default;
			float nearest = float.MaxValue;
			foreach (ModularBuilding building in Object.FindObjectsByType<ModularBuilding>(FindObjectsInactive.Exclude))
			{
				ModularDesign design = building.Design;
				if (design == null)
				{
					continue;
				}
				if (!unpacked.TryGetValue(design, out List<ModularPiece> pieces))
				{
					unpacked.Add(design, pieces = design.Unpack());
				}
				Matrix4x4 home = building.transform.worldToLocalMatrix;
				var from = new Ray(home.MultiplyPoint3x4(ray.origin), home.MultiplyVector(ray.direction));
				if (Nearest(design, pieces, from, ref nearest, out ModularPiece piece) && design.KitOf(piece) is DungeonKit own)
				{
					kit = own;
					found = piece;
				}
			}
			return kit != null;
		}

		/// <summary>The piece of a design a ray meets first, nearer than something already found.</summary>
		internal static bool Nearest(ModularDesign design, List<ModularPiece> pieces, Ray ray, ref float nearest, out ModularPiece found)
		{
			found = default;
			bool any = false;
			foreach (ModularPiece piece in pieces)
			{
				GameObject prefab = design.PrefabOf(piece);
				if (prefab == null)
				{
					continue;
				}
				Matrix4x4 back = piece.Place.inverse;
				// Not made one long again, so that how far it is means the same for all.
				Vector3 origin = back.MultiplyPoint3x4(ray.origin), way = back.MultiplyVector(ray.direction);
				foreach (ModularPrefab.Look look in ModularPrefab.Of(prefab).Level(0))
				{
					Matrix4x4 inward = look.Place.inverse;
					Vector3 o = inward.MultiplyPoint3x4(origin), d = inward.MultiplyVector(way);
					if (!Meets(look.Mesh.bounds, o, d, nearest) || ModularPrefab.Of(look.Mesh) is not ModularPrefab.Faces faces)
					{
						continue;
					}
					foreach (int[] triangles in faces.Triangles)
					{
						for (int i = 0; i + 2 < triangles.Length; i += 3)
						{
							float at = Meets(faces.Positions[triangles[i]], faces.Positions[triangles[i + 1]], faces.Positions[triangles[i + 2]], o, d);
							if (at > 0f && at < nearest)
							{
								nearest = at;
								found = piece;
								any = true;
							}
						}
					}
				}
			}
			return any;
		}

		private static bool Meets(Bounds bounds, Vector3 origin, Vector3 way, float before)
		{
			float from = 0f, to = before;
			for (int i = 0; i < 3; i++)
			{
				float low = bounds.min[i] - 0.001f - origin[i], high = bounds.max[i] + 0.001f - origin[i];
				if (Mathf.Abs(way[i]) < 1e-8f)
				{
					if (low > 0f || high < 0f)
					{
						return false;
					}
					continue;
				}
				float a = low / way[i], b = high / way[i];
				from = Mathf.Max(from, Mathf.Min(a, b));
				to = Mathf.Min(to, Mathf.Max(a, b));
			}
			return from <= to;
		}

		/// <summary>How far along a ray it meets the face of a triangle, or -1. A back is looked through, as it is on the screen.</summary>
		private static float Meets(Vector3 a, Vector3 b, Vector3 c, Vector3 origin, Vector3 way)
		{
			Vector3 u = b - a, v = c - a, p = Vector3.Cross(way, v);
			float det = Vector3.Dot(u, p);
			if (Vector3.Dot(Vector3.Cross(u, v), way) >= 0f || Mathf.Abs(det) < 1e-12f)
			{
				return -1f;
			}
			Vector3 s = origin - a, q = Vector3.Cross(s, u);
			float x = Vector3.Dot(s, p) / det, y = Vector3.Dot(way, q) / det;
			return x < 0f || y < 0f || x + y > 1f ? -1f : Vector3.Dot(v, q) / det;
		}
	}
}
#endif
