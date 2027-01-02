using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishMMO.RenderScratch
{
	/// <summary>
	/// Photographs the character, creature, armour and held models' surfaces from the same places in daylight and by a torch, at
	/// the best quality: pictures in FISHMMO_SHOT_DIR, one sheet's worth for each look at them. FISHMMO_SHOT_ONLY names some.
	/// </summary>
	public static class ModelSurfaceShot
	{
		internal const string Models = "Assets/Prefabs/Client/Models/";
		private const int Width = 1000, Height = 1000;

		internal readonly struct View
		{
			public readonly string Name, Prefab, Armour;
			/// <summary>Where it looks, as shares of the model's box from its middle, and how much of the box's height it sees.</summary>
			public readonly Vector3 At;
			public readonly float Turn, Sees;
			public View(string name, string prefab, float turn, float sees, Vector3 at, string armour = null) { Name = name; Prefab = prefab; Turn = turn; Sees = sees; At = at; Armour = armour; }
		}

		internal static readonly View[] Views =
		{
			new View("human_male", "HumanoidMale/HumanoidMale", 25f, 1.05f, Vector3.zero),
			new View("human_male_torso", "HumanoidMale/HumanoidMale", 25f, 0.36f, new Vector3(0f, 0.22f, 0f)),
			new View("human_male_face", "HumanoidMale/HumanoidMale", 25f, 0.17f, new Vector3(0f, 0.43f, 0f)),
			new View("human_female", "HumanoidFemale/HumanoidFemale", 25f, 1.05f, Vector3.zero),
			new View("human_female_face", "HumanoidFemale/HumanoidFemale", 25f, 0.17f, new Vector3(0f, 0.43f, 0f)),
			new View("elf_face", "Races/Elf/ElfFemale", 25f, 0.17f, new Vector3(0f, 0.43f, 0f)),
			new View("orc", "Races/Orc/OrcMale", 25f, 1.05f, Vector3.zero),
			new View("orc_face", "Races/Orc/OrcMale", 25f, 0.17f, new Vector3(0f, 0.43f, 0f)),
			new View("cloth", "HumanoidMale/HumanoidMale", 25f, 1.05f, Vector3.zero, "Armor/Armor_Cloth_T1"),
			new View("cloth_torso", "HumanoidMale/HumanoidMale", 25f, 0.36f, new Vector3(0f, 0.22f, 0f), "Armor/Armor_Cloth_T1"),
			new View("horse", "Horse/Horse", 60f, 1.25f, Vector3.zero),
			new View("horse_close", "Horse/Horse", 60f, 0.45f, new Vector3(0f, 0.12f, 0.1f)),
			new View("horse_head", "Horse/Horse", 60f, 0.4f, new Vector3(0f, 0.3f, 0.38f)),
			new View("dragon", "Dragon/Dragon", 50f, 1.2f, Vector3.zero),
			new View("dragon_head", "Dragon/Dragon", 50f, 0.35f, new Vector3(0f, 0.2f, 0.38f)),
			new View("cow", "Cow/Cow", 60f, 1.2f, Vector3.zero),
			new View("llama", "Llama/Llama", 60f, 1.1f, Vector3.zero),
			new View("frog", "Giant Frog/Giant Frog", 45f, 1.3f, Vector3.zero),
			new View("boar", "Boar/Boar", 50f, 1.2f, Vector3.zero),
			new View("boar_close", "Boar/Boar", 50f, 0.5f, new Vector3(0f, 0.1f, 0.25f)),
			new View("sword", "Held/Test Sword/Sword_OneHanded_T1", 70f, 1.05f, Vector3.zero),
			new View("shield", "Held/Test Shield/Shield_Round_T1", 25f, 1.1f, Vector3.zero),
			new View("torch", "Held/Torch/Torch", 25f, 1.05f, Vector3.zero),
		};

		public static void Run()
		{
			int problems = 0;
			try
			{
				string dir = Environment.GetEnvironmentVariable("FISHMMO_SHOT_DIR") ?? "Temp";
				string only = Environment.GetEnvironmentVariable("FISHMMO_SHOT_ONLY");
				Directory.CreateDirectory(dir);
				QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "High Fidelity"), true);
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				Light sun = Stage(out Light torch, out Camera camera);
				foreach (View view in Views)
				{
					if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(view.Name)) { continue; }
					var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + view.Prefab + ".prefab");
					if (prefab == null) { Debug.LogError("[Surfaces] no " + view.Prefab); problems++; continue; }
					GameObject model = UnityEngine.Object.Instantiate(prefab);
					Dress(model, view.Armour);
					Bounds box = Box(model);
					model.transform.position -= new Vector3(box.center.x, box.min.y, box.center.z);
					box = Box(model);
					Aim(camera, torch, box, view);
					foreach (bool day in new[] { true, false })
					{
						Lit(sun, torch, camera, day);
						Shoot(camera, Path.Combine(dir, $"{view.Name}_{(day ? "day" : "torch")}.png"));
					}
					UnityEngine.Object.DestroyImmediate(model);
				}
			}
			catch (Exception e) { Debug.LogException(e); problems++; }
			Debug.Log($"[Surfaces] done, {problems} problem(s).");
			EditorApplication.Exit(problems == 0 ? 0 : 1);
		}

		internal static void Dress(GameObject model, string armour)
		{
			if (armour == null) { return; }
			string folder = Models + armour;
			foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
			{
				GameObject piece = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)), model.transform);
				foreach (SkinnedMeshRenderer worn in piece.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { SkeletonBinder.BindMeshKeepParent(worn, model.transform); }
			}
		}

		internal static Bounds Box(GameObject model)
		{
			Bounds box = default;
			bool any = false;
			foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
			{
				if (part is ParticleSystemRenderer) { continue; }
				if (part is SkinnedMeshRenderer skin) { skin.updateWhenOffscreen = true; }
				if (any) { box.Encapsulate(part.bounds); } else { box = part.bounds; any = true; }
			}
			return box;
		}

		internal static void Aim(Camera camera, Light torch, Bounds box, View view)
		{
			Vector3 at = box.center + Vector3.Scale(box.size, view.At);
			float sees = box.size.y * view.Sees;
			if (view.Sees >= 1f) { sees = Mathf.Max(sees, Mathf.Max(box.size.x, box.size.z) * 0.95f); }
			Vector3 way = Quaternion.Euler(-8f, view.Turn, 0f) * Vector3.forward;
			float far = sees * 0.5f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
			camera.transform.position = at + way * (far + (view.Sees >= 1f ? box.extents.z * 0.5f : 0f));
			camera.transform.LookAt(at);
			torch.transform.position = at + camera.transform.right * sees * 0.55f + Vector3.up * sees * 0.45f + way * sees * 0.55f;
			torch.range = sees * 6f;
			torch.intensity = 2.2f * sees * sees;
		}

		internal static Light Stage(out Light torch, out Camera camera)
		{
			GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
			ground.transform.localScale = Vector3.one * 40f;
			var earth = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			earth.SetColor("_BaseColor", new Color(0.3f, 0.29f, 0.22f));
			earth.SetFloat("_Smoothness", 0.05f);
			ground.GetComponent<MeshRenderer>().sharedMaterial = earth;
			var sky = new Material(Shader.Find("Skybox/Procedural"));
			sky.SetFloat("_Exposure", 1.1f);
			RenderSettings.skybox = sky;
			Light sun = new GameObject("Sun").AddComponent<Light>();
			sun.type = LightType.Directional;
			sun.color = new Color(1f, 0.95f, 0.87f);
			sun.shadows = LightShadows.Soft;
			sun.transform.rotation = Quaternion.Euler(36f, 165f, 0f);
			RenderSettings.sun = sun;
			RenderSettings.fog = false;
			torch = new GameObject("Torch").AddComponent<Light>();
			torch.type = LightType.Point;
			torch.color = new Color(1f, 0.62f, 0.28f);
			torch.shadows = LightShadows.Soft;
			camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
			camera.fieldOfView = 26f;
			camera.nearClipPlane = 0.02f;
			camera.farClipPlane = 400f;
			return sun;
		}

		internal static void Lit(Light sun, Light torch, Camera camera, bool day)
		{
			sun.enabled = day;
			sun.intensity = 1.4f;
			torch.enabled = !day;
			camera.clearFlags = day ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
			camera.backgroundColor = new Color(0.01f, 0.011f, 0.014f);
			RenderSettings.ambientMode = day ? AmbientMode.Skybox : AmbientMode.Flat;
			RenderSettings.ambientLight = new Color(0.035f, 0.035f, 0.045f);
			RenderSettings.ambientIntensity = 1f;
			RenderSettings.reflectionIntensity = day ? 1f : 0.05f;
			DynamicGI.UpdateEnvironment();
		}

		internal static void Shoot(Camera camera, string path)
		{
			var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
			camera.targetTexture = target;
			for (int i = 0; i < 3; i++) { camera.Render(); }
			RenderTexture.active = target;
			var copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
			copy.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
			File.WriteAllBytes(path, copy.EncodeToPNG());
			RenderTexture.active = null;
			camera.targetTexture = null;
			UnityEngine.Object.DestroyImmediate(copy);
			target.Release();
			UnityEngine.Object.DestroyImmediate(target);
		}
	}
}
