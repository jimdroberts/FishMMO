using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Where a mount holds its rider, and what its stride asks of them (<see cref="RiderPose"/>). Filled each frame by whatever
	/// draws the mount. The transforms are read as they stand when the rider is placed, so it does not matter which of the two
	/// runs first.
	/// </summary>
	public struct RiderSeat
	{
		/// <summary>The bone the hips sit on; null when the mount has none, and the rider keeps to its ride clip.</summary>
		public Transform Saddle;
		/// <summary>The stirrups' treads; null on a mount without them.</summary>
		public Transform LeftStirrup, RightStirrup;
		/// <summary>Where the hands hold the reins; null on a mount without them.</summary>
		public Transform LeftRein, RightRein;
		/// <summary>How far the rider leans forward, degrees.</summary>
		public float Lean;
		/// <summary>How far the hips are out of the saddle, metres up and metres ahead, for a rider of <see cref="RiderPose.KeyedHeight"/>.</summary>
		public float Rise, Ahead;
		/// <summary>How steeply the mount's back is tipped, degrees nose up.</summary>
		public float BackPitch;
	}

	/// <summary>
	/// Sets a rider on a mount over its ride clip, after the animation: hips on the moving saddle, a back that leans with the
	/// gait and gives with the stride while the head looks ahead, feet in the stirrups and fists closed on the reins.
	/// </summary>
	/// <remarks>
	/// Works from the figure's own limb lengths, so every humanoid sits every mount that names the points it holds a rider by.
	/// Run for riders on screen only (<see cref="CharacterBody.Place"/>).
	/// </remarks>
	public sealed class RiderPose
	{
		/// <summary>The rider's height a seat's <see cref="RiderSeat.Rise"/> and <see cref="RiderSeat.Ahead"/> are given for, metres.</summary>
		public const float KeyedHeight = 1.6f;

		/// <summary>The ankle's height over the stirrup's tread and its distance behind it, for a rider one metre tall. Further
		/// forward, the leather cuts into the shin.</summary>
		private const float AnkleOver = 0.06f, AnkleBehind = 0.069f;

		/// <summary>The fist's centre ahead of the wrist where the model has no fingers, for a rider one metre tall.</summary>
		private const float FistAhead = 0.047f;

		private readonly Transform hips, spine, chest, upperChest, neck, head;
		private readonly Limb leftLeg, rightLeg, leftArm, rightArm;
		private readonly Fist leftFist, rightFist;
		private readonly float height;

		/* What this turns, how the animation left it and how this left it. A clip is not always evaluated again before the next
		 * frame (the graph paused, a culled animator): turned again from its own result, the back would lean further each frame. */
		private readonly Transform[] turned;
		private readonly Quaternion[] animated, posed;
		private Vector3 hipsAnimated, hipsPosed;
		private bool applied;

		/// <summary>True when the model has the bones a rider is posed by.</summary>
		public bool Valid { get; }

		internal readonly struct Limb
		{
			public readonly Transform Upper, Lower, End, Tip;

			public Limb(Transform upper, Transform lower, Transform end, Transform tip = null)
			{
				Upper = upper;
				Lower = lower;
				End = end;
				Tip = tip;
			}

			public bool Valid => Upper != null && Lower != null && End != null;
		}

		/// <summary>The joints that say which way a hand points and where its fist closes.</summary>
		private readonly struct Fist
		{
			public readonly Transform Thumb, Middle, MiddleEnd;

			public Fist(Transform thumb, Transform middle, Transform middleEnd)
			{
				Thumb = thumb;
				Middle = middle;
				MiddleEnd = middleEnd;
			}

			public bool Valid => Thumb != null && Middle != null && MiddleEnd != null;

			/// <summary>
			/// Across the knuckles, from the little finger's side to the thumb's.
			/// </summary>
			/// <remarks>
			/// Read from the way the fingers curl, so it needs one finger and the thumb: a body whose fingers move as one
			/// has no index or little finger to draw it between.
			/// </remarks>
			public Vector3 Across(Vector3 wrist)
			{
				Vector3 knuckle = Middle.position - wrist;
				Vector3 toThumb = Vector3.ProjectOnPlane(Thumb.position - wrist, knuckle);
				Vector3 axis = Vector3.Cross(knuckle.normalized, (MiddleEnd.position - Middle.position).normalized);
				// An open hand has no curl to read.
				return axis.sqrMagnitude < 0.01f ? toThumb : axis * Mathf.Sign(Vector3.Dot(axis, toThumb));
			}
		}

		/// <param name="animator">The rider's animator, with a Humanoid avatar.</param>
		/// <param name="figure">Where its bones are looked for.</param>
		/// <param name="height">The figure's height, metres.</param>
		public RiderPose(Animator animator, Transform figure, float height)
		{
			this.height = height;
			Transform Bone(HumanBodyBones bone) => HumanoidBones.Find(animator, figure, bone);
			hips = Bone(HumanBodyBones.Hips);
			spine = Bone(HumanBodyBones.Spine);
			chest = Bone(HumanBodyBones.Chest);
			upperChest = Bone(HumanBodyBones.UpperChest);
			neck = Bone(HumanBodyBones.Neck);
			head = Bone(HumanBodyBones.Head);
			leftLeg = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot), Bone(HumanBodyBones.LeftToes));
			rightLeg = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot), Bone(HumanBodyBones.RightToes));
			leftArm = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand));
			rightArm = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand));
			leftFist = new Fist(Bone(HumanBodyBones.LeftThumbProximal), Bone(HumanBodyBones.LeftMiddleProximal), Bone(HumanBodyBones.LeftMiddleDistal));
			rightFist = new Fist(Bone(HumanBodyBones.RightThumbProximal), Bone(HumanBodyBones.RightMiddleProximal), Bone(HumanBodyBones.RightMiddleDistal));
			Valid = hips != null && spine != null && leftLeg.Valid && rightLeg.Valid && leftArm.Valid && rightArm.Valid;
			turned = new[]
			{
				hips, spine, chest, upperChest, neck, head,
				leftLeg.Upper, leftLeg.Lower, leftLeg.End, rightLeg.Upper, rightLeg.Lower, rightLeg.End,
				leftArm.Upper, leftArm.Lower, leftArm.End, rightArm.Upper, rightArm.Lower, rightArm.End,
			};
			animated = new Quaternion[turned.Length];
			posed = new Quaternion[turned.Length];
		}

		/// <summary>One frame, once the figure is placed.</summary>
		/// <param name="seat">Where the mount holds the rider.</param>
		/// <param name="facing">The rider's own frame: up is up, forward the way the mount faces.</param>
		/// <param name="weight">How far into the saddle they are, 0 to 1.</param>
		public void Apply(in RiderSeat seat, Transform facing, float weight)
		{
			if (!Valid || seat.Saddle == null || facing == null || weight <= 0.001f)
			{
				return;
			}
			Begin();
			Vector3 up = facing.up, forward = facing.forward, right = facing.right;
			float scale = height / KeyedHeight;
			float lean = seat.Lean * weight;
			float back = seat.BackPitch * weight;

			// The pelvis goes with the mount's back; the spine takes that out again joint by joint and shares the lean with it.
			float hipsTip = lean * 0.45f - back * 0.6f;
			Tip(hips, right, hipsTip);
			Tip(spine, right, lean * 0.22f + back * 0.15f);
			Tip(chest, right, lean * 0.18f + back * 0.15f);
			Tip(upperChest, right, lean * 0.15f + back * 0.1f);
			Tip(neck, right, -lean * 0.4f + back * 0.1f);
			Tip(head, right, -lean * 0.4f + back * 0.1f);
			Vector3 joints = (leftLeg.Upper.position + rightLeg.Upper.position) * 0.5f;
			Vector3 sit = seat.Saddle.position + (up * seat.Rise + forward * seat.Ahead) * scale;
			hips.position += (sit - joints) * weight;

			Leg(leftLeg, seat.LeftStirrup, up, forward, -right, right, hipsTip, weight);
			Leg(rightLeg, seat.RightStirrup, up, forward, right, right, hipsTip, weight);
			Arm(leftArm, leftFist, seat.LeftRein, up, forward, -right, weight);
			Arm(rightArm, rightFist, seat.RightRein, up, forward, right, weight);
			End();
		}

		/// <summary>Puts back what the animation left, where it has not been evaluated since the last frame.</summary>
		private void Begin()
		{
			for (int i = 0; i < turned.Length; i++)
			{
				if (turned[i] == null)
				{
					continue;
				}
				Quaternion now = turned[i].localRotation;
				if (applied && now.Equals(posed[i]))
				{
					turned[i].localRotation = animated[i];
				}
				else
				{
					animated[i] = now;
				}
			}
			if (applied && hips.localPosition.Equals(hipsPosed))
			{
				hips.localPosition = hipsAnimated;
			}
			else
			{
				hipsAnimated = hips.localPosition;
			}
		}

		private void End()
		{
			for (int i = 0; i < turned.Length; i++)
			{
				if (turned[i] != null)
				{
					posed[i] = turned[i].localRotation;
				}
			}
			hipsPosed = hips.localPosition;
			applied = true;
		}

		private void Leg(in Limb leg, Transform stirrup, Vector3 up, Vector3 forward, Vector3 outward, Vector3 right, float hipsTip, float weight)
		{
			if (stirrup == null)
			{
				// Nothing to stand in: the legs hang as the clip has them, whatever the pelvis does.
				Tip(leg.Upper, right, -hipsTip);
				return;
			}
			Vector3 ankle = stirrup.position + (up * AnkleOver - forward * AnkleBehind) * height;
			Reach(leg, ankle, forward + outward * 0.75f + up * 0.25f, weight);
			if (leg.Tip != null)
			{
				Aim(leg.End, leg.Tip.position - leg.End.position, forward * 0.93f + outward * 0.28f - up * 0.3f, weight);
			}
		}

		private void Arm(in Limb arm, in Fist fist, Transform rein, Vector3 up, Vector3 forward, Vector3 outward, float weight)
		{
			if (rein == null)
			{
				return;
			}
			// Thumbs up, knuckles ahead and a little down and in, as reins are held.
			Vector3 ahead = (forward * 0.88f - up * 0.38f - outward * 0.22f).normalized;
			Vector3 thumb = up * 0.9f + forward * 0.3f - outward * 0.25f;
			Quaternion hand = arm.End.rotation;
			Vector3 wrist = arm.End.position;
			Quaternion held;
			Vector3 grip;
			if (fist.Valid)
			{
				held = Quaternion.LookRotation(ahead, thumb)
					* Quaternion.Inverse(Quaternion.LookRotation(fist.Middle.position - wrist, fist.Across(wrist))) * hand;
				// Where the closed fingers go round: between their knuckles and their ends.
				grip = held * Quaternion.Inverse(hand) * ((fist.Middle.position + fist.MiddleEnd.position) * 0.5f - wrist);
			}
			else
			{
				held = Quaternion.FromToRotation(wrist - arm.Lower.position, ahead) * hand;
				grip = ahead * (FistAhead * height);
			}
			held = Quaternion.Slerp(hand, held, weight);
			// Elbows by the ribs, not out at the sides.
			Reach(arm, rein.position - grip, outward * 0.35f - up - forward * 0.6f, weight);

			// The forearm turns with the hand by half, as the two bones in it do: the wrist alone would wring the sleeve.
			Vector3 along = (arm.End.position - arm.Lower.position).normalized;
			arm.Lower.rotation = Quaternion.AngleAxis(TwistAbout(held * Quaternion.Inverse(arm.End.rotation), along) * 0.5f, along) * arm.Lower.rotation;
			arm.End.rotation = held;
		}

		internal static void Reach(in Limb limb, Vector3 target, Vector3 hint, float weight)
		{
			Vector3 root = limb.Upper.position, middle = limb.Lower.position, end = limb.End.position;
			Vector3 bend = Bend(root, Vector3.Lerp(end, target, weight), hint, Vector3.Distance(root, middle), Vector3.Distance(middle, end), out Vector3 reached);
			// Eased into the seat: from the way the clip bends the limb to the way the seat does.
			bend = Vector3.Lerp(middle, bend, weight);
			Aim(limb.Upper, middle - root, bend - root, 1f);
			Aim(limb.Lower, limb.End.position - limb.Lower.position, reached - limb.Lower.position, 1f);
		}

		private static void Aim(Transform bone, Vector3 from, Vector3 to, float weight)
		{
			Quaternion turn = Quaternion.FromToRotation(from, to);
			bone.rotation = (weight >= 1f ? turn : Quaternion.Slerp(Quaternion.identity, turn, weight)) * bone.rotation;
		}

		private static void Tip(Transform bone, Vector3 axis, float degrees)
		{
			if (bone != null)
			{
				bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
			}
		}

		// ── The arithmetic, apart from any figure ──

		/// <summary>
		/// Where the middle joint of a limb goes for its end to reach <paramref name="target"/>, bent toward <paramref name="hint"/>.
		/// </summary>
		/// <param name="root">The limb's root joint.</param>
		/// <param name="target">Where its end is wanted.</param>
		/// <param name="hint">The way the middle joint points.</param>
		/// <param name="upper">The length from the root to the middle joint.</param>
		/// <param name="lower">The length from the middle joint to the end.</param>
		/// <param name="end">The target, or as near it as the limb reaches.</param>
		public static Vector3 Bend(Vector3 root, Vector3 target, Vector3 hint, float upper, float lower, out Vector3 end)
		{
			Vector3 to = target - root;
			float length = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.01f, (upper + lower) * 0.998f);
			Vector3 along = to.sqrMagnitude > 1e-8f ? to.normalized : Vector3.down;
			Vector3 aside = Vector3.ProjectOnPlane(hint, along).normalized;
			float cos = Mathf.Clamp((upper * upper + length * length - lower * lower) / (2f * upper * length), -1f, 1f);
			end = root + along * length;
			return root + along * (upper * cos) + aside * (upper * Mathf.Sqrt(1f - cos * cos));
		}

		/// <summary>How far <paramref name="turn"/> turns about <paramref name="axis"/>, degrees, -180 to 180.</summary>
		public static float TwistAbout(Quaternion turn, Vector3 axis)
		{
			float half = Mathf.Atan2(turn.x * axis.x + turn.y * axis.y + turn.z * axis.z, turn.w);
			return Mathf.DeltaAngle(0f, half * 2f * Mathf.Rad2Deg);
		}
	}
}
