using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using FishMMO.Core;
using CooldownEntry = FishMMO.Abilities.CooldownEntry;
using CooldownRules = FishMMO.Abilities.CooldownRules;
using CooldownSet = FishMMO.Abilities.CooldownSet;
using CooldownSetRules = FishMMO.Abilities.CooldownSetRules;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls and manages ability cooldowns using immutable <see cref="CooldownInstance"/>
	/// based on StartTick + DurationTicks. No per-tick mutation — cooldowns expire
	/// automatically via integer comparison: <c>(currentTick - StartTick) &gt;= DurationTicks</c>.
	/// </summary>
	/// <remarks>
	/// The cooldowns themselves are a <see cref="CooldownSet"/> component on the character's Core entity (the Abilities
	/// module gives one to every player and NPC); the rules that change them are the engine-free ones in the module's Core
	/// part. This controller is the prediction adapter over that data: it runs expiry on the replicate's tick, repeats it
	/// on replays, writes the server's cooldowns into <see cref="CooldownControllerComponent"/> and restores them from it, and
	/// announces changes to the local UI. Before the character has an entity the cooldowns are held here and moved onto the
	/// entity as soon as it has its set (<see cref="Set"/>).
	/// </remarks>
	public partial class CooldownController : CharacterPart<CooldownControllerComponent>, ICooldownController, IPredictableController, IServerStepTimed, IPlayerStateStaged, INpcStateStaged
	{
		/// <summary>
		/// Execution order in the unified prediction pipeline.
		/// Runs before <see cref="AbilityController"/> so newly elapsed cooldowns
		/// are removed before ability start checks in the same tick.
		/// </summary>
		public int Order => PredictionOrder.Cooldowns;

		/// <summary>The snapshot last written into <see cref="CooldownControllerComponent.Cooldowns"/> on the server.</summary>
		private CooldownReconcileEntry[] writtenSnapshot;

		/// <summary>Server: the component and snapshot last recorded, so a tick that changed neither reads and writes no member.</summary>
		private CooldownControllerComponent recordedOn;
		private CooldownReconcileEntry[] recordedSnapshot;

		/// <summary>The snapshot <see cref="snapshotChecksum"/> is of: worked out again only when the snapshot is a new array.</summary>
		private CooldownReconcileEntry[] checksumSnapshot;

		/// <summary><see cref="CooldownReconcileEntry.Checksum"/> of <see cref="checksumSnapshot"/>.</summary>
		private uint snapshotChecksum = ReconcileArrayReuse.EmptyChecksum;

		/// <summary>
		/// The cooldowns while the character has no entity with a <see cref="CooldownSet"/>: not yet spawned, a client
		/// with no Core world, or a test. Emptied into the entity's set the first time it is found (<see cref="Set"/>).
		/// </summary>
		private CooldownSet localSet = CooldownSet.Create(4);

		/// <summary>The entity whose <see cref="CooldownSet"/> was last found, so the next lookup skips the character.</summary>
		private EntityLink setLink;

		/// <summary>
		/// Reusable buffer for collecting expired cooldown keys during <see cref="ExpireElapsed"/>.
		/// </summary>
		private List<long> keysToRemove = new List<long>();

		/// <summary>
		/// Reusable ability-ID sets for <see cref="RestoreFromReconcile"/>.
		/// </summary>
		/// <remarks>
		/// Preallocated because reconcile runs on every differing tick — every corrected tick of
		/// combat — and a fresh <see cref="HashSet{T}"/> per call is garbage generated at tick rate
		/// on the client's hottest path. Cleared on entry rather than on exit so neither can hold a
		/// reference to an ID after the call.
		/// </remarks>
		private readonly HashSet<long> reconcileIDs = new HashSet<long>();

		/// <summary>
		/// Ability IDs present before a reconcile replaced them, used to tell an updated cooldown
		/// from a newly added one. Reused for the same reason as <see cref="reconcileIDs"/>.
		/// </summary>
		private readonly HashSet<long> preReconcileIDs = new HashSet<long>();

		/// <summary>
		/// Cached reconcile snapshot, reused across ticks when cooldowns haven't changed.
		/// Invalidated by <see cref="AddCooldown"/>, <see cref="RemoveCooldown"/>,
		/// <see cref="Clear"/>, and <see cref="RestoreFromReconcile"/>.
		/// </summary>
		private CooldownReconcileEntry[] cachedSnapshot;

		/// <summary>
		/// The replicate input tick captured at the start of each <see cref="OnReplicate"/> call.
		/// Used by server-authoritative cooldown queries to compare against cooldown start ticks
		/// in the same domain as <see cref="ExpireElapsed"/>.
		/// </summary>
		private uint lastReplicateTick = NetworkLoopManager.UnsetTick;

		/// <summary>
		/// When true, <see cref="cachedSnapshot"/> is stale and must be rebuilt.
		/// </summary>
		private bool snapshotDirty = true;

		/// <summary>
		/// Whether this controller has observed its first non-UNSET replicate tick.
		/// Used to suppress noisy pre-replicate warnings after the first occurrence.
		/// </summary>
		private bool hasSeenFirstReplicate = false;

		/// <summary>
		/// Prevents repeatedly logging the same ResolveAuthoritativeTick pre-replicate warning.
		/// </summary>
		private bool resolveAuthoritativeWarningLogged = false;

		/// <summary>
		/// True while <see cref="OnReplicate"/> is executing a replayed (reconcile replay) tick.
		/// Mutation helpers (<see cref="RemoveCooldown"/>) check this flag to suppress UI / ECA
		/// events that would otherwise fire on every replayed tick.
		/// External callers (non-prediction paths) leave this <c>false</c> so events fire normally.
		/// </summary>
		private bool isReplayingTick;

		/// <summary>
		/// Cached tick delta for converting between seconds and ticks.
		/// Eagerly initialized from the <see cref="NetworkLoopManager"/>'s tick delta in
		/// <see cref="OnStartNetwork"/>.
		/// </summary>
		private float cachedTickDelta;

		/// <summary>
		/// Cached <see cref="CharacterPredictionController"/> for resolving the replicate-domain
		/// tick snapshot when computing authoritative cooldown ticks.
		/// </summary>
		private CharacterPredictionController predictionController;

		/// <summary>
		/// Returns the fixed time step per tick. Caches on first access.
		/// Throws if accessed before <see cref="OnStartNetwork"/> has run — using a wall-clock
		/// fallback (e.g. Time.fixedDeltaTime) would silently desync cooldown expiry between
		/// clients running at different tick rates (per §3.2).
		/// </summary>
		internal float TickDelta
		{
			get
			{
				if (cachedTickDelta <= 0f && base.NetworkLoopManager != null)
				{
					cachedTickDelta = (float)base.NetworkLoopManager.TickDelta();
				}
				if (cachedTickDelta <= 0f)
				{
					throw new System.InvalidOperationException(
						"CooldownController.TickDelta: NetworkLoopManager not available. " +
						"Cooldown calculations require a deterministic tick delta — " +
						"ensure OnStartNetwork has run before invoking cooldown logic.");
				}
				return cachedTickDelta;
			}
		}

		public override void OnStartNetwork()
		{
			base.OnStartNetwork();

			if (base.NetworkLoopManager != null)
			{
				cachedTickDelta = (float)base.NetworkLoopManager.TickDelta();
			}
			predictionController = GetComponent<CharacterPredictionController>();
		}

		/// <summary>A read-only look at the cooldowns held, for tests.</summary>
		internal CooldownsView Cooldowns => new CooldownsView(this);

		/// <summary>The cooldowns held: count, lookup by id, and the ids in order.</summary>
		internal readonly struct CooldownsView
		{
			private readonly CooldownController controller;

			internal CooldownsView(CooldownController controller)
			{
				this.controller = controller;
			}

			/// <summary>Cooldowns held.</summary>
			public int Count => controller.Set.Count;

			/// <summary>Whether <paramref name="id"/> has a cooldown held.</summary>
			public bool ContainsKey(long id) => CooldownSetRules.Contains(in controller.Set, id);

			/// <summary>The ids held, in id order (a new list).</summary>
			public List<long> Keys
			{
				get
				{
					ref CooldownSet set = ref controller.Set;
					var keys = new List<long>(set.Count);
					for (int i = 0; i < set.Count; i++)
					{
						keys.Add(set.Entries[i].Id);
					}
					return keys;
				}
			}
		}

		/// <summary>
		/// The cooldowns: the <see cref="CooldownSet"/> on the character's Core entity when it has one, else
		/// <see cref="localSet"/>. Finding the entity's set moves anything held locally onto it.
		/// </summary>
		/// <remarks>
		/// A reference into a component store, which moves when the store grows: take it again after anything that could
		/// add an entity (an event handler), never hold it across one.
		/// </remarks>
		private ref CooldownSet Set
		{
			get
			{
				World world = setLink.World;
				if (world is not null)
				{
					ComponentStore<CooldownSet> store = world.Store<CooldownSet>();
					if (world.IsAlive(setLink.Entity) && store.TryGetIndex(setLink.Entity, out int index))
					{
						return ref store.At(index);
					}
					setLink = EntityLink.None;
				}
				return ref FindSet();
			}
		}

		/// <summary>The entity's set when the character now has one (moving <see cref="localSet"/> onto it), else <see cref="localSet"/>.</summary>
		private ref CooldownSet FindSet()
		{
			BaseCharacter host = Host;
			if (host is not null)
			{
				EntityLink link = host.CoreLink;
				if (link.IsValid)
				{
					ComponentStore<CooldownSet> store = link.World.Store<CooldownSet>();
					if (store.TryGetIndex(link.Entity, out int index))
					{
						setLink = link;
						ref CooldownSet held = ref store.At(index);
						if (localSet.Count > 0)
						{
							CooldownSetRules.MoveAll(ref localSet, ref held);
							snapshotDirty = true;
						}
						return ref held;
					}
				}
			}
			return ref localSet;
		}

		/// <summary><paramref name="entry"/> as the <see cref="CooldownInstance"/> callers see.</summary>
		private static CooldownInstance ToInstance(in CooldownEntry entry) =>
			new CooldownInstance(entry.StartTick, entry.DurationTicks, entry.TickDelta);

		/// <summary><paramref name="cooldown"/> as the entry the set holds for <paramref name="id"/>.</summary>
		private static CooldownEntry ToEntry(long id, in CooldownInstance cooldown) => new CooldownEntry
		{
			Id = id,
			StartTick = cooldown.StartTick,
			DurationTicks = cooldown.DurationTicks,
			TickDelta = cooldown.TickDelta,
		};

		/// <summary>
		/// Cooldowns do not contribute owner input into <see cref="CharacterReplicateData"/>.
		/// </summary>
		/// <param name="input">Unified replicate data for this tick.</param>
		public void PopulateInput(ref CharacterReplicateData input)
		{
		}

		/// <summary>
		/// Expires elapsed cooldowns deterministically for the current prediction tick.
		/// </summary>
		/// <param name="input">Unified replicate input containing the network tick.</param>
		/// <param name="state">Current replicate execution state.</param>
		public void OnReplicate(ref CharacterReplicateData input, ReplicateState state)
		{
			/* Called while asleep only on a step outside the batch (the batch skips a sleeping controller): awake again, so
			 * every tick it then sleeps through is a batched one and the player's newest batched tick is the one it would
			 * have recorded (RecordedReplicateTick). */
			WakeFromStage();
			uint inputTick = input.GetTick();
			if (lastReplicateTick == NetworkLoopManager.UnsetTick &&
				inputTick != NetworkLoopManager.UnsetTick &&
				base.NetworkLoopManager != null)
			{
				// Cooldowns added before the first replicate are in the local tick's domain (ResolveAuthoritativeTick).
				TranslatePreReplicateCooldownTicks(GetSignedTickOffset(base.NetworkLoopManager.Tick, inputTick,
					nameof(TranslatePreReplicateCooldownTicks)));
			}
			lastReplicateTick = inputTick;

			if (inputTick != NetworkLoopManager.UnsetTick)
			{
				hasSeenFirstReplicate = true;
			}

			// Gate event emission for replayed ticks. The deterministic state mutation
			// (removing expired entries) still runs every replay tick so the dictionary remains
			// in lock-step with the authoritative server; only the OnRemoveCooldown ECA / UI
			// notification is suppressed during replay.
			bool wasReplaying = isReplayingTick;
			isReplayingTick = state.ContainsReplayed();
			try { ExpireElapsed(inputTick); }
			finally { isReplayingTick = wasReplaying; }
		}

		/// <summary>This controller's sleep handle on the batched player step (<see cref="PlayerStateWake"/>).</summary>
		private PlayerStateWake stageWake;

		/// <inheritdoc/>
		public void BindWake(PlayerStateWake wake)
		{
			stageWake = wake;
		}

		/// <summary>True while the controller sleeps on the batched step (tests).</summary>
		internal bool IsAsleepOnStage => stageWake is not null && stageWake.IsAsleep;

		/// <summary>
		/// The replicate tick this controller would have recorded by now: <see cref="lastReplicateTick"/>, brought up to the
		/// player's newest batched tick when it has slept through batched steps since.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Exact, because of how it sleeps: only from a hand-off (<see cref="HandOffToStage"/>, which records that very tick,
		/// the one the player's <see cref="PlayerStep"/> holds as its newest batched tick at that moment), and every way out
		/// of the sleep other than the next hand-off brings the tick up first (<see cref="WakeFromStage"/>). A step outside
		/// the batch calls <see cref="OnReplicate"/>, which wakes it, so every step it sleeps through is a batched one, each
		/// of which would have recorded its own tick, and the newest of them is the player's
		/// <see cref="PlayerStep.LastBatchedTick"/>.
		/// </para>
		/// <para>
		/// Read by <see cref="ResolveAuthoritativeTick"/>, which falls back to the recorded tick before the prediction
		/// controller has a snapshot.
		/// </para>
		/// </remarks>
		private uint RecordedReplicateTick
		{
			get
			{
				CatchUpSleptTicks();
				return lastReplicateTick;
			}
		}

		/// <summary>While asleep: takes the player's newest batched tick as the recorded one (<see cref="RecordedReplicateTick"/>).</summary>
		private void CatchUpSleptTicks()
		{
			if (stageWake is null || !stageWake.IsAsleep)
			{
				return;
			}
			BaseCharacter host = Host;
			if (host is null)
			{
				return;
			}
			EntityLink link = host.CoreLink;
			if (!link.IsValid)
			{
				return;
			}
			ComponentStore<PlayerStep> steps = link.World.Store<PlayerStep>();
			if (steps.TryGetIndex(link.Entity, out int index) && steps.At(index).HasBatchedTick != 0)
			{
				lastReplicateTick = steps.At(index).LastBatchedTick;
			}
		}

		/// <summary>
		/// Something outside the batched step changed the cooldowns (or this controller's call): the recorded tick is brought
		/// up to date and the controller is called again on the next batched step, whose hand-off puts it back to sleep.
		/// </summary>
		/// <remarks>
		/// Nothing a sleeping controller would do depends on the change (the stage expires the entity's cooldowns either way):
		/// the wake only keeps the sleep's proof from being carried across one.
		/// </remarks>
		private void WakeFromStage()
		{
			if (stageWake is null || !stageWake.IsAsleep)
			{
				return;
			}
			CatchUpSleptTicks();
			stageWake.Wake();
		}

		/// <summary>
		/// A batched server step: the player-state stage expires the cooldowns (<see cref="FishMMO.Abilities.CooldownExpirySystem"/>),
		/// so <see cref="OnReplicate"/> is not called; this keeps the tick it would have recorded.
		/// </summary>
		/// <remarks>
		/// Not before the first replicate (that one translates cooldowns added before it), and not while the cooldowns are
		/// still held here rather than on the entity the system walks. The stage runs after equipment, before abilities,
		/// neither of which reads or writes cooldowns before it in the tick. A dedicated server announces nothing, so no
		/// event is lost; the reconcile snapshot sees the change through the set's version.
		/// </remarks>
		public bool HandOffToStage(uint tick, bool created) => HandOff(tick, true);

		/// <summary>
		/// An NPC's server step: the NPC-state stage expires its cooldowns (<see cref="FishMMO.Abilities.CooldownExpirySystem"/>).
		/// It does not sleep: an NPC's step calls it whenever the step runs.
		/// </summary>
		public bool HandOffToNpcStage(uint tick) => HandOff(tick, false);

		private bool HandOff(uint tick, bool sleep)
		{
			if (lastReplicateTick == NetworkLoopManager.UnsetTick || tick == NetworkLoopManager.UnsetTick)
			{
				return false;
			}
			// Finds the entity's set (moving anything held here onto it); false when there is none to step.
			_ = Set.Count;
			if (setLink.World is null)
			{
				return false;
			}
			lastReplicateTick = tick;
			hasSeenFirstReplicate = true;
			/* And it sleeps: on a batched step its replicate does nothing the stage does not, so it is not called again until
			 * a step outside the batch or a change from outside wakes it (WakeFromStage); the ticks between are recorded
			 * from the player's step when read (RecordedReplicateTick). */
			if (sleep)
			{
				stageWake?.SleepUntil(PlayerStateWake.NoDueTick);
			}
			return true;
		}

		/// <summary>
		/// Converts cooldowns created before the first replicate tick from the local tick's space into
		/// the replicate-tick domain used by <see cref="ExpireElapsed"/>.
		/// </summary>
		/// <param name="tickOffset">Signed offset from the local tick's space to replicate-tick space.</param>
		private void TranslatePreReplicateCooldownTicks(int tickOffset)
		{
			ref CooldownSet set = ref Set;
			if (tickOffset == 0 || set.Count == 0)
			{
				return;
			}

			// Each start moves by the same offset; the ids, and so the order, stay as they are.
			float tickDelta = TickDelta;
			for (int i = 0; i < set.Count; i++)
			{
				ref CooldownEntry entry = ref set.Entries[i];
				entry.StartTick = AddSignedTickOffset(entry.StartTick, tickOffset);
				entry.TickDelta = tickDelta;
			}
			set.Version++;
			snapshotDirty = true;
		}

		/// <summary>
		/// Records this tick's cooldowns: their <see cref="CooldownControllerComponent.CooldownsChecksum"/> on every simulating
		/// peer, so a wrong prediction of them opens a replay, and on the server the cooldowns themselves
		/// (<see cref="CooldownControllerComponent.Cooldowns"/>) when they changed, which a restore reads back.
		/// </summary>
		/// <remarks>
		/// Runs on the predicting client and on replayed ticks too, so it changes no cooldown: it reads the set, and only the
		/// server writes the list. The snapshot is the cached one while the set is unchanged, so an unchanged tick compares
		/// one reference, works out no checksum and writes nothing.
		/// </remarks>
		/// <param name="reconcileData">Mutable unified reconcile payload.</param>
		public void OnCreateReconcile(ref CharacterReconcileData reconcileData)
		{
			CooldownReconcileEntry[] entries = CreateReconcileSnapshot();
			CooldownControllerComponent component = base.Component;
			if (component is not null && ReferenceEquals(component, recordedOn) && ReferenceEquals(entries, recordedSnapshot))
			{
				return;
			}
			if (!ReferenceEquals(entries, checksumSnapshot))
			{
				snapshotChecksum = CooldownReconcileEntry.Checksum(entries);
				checksumSnapshot = entries;
			}
			if (component is null)
			{
				return;
			}
			// A client records every tick (a replay's ticks each hold their own); the server records only a change.
			if (!base.IsServerStarted || component.CooldownsChecksum.Value != snapshotChecksum)
			{
				component.CooldownsChecksum.Value = snapshotChecksum;
			}
			if (base.IsServerStarted && !ReferenceEquals(entries, writtenSnapshot))
			{
				ReconcileArrayReuse.Write(component.Cooldowns, entries);
				writtenSnapshot = entries;
			}
			if (base.IsServerStarted)
			{
				recordedOn = component;
				recordedSnapshot = entries;
			}
		}

		/// <inheritdoc/>
		public void OnServerTick()
		{
		}

		/// <inheritdoc/>
		public bool RunsServerTick => false;

		/// <summary>
		/// Restores cooldowns from authoritative reconcile state: the server's cooldowns of the restored tick, which
		/// <see cref="CooldownControllerComponent.Cooldowns"/> holds at a restore.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The owner always reconciles — this is the authority for its own cooldown simulation, and
		/// the correction that removes a cooldown it mispredicted.
		/// </para>
		/// <para>
		/// A non-owner only reconciles a forwarded object, because that is the only mode in which
		/// it runs the ability simulation at all and therefore the only mode in which a peer's
		/// cooldowns mean anything to it. The component is the controller's alone
		/// (<see cref="ComponentAudience.ControllerOnly"/>), so the guard states the contract. See <see cref="ObserverSyncMode"/>.
		/// </para>
		/// </remarks>
		/// <param name="rd">Unified reconcile payload.</param>
		public void OnReconcile(CharacterReconcileData rd)
		{
			if (!base.IsOwner && !ObserverSyncMode.ObserversConsumeReconcile(Host))
			{
				return;
			}
			CooldownControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			RestoreFromReconcile(component.Cooldowns.Values);
		}

		/// <inheritdoc/>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			stageWake?.Wake();
			lastReplicateTick = NetworkLoopManager.UnsetTick;
			hasSeenFirstReplicate = false;
			resolveAuthoritativeWarningLogged = false;
			recordedOn = null;
			recordedSnapshot = null;
			writtenSnapshot = null;
			checksumSnapshot = null;
			snapshotChecksum = ReconcileArrayReuse.EmptyChecksum;
			// Both: the entity's set (the character drops its entity right after its parts reset) and anything held here.
			CooldownSetRules.Clear(ref Set);
			CooldownSetRules.Clear(ref localSet);
			setLink = EntityLink.None;
			snapshotDirty = true;
			keysToRemove.Clear();
		}

		/// <summary>
		/// True when this controller belongs to the local player's own spawned object.
		/// </summary>
		/// <remarks>
		/// Checks <see cref="NetworkObject"/> first: it does not exist before the object is spawned
		/// or after it has been despawned, and then the answer is "no".
		/// <para>
		/// Every use of this gates a LOCAL-UI announcement, and an object with no network identity has
		/// no local player to announce to — so "not spawned" and "not owner" want the same answer.
		/// <see cref="RestoreFromReconcile"/> is the one that makes this matter: it is a plain
		/// deserialisation entry point, perfectly callable — and unit-testable — without a spawned
		/// object, and the ownership gate at its end must answer for it.
		/// </para>
		/// </remarks>
		private bool IsLocalOwner => base.NetworkObject != null && base.IsOwner;

		/// <summary>
		/// Computes the signed tick offset from a source reference tick to a target reference tick.
		/// Returns 0 if either tick is <see cref="NetworkLoopManager.UnsetTick"/> or the delta exceeds
		/// the supported signed range.
		/// </summary>
		internal static int GetSignedTickOffset(uint sourceReferenceTick, uint targetReferenceTick, string context)
		{
			if (sourceReferenceTick == NetworkLoopManager.UnsetTick || targetReferenceTick == NetworkLoopManager.UnsetTick)
			{
				return 0;
			}

			long delta = (long)targetReferenceTick - sourceReferenceTick;
			if (delta < int.MinValue || delta > int.MaxValue)
			{
				Log.Warning("CooldownController",
					$"{context}: tick offset from {sourceReferenceTick} to {targetReferenceTick} is outside the supported signed range; leaving serialized cooldown ticks unchanged.");
				return 0;
			}

			return (int)delta;
		}

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		/// <summary>
		/// Adds a signed tick offset to an unsigned tick value, wrapping on overflow.
		/// </summary>
		internal static uint AddSignedTickOffset(uint tick, int tickOffset)
		{
			return unchecked((uint)((long)tick + tickOffset));
		}

		/// <summary>
		/// Removes all cooldowns that have expired as of <paramref name="currentTick"/>.
		/// Because <see cref="CooldownInstance"/> is immutable, this only removes entries —
		/// it never mutates them. Safe to call during replay since the same tick always
		/// produces the same expiration result.
		/// <para>
		/// Nothing is walked inside the window the last full walk proved quiet (<see cref="CooldownSetRules.CollectExpired"/>):
		/// every character asks this every tick, and almost every tick the answer is no.
		/// </para>
		/// </summary>
		/// <param name="currentTick">The current network tick.</param>
		public void ExpireElapsed(uint currentTick)
		{
			keysToRemove.Clear();
			ref CooldownSet set = ref Set;
			if (set.Count == 0)
			{
				return;
			}

			CooldownEntry[] entriesBefore = set.Entries;
			uint versionBeforeRemovals = set.Version;
			int removals = CooldownSetRules.CollectExpired(ref set, currentTick, keysToRemove);
			if (removals == 0)
			{
				return;
			}

			for (int i = 0; i < removals; i++)
			{
				RemoveCooldown(keysToRemove[i]);
			}
			keysToRemove.Clear();

			// The survivors' window still holds when only those removals changed the set; a removal handler that changed
			// it further leaves the proof stale, and the next tick walks again. Only for the same set: one the cooldowns
			// moved to meanwhile keeps its own proof.
			ref CooldownSet after = ref Set;
			if (ReferenceEquals(after.Entries, entriesBefore))
			{
				after.Quiet.Version = unchecked(versionBeforeRemovals + (uint)removals);
			}
		}

		/// <summary>
		/// Checks if an ability is on cooldown at the given tick.
		/// </summary>
		/// <param name="id">Ability ID.</param>
		/// <param name="currentTick">The current network tick.</param>
		/// <returns>True if on cooldown, otherwise false.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsOnCooldown(long id, uint currentTick)
		{
			return CooldownSetRules.IsOnCooldown(in Set, id, currentTick);
		}

		/// <summary>
		/// Maps a raw authoritative tick to the current replicate-domain tick when available.
		/// </summary>
		/// <param name="serverTick">Fallback authoritative tick.</param>
		/// <returns>The current replicate-domain tick if one can be derived, otherwise <paramref name="serverTick"/>.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public uint ResolveAuthoritativeTick(uint serverTick)
		{
			uint replicateReferenceTick = RecordedReplicateTick;
			if (predictionController != null)
			{
				if (predictionController.PendingReplicateTickSnapshot != NetworkLoopManager.UnsetTick)
				{
					replicateReferenceTick = predictionController.PendingReplicateTickSnapshot;
				}
				else if (predictionController.CurrentReplicateTickSnapshot != NetworkLoopManager.UnsetTick)
				{
					replicateReferenceTick = predictionController.CurrentReplicateTickSnapshot;
				}
			}

			if (replicateReferenceTick == NetworkLoopManager.UnsetTick)
			{
				// Logged for the local player's own character only: every observed character takes this path once on
				// spawn (its state arrives before any replicate), which is expected and would flood the log in a crowd.
				if (!hasSeenFirstReplicate && !resolveAuthoritativeWarningLogged && base.IsOwner)
				{
					// Expected until the first replicate arrives — reconcile corrects it.
					Log.Debug("CooldownController",
						$"ResolveAuthoritativeTick called before first OnReplicate. serverTick={serverTick} returned untranslated. StartTick will be corrected by reconcile.");
					resolveAuthoritativeWarningLogged = true;
				}
				// CONSERVATIVE HARDENING: prefer the live local tick over the caller's raw serverTick so
				// every pre-replicate cooldown is anchored in the SAME local-tick domain that
				// TranslatePreReplicateCooldownTicks assumes for its uniform offset. The null guard keeps
				// this safe before the system is linked.
				return base.NetworkLoopManager != null
					? base.NetworkLoopManager.Tick
					: serverTick;
			}

			return replicateReferenceTick;
		}

		/// <summary>
		/// Tries to get the remaining cooldown time in seconds for an ability.
		/// </summary>
		/// <param name="id">Ability ID.</param>
		/// <param name="currentTick">The current network tick.</param>
		/// <param name="cooldown">Remaining cooldown time in seconds.</param>
		/// <returns>True if found and still on cooldown, otherwise false.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetCooldown(long id, uint currentTick, out float cooldown)
		{
			if (CooldownSetRules.TryGet(in Set, id, out CooldownEntry entry) &&
				CooldownRules.IsOnCooldown(entry.StartTick, entry.DurationTicks, currentTick))
			{
				cooldown = ToInstance(in entry).RemainingTime(currentTick);
				return true;
			}
			cooldown = 0.0f;
			return false;
		}

		/// <summary>
		/// Tries to get the full cooldown instance for an ability or consumable.
		/// </summary>
		/// <param name="id">Ability or consumable template ID.</param>
		/// <param name="instance">The cooldown instance.</param>
		/// <returns>True if a cooldown is tracked for the id.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetCooldownInstance(long id, out CooldownInstance instance)
		{
			if (CooldownSetRules.TryGet(in Set, id, out CooldownEntry entry))
			{
				instance = ToInstance(in entry);
				return true;
			}
			instance = default;
			return false;
		}

		/// <summary>
		/// Adds a cooldown for the specified ability.
		/// </summary>
		/// <param name="id">Ability ID.</param>
		/// <param name="cooldown">Cooldown instance.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void AddCooldown(long id, CooldownInstance cooldown)
		{
			CooldownEntry entry = ToEntry(id, in cooldown);
			bool existed = CooldownSetRules.Set(ref Set, in entry);
			snapshotDirty = true;
			// A sleeping NPC counts its new expiry (CooldownController.ServerStep); a sleeping player looks again next step.
			serverStepWaker?.WakeServerStep();
			WakeFromStage();

			if (!IsLocalOwner)
			{
				return;
			}

			if (existed)
			{
				ICooldownController.OnUpdateCooldown?.Invoke(id, cooldown);
			}
			else
			{
				ICooldownController.OnAddCooldown?.Invoke(id, cooldown);
			}
		}

		/// <summary>
		/// Removes the cooldown for the specified ability.
		/// </summary>
		/// <param name="id">Ability ID.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void RemoveCooldown(long id)
		{
			CooldownSetRules.Remove(ref Set, id);
			snapshotDirty = true;
			WakeFromStage();

			// Skip event invocation when invoked from a replayed prediction tick to
			// avoid duplicate UI / ECA dispatch. Non-replay callers (live owner ExpireElapsed
			// pass, external code) still fire the event.
			if (IsLocalOwner && !isReplayingTick)
			{
				ICooldownController.OnRemoveCooldown?.Invoke(id);
			}
		}

		/// <summary>
		/// Clears all cooldowns.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Clear()
		{
			CooldownSetRules.Clear(ref Set);
			snapshotDirty = true;
			WakeFromStage();
		}

		/// <summary>
		/// Creates a reconcile snapshot of all active cooldowns.
		/// Returns the cached array when cooldowns haven't changed since the last call.
		/// Returns null when no cooldowns are active.
		/// </summary>
		/// <remarks>
		/// Always allocates a fresh array when dirty, even if the length matches.
		/// The delta serializer holds a reference to the previous tick's snapshot;
		/// mutating in-place would silently update that reference, making prev == next
		/// and masking the change (zero bytes sent when bytes should have been sent).
		/// </remarks>
		public CooldownReconcileEntry[] CreateReconcileSnapshot()
		{
			ref CooldownSet set = ref Set;
			if (set.Count == 0)
			{
				cachedSnapshot = null;
				snapshotDirty = false;
				return null;
			}

			// Also stale when the set changed without this controller (another writer of the component) or is another set.
			if (!snapshotDirty && cachedSnapshot != null && snapshotVersion == set.Version && ReferenceEquals(snapshotEntries, set.Entries))
			{
				return cachedSnapshot;
			}

			// Always allocate fresh — never reuse the old array in-place.
			cachedSnapshot = new CooldownReconcileEntry[set.Count];

			// In id order, as the set holds them.
			for (int i = 0; i < set.Count; i++)
			{
				cachedSnapshot[i] = new CooldownReconcileEntry
				{
					AbilityID = set.Entries[i].Id,
					StartTick = set.Entries[i].StartTick,
					DurationTicks = set.Entries[i].DurationTicks,
				};
			}
			snapshotDirty = false;
			snapshotVersion = set.Version;
			snapshotEntries = set.Entries;
			return cachedSnapshot;
		}

		/// <summary>The set's version and array <see cref="cachedSnapshot"/> was taken from.</summary>
		private uint snapshotVersion;

		/// <summary>See <see cref="snapshotVersion"/>.</summary>
		private CooldownEntry[] snapshotEntries;

		/// <summary>
		/// Restores cooldown state from a reconcile snapshot, replacing current entries only when they differ.
		/// </summary>
		public void RestoreFromReconcile(CooldownReconcileEntry[] entries) => RestoreFromReconcile((IReadOnlyList<CooldownReconcileEntry>)entries);

		/// <summary>
		/// Restores cooldown state from the server's cooldowns (<see cref="CooldownControllerComponent.Cooldowns"/> at a
		/// restore), replacing current entries only when they differ.
		/// </summary>
		public void RestoreFromReconcile(IReadOnlyList<CooldownReconcileEntry> entries)
		{
			ref CooldownSet set = ref Set;
			bool changed = set.Count != (entries == null ? 0 : entries.Count);
			if (!changed && entries != null)
			{
				for (int i = 0; i < entries.Count; i++)
				{
					CooldownReconcileEntry entry = entries[i];
					if (!CooldownSetRules.TryGet(in set, entry.AbilityID, out CooldownEntry cooldown) ||
						cooldown.StartTick != entry.StartTick ||
						cooldown.DurationTicks != entry.DurationTicks)
					{
						changed = true;
						break;
					}
				}
			}

			if (!changed)
			{
				return;
			}
			WakeFromStage();

			// Build a set of ability IDs that exist in the reconcile snapshot;
			// any current cooldown NOT in this set is being removed.
			reconcileIDs.Clear();
			if (entries != null)
			{
				for (int i = 0; i < entries.Count; i++)
				{
					reconcileIDs.Add(entries[i].AbilityID);
				}
			}

			/* What was on cooldown BEFORE this reconcile, so a restored entry can be announced as
			 * an update rather than an add when the bar was already sweeping it. Without the
			 * distinction a correction that merely nudges a start tick would re-fire an add on
			 * every reconcile. */
			preReconcileIDs.Clear();
			keysToRemove.Clear();
			for (int i = 0; i < set.Count; i++)
			{
				long existingID = set.Entries[i].Id;
				preReconcileIDs.Add(existingID);
				keysToRemove.Add(existingID);
			}

			// Fire removal events for entries being removed (before clearing). Gated on
			// ownership like the add/update announcements below — these events drive the LOCAL
			// player's hotkey bar, and reconcile deserialisation also runs for objects the local
			// player does not own.
			if (IsLocalOwner)
			{
				for (int i = 0; i < keysToRemove.Count; i++)
				{
					if (!reconcileIDs.Contains(keysToRemove[i]))
					{
						ICooldownController.OnRemoveCooldown?.Invoke(keysToRemove[i]);
					}
				}
			}
			keysToRemove.Clear();

			// Taken again: the handlers above could have moved the store.
			CooldownSetRules.Clear(ref Set);
			snapshotDirty = true;
			if (entries == null)
			{
				return;
			}

			float td = TickDelta;
			for (int i = 0; i < entries.Count; i++)
			{
				var restoredEntry = new CooldownEntry
				{
					Id = entries[i].AbilityID,
					StartTick = entries[i].StartTick,
					DurationTicks = entries[i].DurationTicks,
					TickDelta = td,
				};
				CooldownSetRules.Set(ref Set, in restoredEntry);
			}

			/* Restored cooldowns are ANNOUNCED, not just stored: a reconcile that hands back a
			 * cooldown the client had dropped left the set correct and the UI silent, because the
			 * hotkey bar's sweep is started by these events and by nothing else — the UI then says
			 * the ability is ready while the server goes on refusing the casts. Fired after the set
			 * is whole, and gated on ownership like AddCooldown — reconcile also runs for predicted
			 * objects the local player does not own. */
			if (!IsLocalOwner)
			{
				return;
			}

			for (int i = 0; i < Set.Count; i++)
			{
				CooldownEntry restored = Set.Entries[i];
				if (preReconcileIDs.Contains(restored.Id))
				{
					ICooldownController.OnUpdateCooldown?.Invoke(restored.Id, ToInstance(in restored));
				}
				else
				{
					ICooldownController.OnAddCooldown?.Invoke(restored.Id, ToInstance(in restored));
				}
			}
		}
	}

	/// <summary>
	/// A character's cooldowns as the server holds them (<see cref="CooldownController"/>), for its controlling client: the
	/// list the reconcile frame's cooldown array was, and the checksum that makes a wrong prediction of it open a replay.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The list is not predicted: it is server-written and read back at a restore
	/// (<see cref="CooldownController.OnReconcile"/>), when it holds the server's cooldowns of the restored tick; the
	/// <see cref="PredictionRole.Validate"/> checksum is written by every simulating peer each tick
	/// (<see cref="CooldownController.OnCreateReconcile"/>) and compared for the same client tick.
	/// </para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class CooldownControllerComponent : NetworkComponent, IMemberWriteValidator<uint>,
		ICollectionWriteValidator<NetworkListMember<CooldownReconcileEntry>, List<CooldownReconcileEntry>>
	{
		/// <summary>The server's cooldowns, in id order, written when they change.</summary>
		public readonly NetworkListMember<CooldownReconcileEntry> Cooldowns = new();

		/// <summary><see cref="CooldownReconcileEntry.Checksum"/> of this tick's cooldowns, compared with the server's.</summary>
		public readonly NetworkMember<uint> CooldownsChecksum = new(role: PredictionRole.Validate);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<CooldownReconcileEntry> networkMember, List<CooldownReconcileEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}