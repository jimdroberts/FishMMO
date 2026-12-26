#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The Dragon mount's model: how its FBX is imported, and the prefab, material and Addressables entry made
	/// from them (a step of <see cref="MountContentBuilder"/>).
	/// </summary>
	/// <remarks>
	/// The mesh is Ungh's, a static model; its skeleton, skinning, membranes' second wall, levels of detail and clips are made by
	/// <c>BuildTools/DragonRig</c>, which writes the FBX. Three meshes named <c>_LOD0</c> to <c>_LOD2</c> import as a LODGroup.
	/// The prefab sits in a group packed one asset to a bundle and preloaded by nobody, so a client fetches the dragon the
	/// first time it sees one ridden.
	/// </remarks>
	internal static class DragonModel
	{
		public const string Folder = "Assets/Prefabs/Client/Models/Dragon";
		public const string ModelPath = Folder + "/Dragon.fbx";
		public const string TexturePath = Folder + "/Dragon_BaseColor.jpg";
		public const string MaterialPath = Folder + "/Dragon.mat";
		public const string PrefabPath = Folder + "/Dragon.prefab";
		public const string ClientGroup = "Client_Dynamic";

		/// <summary>The characters' material: the dragon's is a copy with its own texture, so both draw with one set of pipelines.</summary>
		public const string MaterialSource = "Assets/Prefabs/Client/Models/TestHuman/TestHuman.mat";

		/// <summary>The rest pose's take, first in the file so the model stands in it as imported: no clip.</summary>
		private const string RestTake = "0Rest";

		/// <summary>Where the saddle stands over the feet at rest, metres (the rig's Saddle bone).</summary>
		public const float SaddleHeight = 1.71f;

		/// <summary>
		/// How far toward the sun its shadow is looked up from, metres: past its own body. Its own shadow, in the shadow map's
		/// coarse texels, crawled over its back and wings as it moved.
		/// </summary>
		public const float ShadowLift = 4f;

		/// <summary>How tall each level of detail is drawn on screen at least, as a share of its height.</summary>
		private static readonly float[] LodHeights = { 0.3f, 0.1f, 0.008f };

		/// <summary>
		/// Sets how the model is imported: a Generic rig, its takes named and looped. Applied to its importer and kept in its
		/// .meta, not by an AssetPostprocessor: adding or changing one makes Unity import every model in the project again.
		/// </summary>
		private static void ConfigureImport()
		{
			if (!(AssetImporter.GetAtPath(ModelPath) is ModelImporter importer))
			{
				return;
			}
			string before = EditorJsonUtility.ToJson(importer);
			importer.animationType = ModelImporterAnimationType.Generic;
			importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			importer.importAnimation = true;
			importer.materialImportMode = ModelImporterMaterialImportMode.None;
			importer.importCameras = false;
			importer.importLights = false;
			importer.importBlendShapes = false;
			importer.isReadable = false;
			importer.optimizeGameObjects = false;
			importer.animationCompression = ModelImporterAnimationCompression.Optimal;
			// Finer than the default: half a degree at a hip is two centimetres of sliding foot.
			importer.animationRotationError = 0.1f;
			importer.animationPositionError = 0.1f;
			// The importer's own list already holds the clips once they are named: made afresh only when the takes changed.
			var takes = new HashSet<string>();
			foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
			{
				takes.Add(clip.takeName);
			}
			takes.RemoveWhere(take => take.EndsWith("|" + RestTake));
			bool named = importer.clipAnimations.Length == takes.Count &&
				System.Array.TrueForAll(importer.clipAnimations, clip => takes.Contains(clip.takeName) && clip.loopTime);
			if (!named)
			{
				var clips = new List<ModelImporterClipAnimation>();
				foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
				{
					// Blender names a take "<armature>|<action>": the clip is the action.
					clip.name = clip.takeName.Substring(clip.takeName.LastIndexOf('|') + 1);
					if (clip.name == RestTake)
					{
						continue;
					}
					// Every clip is a cycle keyed back to its first pose on its last frame.
					clip.loopTime = true;
					clips.Add(clip);
				}
				importer.clipAnimations = clips.ToArray();
			}
			if (!named || EditorJsonUtility.ToJson(importer) != before)
			{
				importer.SaveAndReimport();
			}
		}

		/// <summary>Makes the material and the prefab from the imported model and registers the prefab. Idempotent.</summary>
		/// <returns>The prefab's GUID, or null (with a FAILED note).</returns>
		public static string Build(List<string> notes)
		{
			ConfigureImport();
			GameObject imported = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
			Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
			Material source = AssetDatabase.LoadAssetAtPath<Material>(MaterialSource);
			if (imported == null || texture == null || source == null)
			{
				notes.Add($"FAILED: the dragon's model, texture or source material is missing ({ModelPath}, {TexturePath}, {MaterialSource}).");
				return null;
			}

			Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
			if (material == null)
			{
				material = new Material(source) { name = "Dragon" };
				AssetDatabase.CreateAsset(material, MaterialPath);
			}
			material.SetTexture("_BaseMap", texture);
			material.SetTexture("_MainTex", texture);
			material.SetFloat("_FishShadowLift", ShadowLift);
			EditorUtility.SetDirty(material);

			var clips = new Dictionary<string, AnimationClip>();
			foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
			{
				if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
				{
					clips[clip.name] = clip;
				}
			}
			var instance = (GameObject)PrefabUtility.InstantiatePrefab(imported);
			try
			{
				instance.name = "Dragon";
				instance.GetComponent<Animator>().applyRootMotion = false;
				MountModel model = instance.AddComponent<MountModel>();
				foreach (Transform bone in instance.GetComponentsInChildren<Transform>(true))
				{
					if (bone.name == "Saddle")
					{
						model.Saddle = bone;
					}
				}
				foreach (MountGait gait in System.Enum.GetValues(typeof(MountGait)))
				{
					System.Reflection.FieldInfo slot = typeof(MountModel).GetField(gait.ToString());
					if (!clips.TryGetValue(gait.ToString(), out AnimationClip clip))
					{
						notes.Add($"FAILED: the dragon's model has no '{gait}' clip.");
						continue;
					}
					slot.SetValue(model, clip);
				}
				if (model.Saddle == null)
				{
					notes.Add("FAILED: the dragon's model has no Saddle bone.");
				}
				foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
				{
					renderer.sharedMaterial = material;
				}
				LODGroup lods = instance.GetComponent<LODGroup>();
				if (lods != null)
				{
					LOD[] levels = lods.GetLODs();
					for (int i = 0; i < levels.Length && i < LodHeights.Length; i++)
					{
						levels[i].screenRelativeTransitionHeight = LodHeights[i];
					}
					lods.SetLODs(levels);
				}
				PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
			}
			finally
			{
				Object.DestroyImmediate(instance);
			}

			string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			AddressableAssetGroup group = settings != null ? settings.FindGroup(ClientGroup) : null;
			if (group == null)
			{
				notes.Add($"FAILED: Addressable group '{ClientGroup}' not found: the dragon is not registered.");
				return guid;
			}
			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			if (entry == null || entry.parentGroup != group)
			{
				entry = settings.CreateOrMoveEntry(guid, group, false, false);
			}
			entry.SetAddress("Dragon.prefab", false);
			entry.SetLabel(ClientGroup, true, false, false);
			EditorUtility.SetDirty(group);
			notes.Add($"Dragon model: {clips.Count} clips, prefab {PrefabPath}.");
			return guid;
		}
	}
}
#endif
