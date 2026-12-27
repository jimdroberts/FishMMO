using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Things held in a hand (a torch, a sword, a shield): the models they show, how a body's hands take them, the raised
	/// torch, and what a guard carries.
	/// </summary>
	[TestFixture]
	public class HeldItemTests
	{
		private readonly List<Object> made = new List<Object>();

		[TearDown]
		public void Clear()
		{
			foreach (Object thing in made)
			{
				if (thing != null)
				{
					Object.DestroyImmediate(thing);
				}
			}
			made.Clear();
		}

		private static EquippableItemTemplate Item(string name) => AssetDatabase.FindAssets("t:EquippableItemTemplate")
			.Select(AssetDatabase.GUIDToAssetPath).Where(path => Path.GetFileNameWithoutExtension(path) == name)
			.Select(AssetDatabase.LoadAssetAtPath<EquippableItemTemplate>).FirstOrDefault();

		private Animator Body(HumanoidModel body)
		{
			GameObject model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(body.PrefabPath));
			made.Add(model);
			return model.GetComponentInChildren<Animator>();
		}

		private GameObject Hold(Animator body, string name, bool left)
		{
			EquippableItemTemplate item = Item(name);
			Assert.That(item, Is.Not.Null, name);
			string path = AssetDatabase.GUIDToAssetPath(item.GetEquipmentMesh(CharacterGender.Male, 0).AssetGUID);
			GameObject held = EquipmentVisualAttach.AttachHeld(AssetDatabase.LoadAssetAtPath<GameObject>(path), item, body.transform, left, out Mesh baked);
			Assert.That(held, Is.Not.Null, name);
			Assert.That(baked, Is.Null, "a held model is no skinned one");
			made.Add(held);
			return held;
		}

		[Test]
		public void TheLightSlot_IsEleven_AndHoldsATorch()
		{
			Assert.That((int)ItemSlot.LightSource, Is.EqualTo(11));
			Assert.That(ItemSlotNames.DisplayName(ItemSlot.LightSource), Is.EqualTo("Light"));
			var torch = Item("Torch") as LightSourceTemplate;
			Assert.That(torch, Is.Not.Null);
			Assert.That(torch.Slot, Is.EqualTo(ItemSlot.LightSource));
			Assert.That(torch.Intensity * torch.Range, Is.GreaterThan(0f));
		}

		[Test]
		public void Hands_AreMirrored_AndTheGripIsAFistsReach([Values(CharacterGender.Male, CharacterGender.Female)] CharacterGender gender)
		{
			Animator body = Body(gender == CharacterGender.Male ? HumanoidModel.Male : HumanoidModel.Female);
			HandGrip left = HandGrip.Of(body, true), right = HandGrip.Of(body, false);
			Assert.That(left, Is.Not.Null);
			Assert.That(right, Is.Not.Null);
			foreach (HandGrip grip in new[] { left, right })
			{
				Assert.That(grip.Fingers.Length, Is.EqualTo(grip.Fist.Length));
				Assert.That(grip.Fingers, Has.None.Null);
				float reach = Vector3.Distance(grip.Hand.TransformPoint(grip.Point), grip.Hand.position);
				Assert.That(reach, Is.InRange(0.04f, 0.16f), "metres from the wrist to the middle of the fist");
			}
			// At rest the arms are held out alike, so what one hand holds is the other's mirror image.
			Vector3 Mirror(Vector3 v) => new Vector3(-v.x, v.y, v.z);
			Vector3 Up(HandGrip grip) => body.transform.InverseTransformDirection(grip.Hand.rotation * grip.Turn * Vector3.up);
			Vector3 Ahead(HandGrip grip) => body.transform.InverseTransformDirection(grip.Hand.rotation * grip.Turn * Vector3.forward);
			Assert.That(Vector3.Angle(Up(left), Mirror(Up(right))), Is.LessThan(12f));
			Assert.That(Vector3.Angle(Ahead(left), Mirror(Ahead(right))), Is.LessThan(12f));
		}

		/// <summary>The least distance from a line through the fist's middle, along the haft, to a bone.</summary>
		private static float FromHaft(HandGrip grip, Vector3 from, Vector3 to)
		{
			Vector3 middle = grip.Hand.TransformPoint(grip.Point), haft = grip.Hand.rotation * grip.Turn * Vector3.up;
			float least = float.MaxValue;
			for (int i = 0; i <= 20; i++)
			{
				least = Mathf.Min(least, Vector3.ProjectOnPlane(Vector3.Lerp(from, to, i / 20f) - middle, haft).magnitude);
			}
			return least;
		}

		[Test]
		public void AFist_LiesRoundTheHaft_WithTheThumbOverTheFingers([Values(CharacterGender.Male, CharacterGender.Female)] CharacterGender gender, [Values(true, false)] bool left)
		{
			Animator body = Body(gender == CharacterGender.Male ? HumanoidModel.Male : HumanoidModel.Female);
			HandGrip grip = HandGrip.Of(body, left);
			for (int i = 0; i < grip.Fingers.Length; i++)
			{
				grip.Fingers[i].localRotation = grip.Fist[i];
			}
			HumanBodyBones first = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
			Transform[] Joints(int finger) => Enumerable.Range(0, 3).Select(joint => HumanoidBones.Find(body, body.transform, first + finger * 3 + joint)).Where(joint => joint != null).ToArray();
			Transform[] middle = Joints(2), thumb = Joints(0);
			Assert.That(middle.Length, Is.EqualTo(3));
			Assert.That(thumb.Length, Is.GreaterThan(1));
			for (int i = 0; i < 2; i++)
			{
				Assert.That(FromHaft(grip, middle[i].position, middle[i + 1].position), Is.InRange(HandGrip.HaftRadius + 0.004f, HandGrip.HaftRadius + 0.013f), $"finger bone {i} touches the haft and does not go into it");
			}
			Vector3 fist = grip.Hand.TransformPoint(grip.Point);
			Vector3 Seen(Vector3 at) => Quaternion.Inverse(grip.Hand.rotation * grip.Turn) * (at - fist);
			// Palm-ward is away from the back of the hand.
			Assert.That(Vector3.Dot(Seen(middle[2].position), -grip.Back), Is.GreaterThan(0.01f), "the fingers come round the far side of the haft");
			Assert.That(FromHaft(grip, thumb[0].position, thumb[1].position), Is.GreaterThan(HandGrip.HaftRadius), "the thumb goes round the haft, not through it");
			Assert.That(Seen(thumb[1].position).z, Is.LessThan(-0.01f), "on the wrist's side");
			Assert.That(Seen(thumb[1].position).y, Is.GreaterThan(0.02f), "above the fingers' middle");
		}

		[Test]
		public void ARaisedTorch_StandsUp_AheadOfItsShoulder([Values(true, false)] bool left)
		{
			Animator body = Body(HumanoidModel.Male);
			var torch = (LightSourceTemplate)Item("Torch");
			GameObject held = Hold(body, "Torch", left);
			var pose = new HoldingPose(body);
			for (int i = 0; i < 60; i++)
			{
				pose.Restore();
				pose.Apply(body.transform, left ? HandHold.Raised : HandHold.Free, left ? HandHold.Free : HandHold.Raised, 1f, 1f / 30f);
			}
			Vector3 flame = body.transform.InverseTransformPoint(held.transform.TransformPoint(torch.FlamePoint));
			Vector3 grip = body.transform.InverseTransformPoint(held.transform.position);
			Assert.That(Vector3.Angle(flame - grip, Vector3.up), Is.LessThan(25f), "the flame is over the hand");
			Assert.That(flame.z, Is.GreaterThan(0.2f), "ahead of the face");
			Assert.That(left ? -flame.x : flame.x, Is.GreaterThan(0.2f), "out to its own side");
			Assert.That(flame.y, Is.InRange(1.2f, 1.9f), "about head height");

			Quaternion raised = body.transform.rotation;
			pose.Restore();
			pose.Apply(body.transform, HandHold.Free, HandHold.Free, 1f, 100f);
			Assert.That(body.transform.rotation, Is.EqualTo(raised), "the figure itself is not turned");
		}

		/// <summary>How far the hand is bent off the line of its forearm, degrees.</summary>
		private static float WristBend(HandGrip grip, Transform forearm)
		{
			return Vector3.Angle(grip.Hand.position - forearm.position, grip.Hand.rotation * grip.Palm * Vector3.forward);
		}

		[Test]
		public void AHandThatHolds_GoesOnFromItsForearm_PalmToTheBody([Values(HandHold.Raised, HandHold.Closed)] HandHold hold, [Values(true, false)] bool left)
		{
			Animator body = Body(HumanoidModel.Male);
			Transform upper = HumanoidBones.Find(body, body.transform, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
			Transform forearm = HumanoidBones.Find(body, body.transform, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
			HandGrip grip = HandGrip.Of(body, left);
			// The arm at the side, a little bent.
			upper.rotation = Quaternion.FromToRotation(forearm.position - upper.position, Vector3.down) * upper.rotation;
			forearm.rotation = Quaternion.FromToRotation(grip.Hand.position - forearm.position, new Vector3(0f, -1f, 0.2f)) * forearm.rotation;
			var pose = new HoldingPose(body);
			for (int i = 0; i < 60; i++)
			{
				pose.Restore();
				pose.Apply(body.transform, left ? hold : HandHold.Free, left ? HandHold.Free : hold, 1f, 1f / 30f);
			}
			Assert.That(WristBend(grip, forearm), Is.LessThan(32f), "a wrist does not fold to hold a thing up");
			Vector3 palm = body.transform.InverseTransformDirection(grip.Hand.rotation * grip.Palm * -grip.Back);
			Assert.That(left ? palm.x : -palm.x, Is.GreaterThan(0.8f), "the palm faces the body");
			Vector3 haft = body.transform.InverseTransformDirection(grip.Hand.rotation * grip.Turn * Vector3.up);
			if (hold == HandHold.Raised)
			{
				Assert.That(haft.y, Is.GreaterThan(0.95f), "a torch stands up");
			}
			else
			{
				Assert.That(haft.z, Is.GreaterThan(0.6f), "a blade goes ahead");
				Assert.That(haft.y, Is.InRange(-0.75f, -0.3f), "its tip lower than the hand");
				Assert.That(Mathf.Abs(haft.x), Is.LessThan(0.2f), "and not out to the side");
			}
		}

		[Test]
		public void AShield_FacesOutFromTheArm_AndASwordPointsPastTheThumb()
		{
			Animator body = Body(HumanoidModel.Male);
			HandGrip left = HandGrip.Of(body, true);
			GameObject shield = Hold(body, "Test Shield", true), sword = Hold(body, "Test Sword", false);
			// The palm is where the fingers close to: the shield's face looks the other way.
			Vector3 palm = left.Hand.rotation * left.Turn * -left.Back;
			Assert.That(Vector3.Angle(shield.transform.forward, -palm), Is.EqualTo(EquipmentVisualAttach.ShieldAhead).Within(1f));
			Assert.That(shield.GetComponent<MeshFilter>().sharedMesh.bounds.min.z, Is.GreaterThan(-0.03f), "nothing but the bar in the fist is this side of the knuckles");
			Assert.That(shield.GetComponent<MeshFilter>().sharedMesh.bounds.max.z, Is.GreaterThan(0.1f), "the face is past them");
			Bounds blade = sword.GetComponent<MeshFilter>().sharedMesh.bounds;
			Assert.That(blade.max.y, Is.GreaterThan(0.6f), "the blade goes up from the grip");
			Assert.That(blade.min.y, Is.InRange(-0.2f, -0.05f), "and the pommel is just under it");
			Assert.That(sword.transform.lossyScale.x, Is.EqualTo(1f).Within(0.01f), "at its own size");
			Assert.That(EquipmentVisualAttach.InLeftHand(Item("Test Shield")), Is.True);
			Assert.That(EquipmentVisualAttach.InLeftHand(Item("Test Sword")), Is.False);
		}

		[Test]
		public void AShield_KeepsClearOfTheArmThatHoldsIt([Values(CharacterGender.Male, CharacterGender.Female)] CharacterGender gender, [Values(0f, 0.2f, 1f, 4f)] float ahead)
		{
			Animator body = Body(gender == CharacterGender.Male ? HumanoidModel.Male : HumanoidModel.Female);
			Transform upper = HumanoidBones.Find(body, body.transform, HumanBodyBones.LeftUpperArm), forearm = HumanoidBones.Find(body, body.transform, HumanBodyBones.LeftLowerArm);
			HandGrip grip = HandGrip.Of(body, true);
			// The arm at the side, its forearm from hanging to level.
			upper.rotation = Quaternion.FromToRotation(forearm.position - upper.position, new Vector3(-0.15f, -1f, 0f)) * upper.rotation;
			forearm.rotation = Quaternion.FromToRotation(grip.Hand.position - forearm.position, new Vector3(0f, -1f, ahead)) * forearm.rotation;
			GameObject shield = Hold(body, "Test Shield", true);
			var pose = new HoldingPose(body);
			for (int i = 0; i < 60; i++)
			{
				pose.Restore();
				pose.Apply(body.transform, HandHold.Closed, HandHold.Free, 1f, 1f / 30f);
			}
			// The flat of its back, behind the rim.
			Vector3[] wood = shield.GetComponent<MeshFilter>().sharedMesh.vertices;
			float back = wood.Where(at => new Vector2(at.x, at.y).magnitude > 0.2f).Min(at => at.z);
			float closest = float.MaxValue;
			int seen = 0;
			foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
			{
				var posed = new Mesh();
				made.Add(posed);
				skin.BakeMesh(posed, true);
				Vector3[] points = posed.vertices;
				BoneWeight[] weights = skin.sharedMesh.boneWeights;
				for (int i = 0; i < points.Length; i++)
				{
					Transform bone = skin.bones[weights[i].boneIndex0];
					if (bone != forearm && bone != grip.Hand && !grip.Fingers.Contains(bone))
					{
						continue;
					}
					Vector3 at = shield.transform.InverseTransformPoint(skin.transform.TransformPoint(points[i]));
					if (new Vector2(at.x, at.y).magnitude < 0.3f)
					{
						seen++;
						closest = Mathf.Min(closest, back - at.z);
					}
				}
			}
			Assert.That(seen, Is.GreaterThan(50), "the arm's skin was found");
			TestContext.WriteLine($"{gender} forearm {ahead}: {closest * 1000f:0.0} mm clear");
			Assert.That(closest, Is.GreaterThan(0.006f), "room for a sleeve between the arm and the shield");
		}

		[TestCase(false, false, false, false, false)]
		[TestCase(false, false, true, true, false)]
		[TestCase(false, true, true, false, true)]
		[TestCase(false, true, false, false, true)]
		[TestCase(true, true, true, false, false)]
		public void AGuard_CarriesALightInTheDark_AndAWeaponInAFight(bool dead, bool fighting, bool dark, bool light, bool weapon)
		{
			GuardGear.Wants(dead, fighting, dark, out bool torch, out bool sword);
			Assert.That((torch, sword), Is.EqualTo((light, weapon)));
		}

		[Test]
		public void EveryGuard_HasItsGear()
		{
			string[] guards = HeldModelImporter.GuardPaths().ToArray();
			Assert.That(guards.Length, Is.GreaterThan(10));
			foreach (string path in guards)
			{
				var gear = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<GuardGear>();
				Assert.That(gear, Is.Not.Null, path);
				Assert.That(gear.Light, Is.Not.Null, path);
				Assert.That(gear.Weapon, Is.Not.Null, path);
			}
		}
	}
}
