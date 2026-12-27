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
	/// Builds what goes with each humanoid body (<see cref="HumanoidModel"/>): its materials, clip set
	/// (<see cref="CharacterAnimationSet"/>), prefab (<see cref="CharacterModel"/>), Addressables entries and hitbox tracks;
	/// then the bodies of the races with a head of their own (<see cref="RaceLook"/>), and gives the races one for each gender.
	/// Run it after a model's file is replaced or a race's head is added. Safe to run again: what exists is updated in place,
	/// so nothing that refers to it breaks.
	/// </summary>
	/// <remarks>
	/// <para><b>A race's own head.</b> Make a folder under <see cref="RaceLook.RacesFolder"/> named after the race's template and
	/// put in it, for each gender it has one for:</para>
	/// <code>
	/// &lt;Race&gt;/&lt;Race&gt;Male_Head.fbx              the head, skinned to the bodies' skeleton, as tall as they are
	/// &lt;Race&gt;/&lt;Race&gt;Male_Head_BaseColor.jpg    its picture
	/// &lt;Race&gt;/&lt;Race&gt;Male_Head_SkinMask.png     where the picture shows skin (white), and not eyes or tusks (optional)
	/// </code>
	/// <para>
	/// A gender without one wears the human head. The race's skin is <c>&lt;Race&gt;Male_Body.mat</c>, made on the first run: set
	/// its Base Color so the body matches the head's neck. It is not touched again.
	/// </para>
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
				Material head = BuildHeadMaterial(model);
				CharacterAnimationSet set = BuildAnimationSet(model);
				BuildPrefab(model, material, head, set);
			}
			AssetDatabase.SaveAssets();
			if (errors == 0)
			{
				List<RaceLook> looks = RaceLook.Find();
				looks.ForEach(BuildLook);
				PointRaces(looks);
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
			Texture2D baseMap = SkinPictureImporter.Use(model.BaseMapPath);
			if (baseMap == null)
			{
				Error($"no texture at {model.BaseMapPath}.");
			}
			material.SetTexture("_BaseMap", baseMap);
			material.SetFloat("_Smoothness", 0.3f);
			material.SetFloat("_FishSkin", 1f);
			EditorUtility.SetDirty(material);
			return material;
		}

		private static Material BuildHeadMaterial(HumanoidModel model)
		{
			Texture2D picture = SkinPictureImporter.Use(model.HeadMapPath);
			Material material = picture != null ? WornModelImport.Material(model.HeadMaterialPath, picture, 0.3f, skin: true) : null;
			if (material == null)
			{
				Error($"no head material for {model.Name}: is there a picture at {model.HeadMapPath}?");
			}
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

		private static void BuildPrefab(HumanoidModel model, Material material, Material head, CharacterAnimationSet set)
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
				marker.Gender = model.Gender;
				marker.Look = model.Name;
				if (root.transform.Find(model.BodyName) == null || root.transform.Find(SkeletonBones.BodyHead) == null)
				{
					Error($"{model.ModelPath} must hold a '{model.BodyName}' and a '{SkeletonBones.BodyHead}' mesh.");
					return;
				}
				if (exists)
				{
					// What the replaced model's own parts were given (its mesh's material) names nothing any more.
					PrefabUtility.RemoveUnusedOverrides(new[] { root }, InteractionMode.AutomatedAction);
				}
				// After that: it reads the prefab anew, and takes a material not yet recorded as the prefab's own with it.
				foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
				{
					renderer.sharedMaterial = renderer.name == SkeletonBones.BodyHead ? head : material;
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

		/// <summary>
		/// Makes a race's body: the shared one with the race's head in place of its own, in the race's skin. A variant of the
		/// shared body's prefab, so whatever changes there changes here.
		/// </summary>
		private static void BuildLook(RaceLook look)
		{
			HumanoidModel body = look.Body;
			Texture2D picture = SkinPictureImporter.Use(look.HeadMapPath);
			if (picture == null || !WornModelImport.Configure(look.HeadModelPath, true))
			{
				Error($"no picture at {look.HeadMapPath}, or no model at {look.HeadModelPath}.");
				return;
			}
			SkinnedMeshRenderer[] heads = AssetDatabase.LoadAssetAtPath<GameObject>(look.HeadModelPath).GetComponentsInChildren<SkinnedMeshRenderer>(true);
			if (heads.Length != 1)
			{
				Error($"{look.HeadModelPath} holds {heads.Length} skinned meshes; a head is one.");
				return;
			}
			SkinnedMeshRenderer head = heads[0];
			if (!WornModelImport.BindsLike(head, body.BodySkin(), out float off, out string problem))
			{
				Error($"{look.HeadModelPath}: {problem ?? $"stands {off * 100f:F1} cm off {body.Name}; export it on that skeleton, as tall as the body"}.");
				return;
			}
			var bodyMaterial = AssetDatabase.LoadAssetAtPath<Material>(body.MaterialPath);
			Material headMaterial = WornModelImport.Material(look.HeadMaterialPath, picture, 0.3f, skin: true);
			Material skin = WornModelImport.Material(look.SkinMaterialPath, (Texture2D)bodyMaterial.GetTexture("_BaseMap"), 0.3f, skin: true);

			bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(look.PrefabPath) != null;
			GameObject root = exists
				? PrefabUtility.LoadPrefabContents(look.PrefabPath)
				: (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(body.PrefabPath));
			try
			{
				root.name = look.Name;
				root.GetComponent<CharacterModel>().Look = look.Name;
				root.transform.Find(body.BodyName).GetComponent<Renderer>().sharedMaterial = skin;
				var worn = root.transform.Find(SkeletonBones.BodyHead).GetComponent<SkinnedMeshRenderer>();
				var bones = new Transform[head.bones.Length];
				for (int i = 0; i < bones.Length; i++)
				{
					bones[i] = SkeletonBinder.GetBoneTransform(root.transform, head.bones[i].name);
					if (bones[i] == null)
					{
						Error($"{look.HeadModelPath}: '{head.bones[i].name}' is no bone of {body.Name}.");
						return;
					}
				}
				worn.sharedMesh = head.sharedMesh;
				worn.bones = bones;
				worn.rootBone = head.rootBone != null ? SkeletonBinder.GetBoneTransform(root.transform, head.rootBone.name) : null;
				worn.localBounds = head.localBounds;
				worn.sharedMaterial = headMaterial;
				foreach (Component changed in root.GetComponentsInChildren<Component>(true))
				{
					PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
				}
				PrefabUtility.SaveAsPrefabAsset(root, look.PrefabPath, out bool success);
				if (!success)
				{
					Error($"could not save {look.PrefabPath}.");
					return;
				}
				Log($"{(exists ? "updated" : "made")} {look.PrefabPath}, its head {off * 1000f:F1} mm off the body's binding.");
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
			if (!WornModelImport.Register(look.PrefabPath, WornModelImport.ClientGroup, look.Name + ".prefab"))
			{
				Error($"{look.PrefabPath} could not be registered in {WornModelImport.ClientGroup}.");
			}
		}

		/// <summary>
		/// Gives each race a model set per gender, its own look where it has one, and the male body as the one shown until a
		/// character's own has loaded.
		/// </summary>
		private static void PointRaces(List<RaceLook> looks)
		{
			foreach (string path in Races.Union(looks.Select(look => look.RacePath)))
			{
				var race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(path);
				if (race == null)
				{
					Error($"no race at {path}.");
					continue;
				}
				race.PlaceholderModel = Reference(HumanoidModel.Male.PrefabPath);
				race.GenderedModels = HumanoidModel.All.Select(model => new GenderedRaceModelSet
				{
					Gender = model.Gender,
					ModelReferences = new List<AssetReference> { Reference(looks.Find(look => look.RacePath == path && look.Body == model)?.PrefabPath ?? model.PrefabPath) },
				}).ToList();
				EditorUtility.SetDirty(race);
				Log($"{race.name} has a male and a female body.");
			}
		}

		private static AssetReference Reference(string path) => new AssetReference(AssetDatabase.AssetPathToGUID(path));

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
			// The heads', beside the bodies': the prefabs of characters all over the project draw them.
			string group = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(HumanoidModel.Male.MaterialPath))?.parentGroup.Name ?? WornModelImport.ClientGroup;
			foreach (HumanoidModel model in HumanoidModel.All)
			{
				if (!WornModelImport.Register(model.HeadMaterialPath, group, model.Name + "_Head") || !WornModelImport.Register(model.HeadMapPath, group, model.Name + "_Head_BaseColor"))
				{
					Error($"{model.Name}'s head could not be registered in {group}.");
				}
			}
			settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryModified, null, true, true);
		}
	}
}
