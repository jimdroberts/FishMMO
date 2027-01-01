using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Sets each foot of a figure on the ground under that foot, over whatever its clip does with the legs: on a slope, on
	/// stairs, with one foot on a kerb. The clips are keyed on level ground.
	/// </summary>
	/// <remarks>
	/// The figure itself stays at the height of the ground under its middle, and comes down only as far as a standing leg would
	/// have to stretch. Set by its lower foot instead, it rose and sank with every stride on a flight of stairs, its other foot
	/// treading air. Run for figures on screen only (<see cref="CharacterBody.Place"/>).
	/// </remarks>
	internal sealed class FeetPose
	{
		/// <summary>The most a foot is raised or lowered against the ground under the figure's middle, metres.</summary>
		internal const float MostOffset = 0.45f;
		/// <summary>How quickly a foot follows the ground from one step to the next, metres a second.</summary>
		private const float FootSpeed = 6f;
		/// <summary>How quickly the legs are taken over and let go of, per second.</summary>
		private const float HoldRate = 14f;
		/// <summary>How quickly the hips come down for a leg to reach, and how slowly they come up again on uneven ground, per second:
		/// they stay down from one stride to the next, as on bent knees, rather than up and down with each.</summary>
		private const float DropRate = 8f, RiseRate = 0.35f;
		/// <summary>Seconds on level ground before the hips come up for good: the feet pass each other on a flight as well.</summary>
		private const float LevelAfter = 0.35f;
		/// <summary>A foot this high over its ground is carried, not stood on, metres; and one this low stands.</summary>
		private const float Carried = 0.14f, Stands = 0.03f;
		/// <summary>The share of its length a leg is stretched to at the most.</summary>
		private const float Stretch = 0.985f;
		/// <summary>The most a sole is tipped to lie on a slope, degrees.</summary>
		private const float MostTip = 32f;

		private sealed class Leg
		{
			public RiderPose.Limb Limb;
			public Transform[] Turned;
			public readonly Quaternion[] Animated = new Quaternion[3], Posed = new Quaternion[3];
			public float Offset, Planted;
			public Vector3 Normal = Vector3.up;
		}

		private readonly Leg[] legs = new Leg[2];
		private bool applied;
		private float hold;
		private float level;

		/// <summary>True when the model has the bones for it.</summary>
		public bool Valid { get; }

		/// <summary>How far the figure is brought down for a foot to reach the ground, metres.</summary>
		public float Drop { get; private set; }

		public FeetPose(Animator animator, Transform figure)
		{
			Transform Bone(HumanBodyBones bone) => HumanoidBones.Find(animator, figure, bone);
			for (int i = 0; i < 2; i++)
			{
				var limb = i == 0
					? new RiderPose.Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot))
					: new RiderPose.Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
				legs[i] = new Leg { Limb = limb, Turned = new[] { limb.Upper, limb.Lower, limb.End } };
			}
			Valid = legs[0].Limb.Valid && legs[1].Limb.Valid;
		}

		/// <summary>Stands on level ground from now on, at once: put down somewhere else.</summary>
		public void Settle()
		{
			hold = Drop = 0f;
			legs[0].Offset = legs[1].Offset = 0f;
		}

		/// <summary>
		/// Puts back what the animation left, where it has not been evaluated since the last frame. Before the soles are measured.
		/// </summary>
		public void Restore()
		{
			if (!applied)
			{
				return;
			}
			applied = false;
			foreach (Leg leg in legs)
			{
				for (int i = 0; i < leg.Turned.Length; i++)
				{
					if (leg.Turned[i] != null && leg.Turned[i].localRotation.Equals(leg.Posed[i]))
					{
						leg.Turned[i].localRotation = leg.Animated[i];
					}
				}
			}
		}

		/// <summary>The share of a foot's weight on the ground, 1 standing to 0 carried, by its height over level ground.</summary>
		internal static float PlantedAt(float height) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Stands, Carried, height));

		/// <summary>What is under a foot this frame.</summary>
		/// <param name="foot">0 the left, 1 the right.</param>
		/// <param name="offset">The ground under it over the ground under the figure's middle, metres.</param>
		/// <param name="normal">Which way that ground faces; up on a step.</param>
		/// <param name="planted">How far it stands on it (<see cref="PlantedAt"/>).</param>
		public void Seat(int foot, float offset, Vector3 normal, float planted, float deltaTime)
		{
			Leg leg = legs[foot];
			offset = Mathf.Clamp(offset, -MostOffset, MostOffset);
			// Taken over from nothing it is there at once: the hold brings it in.
			leg.Offset = hold <= 0.001f ? offset : Mathf.MoveTowards(leg.Offset, offset, FootSpeed * deltaTime);
			leg.Normal = Vector3.Slerp(leg.Normal, normal, 1f - Mathf.Exp(-HoldRate * deltaTime));
			leg.Planted = planted;
		}

		/// <summary>One frame, once the figure is placed: brings it down as far as it has to be and bends its legs.</summary>
		/// <param name="figure">What is brought down.</param>
		/// <param name="facing">The figure's own frame: forward the way it faces.</param>
		/// <param name="wanted">How much of the legs is this one's, 0 to 1: none in the air, sitting, rolling.</param>
		public void Apply(Transform figure, Transform facing, float wanted, float deltaTime)
		{
			hold = Mathf.Lerp(hold, wanted, 1f - Mathf.Exp(-HoldRate * deltaTime));
			if (hold < 0.002f)
			{
				hold = 0f;
			}
			float needed = 0f;
			bool any = false;
			level = Mathf.Max(Mathf.Abs(legs[0].Offset), Mathf.Abs(legs[1].Offset)) > 0.03f ? 0f : level + deltaTime;
			foreach (Leg leg in legs)
			{
				any |= Mathf.Abs(leg.Offset) * hold > 0.004f || leg.Normal.y < 0.9995f;
				needed = Mathf.Max(needed, Short(leg) * leg.Planted);
			}
			float down = Mathf.Min(needed, MostOffset) * hold;
			// Let go of (off the ground, sat down) they come up with the legs.
			float rate = down > Drop ? DropRate : wanted < 0.5f || level > LevelAfter ? HoldRate * 0.5f : RiseRate;
			Drop = Mathf.Lerp(Drop, down, 1f - Mathf.Exp(-rate * deltaTime));
			if (Drop < 0.001f)
			{
				Drop = 0f;
			}
			if (hold <= 0f || (!any && Drop <= 0f))
			{
				Drop = hold <= 0f ? 0f : Drop;
				return;
			}
			var ankles = new Ankles(legs[0].Limb.End.position, legs[1].Limb.End.position);
			figure.position += Vector3.down * Drop;
			for (int i = 0; i < 2; i++)
			{
				Bend(legs[i], ankles[i] + Vector3.up * (legs[i].Offset * hold), facing.forward);
			}
			applied = true;
		}

		private readonly struct Ankles
		{
			private readonly Vector3 left, right;

			public Ankles(Vector3 left, Vector3 right)
			{
				this.left = left;
				this.right = right;
			}

			public Vector3 this[int foot] => foot == 0 ? left : right;
		}

		/// <summary>How far the hips have to come down for a leg to reach where its foot is wanted.</summary>
		private float Short(Leg leg)
		{
			Vector3 hip = leg.Limb.Upper.position, ankle = leg.Limb.End.position;
			float reach = Stretch * (Vector3.Distance(hip, leg.Limb.Lower.position) + Vector3.Distance(leg.Limb.Lower.position, ankle));
			return ShortBy(hip.y - (ankle.y + leg.Offset * hold), new Vector2(hip.x - ankle.x, hip.z - ankle.z).magnitude, reach);
		}

		/// <summary>How far a joint <paramref name="over"/> above its target and <paramref name="aside"/> beside it is out of reach, measured down.</summary>
		internal static float ShortBy(float over, float aside, float reach)
		{
			float down = reach > aside ? Mathf.Sqrt(reach * reach - aside * aside) : 0f;
			return Mathf.Max(0f, over - down);
		}

		private void Bend(Leg leg, Vector3 ankle, Vector3 forward)
		{
			for (int i = 0; i < leg.Turned.Length; i++)
			{
				leg.Animated[i] = leg.Turned[i].localRotation;
			}
			Quaternion sole = leg.Limb.End.rotation;
			Vector3 hip = leg.Limb.Upper.position, knee = leg.Limb.Lower.position, end = leg.Limb.End.position;
			// The knee goes on pointing where the clip has it, and ahead when the leg is all but straight.
			Vector3 along = end - hip;
			Vector3 aside = Vector3.ProjectOnPlane(knee - hip, along);
			RiderPose.Reach(leg.Limb, ankle, aside.sqrMagnitude > 1e-4f ? aside.normalized + forward * 0.2f : forward, 1f);
			Quaternion tip = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, leg.Normal), MostTip);
			leg.Limb.End.rotation = Quaternion.Slerp(Quaternion.identity, tip, leg.Planted * hold) * sole;
			for (int i = 0; i < leg.Turned.Length; i++)
			{
				leg.Posed[i] = leg.Turned[i].localRotation;
			}
		}
	}
}
