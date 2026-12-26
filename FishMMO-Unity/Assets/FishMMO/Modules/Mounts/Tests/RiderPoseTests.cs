using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A rider set on a mount that names the points it holds one by (<see cref="RiderPose"/>): the hips on the saddle, the feet
	/// in the stirrups, the fists on the reins, for both bodies and through every gait.
	/// </summary>
	[TestFixture]
	public class RiderPoseTests
	{
		private static readonly string[] Bodies = { "HumanoidMale", "HumanoidFemale" };

		private readonly List<GameObject> made = new List<GameObject>();
		private Transform root;
		private Animator animator;
		private CharacterAnimationSet set;
		private RiderPose pose;
		private RiderSeat seat;
		private float height;

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject one in made)
			{
				Object.DestroyImmediate(one);
			}
			made.Clear();
		}

		private Transform Bone(HumanBodyBones bone) => HumanoidBones.Find(animator, animator.transform, bone);

		private Transform Point(string name, float x, float y, float z)
		{
			Transform point = new GameObject(name).transform;
			point.SetParent(root, false);
			point.localPosition = new Vector3(x, y, z);
			return point;
		}

		/// <summary>The body in its ride clip, over a horse's saddle, stirrups and reins, turned off the world's axes.</summary>
		private void Seat(string body)
		{
			string path = $"Assets/Prefabs/Client/Models/{body}/{body}.prefab";
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			Assert.That(prefab, Is.Not.Null, path);
			root = new GameObject("RiderPoseTests").transform;
			made.Add(root.gameObject);
			root.SetPositionAndRotation(new Vector3(4f, 2f, -3f), Quaternion.Euler(0f, 37f, 0f));
			CharacterModel model = Object.Instantiate(prefab, root).GetComponentInChildren<CharacterModel>(true);
			animator = model.GetComponent<Animator>();
			set = model.Animations;
			Assert.That(CharacterBody.RestExtent(model.transform, out float bottom, out float top), Is.True);
			height = top - bottom;
			set.Ride.SampleAnimation(animator.gameObject, 0f);
			seat = new RiderSeat
			{
				Saddle = Point("Saddle", 0f, 1.525f, 0f),
				LeftStirrup = Point("LeftStirrup", -0.38f, 0.9f, 0.1f),
				RightStirrup = Point("RightStirrup", 0.38f, 0.9f, 0.1f),
				LeftRein = Point("LeftRein", -0.08f, 1.74f, 0.33f),
				RightRein = Point("RightRein", 0.08f, 1.74f, 0.33f),
			};
			pose = new RiderPose(animator, animator.transform, height);
			Assert.That(pose.Valid, Is.True, "the body has the bones a rider is posed by");
		}

		private Vector3 Middle(HumanBodyBones a, HumanBodyBones b) => (Bone(a).position + Bone(b).position) * 0.5f;

		private static readonly MountGait[] Gaits = { MountGait.Idle, MountGait.Walk, MountGait.Trot, MountGait.Gallop };

		[Test, Combinatorial]
		public void TheRiderSitsTheSaddle_StandsInTheStirrups_AndHoldsTheReins(
			[ValueSource(nameof(Bodies))] string body, [ValueSource(nameof(Gaits))] MountGait gait, [Values(0f, 0.25f, 0.5f)] float stride)
		{
			Seat(body);
			MountGaits.AskOfRider(gait, stride, out seat.Lean, out seat.Rise, out seat.Ahead);
			pose.Apply(in seat, root, 1f);

			float scale = height / RiderPose.KeyedHeight;
			Vector3 sit = seat.Saddle.position + (root.up * seat.Rise + root.forward * seat.Ahead) * scale;
			Assert.That(Vector3.Distance(Middle(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg), sit), Is.LessThan(0.005f), "the hips are on the saddle");
			foreach (bool left in new[] { true, false })
			{
				string side = left ? "left" : "right";
				Transform rein = left ? seat.LeftRein : seat.RightRein;
				Vector3 fist = Middle(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal, left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
				Assert.That(Vector3.Distance(fist, rein.position), Is.LessThan(0.02f), $"the {side} fist closes on its rein");
				Vector3 shoulder = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
				Vector3 elbow = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
				Vector3 wrist = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
				Vector3 knuckle = Bone(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
				Vector3 thumb = Vector3.ProjectOnPlane(Bone(left ? HumanBodyBones.LeftThumbIntermediate : HumanBodyBones.RightThumbIntermediate).position - wrist, knuckle - wrist);
				Vector3 curled = Bone(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal).position - knuckle;
				Vector3 across = Vector3.Cross(knuckle - wrist, curled).normalized;
				Assert.That(Mathf.Abs(Vector3.Dot(across, root.up)), Is.GreaterThan(0.8f), $"the {side} fist is upright, as one holding a rein is");
				// A closed fist folds the thumb over the fingers, so it points across more than up.
				Assert.That(Vector3.Dot(thumb.normalized, root.up), Is.GreaterThan(0.1f), $"the {side} fist has its thumb on top");
				Assert.That(Vector3.Dot((knuckle - wrist).normalized, root.forward), Is.GreaterThan(0.6f), $"the {side} knuckles are ahead");
				float bend = Vector3.Angle(elbow - shoulder, wrist - elbow);
				Assert.That(bend, Is.InRange(25f, 130f), $"the {side} elbow is bent, neither locked nor folded shut");
				Assert.That(Vector3.Dot(elbow - shoulder, root.up), Is.LessThan(0f), $"the {side} elbow hangs");
				Vector3 ankle = Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
				Vector3 tread = (left ? seat.LeftStirrup : seat.RightStirrup).position;
				Assert.That(Vector3.Distance(ankle, tread), Is.LessThan(0.17f * scale), $"the {side} foot stands in its stirrup");
				Vector3 knee = Bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position;
				Assert.That(Vector3.Dot(knee - sit, root.forward), Is.GreaterThan(0.1f), $"the {side} knee is ahead of the hips");
			}
			// Wherever the back is, the eyes are up.
			Vector3 gaze = Bone(HumanBodyBones.Head).position - Bone(HumanBodyBones.Neck).position;
			Assert.That(Vector3.Dot(gaze.normalized, root.up), Is.GreaterThan(0.7f), "the head is carried upright");
		}

		[TestCaseSource(nameof(Bodies))]
		public void SetAgainWithoutTheAnimationBetween_ItStaysAsItWas(string body)
		{
			Seat(body);
			seat.Lean = 30f;
			seat.BackPitch = 10f;
			pose.Apply(in seat, root, 1f);
			Vector3 head = Bone(HumanBodyBones.Head).position;
			Vector3 hand = Bone(HumanBodyBones.LeftHand).position;
			for (int i = 0; i < 20; i++)
			{
				pose.Apply(in seat, root, 1f);
			}
			Assert.That(Vector3.Distance(Bone(HumanBodyBones.Head).position, head), Is.LessThan(0.002f), "the lean is not added to itself");
			Assert.That(Vector3.Distance(Bone(HumanBodyBones.LeftHand).position, hand), Is.LessThan(0.002f));

			// And a fresh pose from the animation is taken as it comes.
			set.Ride.SampleAnimation(animator.gameObject, 0f);
			pose.Apply(in seat, root, 1f);
			Assert.That(Vector3.Distance(Bone(HumanBodyBones.Head).position, head), Is.LessThan(0.002f));
		}

		/// <summary>
		/// Clips and the seat turn joints and carry the hips, and nothing else: a bone that also moved or grew, and passed that
		/// on from one clip to the next, would draw the body and all it wears out into spikes.
		/// </summary>
		[TestCaseSource(nameof(Bodies))]
		public void HoweverLongTheyRide_NoBoneStretches(string body)
		{
			Seat(body);
			Transform hips = Bone(HumanBodyBones.Hips);
			Transform[] bones = hips.GetComponentsInChildren<Transform>(true);
			var lengths = new float[bones.Length];
			var scales = new Vector3[bones.Length];
			for (int i = 0; i < bones.Length; i++)
			{
				lengths[i] = bones[i].localPosition.magnitude;
				scales[i] = bones[i].localScale;
			}
			for (int frame = 0; frame < 240; frame++)
			{
				if (frame % 3 != 0)
				{
					AnimationClip clip = frame % 2 == 0 ? set.Ride : set.Walk;
					clip.SampleAnimation(animator.gameObject, frame / 30f % clip.length);
				}
				MountGaits.AskOfRider(Gaits[frame / 20 % Gaits.Length], frame / 24f % 1f, out seat.Lean, out seat.Rise, out seat.Ahead);
				seat.BackPitch = Mathf.Sin(frame * 0.2f) * 15f;
				pose.Apply(in seat, root, 1f);
				for (int i = 0; i < bones.Length; i++)
				{
					Assert.That(Vector3.Distance(bones[i].localScale, scales[i]), Is.LessThan(0.001f), $"{bones[i].name} grew by frame {frame}");
					if (bones[i] != hips)
					{
						Assert.That(bones[i].localPosition.magnitude, Is.EqualTo(lengths[i]).Within(0.002f), $"{bones[i].name} is drawn out by frame {frame}");
					}
				}
			}
		}

		[TestCaseSource(nameof(Bodies))]
		public void AMountWithOnlyASaddle_LeavesTheLegsHanging(string body)
		{
			Seat(body);
			Quaternion thigh = Bone(HumanBodyBones.LeftUpperLeg).rotation;
			seat.LeftStirrup = seat.RightStirrup = seat.LeftRein = seat.RightRein = null;
			seat.Lean = 20f;
			pose.Apply(in seat, root, 1f);
			Assert.That(Quaternion.Angle(Bone(HumanBodyBones.LeftUpperLeg).rotation, thigh), Is.LessThan(0.2f), "the pelvis tips, the legs do not swing with it");
			Assert.That(Vector3.Distance(Middle(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg), seat.Saddle.position), Is.LessThan(0.005f));
		}

		[Test]
		public void ALimbReachesItsTarget_OrAsFarAsItGoes()
		{
			Vector3 middle = RiderPose.Bend(Vector3.zero, new Vector3(0f, -0.4f, 0.1f), Vector3.back, 0.3f, 0.25f, out Vector3 end);
			Assert.That(Vector3.Distance(end, new Vector3(0f, -0.4f, 0.1f)), Is.LessThan(1e-4f));
			Assert.That(middle.magnitude, Is.EqualTo(0.3f).Within(1e-4f));
			Assert.That(Vector3.Distance(middle, end), Is.EqualTo(0.25f).Within(1e-4f));
			Assert.That(middle.z, Is.LessThan(0f), "bent the way it was told");

			middle = RiderPose.Bend(Vector3.zero, Vector3.down * 5f, Vector3.back, 0.3f, 0.25f, out end);
			Assert.That(end.magnitude, Is.EqualTo(0.55f).Within(0.002f), "no further than its length");
			Assert.That(float.IsNaN(middle.x + middle.y + middle.z), Is.False);
		}

		[Test]
		public void AForearmsShareOfAHandsTurn_IsTheTurnAboutItself()
		{
			Assert.That(RiderPose.TwistAbout(Quaternion.AngleAxis(80f, Vector3.right), Vector3.right), Is.EqualTo(80f).Within(0.01f));
			Assert.That(RiderPose.TwistAbout(Quaternion.AngleAxis(-80f, Vector3.right), Vector3.right), Is.EqualTo(-80f).Within(0.01f));
			Assert.That(RiderPose.TwistAbout(Quaternion.AngleAxis(60f, Vector3.up), Vector3.right), Is.EqualTo(0f).Within(0.01f));
		}
	}
}
