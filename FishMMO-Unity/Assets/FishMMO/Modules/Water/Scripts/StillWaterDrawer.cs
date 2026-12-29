#if !UNITY_SERVER || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using FishMMO.Shared.Weather;

namespace FishMMO.Water
{
	/// <summary>
	/// Draws every body of <see cref="StillWater"/> that has a look: its surface, and the murk an eye under it sees through. It
	/// finds them by itself: nothing has to be placed in a scene.
	/// </summary>
	internal static class StillWaterDrawer
	{
		private static readonly int ColourId = Shader.PropertyToID("_StillColour"), SeeId = Shader.PropertyToID("_StillSee"), LevelId = Shader.PropertyToID("_StillLevel");

		private const string DepthKeyword = "_WATER_DEPTH";

		private sealed class Drawn
		{
			public Mesh Sheet;
			public MaterialPropertyBlock Block;
			public Material Inside;
		}

		private static readonly Dictionary<StillWater, Drawn> drawn = new Dictionary<StillWater, Drawn>();
		private static readonly List<StillWater> gone = new List<StillWater>();
		private static Mesh screen;
		private static bool hooked;

#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Hook()
		{
			if (!hooked)
			{
				hooked = true;
				RenderPipelineManager.beginCameraRendering += OnCamera;
			}
		}

		private static void OnCamera(ScriptableRenderContext context, Camera camera)
		{
			IReadOnlyList<StillWater> standing = StillWater.Standing;
			if (drawn.Count > 0)
			{
				Forget(standing);
			}
			if (standing.Count == 0 || camera.cameraType == CameraType.Preview)
			{
				return;
			}
			// Set here too: a dungeon has no lake or sea beside it whose renderer would.
			bool depth = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline && pipeline.supportsCameraDepthTexture;
			Vector3 eye = camera.transform.position;
			for (int i = 0; i < standing.Count; i++)
			{
				StillWater water = standing[i];
				if (!drawn.TryGetValue(water, out Drawn it))
				{
					drawn.Add(water, it = Make(water));
				}
				if (it.Sheet != null)
				{
					Deepen(water.Look, depth);
					Render(water.Look, it.Sheet, it.Block, camera, it.Sheet.bounds);
				}
				if (it.Inside != null && water.Holds(eye))
				{
					Deepen(it.Inside, depth);
					Render(it.Inside, Screen(), it.Block, camera, new Bounds(eye, Vector3.one * 10f));
				}
			}
		}

		/// <summary>Tells a material whether there is a depth texture to read how deep the water is from.</summary>
		private static void Deepen(Material material, bool depth)
		{
			if (material.IsKeywordEnabled(DepthKeyword) == depth)
			{
				return;
			}
			if (depth)
			{
				material.EnableKeyword(DepthKeyword);
			}
			else
			{
				material.DisableKeyword(DepthKeyword);
			}
		}

		private static void Render(Material material, Mesh mesh, MaterialPropertyBlock block, Camera camera, Bounds bounds)
		{
			var how = new RenderParams(material) { camera = camera, matProps = block, worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off };
			Graphics.RenderMesh(how, mesh, 0, Matrix4x4.identity);
		}

		private static Drawn Make(StillWater water)
		{
			var it = new Drawn { Block = new MaterialPropertyBlock() };
			Material look = water.Look;
			if (look == null)
			{
				return it;
			}
			it.Block.SetColor(ColourId, water.Fill.Colour);
			it.Block.SetFloat(SeeId, Mathf.Max(1f, water.Fill.SeeMetres));
			it.Block.SetFloat(LevelId, water.Surface);
			var corners = new List<Vector3>();
			var triangles = new List<int>();
			water.Sheet(corners, triangles);
			if (corners.Count > 0)
			{
				it.Sheet = new Mesh { name = "Still Water", hideFlags = HideFlags.HideAndDontSave, indexFormat = corners.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
				it.Sheet.SetVertices(corners);
				it.Sheet.SetTriangles(triangles, 0);
				it.Sheet.RecalculateBounds();
			}
			Shader inside = water.Dims ? look.shader.GetDependency("Inside") : null;
			if (inside != null)
			{
				it.Inside = new Material(inside) { name = "Still Water Inside", hideFlags = HideFlags.HideAndDontSave };
			}
			return it;
		}

		/// <summary>Frees what was made for water that stands no longer.</summary>
		private static void Forget(IReadOnlyList<StillWater> standing)
		{
			gone.Clear();
			foreach (StillWater water in drawn.Keys)
			{
				bool still = false;
				for (int i = 0; i < standing.Count && !still; i++)
				{
					still = ReferenceEquals(standing[i], water);
				}
				if (!still)
				{
					gone.Add(water);
				}
			}
			foreach (StillWater water in gone)
			{
				Drop(drawn[water].Sheet);
				Drop(drawn[water].Inside);
				drawn.Remove(water);
			}
		}

		private static void Drop(Object made)
		{
			if (made == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				Object.Destroy(made);
			}
			else
			{
				Object.DestroyImmediate(made);
			}
		}

		/// <summary>One triangle over the whole picture.</summary>
		private static Mesh Screen()
		{
			if (screen == null)
			{
				screen = new Mesh { name = "Still Water Screen", hideFlags = HideFlags.HideAndDontSave };
				screen.SetVertices(new[] { new Vector3(-1f, -1f, 0f), new Vector3(3f, -1f, 0f), new Vector3(-1f, 3f, 0f) });
				screen.SetTriangles(new[] { 0, 1, 2 }, 0);
			}
			return screen;
		}
	}
}
#endif
