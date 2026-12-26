#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using FishMMO.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;

namespace FishMMO.RenderScratch
{
	/// <summary>
	/// Throwaway harness: photographs every animal drawn as a rigged model in each thing it does, posed and tinted by the
	/// game's own <see cref="WildlifeFigure"/>, and all of them side by side with a person for size.
	/// </summary>
	/// <remarks>
	/// Output: <c>&lt;checkout&gt;/WorldRenders/Wildlife/</c>. Batch: <c>FishMMO.RenderScratch.WildlifeRenderProbe.Run</c>.
	/// </remarks>
	public static class WildlifeRenderProbe
	{
		private static readonly string OutputDirectory = ProbeOutput.Path("WorldRenders", "Wildlife");
		private const string TemplateFolder = "Assets/FishMMO/Modules/Wildlife/Templates/Wildlife";
		private const string PersonPrefab = "Assets/Prefabs/Client/Models/HumanoidMale/HumanoidMale.prefab";
		private const int Width = 1000;
		private const int Height = 750;
		private const float Dt = 1f / 30f;
		private static readonly StringBuilder Report = new StringBuilder();

		/// <summary>Builds the models first, so a change to one is seen in one launch.</summary>
		public static void BuildAndRun()
		{
			Report.AppendLine(string.Join("\n", WildlifeBuilder.BuildModels()));
			Run();
		}

		public static void Run()
		{
			try
			{
				Directory.CreateDirectory(OutputDirectory);
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				Camera camera = Stage();
				var animals = new List<WildlifeTemplate>();
				foreach (string guid in AssetDatabase.FindAssets("t:WildlifeTemplate", new[] { TemplateFolder }))
				{
					var template = AssetDatabase.LoadAssetAtPath<WildlifeTemplate>(AssetDatabase.GUIDToAssetPath(guid));
					if (template != null && template.HasModel)
					{
						animals.Add(template);
					}
				}
				foreach (WildlifeTemplate animal in animals)
				{
					Shoot(camera, animal, "stand", 0f, 1f);
					Shoot(camera, animal, "forage", 0f, 10f);
					Shoot(camera, animal, "walk", 1.2f, 2.3f);
					Shoot(camera, animal, "trot", 3.2f, 2.2f);
					Shoot(camera, animal, "gallop", 7f, 2.1f);
					Shoot(camera, animal, "attack", 0f, 1f, strike: 0.35f);
					Shoot(camera, animal, "death", 0f, 1f, dead: 4f);
				}
				LineUp(camera, animals);
				Finish(animals.Count > 0 ? 0 : 2);
			}
			catch (Exception e)
			{
				Report.AppendLine("FAIL: " + e);
				Finish(1);
			}
		}

		private static WildlifeFigure Make(WildlifeTemplate animal, Transform root)
		{
			WildlifeFigure figure = WildlifeFigure.Create(animal.Model.editorAsset as GameObject, root, 0f, animal.ModelScale, animal.ModelTint);
			figure.GameObject.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
			foreach (SkinnedMeshRenderer skin in figure.GameObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				skin.updateWhenOffscreen = true;
			}
			return figure;
		}

		private static void Play(WildlifeFigure figure, float seconds, float speed, float dead = -1f)
		{
			var graph = (PlayableGraph)typeof(WildlifeFigure).GetField("graph", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(figure);
			for (float t = 0f; t < seconds; t += Dt)
			{
				figure.Animate(speed, 0f, dead < 0f ? -1f : t, Dt);
				graph.Evaluate(Dt);
				figure.Stand(figure.GameObject.scene.GetPhysicsScene(), ~0, Dt);
				figure.Appear(1f);
			}
		}

		private static void Shoot(Camera camera, WildlifeTemplate animal, string name, float speed, float seconds, float strike = -1f, float dead = -1f)
		{
			var root = new GameObject(animal.name);
			WildlifeFigure figure = Make(animal, root.transform);
			Play(figure, seconds, speed);
			if (strike >= 0f)
			{
				figure.Strike();
				Play(figure, strike, speed);
			}
			if (dead >= 0f)
			{
				Play(figure, dead, 0f, dead);
			}
			Bounds bounds = Measure(figure);
			Look(camera, bounds, new Vector3(-0.82f, 0.25f, 0.55f), 0.95f);
			Save(camera, $"{animal.name.Replace(' ', '_')}_{name}");
			Report.AppendLine($"{animal.name,-10} {name,-8} pose {figure.Pose,-8} size {bounds.size.x:0.00} x {bounds.size.y:0.00} x {bounds.size.z:0.00} m, lowest {bounds.min.y:+0.000;-0.000} m");
			figure.Dispose();
			UnityEngine.Object.DestroyImmediate(root);
		}

		/// <summary>All of them standing side on, and a person beside them.</summary>
		private static void LineUp(Camera camera, List<WildlifeTemplate> animals)
		{
			var bounds = new Bounds();
			float z = 0f;
			foreach (WildlifeTemplate animal in animals)
			{
				var root = new GameObject(animal.name);
				WildlifeFigure figure = Make(animal, root.transform);
				Play(figure, 1f, 0f);
				float length = Measure(figure).size.z;
				root.transform.position = new Vector3(0f, 0f, z + length * 0.5f);
				z += length + 0.4f;
				Bounds made = Measure(figure);
				if (bounds.size == Vector3.zero)
				{
					bounds = made;
				}
				bounds.Encapsulate(made);
			}
			GameObject person = AssetDatabase.LoadAssetAtPath<GameObject>(PersonPrefab);
			if (person != null)
			{
				person = UnityEngine.Object.Instantiate(person, new Vector3(0f, 0f, z + 0.5f), Quaternion.Euler(0f, -90f, 0f));
				foreach (Renderer renderer in person.GetComponentsInChildren<Renderer>())
				{
					bounds.Encapsulate(renderer.bounds);
				}
			}
			Look(camera, bounds, new Vector3(-1f, 0.12f, 0f), 0.8f);
			Save(camera, "line_up");
		}

		private static Bounds Measure(WildlifeFigure figure)
		{
			SkinnedMeshRenderer skin = figure.GameObject.GetComponentInChildren<SkinnedMeshRenderer>();
			var mesh = new Mesh();
			skin.BakeMesh(mesh, true);
			Vector3[] vertices = mesh.vertices;
			var bounds = new Bounds(skin.transform.TransformPoint(vertices[0]), Vector3.zero);
			foreach (Vector3 v in vertices)
			{
				bounds.Encapsulate(skin.transform.TransformPoint(v));
			}
			UnityEngine.Object.DestroyImmediate(mesh);
			return bounds;
		}

		private static void Look(Camera camera, Bounds bounds, Vector3 from, float near)
		{
			camera.transform.position = bounds.center + from.normalized * (bounds.extents.magnitude / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * near);
			camera.transform.LookAt(bounds.center);
		}

		private static Camera Stage()
		{
			GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
			ground.transform.localScale = new Vector3(40f, 1f, 40f);
			var grass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			grass.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.44f));
			grass.SetFloat("_Smoothness", 0.1f);
			ground.GetComponent<MeshRenderer>().sharedMaterial = grass;

			Light sun = new GameObject("Sun").AddComponent<Light>();
			sun.type = LightType.Directional;
			sun.intensity = 1.25f;
			sun.color = new Color(1f, 0.95f, 0.86f);
			sun.shadows = LightShadows.Soft;
			sun.transform.rotation = Quaternion.Euler(38f, 150f, 0f);
			RenderSettings.sun = sun;
			RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
			RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
			RenderSettings.ambientEquatorColor = new Color(0.5f, 0.54f, 0.5f);
			RenderSettings.ambientGroundColor = new Color(0.28f, 0.3f, 0.22f);
			RenderSettings.fog = false;
			DynamicGI.UpdateEnvironment();

			Camera camera = new GameObject("Camera").AddComponent<Camera>();
			camera.clearFlags = CameraClearFlags.SolidColor;
			camera.backgroundColor = new Color(0.63f, 0.76f, 0.9f);
			camera.fieldOfView = 30f;
			camera.nearClipPlane = 0.05f;
			camera.farClipPlane = 500f;
			return camera;
		}

		private static void Save(Camera camera, string name)
		{
			var texture = new RenderTexture(Width, Height, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 8 };
			camera.targetTexture = texture;
			camera.Render();
			camera.Render();
			var readable = new Texture2D(Width, Height, TextureFormat.RGB24, false);
			RenderTexture active = RenderTexture.active;
			RenderTexture.active = texture;
			readable.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
			readable.Apply();
			RenderTexture.active = active;
			camera.targetTexture = null;
			File.WriteAllBytes(Path.Combine(OutputDirectory, name + ".png"), readable.EncodeToPNG());
			UnityEngine.Object.DestroyImmediate(readable);
			texture.Release();
			UnityEngine.Object.DestroyImmediate(texture);
		}

		private static void Finish(int code)
		{
			Debug.Log("[WildlifeRenderProbe]\n" + Report);
			File.WriteAllText(Path.Combine(OutputDirectory, "report.txt"), Report.ToString());
			EditorApplication.Exit(code);
		}
	}
}
#endif
