using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The room a chosen body takes: a movement capsule as tall as the character and barely wider or narrower, and hitboxes
	/// as thick as the model that is drawn.
	/// </summary>
	[TestFixture]
	public class CharacterBuildTests
	{
		private const float Radius = 0.3f, Standing = 1.6f, Crouched = 0.8f;

		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object o in made)
			{
				Object.DestroyImmediate(o);
			}
			made.Clear();
		}

		private static RaceTemplate Race(string name) =>
			AssetDatabase.LoadAssetAtPath<RaceTemplate>($"Assets/FishMMO/Templates/Entity/Races/Humanoid/{name}.asset");

		private static CharacterFeatures Body(int height = 0, int weight = 0, int muscle = 0) => new CharacterFeatures
		{
			[CharacterFeature.Height] = height,
			[CharacterFeature.Weight] = weight,
			[CharacterFeature.Muscle] = muscle,
		};

		[TestCase("Human")]
		[TestCase("Elf")]
		[TestCase("Orc")]
		public void TheBodyIsAsTallAsItLooks_AndBarelyWider(string name)
		{
			RaceTemplate race = Race(name);
			var plain = new CharacterBuild(default, race);
			float usual = race.BodyHeight / Standing;
			Assert.That(plain.Height, Is.EqualTo(usual).Within(1e-5f));
			Assert.That(plain.Width, Is.EqualTo(usual).Within(1e-5f));
			foreach (int height in new[] { -100, -30, 0, 60, 100 })
			{
				foreach (int weight in new[] { -100, 0, 100 })
				{
					foreach (int muscle in new[] { 0, 100 })
					{
						var build = new CharacterBuild(Body(height, weight, muscle), race);
						Assert.That(build.Height, Is.EqualTo(race.Stature(height)));
						Assert.That(build.Width, Is.InRange(CharacterBuild.Narrowest * usual - 1e-5f, CharacterBuild.Widest * usual + 1e-5f));
					}
				}
			}
			Assert.That(new CharacterBuild(Body(weight: 100), race).Width, Is.GreaterThan(usual));
			Assert.That(new CharacterBuild(Body(weight: -100), race).Width, Is.LessThan(usual));
			// The face and the skin take no room.
			CharacterFeatures face = Body();
			face[CharacterFeature.Skin] = 100;
			face[CharacterFeature.Ears] = 100;
			Assert.That(new CharacterBuild(face, race).Width, Is.EqualTo(plain.Width));
		}

		private KCCController Motor(out KinematicCharacterMotor motor)
		{
			var host = new GameObject("CharacterBuildTests");
			made.Add(host);
			host.SetActive(false);
			host.AddComponent<CapsuleCollider>();
			host.AddComponent<Rigidbody>().isKinematic = true;
			motor = host.AddComponent<KinematicCharacterMotor>();
			var controller = host.AddComponent<KCCController>();
			controller.Motor = motor;
			controller.FullCapsuleHeight = Standing;
			controller.CrouchedCapsuleHeight = Crouched;
			controller.CapsuleBaseOffset = Standing * 0.5f;
			motor.CharacterController = controller;
			host.SetActive(true);
			// EditMode runs no Awake: the motor caches its transform and capsule there.
			typeof(KinematicCharacterMotor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motor, null);
			motor.SetCapsuleDimensions(Radius, Standing, Standing * 0.5f);
			return controller;
		}

		private static void AssertCapsule(KinematicCharacterMotor motor, float radius, float height)
		{
			Assert.That(motor.Capsule.radius, Is.EqualTo(radius).Within(1e-5f));
			Assert.That(motor.Capsule.height, Is.EqualTo(height).Within(1e-5f));
			Assert.That(motor.ColliderHeight, Is.EqualTo(height).Within(1e-5f));
			Assert.That(motor.Capsule.center.y - motor.Capsule.height * 0.5f, Is.Zero.Within(1e-5f), "its feet stay where they stand");
		}

		[Test]
		public void TheCapsuleFollows_StandingAndCrouched_AndAPooledBodyStartsAfresh()
		{
			KCCController controller = Motor(out KinematicCharacterMotor motor);
			controller.SetBodySize(1.08f, 1.1f);
			AssertCapsule(motor, Radius * 1.1f, Standing * 1.08f);

			FieldInfo crouching = typeof(KCCController).GetField("isCrouching", BindingFlags.Instance | BindingFlags.NonPublic);
			MethodInfo apply = typeof(KCCController).GetMethod("ApplyCapsuleDimensions", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool) }, null);
			crouching.SetValue(controller, true);
			apply.Invoke(controller, new object[] { true });
			AssertCapsule(motor, Radius * 1.1f, Crouched * 1.08f);
			controller.SetBodySize(0.92f, 0.9f);
			AssertCapsule(motor, Radius * 0.9f, Crouched * 0.92f);
			crouching.SetValue(controller, false);
			apply.Invoke(controller, new object[] { false });
			AssertCapsule(motor, Radius * 0.9f, Standing * 0.92f);

			for (int i = 0; i < 20; i++)
			{
				controller.SetBodySize(1.08f, 1.1f);
				controller.SetBodySize(1f, 1f);
			}
			Assert.That(motor.Capsule.radius, Is.EqualTo(Radius), "exactly the prefab's, however many wore it before");
			Assert.That(controller.FullCapsuleHeight, Is.EqualTo(Standing));
			Assert.That(controller.CrouchedCapsuleHeight, Is.EqualTo(Crouched));
			Assert.That(controller.CapsuleBaseOffset, Is.EqualTo(Standing * 0.5f));
		}

		[Test]
		public void AHitboxIsAsThickAsItsPartOfTheBody()
		{
			var set = ScriptableObject.CreateInstance<HitboxTrackSet>();
			made.Add(set);
			set.Hitboxes = new[]
			{
				new HitboxDefinition { From = HumanBodyBones.Head, Radius = 0.1f },
				new HitboxDefinition { From = HumanBodyBones.Hips, Radius = 0.1f },
			};
			var girths = new float[HitboxTrackSet.MaxHitboxes];
			new CharacterBuild(Body(height: 100, weight: 100), Race("Human")).Girths(set, girths);
			// The second capsule stands for the first hitbox: the index it carries decides, not its place.
			var capsules = new[] { new HitboxCapsule(Vector3.zero, Vector3.up, 0.1f, 1), new HitboxCapsule(Vector3.zero, Vector3.up, 0.1f, 0) };
			HitboxPoseEvaluator.ToWorld(capsules, 2, Matrix4x4.Scale(Vector3.one * 1.08f), 1.08f, girths);
			Assert.That(capsules[0].B.y, Is.EqualTo(1.08f).Within(1e-5f));
			Assert.That(capsules[0].Radius, Is.EqualTo(0.1f * 1.08f * 1.31f).Within(1e-5f), "a heavy waist");
			Assert.That(capsules[1].Radius, Is.EqualTo(0.1f * 1.08f).Within(1e-5f), "the same head");
		}

		[Test]
		public void AWomansHitboxesAreHerOwn()
		{
			HitboxTrackSet Baked(string sex) => AssetDatabase.LoadAssetAtPath<HitboxTrackSet>($"Assets/FishMMO/Templates/Entity/Hitboxes/Humanoid{sex} Hitboxes.asset");
			HitboxTrackSet male = Baked("Male"), female = Baked("Female");
			Assert.That(male.ModelKey, Is.EqualTo(HitboxTrackLibrary.MaleBody));
			Assert.That(female.ModelKey, Is.EqualTo(HitboxTrackLibrary.FemaleBody));
			Assert.That(female.Hitboxes.Length, Is.EqualTo(male.Hitboxes.Length));
			Assert.That(female.RestHeight, Is.EqualTo(male.RestHeight).Within(0.01f));
			for (int i = 0; i < male.Hitboxes.Length; i++)
			{
				Assert.That(female.Hitboxes[i].From, Is.EqualTo(male.Hitboxes[i].From));
				Assert.That(female.Hitboxes[i].Radius / male.Hitboxes[i].Radius, Is.InRange(0.7f, 0.95f), male.Hitboxes[i].Name);
			}
			foreach (string race in new[] { "Human", "Elf", "Orc" })
			{
				Assert.That(Race(race).HasModelsFor(CharacterGender.Female), Is.True, race);
				Assert.That(Race(race).Prefab.GetComponent<CharacterPositionHistory>().HitboxModelKey, Is.EqualTo(HitboxTrackLibrary.MaleBody), "bound to the male, and given hers when it is worn");
			}
			Assert.That(Race("Dwarf").HasModelsFor(CharacterGender.Female), Is.False, "no body of its own yet");
		}

		private static readonly HumanBodyBones[][] Parts =
		{
			new[] { HumanBodyBones.Hips },
			new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest },
			new[] { HumanBodyBones.LeftUpperArm }, new[] { HumanBodyBones.RightUpperArm },
			new[] { HumanBodyBones.LeftLowerArm }, new[] { HumanBodyBones.RightLowerArm },
			new[] { HumanBodyBones.LeftUpperLeg }, new[] { HumanBodyBones.RightUpperLeg },
			new[] { HumanBodyBones.LeftLowerLeg }, new[] { HumanBodyBones.RightLowerLeg },
			new[] { HumanBodyBones.LeftFoot }, new[] { HumanBodyBones.RightFoot },
		};

		private static readonly Dictionary<HumanBodyBones, HumanBodyBones> Ends = new Dictionary<HumanBodyBones, HumanBodyBones>
		{
			[HumanBodyBones.Hips] = HumanBodyBones.Spine, [HumanBodyBones.Spine] = HumanBodyBones.Chest,
			[HumanBodyBones.Chest] = HumanBodyBones.UpperChest, [HumanBodyBones.UpperChest] = HumanBodyBones.Neck,
			[HumanBodyBones.LeftUpperArm] = HumanBodyBones.LeftLowerArm, [HumanBodyBones.RightUpperArm] = HumanBodyBones.RightLowerArm,
			[HumanBodyBones.LeftLowerArm] = HumanBodyBones.LeftHand, [HumanBodyBones.RightLowerArm] = HumanBodyBones.RightHand,
			[HumanBodyBones.LeftUpperLeg] = HumanBodyBones.LeftLowerLeg, [HumanBodyBones.RightUpperLeg] = HumanBodyBones.RightLowerLeg,
			[HumanBodyBones.LeftLowerLeg] = HumanBodyBones.LeftFoot, [HumanBodyBones.RightLowerLeg] = HumanBodyBones.RightFoot,
			[HumanBodyBones.LeftFoot] = HumanBodyBones.LeftToes, [HumanBodyBones.RightFoot] = HumanBodyBones.RightToes,
		};

		/// <summary>The thickness the hitboxes are given is the one the models' own shapes have.</summary>
		[TestCase(CharacterGender.Male)]
		[TestCase(CharacterGender.Female)]
		public void TheThicknessIsTheModels(CharacterGender gender)
		{
			RaceTemplate race = Race("Human");
			string path = $"Assets/Prefabs/Client/Models/Humanoid{gender}/Humanoid{gender}.fbx";
			var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
			made.Add(root);
			var animator = root.GetComponent<Animator>();
			SkinnedMeshRenderer skin = null;
			foreach (SkinnedMeshRenderer part in root.GetComponentsInChildren<SkinnedMeshRenderer>())
			{
				skin = part.name.EndsWith("_Body") ? part : skin;
			}
			Mesh mesh = skin.sharedMesh;
			Vector3[] rest = mesh.vertices;
			BoneWeight[] weights = mesh.boneWeights;
			foreach ((string shape, CharacterFeatures features) in new[]
			{
				(CharacterModel.Thin, Body(weight: -100)), (CharacterModel.Heavy, Body(weight: 100)), (CharacterModel.Muscular, Body(muscle: 100)),
			})
			{
				int at = mesh.GetBlendShapeIndex(shape);
				Assert.That(at, Is.GreaterThanOrEqualTo(0), shape);
				var moved = new Vector3[rest.Length];
				mesh.GetBlendShapeFrameVertices(at, mesh.GetBlendShapeFrameCount(at) - 1, moved, null, null);
				var build = new CharacterBuild(features, race);
				foreach (HumanBodyBones[] part in Parts)
				{
					// Each bone's own ratio, and their mean: the trunk's one hitbox stands for three.
					float ratio = 0f;
					foreach (HumanBodyBones bone in part)
					{
						Transform from = animator.GetBoneTransform(bone);
						int index = System.Array.IndexOf(skin.bones, from);
						Vector3 a = mesh.bindposes[index].inverse.MultiplyPoint3x4(Vector3.zero);
						int end = System.Array.IndexOf(skin.bones, animator.GetBoneTransform(Ends[bone]));
						Vector3 along = (mesh.bindposes[end].inverse.MultiplyPoint3x4(Vector3.zero) - a).normalized;
						float before = 0f, after = 0f;
						for (int v = 0; v < rest.Length; v++)
						{
							if (weights[v].boneIndex0 == index)
							{
								before += Vector3.ProjectOnPlane(rest[v] - a, along).magnitude;
								after += Vector3.ProjectOnPlane(rest[v] + moved[v] - a, along).magnitude;
							}
						}
						ratio += after / before / part.Length;
					}
					Assert.That(build.Girth(part[0]), Is.EqualTo(ratio).Within(0.08f), $"{shape} {part[0]}");
				}
			}
		}
	}
}
