using System.Collections.Generic;
using FishMMO.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.Client
{
	/// <summary>
	/// The see-through house at the pointer: what a structure would look like where it is about to be put, in one colour that
	/// says whether it may stand there.
	/// </summary>
	/// <remarks>
	/// <para>Drawn from the meshes of the structure's own prefab. The prefab is stood up once, out of sight and with nothing
	/// solid, until it has its look (a modular building makes it over several frames), and then switched off: its lamps, fires
	/// and doors never come to life, and the meshes stay as long as it does.</para>
	///
	/// <para>On the ground under it lies its footprint with an arrow at the front, which is there from the first frame and
	/// tells the turn of a house that looks the same from two sides.</para>
	/// </remarks>
	public sealed class HousingGhost
	{
		/// <summary>How far below the plot the prefab waits for its look, in metres.</summary>
		private const float OutOfSight = 500f;

		/// <summary>How high above the ground the footprint is drawn, in metres.</summary>
		private const float PlateLift = 0.06f;

		private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

		private readonly Material material;
		private readonly GameObject root;
		private readonly Mesh plateMesh;
		private readonly Transform model;
		private GameObject source;

		/// <summary>The structure it shows, or null.</summary>
		public PlotStructureTemplate Template { get; private set; }

		/// <summary>True once the house itself is drawn, and not its footprint alone.</summary>
		public bool HasLook { get; private set; }

		/// <summary>True while it is drawn.</summary>
		public bool Visible => root != null && root.activeSelf;

		/// <param name="ghostMaterial">A see-through material; copied, so its colour can change.</param>
		public HousingGhost(Material ghostMaterial)
		{
			material = ghostMaterial != null ? new Material(ghostMaterial) { hideFlags = HideFlags.DontSave } : null;
			root = new GameObject("Housing Ghost") { hideFlags = HideFlags.DontSave };
			root.SetActive(false);
			model = new GameObject("Model") { hideFlags = HideFlags.DontSave }.transform;
			model.SetParent(root.transform, false);
			plateMesh = new Mesh { name = "Housing Ghost Footprint", hideFlags = HideFlags.DontSave };
			Draw(root.transform, "Footprint", plateMesh, 1);
		}

		/// <summary>Shows another structure, or none.</summary>
		/// <param name="template">The structure.</param>
		/// <param name="plot">The plot it is for: the prefab waits in that plot's scene.</param>
		public void SetTemplate(PlotStructureTemplate template, PlotFoundation plot)
		{
			if (Template == template)
			{
				return;
			}
			Template = template;
			DropLook();
			if (template == null || plot == null)
			{
				Hide();
				return;
			}
			DrawPlate(template.SafeFootprint);
			if (template.Prefab == null)
			{
				return;
			}
			source = Object.Instantiate(template.Prefab, plot.transform.position + (Vector3.down * OutOfSight), Quaternion.identity,
				new InstantiateParameters { scene = plot.gameObject.scene });
			source.name = "Housing Ghost Source";
			source.hideFlags = HideFlags.DontSave;
			foreach (Collider solid in source.GetComponentsInChildren<Collider>(true))
			{
				solid.enabled = false;
			}
		}

		/// <summary>Puts it somewhere, in the colour of a yes or a no.</summary>
		public void Place(Vector3 position, float yaw, bool allowed)
		{
			if (Template == null || root == null)
			{
				return;
			}
			TakeLook();
			root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
			if (material != null)
			{
				material.SetColor(BaseColor, allowed ? new Color(0.35f, 0.95f, 0.45f, 0.42f) : new Color(1f, 0.3f, 0.25f, 0.42f));
			}
			if (!root.activeSelf)
			{
				root.SetActive(true);
			}
		}

		/// <summary>Stops drawing it. It keeps its structure.</summary>
		public void Hide()
		{
			if (root != null && root.activeSelf)
			{
				root.SetActive(false);
			}
		}

		/// <summary>Frees everything it made.</summary>
		public void Dispose()
		{
			DropLook();
			Template = null;
			Destroy(root);
			Destroy(plateMesh);
			Destroy(material);
		}

		/// <summary>Copies the prefab's meshes once it has them, and switches it off.</summary>
		private void TakeLook()
		{
			if (HasLook || source == null)
			{
				return;
			}
			var renderers = new List<MeshRenderer>();
			source.GetComponentsInChildren(false, renderers);
			if (renderers.Count == 0)
			{
				return;
			}

			// Of a building with several levels of detail only the finest is wanted; all of them at once would lie in each other.
			var coarse = new HashSet<Renderer>();
			foreach (LODGroup group in source.GetComponentsInChildren<LODGroup>(false))
			{
				LOD[] levels = group.GetLODs();
				for (int i = 1; i < levels.Length; i++)
				{
					coarse.UnionWith(levels[i].renderers);
				}
				if (levels.Length > 0)
				{
					coarse.ExceptWith(levels[0].renderers);
				}
			}

			Matrix4x4 toSource = source.transform.worldToLocalMatrix;
			foreach (MeshRenderer renderer in renderers)
			{
				if (!renderer.enabled || coarse.Contains(renderer) || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
				{
					continue;
				}
				Transform copy = Draw(model, renderer.name, filter.sharedMesh, filter.sharedMesh.subMeshCount);
				Matrix4x4 place = toSource * renderer.transform.localToWorldMatrix;
				copy.localPosition = place.GetColumn(3);
				copy.localRotation = place.rotation;
				copy.localScale = place.lossyScale;
			}
			model.localRotation = Template.Prefab.transform.localRotation;
			source.SetActive(false);
			HasLook = true;
		}

		private void DropLook()
		{
			HasLook = false;
			for (int i = model != null ? model.childCount - 1 : -1; i >= 0; i--)
			{
				Destroy(model.GetChild(i).gameObject);
			}
			Destroy(source);
			source = null;
		}

		private Transform Draw(Transform parent, string name, Mesh mesh, int parts)
		{
			// Ignore Raycast: nothing that looks under the pointer finds it, though it has nothing solid to find.
			var host = new GameObject(name) { layer = 2, hideFlags = HideFlags.DontSave };
			host.transform.SetParent(parent, false);
			host.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = host.AddComponent<MeshRenderer>();
			var materials = new Material[Mathf.Max(1, parts)];
			for (int i = 0; i < materials.Length; i++)
			{
				materials[i] = material;
			}
			renderer.sharedMaterials = materials;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
			renderer.lightProbeUsage = LightProbeUsage.Off;
			renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
			return host.transform;
		}

		/// <summary>The footprint, and an arrow out of its front (+z).</summary>
		private void DrawPlate(Vector2 footprint)
		{
			float x = footprint.x * 0.5f, z = footprint.y * 0.5f, arrow = Mathf.Min(1.5f, x);
			plateMesh.Clear();
			plateMesh.vertices = new[]
			{
				new Vector3(-x, PlateLift, -z), new Vector3(-x, PlateLift, z), new Vector3(x, PlateLift, z), new Vector3(x, PlateLift, -z),
				new Vector3(-arrow, PlateLift, z + 0.2f), new Vector3(0f, PlateLift, z + 0.2f + arrow), new Vector3(arrow, PlateLift, z + 0.2f),
			};
			plateMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 };
			plateMesh.RecalculateNormals();
			plateMesh.RecalculateBounds();
		}

		private static void Destroy(Object thing)
		{
			if (thing == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				Object.Destroy(thing);
			}
			else
			{
				Object.DestroyImmediate(thing);
			}
		}
	}
}
