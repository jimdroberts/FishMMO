using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>One of the humanoid bodies characters wear: where its files are and what it was keyed at.</summary>
	public sealed class HumanoidModel
	{
		/// <summary>The bodies: one for each gender a player may choose.</summary>
		public static readonly HumanoidModel Male = new HumanoidModel("HumanoidMale", CharacterGender.Male, 0.930f);
		/// <inheritdoc cref="Male"/>
		public static readonly HumanoidModel Female = new HumanoidModel("HumanoidFemale", CharacterGender.Female, 0.935f);

		public static readonly HumanoidModel[] All = { Male, Female };

		public readonly string Name;
		public readonly CharacterGender Gender;
		/// <summary>The hip joints' height in the Ride clip, metres, on the figure as exported
		/// (<see cref="CharacterAnimationSet.RideHipHeight"/>).</summary>
		public readonly float RideHipHeight;

		private HumanoidModel(string name, CharacterGender gender, float rideHipHeight)
		{
			Name = name;
			Gender = gender;
			RideHipHeight = rideHipHeight;
		}

		public string Folder => "Assets/Prefabs/Client/Models/" + Name;
		public string ModelPath => $"{Folder}/{Name}.fbx";
		public string BaseMapPath => $"{Folder}/{Name}_BaseColor.jpg";
		public string MaterialPath => $"{Folder}/{Name}.mat";
		public string AnimationSetPath => $"{Folder}/{Name} Animations.asset";
		public string PrefabPath => $"{Folder}/{Name}.prefab";

		/// <summary>The body's own head: a mesh apart from the rest, so a race can wear its own in its place.</summary>
		public string HeadMapPath => $"{Folder}/{Name}_Head_BaseColor.jpg";
		public string HeadMaterialPath => $"{Folder}/{Name}_Head.mat";

		/// <summary>The renderer of everything below the head, in the model and the prefab.</summary>
		public string BodyName => Name + "_Body";

		/// <summary>The imported model's body, or null.</summary>
		public SkinnedMeshRenderer BodySkin()
		{
			var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
			Transform body = model != null ? model.transform.Find(BodyName) : null;
			return body != null ? body.GetComponent<SkinnedMeshRenderer>() : null;
		}

		/// <summary>Whether the imported model's skeleton has a bone of that name.</summary>
		public bool HasBone(string bone)
		{
			var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
			return model != null && SkeletonBinder.GetBoneTransform(model.transform, bone) != null;
		}

		/// <summary>The body whose model file is at <paramref name="path"/>, or null.</summary>
		public static HumanoidModel AtPath(string path)
		{
			foreach (HumanoidModel model in All)
			{
				if (model.ModelPath == path)
				{
					return model;
				}
			}
			return null;
		}
	}

	/// <summary>
	/// Imports the humanoid bodies (<see cref="HumanoidModel"/>) as Humanoids with an avatar mapped from their bone names, so
	/// Mecanim can retarget any humanoid clip onto them, at the height of a character's capsule, with their own clips
	/// (strokes, tread, climb, punches, cast, guard, roll, deaths, sits, ride) named and looped for
	/// <see cref="CharacterAnimationSet"/>.
	/// </summary>
	/// <remarks>
	/// The models are static meshes rigged afterwards on the game's master skeleton (<see cref="SkeletonBones"/>: Root, Hips,
	/// Spine, Chest, UpperChest, Neck, Head, LeftUpperArm, LeftUpperLeg …, the names Unity's auto-mapping knows best) with a
	/// joint for the four fingers together and one for the thumb, and their clips were keyframed on that skeleton, one script
	/// for both bodies. They are exported 1.8 m tall and imported at <see cref="Height"/>, the playable capsule's height.
	/// Everything below the neck is one mesh whose triangles are sorted here by the part of the body they are
	/// (<see cref="BodyRegionMesh"/>), read from a vertex colour the rig tool paints; the head is a mesh of its own.
	/// Their materials are the prefabs', so none is imported. Set here rather than in a hand-written .meta, which would have
	/// to match the importer's serialisation exactly or be read back with defaults.
	/// </remarks>
	internal sealed class HumanoidModelImport : AssetPostprocessor
	{
		/// <summary>How tall the models are exported, metres.</summary>
		public const float ExportedHeight = 1.8f;

		/// <summary>How tall they are imported, metres: a playable character's capsule.</summary>
		public const float Height = 1.6f;

		/// <summary>The clips that cycle (a sit and a guard are a slow breath held round); the punches, the cast, the roll and
		/// the deaths play once.</summary>
		private static readonly string[] Looping = { "SwimSurface", "SwimUnder", "SwimTread", "Climb", "SitGround", "SitSeat", "Block", "Ride" };

		/// <summary>
		/// The rest pose's own take, first in the file so the importer takes the model's default pose (and so the avatar's
		/// T-pose) from it: imported as no clip.
		/// </summary>
		private const string RestTake = "0Rest";

		public override uint GetVersion() => 10;

		private void OnPreprocessModel()
		{
			if (HumanoidModel.AtPath(assetPath) == null)
			{
				return;
			}
			var importer = (ModelImporter)assetImporter;
			importer.animationType = ModelImporterAnimationType.Human;
			importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
			importer.autoGenerateAvatarMappingIfUnspecified = true;
			importer.importAnimation = true;
			importer.materialImportMode = ModelImporterMaterialImportMode.None;
			importer.importCameras = false;
			importer.importLights = false;
			importer.importBlendShapes = false;
			// What armour covers is left out of a copy of the mesh, made from its triangles while the game runs.
			importer.isReadable = true;
			importer.globalScale = Height / ExportedHeight;
		}

		private void OnPostprocessModel(GameObject root)
		{
			HumanoidModel model = HumanoidModel.AtPath(assetPath);
			if (model == null)
			{
				return;
			}
			foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				if (skin.name == model.BodyName)
				{
					SortRegions(skin);
				}
			}
		}

		/// <summary>
		/// Puts the body's triangles in one run per region and marks the runs on it. The rig tool paints each vertex with its
		/// region's number, a bit to a channel (red 1, green 2, blue 4), so no colour conversion on the way can blur it; the
		/// numbers are <see cref="BodyRegion"/>'s, and 0, the neck, is always drawn. The colours are not kept.
		/// </summary>
		private void SortRegions(SkinnedMeshRenderer skin)
		{
			Mesh mesh = skin.sharedMesh;
			Color32[] painted = mesh.colors32;
			if (painted.Length != mesh.vertexCount || mesh.subMeshCount != 1)
			{
				context.LogImportError($"{assetPath}: '{skin.name}' must be one mesh of one material, painted with its regions; nothing on it can be hidden.");
				return;
			}
			var runs = new List<int>[8];
			int[] triangles = mesh.triangles;
			for (int i = 0; i < triangles.Length; i += 3)
			{
				Color32 paint = painted[triangles[i]];
				int region = (paint.r > 127 ? 1 : 0) | (paint.g > 127 ? 2 : 0) | (paint.b > 127 ? 4 : 0);
				List<int> run = runs[region] ?? (runs[region] = new List<int>());
				run.Add(triangles[i]);
				run.Add(triangles[i + 1]);
				run.Add(triangles[i + 2]);
			}
			var sorted = new List<int>(triangles.Length);
			var spans = new List<BodyRegionMesh.Span>();
			for (int region = 0; region < runs.Length; region++)
			{
				if (runs[region] == null)
				{
					continue;
				}
				if (region != 0)
				{
					spans.Add(new BodyRegionMesh.Span { Region = (BodyRegion)region, Start = sorted.Count, Count = runs[region].Count });
				}
				sorted.AddRange(runs[region]);
			}
			Bounds bounds = mesh.bounds;
			mesh.SetTriangles(sorted, 0, false);
			mesh.bounds = bounds;
			mesh.colors32 = null;
			skin.gameObject.AddComponent<BodyRegionMesh>().Spans = spans.ToArray();
		}

		private void OnPreprocessAnimation()
		{
			if (HumanoidModel.AtPath(assetPath) == null)
			{
				return;
			}
			var importer = (ModelImporter)assetImporter;
			var clips = new List<ModelImporterClipAnimation>();
			foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
			{
				// Blender names a take "<armature>|<action>": the clip is the action.
				int bar = clip.takeName.LastIndexOf('|');
				clip.name = bar >= 0 ? clip.takeName.Substring(bar + 1) : clip.takeName;
				if (clip.name == RestTake)
				{
					continue;
				}
				clips.Add(clip);
				clip.loopTime = System.Array.IndexOf(Looping, clip.name) >= 0;
				if (clip.loopTime && clip.lastFrame - clip.firstFrame > 2f)
				{
					// A cycle is keyed back to its first pose on its last frame: played round, that pose would show twice.
					clip.lastFrame -= 1f;
				}
				// In place: the walker moves itself, so the clips' root neither travels, turns nor bobs. The body's own height
				// is kept as keyed (baked into the pose, from the original): a sit lowers the hips onto its seat.
				clip.lockRootRotation = true;
				clip.lockRootHeightY = true;
				clip.lockRootPositionXZ = true;
				clip.keepOriginalOrientation = true;
				clip.keepOriginalPositionY = true;
				clip.keepOriginalPositionXZ = true;
			}
			importer.clipAnimations = clips.ToArray();
		}
	}
}
