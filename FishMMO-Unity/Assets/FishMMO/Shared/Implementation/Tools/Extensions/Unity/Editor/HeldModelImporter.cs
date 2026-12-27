#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace FishMMO.Shared
{
	/// <summary>
	/// Turns models of things held in a hand (weapons, shields, torches) into what their items show: imports each, makes its
	/// material and prefab, registers them and connects them to the item. And puts a torch and a sword on the guards.
	/// </summary>
	/// <remarks>
	/// <para><b>A new one.</b> Make a folder under <see cref="Folder"/> named exactly as the item, and put in it:</para>
	/// <code>
	/// &lt;Item&gt;/&lt;Model&gt;.fbx               one mesh, in metres
	/// &lt;Item&gt;/&lt;Model&gt;_BaseColor.jpg     the picture it is drawn with
	/// &lt;Item&gt;/&lt;Model&gt;.png               its icon; left out, the item keeps the one it has
	/// </code>
	/// <para>
	/// The model's origin is the middle of its grip; in Unity its up (+Y) goes past the thumb (a blade, a flame) and its
	/// forward (+Z) past the knuckles (<see cref="HandGrip"/>). A shield's face looks forward. Then run this from the
	/// dashboard. Safe to run again: what exists is updated in place, and an item keeps everything but its model.
	/// </para>
	/// </remarks>
	public static class HeldModelImporter
	{
		/// <summary>Where the models' folders are.</summary>
		public const string Folder = "Assets/Prefabs/Client/Models/Held";
		/// <summary>What the guards hold in the dark, and in a fight.</summary>
		public const string GuardLight = "Torch", GuardWeapon = "Test Sword";
		private const string GuardsFolder = "Assets/Prefabs/Shared/Entity/NPCs";

		private static int errors;

		[DashboardTool(DashboardToolAttribute.Maintenance, "Import Held Models", Section = "Characters", Order = 3, Tooltip = "Imports every weapon, shield and torch model under Assets/Prefabs/Client/Models/Held and connects each to the item its folder is named after.")]
		public static void Run()
		{
			errors = 0;
			if (!AssetDatabase.IsValidFolder(Folder))
			{
				Error($"there is no {Folder}.");
				return;
			}
			foreach (string folder in AssetDatabase.GetSubFolders(Folder))
			{
				Import(folder);
			}
			AssetDatabase.SaveAssets();
			Log(errors == 0 ? "done." : $"done with {errors} error(s).");
		}

		[DashboardTool(DashboardToolAttribute.Maintenance, "Equip Guards", Section = "Characters", Order = 4, Tooltip = "Gives every guard (each NPC prefab whose name ends in \"guard\") a torch for the dark and a sword for a fight.")]
		public static void EquipGuards()
		{
			errors = 0;
			var light = Item(GuardLight) as LightSourceTemplate;
			EquippableItemTemplate weapon = Item(GuardWeapon);
			if (light == null || weapon == null)
			{
				Error($"there is no '{(light == null ? GuardLight : GuardWeapon)}' to give them.");
				return;
			}
			int count = 0;
			foreach (string path in GuardPaths())
			{
				GameObject root = PrefabUtility.LoadPrefabContents(path);
				try
				{
					if (!root.TryGetComponent(out GuardGear gear))
					{
						gear = root.AddComponent<GuardGear>();
					}
					gear.Light = light;
					gear.Weapon = weapon;
					PrefabUtility.SaveAsPrefabAsset(root, path);
					count++;
				}
				finally
				{
					PrefabUtility.UnloadPrefabContents(root);
				}
			}
			Log($"{count} guards carry '{light.name}' and '{weapon.name}'.");
		}

		/// <summary>Every guard's prefab.</summary>
		public static IEnumerable<string> GuardPaths()
		{
			return AssetDatabase.FindAssets("t:Prefab", new[] { GuardsFolder })
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => Path.GetFileNameWithoutExtension(path).EndsWith("guard", System.StringComparison.OrdinalIgnoreCase));
		}

		private static void Log(string message) => Debug.Log("[Held models] " + message);

		private static void Error(string message)
		{
			errors++;
			Debug.LogError("[Held models] " + message);
		}

		private static EquippableItemTemplate Item(string name)
		{
			return AssetDatabase.FindAssets($"t:{nameof(EquippableItemTemplate)}")
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => Path.GetFileNameWithoutExtension(path) == name)
				.Select(AssetDatabase.LoadAssetAtPath<EquippableItemTemplate>)
				.FirstOrDefault(found => found != null);
		}

		private static void Import(string folder)
		{
			string name = Path.GetFileName(folder);
			string modelPath = Directory.GetFiles(folder, "*.fbx").Select(path => path.Replace('\\', '/')).FirstOrDefault();
			if (modelPath == null || !(AssetImporter.GetAtPath(modelPath) is ModelImporter importer))
			{
				Error($"{folder} holds no model.");
				return;
			}
			EquippableItemTemplate item = Item(name);
			if (item == null)
			{
				Error($"there is no item '{name}' for {modelPath}.");
				return;
			}
			if (!EquipmentVisualAttach.IsHeld(item))
			{
				Error($"'{name}' is worn in the {item.Slot} slot, not held.");
				return;
			}
			Configure(importer);

			string file = Path.GetFileNameWithoutExtension(modelPath);
			var picture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{file}_BaseColor.jpg");
			if (picture == null)
			{
				Error($"{name}: no picture at {folder}/{file}_BaseColor.jpg.");
				return;
			}
			string materialPath = $"{folder}/{file}.mat";
			Material material = WornModelImport.Material(materialPath, picture, 0.1f);
			if (material == null || !WornModelImport.Register(materialPath, WornModelImport.ClientGroup, file + ".mat"))
			{
				Error($"{name}: its material could not be made or registered.");
				return;
			}

			var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
			MeshFilter[] meshes = model.GetComponentsInChildren<MeshFilter>(true);
			if (meshes.Length != 1 || meshes[0].sharedMesh == null)
			{
				Error($"{modelPath} holds {meshes.Length} meshes; a held model is one.");
				return;
			}
			// The mesh alone is put in the hand, so nothing its file does to it may matter.
			if (meshes[0].transform.localToWorldMatrix != Matrix4x4.identity)
			{
				Error($"{modelPath}: its mesh is turned, moved or scaled in its file; apply that before exporting.");
				return;
			}
			var prefab = new GameObject(file);
			try
			{
				prefab.AddComponent<MeshFilter>().sharedMesh = meshes[0].sharedMesh;
				prefab.AddComponent<MeshRenderer>().sharedMaterial = material;
				PrefabUtility.SaveAsPrefabAsset(prefab, $"{folder}/{file}.prefab");
			}
			finally
			{
				Object.DestroyImmediate(prefab);
			}
			if (!WornModelImport.Register($"{folder}/{file}.prefab", WornModelImport.ClientGroup, file + ".prefab"))
			{
				Error($"{name}: its prefab could not be registered in {WornModelImport.ClientGroup}.");
				return;
			}
			item.EquipmentMeshes = new List<AssetReference> { new AssetReference(AssetDatabase.AssetPathToGUID($"{folder}/{file}.prefab")) };
			item.FemaleEquipmentMeshes = new List<AssetReference>();
			string icon = WornModelImport.Icon($"{folder}/{file}.png", $"ItemIcon_{file}");
			if (icon != null)
			{
				item.icon = new AssetReferenceSprite(icon);
			}
			EditorUtility.SetDirty(item);
			Bounds bounds = meshes[0].sharedMesh.bounds;
			Log($"'{name}' shows {file}: {bounds.min:F3} to {bounds.max:F3} m from its grip.");
		}

		private static void Configure(ModelImporter importer)
		{
			string before = EditorJsonUtility.ToJson(importer);
			importer.animationType = ModelImporterAnimationType.None;
			importer.importAnimation = false;
			importer.materialImportMode = ModelImporterMaterialImportMode.None;
			importer.importCameras = false;
			importer.importLights = false;
			importer.importBlendShapes = false;
			importer.isReadable = false;
			// The file is Y-up already; converting it again would turn the model's face to the wrist.
			importer.bakeAxisConversion = false;
			importer.globalScale = 1f;
			importer.useFileScale = true;
			if (EditorJsonUtility.ToJson(importer) != before)
			{
				importer.SaveAndReimport();
			}
		}
	}
}
#endif
