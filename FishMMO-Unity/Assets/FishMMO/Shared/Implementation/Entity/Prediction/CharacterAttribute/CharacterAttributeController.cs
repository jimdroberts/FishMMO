using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Client;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Server;
using Nucleus.Systems;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using CharacterAttributeControllerComponentFlags = FishMMO.Shared.CharacterAttributeControllerComponent.CharacterAttributeControllerComponentFlags;
using CharacterVitals = FishMMO.Core.CharacterVitals;
using VitalChanges = FishMMO.Core.VitalChanges;
using VitalPool = FishMMO.Core.VitalPool;
using VitalsRules = FishMMO.Core.VitalsRules;
using VitalsStageRules = FishMMO.Core.VitalsStageRules;
using VitalsStageTake = FishMMO.Core.VitalsStageTake;
using EntityLink = FishMMO.Core.EntityLink;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls all character attributes and resource attributes for an entity.
	/// Handles initialization from template databases, network member synchronization,
	/// parent/child/dependency relationship wiring, tick-based resource regeneration,
	/// and reconcile-driven synchronization of both base and resource attributes
	/// via the unified <see cref="CharacterReconcileData"/>. There is no separate
	/// broadcast path for attributes or resources: observers read members.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>A behaviour on the character's main system, not a <see cref="CharacterPart{TComponent}"/>.</b> It is placed on every
	/// character prefab and links <see cref="SystemLink.First"/> (the project default), so its component joins the system
	/// <see cref="BaseCharacter"/> declares: the members arrive with the character's spawn, and the reconcile snapshot and its
	/// checksum are restored and replayed with the prediction frame (one restore, one replay). A part of its own would link a
	/// system of its own and arrive apart from the frame it is checked against.
	/// </para>
	/// <para>
	/// It implements <see cref="ICharacterBehaviour"/> and <see cref="ICharacterPart"/> itself, with <see cref="CharacterBehaviour"/>'s
	/// surface (the proxies onto the character and the lifecycle the character forwards), since its base is
	/// <see cref="NucleusBehaviour{TComponent0}"/>.
	/// </para>
	/// <para>
	/// <b>State.</b> The owner's layer (<see cref="CharacterAttributeControllerOwnerComponent"/>) holds the reconcile snapshot
	/// and its Validate checksum; every other observer's layer (<see cref="CharacterAttributeControllerComponent"/>) holds the
	/// attribute sheet and the resource values the attribute and resource broadcasts carried, which replaces the spawn payload
	/// as well. The server writes both; a client reads its own layer as it arrives (<see cref="MemberChangeDirection.Read"/>).
	/// </para>
	/// </remarks>
	public partial class CharacterAttributeController : NucleusBehaviour<CharacterAttributeControllerComponent>, ICharacterBehaviour, ICharacterPart,
		ICharacterAttributeController, IPredictableController, IServerStepTimed
	{
		/// <summary>
		/// Execution order in the unified prediction pipeline.
		/// Runs after buff reconcile/tick and before ability processing so
		/// regenerated resources are available for same-tick activation checks.
		/// </summary>
		/// <remarks>
		/// <b>Must stay above <see cref="BuffController.Order"/> (85) and
		/// <see cref="EquipmentController.Order"/> (93).</b> This is what stops attribute modifiers
		/// compounding on every reconcile, and it is load-bearing rather than tidy.
		/// <see cref="CharacterPredictionController.Reconcile"/> walks the controllers in this
		/// order. Buff and equipment restore their own ATTRIBUTED entries — <c>Buff.Apply</c> and
		/// <c>ItemGenerator.ApplyAttributes</c> both call <c>CharacterAttribute.SetSource</c> —
		/// while <see cref="ApplyAttributeSnapshot"/> installs the server's TOTAL, with
		/// <c>SetModifierDirect</c>, as the residual between that total and whatever those sources
		/// currently sum to. Running last is what makes the residual right: it is computed against a
		/// ledger this tick's buff and equipment restores have already settled. Reorder this below
		/// either of them and the residual is measured against the PREVIOUS tick's sources, so every
		/// buff gained or item equipped on the reconciled tick lands on the sheet twice until the
		/// next reconcile happens to be measured after it.
		/// Pinned by <c>PredictionAuditRegressionTests.AttributeReconcile_RunsAfterBuffAndEquipment</c>.
		/// </remarks>
		public int Order => PredictionOrder.Attributes;

		/// <summary>
		/// Reference to the character this behaviour is attached to.
		/// </summary>
		public ICharacter Character { get; protected set; }
		/// <summary>
		/// Reference to the player character, if applicable.
		/// </summary>
		public IPlayerCharacter PlayerCharacter { get; protected set; }
		/// <summary>
		/// True if this behaviour has been initialized for its character.
		/// </summary>
		public bool Initialized { get; private set; }

		/// <summary>The character, whose network state the behaviour reads (as a part does).</summary>
		protected BaseCharacter Host { get; private set; }

		protected NetworkSystemObject NetworkObject => Host is not null ? Host.NetworkObject : null;
		protected bool IsOwner => Host is not null && Host.IsOwner;
		protected bool IsServerInitialized => Host is not null && Host.IsServerInitialized;
		protected bool IsServerStarted => Host is not null && Host.IsServerStarted;
		protected bool IsClientInitialized => Host is not null && Host.IsClientInitialized;
		protected bool IsClientStarted => Host is not null && Host.IsClientStarted;
		protected CoreManager NetworkManager => Host is not null ? Host.NetworkManager : null;
		protected bool IsSpawned => Host is not null && Host.IsSpawned;
		protected ClientManager ClientManager => Host is not null ? Host.ClientManager : null;
		protected ServerManager ServerManager => Host is not null ? Host.ServerManager : null;
		protected NetworkLoopManager NetworkLoopManager => Host is not null ? Host.NetworkLoopManager : null;

		/// <summary>The connection that controls the character (<see cref="ICharacter.Owner"/>).</summary>
		protected Connection Owner => Host is not null ? Host.Owner : null;

		/// <summary>
		/// False while <see cref="PersistentPool"/> takes the character from the pool, so the character's main system waits
		/// unstarted for the spawn whichever of its first contributors rents it.
		/// </summary>
		protected override bool CanStartSystem => !PersistentPool.IsStartHeld;

		/// <summary>
		/// Initializes this behaviour for the specified character, registers it, and calls custom initialization.
		/// Only runs once per behaviour instance.
		/// </summary>
		/// <param name="character">The character to initialize for.</param>
		public void InitializeOnce(ICharacter character)
		{
			if (Initialized || character == null)
				return;

			Initialized = true;
			Character = character;
			PlayerCharacter = character as IPlayerCharacter;
			Host = character as BaseCharacter;
			Character.RegisterCharacterBehaviour(this);

			InitializeOnce();
		}

		/// <summary>
		/// Unity OnDestroy callback. Unregisters this behaviour from its character.
		/// </summary>
		protected override void OnDestroy()
		{
			base.OnDestroy();
			if (Character != null)
			{
				Character.UnregisterCharacterBehaviour(this);
			}
			Character = null;
			PlayerCharacter = null;
			Host = null;
		}

		/// <summary>
		/// Called after Character.OnStartClient. Use this for local client initialization.
		/// </summary>
		public void OnStartCharacter() { }

		/// <summary>
		/// Called right before Character.OnStopClient. Use this for local client cleanup.
		/// </summary>
		public void OnStopCharacter() { }

		void ICharacterPart.NoteNetworkRole(bool serverStarted) { }

		/// <summary>Both peers: the character's network object is stopping (forwarded by the character).</summary>
		public void OnStopNetwork() { }

		/// <summary>Client: the character started on this client (forwarded by the character, after its own start).</summary>
		public void OnStartClient() { }

		/// <summary>Client: the character is stopping on this client (forwarded before the character's own stop).</summary>
		public void OnStopClient() { }

		/// <summary>Client: the character's controller changed on a client that controls it now or did before.</summary>
		public void OnOwnershipClient(Connection prevOwner) { }

		/// <summary>
		/// Cached non-resource attribute snapshot, rebuilt lazily by
		/// <see cref="CreateAttributeSnapshot"/>. Held by reference and re-emitted
		/// across consecutive ticks when no attribute mutated, so the delta
		/// serializer's <c>ReferenceEquals</c> fast-path produces zero network bytes.
		/// </summary>
		private AttributeReconcileEntry[] cachedAttributeSnapshot;

		/// <summary>Server: the component and snapshot last recorded, so a tick that changed neither reads and writes no member.</summary>
		private CharacterAttributeControllerComponent recordedOn;
		private AttributeReconcileEntry[] recordedSnapshot;

		/// <summary>
		/// The snapshot <see cref="attributesChecksum"/> was computed from, compared by reference: an unchanged sheet hands
		/// back the same array (<see cref="CreateAttributeSnapshot"/>), so the checksum is computed once per change.
		/// </summary>
		private AttributeReconcileEntry[] checksumSnapshot;

		/// <summary>True once <see cref="checksumSnapshot"/> holds a computed snapshot, a null one included.</summary>
		private bool hasChecksumSnapshot;

		/// <summary><see cref="AttributeReconcileEntry.Checksum"/> of <see cref="checksumSnapshot"/>.</summary>
		private uint attributesChecksum = ReconcileArrayReuse.EmptyChecksum;

		/// <summary>
		/// Server: the snapshot last written to <see cref="CharacterAttributeControllerOwnerComponent.Attributes"/>, compared by
		/// reference, so the list is written once per change rather than every tick.
		/// </summary>
		private AttributeReconcileEntry[] writtenAttributes;

		/// <summary>True once <see cref="writtenAttributes"/> holds a written snapshot, a null one included.</summary>
		private bool hasWrittenAttributes;

		/// <summary>
		/// When true, <see cref="cachedAttributeSnapshot"/> is stale and must be rebuilt
		/// on the next <see cref="CreateAttributeSnapshot"/> call.
		/// </summary>
		private bool attributeSnapshotDirty = true;

		/// <summary>
		/// Cached sorted template IDs for attributes. Rebuilt only when the attribute
		/// key set changes so we can avoid sorting on every value mutation.
		/// </summary>
		private int[] cachedSortedTemplateIDs;

		/// <summary>
		/// Cached sorted attribute references matching <see cref="cachedSortedTemplateIDs"/>.
		/// This removes dictionary lookups from the hot snapshot creation path.
		/// </summary>
		private CharacterAttribute[] cachedSortedAttributes;

		/// <summary>
		/// Monotonic version counter incremented whenever the attribute keyset changes
		/// (add/remove). Used to invalidate <see cref="cachedSortedTemplateIDs"/> /
		/// <see cref="cachedSortedAttributes"/> even when an add+remove leaves Count
		/// unchanged (which the length-only check would miss).
		/// Using <c>ulong</c> instead of <c>uint</c> to avoid wrap-around in very
		/// long-running servers (uint wraps in ~4 billion increments).
		/// </summary>
		private ulong attributeStructureVersion;

		/// <summary>
		/// The <see cref="attributeStructureVersion"/> at which the cached sorted
		/// ordering was last built. When this drifts from the current version the
		/// cache is rebuilt.
		/// </summary>
		private ulong cachedSortedStructureVersion;

		/// <summary>
		/// While true, attribute-update notifications (raised during reconcile restore)
		/// MUST NOT mark <see cref="cachedAttributeSnapshot"/> dirty. Reconcile restores
		/// the canonical state from the server snapshot — invalidating the snapshot here
		/// would force a needless rebuild and break <c>ReferenceEquals</c> identity on
		/// the next tick when nothing has actually changed.
		/// </summary>
		private bool suppressAttributeDirty;

		/// <summary>
		/// When true, <see cref="EnqueueNotification"/> is a no-op and all attribute-change
		/// events are fully discarded. Set during prediction replay so listeners (UI callbacks,
		/// ECA triggers, passive proc systems) cannot observe intermediate resimulation states.
		/// <para>
		/// Without this guard a listener triggered transitively by <see cref="Regenerate"/>
		/// (e.g. a resource.Gain callback that mutates another attribute) can enqueue a second
		/// wave of notifications that <see cref="EndPropagation"/> then drains, leaking
		/// replay side-effects into the committed state even after
		/// <see cref="DiscardPendingNotifications"/> has cleared the first wave.
		/// </para>
		/// Must be cleared in a <c>finally</c> block to guarantee it cannot get stuck <c>true</c>
		/// after an exception.
		/// </summary>
		private bool suppressNotifications;

		/// <summary>
		/// Nesting depth for external notification-suppression scopes. This prevents
		/// an inner replay-safe system from clearing <see cref="suppressNotifications"/>
		/// while an outer replay/reconcile scope is still active.
		/// </summary>
		private int notificationSuppressionDepth;

		/// <summary>
		/// Reference to the ScriptableObject database containing all character attribute templates.
		/// Used to initialize and manage available attributes for this character.
		/// </summary>
		public CharacterAttributeTemplateDatabase CharacterAttributeDatabase;

		/// <summary>
		/// Template ID for the health resource attribute (e.g., HP).
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int HealthResourceTemplateID;
		/// <summary>
		/// Template ID for the health regeneration attribute.
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int HealthRegenerationTemplateID;
		/// <summary>
		/// Template ID for the mana resource attribute (e.g., MP).
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int ManaResourceTemplateID;
		/// <summary>
		/// Template ID for the mana regeneration attribute.
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int ManaRegenerationTemplateID;
		/// <summary>
		/// Template ID for the stamina resource attribute.
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int StaminaResourceTemplateID;
		/// <summary>
		/// Template ID for the stamina regeneration attribute.
		/// </summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int StaminaRegenerationTemplateID;

		/// <summary>
		/// Time in seconds between resource regeneration ticks.
		/// Configurable per character type (e.g., NPCs may use a different rate than players).
		/// </summary>
		/// <remarks>
		/// One second, not five. Drain is per-tick and smooth, so a five second pulse made recovery
		/// arrive in a handful of visible jumps — 100 stamina came back as five 20-point steps, the
		/// first of which was up to five seconds after the bar emptied. That asymmetry is what read
		/// as the regen system being frozen (issue #151).
		/// <para>
		/// The pulse got finer, not stronger: see <see cref="REGEN_AUTHORING_WINDOW_SECONDS"/>.
		/// </para>
		/// </remarks>
		[SerializeField]
		[Tooltip("Time in seconds between resource regeneration ticks.")]
		private float regenTickRate = 1.0f;

		/// <summary>
		/// The window, in seconds, that a regeneration template's value is authored against.
		/// </summary>
		/// <remarks>
		/// Regen templates hold whole numbers — Stamina Regeneration is 20, Mana Regeneration is 1 —
		/// and those were amounts per five second pulse, so the real rates are 4/s and 0.2/s. This
		/// makes that implicit contract explicit and divides by it, so changing
		/// <see cref="regenTickRate"/> changes only how finely regen is delivered and never how
		/// much of it arrives.
		/// <para>
		/// It is a constant rather than a rescale of the template assets because the rates are not
		/// all representable as whole numbers at the new cadence: stamina would be 4 per pulse, but
		/// mana would be 0.2, and the field is an int. Rescaling the assets would have silently
		/// multiplied mana regeneration by five.
		/// </para>
		/// </remarks>
		private const float REGEN_AUTHORING_WINDOW_SECONDS = 5.0f;

		/// <summary>
		/// How long a resource stops regenerating after it was last spent, in seconds.
		/// </summary>
		/// <remarks>
		/// Regen used to run while a resource was being consumed, so holding sprint drew stamina at
		/// 5/s while regen returned 4/s and the bar barely moved — the cost of sprinting was very
		/// nearly refunded as it was paid. Spending a resource now suppresses its own regeneration
		/// briefly, so the drain is the drain.
		/// <para>
		/// Scoped per resource: spending stamina does not stop mana coming back. One second is long
		/// enough that continuous use fully suppresses regen without the pause being noticeable
		/// once the player stops.
		/// </para>
		/// </remarks>
		private const float REGEN_CONSUMPTION_LOCKOUT_SECONDS = 1.0f;

		/// <summary>
		/// Propagation depth counter for batched attribute graph updates.
		/// While > 0, attribute change notifications are deferred.
		/// </summary>
		private int propagationDepth;

		/// <summary>
		/// Attributes whose <see cref="CharacterAttribute.OnAttributeUpdated"/> event
		/// has been deferred during the current propagation batch.
		/// <para>
		/// <b>Deduplication semantics:</b> because this is a <c>HashSet</c>, an attribute
		/// that mutates multiple times within a single propagation batch produces only
		/// <em>one</em> notification to listeners — the "changed at least once" model.
		/// Systems that need per-mutation events (delta accumulation, threshold crossings,
		/// or before/after state comparisons) must not rely on this queue for that purpose.
		/// </para>
		/// </summary>
		private readonly HashSet<CharacterAttribute> pendingNotifications = new HashSet<CharacterAttribute>();

		/// <summary>
		/// Reusable set buffer for tracking which template IDs appear in the current
		/// reconcile snapshot. Allocated once and cleared before each use in
		/// <see cref="ApplyAttributeSnapshot"/> to avoid a per-reconcile
		/// <c>HashSet&lt;int&gt;</c> allocation on the reconcile path.
		/// </summary>
		private readonly HashSet<int> reconcileSeenIDs = new HashSet<int>();

		/// <summary>
		/// Reusable buffer for draining <see cref="pendingNotifications"/> without
		/// iterator-invalidation issues if a listener triggers a new propagation.
		/// </summary>
		private readonly List<CharacterAttribute> notificationDrainBuffer = new List<CharacterAttribute>();

		/// <summary>
		/// Stable comparer used to sort the notification drain buffer by Template.ID so
		/// listener invocation order is deterministic across platforms and rehash boundaries
		/// (HashSet enumeration order is not specified). Required for prediction determinism
		/// when multiple attributes mutate within the same propagation batch.
		/// <para>
		/// Implemented as a sealed singleton <see cref="IComparer{T}"/> rather than a
		/// <c>Comparison&lt;T&gt;</c> delegate so that <see cref="List{T}.Sort(IComparer{T})"/>
		/// can be called without allocating an intermediate <c>FunctorComparer&lt;T&gt;</c>
		/// wrapper on the heap. <c>List&lt;T&gt;.Sort(Comparison&lt;T&gt;)</c> boxes the
		/// delegate into a heap-allocated wrapper internally in Unity Mono — a per-drain GC
		/// hit that compounds for every character with attribute changes in the same tick.
		/// </para>
		/// </summary>
		private sealed class CharacterAttributeIDComparer : IComparer<CharacterAttribute>
		{
			/// <summary>Singleton — avoids any allocation at the call site.</summary>
			internal static readonly CharacterAttributeIDComparer Instance = new CharacterAttributeIDComparer();
			private CharacterAttributeIDComparer() { }
			/// <inheritdoc/>
			public int Compare(CharacterAttribute x, CharacterAttribute y) =>
				x.Template.ID.CompareTo(y.Template.ID);
		}

		/// <summary>
		/// Maximum number of consecutive notification drain passes inside a single
		/// <see cref="EndPropagation"/> call. Each pass may dispatch many listener
		/// notifications; this caps re-enqueue depth rather than listener count.
		/// A well-behaved listener should never
		/// re-enqueue the attribute it just received in a way that causes unbounded
		/// re-notification, but without graph cycles the cycle-detection in
		/// <see cref="ValidateGraphAcyclic"/> does not cover listener-level re-entrancy.
		/// This cap converts a potential tick-time hang into a detectable error.
		/// Set to 1 000 (not 10 000) so a runaway listener cannot freeze an entire
		/// server tick before the guard fires.
		/// </summary>
		private const int MaxNotificationDrainIterations = 1000;

		/// <summary>
		/// Guard flag preventing re-entrant notification draining.
		/// </summary>
		private bool isDrainingNotifications;

		/// <inheritdoc/>
		public bool IsPropagating => propagationDepth > 0;

		/// <inheritdoc/>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void BeginPropagation()
		{
			propagationDepth++;
			// Every change to the graph's numbers starts here: the beat's inputs (ceilings, rates) may move.
			if (vitalsArmed || stageAsleep)
			{
				NoteAttributeChange();
			}
		}

		/// <inheritdoc/>
		public void EndPropagation()
		{
			// Guard against underflow: each EndPropagation must pair with a BeginPropagation.
			// An underflow corrupts IsPropagating reporting and may cascade into silent
			// notification loss; log and return rather than going negative.
			if (propagationDepth <= 0)
			{
				propagationDepth = 0;
				Log.Error("CharacterAttributeController",
					"EndPropagation called without a matching BeginPropagation (propagationDepth <= 0). " +
					"Begin/End mismatch detected; call ignored to prevent depth underflow.");
				return;
			}

			if (--propagationDepth > 0)
			{
				return;
			}
			propagationDepth = 0;

			if (isDrainingNotifications)
			{
				// Re-entrant — the outer EndPropagation will drain new entries.
				return;
			}

			isDrainingNotifications = true;
			try
			{
				int drainIterations = 0;
				while (pendingNotifications.Count > 0)
				{
					// Safety valve: a listener that re-enqueues the attribute it just received
					// can cause unbounded re-notification even without a dependency-graph cycle
					// (ValidateGraphAcyclic only covers graph topology, not listener behaviour).
					// Cap iterations and hard-fail to prevent a tick-time hang.
					if (++drainIterations > MaxNotificationDrainIterations)
					{
						Log.Error("CharacterAttributeController",
							$"EndPropagation exceeded {MaxNotificationDrainIterations} drain iterations. " +
							"A notification listener is likely re-enqueueing attributes; discarding queue to prevent an infinite loop.");
						pendingNotifications.Clear();
						break;
					}

					notificationDrainBuffer.Clear();
					foreach (CharacterAttribute attr in pendingNotifications)
					{
						notificationDrainBuffer.Add(attr);
					}
					pendingNotifications.Clear();

					// Sort by stable Template.ID so listener invocation order matches
					// across server and client during reconcile replay. HashSet enumeration
					// order is unspecified and can drift across .NET runtime versions.
					notificationDrainBuffer.Sort(CharacterAttributeIDComparer.Instance);

					for (int i = 0; i < notificationDrainBuffer.Count; i++)
					{
						CharacterAttribute drainAttr = notificationDrainBuffer[i];
						// Per-listener isolation: one misbehaving listener must not abort the
						// entire propagation pass and leave subsequent listeners without
						// their notifications. Log and continue.
						try
						{
							drainAttr.OnAttributeUpdated?.Invoke(drainAttr);
						}
						catch (Exception ex)
						{
							// Null-conditional: Template should never be null on a live attribute, but
							// guarding prevents a secondary NRE inside the catch masking the original.
							Log.Error("CharacterAttributeController",
								$"EndPropagation: listener on attribute TemplateID={drainAttr?.Template?.ID.ToString() ?? "unknown"} threw an exception; " +
								$"skipping to preserve remaining notifications. Exception: {ex}");
						}
					}
				}
			}
			finally
			{
				isDrainingNotifications = false;
			}
		}

		/// <summary>
		/// Discards any queued notifications without touching propagation stack state.
		/// CRITICAL: must NOT reset <see cref="propagationDepth"/> or
		/// <see cref="isDrainingNotifications"/> — doing so corrupts the propagation
		/// stack if called from within a nested BeginPropagation/EndPropagation pair
		/// (e.g. during replay nested inside another prediction system), causing
		/// orphaned notifications and EndPropagation to decrement below zero.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void DiscardPendingNotifications()
		{
			pendingNotifications.Clear();
		}

		/// <inheritdoc/>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void EnqueueNotification(CharacterAttribute attribute)
		{
			// suppressNotifications is set during prediction replay so that listener
			// side-effects (UI updates, ECA triggers) do not fire during resimulation,
			// and so that a listener which mutates an attribute cannot enqueue a second
			// wave of notifications that escapes DiscardPendingNotifications.
			if (suppressNotifications)
			{
				// Not dispatched, but remembered: the replay's result is the state the displays must end on (see
				// AnnounceChangesMadeDuringReplay). Recording runs no listener, so nothing leaks out of the replay.
				unannouncedChanges.Add(attribute);
				return;
			}
			pendingNotifications.Add(attribute);
		}

		/// <summary>
		/// Attributes changed while notifications were suppressed (a prediction replay), not yet announced.
		/// </summary>
		private readonly HashSet<CharacterAttribute> unannouncedChanges = new HashSet<CharacterAttribute>();

		/// <summary>
		/// Tells listeners, once, about every attribute a replay changed without telling them. Called on the first live tick
		/// after a correction.
		/// </summary>
		/// <remarks>
		/// A correction first restores the server's state at an earlier tick, which notifies, and then replays the ticks since,
		/// which does not. When the replay changes a value again, the displays are left on the restored one. Reported as the
		/// Equipment panel keeping a buff's attributes after the buff ran out: the owner expired it on time and the panel
		/// updated, a reconcile from before the expiry put the buff's bonus back (announced), and the replay took it off again
		/// (silenced). Removing a buff by hand worked because the server removed it, so no replay re-removed it. The resource
		/// bars had the same fault and their own fix (PresentResourcesIfStale); this covers every attribute.
		/// </remarks>
		internal void AnnounceChangesMadeDuringReplay()
		{
			if (unannouncedChanges.Count == 0)
			{
				return;
			}
			if (IsServerStarted)
			{
				unannouncedChanges.Clear();
				return;
			}
			BeginPropagation();
			try
			{
				foreach (CharacterAttribute attribute in unannouncedChanges)
				{
					pendingNotifications.Add(attribute);
				}
				unannouncedChanges.Clear();
			}
			finally
			{
				EndPropagation();
			}
		}

		/// <inheritdoc/>
		public void BeginNotificationSuppression()
		{
			notificationSuppressionDepth++;
			suppressNotifications = true;
			BeginPropagation();
		}

		/// <inheritdoc/>
		public void EndNotificationSuppression()
		{
			EndNotificationSuppression(nameof(EndNotificationSuppression));
		}

		/// <summary>Internal implementation that decrements the suppression depth and drains pending notifications. Named overloads provide the caller context for error logging.</summary>
		/// <param name="context">The caller name for diagnostic messages if the suppression depth is already zero.</param>
		private void EndNotificationSuppression(string context)
		{
			if (notificationSuppressionDepth <= 0)
			{
				notificationSuppressionDepth = 0;
				suppressNotifications = false;
				Log.Error("CharacterAttributeController",
					$"{context}: EndNotificationSuppression called without a matching BeginNotificationSuppression.");
				return;
			}

			try
			{
				DiscardPendingNotifications();
			}
			finally
			{
				try
				{
					EndPropagation();
				}
				catch (Exception ex)
				{
					propagationDepth = 0;
					isDrainingNotifications = false;
					pendingNotifications.Clear();
					Log.Error("CharacterAttributeController",
						$"{context}: EndPropagation threw while ending notification suppression; " +
						$"propagation state forcibly reset. Exception: {ex}");
				}

				notificationSuppressionDepth--;
				if (notificationSuppressionDepth == 0)
				{
					suppressNotifications = false;
				}
			}
		}

		/// <summary>
		/// Dictionary of all non-resource character attributes, keyed by template ID.
		/// </summary>
		private readonly Dictionary<int, CharacterAttribute> attributes = new Dictionary<int, CharacterAttribute>(FishMMO.Core.KeyComparers.Int);
		/// <summary>
		/// Dictionary of all resource character attributes (e.g., health, mana), keyed by template ID.
		/// </summary>
		private readonly Dictionary<int, CharacterResourceAttribute> resourceAttributes = new Dictionary<int, CharacterResourceAttribute>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Public accessor for all non-resource character attributes.
		/// </summary>
		public Dictionary<int, CharacterAttribute> Attributes { get { return attributes; } }

		/// <summary>Changes whenever an attribute is added to or removed from <see cref="Attributes"/>: what a cached lookup is checked against.</summary>
		public ulong AttributeStructureVersion => attributeStructureVersion;
		/// <summary>
		/// Public accessor for all resource character attributes.
		/// </summary>
		public Dictionary<int, CharacterResourceAttribute> ResourceAttributes
		{
			get
			{
				// Handed out, it may be changed outside this controller: the vital references are resolved again next step, and
				// until then the player-state stage leaves the vitals to that step.
				unchecked { resourceStructureVersion++; }
				DisarmVitalsStage();
				return resourceAttributes;
			}
		}

		/// <summary>
		/// Called once, when the character initialises its behaviours (<see cref="InitializeOnce(ICharacter)"/>).
		/// Initializes all attributes and resource attributes from the CharacterAttributeDatabase, and sets up dependencies.
		/// </summary>
		public void InitializeOnce()
		{
			if (CharacterAttributeDatabase != null)
			{
				foreach (CharacterAttributeTemplate attribute in CharacterAttributeDatabase.Attributes)
				{
					if (attribute.IsResourceAttribute)
					{
						// Resource attributes (e.g., health, mana) are initialized with current and max values.
						AddResourceAttribute(new CharacterResourceAttribute(this, attribute.ID, attribute.InitialValue, attribute.InitialValue, 0));
					}
					else
					{
						// Non-resource attributes (e.g., strength, agility) are initialized with base value.
						AddAttribute(new CharacterAttribute(this, attribute.ID, attribute.InitialValue, 0));
					}
				}

				// Set up parent/child/dependant relationships for all attributes.
				InitializeAttributeDependents();
				InitializeResourceAttributeDependents();

				// Cache regen dependency references now that the graph is fully wired.
				CacheRegenReferences();

				// Validate no cycles exist in the attribute dependency graph.
				// Cycles cause infinite recursion inside UpdateValues() during prediction
				// reconcile — a hard fail at startup is far safer than a tick-time crash.
				ValidateGraphAcyclic();
			}
			else
			{
				Log.Error("CharacterAttributeController", "Character Attribute Database is missing!");
			}

			// Force the next reconcile snapshot to include every initial attribute value.
			attributeSnapshotDirty = true;

			// The system may have linked before the character initialised its behaviours: what the spawn carried goes in now.
			ReadSpawnedMembers();
		}

		/// <summary>The observers' layer's attribute sheet (<see cref="CharacterAttributeControllerComponent.ObservedAttributes"/>).</summary>
		private const ulong ObservedAttributesFlags = (ulong)CharacterAttributeControllerComponentFlags.ObservedAttributes;

		/// <summary>The observers' layer's resource members, the fields <c>CharacterResourcesBroadcast</c> carried.</summary>
		private const ulong ObservedResourceFlags = (ulong)(CharacterAttributeControllerComponentFlags.Health |
			CharacterAttributeControllerComponentFlags.MaxHealth | CharacterAttributeControllerComponentFlags.Mana |
			CharacterAttributeControllerComponentFlags.MaxMana | CharacterAttributeControllerComponentFlags.Stamina |
			CharacterAttributeControllerComponentFlags.MaxStamina | CharacterAttributeControllerComponentFlags.ResourceSequence);

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also puts in what the spawn carried at once: its values
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.OnSystemLinked();
			base.Component.MembersChanged += OnComponentMembersChanged;
			ReadSpawnedMembers();
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
			base.OnSystemUnlinked();
		}

		/// <summary>
		/// A client reacts to its layer arriving or changing: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a
		/// change the server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			ReadMembers(memberFlags);
		}

		/// <summary>
		/// What the spawn carried, once the component is linked and the sheet is built: called from both, since the system can
		/// link before the character initialises its behaviours or after. Every value read is absolute, so reading twice is safe.
		/// </summary>
		private void ReadSpawnedMembers()
		{
			if (Initialized && base.Component != null)
			{
				ReadMembers(ulong.MaxValue);
			}
		}

		/// <summary>
		/// Client: applies the layer this client receives. Never on the server, a host included, which holds the values the
		/// members are written from (and raises a Read of its own writes).
		/// </summary>
		/// <remarks>
		/// A pure client receives one layer only, so the flags are read as the owner's layer on the client that controls the
		/// character and as the observers' layer everywhere else.
		/// </remarks>
		/// <param name="memberFlags">The members that changed; <see cref="ulong.MaxValue"/> for all of them (a spawn).</param>
		private void ReadMembers(ulong memberFlags)
		{
			CharacterAttributeControllerComponent component = base.Component;
			if (component == null || base.IsStarted(NetworkRole.Server) || !base.IsStarted(NetworkRole.Client))
			{
				return;
			}
			// The sheet changes outside a step.
			WakeStage();
			if (base.IsController(ControllerType.Client))
			{
				ReadOwnerMembers(component, memberFlags);
			}
			else
			{
				ReadObservedMembers(component, memberFlags);
			}
		}

		/// <summary>
		/// The owner's layer. Only the spawn is read here, and only the base values, as the owner-shaped spawn payload carried
		/// them; every later change of the snapshot is the restore's to apply (<see cref="OnReconcile"/>), on its own tick.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The external modifier is not applied, and that asymmetry is the whole point.</b> It is the server's TOTAL — it
		/// already contains every buff and every equipped item, because the server computed it by applying them. The owner runs
		/// the buff and equipment restores for real, so applying the total as well was a double-apply by construction: the total
		/// and each component are different contributors as far as the ledger is concerned, and both were live.
		/// </para>
		/// <para>
		/// What the owner lacks until its first restore is the region, dungeon-scaling and NPC-bonus contributions, which are
		/// server-only (<c>RegionActionGate.ShouldExecuteGameplay</c>) and which no client reconstructs, and its resources'
		/// maxima and current values: both arrive with that restore (<see cref="ApplyAttributeSnapshot"/>, the
		/// <see cref="ModifierSourceKind.Authoritative"/> residual, and <see cref="ApplyResourceState"/>), which the frame's
		/// Validate members open on the owner's first tick when they differ from what it predicted.
		/// </para>
		/// </remarks>
		private void ReadOwnerMembers(CharacterAttributeControllerOwnerComponent component, ulong memberFlags)
		{
			if (memberFlags != ulong.MaxValue)
			{
				return;
			}
			IReadOnlyList<AttributeReconcileEntry> entries = component.Attributes.Values;
			for (int i = 0; i < entries.Count; ++i)
			{
				AttributeReconcileEntry entry = entries[i];
				/* Base only. The owner's external modifier is built by the buff and equipment restores, and completed by the
				 * first reconcile's authoritative residual. */
				SetAttribute(entry.TemplateID, entry.Value);
			}
		}

		/// <summary>
		/// The observers' layer: the attribute sheet with the server's total modifiers, which an observer cannot build (it
		/// applies no buff and no item), and the resources in whole units, as the observer-shaped spawn payload and the
		/// attribute and resource broadcasts carried them.
		/// </summary>
		private void ReadObservedMembers(CharacterAttributeControllerComponent component, ulong memberFlags)
		{
			bool isSpawn = memberFlags == ulong.MaxValue;
			if ((memberFlags & ObservedAttributesFlags) != 0)
			{
				ApplyObservedAttributes(component.ObservedAttributes.Values, isSpawn);
			}
			if ((memberFlags & ObservedResourceFlags) != 0)
			{
				ReadObservedResources(component, memberFlags, isSpawn);
			}
		}

		/// <summary>
		/// Resets the state of all resource attributes by restoring their current values to their final values.
		/// </summary>
		/// <param name="asServer">True if called on the server.</param>
		public void ResetState(bool asServer)
		{
			presentedResourceValues.Clear();
			ResetBreath();

			/* The observer push baselines belong to the previous occupant of a pooled object. Left
			 * behind, the first resource push after a respawn is rate-gated against that character's
			 * numbers and the first attribute diff is measured against its sheet, so a genuinely
			 * changed value can be suppressed as "unchanged". ObservedResourcePushScheduler.Reset
			 * existed for exactly this and was called from nowhere. */
			resourcePushScheduler.Reset();
			NoteObservedResourcesMoved();
			/* The edge detector the scheduler's interval is chosen by. Left behind, a pooled object's
			 * next occupant inherits the previous character's combat state as the baseline for the
			 * out-of-combat-to-in-combat transition: a character that died in combat and whose shell
			 * is reused by one that spawns out of combat never sees the edge, so the first hit of its
			 * first fight waits out an interval sized for an idle character. Benign only by accident
			 * until now, because Reset above forces an unconditional first push — which is exactly
			 * the kind of accident the rest of this block exists to not rely on. */
			lastObservedResourceCombatState = null;
			/* And the damage controller the combat state is read THROUGH. The component set of a
			 * pooled object does not change, so re-resolving is nearly free — but the "resolved"
			 * flag latches even when the probe found nothing, and a probe that ran before Character
			 * was wired would otherwise leave this shell permanently classified as out of combat. */
			observedResourceDamageController = null;
			observedResourceDamageControllerResolved = false;
			/* The member caches: the snapshot the checksum and the owner's list were last made from belongs to the previous
			 * occupant, and a stranger's array must not stand in for this one's. */
			checksumSnapshot = null;
			hasChecksumSnapshot = false;
			attributesChecksum = ReconcileArrayReuse.EmptyChecksum;
			recordedOn = null;
			recordedSnapshot = null;
			writtenAttributes = null;
			hasWrittenAttributes = false;
			/* The sequence window belongs to the character, not to the pooled object. Left behind,
			 * the next occupant's first pushes would be compared against a stranger's counter and
			 * silently discarded until it caught up. */
			observedResourceSequence = 0;
			lastObservedResourceSequence = 0;
			hasObservedResourceSequence = false;
			lastPushedAttributes = null;

			// Reset regen state.
			regenTickInterval = 0u;
			regenIntervalSourceTickDelta = 0.0;
			nextRegenTick = 0u;
			hasNextRegenTick = false;
			lastProcessedRegenTick = 0u;
			hasLastBreathTick = false;
			hasCreatedBreathTick = false;
			ObservedHealthPushCount = 0;
			// Sampled state is meaningless for the next occupant of a pooled object. Both copies: the entity's (the character
			// drops its entity as its parts reset) and any held here. The values are copied in again before they are read.
			Vitals = default;
			localVitals = default;
			vitalsMirrored = false;
			vitalsArmed = false;
			// Asleep no more: the prediction controller wakes every controller as the object stops.
			ResetStageSleep();
			otherPoolCount = 0;
			hasLastProcessedRegenTick = false;
			hasSeenCreatedReplicate = false;

			// Reset propagation state.
			propagationDepth = 0;
			pendingNotifications.Clear();
			unannouncedChanges.Clear();
			isDrainingNotifications = false;
			// Clear suppression flags unconditionally. An exception that exits a
			// BeginPropagation/EndPropagation or replay block with one of these stuck
			// true would silently break notification dispatch or snapshot invalidation
			// for the entire remaining lifetime of the entity.
			suppressNotifications = false;
			suppressAttributeDirty = false;
			notificationSuppressionDepth = 0;

			/* Back to the template sheet before the resources are topped up, so the maximum they are
			 * filled to is this prefab's own rather than the previous occupant's. */
			RestoreTemplateBaseline();

			/* And the persistence stream with it. The load path stamps each row's version onto
			 * its attribute; anything it does not stamp must start from zero, not from whatever
			 * the previous occupant of this pooled object had reached. */
			foreach (CharacterAttribute attribute in Attributes.Values)
			{
				attribute.ResetPersistenceState();
			}
			foreach (CharacterResourceAttribute resourceAttribute in resourceAttributes.Values)
			{
				resourceAttribute.ResetPersistenceState();
			}

			foreach (CharacterResourceAttribute characterResourceAttribute in resourceAttributes.Values)
			{
				characterResourceAttribute.SetCurrentValue(characterResourceAttribute.FinalValue);
			}

			// Force full snapshot rebuild.
			cachedAttributeSnapshot = null;
			attributeSnapshotDirty = true;

			cachedSortedTemplateIDs = null;
			cachedSortedAttributes = null;
			// Bump structure version so any cached ordering is invalidated.
			unchecked { attributeStructureVersion++; }
		}

		/// <summary>
		/// Returns every attribute to the value its template authored, with no external modifier.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why a pooled object needs this.</b> External modifiers are maintained by strictly
		/// paired add/remove — a buff reverses its own contribution, an unequip subtracts what the
		/// equip added — and every one of those pairs is undone during <see cref="ResetState"/>.
		/// Every one that <em>completes</em>, at least: <c>BuffController.TryRemoveBuffEffects</c>
		/// gives up when a template's <c>OnRemove</c> throws, and it is right to, because a partial
		/// reversal is worse than none. That leaves a residue on the object, and this object is
		/// about to be handed out again as a different character.
		/// </para>
		/// <para>
		/// So the sheet is restored rather than repaired. Nothing needs to know WHICH modifiers
		/// leaked or what they were worth — the authored template value is the correct state for an
		/// object with no occupant, and it is exactly what <see cref="InitializeOnce"/> would have
		/// built for a freshly instantiated one. A pooled character and a fresh one now start
		/// identically, which was not true before: the pooled one began with whatever the previous
		/// occupant's buffs, gear and NPC scaling had left behind.
		/// </para>
		/// <para>
		/// <b>Safe only because of when this runs.</b> <c>ResetState</c> is reached as the character's
		/// system unlinks, i.e. as the object goes INTO the pool (the character forwards it). The next
		/// occupant's real values arrive afterwards and absolutely: a client reads them from the members
		/// the spawn carries (<see cref="ReadMembers"/>), and the server re-runs its own scaling at spawn. Calling this
		/// at any point during a live character's life would wipe its sheet.
		/// </para>
		/// </remarks>
		private void RestoreTemplateBaseline()
		{
			if (CharacterAttributeDatabase == null)
			{
				return;
			}

			/* One scope for the whole sheet: the raw values are written first and the graph is
			 * rebuilt once at the end, the same two-phase shape ApplyAttributeSnapshot uses, so no
			 * parent ever evaluates a formula against a half-reset child.
			 *
			 * SUPPRESSION rather than plain propagation, because this fires as the object goes into
			 * the pool. Every attribute on the sheet is about to change, and dispatching that to
			 * listeners would tell a UI still holding this character that its health just dropped to
			 * the template default — a despawn is not a gameplay event. EndNotificationSuppression
			 * discards the queue rather than draining it. */
			BeginNotificationSuppression();
			try
			{
				foreach (CharacterAttributeTemplate template in CharacterAttributeDatabase.Attributes)
				{
					if (template == null)
					{
						continue;
					}
					/* ClearAllModifierSources, not SetModifierDirect(0). The sheet belongs to the
					 * previous occupant of this pooled object and every contributor has to go with
					 * it. SetModifierDirect(0) would only install an authoritative residual of minus
					 * the attributed sum — a total of zero today, and the previous character's items
					 * and buffs still sitting in the ledger for the next one. */
					if (Attributes.TryGetValue(template.ID, out CharacterAttribute attribute))
					{
						attribute.SetValueDirect(template.InitialValue);
						attribute.ClearAllModifierSources();
					}
					else if (resourceAttributes.TryGetValue(template.ID, out CharacterResourceAttribute resource))
					{
						resource.SetValueDirect(template.InitialValue);
						resource.ClearAllModifierSources();
					}
				}

				foreach (CharacterAttribute attribute in Attributes.Values)
				{
					attribute.UpdateValues(false);
				}
				foreach (CharacterResourceAttribute resource in resourceAttributes.Values)
				{
					resource.UpdateValues(false);
				}
			}
			finally
			{
				EndNotificationSuppression(nameof(RestoreTemplateBaseline));
			}
		}

		/// <summary>
		/// Releases one contributor from every attribute on the sheet.
		/// </summary>
		/// <remarks>
		/// <para>
		/// For a source whose owner goes away without knowing which attributes it touched — a region a
		/// character walks out of, which cannot enumerate what its authored actions modified. Cheap
		/// because <see cref="CharacterAttribute.ClearSource"/> is a no-op on an attribute that source
		/// never touched, and an attribute holds a handful of contributors at most.
		/// </para>
		/// <para>
		/// Resources are walked too: a region action is free to modify a resource's maximum, and a
		/// contributor the sheet forgot on one half would be exactly the orphaned modifier the ledger
		/// exists to prevent.
		/// </para>
		/// <para>
		/// <b>Every entry the contributor holds, not the one entry <paramref name="source"/> names.</b>
		/// A contributor may write to one attribute more than once — see
		/// <see cref="ModifierSource.Index"/> — and this is the call for a source whose owner is
		/// going away, so releasing one index and stranding the rest would be exactly the orphaned
		/// modifier above. <see cref="ModifierSource.Index"/> is therefore ignored here: the caller
		/// names the CONTRIBUTOR and gets all of it.
		/// </para>
		/// </remarks>
		/// <param name="source">
		/// The contributor to release everywhere. Only its <see cref="ModifierSource.Kind"/> and
		/// <see cref="ModifierSource.Id"/> are read.
		/// </param>
		public void ClearModifierSource(ModifierSource source)
		{
			BeginPropagation();
			try
			{
				foreach (CharacterAttribute attribute in Attributes.Values)
				{
					attribute.ClearSourceGroup(source.Kind, source.Id);
				}
				foreach (CharacterResourceAttribute resource in resourceAttributes.Values)
				{
					resource.ClearSourceGroup(source.Kind, source.Id);
				}
			}
			finally
			{
				EndPropagation();
			}
		}

		/// <summary>
		/// Sets the base value and optional external modifier of a non-resource attribute by template ID.
		/// </summary>
		/// <param name="id">The template ID of the attribute.</param>
		/// <param name="value">The new base value.</param>
		/// <param name="modifier">Optional external modifier value to set.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void SetAttribute(int id, int value, int? modifier = null)
		{
			if (Attributes.TryGetValue(id, out CharacterAttribute attribute))
			{
				attribute.SetValue(value);
				if (modifier.HasValue)
				{
					attribute.SetModifier(modifier.Value);
				}
			}
		}

		/// <summary>
		/// Sets the base value, current value, and optional external modifier of a resource attribute by template ID.
		/// </summary>
		/// <param name="id">The template ID of the resource attribute.</param>
		/// <param name="value">The new base value.</param>
		/// <param name="currentValue">The new current depletable value.</param>
		/// <param name="modifier">Optional external modifier value to set.</param>
		/// <param name="clampFinalValue">If true, clamps the current value to the final value. If false, only clamps to zero.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void SetResourceAttribute(int id, int value, float currentValue, int? modifier = null)
		{
			if (resourceAttributes.TryGetValue(id, out CharacterResourceAttribute attribute))
			{
				/* Base, then MODIFIER, then the current value. The order is the whole correctness of
				 * this method: SetCurrentValue clamps against FinalValue, and FinalValue is not
				 * complete until the modifier is in. Setting the current value first clamped a
				 * character at 950/1000 down to its unbuffed 700 and lost the difference for good —
				 * UpdateValues derives the MAXIMUM and never revisits the current value, so nothing
				 * downstream recomputes it. It survived because ClampCurrentValue happens to decline
				 * to clamp while the character is not yet flagged IsLoaded, which on a client depends
				 * on whether the behaviour carrying Flags was read before this one. That is a
				 * component-order accident, not a rule; this is the rule. */
				attribute.SetValue(value);
				if (modifier.HasValue)
				{
					attribute.SetModifier(modifier.Value);
				}
				attribute.SetCurrentValue(currentValue);
			}
		}

		/// <summary>
		/// Attempts to retrieve a non-resource attribute by its template reference.
		/// </summary>
		/// <param name="template">The attribute template to look up.</param>
		/// <param name="attribute">The found attribute instance, or null.</param>
		/// <returns>True if the attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetAttribute(CharacterAttributeTemplate template, out CharacterAttribute attribute)
		{
			return Attributes.TryGetValue(template.ID, out attribute);
		}

		/// <summary>
		/// Attempts to retrieve a non-resource attribute by template ID.
		/// </summary>
		/// <param name="id">The template ID to look up.</param>
		/// <param name="attribute">The found attribute instance, or null.</param>
		/// <returns>True if the attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetAttribute(int id, out CharacterAttribute attribute)
		{
			return Attributes.TryGetValue(id, out attribute);
		}

		/// <summary>
		/// Attempts to retrieve a resource attribute by its template reference.
		/// </summary>
		/// <param name="template">The resource attribute template to look up.</param>
		/// <param name="attribute">The found resource attribute instance, or null.</param>
		/// <returns>True if the resource attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetResourceAttribute(CharacterAttributeTemplate template, out CharacterResourceAttribute attribute)
		{
			return resourceAttributes.TryGetValue(template.ID, out attribute);
		}

		/// <summary>
		/// Attempts to retrieve the health resource attribute.
		/// </summary>
		/// <param name="health">The found health resource attribute, or null.</param>
		/// <returns>True if the health attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetHealthAttribute(out CharacterResourceAttribute health)
		{
			return resourceAttributes.TryGetValue(HealthResourceTemplateID, out health);
		}

		/// <summary>
		/// Attempts to retrieve the mana resource attribute.
		/// </summary>
		/// <param name="mana">The found mana resource attribute, or null.</param>
		/// <returns>True if the mana attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetManaAttribute(out CharacterResourceAttribute mana)
		{
			return resourceAttributes.TryGetValue(ManaResourceTemplateID, out mana);
		}

		/// <summary>
		/// Attempts to retrieve the stamina resource attribute.
		/// </summary>
		/// <param name="stamina">The found stamina resource attribute, or null.</param>
		/// <returns>True if the stamina attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetStaminaAttribute(out CharacterResourceAttribute stamina)
		{
			return resourceAttributes.TryGetValue(StaminaResourceTemplateID, out stamina);
		}

		/// <summary>
		/// Attempts to retrieve a resource attribute by template ID.
		/// </summary>
		/// <param name="id">The template ID to look up.</param>
		/// <param name="attribute">The found resource attribute instance, or null.</param>
		/// <returns>True if the resource attribute was found.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool TryGetResourceAttribute(int id, out CharacterResourceAttribute attribute)
		{
			return resourceAttributes.TryGetValue(id, out attribute);
		}

		/// <summary>
		/// Adds a non-resource attribute instance to the controller if not already present.
		/// </summary>
		/// <param name="instance">The attribute instance to add.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void AddAttribute(CharacterAttribute instance)
		{
			if (Attributes.TryAdd(instance.Template.ID, instance))
			{
				// Both client and server need a fresh reconcile snapshot when the
				// attribute set changes (length-changed path produces a full-array
				// write that replaces any cached index-delta state).
				instance.OnAttributeUpdated -= CharacterAttribute_OnAttributeUpdated;
				instance.OnAttributeUpdated += CharacterAttribute_OnAttributeUpdated;

				// Invalidate cached snapshot state.
				attributeSnapshotDirty = true;

				// Bump the structure version so the sorted ordering is rebuilt even
				// when a paired add+remove leaves Count unchanged.
				unchecked { attributeStructureVersion++; }
			}
		}

		/// <summary>
		/// Invalidates the cached reconcile snapshot when any tracked attribute mutates,
		/// unless we are currently inside an authoritative reconcile restore (in which
		/// case the snapshot already matches the server and should not be marked dirty).
		/// Resource attributes are excluded — they ride <see cref="CharacterReconcileData.ResourceState"/>.
		/// </summary>
		private void CharacterAttribute_OnAttributeUpdated(CharacterAttribute attribute)
		{
			// A sleeping NPC wakes for any change from outside its step: its observers are owed the new sheet.
			serverStepWaker?.WakeServerStep();
			if (suppressAttributeDirty || attribute == null || attribute is CharacterResourceAttribute)
			{
				return;
			}
			attributeSnapshotDirty = true;
		}

		/// <summary>
		/// Wires parent, child, and dependency relationships for the given attribute instance
		/// based on its template configuration. Parents add this instance as their child (this attribute
		/// feeds into parent formulas). Children are added as this instance's children (they feed into
		/// this attribute's formulas). Dependencies are soft references for lookups with no propagation.
		/// <para>
		/// Template lists are sorted by ID before wiring so graph construction order is deterministic
		/// across ScriptableObject serialization orderings and platform/editor differences.
		/// The copies are intentional — do NOT sort the template's own lists in-place as those are
		/// shared ScriptableObject data.
		/// </para>
		/// </summary>
		/// <param name="instance">The attribute instance to wire relationships for.</param>
		private void AddDependents(CharacterAttribute instance)
		{
			// Defensive copies sorted by ID — InitializeOnce is a one-shot call so allocation is fine.
			var sortedParents = new List<CharacterAttributeTemplate>(instance.Template.ParentTypes);
			var sortedChildren = new List<CharacterAttributeTemplate>(instance.Template.ChildTypes);
			var sortedDependants = new List<CharacterAttributeTemplate>(instance.Template.DependantTypes);
			sortedParents.Sort((a, b) => a.ID.CompareTo(b.ID));
			sortedChildren.Sort((a, b) => a.ID.CompareTo(b.ID));
			sortedDependants.Sort((a, b) => a.ID.CompareTo(b.ID));

			foreach (CharacterAttributeTemplate parent in sortedParents)
			{
				if (parent.IsResourceAttribute)
				{
					if (resourceAttributes.TryGetValue(parent.ID, out CharacterResourceAttribute parentResourceInstance))
					{
						parentResourceInstance.AddChild(instance);
					}
				}
				else if (Attributes.TryGetValue(parent.ID, out CharacterAttribute parentInstance))
				{
					parentInstance.AddChild(instance);
				}
			}

			foreach (CharacterAttributeTemplate child in sortedChildren)
			{
				if (child.IsResourceAttribute)
				{
					if (resourceAttributes.TryGetValue(child.ID, out CharacterResourceAttribute childResourceInstance))
					{
						instance.AddChild(childResourceInstance);
					}
				}
				else if (Attributes.TryGetValue(child.ID, out CharacterAttribute childInstance))
				{
					instance.AddChild(childInstance);
				}
			}

			foreach (CharacterAttributeTemplate dependant in sortedDependants)
			{
				if (dependant.IsResourceAttribute)
				{
					if (resourceAttributes.TryGetValue(dependant.ID, out CharacterResourceAttribute dependantResourceInstance))
					{
						instance.AddDependant(dependantResourceInstance);
					}
				}
				else if (Attributes.TryGetValue(dependant.ID, out CharacterAttribute dependantInstance))
				{
					instance.AddDependant(dependantInstance);
				}
			}
		}

		/// <summary>
		/// Validates the attribute dependency graph has no cycles after wiring.
		/// A cycle causes infinite recursion inside <c>UpdateValues()</c> during
		/// prediction reconcile, which is an unrecoverable tick-time crash. A hard
		/// fail at startup (InitializeOnce) is far safer.
		/// </summary>
		private void ValidateGraphAcyclic()
		{
			// visited  = fully explored (no cycle through this node)
			// inStack  = on the current DFS path (cycle if re-entered)
			var visited = new HashSet<int>();
			var inStack = new HashSet<int>();

			// NOTE: dictionary enumeration order is non-deterministic across .NET runtimes
			// and hash seeds. That is intentional here — ValidateGraphAcyclic is startup-only
			// and the DFS explores every reachable node regardless of root iteration order.
			// Do NOT use raw dictionary iteration for any runtime propagation path that
			// feeds into prediction reconcile; use sorted collections there.
			foreach (CharacterAttribute root in attributes.Values)
			{
				if (!visited.Contains(root.Template.ID))
				{
					DFS_CheckCycle(root, visited, inStack);
				}
			}

			foreach (CharacterResourceAttribute root in resourceAttributes.Values)
			{
				if (!visited.Contains(root.Template.ID))
				{
					DFS_CheckCycle(root, visited, inStack);
				}
			}
		}

		/// <summary>
		/// DFS visitor used by <see cref="ValidateGraphAcyclic"/>.
		/// Traverses <c>Parents</c> (the propagation direction: child value changes
		/// propagate upward to parents). Logs a Critical error and throws if a
		/// back-edge is found.
		/// </summary>
		private void DFS_CheckCycle(CharacterAttribute node, HashSet<int> visited, HashSet<int> inStack)
		{
			int id = node.Template.ID;
			inStack.Add(id);

			foreach (CharacterAttribute parent in node.Parents.Values)
			{
				int parentID = parent.Template.ID;
				if (inStack.Contains(parentID))
				{
					// Critical: cycle detected — would cause infinite recursion at reconcile.
					string msg = $"ValidateGraphAcyclic: Cycle detected in attribute graph! " +
								 $"Node {id} ({node.Template.name}) -> Parent {parentID} ({parent.Template.name}) creates a back-edge. " +
								 $"Fix the CharacterAttributeTemplate ScriptableObject data before entering play mode.";
					Log.Error("CharacterAttributeController", msg);
					throw new InvalidOperationException(msg);
				}

				if (!visited.Contains(parentID))
				{
					DFS_CheckCycle(parent, visited, inStack);
				}
			}

			inStack.Remove(id);
			visited.Add(id);
		}

		/// <summary>
		/// Initializes parent/child/dependency relationships for all non-resource attributes.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void InitializeAttributeDependents()
		{
			foreach (CharacterAttribute instance in attributes.Values)
			{
				AddDependents(instance);
			}
			RebuildAttributeGraph();
		}

		/// <summary>
		/// Adds a resource attribute instance to the controller if not already present.
		/// </summary>
		/// <param name="instance">The resource attribute instance to add.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void AddResourceAttribute(CharacterResourceAttribute instance)
		{
			if (!resourceAttributes.ContainsKey(instance.Template.ID))
			{
				resourceAttributes.Add(instance.Template.ID, instance);
				unchecked { resourceStructureVersion++; }
				DisarmVitalsStage();
				if (serverStepWaker != null)
				{
					instance.OnAttributeUpdated -= wakeOnResourceChange;
					instance.OnAttributeUpdated += wakeOnResourceChange;
				}
				// NOTE: resource attributes are intentionally excluded from the non-resource
				// attribute snapshot cache (cachedAttributeSnapshot / attributeStructureVersion).
				// Resources ride CharacterAttributeResourceState, so no version bump here.
				// If resources are ever folded into the generic snapshot, add the equivalent
				// unchecked { attributeStructureVersion++; } and OnAttributeUpdated subscription.
			}
		}

		/// <summary>
		/// Both peers: the character's network object started (forwarded by the character). Initializes the tick-based regen
		/// interval. Attribute state replication is handled entirely through the members and the unified reconcile pipeline —
		/// there is no per-tick flush subscription and no message handler to register.
		/// </summary>
		public void OnStartNetwork()
		{
			// A graph ended by a rewiring since the last build is built again (allocates; only after a rewiring).
			if (attributeGraphStale)
			{
				RebuildAttributeGraph();
			}

			// Compute the integer regen interval so both client and server agree on
			// exactly which ticks produce a regen pulse. Recomputed on demand by
			// EnsureRegenIntervalCurrent() if TickDelta changes at runtime.
			EnsureRegenIntervalCurrent();
		}

		/// <summary>
		/// Recomputes <see cref="regenTickInterval"/> if the active NetworkLoopManager's
		/// TickDelta has changed since the last computation. Called at start and at
		/// the top of every replicate so a runtime tick-rate change cannot strand
		/// the regen interval at a stale value (#3 — TickDelta-change resilience).
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void EnsureRegenIntervalCurrent()
		{
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (networkLoopManager is null)
			{
				return;
			}
			EnsureRegenIntervalCurrent(networkLoopManager.TickDelta());
		}

		/// <summary>
		/// <see cref="EnsureRegenIntervalCurrent()"/> with the tick length already read: the replicate reads its NetworkLoopManager
		/// once and hands it on.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void EnsureRegenIntervalCurrent(double td)
		{
			if (td <= 0.0)
			{
				return;
			}

			// Recompute only when TickDelta has meaningfully changed. An epsilon
			// comparison is used instead of exact bit equality because TickDelta may
			// originate from a float or be subject to serialization rounding: a tiny
			// representational drift with exact equality would suppress the rebuild
			// indefinitely, silently leaving the interval stale.
			if (regenTickInterval == 0u || Math.Abs(td - regenIntervalSourceTickDelta) > 1e-10)
			{
				regenTickInterval = (uint)Math.Max(1, (int)Math.Ceiling(regenTickRate / td));
				// Derived from the same TickDelta so the lockout is a real second at any tick rate.
				regenConsumptionLockoutTicks = (uint)Math.Max(1, (int)Math.Ceiling(REGEN_CONSUMPTION_LOCKOUT_SECONDS / td));
				regenIntervalSourceTickDelta = td;
			}
		}

		/// <summary>
		/// Initializes parent/child/dependency relationships for all resource attributes.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void InitializeResourceAttributeDependents()
		{
			foreach (CharacterResourceAttribute instance in resourceAttributes.Values)
			{
				AddDependents(instance);
			}
			RebuildAttributeGraph();
		}

		/// <summary>
		/// Number of prediction ticks between resource regeneration pulses.
		/// Computed lazily from <see cref="regenTickRate"/> / TickDelta and recomputed
		/// whenever the NetworkLoopManager's TickDelta changes
		/// at runtime (e.g. host migration, reconnect, or rate change). Using integer
		/// ticks eliminates float-drift desync over long sessions.
		/// </summary>
		private uint regenTickInterval;

		/// <summary>
		/// Last TickDelta value used to compute <see cref="regenTickInterval"/>.
		/// Stored so we can detect runtime TickDelta changes and rebuild the
		/// interval without forcing a manual restart.
		/// </summary>
		private double regenIntervalSourceTickDelta;

		/// <summary>
		/// Absolute simulation tick at which the next resource-regeneration pulse should fire.
		/// Reconciled via <see cref="CharacterAttributeResourceState.NextRegenTick"/> so
		/// client and server fire at exactly the same tick after a reconcile.
		/// Using an absolute schedule (rather than <c>tick % interval</c>) means a runtime
		/// TickDelta change cannot cause an immediate spurious regen or a long gap:
		/// the existing scheduled tick fires naturally and the new interval takes effect
		/// only for subsequent pulses.
		/// Zero means the first pulse has not yet been scheduled.
		/// </summary>
		private uint nextRegenTick;

		/// <summary>
		/// False until <see cref="Regenerate(uint)"/> has scheduled the first pulse
		/// (or until <see cref="ApplyResourceState"/> restores a non-zero
		/// <see cref="nextRegenTick"/> from the server). Distinguishes "unstarted" from
		/// "scheduled at tick 0" without a sentinel value.
		/// </summary>
		private bool hasNextRegenTick;

		/// <summary>
		/// The last simulation tick at which <see cref="Regenerate(uint)"/> processed
		/// regen. Used as a monotonic guard so out-of-order future ticks ahead of the
		/// server cannot double-fire a regen pulse. A replay moves it back on purpose:
		/// see <see cref="ProcessReplicateTick"/>. Local-only — not reconciled.
		/// </summary>
		private uint lastProcessedRegenTick;

		/// <summary>
		/// False until <see cref="Regenerate(uint)"/> has accepted at least one tick;
		/// distinguishes "never processed" from "processed tick 0" without using a
		/// sentinel value that could collide with the wrap-safe tick space.
		/// </summary>
		private bool hasLastProcessedRegenTick;

		/// <summary>
		/// True once a replicate that carried real input for this character has run.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Until then, ticks from replicates the engine ran with default data are not allowed to touch
		/// the regeneration schedule. The server runs the step every tick whether or not the owner's
		/// input arrived, and before the owner's first input those ticks carry no tick of the owner's
		/// clock at all. Nothing of that kind is the right thing to anchor a high-water mark on: taken
		/// from the wrong clock, it sits ahead of the real ticks that follow and
		/// leaves <see cref="lastProcessedRegenTick"/> and <see cref="nextRegenTick"/> so far ahead
		/// that no real input ever reaches them again, and the owner is stuck with whatever it had.
		/// </para>
		/// <para>
		/// Replicates carrying real input are marked <c>Created</c> by the engine itself: the owner's
		/// own input, the server's copy of it, a replay of it, and the server's authoritative input for
		/// an NPC all carry the flag; only the default-data path omits it. Once one has run, the
		/// default-data ticks that follow continue from it in the same domain and are accepted, so a
		/// character whose owner is starving the queue keeps regenerating.
		/// </para>
		/// </remarks>
		private bool hasSeenCreatedReplicate;

		/// <summary>
		/// Cached regeneration dependency attribute references, resolved once during init
		/// to avoid per-tick string-keyed dictionary lookups in <see cref="Regenerate"/>.
		/// </summary>
		private CharacterAttribute cachedHealthRegen;
		private CharacterAttribute cachedManaRegen;
		private CharacterAttribute cachedStaminaRegen;

		/// <summary>
		/// Last observed value of each tracked resource, keyed by template ID, used to notice that
		/// it was spent.
		/// </summary>
		/// <remarks>
		/// Consumption is detected by sampling rather than reported by the spender. Stamina is spent
		/// from <see cref="KCCController"/>, mana and health from ECA actions, abilities and damage,
		/// and threading a tick through every one of those call sites would be a much wider change
		/// than the rule needs — a resource that went down was spent, whoever spent it.
		/// <para>
		/// A reconcile is not a spend. It restores this baseline along with the value, and the
		/// server's own record of the last spend arrives with it.
		/// </para>
		/// </remarks>
		/// <para>
		/// Kept with the tick each resource was last seen to decrease, one record per tracked resource, searched in order:
		/// a character tracks health, mana and stamina, and every tick sampled all three, so two dictionaries cost nine
		/// hashed operations per character per tick where a scan of three records costs a few compares.
		/// </para>
		/// <para>
		/// The records are the character's <see cref="CharacterVitals"/>: the component on its Core entity once it has one
		/// (<see cref="Vitals"/>), so the player-state stage can step them on the workers; this copy only until then.
		/// </para>
		private CharacterVitals localVitals;

		/// <summary>The entity whose <see cref="CharacterVitals"/> was last found, and its store, so the next lookup skips the character.</summary>
		private EntityLink vitalsLink;
		private FishMMO.Core.ComponentStore<CharacterVitals> vitalsStore;

		/// <summary>
		/// True while each pool's presence and value in <see cref="Vitals"/> are known to match the resources: the resources
		/// tell this controller of every change to their values (<see cref="MirrorVitalValue"/>), so it stays true until the
		/// vitals are reset, their storage changes, or the resources are resolved again.
		/// </summary>
		private bool vitalsMirrored;

		/// <summary>Bits of <see cref="CharacterResourceAttribute.VitalPools"/>: which pool a resource fills.</summary>
		internal const byte VitalHealthBit = 1, VitalManaBit = 2, VitalStaminaBit = 4;

		/// <summary>The health, mana and stamina attributes <see cref="Vitals"/> is refreshed from, resolved at <see cref="vitalRefsVersion"/>.</summary>
		private CharacterResourceAttribute vitalHealth, vitalMana, vitalStamina;

		/// <summary>The <see cref="resourceStructureVersion"/> and template ids the vital references were resolved for.</summary>
		private uint vitalRefsVersion = uint.MaxValue;
		private int vitalRefsHealthID, vitalRefsManaID, vitalRefsStaminaID;

		/// <summary>Bumped when a resource attribute is added, or the resource dictionary handed out: the vital references are checked again.</summary>
		private uint resourceStructureVersion;

		/// <summary>
		/// Samples for resources other than the configured health, mana and stamina: kept by template id, like every resource
		/// before the pools, so a lockout recorded for one still holds. Never on the per-tick path.
		/// </summary>
		private int[] otherPoolIDs = new int[2];
		private VitalPool[] otherPools = new VitalPool[2];
		private int otherPoolCount;

		/// <summary>Written when a read asks for a resource that has no record: never kept.</summary>
		private VitalPool scratchPool;

		/// <summary>
		/// The character's vitals: the <see cref="CharacterVitals"/> on its Core entity when it has one (the vitals module
		/// gives one to every player and NPC), else <see cref="localVitals"/>. Finding the entity's copy moves the local one
		/// onto it.
		/// </summary>
		/// <remarks>
		/// A reference into a component store, which moves when the store grows: take it again after anything that could
		/// add an entity (an event handler), never hold it across one.
		/// </remarks>
		private ref CharacterVitals Vitals
		{
			get
			{
				FishMMO.Core.ComponentStore<CharacterVitals> store = vitalsStore;
				if (store is not null)
				{
					if (vitalsLink.World.IsAlive(vitalsLink.Entity) && store.TryGetIndex(vitalsLink.Entity, out int index))
					{
						return ref store.At(index);
					}
					// The entity ended under the character (its stop or reset): what it held went with it.
					vitalsLink = EntityLink.None;
					vitalsStore = null;
					vitalsMirrored = false;
				}
				return ref FindVitals();
			}
		}

		/// <summary>The entity's vitals when the character now has them (moving <see cref="localVitals"/> onto them), else <see cref="localVitals"/>.</summary>
		private ref CharacterVitals FindVitals()
		{
			ICharacter character = Character;
			if (character is IEntityLinked linked)
			{
				EntityLink link = linked.CoreLink;
				if (link.IsValid)
				{
					FishMMO.Core.ComponentStore<CharacterVitals> store = link.World.Store<CharacterVitals>();
					if (store.TryGetIndex(link.Entity, out int index))
					{
						vitalsLink = link;
						vitalsStore = store;
						// The entity's copy starts empty (the archetype's default); everything held here so far is the character's.
						ref CharacterVitals held = ref store.At(index);
						held = localVitals;
						localVitals = default;
						// The same entity carries the flat attribute graph (looked up again: the publish may add a store).
						PublishAttributeSheet(link);
						return ref link.World.Store<CharacterVitals>().At(index);
					}
				}
			}
			return ref localVitals;
		}

		/// <summary>
		/// A resource filling one or more of the pools (<paramref name="pools"/>, <see cref="VitalHealthBit"/> and the
		/// others) changed its value: the pool takes it at once, so the player-state stage reads the value as it is.
		/// </summary>
		/// <remarks>Called by the resource on every write to its value (<see cref="CharacterResourceAttribute"/>), on the main thread.</remarks>
		internal void MirrorVitalValue(byte pools, float value)
		{
			NoteObservedResourcesMoved();
			ref CharacterVitals vitals = ref Vitals;
			if ((pools & VitalHealthBit) != 0)
			{
				vitals.Health.Current = value;
			}
			if ((pools & VitalManaBit) != 0)
			{
				vitals.Mana.Current = value;
			}
			if ((pools & VitalStaminaBit) != 0)
			{
				vitals.Stamina.Current = value;
			}
			// A stage step not yet taken no longer stands for its tick (the controller steps that tick itself if it runs it).
			VitalsStageRules.NoteTouched(ref vitals);
			// Asleep on the proof that no beat changes anything: a moved value may break it.
			if (stageSleepsIndefinitely)
			{
				WakeStage();
			}
		}

		internal bool TryGetConsumedTick(int resourceTemplateID, out uint tick)
		{
			ref VitalPool pool = ref PoolFor(resourceTemplateID, out bool tracked);
			tick = tracked ? pool.ConsumedTick : 0u;
			return tracked && pool.HasConsumed != 0;
		}

		/// <summary>The value a resource was last sampled at, when it has been.</summary>
		internal bool TryGetObservedValue(int resourceTemplateID, out float value)
		{
			ref VitalPool pool = ref PoolFor(resourceTemplateID, out bool tracked);
			value = tracked ? pool.LastObserved : 0f;
			return tracked && pool.HasObserved != 0;
		}

		/// <summary>Records a spend directly, for tests.</summary>
		internal void SetConsumedTick(int resourceTemplateID, uint tick)
		{
			ref VitalPool pool = ref PoolFor(resourceTemplateID, out _, create: true);
			pool.HasConsumed = 1;
			pool.ConsumedTick = tick;
			DisarmVitalsStage();
		}

		/// <summary>Resources with a sample or a spend recorded.</summary>
		internal int ConsumptionRecordCount
		{
			get
			{
				int count = 0;
				ref CharacterVitals vitals = ref Vitals;
				if (vitals.Health.HasObserved != 0 || vitals.Health.HasConsumed != 0) count++;
				if (vitals.Mana.HasObserved != 0 || vitals.Mana.HasConsumed != 0) count++;
				if (vitals.Stamina.HasObserved != 0 || vitals.Stamina.HasConsumed != 0) count++;
				for (int i = 0; i < otherPoolCount; i++)
				{
					if (otherPools[i].HasObserved != 0 || otherPools[i].HasConsumed != 0) count++;
				}
				return count;
			}
		}

		/// <summary>The record for a resource, made empty when it has none yet.</summary>
		/// <summary>
		/// The sample for <paramref name="resourceTemplateID"/>: one of the three pools, or a record of its own, made when
		/// <paramref name="create"/> asks for it. <paramref name="tracked"/> is false for id 0 and for a missing record.
		/// </summary>
		private ref VitalPool PoolFor(int resourceTemplateID, out bool tracked, bool create = false)
		{
			tracked = resourceTemplateID != 0;
			if (tracked)
			{
				if (resourceTemplateID == HealthResourceTemplateID) return ref Vitals.Health;
				if (resourceTemplateID == ManaResourceTemplateID) return ref Vitals.Mana;
				if (resourceTemplateID == StaminaResourceTemplateID) return ref Vitals.Stamina;
				for (int i = 0; i < otherPoolCount; i++)
				{
					if (otherPoolIDs[i] == resourceTemplateID)
					{
						return ref otherPools[i];
					}
				}
				if (create)
				{
					if (otherPoolCount == otherPools.Length)
					{
						System.Array.Resize(ref otherPools, otherPools.Length * 2);
						System.Array.Resize(ref otherPoolIDs, otherPoolIDs.Length * 2);
					}
					otherPoolIDs[otherPoolCount] = resourceTemplateID;
					otherPools[otherPoolCount] = default;
					return ref otherPools[otherPoolCount++];
				}
			}
			tracked = false;
			scratchPool = default;
			return ref scratchPool;
		}

		/// <summary>
		/// <see cref="REGEN_CONSUMPTION_LOCKOUT_SECONDS"/> converted to ticks, recomputed alongside
		/// <see cref="regenTickInterval"/>.
		/// </summary>
		private uint regenConsumptionLockoutTicks;

		/// <summary>
		/// Resolves and caches regeneration dependency attribute references for health, mana, and stamina.
		/// Must be called after <see cref="InitializeResourceAttributeDependents"/> so the dependency graph is fully wired.
		/// </summary>
		private void CacheRegenReferences()
		{
			if (HealthResourceTemplateID != 0 && HealthRegenerationTemplateID != 0 &&
				resourceAttributes.TryGetValue(HealthResourceTemplateID, out var health))
			{
				CharacterAttributeTemplate healthRegenTemplate = CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(HealthRegenerationTemplateID);
				if (healthRegenTemplate == null)
				{
					Log.Warning("CharacterAttributeController",
						$"CacheRegenReferences: HealthRegenerationTemplateID={HealthRegenerationTemplateID} did not resolve to a template. Health regeneration will be disabled.");
				}
				else
				{
					cachedHealthRegen = health.GetDependant(healthRegenTemplate.Name);
					if (cachedHealthRegen == null)
					{
						Log.Warning("CharacterAttributeController",
							$"CacheRegenReferences: HealthRegenerationTemplate '{healthRegenTemplate.Name}' was not found as a dependant of the health resource attribute. " +
							"Check DependantTypes on the health resource template. Health regeneration will be disabled.");
					}
				}
			}
			if (ManaResourceTemplateID != 0 && ManaRegenerationTemplateID != 0 &&
				resourceAttributes.TryGetValue(ManaResourceTemplateID, out var mana))
			{
				CharacterAttributeTemplate manaRegenTemplate = CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(ManaRegenerationTemplateID);
				if (manaRegenTemplate == null)
				{
					Log.Warning("CharacterAttributeController",
						$"CacheRegenReferences: ManaRegenerationTemplateID={ManaRegenerationTemplateID} did not resolve to a template. Mana regeneration will be disabled.");
				}
				else
				{
					cachedManaRegen = mana.GetDependant(manaRegenTemplate.Name);
					if (cachedManaRegen == null)
					{
						Log.Warning("CharacterAttributeController",
							$"CacheRegenReferences: ManaRegenerationTemplate '{manaRegenTemplate.Name}' was not found as a dependant of the mana resource attribute. " +
							"Check DependantTypes on the mana resource template. Mana regeneration will be disabled.");
					}
				}
			}
			if (StaminaResourceTemplateID != 0 && StaminaRegenerationTemplateID != 0 &&
				resourceAttributes.TryGetValue(StaminaResourceTemplateID, out var stamina))
			{
				CharacterAttributeTemplate staminaRegenTemplate = CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(StaminaRegenerationTemplateID);
				if (staminaRegenTemplate == null)
				{
					Log.Warning("CharacterAttributeController",
						$"CacheRegenReferences: StaminaRegenerationTemplateID={StaminaRegenerationTemplateID} did not resolve to a template. Stamina regeneration will be disabled.");
				}
				else
				{
					cachedStaminaRegen = stamina.GetDependant(staminaRegenTemplate.Name);
					if (cachedStaminaRegen == null)
					{
						Log.Warning("CharacterAttributeController",
							$"CacheRegenReferences: StaminaRegenerationTemplate '{staminaRegenTemplate.Name}' was not found as a dependant of the stamina resource attribute. " +
							"Check DependantTypes on the stamina resource template. Stamina regeneration will be disabled.");
					}
				}
			}
		}

		/// <summary>
		/// Processes resource regeneration for health, mana, and stamina using the
		/// authoritative simulation tick. Fires when the tick reaches the absolute
		/// <see cref="nextRegenTick"/> schedule point, then advances that point by
		/// <see cref="regenTickInterval"/>.
		/// <para>
		/// Absolute scheduling (vs modulo) prevents a runtime TickDelta change from
		/// immediately firing a spurious pulse: the existing scheduled tick fires
		/// naturally, and the new interval applies only for subsequent pulses.
		/// </para>
		/// <para>
		/// <b>Replayed like every other predicted input to movement.</b> Stamina decides whether a
		/// tick sprints or jumps, so a replay that skipped a pulse the server had applied refused
		/// movement the server allowed and corrected the owner's position twice per pulse. The
		/// reconcile restores everything the pulse depends on: the values, the schedule and the
		/// lockout.
		/// </para>
		/// </summary>
		/// <param name="tick">Authoritative simulation tick for this replicate step.</param>
		public void Regenerate(uint tick)
		{
			if (regenTickInterval == 0) return;

			// The rules run on the character's vitals (FishMMO.Core.VitalsRules), the same code the player-state stage steps.
			EnsureVitalRefs();
			ref CharacterVitals vitals = ref Vitals;
			RefreshVitals(ref vitals, tick);
			VitalChanges changed = VitalsRules.Regenerate(ref vitals, tick);
			nextRegenTick = vitals.NextRegenTick;
			hasNextRegenTick = vitals.HasNextRegenTick != 0;
			lastProcessedRegenTick = vitals.LastProcessedRegenTick;
			hasLastProcessedRegenTick = vitals.HasLastProcessedRegenTick != 0;
			// Every value is read before any is stored: storing one announces it, and a listener may move another pool.
			ApplyVitalChanges(changed, vitals.Health.Current, vitals.Mana.Current, vitals.Stamina.Current);
		}

		/// <summary>
		/// Resolves the health, mana and stamina resources again when the resources or the configured template ids have
		/// changed since they were last resolved.
		/// </summary>
		private void EnsureVitalRefs()
		{
			if (vitalRefsVersion != resourceStructureVersion || vitalRefsHealthID != HealthResourceTemplateID ||
				vitalRefsManaID != ManaResourceTemplateID || vitalRefsStaminaID != StaminaResourceTemplateID)
			{
				ResolveVitalRefs();
			}
		}

		/// <summary>
		/// Finds the health, mana and stamina resources and has each tell this controller of every change to its value
		/// (<see cref="CharacterResourceAttribute.VitalPools"/>), so the pools hold the values without a refresh per tick;
		/// then copies each pool's presence and value once.
		/// </summary>
		private void ResolveVitalRefs()
		{
			UnbindVital(vitalHealth);
			UnbindVital(vitalMana);
			UnbindVital(vitalStamina);
			vitalHealth = ResolveResource(HealthResourceTemplateID);
			vitalMana = ResolveResource(ManaResourceTemplateID);
			vitalStamina = ResolveResource(StaminaResourceTemplateID);
			vitalRefsVersion = resourceStructureVersion;
			vitalRefsHealthID = HealthResourceTemplateID;
			vitalRefsManaID = ManaResourceTemplateID;
			vitalRefsStaminaID = StaminaResourceTemplateID;
			BindVital(vitalHealth, VitalHealthBit);
			BindVital(vitalMana, VitalManaBit);
			BindVital(vitalStamina, VitalStaminaBit);
			NoteObservedResourcesMoved();
			MirrorVitals(ref Vitals);
		}

		/// <summary>Has <paramref name="resource"/> fill the pool <paramref name="bit"/> (one resource may fill more than one).</summary>
		private void BindVital(CharacterResourceAttribute resource, byte bit)
		{
			if (resource is null)
			{
				return;
			}
			if (!ReferenceEquals(resource.VitalsOwner, this))
			{
				resource.VitalsOwner = this;
				resource.VitalPools = 0;
			}
			resource.VitalPools |= bit;
		}

		/// <summary>Stops <paramref name="resource"/> filling any pool of this controller.</summary>
		private void UnbindVital(CharacterResourceAttribute resource)
		{
			if (resource is null || !ReferenceEquals(resource.VitalsOwner, this))
			{
				return;
			}
			resource.VitalPools = 0;
			resource.VitalsOwner = null;
		}

		/// <summary>Copies each pool's presence and value from its resource: from then on the resources keep the values current.</summary>
		private void MirrorVitals(ref CharacterVitals vitals)
		{
			RefreshValue(ref vitals.Health, vitalHealth);
			RefreshValue(ref vitals.Mana, vitalMana);
			RefreshValue(ref vitals.Stamina, vitalStamina);
			vitalsMirrored = true;
		}

		/// <summary>
		/// Brings <paramref name="vitals"/> up to date with the character before the rules step it at <paramref name="tick"/>:
		/// each pool's value, the clock from this controller's fields, and, when a pulse can fire on <paramref name="tick"/>,
		/// each pool's ceiling and regeneration rate and whether values are held to their ceiling yet. The resources are
		/// resolved first (<see cref="EnsureVitalRefs"/>).
		/// </summary>
		/// <remarks>
		/// The pulse inputs (ceilings, rates, lockout, the clamp) are read by the rules only inside a pulse
		/// (<c>VitalsRules.Regenerate</c>: <c>RegeneratePool</c>), which fires only once the tick reaches
		/// <see cref="nextRegenTick"/>; on every other tick the rules note consumption from the values alone. Reading the
		/// attributes' final values for all three pools every tick was most of this refresh.
		/// </remarks>
		private void RefreshVitals(ref CharacterVitals vitals, uint tick)
		{
			MirrorVitals(ref vitals);
			vitals.RegenInterval = regenTickInterval;
			vitals.NextRegenTick = nextRegenTick;
			vitals.HasNextRegenTick = hasNextRegenTick ? (byte)1 : (byte)0;
			vitals.LastProcessedRegenTick = lastProcessedRegenTick;
			vitals.HasLastProcessedRegenTick = hasLastProcessedRegenTick ? (byte)1 : (byte)0;

			// With no schedule yet, the rules start one an interval ahead, so no pulse fires on this tick either.
			if (!hasNextRegenTick || (int)(tick - nextRegenTick) < 0)
			{
				return;
			}
			RefreshPulseInputs(ref vitals.Health, vitalHealth, cachedHealthRegen);
			RefreshPulseInputs(ref vitals.Mana, vitalMana, cachedManaRegen);
			RefreshPulseInputs(ref vitals.Stamina, vitalStamina, cachedStaminaRegen);
			vitals.LockoutTicks = regenConsumptionLockoutTicks;
			vitals.RegenTickRate = regenTickRate;
			vitals.ClampToMax = Character != null && Character.Flags.IsFlagged(CharacterFlags.IsLoaded) ? (byte)1 : (byte)0;
		}

		private CharacterResourceAttribute ResolveResource(int resourceTemplateID) =>
			resourceTemplateID != 0 && resourceAttributes.TryGetValue(resourceTemplateID, out CharacterResourceAttribute resource) ? resource : null;

		/// <summary>The pool's presence and value: what every tick's consumption note reads.</summary>
		private static void RefreshValue(ref VitalPool pool, CharacterResourceAttribute resource)
		{
			pool.Present = resource != null ? (byte)1 : (byte)0;
			pool.Current = resource != null ? resource.CurrentValue : 0f;
		}

		/// <summary>The pool's ceiling and regeneration rate: read only by a pulse.</summary>
		private static void RefreshPulseInputs(ref VitalPool pool, CharacterResourceAttribute resource, CharacterAttribute regen)
		{
			pool.Max = resource != null ? resource.FinalValue : 0;
			pool.RegenPresent = regen != null ? (byte)1 : (byte)0;
			pool.Regen = regen != null ? regen.FinalValue : 0;
		}

		/// <summary>Hands each pool the rules changed its new value: stored, marked for saving and announced, in pool order.</summary>
		private void ApplyVitalChanges(VitalChanges changed, float health, float mana, float stamina)
		{
			if ((changed & VitalChanges.Health) != 0)
			{
				vitalHealth?.ApplyRegenerated(health);
			}
			if ((changed & VitalChanges.Mana) != 0)
			{
				vitalMana?.ApplyRegenerated(mana);
			}
			if ((changed & VitalChanges.Stamina) != 0)
			{
				vitalStamina?.ApplyRegenerated(stamina);
			}
		}

		/// <summary>
		/// Records that a resource was spent this tick, if its value went down since the last one.
		/// </summary>
		/// <remarks>
		/// Only decreases count. Regeneration itself raises the value, so an increase must never be
		/// read as consumption or a resource would suppress its own recovery forever.
		/// </remarks>
		/// <param name="resourceTemplateID">Resource to sample; 0 means absent on this entity.</param>
		/// <param name="tick">The tick being processed.</param>
		private void NoteResourceConsumption(int resourceTemplateID, uint tick)
		{
			if (resourceTemplateID == 0 ||
				!resourceAttributes.TryGetValue(resourceTemplateID, out CharacterResourceAttribute resource))
			{
				return;
			}

			ref VitalPool pool = ref PoolFor(resourceTemplateID, out _, create: true);
			pool.Present = 1;
			pool.Current = resource.CurrentValue;
			VitalsRules.NoteConsumption(ref pool, tick);
		}

		/// <summary>
		/// True while a resource is still inside the no-regeneration window that spending it opened.
		/// </summary>
		/// <param name="resourceTemplateID">Resource being considered for regeneration.</param>
		/// <param name="tick">The tick being processed.</param>
		private bool IsWithinConsumptionLockout(int resourceTemplateID, uint tick)
		{
			ref VitalPool pool = ref PoolFor(resourceTemplateID, out bool tracked);
			return tracked && VitalsRules.IsWithinLockout(in pool, regenConsumptionLockoutTicks, tick);
		}

		/// <summary>
		/// Returns true when the health resource exists and has been reduced to zero.
		/// </summary>
		/// <remarks>
		/// The shared definition of "dead" for prediction-path code: derived purely from
		/// replicated resource state, so client and server reach the same answer on the same
		/// tick. A character with no health resource configured is not treated as dead — it has
		/// no health to lose.
		/// </remarks>
		private bool IsHealthDepleted()
		{
			return HealthResourceTemplateID != 0 &&
				   resourceAttributes.TryGetValue(HealthResourceTemplateID, out CharacterResourceAttribute health) &&
				   health != null &&
				   health.CurrentValue <= 0.0f;
		}

		/// <summary>
		/// Applies a resource state snapshot to restore health, mana, stamina, and the regen schedule.
		/// Used by the prediction controller's restore (<see cref="OnReconcile"/>).
		/// <para>
		/// Each resource is processed independently via <see cref="ApplyIndividualResourceState"/>
		/// so entities that legitimately lack one of the standard resources (NPCs without mana,
		/// monsters without stamina) still have their present resources correctly reconciled.
		/// A template ID of 0 means the resource is not present on this entity and is silently skipped.
		/// </para>
		/// </summary>
		/// <param name="resourceState">The resource state snapshot to apply.</param>
		/// <summary>
		/// Applies observer-visible resource values without touching the regeneration schedule.
		/// </summary>
		/// <remarks>
		/// The observers' resource members are whole-unit values only; they deliberately carry no regen tick.
		/// See <see cref="ReadObservedResources"/> for why applying a zeroed schedule would be wrong.
		/// </remarks>
		public void ApplyObservedResourceState(float health, int maxHealth, float mana, int maxMana, float stamina, int maxStamina)
		{
			BeginPropagation();
			ApplyIndividualResourceState(HealthResourceTemplateID, maxHealth, health);
			ApplyIndividualResourceState(ManaResourceTemplateID, maxMana, mana);
			ApplyIndividualResourceState(StaminaResourceTemplateID, maxStamina, stamina);
			EndPropagation();
		}

		/// <summary>
		/// The health an observer should hold after a combat report of <paramref name="amount"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Pure, so the reconstruction can be asserted without a spawned character. It IS a
		/// reconstruction: the server reports the post-mitigation delta and clamps a heal to the same
		/// maximum the observer holds, so <c>min(max, old + amount)</c> reproduces the number the
		/// authoritative resource push will carry a few ticks later rather than approximating it.
		/// </para>
		/// <para>
		/// Both ends are clamped. Damage cannot take health below zero — the server's own
		/// <c>Consume</c> does not — and a heal cannot exceed the maximum, so an observer that has
		/// missed a maximum change is wrong by that change and not by an unbounded amount.
		/// </para>
		/// </remarks>
		/// <param name="current">The health this client currently holds for the character.</param>
		/// <param name="max">The maximum this client currently holds.</param>
		/// <param name="amount">The reported amount, never negative.</param>
		/// <param name="restoresHealth">True for a heal; false for damage.</param>
		/// <returns>The health to hold, clamped to zero and <paramref name="max"/>.</returns>
		public static float ResolveObservedHealthAfterDelta(float current, int max, int amount, bool restoresHealth)
		{
			if (amount <= 0)
			{
				return current;
			}
			return restoresHealth
				? Mathf.Min(max, current + amount)
				: Mathf.Max(0.0f, current - amount);
		}

		/// <summary>
		/// Applies the observers' resource members that changed (<paramref name="memberFlags"/>), as the resource push's masked
		/// fields were applied.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Only the members the flags name: everything else is left exactly as this client holds it. The members are whole
		/// units and carry no regeneration tick, and the schedule is deliberately left alone: observers do not simulate another
		/// character's regeneration, and feeding a zero into the schedule would clear this controller's pulse timing. Values
		/// only.
		/// </para>
		/// <para>
		/// The sequence (<see cref="CharacterAttributeControllerComponent.ResourceSequence"/>) is recorded for
		/// <see cref="ObservedPushIncludes"/>; the members arrive in order, so nothing is discarded as stale.
		/// </para>
		/// <para>
		/// On a spawn a maximum of zero is the member's default, not the server's value (a resource the server never wrote),
		/// and is skipped with its current value: stamped, it would collapse every bar drawn against it.
		/// </para>
		/// </remarks>
		/// <param name="component">The component the members are read from.</param>
		/// <param name="memberFlags">The observers' layer's members that changed.</param>
		/// <param name="isSpawn">True for the spawn's full apply.</param>
		private void ReadObservedResources(CharacterAttributeControllerComponent component, ulong memberFlags, bool isSpawn)
		{
			if ((memberFlags & (ulong)CharacterAttributeControllerComponentFlags.ResourceSequence) != 0)
			{
				AcceptObservedResourceSequence(component.ResourceSequence.Value);
			}

			BeginPropagation();
			ReadObservedResource(HealthResourceTemplateID, memberFlags, isSpawn,
				CharacterAttributeControllerComponentFlags.Health, component.Health.Value,
				CharacterAttributeControllerComponentFlags.MaxHealth, component.MaxHealth.Value);
			ReadObservedResource(ManaResourceTemplateID, memberFlags, isSpawn,
				CharacterAttributeControllerComponentFlags.Mana, component.Mana.Value,
				CharacterAttributeControllerComponentFlags.MaxMana, component.MaxMana.Value);
			ReadObservedResource(StaminaResourceTemplateID, memberFlags, isSpawn,
				CharacterAttributeControllerComponentFlags.Stamina, component.Stamina.Value,
				CharacterAttributeControllerComponentFlags.MaxStamina, component.MaxStamina.Value);
			EndPropagation();
		}

		/// <summary>One resource of <see cref="ReadObservedResources"/>: its current value and maximum, each when its flag is set.</summary>
		private void ReadObservedResource(int templateID, ulong memberFlags, bool isSpawn,
			CharacterAttributeControllerComponentFlags currentFlag, int currentValue,
			CharacterAttributeControllerComponentFlags maxFlag, int maxValue)
		{
			if (isSpawn && maxValue == 0)
			{
				return;
			}
			ApplyObservedResourceField(templateID, (memberFlags & (ulong)currentFlag) != 0, currentValue,
				(memberFlags & (ulong)maxFlag) != 0, maxValue);
		}

		/// <summary>
		/// How many times the server has sent this character's health to this client (a resource push). A predicted hit
		/// that is later given up is only undone if this has not moved since: once it has, the bar is the server's.
		/// </summary>
		/// <remarks>
		/// Counted on each read of <see cref="CharacterAttributeControllerComponent.Health"/> from the server. A write equal to
		/// the value the member holds sends nothing, so a hit the server did not land moves nothing here.
		/// </remarks>
		public int ObservedHealthPushCount { get; private set; }

		/// <summary>
		/// Moves an observed character's health by the amount a combat report just named.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The same fact used to arrive twice and one copy was thrown away.</b> A hit produces a
		/// <c>CombatEventBroadcast</c> to every observer carrying the exact post-mitigation health
		/// delta, and then, independently, a resource push (<see cref="CharacterAttributeControllerComponent.Health"/>)
		/// carrying the resulting absolute. The first drove a floating number and nothing else; the bar waited for
		/// the second, which is up to a whole push interval behind. The reported amount IS the health
		/// delta — <c>CharacterDamageController.Damage</c> reports the number it passed to
		/// <c>ResourceInstance.Consume</c> — so an observer holding health and its maximum can move
		/// the bar the moment the report lands.
		/// </para>
		/// <para>
		/// <b>The resource push stays authoritative and this cannot fight it.</b> The push carries an
		/// ABSOLUTE value, so applying it after any number of deltas overwrites rather than compounds:
		/// the two can disagree for at most one push interval and the push always wins. The health this
		/// moves is a local value that the next server read of the member overwrites, which is what
		/// makes this safe against a duplicated or double-counted report.
		/// </para>
		/// <para>
		/// Clamped to the maximum this client holds, because a heal clamps server-side to the same
		/// number, and to zero, because health cannot go below it. Never called for the owner — its
		/// own reconcile is authoritative and arrives every tick.
		/// </para>
		/// </remarks>
		/// <param name="amount">The amount reported, never negative.</param>
		/// <param name="restoresHealth">True for a heal; false for damage.</param>
		public void ApplyObservedHealthDelta(int amount, bool restoresHealth)
		{
			if (amount <= 0 || HealthResourceTemplateID == 0)
			{
				return;
			}
			if (!resourceAttributes.TryGetValue(HealthResourceTemplateID, out CharacterResourceAttribute health))
			{
				return;
			}

			float previous = health.CurrentValue;
			float updated = ResolveObservedHealthAfterDelta(previous, health.FinalValue, amount, restoresHealth);

			if (updated == previous)
			{
				return;
			}

			BeginPropagation();
			health.SetCurrentValue(updated, false);
			EnqueueNotification(health);
			EndPropagation();
		}

		/// <summary>
		/// Writes whichever of one resource's current value and maximum changed.
		/// </summary>
		/// <remarks>
		/// The maximum is installed with <see cref="CharacterAttribute.SetFinalDerivingModifier"/>
		/// and propagated to parents for exactly the reasons
		/// <see cref="ApplyIndividualResourceState"/> documents — this is that method with each half
		/// made optional. Silently skips a resource this entity does not have.
		/// Callers must bracket calls with <see cref="BeginPropagation"/>/<see cref="EndPropagation"/>.
		/// </remarks>
		private void ApplyObservedResourceField(int templateID, bool hasCurrent, int currentValue, bool hasMax, int maxValue)
		{
			if (templateID == 0) return;

			if (!hasCurrent && !hasMax) return;

			if (!resourceAttributes.TryGetValue(templateID, out CharacterResourceAttribute resource)) return;

			float previousCurrent = resource.CurrentValue;
			int previousMax = resource.FinalValue;

			if (hasMax)
			{
				resource.SetFinalDerivingModifier(maxValue);
				PropagateToParents(resource);
			}
			if (hasCurrent)
			{
				resource.SetCurrentValue(currentValue, false);
				if (templateID == HealthResourceTemplateID)
				{
					unchecked { ++ObservedHealthPushCount; }
				}
			}

			if (previousMax != resource.FinalValue || previousCurrent != resource.CurrentValue)
			{
				EnqueueNotification(resource);
			}
		}

		public void ApplyResourceState(CharacterAttributeResourceState resourceState)
		{
			// The clock the stage moved on while this controller slept is the current one: the restore writes over it.
			AdoptStagedClock();

			// Restore the absolute next-regen tick from server state so the client fires
			// at exactly the same tick as the server after reconcile replay.
			// nextRegenTick == 0 means the server has not yet scheduled a pulse;
			// hasNextRegenTick stays false until the first Regenerate() call.
			nextRegenTick = resourceState.NextRegenTick;
			hasNextRegenTick = nextRegenTick != 0u;
			// A stage step not yet taken keeps the written schedule when it is taken.
			VitalsStageRules.NoteScheduleWritten(ref Vitals, nextRegenTick, hasNextRegenTick);
			// The schedule changed outside a step: the player-state stage leaves the vitals to the next one.
			DisarmVitalsStage();

			// Batch all notifications so listeners see fully-settled cross-resource values.
			BeginPropagation();
			ApplyIndividualResourceState(HealthResourceTemplateID, resourceState.MaxHealth, resourceState.Health);
			ApplyIndividualResourceState(ManaResourceTemplateID, resourceState.MaxMana, resourceState.Mana);
			ApplyIndividualResourceState(StaminaResourceTemplateID, resourceState.MaxStamina, resourceState.Stamina);
			ApplyBreathState(resourceState.Breath);
			EndPropagation();

			RestoreConsumption(HealthResourceTemplateID, resourceState.HealthConsumedTick);
			RestoreConsumption(ManaResourceTemplateID, resourceState.ManaConsumedTick);
			RestoreConsumption(StaminaResourceTemplateID, resourceState.StaminaConsumedTick);
		}

		/// <summary>
		/// Restores a resource's lockout and its consumption baseline to the reconciled tick.
		/// </summary>
		/// <param name="resourceTemplateID">Resource to restore; 0 means absent on this entity.</param>
		/// <param name="consumedTick">Tick the resource was last spent, or zero.</param>
		private void RestoreConsumption(int resourceTemplateID, uint consumedTick)
		{
			if (resourceTemplateID == 0 ||
				!resourceAttributes.TryGetValue(resourceTemplateID, out CharacterResourceAttribute resource))
			{
				return;
			}

			ref VitalPool pool = ref PoolFor(resourceTemplateID, out _, create: true);
			pool.HasConsumed = consumedTick != 0u ? (byte)1 : (byte)0;
			pool.ConsumedTick = consumedTick;
			pool.HasObserved = 1;
			pool.LastObserved = resource.CurrentValue;
		}

		/// <summary>The tick a resource was last spent, or zero.</summary>
		private uint LastConsumedTick(int resourceTemplateID)
		{
			return TryGetConsumedTick(resourceTemplateID, out uint tick) ? tick : 0u;
		}

		/// <summary>
		/// Applies a single resource attribute's reconciled max and current values.
		/// Silently skips when <paramref name="templateID"/> is 0 (resource not present on
		/// this entity) or when the ID does not resolve to a live resource attribute.
		/// <para>
		/// <see cref="CharacterAttribute.SetFinalDerivingModifier"/> is used in place of
		/// <see cref="CharacterAttribute.SetValue"/> because the reconciled max value is
		/// authoritative from the server — invoking <c>UpdateValues</c> here would
		/// overwrite it with a locally-computed formula result. It back-solves
		/// <c>ExternalModifier</c> as well as writing the final, so the next recompute reproduces
		/// the server's number instead of throwing it away; a bare <c>SetFinal</c> left the
		/// authoritative maximum one <c>SetSource</c> away from being recomputed out of existence.
		/// <see cref="PropagateToParents"/> propagates the new max upward so any parent
		/// whose formula reads this resource's max value recomputes correctly.
		/// Callers must bracket calls with <see cref="BeginPropagation"/>/<see cref="EndPropagation"/>.
		/// </para>
		/// </summary>
		private void ApplyIndividualResourceState(int templateID, int maxValue, float currentValue)
		{
			if (templateID == 0) return;
			if (!resourceAttributes.TryGetValue(templateID, out CharacterResourceAttribute resource)) return;

			float previousCurrent = resource.CurrentValue;
			int previousMax = resource.FinalValue;

			/* Derive the modifier rather than only stamping the final — see
			 * CharacterAttribute.SetFinalDerivingModifier. Stamping alone left the authoritative
			 * maximum one SetSource away from being recomputed out of existence. */
			resource.SetFinalDerivingModifier(maxValue);
			PropagateToParents(resource);
			resource.SetCurrentValue(currentValue, false);

			if (previousMax != resource.FinalValue || previousCurrent != resource.CurrentValue)
			{
				EnqueueNotification(resource);
			}
		}

		/// <summary>
		/// Re-propagates a resource attribute's new <c>FinalValue</c> to all parent attributes
		/// whose formulas depend on it.
		/// <para>
		/// <b>Authoritative-write invariant:</b> the reconcile installs a resource's maximum with
		/// <see cref="CharacterAttribute.SetFinalDerivingModifier"/>, which writes <c>finalValue</c>
		/// without letting a local formula pass recompute it. That is intentional — the server's
		/// value must not be overwritten by this peer's arithmetic — but it means the attribute
		/// itself never raises the recalculation a normal write would. Any <em>parent</em> attribute
		/// whose formula reads this attribute's <c>FinalValue</c> must therefore be recomputed by
		/// hand, and that is the sole responsibility of this helper.
		/// </para>
		/// <para>
		/// <b>Rule:</b> every authoritative write to a resource attribute's final value during
		/// reconcile MUST be followed immediately by a call to this helper. Omitting
		/// the call silently breaks formula-derived attributes that read the resource's max.
		/// </para>
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private static void PropagateToParents(CharacterAttribute attribute)
		{
			foreach (CharacterAttribute parent in attribute.Parents.Values)
			{
				parent.UpdateValues();
			}
		}

		/// <summary>
		/// Captures the current resource state as a snapshot for the prediction controller's
		/// reconcile. Each resource is sampled independently; a template ID of 0 means
		/// the resource is not present on this entity and its fields remain at the default (0),
		/// which is harmless for the Validate members that carry it.
		/// </summary>
		/// <returns>A snapshot of present resource values plus the regen schedule.</returns>
		public CharacterAttributeResourceState GetResourceState()
		{
			// While this controller sleeps, the player-state stage moves the clock on in the vitals.
			AdoptStagedClock();
			var state = new CharacterAttributeResourceState
			{
				NextRegenTick = hasNextRegenTick ? nextRegenTick : 0u,
				HealthConsumedTick = LastConsumedTick(HealthResourceTemplateID),
				ManaConsumedTick = LastConsumedTick(ManaResourceTemplateID),
				StaminaConsumedTick = LastConsumedTick(StaminaResourceTemplateID),
			};

			// Found once, not by a lookup each every tick.
			EnsureVitalRefs();
			if (vitalHealth is not null)
			{
				state.Health = vitalHealth.CurrentValue;
				state.MaxHealth = vitalHealth.FinalValue;
			}
			if (vitalMana is not null)
			{
				state.Mana = vitalMana.CurrentValue;
				state.MaxMana = vitalMana.FinalValue;
			}
			if (vitalStamina is not null)
			{
				state.Stamina = vitalStamina.CurrentValue;
				state.MaxStamina = vitalStamina.FinalValue;
			}
			state.Breath = BreathSeconds;

			return state;
		}

		/// <summary>
		/// Attributes do not contribute owner input into <see cref="CharacterReplicateData"/>.
		/// </summary>
		/// <param name="input">Unified replicate input for this tick.</param>
		public void PopulateInput(ref CharacterReplicateData input)
		{
		}

		/// <summary>
		/// Advances deterministic resource regeneration for the current prediction tick.
		/// </summary>
		/// <param name="input">Unified replicate input for this tick.</param>
		/// <param name="state">Current replicate execution state.</param>
		public void OnReplicate(ref CharacterReplicateData input, ReplicateState state)
		{
			// A reference check: the NetworkLoopManager whose tick runs this cannot be destroyed under it, and the engine's
			// destroyed-object check (made twice here before) cost a call per character per tick.
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (networkLoopManager is null)
			{
				hasBatchedCall = false;
				return;
			}

			// Pick up any runtime TickDelta change before processing this tick so
			// client and server cannot diverge after a tick-rate swap.
			EnsureRegenIntervalCurrent(networkLoopManager.TickDelta());

			StepReplicate(input.GetTick(), state, networkLoopManager.Tick);
		}

		/// <summary>
		/// The body of <see cref="OnReplicate"/> after the NetworkLoopManager is read: regeneration, breath, and on a dedicated server's
		/// batched step (<see cref="HandOffToStage"/> just asked) the decision to sleep until the next tick that needs this
		/// controller (<see cref="SleepIfQuiet"/>).
		/// </summary>
		internal void StepReplicate(uint tick, ReplicateState state, uint serverTick)
		{
			bool batched = hasBatchedCall && batchedCallTick == tick;
			hasBatchedCall = false;
			// Called: awake from here on (its due tick came, an input asked for it, or it was never asleep).
			ResumeFromStageSleep();

			StepVitals(tick, state, serverTick, batched);

			/* Breath is counted once per tick NUMBER, as regeneration is. On the server a tick with no input still runs
			 * (numbered on from the last one), and the late inputs that follow carry those same numbers: stepped on both,
			 * the breath ran down for the stall twice and the owner's bar snapped by its length. A replayed tick always
			 * steps: the correction has just put the breath back to the tick before it. */
			uint breathTick = tick;
			/* Not on a tick without input before the first input has run: its number is the server's estimate, which can be
			 * ahead of the owner's real ticks, and anchored there the breath stopped until the owner's ticks passed it. */
			bool created = state.ContainsCreated() || state.ContainsReplayed();
			if (created)
			{
				hasCreatedBreathTick = true;
			}
			bool stepBreath = state.ContainsReplayed() ||
				((created || hasCreatedBreathTick) && (!hasLastBreathTick || (int)(breathTick - lastBreathTick) > 0));
			if (stepBreath)
			{
				lastBreathTick = breathTick;
				hasLastBreathTick = true;
			}
			StepBreath(stepBreath);

			if (batched)
			{
				SleepIfQuiet(tick);
			}
		}

		/// <summary>
		/// The regeneration part of a replicate at <paramref name="tick"/> on the server tick <paramref name="serverTick"/>:
		/// the player-state stage's step when it made one for this tick (<see cref="FishMMO.Core.VitalsStageSystem"/>), else this
		/// controller's own (<see cref="ProcessReplicateTick"/>); then the vitals are left ready for the next stage.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The stage steps only a dedicated server's batched live step: there it runs the same rules this controller runs on
		/// every other peer, beats included once this controller has armed the beat's inputs on a batched step. What a beat
		/// regenerated is stored and announced here, in this controller's place in the tick, in pool order, as its own step
		/// stores it. What the step does besides regeneration is what <see cref="ProcessReplicateTick"/>'s live branch does.
		/// </para>
		/// <para>
		/// The stage samples the pools when it runs: after every player's controllers ordered below this one, before any
		/// player's from this one on. A change made in between (another player's ability) undoes the stage's step for this
		/// tick, and this controller steps it itself (<see cref="VitalsStageTake.Undone"/>); while this controller sleeps, the
		/// change is sampled next tick, as it already was whenever that player stepped after this one.
		/// </para>
		/// </remarks>
		internal void StepVitals(uint tick, ReplicateState state, uint serverTick)
		{
			StepVitals(tick, state, serverTick, batched: false);
		}

		/// <summary>
		/// <see cref="StepVitals(uint, ReplicateState, uint)"/>; on a batched step (<paramref name="batched"/>) the beat's inputs are
		/// armed for the stage as well.
		/// </summary>
		internal void StepVitals(uint tick, ReplicateState state, uint serverTick, bool batched)
		{
			if (TakeStagedVitals(tick, serverTick))
			{
				// Accepted by the stage on the same rule, from the same flag: this records the replicate as before.
				AcceptReplicateTick(state);
				// What the stage's beat regenerated, stored and announced as this controller's own Regenerate would.
				ApplyStagedChanges();
				AnnounceChangesMadeDuringReplay();
				PresentResourcesIfStale();
			}
			else
			{
				// Regenerated values of steps this controller never took (none while the sleep mirror is honest).
				ApplyStagedChanges();
				ProcessReplicateTick(tick, state);
			}
			ArmVitalsStage(batched);
		}

		/// <summary>Pools the stage regenerated that the controller has taken but not yet stored (<see cref="TakeStagedVitals"/>).</summary>
		private VitalChanges stagedChanges;

		/// <summary>
		/// Takes a step the player-state stage made: the clock and the acceptance flag become this controller's again (the
		/// stage moved them on, beats included), and what a beat regenerated is held for <see cref="ApplyStagedChanges"/>.
		/// True when the step was this very tick and stands, so it is not stepped again.
		/// </summary>
		/// <remarks>
		/// Also brings the per-tick bookkeeping of the ticks the stage stepped while this controller slept up to date: breath is
		/// counted for each of those tick numbers (the breath itself was full and stayed full, the condition for sleeping), and
		/// an environmental pulse on this server tick was taken by the slept step if the stage stepped this server tick.
		/// </remarks>
		private bool TakeStagedVitals(uint tick, uint serverTick)
		{
			ref CharacterVitals vitals = ref Vitals;
			if (vitals.Stage.Stepped == 0)
			{
				clockAdoptPending = false;
				return false;
			}
			// A beat stepped on the clamp the controller armed, while the loaded flag has moved since: not this tick's step.
			if (vitals.Stage.StepServerTick == serverTick && vitals.Stage.StepTick == tick &&
				(vitals.NextRegenTick != vitals.Undo.NextRegenTick || vitals.HasNextRegenTick != vitals.Undo.HasNextRegenTick) &&
				(vitals.ClampToMax != 0) != IsCharacterLoaded())
			{
				VitalsStageRules.NoteTouched(ref vitals);
			}
			uint stepServerTick = vitals.Stage.StepServerTick;
			VitalsStageTake take = VitalsStageRules.Take(ref vitals, serverTick, tick);
			clockAdoptPending = false;
			if (take == VitalsStageTake.None)
			{
				return false;
			}
			nextRegenTick = vitals.NextRegenTick;
			hasNextRegenTick = vitals.HasNextRegenTick != 0;
			lastProcessedRegenTick = vitals.LastProcessedRegenTick;
			hasLastProcessedRegenTick = vitals.HasLastProcessedRegenTick != 0;
			if (vitals.Stage.HasSeenCreated != 0)
			{
				hasSeenCreatedReplicate = true;
			}
			stagedChanges |= (VitalChanges)vitals.Stage.EarlierChanged;
			vitals.Stage.EarlierChanged = 0;
			if (take == VitalsStageTake.ThisStep)
			{
				stagedChanges |= (VitalChanges)vitals.Stage.Changed;
				vitals.Stage.Changed = 0;
			}
			if (vitals.Stage.HasSlept != 0)
			{
				CatchUpSleptTicks(vitals.Stage.SleptTick, take == VitalsStageTake.Stale && stepServerTick == serverTick, serverTick);
			}
			return take == VitalsStageTake.ThisStep;
		}

		/// <summary>
		/// Stores and announces, in pool order, the values the stage's beats regenerated (<see cref="stagedChanges"/>), as
		/// <see cref="Regenerate"/> stores its own: every value read before any is stored.
		/// </summary>
		private void ApplyStagedChanges()
		{
			VitalChanges changed = stagedChanges;
			if (changed == VitalChanges.None)
			{
				return;
			}
			stagedChanges = VitalChanges.None;
			EnsureVitalRefs();
			ref CharacterVitals vitals = ref Vitals;
			ApplyVitalChanges(changed, vitals.Health.Current, vitals.Mana.Current, vitals.Stamina.Current);
		}

		/// <summary>True when the character has finished loading (values are held to their ceilings).</summary>
		private bool IsCharacterLoaded()
		{
			ICharacter character = Character;
			return character != null && character.Flags.IsFlagged(CharacterFlags.IsLoaded);
		}

		/// <summary>
		/// The end of a step: the vitals get this controller's clock, beat interval and acceptance flag, each pool's value is
		/// known to be current, and the player-state stage may step them until something changes an input without keeping
		/// them in step (<see cref="DisarmVitalsStage"/>). On a batched step the beat's inputs (ceilings, rates, lockout, beat
		/// length, the loaded clamp) are copied too, so the stage steps beats as well.
		/// </summary>
		/// <remarks>
		/// Main thread, once per replicate, on a controller already in hand: a handful of stores. The pools' values are not
		/// copied here; the resources keep them current (<see cref="MirrorVitalValue"/>), and a full copy is made only when
		/// that is not yet known. The beat's inputs are read only on a batched step: only a batched player's next step can be
		/// the stage's.
		/// </remarks>
		private void ArmVitalsStage(bool batched)
		{
			EnsureVitalRefs();
			ref CharacterVitals vitals = ref Vitals;
			if (!vitalsMirrored)
			{
				MirrorVitals(ref vitals);
			}
			if (batched)
			{
				RefreshPulseInputs(ref vitals.Health, vitalHealth, cachedHealthRegen);
				RefreshPulseInputs(ref vitals.Mana, vitalMana, cachedManaRegen);
				RefreshPulseInputs(ref vitals.Stamina, vitalStamina, cachedStaminaRegen);
				vitals.LockoutTicks = regenConsumptionLockoutTicks;
				vitals.RegenTickRate = regenTickRate;
				vitals.ClampToMax = IsCharacterLoaded() ? (byte)1 : (byte)0;
			}
			VitalsStageRules.Arm(ref vitals, regenTickInterval, nextRegenTick, hasNextRegenTick,
				lastProcessedRegenTick, hasLastProcessedRegenTick, hasSeenCreatedReplicate, pulseArmed: batched);
			vitalsArmed = true;
			clockAdoptPending = false;
		}

		/// <summary>
		/// Something changed what the player-state stage would read without keeping the vitals in step (the schedule, the
		/// resources, the graph): the next stage leaves the vitals to this controller's own step, which arms them again, and a
		/// sleeping controller wakes for it.
		/// </summary>
		private void DisarmVitalsStage()
		{
			VitalsStageRules.Disarm(ref Vitals);
			vitalsArmed = false;
			WakeStage();
		}

		/// <summary>The newest tick number breath was stepped on, and whether there is one yet.</summary>
		private uint lastBreathTick;
		private bool hasLastBreathTick;
		private bool hasCreatedBreathTick;

		/// <summary>
		/// Decides whether a replicate's tick may drive regeneration, and remembers the first one
		/// that carried real input. See <see cref="hasSeenCreatedReplicate"/>.
		/// </summary>
		/// <param name="state">The replicate state the prediction controller invoked the body with.</param>
		/// <returns>True when <see cref="Regenerate"/> should run for this tick.</returns>
		internal bool AcceptReplicateTick(ReplicateState state)
		{
			if (state.ContainsCreated())
			{
				hasSeenCreatedReplicate = true;
				return true;
			}

			return hasSeenCreatedReplicate;
		}

		/// <summary>
		/// The body of <see cref="OnReplicate"/> after the NetworkLoopManager checks, so the tick
		/// acceptance rule and the replay suppression can be driven without a live network.
		/// </summary>
		/// <param name="tick">The replicate's tick.</param>
		/// <param name="state">The replicate state the prediction controller invoked the body with.</param>
		internal void ProcessReplicateTick(uint tick, ReplicateState state)
		{
			if (!AcceptReplicateTick(state))
			{
				return;
			}

			// Regen is tick-driven via the authoritative simulation tick from the replicate
			// input. The OnAttributeUpdated notifications that resource.Gain raises must NOT
			// fire during replay (UI flicker / repeated ECA), so the replayed call runs in a
			// suppression scope.
			if (state.ContainsReplayed())
			{
				// suppressNotifications ensures that EnqueueNotification is a no-op for the
				// entire replay block, including any second-wave notifications triggered by
				// listeners. Without this, a listener invoked by resource.Gain can mutate
				// another attribute and re-enqueue, bypassing DiscardPendingNotifications.
				BeginNotificationSuppression();

				/* The reconcile put this peer back before this tick, so to the restored state it
				 * has not happened yet. A pulse cannot fire twice: the restored schedule fires
				 * each one once, and advances past it. */
				lastProcessedRegenTick = tick - 1u;
				hasLastProcessedRegenTick = true;

				try
				{
					Regenerate(tick);
				}
				finally
				{
					EndNotificationSuppression(nameof(OnReplicate));
				}
			}
			else
			{
				Regenerate(tick);
				AnnounceChangesMadeDuringReplay();
				PresentResourcesIfStale();
			}
		}

		/// <summary>The resource values the owner's displays were last told, by template id (see PresentResourcesIfStale).</summary>
		private readonly Dictionary<int, float> presentedResourceValues = new Dictionary<int, float>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Owner, end of each live tick: tells the displays about any resource whose value changed without telling them.
		/// </summary>
		/// <remarks>
		/// A reconcile restores resources without a notification (SetCurrentValue(value, false)) and a replay runs regeneration
		/// with notifications suppressed and then discarded, so when the last change to a value arrived that way, the bars
		/// (which only listen for OnAttributeUpdated) kept the number before it: stamina regenerated to 100 while the bar stayed
		/// at 99. Health and mana the same. One comparison per resource per tick; a notification only when the value moved.
		/// </remarks>
		private void PresentResourcesIfStale()
		{
			if (IsServerStarted || !IsOwner)
			{
				return;
			}
			PresentIfStale(HealthResourceTemplateID);
			PresentIfStale(ManaResourceTemplateID);
			PresentIfStale(StaminaResourceTemplateID);
		}

		private void PresentIfStale(int resourceTemplateID)
		{
			if (resourceTemplateID == 0 ||
				!resourceAttributes.TryGetValue(resourceTemplateID, out CharacterResourceAttribute resource))
			{
				return;
			}
			float current = resource.CurrentValue;
			if (presentedResourceValues.TryGetValue(resourceTemplateID, out float presented) && presented == current)
			{
				return;
			}
			presentedResourceValues[resourceTemplateID] = current;
			BeginPropagation();
			EnqueueNotification(resource);
			EndPropagation();
		}

		#region Observed resources.

		/// <summary>
		/// Seconds between pushes of this character's resources to observers.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Peer health does not need the tick rate. A health bar is read by a human, and a fifth of
		/// a second is five updates a second — faster than anyone can perceive a bar moving, and a
		/// fifth of what streaming it through reconcile costs.
		/// </para>
		/// <para>
		/// This is a rate limit, not a schedule: a push only happens when a value actually changed,
		/// so an idle character at full health sends nothing at all.
		/// </para>
		/// </remarks>
		[Tooltip("Seconds between resource pushes to observers while in combat. 0.2 is five updates a second.")]
		[Range(0.01f, 1f)]
		[SerializeField]
		private float observedResourcePushSeconds = DefaultObservedResourcePushSeconds;

		/// <summary>
		/// Seconds between pushes of this character's resources to observers while OUT of combat.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Out of combat the only thing moving a bar is regeneration, which is a slow ramp nobody
		/// is reading closely — and it is the common case for most characters in a scene most of
		/// the time. Two fifths of a second is still two and a half updates a second.
		/// </para>
		/// <para>
		/// This does NOT delay the reaction to being hit. Entering combat clears the rate limit
		/// through <see cref="ObservedResourcePushScheduler.AllowImmediatePush"/>, so the first
		/// damage of a fight goes out on the tick it lands rather than waiting out an interval that
		/// was sized for an idle character. Without that, widening this interval would have shown
		/// observers a health bar most of an interval stale at exactly the moment it matters most.
		/// </para>
		/// </remarks>
		[Tooltip("Seconds between resource pushes to observers while out of combat. Entering combat takes effect immediately.")]
		[Range(0.01f, 2f)]
		[SerializeField]
		private float observedResourceOutOfCombatPushSeconds = DefaultObservedResourceOutOfCombatPushSeconds;

		/// <summary>
		/// Seconds between pushes driven by mana or stamina ALONE.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Nothing on any client draws a peer's mana or stamina. The target frame draws health only,
		/// nameplates carry no resource at all, and a party row's percentages come from
		/// <c>PartyMemberVitalsUpdateBroadcast</c> rather than from this channel. The one genuine
		/// peer-side reader is <c>HasResourceCondition</c> evaluated against a victim during a
		/// caster's predicted hit, and that asks "does it have at least N", not "draw me a bar".
		/// </para>
		/// <para>
		/// So these two get a ceiling of their own. Gated as one OR across all six values at whole
		/// units, sprint's five stamina a second dirtied the gate on essentially every tick and the
		/// channel degenerated into a 2.5-5&#160;Hz stream of the entire resource sheet for every
		/// character that was moving or recovering — for two values nobody renders. The bucket gate
		/// in <see cref="ObservedResourcePushScheduler.ClassifyChange"/> does most of the work; this
		/// bounds the remainder, including a value oscillating across a bucket boundary.
		/// </para>
		/// <para>
		/// It does not make a victim's resources stale for the condition. A secondary value still
		/// rides along, at whole-unit precision, on every push the HEALTH schedule produces — which
		/// in combat is five a second — because the field mask is computed per field rather than per
		/// kind. This interval only bounds how often mana or stamina may cause a push by itself.
		/// </para>
		/// </remarks>
		[Tooltip("Seconds between resource pushes caused by mana or stamina alone. 1 is once a second.")]
		[Range(0.01f, 4f)]
		[SerializeField]
		private float observedResourceSecondaryPushSeconds = DefaultObservedResourceSecondaryPushSeconds;

		/// <summary>The shipped in-combat push interval: five pushes a second.</summary>
		internal const float DefaultObservedResourcePushSeconds = 0.2f;

		/// <summary>The shipped out-of-combat push interval: two and a half pushes a second.</summary>
		internal const float DefaultObservedResourceOutOfCombatPushSeconds = 0.4f;

		/// <summary>The shipped interval for pushes caused by mana or stamina alone: once a second.</summary>
		internal const float DefaultObservedResourceSecondaryPushSeconds = 1f;

		/// <summary>
		/// The observed-resource spans above, and the confirmation delay and interest scan, as whole ticks of the server's
		/// clock: counted again only when the tick length changes (<see cref="EnsureObservedResourceTicksCurrent"/>), since
		/// every moving character asks on every tick.
		/// </summary>
		private ObservedResourceTicks observedResourceTicks;

		/// <summary>The tick length <see cref="observedResourceTicks"/> was counted at; zero before the first count.</summary>
		private double observedResourceTicksSourceDelta;

		/// <summary>The observed-resource spans of one character, in ticks of one tick length.</summary>
		internal struct ObservedResourceTicks
		{
			/// <summary>Ticks between pushes in combat.</summary>
			public uint PushInCombat;
			/// <summary>Ticks between pushes out of combat.</summary>
			public uint PushOutOfCombat;
			/// <summary>Ticks between pushes caused by mana or stamina alone.</summary>
			public uint SecondaryPush;
			/// <summary>Ticks after a push before its confirmation (<see cref="ObservedResourcePushScheduler.ConfirmDelaySeconds"/>).</summary>
			public uint ConfirmDelay;
			/// <summary>Ticks between interest scans (<see cref="ResourceInterestScanSeconds"/>).</summary>
			public uint InterestScan;

			/// <summary>Counts every span at <paramref name="tickDelta"/> (no clock counts as 30 ticks a second).</summary>
			public static ObservedResourceTicks Count(float pushInCombatSeconds, float pushOutOfCombatSeconds, float secondaryPushSeconds, double tickDelta)
			{
				float delta = (float)tickDelta;
				return new ObservedResourceTicks
				{
					PushInCombat = TickTime.SecondsToTicksUnsigned(pushInCombatSeconds, delta),
					PushOutOfCombat = TickTime.SecondsToTicksUnsigned(pushOutOfCombatSeconds, delta),
					SecondaryPush = TickTime.SecondsToTicksUnsigned(secondaryPushSeconds, delta),
					ConfirmDelay = ObservedResourcePushScheduler.ConfirmDelayTicks(delta),
					InterestScan = ResourceInterestScanTicks(delta),
				};
			}
		}

		/// <summary>Counts <see cref="observedResourceTicks"/> again if the tick length changed since they were last counted.</summary>
		private void EnsureObservedResourceTicksCurrent(double tickDelta)
		{
			if (observedResourceTicksSourceDelta == 0d || Math.Abs(tickDelta - observedResourceTicksSourceDelta) > 1e-10)
			{
				observedResourceTicks = ObservedResourceTicks.Count(observedResourcePushSeconds, observedResourceOutOfCombatPushSeconds,
					observedResourceSecondaryPushSeconds, tickDelta);
				observedResourceTicksSourceDelta = tickDelta;
			}
		}

		/// <summary>
		/// Combat state as of the last observer resource evaluation, so the transition INTO combat
		/// can be detected. <c>null</c> until the first evaluation.
		/// </summary>
		private bool? lastObservedResourceCombatState;

		/// <summary>Cached damage controller; resolved once, on first use.</summary>
		private ICharacterDamageController observedResourceDamageController;

		/// <summary>True once the damage controller lookup has been attempted.</summary>
		private bool observedResourceDamageControllerResolved;

		/// <summary>
		/// True while this character is in combat, for the purpose of choosing a push interval.
		/// </summary>
		/// <remarks>
		/// A character with no damage controller — anything that cannot be attacked — is treated as
		/// out of combat and gets the wider interval, which is the correct answer for it.
		/// </remarks>
		private bool IsInCombatForObservedResources
		{
			get
			{
				if (!observedResourceDamageControllerResolved)
				{
					Character?.TryGet(out observedResourceDamageController);
					observedResourceDamageControllerResolved = true;
				}
				return observedResourceDamageController != null && observedResourceDamageController.IsInCombat;
			}
		}

		/// <summary>
		/// Change gate and rate limit for the observer push.
		/// </summary>
		/// <remarks>
		/// Holds the last state actually written, and the earliest tick the next push may occur on. Kept as one struct so the
		/// whole decision is unit-testable without a live character — see ObservedResourcePushScheduler. Its confirmation (a
		/// repeat of the last push, against an unreliable loss) decides nothing now: the members are state, so a push is
		/// cleared of its confirmation as it is made.
		/// </remarks>
		private ObservedResourcePushScheduler resourcePushScheduler;

		/// <summary>Sequence number stamped on the next resource push this character sends.</summary>
		private ushort observedResourceSequence;

		/// <summary>Sequence number of the newest resource push this client has applied.</summary>
		private ushort lastObservedResourceSequence;

		/// <summary>
		/// Server: the sequence number of the newest resource push this character has sent (0 before the first). A combat
		/// report carries it so an observer can tell whether the health it holds already includes the hit
		/// (<see cref="ObservedPushIncludes"/>).
		/// </summary>
		public ushort ObservedResourceSequence => observedResourceSequence;

		/// <summary>
		/// Client: true when this client has applied a resource push NEWER than <paramref name="resourceSequence"/>, the
		/// sequence a combat report was stamped with (<c>CombatEventBroadcast.ResourceSequence</c>). Every push after that
		/// number was built after the hit, so the health it set already includes it and the report's delta must not be
		/// taken again.
		/// </summary>
		/// <remarks>
		/// False before any push has arrived: the health then came from the spawn, and the report is all this
		/// client has to go on.
		/// </remarks>
		/// <param name="resourceSequence">The report's stamp.</param>
		public bool ObservedPushIncludes(ushort resourceSequence)
		{
			return PushIncludesReport(hasObservedResourceSequence, lastObservedResourceSequence, resourceSequence);
		}

		/// <summary>
		/// The rule <see cref="ObservedPushIncludes"/> applies, pure so it can be asserted without a spawned character.
		/// </summary>
		/// <param name="hasAppliedPush">True once any resource push has been applied on this client.</param>
		/// <param name="lastAppliedPush">Sequence of the newest push applied.</param>
		/// <param name="reportSequence">The combat report's stamp: the newest push without its hits.</param>
		/// <returns>True when the applied health already includes the report.</returns>
		public static bool PushIncludesReport(bool hasAppliedPush, ushort lastAppliedPush, ushort reportSequence)
		{
			return hasAppliedPush && IsNewerObservedSequence(lastAppliedPush, reportSequence);
		}

		/// <summary>False until the first resource push arrives, when any sequence is newer.</summary>
		private bool hasObservedResourceSequence;

		/// <summary>
		/// Whether an arriving resource push is newer than the one already applied.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The resource stream was unreliable, and unreliable means unordered: two pushes sent a few
		/// ticks apart could arrive the other way round. The members it is now
		/// (<see cref="CharacterAttributeControllerComponent.ResourceSequence"/>) arrive in order, so
		/// nothing is refused here any more; the newest sequence is still recorded for
		/// <see cref="ObservedPushIncludes"/>.
		/// </para>
		/// <para>
		/// Compared as a WRAPPING difference, so the counter rolls over without a special case: a
		/// message is newer when the signed 16-bit distance from the last applied one is positive.
		/// That treats anything more than half the sequence space behind as ahead, which is the
		/// standard trade and cannot be reached here — a reorder spans a few packets, not 32768.
		/// </para>
		/// </remarks>
		/// <param name="sequence">The arriving message's sequence number.</param>
		/// <returns>True when the message should be applied.</returns>
		internal bool AcceptObservedResourceSequence(ushort sequence)
		{
			if (hasObservedResourceSequence && !IsNewerObservedSequence(sequence, lastObservedResourceSequence))
			{
				return false;
			}

			lastObservedResourceSequence = sequence;
			hasObservedResourceSequence = true;
			return true;
		}

		/// <summary>
		/// Wrapping "is newer than" for a 16-bit sequence counter.
		/// </summary>
		/// <remarks>
		/// Pure and internal so the wrap boundary can be asserted directly rather than inferred
		/// from a live controller — the interesting cases are 65535 → 0 and a duplicate, neither of
		/// which is reachable from a test that has to build a spawned character first.
		/// </remarks>
		/// <param name="candidate">The arriving sequence number.</param>
		/// <param name="applied">The sequence number already applied.</param>
		/// <returns>True when <paramref name="candidate"/> is strictly newer.</returns>
		internal static bool IsNewerObservedSequence(ushort candidate, ushort applied)
		{
			return (short)(candidate - applied) > 0;
		}

		/// <summary>
		/// The attribute sheet as this character's observers last had it, for the change diff.
		/// </summary>
		/// <remarks>
		/// The snapshot array itself, aliased: <see cref="CreateAttributeSnapshot"/> allocates a fresh array on every rebuild
		/// and hands back the cached one until the sheet dirties, so a reference test against this is a true "nothing changed".
		/// </remarks>
		private AttributeReconcileEntry[] lastPushedAttributes;

		/// <summary>
		/// Writes this character's attribute sheet for its observers
		/// (<see cref="CharacterAttributeControllerComponent.ObservedAttributes"/>) when it changed since the last write.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is the replacement for what <c>CharacterReconcileData.Attributes</c> used to deliver
		/// while state forwarding was enabled. It runs once per tick from <see cref="OnServerTick"/>,
		/// server only and outside the step, so it can never be written from inside a replay of a past tick.
		/// </para>
		/// <para>
		/// The common case costs nothing at all: <see cref="CreateAttributeSnapshot"/> returns the
		/// same array reference while the sheet is unchanged, so the reference test below exits
		/// before any comparison work is done. A changed sheet is written whole, entry by entry
		/// (<see cref="ReconcileArrayReuse.Write{T}"/>): the member discards an entry equal to the one it holds, so only
		/// the attributes that moved are sent, and a connection that starts seeing the character has the whole sheet from
		/// the spawn.
		/// </para>
		/// </remarks>
		private void MaybePushObservedAttributes()
		{
			if (!IsServerStarted)
			{
				return;
			}

			/* Forwarded objects already deliver this. Their observers receive the whole reconcile,
			 * Attributes array included, so writing the same values again is pure duplication.
			 * See ObserverSyncMode. */
			if (!ObserverSyncMode.ShouldBroadcastToObservers(Host))
			{
				return;
			}

			AttributeReconcileEntry[] current = CreateAttributeSnapshot();

			// Nothing has changed since the last push, and usually since many pushes ago (an empty sheet stays empty).
			bool empty = current == null || current.Length == 0;
			if (ReferenceEquals(current, lastPushedAttributes) || (empty && lastPushedAttributes != null && lastPushedAttributes.Length == 0))
			{
				return;
			}
			lastPushedAttributes = empty ? System.Array.Empty<AttributeReconcileEntry>() : current;

			// Posted: written here and now on the main thread, after the copies' work when a pass is working this one.
			CopyOutbox.Post(WriteObservedAttributes, new ObservedAttributesChange { Of = this, Attributes = lastPushedAttributes });
		}

		/// <summary>One character's changed attribute sheet, on its way to its observers.</summary>
		private struct ObservedAttributesChange
		{
			public CharacterAttributeController Of;
			public AttributeReconcileEntry[] Attributes;
		}

		/// <summary>Writes a character's attribute sheet for its observers (main thread). Kept as one delegate, so posting allocates nothing.</summary>
		private static readonly Action<ObservedAttributesChange> WriteObservedAttributes = change =>
		{
			CharacterAttributeControllerComponent component = change.Of.Component;
			if (component is not null)
			{
				ReconcileArrayReuse.Write(component.ObservedAttributes, change.Attributes);
			}
		};

		private void MaybePushObservedResources()
		{
			// By reference: a character never outlives its server's clock, and every moving character asks.
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (!IsServerStarted || networkLoopManager is null)
			{
				return;
			}

			// Forwarded objects carry ResourceState in every reconcile; see ObserverSyncMode.
			if (!ObserverSyncMode.ShouldBroadcastToObservers(Host))
			{
				return;
			}

			uint tick = networkLoopManager.Tick;
			EnsureObservedResourceTicksCurrent(networkLoopManager.TickDelta());
			if (!ObservedResourcesMayPush(tick))
			{
				// The state is the one last evaluated, which owed nothing: evaluating it again would answer the same.
				return;
			}
			HeldResourcePushMode heldMode = HeldResourcePushes;
			bool stillHeld = heldMode != HeldResourcePushMode.EveryTick && ObservedResourcesStillHeld(tick);
			if (stillHeld && heldMode == HeldResourcePushMode.Wait)
			{
				return;
			}
			observedResourcesMoved = false;

			CharacterAttributeResourceState state = GetObservedResourceState();

			/* Change gate and rate limit. The gate compares against what the server last wrote; the
			 * members are state, so no confirmation is owed. */
			/* Combat picks the interval, and the transition INTO it clears the outstanding rate
			 * limit. The limit is stored as an absolute "earliest next push" tick, so a character
			 * that was idling on the out-of-combat interval carries a deadline set under the old rate;
			 * without this, the first hit of a fight would be held until that deadline expired. */
			bool inCombat = IsInCombatForObservedResources;
			if (lastObservedResourceCombatState.HasValue && inCombat && !lastObservedResourceCombatState.Value)
			{
				resourcePushScheduler.AllowImmediatePush(tick);
			}
			lastObservedResourceCombatState = inCombat;

			uint pushInterval = inCombat ? observedResourceTicks.PushInCombat : observedResourceTicks.PushOutOfCombat;

			/* The regeneration forecast, translated out of the replicate tick domain.
			 *
			 * nextRegenTick is stamped from a replicate's tick, which on the server is the OWNING
			 * CLIENT's unsynchronised counter — comparing it against NetworkLoopManager.Tick is
			 * meaningless. The DISTANCE between two ticks of that domain is a number of ticks and
			 * transfers to any other, so the forecast travels as a duration measured from the last
			 * replicate this controller processed. See ObservedResourcePushScheduler.TicksUntil. */
			ObservedResourcePushScheduler.Schedule schedule = new ObservedResourcePushScheduler.Schedule(
				pushInterval,
				observedResourceTicks.SecondaryPush,
				tick + ObservedResourcePushScheduler.TicksUntil(lastProcessedRegenTick, nextRegenTick),
				regenTickInterval != 0u && hasNextRegenTick && hasLastProcessedRegenTick,
				observedResourceTicks.ConfirmDelay);

			ObservedResourcePushScheduler.Decision decision = resourcePushScheduler.Evaluate(tick, state, schedule);
			if (stillHeld)
			{
				CountHeldPushCheck(decision == ObservedResourcePushScheduler.Decision.None && resourcePushScheduler.ChangeHeld);
			}
			if (decision == ObservedResourcePushScheduler.Decision.None)
			{
				return;
			}

			/* No confirmation is owed (see above): the push is cleared of it as it is made, so a character whose resources
			 * have stopped moving is quiet from here on (ObservedQuietUntil) rather than waking to repeat a value. */
			resourcePushScheduler.ConfirmPending = false;
			if (decision != ObservedResourcePushScheduler.Decision.Push)
			{
				return;
			}
			WriteObservedResources(resourcePushScheduler.LastPushed);
		}

		/// <summary>
		/// Writes the current resources for this character's observers
		/// (<see cref="CharacterAttributeControllerComponent.Health"/> and its siblings), in whole units.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The observers' layer reaches exactly the clients that can see this character, its controller excepted — the
		/// interest management already in place therefore bounds this traffic for free. A member written with the value it
		/// holds sends nothing, so only the fields that moved go out, and a connection that starts seeing the character has
		/// every field from the spawn.
		/// </para>
		/// <para>
		/// Every push takes the next sequence number (<see cref="CharacterAttributeControllerComponent.ResourceSequence"/>),
		/// which a combat report is stamped with (<see cref="ObservedPushIncludes"/>).
		/// </para>
		/// </remarks>
		/// <param name="state">The resource values to write.</param>
		private void WriteObservedResources(in CharacterAttributeResourceState state)
		{
			unchecked
			{
				++observedResourceSequence;
			}
			// Posted: written here and now on the main thread, after the copies' work when a pass is working this one.
			CopyOutbox.Post(WriteObservedResourceChange, ObservedResourceChangeFor(state, observedResourceSequence));
		}

		/// <summary>One character's resources in whole units, on their way to its observers.</summary>
		private struct ObservedResourceChange
		{
			public CharacterAttributeController Of;
			public ushort ResourceSequence;
			public int Health;
			public int MaxHealth;
			public int Mana;
			public int MaxMana;
			public int Stamina;
			public int MaxStamina;
		}

		/// <summary>Writes a character's resources for its observers (main thread). Kept as one delegate, so posting allocates nothing.</summary>
		private static readonly Action<ObservedResourceChange> WriteObservedResourceChange = change =>
		{
			CharacterAttributeControllerComponent component = change.Of.Component;
			if (component is null)
			{
				return;
			}
			component.Health.Value = change.Health;
			component.MaxHealth.Value = change.MaxHealth;
			component.Mana.Value = change.Mana;
			component.MaxMana.Value = change.MaxMana;
			component.Stamina.Value = change.Stamina;
			component.MaxStamina.Value = change.MaxStamina;
			component.ResourceSequence.Value = change.ResourceSequence;
		};

		/// <summary>Seconds between scans for observers that became interested in a character whose resources are not moving.</summary>
		/// <remarks>
		/// The scan is gone (the members reach every observer), and this is kept as the longest a quiet character's observer
		/// pushes are put off (<see cref="ObservedResourceTicks.InterestScan"/>, <see cref="NoteObservedPushesRun"/>).
		/// </remarks>
		internal const float ResourceInterestScanSeconds = 0.1f;

		/// <summary><see cref="ResourceInterestScanSeconds"/> as whole ticks of <paramref name="tickDelta"/>, at least one.</summary>
		internal static uint ResourceInterestScanTicks(float tickDelta) => TickTime.SecondsToTicksUnsigned(ResourceInterestScanSeconds, tickDelta);

		/// <summary>
		/// Server: the character's network object started here (forwarded by the character). Writes the observers' members
		/// and the owner's attribute list from the sheet as it stands, so a connection that sees the spawn has every value in
		/// it, and makes them the observer pushes' baseline: the first real change still goes out on the tick it happens.
		/// </summary>
		public void OnStartServer()
		{
			CharacterAttributeControllerComponent component = base.Component;
			if (component is null)
			{
				return;
			}
			AttributeReconcileEntry[] snapshot = CreateAttributeSnapshot();
			ReconcileArrayReuse.Write(component.Attributes, snapshot);
			writtenAttributes = snapshot;
			hasWrittenAttributes = true;

			// Forwarded objects deliver both through the reconcile; see ObserverSyncMode.
			if (!ObserverSyncMode.ShouldBroadcastToObservers(Host))
			{
				return;
			}
			lastPushedAttributes = snapshot == null || snapshot.Length == 0 ? System.Array.Empty<AttributeReconcileEntry>() : snapshot;
			ReconcileArrayReuse.Write(component.ObservedAttributes, lastPushedAttributes);

			CharacterAttributeResourceState state = GetObservedResourceState();
			resourcePushScheduler.Adopt(state);
			NoteObservedResourcesMoved();
			WriteObservedResourceChange(ObservedResourceChangeFor(state, observedResourceSequence));
		}

		/// <summary>Server: the character's network object stopped here (forwarded by the character). Nothing to undo.</summary>
		public void OnStopServer() { }

		/// <summary>The resource state observers are sent: the server's, without the regeneration tick.</summary>
		private CharacterAttributeResourceState GetObservedResourceState()
		{
			CharacterAttributeResourceState state = GetResourceState();
			/* Observers do not simulate regeneration, so the regen tick is noise to them — and it
			 * advances constantly, which would defeat the change gate and turn the push back into a
			 * per-interval stream. */
			state.NextRegenTick = 0u;
			return state;
		}

		/// <summary>The observers' resource members for a state, in whole units: the same precision the change gate compares at.</summary>
		private ObservedResourceChange ObservedResourceChangeFor(in CharacterAttributeResourceState state, ushort sequence)
		{
			return new ObservedResourceChange
			{
				Of = this,
				ResourceSequence = sequence,
				Health = Mathf.RoundToInt(state.Health),
				MaxHealth = state.MaxHealth,
				Mana = Mathf.RoundToInt(state.Mana),
				MaxMana = state.MaxMana,
				Stamina = Mathf.RoundToInt(state.Stamina),
				MaxStamina = state.MaxStamina,
			};
		}

		/// <summary>
		/// Applies a set of authoritative attribute entries by template id.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Both the base value and the external modifier are applied, which is what lets the
		/// receiver arrive at the same <c>FinalValue</c> the server holds. Attributes the entries
		/// do not name are left alone: the sheet is fixed when the character spawns, so an
		/// omission means "unchanged", never "removed".
		/// </para>
		/// <para>
		/// Entries are applied by <c>TemplateID</c>, so an attribute this character does not have is
		/// ignored rather than mis-applied, and the order entries arrive in does not matter. The
		/// whole batch is bracketed by one propagation scope so a listener sees the sheet settled
		/// once rather than partway through — a maximum-health formula reading strength halfway
		/// through an equip would otherwise publish a value that never really existed. An entry
		/// equal to what this client holds already changes nothing (<see cref="SetAttribute"/>).
		/// </para>
		/// <para>
		/// That is exactly why <paramref name="isFullSet"/> is a diagnostic here rather than a mode: the spawn reads the
		/// observers' whole sheet (<see cref="CharacterAttributeControllerComponent.ObservedAttributes"/>), and a receiver that
		/// merges by id cannot drop the attributes it does not name. Since nothing removes an attribute at runtime the case
		/// does not arise today, so a length that differs is checked and reported rather than acted on: if the assumption
		/// ever stops holding, this says so instead of the sheets quietly diverging.
		/// </para>
		/// </remarks>
		/// <param name="entries">Entries to apply. Null or empty is a no-op.</param>
		/// <param name="isFullSet">True when <paramref name="entries"/> states the character's entire sheet.</param>
		public void ApplyObservedAttributes(IReadOnlyList<AttributeReconcileEntry> entries, bool isFullSet = false)
		{
			if (entries == null || entries.Count < 1)
			{
				return;
			}

			if (isFullSet && entries.Count != Attributes.Count)
			{
				Log.Error("CharacterAttributeController",
					$"ApplyObservedAttributes: a full set named {entries.Count} attributes but this character holds " +
					$"{Attributes.Count}. Entries are merged by template id and absence means \"unchanged\", so any " +
					"attribute the server has dropped stays behind here. Investigate the server/client keyset mismatch.");
			}

			BeginPropagation();
			for (int i = 0; i < entries.Count; ++i)
			{
				AttributeReconcileEntry entry = entries[i];
				SetAttribute(entry.TemplateID, entry.Value, entry.ExternalModifier);
			}
			EndPropagation();
		}

		#endregion

		/// <summary>
		/// Writes the full reconcile snapshot for this tick: resource state plus the checksum of the sorted-by-template-ID
		/// non-resource attribute snapshot (<see cref="CharacterAttributeControllerOwnerComponent.AttributesChecksum"/>), and on
		/// the server the snapshot itself (<see cref="CharacterAttributeControllerOwnerComponent.Attributes"/>), which a
		/// restore reads.
		/// </summary>
		/// <remarks>
		/// Runs on every peer that simulated the tick, replays included, and only reads the sheet. The checksum is computed
		/// once per snapshot (an unchanged sheet hands back the same array), and the server writes the list once per snapshot.
		/// </remarks>
		/// <param name="reconcileData">Mutable unified reconcile payload.</param>
		public void OnCreateReconcile(ref CharacterReconcileData reconcileData)
		{
			reconcileData.ResourceState = GetResourceState();

			CharacterAttributeControllerComponent component = base.Component;
			if (component is null)
			{
				return;
			}
			AttributeReconcileEntry[] snapshot = CreateAttributeSnapshot();
			if (component is not null && ReferenceEquals(component, recordedOn) && ReferenceEquals(snapshot, recordedSnapshot))
			{
				return;
			}
			if (!hasChecksumSnapshot || !ReferenceEquals(snapshot, checksumSnapshot))
			{
				checksumSnapshot = snapshot;
				hasChecksumSnapshot = true;
				attributesChecksum = AttributeReconcileEntry.Checksum(snapshot);
			}
			// A client records every tick (a replay's ticks each hold their own); the server records only a change.
			if (!IsServerStarted || component.AttributesChecksum.Value != attributesChecksum)
			{
				component.AttributesChecksum.Value = attributesChecksum;
			}

			if (IsServerStarted && (!hasWrittenAttributes || !ReferenceEquals(snapshot, writtenAttributes)))
			{
				ReconcileArrayReuse.Write(component.Attributes, snapshot);
				writtenAttributes = snapshot;
				hasWrittenAttributes = true;
			}
			if (IsServerStarted)
			{
				recordedOn = component;
				recordedSnapshot = snapshot;
			}
		}

		/// <inheritdoc/>
		public void OnServerTick()
		{
			// Asleep (or not yet run since): the clock the pushes forecast from is the stage's, and the sleep is checked.
			if (stageAsleep || clockAdoptPending)
			{
				StageSleepHousekeeping();
			}
			/* Observers receive resources through their own rate-limited members rather than through
			 * a reconcile, because the reconcile never reaches them with state forwarding off (and an
			 * NPC builds none). Once per tick, server only, outside the step. */
			if (ObservedPushesQuiet())
			{
				return;
			}
			CheckStageSleepInputs();
			MaybePushObservedResources();
			MaybePushObservedAttributes();
			NoteObservedPushesRun();
		}

		/// <summary>
		/// Restores resource state and the full non-resource attribute snapshot
		/// from authoritative reconcile data. Notifications are batched through
		/// the propagation system; dirty-tracking is suppressed during the restore
		/// so the rebuilt snapshot retains <c>ReferenceEquals</c> identity.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The owner always reconciles: this is the authority for the resource values its own
		/// predicted regeneration advances from.
		/// </para>
		/// <para>
		/// A non-owner only reconciles a forwarded object. With forwarding off an observer's copy of
		/// this character is fed by the observers' members (<see cref="CharacterAttributeControllerComponent"/>)
		/// instead, and it would not receive this reconcile anyway — so the guard states the contract
		/// rather than defending against a restore that cannot happen. Stating it matters because the two
		/// paths carry the same fields at different precisions: the members round resources to whole units
		/// and carry no <c>NextRegenTick</c>, so letting both write would let a coarser value land on top of a
		/// finer one depending on arrival order. See <see cref="ObserverSyncMode"/>.
		/// </para>
		/// <para>
		/// The snapshot is the owner's list (<see cref="CharacterAttributeControllerOwnerComponent.Attributes"/>), which at a
		/// restore holds the server's values of the restored tick.
		/// </para>
		/// </remarks>
		/// <param name="rd">Unified reconcile payload.</param>
		public void OnReconcile(CharacterReconcileData rd)
		{
			if (!IsOwner && !ObserverSyncMode.ObserversConsumeReconcile(Host))
			{
				return;
			}

			ApplyResourceState(rd.ResourceState);
			CharacterAttributeControllerComponent component = base.Component;
			if (component is not null)
			{
				ApplyAttributeSnapshot(ReconcileArrayReuse.ToArray(component.Attributes.Values));
			}
		}

		/// <summary>
		/// Builds (or returns cached) a sorted-by-TemplateID array of non-resource
		/// attribute entries for the reconcile snapshot.
		/// <para>
		/// The cache is invalidated by <see cref="CharacterAttribute_OnAttributeUpdated"/>
		/// whenever any tracked non-resource attribute mutates. When unchanged, the
		/// same array reference is returned across consecutive ticks, allowing
		/// <see cref="OnCreateReconcile"/> and <see cref="MaybePushObservedAttributes"/> to skip the
		/// array entirely via <c>ReferenceEquals</c>.
		/// </para>
		/// </summary>
		private AttributeReconcileEntry[] CreateAttributeSnapshot()
		{
			if (!attributeSnapshotDirty && cachedAttributeSnapshot != null)
			{
				return cachedAttributeSnapshot;
			}

			int count = attributes.Count;

			if (count == 0)
			{
				cachedAttributeSnapshot = null;
				attributeSnapshotDirty = false;

				// Clear cached ordering/reference state when there are no attributes.
				cachedSortedTemplateIDs = null;
				cachedSortedAttributes = null;
				return null;
			}

			// Rebuild stable sorted ordering + direct references only when keyset changes.
			// Use a version counter so a paired add+remove (same Count) still triggers rebuild.
			if (cachedSortedTemplateIDs == null ||
				cachedSortedTemplateIDs.Length != count ||
				cachedSortedStructureVersion != attributeStructureVersion)
			{
				// Avoid LINQ ToArray() — Dictionary.KeyCollection.CopyTo is a direct
				// array fill with no intermediate IEnumerable allocation.
				cachedSortedTemplateIDs = new int[count];
				attributes.Keys.CopyTo(cachedSortedTemplateIDs, 0);
				System.Array.Sort(cachedSortedTemplateIDs);

				cachedSortedAttributes = new CharacterAttribute[count];

				for (int i = 0; i < count; i++)
				{
					cachedSortedAttributes[i] = attributes[cachedSortedTemplateIDs[i]];
				}

				cachedSortedStructureVersion = attributeStructureVersion;
			}

			// Allocate a fresh snapshot array on each rebuild. This avoids fragile
			// buffer reuse semantics where external systems may hold references
			// longer than anticipated (late reconciles, resimulations, RTT jitter).
			AttributeReconcileEntry[] snapshot = new AttributeReconcileEntry[count];
			for (int i = 0; i < count; i++)
			{
				CharacterAttribute attribute = cachedSortedAttributes[i];
				snapshot[i].TemplateID = attribute.Template.ID;
				snapshot[i].Value = attribute.Value;
				snapshot[i].ExternalModifier = attribute.ExternalModifier;
			}

			cachedAttributeSnapshot = snapshot;
			attributeSnapshotDirty = false;

			return snapshot;
		}

		/// <summary>
		/// Applies an authoritative non-resource attribute snapshot from the server using
		/// a two-phase reconcile to eliminate order-dependent propagation:
		/// <list type="number">
		/// <item><description>
		/// <b>Phase 1 — silent assignment:</b> all raw <c>Value</c> and <c>ExternalModifier</c>
		/// fields are written via <see cref="CharacterAttribute.SetValueDirect"/> /
		/// <see cref="CharacterAttribute.SetModifierDirect"/> without triggering formula
		/// propagation. This prevents an earlier entry's assignment from evaluating a
		/// formula that reads a later entry's value before it has been applied.
		/// </description></item>
		/// <item><description>
		/// <b>Phase 2 — graph rebuild:</b> <see cref="CharacterAttribute.UpdateValues(bool)"/>
		/// is called on every attribute. Because all raw values are correct at this point
		/// the graph converges on the first pass regardless of iteration order, eliminating
		/// redundant intermediate recalculations.
		/// </description></item>
		/// </list>
		/// <c>FormulaModifier</c> is recomputed locally (intentionally not reconciled).
		/// </summary>
		/// <param name="snapshot">The reconciled snapshot. May be null when the controller has no attributes.</param>
		private void ApplyAttributeSnapshot(AttributeReconcileEntry[] snapshot)
		{
			if (snapshot == null || snapshot.Length == 0 || attributes.Count == 0)
			{
				return;
			}

#if UNITY_EDITOR || DEVELOPMENT_BUILD
			// Validate snapshot integrity: IDs must be in strictly ascending order (no duplicates).
			// A violation indicates a bug in CreateAttributeSnapshot or OnCreateReconcile.
			for (int i = 1; i < snapshot.Length; i++)
			{
				if (snapshot[i].TemplateID <= snapshot[i - 1].TemplateID)
				{
					Log.Error("CharacterAttributeController",
						$"ApplyAttributeSnapshot: snapshot is not in strictly ascending TemplateID order at index {i} " +
						$"(got {snapshot[i].TemplateID} after {snapshot[i - 1].TemplateID}). Possible serialization bug.");
				}
			}
			// In dev/editor builds, a keyset mismatch is a hard fail: stale client-only
			// attributes silently participate in formula evaluation with wrong values, and
			// the production recovery path (zero-out below) is not exercised during
			// development. Throw early so version skew or hotload bugs surface immediately.
			if (snapshot.Length != attributes.Count)
			{
				throw new InvalidOperationException(
					$"ApplyAttributeSnapshot: snapshot has {snapshot.Length} entries but client has {attributes.Count} attributes. " +
					"Server/client keyset mismatch — resolve before production release.");
			}
#endif

			// suppressAttributeDirty blocks CharacterAttribute_OnAttributeUpdated from marking
			// the snapshot dirty while we write authoritative values. The finally block only
			// invalidates the cached snapshot if this reconcile actually changed local state,
			// preserving the ReferenceEquals fast-path across no-op reconcile ticks.
			bool snapshotChanged = false;
			bool completed = false;
			suppressAttributeDirty = true;
			BeginPropagation();
			try
			{
				// Reuse the controller-level buffer to avoid a per-reconcile HashSet allocation.
				// Tracks which template IDs appear in the authoritative snapshot so we can
				// zero out any client-only stale attributes absent from the server's view.
				reconcileSeenIDs.Clear();

				// Phase 1: write all raw values without triggering formula evaluation so
				// no intermediate graph state is visible during the assignment pass.
				for (int i = 0; i < snapshot.Length; i++)
				{
					AttributeReconcileEntry entry = snapshot[i];
					reconcileSeenIDs.Add(entry.TemplateID);
					if (attributes.TryGetValue(entry.TemplateID, out CharacterAttribute attribute))
					{
						if (attribute.Value != entry.Value)
						{
							attribute.SetValueDirect(entry.Value);
							snapshotChanged = true;
						}
						if (attribute.ExternalModifier != entry.ExternalModifier)
						{
							attribute.SetModifierDirect(entry.ExternalModifier);
							snapshotChanged = true;
						}
					}
					else
					{
						// A reconcile entry with no matching live attribute is a desync.
						// Log and continue — skipping the missing entry is safer than crashing,
						// but the operator must investigate why server and client keyset differ.
						snapshotChanged = true;
						Log.Error("CharacterAttributeController",
							$"ApplyAttributeSnapshot: reconcile entry TemplateID={entry.TemplateID} has no matching attribute on this client. Possible server/client version mismatch.");
					}
				}

				// Production recovery: zero out client-only stale attributes absent from the
				// authoritative snapshot. Without this, a stale attribute participates in
				// formula evaluation indefinitely — reconcile never resets it and no other
				// system removes it. Parent attributes reading a stale FinalValue silently
				// compute wrong results for the remainder of the entity's lifetime.
				// (In dev/editor builds the count-mismatch throw above fires first.)
				if (reconcileSeenIDs.Count < attributes.Count)
				{
					foreach (KeyValuePair<int, CharacterAttribute> kvp in attributes)
					{
						if (!reconcileSeenIDs.Contains(kvp.Key))
						{
							// An attribute the server does not have at all: retire it outright rather
							// than leaving contributors attached to a zero total.
							kvp.Value.SetValueDirect(0);
							kvp.Value.ClearAllModifierSources();
							snapshotChanged = true;
						}
					}
				}

				// Phase 2: rebuild derived values now that all raw values are settled.
				// Snapshot order is safe even when a parent appears before its child:
				// Phase 1 has already written every raw value, and a later child
				// UpdateValues call propagates any changed FinalValue upward to its parents.
				// Order can change redundant intermediate recomputes, but the acyclic graph
				// converges to the same final values after this pass.
				// Optimization opportunity: track changed IDs during Phase 1 and only
				// rebuild affected subgraphs — currently O(all attributes + all edges)
				// per reconcile, acceptable at MMO attribute-graph sizes.
				if (snapshotChanged)
				{
					for (int i = 0; i < snapshot.Length; i++)
					{
						if (attributes.TryGetValue(snapshot[i].TemplateID, out CharacterAttribute attribute))
						{
							attribute.UpdateValues(false);
						}
					}

					// Also rebuild zeroed stale attributes so their cleared values propagate
					// upward through the formula graph. Without this, parent attributes whose
					// formulas read a stale child's FinalValue compute wrong results even
					// though the stale child's raw values have already been zeroed.
					if (reconcileSeenIDs.Count < attributes.Count)
					{
						foreach (KeyValuePair<int, CharacterAttribute> kvp in attributes)
						{
							if (!reconcileSeenIDs.Contains(kvp.Key))
							{
								kvp.Value.UpdateValues(false);
							}
						}
					}
				}
				completed = true;
			}
			finally
			{
				// Re-enable dirty tracking BEFORE draining notifications so that
				// listener-triggered attribute mutations during EndPropagation
				// correctly mark the snapshot as needing a rebuild.
				suppressAttributeDirty = false;

				// Isolate EndPropagation exceptions: same pattern as OnReplicate replay
				// block — an escaped listener exception must not leave propagationDepth
				// or isDrainingNotifications permanently corrupted.
				try
				{
					EndPropagation();
				}
				catch (Exception ex)
				{
					propagationDepth = 0;
					isDrainingNotifications = false;
					pendingNotifications.Clear();
					Log.Error("CharacterAttributeController",
						$"ApplyAttributeSnapshot: EndPropagation threw during finally block; " +
						$"propagation state forcibly reset. Exception: {ex}");
				}
				// Belt-and-suspenders: ensure no partial notification queue survives a
				// catastrophic exception path that EndPropagation's own drain-cap guard
				// may not cover (e.g. a StackOverflowException in a listener mid-drain).
				pendingNotifications.Clear();
				if (snapshotChanged || !completed)
				{
					// Explicit snapshot invalidation: if suppressAttributeDirty blocked
					// CharacterAttribute_OnAttributeUpdated from marking dirty during the write
					// pass, cachedAttributeSnapshot may still contain pre-reconcile values.
					// Invalidating here guarantees CreateAttributeSnapshot rebuilds on the next
					// call and the outgoing snapshot always reflects post-reconcile state.
					attributeSnapshotDirty = true;
					cachedAttributeSnapshot = null;
				}
			}
		}
	}
}