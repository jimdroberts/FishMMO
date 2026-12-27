using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>What a hand is doing with what it holds.</summary>
	public enum HandHold : byte
	{
		/// <summary>Nothing held: the hand is the animation's.</summary>
		Free,
		/// <summary>Closed on something that goes where the arm goes, palm to the body: a sword, a shield.</summary>
		Closed,
		/// <summary>Held up ahead of the shoulder: a torch.</summary>
		Raised,
	}

	/// <summary>
	/// Closes a figure's hands on what they hold and lifts a torch up ahead of the shoulder, over whatever the animation is
	/// doing: the body walks, rides and breathes under it.
	/// </summary>
	/// <remarks>
	/// <para>Works from the figure's own limbs (<see cref="HandGrip"/>), so every humanoid holds a thing alike.</para>
	/// <para>
	/// The arm leads and the hand follows: a hand that holds something goes on from the forearm with the wrist nearly
	/// straight, and the thing points where that puts it. Turning the hand to where the thing should point folds the wrist
	/// past what a wrist does.
	/// </para>
	/// </remarks>
	public sealed class HoldingPose
	{
		/// <summary>The arm that holds a torch up: the upper arm's swing ahead of hanging and out to its side, the forearm's
		/// rise above level and its turn outward, degrees.</summary>
		private const float UpperAhead = 28f, UpperAside = 16f, ForearmRise = 28f, ForearmAside = 6f;
		/// <summary>A wrist closed on a haft: tipped to the little finger's side, which points the haft on ahead (more where the
		/// arm hangs and the weight pulls it), and a little back. Degrees.</summary>
		private const float WristDown = 22f, WristHanging = 30f, WristBack = 10f;
		/// <summary>How much of a turn of the hand is the forearm's: its two bones cross, the wrist itself hardly turns.</summary>
		private const float ForearmShare = 0.6f;
		/// <summary>How quickly a hand comes up and goes down, per second.</summary>
		private const float Rate = 9f;

		private sealed class Arm
		{
			public Transform Upper, Lower;
			public HandGrip Grip;
			public bool Left;
			public float Closed, Settled, Raised;
			// What this turns, how the animation left it and how this left it (see RiderPose).
			public Transform[] Turned;
			public Quaternion[] Animated, Posed;
			public bool Applied;
		}

		private readonly Arm left, right;

		public HoldingPose(Animator animator)
		{
			left = Read(animator, true);
			right = Read(animator, false);
		}

		private static Arm Read(Animator animator, bool left)
		{
			Transform Bone(HumanBodyBones bone) => HumanoidBones.Find(animator, animator.transform, bone);
			var arm = new Arm
			{
				Left = left,
				Upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
				Lower = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm),
				Grip = HandGrip.Of(animator, left),
			};
			if (arm.Upper == null || arm.Lower == null || arm.Grip == null)
			{
				return null;
			}
			int fingers = arm.Grip.Fingers.Length;
			arm.Turned = new Transform[fingers + 3];
			arm.Turned[0] = arm.Upper;
			arm.Turned[1] = arm.Lower;
			arm.Turned[2] = arm.Grip.Hand;
			arm.Grip.Fingers.CopyTo(arm.Turned, 3);
			arm.Animated = new Quaternion[arm.Turned.Length];
			arm.Posed = new Quaternion[arm.Turned.Length];
			return arm;
		}

		/// <summary>
		/// Puts back what the animation left, where it has not been evaluated since the last frame. Before anything else
		/// poses the figure.
		/// </summary>
		public void Restore()
		{
			Restore(left);
			Restore(right);
		}

		private static void Restore(Arm arm)
		{
			if (arm == null || !arm.Applied)
			{
				return;
			}
			arm.Applied = false;
			for (int i = 0; i < arm.Turned.Length; i++)
			{
				if (arm.Turned[i] != null && arm.Turned[i].localRotation.Equals(arm.Posed[i]))
				{
					arm.Turned[i].localRotation = arm.Animated[i];
				}
			}
		}

		/// <summary>One frame, once the figure is placed and posed.</summary>
		/// <param name="facing">The figure's own frame: up is up, forward the way it faces.</param>
		/// <param name="leftHold">What the left hand does.</param>
		/// <param name="rightHold">What the right hand does.</param>
		/// <param name="free">How much of an arm an action (a punch, a cast) leaves to this, 0 to 1.</param>
		public void Apply(Transform facing, HandHold leftHold, HandHold rightHold, float free, float deltaTime)
		{
			float ease = 1f - Mathf.Exp(-Rate * deltaTime);
			Apply(left, facing, leftHold, free, ease);
			Apply(right, facing, rightHold, free, ease);
		}

		private static void Apply(Arm arm, Transform facing, HandHold hold, float free, float ease)
		{
			if (arm == null || arm.Upper == null)
			{
				return;
			}
			arm.Closed = Mathf.Lerp(arm.Closed, hold == HandHold.Free ? 0f : 1f, ease);
			arm.Settled = Mathf.Lerp(arm.Settled, hold == HandHold.Free ? 0f : free, ease);
			arm.Raised = Mathf.Lerp(arm.Raised, hold == HandHold.Raised ? free : 0f, ease);
			if (arm.Closed < 0.005f)
			{
				return;
			}
			for (int i = 0; i < arm.Turned.Length; i++)
			{
				arm.Animated[i] = arm.Turned[i].localRotation;
			}
			for (int i = 0; i < arm.Grip.Fingers.Length; i++)
			{
				arm.Grip.Fingers[i].localRotation = Quaternion.Slerp(arm.Grip.Fingers[i].localRotation, arm.Grip.Fist[i], arm.Closed);
			}
			if (arm.Raised >= 0.005f)
			{
				Raise(arm, facing);
			}
			Settle(arm, facing, arm.Settled);
			for (int i = 0; i < arm.Turned.Length; i++)
			{
				arm.Posed[i] = arm.Turned[i].localRotation;
			}
			arm.Applied = true;
		}

		private static void Raise(Arm arm, Transform facing)
		{
			Vector3 up = facing.up, forward = facing.forward, outward = arm.Left ? -facing.right : facing.right;
			Vector3 upper = Quaternion.AngleAxis(UpperAhead, -facing.right) * (outward * Mathf.Sin(UpperAside * Mathf.Deg2Rad) - up * Mathf.Cos(UpperAside * Mathf.Deg2Rad));
			Vector3 lower = Vector3.Slerp(Vector3.Slerp(forward, outward, ForearmAside / 90f), up, ForearmRise / 90f);
			// Both parts turn from the way the animation has them to the way holding a torch does.
			Vector3 from = (arm.Lower.position - arm.Upper.position).normalized, bent = (arm.Grip.Hand.position - arm.Lower.position).normalized;
			arm.Upper.rotation = Quaternion.FromToRotation(from, Vector3.Slerp(from, upper, arm.Raised)) * arm.Upper.rotation;
			Vector3 now = (arm.Grip.Hand.position - arm.Lower.position).normalized;
			arm.Lower.rotation = Quaternion.FromToRotation(now, Vector3.Slerp(bent, lower, arm.Raised)) * arm.Lower.rotation;
		}

		/// <summary>Sets the hand on the end of its forearm as a hand that grips a haft sits there, palm to the body.</summary>
		private static void Settle(Arm arm, Transform facing, float weight)
		{
			Transform hand = arm.Grip.Hand;
			Vector3 along = (hand.position - arm.Lower.position).normalized;
			// The thumb's side: ahead of an arm that hangs, up from one held out in front, and so round between them.
			Vector3 thumb = Vector3.Cross(along, facing.right);
			// An arm out to the side has no such side: there the hand stays the animation's.
			weight *= Mathf.InverseLerp(0.25f, 0.6f, thumb.magnitude);
			if (weight < 0.005f)
			{
				return;
			}
			thumb.Normalize();
			Vector3 back = Vector3.Cross(along, thumb) * (arm.Left ? 1f : -1f);
			float down = Mathf.Lerp(WristDown, WristHanging, -Vector3.Dot(along, facing.up)) * Mathf.Deg2Rad, bent = WristBack * Mathf.Deg2Rad;
			Vector3 ahead = along * Mathf.Cos(down) - thumb * Mathf.Sin(down);
			thumb = thumb * Mathf.Cos(down) + along * Mathf.Sin(down);
			ahead = ahead * Mathf.Cos(bent) + back * Mathf.Sin(bent);
			Quaternion turned = Quaternion.Slerp(hand.rotation, Quaternion.LookRotation(ahead, thumb) * Quaternion.Inverse(arm.Grip.Palm), weight);
			arm.Lower.rotation = Quaternion.AngleAxis(RiderPose.TwistAbout(turned * Quaternion.Inverse(hand.rotation), along) * ForearmShare, along) * arm.Lower.rotation;
			hand.rotation = turned;
		}
	}
}
