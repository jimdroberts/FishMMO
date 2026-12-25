using System.Collections.Generic;
using FishMMO.Logging;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Physics;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Physics;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Predicted moving platform on Nucleus's observer prediction: the server steps it on every tick, every observing client
	/// predicts the same autonomous, deterministic step on its own ticks, and a reconcile restores it to the server's state and
	/// replays it with everything else. Riders inherit its per-tick velocity through <see cref="KCCPlayer"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The platform declares a system of its own whose <see cref="KCCPlatformComponent"/> holds its result as
	/// Validate members, and sets <see cref="NetworkSystem.ObserverPredictionEnabled"/> on it. The argument that keeps observer
	/// prediction off for characters does not apply here: predicting a character means relaying its owner's INPUT to every
	/// observer, which is what makes 100-200 players unaffordable, and an ownerless platform has no input. The only wire cost is the
	/// changed members (a Vector3 and a byte) per observer per tick.
	/// </para>
	/// <para>
	/// What that buys: a client's platform runs AHEAD of the server by that client's ping, where the platform will be by the time
	/// the client's input reaches the server, and every reconcile rolls the platform back to the server's state and replays it in
	/// lockstep with the rider, so a replayed ground probe meets the deck where it actually stood on that tick.
	/// </para>
	/// <para>
	/// The model before issue #228 (each client stepping the platform itself from a one-shot spawn payload, never rolled back) had
	/// neither property: the client copy was seeded BEHIND the server and dead-reckoned open-loop for the rest of the session, so a
	/// reconcile replay probed a deck up to a round trip downstream of where the rider stood. Riders sank through moving decks,
	/// worst at high ping, worst near the edges.
	/// </para>
	/// </remarks>
	public class KCCPlatform : NucleusBehaviour<KCCPlatformComponent>, ISceneObject, IAfterParallelStep
	{
		/// <summary>
		/// Movement speed of the platform in units per second.
		/// </summary>
		[SerializeField]
		private float moveRate = 4f;

		/// <summary>
		/// Index of the current goal the platform is moving toward.
		/// </summary>
		private byte goalIndex;

		/// <summary>
		/// Local-space offsets from the platform's initial position.
		/// Converted to world-space goals in Awake.
		/// </summary>
		[SerializeField]
		private List<Vector3> goalOffsets = new()
		{
			new Vector3(0f, 0f, 5f),
			new Vector3(0f, 0f, -5f),
		};

		/// <summary>
		/// Ordered list of world-space waypoints the platform cycles through.
		/// </summary>
		private List<Vector3> goals = new();

		/// <summary>
		/// Velocity of the platform during its most recently completed <see cref="Step"/>, in world
		/// units per second. Refreshed by every simulated tick — the live tick on both
		/// peers, and each replayed tick on a client — so it is the velocity of whatever tick the
		/// platform last simulated.
		/// </summary>
		public Vector3 LastCompletedTickVelocity { get; private set; }

		/// <summary>Ticks of platform velocity kept for riders replaying a reconcile.</summary>
		private const int VelocityHistoryLength = 64;

		/// <summary>Per-tick velocity ring, indexed by <c>tick % VelocityHistoryLength</c>.</summary>
		private readonly Vector3[] velocityHistory = new Vector3[VelocityHistoryLength];

		/// <summary>The tick each <see cref="velocityHistory"/> slot holds, to detect a stale slot.</summary>
		private readonly uint[] velocityHistoryTicks = new uint[VelocityHistoryLength];

		/// <summary>
		/// The velocity this platform produced on a specific tick, in the CLIENT tick domain.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A rider simulating tick T cannot know whether this platform has already stepped T or
		/// is still on T-1 when it asks for
		/// <see cref="LastCompletedTickVelocity"/>. The ring answers by tick instead, and is filled
		/// wherever the platform runs a tick on a client: from <see cref="OnEarlyFixedUpdate"/> keyed
		/// by <see cref="StepDelta.Tick"/>, the client's own tick live and the replayed tick during a
		/// replay — the same counter a rider's input carries.
		/// </para>
		/// <para>
		/// The server fills it too, keyed by ITS local tick, but must not consult it with a rider's
		/// input tick: that tick is the owning client's unsynchronised counter, so the lookup is an
		/// arbitrary hit or a miss. The server never replays, and reads the live value instead.
		/// </para>
		/// </remarks>
		/// <param name="tick">The tick to look up.</param>
		/// <param name="velocity">The velocity produced on that tick, when still held.</param>
		/// <returns>True when the tick is still in the ring.</returns>
		public bool TryGetVelocityForTick(uint tick, out Vector3 velocity)
		{
			int slot = (int)(tick % VelocityHistoryLength);
			if (velocityHistoryTicks[slot] == tick)
			{
				velocity = velocityHistory[slot];
				return true;
			}
			velocity = Vector3.zero;
			return false;
		}

		/// <summary>Records the velocity produced on <paramref name="tick"/>.</summary>
		private void RecordTickVelocity(uint tick, Vector3 velocity)
		{
			int slot = (int)(tick % VelocityHistoryLength);
			velocityHistoryTicks[slot] = tick;
			velocityHistory[slot] = velocity;
		}

		/// <summary>
		/// The contact sensor used to detect player entry and exit on the platform: solid contacts.
		/// </summary>
		/// <remarks>
		/// Its contact layers must include the Player layer, and its solid contact margin must reach a rider standing on the deck
		/// (the motor keeps a small gap above the ground). The sensor's layers cannot be changed at run time, so
		/// <see cref="OnValidate"/> adds the Player layer while the platform is authored; the margin is left as authored.
		/// </remarks>
		[SerializeField]
		private PredictedContactSensor platformCollider;

		/// <inheritdoc/>
		public long ID { get; set; }

		/// <inheritdoc/>
		public GameObject GameObject { get; private set; }

		/// <summary>
		/// Initializes world-space goals from local offsets, subscribes to platform collider events, and registers with SceneObject.
		/// </summary>
		/// <remarks>
		/// The platform declares a system of its own (<see cref="SystemLink.Self"/>, chosen before the base <c>Awake</c> so every
		/// peer chooses alike). <c>base.Awake</c> runs last, so the hooks find the goals built.
		/// </remarks>
		protected override void Awake()
		{
			TrySetSystemLink(SystemLink.Self);

			GameObject = gameObject;

			Vector3 position = transform.position;
			goals.Clear();
			for (int i = 0; i < goalOffsets.Count; i++)
			{
				goals.Add(position + goalOffsets[i]);
			}

			if (platformCollider == null)
			{
				platformCollider = GetComponent<PredictedContactSensor>();
			}
			if (platformCollider != null)
			{
				// A collision sensor: the deck's solid colliders against the riders'.
				platformCollider.ContactKind = ContactKind.Solid;
				platformCollider.ContactEntered += PlatformCollider_OnEnter;
				platformCollider.ContactExited += PlatformCollider_OnExit;

				/* The rider-detection volume MUST see characters. Characters live on the Player layer
				 * (BaseCharacter.Awake moves them there), and a sensor whose contact layers omit that bit
				 * detects nobody: SetPlatform never fires, SetPlatformVelocity stays zero, and a rider
				 * stands still while the deck slides out from under them (reported live: the shipped
				 * platform's volume was authored Default-only). The sensor offers no way to change its
				 * layers at run time, so the guarantee is made while authoring (OnValidate). */
			}

#if UNITY_SERVER
			SceneObject.Register(this);
#endif

			base.Awake();
		}

#if UNITY_EDITOR
		/// <summary>
		/// Editor: keeps the rider sensor able to see riders. Contact
		/// layers that leave out the Player layer get it added; layers left at Nothing get the Player layer added when this
		/// object's own layer does not collide with it (Nothing means the layers this object's layer collides with).
		/// </summary>
		/// <remarks>Written through the sensor's serialized property, as the world design tools author region sensors.</remarks>
		private void OnValidate()
		{
			PredictedContactSensor sensor = platformCollider != null ? platformCollider : GetComponent<PredictedContactSensor>();
			int playerLayer = LayerMask.NameToLayer("Player");
			if (sensor == null || playerLayer < 0)
			{
				return;
			}
			UnityEditor.SerializedObject serialized = new UnityEditor.SerializedObject(sensor);
			UnityEditor.SerializedProperty layers = serialized.FindProperty("_contactLayers");
			if (layers == null)
			{
				return;
			}
			int mask = layers.intValue;
			int playerBit = 1 << playerLayer;
			bool seesPlayer = mask != 0
				? (mask & playerBit) != 0
				: !Physics.GetIgnoreLayerCollision(gameObject.layer, playerLayer);
			if (seesPlayer)
			{
				return;
			}
			layers.intValue = mask | playerBit;
			serialized.ApplyModifiedPropertiesWithoutUndo();
			UnityEditor.EditorUtility.SetDirty(sensor);
			Log.Warning("KCCPlatform", $"'{name}' rider sensor did not see the Player layer; the Player layer was added to its contact layers.");
		}
#endif

		/// <summary>
		/// Unsubscribes from platform collider events and unregisters from SceneObject.
		/// </summary>
		protected override void OnDestroy()
		{
			base.OnDestroy();
			if (platformCollider != null)
			{
				platformCollider.ContactEntered -= PlatformCollider_OnEnter;
				platformCollider.ContactExited -= PlatformCollider_OnExit;
			}
			SceneObject.Unregister(this);
		}

		/// <summary>
		/// Called when a collider's contact with the platform begins. Sets this platform on the player.
		/// </summary>
		/// <remarks>
		/// Every raise is taken, repeats and corrections included: setting the platform again is harmless.
		/// </remarks>
		/// <param name="contactEventArgs">The collider, the tick its contact began on, and how the raise relates to earlier ones.</param>
		private void PlatformCollider_OnEnter(ContactEventArgs<Collider> contactEventArgs)
		{
			Collider other = contactEventArgs.Other;
			if (other.TryGetComponent(out KCCPlayer player))
			{
				player.SetPlatform(this);
				Log.Debug("KCCPlatform", $"'{name}' picked up rider '{other.name}'.");
				return;
			}

			/* Something entered the rider volume that is not a rider. Worth saying: a character
			 * whose collider sits on a child object resolves no KCCPlayer here, and the failure is
			 * completely silent -- the deck slides away and the rider stands still, which is the
			 * same symptom as the volume not seeing the Player layer at all. */
			Log.Debug("KCCPlatform",
				$"'{name}' rider volume entered by '{other.name}' on layer {other.gameObject.layer}, " +
				"which carries no KCCPlayer.");
		}

		/// <summary>
		/// Called when a collider's contact with the platform ends. Clears the platform from the player.
		/// </summary>
		/// <param name="contactEventArgs">The collider (possibly destroyed since), the tick its contact ended on, and how the raise relates to earlier ones.</param>
		private void PlatformCollider_OnExit(ContactEventArgs<Collider> contactEventArgs)
		{
			Collider other = contactEventArgs.Other;
			if (other != null && other.TryGetComponent(out KCCPlayer player))
			{
				player.SetPlatform(null);
				Log.Debug("KCCPlatform", $"'{name}' dropped rider '{other.name}'.");
			}
		}

		/// <summary>
		/// Every client that observes this platform predicts it (<see cref="NetworkSystem.ObserverPredictionEnabled"/>, cleared
		/// when the system returns to its pool, so set on every link), and follows its component for the spawn's values.
		/// </summary>
		/// <remarks>
		/// A platform spawned while this client is here links with its values already applied, so they are read at once. A
		/// platform placed in the scene links on a client before the server's spawn reaches it, unstarted, and is read when the
		/// spawn applies its values (<see cref="OnComponentMembersChanged"/>).
		/// </remarks>
		protected override void OnSystemLinked()
		{
			base.NetworkSystem.ObserverPredictionEnabled = true;
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server) && base.NetworkSystem.IsStarted)
			{
				ReadPayload();
			}
		}

		/// <summary>Stops following the component and resets the platform for its next life.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
			ResetState(base.IsStarted(NetworkRole.Server));
		}

		/// <summary>
		/// Server: registers the platform in the scene object registry, which assigns its ID, and writes its spawn state.
		/// </summary>
		/// <remarks>
		/// Registered here as well as in <c>Awake</c>, whose registration only a server build makes: a scene server run from the
		/// editor would otherwise keep ID 0 and send it to every client (the gate <c>Interactable.OnStartServer</c> describes).
		/// Registering again keeps the ID.
		/// </remarks>
		protected override void OnServerStarted()
		{
			SceneObject.Register(this);
			WritePayload();
		}

		/// <summary>
		/// A client takes the spawn's values (<see cref="ulong.MaxValue"/>, read from the wire). Nothing else is taken here: from
		/// then on the client predicts the platform, and the server's values reach it through the reconcile.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || memberFlags != ulong.MaxValue || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			ReadPayload();
		}

		/// <summary>
		/// Client: reads the platform's spawn state from <see cref="KCCPlatformComponent"/>: its ID (registering it as a scene
		/// object), its position and its goal.
		/// </summary>
		/// <remarks>
		/// A SEED, not a sync. A client arriving mid-cycle would otherwise draw the platform at its
		/// authored pose for the tick or two before its first reconcile lands; the reconcile is what
		/// places it, and every reconcile after that keeps it placed. The catch-up that used to
		/// live here (fast-forwarding the snapshot by its transit) is gone with the reason it
		/// existed — the spawn state is no longer the only word the client ever hears about this
		/// platform.
		/// </remarks>
		private void ReadPayload()
		{
			KCCPlatformComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			ID = component.ID.Value;
			transform.position = component.Position.Value;

			byte readGoalIndex = component.GoalIndex.Value;
			/* A goal index the local goal list cannot address means the scene asset and the server
			 * disagree about this platform's route. Restarting the cycle is wrong by at most one
			 * leg; indexing past the end throws inside the step on the very next tick. */
			goalIndex = readGoalIndex < goals.Count ? readGoalIndex : (byte)0;

			SceneObject.Register(this, true);
		}

		/// <summary>Server: writes the platform's spawn state to <see cref="KCCPlatformComponent"/>: its ID, position and goal.</summary>
		private void WritePayload()
		{
			KCCPlatformComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			component.ID.Value = ID;
			component.Position.Value = transform.position;
			component.GoalIndex.Value = goalIndex;
		}

		/// <summary>
		/// Advances the platform toward its current goal by one tick step, on every peer that simulates it: the server once a
		/// tick, and an observing client on each of its own ticks and again for every tick a reconcile replays.
		/// </summary>
		/// <remarks>
		/// Identical on every peer. A client steps on its own ticks, which run ahead of the server's by its ping, so its
		/// platform is ahead of the server's rather than behind it. A peer that does not simulate the platform
		/// (<see cref="SimulationType.None"/>) leaves it where it stands.
		/// </remarks>
		protected override void OnEarlyFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)
		{
			if (simulationContext.Type == SimulationType.None)
			{
				return;
			}
			if (NetworkLanes.InParallelStep)
			{
				// Read beside other lanes, where nothing in the scene may move.
				heldStep = (stepDelta, simulationContext, false);
				NetworkLanes.AfterParallel(this);
				return;
			}
			Step((float)base.CoreManager.NetworkLoopManager.TickDelta());

			// Keyed by the tick that just ran (the replayed tick during a replay), so a rider simulating that tick can ask for the same value.
			RecordTickVelocity(stepDelta.Tick, LastCompletedTickVelocity);
		}

		/// <summary>The step held for the main thread by <see cref="OnEarlyFixedUpdate"/> or <see cref="OnLateFixedUpdate"/>.</summary>
		private (StepDelta Delta, SimulationContext Context, bool IsEnd) heldStep;

		/// <inheritdoc/>
		void IAfterParallelStep.AfterParallelStep()
		{
			if (NetworkSystem is null)
			{
				return;
			}
			if (heldStep.IsEnd)
			{
				OnLateFixedUpdate(heldStep.Delta, heldStep.Context);
			}
			else
			{
				OnEarlyFixedUpdate(heldStep.Delta, heldStep.Context);
			}
		}

		/// <summary>Records the tick's result (<see cref="CreateReconcile"/>), on every peer that simulated it.</summary>
		protected override void OnLateFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)
		{
			if (simulationContext.Type == SimulationType.None)
			{
				return;
			}
			if (NetworkLanes.InParallelStep)
			{
				heldStep = (stepDelta, simulationContext, true);
				NetworkLanes.AfterParallel(this);
				return;
			}
			CreateReconcile();
		}

		/// <summary>
		/// Writes the platform's state after the tick to its Validate members: the server's values, and a client's prediction of
		/// them for the same tick, which Nucleus compares.
		/// </summary>
		private void CreateReconcile()
		{
			KCCPlatformComponent component = base.Component;
			component.Position.Value = transform.position;
			component.GoalIndex.Value = goalIndex;
		}

		/// <summary>A reconcile restored the server's values: the platform stands where the server had it before the replay.</summary>
		protected override void OnReplayStarting(ReplayReport replayReport)
		{
			if (base.IsPredicting)
			{
				PerformReconcile();
			}
		}

		/// <summary>A late input made the replay start from this client's own history: the server's values replaced it, so stand at them again.</summary>
		protected override void OnServerValuesRestored(ReplayReport replayReport)
		{
			if (base.IsPredicting)
			{
				PerformReconcile();
			}
		}

		/// <summary>
		/// One deterministic tick of platform movement: <c>MoveTowards</c> the current goal by
		/// <paramref name="delta"/> × <c>moveRate</c>, snap onto the goal on arrival and advance
		/// the goal index. Pure in (position, goalIndex, delta), which is what lets a reconcile
		/// replay reproduce the server's walk exactly, corners included.
		/// </summary>
		/// <param name="delta">Fixed tick step in seconds.</param>
		internal void Step(float delta)
		{
			if (goals.Count == 0)
			{
				return;
			}

			Vector3 from = transform.position;
			Vector3 goal = goals[goalIndex];
			Vector3 next = Vector3.MoveTowards(from, goal, delta * moveRate);

			transform.position = next;

			// Capture the velocity this tick produced. Players read this in their own
			// step so they inherit a consistent velocity regardless of cross-
			// system tick ordering. delta is guarded against zero in pathological
			// configurations (tick rate misconfiguration).
			LastCompletedTickVelocity = delta > 0f ? (next - from) / delta : Vector3.zero;

			float sqrDistance = (next - goal).sqrMagnitude;
			if (sqrDistance < 0.0001f)
			{
				transform.position = goal;
				goalIndex++;
				if (goalIndex >= goals.Count)
				{
					goalIndex = 0;
				}
			}
		}

		/// <summary>
		/// Restores the platform to the authoritative state for reconcile replay, from <see cref="KCCPlatformComponent"/>.
		/// </summary>
		/// <remarks>
		/// Runs on every observing client whenever a reconcile replays, because it predicts the platform: this is
		/// the rollback that stands the deck where the server had it before the rider's replay
		/// probes it. <c>LastCompletedTickVelocity</c> is intentionally not reconciled — the first
		/// replayed Step refreshes it.
		/// </remarks>
		private void PerformReconcile()
		{
			KCCPlatformComponent component = base.Component;
			transform.position = component.Position.Value;
			goalIndex = component.GoalIndex.Value;
		}

		/// <summary>Resets the platform for its next life; runs as its system unlinks (a despawn, or the scene closing).</summary>
		/// <param name="asServer">True when this life ran on the server.</param>
		public void ResetState(bool asServer)
		{
			// Clear cached per-tick state so a despawn/respawn cycle does not leak velocity
			// from the previous spawn into the next one (which could otherwise launch the
			// first rider that steps on the freshly-respawned platform).
			LastCompletedTickVelocity = Vector3.zero;
			goalIndex = 0;
		}
	}
}
