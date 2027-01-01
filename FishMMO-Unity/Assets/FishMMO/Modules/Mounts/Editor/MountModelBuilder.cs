#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>What a modelled mount is made from: its files, by its name, and the numbers its rig was made with.</summary>
	internal sealed class MountModelSpec
	{
		/// <summary>The mount's name: its folder, FBX, texture, material and prefab all carry it.</summary>
		public string Name;
		/// <summary>The clips the FBX must hold; a mount that does not fly has none for the air.</summary>
		public MountGait[] Gaits;
		/// <summary>Where the saddle stands over the feet at rest, metres (the rig's Saddle bone).</summary>
		public float SaddleHeight;
		/// <summary>What each gait's planted feet travel at, metres per second (the rig's SPEED).</summary>
		public float WalkSpeed, TrotSpeed, GallopSpeed;
		/// <summary>How fast a mount that leaps leaves the ground, metres per second (<see cref="MountModel.TakeOffSpeed"/>).</summary>
		public float TakeOffSpeed = 6.5f;
		/// <summary>How far ahead of the model's origin its feet stand, metres.</summary>
		public float ForeFeet, HindFeet;
		/// <summary>
		/// How far toward the sun its shadow is looked up from, metres: past its own body. Its own shadow, in the shadow map's
		/// coarse texels, crawls over a large animal's back as it moves.
		/// </summary>
		public float ShadowLift;
		/// <summary>What most of it is made of, which its surface goes by when it is first made (<see cref="ModelSurface"/>).</summary>
		public ModelMatter Surface = ModelMatter.Fur;
		/// <summary>How tall each level of detail is drawn on screen at least, as a share of its height.</summary>
		public float[] LodHeights = { 0.3f, 0.1f, 0.008f };
		/// <summary>The bone the rider's hips sit on.</summary>
		public string SaddleBone = "Saddle";

		public string Folder => "Assets/Prefabs/Client/Models/" + Name;
		public string ModelPath => $"{Folder}/{Name}.fbx";
		public string TexturePath => $"{Folder}/{Name}_BaseColor.jpg";
		public string MaterialPath => $"{Folder}/{Name}.mat";
		public string PrefabPath => $"{Folder}/{Name}.prefab";

		/// <summary>The gaits of a mount that stays on the ground.</summary>
		public static readonly MountGait[] Walks = { MountGait.Idle, MountGait.Walk, MountGait.Trot, MountGait.Gallop };

		/// <summary>The gaits of one that also flies.</summary>
		public static readonly MountGait[] Flies =
			{ MountGait.Idle, MountGait.Walk, MountGait.Trot, MountGait.Gallop, MountGait.Fly, MountGait.Hover, MountGait.Glide };

		/// <summary>The gaits of one that leaps: its jump is a clip of its own.</summary>
		public static readonly MountGait[] Leaps =
			{ MountGait.Idle, MountGait.Walk, MountGait.Trot, MountGait.Gallop, MountGait.Leap, MountGait.Land };
	}

	/// <summary>
	/// Makes a modelled mount from its rigged FBX: how that is imported, and the prefab, material and Addressables entry made
	/// from it (a step of <see cref="MountContentBuilder"/>).
	/// </summary>
	/// <remarks>
	/// Three meshes named <c>_LOD0</c> to <c>_LOD2</c> import as a LODGroup. The prefab sits in a group packed one asset to a
	/// bundle and preloaded by nobody, so a client fetches a mount's model the first time it sees one ridden.
	/// </remarks>
	internal static class MountModelBuilder
	{
		public const string ClientGroup = "Client_Dynamic";

		/// <summary>The characters' material: a mount's is a copy with its own texture, so all draw with one set of pipelines.</summary>
		public const string MaterialSource = "Assets/Prefabs/Client/Models/HumanoidMale/HumanoidMale.mat";

		/// <summary>The rest pose's take, first in the file so the model stands in it as imported: no clip.</summary>
		private const string RestTake = "0Rest";

		/// <summary>
		/// Whether a take is a cycle, keyed back to its first pose on its last frame: all but a leap and its landing, which are
		/// played through once.
		/// </summary>
		private static bool Loops(string take)
		{
			return !take.EndsWith("|" + MountGait.Leap) && !take.EndsWith("|" + MountGait.Land);
		}

		/// <summary>
		/// Sets how the model is imported: a Generic rig, its takes named and looped. Applied to its importer and kept in its
		/// .meta, not by an AssetPostprocessor: adding or changing one makes Unity import every model in the project again.
		/// </summary>
		private static void ConfigureImport(MountModelSpec spec)
		{
			if (!(AssetImporter.GetAtPath(spec.ModelPath) is ModelImporter importer))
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
				System.Array.TrueForAll(importer.clipAnimations, clip => takes.Contains(clip.takeName) && clip.loopTime == Loops(clip.takeName));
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
					clip.loopTime = Loops(clip.takeName);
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
		public static string Build(MountModelSpec spec, List<string> notes)
		{
			ConfigureImport(spec);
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
			// The bodies' colour is their skin's alone; a mount's is all of it.
			material.SetFloat("_FishSkin", 0f);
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
				MountModel model = instance.AddComponent<MountModel>();
				foreach (Transform bone in instance.GetComponentsInChildren<Transform>(true))
				{
					if (bone.name == spec.SaddleBone)
					{
						model.Saddle = bone;
					}
					switch (bone.name)
					{
						case "LeftStirrup": model.LeftStirrup = bone; break;
						case "RightStirrup": model.RightStirrup = bone; break;
						case "LeftRein": model.LeftRein = bone; break;
						case "RightRein": model.RightRein = bone; break;
					}
				}
				model.WalkSpeed = spec.WalkSpeed;
				model.TrotSpeed = spec.TrotSpeed;
				model.GallopSpeed = spec.GallopSpeed;
				model.TakeOffSpeed = spec.TakeOffSpeed;
				model.ForeFeet = spec.ForeFeet;
				model.HindFeet = spec.HindFeet;
				foreach (MountGait gait in spec.Gaits)
				{
					System.Reflection.FieldInfo slot = typeof(MountModel).GetField(gait.ToString());
					if (!clips.TryGetValue(gait.ToString(), out AnimationClip clip))
					{
						notes.Add($"FAILED: the {spec.Name}'s model has no '{gait}' clip.");
						continue;
					}
					slot.SetValue(model, clip);
				}
				if (model.Saddle == null)
				{
					notes.Add($"FAILED: the {spec.Name}'s model has no {spec.SaddleBone} bone.");
				}
				foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
				{
					renderer.sharedMaterial = material;
				}
				LODGroup lods = instance.GetComponent<LODGroup>();
				if (lods != null)
				{
					LOD[] levels = lods.GetLODs();
					for (int i = 0; i < levels.Length && i < spec.LodHeights.Length; i++)
					{
						levels[i].screenRelativeTransitionHeight = spec.LodHeights[i];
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
			entry.SetAddress(spec.Name + ".prefab", false);
			entry.SetLabel(ClientGroup, true, false, false);
			EditorUtility.SetDirty(group);
			notes.Add($"{spec.Name} model: {clips.Count} clips, prefab {spec.PrefabPath}.");
			return guid;
		}
	}
}
#endif
