using System;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Connection;
using FishNet.Managing.Timing;
using FishNet.Serializing;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishMMO.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Unified prediction controller that replaces per-subsystem [Replicate]/[Reconcile].
	/// Discovers all <see cref="IPredictableController"/> components on the same GameObject,
	/// sorts them by <see cref="IPredictableController.Order"/>, and drives them through
	/// a single FishNet Prediction V2 pipeline. This avoids the issues caused by having
	/// multiple predicted NetworkBehaviours on the same NetworkObject.
	/// </summary>
	/// <remarks>
	/// <b>Dynamic components:</b> The sorted <see cref="IPredictableController"/> array
	/// is built in <c>Awake</c> and once more at the object's first network start, after every
	/// Awake on the object, so a module's controller added as a <see cref="CharacterPart"/> by
	/// <c>BaseCharacter.Awake</c> takes part (the Items module's equipment). Components added
	/// later than that do not participate in the prediction pipeline.
	/// </remarks>
	public partial class CharacterPredictionController : NetworkBehaviour, IServerStepStaged, IServerStepWaker, IPlayerStepped
	{
		/// <summary>
		/// Snapshot of the current LocalTick (TimeManager.LocalTick) captured at the start of the
		/// <see cref="TimeManager_OnTick"/> pipeline. This is the raw local authoritative tick
		/// observed at the TimeManager level — it is NOT a replicate-domain tick.
		/// Consumers that require a replicate-domain tick must translate this value via the
		/// appropriate controller helpers (e.g., <c>ResolveAuthoritativeTick</c> on target controllers).
		/// Used by external consumers (e.g., <see cref="AbilityObject"/>) to avoid subscription-order drift
		/// between tick callbacks.
		/// </summary>
		public uint CurrentLocalTickSnapshot
		{
			get => IsNapping ? LiveTick : currentLocalTickSnapshot;
			private set => currentLocalTickSnapshot = value;
		}
		private uint currentLocalTickSnapshot = TimeManager.UNSET_TICK;

		/// <summary>
		/// Snapshot of the replicate input tick captured at the start of the current
		/// <see cref="Replicate"/> pass. Controllers that receive callbacks before their
		/// own ordered <c>OnReplicate</c> has run can use this as the current
		/// replicate-domain reference instead of projecting elapsed raw <c>LocalTick</c>
		/// time into prediction state.
		/// </summary>
		public uint CurrentReplicateTickSnapshot { get; private set; } = TimeManager.UNSET_TICK;

		/// <summary>
		/// Best available replicate-domain tick for the upcoming <see cref="Replicate"/>
		/// pass, captured during <see cref="TimeManager.OnPreTick"/> before arbitrary
		/// <see cref="TimeManager.OnTick"/> subscribers can run. This closes the window
		/// where ability objects or region callbacks execute before this controller's
		/// own <see cref="TimeManager_OnTick"/> subscription and would otherwise observe
		/// the previous tick's <see cref="CurrentReplicateTickSnapshot"/>.
		/// </summary>
		/// <remarks>A napping NPC (<see cref="ServerStepSchedule"/>) answers the live tick: it is the tick its next step
		/// would run, exactly what its pre-tick would have published, so a buff landing on it is stamped as it would be on
		/// an awake one.</remarks>
		public uint PendingReplicateTickSnapshot
		{
			get => IsNapping ? LiveTick : pendingReplicateTickSnapshot;
			private set => pendingReplicateTickSnapshot = value;
		}
		private uint pendingReplicateTickSnapshot = TimeManager.UNSET_TICK;

		/// <summary>The server's tick now, or unset without a TimeManager.</summary>
		private uint LiveTick => base.TimeManager != null ? base.TimeManager.LocalTick : TimeManager.UNSET_TICK;

		/// <summary>
		/// The view offset carried by the most recent replicate input — how many ticks behind
		/// server-present the owning client was rendering its peers.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Read by <see cref="LagCompensationTick"/> to decide how far to rewind a hit query. Cached
		/// from the replicate rather than read off a live controller for the usual reason: the value
		/// has to be the one that belongs to the tick being simulated, including during a replay.
		/// Zero for a server-driven character, which compensates nothing.
		/// </para>
		/// <para>
		/// <b>Latched from real input only</b> — see <see cref="CaptureViewOffset"/>. This is not the
		/// value from the most recent <i>invocation</i> of the replicate body, because plenty of those
		/// carry no input at all.
		/// </para>
		/// </remarks>
		public byte CurrentViewOffsetTicks { get; private set; }

		/// <summary>
		/// The sub-tick remainder of <see cref="CurrentViewOffsetTicks"/>, in 1/256ths of a tick.
		/// </summary>
		public byte CurrentViewOffsetFraction { get; private set; }

		/// <summary>The latched input's own tick (the owner's tick domain), which the exact view tick is an offset from.</summary>
		public uint CurrentViewInputTick { get; private set; }

		/// <summary>The latched exact view tick offset (CharacterReplicateData.ViewTickOffset).</summary>
		public ushort CurrentViewTickOffset { get; private set; }

		/// <summary>The latched exact view tick fraction; 0 when the client sent none (CharacterReplicateData.ViewTickFraction).</summary>
		public byte CurrentViewTickFraction { get; private set; }

		/// <summary>Recent exact view claims by input tick (server), so an ability step can rewind to the view of its own input.</summary>
		private readonly (uint InputTick, ushort Offset, byte Fraction)[] viewClaims = new (uint, ushort, byte)[ViewClaimRing];
		private const uint ViewClaimRing = 128;

		/// <summary>The exact view claim the caster sent with input <paramref name="inputTick"/>, when it is still held.</summary>
		public bool TryGetViewClaim(uint inputTick, out ushort offset, out byte fraction)
		{
			(uint InputTick, ushort Offset, byte Fraction) claim = viewClaims[inputTick % ViewClaimRing];
			if (claim.InputTick == inputTick && claim.Fraction != 0)
			{
				offset = claim.Offset;
				fraction = claim.Fraction;
				return true;
			}
			offset = 0;
			fraction = 0;
			return false;
		}

		/// <summary>
		/// Cached array of <see cref="IPredictableController"/> components, sorted by <see cref="IPredictableController.Order"/>.
		/// Built once in Awake; dynamic additions after Awake will not participate.
		/// </summary>
		private IPredictableController[] controllers = Array.Empty<IPredictableController>();

		/// <summary>
		/// True when this character's replicate input is produced by a server-side brain rather
		/// than by a remote client — that is, when the character is an <see cref="NPC"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Ownership alone cannot answer "who writes this character's input?". A monster is
		/// server-owned and has no owning connection, while a pet is owned by the connection of
		/// the player that summoned it — yet both are driven entirely by a server-side brain.
		/// Gating input on <see cref="NetworkBehaviour.IsOwner"/> therefore left monsters with
		/// nobody producing input at all, and would let a pet owner's client produce input for a
		/// brain that does not run there.
		/// </para>
		/// <para>
		/// Decided by the character's TYPE, not by the presence of a brain component. The brain is
		/// attached by the server at spawn and never exists on a client, so a component check
		/// answers "no brain here" on every client — and on the owner of a pet that reads as "the
		/// owner writes this input", which is exactly the hijack this flag exists to prevent.
		/// </para>
		/// </remarks>
		private bool serverDrivenInput;


		/// <summary>
		/// True when this peer is the one responsible for producing this character's replicate
		/// input for the current tick. AI characters answer "the server"; everyone else answers
		/// "the owning client".
		/// </summary>
		public bool HasInputAuthority => serverDrivenInput ? base.IsServerStarted : base.IsOwner;

		/// <summary>
		/// Discovers all <see cref="IPredictableController"/> components on this GameObject,
		/// sorts them by <see cref="IPredictableController.Order"/>, and caches the sorted array.
		/// </summary>
		private void Awake()
		{
			DiscoverControllers();

			// An NPC — monster, townsperson or pet — is driven by the server's brain on every peer.
			serverDrivenInput = GetComponent<NPC>() != null;
			TryGetComponent(out simulatedCharacter);
			// Cast once: the player step is looked up twice per player per tick.
			linkedCharacter = simulatedCharacter as IEntityLinked;
		}

		/// <summary>True once the controllers were found again after every Awake on the object (see <see cref="OnStartNetwork"/>).</summary>
		private bool controllersSettled;

		/// <summary>Scratch list for <see cref="DiscoverControllers"/>; main thread only, emptied after each use.</summary>
		private static readonly List<IPredictableController> discoverBuffer = new List<IPredictableController>();

		/// <summary>Finds and sorts this object's <see cref="IPredictableController"/>s.</summary>
		/// <remarks>
		/// Sorted by <see cref="IPredictableController.Order"/>, then by type name, with ties kept in component order: a
		/// stable insertion sort over a shared buffer, so instantiating a pool of characters allocates only the final array
		/// (and none when the count is unchanged).
		/// </remarks>
		private void DiscoverControllers()
		{
			List<IPredictableController> list = discoverBuffer;
			list.Clear();
			GetComponents(list);
			for (int i = 1; i < list.Count; i++)
			{
				IPredictableController item = list[i];
				int j = i - 1;
				while (j >= 0 && CompareControllers(list[j], item) > 0)
				{
					list[j + 1] = list[j];
					j--;
				}
				list[j + 1] = item;
			}
			if (controllers.Length != list.Count)
			{
				controllers = list.Count == 0 ? Array.Empty<IPredictableController>() : new IPredictableController[list.Count];
			}
			list.CopyTo(controllers);
			list.Clear();
			resumeIndex = controllers.Length;
			if (staged.Length != controllers.Length)
			{
				staged = controllers.Length == 0 ? Array.Empty<IPlayerStateStaged>() : new IPlayerStateStaged[controllers.Length];
			}
			if (defers.Length != controllers.Length)
			{
				defers = controllers.Length == 0 ? Array.Empty<bool>() : new bool[controllers.Length];
			}
			// A fresh set per discovery: the handles bound below write it, and any bound before write one nothing reads.
			sleeps = new PlayerStateSleepSet(controllers.Length);
			int hooks = 0;
			for (int i = 0; i < controllers.Length; i++)
			{
				hooks += controllers[i].RunsServerTick ? 1 : 0;
			}
			if (serverTickControllers.Length != hooks)
			{
				serverTickControllers = hooks == 0 ? Array.Empty<IPredictableController>() : new IPredictableController[hooks];
			}
			for (int i = 0, hook = 0; i < controllers.Length; i++)
			{
				if (controllers[i].RunsServerTick)
				{
					serverTickControllers[hook++] = controllers[i];
				}
			}
			if (npcStaged.Length != controllers.Length)
			{
				npcStaged = controllers.Length == 0 ? Array.Empty<INpcStateStaged>() : new INpcStateStaged[controllers.Length];
			}
			npcStagedAny = false;
			for (int i = 0; i < controllers.Length; i++)
			{
				npcStaged[i] = controllers[i] as INpcStateStaged;
				npcStagedAny |= npcStaged[i] is not null;
			}
			deferMask = 0u;
			for (int i = 0; i < controllers.Length; i++)
			{
				staged[i] = controllers[i] as IPlayerStateStaged;
				defers[i] = controllers[i] is IDeferredMotorStep;
				if (defers[i] && i < PlayerStateSleepSet.MaxControllers)
				{
					deferMask |= 1u << i;
				}
				staged[i]?.BindWake(new PlayerStateWake(sleeps, i));
			}
			for (int i = 0; i < controllers.Length; i++)
			{
				if (controllers[i].Order >= PlayerStepRules.ResumeOrder)
				{
					resumeIndex = i;
					break;
				}
			}
		}

		/// <summary>The first controller that runs after the player-state stage (<see cref="PlayerStepRules.ResumeOrder"/>).</summary>
		private int resumeIndex;

		/// <summary>Each controller as an <see cref="IPlayerStateStaged"/>, or null; same order as <see cref="controllers"/>.</summary>
		private IPlayerStateStaged[] staged = Array.Empty<IPlayerStateStaged>();

		/// <summary>True while the held tick being finished is a batched step (<see cref="NoteBatchedStep"/>).</summary>
		private bool stepBatched;

		/// <summary>
		/// The controllers' sleeps on a batched step (<see cref="PlayerStateWake"/>), in the order of <see cref="controllers"/>;
		/// written by the controllers through their handles.
		/// </summary>
		private PlayerStateSleepSet sleeps = new PlayerStateSleepSet(0);

		/// <summary>The controllers with once-a-tick server work (<see cref="IPredictableController.RunsServerTick"/>), in order.</summary>
		private IPredictableController[] serverTickControllers = Array.Empty<IPredictableController>();

		/// <summary>Batched player steps since the process started, and how many of them called each controller, by its place in the order.</summary>
		public static long BatchedSteps;
		/// <inheritdoc cref="BatchedSteps"/>
		public static readonly long[] BatchedCalls = new long[PlayerStateSleepSet.MaxControllers];
		/// <summary>What <see cref="BatchedCalls"/> counts: the controllers of the player last stepped, in order.</summary>
		public static IReadOnlyList<IPredictableController> BatchedControllers = Array.Empty<IPredictableController>();

		/// <summary>True for the controller that may hold its motor back (<see cref="MotorStepBatch"/>); only it is asked.</summary>
		private bool[] defers = Array.Empty<bool>();

		/// <summary>
		/// <see cref="defers"/> as bits, for the first <see cref="PlayerStateSleepSet.MaxControllers"/> controllers: read every tick
		/// from a field of this object rather than from a second array the replicate would otherwise load only for this.
		/// </summary>
		private uint deferMask;

		/// <summary>Each controller as an <see cref="INpcStateStaged"/>, or null (an NPC's step around the NPC-state stage).</summary>
		private INpcStateStaged[] npcStaged = Array.Empty<INpcStateStaged>();
		/// <summary>True when any controller opts into the NPC-state stage.</summary>
		private bool npcStagedAny;
		/// <summary>An NPC step stopped at the NPC-state stage: its second half is pending, with this input and tick.</summary>
		private bool npcResumePending;
		private CharacterReplicateData npcResumeInput;
		private uint npcResumeTick;

		/// <summary>The order controllers run in: <see cref="IPredictableController.Order"/>, then type name.</summary>
		internal static int CompareControllers(IPredictableController a, IPredictableController b)
		{
			int byOrder = a.Order.CompareTo(b.Order);
			return byOrder != 0 ? byOrder : Comparer<string>.Default.Compare(a.GetType().FullName, b.GetType().FullName);
		}

		/// <summary>
		/// Subscribes to <see cref="TimeManager.OnPreTick"/> and <see cref="TimeManager.OnTick"/> events
		/// and validates that state forwarding is enabled for observer prediction.
		/// </summary>
		public override void OnStartNetwork()
		{
			base.OnStartNetwork();

			/* Once more, now that every Awake on the object has run: a module's predicted controller is a CharacterPart that
			 * BaseCharacter.Awake adds (the Items module's equipment), and the two Awakes run in no fixed order, so the first
			 * look could miss it. Once per object; a pooled object keeps its components. */
			if (!controllersSettled)
			{
				DiscoverControllers();
				controllersSettled = true;
			}

			/* State forwarding off is the INTENDED configuration for playable characters, not a
			 * misconfiguration. It used to warn here that "predicted observers will desync", which
			 * was true of the old design: observers ran the predicted state machine from the
			 * owner's relayed input, so cutting the relay left them simulating nothing.
			 *
			 * Observers no longer predict their peers. Position arrives via NetworkTransform,
			 * resources via CharacterResourcesBroadcast, buffs via CharacterBuffsBroadcast,
			 * equipment via its own broadcasts, and ability casts via AbilityActivatedBroadcast. The owner
			 * still predicts itself and still receives every reconcile — Server_SendReconcileRpc
			 * writes to the owner in both modes.
			 *
			 * What genuinely breaks is forwarding off with nothing to replicate position, so that
			 * is what is checked now. Without it a character simulates correctly for its owner and
			 * stands still for everyone else, while server-resolved damage keeps landing — a
			 * failure that presents as a content bug rather than a networking one. */
			if (base.NetworkObject != null &&
				!base.NetworkObject.EnableStateForwarding &&
				GetComponent<FishNet.Component.Transforming.NetworkTransform>() == null)
			{
				FishMMO.Logging.Log.Warning(
					"CharacterPredictionController",
					$"'{base.NetworkObject.name}' has state forwarding disabled but no NetworkTransform. " +
					"Observers will receive no position updates for it at all: it will appear frozen " +
					"while still taking and dealing damage. Add a NetworkTransform and assign it to " +
					"the NetworkObject's Prediction settings.");
			}

			/* An NPC builds no reconcile (see SimulateOnServer), so its observers must take its state from the broadcasts:
			 * forwarding off, whatever its prefab says. Both peers decide it from the character's type, so they agree. */
			if (serverDrivenInput && base.NetworkObject != null && base.NetworkObject.EnableStateForwarding)
			{
				base.NetworkObject.SetStateForwarding(false);
			}

			ApplyObserverTransportMode();

			/* An AI character must be ownerless so the server is FishNet's controller for it.
			 * Replicate_Authoritative only accepts server-produced input when the object has no
			 * owner; hand an AI character to a client connection and the server's decisions are
			 * discarded while that client — which does not run the brain — is expected to supply
			 * the input, so the NPC can never act. This is silent at runtime, hence the warning. */
			if (serverDrivenInput && base.IsServerStarted && base.Owner.IsValid)
			{
				FishMMO.Logging.Log.Warning(
					"CharacterPredictionController",
					$"AI character '{gameObject.name}' was spawned with an owning connection " +
					$"(clientId {base.Owner.ClientId}). Server-side AI input will be ignored and the " +
					"character will never act. Spawn AI characters without an owner.");
			}

			/* An NPC on the server steps from the shared schedule, which lets it sleep out of the tick until its controllers
			 * next have work; everything else keeps its own subscriptions. */
			if (serverDrivenInput && base.IsServerStarted)
			{
				stepSchedule = ServerStepSchedule.For(base.TimeManager);
			}
			if (stepSchedule != null)
			{
				napPhase = base.NetworkObject != null ? base.NetworkObject.ObjectId : 0;
				nextServerStepDue = ServerStepDue.Now;
				hasLastControllersTick = false;
				BindTimedControllers(this);
				stepSchedule.Add(this);
			}
			// A player on the server steps from the players' schedule (one loop for all of them); a client keeps its own.
			else if (base.IsServerStarted && base.TimeManager != null)
			{
				playerSchedule = PlayerTickSchedule.For(base.TimeManager);
				playerSchedule.Add(this);
			}
			else if (base.TimeManager != null)
			{
				base.TimeManager.OnPreTick += TimeManager_OnPreTick;
				base.TimeManager.OnTick += TimeManager_OnTick;
			}
		}

		/// <summary>The players' schedule this character steps from on the server; null for an NPC and on a client.</summary>
		private PlayerTickSchedule playerSchedule;

		int IPlayerStepped.PlayerScheduleIndex { get; set; } = PlayerTickSchedule.Unscheduled;

		/// <summary>The scene it stands in, read from the engine once in a while (<see cref="NetworkObject.SceneThisTick"/>).</summary>
		UnityEngine.SceneManagement.Scene IPlayerStepped.StepScene
		{
			get
			{
				NetworkObject networkObject = base.NetworkObject;
				return networkObject is not null ? networkObject.SceneThisTick : gameObject.scene;
			}
		}

		/// <summary>
		/// Server, during the players' tick: true from the moment this player's controllers have run up to the player-state
		/// stage until the rest of them run. What a per-copy pass asks of each of its players (<see cref="PlayerCopyPasses"/>);
		/// false for one whose whole tick ran at once.
		/// </summary>
		public bool IsTickHeld => resumePending;

		/// <summary>The input the held tick's remaining controllers run with; only while <see cref="IsTickHeld"/>.</summary>
		public ref readonly CharacterReplicateData HeldInput => ref deferredInput;

		/// <summary>The replicate state the held tick runs with; only while <see cref="IsTickHeld"/>.</summary>
		public ReplicateState HeldState => deferredState;

		/// <summary>The players' schedule's pre-tick for this character.</summary>
		void IPlayerStepped.ScheduledPreTick() => TimeManager_OnPreTick();

		/// <summary>The players' schedule's tick for this character (the schedule times the whole loop).</summary>
		void IPlayerStepped.ScheduledTick() => TickCharacter();

		/// <summary>
		/// The players' schedule's finishing pass: a tick whose motor was held back for the batch finishes its motor and runs
		/// its controllers up to the player-state stage; <see cref="IPlayerStepped.ScheduledTickResume"/> runs the rest.
		/// </summary>
		void IPlayerStepped.ScheduledTickFinish() => FinishHeldTick();

		/// <summary>The finishing pass of a held tick (<see cref="IPlayerStepped.ScheduledTickFinish"/>); nothing when none is held.</summary>
		private void FinishHeldTick()
		{
			if (deferredController < 0)
			{
				return;
			}
			int index = deferredController;
			deferredController = -1;
			try
			{
				heldMotor.FinishDeferredMotor();
			}
			catch (Exception ex)
			{
				ReportReplicateFailure(controllers[index], ex);
			}
			int from = index + 1;
			int until = Math.Max(from, resumeIndex);
			// Marked before any controller after the motor runs, so each can hand its state to the stage.
			stepBatched = NoteBatchedStep(deferredInput.GetTick(), deferredState);
			RunHeldControllers(from, until);
			resumeFrom = until;
			resumePending = true;
			if (HoldReconciles)
			{
				TakeReconcileGate();
			}
		}

		/// <summary>After the player-state stage: the rest of the held tick's controllers, then its reconcile.</summary>
		void IPlayerStepped.ScheduledTickResume() => ResumeHeldTick();

		/// <summary>The second half of a held tick (<see cref="IPlayerStepped.ScheduledTickResume"/>); nothing when none is pending.</summary>
		private void ResumeHeldTick()
		{
			if (!resumePending)
			{
				return;
			}
			resumePending = false;
			RunHeldControllers(resumeFrom, controllers.Length);
			stepBatched = false;
			ClearBatchedStep();
			PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
			if (reconcileGate.Taken)
			{
				BuildHeldReconcile();
				return;
			}
			CreateReconcile();
		}

		/// <summary>The reconcile this tick built and held, judged and written (<see cref="HoldReconciles"/>); nothing without one.</summary>
		void IPlayerStepped.ScheduledTickSend() => SendHeldReconcile();

		/// <summary>True between the two halves of a held tick (<see cref="IPlayerStepped.ScheduledTickFinish"/>, then Resume).</summary>
		private bool resumePending;
		/// <summary>Where the second half starts; it runs with the held replicate (<see cref="deferredInput"/>), as the first does.</summary>
		private int resumeFrom;

		/// <summary>
		/// Records this held tick on the character's <see cref="PlayerStep"/> for the player-state stage's systems: batched
		/// only on a dedicated server's live step (no local player here to announce changes to; never a replay).
		/// </summary>
		/// <returns>True when the step is batched.</returns>
		private bool NoteBatchedStep(uint tick, ReplicateState state)
		{
			if (!TryGetPlayerStep(out ComponentStore<PlayerStep> store, out int index))
			{
				return false;
			}
			RememberPlayerStep(store, index);
			ref PlayerStep step = ref store.At(index);
			step.ServerTick = base.TimeManager.Tick;
			step.Tick = tick;
			step.State = (int)state;
			step.Created = state.ContainsCreated() ? (byte)1 : (byte)0;
			step.Batched = !base.IsClientStarted && !state.ContainsReplayed() ? (byte)1 : (byte)0;
			if (step.Batched != 0)
			{
				step.LastBatchedTick = tick;
				step.HasBatchedTick = 1;
				BatchedSteps++;
				BatchedControllers = controllers;
			}
			return step.Batched != 0;
		}

		/// <summary>Ends the step's batched mark once the tick is finished, so nothing later reads it as current.</summary>
		private void ClearBatchedStep()
		{
			// The step found when it was marked, while the store has not changed shape since (PlayerWalk.Rows).
			if (TryRememberedPlayerStep(out ComponentStore<PlayerStep> remembered, out int at))
			{
				remembered.At(at).Batched = 0;
				return;
			}
			if (TryGetPlayerStep(out ComponentStore<PlayerStep> store, out int index))
			{
				store.At(index).Batched = 0;
			}
		}

		/// <summary>This character's <see cref="PlayerStep"/>, when its Core entity has one.</summary>
		private bool TryGetPlayerStep(out ComponentStore<PlayerStep> store, out int index)
		{
			IEntityLinked linked = linkedCharacter;
			EntityLink link = linked is not null ? linked.CoreLink : EntityLink.None;
			if (link.IsValid)
			{
				store = link.World.Store<PlayerStep>();
				return store.TryGetIndex(link.Entity, out index);
			}
			store = null;
			index = -1;
			return false;
		}

		/// <summary>The controller whose motor step is held back (<see cref="MotorStepBatch"/>), or -1.</summary>
		private int deferredController = -1;
		/// <summary>
		/// That controller as the held step, taken when it holds (while it is at hand) so the finish needs no type test; only
		/// read while <see cref="deferredController"/> is set.
		/// </summary>
		private IDeferredMotorStep heldMotor;
		/// <summary>The replicate the held controllers finish with. Plain values: left as it is once used, and replaced by the next.</summary>
		private CharacterReplicateData deferredInput;
		private ReplicateState deferredState;
		private Channel deferredChannel;
		/// <summary>True while this tick's first input may still hold its motor back.</summary>
		private bool mayDeferMotor;

		/// <summary>
		/// Finishes a replicate cut at a held motor: the motor's controller finishes its movement (stepping first if the
		/// batch has not), then every controller after it runs with the same input, in order.
		/// </summary>
		private void FinishDeferredReplicate()
		{
			int index = deferredController;
			deferredController = -1;
			try
			{
				heldMotor.FinishDeferredMotor();
			}
			catch (Exception ex)
			{
				ReportReplicateFailure(controllers[index], ex);
			}
			RunControllers(index + 1, controllers.Length, ref deferredInput, deferredState, deferredChannel);
		}

		/// <summary>Part of a held tick: its controllers from <paramref name="from"/> up to <paramref name="until"/>, on a batched step only those awake or due.</summary>
		private void RunHeldControllers(int from, int until)
		{
			if (stepBatched)
			{
				RunBatchedControllers(from, until, ref deferredInput, deferredState, deferredChannel);
			}
			else
			{
				RunControllers(from, until, ref deferredInput, deferredState, deferredChannel);
			}
		}

		/// <summary>
		/// A batched step's controllers from <paramref name="from"/> up to <paramref name="until"/>: a sleeping one
		/// (<see cref="PlayerStateWake"/>) is not called at all, and one whose state the stage steps is not called for it. Each
		/// in its own try, as <see cref="RunControllers"/>.
		/// </summary>
		/// <remarks>
		/// The sleepers are read again after every call: a controller may wake one after it (a cooldown started by a cast),
		/// which then runs on this same tick. After the motor, so none of them can hold it back.
		/// </remarks>
		private void RunBatchedControllers(int from, int until, ref CharacterReplicateData input, ReplicateState state, Channel channel)
		{
			if (from >= until)
			{
				return;
			}
			uint tick = input.GetTick();
			uint due = sleeps.Due(tick, PlayerStateWake.InputWakes(ref input));
			uint range = until >= PlayerStateSleepSet.MaxControllers ? uint.MaxValue : (1u << until) - 1u;
			int i = from;
			while (i < until)
			{
				uint call = (~sleeps.Asleep | due) & range & (uint.MaxValue << i);
				if (call == 0u)
				{
					return;
				}
				while ((call & (1u << i)) == 0u)
				{
					i++;
				}
				BatchedCalls[i]++;
				bool handedOff = false;
				if (staged[i] is not null)
				{
					try
					{
						handedOff = staged[i].HandOffToStage(tick, state.ContainsCreated());
					}
					catch (Exception ex)
					{
						ReportReplicateFailure(controllers[i], ex);
					}
				}
				if (!handedOff)
				{
					try
					{
						controllers[i].OnReplicate(ref input, state, channel);
					}
					catch (Exception ex)
					{
						ReportReplicateFailure(controllers[i], ex);
					}
				}
				i++;
			}
		}

		/// <summary>The controllers from <paramref name="from"/> up to <paramref name="until"/>, each in its own try; false when one held its motor back.</summary>
		private bool RunControllers(int from, int until, ref CharacterReplicateData input, ReplicateState state, Channel channel)
		{
			for (int i = from; i < until; i++)
			{
				/* One controller's failure stays its own. This runs inside TimeManager.OnTick, a plain multicast event: an
				 * exception escaping here skipped every subscriber after this character for that tick — every other
				 * character's prediction tick. On 11-16 a pet with no ability spawner threw on each cast (1,438 times), and
				 * while it fought, the wolves' attacks never resolved, so no hit landed on the player or the pet. */
				try
				{
					controllers[i].OnReplicate(ref input, state, channel);
				}
				catch (Exception ex)
				{
					ReportReplicateFailure(controllers[i], ex);
				}
				if ((i < PlayerStateSleepSet.MaxControllers ? ((deferMask >> i) & 1u) != 0u : defers[i]) && MotorStepBatch.TakeRequest())
				{
					// Its motor is held for the batch: the rest of this replicate runs once the batch has stepped.
					MotorStepBatch.DeferAllowed = false;
					mayDeferMotor = false;
					deferredController = i;
					heldMotor = (IDeferredMotorStep)controllers[i];
					deferredInput = input;
					deferredState = state;
					deferredChannel = channel;
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Registers this character for per-observer streaming (density-scaled range and the
		/// full-rate observer cap). See <see cref="ObserverStreamingRegistry"/>.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();
			if (TryGetComponent(out ICharacter character))
			{
				ObserverStreamingRegistry.Register(base.NetworkObject, character);
			}
			if (stepSchedule != null && base.NetworkObject != null && !observersHooked)
			{
				base.NetworkObject.OnObserversActive += NetworkObject_OnObserversActive;
				observersHooked = true;
			}
		}

		/// <summary>Removes this character from per-observer streaming.</summary>
		public override void OnStopServer()
		{
			ObserverStreamingRegistry.Unregister(base.NetworkObject);
			if (observersHooked && base.NetworkObject != null)
			{
				base.NetworkObject.OnObserversActive -= NetworkObject_OnObserversActive;
			}
			observersHooked = false;
			base.OnStopServer();
		}

		/// <summary>
		/// Unsubscribes from <see cref="TimeManager"/> tick events and resets all tick snapshots to unset.
		/// </summary>
		public override void OnStopNetwork()
		{
			npcResumePending = false;
			npcResumeInput = default;
			if (stepSchedule != null)
			{
				stepSchedule.Remove(this);
				stepSchedule = null;
				BindTimedControllers(null);
			}
			else if (playerSchedule != null)
			{
				playerSchedule.Remove(this);
				playerSchedule = null;
				/* Stopped between the schedule's passes (despawned by another player's tick): a held motor still finishes its
				 * movement, so the controller is not left mid-step for the next spawn from the pool; the controllers after it
				 * and the reconcile are not run for an object that has left the game. */
				if (deferredController >= 0)
				{
					int index = deferredController;
					deferredController = -1;
					deferredInput = default;
					try
					{
						((IDeferredMotorStep)controllers[index]).FinishDeferredMotor();
					}
					catch (Exception ex)
					{
						ReportReplicateFailure(controllers[index], ex);
					}
				}
				// Stopped between the stage's two halves: the rest of the tick is not run for an object that has left.
				if (resumePending)
				{
					resumePending = false;
					stepBatched = false;
					ClearBatchedStep();
				}
				reconcileGate = default;
				// One already built is written, as it was when each was written where it was built.
				SendHeldReconcile();
			}
			else if (base.TimeManager != null)
			{
				base.TimeManager.OnPreTick -= TimeManager_OnPreTick;
				base.TimeManager.OnTick -= TimeManager_OnTick;
			}
			CurrentLocalTickSnapshot = TimeManager.UNSET_TICK;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
			PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
			// Every controller awake for the next spawn from the pool.
			sleeps.WakeAll();
			ClearViewOffset();
			ClearQuietReconcileState();

			base.OnStopNetwork();
		}

		/// <summary>
		/// Drops the latched view offset when this object changes hands.
		/// </summary>
		/// <remarks>
		/// The offset describes ONE connection's latency, and <see cref="CaptureViewOffset"/> holds the
		/// last measured value across input gaps on purpose. That makes it stale rather than merely
		/// absent when the connection behind it changes, so the two places the connection can change —
		/// a new owner, and a pooled object's despawn — clear it rather than letting the next owner
		/// inherit the previous one's latency until its first input arrives.
		/// </remarks>
		/// <param name="prevOwner">The connection that owned this object before.</param>
		public override void OnOwnershipServer(NetworkConnection prevOwner)
		{
			base.OnOwnershipServer(prevOwner);
			// The players' schedule keeps each player's owner for its pre-tick (PlayerTickSchedule.PreTickRows).
			playerSchedule?.NoteOwner(this);
			// Judged with what was known of the owner it was built for, before that is forgotten.
			SendHeldReconcile();
			ClearViewOffset();
			ClearQuietReconcileState();
		}

		/// <summary>A new owner (or a pooled reuse) starts with every reconcile sent until it is known to be idle.</summary>
		private void ClearQuietReconcileState()
		{
			inertInputStreak = 0;
			identicalReconcileSends = 0;
			lastReconcileSentTick = TimeManager.UNSET_TICK;
			hasLastQuietData = false;
			ForgetKeptReconcile();
		}

		/// <summary>Resets the latched view offset to "nothing to compensate".</summary>
		private void ClearViewOffset()
		{
			CurrentViewOffsetTicks = 0;
			CurrentViewOffsetFraction = 0;
			CurrentViewInputTick = 0;
			CurrentViewTickOffset = 0;
			CurrentViewTickFraction = 0;
			Array.Clear(viewClaims, 0, viewClaims.Length);
		}

		/// <summary>
		/// Called before each tick. Captures the current local tick and computes the pending
		/// replicate-domain tick for the upcoming <see cref="Replicate"/> pass.
		/// </summary>
		private void TimeManager_OnPreTick()
		{
			// Read once: each read of the clock is a chain of network property calls.
			TimeManager timeManager = base.TimeManager;
			if (timeManager == null)
			{
				CurrentLocalTickSnapshot = TimeManager.UNSET_TICK;
				CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
				PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
				return;
			}

			uint previousReplicateTick = CurrentReplicateTickSnapshot;
			CurrentLocalTickSnapshot = timeManager.LocalTick;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
			PendingReplicateTickSnapshot = ResolvePendingReplicateTick(previousReplicateTick, timeManager);
		}

		/// <summary>
		/// Resolves the best available replicate-domain tick for the upcoming replicate pass.
		/// For the owning client, returns <see cref="TimeManager.LocalTick"/>.
		/// For non-owners, uses the owner's replicate tick or extrapolates from the previous tick.
		/// </summary>
		/// <param name="previousReplicateTick">The replicate tick from the previous pass.</param>
		/// <param name="timeManager">This object's clock, already checked by the caller.</param>
		/// <returns>The resolved replicate tick, or <see cref="TimeManager.UNSET_TICK"/> if unavailable.</returns>
		private uint ResolvePendingReplicateTick(uint previousReplicateTick, TimeManager timeManager)
		{
			// Server-driven AI characters resolve against the server's own tick even when a
			// client owns the NetworkObject, because the server is what produces their input.
			if (base.IsController || (serverDrivenInput && base.IsServerStarted))
			{
				return timeManager.LocalTick;
			}

			// Shared with the players' schedule, which works the same answer out for each player from its own rows.
			if (TryOwnerReplicateTick(base.Owner, timeManager, out uint ownerReplicateTick))
			{
				return ownerReplicateTick;
			}
			return NextReplicateTick(previousReplicateTick);
		}

		/// <summary>
		/// Stops the NetworkTransform duplicating position when prediction already carries it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A forwarded object's observers simulate it: they receive the owner's replicate input and
		/// the server's reconcile, and run the same motor. The NetworkTransform on top of that is
		/// the same position a second time, on its own channel, and the two writers also fight over
		/// the transform on the observing client.
		/// </para>
		/// <para>
		/// <b>Only when prediction genuinely moves this character.</b> That means a
		/// <see cref="KCCPlayer"/>, which is the only thing that fills
		/// <c>CharacterReconcileData.MotorState</c>. NPCs run the same prediction pipeline for their
		/// abilities, buffs and attributes but are moved by a NavMeshAgent, so their MotorState is
		/// default every tick and the NetworkTransform is the only thing that moves them anywhere.
		/// Silencing it for an NPC because forwarding happened to be on would freeze it for every
		/// observer while it carried on fighting.
		/// </para>
		/// <para>
		/// Position and rotation are switched rather than the component disabled, because
		/// <c>NetworkTransform.enabled</c> does not stop it: it sends from a TimeManager
		/// subscription taken in OnStartNetwork and receives through an ObserversRpc, and neither
		/// consults <c>enabled</c>. Scale is left alone — prediction does not carry it.
		/// </para>
		/// <para>
		/// Server side only. The server decides what it sends, and a client flipping its own copy
		/// would change nothing except what that client itself transmits.
		/// </para>
		/// <para>
		/// Public because the mode can change at runtime: whatever flips
		/// <c>NetworkObject.SetStateForwarding</c> — an arena or tournament handing out precision
		/// for the duration of a match — must call this afterwards, or the character keeps the
		/// transport it started with.
		/// </para>
		/// </remarks>
		public void ApplyObserverTransportMode()
		{
			if (!base.IsServerStarted || base.NetworkObject == null)
			{
				return;
			}

			FishNet.Component.Transforming.NetworkTransform networkTransform =
				GetComponent<FishNet.Component.Transforming.NetworkTransform>();
			if (networkTransform == null)
			{
				return;
			}

			bool predictionMovesThisCharacter = GetComponent<KCCPlayer>() != null;
			bool transformIsRedundant = IsTransformRedundant(
				predictionMovesThisCharacter, base.NetworkObject.EnableStateForwarding);

			networkTransform.SetSynchronizePosition(!transformIsRedundant);
			networkTransform.SetSynchronizeRotation(!transformIsRedundant);
		}

		/// <summary>
		/// The whole rule <see cref="ApplyObserverTransportMode"/> applies, as a pure function.
		/// </summary>
		/// <remarks>
		/// Named and separated so the truth table can be asserted directly rather than inferred
		/// from the two <c>SetSynchronize*</c> calls it drives. Both inputs matter and neither alone
		/// is sufficient: forwarding on makes the reconcile carry position, but only for a character
		/// prediction actually moves — an NPC's <c>MotorState</c> is default every tick because a
		/// NavMeshAgent moves it, so silencing its transform would freeze it for every observer
		/// while it carried on fighting.
		/// </remarks>
		/// <param name="predictionMovesThisCharacter">True when a <see cref="KCCPlayer"/> is present.</param>
		/// <param name="stateForwardingEnabled">The object's live <c>EnableStateForwarding</c>.</param>
		/// <returns>True when the NetworkTransform would be sending position a second time.</returns>
		internal static bool IsTransformRedundant(bool predictionMovesThisCharacter, bool stateForwardingEnabled)
		{
			return predictionMovesThisCharacter && stateForwardingEnabled;
		}

		/// <summary>How this peer runs this character each tick (see <see cref="ResolveTickMode"/>).</summary>
		public enum TickMode
		{
			/// <summary>FishNet prediction: the owner predicts itself, the server runs the owner's input and reconciles.</summary>
			Predicted,
			/// <summary>The server alone simulates it: an NPC. No replicate, no reconcile.</summary>
			ServerSimulated,
			/// <summary>Nothing to simulate here: a character this client does not own, shown by NetworkTransform and broadcasts.</summary>
			Observed,
		}

		/// <summary>
		/// Who simulates a character on this peer.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Prediction is the owning client's feature. An NPC has no owner, and nobody predicts it: its brain and every
		/// controller run on the server only, so the server steps it directly, without FishNet's replicate (input queue,
		/// history) or reconcile. Observers see it as they see another player: position through the NetworkTransform,
		/// state through the controllers' observer broadcasts (<see cref="IPredictableController.OnServerTick"/>).
		/// </para>
		/// <para>
		/// A client runs nothing for a character it does not own while state forwarding is off: FishNet's
		/// non-authoritative replicate would return at once. With forwarding on (a match that hands observers the owner's
		/// input), the observed character is predicted again.
		/// </para>
		/// </remarks>
		internal static TickMode ResolveTickMode(bool isServerStarted, bool serverDrivenInput, bool isOwner, bool stateForwarding)
		{
			if (serverDrivenInput)
			{
				return isServerStarted ? TickMode.ServerSimulated : TickMode.Observed;
			}
			if (isServerStarted || isOwner || stateForwarding)
			{
				return TickMode.Predicted;
			}
			return TickMode.Observed;
		}

		/// <summary>The controllers' once-a-tick server work, after the character's step.</summary>
		private void RunServerTickHooks()
		{
			IPredictableController[] hooks = serverTickControllers;
			for (int i = 0; i < hooks.Length; i++)
			{
				try
				{
					hooks[i].OnServerTick();
				}
				catch (Exception ex)
				{
					ReportReplicateFailure(hooks[i], ex);
				}
			}
		}

		/// <summary>
		/// Called on each tick. Runs this character the way <see cref="ResolveTickMode"/> says: predicted, simulated by
		/// the server alone, or not at all.
		/// </summary>
		private void TimeManager_OnTick()
		{
			// Timed as the character-prediction spot of the tick (TickPhaseClock; inert while it is off).
			FishNet.Managing.Timing.TickPhaseClock.Stamp tickStart = FishNet.Managing.Timing.TickPhaseClock.Now();
			try
			{
				TickCharacter();
			}
			finally
			{
				FishNet.Managing.Timing.TickPhaseClock.AddSpot(FishNet.Managing.Timing.TickPhaseClock.Spot.CharacterPrediction, tickStart);
			}
		}

		private void TickCharacter()
		{
			// Snapshot the local authoritative tick (TimeManager.LocalTick) before any controller runs.
			// AbilityObject.OnTick callbacks subscribe to the same TimeManager.OnTick and may fire before
			// or after this method. Using CurrentLocalTickSnapshot avoids one-tick subscription-order drift.
			TimeManager timeManager = base.TimeManager;
			CurrentLocalTickSnapshot = timeManager != null ? timeManager.LocalTick : TimeManager.UNSET_TICK;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;

			// Read once, and a reference test for the object: this runs inside that object's own tick.
			bool isServer = base.IsServerStarted;
			NetworkObject nob = base.NetworkObject;
			switch (ResolveTickMode(isServer, serverDrivenInput, base.IsOwner, nob is not null && nob.EnableStateForwarding))
			{
				case TickMode.ServerSimulated:
					SimulateOnServer();
					return;
				case TickMode.Observed:
					// What the empty replicate left behind: no replicate tick, and the pending one spent.
					PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
					return;
			}

			CharacterReplicateData input = default;
			if (HasInputAuthority)
			{
				for (int i = 0; i < controllers.Length; i++)
				{
					controllers[i].PopulateInput(ref input);
				}
				KeepIdleViewClaim(ref input);
			}
			// The schedule's first pass on the server: this tick's first input may hold its motor back for the batch.
			mayDeferMotor = MotorStepBatch.Collecting && isServer;
			Replicate(input);
			mayDeferMotor = false;
			MotorStepBatch.DeferAllowed = false;
			if (deferredController >= 0)
			{
				// Finished, and reconciled, by the schedule's last pass (ScheduledTickFinish).
				return;
			}
			PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
			CreateReconcile();
		}

		/// <summary>
		/// Whether an NPC's step can be skipped this tick: it is quiet AND none of its controllers has anything due. Quiet
		/// means its brain asked for nothing (inert input), no cast of its is running or in flight, and it is out of combat.
		/// Whether anyone observes it no longer matters: what its observers need from a step (a resource, attribute or buff
		/// push) is itself a due item (<see cref="IServerStepTimed"/>).
		/// </summary>
		/// <remarks>Only an inert input is ever dropped: the brain's queued request is drained by PopulateInput, so
		/// skipping a tick that carried one would lose it.</remarks>
		internal static bool CanSkipServerStep(bool inertInput, bool castActive, bool inCombat, bool controllerDue)
		{
			return inertInput && !castActive && !inCombat && !controllerDue;
		}

		// ───── Server step schedule (NPCs on the server) ─────────────────────

		/// <summary>The schedule this NPC steps from on the server; null for every other character and peer.</summary>
		private ServerStepSchedule stepSchedule;

		/// <summary>Whether <see cref="NetworkObject_OnObserversActive"/> is subscribed.</summary>
		private bool observersHooked;

		/// <summary>This NPC's look phase: its object id, so a scene's sleeping NPCs spread over every tick.</summary>
		private int napPhase;

		/// <summary>What the last step returned to the schedule: ticks until the next step this NPC needs.</summary>
		private uint nextServerStepDue;

		/// <summary>The last tick the controllers ran on (not skipped), to tell them when they resume after a gap.</summary>
		private uint lastControllersTick;
		private bool hasLastControllersTick;

		/// <summary>The controllers that report their own due ticks (<see cref="IServerStepTimed"/>), found once.</summary>
		private IServerStepTimed[] timedControllers;

		/// <summary>
		/// True when every controller either reports its due ticks or is the cast source, whose work the quiet test already
		/// covers (a cast running or in flight). Any other controller may need every tick, and keeps the NPC awake.
		/// </summary>
		private bool everyControllerTimed;

		/// <summary>True while this NPC sleeps out of the server's tick (<see cref="ServerStepSchedule"/>).</summary>
		public bool IsNapping => stepSchedule != null && ((IServerStepped)this).ScheduleSlot >= 0;

		int IServerStepped.ScheduleSlot { get; set; } = ServerStepSchedule.Unscheduled;
		int IServerStepped.AwakeIndex { get; set; }
		int IServerStepped.NapPhase => napPhase;

		void IServerStepped.ServerPreTick()
		{
			TimeManager_OnPreTick();
		}

		uint IServerStepped.ServerStep()
		{
			// The ServerSimulated branch of TimeManager_OnTick, without re-deciding a mode an NPC on the server always has.
			CurrentLocalTickSnapshot = base.TimeManager != null ? base.TimeManager.LocalTick : TimeManager.UNSET_TICK;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
			SimulateOnServer();
			return nextServerStepDue;
		}

		/// <summary>The NPC's step up to the NPC-state stage (<see cref="ServerStepSchedule"/>); true when its second half is pending.</summary>
		bool IServerStepStaged.ServerStepToStage(out uint ticksUntilDue)
		{
			CurrentLocalTickSnapshot = base.TimeManager != null ? base.TimeManager.LocalTick : TimeManager.UNSET_TICK;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
			bool stopped = SimulateOnServer(true);
			ticksUntilDue = nextServerStepDue;
			return stopped;
		}

		/// <summary>The rest of an NPC step after the NPC-state stage: the controllers from the resume order on, then its hooks.</summary>
		uint IServerStepStaged.ServerStepFromStage()
		{
			if (!npcResumePending)
			{
				return ServerStepDue.Now;
			}
			npcResumePending = false;
			CharacterReplicateData input = npcResumeInput;
			npcResumeInput = default;
			RunServerStepControllers(resumeIndex, controllers.Length, ref input, false);
			ClearNpcStep();
			FinishServerStep(npcResumeTick);
			return nextServerStepDue;
		}

		void IServerStepped.OnNapped()
		{
			// What the skipped step left: no replicate tick. The two others answer the live tick while it naps.
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
		}

		void IServerStepped.OnWoken()
		{
			// What its pre-tick would have published, for the rest of this tick (woken mid-tick, it steps this tick or next).
			uint now = LiveTick;
			CurrentLocalTickSnapshot = now;
			CurrentReplicateTickSnapshot = TimeManager.UNSET_TICK;
			PendingReplicateTickSnapshot = now;
		}

		/// <summary>
		/// Server: an NPC sleeping out of the tick steps again from now on. Call it when something gives the NPC work its
		/// step must do: its brain queued a cast, it entered combat, a buff landed, a resource moved. Does nothing for an
		/// awake NPC or any other character.
		/// </summary>
		/// <remarks>The sleep's own periodic look catches anything that does not call this, a second late at worst.</remarks>
		public void WakeServerStep()
		{
			if (stepSchedule != null && IsNapping)
			{
				stepSchedule.Wake(this);
			}
		}

		/// <summary>Finds the controllers that report due ticks, once per object (a pooled object keeps its components).</summary>
		private void ResolveTimedControllers()
		{
			if (timedControllers != null)
			{
				return;
			}
			int count = 0;
			bool everyTimed = true;
			IAbilityController castSourceHere = GetComponent<IAbilityController>();
			for (int i = 0; i < controllers.Length; i++)
			{
				if (controllers[i] is IServerStepTimed)
				{
					++count;
				}
				else if (!ReferenceEquals(controllers[i], castSourceHere))
				{
					everyTimed = false;
				}
			}
			IServerStepTimed[] timed = count == 0 ? Array.Empty<IServerStepTimed>() : new IServerStepTimed[count];
			count = 0;
			for (int i = 0; i < controllers.Length; i++)
			{
				if (controllers[i] is IServerStepTimed t)
				{
					timed[count++] = t;
				}
			}
			everyControllerTimed = everyTimed;
			timedControllers = timed;
		}

		/// <summary>Hands the controllers that report due ticks this NPC's waker (or null when it leaves the schedule).</summary>
		private void BindTimedControllers(IServerStepWaker waker)
		{
			ResolveTimedControllers();
			for (int i = 0; i < timedControllers.Length; i++)
			{
				timedControllers[i].BindServerStep(waker);
			}
		}

		/// <summary>
		/// Ticks from <paramref name="tick"/> until a controller of this NPC next needs a step: the soonest any of them
		/// reports, 0 when one is due now or a controller cannot say, <see cref="ServerStepDue.Never"/> when nothing is due.
		/// </summary>
		internal uint TicksUntilControllersDue(uint tick)
		{
			ResolveTimedControllers();
			if (!everyControllerTimed)
			{
				return ServerStepDue.Now;
			}
			uint due = ServerStepDue.Never;
			for (int i = 0; i < timedControllers.Length && due != ServerStepDue.Now; i++)
			{
				due = ServerStepDue.Min(due, timedControllers[i].TicksUntilServerStepDue(tick));
			}
			return due;
		}

		/// <summary>Takes this NPC out of the server step schedule for good (until its next spawn): nothing steps it.</summary>
		/// <remarks>For the combat sim's probe, which drives a fighter's ticks by hand.</remarks>
		private void LeaveStepSchedule()
		{
			npcResumePending = false;
			npcResumeInput = default;
			if (stepSchedule != null)
			{
				stepSchedule.Remove(this);
				stepSchedule = null;
				BindTimedControllers(null);
			}
		}

		/// <summary>An NPC a player can now see steps again: a new observer's state (its resource interest, the first
		/// pushes) is settled by a step.</summary>
		private void NetworkObject_OnObserversActive(NetworkObject networkObject)
		{
			if (networkObject != null && networkObject.Observers.Count > 0)
			{
				WakeServerStep();
			}
		}

		/// <summary>The character this controller steps, for the quiet test (<see cref="CanSkipServerStep"/>).</summary>
		private ICharacter simulatedCharacter;
		/// <summary><see cref="simulatedCharacter"/> as the holder of its Core entity, or null.</summary>
		private IEntityLinked linkedCharacter;

		/// <summary>NPC steps skipped while nobody observed the NPC, since the process started (for reports).</summary>
		public static long UnobservedStepsSkipped;

		/// <summary>NPC steps skipped while the NPC was observed and had nothing due, since the process started (for reports).</summary>
		public static long ObservedStepsSkipped;

		/// <summary>The replicate state an NPC's step runs with: a fresh tick of real (server-made) input, never a replay.</summary>
		internal const ReplicateState ServerStepState = ReplicateState.Ticked | ReplicateState.Created;

		/// <summary>
		/// One tick of an NPC, on the server: its brain's input, then every controller's step, then their observer pushes.
		/// Leaves in <see cref="nextServerStepDue"/> how long the NPC can now go without a step.
		/// </summary>
		/// <remarks>
		/// <para>
		/// What FishNet's authoritative replicate did for an ownerless object, minus what only prediction needs: the input
		/// queue and history, and the reconcile nobody receives. The input tick is the server's own, as it always was for an
		/// ownerless object (its replicate domain IS the server tick).
		/// </para>
		/// <para>
		/// <b>Quiet, and nothing due</b> (<see cref="CanSkipServerStep"/>): the controllers do not run. Every controller's
		/// state is tick-scheduled (a buff's next tick and expiry, a cooldown's end, the next regeneration pulse), and each
		/// reports the tick it next needs (<see cref="IServerStepTimed"/>), so a step only runs when one of them has work, and
		/// the schedule sleeps the NPC until then. On the first run after a gap the controllers hear of it
		/// (<see cref="IServerStepTimed.OnServerStepResumed"/>), so regeneration moves past the pulses it slept through at
		/// full, as the per-tick steps would have. Lag-compensation history records on its own (post-tick) as before.
		/// </para>
		/// <para>
		/// An NPC in combat, casting, or with an ability object in flight steps every tick, seen or not, so a fight out of
		/// every player's sight still resolves.
		/// </para>
		/// </remarks>
		private void SimulateOnServer() => SimulateOnServer(false);

		/// <summary>
		/// <see cref="SimulateOnServer()"/>, stopping before the controllers from <see cref="PlayerStepRules.ResumeOrder"/> on
		/// when <paramref name="toStage"/> and a controller opts into the NPC-state stage: true when it stopped there (the
		/// schedule runs the stage, then <see cref="IServerStepStaged.ServerStepFromStage"/>).
		/// </summary>
		private bool SimulateOnServer(bool toStage)
		{
			nextServerStepDue = ServerStepDue.Now;
			if (!base.IsSpawned || base.TimeManager == null)
			{
				PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
				return false;
			}
			uint tick = base.TimeManager.LocalTick;
			CharacterReplicateData input = default;
			for (int i = 0; i < controllers.Length; i++)
			{
				controllers[i].PopulateInput(ref input);
			}
			input.SetTick(tick);

			/* The cheap facts first. An NPC whose brain asked for something steps without the cast, live-object, combat and
			 * timer questions being asked at all. */
			if (IsInertInput(input) && IsQuietForServerStep())
			{
				uint due = TicksUntilControllersDue(tick);
				if (CanSkipServerStep(true, false, false, due == ServerStepDue.Now))
				{
					if (base.NetworkObject.Observers.Count > 0)
					{
						ObservedStepsSkipped++;
					}
					else
					{
						UnobservedStepsSkipped++;
					}
					PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
					nextServerStepDue = due;
					return false;
				}
			}

			if (hasLastControllersTick && (int)(tick - lastControllersTick) > 1)
			{
				ResolveTimedControllers();
				for (int i = 0; i < timedControllers.Length; i++)
				{
					timedControllers[i].OnServerStepResumed(tick);
				}
			}
			lastControllersTick = tick;
			hasLastControllersTick = true;

			CurrentReplicateTickSnapshot = tick;
			PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
			bool staged = toStage && npcStagedAny && resumeIndex > 0 && resumeIndex < controllers.Length &&
				controllers[resumeIndex].Order >= PlayerStepRules.ResumeOrder && MarkNpcStep(tick);
			RunServerStepControllers(0, staged ? resumeIndex : controllers.Length, ref input, staged);
			if (staged)
			{
				npcResumeInput = input;
				npcResumeTick = tick;
				npcResumePending = true;
				return true;
			}
			FinishServerStep(tick);
			return false;
		}

		/// <summary>The end of an NPC step: its hooks, then how long it can now go without a step.</summary>
		private void FinishServerStep(uint tick)
		{
			RunServerTickHooks();

			// What the step started (a cast, a fight) keeps it awake; otherwise it sleeps to its controllers' next work.
			nextServerStepDue = IsQuietForServerStep() ? TicksUntilControllersDue(tick) : ServerStepDue.Now;
		}

		/// <summary>An NPC step's controllers from <paramref name="from"/> up to <paramref name="until"/>, each in its own try.</summary>
		/// <param name="staged">True when the NPC-state stage runs this step: a controller it steps hands its state over.</param>
		private void RunServerStepControllers(int from, int until, ref CharacterReplicateData input, bool staged)
		{
			for (int i = from; i < until; i++)
			{
				if (staged && npcStaged[i] is not null)
				{
					bool handedOff;
					try
					{
						handedOff = npcStaged[i].HandOffToNpcStage(input.GetTick());
					}
					catch (Exception ex)
					{
						ReportReplicateFailure(controllers[i], ex);
						handedOff = false;
					}
					if (handedOff)
					{
						continue;
					}
				}
				// One controller's failure stays its own, as in the replicate.
				try
				{
					controllers[i].OnReplicate(ref input, ServerStepState, Channel.Unreliable);
				}
				catch (Exception ex)
				{
					ReportReplicateFailure(controllers[i], ex);
				}
			}
		}

		/// <summary>Marks this NPC's step for the NPC-state stage; false when its entity has no <see cref="NpcStep"/>.</summary>
		private bool MarkNpcStep(uint tick)
		{
			if (!TryGetNpcStep(out ComponentStore<NpcStep> store, out int index))
			{
				return false;
			}
			NpcStepRules.Mark(ref store.At(index), base.TimeManager.Tick, tick, true);
			return true;
		}

		/// <summary>Ends the NPC step's stage mark once its second half has run.</summary>
		private void ClearNpcStep()
		{
			if (TryGetNpcStep(out ComponentStore<NpcStep> store, out int index))
			{
				NpcStepRules.Clear(ref store.At(index));
			}
		}

		/// <summary>This NPC's <see cref="NpcStep"/>, when its Core entity has one.</summary>
		private bool TryGetNpcStep(out ComponentStore<NpcStep> store, out int index)
		{
			IEntityLinked linked = linkedCharacter;
			EntityLink link = linked is not null ? linked.CoreLink : EntityLink.None;
			if (link.IsValid)
			{
				store = link.World.Store<NpcStep>();
				return store.TryGetIndex(link.Entity, out index);
			}
			store = null;
			index = -1;
			return false;
		}

		/// <summary>No cast running or in flight, and out of combat: the NPC's own activity needs no step.</summary>
		private bool IsQuietForServerStep()
		{
			return !CastInProgress && !HasLiveAbilityObjects &&
				!(simulatedCharacter != null && simulatedCharacter.IsFlagged(CharacterFlags.IsInCombat));
		}

		/// <summary>
		/// Replicate method: runs all <see cref="IPredictableController.OnReplicate"/> calls in order.
		/// Updates <see cref="CurrentReplicateTickSnapshot"/> from the input tick.
		/// </summary>
		/// <param name="input">The unified replicate input data.</param>
		/// <param name="state">The current replicate state.</param>
		/// <param name="channel">The network channel.</param>
		[Replicate]
		private void Replicate(CharacterReplicateData input, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
		{
			CurrentReplicateTickSnapshot = input.GetTick();
			CaptureViewOffset(input, state);
			if (base.IsServerStarted)
			{
				// Counted on real input only: a tick that ran default data (an empty queue) is never "known idle".
				inertInputStreak = state.ContainsCreated() && IsInertInput(input) ? inertInputStreak + 1 : 0;
			}
			PendingReplicateTickSnapshot = TimeManager.UNSET_TICK;
			/* A second input run in the same tick (the server draining a deep queue) after the first held its motor: the
			 * first finishes here, on this thread, before this one starts, and this one steps its motor in place. */
			if (deferredController >= 0)
			{
				FinishDeferredReplicate();
			}
			MotorStepBatch.DeferAllowed = mayDeferMotor;
			RunControllers(0, controllers.Length, ref input, state, channel);
			MotorStepBatch.DeferAllowed = false;
		}

		/// <summary>Tick of the last replicate failure logged, so a failure repeating every tick logs once a second.</summary>
		/// <remarks>Counted in ticks, not read from the wall clock: nothing in the prediction path reads one
		/// (ObserverSynchronizationProofTests), and a second of ticks is the same second.</remarks>
		private uint lastReplicateFailureLogTick;

		/// <summary>Whether a replicate failure has been logged yet.</summary>
		private bool replicateFailureLogged;
		/// <summary>The failure last reported: what a replayed fight that stops for one says it was.</summary>
		private Exception replicateFailure;

		/// <summary>Number of replicate failures since the last one logged.</summary>
		private int suppressedReplicateFailures;

		private void ReportReplicateFailure(IPredictableController failed, Exception ex)
		{
			uint now = base.TimeManager != null ? base.TimeManager.LocalTick : 0u;
			uint perSecond = base.TimeManager != null ? (uint)base.TimeManager.TickRate : 1u;
			if (replicateFailureLogged && now - lastReplicateFailureLogTick < perSecond)
			{
				++suppressedReplicateFailures;
				return;
			}
			replicateFailureLogged = true;
			replicateFailure = ex;
			lastReplicateFailureLogTick = now;
			string repeats = suppressedReplicateFailures > 0 ? $" ({suppressedReplicateFailures} more since the last report)" : string.Empty;
			suppressedReplicateFailures = 0;
			FishMMO.Logging.Log.Error("CharacterPredictionController",
				$"{gameObject.name}: {failed?.GetType().Name} threw in its replicate{repeats}; the other controllers and characters carry on.", ex);
		}

		/// <summary>
		/// Latches the client-measured view offset, but only from a replicate that carried real input.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>An empty input queue does not skip the tick — it runs the body with a default struct.</b>
		/// FishNet's <c>Replicate_NonAuthoritative</c> calls <c>ReplicateDefaultData()</c> whenever the
		/// server has nothing queued for this connection, which builds a default-initialised
		/// <see cref="CharacterReplicateData"/> and invokes the replicate body with it. Assigning the
		/// view offset unconditionally therefore wrote a ZERO on every such tick, and
		/// <see cref="LagCompensationTick.TryResolve"/> declines on a zero offset — so that tick's hits
		/// silently resolved against live positions.
		/// </para>
		/// <para>
		/// The queue holds <c>StateInterpolation</c> entries in steady state (2 on every shipped
		/// scene), so it empties on any loss or jitter spike costing more than two ticks, and again
		/// during the refill after one. That matters most for a projectile: its sweep reads this value
		/// on every tick of its flight, not the value from the tick it was cast on, so a mid-flight
		/// hiccup un-compensated part of a single shot.
		/// </para>
		/// <para>
		/// <b><c>Created</c> is the engine's own discriminator</b>, not one invented here. Real queued
		/// input runs as <c>Ticked | Created</c> on the server and on the owner alike, and a replay
		/// re-supplies the tick's actual input with <c>Created</c> still set; only
		/// <c>ReplicateDefaultData</c> omits it. Latching on it means a gap holds the last measured
		/// offset — which is the right answer, because the client's latency did not change just
		/// because a packet was late.
		/// </para>
		/// <para>
		/// Kept as its own method so the rule can be tested without going through the codegen-rewritten
		/// <c>[Replicate]</c> body.
		/// </para>
		/// </remarks>
		/// <param name="input">The replicate input for this invocation.</param>
		/// <param name="state">The replicate state FishNet invoked the body with.</param>
		internal void CaptureViewOffset(CharacterReplicateData input, ReplicateState state)
		{
			if (!state.ContainsCreated())
			{
				return;
			}

			CurrentViewOffsetTicks = input.ViewOffsetTicks;
			CurrentViewOffsetFraction = input.ViewOffsetFraction;
			CurrentViewInputTick = input.GetTick();
			CurrentViewTickOffset = input.ViewTickOffset;
			CurrentViewTickFraction = input.ViewTickFraction;
			viewClaims[CurrentViewInputTick % ViewClaimRing] = (CurrentViewInputTick, input.ViewTickOffset, input.ViewTickFraction);
		}

		/// <summary>
		/// Creates reconcile data by running all <see cref="IPredictableController.OnCreateReconcile"/>
		/// calls and dispatches via <see cref="Reconcile"/>.
		/// Gated on <see cref="NetworkBehaviour.IsServerStarted"/> and <see cref="NetworkBehaviour.IsSpawned"/>
		/// to prevent NRE during network startup.
		/// </summary>
		public override void CreateReconcile()
		{
			// Also gate on IsSpawned. CreateReconcile can be invoked by FishNet
			// after OnStartNetwork begins but before the NetworkObject is fully spawned;
			// dispatching reconcile in that window NREs through subsystem controllers
			// whose internal state isn't fully wired yet.
			if (base.IsServerStarted && base.IsSpawned)
			{
				uint tick = base.TimeManager.LocalTick;
				byte sendInterval = base.NetworkManager.TransportManager.GetSendInterval(base.Owner);
				/* A tick the server does not flush sends no reconcile unless a one-shot report rides it, so it is not built:
				 * only the report's bookkeeping runs (it counts ticks). With a send interval of 2 that was half of every
				 * character's snapshots built and dropped, 3 in 4 for an idle player on 4. */
				if (!ShouldSendReconcile(ReconcileReportFlags(), tick, sendInterval))
				{
					// Every tick, sent or not: the controllers' once-a-tick server work (observer pushes).
					RunServerTickHooks();
					ReconcileBuildsSkipped++;
					return;
				}
				CharacterReconcileData data = default;
				BuildReconcileParts(ref data);
				RunServerTickHooks();
				if (!ShouldSendReconcile(data.UnpackFlags, tick, sendInterval))
				{
					return;
				}
				if (ShouldWriteReconcile(ref data, tick))
				{
					// FishNet decides full vs delta and names the delta's baseline when the reconcile is
					// actually written, so a tick whose send is skipped does not disturb the delta baseline.
					// Called from here and not from a method of ours: FishNet's code generator looks for the call in this one.
					Reconcile(data);
				}
			}
		}

		/// <summary>Judges a built reconcile: false when it would tell its owner nothing and is not written (main thread).</summary>
		private bool ShouldWriteReconcile(ref CharacterReconcileData data, uint tick)
		{
			/* Only a reconcile with an owner goes anywhere (state forwarding is off), so only those are judged and counted:
			 * an NPC's is written for FishNet's bookkeeping and dropped unsent, and judging it would compare it every
			 * tick for nothing. */
			if (base.Owner.IsValid)
			{
				if (IsQuietReconcile(ref data, tick))
				{
					QuietReconcilesSkipped++;
					return false;
				}
				ReconcilesSent++;
			}
			return true;
		}

		#region Held reconciles
		/// <summary>
		/// True to keep each held tick's reconcile when it is built and write them all once every player's tick is over, in the
		/// order they would have been written; false (the default) writes each as it is built.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The build then calls nothing of FishNet's: what it asks of it (the tick, the owner's send interval, whether the
		/// object is spawned) is taken on the main thread before the player-state stage, and the writing waits for the main
		/// thread. That is what lets a copy's players finish their ticks on a worker. On the main thread it saves nothing.
		/// </para>
		/// <para>
		/// The build itself stays where it is, right after the player's own controllers. Built once everyone has acted, a
		/// reconcile would already carry what later players did to its owner this tick: other bytes than today.
		/// </para>
		/// <para>
		/// What can change between the build and the writing, and why the bytes do not: the value is kept whole, and its arrays
		/// are never changed once made (<see cref="ReconcileArrayReuse"/>; <see cref="CheckHeldReconciles"/> checks both); the
		/// count of reconciles still to send is renewed only by the player's own step; a player that stops or changes owner
		/// meanwhile has its reconcile written first. States go out at the end of the tick either way, and each owner reads
		/// only its own.
		/// </para>
		/// </remarks>
		public static bool HoldReconciles;

		/// <summary>True to compare every held reconcile, field by field, with a copy made as it was built. Allocates: for checking only.</summary>
		public static bool CheckHeldReconciles;

		/// <summary>Reconciles held, those compared by <see cref="CheckHeldReconciles"/>, and those found changed.</summary>
		public static long HeldReconciles;
		/// <inheritdoc cref="HeldReconciles"/>
		public static long HeldReconcilesChecked;
		/// <inheritdoc cref="HeldReconciles"/>
		public static long HeldReconcilesChanged;

		/// <summary>What the build asks of FishNet, taken before it (<see cref="TakeReconcileGate"/>).</summary>
		private struct ReconcileGate
		{
			public bool Taken;
			/// <summary>Whether the object is spawned on a running server: nothing is built otherwise.</summary>
			public bool Open;
			public byte SendInterval;
			public uint Tick;
		}

		private ReconcileGate reconcileGate;
		/// <summary>The reconcile built and not yet written.</summary>
		private CharacterReconcileData heldReconcile;
		private bool hasHeldReconcile;
		private uint heldReconcileTick;
		/// <summary><see cref="CheckHeldReconciles"/>: the held reconcile as it was built, with arrays of its own.</summary>
		private CharacterReconcileData heldReconcileCopy;
		private bool hasHeldReconcileCopy;

		/// <summary>Takes what the held tick's build needs of FishNet and the engine (main thread).</summary>
		private void TakeReconcileGate()
		{
			reconcileGate.Taken = true;
			reconcileGate.Open = base.IsServerStarted && base.IsSpawned;
			if (!reconcileGate.Open)
			{
				return;
			}
			reconcileGate.Tick = base.TimeManager.LocalTick;
			reconcileGate.SendInterval = base.NetworkManager.TransportManager.GetSendInterval(base.Owner);
			ResolveReportSource();
		}

		/// <summary>
		/// <see cref="CreateReconcile"/> up to the writing, on the values of <see cref="reconcileGate"/>: the decision, the
		/// controllers' state and their once-a-tick work, in the same order.
		/// </summary>
		private void BuildHeldReconcile()
		{
			ReconcileGate gate = reconcileGate;
			reconcileGate = default;
			if (!gate.Open)
			{
				return;
			}
			if (!ShouldSendReconcile(ReconcileReportFlags(), gate.Tick, gate.SendInterval))
			{
				RunServerTickHooks();
				System.Threading.Interlocked.Increment(ref ReconcileBuildsSkipped);
				return;
			}
			heldReconcile = default;
			BuildReconcileParts(ref heldReconcile);
			heldReconcileTick = gate.Tick;
			hasHeldReconcile = ShouldSendReconcile(heldReconcile.UnpackFlags, gate.Tick, gate.SendInterval);
			hasHeldReconcileCopy = hasHeldReconcile && CheckHeldReconciles;
			if (hasHeldReconcileCopy)
			{
				heldReconcileCopy = ReconcileDataCompare.DeepCopy(in heldReconcile);
			}
			RunServerTickHooks();
		}

		/// <summary>Writes the held reconcile, when there is one (main thread).</summary>
		private void SendHeldReconcile()
		{
			if (!hasHeldReconcile)
			{
				return;
			}
			hasHeldReconcile = false;
			HeldReconciles++;
			if (hasHeldReconcileCopy)
			{
				CheckHeldReconcile();
			}
			if (ShouldWriteReconcile(ref heldReconcile, heldReconcileTick))
			{
				Reconcile(heldReconcile);
			}
			// Its arrays belong to the controllers and the writer now.
			heldReconcile = default;
		}

		private void CheckHeldReconcile()
		{
			hasHeldReconcileCopy = false;
			HeldReconcilesChecked++;
			string changed = ReconcileDataCompare.FirstDifference(in heldReconcile, in heldReconcileCopy);
			heldReconcileCopy = default;
			if (changed == null)
			{
				return;
			}
			long n = ++HeldReconcilesChanged;
			if ((n & (n - 1)) == 0)
			{
				FishMMO.Logging.Log.Error("CharacterPredictionController",
					$"{gameObject.name}: a held reconcile's {changed} changed between its build and its writing ({n} so far).");
			}
		}
		#endregion

		/// <summary>Reconciles not built because the tick was not flushed and no one-shot report rode it (simulate report).</summary>
		public static long ReconcileBuildsSkipped;

		private IReconcileReportSource reportSource;
		private bool reportSourceResolved;

		/// <summary>
		/// Server: this tick's one-shot report flags, advancing their bookkeeping (<see cref="IReconcileReportSource"/>).
		/// A character with no report source (no abilities) reports nothing.
		/// </summary>
		private int AskReconcileReports()
		{
			ResolveReportSource();
			return reportSource != null ? reportSource.AdvanceReconcileReports() : 0;
		}

		/// <summary>Finds the report source once (main thread the first time).</summary>
		private void ResolveReportSource()
		{
			if (!reportSourceResolved)
			{
				reportSourceResolved = true;
				reportSource = GetComponent<IReconcileReportSource>();
			}
		}

		#region Quiet reconciles
		/// <summary>True to skip reconciles that repeat a settled state to an idle owner (see <see cref="ShouldSkipQuietReconcile"/>).</summary>
		public static bool QuietReconciles = true;
		/// <summary>Reconciles skipped as quiet since the process started (for the simulate report).</summary>
		public static long QuietReconcilesSkipped;
		/// <summary>Reconciles written since the process started (for the simulate report).</summary>
		public static long ReconcilesSent;

		/// <summary>Ticks of real, inert input the server must have run before a reconcile may be skipped.</summary>
		internal const int QuietInertTicks = 6;
		/// <summary>Identical reconciles sent in a row before the next identical one may be skipped: one lost reconcile never leaves the owner without the settled state.</summary>
		internal const int QuietConfirmations = 3;
		/// <summary>Even a quiet owner gets a reconcile at least this often, in ticks (1 s at 30 Hz).</summary>
		internal const uint QuietKeepaliveTicks = 30;

		/// <summary>The state groups <see cref="QuietMissCounts"/> counts. Declared first: static fields initialise in order.</summary>
		public static readonly string[] QuietMissNames =
			{ "position", "rotation", "velocity", "motor other", "resources", "ability", "cooldowns", "buffs", "equipment", "attributes", "exposure", "rng" };
		/// <summary>What changed in an idle owner's reconcile that therefore could not be skipped (index = <see cref="QuietMissNames"/>).</summary>
		public static readonly long[] QuietMissCounts = new long[QuietMissNames.Length];

		/// <summary>
		/// The last reconcile written while the owner was idle: what the next is compared with, and what says what changed in it.
		/// Its arrays are never changed once made (<see cref="ReconcileArrayReuse"/>), so it still is what was written.
		/// </summary>
		private CharacterReconcileData lastQuietData;
		private bool hasLastQuietData;

		private static void NoteQuietMiss(in CharacterReconcileData now, in CharacterReconcileData before)
		{
			KinematicCharacterController.KinematicCharacterMotorState a = now.MotorState, b = before.MotorState;
			bool position = !a.Position.Equals(b.Position);
			bool rotation = !a.Rotation.Equals(b.Rotation);
			bool velocity = !a.BaseVelocity.Equals(b.BaseVelocity) || !a.AttachedRigidbodyVelocity.Equals(b.AttachedRigidbodyVelocity);
			bool motorOther = a.MustUnground != b.MustUnground || a.MustUngroundTime != b.MustUngroundTime ||
				a.TimeSinceLastAbleToJump != b.TimeSinceLastAbleToJump || a.TimeSinceJumpRequested != b.TimeSinceJumpRequested ||
				a.IsCrouching != b.IsCrouching || a.JumpRequested != b.JumpRequested || a.IsSwimming != b.IsSwimming ||
				a.IsFlying != b.IsFlying || a.MotionTicks != b.MotionTicks || a.MotionSpeed != b.MotionSpeed || a.MotionYaw != b.MotionYaw || a.ClimbPhase != b.ClimbPhase || a.ClimbTicks != b.ClimbTicks || a.ClimbOutTicks != b.ClimbOutTicks ||
				a.Climbable != b.Climbable || a.CurrentPlatformID != b.CurrentPlatformID ||
				a.LastMovementIterationFoundAnyGround != b.LastMovementIterationFoundAnyGround ||
				a.GroundingStatus.FoundAnyGround != b.GroundingStatus.FoundAnyGround ||
				a.GroundingStatus.IsStableOnGround != b.GroundingStatus.IsStableOnGround ||
				!a.GroundingStatus.GroundNormal.Equals(b.GroundingStatus.GroundNormal);
			Count(0, position);
			Count(1, rotation);
			Count(2, velocity);
			Count(3, motorOther);
			Count(4, !now.ResourceState.Equals(before.ResourceState));
			Count(5, now.AbilityID != before.AbilityID || now.RemainingTicks != before.RemainingTicks || now.ChargedHoldTicks != before.ChargedHoldTicks ||
				now.Seed != before.Seed || now.PackedFlagsAndSlot != before.PackedFlagsAndSlot);
			Count(6, !SameEntries(now.Cooldowns, before.Cooldowns));
			Count(7, !SameEntries(now.Buffs, before.Buffs));
			Count(8, !SameEntries(now.Equipment, before.Equipment));
			Count(9, !SameEntries(now.Attributes, before.Attributes));
			Count(10, !SameEntries(now.Exposure, before.Exposure));
			Count(11, now.RngS0 != before.RngS0 || now.RngS1 != before.RngS1 || now.RngS2 != before.RngS2 || now.RngS3 != before.RngS3);

			static void Count(int group, bool changed)
			{
				if (changed)
				{
					QuietMissCounts[group]++;
				}
			}
		}

		private static bool SameEntries<T>(T[] a, T[] b)
		{
			if (ReferenceEquals(a, b))
			{
				return true;
			}
			int lengthA = a?.Length ?? 0, lengthB = b?.Length ?? 0;
			if (lengthA != lengthB)
			{
				return false;
			}
			EqualityComparer<T> comparer = EqualityComparer<T>.Default;
			for (int i = 0; i < lengthA; ++i)
			{
				if (!comparer.Equals(a[i], b[i]))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Consecutive server ticks that ran real input with no movement, action or request in it.</summary>
		private int inertInputStreak;
		/// <summary>Identical reconciles sent in a row (by their full serialization).</summary>
		private int identicalReconcileSends;
		/// <summary>Server tick of the last reconcile written.</summary>
		private uint lastReconcileSentTick = TimeManager.UNSET_TICK;

		/// <summary>
		/// Opts the character input into FishNet's held idle input (FISHMMO EDIT, ReplicateIdle): an owner standing still
		/// stops sending the same input every tick, and the server repeats it meanwhile. Registered on both sides before any
		/// replicate runs; the rule is the same on both, which is what makes a held tick identical to the owner's own.
		/// </summary>
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
		internal static void RegisterHeldInput()
		{
			ReplicateIdle<CharacterReplicateData>.CanHold = data => IsInertInput(data);
			ReplicateIdle<CharacterReplicateData>.SameInput = (a, b) => SameHeldInput(a, b);
			ReplicateIdle<CharacterReplicateData>.CanHoldNow = behaviour => !(behaviour is CharacterPredictionController controller && controller.CastInProgress);
		}

		/// <summary>The view claim of the last input this owner built, for <see cref="KeepIdleViewClaim"/>.</summary>
		private ushort lastViewTickOffset;
		private byte lastViewTickFraction;
		private byte lastViewOffsetTicks;
		private byte lastViewOffsetFraction;
		private bool hasLastViewClaim;

		/// <summary>
		/// Owner: while nothing can use the view claim, the input keeps the last one, so an idle input repeats.
		/// </summary>
		/// <remarks>
		/// The claim (the tick this client was drawing) carries the frame's lateness past the tick boundary, which changes
		/// from frame to frame at any frame rate that does not divide the tick rate (75, 144, 165, uncapped), and the timing's
		/// small clock adjustments move it too. An idle player's input then changed every few ticks, so it was sent every
		/// tick and the server never saw the two repeats it holds on. The claim is only read to rewind other characters for
		/// this character's hits: with no cast in progress and nothing of its in flight there is nothing to rewind for, and
		/// the input that starts a cast carries a fresh claim.
		/// </remarks>
		private void KeepIdleViewClaim(ref CharacterReplicateData input)
		{
			bool claimUnused = IsInertInput(input) && !CastInProgress && !HasLiveAbilityObjects;
			if (claimUnused && hasLastViewClaim)
			{
				input.ViewTickOffset = lastViewTickOffset;
				input.ViewTickFraction = lastViewTickFraction;
				input.ViewOffsetTicks = lastViewOffsetTicks;
				input.ViewOffsetFraction = lastViewOffsetFraction;
				return;
			}
			lastViewTickOffset = input.ViewTickOffset;
			lastViewTickFraction = input.ViewTickFraction;
			lastViewOffsetTicks = input.ViewOffsetTicks;
			lastViewOffsetFraction = input.ViewOffsetFraction;
			hasLastViewClaim = true;
		}

		/// <summary>True while this character has an ability object of its own in the world (a projectile in flight).</summary>
		private bool HasLiveAbilityObjects
		{
			get
			{
				IAbilityController source = Abilities;
				return source != null && source.HasLiveObjects;
			}
		}

		/// <summary>
		/// True while this character's ability controller has a cast in progress: its input is then never held, on either
		/// side (<see cref="ReplicateIdle{T}.CanHoldNow"/>).
		/// </summary>
		/// <remarks>
		/// An input sent during a cast reads as inert (no keys, nothing queued), but repeating it is not harmless: every
		/// tick that runs counts the cast. Read from the STATE each peer already has, not sent: the owner asks its own
		/// predicted controller and keeps sending every tick of a cast; the server asks its own and, when a tick's input
		/// has not arrived, runs a blank tick, which the cast waits out (AbilityController.FreezesOnBlankTick). Where the
		/// two disagree for a moment it is safe in both directions: an owner that believes it is still casting only sends
		/// more, and a server still on a cast the owner has finished gets that cast's last inputs before the owner goes
		/// quiet.
		/// </remarks>
		internal bool CastInProgress
		{
			get
			{
				IAbilityController source = Abilities;
				return source != null && source.IsActivating;
			}
		}

		/// <summary>
		/// This character's ability controller, or null. Looked up on first use, on the main thread; a per-copy pass asks for
		/// it once there (<see cref="IPlayerCopyPass.Begin"/>) before its work reads it on a worker.
		/// </summary>
		public IAbilityController Abilities
		{
			get
			{
				if (!castSourceResolved)
				{
					castSourceResolved = true;
					castSource = GetComponent<IAbilityController>();
				}
				return castSource;
			}
		}

		private IAbilityController castSource;
		private bool castSourceResolved;

		/// <summary>
		/// True when two inputs are identical apart from their tick: every axis, flag, request, view claim and the exact aim.
		/// </summary>
		/// <remarks>
		/// Exact, not approximate: the server runs the held input in place of the owner's, so a repeat has to be the very
		/// input the owner ran. A camera turned by the smallest step changes the aim, and that input is sent.
		/// </remarks>
		internal static bool SameHeldInput(in CharacterReplicateData a, in CharacterReplicateData b)
		{
			return a.MoveAxisForward.Equals(b.MoveAxisForward) && a.MoveAxisRight.Equals(b.MoveAxisRight) &&
				a.MoveFlags == b.MoveFlags &&
				a.ViewOffsetTicks == b.ViewOffsetTicks && a.ViewOffsetFraction == b.ViewOffsetFraction &&
				a.ViewTickOffset == b.ViewTickOffset && a.ViewTickFraction == b.ViewTickFraction &&
				a.AimDirection.x.Equals(b.AimDirection.x) && a.AimDirection.y.Equals(b.AimDirection.y) && a.AimDirection.z.Equals(b.AimDirection.z) &&
				a.HeadingOffset == b.HeadingOffset && a.ConvergenceDistance == b.ConvergenceDistance &&
				a.AimOriginRight == b.AimOriginRight && a.AimOriginUp == b.AimOriginUp &&
				a.ActivationFlags == b.ActivationFlags && a.QueuedAbilityID == b.QueuedAbilityID &&
				a.EquipmentRequest == b.EquipmentRequest && a.EquipmentIndex == b.EquipmentIndex &&
				a.HitClaimVictim == b.HitClaimVictim && a.HitClaimSpawnAge == b.HitClaimSpawnAge && a.HitClaimObject == b.HitClaimObject;
		}

		/// <summary>
		/// An input that moves nothing and asks for nothing: no axes, no move flag, no activation flag, nothing queued, no
		/// equipment request. The aim may be anything: turning the camera turns the character, and the state then differs.
		/// </summary>
		internal static bool IsInertInput(in CharacterReplicateData input)
		{
			const int actualData = 1 << (int)KCCMoveFlags.IsActualData;
			const int actualAbilityData = 1 << (int)AbilityActivationFlags.IsActualData;
			return input.MoveAxisForward == 0f && input.MoveAxisRight == 0f &&
				(input.MoveFlags & ~actualData) == 0 &&
				(input.ActivationFlags & ~actualAbilityData) == 0 &&
				input.QueuedAbilityID == 0 && input.EquipmentRequest == 0 &&
				// One-shot requests: an input carrying one asks for something, and must never be run again as a repeat.
				input.ConvergenceDistance == 0 && input.HitClaimVictim == 0;
		}

		/// <summary>
		/// Whether a reconcile may be skipped because it would tell an idle owner nothing new.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A standing player costs a reconcile on every flush tick, each one repeating the last. All of these must hold
		/// to skip one:
		/// </para>
		/// <list type="bullet">
		/// <item>No one-shot report (Denied, NoSpawn) rides it.</item>
		/// <item>The server has run <see cref="QuietInertTicks"/> ticks of the owner's real input, all of it inert, so the owner
		/// predicted the same nothing; a key pressed against a wall is input, and keeps every reconcile flowing.</item>
		/// <item>Its full serialization is byte for byte the last one sent, and that one was sent
		/// <see cref="QuietConfirmations"/> times in a row, so even a lost packet left the owner with the settled state.</item>
		/// <item>The last one sent is less than <see cref="QuietKeepaliveTicks"/> old.</item>
		/// </list>
		/// <para>
		/// Anything that changes the state (regeneration, a buff ticking down, damage, a turn of the camera) makes the bytes
		/// differ and goes out at once, exactly as before.
		/// </para>
		/// </remarks>
		internal static bool ShouldSkipQuietReconcile(bool oneShotReport, int inertStreak, int identicalSends, bool sameAsLastSent, uint ticksSinceLastSent)
		{
			return !oneShotReport &&
				inertStreak >= QuietInertTicks &&
				identicalSends >= QuietConfirmations &&
				sameAsLastSent &&
				ticksSinceLastSent < QuietKeepaliveTicks;
		}

		/// <summary>
		/// Decides <see cref="ShouldSkipQuietReconcile"/> for this tick's reconcile, and records it as sent when it is not skipped.
		/// </summary>
		private bool IsQuietReconcile(ref CharacterReconcileData data, uint tick)
		{
			int flags = data.UnpackFlags;
			bool oneShot = flags.IsFlagged(AbilityActivationFlags.Denied) || flags.IsFlagged(AbilityActivationFlags.NoSpawn);
			if (!QuietReconciles || oneShot || inertInputStreak == 0)
			{
				identicalReconcileSends = 0;
				lastReconcileSentTick = tick;
				hasLastQuietData = false;
				return false;
			}

			bool same = hasLastQuietData && SameOnTheWire(in data, in lastQuietData);
			uint sinceSent = lastReconcileSentTick == TimeManager.UNSET_TICK ? uint.MaxValue : tick - lastReconcileSentTick;
			if (ShouldSkipQuietReconcile(false, inertInputStreak, identicalReconcileSends, same, sinceSent))
			{
				return true;
			}
			// An idle owner's reconcile that has to go because the state moved: note what moved (simulate report).
			if (!same && inertInputStreak >= QuietInertTicks && hasLastQuietData)
			{
				NoteQuietMiss(in data, in lastQuietData);
			}
			lastQuietData = data;
			hasLastQuietData = true;

			identicalReconcileSends = same ? identicalReconcileSends + 1 : 1;
			lastReconcileSentTick = tick;
			return false;
		}

		/// <summary>
		/// Whether two reconciles' full serializations are the same bytes: from their values where those settle it, which is
		/// nearly always, else by writing both (main thread).
		/// </summary>
		internal static bool SameOnTheWire(in CharacterReconcileData a, in CharacterReconcileData b)
		{
			switch (ReconcileDataCompare.CompareWire(in a, in b))
			{
				case ReconcileDataCompare.Wire.Same:
					return true;
				case ReconcileDataCompare.Wire.Different:
					return false;
			}
			return SameBytes(in a, in b);
		}

		/// <summary>Writes both reconciles in full and compares the bytes.</summary>
		internal static bool SameBytes(in CharacterReconcileData a, in CharacterReconcileData b)
		{
			PooledWriter first = WriterPool.Retrieve();
			PooledWriter second = WriterPool.Retrieve();
			// Serialized only to compare: not a wire write for the simulate report's counters.
			ReconcileWireStats.NotOnTheWire++;
			try
			{
				first.WriteCharacterReconcileData(a);
				second.WriteCharacterReconcileData(b);
				return first.GetArraySegment().AsSpan().SequenceEqual(second.GetArraySegment().AsSpan());
			}
			finally
			{
				ReconcileWireStats.NotOnTheWire--;
				WriterPool.Store(first);
				WriterPool.Store(second);
			}
		}
		#endregion

		/// <summary>
		/// Whether the server sends this tick's reconcile: on every tick it flushes outgoing data, and on any tick whose
		/// reconcile carries a one-shot report.
		/// </summary>
		/// <remarks>
		/// <para>
		/// With a send interval of 2 two reconciles left in each packet and the owner used only the newer: the older was
		/// 36 bytes of nothing, a third of the owner's own traffic. The one sent is for the tick the packet leaves on, so the
		/// owner corrects from the same state as before, no later. With an interval of 1 every tick is sent, as before.
		/// </para>
		/// <para>
		/// <b>One-shot reports are never skipped.</b> A reconcile can carry an event that belongs to its own tick and is
		/// consumed when it is built: an activation the server denied (Denied) and a predicted spawn the server did not make
		/// (NoSpawn, which only means anything on the tick it describes). Dropping that tick's reconcile would drop the
		/// report, and the owner would keep a ghost projectile or a cast the server refused.
		/// </para>
		/// </remarks>
		internal static bool ShouldSendReconcile(int abilityFlags, uint tick, byte sendInterval)
		{
			if (sendInterval <= 1 || tick % sendInterval == 0)
			{
				return true;
			}
			return abilityFlags.IsFlagged(AbilityActivationFlags.Denied) || abilityFlags.IsFlagged(AbilityActivationFlags.NoSpawn);
		}

		/// <summary>
		/// Reconcile method: runs all <see cref="IPredictableController.OnReconcile"/> calls in order
		/// to restore state from the server's authoritative reconcile data.
		/// </summary>
		/// <param name="rd">The reconcile data from the server.</param>
		/// <param name="channel">The network channel.</param>
		[Reconcile]
		private void Reconcile(CharacterReconcileData rd, Channel channel = Channel.Unreliable)
		{
			for (int i = 0; i < controllers.Length; i++)
			{
				controllers[i].OnReconcile(rd, channel);
			}
		}
	}
}