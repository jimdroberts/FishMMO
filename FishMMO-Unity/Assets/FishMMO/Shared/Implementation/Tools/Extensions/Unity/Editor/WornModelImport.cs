#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the pieces put on a humanoid body share, a race's head and a set's armour: how their models are imported, their
	/// material, and how they are made addressable.
	/// </summary>
	internal static class WornModelImport
	{
		/// <summary>Packed one asset to a bundle and fetched when first worn.</summary>
		public const string ClientGroup = "Client_Dynamic";
		private const string IconGroup = "Client_Static_Permanent";

		/// <summary>
		/// Imports a piece at the body's own scale, bound to bones of the body's names, with its shapes. Kept in the model's
		/// .meta, not set by an AssetPostprocessor: changing one makes Unity import every model in the project again.
		/// </summary>
		/// <param name="head">A head, whose shapes turn its surface (a chin, a nose) and are lit so.</param>
		/// <returns>False when there is no model there.</returns>
		public static bool Configure(string path, bool head = false)
		{
			if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
			{
				return false;
			}
			string before = EditorJsonUtility.ToJson(importer);
			// Generic, not None: a model without a rig imports without its skin.
			importer.animationType = ModelImporterAnimationType.Generic;
			importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
			importer.importAnimation = false;
			importer.materialImportMode = ModelImporterMaterialImportMode.None;
			importer.importCameras = false;
			importer.importLights = false;
			importer.importBlendShapes = true;
			importer.importBlendShapeNormals = ModelImporterNormals.None;
			if (head)
			{
				ShapesWithNormals(importer);
			}
			importer.isReadable = false;
			importer.optimizeGameObjects = false;
			importer.globalScale = HumanoidModelImport.Height / HumanoidModelImport.ExportedHeight;
			if (EditorJsonUtility.ToJson(importer) != before)
			{
				importer.SaveAndReimport();
			}
			return true;
		}

		/// <summary>Imports a model's shapes with how each turns its surface, worked out smoothly: skin has no edges.</summary>
		public static void ShapesWithNormals(ModelImporter importer)
		{
			importer.importBlendShapes = true;
			importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
			importer.normalSmoothingAngle = 180f;
		}

		/// <summary>
		/// The material at <paramref name="path"/> drawing <paramref name="picture"/>, made when missing as a copy of the
		/// bodies' own so all draw with one set of pipelines, with the surface that picture shows (<see cref="ModelSurface"/>).
		/// One that exists keeps what else was set on it by hand.
		/// </summary>
		/// <param name="open">A shell seen from inside too, as a hood or a skirt is: without its back faces drawn, the
		/// world behind shows through it.</param>
		/// <param name="skin">A body or a head, whose colour is its skin's alone (<see cref="SkinPictureImporter"/>).</param>
		public static Material Material(string path, Texture2D picture, bool open = false, bool skin = false)
		{
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				Material like = AssetDatabase.LoadAssetAtPath<Material>(HumanoidModel.Male.MaterialPath);
				if (like == null)
				{
					return null;
				}
				material = new Material(like);
				if (open)
				{
					material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
				}
				AssetDatabase.CreateAsset(material, path);
			}
			float tinted = skin ? 1f : 0f;
			if (material.GetFloat("_FishSkin") != tinted)
			{
				material.SetFloat("_FishSkin", tinted);
				EditorUtility.SetDirty(material);
			}
			if (material.GetTexture("_BaseMap") != picture)
			{
				material.SetTexture("_BaseMap", picture);
				EditorUtility.SetDirty(material);
			}
			if (!ModelSurface.Dress(material, AssetDatabase.GetAssetPath(picture)))
			{
				Debug.LogError($"{path} has no surface: is its picture named <Name>_BaseColor.jpg?");
			}
			return material;
		}

		/// <summary>Imports a picture as an item's icon and registers it. Its GUID, or null when there is none at that path.</summary>
		public static string Icon(string path, string address)
		{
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
			if (!Register(path, IconGroup, address))
			{
				Debug.LogError($"{path} could not be registered in {IconGroup}.");
			}
			return AssetDatabase.AssetPathToGUID(path);
		}

		/// <summary>Registers an asset in a group under its label, once. False when the group is missing.</summary>
		public static bool Register(string path, string group, string address)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			AddressableAssetGroup into = settings != null ? settings.FindGroup(group) : null;
			string guid = AssetDatabase.AssetPathToGUID(path);
			if (into == null || string.IsNullOrEmpty(guid))
			{
				return false;
			}
			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			if (entry == null || entry.parentGroup != into)
			{
				entry = settings.CreateOrMoveEntry(guid, into, false, false);
			}
			entry.SetAddress(address, false);
			entry.SetLabel(group, true, true, false);
			EditorUtility.SetDirty(into);
			return true;
		}

		/// <summary>
		/// Whether a piece's mesh stands where the body's does when both are bound to the body's bones at rest: a piece
		/// exported at another scale, or on another skeleton, would be drawn beside the character or stretched over it.
		/// </summary>
		/// <param name="furthest">How far off a bone's binding is at most, metres.</param>
		public static bool BindsLike(SkinnedMeshRenderer piece, SkinnedMeshRenderer body, out float furthest, out string problem)
		{
			furthest = 0f;
			problem = null;
			Matrix4x4[] mine = piece.sharedMesh.bindposes, theirs = body.sharedMesh.bindposes;
			Transform[] myBones = piece.bones, theirBones = body.bones;
			for (int i = 0; i < myBones.Length; i++)
			{
				if (myBones[i] == null)
				{
					problem = $"bone {i} is missing";
					return false;
				}
				int at = System.Array.FindIndex(theirBones, bone => bone != null && bone.name == myBones[i].name);
				if (at < 0)
				{
					continue;
				}
				// Where a point of the piece's mesh lands in the body's: nowhere else than it is, when both bind alike.
				Matrix4x4 shift = theirs[at].inverse * mine[i];
				foreach (Vector3 corner in new[] { piece.sharedMesh.bounds.min, piece.sharedMesh.bounds.max })
				{
					furthest = Mathf.Max(furthest, Vector3.Distance(shift.MultiplyPoint3x4(corner), corner));
				}
			}
			return furthest < 0.005f;
		}
	}
}
#endif
