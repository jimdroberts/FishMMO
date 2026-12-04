using System;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// <see cref="CharacterBody"/>'s clip bookkeeping without the body: which clips it blends, how heavily and how far into
	/// each, stepped from the same motion and the same acted-out casts, with no model, no graph and no allocation. What the
	/// server runs per tick to know what each observer's body is showing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>A twin, pinned to the body by a test.</b> The weights ease, the stride is stepped, the one-shots count up and the
	/// arms layer envelopes exactly as <see cref="CharacterBody.Pose"/> does, with the body's own constants and its own
	/// gait and air splits (<see cref="CharacterBody.Gait"/>, <see cref="CharacterBody.AirShares"/>).
	/// <c>HitPoseTwinTests</c> drives this and a real body with the same motion and requires the same key from both, so a
	/// change to one that is not made to the other fails there rather than in a fight.
	/// </para>
	/// <para>
	/// <b>What it is fed, and what both peers hold of it</b> (derive, don't send):
	/// <list type="bullet">
	/// <item>Velocity: the body measures it from how far the model moved; the server from how far the recorded position
	/// moved between ticks. Both smooth it at the body's rate.</item>
	/// <item>Grounded: an observer probes the ground under a player's feet (<see cref="ObservedMotion.GroundProbeHeight"/>)
	/// and stands every NPC; the server runs the same probe against the same colliders.</item>
	/// <item>Swimming, climbing, riding, death: what the server already tells observers (the movement-mode broadcast, the
	/// mount buff, the death flag). These poses are not covered (the figure is lifted, tilted or seated past its clips), so
	/// the key reads unknown and the whole body decides.</item>
	/// <item>Crouching: never, for someone else: no observer is told, so no observer draws it.</item>
	/// <item>Swings, casts, guards, rolls and parries: the cast broadcast every observer acts out on the tick it names
	/// (<c>AbilityController.ActOut</c>); the server notes the same action on the same tick.</item>
	/// </list>
	/// </para>
	/// <para>
	/// <b>What cannot agree exactly.</b> Free-running clips (the idle's breathing) and the stride start where each peer
	/// first saw the character; the stride is re-anchored every time the character comes to a stop (both sides zero it once
	/// the legs carry no weight), the idle never is. Which hand an observer punches with alternates from the first punch it
	/// saw, so the server tests both (<see cref="HitPoseKey.ArmsAlternate"/>) unless told the side is known.
	/// </para>
	/// </remarks>
	public sealed class HitPoseModel
	{
		private const int Inputs = CharacterBody.Inputs;
		private const int ArmInputs = CharacterBody.ArmInputs;

		/// <summary>The share of the blend in uncovered states (swim, climb, sit, ride, death) past which the key reads unknown.</summary>
		public const float UncoveredShare = 0.05f;

		private readonly float[] weights = new float[Inputs];
		private readonly float[] targets = new float[Inputs];
		private readonly float[] clipTime = new float[Inputs];
		private readonly float[] clipSpeed = new float[Inputs];
		private readonly float[] lengths = new float[Inputs];
		private readonly bool[] hasClip = new bool[Inputs];
		private readonly float[] armLengths = new float[ArmInputs];
		private readonly bool[] hasArmClip = new bool[ArmInputs];
		private readonly float[] armClipTime = new float[ArmInputs];

		private float walkSpeed = 1.5f, runSpeed = 4f, crouchWalkSpeed = 1.2f, walkLength = 1f, runLength = 1f;
		private bool configured;

		private float speed;
		private float phase;
		private float airborne;
		private float rollTime = -1f;
		private bool dead;
		private bool sitting;
		private bool riding;
		private bool swimming;
		private bool climbing;

		private enum ArmsAction { None, Punch, Cast, Block, Deflect }
		private ArmsAction armsAction;
		private int armsInput;
		private int soloArms = -1;
		private float armsTime = -1f;
		private float armsLength;
		private bool blocking;
		private int punchSide;
		private float armsWeight;

		/// <summary>
		/// True when which hand a punch is thrown with is known to match the viewer's (a test, or a body this model mirrors
		/// from its start); false on the server, where each observer alternates from its own first punch.
		/// </summary>
		public bool PunchSideKnown;

		/// <summary>The key for the pose after the last <see cref="Step"/>.</summary>
		public HitPoseKey Key { get; private set; }

		/// <summary>True once <see cref="Configure"/> has read a set.</summary>
		public bool IsConfigured => configured;

		/// <summary>Reads the clip lengths, which clips the model has, and its gait speeds from a baked set; then resets.</summary>
		public void Configure(HitboxTrackSet set)
		{
			configured = set != null && set.IsUsable;
			if (!configured)
			{
				return;
			}
			for (int i = 0; i < Inputs; i++)
			{
				HitPoseClip clip = CharacterBody.ClipOfInput(i);
				lengths[i] = set.LengthOf(clip);
				hasClip[i] = set.HasOwn(clip);
				if (lengths[i] <= 0f)
				{
					lengths[i] = 1f;
				}
			}
			for (int i = 0; i < ArmInputs; i++)
			{
				HitPoseClip clip = CharacterBody.ClipOfArmsInput(i);
				hasArmClip[i] = set.HasOwn(clip);
				armLengths[i] = Mathf.Max(0.1f, set.LengthOf(clip));
			}
			walkSpeed = set.WalkSpeed;
			runSpeed = Mathf.Max(set.RunSpeed, walkSpeed + 0.5f);
			crouchWalkSpeed = set.CrouchWalkSpeed;
			walkLength = Mathf.Max(lengths[CharacterBody.Walk], 0.1f);
			runLength = Mathf.Max(lengths[CharacterBody.Run], 0.1f);
			Reset();
		}

		/// <summary>Stands it still at idle, nothing in hand: a fresh body, or one seen again after a gap.</summary>
		public void Reset()
		{
			Array.Clear(weights, 0, Inputs);
			Array.Clear(targets, 0, Inputs);
			Array.Clear(clipTime, 0, Inputs);
			Array.Clear(armClipTime, 0, ArmInputs);
			for (int i = 0; i < Inputs; i++)
			{
				clipSpeed[i] = 1f;
			}
			// Stepped by hand in the body (SetSpeed 0): the shared stride, the climb, the one-shots, the held rise.
			clipSpeed[CharacterBody.Walk] = 0f;
			clipSpeed[CharacterBody.Run] = 0f;
			clipSpeed[CharacterBody.Climb] = 0f;
			clipSpeed[CharacterBody.Rolling] = 0f;
			clipSpeed[CharacterBody.Dying] = 0f;
			clipSpeed[CharacterBody.JumpUp] = 0f;
			weights[CharacterBody.Idle] = 1f;
			speed = 0f;
			phase = 0f;
			airborne = 0f;
			rollTime = -1f;
			dead = false;
			sitting = false;
			riding = false;
			swimming = false;
			climbing = false;
			armsAction = ArmsAction.None;
			armsInput = 0;
			soloArms = -1;
			armsTime = -1f;
			armsLength = 0f;
			blocking = false;
			punchSide = 0;
			armsWeight = 0f;
			Key = HitPoseKey.Unknown;
		}

		// ── Acted out (CharacterBody's own rules for when each is refused) ──

		/// <summary>Applies one acted-out cast, as <c>AbilityController.ActOut</c> tells the body.</summary>
		public void Act(HitPoseAction action)
		{
			switch (action)
			{
				case HitPoseAction.Attack: Punch(); break;
				case HitPoseAction.Cast: Cast(); break;
				case HitPoseAction.Block: blocking = true; break;
				case HitPoseAction.Unblock: blocking = false; break;
				case HitPoseAction.Roll: Roll(); break;
				case HitPoseAction.Deflect: Deflect(); break;
			}
		}

		private void Punch()
		{
			if (!ArmsFree() || !hasArmClip[CharacterBody.PunchRight] || !hasArmClip[CharacterBody.PunchLeft]
				|| (armsAction == ArmsAction.Punch && armsTime >= 0f && armsTime < armsLength * 0.55f))
			{
				return;
			}
			punchSide = 1 - punchSide;
			StartArms(ArmsAction.Punch, punchSide == 0 ? CharacterBody.PunchRight : CharacterBody.PunchLeft);
		}

		private void Cast()
		{
			if (ArmsFree() && hasArmClip[CharacterBody.CastArms])
			{
				StartArms(ArmsAction.Cast, CharacterBody.CastArms);
			}
		}

		private void Deflect()
		{
			if (ArmsFree() && hasArmClip[CharacterBody.DeflectArms])
			{
				StartArms(ArmsAction.Deflect, CharacterBody.DeflectArms);
			}
		}

		private void Roll()
		{
			if (!dead && hasClip[CharacterBody.Rolling] && !swimming && !climbing)
			{
				rollTime = 0f;
				sitting = false;
			}
		}

		private bool ArmsFree() => !dead && !swimming && !climbing && !sitting && rollTime < 0f;

		private void StartArms(ArmsAction action, int input)
		{
			armsAction = action;
			armsInput = input;
			armsTime = 0f;
			armsLength = armLengths[input];
		}

		// ── Each step ──

		/// <summary>
		/// One step of the character's motion, as <see cref="CharacterBody.Pose"/> takes one frame of it, then the graph's
		/// own advance of every free-running clip; <see cref="Key"/> is the pose after it.
		/// </summary>
		/// <param name="motion">The motion: velocity, footing, water, ladder (StillWater is not read).</param>
		/// <param name="isDead">Dead (the death flag).</param>
		/// <param name="isRiding">Astride a mount.</param>
		/// <param name="deltaTime">Seconds stepped.</param>
		public void Step(in CharacterMotion motion, bool isDead, bool isRiding, float deltaTime)
		{
			if (!configured || deltaTime <= 0f)
			{
				return;
			}
			if (isDead && !dead)
			{
				dead = true;
				clipTime[CharacterBody.Dying] = 0f;
				rollTime = -1f;
				armsTime = -1f;
				blocking = false;
				sitting = false;
			}
			else if (!isDead && dead)
			{
				dead = false;
			}
			if (isRiding && !riding)
			{
				sitting = false;
				armsTime = -1f;
			}
			riding = isRiding;

			bool slow = dead || sitting || weights[CharacterBody.SitGround] + weights[CharacterBody.SitSeat] + weights[CharacterBody.Dying] > 0.02f ||
				riding != (weights[CharacterBody.Ride] > 0.5f);
			float follow = 1f - Mathf.Exp(-(slow ? CharacterBody.SlowRate : CharacterBody.BlendRate) * deltaTime);
			if (dead && clipTime[CharacterBody.Dying] < lengths[CharacterBody.Dying])
			{
				follow = 1f - Mathf.Exp(-CharacterBody.BlendRate * deltaTime);
			}
			Vector3 velocity = motion.Velocity;
			swimming = motion.Swimming;
			climbing = motion.Climbing;
			bool grounded = motion.Grounded;
			bool crouching = motion.Crouching;
			float flat = new Vector2(velocity.x, velocity.z).magnitude;
			float measure = climbing ? Mathf.Abs(velocity.y) : swimming ? velocity.magnitude : flat;
			speed = Mathf.Lerp(speed, measure, follow);
			float stroke = SwimPose.Stroke(speed);
			airborne = grounded || swimming || climbing ? 0f : airborne + deltaTime;
			if (sitting && (swimming || climbing || airborne > CharacterBody.AirDelay))
			{
				sitting = false;
			}

			Array.Clear(targets, 0, Inputs);
			if (dead)
			{
				targets[CharacterBody.Dying] = 1f;
				clipTime[CharacterBody.Dying] = Mathf.Min(clipTime[CharacterBody.Dying] + deltaTime, lengths[CharacterBody.Dying]);
			}
			else if (rollTime >= 0f)
			{
				rollTime += deltaTime;
				if (rollTime >= lengths[CharacterBody.Rolling])
				{
					rollTime = -1f;
				}
				else
				{
					targets[CharacterBody.Rolling] = 1f;
					clipTime[CharacterBody.Rolling] = rollTime;
				}
			}
			if (targets[CharacterBody.Dying] == 0f && targets[CharacterBody.Rolling] == 0f)
			{
				Locomote(velocity, crouching, stroke, deltaTime);
			}

			float sum = 0f;
			for (int i = 0; i < Inputs; i++)
			{
				float rate = (i == CharacterBody.Rolling && targets[i] > weights[i]) ? 1f - Mathf.Exp(-4f * CharacterBody.BlendRate * deltaTime) : follow;
				weights[i] = Mathf.Lerp(weights[i], targets[i], rate);
				sum += weights[i];
			}
			if (CharacterBody.StrideRests(weights, targets))
			{
				phase = 0f;
			}
			ArmsStep(deltaTime);

			// The graph's own advance: every clip not stepped by hand runs on at its speed.
			for (int i = 0; i < Inputs; i++)
			{
				clipTime[i] += deltaTime * clipSpeed[i];
			}

			Key = BuildKey(sum);
		}

		private void Locomote(Vector3 velocity, bool crouching, float stroke, float deltaTime)
		{
			if (riding)
			{
				targets[CharacterBody.Ride] = 1f;
			}
			else if (sitting)
			{
				targets[CharacterBody.SitGround] = 1f;
			}
			else if (climbing)
			{
				targets[CharacterBody.Climb] = 1f;
			}
			else if (swimming)
			{
				// Uncovered either way; the shares only keep the weights easing as the body's do.
				targets[CharacterBody.Tread] = 1f - stroke;
				targets[CharacterBody.Surface] = stroke;
			}
			else if (airborne > CharacterBody.AirDelay)
			{
				CharacterBody.AirShares(velocity.y, out float up, out float top, out float down);
				targets[CharacterBody.JumpUp] = up;
				targets[CharacterBody.MidAir] = top;
				targets[CharacterBody.Fall] = down;
				clipTime[CharacterBody.JumpUp] = lengths[CharacterBody.JumpUp] * 0.5f;
			}
			else if (crouching)
			{
				float share = Mathf.Clamp01(speed / crouchWalkSpeed);
				targets[CharacterBody.CrouchIdle] = 1f - share;
				targets[CharacterBody.CrouchWalk] = share;
				clipSpeed[CharacterBody.CrouchWalk] = Mathf.Clamp(speed / crouchWalkSpeed, 0.5f, 2f);
			}
			else
			{
				CharacterBody.Gait(speed, walkSpeed, runSpeed, out float idle, out float walk, out float run, out float rate);
				targets[CharacterBody.Idle] = idle;
				targets[CharacterBody.Walk] = walk;
				targets[CharacterBody.Run] = run;
				float running = run > 0f ? Mathf.Clamp01(run / Mathf.Max(1e-4f, run + walk)) : 0f;
				phase = Mathf.Repeat(phase + deltaTime * rate / Mathf.Lerp(walkLength, runLength, running), 1f);
				clipTime[CharacterBody.Walk] = phase * walkLength;
				clipTime[CharacterBody.Run] = phase * runLength;
			}
		}

		private void ArmsStep(float deltaTime)
		{
			float target = 0f;
			if (!ArmsFree())
			{
				armsTime = -1f;
			}
			else if (armsTime >= 0f)
			{
				armsTime += deltaTime;
				if (armsTime >= armsLength)
				{
					armsTime = -1f;
				}
				else
				{
					soloArms = armsInput;
					armClipTime[armsInput] = armsTime;
					target = Mathf.Clamp01(armsTime / CharacterBody.ArmsIn) * Mathf.Clamp01((armsLength - armsTime) / (armsLength * 0.25f));
					armsWeight = target;
					return;
				}
			}
			if (blocking && ArmsFree() && hasArmClip[CharacterBody.BlockArms])
			{
				soloArms = CharacterBody.BlockArms;
				armClipTime[CharacterBody.BlockArms] = Mathf.Repeat(armClipTime[CharacterBody.BlockArms] + deltaTime, armLengths[CharacterBody.BlockArms]);
				target = 1f;
			}
			armsWeight = Mathf.Lerp(armsWeight, target, 1f - Mathf.Exp(-CharacterBody.BlendRate * deltaTime));
		}

		/// <summary>The three heaviest covered inputs and the arms layer, as a key; unknown when an uncovered state has weight.</summary>
		private HitPoseKey BuildKey(float sum)
		{
			return CharacterBody.KeyFromWeights(weights, sum, clipTime, lengths, soloArms, armClipTime, armLengths, armsWeight,
				PunchSideKnown);
		}
	}
}
