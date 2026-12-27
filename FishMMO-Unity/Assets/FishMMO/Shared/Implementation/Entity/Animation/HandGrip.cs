using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// How one hand of a humanoid model closes on something: which way it points, where the middle of its fist is, and how
	/// its fingers bend round a haft. Read from the hand's own bones, so a thing made to one grip sits in any body's hand.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A held model's frame: origin in the middle of its grip, up (+Y) past the thumb (a blade, a flame), ahead (+Z) past the
	/// knuckles. <see cref="Point"/> and <see cref="Turn"/> put that frame in the hand bone's space.
	/// </para>
	/// <para>
	/// The haft lies against the palm and each joint of a finger bends until the finger touches it; the thumb goes round the
	/// other way and lies over the fingers.
	/// </para>
	/// </remarks>
	public sealed class HandGrip
	{
		/// <summary>Half the thickness of what a hand holds, metres: a hilt, a torch's handle, a shield's bar.</summary>
		public const float HaftRadius = 0.0205f;
		/// <summary>How far a haft lies across the palm, from the heel of the hand to the first finger, degrees off square. The
		/// fingers close square to the haft, not to the hand.</summary>
		private const float Slant = 10f;
		/// <summary>The hand's own measures, each a share of its length from the wrist to the middle knuckle: how deep the palm
		/// lies under the bones, half a finger's and half the thumb's thickness, how far short of the knuckles the haft lies, and
		/// the last joint of a finger and of the thumb out to their tips.</summary>
		private const float PalmDepth = 0.116f, ThumbHalf = 0.085f, ShortOfKnuckles = 0.036f, FingerTip = 0.22f, ThumbTip = 0.4f;
		/// <summary>How far each bone of a finger keeps from the haft's face, in the same shares: half its thickness from the
		/// first, less from those after it, whose pads give.</summary>
		private static readonly float[] FingerHalf = { 0.071f, 0.045f, 0.027f };
		/// <summary>The most one joint of a finger bends, degrees.</summary>
		private const int MostBend = 105;

		/// <summary>The hand's bone.</summary>
		public readonly Transform Hand;
		/// <summary>The middle of the closed fist, in the hand bone's space: where a haft's own middle goes.</summary>
		public readonly Vector3 Point;
		/// <summary>The held thing's frame in the hand bone's space.</summary>
		public readonly Quaternion Turn;
		/// <summary>The hand's own frame in its bone's space: ahead (+Z) along the hand, up (+Y) past the thumb.</summary>
		public readonly Quaternion Palm;
		/// <summary>The way the back of the hand faces, in the held thing's own frame: +X or -X.</summary>
		public readonly Vector3 Back;
		/// <summary>The fingers' joints.</summary>
		public readonly Transform[] Fingers;
		/// <summary>Each of <see cref="Fingers"/>' own rotation in the closed fist.</summary>
		public readonly Quaternion[] Fist;

		private HandGrip(Transform hand, Vector3 point, Quaternion turn, Quaternion palm, Vector3 back, Transform[] fingers, Quaternion[] fist)
		{
			Hand = hand;
			Point = point;
			Turn = turn;
			Palm = palm;
			Back = back;
			Fingers = fingers;
			Fist = fist;
		}

		/// <summary>Reads a hand of <paramref name="animator"/>'s model, or null when it has none.</summary>
		/// <param name="animator">The model's animator, with a Humanoid avatar.</param>
		/// <param name="left">The left hand, not the right.</param>
		public static HandGrip Of(Animator animator, bool left)
		{
			if (animator == null)
			{
				return null;
			}
			Transform Bone(HumanBodyBones bone) => HumanoidBones.Find(animator, animator.transform, bone);
			Transform hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
			if (hand == null)
			{
				return null;
			}
			// The hand's joints as the avatar's rest pose has them: the model itself may be anywhere in a stride.
			var rest = new Dictionary<string, Quaternion>();
			if (animator.avatar != null && animator.avatar.isHuman)
			{
				foreach (SkeletonBone bone in animator.avatar.humanDescription.skeleton)
				{
					rest[bone.name] = bone.rotation;
				}
			}
			Quaternion Rest(Transform joint) => rest.TryGetValue(joint.name, out Quaternion turn) ? turn : joint.localRotation;

			HumanBodyBones first = left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
			Transform thumb = Bone(first);
			// Index, middle, ring and little; a body whose fingers move as one has only the middle.
			var chains = new List<Transform[]>();
			for (int finger = 1; finger <= 4; finger++)
			{
				var chain = new List<Transform>();
				for (int joint = 0; joint < 3; joint++)
				{
					Transform found = Bone(first + finger * 3 + joint);
					if (found == null)
					{
						break;
					}
					chain.Add(found);
				}
				if (chain.Count > 0)
				{
					chains.Add(chain.ToArray());
				}
			}

			Transform[] middle = Bone(first + 6) != null ? chains.Find(chain => chain[0] == Bone(first + 6)) : chains.Count > 0 ? chains[0] : null;
			Vector3 ahead, across;
			if (middle != null)
			{
				ahead = hand.InverseTransformPoint(middle[0].position).normalized;
				across = thumb != null ? Vector3.ProjectOnPlane(hand.InverseTransformPoint(thumb.position), ahead) : Vector3.zero;
				if (middle.Length > 2)
				{
					// The way the fingers curl says it better than where the thumb is rooted, where they curl at all.
					Quaternion turned = ToHand(hand, middle[0].parent) * Rest(middle[0]) * Rest(middle[1]);
					Vector3 axis = Vector3.Cross(ahead, (turned * middle[2].localPosition).normalized);
					if (axis.sqrMagnitude > 0.01f && across.sqrMagnitude > 1e-8f)
					{
						across = axis * Mathf.Sign(Vector3.Dot(axis, across));
					}
				}
			}
			else
			{
				Transform forearm = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
				ahead = forearm != null ? -hand.InverseTransformPoint(forearm.position).normalized : Vector3.forward;
				across = Vector3.zero;
			}
			if (across.sqrMagnitude < 1e-8f)
			{
				// No thumb: past the figure's front, as it stands at rest with its palms down.
				across = Vector3.ProjectOnPlane(hand.InverseTransformDirection(animator.transform.forward), ahead);
			}
			across.Normalize();
			Vector3 palm = left ? Vector3.Cross(across, ahead) : Vector3.Cross(ahead, across);
			Vector3 close = Vector3.Cross(ahead, palm);

			// Nobody holds a haft square to the hand: it leans ahead past the first finger and comes out at the heel.
			Quaternion flat = Quaternion.LookRotation(ahead, across);
			Quaternion slanted = flat * Quaternion.AngleAxis(Slant, Vector3.right) * Quaternion.Inverse(flat);
			Vector3 haft = slanted * across;

			float metre = animator.transform.lossyScale.y / Mathf.Max(1e-5f, hand.lossyScale.y);
			float length = middle != null ? hand.InverseTransformPoint(middle[0].position).magnitude : 0.1f * metre;
			float radius = HaftRadius * metre;
			Vector3 point = ahead * (length * (1f - ShortOfKnuckles)) + palm * (length * PalmDepth + radius);

			var fingers = new List<Transform>();
			var fist = new List<Quaternion>();
			foreach (Transform[] chain in chains)
			{
				Quaternion restParent = ToHand(hand, chain[0].parent), closedParent = restParent;
				Vector3 at = hand.InverseTransformPoint(chain[0].position);
				int bent = 0;
				for (int i = 0; i < chain.Length; i++)
				{
					Quaternion restHere = restParent * Rest(chain[i]);
					Vector3 bone = slanted * restHere * Along(chain, i, length * FingerTip);
					int most = bent + MostBend;
					while (bent < most && Clear(at, Quaternion.AngleAxis(bent + 1, slanted * close) * bone, point, haft, radius + length * FingerHalf[i]))
					{
						bent++;
					}
					Quaternion turned = Quaternion.AngleAxis(bent, slanted * close);
					Quaternion closedHere = turned * slanted * restHere;
					fingers.Add(chain[i]);
					fist.Add(Quaternion.Inverse(closedParent) * closedHere);
					at += turned * bone;
					restParent = restHere;
					closedParent = closedHere;
				}
			}
			if (thumb != null)
			{
				var chain = new List<Transform> { thumb };
				for (int joint = 1; joint < 3; joint++)
				{
					Transform found = Bone(first + joint);
					if (found != null)
					{
						chain.Add(found);
					}
				}
				// Past the haft on the wrist's side, and then over the fingers that come round to meet it.
				Vector3 reach = slanted * ahead;
				Vector3 beside = point + haft * (length * 0.41f) + palm * (length * 0.08f) - reach * (radius + length * ThumbHalf);
				Vector3 over = point + haft * (length * 0.2f) + palm * (radius + length * 0.19f) - reach * (length * 0.02f);
				Transform[] joints = chain.ToArray();
				Quaternion restParent = ToHand(hand, thumb.parent), closedParent = restParent;
				Vector3 at = hand.InverseTransformPoint(thumb.position);
				for (int i = 0; i < joints.Length; i++)
				{
					// As it goes on from the joint before it, and from there to where it should point.
					Quaternion closedHere = closedParent * Rest(joints[i]);
					Vector3 bone = closedHere * Along(joints, i, length * ThumbTip);
					Quaternion swing = Quaternion.FromToRotation(bone, (i == 0 && joints.Length > 1 ? beside : over) - at);
					closedHere = swing * closedHere;
					fingers.Add(joints[i]);
					fist.Add(Quaternion.Inverse(closedParent) * closedHere);
					at += swing * bone;
					closedParent = closedHere;
				}
			}
			return new HandGrip(hand, point, slanted * flat, flat, left ? Vector3.left : Vector3.right, fingers.ToArray(), fist.ToArray());
		}

		/// <summary>From a joint to the next one, in its own space; from the last one to the tip, the way the bone before it
		/// goes.</summary>
		private static Vector3 Along(Transform[] chain, int joint, float tip)
		{
			return joint + 1 < chain.Length ? chain[joint + 1].localPosition : joint > 0 ? chain[joint].localPosition.normalized * tip : Vector3.zero;
		}

		/// <summary>Whether a bone from <paramref name="at"/> along <paramref name="bone"/> keeps <paramref name="off"/> away
		/// from the line of a haft.</summary>
		private static bool Clear(Vector3 at, Vector3 bone, Vector3 point, Vector3 haft, float off)
		{
			Vector3 from = Vector3.ProjectOnPlane(at - point, haft), along = Vector3.ProjectOnPlane(bone, haft);
			float t = along.sqrMagnitude > 1e-12f ? Mathf.Clamp01(-Vector3.Dot(from, along) / along.sqrMagnitude) : 0f;
			return (from + along * t).sqrMagnitude >= off * off;
		}

		private static Quaternion ToHand(Transform hand, Transform joint)
		{
			return joint == hand ? Quaternion.identity : Quaternion.Inverse(hand.rotation) * joint.rotation;
		}
	}
}
