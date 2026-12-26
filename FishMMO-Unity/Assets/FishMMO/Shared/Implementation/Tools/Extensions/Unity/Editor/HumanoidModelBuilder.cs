using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace FishMMO.Shared
{
	/// <summary>
	/// Builds what goes with each humanoid body (<see cref="HumanoidModel"/>): its material, clip set
	/// (<see cref="CharacterAnimationSet"/>), prefab (<see cref="CharacterModel"/>), Addressables entries and hitbox tracks,
	/// and gives the playable races one for each gender. Run it after a model's file is replaced. Safe to run again: what
	/// exists is updated in place, so nothing that refers to it breaks.
	/// </summary>
	/// <remarks>
	/// From the dashboard, or headless: <c>-executeMethod FishMMO.Shared.HumanoidModelBuilder.RunBatch</c>. It writes what it did
	/// to the log, line by line, prefixed "[Humanoid models]", and an error for anything it could not do.
	/// </remarks>
	public static class HumanoidModelBuilder
	{
		private const string HumanoidFolder = "Assets/KinematicCharacterController/Walkthrough/15- Root motion example/EthanCharacter/Animation";

		/// <summary>The races that wear them.</summary>
		public static readonly string[] Races =
		{
			"Assets/FishMMO/Templates/Entity/Races/Humanoid/Human.asset",
			"Assets/FishMMO/Templates/Entity/Races/Humanoid/Elf.asset",
			"Assets/FishMMO/Templates/Entity/Races/Humanoid/Orc.asset",
		};

		private static int errors;

		[DashboardTool(DashboardToolAttribute.Maintenance, "Build Humanoid Models", Section = "Characters", Order = 1, Tooltip = "Rebuilds the male and female bodies' materials, clip sets, prefabs and hitbox tracks from their model files, and gives the playable races both.")]
		public static void Run()
		{
			errors = 0;
			foreach (HumanoidModel model in HumanoidModel.All)
			{
				AssetDatabase.ImportAsset(model.ModelPath, ImportAssetOptions.ForceUpdate);
				Material material = BuildMaterial(model);
				CharacterAnimationSet set = BuildAnimationSet(model);
				BuildPrefab(model, material, set);
			}
			AssetDatabase.SaveAssets();
			if (errors == 0)
			{
				PointRaces();
				Addressables();
				var problems = new List<string>();
				Log($"{HitboxTrackBaker.BakeAll(problems)} hitbox set(s) baked.");
				problems.ForEach(Error);
			}
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
			Log(errors == 0 ? "done." : $"done with {errors} error(s).");
		}

		public static void RunBatch()
		{
			Run();
			EditorApplication.Exit(errors == 0 ? 0 : 1);
		}

		private static void Log(string message) => Debug.Log("[Humanoid models] " + message);

		private static void Error(string message)
		{
			errors++;
			Debug.LogError("[Humanoid models] " + message);
		}

		private static Material BuildMaterial(HumanoidModel model)
		{
			Material material = AssetDatabase.LoadAssetAtPath<Material>(model.MaterialPath);
			// Weather-lit, so it wets in rain as the ground does.
			Shader shader = Shader.Find("FishMMO/Weather Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
			if (material == null)
			{
				// The first body's settings, so every body is lit alike.
				Material like = AssetDatabase.LoadAssetAtPath<Material>(HumanoidModel.Male.MaterialPath);
				material = like != null ? new Material(like) { name = model.Name } : new Material(shader) { name = model.Name };
				AssetDatabase.CreateAsset(material, model.MaterialPath);
				Log($"made {model.MaterialPath}.");
			}
			if (material.shader != shader)
			{
				material.shader = shader;
			}
			var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(model.BaseMapPath);
			if (baseMap == null)
			{
				Error($"no texture at {model.BaseMapPath}.");
			}
			material.SetTexture("_BaseMap", baseMap);
			material.SetFloat("_Smoothness", 0.3f);
			EditorUtility.SetDirty(material);
			return material;
		}

		private static AnimationClip Clip(string path, string name)
		{
			foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
			{
				if (asset is AnimationClip clip && clip.name == name)
				{
					return clip;
				}
			}
			Error($"no clip '{name}' in {path}.");
			return null;
		}

		private static CharacterAnimationSet BuildAnimationSet(HumanoidModel model)
		{
			CharacterAnimationSet set = AssetDatabase.LoadAssetAtPath<CharacterAnimationSet>(model.AnimationSetPath);
			if (set == null)
			{
				set = ScriptableObject.CreateInstance<CharacterAnimationSet>();
				AssetDatabase.CreateAsset(set, model.AnimationSetPath);
				Log($"made {model.AnimationSetPath}.");
			}
			// On foot and in the air the shared humanoid clips, retargeted; everything else the body's own.
			string h = HumanoidFolder + "/";
			set.Idle = Clip(h + "HumanoidIdle.fbx", "HumanoidIdle");
			set.Walk = Clip(h + "HumanoidWalk.fbx", "HumanoidWalk");
			set.Run = Clip(h + "HumanoidRun.fbx", "HumanoidRun");
			set.CrouchIdle = Clip(h + "HumanoidCrouch.fbx", "HumanoidCrouchIdle");
			set.CrouchWalk = Clip(h + "HumanoidCrouch.fbx", "HumanoidCrouchWalk");
			set.JumpUp = Clip(h + "HumanoidIdleJumpUp.fbx", "HumanoidJumpUp");
			set.MidAir = Clip(h + "HumanoidIdleJumpUp.fbx", "HumanoidMidAir");
			set.Fall = Clip(h + "HumanoidIdleJumpUp.fbx", "HumanoidFall");
			set.Tread = Clip(model.ModelPath, "SwimTread");
			set.SwimSurface = Clip(model.ModelPath, "SwimSurface");
			set.SwimUnder = Clip(model.ModelPath, "SwimUnder");
			set.Climb = Clip(model.ModelPath, "Climb");
			set.PunchRight = Clip(model.ModelPath, "PunchRight");
			set.PunchLeft = Clip(model.ModelPath, "PunchLeft");
			set.Cast = Clip(model.ModelPath, "Cast");
			set.Block = Clip(model.ModelPath, "Block");
			set.Deflect = Clip(model.ModelPath, "Deflect");
			set.Roll = Clip(model.ModelPath, "Roll");
			set.Death = Clip(model.ModelPath, "Death");
			set.DeathForward = Clip(model.ModelPath, "DeathForward");
			set.DeathSide = Clip(model.ModelPath, "DeathSide");
			set.DeathWater = Clip(model.ModelPath, "DeathWater");
			set.SitGround = Clip(model.ModelPath, "SitGround");
			set.SitSeat = Clip(model.ModelPath, "SitSeat");
			set.Ride = Clip(model.ModelPath, "Ride");
			// The clips were keyed on the figure as exported; the seat's and the saddle's heights scale with the model.
			set.SeatHeight = 0.46f;
			set.RideHipHeight = model.RideHipHeight;
			set.KeyedHeight = HumanoidModelImport.ExportedHeight;
			EditorUtility.SetDirty(set);
			return set;
		}

		private static void BuildPrefab(HumanoidModel model, Material material, CharacterAnimationSet set)
		{
			var source = AssetDatabase.LoadAssetAtPath<GameObject>(model.ModelPath);
			if (source == null)
			{
				Error($"no model at {model.ModelPath}.");
				return;
			}
			/* An existing prefab is changed in place: dozens of others nest it and override parts of it by ID, and a prefab
			 * saved from a new instance would give those parts new ones. */
			bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath) != null;
			GameObject root = exists ? PrefabUtility.LoadPrefabContents(model.PrefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(source);
			try
			{
				root.name = model.Name;
				Animator animator = root.GetComponent<Animator>();
				if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
				{
					Error($"{model.ModelPath} imported without a Humanoid avatar.");
					return;
				}
				foreach (HumanBodyBones finger in new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftThumbProximal, HumanBodyBones.RightThumbProximal })
				{
					if (animator.GetBoneTransform(finger) == null)
					{
						Error($"{model.ModelPath}: the avatar has no {finger}, so its hands cannot close.");
					}
				}
				animator.runtimeAnimatorController = null;
				animator.applyRootMotion = false;
				CharacterModel marker = root.GetComponent<CharacterModel>();
				if (marker == null)
				{
					marker = root.AddComponent<CharacterModel>();
				}
				marker.Animations = set;
				if (exists)
				{
					// What the replaced model's own parts were given (its mesh's material) names nothing any more.
					PrefabUtility.RemoveUnusedOverrides(new[] { root }, InteractionMode.AutomatedAction);
				}
				// After that: it reads the prefab anew, and takes a material not yet recorded as the prefab's own with it.
				foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
				{
					renderer.sharedMaterial = material;
					PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
				}
				PrefabUtility.SaveAsPrefabAsset(root, model.PrefabPath, out bool success);
				if (!success)
				{
					Error($"could not save {model.PrefabPath}.");
					return;
				}
				CharacterBody.RestExtent(root.transform, out float bottom, out float top);
				Log($"{(exists ? "updated" : "made")} {model.PrefabPath}: {top - bottom:F2} m tall, avatar {animator.avatar.name}.");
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
		}

		/// <summary>Gives each race a model set per gender, and the male body as the one shown until a character's own has loaded.</summary>
		private static void PointRaces()
		{
			foreach (string path in Races)
			{
				var race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(path);
				if (race == null)
				{
					Error($"no race at {path}.");
					continue;
				}
				race.PlaceholderModel = Reference(HumanoidModel.Male);
				race.GenderedModels = HumanoidModel.All.Select(model => new GenderedRaceModelSet
				{
					Gender = model.Gender,
					ModelReferences = new List<AssetReference> { Reference(model) },
				}).ToList();
				EditorUtility.SetDirty(race);
				Log($"{race.name} has a male and a female body.");
			}
		}

		private static AssetReference Reference(HumanoidModel model) => new AssetReference(AssetDatabase.AssetPathToGUID(model.PrefabPath));

		/// <summary>Every asset of the first body that is addressable, the other bodies' are too: same group, same labels.</summary>
		private static void Addressables()
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null)
			{
				Error("no Addressables settings.");
				return;
			}
			var paths = new System.Func<HumanoidModel, string>[] { m => m.PrefabPath, m => m.ModelPath, m => m.MaterialPath, m => m.BaseMapPath, m => m.AnimationSetPath };
			foreach (System.Func<HumanoidModel, string> path in paths)
			{
				string first = path(HumanoidModel.Male);
				AddressableAssetEntry like = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(first));
				if (like == null)
				{
					if (first == HumanoidModel.Male.PrefabPath)
					{
						Error($"{first} is not addressable.");
					}
					continue;
				}
				foreach (HumanoidModel model in HumanoidModel.All.Where(m => m != HumanoidModel.Male))
				{
					AddressableAssetEntry entry = settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path(model)), like.parentGroup, false, false);
					entry.address = like.address.Replace(HumanoidModel.Male.Name, model.Name);
					foreach (string label in like.labels.ToList())
					{
						entry.SetLabel(label, true, true, false);
					}
					Log($"{entry.address} is addressable in {like.parentGroup.Name}.");
				}
			}
			settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryModified, null, true, true);
		}
	}
}
