using System;
using FishMMO.Shared.Weather;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FishMMO.Shared
{
	/// <summary>What a character is doing this frame, as its body is animated from it.</summary>
	public struct CharacterMotion
	{
		/// <summary>How far it really went this frame over the frame's length (not how fast it was asked to go).</summary>
		public Vector3 Velocity;
		/// <summary>On walkable ground.</summary>
		public bool Grounded;
		/// <summary>
		/// How far behind the movement the figure is drawn, seconds (a network tick for a smoothed character, 0 for one drawn
		/// where it is): a landing is seen this much after <see cref="Grounded"/> says it.
		/// </summary>
		public float DrawnBehind;
		/// <summary>Crouched.</summary>
		public bool Crouching;
		/// <summary>In the water, floating or diving.</summary>
		public bool Swimming;
		/// <summary>The still water's surface over it while swimming (world metres), or NaN to have the body look it up.</summary>
		public float StillWater;
		/// <summary>On a ladder or a rope.</summary>
		public bool Climbing;
	}

	/// <summary>
	/// A character model, animated: the clips of its <see cref="CharacterAnimationSet"/> blended in a PlayableGraph by what
	/// the character is doing, at the speed it is really doing it, and the figure set where it belongs (its soles on the
	/// ground, its seat on its seat, its head over the waves). The one body behind every character in the game
	/// (<see cref="CharacterAnimationController"/>) and the World Sim walker.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>A graph, not an AnimatorController.</b> One mixer holds every whole-body state (standing, walking, running, the
	/// air, crouching, treading, the two strokes, climbing, sitting, the roll, the death), its weights eased toward the
	/// state's and always summing to one. An arms-only layer over it plays the punches, the cast and the guard, so a cast
	/// thrown walking keeps the legs walking. There is no controller asset to keep in step with parameters.
	/// </para>
	/// <para>
	/// <b>Speed-matched.</b> Under the walk clip's own speed idle fades into walk; between walk and run the two are blended
	/// with their strides locked to one phase; past the run clip's speed the run plays faster. The strokes play at the
	/// swim's pace and the climb is stepped by the height climbed.
	/// </para>
	/// <para>
	/// <b>In the water as a swimmer is</b> (<see cref="SwimPose"/>): the movement floats the capsule on still water, so at
	/// the surface the figure is set by its head, held just over the drawn sea, riding and tipping with each wave, and it
	/// swims head up; only under the surface does it lie flat along its swim.
	/// </para>
	/// <para>
	/// Client only in use: the server never builds one (the controller's body is compiled out of a server build).
	/// </para>
	/// </remarks>
	public sealed class CharacterBody : IDisposable
	{
		// The whole-body mixer's inputs (shared with HitPoseModel, the server's twin of this bookkeeping).
		internal const int Idle = 0, Walk = 1, Run = 2, JumpUp = 3, MidAir = 4, Fall = 5, CrouchIdle = 6, CrouchWalk = 7,
			Tread = 8, Surface = 9, Under = 10, Climb = 11, SitGround = 12, SitSeat = 13, Rolling = 14, Dying = 15, Ride = 16, Inputs = 17;
		// The arms layer's inputs.
		internal const int PunchRight = 0, PunchLeft = 1, CastArms = 2, BlockArms = 3, DeflectArms = 4, ArmInputs = 5;

		/// <summary>How quickly the blend follows the character's speed and footing, per second.</summary>
		internal const float BlendRate = 10f;
		/// <summary>How quickly it sits down, gets up, dies and rises again, per second: a body's pace, not a gait's.</summary>
		internal const float SlowRate = 3.5f;
		/// <summary>Seconds off the ground before it is in the air: a step down a kerb is not a jump.</summary>
		internal const float AirDelay = 0.15f;
		/// <summary>The fastest the run is played, as a multiple of its own pace.</summary>
		private const float MaxRunRate = 2f;
		/// <summary>Seconds an arms action takes to come up from the arms' own pose.</summary>
		internal const float ArmsIn = 0.06f;
		/// <summary>How quickly the feet are eased onto the ground, per second.</summary>
		private const float GroundRate = 12f;
		/// <summary>The most the body is ever raised or lowered to find the ground, metres.</summary>
		private const float MaxLift = 0.5f;
		/// <summary>How far above and below a sole the ground is looked for, metres.</summary>
		private const float GroundReach = 0.6f;
		/// <summary>How quickly it follows the waves, per second.</summary>
		private const float WaveRate = 8f;
		/// <summary>How far in from a seat's front edge the hip joints come down, metres (on the keyed figure).</summary>
		private const float SeatInset = 0.1f;
		/// <summary>The capsule height the swim float line is measured against (every playable prefab's).</summary>
		public const float CapsuleHeight = 1.6f;

		private readonly CharacterAnimationSet set;
		private readonly Animator animator;
		private readonly Transform shown;
		private readonly Vector3 shownRest;
		private readonly Quaternion shownRestRotation;
		private readonly int groundMask;
		private readonly Renderer[] renderers;
		private PlayableGraph graph;
		private AnimationMixerPlayable mixer;
		private AnimationLayerMixerPlayable layers;
		private AnimationMixerPlayable arms;
		private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Inputs];
		private readonly AnimationClipPlayable[] armClips = new AnimationClipPlayable[ArmInputs];
		private readonly bool[] hasClip = new bool[Inputs];
		private readonly bool[] hasArmClip = new bool[ArmInputs];
		private readonly float[] weights = new float[Inputs];
		private readonly float[] targets = new float[Inputs];
		private AvatarMask armsMask;

		private readonly Transform[] feet = new Transform[2];
		private readonly Transform[] toes = new Transform[2];
		private readonly float[] ankleRest = new float[2];
		private readonly float[] toeRest = new float[2];
		private readonly Transform head;
		private float restHeight;

		/// <summary>The figure's bones and where they stood at rest, put back when the body goes (<see cref="Dispose"/>).</summary>
		private readonly Transform[] bones = new Transform[(int)HumanBodyBones.LastBone];
		private readonly Vector3[] boneRest = new Vector3[(int)HumanBodyBones.LastBone];
		private readonly Quaternion[] boneRestRotation = new Quaternion[(int)HumanBodyBones.LastBone];

		private readonly float walkSpeed, runSpeed, crouchWalkSpeed, walkLength, runLength;
		private float speed;
		private float phase;
		private float climbPhase;
		private float airborne;
		private bool grounded;
		/// <summary>Seconds since it came down on the ground; counts only while it is on it.</summary>
		private float sinceLanding;
		/// <summary>Landed, but still drawn coming down (<see cref="CharacterMotion.DrawnBehind"/>).</summary>
		private bool landing;
		private bool crouching;
		private bool swimming;
		private bool climbing;
		private float stillWater = float.NaN;
		private float surfaceShare;
		private float pitch;
		private float tiltPitch;
		private float tiltRoll;
		private float lift;

		// The footfalls (CharacterFootfalls): what each foot was seen over this frame, and what the frame's motion raised.
		private readonly FootfallTracker footfalls = new FootfallTracker();
		private readonly float[] footGap = new float[2];
		private readonly float[] footSole = new float[2];
		private readonly RaycastHit[] footHit = new RaycastHit[2];
		private readonly bool[] footHitValid = new bool[2];
		private bool pendingLand;
		private bool pendingRung;
		private FootfallKind? pendingSwim;
		private float pendingSpeed;

		private bool sitting;
		// Astride a mount (issue #109): the Ride clip, the hips set on the saddle (SetRiding).
		private bool riding;
		/// <summary>Got off a saddle and not yet back down on the capsule's feet (<see cref="Place"/>).</summary>
		private bool offSaddle;
		private float saddleHeight;
		/// <summary>How far the mount's stride holds the saddle over <see cref="saddleHeight"/> this frame, metres.</summary>
		private float saddleSway;
		/// <summary>Where the mount holds its rider (<see cref="SetSeat"/>): nothing without a modelled mount.</summary>
		private RiderSeat seat;
		private RiderPose rider;
		private bool onSeat;
		private float seatHeight;
		private float seatBack;
		private Vector3 seatOffset;

		private enum ArmsAction { None, Punch, Cast, Block, Deflect }
		private ArmsAction armsAction;
		private int armsInput;
		private float armsTime = -1f;
		private float armsLength;
		private bool blocking;
		private int punchSide;
		private float armsWeight;

		// What the hands hold (SetHolding), over whatever the animation does with the arms.
		private HandHold leftHold, rightHold;
		private HoldingPose holding;

		/// <summary>Each foot on the ground under it, over whatever the clip does with the legs.</summary>
		private readonly FeetPose legs;

		private float rollTime = -1f;
		private bool dead;
		private float deathTime;
		/// <summary>How the ground it lies on tips it, degrees, from the ground found once under it.</summary>
		private float liePitch, lieRoll;
		private bool lieKnown;

		/// <summary>The figure's height over its capsule's feet, metres (the swell it rides, the ground it finds).</summary>
		public float Lift => lift;

		/// <summary>1 floating at the surface, 0 well under it (or not swimming).</summary>
		public float SurfaceShare => surfaceShare;

		/// <summary>Lying dead (its last pose held).</summary>
		public bool IsDead => dead;

		/// <summary>The model's height standing at rest, metres.</summary>
		public float RestHeight => restHeight;

		/// <summary>The movement capsule's height: the shared body's, as big as this one is shown.</summary>
		public float StandingHeight => capsuleHeight;

		private float capsuleHeight = CapsuleHeight;

		/// <summary>The model was made <paramref name="by"/> times as tall as it was: its feet still find the ground.</summary>
		public void Resize(float by)
		{
			restHeight *= by;
			capsuleHeight *= by;
			for (int i = 0; i < 2; i++)
			{
				ankleRest[i] *= by;
				toeRest[i] *= by;
			}
		}

		/// <summary>True while it sits astride a mount (<see cref="SetRiding"/>).</summary>
		public bool IsRiding => riding;

		/// <summary>The hip joint's height in the ride clip, metres, on this model (the set's, scaled to the model's height).</summary>
		public float KeyedRideHipHeight => set.RideHipHeight * (set.KeyedHeight > 0f ? restHeight / set.KeyedHeight : 1f);

		/// <summary>The seat height its seated clip fits, metres, on this model (the set's, scaled to the model's height).</summary>
		public float KeyedSeatHeight => set.SeatHeight * (set.KeyedHeight > 0f ? restHeight / set.KeyedHeight : 1f);

		/// <summary>
		/// Animates <paramref name="animator"/> (a model with a Humanoid avatar) with <paramref name="set"/>, or returns null
		/// (and says why) when it cannot: no avatar, not a humanoid, no idle.
		/// </summary>
		public static CharacterBody Create(Animator animator, CharacterAnimationSet set, string owner)
		{
			if (animator == null || set == null || set.Idle == null)
			{
				Debug.LogWarning($"[CharacterBody] {owner}: no animator or no animation set (with an idle); its model is not animated.");
				return null;
			}
			if (animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
			{
				Debug.LogWarning($"[CharacterBody] {owner}: '{animator.name}' has no valid Humanoid avatar; its model is not animated.");
				return null;
			}
			return new CharacterBody(animator, set, owner);
		}

		private CharacterBody(Animator animator, CharacterAnimationSet set, string owner)
		{
			this.animator = animator;
			this.set = set;
			shown = animator.transform;
			capsuleHeight *= Mathf.Max(0.01f, Mathf.Abs(shown.lossyScale.y));
			shownRest = shown.localPosition;
			shownRestRotation = shown.localRotation;
			renderers = shown.GetComponentsInChildren<Renderer>(true);
			/* Its sky light as the ground's and the rocks' is: from the light probes where the scene has some, and from the
			 * scene's ambient where it has none. A skinned mesh blends probes by default and the world scenes carry none: its
			 * shaded side took no sky at all, and with the sun behind it the figure stood black against lit ground. */
			LightProbes probes = LightmapSettings.lightProbes;
			UnityEngine.Rendering.LightProbeUsage usage = probes != null && probes.count > 0
				? UnityEngine.Rendering.LightProbeUsage.BlendProbes
				: UnityEngine.Rendering.LightProbeUsage.Off;
			foreach (Renderer renderer in renderers)
			{
				renderer.lightProbeUsage = usage;
				CarriedSnow.Dress(renderer);
			}
			int solid = LayerMask.GetMask("Default", "Ground");
			groundMask = (solid != 0 ? solid : Physics.DefaultRaycastLayers) & ~(1 << shown.gameObject.layer);
			int playerLayer = LayerMask.NameToLayer("Player");
			if (playerLayer >= 0)
			{
				groundMask &= ~(1 << playerLayer);
			}

			// Measured now, while the model stands in its rest pose (it has just been made, and nothing has played yet).
			restHeight = RestExtent(shown, out float bottom, out float top) ? top - bottom : CapsuleHeight;
			float sole = shown.position.y;
			feet[0] = Bone(HumanBodyBones.LeftFoot);
			feet[1] = Bone(HumanBodyBones.RightFoot);
			toes[0] = Bone(HumanBodyBones.LeftToes);
			toes[1] = Bone(HumanBodyBones.RightToes);
			head = Bone(HumanBodyBones.Head);
			var pose = new FeetPose(animator, shown);
			legs = pose.Valid ? pose : null;
			for (int i = 0; i < bones.Length; i++)
			{
				bones[i] = Bone((HumanBodyBones)i);
				if (bones[i] != null)
				{
					boneRest[i] = bones[i].localPosition;
					boneRestRotation[i] = bones[i].localRotation;
				}
			}
			for (int i = 0; i < 2; i++)
			{
				ankleRest[i] = feet[i] != null ? feet[i].position.y - sole : 0f;
				toeRest[i] = toes[i] != null ? toes[i].position.y - sole : 0f;
			}
			/* At rest the two feet stand alike. When they do not, the model came in posed: Unity takes a model's default
			 * pose from its file's first take and builds its Humanoid avatar from it too, so every clip is retargeted
			 * through that pose. A climb's first frame did that once (a knee up), and the grounding held the figure a
			 * quarter metre up. */
			if (feet[0] != null && feet[1] != null && Mathf.Abs(ankleRest[0] - ankleRest[1]) > 0.03f)
			{
				Debug.LogWarning($"[CharacterBody] {owner}: '{animator.name}' is not at rest as imported (its feet stand {ankleRest[0]:F2} and {ankleRest[1]:F2} m up): its first take must be its rest pose.");
			}

			animator.applyRootMotion = false;
			animator.runtimeAnimatorController = null;
			graph = PlayableGraph.Create($"Character Body ({owner})");
			graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
			mixer = AnimationMixerPlayable.Create(graph, Inputs);
			layers = AnimationLayerMixerPlayable.Create(graph, 2);
			graph.Connect(mixer, 0, layers, 0);
			layers.SetInputWeight(0, 1f);
			AnimationPlayableOutput.Create(graph, "Body", animator).SetSourcePlayable(layers);

			// A missing clip is stood in for by the nearest there is (ResolveInputClip, which the hitbox bake reads too).
			for (int input = 0; input < Inputs; input++)
			{
				Connect(input, ResolveInputClip(set, input, out bool own), own);
			}
			AnimationClip walk = ResolveInputClip(set, Walk, out _);
			// Stepped by hand: the shared stride, the height climbed, the one-shots.
			clips[Walk].SetSpeed(0d);
			clips[Run].SetSpeed(0d);
			clips[Climb].SetSpeed(0d);
			clips[Rolling].SetSpeed(0d);
			clips[Dying].SetSpeed(0d);
			clips[JumpUp].SetSpeed(0d);

			arms = AnimationMixerPlayable.Create(graph, ArmInputs);
			for (int input = 0; input < ArmInputs; input++)
			{
				ConnectArms(input, ResolveArmsClip(set, input));
			}
			graph.Connect(arms, 0, layers, 1);
			// The arms only: the legs and the body go on with whatever they were doing.
			armsMask = new AvatarMask { name = "Character arms" };
			for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
			{
				armsMask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
					|| part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
			}
			layers.SetLayerMaskFromAvatarMask(1, armsMask);
			layers.SetInputWeight(1, 0f);

			float scale = animator.humanScale;
			// The bigger it stands the more ground its strides cover; the server's twin has the same (HitPoseRows.Configure).
			float size = Mathf.Max(0.01f, Mathf.Abs(shown.lossyScale.y));
			float unscaledWalk = NaturalSpeed(set.Walk, scale, 1.5f);
			walkSpeed = unscaledWalk * size;
			runSpeed = Mathf.Max(NaturalSpeed(set.Run, scale, 4f), unscaledWalk + 0.5f) * size;
			crouchWalkSpeed = NaturalSpeed(set.CrouchWalk != null ? set.CrouchWalk : set.Walk, scale, 1.2f) * size;
			walkLength = Mathf.Max(walk.length, 0.1f);
			runLength = Mathf.Max(ResolveInputClip(set, Run, out _).length, 0.1f);
			weights[Idle] = 1f;
			mixer.SetInputWeight(Idle, 1f);
			graph.Play();
		}

		/// <summary>Starts its idle <paramref name="seconds"/> in, so figures standing side by side do not breathe as one.</summary>
		public void SetIdleTime(float seconds)
		{
			if (graph.IsValid() && clips[Idle].IsValid())
			{
				clips[Idle].SetTime(seconds);
			}
		}

		/// <summary>The graph runs, or stops (a hidden character's), with the GameObject.</summary>
		public void SetPlaying(bool playing)
		{
			if (!graph.IsValid())
			{
				return;
			}
			if (playing)
			{
				graph.Play();
			}
			else
			{
				graph.Stop();
			}
		}

		public void Dispose()
		{
			if (graph.IsValid())
			{
				graph.Destroy();
			}
			if (armsMask != null)
			{
				// Edit mode (tests, render probes) has no deferred Destroy.
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(armsMask);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(armsMask);
				}
				armsMask = null;
			}
			/* A pooled character keeps its model for the next one that looks the same, whose body measures it as it stands
			 * (its height, its ankles over its soles): left in the last frame of a stride, it was measured with a foot in
			 * the air and grounded that much too high for good. */
			for (int i = 0; i < bones.Length; i++)
			{
				if (bones[i] != null)
				{
					bones[i].localPosition = boneRest[i];
					bones[i].localRotation = boneRestRotation[i];
				}
			}
			if (shown != null)
			{
				shown.localPosition = shownRest;
				shown.localRotation = shownRestRotation;
			}
		}

		private void Connect(int input, AnimationClip clip, bool own)
		{
			AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
			graph.Connect(playable, 0, mixer, input);
			mixer.SetInputWeight(input, 0f);
			clips[input] = playable;
			hasClip[input] = own;
		}

		private void ConnectArms(int input, AnimationClip clip)
		{
			hasArmClip[input] = clip != null;
			AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip != null ? clip : set.Idle);
			playable.SetSpeed(0d);
			graph.Connect(playable, 0, arms, input);
			arms.SetInputWeight(input, 0f);
			armClips[input] = playable;
		}

		/// <summary>Which of the land deaths a character dies: the same one on every client, from its ID alone.</summary>
		/// <returns>The clip, or null when the set has none.</returns>
		internal static AnimationClip DeathClip(CharacterAnimationSet set, long characterID, bool inWater)
		{
			if (inWater && set.DeathWater != null)
			{
				return set.DeathWater;
			}
			int count = (set.Death != null ? 1 : 0) + (set.DeathForward != null ? 1 : 0) + (set.DeathSide != null ? 1 : 0);
			if (count == 0)
			{
				return null;
			}
			// IDs run in order: mixed, so neighbours who fall together do not fall in step.
			ulong mixed = unchecked((ulong)characterID * 0x9E3779B97F4A7C15UL);
			int pick = (int)((mixed >> 32) % (ulong)count);
			if (set.Death != null && pick-- == 0)
			{
				return set.Death;
			}
			if (set.DeathForward != null && pick-- == 0)
			{
				return set.DeathForward;
			}
			return set.DeathSide;
		}

		/// <summary>Puts <paramref name="clip"/> in the death's place in the mixer.</summary>
		private void SetDeathClip(AnimationClip clip)
		{
			if (clip == null || clips[Dying].GetAnimationClip() == clip)
			{
				return;
			}
			mixer.DisconnectInput(Dying);
			clips[Dying].Destroy();
			Connect(Dying, clip, true);
			clips[Dying].SetSpeed(0d);
			mixer.SetInputWeight(Dying, weights[Dying]);
		}

		private float Length(int input) => Mathf.Max(0.05f, clips[input].GetAnimationClip().length);

		// ── What the body is showing, as the hitbox tracks name it ──

		/// <summary>The weight below which the legs' clips are gone from the blend, and the stride starts again from its top.</summary>
		internal const float StrideRestWeight = 0.01f;

		/// <summary>
		/// The clip a whole-body input plays for <paramref name="set"/>, a missing one stood in for by the nearest there is;
		/// <paramref name="own"/> is false for a stand-in. One rule for the body and for the hitbox bake, so the bake can
		/// never sample a clip the body would not play.
		/// </summary>
		internal static AnimationClip ResolveInputClip(CharacterAnimationSet set, int input, out bool own)
		{
			AnimationClip stand = set.Idle;
			AnimationClip walk = set.Walk != null ? set.Walk : stand;
			AnimationClip midAir = set.MidAir != null ? set.MidAir : set.Fall != null ? set.Fall : stand;
			AnimationClip crouch = set.CrouchIdle != null ? set.CrouchIdle : stand;
			switch (input)
			{
				case Idle: own = true; return stand;
				case Walk: own = set.Walk != null; return walk;
				case Run: own = set.Run != null; return set.Run != null ? set.Run : walk;
				case JumpUp: own = set.JumpUp != null; return set.JumpUp != null ? set.JumpUp : midAir;
				case MidAir: own = set.MidAir != null; return midAir;
				case Fall: own = set.Fall != null; return set.Fall != null ? set.Fall : midAir;
				case CrouchIdle: own = set.CrouchIdle != null; return crouch;
				case CrouchWalk: own = set.CrouchWalk != null; return set.CrouchWalk != null ? set.CrouchWalk : crouch;
				case Tread: own = set.Tread != null; return set.Tread != null ? set.Tread : stand;
				case Surface: own = set.SwimSurface != null; return set.SwimSurface != null ? set.SwimSurface : walk;
				case Under: own = set.SwimUnder != null; return set.SwimUnder != null ? set.SwimUnder : set.SwimSurface != null ? set.SwimSurface : walk;
				case Climb: own = set.Climb != null; return set.Climb != null ? set.Climb : walk;
				case SitGround: own = set.SitGround != null; return set.SitGround != null ? set.SitGround : crouch;
				case SitSeat: own = set.SitSeat != null; return set.SitSeat != null ? set.SitSeat : stand;
				case Rolling: own = set.Roll != null; return set.Roll != null ? set.Roll : crouch;
				case Dying: own = set.Death != null; return set.Death != null ? set.Death : stand;
				case Ride: own = set.Ride != null; return set.Ride != null ? set.Ride : set.SitSeat != null ? set.SitSeat : stand;
				default: own = false; return stand;
			}
		}

		/// <summary>The clip an arms input plays for <paramref name="set"/>, or null (that action then never plays).</summary>
		internal static AnimationClip ResolveArmsClip(CharacterAnimationSet set, int input)
		{
			switch (input)
			{
				case PunchRight: return set.PunchRight;
				case PunchLeft: return set.PunchLeft;
				case CastArms: return set.Cast;
				case BlockArms: return set.Block;
				case DeflectArms: return set.Deflect;
				default: return null;
			}
		}

		/// <summary>The hitbox slot of a whole-body input.</summary>
		internal static HitPoseClip ClipOfInput(int input) => (HitPoseClip)(input + 1);

		/// <summary>The hitbox slot of an arms input.</summary>
		internal static HitPoseClip ClipOfArmsInput(int input) => (HitPoseClip)((int)HitPoseClip.PunchRight + input);

		/// <summary>The whole-body input a slot names, or -1 for an arms slot or none.</summary>
		internal static int InputOfClip(HitPoseClip clip) => clip > HitPoseClip.None && clip <= HitPoseClip.Ride ? (int)clip - 1 : -1;

		/// <summary>The arms input a slot names, or -1.</summary>
		internal static int ArmsInputOfClip(HitPoseClip clip) => clip >= HitPoseClip.PunchRight && clip <= HitPoseClip.Deflect ? clip - HitPoseClip.PunchRight : -1;

		/// <summary>
		/// True when neither leg clip is wanted and both have faded out: the stride is then started again from its top.
		/// </summary>
		/// <remarks>
		/// The stride is stepped by each peer from when it first saw the character, so two peers' strides differ by however
		/// far apart they started. Zeroing it whenever the legs carry no weight is invisible (nothing shows the walk or the
		/// run then) and gives every peer the same stride from each start onward, which is what lets the server's
		/// hitboxes (<see cref="HitPoseModel"/>) swing the legs where an observer sees them.
		/// </remarks>
		internal static bool StrideRests(float[] weights, float[] targets)
		{
			return targets[Walk] == 0f && targets[Run] == 0f && weights[Walk] + weights[Run] < StrideRestWeight;
		}

		/// <summary>
		/// The pose as a <see cref="HitPoseKey"/>: the three heaviest whole-body clips the tracks cover, renormalised, and the
		/// arms layer; unknown when a state the tracks do not cover (water, ladder, seat, saddle, death) has a share of the
		/// blend. Shared by the body and its twin, so the two cannot name the same blend differently.
		/// </summary>
		internal static HitPoseKey KeyFromWeights(float[] weights, float sum, float[] clipTime, float[] lengths,
			int soloArms, float[] armClipTime, float[] armLengths, float armsWeight, bool punchSideKnown)
		{
			if (sum <= 1e-5f)
			{
				// The mixer shows the idle alone when nothing has weight.
				return new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = clipTime[Idle] / lengths[Idle] };
			}
			float uncovered = weights[Tread] + weights[Surface] + weights[Under] + weights[Climb] + weights[SitGround] +
				weights[SitSeat] + weights[Dying] + weights[Ride];
			if (uncovered / sum > HitPoseModel.UncoveredShare)
			{
				return HitPoseKey.Unknown;
			}
			int first = -1, second = -1, third = -1;
			for (int i = 0; i < Inputs; i++)
			{
				if (i == Tread || i == Surface || i == Under || i == Climb || i == SitGround || i == SitSeat || i == Dying || i == Ride)
				{
					continue;
				}
				if (first < 0 || weights[i] > weights[first])
				{
					third = second;
					second = first;
					first = i;
				}
				else if (second < 0 || weights[i] > weights[second])
				{
					third = second;
					second = i;
				}
				else if (third < 0 || weights[i] > weights[third])
				{
					third = i;
				}
			}
			var key = new HitPoseKey
			{
				Base0 = ClipOfInput(first),
				Time0 = clipTime[first] / lengths[first],
			};
			float kept = weights[first] + (second >= 0 ? weights[second] : 0f) + (third >= 0 ? weights[third] : 0f);
			if (second >= 0 && kept > 1e-6f && weights[second] / kept > 1e-4f)
			{
				key.Base1 = ClipOfInput(second);
				key.Time1 = clipTime[second] / lengths[second];
				key.Weight1 = weights[second] / kept;
				if (third >= 0 && weights[third] / kept > 1e-4f)
				{
					key.Base2 = ClipOfInput(third);
					key.Time2 = clipTime[third] / lengths[third];
					key.Weight2 = weights[third] / kept;
				}
			}
			if (soloArms >= 0 && armsWeight > 1e-3f)
			{
				key.Arms = ClipOfArmsInput(soloArms);
				key.ArmsTime = armClipTime[soloArms] / armLengths[soloArms];
				key.ArmsWeight = Mathf.Clamp01(armsWeight);
				if (!punchSideKnown && (soloArms == PunchRight || soloArms == PunchLeft))
				{
					key.ArmsAlternate = ClipOfArmsInput(soloArms == PunchRight ? PunchLeft : PunchRight);
				}
			}
			return key;
		}

		private readonly float[] keyTimes = new float[Inputs];
		private readonly float[] keyLengths = new float[Inputs];
		private readonly float[] keyArmTimes = new float[ArmInputs];
		private readonly float[] keyArmLengths = new float[ArmInputs];

		/// <summary>The arms input the arms layer last soloed, or -1 before any.</summary>
		private int soloArms = -1;

		/// <summary>
		/// What the body shows now, as the hitbox tracks name it: what the debug view draws the tracks at, and what the gate
		/// test holds the baked tracks against. Read after the animation has been evaluated for the frame.
		/// </summary>
		internal HitPoseKey CurrentHitPoseKey()
		{
			if (!graph.IsValid())
			{
				return HitPoseKey.Unknown;
			}
			float sum = 0f;
			for (int i = 0; i < Inputs; i++)
			{
				keyTimes[i] = (float)clips[i].GetTime();
				keyLengths[i] = Length(i);
				sum += weights[i];
			}
			for (int i = 0; i < ArmInputs; i++)
			{
				keyArmTimes[i] = (float)armClips[i].GetTime();
				keyArmLengths[i] = Mathf.Max(0.1f, armClips[i].GetAnimationClip().length);
			}
			return KeyFromWeights(weights, sum, keyTimes, keyLengths, soloArms, keyArmTimes, keyArmLengths, armsWeight, true);
		}

		/// <summary>
		/// Evaluates the graph by hand, <paramref name="deltaTime"/> on: for the editor, where no player loop advances it
		/// (the hitbox bake's gate test and previews). In play the graph runs on game time by itself.
		/// </summary>
		internal void Evaluate(float deltaTime)
		{
			if (graph.IsValid())
			{
				graph.Evaluate(deltaTime);
			}
		}

		/// <summary>The model's root (the Animator's transform): the space the hitbox tracks are baked in.</summary>
		internal Transform Model => shown;

		// ── Doing ──

		/// <summary>Throws a punch, the right and the left by turns (not while the hands are busy swimming, climbing or sitting).</summary>
		public void Punch()
		{
			if (!ArmsFree() || !hasArmClip[PunchRight] || !hasArmClip[PunchLeft]
				|| (armsAction == ArmsAction.Punch && armsTime >= 0f && armsTime < armsLength * 0.55f))
			{
				return;
			}
			punchSide = 1 - punchSide;
			StartArms(ArmsAction.Punch, punchSide == 0 ? PunchRight : PunchLeft);
		}

		/// <summary>Casts: both hands gather and thrust.</summary>
		public void Cast()
		{
			if (ArmsFree() && hasArmClip[CastArms])
			{
				StartArms(ArmsAction.Cast, CastArms);
			}
		}

		/// <summary>
		/// Parries: one quick sweep of the forearm across the body. It takes the arms even from a raised guard or a cast in
		/// progress, because a deflect is the answer to something arriving now.
		/// </summary>
		public void Deflect()
		{
			if (ArmsFree() && hasArmClip[DeflectArms])
			{
				StartArms(ArmsAction.Deflect, DeflectArms);
			}
		}

		/// <summary>Closes its hands on what they hold, lifts a torch in one, or lets them go.</summary>
		public void SetHolding(HandHold left, HandHold right)
		{
			leftHold = left;
			rightHold = right;
		}

		/// <summary>Whether it could hold up a light now: not in the water, on a climb, rolling or dead.</summary>
		public bool CanRaiseLight => !dead && !swimming && !climbing && rollTime < 0f;

		/// <summary>Raises the guard, or lowers it.</summary>
		public void SetBlocking(bool block)
		{
			blocking = block;
		}

		/// <summary>Rolls forward once.</summary>
		public void Roll()
		{
			if (!dead && hasClip[Rolling] && !swimming && !climbing)
			{
				rollTime = 0f;
				sitting = false;
			}
		}

		/// <summary>
		/// Dies: falls and lies, on its back, its face or its side (<see cref="DeathClip"/>), or goes slack in the water.
		/// </summary>
		/// <param name="characterID">Whose death it is, which picks the way it falls: every client shows the same corpse.</param>
		/// <param name="already">Lies at once, for a character that was dead before this client saw it (a corpse walked up to,
		/// a reconnect).</param>
		public void Die(long characterID = 0, bool already = false)
		{
			if (dead && !already)
			{
				return;
			}
			bool inWater = swimming;
			if (already)
			{
				// Nothing has moved it yet, so whether it lies in water is asked of the water itself.
				Vector3 at = Feet;
				inWater = SurfaceWater.TryGetSurfaceAt(at.x, at.z, out float level) && ObservedMotion.Swimming(false, level, at.y, capsuleHeight);
			}
			SetDeathClip(DeathClip(set, characterID, inWater));
			dead = true;
			lieKnown = false;
			deathTime = already ? Length(Dying) : 0f;
			rollTime = -1f;
			armsTime = -1f;
			blocking = false;
			sitting = false;
			if (already)
			{
				Array.Clear(weights, 0, Inputs);
				weights[Dying] = 1f;
			}
		}

		/// <summary>Rises again (revived, or a death that was mispredicted).</summary>
		public void Revive()
		{
			dead = false;
		}

		/// <summary>
		/// Sits down where it stands: on the ground, or, with <paramref name="seat"/>, on a seat that high (metres over its
		/// feet) whose front edge is <paramref name="back"/> metres behind it (its back already turned to it).
		/// </summary>
		public void SitDown(bool seat, float height, float back)
		{
			sitting = true;
			onSeat = seat;
			seatHeight = height;
			seatBack = back;
			armsTime = -1f;
		}

		/// <summary>
		/// Sits astride a mount, its hip joints <paramref name="hipHeight"/> metres over the capsule's feet (the saddle), or gets
		/// off. Footfalls stop while riding; the figure keeps riding in the air (a flying mount, a frog's leap).
		/// </summary>
		/// <param name="ride">Astride, or off.</param>
		/// <param name="hipHeight">The saddle's height: eased to.</param>
		/// <param name="sway">How far the mount's stride holds the saddle over or under that this frame, metres: followed at once.</param>
		public void SetRiding(bool ride, float hipHeight, float sway = 0f)
		{
			saddleSway = ride ? sway : 0f;
			offSaddle = !ride && (riding || offSaddle);
			riding = ride;
			saddleHeight = Mathf.Max(0f, hipHeight);
			if (ride)
			{
				sitting = false;
				armsTime = -1f;
			}
			else
			{
				seat = default;
			}
		}

		/// <summary>
		/// Where the mount it rides holds it this frame: its saddle, its stirrups and reins, and what its stride asks
		/// (<see cref="RiderPose"/>). Forgotten when it gets off.
		/// </summary>
		public void SetSeat(in RiderSeat held)
		{
			seat = held;
		}

		/// <summary>Gets up again (at the sit's pace, from wherever the sit has got to).</summary>
		public void StandUp()
		{
			sitting = false;
		}

		/// <summary>Stood still where it was put down, so a jump across the map does not arrive running.</summary>
		public void Settle()
		{
			speed = 0f;
			airborne = 0f;
			footfalls.Reset();
			pendingLand = pendingRung = false;
			pendingSwim = null;
			lift = 0f;
			legs?.Settle();
			offSaddle = false;
			pitch = 0f;
			armsTime = -1f;
			climbPhase = 0f;
			rollTime = -1f;
			sitting = false;
			seatOffset = Vector3.zero;
			surfaceShare = 0f;
			tiltPitch = 0f;
			tiltRoll = 0f;
			lieKnown = false;
			Array.Clear(weights, 0, Inputs);
			weights[dead ? Dying : Idle] = 1f;
		}

		private bool ArmsFree() => !dead && !swimming && !climbing && !sitting && rollTime < 0f;

		private void StartArms(ArmsAction action, int input)
		{
			armsAction = action;
			armsInput = input;
			armsTime = 0f;
			armsLength = Mathf.Max(0.1f, armClips[input].GetAnimationClip().length);
		}

		// ── Each frame ──

		/// <summary>One frame of the character's motion: picks and blends the clips. Call before the animation updates (Update).</summary>
		public void Pose(in CharacterMotion motion, float deltaTime)
		{
			if (!graph.IsValid() || deltaTime <= 0f)
			{
				return;
			}
			bool slow = dead || sitting || weights[SitGround] + weights[SitSeat] + weights[Dying] > 0.02f ||
				riding != (weights[Ride] > 0.5f);
			float follow = 1f - Mathf.Exp(-(slow ? SlowRate : BlendRate) * deltaTime);
			if (dead && deathTime < Length(Dying))
			{
				// The fall itself is a gait's pace; only rising from it is slow.
				follow = 1f - Mathf.Exp(-BlendRate * deltaTime);
			}
			Vector3 velocity = motion.Velocity;
			swimming = motion.Swimming;
			climbing = motion.Climbing;
			sinceLanding = grounded && motion.Grounded ? sinceLanding + deltaTime : 0f;
			grounded = motion.Grounded;
			landing = grounded && sinceLanding < motion.DrawnBehind;
			crouching = motion.Crouching;
			float flat = new Vector2(velocity.x, velocity.z).magnitude;
			float measure = climbing ? Mathf.Abs(velocity.y) : swimming ? velocity.magnitude : flat;
			speed = Mathf.Lerp(speed, measure, follow);

			stillWater = float.NaN;
			if (swimming)
			{
				stillWater = motion.StillWater;
				if (float.IsNaN(stillWater))
				{
					Vector3 at = Feet;
					stillWater = SurfaceWater.TryGetSurfaceAt(at.x, at.z, out float level) ? level : float.NaN;
				}
			}
			float targetShare = swimming ? SwimPose.SurfaceShare(stillWater, Feet.y, capsuleHeight) : 0f;
			surfaceShare = Mathf.Lerp(surfaceShare, targetShare, follow);

			float swimPitch = 0f;
			float stroke = SwimPose.Stroke(speed);
			if (swimming && !dead)
			{
				float underPitch = stroke * SwimPose.AlongSwim(SwimPose.Elevation(velocity));
				swimPitch = SwimPose.Lean(surfaceShare, SwimPose.Stroke(flat), underPitch);
			}
			pitch = Mathf.Lerp(pitch, swimPitch, 1f - Mathf.Exp(-0.5f * BlendRate * deltaTime));
			airborne = grounded || swimming || climbing ? 0f : airborne + deltaTime;
			if (CharacterFootfalls.Heard && !dead)
			{
				// The water first: going in from a fall is a plunge, and the fall's speed is what Landed keeps.
				FootfallKind? wet = footfalls.Swim(swimming, surfaceShare, speed * deltaTime, velocity.y, out float wetSpeed);
				if (wet.HasValue)
				{
					pendingSwim = wet;
					pendingSpeed = wetSpeed;
				}
				if (footfalls.Landed(!grounded && !swimming && !climbing, grounded, velocity.y, out float landSpeed))
				{
					pendingLand = true;
					pendingSpeed = landSpeed;
				}
				// Two rungs to a climb's cycle: a hand and a foot each.
				if (footfalls.Rung(climbing, Mathf.Abs(velocity.y) * deltaTime, 0.5f * set.ClimbCycleMetres * SeatScale))
				{
					pendingRung = true;
				}
			}
			if (sitting && (swimming || climbing || airborne > AirDelay))
			{
				sitting = false;
			}

			Array.Clear(targets, 0, Inputs);
			if (dead)
			{
				targets[Dying] = 1f;
				deathTime = Mathf.Min(deathTime + deltaTime, Length(Dying));
				clips[Dying].SetTime(deathTime);
			}
			else if (rollTime >= 0f)
			{
				rollTime += deltaTime;
				if (rollTime >= Length(Rolling))
				{
					rollTime = -1f;
				}
				else
				{
					targets[Rolling] = 1f;
					clips[Rolling].SetTime(rollTime);
				}
			}
			if (targets[Dying] == 0f && targets[Rolling] == 0f)
			{
				Locomote(velocity, flat, stroke, deltaTime);
			}

			// Every weight eases toward its state's, and together they always come to one.
			float sum = 0f;
			for (int i = 0; i < Inputs; i++)
			{
				// A one-shot comes in at once and goes out at the gait's pace.
				float rate = (i == Rolling && targets[i] > weights[i]) ? 1f - Mathf.Exp(-4f * BlendRate * deltaTime) : follow;
				weights[i] = Mathf.Lerp(weights[i], targets[i], rate);
				sum += weights[i];
			}
			for (int i = 0; i < Inputs; i++)
			{
				mixer.SetInputWeight(i, sum > 1e-5f ? weights[i] / sum : (i == Idle ? 1f : 0f));
			}
			if (StrideRests(weights, targets))
			{
				phase = 0f;
			}
			Vector3 seatTarget = sitting && onSeat ? new Vector3(0f, 0f, -(seatBack + SeatInset * SeatScale)) : Vector3.zero;
			seatOffset = Vector3.Lerp(seatOffset, seatTarget, follow);
			ArmsStep(deltaTime);
		}

		private float SeatScale => set.KeyedHeight > 0f ? restHeight / set.KeyedHeight : 1f;

		private Vector3 Feet => shown.parent != null ? shown.parent.position : shown.position;

		private void Locomote(Vector3 velocity, float flat, float stroke, float deltaTime)
		{
			if (riding)
			{
				// The mount does the walking: the rider sits its stride whatever the ground or the air.
				targets[Ride] = 1f;
			}
			else if (sitting)
			{
				targets[onSeat ? SitSeat : SitGround] = 1f;
			}
			else if (climbing)
			{
				// Stepped by the height climbed, so the hands keep to the rungs and a climber holding still holds still.
				targets[Climb] = 1f;
				climbPhase = Mathf.Repeat(climbPhase + speed * deltaTime / Mathf.Max(0.1f, set.ClimbCycleMetres * SeatScale), 1f);
				clips[Climb].SetTime(climbPhase * Length(Climb));
			}
			else if (swimming)
			{
				// Treading water, into the stroke as it gets going: head up at the surface, flat under it.
				targets[Tread] = 1f - stroke;
				targets[Surface] = stroke * surfaceShare;
				targets[Under] = stroke * (1f - surfaceShare);
				float rate = Mathf.Clamp(speed / Mathf.Max(0.1f, set.StrokePace), 0.6f, 1.6f);
				clips[Surface].SetSpeed(rate);
				clips[Under].SetSpeed(rate);
			}
			else if (airborne > AirDelay)
			{
				AirShares(velocity.y, out float up, out float top, out float down);
				targets[JumpUp] = up;
				targets[MidAir] = top;
				targets[Fall] = down;
				// The rise is held at its own climb, a still of the take-off rather than a replay of it.
				clips[JumpUp].SetTime(Length(JumpUp) * 0.5f);
			}
			else if (crouching)
			{
				float share = Mathf.Clamp01(speed / crouchWalkSpeed);
				targets[CrouchIdle] = 1f - share;
				targets[CrouchWalk] = share;
				clips[CrouchWalk].SetSpeed(Mathf.Clamp(speed / crouchWalkSpeed, 0.5f, 2f));
			}
			else
			{
				Gait(speed, walkSpeed, runSpeed, out float idle, out float walk, out float run, out float rate);
				targets[Idle] = idle;
				targets[Walk] = walk;
				targets[Run] = run;
				float running = run > 0f ? Mathf.Clamp01(run / Mathf.Max(1e-4f, run + walk)) : 0f;
				// One stride shared by both clips, its length the blend of theirs.
				phase = Mathf.Repeat(phase + deltaTime * rate / Mathf.Lerp(walkLength, runLength, running), 1f);
				clips[Walk].SetTime(phase * walkLength);
				clips[Run].SetTime(phase * runLength);
			}
		}

		/// <summary>
		/// How a ground speed splits between idle, walk and run, and how fast the run plays: idle into walk under the walk
		/// clip's own speed, walk into run up to the run clip's, then the run faster (to <see cref="MaxRunRate"/>).
		/// </summary>
		public static void Gait(float speed, float walkSpeed, float runSpeed, out float idle, out float walk, out float run, out float rate)
		{
			idle = walk = run = 0f;
			rate = 1f;
			if (speed < walkSpeed)
			{
				walk = Mathf.Clamp01(speed / Mathf.Max(1e-4f, walkSpeed));
				idle = 1f - walk;
			}
			else if (speed < runSpeed)
			{
				run = (speed - walkSpeed) / Mathf.Max(1e-4f, runSpeed - walkSpeed);
				walk = 1f - run;
			}
			else
			{
				run = 1f;
				rate = Mathf.Min(speed / Mathf.Max(1e-4f, runSpeed), MaxRunRate);
			}
		}

		/// <summary>How a body in the air splits between rising, the top and coming down, by its vertical speed (m/s).</summary>
		public static void AirShares(float verticalSpeed, out float up, out float top, out float down)
		{
			up = Mathf.Clamp01(verticalSpeed / 2f);
			down = Mathf.Clamp01(-verticalSpeed / 3f);
			top = Mathf.Max(0f, 1f - up - down);
		}

		/// <summary>
		/// Whether the feet are set on the ground this frame: on it, and drawn on it. A figure still drawn coming down would
		/// otherwise be reached down for the ground, and dip under it as the fall caught up.
		/// </summary>
		internal bool SeatsFeet => grounded && !landing;

		/// <summary>
		/// The figure's lift eased a frame toward the one that sets its lower sole on the ground <paramref name="gap"/> metres
		/// under it, never more than <see cref="MaxLift"/> either way.
		/// </summary>
		internal static float SeatFeet(float lift, float gap, float deltaTime)
		{
			return Mathf.Lerp(lift, Mathf.Clamp(lift - gap, -MaxLift, MaxLift), 1f - Mathf.Exp(-GroundRate * deltaTime));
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
					SoloArms(armsInput);
					armClips[armsInput].SetTime(armsTime);
					// Up from the arms' own pose at once, and back into it over the last quarter.
					target = Mathf.Clamp01(armsTime / ArmsIn) * Mathf.Clamp01((armsLength - armsTime) / (armsLength * 0.25f));
					armsWeight = target;
					layers.SetInputWeight(1, armsWeight);
					return;
				}
			}
			if (blocking && ArmsFree() && hasArmClip[BlockArms])
			{
				SoloArms(BlockArms);
				AnimationClipPlayable guard = armClips[BlockArms];
				guard.SetTime(Mathf.Repeat((float)guard.GetTime() + deltaTime, Mathf.Max(0.1f, guard.GetAnimationClip().length)));
				target = 1f;
			}
			// The guard comes up and goes down at a gait's pace; a one-shot sets its own envelope above.
			armsWeight = Mathf.Lerp(armsWeight, target, 1f - Mathf.Exp(-BlendRate * deltaTime));
			layers.SetInputWeight(1, armsWeight);
		}

		private void SoloArms(int input)
		{
			soloArms = input;
			for (int i = 0; i < ArmInputs; i++)
			{
				arms.SetInputWeight(i, i == input ? 1f : 0f);
			}
		}

		/// <summary>
		/// Sets the figure where it belongs, after the animation has posed it: its feet on the ground, its seat on its seat,
		/// its head over the waves. Call after the animation updates (LateUpdate).
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>On land,</b> placing the model by its bind pose is not enough: a humanoid clip keeps the hip height of the body
		/// it was captured on, the capsule hovers its skin width above what it stands on, and on a slope the capsule's lowest
		/// point is above the ground under its middle. So the lower of the two soles is found against that ground and the body
		/// eased up or down to meet it, while the figure is on screen, and each leg is then bent to the ground under its own
		/// foot (<see cref="FeetPose"/>). Sat on the ground the soles are on it too,
		/// and the same search seats it; on a seat it is raised or lowered by the seat's height against the one the clip was
		/// keyed for. In the air it holds where it was, and until a landing is drawn (<see cref="SeatsFeet"/>), so a landing
		/// does not pop.
		/// </para>
		/// <para>
		/// <b>In the water</b> the capsule floats on the still surface. At the surface the figure is set by its head instead:
		/// the head joint held <see cref="SwimPose.HeadAboveWater"/> over the drawn sea, so the water stands at its chin
		/// whether it treads or leans into its stroke, it heaves with every wave, and it tips with the wave's slope. Going
		/// under, it eases back onto the capsule, which the controller steers.
		/// </para>
		/// </remarks>
		public void Place(float deltaTime)
		{
			if (shown == null || deltaTime <= 0f)
			{
				return;
			}
			holding?.Restore();
			legs?.Restore();
			bool feetSeen = false;
			float ease = 1f - Mathf.Exp(-GroundRate * deltaTime);
			Transform parent = shown.parent;
			float baseY = Feet.y;
			if (riding && !dead)
			{
				// On the saddle: the ride clip's hips raised to it, quickly enough to ride a frog's leap.
				lift = Mathf.Lerp(lift, saddleHeight - KeyedRideHipHeight, 1f - Mathf.Exp(-GroundRate * deltaTime));
			}
			else if (sitting && onSeat)
			{
				lift = Mathf.Lerp(lift, seatHeight - KeyedSeatHeight, 1f - Mathf.Exp(-SlowRate * deltaTime));
			}
			else if (dead)
			{
				// Its death was keyed lying on the ground it fell on.
				lift = Mathf.Lerp(lift, 0f, ease);
			}
			else if (offSaddle && !swimming && !climbing)
			{
				/* Just off a saddle, the figure is lifted further than the feet's ground probe reaches (GroundReach): the feet
				 * find no ground under them and would leave it hanging at the saddle's height (and only the seen, grounded
				 * figure's feet are probed at all). It comes back down to the capsule's feet, seen or not, grounded or falling;
				 * there the feet take over again. */
				lift = Mathf.Lerp(lift, 0f, ease);
				if (Mathf.Abs(lift) < 0.005f)
				{
					lift = 0f;
					offSaddle = false;
				}
			}
			else if (SeatsFeet && feet[0] != null && feet[1] != null && Visible())
			{
				SeatOnGround(deltaTime);
				feetSeen = true;
			}

			Vector3 pivot = Vector3.up * SwimPose.PivotMetres;
			if (swimming || climbing)
			{
				// The wave under the figure: its slope tips it, its height sets its head.
				float wave = 0f;
				float slopePitch = 0f;
				float slopeRoll = 0f;
				Vector3 forward = parent != null ? parent.forward : shown.forward;
				Vector3 right = parent != null ? parent.right : shown.right;
				if (swimming && surfaceShare > 0.01f)
				{
					Vector3 at = head != null ? head.position : Feet + Vector3.up * restHeight;
					wave = SurfaceWater.WaveOffsetAt(at.x, at.z);
					Vector3 chest = Feet + forward * 0.3f;
					float ahead = SurfaceWater.WaveOffsetAt(chest.x + forward.x * 0.6f, chest.z + forward.z * 0.6f);
					float behind = SurfaceWater.WaveOffsetAt(chest.x - forward.x * 0.6f, chest.z - forward.z * 0.6f);
					float toRight = SurfaceWater.WaveOffsetAt(chest.x + right.x * 0.35f, chest.z + right.z * 0.35f);
					float toLeft = SurfaceWater.WaveOffsetAt(chest.x - right.x * 0.35f, chest.z - right.z * 0.35f);
					SwimPose.WaveTilt(ahead, behind, 1.2f, toRight, toLeft, 0.7f, surfaceShare, out slopePitch, out slopeRoll);
				}
				float waveEase = 1f - Mathf.Exp(-WaveRate * deltaTime);
				tiltPitch = Mathf.Lerp(tiltPitch, slopePitch, waveEase);
				tiltRoll = Mathf.Lerp(tiltRoll, slopeRoll, waveEase);

				float target = 0f;
				if (swimming && !float.IsNaN(stillWater) && head != null && surfaceShare > 0.01f)
				{
					// Where the head joint would be with the figure turned as it is about to be and not lifted, against where
					// the water wants it.
					Quaternion turnTo = Quaternion.Euler(tiltPitch, 0f, tiltRoll) * Quaternion.Euler(pitch, 0f, 0f);
					Vector3 inFigure = Vector3.Scale(shown.localScale, shown.InverseTransformPoint(head.position));
					float headAt = baseY + (shownRest + pivot - turnTo * pivot + turnTo * (shownRestRotation * inFigure)).y;
					target = SwimPose.HeadLift(headAt, stillWater, wave, surfaceShare);
					if (dead)
					{
						// Afloat face down: the head hangs in the water, the back of it awash.
						target -= (SwimPose.HeadAboveWater + SwimPose.DeadHeadUnderWater) * surfaceShare;
					}
					target = Mathf.Clamp(target, -2f * MaxLift, 2f * MaxLift + Mathf.Abs(wave));
				}
				lift = Mathf.Lerp(lift, target, swimming ? waveEase : ease);
			}
			else
			{
				if (dead && grounded && !lieKnown)
				{
					FindLie();
				}
				// A corpse lies along the slope it fell on, turned about where it stood.
				float lying = dead && lieKnown ? Mathf.Clamp01(deathTime / Length(Dying)) : 0f;
				tiltPitch = Mathf.Lerp(tiltPitch, liePitch * lying, ease);
				tiltRoll = Mathf.Lerp(tiltRoll, lieRoll * lying, ease);
				if (dead)
				{
					pivot = Vector3.zero;
				}
			}
			// Turned about the chest, not the soles, so lying along a swim keeps it in the water.
			Quaternion turn = Quaternion.Euler(tiltPitch, 0f, tiltRoll) * Quaternion.Euler(pitch, 0f, 0f);
			shown.localRotation = turn * shownRestRotation;
			shown.localPosition = shownRest + seatOffset + Vector3.up * (riding && !dead ? lift + saddleSway : lift) + pivot - turn * pivot;
			if (riding && !dead && seat.Saddle != null && weights[Ride] > 0.001f && Visible())
			{
				rider ??= new RiderPose(animator, shown, restHeight);
				rider.Apply(in seat, parent != null ? parent : shown, weights[Ride]);
			}
			// Sat, rolling or lying, the clip has the legs to itself.
			legs?.Apply(shown, parent != null ? parent : shown, feetSeen ? Mathf.Clamp01(1f - weights[SitGround] - weights[SitSeat] - weights[Rolling] - weights[Dying] - weights[Ride]) : 0f, deltaTime);
			if (holding != null || leftHold != HandHold.Free || rightHold != HandHold.Free)
			{
				if (Visible())
				{
					holding ??= new HoldingPose(animator);
					// A punch, a cast or a guard has the arm to itself, and so does a roll or a climb.
					holding.Apply(parent != null ? parent : shown, leftHold, rightHold, CanRaiseLight ? 1f - armsWeight : 0f, deltaTime);
				}
			}
			TrackFootfalls(deltaTime, feetSeen);
		}

		/// <summary>The most the ground under the figure's middle may lie over and under its capsule's feet and still be what it stands on, metres.</summary>
		private const float GroundOver = 0.15f, GroundUnder = 0.35f;

		/// <summary>
		/// Eases the figure to the ground under its middle, and finds what is under each foot (<see cref="FeetPose.Seat"/>).
		/// </summary>
		private void SeatOnGround(float deltaTime)
		{
			PhysicsScene physics = shown.gameObject.scene.GetPhysicsScene();
			Vector3 at = Feet;
			// Past a ledge the capsule still rests on its edge, and the ground under its middle is not what it stands on.
			float ground = GroundAt(physics, at, at.y, out RaycastHit middle) && middle.point.y > at.y - GroundUnder && middle.point.y < at.y + GroundOver
				? middle.point.y
				: at.y;
			float drop = legs != null ? legs.Drop : 0f, low = float.MaxValue;
			for (int i = 0; i < 2; i++)
			{
				Vector3 foot = feet[i].position;
				float sole = foot.y - ankleRest[i];
				if (toes[i] != null)
				{
					sole = Mathf.Min(sole, toes[i].position.y - toeRest[i]);
				}
				// As the clip has it, over level ground: without what the hips came down by last frame.
				footSole[i] = sole + drop;
				low = Mathf.Min(low, footSole[i]);
			}
			lift = SeatFeet(lift, low - ground, deltaTime);
			for (int i = 0; i < 2; i++)
			{
				footHitValid[i] = GroundAt(physics, feet[i].position, ground, out footHit[i]);
				// Kept for the footfalls: a foot over nothing the ray reaches is a foot in the air.
				footGap[i] = footHitValid[i] ? footSole[i] - ground : float.MaxValue;
				if (legs == null)
				{
					continue;
				}
				float planted = FeetPose.PlantedAt(footSole[i] - low), offset = 0f;
				Vector3 normal = Vector3.up;
				if (footHitValid[i] && Mathf.Abs(footHit[i].point.y - ground) < FeetPose.MostOffset)
				{
					float under = footHit[i].point.y;
					normal = footHit[i].normal;
					if (SteppedGround.TryTread(footHit[i].point, normal, out float tread, out float nose))
					{
						// Carried over the edges of the steps, and set down on one.
						under = Mathf.Lerp(nose, tread, planted);
						normal = Vector3.up;
					}
					offset = under - ground;
				}
				legs.Seat(i, offset, normal, planted, deltaTime);
			}
		}

		/// <summary>The ground above or below a height, under a point.</summary>
		private bool GroundAt(PhysicsScene physics, Vector3 at, float height, out RaycastHit hit) =>
			physics.Raycast(new Vector3(at.x, height + GroundReach, at.z), Vector3.down, out hit, GroundReach * 2f, groundMask, QueryTriggerInteraction.Ignore);

		/// <summary>How far round its feet the ground a corpse lies on is felt for, metres: about a body's length across.</summary>
		private const float LieReach = 0.8f;
		/// <summary>The most a corpse is tipped by the ground under it, degrees.</summary>
		private const float MaxLie = 40f;

		/// <summary>Finds the slope a corpse lies on, once: the ground before and behind it and to each side of it.</summary>
		private void FindLie()
		{
			lieKnown = true;
			Transform frame = shown.parent != null ? shown.parent : shown;
			PhysicsScene physics = shown.gameObject.scene.GetPhysicsScene();
			// A rise ahead tips the head up, a negative pitch; a rise to the right lifts the right side, a positive roll.
			liePitch = -LieAngle(physics, frame.forward);
			lieRoll = LieAngle(physics, frame.right);
		}

		/// <summary>
		/// How steeply the ground rises along <paramref name="along"/> under the feet, degrees. None over a ledge.
		/// </summary>
		private float LieAngle(PhysicsScene physics, Vector3 along)
		{
			Vector3 at = Feet + Vector3.up * LieReach;
			if (!physics.Raycast(at + along * LieReach, Vector3.down, out RaycastHit ahead, 2f * LieReach, groundMask, QueryTriggerInteraction.Ignore) ||
				!physics.Raycast(at - along * LieReach, Vector3.down, out RaycastHit behind, 2f * LieReach, groundMask, QueryTriggerInteraction.Ignore))
			{
				return 0f;
			}
			return Mathf.Clamp(Mathf.Atan2(ahead.point.y - behind.point.y, 2f * LieReach) * Mathf.Rad2Deg, -MaxLie, MaxLie);
		}

		/// <summary>
		/// Raises this frame's footfalls (<see cref="CharacterFootfalls"/>): a seen foot coming down, or a stride gone by
		/// when the feet cannot be seen, and whatever the frame's motion raised in <see cref="Pose"/>.
		/// </summary>
		/// <param name="feetSeen">Whether <see cref="Place"/> measured both feet against the ground this frame.</param>
		private void TrackFootfalls(float deltaTime, bool feetSeen)
		{
			if (!CharacterFootfalls.Heard || dead)
			{
				pendingLand = pendingRung = false;
				pendingSwim = null;
				return;
			}
			Vector3 at = Feet;
			if (!CharacterFootfalls.InReach(at))
			{
				// Too far off to be heard: nothing is raised (nor any ray cast for it), but the stride is kept counting.
				pendingLand = pendingRung = false;
				pendingSwim = null;
				footfalls.Stride(speed * deltaTime, riding || sitting || swimming || climbing || !grounded ? 0f : speed, restHeight);
				return;
			}
			if (pendingSwim.HasValue)
			{
				float level = float.IsNaN(stillWater) ? at.y : stillWater;
				Vector3 surface = new Vector3(at.x, level, at.z);
				Raise(pendingSwim.Value, surface, Vector3.up, null, pendingSpeed, footfalls.NextFoot);
				pendingSwim = null;
			}
			if (pendingRung)
			{
				pendingRung = false;
				Vector3 hands = head != null ? head.position : at + Vector3.up * restHeight;
				Raise(FootfallKind.Climb, hands, Vector3.up, null, speed, footfalls.NextFoot);
			}
			if (pendingLand)
			{
				pendingLand = false;
				RaiseOnGround(FootfallKind.Land, at, pendingSpeed, 0);
				return;
			}
			if (riding || sitting || swimming || climbing || !SeatsFeet)
			{
				return;
			}
			if (feetSeen)
			{
				float now = Time.time;
				for (int i = 0; i < 2; i++)
				{
					if (footfalls.FootDown(i, footGap[i], speed, now) && footHitValid[i])
					{
						Raise(FootfallKind.Step, footHit[i].point, footHit[i].normal, footHit[i].collider, speed, i);
					}
				}
				return;
			}
			int foot = footfalls.Stride(speed * deltaTime, speed, restHeight);
			if (foot >= 0)
			{
				Transform root = shown.parent != null ? shown.parent : shown;
				RaiseOnGround(FootfallKind.Step, at + root.right * (foot == 0 ? -0.1f : 0.1f), speed, foot);
			}
		}

		/// <summary>Raises a footfall on whatever is under <paramref name="at"/>, or at it when the ray finds nothing.</summary>
		private void RaiseOnGround(FootfallKind kind, Vector3 at, float footSpeed, int foot)
		{
			PhysicsScene physics = shown.gameObject.scene.GetPhysicsScene();
			if (physics.Raycast(at + Vector3.up * GroundReach, Vector3.down, out RaycastHit hit, GroundReach * 2f, groundMask, QueryTriggerInteraction.Ignore))
			{
				Raise(kind, hit.point, hit.normal, hit.collider, footSpeed, foot);
			}
			else
			{
				Raise(kind, at, Vector3.up, null, footSpeed, foot);
			}
		}

		private void Raise(FootfallKind kind, Vector3 point, Vector3 normal, Collider ground, float footSpeed, int foot)
		{
			CharacterFootfalls.Raise(new Footfall
			{
				Kind = kind,
				Point = point,
				Normal = normal,
				Ground = ground,
				Speed = footSpeed,
				Height = restHeight,
				Foot = foot,
				Crouching = crouching,
				Body = shown.parent != null ? shown.parent : shown,
			});
		}

		/// <summary>For a test, which has no camera to see it.</summary>
		internal bool SeenAnyway;

		private bool Visible()
		{
			if (SeenAnyway)
			{
				return true;
			}
			for (int i = 0; i < renderers.Length; i++)
			{
				if (renderers[i] != null && renderers[i].isVisible)
				{
					return true;
				}
			}
			return false;
		}

		// ── The model ──

		/// <summary>
		/// A bone by the avatar's own map of it (its human description), not by <see cref="Animator.GetBoneTransform"/>:
		/// that answers null until the Animator is initialised, which one with no controller and no graph yet is not.
		/// Shared with everything else that rides a bone (<see cref="HumanoidBones"/>).
		/// </summary>
		private Transform Bone(HumanBodyBones bone)
		{
			return HumanoidBones.Find(animator, shown, bone);
		}

		/// <summary>
		/// The lowest and highest world height of a figure at rest: each mesh's own bounds (its vertices as modelled), placed
		/// by its renderer's transform. Never the renderers' bounds: the importer sizes a skinned renderer's bounds to hold
		/// every clip in its file (arms overhead, a roll, lying dead).
		/// </summary>
		public static bool RestExtent(Transform shape, out float bottom, out float top)
		{
			bottom = float.MaxValue;
			top = float.MinValue;
			foreach (Renderer renderer in shape.GetComponentsInChildren<Renderer>())
			{
				Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh
					: renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
				if (mesh == null)
				{
					continue;
				}
				Bounds local = mesh.bounds;
				Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 point = local.center + Vector3.Scale(local.extents,
						new Vector3((corner & 1) != 0 ? 1f : -1f, (corner & 2) != 0 ? 1f : -1f, (corner & 4) != 0 ? 1f : -1f));
					float y = toWorld.MultiplyPoint3x4(point).y;
					bottom = Mathf.Min(bottom, y);
					top = Mathf.Max(top, y);
				}
			}
			return bottom < top;
		}

		/// <summary>
		/// The ground speed a clip was captured at, in metres per second on this body. A humanoid clip's root travel is
		/// stored for a body of human scale one, so it is scaled by this one's.
		/// </summary>
		internal static float NaturalSpeed(AnimationClip clip, float humanScale, float fallback)
		{
			if (clip == null)
			{
				return fallback;
			}
			Vector3 average = clip.averageSpeed;
			float flat = new Vector2(average.x, average.z).magnitude * humanScale;
			return flat > 0.1f ? flat : fallback;
		}
	}
}
