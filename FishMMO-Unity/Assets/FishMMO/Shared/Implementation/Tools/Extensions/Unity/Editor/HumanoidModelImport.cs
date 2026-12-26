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
			importer.globalScale = Height / ExportedHeight;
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
