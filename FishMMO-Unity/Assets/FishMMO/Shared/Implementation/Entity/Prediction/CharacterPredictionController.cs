using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Core;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Interest;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Unified prediction controller that replaces per-subsystem replicate/reconcile.
	/// Discovers all <see cref="IPredictableController"/> components on the same GameObject,
	/// sorts them by <see cref="IPredictableController.Order"/>, and drives them through
	/// the character's main Nucleus system: the tick's input as Predict members
	/// (<see cref="CharacterReplicateDataComponent"/>), the tick's result as Validate members
	/// (<see cref="CharacterReconcileDataComponent"/>, <see cref="KinematicCharacterMotorStateComponent"/>,
	/// <see cref="CharacterMotorPoseComponent"/>). Nucleus sends, compares, restores and replays them; this controller
	/// still runs every part in FishMMO's order.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One system, one order.</b> A part may sit on a system of its own, but the parts never step themselves for
	/// prediction: this controller calls them, in
	/// <see cref="IPredictableController.Order"/>, from its own fixed updates (<see cref="OnEarlyFixedUpdate"/>,
	/// <see cref="OnLateFixedUpdate"/>) and its restore hooks (<see cref="OnReplayStarting"/>,
	/// <see cref="OnServerValuesRestored"/>).
	/// </para>
	/// <para>
	/// <b>Authoring.</b> Placed on every character prefab with <c>SystemLink.First</c> (set by the phase 6 prefab
	/// conversion), so its four components join the character's main system, the one <see cref="BaseCharacter"/> declares:
	/// one client-state channel, one echo, one carry-forward and one restore for the whole frame. Its lifecycle comes from
	/// the character under FishMMO's names (<see cref="ICharacterPart"/>, <see cref="CharacterParts.Forward"/>).
	/// </para>
	/// <para>
	/// <b>Dynamic components:</b> The sorted <see cref="IPredictableController"/> array
	/// is built in <c>Awake</c> and once more at the object's first network start, after every
	/// Awake on the object, so a module's controller added as a <see cref="CharacterPart"/> by
	/// <c>BaseCharacter.Awake</c> takes part (the Items module's equipment). Components added
	/// later than that do not participate in the prediction pipeline.
	/// </para>
	/// </remarks>
	public partial class CharacterPredictionController : NucleusBehaviour<NetworkSystem, CharacterReplicateDataComponent, CharacterReconcileDataComponent, KinematicCharacterMotorStateComponent, CharacterMotorPoseComponent>,
		ICharacterPart, IServerStepStaged, IServerStepWaker, IPlayerStepped, IAfterParallelStep
	{
		/// <summary>
		/// Snapshot of the local tick (<see cref="NetworkLoopManager.Tick"/>, the server's own on the server) captured by the
		/// pre-tick and again by each live step, before any controller runs. This is the raw local tick, NOT a
		/// replicate-domain tick. Consumers that require a replicate-domain tick must translate this value via the
		/// appropriate controller helpers (e.g., <c>ResolveAuthoritativeTick</c> on target controllers).
		/// Used by external consumers (e.g., <see cref="AbilityObject"/>) to avoid callback-order drift
		/// between systems.
		/// </summary>
		public uint CurrentLocalTickSnapshot
		{
			get => IsNapping ? LiveTick : currentLocalTickSnapshot;
			private set => currentLocalTickSnapshot = value;
		}
		private uint currentLocalTickSnapshot = NetworkLoopManager.UnsetTick;

		/// <summary>
		/// Snapshot of the replicate input tick captured at the start of the current
		/// <see cref="Replicate"/> pass: the controlling client's tick (on the server, Nucleus's
		/// <see cref="SimulationContext.RemoteTick"/>; during a replay, the replayed tick). Controllers that receive callbacks
		/// before their own ordered <c>OnReplicate</c> has run can use this as the current
		/// replicate-domain reference instead of projecting elapsed raw local tick
		/// time into prediction state.
		/// </summary>
		public uint CurrentReplicateTickSnapshot { get; private set; } = NetworkLoopManager.UnsetTick;

		/// <summary>
		/// Best available replicate-domain tick for the upcoming <see cref="Replicate"/>
		/// pass, captured during the pre-tick (<see cref="NetworkLoopSteps.EarlyStateUpdate"/>) before any system's fixed
		/// update can run. This closes the window where ability objects or region callbacks execute before this
		/// controller's own step and would otherwise observe
		/// the previous tick's <see cref="CurrentReplicateTickSnapshot"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// On the server a remote client's tick is only known at its step (<see cref="SimulationContext.RemoteTick"/>), so a
		/// player's pending tick is the one after its last (<see cref="NextReplicateTick"/>).
		/// </para>
		/// <para>
		/// A napping NPC (<see cref="ServerStepSchedule"/>) answers the live tick: it is the tick its next step
		/// would run, exactly what its pre-tick would have published, so a buff landing on it is stamped as it would be on
		/// an awake one.
		/// </para>
		/// </remarks>
		public uint PendingReplicateTickSnapshot
		{
			get => IsNapping ? LiveTick : pendingReplicateTickSnapshot;
			private set => pendingReplicateTickSnapshot = value;
		}
		private uint pendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;

		/// <summary>
		/// Server: how far the replicate-domain tick of this player's last step ran ahead of the server's own tick, while a
		/// remote client drove it (<see cref="SimulationContext.RemoteTick"/> less <see cref="StepDelta.Tick"/>).
		/// </summary>
		/// <remarks>
		/// <para>
		/// A controlling client chooses its own tick numbers, and every timer the parts keep (buff expiry and periodic ticks,
		/// cooldowns, regeneration, a cast) is stamped in them. When the controller is cleared (a body left lingering in
		/// combat) the server steps the character with no input, and those steps keep counting in the same numbers: the
		/// server tick plus this offset, the ticks the client would have sent. So every timer runs on as if the client's input
		/// had simply stopped arriving, with nothing to convert.
		/// </para>
		/// <para>Unset (<see cref="hasControllerTickOffset"/> false) for a character no client has driven since it spawned.</para>
		/// </remarks>
		private int controllerTickOffset;
		private bool hasControllerTickOffset;

		/// <summary>
		/// Server: the replicate-domain tick of a player step no client drives at server tick <paramref name="serverTick"/>:
		/// the server's own tick, carried on in the last controller's numbers when a client drove the character before
		/// (<see cref="controllerTickOffset"/>).
		/// </summary>
		private uint UncontrolledReplicateTick(uint serverTick)
		{
			if (!hasControllerTickOffset || serverTick == NetworkLoopManager.UnsetTick)
			{
				return serverTick;
			}
			uint tick = unchecked((uint)((long)serverTick + controllerTickOffset));
			// Never the unset value: that reads as "no tick" to every part.
			return tick != NetworkLoopManager.UnsetTick ? tick : unchecked(tick + 1u);
		}

		/// <summary>The local tick now (the server's on the server), or unset without a network loop.</summary>
		private uint LiveTick
		{
			get
			{
				NetworkLoopManager networkLoopManager = NetworkLoopManager;
				return networkLoopManager is not null ? networkLoopManager.Tick : NetworkLoopManager.UnsetTick;
			}
		}

		/// <summary>
		/// The opposite end's tick the step running now pairs with (Nucleus's <see cref="SimulationContext.RemoteTick"/>): on
		/// the server, the controlling client's tick its input was written on; on a client, the server tick of the state it
		/// applied. <see cref="NetworkLoopManager.UnsetTick"/> when there is none. Set at the start of every simulated step.
		/// </summary>
		internal uint CurrentRemoteTick { get; private set; } = NetworkLoopManager.UnsetTick;

		/// <summary>
		/// The tick pairing of the last predicted step, for <see cref="Weather.WeatherExposureTick"/>: its client tick
		/// (<see cref="ClientStateTick"/>) and the server tick that input is run at (<see cref="ServerStateTick"/>), so an
		/// input tick maps to the server's as <c>ServerStateTick + (inputTick - ClientStateTick)</c>, live and in replay alike.
		/// Recorded on every step of the controlling client from what the server says
		/// (<see cref="CharacterReconcileDataComponent.ServerLead"/>), and before it has, on every replayed one; unset
		/// (<see cref="NetworkLoopManager.UnsetTick"/>) until the first, and again when the character stops.
		/// </summary>
		internal uint ClientStateTick { get; private set; } = NetworkLoopManager.UnsetTick;

		/// <inheritdoc cref="ClientStateTick"/>
		internal uint ServerStateTick { get; private set; } = NetworkLoopManager.UnsetTick;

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
		/// value from the most recent replicate, because a tick whose input did not arrive carries
		/// none at all.
		/// </para>
		/// </remarks>
		public byte CurrentViewOffsetTicks { get; private set; }

		/// <summary>
		/// The sub-tick remainder of <see cref="CurrentViewOffsetTicks"/>, in 1/256ths of a tick.
		/// </summary>
		public byte CurrentViewOffsetFraction { get; private set; }

		/// <summary>
		/// The latched input's own tick (the controlling client's tick domain; <see cref="SimulationContext.RemoteTick"/> on the
		/// server), which the exact view tick is an offset from.
		/// </summary>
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
		/// Gating input on <c>IsOwner</c> (the client controlling the character) therefore left monsters with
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
		/// "the controlling client".
		/// </summary>
		public bool HasInputAuthority => serverDrivenInput ? IsServerStarted : IsOwner;

		/// <summary>Writes one tick's input for a player the server drives itself (<see cref="ServerInput"/>).</summary>
		/// <param name="tick">The server tick the input is for.</param>
		/// <param name="input">The input to fill; it starts empty.</param>
		public delegate void ServerInputWriter(uint tick, ref CharacterReplicateData input);

		/// <summary>
		/// Server: the input of a player no client controls, written on each of its ticks; null for every real player, whose
		/// client writes it. The staff load test's connected players are driven through it. Cleared when the object leaves the
		/// network, so a pooled body never keeps it.
		/// </summary>
		public ServerInputWriter ServerInput { get; set; }

		/// <summary>
		/// Discovers all <see cref="IPredictableController"/> components on this GameObject,
		/// sorts them by <see cref="IPredictableController.Order"/>, and caches the sorted array; finds the character.
		/// </summary>
		protected override void Awake()
		{
			DiscoverControllers();
			FindCharacter();
			base.Awake();
		}

		/// <summary>True once <see cref="FindCharacter"/> has run.</summary>
		private bool characterFound;

		/// <summary>
		/// Finds the character and what this controller reads of it, once: from <see cref="Awake"/>, or from the first
		/// lifecycle call when the character forwards one before this behaviour has woken (the character runs its starts
		/// at the end of its own <c>Awake</c>, which may come first).
		/// </summary>
		private void FindCharacter()
		{
			if (characterFound)
			{
				return;
			}
			characterFound = true;
			// An NPC — monster, townsperson or pet — is driven by the server's brain on every peer.
			serverDrivenInput = GetComponent<NPC>() != null;
			TryGetComponent(out simulatedCharacter);
			// Cast once: the player step is looked up twice per player per tick.
			linkedCharacter = simulatedCharacter as IEntityLinked;
			host = simulatedCharacter as BaseCharacter;
			TryGetComponent(out kccPlayer);
			TryGetComponent(out smoother);
		}

		/// <summary>
		/// The character, whose network state this controller reads (as a part reads its <c>Host</c>): this behaviour's own
		/// system link may not exist yet when the character forwards a start. Null on an object that is not a character.
		/// </summary>
		private BaseCharacter host;

		/// <summary>The character's motor, or null (an NPC its agent moves): what an observer places at the server's pose.</summary>
		private KCCPlayer kccPlayer;

		/// <summary>The smoother drawing the character between ticks, or null: cut, not slid, after a teleport (<see cref="GraphicalSmootherSnap"/>).</summary>
		private Nucleus.Integrations.Unity.Components.GraphicalSmoother smoother;

		/// <summary>A client: where the character stood at the end of its last live (or observed) tick, to tell a teleport from a step.</summary>
		private Vector3 lastTickPosition;

		/// <summary>A client: true once <see cref="lastTickPosition"/> holds a tick of this life.</summary>
		private bool hasLastTickPosition;

		/// <summary>
		/// A client, once a live or observed tick has placed the character: asks for its graphic to be cut to the new pose
		/// rather than slid when the tick moved it further than a step can (<see cref="GraphicalSmootherSnap.Distance"/>) — a
		/// teleport the owner learnt from a reconcile, or one an observer learnt from the pose.
		/// </summary>
		/// <param name="position">Where the tick left the character.</param>
		private void NoteTickPosition(Vector3 position)
		{
			if (hasLastTickPosition && smoother is not null && (position - lastTickPosition).sqrMagnitude > GraphicalSmootherSnap.DistanceSquared)
			{
				GraphicalSmootherSnap.Request(smoother);
			}
			lastTickPosition = position;
			hasLastTickPosition = true;
		}

		/// <summary>The character's <see cref="BaseCharacter.IsServerStarted"/>; false without a character.</summary>
		private bool IsServerStarted => host is not null && host.IsServerStarted;

		/// <summary>The character's <see cref="BaseCharacter.IsClientStarted"/>; false without a character.</summary>
		private bool IsClientStarted => host is not null && host.IsClientStarted;

		/// <summary>The character's <see cref="BaseCharacter.IsOwner"/> (this client controls it); false without a character.</summary>
		private bool IsOwner => host is not null && host.IsOwner;

		/// <summary>The character's <see cref="BaseCharacter.IsSpawned"/>; false without a character.</summary>
		private bool IsSpawned => host is not null && host.IsSpawned;

		/// <summary>The character's network loop, or null.</summary>
		private NetworkLoopManager NetworkLoopManager => host is not null ? host.NetworkLoopManager : null;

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

		/// <summary>Nothing: this controller reads the character's roles through the character itself (<see cref="host"/>).</summary>
		public void NoteNetworkRole(bool serverStarted) { }

		/// <summary>
		/// Settles the controllers, keeps a client from predicting an NPC, and joins the server's schedules: an NPC the
		/// NPCs' (<see cref="ServerStepSchedule"/>), a player the players' (<see cref="PlayerTickSchedule"/>). A client joins
		/// none: its pre-tick is its own (<see cref="OnEarlyStateUpdate"/>) and its steps are Nucleus's fixed updates.
		/// </summary>
		public void OnStartNetwork()
		{
			FindCharacter();

			/* Once more, now that every Awake on the object has run: a module's predicted controller is a CharacterPart that
			 * BaseCharacter.Awake adds (the Items module's equipment), and the two Awakes run in no fixed order, so the first
			 * look could miss it. Once per object; a pooled object keeps its components. */
			if (!controllersSettled)
			{
				DiscoverControllers();
				controllersSettled = true;
			}

			NetworkSystem networkSystem = host is not null ? host.NetworkSystem : null;

			/* A client never runs an NPC (ResolveTickMode: its brain runs on the server only), so observer prediction of one
			 * would only have Nucleus simulate and replay a system nothing steps here: off, whatever was set. On the server the
			 * setting only decides whether its frame is recorded (OnLateFixedUpdate). */
			if (serverDrivenInput && !IsServerStarted && networkSystem is not null && networkSystem.ObserverPredictionEnabled)
			{
				networkSystem.ObserverPredictionEnabled = false;
			}

			/* An AI character must have no controlling connection so the server alone drives it. With one, Nucleus simulates
			 * its system on that client's ticks and takes its input from that client, which does not run the brain, so the
			 * server's decisions never reach the character and the NPC can never act. This is silent at runtime, hence the
			 * warning. */
			if (serverDrivenInput && IsServerStarted && host.Owner is not null)
			{
				FishMMO.Logging.Log.Warning(
					"CharacterPredictionController",
					$"AI character '{gameObject.name}' was spawned with a controlling connection " +
					$"(connection {host.Owner.Key()}). Server-side AI input will be ignored and the " +
					"character will never act. Spawn AI characters without a controller.");
			}

			/* An NPC on the server steps from the shared schedule, which lets it sleep out of the tick until its controllers
			 * next have work; a player on the server steps around the players' schedule's batch. */
			if (serverDrivenInput && IsServerStarted)
			{
				stepSchedule = ServerStepSchedule.For(NetworkLoopManager);
			}
			if (stepSchedule != null)
			{
				napPhase = networkSystem is not null ? unchecked((int)networkSystem.Id) : 0;
				nextServerStepDue = ServerStepDue.Now;
				hasLastControllersTick = false;
				BindTimedControllers(this);
				stepSchedule.Add(this);
			}
			// A player on the server steps around the players' schedule (one batch for all of them); a client has its own.
			else if (IsServerStarted && NetworkLoopManager != null)
			{
				playerSchedule = PlayerTickSchedule.For(NetworkLoopManager);
				playerSchedule.Add(this);
			}
		}

		/// <summary>The players' schedule this character steps around on the server; null for an NPC and on a client.</summary>
		private PlayerTickSchedule playerSchedule;

		int IPlayerStepped.PlayerScheduleIndex { get; set; } = PlayerTickSchedule.Unscheduled;

		/// <summary>The scene it stands in, read from the engine.</summary>
		UnityEngine.SceneManagement.Scene IPlayerStepped.StepScene => gameObject.scene;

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
		void IPlayerStepped.ScheduledPreTick() => PreTick();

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
		}

		/// <summary>
		/// After the player-state stage: the rest of the held tick's controllers. Its frame is recorded by the player's own late
		/// step (<see cref="OnLateFixedUpdate"/>), which runs after the schedule's.
		/// </summary>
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
			PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
		}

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
			step.ServerTick = LiveTick;
			step.Tick = tick;
			step.State = (int)state;
			step.Created = state.ContainsCreated() ? (byte)1 : (byte)0;
			step.Batched = !IsClientStarted && !state.ContainsReplayed() ? (byte)1 : (byte)0;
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
			RunControllers(index + 1, controllers.Length, ref deferredInput, deferredState);
		}

		/// <summary>Part of a held tick: its controllers from <paramref name="from"/> up to <paramref name="until"/>, on a batched step only those awake or due.</summary>
		private void RunHeldControllers(int from, int until)
		{
			if (stepBatched)
			{
				RunBatchedControllers(from, until, ref deferredInput, deferredState);
			}
			else
			{
				RunControllers(from, until, ref deferredInput, deferredState);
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
		private void RunBatchedControllers(int from, int until, ref CharacterReplicateData input, ReplicateState state)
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
						controllers[i].OnReplicate(ref input, state);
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
		private bool RunControllers(int from, int until, ref CharacterReplicateData input, ReplicateState state)
		{
			for (int i = from; i < until; i++)
			{
				/* One controller's failure stays its own. This runs inside a shared tick (the server's NPC schedule, the
				 * players' batch): an exception escaping here skipped every character after this one for that tick — every
				 * other character's prediction tick. On 11-16 a pet with no ability spawner threw on each cast (1,438 times),
				 * and while it fought, the wolves' attacks never resolved, so no hit landed on the player or the pet. */
				try
				{
					controllers[i].OnReplicate(ref input, state);
				}
				catch (Exception ex)
				{
					ReportReplicateFailure(controllers[i], ex);
				}
				if ((i < PlayerStateSleepSet.MaxControllers ? ((deferMask >> i) & 1u) != 0u : defers[i]) && MotorStepBatch.TakeRequest())
				{
					// Its motor is held for the batch: the rest of this replicate runs once the batch has stepped.
					MotorStepBatch.DeferAllowed = false;
					deferredController = i;
					heldMotor = (IDeferredMotorStep)controllers[i];
					deferredInput = input;
					deferredState = state;
					// The schedule's finishing pass calls this player (PlayerWalk.Rows marks only what holds).
					playerSchedule?.NoteHeldMotor(this);
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Registers this character for per-observer streaming (density-scaled range and the
		/// full-rate observer cap; see <see cref="ObserverStreamingRegistry"/>), and an NPC for the moves of its observers.
		/// </summary>
		public void OnStartServer()
		{
			FindCharacter();
			if (simulatedCharacter is not null && host is not null)
			{
				ObserverStreamingRegistry.Register(host.NetworkObject, simulatedCharacter);
			}
			NetworkSystem networkSystem = host is not null ? host.NetworkSystem : null;
			if (stepSchedule != null && networkSystem is not null && interestSystem is null)
			{
				networkSystem.InterestChanged += OnInterestChanged;
				interestSystem = networkSystem;
			}
			if (serverDrivenInput && kccPlayer is null && Component3 is not null)
			{
				// An NPC's pose from its first state on, not the last life's (pooled) or none: observers place it by this.
				Component3.Position.Value = transform.position;
				Component3.Rotation.Value = transform.rotation;
			}
		}

		/// <summary>Removes this character from per-observer streaming.</summary>
		public void OnStopServer()
		{
			if (host is not null)
			{
				ObserverStreamingRegistry.Unregister(host.NetworkObject);
			}
			if (interestSystem is not null)
			{
				interestSystem.InterestChanged -= OnInterestChanged;
				interestSystem = null;
			}
		}

		/// <summary>Nothing: the client's start needs nothing of this controller.</summary>
		public void OnStartClient() { }

		/// <summary>Nothing: the client's stop needs nothing of this controller.</summary>
		public void OnStopClient() { }

		/// <summary>Nothing: a client's change of controller needs nothing of this controller (the server's is <see cref="OnControllerChanged"/>).</summary>
		public void OnOwnershipClient(Connection prevOwner) { }

		/// <summary>Nothing: <see cref="OnStopNetwork"/> already left the character ready for the next spawn from the pool.</summary>
		public void ResetState(bool asServer) { }

		/// <summary>
		/// Leaves the schedules and resets all tick snapshots to unset.
		/// </summary>
		public void OnStopNetwork()
		{
			LeavePosePass();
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
			}
			/* Stopped between the schedule's passes (despawned by another player's tick): a held motor still finishes its
			 * movement, so the controller is not left mid-step for the next spawn from the pool; the controllers after it
			 * and the frame are not run for an object that has left the game. */
			if (deferredController >= 0)
			{
				int index = deferredController;
				deferredController = -1;
				deferredInput = default;
				try
				{
					heldMotor.FinishDeferredMotor();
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
			CurrentLocalTickSnapshot = NetworkLoopManager.UnsetTick;
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			CurrentRemoteTick = NetworkLoopManager.UnsetTick;
			ClientStateTick = NetworkLoopManager.UnsetTick;
			ServerStateTick = NetworkLoopManager.UnsetTick;
			// The next life's ticks are its own controller's, or the server's.
			controllerTickOffset = 0;
			hasControllerTickOffset = false;
			// The next life's first tick is a spawn, not a move.
			hasLastTickPosition = false;
			// Every controller awake for the next spawn from the pool.
			sleeps.WakeAll();
			ClearViewOffset();
		}

		/// <summary>
		/// Drops the latched view offset when this object changes hands, on the server.
		/// </summary>
		/// <remarks>
		/// The offset describes ONE connection's latency, and <see cref="CaptureViewOffset"/> holds the
		/// last measured value across input gaps on purpose. That makes it stale rather than merely
		/// absent when the connection behind it changes, so the two places the connection can change —
		/// a new controller, and a pooled object's despawn — clear it rather than letting the next controller
		/// inherit the previous one's latency until its first input arrives.
		/// </remarks>
		/// <param name="previousControllerConnection">The connection that controlled this object before, or null.</param>
		/// <param name="currentControllerConnection">The connection that controls it now, or null.</param>
		protected override void OnControllerChanged(Connection previousControllerConnection, Connection currentControllerConnection)
		{
			if (!IsServerStarted)
			{
				return;
			}
			ClearViewOffset();
		}

		/// <summary>The system whose <see cref="NetworkSystem.InterestChanged"/> this NPC is subscribed to, or null.</summary>
		private NetworkSystem interestSystem;

		/// <summary>An NPC a player can now see steps again: a new observer's state (its resource interest, the first
		/// pushes) is settled by a step.</summary>
		private void OnInterestChanged(Connection connection, InterestMembership previousInterestMembership, InterestMembership currentInterestMembership)
		{
			// Interest is resolved for every lane at once, and the schedule is the whole server's.
			if (currentInterestMembership == InterestMembership.Streamed && stepSchedule != null && IsNapping && !NetworkLanes.AfterParallel(this))
			{
				WakeServerStep();
			}
		}

		/// <inheritdoc/>
		void IAfterParallelStep.AfterParallelStep()
		{
			if (recordedBeside > 0)
			{
				// Once for each time it asked, as the frames were recorded.
				recordedBeside--;
				FinishRecordOnMain();
				return;
			}
			if (heldSteps != null && heldSteps.Count > 0)
			{
				RunHeldSteps();
				return;
			}
			// Asked for a second step of the same tick, which the first call took too.
			if (stepSchedule != null)
			{
				WakeServerStep();
			}
		}

		/// <summary>The pose observers are sent, which on the server holds where the character stands after every tick; null before the system links.</summary>
		internal CharacterMotorPoseComponent Pose => Component3;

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
		/// Client: the pre-tick (<see cref="NetworkLoopSteps.EarlyStateUpdate"/>), before any system's fixed update. On the
		/// server the schedules run it (<see cref="IPlayerStepped.ScheduledPreTick"/>, <see cref="IServerStepped.ServerPreTick"/>).
		/// </summary>
		/// <param name="stepDelta">The step's timing.</param>
		protected override void OnEarlyStateUpdate(StepDelta stepDelta)
		{
			if (playerSchedule != null || stepSchedule != null)
			{
				return;
			}
			PreTick();
		}

		/// <summary>
		/// Called before each tick. Captures the current local tick and computes the pending
		/// replicate-domain tick for the upcoming <see cref="Replicate"/> pass.
		/// </summary>
		private void PreTick()
		{
			// Read once: each read of the loop goes through the character.
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (networkLoopManager is null)
			{
				CurrentLocalTickSnapshot = NetworkLoopManager.UnsetTick;
				CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
				PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
				return;
			}

			uint previousReplicateTick = CurrentReplicateTickSnapshot;
			uint localTick = networkLoopManager.Tick;
			CurrentLocalTickSnapshot = localTick;
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			PendingReplicateTickSnapshot = ResolvePendingReplicateTick(previousReplicateTick, localTick);
		}

		/// <summary>
		/// Resolves the best available replicate-domain tick for the upcoming replicate pass.
		/// Where this peer's own tick is the input's (the controlling client, and the server for a character no client
		/// drives), returns <paramref name="localTick"/>; otherwise extrapolates from the previous tick, since a remote
		/// client's tick is only known at its step (<see cref="SimulationContext.RemoteTick"/>).
		/// </summary>
		/// <param name="previousReplicateTick">The replicate tick from the previous pass.</param>
		/// <param name="localTick">This peer's tick now.</param>
		/// <returns>The resolved replicate tick, or <see cref="NetworkLoopManager.UnsetTick"/> if unavailable.</returns>
		private uint ResolvePendingReplicateTick(uint previousReplicateTick, uint localTick)
		{
			// Server-driven AI characters resolve against the server's own tick even when a
			// client controls the object, because the server is what produces their input.
			if (IsOwner || (IsServerStarted && serverDrivenInput))
			{
				return localTick;
			}
			if (IsServerStarted && host.Owner is null)
			{
				// A player no client drives: the server's tick, in the last controller's numbers (UncontrolledReplicateTick).
				return UncontrolledReplicateTick(localTick);
			}
			return NextReplicateTick(previousReplicateTick);
		}

		/// <summary>How this peer runs this character each tick (see <see cref="ResolveTickMode"/>).</summary>
		public enum TickMode
		{
			/// <summary>Nucleus prediction: the controller predicts itself, the server runs the controller's input and Nucleus reconciles.</summary>
			Predicted,
			/// <summary>The server alone simulates it: an NPC. No replicate, no reconcile.</summary>
			ServerSimulated,
			/// <summary>Nothing to simulate here: a character this client does not control, shown by its pose and observer pushes.</summary>
			Observed,
		}

		/// <summary>
		/// Who simulates a character on this peer.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Prediction is the controlling client's feature. An NPC has no controller, and nobody predicts it: its brain and
		/// every controller run on the server only, so the server steps it directly (<see cref="ServerStepSchedule"/>), and
		/// ignores Nucleus's steps of its system. Observers see it as they see another player: by its pose, state through
		/// the controllers' observer pushes (<see cref="IPredictableController.OnServerTick"/>).
		/// </para>
		/// <para>
		/// A client runs nothing for a character it does not control while observer prediction is off
		/// (<see cref="NetworkSystem.ObserverPredictionEnabled"/>). With it on, the observed character is predicted again.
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
		/// The character's step, Nucleus's early fixed update of its system: its input, then every controller in order, the
		/// way <see cref="ResolveTickMode"/> says (predicted, simulated by the server alone, or not at all).
		/// </summary>
		/// <remarks>
		/// <para>
		/// The input comes from where the tick's pass says: written by the controlling client (and the host for its own
		/// player) from the parts' <see cref="IPredictableController.PopulateInput"/>; read back from the Predict members on
		/// a replay (the replayed tick's history) and on the server for a remote client's tick (what that client sent, or,
		/// when it did not arrive, the last tick's carried forward with its one-tick presses cleared, or nothing).
		/// </para>
		/// <para>
		/// Its tick is the controlling client's (<see cref="SimulationContext.RemoteTick"/> on the server,
		/// <see cref="StepDelta.Tick"/> on a client). On the server the players' batch is collecting while this player's
		/// controllers run (<see cref="MotorStepBatch"/>): its motor and every part after it are held, and finished by the
		/// schedule's late passes (<see cref="FinishHeldTick"/>, <see cref="ResumeHeldTick"/>).
		/// </para>
		/// </remarks>
		/// <param name="stepDelta">The step's timing; its tick is the local one (the replayed one on a replay).</param>
		/// <param name="simulationContext">The pass the step belongs to and the opposite end's tick.</param>
		protected override void OnEarlyFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)
		{
			SimulationType simulationType = simulationContext.Type;
			if (simulationType == SimulationType.None)
			{
				// A character this client only observes runs nothing; what its step leaves: the local tick, no replicate tick,
				// and the pending one spent.
				CurrentLocalTickSnapshot = stepDelta.Tick;
				CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
				PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
				return;
			}
			// Read once: this runs inside the system's own step.
			NetworkSystem networkSystem = NetworkSystem;
			bool isServer = IsStarted(NetworkRole.Server);
			bool isOwner = IsController(ControllerType.Client);
			if (ResolveTickMode(isServer, serverDrivenInput, isOwner, networkSystem.ObserverPredictionEnabled) != TickMode.Predicted)
			{
				// An NPC on the server steps from its schedule (IServerStepped); a character this client only observes runs nothing.
				return;
			}

			bool isReadOnly = NetworkLanes.InParallelStep;
			if (isReadOnly && !(isServer && networkSystem.IsSimulatedOnControllerTicks))
			{
				// Not a remote client's input to read: the whole step waits for the main thread.
				HoldStep(new HeldStep { IsWhole = true, StepDelta = stepDelta, Context = simulationContext });
				return;
			}

			CurrentRemoteTick = simulationContext.RemoteTick;
			if (!isServer)
			{
				/* The tick pairing, for the weather's input-tick mapping (WeatherExposureTick) and the posed world below: the server
				 * tick this very input is run at, as the server says. A replayed step's remote tick is not that: it is the tick of
				 * the state that had arrived, a round trip earlier, and a lift predicted by it stands where it was then. It serves
				 * until the server has said. */
				if (isOwner && Component1.TryGetServerTick(stepDelta.Tick, out uint runAt))
				{
					ClientStateTick = stepDelta.Tick;
					ServerStateTick = runAt;
				}
				else if (simulationType == SimulationType.Replayed)
				{
					ClientStateTick = stepDelta.Tick;
					ServerStateTick = simulationContext.RemoteTick;
				}
			}
			if (!isServer)
			{
				/* A client: the tick-posed world (ships, doors, pack ice) where it stood on the server tick this step runs at,
				 * live or replayed, before anything of the step reads it (OnPreReplicate). The server poses at its tick's start. */
				PreReplicate(stepDelta.Tick, FishMMO.Shared.Weather.WeatherExposureTick.Resolve(false, NetworkLoopManager.UnsetTick,
					CurrentRemoteTick, ClientStateTick, ServerStateTick, stepDelta.Tick));
			}
			CharacterReplicateData input = default;
			ReplicateState state;
			uint tick;
			if (simulationType == SimulationType.Replayed)
			{
				// The replayed tick's input, as this client wrote it then (Nucleus restored the members' history).
				Component0.Read(ref input);
				state = ReplicateState.Replayed | ReplicateState.Created;
				tick = stepDelta.Tick;
			}
			else
			{
				CurrentLocalTickSnapshot = stepDelta.Tick;
				if (isServer && networkSystem.IsSimulatedOnControllerTicks)
				{
					// A remote client's tick: its input, on its own tick (the pre-tick's guess when the remote tick is unset).
					tick = simulationContext.RemoteTick != NetworkLoopManager.UnsetTick ? simulationContext.RemoteTick : PendingReplicateTickSnapshot;
					state = ReadInput(stepDelta.IsClientStateMissing, ref input);
					if (tick != NetworkLoopManager.UnsetTick)
					{
						// Kept for the steps after the controller is cleared (UncontrolledReplicateTick).
						controllerTickOffset = unchecked((int)(tick - stepDelta.Tick));
						hasControllerTickOffset = true;
					}
				}
				else if (isOwner)
				{
					// The controlling client, or the host for its own player: the parts write this tick's input.
					if (!isServer && kccPlayer is not null)
					{
						kccPlayer.SyncCollidersBeforeTick();
					}
					for (int i = 0; i < controllers.Length; i++)
					{
						controllers[i].PopulateInput(ref input);
					}
					KeepIdleViewClaim(ref input);
					if (!isServer)
					{
						NoteInputChanges(in input);
					}
					Component0.Write(input);
					// What the wire carries is what is simulated, here as on the server and in every replay of this tick.
					Component0.Read(ref input);
					state = ReplicateState.Ticked | ReplicateState.Created;
					tick = stepDelta.Tick;
				}
				else if (isServer)
				{
					/* A player no client drives: no input, unless the server supplies it (ServerInput), on the server's own tick,
					 * counted in the numbers of the client that drove it last if one did (a body lingering in combat), so the
					 * parts' timers run on (UncontrolledReplicateTick). */
					tick = UncontrolledReplicateTick(stepDelta.Tick);
					ServerInput?.Invoke(tick, ref input);
					state = ReplicateState.Ticked | ReplicateState.Created;
				}
				else
				{
					// An observer predicting it (ObserverPredictionEnabled): the controller's input, as the server forwards it.
					state = ReadInput(stepDelta.IsClientStateMissing, ref input);
					tick = stepDelta.Tick;
				}
			}
			input.SetTick(tick);
			if (isReadOnly)
			{
				HoldStep(new HeldStep { Input = input, State = state });
				return;
			}
			Replicate(input, state);
		}

		/// <summary>A step begun beside other lanes (<see cref="NetworkLanes.InParallelStep"/>), for the main thread to go on with.</summary>
		private struct HeldStep
		{
			/// <summary>The input is not read yet: the step is taken from its start.</summary>
			public bool IsWhole;
			/// <summary>It is the end of the step (<see cref="OnLateFixedUpdate"/>), taken from its start.</summary>
			public bool IsEnd;
			public StepDelta StepDelta;
			public SimulationContext Context;
			public CharacterReplicateData Input;
			public ReplicateState State;
		}

		/// <summary>The steps of this tick held for the main thread, in their order. More than one only when Nucleus runs two of a client's ticks in one.</summary>
		private List<HeldStep> heldSteps;

		private void HoldStep(in HeldStep step)
		{
			heldSteps ??= new List<HeldStep>(1);
			heldSteps.Add(step);
			NetworkLanes.AfterParallel(this);
		}

		private void RunHeldSteps()
		{
			for (int i = 0; i < heldSteps.Count; i++)
			{
				HeldStep step = heldSteps[i];
				if (step.IsEnd)
				{
					if (NetworkSystem is not null)
					{
						OnLateFixedUpdate(step.StepDelta, step.Context);
					}
				}
				else if (step.IsWhole)
				{
					// Gone since: what an earlier character's step did ended this one's system.
					if (NetworkSystem is not null)
					{
						OnEarlyFixedUpdate(step.StepDelta, step.Context);
					}
				}
				else if (IsServerStarted)
				{
					Replicate(step.Input, step.State);
				}
			}
			heldSteps.Clear();
		}

		/// <summary>
		/// A client: raised before a predicted character's step runs, live or replayed, with the step's local tick and the
		/// server tick it runs at, so
		/// what a character collides with and is a function of the tick (<see cref="TickPoser"/>, <see cref="FloatingBoats"/>)
		/// is posed where it stood on that tick. The controller raises it. Once per server tick however many characters
		/// predict it.
		/// </summary>
		public static event Action<uint, uint> OnPreReplicate;

		/// <summary>The server tick <see cref="OnPreReplicate"/> was last raised for, and whether it has been.</summary>
		private static uint preReplicateServerTick;
		private static bool preReplicateRaised;

		/// <summary>
		/// Raises <see cref="OnPreReplicate"/> unless it was raised for <paramref name="serverTick"/> last (the world stands
		/// posed there) or the server tick is not known yet.
		/// </summary>
		private static void PreReplicate(uint clientTick, uint serverTick)
		{
			if (serverTick == NetworkLoopManager.UnsetTick || (preReplicateRaised && preReplicateServerTick == serverTick))
			{
				return;
			}
			preReplicateRaised = true;
			preReplicateServerTick = serverTick;
			OnPreReplicate?.Invoke(clientTick, serverTick);
		}

		/// <summary>
		/// Reads the tick's input from the Predict members. When its client state did not arrive, the last one is carried
		/// forward (movement, aim and view held; the one-tick presses, hit claims and launch line not) and runs as real input with its one-shot move
		/// flags cleared; with nothing to carry, the tick runs blank (<see cref="ReplicateState.Ticked"/> alone, no
		/// <see cref="ReplicateState.Created"/>), the blank tick a missing input always ran as.
		/// </summary>
		/// <returns>The replicate state the tick runs with.</returns>
		private ReplicateState ReadInput(bool isClientStateMissing, ref CharacterReplicateData input)
		{
			if (!isClientStateMissing)
			{
				Component0.Read(ref input);
				return ReplicateState.Ticked | ReplicateState.Created;
			}
			if (Component0.TryCarryForwardLastState(isEveryMemberCarried: false))
			{
				Component0.Read(ref input);
				KCCMoveFlagsHelper.ClearOneShotFlags(ref input.MoveFlags);
				return ReplicateState.Ticked | ReplicateState.Created;
			}
			input = default;
			return ReplicateState.Ticked;
		}

		/// <summary>
		/// The end of the character's step, Nucleus's late fixed update of its system: an observed character is placed at the
		/// server's pose; a simulated one records its frame (and, on the server, runs the parts' once-a-tick work).
		/// </summary>
		/// <remarks>
		/// On the server the players' schedule has already finished every held tick (its late callback runs before any
		/// system's), so the frame holds the whole tick. A tick still held here (no batch ran) finishes in place first.
		/// </remarks>
		/// <param name="stepDelta">The step's timing.</param>
		/// <param name="simulationContext">The pass the step belongs to.</param>
		protected override void OnLateFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)
		{
			if (NetworkLanes.InParallelStep)
			{
				if (!TryRecordBeside(simulationContext))
				{
					HoldStep(new HeldStep { IsEnd = true, StepDelta = stepDelta, Context = simulationContext });
				}
				return;
			}
			if (simulationContext.Type == SimulationType.None)
			{
				// An observed character, player or NPC, stands where the server last put it: a player through its motor, an NPC
				// (no motor; the server's agent moves it) by its transform.
				Vector3 observedPosition = Component3.Position.Value;
				if (kccPlayer is not null)
				{
					kccPlayer.ApplyObservedPose(observedPosition, Component3.Rotation.Value);
				}
				else
				{
					transform.SetPositionAndRotation(observedPosition, Component3.Rotation.Value);
				}
				NoteTickPosition(observedPosition);
				return;
			}
			NetworkSystem networkSystem = NetworkSystem;
			bool isServer = IsStarted(NetworkRole.Server);
			switch (ResolveTickMode(isServer, serverDrivenInput, IsController(ControllerType.Client), networkSystem.ObserverPredictionEnabled))
			{
				case TickMode.ServerSimulated:
					// Its schedule ran its step and its hooks. Nobody else receives its frame's members (ControllerOnly), so it is
					// recorded only while its system has observer prediction set; otherwise only its pose is written, the one thing
					// observers draw it by (two members, sent only when they change).
					if (networkSystem.ObserverPredictionEnabled)
					{
						if (!IsNapping)
						{
							RecordFrame(stepDelta.Tick);
						}
						WriteServerPose();
						return;
					}
					/* Nothing else is done for it here, so it leaves the system's simulation from the next tick on and has its pose
					 * written by one pass over every NPC (ServerPosePass). Switched off and on again, it comes back here once. */
					WriteServerPose();
					if (posePass is null)
					{
						posePass = ServerPosePass.For(NetworkLoopManager);
						posePass.Add(this);
					}
					networkSystem.UnregisterSimulationCallback(this);
					return;
				case TickMode.Observed:
					return;
			}

			if (deferredController >= 0)
			{
				FinishDeferredReplicate();
			}
			if (resumePending)
			{
				ResumeHeldTick();
			}
			PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			if (!isServer)
			{
				RecordFrame(CurrentReplicateTickSnapshot);
				if (simulationContext.Type == SimulationType.Forward)
				{
					// The live tick only: a replay walks back through ticks already drawn.
					NoteTickPosition(Component3.Position.Value);
				}
				return;
			}
			// Every recorded server tick: the cast's report bookkeeping, the frame, then the parts' observer pushes.
			ResolveReportSource();
			if (reportSource != null)
			{
				reportSource.AdvanceReconcileReports();
			}
			// The first frame of a life lays out what later ones only read, some of it shared by every character: here and now.
			if (hasWrittenFrame && LaneRecordingPass.Take(this))
			{
				return;
			}
			RecordFrame(CurrentReplicateTickSnapshot);
			RunServerTickHooks();
		}

		/// <summary>Frames recorded by <see cref="TryRecordBeside"/> whose hooks have not run yet.</summary>
		private int recordedBeside;

		/// <summary>
		/// Server split into lanes: the end of a player's step beside the other lanes', when nothing of it reaches past the
		/// player: its step is over, and an earlier frame of this life has laid out what a frame is made of. Its hooks wait for
		/// the main thread (<see cref="IAfterParallelStep.AfterParallelStep"/>).
		/// </summary>
		/// <returns>False, with nothing done, for anything else: the main thread takes the whole of it.</returns>
		private bool TryRecordBeside(SimulationContext simulationContext)
		{
			if (!hasWrittenFrame || !reportSourceResolved || deferredController >= 0 || resumePending || simulationContext.Type == SimulationType.None ||
				!IsStarted(NetworkRole.Server) ||
				ResolveTickMode(true, serverDrivenInput, IsController(ControllerType.Client), NetworkSystem.ObserverPredictionEnabled) != TickMode.Predicted)
			{
				return false;
			}
			PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			reportSource?.AdvanceReconcileReports();
			RecordFrame(CurrentReplicateTickSnapshot);
			recordedBeside++;
			NetworkLanes.AfterParallel(this);
			return true;
		}

		/// <summary>Server split into lanes: the frame of the tick just stepped, on the lane's thread (<see cref="LaneRecordingPass"/>).</summary>
		internal void RecordOnLane() => RecordFrame(CurrentReplicateTickSnapshot);

		/// <summary>Server split into lanes: what follows the frame, on the main thread.</summary>
		internal void FinishRecordOnMain()
		{
			// Gone since: a hook of another character's ended this one.
			if (IsServerStarted)
			{
				RunServerTickHooks();
			}
		}

		/// <summary>The pass that writes this NPC's pose on the server; null for a player, on a client, and until its first late step.</summary>
		private ServerPosePass posePass;

		/// <summary>This NPC's place in <see cref="posePass"/>; written by the pass.</summary>
		internal int PosePassIndex = ServerPosePass.Outside;

		private PoseWriteGate poseGate;

		/// <summary>
		/// Server: an NPC's pose this tick into the members observers draw it by, on the ticks they need it
		/// (<see cref="PoseWriteGate"/>). It has no motor: its agent moves the transform. One that has a motor is written from it.
		/// </summary>
		internal void WriteServerPose()
		{
			CharacterMotorPoseComponent pose = Component3;
			if (pose is null)
			{
				return;
			}
			Vector3 position;
			Quaternion rotation;
			if (kccPlayer is null)
			{
				transform.GetPositionAndRotation(out position, out rotation);
			}
			else if (kccPlayer.Motor is not null)
			{
				position = kccPlayer.Motor.TransientPosition;
				rotation = kccPlayer.Motor.TransientRotation;
			}
			else
			{
				return;
			}
			if (poseGate.Take(position, rotation))
			{
				pose.Position.Value = position;
				pose.Rotation.Value = rotation;
			}
		}

		private void LeavePosePass()
		{
			posePass?.Remove(this);
			posePass = null;
			poseGate.Forget();
		}

		/// <summary>Server: the last frame recorded in the Validate members, which the next one is compared with.</summary>
		private CharacterReconcileData writtenFrame;

		/// <summary>Whether <see cref="writtenFrame"/> is of this life: false until the first frame after a link.</summary>
		private bool hasWrittenFrame;

		/// <summary>
		/// Records the tick's frame: every part's <see cref="IPredictableController.OnCreateReconcile"/> in order, then the
		/// Validate members, which Nucleus compares with the server's, sends and restores, and the pose observers draw.
		/// </summary>
		/// <param name="tick">The frame's tick: the input's (the controlling client's).</param>
		private void RecordFrame(uint tick)
		{
			CharacterReconcileData frame = default;
			frame.SetTick(tick);
			for (int i = 0; i < controllers.Length; i++)
			{
				try
				{
					controllers[i].OnCreateReconcile(ref frame);
				}
				catch (Exception ex)
				{
					IPredictableController failed = controllers[i];
					if (!NetworkLanes.Defer(() => ReportReplicateFailure(failed, ex)))
					{
						ReportReplicateFailure(failed, ex);
					}
				}
			}
			bool isServer = IsServerStarted;
			if (hasWrittenFrame && isServer)
			{
				Component1.WriteChanged(frame, writtenFrame);
				Component2.WriteChanged(frame.MotorState, writtenFrame.MotorState);
			}
			else
			{
				Component1.Write(frame);
				Component2.Write(frame.MotorState);
			}
			if (isServer)
			{
				writtenFrame = frame;
				hasWrittenFrame = true;
				if (hasControllerTickOffset)
				{
					Component1.TellServerLead(unchecked((uint)-controllerTickOffset));
				}
			}
			Component3.Position.Value = frame.MotorState.Position;
			Component3.Rotation.Value = frame.MotorState.Rotation;
		}

		/// <summary>Client: a replay is starting from the restored tick; every part takes the server's frame.</summary>
		/// <param name="replayReport">The replay; its rewound tick is the restored one.</param>
		protected override void OnReplayStarting(ReplayReport replayReport)
		{
			NoteMismatches(replayReport);
			RestoreFrame(replayReport.RewoundTick);
		}

		/// <summary>Client: the server's values were restored with no replay to run; every part takes them.</summary>
		/// <param name="replayReport">The restore; its rewound tick is the restored one.</param>
		protected override void OnServerValuesRestored(ReplayReport replayReport)
		{
			NoteMismatches(replayReport);
			RestoreFrame(replayReport.RewoundTick);
		}

		/// <summary>
		/// Controlling client: tells <see cref="PredictionHealth"/> which predicted members this reconcile found wrong, and why,
		/// with this client's value and the server's where they read. What a correction is made of, by member.
		/// </summary>
		private void NoteMismatches(ReplayReport replayReport)
		{
			if (!IsController(ControllerType.Client) || IsStarted(NetworkRole.Server))
			{
				return;
			}
			foreach (PredictionMismatch mismatch in replayReport.Mismatches)
			{
				PredictionHealth.NoteMismatch(mismatch.MemberName, mismatch.Reason.ToString(), MismatchValues(mismatch.Member));
			}
		}

		/// <summary>This client's value and the server's for a member the latest reconcile found wrong, or null.</summary>
		private static string MismatchValues(object member)
		{
			switch (member)
			{
				case Nucleus.Components.NetworkMember<Vector3> v when v.TryGetMismatchValues(out Vector3 mine, out Vector3 server):
					return $"{mine.x:0.000},{mine.y:0.000},{mine.z:0.000} vs {server.x:0.000},{server.y:0.000},{server.z:0.000}";
				case Nucleus.Components.NetworkMember<Quaternion> q when q.TryGetMismatchValues(out Quaternion mine, out Quaternion server):
					return $"{Quaternion.Angle(mine, server):0.00} deg apart";
				case Nucleus.Components.NetworkMember<float> f when f.TryGetMismatchValues(out float mine, out float server):
					return $"{mine:0.####} vs {server:0.####}";
				case Nucleus.Components.NetworkMember<bool> b when b.TryGetMismatchValues(out bool mine, out bool server):
					return $"{mine} vs {server}";
				case Nucleus.Components.NetworkMember<int> i when i.TryGetMismatchValues(out int mine, out int server):
					return $"{mine} vs {server}";
				case Nucleus.Components.NetworkMember<uint> u when u.TryGetMismatchValues(out uint mine, out uint server):
					return $"{mine} vs {server}";
				case Nucleus.Components.NetworkMember<long> l when l.TryGetMismatchValues(out long mine, out long server):
					return $"{mine} vs {server}";
				default:
					return null;
			}
		}

		/// <summary>The object whose <see cref="NetworkSystemObject.SystemsLinked"/> a receiving client waits on for the spawn's frame, or null.</summary>
		private NetworkSystemObject spawnFrameObject;

		/// <summary>
		/// A receiving client waits for every behaviour on the object to link (<see cref="NetworkSystemObject.SystemsLinked"/>),
		/// then hands the spawn's frame to every part (<see cref="RestoreSpawnFrame"/>).
		/// </summary>
		protected override void OnSystemLinked()
		{
			hasWrittenFrame = false;
			if (base.IsStarted(NetworkRole.Server) || !TryGetComponent(out NetworkSystemObject networkSystemObject))
			{
				return;
			}
			spawnFrameObject = networkSystemObject;
			spawnFrameObject.SystemsLinked += RestoreSpawnFrame;
		}

		/// <summary>Stops waiting for the spawn's frame of a life that ended before the object finished linking.</summary>
		protected override void OnSystemUnlinked()
		{
			hasWrittenFrame = false;
			LeavePosePass();
			// A pooled body must not carry a stand-in's input into its next life.
			ServerInput = null;
			if (spawnFrameObject != null)
			{
				spawnFrameObject.SystemsLinked -= RestoreSpawnFrame;
				spawnFrameObject = null;
			}
		}

		/// <summary>
		/// Client: the frame the spawn carried, handed to every part's <see cref="IPredictableController.OnReconcile"/> once the
		/// whole object has linked. By then the Validate members already hold the server's frame; the owner starts from it rather
		/// than from its parts' defaults corrected at its first restore.
		/// Once per life, stamped with this peer's tick.
		/// </summary>
		/// <param name="networkSystemObject">The object that finished linking.</param>
		private void RestoreSpawnFrame(NetworkSystemObject networkSystemObject)
		{
			networkSystemObject.SystemsLinked -= RestoreSpawnFrame;
			spawnFrameObject = null;
			RestoreFrame(NetworkLoopManager != null ? NetworkLoopManager.Tick : NetworkLoopManager.UnsetTick);
		}

		/// <summary>
		/// The server's frame of the restored tick, read from the Validate members Nucleus restored, handed to every part's
		/// <see cref="IPredictableController.OnReconcile"/> in order. Nothing on a peer that does not predict the character.
		/// </summary>
		/// <param name="tick">The tick the frame is of.</param>
		private void RestoreFrame(uint tick)
		{
			if (!IsPredicting)
			{
				return;
			}
			CharacterReconcileData frame = default;
			Component1.Read(ref frame);
			Component2.Read(ref frame.MotorState);
			frame.MotorState.Position = Component3.Position.Value;
			frame.MotorState.Rotation = Component3.Rotation.Value;
			frame.SetTick(tick);
			for (int i = 0; i < controllers.Length; i++)
			{
				try
				{
					controllers[i].OnReconcile(frame);
				}
				catch (Exception ex)
				{
					ReportReplicateFailure(controllers[i], ex);
				}
			}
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

		/// <summary>This NPC's look phase: its system's id, so a scene's sleeping NPCs spread over every tick.</summary>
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
			PreTick();
		}

		uint IServerStepped.ServerStep()
		{
			// The ServerSimulated mode's step, without re-deciding a mode an NPC on the server always has.
			CurrentLocalTickSnapshot = LiveTick;
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			SimulateOnServer();
			return nextServerStepDue;
		}

		/// <summary>The NPC's step up to the NPC-state stage (<see cref="ServerStepSchedule"/>); true when its second half is pending.</summary>
		bool IServerStepStaged.ServerStepToStage(out uint ticksUntilDue)
		{
			CurrentLocalTickSnapshot = LiveTick;
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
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
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
		}

		void IServerStepped.OnWoken()
		{
			// What its pre-tick would have published, for the rest of this tick (woken mid-tick, it steps this tick or next).
			uint now = LiveTick;
			CurrentLocalTickSnapshot = now;
			CurrentReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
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
		/// What the server's replicate of an object no client controls does, minus what only prediction needs: the input
		/// members and their history, and the frame nobody receives (written only while its system has
		/// <see cref="NetworkSystem.ObserverPredictionEnabled"/> set, from <see cref="OnLateFixedUpdate"/>). Nucleus's own steps
		/// of the NPC's system do nothing else. The input tick is the
		/// server's own (<see cref="StepDelta.Tick"/>), as it always was for an object no client controls (its replicate
		/// domain IS the server tick).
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
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (!IsSpawned || networkLoopManager is null)
			{
				PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
				return false;
			}
			uint tick = networkLoopManager.Tick;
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
					if (host.Observers.Count > 0)
					{
						ObservedStepsSkipped++;
					}
					else
					{
						UnobservedStepsSkipped++;
					}
					PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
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
			PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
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
					controllers[i].OnReplicate(ref input, ServerStepState);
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
			NpcStepRules.Mark(ref store.At(index), LiveTick, tick, true);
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
		private void Replicate(CharacterReplicateData input, ReplicateState state)
		{
			CurrentReplicateTickSnapshot = input.GetTick();
			CaptureViewOffset(input, state);
			PendingReplicateTickSnapshot = NetworkLoopManager.UnsetTick;
			/* A step run while an earlier one still holds its motor (no batch finished it): the earlier one finishes here, on
			 * this thread, before this one starts. */
			if (deferredController >= 0)
			{
				FinishDeferredReplicate();
			}
			// A player on the server, with the motors batched: its motor and every part after it may be held for the batch.
			bool collecting = playerSchedule != null && MotorStepBatch.Mode != MotorStepMode.Inline;
			MotorStepBatch.Collecting = collecting;
			MotorStepBatch.DeferAllowed = collecting;
			try
			{
				RunControllers(0, controllers.Length, ref input, state);
			}
			finally
			{
				MotorStepBatch.Collecting = false;
				MotorStepBatch.DeferAllowed = false;
			}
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
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			uint now = networkLoopManager is not null ? networkLoopManager.Tick : 0u;
			uint perSecond = networkLoopManager is not null ? networkLoopManager.TickRate : 1u;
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
		/// <b>A tick whose input did not arrive is not skipped — it runs with a default struct.</b>
		/// When the server has no client state for a remote client's tick and none to carry forward
		/// (<see cref="ReadInput"/>), the tick runs with a default-initialised
		/// <see cref="CharacterReplicateData"/>. Assigning the view offset unconditionally would write
		/// a ZERO on every such tick, and <see cref="LagCompensationTick.TryResolve"/> declines on a
		/// zero offset — so that tick's hits would silently resolve against live positions.
		/// </para>
		/// <para>
		/// That matters most for a projectile: its sweep reads this value on every tick of its flight,
		/// not the value from the tick it was cast on, so a mid-flight hiccup would un-compensate part of
		/// a single shot.
		/// </para>
		/// <para>
		/// <b><c>Created</c> is the discriminator.</b> Real input runs as <c>Ticked | Created</c> on the
		/// server and on the controlling client alike (input carried forward over a lost tick included),
		/// and a replay re-supplies the tick's actual input with <c>Created</c> still set; only the blank
		/// tick omits it. Latching on it means a gap holds the last measured offset — which is the right
		/// answer, because the client's latency did not change just because a packet was late.
		/// </para>
		/// <para>
		/// Kept as its own method so the rule can be tested without going through a step.
		/// </para>
		/// </remarks>
		/// <param name="input">The replicate input for this invocation.</param>
		/// <param name="state">The replicate state the tick runs with.</param>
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
		/// The character's one-shot report source (<see cref="IReconcileReportSource"/>), advanced on every recorded server
		/// tick; null for a character with no abilities, which reports nothing.
		/// </summary>
		private IReconcileReportSource reportSource;
		private bool reportSourceResolved;

		/// <summary>Finds the report source once (main thread the first time).</summary>
		private void ResolveReportSource()
		{
			if (!reportSourceResolved)
			{
				reportSourceResolved = true;
				reportSource = GetComponent<IReconcileReportSource>();
			}
		}

		/// <summary>The last input this owner built, for <see cref="NoteInputChanges"/>.</summary>
		private CharacterReplicateData lastBuiltInput;
		private bool hasLastBuiltInput;

		/// <summary>
		/// Controlling client: tells <see cref="PredictionHealth"/> which input fields differ from the last tick's input. Every
		/// change is a value Nucleus sends; an idle input should change nothing.
		/// </summary>
		private void NoteInputChanges(in CharacterReplicateData input)
		{
			if (hasLastBuiltInput)
			{
				CharacterReplicateData a = lastBuiltInput;
				PredictionHealth.NoteInputTick();
				if (!a.MoveAxisForward.Equals(input.MoveAxisForward)) PredictionHealth.NoteInputChange("MoveAxisForward");
				if (!a.MoveAxisRight.Equals(input.MoveAxisRight)) PredictionHealth.NoteInputChange("MoveAxisRight");
				if (a.MoveFlags != input.MoveFlags) PredictionHealth.NoteInputChange("MoveFlags");
				if (a.ViewOffsetTicks != input.ViewOffsetTicks) PredictionHealth.NoteInputChange("ViewOffsetTicks");
				if (a.ViewOffsetFraction != input.ViewOffsetFraction) PredictionHealth.NoteInputChange("ViewOffsetFraction");
				if (a.ViewTickOffset != input.ViewTickOffset) PredictionHealth.NoteInputChange("ViewTickOffset");
				if (a.ViewTickFraction != input.ViewTickFraction) PredictionHealth.NoteInputChange("ViewTickFraction");
				if (!a.AimDirection.Equals(input.AimDirection)) PredictionHealth.NoteInputChange("AimDirection");
				if (a.HeadingOffset != input.HeadingOffset) PredictionHealth.NoteInputChange("HeadingOffset");
				if (a.ConvergenceDistance != input.ConvergenceDistance) PredictionHealth.NoteInputChange("ConvergenceDistance");
				if (a.AimOriginRight != input.AimOriginRight || a.AimOriginUp != input.AimOriginUp) PredictionHealth.NoteInputChange("AimOrigin");
				if (a.HitClaimVictim != input.HitClaimVictim) PredictionHealth.NoteInputChange("HitClaimVictim");
				if (a.ActivationFlags != input.ActivationFlags) PredictionHealth.NoteInputChange("ActivationFlags");
				if (a.QueuedAbilityID != input.QueuedAbilityID) PredictionHealth.NoteInputChange("QueuedAbilityID");
				if (a.EquipmentRequest != input.EquipmentRequest || a.EquipmentIndex != input.EquipmentIndex) PredictionHealth.NoteInputChange("Equipment");
				if (a.Facing != input.Facing) PredictionHealth.NoteInputChange("Facing");
			}
			lastBuiltInput = input;
			hasLastBuiltInput = true;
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
		/// small clock adjustments move it too. An idle player's input then changed every few ticks, so its view members were
		/// sent again every few ticks though nothing read them. The claim is only read to rewind other characters for this
		/// character's hits: with no cast in progress and nothing of its in flight there is nothing to rewind for, and the
		/// input that starts a cast carries a fresh claim.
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
		/// True while this character's ability controller has a cast in progress: its view claim is then never kept from an
		/// earlier input (<see cref="KeepIdleViewClaim"/>), and an NPC is never quiet (<see cref="IsQuietForServerStep"/>).
		/// </summary>
		/// <remarks>
		/// An input sent during a cast reads as inert (no keys, nothing queued), but it is not idle: every tick that runs
		/// counts the cast. Read from the STATE each peer already has, not sent: the owner asks its own predicted controller,
		/// the server its own.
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
		/// Exact, not approximate: a repeat has to be the very input the owner ran. A camera turned by the smallest step
		/// changes the aim, and that input is a different one.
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
	}
}