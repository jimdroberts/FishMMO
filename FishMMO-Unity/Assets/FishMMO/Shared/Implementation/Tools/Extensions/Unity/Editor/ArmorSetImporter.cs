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
	/// Turns a folder of armour models into items a character can be seen wearing: imports each piece, makes its material and
	/// prefabs, registers them, and connects them to the items of the set, making an item that does not exist yet.
	/// </summary>
	/// <remarks>
	/// <para><b>A new set.</b> Make a folder under <see cref="SetsFolder"/> named after the set and put in it:</para>
	/// <code>
	/// &lt;Set&gt;/&lt;Set&gt;_BaseColor.jpg           the picture every piece is drawn with
	/// &lt;Set&gt;/&lt;Set&gt;_&lt;Slot&gt;.png              each item's icon (optional)
	/// &lt;Set&gt;/Male/&lt;Set&gt;_&lt;Slot&gt;_Male.fbx     each piece fitted to the male body
	/// &lt;Set&gt;/Female/&lt;Set&gt;_&lt;Slot&gt;_Female.fbx   and to the female one
	/// </code>
	/// <para>
	/// with Head, Chest, Shoulders, Hands, Legs and Feet for the slots; a set may leave some out. Every piece is one skinned
	/// mesh on the bodies' skeleton (<see cref="SkeletonBones"/>), exported as tall as they are. Then run this from the
	/// dashboard. The first run writes the set's own <see cref="ArmorSet"/> beside the models: change an item's name or what a
	/// piece hides there, and run it again.
	/// </para>
	/// <para>Safe to run again: what exists is updated in place. An item keeps its price, attributes and everything else.</para>
	/// </remarks>
	public static class ArmorSetImporter
	{
		/// <summary>Where the sets' folders are.</summary>
		public const string SetsFolder = "Assets/Prefabs/Client/Models/Armor";

		private const string ItemsFolder = "Assets/FishMMO/Modules/Items/Templates";
		private const string IconGroup = "Client_Static_Permanent";

		private static int errors;

		[DashboardTool(DashboardToolAttribute.Maintenance, "Import Armor Sets", Section = "Characters", Order = 2, Tooltip = "Imports every set of armour models under Assets/Prefabs/Client/Models/Armor and connects each piece to its item. Makes the items a new set does not have yet.")]
		public static void Run()
		{
			errors = 0;
			if (!AssetDatabase.IsValidFolder(SetsFolder))
			{
				Error($"there is no {SetsFolder}.");
				return;
			}
			foreach (string folder in AssetDatabase.GetSubFolders(SetsFolder))
			{
				Import(folder);
			}
			AssetDatabase.SaveAssets();
			Log(errors == 0 ? "done." : $"done with {errors} error(s).");
		}

		public static void RunBatch()
		{
			Run();
			EditorApplication.Exit(errors == 0 ? 0 : 1);
		}

		private static void Log(string message) => Debug.Log("[Armor sets] " + message);

		private static void Error(string message)
		{
			errors++;
			Debug.LogError("[Armor sets] " + message);
		}

		private static void Import(string folder)
		{
			string name = Path.GetFileName(folder);
			ArmorSet set = AssetDatabase.LoadAssetAtPath<ArmorSet>($"{folder}/{name}.asset");
			if (set == null)
			{
				set = ScriptableObject.CreateInstance<ArmorSet>();
				string title = name.Replace('_', ' ').Trim();
				set.Pieces = ArmorSet.Usual(title.StartsWith("Armor ") ? title.Substring("Armor ".Length) : title);
				AssetDatabase.CreateAsset(set, $"{folder}/{name}.asset");
				Log($"{name}: made {folder}/{name}.asset, where the items' names and what each piece hides can be changed.");
			}
			var picture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{name}_BaseColor.jpg");
			if (picture == null)
			{
				picture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{name}_BaseColor.png");
			}
			if (picture == null)
			{
				Error($"{name}: no picture at {folder}/{name}_BaseColor.jpg.");
				return;
			}
			string materialPath = $"{folder}/{name}.mat";
			Material material = WornModelImport.Material(materialPath, picture, 0.1f, open: true);
			if (material == null || !WornModelImport.Register(materialPath, WornModelImport.ClientGroup, name + ".mat"))
			{
				Error($"{name}: its material could not be made or registered.");
				return;
			}
			foreach (ArmorSet.Piece piece in set.Pieces)
			{
				string male = BuildPiece(folder, name, piece.Slot, HumanoidModel.Male, material);
				string female = BuildPiece(folder, name, piece.Slot, HumanoidModel.Female, material);
				if (male == null && female == null)
				{
					Log($"{name}: no {piece.Slot} piece.");
					continue;
				}
				EquippableItemTemplate item = Item(piece);
				if (item == null)
				{
					continue;
				}
				// One shape alone is worn by both.
				item.EquipmentMeshes = new List<AssetReference> { new AssetReference(male ?? female) };
				item.FemaleEquipmentMeshes = female != null && male != null ? new List<AssetReference> { new AssetReference(female) } : new List<AssetReference>();
				item.HiddenRegions = piece.HiddenRegions.ToArray();
				item.WornShapes = new BlendShapeProfile { Entries = piece.WornShapes.Entries.ToArray() };
				string icon = Icon(folder, name, piece.Slot);
				if (icon != null)
				{
					item.icon = new AssetReferenceSprite(icon);
				}
				EditorUtility.SetDirty(item);
				Log($"{name}: {piece.Slot} is '{item.name}'.");
			}
		}

		/// <summary>Makes a piece's prefab for one body. Its GUID, or null when the set has no such piece.</summary>
		private static string BuildPiece(string folder, string name, ItemSlot slot, HumanoidModel body, Material material)
		{
			string file = $"{name}_{slot}_{body.Gender}";
			string modelPath = $"{folder}/{body.Gender}/{file}.fbx";
			if (!WornModelImport.Configure(modelPath))
			{
				return null;
			}
			var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
			SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			if (skins.Length != 1)
			{
				Error($"{modelPath} holds {skins.Length} skinned meshes; a piece is one.");
				return null;
			}
			foreach (Transform bone in skins[0].bones)
			{
				if (bone == null || !body.HasBone(bone.name))
				{
					Error($"{modelPath}: '{(bone != null ? bone.name : "(none)")}' is no bone of {body.Name}, so the piece cannot follow it.");
					return null;
				}
			}
			SkinnedMeshRenderer skin = body.BodySkin();
			if (skin != null && !WornModelImport.BindsLike(skins[0], skin, out float off, out string problem))
			{
				Error($"{modelPath}: {problem ?? $"stands {off * 100f:F1} cm off {body.Name}; export it on that skeleton, as tall as the body"}.");
				return null;
			}
			string prefabPath = $"{folder}/{body.Gender}/{file}.prefab";
			bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
			GameObject root = exists ? PrefabUtility.LoadPrefabContents(prefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(model);
			try
			{
				foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
				{
					renderer.sharedMaterial = material;
					PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
				}
				PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
			}
			finally
			{
				if (exists)
				{
					PrefabUtility.UnloadPrefabContents(root);
				}
				else
				{
					Object.DestroyImmediate(root);
				}
			}
			if (!WornModelImport.Register(prefabPath, WornModelImport.ClientGroup, file + ".prefab"))
			{
				Error($"{prefabPath} could not be registered in {WornModelImport.ClientGroup}.");
				return null;
			}
			return AssetDatabase.AssetPathToGUID(prefabPath);
		}

		private static EquippableItemTemplate Item(ArmorSet.Piece piece)
		{
			EquippableItemTemplate item = AssetDatabase.FindAssets($"t:{nameof(EquippableItemTemplate)}")
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => Path.GetFileNameWithoutExtension(path) == piece.ItemName)
				.Select(AssetDatabase.LoadAssetAtPath<EquippableItemTemplate>)
				.FirstOrDefault(found => found != null);
			if (item != null)
			{
				if (item.Slot != piece.Slot)
				{
					Error($"'{item.name}' is worn in the {item.Slot} slot, not {piece.Slot}.");
					return null;
				}
				return item;
			}
			string folder = $"{ItemsFolder}/{piece.Slot}";
			if (!AssetDatabase.IsValidFolder(folder))
			{
				AssetDatabase.CreateFolder(ItemsFolder, piece.Slot.ToString());
			}
			var made = ScriptableObject.CreateInstance<ArmorTemplate>();
			made.Slot = piece.Slot;
			made.Generate = true;
			made.MaxStackSize = 1;
			// The attribute armour gives is the same one for every piece: another's.
			made.ArmorBonus = AssetDatabase.FindAssets($"t:{nameof(ArmorTemplate)}")
				.Select(guid => AssetDatabase.LoadAssetAtPath<ArmorTemplate>(AssetDatabase.GUIDToAssetPath(guid)))
				.Where(other => other != null && other.ArmorBonus != null)
				.Select(other => other.ArmorBonus)
				.FirstOrDefault();
			string path = $"{folder}/{piece.ItemName}.asset";
			AssetDatabase.CreateAsset(made, path);
			if (!WornModelImport.Register(path, Constants.SharedStaticLabel, piece.ItemName))
			{
				Error($"{path} could not be registered in {Constants.SharedStaticLabel}.");
			}
			Log($"made the item {path}.");
			return made;
		}

		/// <summary>Imports and registers a piece's icon. Its GUID, or null when the set has none for it.</summary>
		private static string Icon(string folder, string name, ItemSlot slot)
		{
			string path = $"{folder}/{name}_{slot}.png";
			if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
			{
				return null;
			}
			if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
				importer.textureCompression != TextureImporterCompression.CompressedHQ || !importer.alphaIsTransparency)
			{
				importer.textureType = TextureImporterType.Sprite;
				importer.spriteImportMode = SpriteImportMode.Single;
				importer.alphaIsTransparency = true;
				importer.textureCompression = TextureImporterCompression.CompressedHQ;
				importer.SaveAndReimport();
			}
			if (!WornModelImport.Register(path, IconGroup, $"ItemIcon_{name}_{slot}"))
			{
				Error($"{path} could not be registered in {IconGroup}.");
			}
			return AssetDatabase.AssetPathToGUID(path);
		}
	}
}
#endif
