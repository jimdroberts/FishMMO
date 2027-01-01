using UnityEngine;
using System;
using KinematicCharacterController;
using System.Runtime.CompilerServices;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Movement subsystem for KCC-based prediction. Implements <see cref="IPredictableController"/>
	/// so that <see cref="CharacterPredictionController"/> drives replication and reconciliation
	/// through a single unified pipeline.
	/// </summary>
	public class KCCPlayer : CharacterBehaviour, IPredictableController, IDeferredMotorStep, IMotorPoseSource, IResourceDepletionWatcher, IKernelMotorStep
	{
		/// <summary>
		/// The character controller for movement and state logic.
		/// </summary>
		public KCCController CharacterController;

		/// <summary>
		/// The camera controller for third-person view.
		/// </summary>
		public KCCCamera CharacterCamera;

		/// <summary>
		/// The motor for kinematic character movement.
		/// </summary>
		public KinematicCharacterMotor Motor;

		/// <summary>
		/// Delegate for handling character input (owner only).
		/// Returns <see cref="KCCInputReplicateData"/> which is converted to the
		/// unified <see cref="CharacterReplicateData"/> by <see cref="PopulateInput"/>.
		/// </summary>
		public Func<KCCInputReplicateData> OnHandleCharacterInput;

		/// <summary>
		/// The current platform the player is standing on (for moving platforms).
		/// </summary>
		private KCCPlatform currentPlatform;

		/// <summary>
		/// Platform ID received from reconcile when the actual <see cref="KCCPlatform"/>
		/// is not yet resolvable from <see cref="SceneObject.Objects"/>.
		/// This happens during scene-transfer or spawn ordering races where character
		/// reconcile can arrive before the client has registered the platform scene object.
		/// </summary>
		private long pendingPlatformID;

		/// <summary>
		/// The ship under way this character stood on at the latest tick it simulated, or default aboard none: what the
		/// owner's camera turns with (<see cref="FloatingBoats.TryGetDrawnYaw"/>). Its facing and place on the deck are carried
		/// in the replicate; this is presentation only and no simulation reads it.
		/// </summary>
		public FloatingBoats.ShipRef ShipAboard { get; private set; }

		/// <summary>
		/// Stores the last received input data for observer future-state prediction.
		/// </summary>
		private KCCInputReplicateData lastCreatedData;

		/// <summary>
		/// True once we have received at least one Ticked replicate on an observer.
		/// Prevents using the default-initialized lastCreatedData (tick 0) which would
		/// produce incorrect tickDiff values for the first several observer ticks.
		/// </summary>
		private bool hasLastCreatedData;

		/// <summary>
		/// How many ticks past the last real input an observing client may keep re-simulating that
		/// input before it stops carrying it forward.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Currently inert.</b> The block that reads this only runs for a non-owner, non-server
		/// peer on a tick past the newest input (<see cref="ReplicateStateExtensions.IsFuture"/>), and
		/// no such tick is produced. Observers see other
		/// players through <see cref="CharacterMotorPoseComponent"/> instead. So changing this value
		/// has no effect today.
		/// </para>
		/// <para>
		/// The value would then want to be near the client's buffered-input depth — about 6 ticks at
		/// 200ms and tick rate 30 — because a window of 1 lets an observed character stall for a tick
		/// whenever an input is late. It is a plain public field serialized on all nine character
		/// prefabs, so raising it means editing those prefabs, not this default.
		/// </para>
		/// </remarks>
		public uint ObserverPredictionWindowTicks = 1;

		/// <inheritdoc/>
		public int Order => PredictionOrder.Motor;

		/// <summary>The character's prediction controller, which steps this part and holds its components; fetched once in <see cref="OnAwake"/>.</summary>
		private CharacterPredictionController predictionController;

		/// <summary>
		/// The facing the owner chose (<see cref="SetFacing"/>), as <see cref="CharacterReplicateData.Facing"/> carries it:
		/// <see cref="FacingMode"/> plus one, 0 while none was chosen.
		/// </summary>
		private byte facing;

		/// <summary>
		/// True while <see cref="currentPlatform"/> is a platform that still exists. Almost nobody rides one, and the plain
		/// reference test answers for them; only a rider asks the engine whether its platform has been destroyed.
		/// </summary>
		private bool RidesPlatform => currentPlatform is not null && currentPlatform != null;

		/// <summary>
		/// Sets the current platform and snapshots its position for velocity calculation.
		/// </summary>
		/// <param name="platform">The platform to set, or null to clear.</param>
		public void SetPlatform(KCCPlatform platform)
		{
			currentPlatform = platform;
			pendingPlatformID = platform != null ? platform.ID : 0;
		}

		/// <summary>
		/// Initializes motor, controller, and rigidbody settings, and finds the prediction controller.
		/// </summary>
		public override void OnAwake()
		{
			base.OnAwake();
			predictionController = GetComponent<CharacterPredictionController>();
			Motor = GetComponent<KinematicCharacterMotor>();

			CharacterController = GetComponent<KCCController>();
			CharacterController.Motor = Motor;
			Motor.CharacterController = CharacterController;

			// Initialize the motor's PhysicsScene from the GameObject's scene so that
			// collision queries (CapsuleCast, OverlapCapsule, Raycast) work on both
			// client and server. The server overrides this during character loading
			// (CharacterSystem.Loading.cs:820) with the scene-specific physics scene.
			// Without this, the client motor's collision queries silently return
			// nothing, causing constant position reconciles every tick.
			Motor.SetPhysicsScene(Motor.gameObject.scene.GetPhysicsScene());

			Rigidbody rb = GetComponent<Rigidbody>();
			if (rb != null)
			{
				rb.isKinematic = true;
			}
		}


		/// <summary>The movement mode last written for observers (<see cref="CharacterMotorPoseComponent.MovementMode"/>).</summary>
		private byte publishedMovementMode;

		/// <inheritdoc/>
		public override void OnStartServer()
		{
			base.OnStartServer();
			stepsToSceneRead = 0;
			// A pooled character starts from what its component holds now, not its previous occupant's last write.
			CharacterMotorPoseComponent motorPose = MotorPoseComponent();
			publishedMovementMode = motorPose is not null ? motorPose.MovementMode.Value : (byte)0;
			// The batch writes this character's pose with everyone else's when the server asks it to (MotorStepBatch.BatchPoseWrites).
			if (MotorStepBatch.BatchPoseWrites && poseSlot < 0)
			{
				poseSlot = MotorPoseWriter.Register(this, OwnTransform);
			}
		}

		/// <inheritdoc/>
		public override void OnStopServer()
		{
			if (poseSlot >= 0)
			{
				MotorPoseWriter.Unregister(poseSlot);
				poseSlot = -1;
			}
			deferredPoseWritten = false;
			base.OnStopServer();
		}

		/// <summary>The movement mode bits as they are now.</summary>
		private byte CurrentMovementMode()
		{
			return (byte)((CharacterController.IsSwimming ? MovementModeBits.Swimming : 0) |
				(CharacterController.IsClimbing ? MovementModeBits.Climbing : 0) |
				(CharacterController.IsFlying ? MovementModeBits.Flying : 0) |
				(CharacterController.StandsOnGround ? MovementModeBits.Standing : 0) |
				(GameMasterInvisibility.IsHidden(base.NetworkObject) ? MovementModeBits.Hidden : 0));
		}

		/// <summary>
		/// The motor pose component of the character's prediction controller, whose components join the character's main
		/// system, or null before that system links.
		/// </summary>
		private CharacterMotorPoseComponent MotorPoseComponent()
		{
			CharacterPredictionController controller = predictionController;
			if (controller is not null && controller.Component3 is not null)
			{
				return controller.Component3;
			}
			NetworkSystem networkSystem = base.Host is not null ? base.Host.NetworkSystem : null;
			return networkSystem is not null && networkSystem.TryGetComponent(out CharacterMotorPoseComponent motorPose) ? motorPose : null;
		}

		/// <summary>
		/// Server: writes this character's movement mode for its observers when it changes
		/// (<see cref="CharacterMotorPoseComponent.MovementMode"/>; a connection that starts seeing the character has it from the
		/// spawn, so a swimmer, climber or flyer is drawn right from the first frame).
		/// </summary>
		private void PublishMovementMode()
		{
			// Reference checks: this runs inside the object's own tick, on parts that live as long as it does.
			if (!base.IsServerStarted || CharacterController is null || MotorPoseComponent() is null)
			{
				return;
			}
			byte mode = CurrentMovementMode();
			if (mode == publishedMovementMode)
			{
				return;
			}
			publishedMovementMode = mode;
			// Posted: written here and now on the main thread, after the copies' work when a pass is working this one.
			CopyOutbox.Post(SendMovementMode, new MovementModeChange { Player = this, Mode = mode });
		}

		/// <summary>One character's new movement mode, on its way to its observers.</summary>
		private struct MovementModeChange
		{
			public KCCPlayer Player;
			public byte Mode;
		}

		/// <summary>Writes a character's movement mode for its observers (main thread). Kept as one delegate, so posting allocates nothing.</summary>
		private static readonly Action<MovementModeChange> SendMovementMode = change =>
		{
			CharacterMotorPoseComponent motorPose = change.Player.MotorPoseComponent();
			if (motorPose is not null)
			{
				motorPose.MovementMode.Value = change.Mode;
			}
		};

		/// <summary>
		/// Client: before the tick runs, the physics world takes the transforms as drawn this frame. Called by
		/// <see cref="CharacterPredictionController"/>.
		/// </summary>
		/// <remarks>
		/// Automatic transform sync is off, and observed characters are moved in the frame's update, BEFORE the ticks run.
		/// Their colliders only followed at a reconcile or the previous tick's physics step, so on the other ticks a
		/// predicted projectile swept a character where it had been drawn a frame or more earlier, while the view tick the
		/// input claims is this frame's: the server rewound to where the client drew it and missed by that much.
		/// </remarks>
		internal void SyncCollidersBeforeTick()
		{
			Physics.SyncTransforms();
		}

		/// <summary>
		/// Client: places an observed character at the pose the server sent (<see cref="CharacterMotorPoseComponent"/>), through
		/// the motor, so the motor's own pose follows the transform. Called by <see cref="CharacterPredictionController"/>.
		/// </summary>
		/// <param name="position">The position to place the character at.</param>
		/// <param name="rotation">The rotation to place the character at.</param>
		internal void ApplyObservedPose(Vector3 position, Quaternion rotation)
		{
			Motor.SetPositionAndRotation(position, rotation, true);
		}

#if !UNITY_SERVER
		/// <summary>The motor pose component the movement-mode handler is registered with, kept to unregister it.</summary>
		private CharacterMotorPoseComponent movementModeRegisteredFor;

		/// <summary>
		/// Client: follows this character's movement mode (<see cref="CharacterMotorPoseComponent.MovementMode"/>), and applies it
		/// as it stands now, which the spawn may already have brought.
		/// </summary>
		private void RegisterMovementMode()
		{
			CharacterMotorPoseComponent motorPose = MotorPoseComponent();
			if (motorPose is null || ReferenceEquals(movementModeRegisteredFor, motorPose))
			{
				return;
			}
			UnregisterMovementMode();
			movementModeRegisteredFor = motorPose;
			motorPose.MembersChanged += OnMotorPoseMembersChanged;
			ApplyMovementMode();
		}

		/// <summary>Client: stops following this character's movement mode.</summary>
		private void UnregisterMovementMode()
		{
			if (movementModeRegisteredFor is null)
			{
				return;
			}
			movementModeRegisteredFor.MembersChanged -= OnMotorPoseMembersChanged;
			movementModeRegisteredFor = null;
		}

		/// <summary>The server's movement mode arrived (the spawn's values included, every flag set).</summary>
		private void OnMotorPoseMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read ||
				(memberFlags & (ulong)CharacterMotorPoseComponent.CharacterMotorPoseComponentFlags.MovementMode) == 0)
			{
				return;
			}
			ApplyMovementMode();
		}

		/// <summary>
		/// A character's movement mode, for its animation (the owner animates from its own motor), and whether it is hidden
		/// (<see cref="MovementModeBits.Hidden"/>: drawn faded, the owner's own character included).
		/// </summary>
		private void ApplyMovementMode()
		{
			if (base.IsServerStarted || movementModeRegisteredFor is null)
			{
				return;
			}
			byte mode = movementModeRegisteredFor.MovementMode.Value;
			if (TryGetComponent(out CharacterAnimationController animation))
			{
				animation.SetFaded((mode & MovementModeBits.Hidden) != 0);
				if (!base.IsOwner)
				{
					animation.SetObservedMovementMode(mode);
				}
			}
		}

		/// <summary>
		/// Called when the client starts. Follows the movement mode (a client that is not also the server), re-asserts the
		/// motor's physics scene and binds the owner's camera.
		/// </summary>
		public override void OnStartClient()
		{
			if (!base.IsServerStarted)
			{
				RegisterMovementMode();
			}
			base.OnStartClient();

			// Peers are drawn the ticks behind that lag compensation rewinds by (LagCompensationTick.SpectatorInterpolationTicks).
			LagCompensationTick.EnforceObservedPlaybackDelay(base.NetworkManager);

			/* Re-assert the motor's physics scene PER SPAWN, not per pooled instance.
			 *
			 * Awake captures it once from whatever scene the instance sat in at instantiation,
			 * and Awake runs once per POOLED instance — but a world scene loaded with
			 * LocalPhysicsMode.Physics3D has its own physics world (every scene instance on the server
			 * does; the client loads its world scene into the default one). A pooled character reused
			 * across a scene transfer would therefore keep querying the PREVIOUS scene's physics — a
			 * scene that may since have unloaded — and a motor whose queries return nothing
			 * collides with nothing: the client copy falls through the ground and through moving
			 * platforms while the server, which re-assigns per spawn in its loading path
			 * (CharacterSystem.Loading), holds it up — an unresolvable rubber-band that presents
			 * as "falling through the world/platform" after a scene change. By OnStartClient the
			 * object is in its destination scene, so this is the client-side mirror of the
			 * server's per-spawn assignment. */
			if (Motor != null)
			{
				Motor.SetPhysicsScene(Motor.gameObject.scene.GetPhysicsScene());
			}

			TryBindOwnerCamera();
		}

		/// <summary>
		/// Called when the local client gains ownership. Binds the main camera
		/// for the case where ownership arrives after OnStartClient.
		/// </summary>
		public override void OnOwnershipClient(Connection prevOwner)
		{
			base.OnOwnershipClient(prevOwner);
			TryBindOwnerCamera();
		}

		/// <summary>Called when the client stops. Stops following the movement mode.</summary>
		public override void OnStopClient()
		{
			UnregisterMovementMode();
			base.OnStopClient();
		}

		/// <summary>
		/// Binds the main camera to this character's follow point. Safe to call
		/// repeatedly — only runs once (when CharacterCamera is still null and we own the object).
		/// </summary>
		private void TryBindOwnerCamera()
		{
			if (!base.IsOwner || CharacterCamera != null) return;

			/* The camera with a KCCCamera, not merely Camera.main: a world scene that brings its own active "Main Camera"
			 * (the re-cut Moron 1 and 2) can win Camera.main, and adopting that one left the player camera
			 * unbound for the whole session. Client.DisableStrayMainCameras switches such a camera off on load. */
			KCCCamera found = null;
			Camera mc = Camera.main;
			if (mc != null)
			{
				found = mc.GetComponent<KCCCamera>();
			}
			if (found == null)
			{
				found = UnityEngine.Object.FindAnyObjectByType<KCCCamera>();
			}
			if (found != null)
			{
				CharacterCamera = found;
				if (CharacterCamera != null)
				{
					CharacterCamera.SetAnchor(CharacterController.CameraAnchor);
					// First person sits at the eye shots are aimed from (CharacterAimOrigin.EyeHeight).
					CharacterCamera.EyeMotor = Motor;
					CharacterCamera.SeeThroughColliders.Clear();
					CharacterCamera.SeeThroughColliders.AddRange(CharacterController.GetComponentsInChildren<Collider>());
				}
			}
		}
#endif

		/// <inheritdoc/>
		/// <summary>
		/// The fallback aim direction, already through the wire quantiser.
		/// </summary>
		/// <remarks>
		/// Static and computed once: <c>Quantize</c> is a round trip through the packer, and this
		/// is a constant. See <see cref="PopulateInput"/> for why the raw fallback is not used.
		/// </remarks>
		private static readonly Vector3 QuantizedFallbackAim =
			AimDirectionCompression.QuantizedFallbackDirection;

		/// <summary>
		/// How far behind the server this client's rendered view of its peers will be BY THE TIME THE
		/// SERVER RUNS THIS INPUT: the full round trip plus the interpolation buffer it deliberately
		/// holds, split into whole ticks and a 1/256 tick remainder.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The full round trip, not half of it.</b> The offset is subtracted from the server's tick
		/// at the moment the query runs, and that instant is not the instant this input was produced —
		/// the input still has to cross the network. Both halves of the trip are therefore in play and
		/// they are different halves:
		/// </para>
		/// <list type="number">
		/// <item>The state this client is looking at left the server one way trip ago, and it is
		/// rendered <see cref="LagCompensationTick.SpectatorInterpolationTicks"/> behind even that.</item>
		/// <item>The input built from that view takes another one way trip to reach the server.</item>
		/// </list>
		/// <para>
		/// Half the round trip covers only the first, so a shot resolved against it landed half a
		/// round trip ahead of where the shooter aimed — at 200&#160;ms and 6&#160;m/s, most of a
		/// character's width, and the error grew with ping. There is a third term, the server's own
		/// input queue, which this client cannot see; <see cref="LagCompensationTick.TryResolve"/>
		/// deals with it on arrival.
		/// </para>
		/// <para>
		/// Computed here because this is the only peer that knows the latency terms. See
		/// <see cref="CharacterReplicateData.ViewOffsetTicks"/> for why the server cannot derive it,
		/// and <see cref="LagCompensationTick"/> for the cap applied to it on arrival.
		/// </para>
		/// </remarks>
		private void ResolveViewOffset(out byte wholeTicks, out byte fraction)
		{
			wholeTicks = (byte)LagCompensationTick.SpectatorInterpolationTicks;
			fraction = 0;

			CoreManager coreManager = base.NetworkManager;
			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			if (coreManager is null || networkLoopManager is null ||
				!coreManager.TransportManager.TryGetServerConnection(out Connection serverConnection) ||
				serverConnection.IsRoundTripTimeUnset)
			{
				return;
			}

			/* The arithmetic itself lives beside the server half it has to cancel against — see
			 * LagCompensationTick.ResolveViewOffset. This method supplies the two measurements only
			 * the owning client can take and adds nothing of its own, which is what lets a test
			 * compose both halves of the loop and assert they cancel exactly. */
			LagCompensationTick.ResolveViewOffset(
				serverConnection.RoundTripTimeMilliseconds, networkLoopManager.TickDelta(), out wholeTicks, out fraction);
		}


		/// <summary>The last exact view offset sent, in ticks; resent only when the drawn tick moves by more than a sixteenth.</summary>
		private double lastViewTickOffset = double.NaN;

		/// <summary>
		/// The exact server tick this client draws its peers at: one tick before the server tick of the state it applied for
		/// this step (<see cref="CharacterPredictionController.CurrentRemoteTick"/>), plus the frame's place inside the tick
		/// (<see cref="NetworkLoopManager.SubtickPercentage"/>), as an absolute server tick: whole ticks (low 16 bits) and an
		/// encoded fraction. False before the client has applied a state.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>One tick back, because that is what is on screen.</b> An observed character is placed at the pose of the state
		/// applied on a tick (<c>CharacterPredictionController.OnLateFixedUpdate</c>), but its <c>GraphicalSmoother</c> child
		/// (a one-tick slide on the playable prefabs) draws it sliding from the previous tick's pose toward that one over the
		/// following tick, so between ticks the screen shows <c>applied - 1 + SubtickPercentage</c>. Nucleus describes a
		/// client's view the same way (<c>LagCompensationManager.CaptureView</c>: the tick before the newest one applied, and
		/// the blend toward it). The server's history keys tick N's sample by the pose tick N's state carried
		/// (<see cref="LagCompensationTick.ServerTickDomain"/>), so claiming the applied tick itself rewound every target a
		/// whole tick less than the shooter saw, and hits landed a tick's movement ahead of where it aimed.
		/// </para>
		/// <para>
		/// The fraction is held while the drawn tick keeps its distance from this client's own tick to within
		/// <see cref="ViewTickResendTicks"/>, so the claim moves on with the ticks rather than jittering with the frame.
		/// </para>
		/// </remarks>
		private bool ResolveViewTick(out ushort wholeLow, out byte fraction)
		{
			wholeLow = 0;
			fraction = 0;
			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			CharacterPredictionController controller = predictionController;
			if (networkLoopManager is null || controller is null || controller.CurrentRemoteTick == NetworkLoopManager.UnsetTick)
			{
				lastViewTickOffset = double.NaN;
				return false;
			}
			double drawn = controller.CurrentRemoteTick - (double)ObservedSmoothingTicks + networkLoopManager.SubtickPercentage;
			// Measured from this client's own tick, which advances with the server's, so a steady view holds one offset.
			uint tick = networkLoopManager.Tick;
			double offset = drawn - tick;
			if (!double.IsNaN(lastViewTickOffset) && System.Math.Abs(offset - lastViewTickOffset) < ViewTickResendTicks)
			{
				offset = lastViewTickOffset;
			}
			lastViewTickOffset = offset;
			LagCompensationTick.EncodeViewTick(tick + offset, out wholeLow, out fraction);
			return true;
		}

		/// <summary>How far the drawn tick may move before the exact claim is resent, in ticks (2 ms at 30 Hz).</summary>
		private const double ViewTickResendTicks = 1d / 16d;

		/// <summary>
		/// How many ticks an observed character's graphic trails the state applied for it: the one-tick slide of the
		/// <c>GraphicalSmoother</c> on the playable prefabs. See <see cref="ResolveViewTick"/>.
		/// </summary>
		internal const uint ObservedSmoothingTicks = 1;

		public void PopulateInput(ref CharacterReplicateData input)
		{
			/* Both early exits below leave a default-initialised input on the wire, whose aim is
			 * Vector3.zero. Consumers substitute AimDirectionCompression.FallbackDirection for a
			 * zero aim, but they do it AFTER the wire round trip on the remote peers and BEFORE it
			 * on this one, so the owner would simulate from the raw fallback while everyone else
			 * simulated from its encoded form — a small divergence, in the one case where nothing
			 * else is going right anyway. Writing the quantised fallback explicitly means every
			 * peer starts from the identical vector. */
			input.AimDirection = QuantizedFallbackAim;
			// Every tick, so the server, and a replay, face the way the owner chose on this tick (SetFacing).
			input.Facing = facing;

			if (OnHandleCharacterInput == null)
			{
				return;
			}
#if !UNITY_SERVER
			// TryBindOwnerCamera only runs from OnStartClient/OnOwnershipClient and resolves
			// the camera through Camera.main, a tag lookup that races scene load and camera
			// activation. If both attempts missed, CharacterCamera stays null forever and the
			// input handler below dereferences it every tick (NullReferenceException), leaving
			// movement dead with no visible error. Retry on the tick that actually needs it so
			// a late-activating camera still binds.
			if (CharacterCamera == null)
			{
				TryBindOwnerCamera();
				if (CharacterCamera == null)
				{
					return;
				}
			}
#endif
			KCCInputReplicateData kccInput = OnHandleCharacterInput();
			/* Quantised here, not on read — same rule as the aim below. The owner predicts from
			 * this struct, so it has to commit to the axis value the wire can carry or it
			 * simulates a slightly different movement magnitude from everyone else. */
			input.MoveAxisForward = MoveAxisCompression.Quantize(kccInput.MoveAxisForward);
			input.MoveAxisRight = MoveAxisCompression.Quantize(kccInput.MoveAxisRight);
			input.MoveFlags = kccInput.MoveFlags;
			ResolveViewOffset(out input.ViewOffsetTicks, out input.ViewOffsetFraction);
			/* The exact tick on screen, which supersedes the round-trip estimate above. Once it is available the estimate is
			 * held at zero so the two never both change on the wire. */
			if (ResolveViewTick(out input.ViewTickOffset, out input.ViewTickFraction))
			{
				input.ViewOffsetTicks = 0;
				input.ViewOffsetFraction = 0;
			}
			/* The aim ORIGIN is deliberately not carried. It used to travel as CameraPosition,
			 * taken from this client verbatim and never checked against the character, which let a
			 * modified client choose the point the server raycast for victims from. Every peer now
			 * derives it from the motor instead -- see CharacterAimOrigin. Only the DIRECTION is
			 * still the client's to choose, and that is bounded to a unit vector by its encoding. */
			/* Quantise HERE, not on read. The owner predicts from this same struct, so storing the
			 * raw camera forward would have the owner simulate a direction the wire cannot carry
			 * while the server and every observer simulate the decoded one — the ability system is
			 * deterministic, so that divergence showed up as a slightly different shot on every
			 * cast. See AimDirectionCompression. */
			/* Not the camera's forward but the line from the eye to whatever the crosshair is on, so the shot lands
			 * under the crosshair whatever the camera's offset from the eye (see AimConvergence: camera, character and
			 * shot form a V whose point is the target). The body's heading toward that point travels beside it as a yaw
			 * offset, which is what movement and facing are taken from in OnReplicate. The offset is measured from the
			 * QUANTISED aim, so the one the owner predicts with is the one the server decodes. */
			ResolveOwnerAim(kccInput.CameraPosition, kccInput.CameraRotation, out _, out input.AimDirection, out input.HeadingOffset,
				out AimConvergence.AimLaunch launch);
			// For the ability controller, which populates after this (Order 100) and sends it only on a tick that may spawn.
			OwnerLaunch = launch;
		}

		/// <summary>
		/// The launch line for the camera as it stood when this tick's input was built: what the ability controller sends
		/// (<see cref="CharacterReplicateData.ConvergenceDistance"/> and the origin offsets) on a tick that may spawn a
		/// projectile. Owner only; not given before the first input.
		/// </summary>
		public AimConvergence.AimLaunch OwnerLaunch { get; private set; }

		/// <summary>
		/// The owner's aim from a camera pose: the eye the next tick's shots leave from, the quantised direction from it to
		/// the point under the crosshair, and the body's heading offset (<see cref="AimConvergence"/>).
		/// </summary>
		/// <remarks>
		/// The one definition of "where the shot goes", used by the input (<see cref="PopulateInput"/>) and by the target
		/// the crosshair highlights (TargetController.Update). Both trace the same line, so the target shown under the
		/// crosshair is the one the cast's own trace finds: over the shoulder the camera can see past a corner the eye
		/// cannot, and a highlight taken along the camera's ray would offer a target the shot can never reach.
		/// </remarks>
		/// <param name="cameraPosition">The camera.</param>
		/// <param name="cameraRotation">The camera's rotation.</param>
		/// <param name="eye">The eye at the start of the next tick (<see cref="TickAimOrigin"/> once it runs).</param>
		/// <param name="aimDirection">The quantised aim, exactly as the wire carries it.</param>
		/// <param name="headingOffset">The body's heading offset from the aim, as the wire carries it.</param>
		/// <param name="launch">The launch line: the crosshair's own line, as the wire carries it (AimConvergence.LaunchLine).</param>
		public void ResolveOwnerAim(Vector3 cameraPosition, Quaternion cameraRotation, out Vector3 eye, out Vector3 aimDirection, out short headingOffset,
			out AimConvergence.AimLaunch launch)
		{
			Vector3 cameraForward = cameraRotation * Vector3.forward;
			eye = CharacterAimOrigin.Resolve(Motor, OwnTransform);
			// Where the character is drawn: the camera is laid out around this, not around the simulated eye.
			Vector3 drawn = CharacterCamera != null && CharacterCamera.Anchor != null
				? CharacterCamera.Anchor.position
				: eye;
			Vector3 aim = AimConvergence.Resolve(
				Motor.PhysicsScene,
				cameraPosition,
				cameraForward,
				eye,
				drawn,
				ResolveAimLayers(),
				CharacterCamera != null ? CharacterCamera.SeeThroughColliders : null,
				ref aimHits,
				out Vector3 bodyHeading,
				out float apexDistance,
				out Vector3 launchPoint);
			aimDirection = AimDirectionCompression.Quantize(aim);
			/* Over the shoulder the crosshair's ray runs beside the character, through the shoulder pivot, and a line
			 * started there put the projectile out at the view's side, not at the character. The
			 * shoulder's displacement is taken back out, so the line starts where third person's ray would pass and runs
			 * to the same point under the crosshair: the projectile leaves the character in every style, and still lands
			 * on what the crosshair is on. */
			if (CharacterCamera != null)
			{
				launchPoint -= CharacterCamera.ShoulderDisplacement;
			}
			// Against the QUANTISED aim, which is the one the server rebuilds the line from.
			launch = AimConvergence.EncodeLaunch(eye, launchPoint, aimDirection, apexDistance);
			headingOffset = AimConvergence.EncodeHeadingOffset(
				AimConvergence.HeadingOffsetDegrees(aimDirection, bodyHeading));
		}

		/// <summary>
		/// Server: a tick with no input from the owner. The body does nothing of its own, but what it STANDS on still
		/// moves, and the body goes with it.
		/// </summary>
		/// <remarks>
		/// The carry is part of the motor step, and the step is skipped on such a tick, so a rider whose input was late
		/// stayed where it was in the world while the deck (posed from the server's clock every tick) moved on: 13 cm
		/// behind per missing tick at 4 m/s, never made up, with the owner (which carried itself on every tick) corrected
		/// by that distance and everyone else watching the rider slide aft. Carried rigidly here: the same velocity and
		/// turn the step would have conveyed, and only to a body standing on the deck, which is the step's own rule.
		/// </remarks>
		private void CarryOnBlankTick(uint tick)
		{
			if (!base.IsServerStarted || Motor == null || base.NetworkLoopManager is null)
			{
				return;
			}
			// Once per server tick, shared with the step's own carry (see the ship branch of OnReplicate).
			uint carryTick = ResolveWaterTick(true, tick);
			if (hasLastServerCarryTick && lastServerCarryTick == carryTick)
			{
				return;
			}
			// Read once: the server's clock, already checked above (each read is a chain of network property calls).
			double tickDelta = base.NetworkLoopManager.TickDelta();
			float deltaTime = (float)tickDelta;
			Vector3 velocity = Vector3.zero, push = Vector3.zero;
			float turn = 0f;
			bool stands = Motor.GroundingStatus.IsStableOnGround;
			if (RidesPlatform)
			{
				velocity = stands ? currentPlatform.LastCompletedTickVelocity : Vector3.zero;
			}
			else
			{
				Vector3 feet = transform.position;
				if (stands && !FloatingBoats.TryGetCarry(gameObject.scene, carryTick, tickDelta, feet, deltaTime, out velocity, out turn, out _))
				{
					Lift.TryGetCarry(gameObject.scene, carryTick, tickDelta, feet, deltaTime, out velocity);
				}
				// A lift that comes up under the body, or against it, takes it along whatever it stands on.
				Lift.TryPush(gameObject.scene, carryTick, tickDelta, Motor, feet, out push);
			}
			if (velocity.sqrMagnitude < 1e-10f && turn == 0f && push == Vector3.zero)
			{
				return;
			}
			lastServerCarryTick = carryTick;
			hasLastServerCarryTick = true;

			Quaternion rotation = Motor.TransientRotation;
			if (turn != 0f && !float.IsNaN(turn) && !float.IsInfinity(turn))
			{
				rotation = Quaternion.AngleAxis(turn, Vector3.up) * rotation;
			}
			Vector3 from = Motor.TransientPosition + push;
			Motor.SetPositionAndRotation(from + ClearCarry(from, velocity * deltaTime), rotation);
			// Moved without a step: the published pose follows, marked as a carry (the velocity is the last step's).
			PublishMotorState(tick, FishMMO.Core.MotorStateFlags.Carried);
		}

		/// <summary>
		/// The synced tick the water (and the weather) is read at for an input tick: the one conversion
		/// <see cref="FishMMO.Shared.Weather.WeatherExposureTick"/> makes, from the server's own tick on the server and from the
		/// controller's tick pairing (<see cref="CharacterPredictionController.ClientStateTick"/>,
		/// <see cref="CharacterPredictionController.ServerStateTick"/>) on a client, correct live and on a replay.
		/// </summary>
		/// <param name="isServer">True on the server, which owns the clock.</param>
		/// <param name="inputTick">The input's own tick, in the owning client's domain.</param>
		private uint ResolveWaterTick(bool isServer, uint inputTick)
		{
			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			CharacterPredictionController controller = predictionController;
			return FishMMO.Shared.Weather.WeatherExposureTick.Resolve(
				isServer,
				networkLoopManager is not null ? networkLoopManager.Tick : NetworkLoopManager.UnsetTick,
				controller is not null ? controller.CurrentRemoteTick : NetworkLoopManager.UnsetTick,
				controller is not null ? controller.ClientStateTick : NetworkLoopManager.UnsetTick,
				controller is not null ? controller.ServerStateTick : NetworkLoopManager.UnsetTick,
				inputTick);
		}

		/// <summary>Server: the water tick the rider was last carried on (once a tick, whichever path carried it).</summary>
		private uint lastServerCarryTick;
		private bool hasLastServerCarryTick;

		private static RaycastHit[] carryHits = new RaycastHit[TargetOrdering.QueryBufferSize(0)];

		/// <summary>
		/// How much of <paramref name="displacement"/> the body can be carried before it meets something that is not the deck
		/// it stands on.
		/// </summary>
		/// <remarks>
		/// The step carries the body through the motor, which collides; a blank tick moves it directly. A deck sliding past
		/// a quay, a bridge or an overhang put the rider into it, and the next real step's overlap resolution pushed it out,
		/// possibly on the far side. The deck itself (everything under the root of the collider the body stands on) moves
		/// with the rider and is not in the way.
		/// </remarks>
		private Vector3 ClearCarry(Vector3 from, Vector3 displacement)
		{
			float distance = displacement.magnitude;
			CapsuleCollider capsule = Motor.Capsule;
			if (distance < 1e-5f || capsule == null)
			{
				return displacement;
			}
			const float Skin = 0.02f;
			Vector3 direction = displacement / distance;
			Transform capsuleTransform = capsule.transform;
			Vector3 scale = capsuleTransform.lossyScale;
			float radius = Mathf.Max(0.01f, capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) - Skin);
			float half = Mathf.Max(0f, capsule.height * Mathf.Abs(scale.y) * 0.5f - radius);
			Vector3 up = Motor.CharacterUp;
			// Lifted by the skin so the floor it stands on is not met at once.
			Vector3 centre = from + Motor.TransientRotation * capsule.center + up * Skin;
			Vector3 bottom = centre - up * half;
			Vector3 top = centre + up * half;

			Collider ground = Motor.ColliderOf(Motor.GroundingStatus.GroundBody);
			Transform deck = ground != null ? ground.transform.root : null;
			int count;
			while (true)
			{
				KinematicCharacterController.KinematicCharacterMotor.StatOther++;
				count = Motor.PhysicsScene.CapsuleCast(bottom, top, radius, direction, carryHits, distance + Skin,
					Motor.CollidableLayers, QueryTriggerInteraction.Ignore);
				if (!TargetOrdering.TryGrowQueryBuffer(ref carryHits, count))
				{
					break;
				}
			}
			float allowed = distance;
			for (int i = 0; i < count; ++i)
			{
				RaycastHit hit = carryHits[i];
				Collider struck = hit.collider;
				if (struck == null || hit.distance <= 0f || struck.transform.IsChildOf(transform) ||
					(deck != null && struck.transform.IsChildOf(deck)))
				{
					continue;
				}
				allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - Skin));
			}
			return direction * allowed;
		}

		/// <summary>Hit buffer for the crosshair trace (<see cref="AimConvergence.Resolve"/>), grown as needed.</summary>
		private RaycastHit[] aimHits = new RaycastHit[TargetOrdering.QueryBufferSize(0)];

		/// <summary>The character's target controller, for the layers its cast-time trace sees; resolved once.</summary>
		private TargetController aimTargetController;
		private bool aimTargetControllerResolved;

		/// <summary>
		/// What the crosshair can rest on: the layers of the trace the cast itself makes from the eye along the aim
		/// (AbilityController.ResolveTargetAndSpawn via TargetController.UpdateTarget). Using the same layers is what
		/// makes the server's trace end on the very surface the owner converged on.
		/// </summary>
		private int ResolveAimLayers()
		{
			if (!aimTargetControllerResolved)
			{
				aimTargetControllerResolved = true;
				aimTargetController = GetComponent<TargetController>();
			}
			return aimTargetController != null ? aimTargetController.LayerMask.value : Physics.DefaultRaycastLayers;
		}

		/// <summary>
		/// The eye at the START of the tick last simulated (before this tick's move): the point shots of that tick are
		/// fired from (AbilityController reads it, Order 100, after the motor has moved).
		/// </summary>
		/// <remarks>
		/// <para>
		/// The start of the tick because that is the only eye the owner knows when it builds the input. The aim is
		/// converged from it (<see cref="AimConvergence"/>: eye to the crosshair's point), so the shot reaches that point
		/// only if it is fired from the same eye. Fired from the eye after the move instead, as it used to be, the shot ran
		/// parallel to the converged line, displaced by the tick's movement: about 20 cm sideways for a running strafe.
		/// </para>
		/// <para>
		/// Recorded first thing, before any early return, on every pass including replays: the server, the owner and every
		/// replay reach the same motor state at the start of a tick, so they read the same eye.
		/// </para>
		/// </remarks>
		public Vector3 TickAimOrigin { get; private set; }

		/// <summary>The input tick <see cref="TickAimOrigin"/> belongs to; <see cref="NoTickAimOrigin"/> before the first.</summary>
		public uint TickAimOriginTick { get; private set; } = NoTickAimOrigin;

		/// <summary>No tick recorded yet: never a real input tick, so a reader can tell a stale origin from a current one.</summary>
		public const uint NoTickAimOrigin = uint.MaxValue;

		/// <summary>The last input tick the movement was stepped on; an owner whose input runs and this does not move on is held still.</summary>
		public uint LastSteppedInputTick { get; private set; } = NoTickAimOrigin;

		/// <summary>
		/// Server: player ticks that did not step the movement, by why (a diagnostic for the simulate report): the character
		/// was teleporting, was not loaded, or the tick had no input.
		/// </summary>
		public static long TicksHeldTeleporting, TicksHeldNotLoaded, TicksWithoutInput;

		/// <summary>Server: the scene the character steps in, as last read (<see cref="ServerStepScene"/>), and the steps until it is read again.</summary>
		private UnityEngine.SceneManagement.Scene serverStepScene;
		private int stepsToSceneRead;

		/// <summary>
		/// Server: the scene the character steps in. Read from the object every few steps, not every step: it is two engine
		/// calls, and nothing moves a live character between scenes (a change of scene is a despawn and a spawn).
		/// </summary>
		private UnityEngine.SceneManagement.Scene ServerStepScene()
		{
			if (--stepsToSceneRead <= 0)
			{
				stepsToSceneRead = CharacterPositionHistory.SceneCheckTicks;
				serverStepScene = gameObject.scene;
			}
			return serverStepScene;
		}

		/// <inheritdoc/>
		public void OnReplicate(ref CharacterReplicateData input, ReplicateState state)
		{
			// Read once: the property is a chain of network-object property reads, and the answer cannot change inside one replicate.
			bool isServer = base.IsServerStarted;
			/* The facing the owner chose (SetFacing), applied on every peer and in every replay from the tick's own input. Only the
			 * two defined modes are taken: 0 is no choice, and anything above 2 from a modified client is ignored. */
			if (input.Facing >= 1 && input.Facing <= 2 && CharacterController is not null)
			{
				CharacterController.Facing = (FacingMode)(input.Facing - 1);
			}
			KinematicCharacterMotor motor = Motor;
			Vector3 tickStartEye = motor is not null ? CharacterAimOrigin.ResolveLive(motor) : CharacterAimOrigin.Resolve(null, OwnTransform);
			TickAimOrigin = tickStartEye;
			TickAimOriginTick = input.GetTick();

			TryResolvePendingPlatform();

			bool controlsSuppressed = false;

			/* Movement gate. IsInCombat is intentionally excluded — players move freely during
			 * combat; only teleportation is blocked (see CharacterSystem.Connection.cs).
			 *
			 * Split into a PREDICTED half and a SERVER-ONLY half, and the split is the whole point.
			 * The gate used to be entirely server-side, so a stunned owner carried on predicting
			 * movement while the server refused it, and the reconcile snapped the character back on
			 * every tick for the stun's whole duration. What the player saw was rubber-banding
			 * rather than a stun — the correction was real, but the feedback was wrong. */
			if (CharacterController is not null &&
				CharacterController.Character != null)
			{
				IPlayerCharacter character = CharacterController.Character;

				/* Predicted on BOTH peers, because both can reach the same answer on the same tick.
				 *
				 * IsFrozen, IsStunned and IsMesmerized are set by StateBuffTemplate and
				 * CompositeBuffTemplate, which run wherever BuffController.SimulatesBuffEffects is
				 * true — the server AND the owner. So the owner already knows it is stunned; it
				 * simply was not asked. (Those two flags used to be set and read nowhere at all,
				 * which is why CharacterIncapacitation exists: one definition, shared by all three
				 * gates that need it.)
				 *
				 * Death is tested on the replicated HEALTH VALUE, never on CharacterFlags.IsDead.
				 * Flags ride the spawn payload and are never re-synced, so a client's copy is stale
				 * from its first death onward and gating on it would freeze the owner permanently
				 * after one death. Resource state is reconciled every tick, so both sides evaluate
				 * this identically — the same substitution AbilityController.CanStartActivation
				 * makes for the same reason. */
				/* Not an early return any more. Returning here skipped the motor step as well as
				 * the input, so a character killed (or stunned) in the air hung where it was until
				 * it revived. The controls are what death takes away, not gravity: the input is
				 * neutralised inside SetInputs below and the motor still simulates, so the body
				 * falls and lands on its own. Ragdoll can replace the fall later. */
				if (CharacterIncapacitation.IsIncapacitated(character) ||
					IsHealthDepleted(character, ref depletionSource, ref depletionDamage, ref depletionHealth))
				{
					controlsSuppressed = true;
				}

				/* Server-only, because these are server bookkeeping the client cannot evaluate.
				 * IsTeleporting is set and cleared entirely server-side, and IsLoaded is a flag from
				 * the spawn payload that a client holds as "true" for its whole session — testing
				 * either on the owner would gate movement on a value that never changes there. */
				if (isServer &&
					(character.IsTeleporting ||
					 !character.IsFlagged(CharacterFlags.IsLoaded)))
				{
					System.Threading.Interlocked.Increment(ref (character.IsTeleporting ? ref TicksHeldTeleporting : ref TicksHeldNotLoaded));
					return;
				}
			}

			/* The "camera" the motor steers by is the aim turned onto the body's heading (HeadingOffset): toward the same
			 * point as the shot, but from where the character is drawn and never nearer than 6 m (AimConvergence). It is
			 * rebuilt inside the step (KCCMotorKernel.MovementRotation), so a held server step works it out on a job worker;
			 * only an observing client, which carries a previous input's rotation forward, needs it before the step. */
			bool observingClient = !isServer && !base.IsOwner;
			KCCInputReplicateData kccInput = new KCCInputReplicateData(
				input.MoveAxisForward, input.MoveAxisRight, input.MoveFlags,
				tickStartEye,
				observingClient
					? AimConvergence.MovementRotation(AimDirectionCompression.ToRotation(input.AimDirection), input.HeadingOffset)
					: Quaternion.identity);
			kccInput.SetTick(input.GetTick());

			// Observer prediction must run BEFORE the IsActualData gate.
			// Future ticks have default data (no IsActualData), so the early
			// return below would prevent observer prediction from ever executing.
			if (observingClient)
			{
				if (state.IsFuture())
				{
					if (hasLastCreatedData)
					{
						uint thisTick = kccInput.GetTick();
						uint lastCreatedTick = lastCreatedData.GetTick();

						if (lastCreatedTick <= thisTick)
						{
							uint tickDiff = thisTick - lastCreatedTick;
							if (tickDiff <= ObserverPredictionWindowTicks)
							{
								kccInput.MoveFlags = lastCreatedData.MoveFlags;
								KCCMoveFlagsHelper.ClearOneShotFlags(ref kccInput.MoveFlags);
								kccInput.MoveFlags.EnableBit(KCCMoveFlags.IsActualData);
								/* CameraPosition is NOT carried forward: it is derived from the
								 * motor for the current tick above, and copying the previous
								 * tick's origin would aim from where the character used to be. */
								kccInput.CameraRotation = lastCreatedData.CameraRotation;
								kccInput.MoveAxisForward = lastCreatedData.MoveAxisForward;
								kccInput.MoveAxisRight = lastCreatedData.MoveAxisRight;
							}
						}
					}
				}
				else if (state.ContainsTicked() && kccInput.MoveFlags.IsFlagged(KCCMoveFlags.IsActualData))
				{
					lastCreatedData.Dispose();
					lastCreatedData = kccInput;
					hasLastCreatedData = true;
				}
			}

			if (!kccInput.MoveFlags.IsFlagged(KCCMoveFlags.IsActualData))
			{
				if (isServer)
				{
					System.Threading.Interlocked.Increment(ref TicksWithoutInput);
				}
				/* Only a tick the server RAN WITHOUT INPUT (default data, which is never Created). A created input without
				 * the data flag is the owner's own (built before its handler was bound): the owner does not carry on it, so
				 * neither may the server. */
				if (!state.ContainsCreated())
				{
					CarryOnBlankTick(kccInput.GetTick());
				}
				return;
			}

			/* ROOTED: the feet are held, nothing else. No walking, running, jumping or rising, and a charge in progress
			 * stops; the character still turns, aims and casts. Predicted on both peers for the reason the incapacitation
			 * gate above is: StateBuffTemplate sets IsRooted wherever buffs are simulated, the server and the owner. */
			if (!controlsSuppressed && CharacterController.Character != null &&
				CharacterIncapacitation.IsRooted(CharacterController.Character))
			{
				CharacterIncapacitation.RootInput(ref kccInput.MoveAxisForward, ref kccInput.MoveAxisRight, ref kccInput.MoveFlags);
				CharacterController.EndMotion();
			}

			// The water (the sea's tide) is read at the synced tick, never the replicate's own, which is the owner's
			// unsynchronised counter: the one conversion the weather uses too, correct live and on a replay.
			CharacterController.WaterTick = ResolveWaterTick(isServer, kccInput.GetTick());

			double tickDelta = base.NetworkLoopManager.TickDelta();
			float deltaTime = (float)tickDelta;
			LastSteppedInputTick = kccInput.GetTick();

			/* Unity-object reads before the step and writes after it, so the step itself runs on plain data. Taken before the
			 * carry, which needs the position under the feet: the pose the step starts from is that position, read from the
			 * transform once for both (it used to be read twice, and the scene twice). Nothing between here and the step
			 * writes the transform, and the input applied inside the step (KCCMotorKernel) reads none of what the capture or
			 * the carry set: the same values reach the step as when the input was applied first. */
			UnityEngine.SceneManagement.Scene stepScene = isServer ? ServerStepScene() : gameObject.scene;
			CharacterController.PrepareStep(stepScene);
			bool held = false;
			long motorStart = 0;
			ICharacterAttributeController attributeController = null;
			bool suppressAttributeNotifications = false;
			try
			{
				Vector3 platformVelocity = Vector3.zero;
				float platformTurn = 0f;
				FloatingBoats.ShipRef ship = default;
				if (RidesPlatform)
				{
					/* Use the platform's per-tick velocity ring rather than differencing its transform:
					 * this rider cannot know whether the platform has already stepped the tick being
					 * simulated.
					 *
					 * Client only. The ring is keyed in the CLIENT tick domain (the step's tick, live and
					 * during a replay), which is the domain this input's tick is in on
					 * the owner. On the server the input tick is the owning client's unsynchronised
					 * counter and the ring is keyed by server ticks, so the same lookup there is an
					 * arbitrary hit or a miss — and the server never replays, so its live value is the
					 * right answer. A ring miss on the client (window longer than 64 ticks) also falls
					 * back to the live value. */
					if (isServer ||
						!currentPlatform.TryGetVelocityForTick(input.GetTick(), out platformVelocity))
					{
						platformVelocity = currentPlatform.LastCompletedTickVelocity;
					}
				}
				else
				{
					/* A ship under way ("Solid sailing ships needs to be done."). Its hull is a pure function
					 * of the synced tick and is already standing where this tick puts it (FloatingBoats poses every ship before
					 * any replicate of the tick, live and in each replayed tick), so the carry is worked out from the same tick
					 * this input reads the water at: the deck point under the rider's feet, moved rigidly from the last tick's
					 * pose to this one's. No ring and no registry lookup, because there is nothing to look up: the same tick
					 * gives the same answer on the server, on the owner and in every replay of it. Zero aboard nothing.
					 *
					 * The turn is the yaw the hull turned through over the same tick: the motor turns the rider's facing by it,
					 * so a rider keeps its bearing on the deck as well as its place through a bend and the swing at anchor.
					 *
					 * The feet are the transform's position as the step's capture just read it (the capture is always pending
					 * here; the transform itself is the fallback). */
					if (!Motor.TryGetCapturedStepPosition(out Vector3 feet))
					{
						feet = OwnTransform.position;
					}
					if (!FloatingBoats.TryGetCarry(stepScene, CharacterController.WaterTick, tickDelta,
						feet, deltaTime, out platformVelocity, out platformTurn, out ship))
					{
						// A lift under the feet, posed at the same tick by the same rule (TickPoser).
						Lift.TryGetCarry(stepScene, CharacterController.WaterTick, tickDelta, feet, deltaTime, out platformVelocity);
					}
					/* Once per tick on the server, whose water tick is its own clock: a second input run in the same tick (a
					 * queue being drained) reads the same pose change, and the rider was carried twice by one tick of the deck. */
					bool carriedAlready = isServer && hasLastServerCarryTick && lastServerCarryTick == CharacterController.WaterTick;
					if (carriedAlready)
					{
						platformVelocity = Vector3.zero;
						platformTurn = 0f;
					}
					// What a lift's deck and sides do to the body comes before the step: it starts from where they took it.
					else if (Lift.TryPush(stepScene, CharacterController.WaterTick, tickDelta, Motor, feet, out Vector3 push))
					{
						Motor.ShiftStepPose(push);
					}
					if (isServer)
					{
						lastServerCarryTick = CharacterController.WaterTick;
						hasLastServerCarryTick = true;
					}
				}
				// The latest simulated tick's ship, for the owner's camera, which turns with it (a replay runs up to the latest tick).
				ShipAboard = ship;
				/* The motor conveys this velocity only when the platform is moving UP into the
				 * character (dot > 0.5) or the character is stably grounded on it -- a platform
				 * travelling horizontally has a dot near zero, so a rider who is not stably grounded is
				 * not carried at all and stands still while the deck slides away. The velocity also has
				 * to SURVIVE to the move, which it did not for every build before issue #228: it was
				 * added to BaseVelocity and overwritten by UpdateVelocity on the same tick. The carry
				 * now rides KCC's attached-rigidbody seam; see the FISHMMO EDIT in
				 * KinematicCharacterMotor.UpdatePhase1. The kernel hands it to the motor
				 * (KCCMotorKernel.Step) right after the input.
				 *
				 * Nothing is logged here. This is the replicate body: it runs on the live tick AND on
				 * every tick of every reconcile replay, for every rider, and Log.Debug is an async
				 * method with no call-site level gate, so the interpolated string, the vector
				 * formatting, the Unity object-name marshal and a Task allocation were all paid per
				 * replayed tick. The pending-platform diagnostic in OnReconcile covers the failure this
				 * was added to chase, once per reconcile burst instead. */

				// Stamina consumed by sprint/jump inside the motor update (KCCController.UpdateVelocity)
				// must still re-simulate during reconcile replay to keep the predicted stamina value
				// correct, but the OnAttributeUpdated notifications it raises must NOT fire during
				// replay (UI flicker / duplicate ECA). This mirrors the suppression that BuffController
				// and CharacterAttributeController already apply around their own replay-time mutations.
				// KCC runs first (Order 80), before the attribute controller enters its own replay
				// suppression scope; the depth counter inside the controller handles any nesting safely.
				suppressAttributeNotifications = state.ContainsReplayed() &&
					CharacterController.Character != null &&
					CharacterController.Character.TryGet(out attributeController);
				if (suppressAttributeNotifications)
				{
					attributeController.BeginNotificationSuppression();
				}

				// The tick's movement as plain data: what the step kernel applies and steps, here or on a job worker.
				KCCMotorStepInput step = new KCCMotorStepInput
				{
					MoveAxisForward = kccInput.MoveAxisForward,
					MoveAxisRight = kccInput.MoveAxisRight,
					MoveFlags = kccInput.MoveFlags,
					Eye = kccInput.CameraPosition,
					AimDirection = input.AimDirection,
					HeadingOffset = input.HeadingOffset,
					RotationResolved = observingClient,
					ResolvedRotation = kccInput.CameraRotation,
					ControlsSuppressed = controlsSuppressed,
					PlatformVelocity = platformVelocity,
					PlatformTurn = platformTurn,
					DeltaTime = deltaTime,
					Tick = kccInput.GetTick(),
				};

				/* The server's live tick, batched (MotorStepBatch): the step is held back and stepped with every other player's;
				 * the rest of this movement, and the controllers after this one, finish once it has (FinishDeferredMotor). Never a
				 * replay (only the owner replays), so there is no notification suppression to carry across. The input is applied
				 * inside the held step, so the view turn, the clamp and the rotation's rebuild run on the worker too. */
				if (MotorStepBatch.Collecting && MotorStepBatch.DeferAllowed && isServer && !suppressAttributeNotifications)
				{
					deferredStep = step;
					deferredMotorReplayed = state.ContainsReplayed();
					deferredMotor = DeferredMotor.Held;
					held = true;
					MotorStepBatch.Defer(this);
					return;
				}

				// The motor's share of the characters' tick (TickPhaseClock, wall time; inert while it is off).
				motorStart = TickPhaseClock.NowWall();
				KCCMotorKernel.Step(Motor, CharacterController, step);
			}
			finally
			{
				if (!held)
				{
					CharacterController.FinishStep();
					TickPhaseClock.AddSpotWall(TickPhaseClock.Spot.Motor, motorStart);
					if (suppressAttributeNotifications && attributeController != null)
					{
						attributeController.EndNotificationSuppression();
					}
				}
			}

			AfterMotorStep(kccInput.GetTick(), state.ContainsReplayed(), false);
		}

		/// <summary>Where this character's held motor step is (<see cref="MotorStepBatch"/>).</summary>
		private enum DeferredMotor : byte { None, Held, Stepped }
		private DeferredMotor deferredMotor;
		/// <summary>The held step's input, applied and stepped by <see cref="KCCMotorKernel"/> when the batch steps it.</summary>
		private KCCMotorStepInput deferredStep;
		private bool deferredMotorReplayed;
		/// <summary>What the held step threw, rethrown on the main thread when it finishes.</summary>
		private Exception deferredMotorFault;
		/// <summary>True when the batch has written the held step's pose to the transform (<see cref="MotorStepBatch.BatchPoseWrites"/>).</summary>
		private bool deferredPoseWritten;

		bool IDeferredMotorStep.MotorPending => deferredMotor == DeferredMotor.Held;

		void IDeferredMotorStep.StepDeferredMotor()
		{
			try
			{
				KCCMotorKernel.Step(Motor, CharacterController, deferredStep);
			}
			catch (Exception ex)
			{
				deferredMotorFault = ex;
			}
			finally
			{
				deferredMotor = DeferredMotor.Stepped;
			}
		}

		bool IDeferredMotorStep.PrepareParallel()
		{
			// Taken here too, so players who started before the server turned BatchPoseWrites on (a load test's trial) join it.
			if (MotorStepBatch.BatchPoseWrites && poseSlot < 0 && base.IsServerStarted)
			{
				poseSlot = MotorPoseWriter.Register(this, OwnTransform);
			}
			IMotorCollision collision = Motor.Collision;
			collision.PrepareForStep();
			return collision.ThreadSafe;
		}

		KinematicCharacterMotor IKernelMotorStep.KernelMotor => Motor;
		KCCController IKernelMotorStep.KernelController => CharacterController;
		float IKernelMotorStep.KernelDeltaTime => deferredStep.DeltaTime;

		bool IKernelMotorStep.KernelBegin()
		{
			try
			{
				KCCMotorKernel.Begin(Motor, CharacterController, deferredStep);
				return true;
			}
			catch (Exception ex)
			{
				deferredMotorFault = ex;
				deferredMotor = DeferredMotor.Stepped;
				return false;
			}
		}

		void IKernelMotorStep.KernelFinishManaged()
		{
			try
			{
				KCCMotorKernel.Finish(Motor, deferredStep);
			}
			catch (Exception ex)
			{
				deferredMotorFault = ex;
			}
			finally
			{
				deferredMotor = DeferredMotor.Stepped;
			}
		}

		void IKernelMotorStep.KernelDone() => deferredMotor = DeferredMotor.Stepped;

		void IDeferredMotorStep.FinishDeferredMotor()
		{
			if (deferredMotor == DeferredMotor.None)
			{
				return;
			}
			if (deferredMotor == DeferredMotor.Held)
			{
				((IDeferredMotorStep)this).StepDeferredMotor();
			}
			deferredMotor = DeferredMotor.None;
			bool poseWritten = deferredPoseWritten;
			deferredPoseWritten = false;
			CharacterController.FinishStep();
			if (deferredMotorFault != null)
			{
				// As inline: a step that threw writes no pose.
				Exception fault = deferredMotorFault;
				deferredMotorFault = null;
				throw fault;
			}
			AfterMotorStep(deferredStep.Tick, deferredMotorReplayed, poseWritten);
		}

		/// <summary>This character's slot in the batch's pose writer, or -1 (<see cref="MotorPoseWriter"/>).</summary>
		private int poseSlot = -1;

		int IMotorPoseSource.PoseSlot
		{
			get => poseSlot;
			set => poseSlot = value;
		}

		bool IMotorPoseSource.TryGetHeldPose(out int slot, out Vector3 position, out Quaternion rotation)
		{
			slot = poseSlot;
			// Only a step the batch itself stepped, that has not finished and did not throw.
			if (slot < 0 || deferredMotor != DeferredMotor.Stepped || deferredMotorFault != null)
			{
				position = default;
				rotation = default;
				return false;
			}
			position = Motor.TransientPosition;
			rotation = Motor.TransientRotation;
			return true;
		}

		void IMotorPoseSource.NotePoseWritten() => deferredPoseWritten = true;

		/// <summary>
		/// The movement's work after the motor step: the pose to the transform (unless the batch wrote it), the rush-stop and
		/// prediction records, and the pose published to the character's <see cref="FishMMO.Core.MotorState"/>.
		/// </summary>
		private void AfterMotorStep(uint inputTick, bool replayed, bool poseWritten)
		{
			if (!poseWritten)
			{
				Motor.Transform.SetPositionAndRotation(Motor.TransientPosition, Motor.TransientRotation);
			}

			/* The rush stops a predicted hit made (KCCController.EndMotionFromHit) follow the movement step they followed the
			 * first time; only the owner replays, so only the owner remembers them. */
			// Asked once, the server first: there the second half, a longer chain of network properties, is never reached.
			bool predictingOwner = !base.IsServerStarted && base.IsOwner;
			CharacterController.NoteSimulatedTick(inputTick, predictingOwner);
			if (replayed)
			{
				CharacterController.ReapplyPredictedRushStop(inputTick);
			}

			// The owner's latest prediction for this tick (first pass or replay), for measuring the server's correction of it.
			if (predictingOwner)
			{
				predictedPositions[inputTick % PredictedPositionRing] = (inputTick, Motor.TransientPosition);
			}

			PublishMotorState(inputTick, FishMMO.Core.MotorStateFlags.None);

			// Breath steps every tick under water: an attribute controller sleeping through the stage wakes on the step the water
			// reaches the character. It asks the same question before it sleeps (CharacterAttributeController.StepBreath).
			if (CharacterController.WaterReachesBreath)
			{
				if (attributeController is null && !TryGetComponent(out attributeController))
				{
					attributeController = null;
				}
				if (attributeController is not null)
				{
					attributeController.NoteWaterChanged();
				}
			}
		}

		/// <summary>The character's attribute controller, told when the water reaches it (<see cref="AfterMotorStep"/>), found on first use.</summary>
		private CharacterAttributeController attributeController;

		/// <summary>Writes the motor's pose to the character's <see cref="FishMMO.Core.MotorState"/>, for systems that read positions without the transform.</summary>
		private MotorStatePublisher motorStatePublisher;

		/// <summary>The motor's pose, grounding and movement mode to <see cref="FishMMO.Core.MotorState"/> (main thread).</summary>
		private void PublishMotorState(uint inputTick, FishMMO.Core.MotorStateFlags extra)
		{
			KCCController controller = CharacterController;
			if (controller is null)
			{
				return;
			}
			FishMMO.Core.MotorStateFlags flags = extra;
			if (Motor.GroundingStatus.FoundAnyGround)
			{
				flags |= FishMMO.Core.MotorStateFlags.FoundAnyGround;
			}
			if (Motor.GroundingStatus.IsStableOnGround)
			{
				flags |= FishMMO.Core.MotorStateFlags.StableOnGround;
			}
			if (controller.IsSwimming)
			{
				flags |= FishMMO.Core.MotorStateFlags.Swimming;
			}
			if (controller.IsClimbing)
			{
				flags |= FishMMO.Core.MotorStateFlags.Climbing;
			}
			if (controller.IsFlying)
			{
				flags |= FishMMO.Core.MotorStateFlags.Flying;
			}
			if (controller.IsCrouching)
			{
				flags |= FishMMO.Core.MotorStateFlags.Crouching;
			}
			motorStatePublisher.Publish(controller.Character, Motor, flags, inputTick);
		}

		/// <summary>The owner's predicted position per input tick, for <see cref="PredictionHealth"/>.</summary>
		private readonly (uint Tick, Vector3 Position)[] predictedPositions = new (uint, Vector3)[PredictedPositionRing];
		private const uint PredictedPositionRing = 128;

		/// <summary>
		/// True when this character has a health resource and it has been reduced to zero.
		/// </summary>
		/// <remarks>
		/// The shared definition of "dead" for prediction-path code: derived purely from replicated
		/// resource state, so the owner and the server reach the same answer on the same tick.
		/// <para>
		/// A character with no health resource configured is NOT treated as dead — it has no health
		/// to lose, and freezing it would be a movement bug for anything that simply cannot be
		/// attacked. Same rule as <c>CharacterAttributeController.IsHealthDepleted</c>.
		/// </para>
		/// </remarks>
		private bool IsHealthDepleted(IPlayerCharacter character, ref IPlayerCharacter source, ref ICharacterDamageController damageController,
			ref CharacterResourceAttribute health)
		{
			// The health attribute tells this of every change: reading it every tick was three objects away, none of them at hand.
			if (healthWatched && ReferenceEquals(source, character))
			{
				return healthDepleted;
			}
			// The damage controller is looked up once per character, not every tick (TryGet is a type search).
			if (!ReferenceEquals(source, character))
			{
				StopWatchingHealth();
				source = character;
				damageController = character.TryGet(out ICharacterDamageController found) ? found : null;
				health = null;
			}
			/* The health attribute is kept too: the damage controller holds the same one for good once found
			 * (CharacterDamageController.ResourceInstance), so reading it through the controller every tick was two interface
			 * calls for an answer that does not change. Asked again while there is none. */
			if (health == null && damageController != null)
			{
				health = damageController.ResourceInstance;
			}
			healthWatched = health != null && health.Watch(this);
			return health != null && health.CurrentValue <= 0.0f;
		}

		/// <summary>True while <see cref="depletionHealth"/> tells this whether it is out (<see cref="healthDepleted"/>).</summary>
		private bool healthWatched;
		private bool healthDepleted;

		/// <inheritdoc/>
		void IResourceDepletionWatcher.NoteResourceDepleted(bool depleted) => healthDepleted = depleted;

		private void StopWatchingHealth()
		{
			depletionHealth?.Unwatch(this);
			healthWatched = false;
		}

		/// <summary>The character <see cref="depletionDamage"/> was looked up for, its damage controller (or null), and its health (or null).</summary>
		private IPlayerCharacter depletionSource;
		private ICharacterDamageController depletionDamage;
		private CharacterResourceAttribute depletionHealth;

		/// <summary>This object's transform, fetched once: reading <c>transform</c> is an engine call, and the replicate reads it every tick.</summary>
		private Transform OwnTransform => ownTransform ??= transform;
		private Transform ownTransform;

		/// <inheritdoc/>
		public void OnCreateReconcile(ref CharacterReconcileData reconcileData)
		{
			KinematicCharacterMotorState motorState = CharacterController.GetState();
			motorState.CurrentPlatformID = RidesPlatform ? currentPlatform.ID : 0;
			reconcileData.MotorState = motorState;
		}

		/// <inheritdoc/>
		public void OnServerTick()
		{
			// Once a server tick, outside the replicate: observers learn the movement mode from here.
			PublishMovementMode();
		}

		/// <summary>
		/// Controlling client (not a host): raised as a reconcile lands, before the server's motor state is applied, with that
		/// state and, when this client still held it, its own prediction for the same tick. The bot's stand-in ground follows the
		/// server's ground through it (<c>BotGround</c>).
		/// </summary>
		public static event Action<KinematicCharacterMotorState, bool, Vector3> OwnerReconciling;

		/// <inheritdoc/>
		/// <remarks>
		/// <para>
		/// The owner always reconciles — this is the correction that repairs its own predicted
		/// movement.
		/// </para>
		/// <para>
		/// A non-owner only reconciles an observer-predicted character, because that is the only mode in which
		/// the reconcile is what positions this character on an observing client. Otherwise its
		/// position arrives through <see cref="CharacterMotorPoseComponent"/> (<see cref="ApplyObservedPose"/>), and applying a
		/// motor state on top would give the transform two writers. See <see cref="ObserverSyncMode"/>.
		/// </para>
		/// </remarks>
		public void OnReconcile(CharacterReconcileData rd)
		{
			if (!base.IsOwner && !ObserverSyncMode.ObserversConsumeReconcile(base.Host))
			{
				return;
			}

			// How far the server's state for this tick is from what this owner had predicted for it: the correction.
			if (base.IsOwner && !base.IsServerStarted)
			{
				uint tick = rd.GetTick();
				(uint Tick, Vector3 Position) predicted = predictedPositions[tick % PredictedPositionRing];
				bool hasPredicted = predicted.Tick == tick;
				if (hasPredicted)
				{
					PredictionHealth.NoteCorrection(predicted.Position, rd.MotorState.Position);
				}
				OwnerReconciling?.Invoke(rd.MotorState, hasPredicted, predicted.Position);
			}

			CharacterController.ApplyState(rd.MotorState);
			if (base.IsOwner && !base.IsServerStarted)
			{
				CharacterController.OnReconciled(rd.GetTick());
			}

			pendingPlatformID = rd.MotorState.CurrentPlatformID;
			currentPlatform = ResolvePlatform(pendingPlatformID);
			if (currentPlatform != null)
			{
				pendingPlatformID = 0;
			}
			else if (pendingPlatformID != 0)
			{
				/* Diagnostic for the falling-through-platforms class. The server says this rider
				 * is standing on platform <id>, and this peer cannot find it in the scene-object
				 * registry — so every replayed and future tick simulates with ZERO platform
				 * velocity while the server simulates with the real one, and the rider walks off
				 * the moving surface (or the reconcile drags them through it). Throttled by the
				 * pending latch: this logs once per reconcile burst, and TryResolvePendingPlatform
				 * quietly retries until registration catches up. */
				Log.Debug("KCCPlayer",
					$"Reconcile says riding platform {pendingPlatformID} but it is not registered on this peer; simulating without platform velocity until it resolves.");
			}
		}

		/// <summary>
		/// Resets observer prediction state on network reset (e.g., reconnect or scene transfer).
		/// </summary>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			lastCreatedData.Dispose();
			hasLastCreatedData = false;
			TickAimOrigin = Vector3.zero;
			TickAimOriginTick = NoTickAimOrigin;
			LastSteppedInputTick = NoTickAimOrigin;
			currentPlatform = null;
			pendingPlatformID = 0;
			ShipAboard = default;
			facing = 0;
		}

		/// <summary>
		/// Resolves any pending platform reference after a reconcile or scene-object registration race.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void TryResolvePendingPlatform()
		{
			// The pending number first: with none there is nothing to resolve, whatever is ridden.
			if (pendingPlatformID == 0 || RidesPlatform)
			{
				return;
			}

			currentPlatform = ResolvePlatform(pendingPlatformID);
			if (currentPlatform != null)
			{
				pendingPlatformID = 0;
			}
		}

		/// <summary>
		/// Resolves a <see cref="KCCPlatform"/> from a scene-object ID.
		/// </summary>
		/// <param name="platformID">The platform scene-object ID.</param>
		/// <returns>The resolved platform, or null if unavailable.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static KCCPlatform ResolvePlatform(long platformID)
		{
			if (platformID == 0)
			{
				return null;
			}

			if (SceneObject.Objects.TryGetValue(platformID, out ISceneObject sceneObject) &&
				sceneObject.GameObject != null)
			{
				return sceneObject.GameObject.GetComponent<KCCPlatform>();
			}

			return null;
		}

		/// <summary>
		/// Updates the camera with scroll and look input, over <paramref name="deltaTime"/> seconds.
		/// </summary>
		/// <remarks>
		/// The time is the caller's FRAME time. This is called once a frame, and it used to hand the camera the length of a
		/// tick whatever the frame took, so everything the camera eases (the zoom, a boom let out after an obstruction) ran
		/// nearly five times too fast at 144 frames a second and at the authored speed only at 30. The caller passes it
		/// in because no file of the prediction path reads a wall clock itself.
		/// </remarks>
		/// <param name="deltaTime">Seconds since the camera was last updated.</param>
		/// <param name="scrollInput">Scroll/zoom input.</param>
		/// <param name="lookInputVector">Look input vector.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void UpdateCamera(float deltaTime, float scrollInput, Vector3 lookInputVector)
		{
			CharacterCamera.ApplyInput(deltaTime, scrollInput, lookInputVector);
		}

		/// <summary>
		/// Sets the orientation method for the character controller (owner). Applied here at once, and carried to the server in
		/// every tick's input (<see cref="CharacterReplicateData.Facing"/>), which applies it as the tick simulates.
		/// </summary>
		/// <param name="method">Orientation method to set.</param>
		public void SetFacing(FacingMode method)
		{
			// Enum validation: an out-of-range integer would silently cast to an undefined enum member and corrupt the KCC
			// controller. The server checks the input's value again on arrival (OnReplicate).
			if (!System.Enum.IsDefined(typeof(FacingMode), method))
			{
				return;
			}
			CharacterController.Facing = method;
			facing = (byte)(method + 1);
		}
	}
}