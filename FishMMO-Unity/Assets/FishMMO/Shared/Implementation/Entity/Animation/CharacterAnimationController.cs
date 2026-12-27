using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Animates a character's model on every client: a <see cref="CharacterBody"/> built on the model's
	/// <see cref="CharacterModel"/>, fed what the character is doing.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Who tells it what.</b> The character this client owns is told by its own movement (KCCController calls
	/// <see cref="SetGrounded"/>, <see cref="SetCrouching"/>, <see cref="SetSwimming"/>, <see cref="SetClimbing"/> each
	/// tick) and its own abilities (<see cref="TriggerAttack"/>, <see cref="TriggerCast"/>, …). Everyone else's movement
	/// never runs here: another player is placed by its NetworkTransform (state forwarding is off) and an NPC moves on the
	/// server alone. So a character nothing has told anything lately is read from what this client can see
	/// (<see cref="ObservedMotion"/>: the ground under it, the water round it, the climbable it is on), its casts and attacks
	/// come from the cast state every observer already receives (<see cref="AbilityController.AnimateObservedCast"/>),
	/// and its death from the death broadcast (<see cref="TriggerDeath"/>). Nothing extra goes on the wire.
	/// </para>
	/// <para>
	/// <b>The speed is always seen, never told:</b> every body measures how far its model really went each frame, so the
	/// feet match the ground under prediction smoothing and interpolation alike.
	/// </para>
	/// <para>
	/// Client only: a dedicated server compiles none of it (the setters are empty there).
	/// </para>
	/// </remarks>
	public class CharacterAnimationController : CharacterBehaviour, ICharacterAnimationController, IModelReadyHandler
	{
#if !UNITY_SERVER
		/// <summary>Seconds after the movement last spoke that its word still holds; after it, the body reads what it sees.</summary>
		private const float FedSeconds = 0.25f;

		/// <summary>How quickly the measured velocity follows the model's motion, per second (it smooths a jittery transform).</summary>
		private const float VelocityRate = ObservedMotion.VelocityRate;

		private static readonly List<int> nearClimbables = new List<int>();

		private CharacterBody body;
		private Animator bodyAnimator;
		/// <summary>The body's avatar name, read once when it is built (the hitbox view asks every frame).</summary>
		private string bodyModelKey;
		private Transform bodyRoot;
		/// <summary>Where the body was last drawn (<see cref="MeasureDrawnMotion"/>).</summary>
		private Vector3 lastPosition;
		private bool hasLastPosition;
		private Vector3 velocity;
		private int groundMask;

		// What the movement last said (the owner's own character).
		private float fedAt = float.NegativeInfinity;
		private bool fedGrounded = true;
		private bool fedCrouching;
		private bool fedSwimming;
		private bool fedClimbing;

		// What was last read off a watched character.
		private bool seenSwimming;

		/// <summary>How much of a hidden game master's model still shows, to the few who see it (its owner and staff).</summary>
		private const float HiddenOpacity = 0.5f;

		/// <summary>Whether the server says this character is hidden (<see cref="MovementModeBits.Hidden"/>).</summary>
		private bool faded;
		private readonly CharacterFade fade = new CharacterFade();

		/// <summary>Unscaled time the current appearance began; negative when the character is not fading in.</summary>
		private float appearStarted = -1f;
		/// <summary>Unscaled time the character came into view (its spawn on this client).</summary>
		private float appearRequested;
		/// <summary>The screen-door dissolve the character comes into view through (<see cref="CharacterAppear"/>).</summary>
		private readonly CharacterAppear appear = new CharacterAppear();
		/// <summary>The fade-in's share drawn, 0 to 1 (1 when not fading in).</summary>
		private float AppearFactor => appearStarted < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - appearStarted) / AppearSeconds);
#endif

		/// <summary>
		/// How long another character takes to fade in when it comes into view, s. A character appears where the
		/// server's visibility cut lets it in (about 100 m, or the per-viewer count): drawn whole on its first frame, it
		/// popped; fading in over half a second, it walks into view. Wildlife (WildlifeBody) fades in over the same time.
		/// </summary>
		public const float AppearSeconds = 0.5f;

		/// <summary>
		/// Longest the fade-in waits for a body to fade, s: an NPC's model is an Addressables load that lands after the spawn,
		/// and a clock started at the spawn could run out before it landed, so the model arrived whole. A model with nothing that
		/// dissolves never gives the clock a start, and appears whole after this.
		/// </summary>
		private const float AppearWaitSeconds = 3f;

		/// <summary>The model under a mesh root, skipping one that has been switched off to be destroyed.</summary>
		/// <remarks>
		/// A replaced model stays in the hierarchy until the end of the frame, ahead of the one that replaced it. Taking
		/// the first match would keep the body on the outgoing model and leave the new one in its bind pose. Inactive
		/// parents are still searched, so a model under a hidden mesh root is found.
		/// </remarks>
		internal static CharacterModel FindLiveModel(Transform meshRoot)
		{
			foreach (CharacterModel candidate in meshRoot.GetComponentsInChildren<CharacterModel>(true))
			{
				if (candidate.gameObject.activeSelf)
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>
		/// Attempts initial discovery. May fail if model isn't loaded.
		/// <see cref="OnModelReady"/> provides the guaranteed re-acquisition.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();
#if !UNITY_SERVER
			TryBuildBody();
			// This client's own character is simply there: OnStartClient may have begun a fade-in before ownership arrived.
			EndAppear();
#endif
		}

		/// <summary>
		/// Someone else coming into view fades in. From here and not from <see cref="OnStartCharacter"/>, which only the
		/// local player's own character runs (PlayerCharacter.TryInitializeLocalClient): started there, no NPC or other player
		/// ever faded in. OnStartClient runs on every client for every spawn, after the payload.
		/// </summary>
		public override void OnStartClient()
		{
			base.OnStartClient();
#if !UNITY_SERVER
			if (!base.IsOwner)
			{
				appearRequested = appearStarted = Time.unscaledTime;
				TickAppear();
			}
#endif
		}

		/// <inheritdoc />
		public void OnModelReady()
		{
#if !UNITY_SERVER
			TryBuildBody();
			// A new model (or one re-dressed) is faded too while hidden.
			ApplyFade();
#endif
		}

		/// <summary>
		/// Draws the model half see-through (<see cref="CharacterFade"/>) while the character is hidden by <c>/gm invis</c>, or
		/// solid again. Told by the server's movement-mode broadcast, which only the owner and staff receive while it is hidden,
		/// and repeated every few seconds, so equipment put on since is faded at the next telling.
		/// </summary>
		public void SetFaded(bool value)
		{
#if !UNITY_SERVER
			faded = value;
			ApplyFade();
#endif
		}

		/// <summary>Drops the body before the object returns to the pool: its model is destroyed and replaced on the next spawn.</summary>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
#if !UNITY_SERVER
			DropBody();
			fedAt = float.NegativeInfinity;
			seenSwimming = false;
			// A pooled character reused by another player must not arrive faded.
			faded = false;
			concealCount = 0;
			leftHold = rightHold = HandHold.Free;
			EndAppear();
			fade.Restore();
#endif
		}

#if !UNITY_SERVER
		protected override void OnDestroy()
		{
			base.OnDestroy();
			DropBody();
			appear.End();
			fade.Restore();
		}

		private void ApplyFade()
		{
			/* The deeper of the two fades wins: an invisible character (ConcealedOpacity) is fainter than a hidden one. A
			 * viewer who sees invisible (ConcealmentView) sees someone else's invisibility at RevealedOpacity; its own is
			 * always drawn as it is. /gm invis (faded) is a different thing and nothing reveals it. */
			float concealed = concealCount <= 0 ? 1f
				: (ConcealmentView.SeesInvisible && !base.IsOwner) ? RevealedOpacity : ConcealedOpacity;
			float opacity = Mathf.Min(concealed, faded ? HiddenOpacity : 1f);
			if (opacity < 1f && Character != null && Character.MeshRoot != null)
			{
				if (fade.IsApplied && !Mathf.Approximately(appliedOpacity, opacity))
				{
					// Retuned in place (invisibility seen or no longer seen) without remaking the copies.
					fade.SetOpacity(opacity);
				}
				fade.Apply(Character.MeshRoot, opacity);
				appliedOpacity = opacity;
			}
			else if (opacity >= 1f && fade.IsApplied)
			{
				fade.Restore();
			}
		}

		/// <summary>The opacity <see cref="fade"/> was last applied at.</summary>
		private float appliedOpacity = 1f;
#endif

		/// <summary>How opaque an invisible character is drawn: 80% gone.</summary>
		public const float ConcealedOpacity = 0.2f;

		/// <summary>How opaque someone else's invisibility is to a viewer who sees invisible: plain to see, still marked.</summary>
		public const float RevealedOpacity = 0.55f;

		/// <summary>Re-draws the fade after what the viewer can see has changed (<see cref="ConcealmentView.Changed"/>).</summary>
		public void RefreshConcealment()
		{
#if !UNITY_SERVER
			ApplyFade();
#endif
		}

		/// <summary>How many effects are concealing this character (<see cref="FXConcealment"/>).</summary>
		private int concealCount;

		/// <summary>
		/// Draws the model <see cref="ConcealedOpacity"/> see-through (an invisible character), or releases one such hold.
		/// Counted, like <see cref="HoldPose"/>. Derived on every client from the invisibility buff's effect: nothing on the wire.
		/// </summary>
		public void SetConcealed(bool concealed)
		{
			concealCount = concealed ? concealCount + 1 : Mathf.Max(0, concealCount - 1);
#if !UNITY_SERVER
			ApplyFade();
#endif
		}
#if !UNITY_SERVER

		protected override void OnEnable()
		{
			base.OnEnable();
			body?.SetPlaying(poseHolds == 0);
		}

		/// <summary>How many effects are holding the body still (<see cref="FXFreezePose"/>, a freeze's ice).</summary>
		private int poseHolds;

		/// <summary>True while something holds the body in its current pose.</summary>
		public bool IsPoseHeld => poseHolds > 0;

		/// <summary>
		/// Holds the body in the pose it has now (a frozen character), or releases one hold. Counted, so two overlapping
		/// freezes release only when both have ended. Derived from what every peer already shows (the freeze's effect is
		/// instantiated by the buff on the owner and every observer), so nothing goes on the wire.
		/// </summary>
		public void HoldPose(bool hold)
		{
			poseHolds = hold ? poseHolds + 1 : Mathf.Max(0, poseHolds - 1);
			body?.SetPlaying(poseHolds == 0 && isActiveAndEnabled);
		}

		protected override void OnDisable()
		{
			base.OnDisable();
			body?.SetPlaying(false);
			// Forget the told movement mode when the object goes back to the pool.
			observedModeKnown = false;
			ridingWanted = false;
			observedMode = 0;
			faded = false;
			EndAppear();
			fade.Restore();
		}

		private void DropBody()
		{
			body?.Dispose();
			body = null;
			bodyAnimator = null;
			bodyModelKey = null;
			bodyRoot = null;
			hasLastPosition = false;
		}

		/// <summary>
		/// Builds the body on the model under MeshRoot (its <see cref="CharacterModel"/>), once per model: a model swapped
		/// for another gets a new one.
		/// </summary>
		private void TryBuildBody()
		{
			if (Character == null || Character.MeshRoot == null)
			{
				return;
			}
			CharacterModel model = FindLiveModel(Character.MeshRoot);
			Animator animator = model != null ? model.GetComponent<Animator>() : null;
			if (animator == null)
			{
				return;
			}
			if (body != null && animator == bodyAnimator)
			{
				return;
			}
			DropBody();
			// Its own character is always animated; another off screen only keeps its bones' transforms when seen.
			animator.cullingMode = base.IsOwner ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
			body = CharacterBody.Create(animator, model.Animations, name);
			if (body == null)
			{
				return;
			}
			bodyAnimator = animator;
			bodyModelKey = animator.avatar != null ? animator.avatar.name : null;
			bodyRoot = animator.transform.parent != null ? animator.transform.parent : animator.transform;
			int solid = LayerMask.GetMask("Default", "Ground");
			groundMask = solid != 0 ? solid : Physics.DefaultRaycastLayers;
			int playerLayer = LayerMask.NameToLayer("Player");
			if (playerLayer >= 0)
			{
				groundMask &= ~(1 << playerLayer);
			}
			RestorePoseForCurrentState();
			body.SetRiding(ridingWanted, rideHipHeight);
			body.SetHolding(leftHold, rightHold);
			if (poseHolds > 0)
			{
				body.SetPlaying(false);
			}
		}

		/// <summary>One frame of the body's motion, before the animation is evaluated.</summary>
		private void Update()
		{
			if (body == null || bodyRoot == null || poseHolds > 0)
			{
				return;
			}
			float deltaTime = Time.deltaTime;
			if (deltaTime <= 0f)
			{
				return;
			}
			// Where it was last drawn, never where it stands now: see MeasureDrawnMotion.
			Vector3 position = hasLastPosition ? lastPosition : bodyRoot.position;

			var motion = new CharacterMotion
			{
				Velocity = velocity,
				StillWater = float.NaN,
				DrawnBehind = NetworkLoopManager != null ? (float)NetworkLoopManager.TickDelta() : 0f,
			};
			if (Time.time - fedAt <= FedSeconds)
			{
				motion.Grounded = fedGrounded;
				motion.Crouching = fedCrouching;
				motion.Swimming = fedSwimming;
				motion.Climbing = fedClimbing;
			}
			else
			{
				Observe(position, ref motion);
				// A non-player character never jumps or falls: the server walks it along the NavMesh (a knockback shoves it
				// across the ground), so it stands unless it swims or climbs. The ray only finds its ground once that ground's
				// collision is here, and a floor or plinth streams in with the props around it (PropColliderStreamer), well
				// after the character itself is seen.
				if (!(Character is IPlayerCharacter) && !motion.Swimming && !motion.Climbing)
				{
					motion.Grounded = true;
				}
				// The server's word, once it has spoken, over the guess (CharacterMotorPoseComponent.MovementMode, via KCCPlayer).
				if (observedModeKnown)
				{
					motion.Swimming = (observedMode & MovementModeBits.Swimming) != 0;
					motion.Climbing = (observedMode & MovementModeBits.Climbing) != 0;
					if (motion.Swimming || motion.Climbing)
					{
						motion.Grounded = false;
					}
					else if ((observedMode & MovementModeBits.Flying) != 0)
					{
						// A flying game master stands as on the ground rather than falls (KCCController feeds its owner alike).
						motion.Grounded = true;
					}
				}
			}
			body.Pose(in motion, deltaTime);
		}

		/// <summary>The figure set on the ground, its seat or the waves, after the animation has posed it.</summary>
		private void LateUpdate()
		{
			MeasureDrawnMotion(Time.deltaTime);
			body?.Place(Time.deltaTime);
			TickAppear();
		}

		/// <summary>
		/// Measures how fast the body goes from where this frame draws it. After the network loop's own <c>LateUpdate</c>, never
		/// in <c>Update</c>.
		/// </summary>
		/// <remarks>
		/// On a frame that runs a network tick, the tick has already moved the character by <c>Update</c>, and its
		/// GraphicalSmoother puts the figure back where it is drawn only at the end of the tick, in <c>LateUpdate</c>. Read in
		/// between, the body leapt a whole tick ahead and fell back a frame later, 20 times a second: a jump's pose, which is
		/// chosen by the vertical speed, flickered between rising and falling, and a fast frame's leap read as a teleport.
		/// </remarks>
		/// <param name="deltaTime">The frame's length, seconds.</param>
		internal void MeasureDrawnMotion(float deltaTime)
		{
			if (bodyRoot == null || deltaTime <= 0f)
			{
				return;
			}
			Vector3 position = bodyRoot.position;
			if (hasLastPosition)
			{
				Vector3 moved = (position - lastPosition) / deltaTime;
				// A teleport (or a respawn) is not a sprint.
				velocity = moved.sqrMagnitude > ObservedMotion.TeleportSpeedSquared ? Vector3.zero : Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-VelocityRate * deltaTime));
			}
			lastPosition = position;
			hasLastPosition = true;
		}

		/// <summary>Advances a fade-in, and ends it (the model drawn by its own materials alone) once it is whole.</summary>
		private void TickAppear()
		{
			if (appearStarted < 0f)
			{
				return;
			}
			float now = Time.unscaledTime;
			// Nothing to dissolve yet (the model is still loading): the half second starts when there is a body to show.
			if (!appear.IsApplied && now - appearRequested < AppearWaitSeconds)
			{
				appearStarted = now;
			}
			float visible = AppearFactor;
			if (visible >= 1f)
			{
				EndAppear();
				return;
			}
			appear.Apply(Character != null ? Character.MeshRoot : null, visible);
		}

		/// <summary>Ends a fade-in at once: the model drawn whole.</summary>
		private void EndAppear()
		{
			appearStarted = -1f;
			appear.End();
		}

		/// <summary>What a watched character is doing, read off where it is (<see cref="ObservedMotion"/>).</summary>
		private void Observe(Vector3 feet, ref CharacterMotion motion)
		{
			PhysicsScene physics = gameObject.scene.GetPhysicsScene();
			motion.Grounded = physics.Raycast(feet + Vector3.up * ObservedMotion.GroundProbeHeight, Vector3.down,
				ObservedMotion.GroundProbeHeight + ObservedMotion.GroundTolerance, groundMask, QueryTriggerInteraction.Ignore);

			float still = SurfaceWater.TryGetSurfaceAt(feet.x, feet.z, out float level) ? level : float.NaN;
			seenSwimming = ObservedMotion.Swimming(seenSwimming, still, feet.y, body != null ? body.StandingHeight : CharacterBody.CapsuleHeight);
			motion.Swimming = seenSwimming;
			motion.StillWater = still;
			if (seenSwimming)
			{
				motion.Grounded = false;
				return;
			}

			if (!motion.Grounded && SceneClimbables.Near(gameObject.scene, feet, 1.5f, nearClimbables))
			{
				foreach (int index in nearClimbables)
				{
					if (SceneClimbables.TryGet(gameObject.scene, index, out SceneClimbable climbable)
						&& ObservedMotion.OnClimbable(in climbable, feet, 0.3f))
					{
						motion.Climbing = true;
						break;
					}
				}
			}
		}

		/// <summary>
		/// Lays a character that is already dead down as soon as its body exists: death is an event, and a character that
		/// arrives dead (a corpse walked up to, a reconnect) never heard it.
		/// </summary>
		private void RestorePoseForCurrentState()
		{
			if (body != null && Character != null && Character.IsFlagged(CharacterFlags.IsDead))
			{
				body.Die(Character.ID, already: true);
			}
		}

		private void Fed()
		{
			fedAt = Time.time;
		}

		private byte observedMode;
		private bool observedModeKnown;

		// Riding (SetRiding), kept so a body built later (a model swap) sits on the saddle too.
		private bool ridingWanted;
		private float rideHipHeight;

		// What the hands hold (SetHolding), kept likewise.
		private HandHold leftHold, rightHold;
#endif

		/// <summary>
		/// Closes the hands on what they hold, or lifts a torch in one. Told by whatever puts the things there (the worn
		/// equipment's visuals, a guard's gear), on every client: nothing on the wire.
		/// </summary>
		public void SetHolding(HandHold left, HandHold right)
		{
#if !UNITY_SERVER
			leftHold = left;
			rightHold = right;
			body?.SetHolding(left, right);
#endif
		}

		/// <summary>
		/// Whether a light in its hand shows now: not in the water, on a climb, rolling or dead, nor on one hidden from this
		/// viewer, whom the light would give away.
		/// </summary>
		public bool ShowsHeldLight
		{
			get
			{
#if !UNITY_SERVER
				return (body == null || body.CanRaiseLight) && (base.IsOwner || (!faded && concealCount == 0));
#else
				return false;
#endif
			}
		}

		/// <summary>
		/// An observed character's movement mode as the server tells it (<see cref="MovementModeBits"/>). Used instead of
		/// guessing it from where the body is; until it is told, the guess stands.
		/// </summary>
		/// <remarks>
		/// Fed from <see cref="CharacterMotorPoseComponent.MovementMode"/>'s change (KCCPlayer follows the component's
		/// <c>MembersChanged</c> on the client and calls this and <see cref="SetFaded"/>), so the controller does not follow it
		/// a second time.
		/// </remarks>
		public void SetObservedMovementMode(byte mode)
		{
#if !UNITY_SERVER
			observedMode = mode;
			observedModeKnown = true;
#endif
		}

		/// <summary>
		/// What this character's body is showing now, as the baked hitbox tracks name it, with the model it is shown on and
		/// that model's avatar name (which tracks it wears): what the <c>/gm hitboxes</c> view draws the tracks over. False
		/// without a body (a server, or a model not loaded yet).
		/// </summary>
		public bool TryGetHitPose(out HitPoseKey key, out Transform model, out string modelKey)
		{
#if !UNITY_SERVER
			if (body != null && bodyAnimator != null && body.Model != null)
			{
				key = body.CurrentHitPoseKey();
				model = body.Model;
				modelKey = bodyModelKey;
				return true;
			}
#endif
			key = HitPoseKey.Unknown;
			model = null;
			modelKey = null;
			return false;
		}

		/// <inheritdoc />
		/// <remarks>Not used: the body measures how far its model really goes, which every peer can see.</remarks>
		public void SetSpeed(float speed)
		{
		}

		/// <inheritdoc />
		public void SetGrounded(bool grounded)
		{
#if !UNITY_SERVER
			fedGrounded = grounded;
			Fed();
#endif
		}

		/// <summary>
		/// Sits the figure astride a mount whose saddle puts the hip joints <paramref name="hipHeight"/> metres over the feet, or
		/// takes it off (issue #109). Told every frame by the Mounts module's view on every client, from the mount buff each
		/// already holds: nothing on the wire.
		/// </summary>
		/// <param name="riding">Astride, or off.</param>
		/// <param name="hipHeight">The saddle's height over the feet, metres: eased to.</param>
		/// <param name="sway">How far the mount's stride holds the saddle over or under that this frame, metres: followed at once.</param>
		public void SetRiding(bool riding, float hipHeight, float sway = 0f)
		{
#if !UNITY_SERVER
			ridingWanted = riding;
			rideHipHeight = hipHeight;
			body?.SetRiding(riding, hipHeight, sway);
#endif
		}

		/// <summary>Where the mount it rides holds it this frame (<see cref="CharacterBody.SetSeat"/>): told every frame, by a mount with a model.</summary>
		public void SetSeat(in RiderSeat seat)
		{
#if !UNITY_SERVER
			body?.SetSeat(in seat);
#endif
		}

		/// <summary>How far the figure is raised over its capsule's feet now, metres (on a saddle, over a wave); 0 without a body.</summary>
		public float FigureLift
		{
			get
			{
#if !UNITY_SERVER
				return body != null ? body.Lift : 0f;
#else
				return 0f;
#endif
			}
		}

		/// <inheritdoc />
		public void SetCrouching(bool crouching)
		{
#if !UNITY_SERVER
			fedCrouching = crouching;
			Fed();
#endif
		}

		/// <inheritdoc />
		/// <remarks>The pitch is the body's own business: it lies along the swim it can see (<see cref="SwimPose"/>).</remarks>
		public void SetSwimming(bool swimming, float pitch)
		{
#if !UNITY_SERVER
			fedSwimming = swimming;
			Fed();
#endif
		}

		/// <inheritdoc />
		/// <remarks>The rate is the body's own business: the climb is stepped by the height it sees climbed.</remarks>
		public void SetClimbing(bool climbing, float rate)
		{
#if !UNITY_SERVER
			fedClimbing = climbing;
			Fed();
#endif
		}

		/// <inheritdoc />
		/// <remarks>Not used: a body in the air rises, tops out and falls by its own vertical speed.</remarks>
		public void TriggerJump()
		{
		}

		/// <inheritdoc />
		public void TriggerAttack()
		{
#if !UNITY_SERVER
			body?.Punch();
#endif
		}

		/// <inheritdoc />
		public void SetBlocking(bool blocking)
		{
#if !UNITY_SERVER
			body?.SetBlocking(blocking);
#endif
		}

		/// <inheritdoc />
		public void TriggerRoll()
		{
#if !UNITY_SERVER
			body?.Roll();
#endif
		}

		/// <inheritdoc />
		public void TriggerDeflect()
		{
#if !UNITY_SERVER
			body?.Deflect();
#endif
		}

		/// <inheritdoc />
		public void TriggerCast()
		{
#if !UNITY_SERVER
			body?.Cast();
#endif
		}

		/// <inheritdoc />
		/// <remarks>Death takes everything else's place: the body falls and lies, its guard and its actions dropped.</remarks>
		public void TriggerDeath()
		{
#if !UNITY_SERVER
			body?.Die(Character != null ? Character.ID : 0L);
#endif
		}

		/// <inheritdoc />
		public void ResetDeath()
		{
#if !UNITY_SERVER
			body?.Revive();
#endif
		}

		/// <inheritdoc />
		/// <remarks>Not used: every clip is played in place and the movement moves the character.</remarks>
		public void SetRootMotion(bool enabled)
		{
		}
	}
}
