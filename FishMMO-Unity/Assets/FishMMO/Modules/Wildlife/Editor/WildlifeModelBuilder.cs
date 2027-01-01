#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>What the builder is told of a rigged animal: its files' name and the numbers its rig was made with.</summary>
	internal sealed class WildlifeModelSpec
	{
		/// <summary>The folder under Client/Models, and the name of the files in it.</summary>
		public string Name;
		/// <summary>The ground speeds its gaits' planted feet travel at, metres per second.</summary>
		public float WalkSpeed, TrotSpeed, GallopSpeed;
		/// <summary>Where its feet stand, metres ahead of its origin.</summary>
		public float ForeFeet, HindFeet;
		/// <summary>
		/// How far toward the sun its shadow is looked up from, metres: past its own body, so that its shadow's coarse texels do
		/// not crawl over it as it moves.
		/// </summary>
		public float ShadowLift;

		/// <summary>What most of it is made of, which its surface goes by when it is first made (<see cref="ModelSurface"/>).</summary>
		public ModelMatter Surface = ModelMatter.Fur;

		public string Folder => $"Assets/Prefabs/Client/Models/{Name}";
		public string ModelPath => $"{Folder}/{Name}.fbx";
		public string TexturePath => $"{Folder}/{Name}_BaseColor.jpg";
		public string MaterialPath => $"{Folder}/{Name}.mat";
		public string PrefabPath => $"{Folder}/{Name}.prefab";
	}

	/// <summary>
	/// A rigged animal's model: how its FBX is imported, and the prefab, material and Addressables entry made from it (a step of
	/// <see cref="WildlifeBuilder"/>).
	/// </summary>
	/// <remarks>
	/// The FBX holds three meshes named <c>_LOD0</c> to <c>_LOD2</c>, which import as a LODGroup, and one take for each
	/// <see cref="WildlifePose"/>. The prefab sits in a group packed one asset to a bundle and preloaded by nobody, so a client
	/// fetches the animal the first time it sees one, and the server never does.
	/// </remarks>
	internal static class WildlifeModelBuilder
	{
		public const string ClientGroup = "Client_Dynamic";

		/// <summary>The dragon's material: an animal's is a copy with its own texture, so all draw with one set of pipelines.</summary>
		public const string MaterialSource = "Assets/Prefabs/Client/Models/Dragon/Dragon.mat";

		/// <summary>The rest pose's take, first in the file so the model stands in it as imported: no clip.</summary>
		private const string RestTake = "0Rest";

		/// <summary>How tall each level of detail is drawn on screen at least, as a share of its height.</summary>
		private static readonly float[] LodHeights = { 0.25f, 0.08f, 0.006f };

		/// <summary>Whether a pose is a cycle; an attack and a death are played once.</summary>
		public static bool Loops(string pose) => pose != nameof(WildlifePose.Attack) && pose != nameof(WildlifePose.Death);

		/// <summary>
		/// Sets how the model is imported: a Generic rig, its takes named, the cycles looped. Applied to its importer and kept in
		/// its .meta, not by an AssetPostprocessor: adding or changing one makes Unity import every model in the project again.
		/// </summary>
		private static void ConfigureImport(string path)
		{
			if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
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
			// Finer than the default: half a degree at a hip is a visibly sliding foot.
			importer.animationRotationError = 0.1f;
			importer.animationPositionError = 0.1f;
			var takes = new HashSet<string>();
			foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
			{
				takes.Add(clip.takeName);
			}
			takes.RemoveWhere(take => take.EndsWith("|" + RestTake));
			bool named = importer.clipAnimations.Length == takes.Count &&
				System.Array.TrueForAll(importer.clipAnimations, clip => takes.Contains(clip.takeName) && clip.loopTime == Loops(clip.name));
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
					clip.loopTime = Loops(clip.name);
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
		public static string Build(WildlifeModelSpec spec, List<string> notes)
		{
			ConfigureImport(spec.ModelPath);
			GameObject imported = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ModelPath);
			Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.TexturePath);
			Material source = AssetDatabase.LoadAssetAtPath<Material>(MaterialSource);
			if (imported == null || texture == null || source == null)
			{
				notes.Add($"FAILED: the {spec.Name}'s model, texture or source material is missing ({spec.ModelPath}, {spec.TexturePath}, {MaterialSource}).");
				return null;
			}

			Material material = AssetDatabase.LoadAssetAtPath<Material>(spec.MaterialPath);
			if (material == null)
			{
				material = new Material(source) { name = spec.Name };
				AssetDatabase.CreateAsset(material, spec.MaterialPath);
			}
			material.SetTexture("_BaseMap", texture);
			material.SetTexture("_MainTex", texture);
			material.SetFloat("_FishShadowLift", spec.ShadowLift);
			ModelSurface.Dress(material, spec.TexturePath, spec.Surface);
			EditorUtility.SetDirty(material);

			var clips = new Dictionary<string, AnimationClip>();
			foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(spec.ModelPath))
			{
				if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
				{
					clips[clip.name] = clip;
				}
			}
			var instance = (GameObject)PrefabUtility.InstantiatePrefab(imported);
			try
			{
				instance.name = spec.Name;
				instance.GetComponent<Animator>().applyRootMotion = false;
				WildlifeModel model = instance.AddComponent<WildlifeModel>();
				model.WalkSpeed = spec.WalkSpeed;
				model.TrotSpeed = spec.TrotSpeed;
				model.GallopSpeed = spec.GallopSpeed;
				model.ForeFeet = spec.ForeFeet;
				model.HindFeet = spec.HindFeet;
				foreach (Transform bone in instance.GetComponentsInChildren<Transform>(true))
				{
					if (bone.name == "Neck1")
					{
						model.Neck = bone;
					}
				}
				if (model.Neck == null)
				{
					notes.Add($"FAILED: the {spec.Name}'s model has no Neck1 bone.");
				}
				foreach (WildlifePose pose in System.Enum.GetValues(typeof(WildlifePose)))
				{
					if (!clips.TryGetValue(pose.ToString(), out AnimationClip clip))
					{
						notes.Add($"FAILED: the {spec.Name}'s model has no '{pose}' clip.");
						continue;
					}
					typeof(WildlifeModel).GetField(pose.ToString()).SetValue(model, clip);
				}
				foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
				{
					skin.sharedMaterial = material;
					CoverEveryPose(instance, skin, clips.Values);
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
				PrefabUtility.SaveAsPrefabAsset(instance, spec.PrefabPath);
			}
			finally
			{
				Object.DestroyImmediate(instance);
			}

			string guid = AssetDatabase.AssetPathToGUID(spec.PrefabPath);
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			AddressableAssetGroup group = settings != null ? settings.FindGroup(ClientGroup) : null;
			if (group == null)
			{
				notes.Add($"FAILED: Addressable group '{ClientGroup}' not found: the {spec.Name} is not registered.");
				return guid;
			}
			AddressableAssetEntry entry = settings.FindAssetEntry(guid);
			if (entry == null || entry.parentGroup != group)
			{
				entry = settings.CreateOrMoveEntry(guid, group, false, false);
			}
			entry.SetAddress($"{spec.Name}.prefab", false);
			entry.SetLabel(ClientGroup, true, false, false);
			EditorUtility.SetDirty(group);
			notes.Add($"{spec.Name} model: {clips.Count} clips, prefab {spec.PrefabPath}.");
			return guid;
		}

		/// <summary>
		/// Widens a skin's bounds to hold it in every pose of every clip: an animal lying on its side reaches well outside the
		/// bounds it stands in, and would vanish while still on screen.
		/// </summary>
		private static void CoverEveryPose(GameObject instance, SkinnedMeshRenderer skin, IEnumerable<AnimationClip> clips)
		{
			const int Samples = 12;
			var baked = new Mesh();
			Transform frame = skin.rootBone != null ? skin.rootBone : skin.transform;
			Bounds bounds = skin.localBounds;
			var poses = new List<(Transform bone, Vector3 position, Quaternion rotation, Vector3 scale)>();
			foreach (Transform bone in instance.GetComponentsInChildren<Transform>(true))
			{
				poses.Add((bone, bone.localPosition, bone.localRotation, bone.localScale));
			}
			foreach (AnimationClip clip in clips)
			{
				for (int i = 0; i <= Samples; i++)
				{
					clip.SampleAnimation(instance, clip.length * i / Samples);
					skin.BakeMesh(baked, true);
					Matrix4x4 toFrame = frame.worldToLocalMatrix * skin.transform.localToWorldMatrix;
					Bounds pose = baked.bounds;
					for (int corner = 0; corner < 8; corner++)
					{
						Vector3 at = pose.center + Vector3.Scale(pose.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner >> 1 & 2) - 1));
						bounds.Encapsulate(toFrame.MultiplyPoint3x4(at));
					}
				}
			}
			// Back as imported.
			foreach ((Transform bone, Vector3 position, Quaternion rotation, Vector3 scale) in poses)
			{
				bone.localPosition = position;
				bone.localRotation = rotation;
				bone.localScale = scale;
			}
			skin.localBounds = bounds;
			Object.DestroyImmediate(baked);
		}
	}
}
#endif
