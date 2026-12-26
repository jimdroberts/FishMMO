using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The character body every character wears (<see cref="CharacterBody"/>): how it splits a speed into gaits and the air
	/// into rising, top and fall; how a client reads a character it only watches (<see cref="ObservedMotion"/>); and that
	/// the humanoid bodies have replaced Ethan everywhere (source scans: run from the project root).
	/// </summary>
	[TestFixture]
	public class CharacterBodyTests
	{
		private const float WalkSpeed = 1.5f, RunSpeed = 4f;

		[TestCase("HumanoidMale")]
		[TestCase("HumanoidFemale")]
		public void ABodyWearsItsOwnTexture(string body)
		{
			string folder = $"Assets/Prefabs/Client/Models/{body}/";
			var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}{body}.prefab");
			var skin = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{body}_BaseColor.jpg");
			var face = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}{body}_Head_BaseColor.jpg");
			Assert.That(skin, Is.Not.Null);
			Assert.That(face, Is.Not.Null);
			Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
			Assert.That(renderers, Is.Not.Empty);
			foreach (Renderer renderer in renderers)
			{
				Texture2D texture = renderer.name == SkeletonBones.BodyHead ? face : skin;
				Assert.That(renderer.sharedMaterials.All(m => m != null && m.GetTexture("_BaseMap") == texture), Is.True, $"{renderer.name} is drawn without its own picture");
			}
		}

		/// <summary>
		/// A pooled character keeps its model, and the next body measures the figure as it stands: a body puts every bone back
		/// where it found it when it goes.
		/// </summary>
		[TestCase("HumanoidMale")]
		[TestCase("HumanoidFemale")]
		public void ABodyLeavesTheFigureStandingAtRest(string body)
		{
			var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Client/Models/{body}/{body}.prefab");
			GameObject figure = Object.Instantiate(prefab);
			CharacterBody worn = null;
			try
			{
				Animator animator = figure.GetComponentInChildren<Animator>();
				CharacterAnimationSet animations = figure.GetComponentInChildren<CharacterModel>().Animations;
				Transform knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
				Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
				Quaternion kneeRest = knee.localRotation;
				Vector3 hipsRest = hips.localPosition;

				worn = CharacterBody.Create(animator, animations, "CharacterBodyTests");
				Assert.That(worn, Is.Not.Null);
				knee.localRotation = kneeRest * Quaternion.Euler(70f, 0f, 0f);
				hips.localPosition = hipsRest + Vector3.up * 0.2f;
				worn.Dispose();
				worn = null;

				Assert.That(Quaternion.Angle(knee.localRotation, kneeRest), Is.LessThan(0.01f), "the knee was left mid stride");
				Assert.That(Vector3.Distance(hips.localPosition, hipsRest), Is.LessThan(1e-5f), "the hips were left mid stride");
			}
			finally
			{
				worn?.Dispose();
				Object.DestroyImmediate(figure);
			}
		}

		[Test]
		public void StandingStillIsIdle()
		{
			CharacterBody.Gait(0f, WalkSpeed, RunSpeed, out float idle, out float walk, out float run, out float rate);
			Assert.That(idle, Is.EqualTo(1f));
			Assert.That(walk + run, Is.EqualTo(0f));
			Assert.That(rate, Is.EqualTo(1f));
		}

		[Test]
		public void TheGaitsHandOverWithoutAJumpAndAlwaysSumToOne()
		{
			float lastWalkish = 0f;
			for (float speed = 0f; speed <= 9f; speed += 0.05f)
			{
				CharacterBody.Gait(speed, WalkSpeed, RunSpeed, out float idle, out float walk, out float run, out float rate);
				Assert.That(idle + walk + run, Is.EqualTo(1f).Within(1e-4f), $"at {speed:F2} m/s");
				float walkish = walk * 0.5f + run;
				Assert.That(walkish, Is.GreaterThanOrEqualTo(lastWalkish - 1e-4f), $"faster is never less of a run, at {speed:F2} m/s");
				Assert.That(walkish - lastWalkish, Is.LessThan(0.1f), $"no jump at {speed:F2} m/s");
				lastWalkish = walkish;
			}
		}

		[Test]
		public void PastTheRunClipsSpeedTheRunPlaysFasterButNotWithoutLimit()
		{
			CharacterBody.Gait(RunSpeed * 1.5f, WalkSpeed, RunSpeed, out _, out _, out float run, out float rate);
			Assert.That(run, Is.EqualTo(1f));
			Assert.That(rate, Is.EqualTo(1.5f).Within(1e-4f));
			CharacterBody.Gait(RunSpeed * 5f, WalkSpeed, RunSpeed, out _, out _, out _, out rate);
			Assert.That(rate, Is.EqualTo(2f), "a teleport-fast glide does not spin the legs");
		}

		[Test]
		public void InTheAirItRisesTopsOutAndFalls()
		{
			CharacterBody.AirShares(4f, out float up, out float top, out float down);
			Assert.That((up, top, down), Is.EqualTo((1f, 0f, 0f)), "rising fast");
			CharacterBody.AirShares(0f, out up, out top, out down);
			Assert.That((up, top, down), Is.EqualTo((0f, 1f, 0f)), "at the top");
			CharacterBody.AirShares(-5f, out up, out top, out down);
			Assert.That((up, top, down), Is.EqualTo((0f, 0f, 1f)), "coming down");
			for (float vy = -6f; vy <= 6f; vy += 0.25f)
			{
				CharacterBody.AirShares(vy, out up, out top, out down);
				Assert.That(up + top + down, Is.EqualTo(1f).Within(1e-4f), $"at {vy} m/s");
			}
		}

		// ── A watched character ──

		[Test]
		public void AWatchedCharacterSwimsAtTheMovementsOwnThresholds()
		{
			const float h = 1.6f, still = 10f;
			float enterFeet = still - Constants.Character.SwimEnterSubmersion * h;
			float exitFeet = still - Constants.Character.SwimExitSubmersion * h;
			Assert.That(ObservedMotion.Swimming(false, still, enterFeet + 0.01f, h), Is.False, "wading, just short of the enter mark");
			Assert.That(ObservedMotion.Swimming(false, still, enterFeet - 0.01f, h), Is.True, "past it");
			float between = (enterFeet + exitFeet) * 0.5f;
			Assert.That(ObservedMotion.Swimming(true, still, between, h), Is.True, "between the marks a swimmer keeps swimming");
			Assert.That(ObservedMotion.Swimming(false, still, between, h), Is.False, "and a wader keeps wading");
			Assert.That(ObservedMotion.Swimming(true, still, exitFeet + 0.01f, h), Is.False, "out past the exit mark");
			Assert.That(ObservedMotion.Swimming(true, float.NaN, 0f, h), Is.False, "no water");
		}

		[Test]
		public void AWatchedCharacterIsOnALadderOnlyWhereAClimberWouldHang()
		{
			var ladder = new SceneClimbable
			{
				Kind = SceneClimbableKind.Ladder,
				Bottom = new Vector3(0f, 0f, 0f),
				Top = new Vector3(0f, 4f, 0f),
				Out = new Vector3(0f, 0f, -1f),
				TopExit = new Vector3(0f, 0f, 1f),
				HalfWidth = 0.25f,
			};
			if (!ClimbingRules.IsValid(in ladder))
			{
				Assert.Inconclusive("this ladder is not valid under ClimbingRules; the fixture needs updating to its rules");
			}
			Assert.That(ObservedMotion.OnClimbable(in ladder, new Vector3(0f, 2f, -0.5f), 0.3f), Is.True, "hanging off its face");
			Assert.That(ObservedMotion.OnClimbable(in ladder, new Vector3(0f, 2f, -2.5f), 0.3f), Is.False, "two metres off it");
			Assert.That(ObservedMotion.OnClimbable(in ladder, new Vector3(0f, 6f, -0.5f), 0.3f), Is.False, "above its top");
			Assert.That(ObservedMotion.OnClimbable(in ladder, new Vector3(0f, -1f, -0.5f), 0.3f), Is.False, "below its foot");
		}

		// ── Ethan is gone (source scans) ──

		private static readonly string[] Bodies = { "HumanoidMale", "HumanoidFemale" };
		private static string Model(string body) => $"Assets/Prefabs/Client/Models/{body}/{body}.fbx";
		private static string Prefab(string body) => $"Assets/Prefabs/Client/Models/{body}/{body}.prefab";
		private const string EthanFolder = "Assets/Prefabs/Client/Models/EthanCharacter";
		private const string EthanPrefabGuid = "7737647c22c1fc64a88d5cd030c352ce";
		private const string EthanControllerGuid = "e2cf68ff4b1ffda45a77f7307dd789b9";
		private const string EthanModelGuid = "b235179bd2a63d1468dd430670338c55";

		private static string Guid(string path) => Regex.Match(ProjectFiles.ReadAllText(path + ".meta"), @"guid: (\w+)").Groups[1].Value;

		[TestCaseSource(nameof(Bodies))]
		public void TheModelIsRiggedOnTheMasterSkeleton(string body)
		{
			string text = Encoding.ASCII.GetString(File.ReadAllBytes(ProjectFiles.Path(Model(body))));
			string[] required =
			{
				SkeletonBones.Root, SkeletonBones.Hips, SkeletonBones.Spine, SkeletonBones.Chest, SkeletonBones.Neck, SkeletonBones.Head,
				SkeletonBones.LeftShoulder, SkeletonBones.LeftUpperArm, SkeletonBones.LeftLowerArm, SkeletonBones.LeftHand,
				SkeletonBones.RightShoulder, SkeletonBones.RightUpperArm, SkeletonBones.RightLowerArm, SkeletonBones.RightHand,
				SkeletonBones.LeftUpperLeg, SkeletonBones.LeftLowerLeg, SkeletonBones.LeftFoot,
				SkeletonBones.RightUpperLeg, SkeletonBones.RightLowerLeg, SkeletonBones.RightFoot,
			};
			foreach (string bone in required)
			{
				// FBX node names are stored length-prefixed ("Model::<name>" in ASCII FBX, the bare name in binary).
				Assert.That(text.Contains(bone), Is.True, $"the model has no '{bone}' bone: armour and proportions bind by these names");
			}
			Assert.That(text.Contains("LeftArm\0") || text.Contains("LeftUpLeg"), Is.False, "the rig tool's own names are not shipped");
		}

		[Test]
		public void EveryPlayableRaceHasABodyForEachGender()
		{
			foreach (string race in new[] { "Human", "Elf", "Orc" })
			{
				string text = ProjectFiles.ReadAllText($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{race}.asset");
				Match placeholder = Regex.Match(text, @"PlaceholderModel:\s*\n\s*m_AssetGUID: (\w+)");
				Assert.That(placeholder.Success, Is.True, race);
				Assert.That(placeholder.Groups[1].Value, Is.EqualTo(Guid(Prefab("HumanoidMale"))), $"{race} stands in the male body until a character's own has loaded");
				string sets = Regex.Match(text, @"GenderedModels:.*?\n  \w", RegexOptions.Singleline).Value;
				// A race with a head of its own wears it on a variant of the shared body.
				string male = race == "Human" ? Prefab("HumanoidMale") : $"Assets/Prefabs/Client/Models/Races/{race}/{race}Male.prefab";
				string female = race == "Human" ? Prefab("HumanoidFemale") : $"Assets/Prefabs/Client/Models/Races/{race}/{race}Female.prefab";
				Assert.That(sets, Does.Match(@"Gender: 1\s+ModelReferences:\s+- m_AssetGUID: " + Guid(male)), $"{race} has the male body");
				Assert.That(sets, Does.Match(@"Gender: 2\s+ModelReferences:\s+- m_AssetGUID: " + Guid(female)), $"{race} has the female body");
			}
		}

		[Test]
		public void AModelForEachGenderIsSelectable_AndNothingElse()
		{
			var race = ScriptableObject.CreateInstance<RaceTemplate>();
			try
			{
				var model = new UnityEngine.AddressableAssets.AssetReference("1d15572bf12df43ab8e7ed6bb68b8857");
				race.PlaceholderModel = model;
				Assert.That(race.IsSelectableModel(CharacterGender.Male, 0), Is.True, "a race with only a placeholder still has a body");
				Assert.That(race.IsSelectableModel(CharacterGender.Male, 1), Is.False);
				race.GenderedModels.Add(new GenderedRaceModelSet { Gender = CharacterGender.Female, ModelReferences = { model, model } });
				Assert.That(race.GetSelectableModelCount(CharacterGender.Female), Is.EqualTo(2));
				Assert.That(race.IsSelectableModel(CharacterGender.Female, 1), Is.True);
				Assert.That(race.IsSelectableModel(CharacterGender.Female, 2), Is.False, "past the gender's own models");
				Assert.That(race.IsSelectableModel(CharacterGender.Female, -1), Is.False);
				Assert.That(race.IsSelectableModel(CharacterGender.Unspecified, 0), Is.False, "a character has a gender");
				Assert.That(race.IsSelectableModel((CharacterGender)7, 0), Is.False, "a client may send any byte");
			}
			finally
			{
				Object.DestroyImmediate(race);
			}
		}

		[Test]
		public void ADeathIsTheSameOnEveryClient_AndNotAlwaysTheSameDeath()
		{
			var set = ScriptableObject.CreateInstance<CharacterAnimationSet>();
			AnimationClip back = new AnimationClip(), face = new AnimationClip(), side = new AnimationClip(), water = new AnimationClip();
			try
			{
				Assert.That(CharacterBody.DeathClip(set, 1, false), Is.Null, "a set without a death keeps standing in for it");
				set.Death = back;
				Assert.That(CharacterBody.DeathClip(set, 5, true), Is.SameAs(back), "no death in water: it falls as on land");
				set.DeathForward = face;
				set.DeathSide = side;
				set.DeathWater = water;
				var seen = new Dictionary<AnimationClip, int>();
				for (long id = 1; id <= 300; ++id)
				{
					AnimationClip clip = CharacterBody.DeathClip(set, id, false);
					Assert.That(CharacterBody.DeathClip(set, id, false), Is.SameAs(clip));
					Assert.That(CharacterBody.DeathClip(set, id, true), Is.SameAs(water));
					seen.TryGetValue(clip, out int count);
					seen[clip] = count + 1;
				}
				Assert.That(seen.Keys, Is.EquivalentTo(new[] { back, face, side }));
				Assert.That(seen.Values.Min(), Is.GreaterThan(60), "each about as often as the others");
			}
			finally
			{
				foreach (Object made in new Object[] { set, back, face, side, water })
				{
					Object.DestroyImmediate(made);
				}
			}
		}

		[Test]
		public void NothingRefersToEthanAnyMore()
		{
			Assert.That(Directory.Exists(EthanFolder), Is.False, "Ethan's folder is gone");
			string[] kinds = { ".prefab", ".unity", ".asset", ".mat", ".controller" };
			var users = Directory.EnumerateFiles(ProjectFiles.Folder("Assets"), "*.*", SearchOption.AllDirectories)
				.Where(path => kinds.Contains(Path.GetExtension(path)))
				.Where(path =>
				{
					string text = ProjectFiles.ReadAllText(path);
					return text.Contains(EthanPrefabGuid) || text.Contains(EthanControllerGuid) || text.Contains(EthanModelGuid);
				})
				.ToArray();
			Assert.That(users, Is.Empty, "assets still naming Ethan's prefab, model or controller");
		}

		[Test]
		public void EveryNpcThatHadEthanIsAnimated()
		{
			string controller = Guid("Assets/FishMMO/Shared/Implementation/Entity/Animation/CharacterAnimationController.cs");
			string male = Guid(Prefab("HumanoidMale"));
			string[] npcs =
			{
				"Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc.prefab",
				"Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc warrior.prefab",
				"Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc mage.prefab",
				"Assets/Prefabs/Shared/Entity/NPCs/Pets/a lesser fire elemental.prefab",
				"Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/Banker/HumanBanker.prefab",
				"Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/Merchants/GeneralGoods/HumanGeneralMerchant.prefab",
				"Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/AbilityCrafter/HumanAbilityCrafter.prefab",
			};
			foreach (string npc in npcs)
			{
				string text = ProjectFiles.ReadAllText(npc);
				Assert.That(text.Contains(controller), Is.True, $"{Path.GetFileNameWithoutExtension(npc)} has an animation controller");
				Assert.That(text.Contains(male), Is.True, $"{Path.GetFileNameWithoutExtension(npc)} wears the male humanoid");
			}
		}

		[TestCaseSource(nameof(Bodies))]
		public void TheCharacterPrefabCarriesItsClips(string body)
		{
			string prefab = ProjectFiles.ReadAllText(Prefab(body));
			Assert.That(prefab.Contains(Guid("Assets/FishMMO/Shared/Implementation/Entity/Animation/CharacterModel.cs")), Is.True, "it is marked as a character model");
			string set = ProjectFiles.ReadAllText($"Assets/Prefabs/Client/Models/{body}/{body} Animations.asset");
			int fromModel = Regex.Matches(set, Guid(Model(body))).Count;
			Assert.That(fromModel, Is.GreaterThanOrEqualTo(17), "the strokes, tread, climb, punches, cast, guard, parry, roll, deaths, sits and ride come from the model");
			// The clip slots, not the m_ header every asset carries (its prefab links are {fileID: 0} by nature).
			string[] empty = Regex.Matches(set, @"^  ([A-Z]\w*): \{fileID: 0\}", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
			Assert.That(empty, Is.Empty, "no clip slot is empty");
		}
	}
}
