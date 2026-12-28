#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Pictures of a kit's prefabs in the kit's own materials, taken a few at a time and kept for as long as the gallery is
	/// open. The prefabs themselves are shared by every kit and wear none.
	/// </summary>
	public sealed class DungeonPieceShots : IDisposable
	{
		private const int Side = 160, Most = 600;

		private readonly Dictionary<(DungeonKit, GameObject), Texture2D> taken = new Dictionary<(DungeonKit, GameObject), Texture2D>();
		private readonly List<(DungeonKit kit, GameObject prefab)> asked = new List<(DungeonKit, GameObject)>();
		private readonly Dictionary<(DungeonKit, GameObject), List<Image>> waiting = new Dictionary<(DungeonKit, GameObject), List<Image>>();
		private PreviewRenderUtility stage;

		/// <summary>Whether pictures are still to be taken.</summary>
		public bool Any => asked.Count > 0;

		/// <summary>Puts a prefab's picture in an image, now or as soon as it is taken.</summary>
		public void Show(Image image, DungeonKit kit, GameObject prefab)
		{
			image.userData = prefab;
			image.image = null;
			if (prefab == null)
			{
				return;
			}
			(DungeonKit, GameObject) key = (kit, prefab);
			if (taken.TryGetValue(key, out Texture2D picture) && picture != null)
			{
				image.image = picture;
				return;
			}
			if (!waiting.TryGetValue(key, out List<Image> images))
			{
				waiting.Add(key, images = new List<Image>());
			}
			// The latest asked is what is in sight.
			asked.Remove(key);
			asked.Add(key);
			images.Add(image);
		}

		/// <summary>Takes the next picture.</summary>
		public void Step()
		{
			if (asked.Count == 0)
			{
				return;
			}
			(DungeonKit kit, GameObject prefab) key = asked[asked.Count - 1];
			asked.RemoveAt(asked.Count - 1);
			waiting.TryGetValue(key, out List<Image> images);
			waiting.Remove(key);
			if (key.kit == null || key.prefab == null)
			{
				return;
			}
			if (taken.Count >= Most)
			{
				Forget();
			}
			Texture2D picture = taken[key] = Take(key.kit, key.prefab);
			foreach (Image image in images ?? new List<Image>())
			{
				// A row that has scrolled on shows something else by now.
				if (ReferenceEquals(image.userData, key.prefab))
				{
					image.image = picture;
				}
			}
		}

		private Texture2D Take(DungeonKit kit, GameObject prefab)
		{
			if (stage == null)
			{
				stage = new PreviewRenderUtility();
				stage.camera.fieldOfView = 26f;
				stage.camera.clearFlags = CameraClearFlags.SolidColor;
				stage.camera.backgroundColor = DungeonMapColours.Back;
				stage.lights[0].intensity = 2f;
				stage.lights[1].intensity = 1.1f;
				stage.ambientColor = new Color(0.62f, 0.62f, 0.66f);
			}
			GameObject shown = UnityEngine.Object.Instantiate(prefab);
			shown.hideFlags = HideFlags.HideAndDontSave;
			try
			{
				stage.AddSingleGO(shown);
				shown.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
				var bounds = new Bounds();
				bool any = false;
				Vector3 faces = Vector3.zero;
				foreach (Renderer renderer in shown.GetComponentsInChildren<Renderer>())
				{
					Material[] worn = renderer.sharedMaterials;
					for (int i = 0; i < worn.Length; i++)
					{
						worn[i] = worn[i] != null ? kit.Wear(worn[i]) : null;
					}
					renderer.sharedMaterials = worn;
					bounds = any ? bounds : renderer.bounds;
					bounds.Encapsulate(renderer.bounds);
					any = true;
					faces += Faces(renderer);
				}
				// Walls and floors are drawn from one side only: from where most of it is seen, a little from above and aside.
				Vector3 from = faces.sqrMagnitude > 1e-6f ? faces.normalized : new Vector3(0.5f, 0.4f, 0.75f);
				Vector3 aside = Mathf.Abs(from.y) > 0.8f ? new Vector3(0.45f, 0f, -0.6f) : new Vector3(-from.z, 0f, from.x) * 0.45f + Vector3.up * 0.3f;
				Quaternion look = Quaternion.LookRotation(-(from + aside).normalized, Vector3.up);
				float distance = Mathf.Max(0.05f, bounds.extents.magnitude) / Mathf.Sin(13f * Mathf.Deg2Rad);
				Camera camera = stage.camera;
				camera.transform.SetPositionAndRotation(bounds.center - look * Vector3.forward * distance, look);
				camera.nearClipPlane = distance * 0.05f;
				camera.farClipPlane = distance * 3f;
				stage.lights[0].transform.rotation = look * Quaternion.Euler(30f, 35f, 0f);
				stage.lights[1].transform.rotation = look * Quaternion.Euler(10f, -40f, 0f);
				stage.BeginStaticPreview(new Rect(0f, 0f, Side, Side));
				stage.Render(true);
				Texture2D picture = stage.EndStaticPreview();
				picture.hideFlags = HideFlags.HideAndDontSave;
				return picture;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(shown);
			}
		}

		/// <summary>Which way most of a mesh looks, larger faces counting more.</summary>
		private static Vector3 Faces(Renderer renderer)
		{
			Mesh mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
			if (mesh == null || !mesh.isReadable)
			{
				return Vector3.zero;
			}
			Vector3[] corners = mesh.vertices;
			int[] triangles = mesh.triangles;
			Vector3 sum = Vector3.zero;
			for (int i = 0; i + 2 < triangles.Length; i += 3)
			{
				Vector3 a = corners[triangles[i]];
				sum += Vector3.Cross(corners[triangles[i + 1]] - a, corners[triangles[i + 2]] - a);
			}
			return renderer.transform.TransformDirection(sum);
		}

		/// <summary>Lets go of the pictures: a kit's look was changed.</summary>
		public void Forget()
		{
			foreach (Texture2D picture in taken.Values)
			{
				if (picture != null)
				{
					UnityEngine.Object.DestroyImmediate(picture);
				}
			}
			taken.Clear();
		}

		public void Dispose()
		{
			Forget();
			asked.Clear();
			waiting.Clear();
			stage?.Cleanup();
			stage = null;
		}
	}
}
#endif
