using FishMMO.Core;
using Unity.Collections;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The per-input numbers of a pose twin (<see cref="HitPoseTwinRules"/>), as one row of floats: the five whole-body
	/// arrays of <see cref="CharacterBody.Inputs"/> entries, then the two arms arrays of <see cref="CharacterBody.ArmInputs"/>.
	/// </summary>
	public static class HitPoseLanes
	{
		/// <summary>Each whole-body input's blend weight.</summary>
		public const int Weights = 0;
		/// <summary>Each whole-body input's target weight this step.</summary>
		public const int Targets = Weights + CharacterBody.Inputs;
		/// <summary>How far into each whole-body clip, seconds.</summary>
		public const int ClipTime = Targets + CharacterBody.Inputs;
		/// <summary>How fast each whole-body clip runs on by itself (0 for the ones stepped by hand).</summary>
		public const int ClipSpeed = ClipTime + CharacterBody.Inputs;
		/// <summary>Each whole-body clip's length, seconds (from the set).</summary>
		public const int Lengths = ClipSpeed + CharacterBody.Inputs;
		/// <summary>Each arms clip's length, seconds (from the set).</summary>
		public const int ArmLengths = Lengths + CharacterBody.Inputs;
		/// <summary>How far into each arms clip, seconds.</summary>
		public const int ArmClipTime = ArmLengths + CharacterBody.ArmInputs;
		/// <summary>Floats in one row.</summary>
		public const int Stride = ArmClipTime + CharacterBody.ArmInputs;
	}

	/// <summary>A row of <see cref="HitPoseLanes"/>, wherever it is held: indexed by lane, 0 to <see cref="HitPoseLanes.Stride"/> - 1.</summary>
	public interface IHitPoseLanes
	{
		/// <summary>The float in <paramref name="lane"/>.</summary>
		float this[int lane] { get; set; }
	}

	/// <summary>A row of lanes in a managed array (<see cref="HitPoseModel"/>).</summary>
	public struct HitPoseArrayLanes : IHitPoseLanes
	{
		/// <summary>The row, <see cref="HitPoseLanes.Stride"/> long.</summary>
		public float[] Values;

		/// <inheritdoc />
		public float this[int lane]
		{
			get => Values[lane];
			set => Values[lane] = value;
		}
	}

	/// <summary>A row of lanes inside a native array of rows (<see cref="HitPoseRows"/>), readable by a compiled job.</summary>
	public struct HitPoseNativeLanes : IHitPoseLanes
	{
		/// <summary>Every row.</summary>
		public NativeArray<float> Values;

		/// <summary>Where this row starts in <see cref="Values"/>.</summary>
		public int Base;

		/// <inheritdoc />
		public float this[int lane]
		{
			get => Values[Base + lane];
			set => Values[Base + lane] = value;
		}
	}

	/// <summary>
	/// The easing factors of one step length, worked out once (each is an exponential) and shared by every twin stepped
	/// with it: a recording pass steps every character by the same tick, so it pays for them once, on the main thread.
	/// </summary>
	/// <remarks>
	/// Each factor is the expression the twin always used, so a twin stepped with these takes exactly the numbers it took
	/// working them out itself; and no exponential is evaluated inside a compiled job, whose math library may round one
	/// differently from the engine's.
	/// </remarks>
	public struct HitPoseRates
	{
		/// <summary>Seconds stepped.</summary>
		public float DeltaTime;
		/// <summary>The blend's ease at the body's own rate (<see cref="CharacterBody.BlendRate"/>), also the arms layer's.</summary>
		public float Follow;
		/// <summary>The blend's ease while sitting, riding, dying or rising (<see cref="CharacterBody.SlowRate"/>).</summary>
		public float SlowFollow;
		/// <summary>A roll's weight coming in (four times the blend rate).</summary>
		public float RollIn;
		/// <summary>The observed velocity's ease (<see cref="ObservedMotion.VelocityRate"/>).</summary>
		public float VelocityFollow;

		/// <summary>The factors for a step of <paramref name="deltaTime"/> seconds.</summary>
		public static HitPoseRates For(float deltaTime)
		{
			return new HitPoseRates
			{
				DeltaTime = deltaTime,
				Follow = 1f - Mathf.Exp(-CharacterBody.BlendRate * deltaTime),
				SlowFollow = 1f - Mathf.Exp(-CharacterBody.SlowRate * deltaTime),
				RollIn = 1f - Mathf.Exp(-4f * CharacterBody.BlendRate * deltaTime),
				VelocityFollow = 1f - Mathf.Exp(-ObservedMotion.VelocityRate * deltaTime),
			};
		}
	}

	/// <summary>
	/// One pose twin's numbers that are not per input (<see cref="HitPoseLanes"/> holds those): its configuration, its
	/// clip bookkeeping, the key of its last step and the motion the recorder observed. Plain data with byte flags, so a
	/// row of these can be stepped by a compiled job.
	/// </summary>
	public struct HitPoseTwin
	{
		// ── Configuration (HitPoseTwinRules.Configure) ──

		/// <summary>The set's walk clip's own speed, m/s.</summary>
		public float WalkSpeed;
		/// <summary>The set's run clip's own speed, m/s.</summary>
		public float RunSpeed;
		/// <summary>The set's crouch walk's own speed, m/s.</summary>
		public float CrouchWalkSpeed;
		/// <summary>The walk clip's length, seconds.</summary>
		public float WalkLength;
		/// <summary>The run clip's length, seconds.</summary>
		public float RunLength;
		/// <summary>A bit per whole-body input whose clip the set has of its own.</summary>
		public uint HasClip;
		/// <summary>A bit per arms input whose clip the set has of its own.</summary>
		public uint HasArmClip;
		/// <summary>1 once configured from a usable set.</summary>
		public byte Configured;
		/// <summary>1 when which hand a punch is thrown with is known to match the viewer's (<see cref="HitPoseModel.PunchSideKnown"/>).</summary>
		public byte PunchSideKnown;

		// ── The body's bookkeeping ──

		/// <summary>The eased speed the blend follows.</summary>
		public float Speed;
		/// <summary>The shared stride's phase, 0 to 1.</summary>
		public float Phase;
		/// <summary>Seconds off the ground.</summary>
		public float Airborne;
		/// <summary>Seconds into a roll, or -1.</summary>
		public float RollTime;
		/// <summary>1 while dead.</summary>
		public byte Dead;
		/// <summary>1 while sitting.</summary>
		public byte Sitting;
		/// <summary>1 while astride a mount.</summary>
		public byte Riding;
		/// <summary>1 while swimming.</summary>
		public byte Swimming;
		/// <summary>1 while climbing.</summary>
		public byte Climbing;
		/// <summary>1 while the guard is held.</summary>
		public byte Blocking;
		/// <summary>The arms action under way (<see cref="HitPoseTwinRules"/>' arms actions).</summary>
		public byte ArmsAction;
		/// <summary>The arms input the action plays.</summary>
		public int ArmsInput;
		/// <summary>The arms input last soloed, or -1 before any.</summary>
		public int SoloArms;
		/// <summary>Which hand the last punch was thrown with (0 right, 1 left).</summary>
		public int PunchSide;
		/// <summary>Seconds into the arms action, or -1.</summary>
		public float ArmsTime;
		/// <summary>The arms action's length, seconds.</summary>
		public float ArmsLength;
		/// <summary>The arms layer's weight, 0 to 1.</summary>
		public float ArmsWeight;
		/// <summary>The pose after the last step.</summary>
		public HitPoseKey Key;

		// ── The motion the recorder observed (HitPoseTwinRules.ObserveVelocity) ──

		/// <summary>Where the character stood at the last recorded step.</summary>
		public Vector3 LastPosition;
		/// <summary>The smoothed velocity the twin steps with.</summary>
		public Vector3 Velocity;
		/// <summary>1 once <see cref="LastPosition"/> holds a step.</summary>
		public byte HasLastPosition;

		/// <summary>A twin as a new <see cref="HitPoseModel"/> starts: unconfigured, nothing in hand, no key.</summary>
		public static HitPoseTwin Initial => new HitPoseTwin
		{
			WalkSpeed = 1.5f,
			RunSpeed = 4f,
			CrouchWalkSpeed = 1.2f,
			WalkLength = 1f,
			RunLength = 1f,
			RollTime = -1f,
			SoloArms = -1,
			ArmsTime = -1f,
		};
	}

	/// <summary>
	/// <see cref="CharacterBody"/>'s clip bookkeeping without the body, over a <see cref="HitPoseTwin"/> and its
	/// <see cref="HitPoseLanes"/>: the one implementation behind both <see cref="HitPoseModel"/> (managed arrays) and the
	/// server's hit-pose rows stepped on the job workers (<see cref="HitPoseRows"/>, <see cref="HitPoseBatch"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Exactly the body's arithmetic.</b> Each step is the body's own operations in the body's own order, so the twin's
	/// key is bit for bit the one the managed model always produced (<c>HitPoseRowEquivalenceTests</c>), and
	/// <c>HitboxGateTests</c> still holds it to a real body. Nothing here evaluates an exponential: the step's easing
	/// factors come in as <see cref="HitPoseRates"/>, worked out once with the engine's own math.
	/// </para>
	/// <para>
	/// <b>Compiled-job safe.</b> Plain structs, constants and Mathf only; no managed object is read in a step (the set is
	/// read only by <see cref="Configure"/>, on the main thread).
	/// </para>
	/// </remarks>
	public static class HitPoseTwinRules
	{
		private const int Inputs = CharacterBody.Inputs;
		private const int ArmInputs = CharacterBody.ArmInputs;

		/// <summary>The arms actions <see cref="HitPoseTwin.ArmsAction"/> holds.</summary>
		private const byte ArmsNone = 0, ArmsPunch = 1, ArmsCast = 2, ArmsBlock = 3, ArmsDeflect = 4;

		private const int W = HitPoseLanes.Weights;
		private const int T = HitPoseLanes.Targets;
		private const int CT = HitPoseLanes.ClipTime;
		private const int CS = HitPoseLanes.ClipSpeed;
		private const int L = HitPoseLanes.Lengths;
		private const int AL = HitPoseLanes.ArmLengths;
		private const int ACT = HitPoseLanes.ArmClipTime;

		private static bool HasClip(in HitPoseTwin twin, int input) => (twin.HasClip & (1u << input)) != 0u;

		private static bool HasArmClip(in HitPoseTwin twin, int input) => (twin.HasArmClip & (1u << input)) != 0u;

		/// <summary>
		/// Reads the clip lengths, which clips the model has, and its gait speeds from a baked set; then resets. A set that
		/// is missing or unusable leaves the twin unconfigured (it never steps). Main thread: reads the set.
		/// </summary>
		public static void Configure<TLanes>(ref HitPoseTwin twin, ref TLanes lanes, HitboxTrackSet set) where TLanes : struct, IHitPoseLanes
		{
			bool configured = set != null && set.IsUsable;
			twin.Configured = configured ? (byte)1 : (byte)0;
			if (!configured)
			{
				return;
			}
			uint hasClip = 0u;
			for (int i = 0; i < Inputs; i++)
			{
				HitPoseClip clip = CharacterBody.ClipOfInput(i);
				lanes[L + i] = set.LengthOf(clip);
				if (set.HasOwn(clip))
				{
					hasClip |= 1u << i;
				}
				if (lanes[L + i] <= 0f)
				{
					lanes[L + i] = 1f;
				}
			}
			twin.HasClip = hasClip;
			uint hasArmClip = 0u;
			for (int i = 0; i < ArmInputs; i++)
			{
				HitPoseClip clip = CharacterBody.ClipOfArmsInput(i);
				if (set.HasOwn(clip))
				{
					hasArmClip |= 1u << i;
				}
				lanes[AL + i] = Mathf.Max(0.1f, set.LengthOf(clip));
			}
			twin.HasArmClip = hasArmClip;
			twin.WalkSpeed = set.WalkSpeed;
			twin.RunSpeed = Mathf.Max(set.RunSpeed, twin.WalkSpeed + 0.5f);
			twin.CrouchWalkSpeed = set.CrouchWalkSpeed;
			twin.WalkLength = Mathf.Max(lanes[L + CharacterBody.Walk], 0.1f);
			twin.RunLength = Mathf.Max(lanes[L + CharacterBody.Run], 0.1f);
			Reset(ref twin, ref lanes);
		}

		/// <summary>Stands it still at idle, nothing in hand: a fresh body, or one seen again after a gap. Keeps the configuration.</summary>
		public static void Reset<TLanes>(ref HitPoseTwin twin, ref TLanes lanes) where TLanes : struct, IHitPoseLanes
		{
			for (int i = 0; i < Inputs; i++)
			{
				lanes[W + i] = 0f;
				lanes[T + i] = 0f;
				lanes[CT + i] = 0f;
				lanes[CS + i] = 1f;
			}
			for (int i = 0; i < ArmInputs; i++)
			{
				lanes[ACT + i] = 0f;
			}
			// Stepped by hand in the body (SetSpeed 0): the shared stride, the climb, the one-shots, the held rise.
			lanes[CS + CharacterBody.Walk] = 0f;
			lanes[CS + CharacterBody.Run] = 0f;
			lanes[CS + CharacterBody.Climb] = 0f;
			lanes[CS + CharacterBody.Rolling] = 0f;
			lanes[CS + CharacterBody.Dying] = 0f;
			lanes[CS + CharacterBody.JumpUp] = 0f;
			lanes[W + CharacterBody.Idle] = 1f;
			twin.Speed = 0f;
			twin.Phase = 0f;
			twin.Airborne = 0f;
			twin.RollTime = -1f;
			twin.Dead = 0;
			twin.Sitting = 0;
			twin.Riding = 0;
			twin.Swimming = 0;
			twin.Climbing = 0;
			twin.ArmsAction = ArmsNone;
			twin.ArmsInput = 0;
			twin.SoloArms = -1;
			twin.ArmsTime = -1f;
			twin.ArmsLength = 0f;
			twin.Blocking = 0;
			twin.PunchSide = 0;
			twin.ArmsWeight = 0f;
			twin.Key = HitPoseKey.Unknown;
		}

		// ── Acted out (CharacterBody's own rules for when each is refused) ──

		/// <summary>Applies one acted-out cast, as <c>AbilityController.ActOut</c> tells the body.</summary>
		public static void Act<TLanes>(ref HitPoseTwin twin, ref TLanes lanes, HitPoseAction action) where TLanes : struct, IHitPoseLanes
		{
			switch (action)
			{
				case HitPoseAction.Attack: Punch(ref twin, ref lanes); break;
				case HitPoseAction.Cast: Cast(ref twin, ref lanes); break;
				case HitPoseAction.Block: twin.Blocking = 1; break;
				case HitPoseAction.Unblock: twin.Blocking = 0; break;
				case HitPoseAction.Roll: Roll(ref twin); break;
				case HitPoseAction.Deflect: Deflect(ref twin, ref lanes); break;
			}
		}

		private static void Punch<TLanes>(ref HitPoseTwin twin, ref TLanes lanes) where TLanes : struct, IHitPoseLanes
		{
			if (!ArmsFree(in twin) || !HasArmClip(in twin, CharacterBody.PunchRight) || !HasArmClip(in twin, CharacterBody.PunchLeft)
				|| (twin.ArmsAction == ArmsPunch && twin.ArmsTime >= 0f && twin.ArmsTime < twin.ArmsLength * 0.55f))
			{
				return;
			}
			twin.PunchSide = 1 - twin.PunchSide;
			StartArms(ref twin, ref lanes, ArmsPunch, twin.PunchSide == 0 ? CharacterBody.PunchRight : CharacterBody.PunchLeft);
		}

		private static void Cast<TLanes>(ref HitPoseTwin twin, ref TLanes lanes) where TLanes : struct, IHitPoseLanes
		{
			if (ArmsFree(in twin) && HasArmClip(in twin, CharacterBody.CastArms))
			{
				StartArms(ref twin, ref lanes, ArmsCast, CharacterBody.CastArms);
			}
		}

		private static void Deflect<TLanes>(ref HitPoseTwin twin, ref TLanes lanes) where TLanes : struct, IHitPoseLanes
		{
			if (ArmsFree(in twin) && HasArmClip(in twin, CharacterBody.DeflectArms))
			{
				StartArms(ref twin, ref lanes, ArmsDeflect, CharacterBody.DeflectArms);
			}
		}

		private static void Roll(ref HitPoseTwin twin)
		{
			if (twin.Dead == 0 && HasClip(in twin, CharacterBody.Rolling) && twin.Swimming == 0 && twin.Climbing == 0)
			{
				twin.RollTime = 0f;
				twin.Sitting = 0;
			}
		}

		private static bool ArmsFree(in HitPoseTwin twin) =>
			twin.Dead == 0 && twin.Swimming == 0 && twin.Climbing == 0 && twin.Sitting == 0 && twin.RollTime < 0f;

		private static void StartArms<TLanes>(ref HitPoseTwin twin, ref TLanes lanes, byte action, int input) where TLanes : struct, IHitPoseLanes
		{
			twin.ArmsAction = action;
			twin.ArmsInput = input;
			twin.ArmsTime = 0f;
			twin.ArmsLength = lanes[AL + input];
		}

		// ── Each step ──

		/// <summary>
		/// The velocity the twin steps with on a recorded tick, from where the character stands now and where it stood at the
		/// last: how far it moved over the tick, smoothed at an observer's body's rate (<see cref="ObservedMotion.VelocityRate"/>);
		/// a move past <see cref="ObservedMotion.TeleportSpeedSquared"/> is a teleport and reads zero.
		/// </summary>
		public static Vector3 ObserveVelocity(ref HitPoseTwin twin, Vector3 position, in HitPoseRates rates)
		{
			if (twin.HasLastPosition != 0)
			{
				Vector3 moved = (position - twin.LastPosition) / rates.DeltaTime;
				twin.Velocity = moved.sqrMagnitude > ObservedMotion.TeleportSpeedSquared
					? new Vector3(0f, 0f, 0f)
					: Vector3.Lerp(twin.Velocity, moved, rates.VelocityFollow);
			}
			twin.LastPosition = position;
			twin.HasLastPosition = 1;
			return twin.Velocity;
		}

		/// <summary>
		/// One recorded tick of one row of <see cref="HitPoseRows"/>, wherever it runs (the step job on a worker, or the main
		/// thread with batching off): the observed velocity, the twin's step, and the pose into the ring on
		/// <paramref name="tick"/>.
		/// </summary>
		/// <remarks>Here rather than on <see cref="HitPoseRows"/>, whose statics a compiled job must not touch.</remarks>
		public static void StepRow(NativeArray<HitPoseTwin> twins, NativeArray<float> lanes, NativeArray<HitPoseRing> rings,
			NativeArray<uint> ringTicks, NativeArray<HitPoseKey> ringKeys, int ringStride, int slot, UnityEngine.Vector3 position,
			bool grounded, bool swimming, bool climbing, bool dead, bool riding, uint tick, in HitPoseRates rates)
		{
			HitPoseTwin twin = twins[slot];
			UnityEngine.Vector3 velocity = ObserveVelocity(ref twin, position, in rates);
			var motion = new CharacterMotion
			{
				Velocity = velocity,
				Grounded = grounded,
				Swimming = swimming,
				Climbing = climbing,
				StillWater = float.NaN,
			};
			var view = new HitPoseNativeLanes { Values = lanes, Base = slot * HitPoseLanes.Stride };
			Step(ref twin, ref view, in motion, dead, riding, in rates);
			twins[slot] = twin;

			HitPoseRing ring = rings[slot];
			int at = HitPoseRingRules.Record(ref ring);
			if (at >= 0)
			{
				int entry = slot * ringStride + at;
				ringTicks[entry] = tick;
				ringKeys[entry] = twin.Key;
			}
			rings[slot] = ring;
		}

		/// <summary>Forgets the observed motion: the next recorded tick starts the velocity from rest.</summary>
		public static void ForgetMotion(ref HitPoseTwin twin)
		{
			twin.HasLastPosition = 0;
			twin.Velocity = new Vector3(0f, 0f, 0f);
		}

		/// <summary>
		/// One step of the character's motion, as <see cref="CharacterBody.Pose"/> takes one frame of it, then the graph's own
		/// advance of every free-running clip; <see cref="HitPoseTwin.Key"/> is the pose after it.
		/// </summary>
		/// <param name="twin">The twin.</param>
		/// <param name="lanes">Its lanes.</param>
		/// <param name="motion">The motion: velocity, footing, water, ladder (StillWater is not read).</param>
		/// <param name="isDead">Dead (the death flag).</param>
		/// <param name="isRiding">Astride a mount.</param>
		/// <param name="rates">The step's length and its easing factors.</param>
		public static void Step<TLanes>(ref HitPoseTwin twin, ref TLanes lanes, in CharacterMotion motion, bool isDead, bool isRiding,
			in HitPoseRates rates) where TLanes : struct, IHitPoseLanes
		{
			float deltaTime = rates.DeltaTime;
			if (twin.Configured == 0 || deltaTime <= 0f)
			{
				return;
			}
			if (isDead && twin.Dead == 0)
			{
				twin.Dead = 1;
				lanes[CT + CharacterBody.Dying] = 0f;
				twin.RollTime = -1f;
				twin.ArmsTime = -1f;
				twin.Blocking = 0;
				twin.Sitting = 0;
			}
			else if (!isDead && twin.Dead != 0)
			{
				twin.Dead = 0;
			}
			if (isRiding && twin.Riding == 0)
			{
				twin.Sitting = 0;
				twin.ArmsTime = -1f;
			}
			twin.Riding = isRiding ? (byte)1 : (byte)0;

			bool dead = twin.Dead != 0;
			bool riding = twin.Riding != 0;
			bool slow = dead || twin.Sitting != 0 ||
				lanes[W + CharacterBody.SitGround] + lanes[W + CharacterBody.SitSeat] + lanes[W + CharacterBody.Dying] > 0.02f ||
				riding != (lanes[W + CharacterBody.Ride] > 0.5f);
			float follow = slow ? rates.SlowFollow : rates.Follow;
			if (dead && lanes[CT + CharacterBody.Dying] < lanes[L + CharacterBody.Dying])
			{
				follow = rates.Follow;
			}
			Vector3 velocity = motion.Velocity;
			twin.Swimming = motion.Swimming ? (byte)1 : (byte)0;
			twin.Climbing = motion.Climbing ? (byte)1 : (byte)0;
			bool swimming = motion.Swimming;
			bool climbing = motion.Climbing;
			bool grounded = motion.Grounded;
			bool crouching = motion.Crouching;
			float flat = new Vector2(velocity.x, velocity.z).magnitude;
			float measure = climbing ? Mathf.Abs(velocity.y) : swimming ? velocity.magnitude : flat;
			twin.Speed = Mathf.Lerp(twin.Speed, measure, follow);
			float stroke = SwimPose.Stroke(twin.Speed);
			twin.Airborne = grounded || swimming || climbing ? 0f : twin.Airborne + deltaTime;
			if (twin.Sitting != 0 && (swimming || climbing || twin.Airborne > CharacterBody.AirDelay))
			{
				twin.Sitting = 0;
			}

			for (int i = 0; i < Inputs; i++)
			{
				lanes[T + i] = 0f;
			}
			if (dead)
			{
				lanes[T + CharacterBody.Dying] = 1f;
				lanes[CT + CharacterBody.Dying] = Mathf.Min(lanes[CT + CharacterBody.Dying] + deltaTime, lanes[L + CharacterBody.Dying]);
			}
			else if (twin.RollTime >= 0f)
			{
				twin.RollTime += deltaTime;
				if (twin.RollTime >= lanes[L + CharacterBody.Rolling])
				{
					twin.RollTime = -1f;
				}
				else
				{
					lanes[T + CharacterBody.Rolling] = 1f;
					lanes[CT + CharacterBody.Rolling] = twin.RollTime;
				}
			}
			if (lanes[T + CharacterBody.Dying] == 0f && lanes[T + CharacterBody.Rolling] == 0f)
			{
				Locomote(ref twin, ref lanes, velocity, crouching, stroke, deltaTime);
			}

			float sum = 0f;
			for (int i = 0; i < Inputs; i++)
			{
				float rate = (i == CharacterBody.Rolling && lanes[T + i] > lanes[W + i]) ? rates.RollIn : follow;
				lanes[W + i] = Mathf.Lerp(lanes[W + i], lanes[T + i], rate);
				sum += lanes[W + i];
			}
			if (StrideRests(ref lanes))
			{
				twin.Phase = 0f;
			}
			ArmsStep(ref twin, ref lanes, deltaTime, rates.Follow);

			// The graph's own advance: every clip not stepped by hand runs on at its speed.
			for (int i = 0; i < Inputs; i++)
			{
				lanes[CT + i] += deltaTime * lanes[CS + i];
			}

			twin.Key = BuildKey(in twin, ref lanes, sum);
		}

		private static void Locomote<TLanes>(ref HitPoseTwin twin, ref TLanes lanes, Vector3 velocity, bool crouching, float stroke, float deltaTime)
			where TLanes : struct, IHitPoseLanes
		{
			if (twin.Riding != 0)
			{
				lanes[T + CharacterBody.Ride] = 1f;
			}
			else if (twin.Sitting != 0)
			{
				lanes[T + CharacterBody.SitGround] = 1f;
			}
			else if (twin.Climbing != 0)
			{
				lanes[T + CharacterBody.Climb] = 1f;
			}
			else if (twin.Swimming != 0)
			{
				// Uncovered either way; the shares only keep the weights easing as the body's do.
				lanes[T + CharacterBody.Tread] = 1f - stroke;
				lanes[T + CharacterBody.Surface] = stroke;
			}
			else if (twin.Airborne > CharacterBody.AirDelay)
			{
				CharacterBody.AirShares(velocity.y, out float up, out float top, out float down);
				lanes[T + CharacterBody.JumpUp] = up;
				lanes[T + CharacterBody.MidAir] = top;
				lanes[T + CharacterBody.Fall] = down;
				lanes[CT + CharacterBody.JumpUp] = lanes[L + CharacterBody.JumpUp] * 0.5f;
			}
			else if (crouching)
			{
				float share = Mathf.Clamp01(twin.Speed / twin.CrouchWalkSpeed);
				lanes[T + CharacterBody.CrouchIdle] = 1f - share;
				lanes[T + CharacterBody.CrouchWalk] = share;
				lanes[CS + CharacterBody.CrouchWalk] = Mathf.Clamp(twin.Speed / twin.CrouchWalkSpeed, 0.5f, 2f);
			}
			else
			{
				CharacterBody.Gait(twin.Speed, twin.WalkSpeed, twin.RunSpeed, out float idle, out float walk, out float run, out float rate);
				lanes[T + CharacterBody.Idle] = idle;
				lanes[T + CharacterBody.Walk] = walk;
				lanes[T + CharacterBody.Run] = run;
				float running = run > 0f ? Mathf.Clamp01(run / Mathf.Max(1e-4f, run + walk)) : 0f;
				twin.Phase = Mathf.Repeat(twin.Phase + deltaTime * rate / Mathf.Lerp(twin.WalkLength, twin.RunLength, running), 1f);
				lanes[CT + CharacterBody.Walk] = twin.Phase * twin.WalkLength;
				lanes[CT + CharacterBody.Run] = twin.Phase * twin.RunLength;
			}
		}

		/// <summary><see cref="CharacterBody.StrideRests"/> over the lanes.</summary>
		private static bool StrideRests<TLanes>(ref TLanes lanes) where TLanes : struct, IHitPoseLanes
		{
			return lanes[T + CharacterBody.Walk] == 0f && lanes[T + CharacterBody.Run] == 0f &&
				lanes[W + CharacterBody.Walk] + lanes[W + CharacterBody.Run] < CharacterBody.StrideRestWeight;
		}

		private static void ArmsStep<TLanes>(ref HitPoseTwin twin, ref TLanes lanes, float deltaTime, float follow) where TLanes : struct, IHitPoseLanes
		{
			float target = 0f;
			if (!ArmsFree(in twin))
			{
				twin.ArmsTime = -1f;
			}
			else if (twin.ArmsTime >= 0f)
			{
				twin.ArmsTime += deltaTime;
				if (twin.ArmsTime >= twin.ArmsLength)
				{
					twin.ArmsTime = -1f;
				}
				else
				{
					twin.SoloArms = twin.ArmsInput;
					lanes[ACT + twin.ArmsInput] = twin.ArmsTime;
					target = Mathf.Clamp01(twin.ArmsTime / CharacterBody.ArmsIn) * Mathf.Clamp01((twin.ArmsLength - twin.ArmsTime) / (twin.ArmsLength * 0.25f));
					twin.ArmsWeight = target;
					return;
				}
			}
			if (twin.Blocking != 0 && ArmsFree(in twin) && HasArmClip(in twin, CharacterBody.BlockArms))
			{
				twin.SoloArms = CharacterBody.BlockArms;
				lanes[ACT + CharacterBody.BlockArms] = Mathf.Repeat(lanes[ACT + CharacterBody.BlockArms] + deltaTime, lanes[AL + CharacterBody.BlockArms]);
				target = 1f;
			}
			twin.ArmsWeight = Mathf.Lerp(twin.ArmsWeight, target, follow);
		}

		/// <summary>
		/// <see cref="CharacterBody.KeyFromWeights"/> over the lanes: the three heaviest covered inputs and the arms layer,
		/// unknown when an uncovered state has weight.
		/// </summary>
		private static HitPoseKey BuildKey<TLanes>(in HitPoseTwin twin, ref TLanes lanes, float sum) where TLanes : struct, IHitPoseLanes
		{
			if (sum <= 1e-5f)
			{
				// The mixer shows the idle alone when nothing has weight.
				return new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = lanes[CT + CharacterBody.Idle] / lanes[L + CharacterBody.Idle] };
			}
			float uncovered = lanes[W + CharacterBody.Tread] + lanes[W + CharacterBody.Surface] + lanes[W + CharacterBody.Under] +
				lanes[W + CharacterBody.Climb] + lanes[W + CharacterBody.SitGround] + lanes[W + CharacterBody.SitSeat] +
				lanes[W + CharacterBody.Dying] + lanes[W + CharacterBody.Ride];
			if (uncovered / sum > HitPoseModel.UncoveredShare)
			{
				return HitPoseKey.Unknown;
			}
			int first = -1, second = -1, third = -1;
			for (int i = 0; i < Inputs; i++)
			{
				if (i == CharacterBody.Tread || i == CharacterBody.Surface || i == CharacterBody.Under || i == CharacterBody.Climb ||
					i == CharacterBody.SitGround || i == CharacterBody.SitSeat || i == CharacterBody.Dying || i == CharacterBody.Ride)
				{
					continue;
				}
				if (first < 0 || lanes[W + i] > lanes[W + first])
				{
					third = second;
					second = first;
					first = i;
				}
				else if (second < 0 || lanes[W + i] > lanes[W + second])
				{
					third = second;
					second = i;
				}
				else if (third < 0 || lanes[W + i] > lanes[W + third])
				{
					third = i;
				}
			}
			var key = new HitPoseKey
			{
				Base0 = CharacterBody.ClipOfInput(first),
				Time0 = lanes[CT + first] / lanes[L + first],
			};
			float kept = lanes[W + first] + (second >= 0 ? lanes[W + second] : 0f) + (third >= 0 ? lanes[W + third] : 0f);
			if (second >= 0 && kept > 1e-6f && lanes[W + second] / kept > 1e-4f)
			{
				key.Base1 = CharacterBody.ClipOfInput(second);
				key.Time1 = lanes[CT + second] / lanes[L + second];
				key.Weight1 = lanes[W + second] / kept;
				if (third >= 0 && lanes[W + third] / kept > 1e-4f)
				{
					key.Base2 = CharacterBody.ClipOfInput(third);
					key.Time2 = lanes[CT + third] / lanes[L + third];
					key.Weight2 = lanes[W + third] / kept;
				}
			}
			int soloArms = twin.SoloArms;
			if (soloArms >= 0 && twin.ArmsWeight > 1e-3f)
			{
				key.Arms = CharacterBody.ClipOfArmsInput(soloArms);
				key.ArmsTime = lanes[ACT + soloArms] / lanes[AL + soloArms];
				key.ArmsWeight = Mathf.Clamp01(twin.ArmsWeight);
				if (twin.PunchSideKnown == 0 && (soloArms == CharacterBody.PunchRight || soloArms == CharacterBody.PunchLeft))
				{
					key.ArmsAlternate = CharacterBody.ClipOfArmsInput(soloArms == CharacterBody.PunchRight ? CharacterBody.PunchLeft : CharacterBody.PunchRight);
				}
			}
			return key;
		}
	}
}
