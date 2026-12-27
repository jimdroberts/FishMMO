using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FishMMO.Client;
using FishMMO.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishMMO.RenderScratch
{
	/// <summary>NPC prefabs of several races side by side, sized as a spawn sizes them, with their colliders: pictures in FISHMMO_SHOT_DIR.</summary>
	public static class NpcHeightsShot
	{
		private const string Armed = "FishMMO.NpcHeightsShot";

		public static void Run()
		{
			EditorSceneManager.OpenScene("Assets/Scenes/WorldScene/Moron/LoginBackdrop.unity", OpenSceneMode.Single);
			var camera = new GameObject("Shot Camera") { tag = "MainCamera" };
			camera.AddComponent<Camera>().fieldOfView = 40f;
			camera.GetComponent<Camera>().farClipPlane = 3000f;
			SessionState.SetBool(Armed, true);
			EditorApplication.EnterPlaymode();
		}

		[InitializeOnLoadMethod]
		private static void OnLoad()
		{
			EditorApplication.playModeStateChanged += state =>
			{
				if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Armed, false))
				{
					SessionState.SetBool(Armed, false);
					new GameObject("NPC heights shot").AddComponent<NpcHeightsShotPump>();
				}
			};
		}
	}

	public sealed class NpcHeightsShotPump : MonoBehaviour
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
		private static readonly string[] Row =
		{
			"Goblin/a goblin raider", "Hill Goblin/a hill goblin guard", "Human/a human guard", "Elf/an elf guard", "Orc/an orc guard",
			"Hobgoblin/a hobgoblin raider", "Beastman/a beastman guard", "Treefolk/a treefolk raider", "Forest Giant/a forest giant raider", "Frost Giant/a frost giant guard",
		};
		private readonly List<GameObject> capsules = new List<GameObject>();
		private readonly List<GameObject> labels = new List<GameObject>();

		private IEnumerator Start()
		{
			string dir = Environment.GetEnvironmentVariable("FISHMMO_SHOT_DIR") ?? "Temp";
			var picture = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
			Camera view = Camera.main;
			view.targetTexture = picture;
			Cache<Shared.Celestial.SolarSystemProfile>((a, n) => a.AddToCache(n));
			Cache<Shared.Atlas.WorldAtlas>((a, n) => a.AddToCache(n));
			Cache<Shared.Atlas.WorldAtlasScene>((a, n) => a.AddToCache(n));
			Cache<EquippableItemTemplate>((a, n) => a.AddToCache(n));
			Cache<RaceTemplate>((a, n) => a.AddToCache(n));
			WeatherPresentation.Ensure().TargetCamera = view;
			SkySystem.EnablePostProcessing(view);
			SceneContentLoads.Covered = true;
			float began = Time.realtimeSinceStartup;
			while (Time.realtimeSinceStartup - began < 5f || (SceneContentLoads.Busy && Time.realtimeSinceStartup - began < 60f)) { yield return null; }
			SceneContentLoads.Covered = false;
			WorldDayNightCycle.PreviewLocalTime01 = 0.45;
			LoginBackdrop.Current.ApplyView();
			LoginBackdrop.Current.Cinematic = null;

			Transform stand = CharacterSelectPreview.Current.transform;
			Vector3 right = -stand.right, forward = stand.forward;
			float at = 0f;
			var spots = new List<(NPC Npc, float At)>();
			foreach (string name in Row)
			{
				var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Shared/Entity/NPCs/Generated/{name}.prefab");
				GameObject host = Instantiate(prefab);
				host.name = prefab.name;
				var npc = host.GetComponent<NPC>();
				float before = host.GetComponent<CapsuleCollider>().height;
				typeof(NPC).GetMethod("SizeBody", Hidden).Invoke(npc, null);
				float half = 0.45f * npc.RaceTemplate.BodyHeight / 1.8f + 0.25f;
				at += half;
				spots.Add((npc, at));
				at += half;
				int models = npc.RaceTemplate.GetModelCount(CharacterGender.Male);
				CharacterModel worn = npc.MeshRoot.GetComponentInChildren<CharacterModel>();
				if (models > 0) { npc.InstantiateRaceModelFromIndex(npc.RaceTemplate, 0, CharacterGender.Male); }
				else
				{
					typeof(NPC).GetMethod("ShapeModel", Hidden).Invoke(npc, new object[] { worn });
					typeof(BaseCharacter).GetMethod("NotifyModelReady", Hidden | BindingFlags.Public).Invoke(npc, null);
				}
				var capsule = host.GetComponent<CapsuleCollider>();
				Debug.Log($"[Heights] {name}: collider {before:0.00} -> {capsule.height:0.00} m, radius {capsule.radius:0.00}, race {npc.RaceTemplate.BodyHeight:0.00}, own models {models}");
			}
			foreach ((NPC npc, float where) in spots)
			{
				Vector3 p = stand.position + right * (where - at * 0.5f) + forward * 1.5f;
				if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit ground, 10f, LayerMask.GetMask("Default", "Ground"))) { p.y = ground.point.y; }
				npc.transform.SetPositionAndRotation(p, Quaternion.LookRotation(forward));
				Physics.SyncTransforms();
			}
			for (int i = 0; i < 40; i++) { yield return null; }
			foreach ((NPC npc, float _) in spots) { AtEase(npc.gameObject); }
			for (int i = 0; i < 30; i++) { yield return null; }
			foreach ((NPC npc, float _) in spots)
			{
				float tall = 0f;
				foreach (SkinnedMeshRenderer skin in npc.GetComponentsInChildren<SkinnedMeshRenderer>())
				{
					var baked = new Mesh();
					skin.BakeMesh(baked, true);
					foreach (Vector3 v in baked.vertices) { tall = Mathf.Max(tall, skin.transform.TransformPoint(v).y - npc.transform.position.y); }
					Destroy(baked);
				}
				Debug.Log($"[Heights] {npc.name}: drawn {tall:0.00} m");
				var capsule = npc.GetComponent<CapsuleCollider>();
				Outline(npc.transform, capsule);
				var label = new GameObject("Label", typeof(TextMesh));
				var text = label.GetComponent<TextMesh>();
				text.text = $"{npc.RaceTemplate.name}\n{npc.RaceTemplate.BodyHeight:0.00} m";
				text.anchor = TextAnchor.LowerCenter;
				text.alignment = TextAlignment.Center;
				text.fontSize = 60;
				text.characterSize = 0.035f;
				label.transform.position = npc.transform.position + Vector3.up * (capsule.height + 0.12f);
				label.transform.rotation = Quaternion.LookRotation(-forward);
				labels.Add(label);
			}
			view.fieldOfView = 58f;
			view.transform.position = stand.position + forward * 11.5f + Vector3.up * 2.2f;
			view.transform.LookAt(stand.position + Vector3.up * 2.6f);
			foreach (string shot in new[] { "npc_heights", "npc_colliders" })
			{
				foreach (GameObject capsule in capsules) { capsule.SetActive(shot == "npc_colliders"); }
				yield return Take(Path.Combine(dir, shot + ".jpg"), picture);
			}
			foreach (GameObject capsule in capsules) { capsule.SetActive(false); }
			// The small ones and the people, nearer.
			Vector3 middle = (spots[0].Npc.transform.position + spots[6].Npc.transform.position) * 0.5f;
			view.transform.position = middle + forward * 6f + Vector3.up * 1.6f;
			view.transform.LookAt(middle + Vector3.up * 1.15f);
			yield return Take(Path.Combine(dir, "npc_people.jpg"), picture);
			foreach ((NPC npc, float _) in spots) { Destroy(npc.gameObject); }
			foreach (GameObject label in labels) { Destroy(label); }
			// What a spawner's seeds make of one prefab.
			foreach (string name in new[] { "Human/a human guard", "Orc/an orc guard", "Elf/an elf guard" })
			{
				var crowd = new List<GameObject>();
				for (int i = 0; i < 10; i++)
				{
					GameObject host = Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Shared/Entity/NPCs/Generated/{name}.prefab"));
					crowd.Add(host);
					var npc = host.GetComponent<NPC>();
					typeof(NPC).GetField("npcSeed", Hidden).SetValue(npc, 7919 * (i + 3));
					typeof(NPC).GetMethod("SizeBody", Hidden).Invoke(npc, null);
					npc.InstantiateRaceModelFromIndex(npc.RaceTemplate, 0, i % 2 == 0 ? CharacterGender.Male : CharacterGender.Female);
					Vector3 p = stand.position + right * (i - 4.5f) * 1.1f + forward * 1.5f;
					if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit ground, 10f, LayerMask.GetMask("Default", "Ground"))) { p.y = ground.point.y; }
					npc.transform.SetPositionAndRotation(p, Quaternion.LookRotation(forward));
					Debug.Log($"[Heights] {host.name} {i}: {host.GetComponent<CapsuleCollider>().height:0.00} m");
				}
				for (int i = 0; i < 40; i++) { yield return null; }
				foreach (GameObject host in crowd) { AtEase(host); }
				for (int i = 0; i < 30; i++) { yield return null; }
				view.transform.position = stand.position + forward * 7.5f + Vector3.up * 1.5f;
				view.transform.LookAt(stand.position + Vector3.up * 1.0f);
				yield return Take(Path.Combine(dir, $"npc_crowd_{name.Split('/')[0]}.jpg"), picture);
				foreach (GameObject host in crowd) { Destroy(host); }
				yield return null;
			}
			EditorApplication.Exit(0);
		}

		// Nothing drives an NPC no server spawned: it stands idle by its own clip.
		private static void AtEase(GameObject host)
		{
			foreach (MonoBehaviour part in host.GetComponentsInChildren<MonoBehaviour>()) { if (part != null) { part.enabled = false; } }
			CharacterModel model = host.GetComponentInChildren<CharacterModel>();
			UnityEngine.Playables.AnimationPlayableUtilities.PlayClip(model.GetComponent<Animator>(), model.Animations.Idle, out UnityEngine.Playables.PlayableGraph _);
		}

		private void Outline(Transform on, CapsuleCollider capsule)
		{
			var points = new List<Vector3>();
			float r = capsule.radius, low = r, high = capsule.height - r;
			for (int i = 0; i <= 16; i++) { float a = Mathf.PI * i / 16f; points.Add(new Vector3(Mathf.Cos(a) * r, high + Mathf.Sin(a) * r, 0f)); }
			for (int i = 0; i <= 16; i++) { float a = Mathf.PI + Mathf.PI * i / 16f; points.Add(new Vector3(Mathf.Cos(a) * r, low + Mathf.Sin(a) * r, 0f)); }
			var line = new GameObject("Collider").AddComponent<LineRenderer>();
			line.transform.SetParent(on, false);
			line.transform.localPosition = new Vector3(0f, 0f, r);
			line.useWorldSpace = false;
			line.loop = true;
			line.widthMultiplier = 0.03f;
			line.positionCount = points.Count;
			line.SetPositions(points.ToArray());
			line.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.cyan };
			capsules.Add(line.gameObject);
		}

		private static void Cache<T>(Action<T, string> add) where T : ScriptableObject
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
			{
				var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null) { add(asset, asset.name); }
			}
		}

		private static IEnumerator Take(string path, RenderTexture picture)
		{
			for (int i = 0; i < 8; i++) { yield return null; Camera.main.Render(); }
			var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, false);
			RenderTexture.active = picture;
			copy.ReadPixels(new Rect(0f, 0f, picture.width, picture.height), 0, 0);
			RenderTexture.active = null;
			File.WriteAllBytes(path, copy.EncodeToJPG(92));
			Destroy(copy);
		}
	}
}
