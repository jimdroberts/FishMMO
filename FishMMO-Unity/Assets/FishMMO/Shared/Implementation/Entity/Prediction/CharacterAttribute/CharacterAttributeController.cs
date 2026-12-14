using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Serializing;
using FishNet.Transporting;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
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
	/// Handles initialization from template databases, network payload serialization,
	/// parent/child/dependency relationship wiring, tick-based resource regeneration,
	/// and reconcile-driven synchronization of both base and resource attributes
	/// via the unified <see cref="CharacterReconcileData"/>. There is no longer a
	/// separate broadcast path for non-resource attributes.
	/// </summary>
	public partial class CharacterAttributeController : CharacterBehaviour, ICharacterAttributeController, IPredictableController, IServerStepTimed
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
		public int Order => 95;

		/// <summary>
		/// Cached non-resource attribute snapshot, rebuilt lazily by
		/// <see cref="CreateAttributeSnapshot"/>. Held by reference and re-emitted
		/// across consecutive ticks when no attribute mutated, so the delta
		/// serializer's <c>ReferenceEquals</c> fast-path produces zero network bytes.
		/// </summary>
		private AttributeReconcileEntry[] cachedAttributeSnapshot;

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
			if (base.IsServerStarted)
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
		/// CharacterBehaviour function which is typically called once during initialization and typically before Awake or OnAwake.
		/// Initializes all attributes and resource attributes from the CharacterAttributeDatabase, and sets up dependencies.
		/// </summary>
		public override void InitializeOnce()
		{
			base.InitializeOnce();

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
		}

		/// <summary>
		/// Width of the byte count that frames this behaviour's spawn payload.
		/// </summary>
		/// <remarks>
		/// Four bytes, written unpacked so the width is fixed and the slot can be reserved before
		/// the length is known. A packed integer would vary in size and could not be backfilled.
		/// </remarks>
		private const int ATTRIBUTE_PAYLOAD_LENGTH_BYTES = 4;

		/// <summary>
		/// Marks the owner-shaped spawn payload, which carries no external modifiers.
		/// </summary>
		/// <remarks>
		/// A shape byte rather than a silent difference in length, for the reason
		/// <c>AbilityController</c> gives for its own: the reader must know which shape it is
		/// reading rather than infer it from its own idea of ownership, which is a thing the two
		/// peers could briefly disagree about during a possession change.
		/// </remarks>
		private const byte ATTRIBUTE_PAYLOAD_SHAPE_OWNER = 1;

		/// <summary>
		/// Resource current values from the owner-shaped spawn payload, keyed by template ID, held
		/// until every behaviour on this object has finished reading.
		/// </summary>
		/// <remarks>
		/// See <see cref="ApplyDeferredResourceValues"/>. Empty on an observer, which receives a
		/// complete maximum in its own payload and applies its current values inline.
		/// </remarks>
		private readonly Dictionary<int, float> payloadResourceCurrentValues = new Dictionary<int, float>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Applies the owner's resource current values, now that its maximum is complete.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>A depletable value is clamped against its maximum, so it cannot be restored before the
		/// maximum is.</b> The owner's payload carries base values only — its external modifier is
		/// built by the buff and equipment restores, which are read AFTER this behaviour on every
		/// prefab — so at the moment this controller reads its own block the maximum is missing every
		/// buff and every equipped item. Applying a current value there would clamp a character at
		/// 950/1000 down to its unbuffed 700 and lose the difference permanently: nothing recomputes
		/// it, because <c>UpdateValues</c> derives the MAXIMUM and never revisits the current value.
		/// </para>
		/// <para>
		/// So the value waits here for one pass instead. <see cref="OnStartNetwork"/> is after every
		/// <c>ReadPayload</c> on this object whatever order the components sit in — <c>ObjectCaching</c>
		/// reads every cached object's payload in one loop and activates them in a second, and
		/// <c>ManagedObjects.ReadPayload</c> walks every <c>NetworkBehaviour</c> on an object in a
		/// single pass — so the maximum is settled by the time this runs.
		/// </para>
		/// <para>
		/// <b>Not the same mechanism as the repair pass it replaces.</b> <c>ReassertPayloadModifiers</c>
		/// re-installed the server's TOTAL to undo a double-apply the payload itself created, by
		/// sending the owner an already-summed modifier and the components that produced it. The
		/// owner is no longer sent the total, so there is nothing to double and nothing to repair;
		/// what remains is an ordering rule, stated in one place, about when a clamp may run.
		/// </para>
		/// <para>
		/// The region, dungeon-scaling and NPC-bonus contributions no client can reconstruct are
		/// still absent at this point — they arrive as the <see cref="ModifierSourceKind.Authoritative"/>
		/// residual on the owner's first reconcile, which also carries the authoritative current
		/// value. So a character that logs in inside a +maximum-health region is clamped against a
		/// maximum one tick stale and is corrected on the next one, rather than being wrong until
		/// something happens to touch the resource.
		/// </para>
		/// </remarks>
		private void ApplyDeferredResourceValues()
		{
			if (payloadResourceCurrentValues.Count == 0)
			{
				return;
			}

			foreach (KeyValuePair<int, float> entry in payloadResourceCurrentValues)
			{
				if (resourceAttributes.TryGetValue(entry.Key, out CharacterResourceAttribute attribute))
				{
					attribute.SetCurrentValue(entry.Value);
				}
			}

			payloadResourceCurrentValues.Clear();
		}

		/// <summary>
		/// Reads attribute and resource attribute base values from the network payload and applies them.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="reader">The network reader containing serialized attribute data.</param>
		public override void ReadPayload(NetworkConnection conn, Reader reader)
		{
			const int maxPayloadAttributes = 4096;

			payloadResourceCurrentValues.Clear();
			WakeStage();

			/* Where this behaviour's data ends, whatever happens below. See WritePayload for why
			 * the block is framed at all; in short, FishNet packs every NetworkBehaviour's spawn
			 * payload into one buffer with no per-behaviour framing, so a reader that stops early
			 * leaves every behaviour after it reading from the wrong offset. On an NPC prefab this
			 * controller is read before NPC.ReadPayload, which takes the scene-object ID a client
			 * later names when it asks to loot the corpse — so an abort here used to register that
			 * corpse under a garbage ID and quietly make it unlootable. */
			uint declaredLength = reader.ReadUInt32Unpacked();
			int remainingBytes = reader.Remaining;
			if (declaredLength > (uint)remainingBytes)
			{
				Log.Error("CharacterAttributeController",
					$"ReadPayload: framed length {declaredLength} exceeds the {remainingBytes} bytes remaining in the " +
					"spawn payload. The stream cannot be resynchronised; discarding the remainder.");
				reader.Position += remainingBytes;
				payloadResourceCurrentValues.Clear();
				return;
			}
			int attributeBlockLength = (int)declaredLength;
			int attributeBlockEnd = reader.Position + attributeBlockLength;

			/* Which shape follows. Only an OBSERVER's payload carries external modifiers — see
			 * WritePayload for why sending them to the owner was a double-apply by construction. */
			if (attributeBlockLength < 1)
			{
				Log.Error("CharacterAttributeController",
					$"ReadPayload: framed block of {attributeBlockLength} bytes cannot contain the shape " +
					"flag. Skipping this behaviour's payload.");
				reader.Position = attributeBlockEnd;
				payloadResourceCurrentValues.Clear();
				return;
			}
			byte shape = reader.ReadUInt8Unpacked();
			bool ownerShape = (shape & ATTRIBUTE_PAYLOAD_SHAPE_OWNER) != 0;

			int attributeCount = reader.ReadInt32();
			if (attributeCount < 0)
			{
				Log.Error("CharacterAttributeController", $"ReadPayload: invalid attribute count {attributeCount}. Treating as empty.");
				attributeCount = 0;
			}
			else if (attributeCount > maxPayloadAttributes)
			{
				Log.Error("CharacterAttributeController", $"ReadPayload: attribute count {attributeCount} exceeds limit {maxPayloadAttributes}. Aborting payload read.");
				reader.Position = attributeBlockEnd;
				payloadResourceCurrentValues.Clear();
				return;
			}

			if (attributeCount > 0)
			{
				for (int i = 0; i < attributeCount; ++i)
				{
					int templateID = reader.ReadInt32Unpacked();
					int value = reader.ReadInt32();
					if (ownerShape)
					{
						/* Base only. The owner's external modifier is built by the buff and
						 * equipment restores that follow, and completed by the first reconcile's
						 * authoritative residual — which is the only thing that carries the region,
						 * dungeon-scaling and NPC-bonus contributions no client can reconstruct. */
						SetAttribute(templateID, value);
					}
					else
					{
						SetAttribute(templateID, value, reader.ReadInt32());
					}
				}
			}

			int resourceAttributeCount = reader.ReadInt32();
			if (resourceAttributeCount < 0)
			{
				Log.Error("CharacterAttributeController", $"ReadPayload: invalid resource attribute count {resourceAttributeCount}. Treating as empty.");
				resourceAttributeCount = 0;
			}
			else if (resourceAttributeCount > maxPayloadAttributes)
			{
				Log.Error("CharacterAttributeController", $"ReadPayload: resource attribute count {resourceAttributeCount} exceeds limit {maxPayloadAttributes}. Aborting payload read.");
				reader.Position = attributeBlockEnd;
				payloadResourceCurrentValues.Clear();
				return;
			}

			if (resourceAttributeCount > 0)
			{
				for (int i = 0; i < resourceAttributeCount; ++i)
				{
					int templateID = reader.ReadInt32Unpacked();
					int value = reader.ReadInt32();
					float currentValue = reader.ReadSingle();
					if (ownerShape)
					{
						/* The base now, the current value later. A depletable value is clamped
						 * against a maximum the owner's payload does not yet contain — see
						 * ApplyDeferredResourceValues. */
						SetResourceBaseValue(templateID, value);
						payloadResourceCurrentValues[templateID] = currentValue;
					}
					else
					{
						SetResourceAttribute(templateID, value, currentValue, reader.ReadInt32());
					}
				}
			}

			/* Belt and braces on the success path too. If the two sides ever disagree about the
			 * shape of this block the frame absorbs it here rather than corrupting the behaviour
			 * after this one, and says so once instead of failing invisibly. */
			if (reader.Position != attributeBlockEnd)
			{
				Log.Error("CharacterAttributeController",
					$"ReadPayload consumed {reader.Position - (attributeBlockEnd - attributeBlockLength)} of " +
					$"{attributeBlockLength} framed bytes. Seeking to the end of the block; the attribute " +
					"state read above may be incomplete.");
				reader.Position = attributeBlockEnd;
			}
		}

		/// <summary>
		/// Writes all attribute and resource attribute base values to the network payload for client synchronization.
		/// Attributes are written in ascending Template.ID order for deterministic serialization
		/// across platforms regardless of Dictionary enumeration order.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="writer">The network writer to serialize attribute data into.</param>
		public override void WritePayload(NetworkConnection conn, Writer writer)
		{
			bool ownerShape = PayloadVisibility.IsOwner(this, conn);
			WritePayload(writer, ownerShape);
			if (!ownerShape)
			{
				SeedObservedAttributeBaseline();
				SeedObservedResourceBaseline();
			}
		}

		/// <summary>
		/// Makes the sheet an observer's payload just carried the baseline of the observed-attribute push, when there is none
		/// yet. The payload is the full sheet (values and modifiers) as it stands now, so every observer present at spawn
		/// already holds what the first push would have repeated in full; later observers get a payload of their own, and the
		/// entries the push sends are absolute values, so a diff from this baseline is right for all of them.
		/// </summary>
		private void SeedObservedAttributeBaseline()
		{
			if (!base.IsServerStarted || lastPushedAttributes != null)
			{
				return;
			}
			AttributeReconcileEntry[] current = CreateAttributeSnapshot();
			lastPushedAttributes = current == null || current.Length == 0 ? System.Array.Empty<AttributeReconcileEntry>() : current;
		}

		/// <summary>
		/// <see cref="attributes"/>' keys in ascending order as <see cref="WritePayload(Writer, bool)"/> last found them, kept
		/// across writes and sorted again only when the key set is no longer the one kept (<see cref="KeptSortedValues{T}"/>).
		/// </summary>
		private readonly List<int> payloadAttributeOrder = new List<int>();

		/// <summary><see cref="payloadAttributeOrder"/> for <see cref="resourceAttributes"/>.</summary>
		private readonly List<int> payloadResourceOrder = new List<int>();

		/// <summary>Scratch for <see cref="WritePayload(Writer, bool)"/>, which only a spawn runs: main thread. Emptied after each write.</summary>
		private static readonly List<CharacterAttribute> payloadAttributeScratch = new List<CharacterAttribute>(64);

		/// <summary>Scratch for <see cref="WritePayload(Writer, bool)"/>, as <see cref="payloadAttributeScratch"/>.</summary>
		private static readonly List<CharacterResourceAttribute> payloadResourceScratch = new List<CharacterResourceAttribute>(16);

		/// <summary>
		/// <paramref name="map"/>'s values in ascending key order, in <paramref name="values"/> (cleared first), with the keys in
		/// that order kept in <paramref name="order"/> between calls. The kept order is trusted only after it is proved to be
		/// the map's key set now: as many keys as the map holds, and every one of them still in it (the lookups that fetch the
		/// values are the proof, so it costs nothing extra). Otherwise the keys are sorted again (<see cref="SortedKeys{T}"/>).
		/// </summary>
		/// <remarks>
		/// Exact whoever changes the map: the dictionaries are handed out, and a change made through them raises no count
		/// here. Every spawn written to every observer sorted the sheet afresh; the set seldom changes.
		/// </remarks>
		internal static void KeptSortedValues<T>(Dictionary<int, T> map, List<int> order, List<T> values)
		{
			values.Clear();
			if (order.Count == map.Count)
			{
				bool same = true;
				for (int i = 0; i < order.Count; i++)
				{
					if (!map.TryGetValue(order[i], out T value))
					{
						same = false;
						break;
					}
					values.Add(value);
				}
				if (same)
				{
					// As many keys as the map's and each in it: the same set, so the same ascending order.
					return;
				}
				values.Clear();
			}
			SortedKeys(map, order);
			for (int i = 0; i < order.Count; i++)
			{
				values.Add(map[order[i]]);
			}
		}

		/// <summary>
		/// <paramref name="map"/>'s keys in ascending order, in <paramref name="into"/> (cleared first). Insertion sort in place:
		/// a sheet is dozens of entries, and the runtime's <see cref="List{T}.Sort()"/> allocates on every call.
		/// </summary>
		internal static List<int> SortedKeys<T>(Dictionary<int, T> map, List<int> into)
		{
			into.Clear();
			foreach (int key in map.Keys)
			{
				int i = into.Count;
				into.Add(key);
				while (i > 0 && into[i - 1] > key)
				{
					into[i] = into[i - 1];
					i--;
				}
				into[i] = key;
			}
			return into;
		}

		/// <summary>
		/// Writes the attribute payload in one of two shapes.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The external modifier goes to observers only, and that asymmetry is the whole point.</b>
		/// It is the server's TOTAL — it already contains every buff and every equipped item, because
		/// the server computed it by applying them.
		/// </para>
		/// <para>
		/// An OBSERVER applies none of those components and cannot: <c>BuffController.ReadPayload</c>
		/// tracks a buff without applying it (<c>SimulatesBuffEffects</c>), and an observer's items
		/// carry no id, so <c>ItemGenerator.TryResolveLedgerSource</c> declines. The total is
		/// therefore the only thing that can be right for it, and it is right immediately, with
		/// nothing to double.
		/// </para>
		/// <para>
		/// The OWNER runs both of those restores for real, so sending it the total as well was a
		/// double-apply by construction — the payload total and each component are different
		/// contributors as far as the ledger is concerned, and both were live. Every buffed or
		/// equipped attribute read DOUBLED from this behaviour's <see cref="ReadPayload"/> until a
		/// repair pass re-installed the total on top of the components in <see cref="OnStartNetwork"/>.
		/// That repair worked, but it left a standing constraint that nothing enforced: any hook
		/// added to the buff or equipment restores had to WRITE and never READ a derived attribute,
		/// or it captured the doubled number. Not sending the total removes the double rather than
		/// undoing it, and the constraint goes with it.
		/// </para>
		/// <para>
		/// What the owner loses is the region, dungeon-scaling and NPC-bonus contributions, which are
		/// server-only (<c>RegionActionGate.ShouldExecuteGameplay</c>) and which no client
		/// reconstructs. Those arrive on its first reconcile as the
		/// <see cref="ModifierSourceKind.Authoritative"/> residual, which the owner receives every
		/// tick and an observer never receives at all — which is the same split, from the other end.
		/// </para>
		/// <para>
		/// Split out from the override so both shapes can be produced without a live connection.
		/// </para>
		/// </remarks>
		/// <param name="writer">Writer to append to.</param>
		/// <param name="ownerShape">True to write the owner-shaped block.</param>
		internal void WritePayload(Writer writer, bool ownerShape)
		{
			/* Everything below is framed by a byte count.
			 *
			 * FishNet packs every NetworkBehaviour's payload into one buffer with no per-behaviour
			 * framing — ManagedObjects.WritePayload walks the whole list into a single writer, and
			 * the reader walks it back the same way. A reader that stops early therefore does not
			 * merely lose its own state: every behaviour after it in NetworkBehaviours reads from
			 * the wrong offset.
			 *
			 * ReadPayload has two defensive aborts for counts that cannot be trusted, and no way
			 * to drain past them — the sizes it would need to skip are themselves derived from the
			 * count it just rejected. The length recorded here is what lets it resynchronise
			 * instead: seek to the end of this block and hand a valid stream to whoever reads
			 * next. See ATTRIBUTE_PAYLOAD_LENGTH_BYTES. */
			writer.Skip(ATTRIBUTE_PAYLOAD_LENGTH_BYTES);
			int attributeBlockStart = writer.Position;

			writer.WriteUInt8Unpacked(ownerShape ? ATTRIBUTE_PAYLOAD_SHAPE_OWNER : (byte)0);

			/* The whole attribute sheet, to every receiver.
			 *
			 * Every attribute travels to every receiver; only the MODIFIER is shaped. Trimming the
			 * set itself is not an option — a resource's maximum is a formula over these attributes,
			 * so a peer missing one cannot recompute anything.
			 *
			 * An observer needs the modifier because it reconstructs nothing: sending base values
			 * alone was the old bug, and a character standing still in +max-health gear showed its
			 * UNBUFFED maximum to every new observer. With state forwarding off there is no
			 * CharacterReconcileData.Attributes to correct that, so the payload seeds the set and
			 * CharacterAttributesBroadcast keeps it current.
			 *
			 * The owner needs the opposite: it applies those components itself, so a modifier here
			 * would be counted twice. See the remarks above.
			 */
			/* Ascending template id for a deterministic wire order. This runs for every spawn written to every observer
			 * (ServerObjects.RebuildObservers), not once: the order is kept between writes and sorted again only when the
			 * key set changed (KeptSortedValues), and nothing is allocated. Main thread only. */
			List<CharacterAttribute> sortedAttributes = payloadAttributeScratch;
			KeptSortedValues(attributes, payloadAttributeOrder, sortedAttributes);

			writer.WriteInt32(sortedAttributes.Count);
			for (int i = 0; i < sortedAttributes.Count; i++)
			{
				CharacterAttribute attribute = sortedAttributes[i];
				/* Unpacked. Template ids are a deterministic 32-bit hash
				 * (CachedScriptableObject.AddToCache), so they span the whole range and the
				 * signed-packed form spends FIVE bytes on one — a byte per attribute, and an
				 * authored sheet runs to dozens. AttributeReconcileEntry.WriteTo already writes
				 * this id unpacked; only the spawn path had been missed. The VALUES stay packed:
				 * those are small. See ObservedBuffEntry. */
				writer.WriteInt32Unpacked(attribute.Template.ID);
				writer.WriteInt32(attribute.Value);
				if (!ownerShape)
				{
					writer.WriteInt32(attribute.ExternalModifier);
				}
			}

			// Emptied now: the scratch holds no character's sheet past the write.
			sortedAttributes.Clear();

			List<CharacterResourceAttribute> sortedResources = payloadResourceScratch;
			KeptSortedValues(resourceAttributes, payloadResourceOrder, sortedResources);

			writer.WriteInt32(sortedResources.Count);
			for (int i = 0; i < sortedResources.Count; i++)
			{
				CharacterResourceAttribute resourceAttribute = sortedResources[i];
				// Unpacked for the same reason as the attribute block above.
				writer.WriteInt32Unpacked(resourceAttribute.Template.ID);
				writer.WriteInt32(resourceAttribute.Value);
				writer.WriteSingle(resourceAttribute.CurrentValue);
				if (!ownerShape)
				{
					writer.WriteInt32(resourceAttribute.ExternalModifier);
				}
			}
			sortedResources.Clear();

			writer.InsertUInt32Unpacked((uint)(writer.Position - attributeBlockStart),
				attributeBlockStart - ATTRIBUTE_PAYLOAD_LENGTH_BYTES);
		}

		/// <summary>
		/// Resets the state of all resource attributes by restoring their current values to their final values.
		/// </summary>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			payloadResourceCurrentValues.Clear();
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
			/* The field mask's baseline and the maxima repeat counter. The mask says "this field is
			 * unchanged since the last message", so a baseline belonging to the previous occupant
			 * would omit a field that genuinely differs. Reset above makes the next push a first
			 * push, which sends every field — these keep that true rather than assumed. */
			lastSentObservedResources = default;
			hasSentObservedResources = false;
			observedResourceMaximaResends = 0;
			// The observers it was in sync with knew the previous occupant.
			resourceSyncedObservers.Clear();
			resourceStaleObservers.Clear();
			nextResourceInterestScanTick = 0u;
			StopRecordingResourceInterest();
			resourceScansSinceWalk = 0;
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
		/// <b>Safe only because of when this runs.</b> <c>ResetState</c> is reached from
		/// <c>DefaultObjectPool.StoreObject</c>, i.e. as the object goes INTO the pool — the sole
		/// caller of <c>NetworkObject.ResetState</c> in FishNet. The next occupant's real values
		/// arrive afterwards and absolutely: a client reads base and modifier for every attribute in
		/// <see cref="ReadPayload"/>, and the server re-runs its own scaling at spawn. Calling this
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
		/// Sets a resource attribute's base value alone, leaving its current value untouched.
		/// </summary>
		/// <remarks>
		/// For the owner-shaped spawn payload, whose maximum is not complete until the buff and
		/// equipment restores have run — see <see cref="ApplyDeferredResourceValues"/>, which
		/// applies the current value once it is.
		/// </remarks>
		/// <param name="id">The template ID of the resource attribute.</param>
		/// <param name="value">The new base value.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void SetResourceBaseValue(int id, int value)
		{
			if (resourceAttributes.TryGetValue(id, out CharacterResourceAttribute attribute))
			{
				attribute.SetValue(value);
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
		/// Initializes the tick-based regen interval. Attribute state replication is handled
		/// entirely through the unified reconcile pipeline — there is no per-tick flush subscription.
		/// </summary>
		public override void OnStartNetwork()
		{
			base.OnStartNetwork();

			/* The owner's resource current values, now that the buff and equipment restores have
			 * completed the maximum they are clamped against. See ApplyDeferredResourceValues. */
			ApplyDeferredResourceValues();

			// A graph ended by a rewiring since the last build is built again (allocates; only after a rewiring).
			if (attributeGraphStale)
			{
				RebuildAttributeGraph();
			}

			// Compute the integer regen interval so both client and server agree on
			// exactly which ticks produce a regen pulse. Recomputed on demand by
			// EnsureRegenIntervalCurrent() if TickDelta changes at runtime.
			EnsureRegenIntervalCurrent();

			/* Register the shared resource handler the first time any character starts on this
			 * client. It is never unregistered: ClientManager does not clear broadcast handlers when
			 * a client stops, so a matching unregister would have to be reference counted across
			 * every character in the scene to avoid the first one to despawn silently switching off
			 * health bars for all the rest. The handler resolves its target through the spawned
			 * map, so it is inert while nothing is spawned. */
			if (base.IsClientStarted)
			{
				RegisterResourcesBroadcast(base.NetworkManager);
			}
		}

		/// <summary>
		/// Recomputes <see cref="regenTickInterval"/> if the active TimeManager's
		/// TickDelta has changed since the last computation. Called at start and at
		/// the top of every replicate so a runtime tick-rate change cannot strand
		/// the regen interval at a stale value (#3 — TickDelta-change resilience).
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void EnsureRegenIntervalCurrent()
		{
			if (base.TimeManager == null)
			{
				return;
			}
			EnsureRegenIntervalCurrent(base.TimeManager.TickDelta);
		}

		/// <summary>
		/// <see cref="EnsureRegenIntervalCurrent()"/> with the tick length already read: the replicate reads its TimeManager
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
		/// whenever <see cref="FishNet.Managing.Timing.TimeManager.TickDelta"/> changes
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
		/// the regeneration schedule. FishNet runs the replicate body every tick whether or not input
		/// is queued, and before the owner's first input arrives it stamps those ticks with an
		/// <em>estimate</em> of where the owner's clock is. An estimate is the wrong thing to anchor a
		/// high-water mark on: it sits ahead of the real ticks that follow, and if it is ever taken
		/// from the wrong clock — as FishNet 4.6 did from the server-wide <c>LastPacketTick</c>, before
		/// 4.7 seeded it from the owner's own connection (<c>ReplicateDefaultData</c>) — it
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
		/// Used by FishNet's Replicate/Reconcile prediction system.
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
		/// The observer broadcast is whole-unit values only; it deliberately carries no regen tick.
		/// See the call site for why applying a zeroed schedule would be wrong.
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
		/// Applies the fields of an observer resource push that the message actually carried.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <see cref="CharacterResourcesBroadcast.Mask"/> names which of the six values are present;
		/// a field whose bit is clear is absent from the wire and arrives as zero, so applying it
		/// unconditionally would empty a bar or — worse, for a maximum — stamp the resource's final
		/// value to zero and collapse every bar drawn against it. Everything omitted is left exactly
		/// as this client holds it, which is what the sender's omission means.
		/// </para>
		/// <para>
		/// The maxima travel only when they changed, and a new observer never depends on this stream
		/// for them: the spawn payload (<c>WritePayload</c>) sends every resource attribute's value
		/// and current value to every non-owner from live state at the moment the observer is added,
		/// so it is by construction at least as fresh as the last push.
		/// </para>
		/// </remarks>
		/// <param name="msg">The message as received, masked.</param>
		public void ApplyObservedResourceFields(in CharacterResourcesBroadcast msg)
		{
			BeginPropagation();
			ApplyObservedResourceField(HealthResourceTemplateID, msg.Mask,
				CharacterResourcesMask.Health, msg.Health, CharacterResourcesMask.MaxHealth, msg.MaxHealth);
			ApplyObservedResourceField(ManaResourceTemplateID, msg.Mask,
				CharacterResourcesMask.Mana, msg.Mana, CharacterResourcesMask.MaxMana, msg.MaxMana);
			ApplyObservedResourceField(StaminaResourceTemplateID, msg.Mask,
				CharacterResourcesMask.Stamina, msg.Stamina, CharacterResourcesMask.MaxStamina, msg.MaxStamina);
			EndPropagation();
		}

		/// <summary>
		/// Moves an observed character's health by the amount a combat report just named.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The same fact used to arrive twice and one copy was thrown away.</b> A hit produces a
		/// <c>CombatEventBroadcast</c> to every observer carrying the exact post-mitigation health
		/// delta, and then, independently, a <see cref="CharacterResourcesBroadcast"/> carrying the
		/// resulting absolute. The first drove a floating number and nothing else; the bar waited for
		/// the second, which is up to a whole push interval behind. The reported amount IS the health
		/// delta — <c>CharacterDamageController.Damage</c> reports the number it passed to
		/// <c>ResourceInstance.Consume</c> — so an observer holding health and its maximum can move
		/// the bar the moment the report lands.
		/// </para>
		/// <para>
		/// <b>The resource push stays authoritative and this cannot fight it.</b> The push carries an
		/// ABSOLUTE value, so applying it after any number of deltas overwrites rather than compounds:
		/// the two can disagree for at most one push interval and the push always wins. That is what
		/// makes this safe against a duplicated or double-counted report, which would otherwise be
		/// unrecoverable on an unreliable channel.
		/// </para>
		/// <para>
		/// Clamped to the maximum this client holds, because a heal clamps server-side to the same
		/// number, and to zero, because health cannot go below it. Never called for the owner — its
		/// own reconcile is authoritative and arrives every tick.
		/// </para>
		/// </remarks>
		/// <param name="amount">The amount reported, never negative.</param>
		/// <param name="restoresHealth">True for a heal; false for damage.</param>
		/// <summary>
		/// How many times the server has sent this character's health to this client (a resource push). A predicted hit
		/// that is later given up is only undone if this has not moved since: once it has, the bar is the server's.
		/// </summary>
		public int ObservedHealthPushCount { get; private set; }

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
		/// Writes whichever of one resource's current value and maximum the mask names.
		/// </summary>
		/// <remarks>
		/// The maximum is installed with <see cref="CharacterAttribute.SetFinalDerivingModifier"/>
		/// and propagated to parents for exactly the reasons
		/// <see cref="ApplyIndividualResourceState"/> documents — this is that method with each half
		/// made optional. Silently skips a resource this entity does not have.
		/// Callers must bracket calls with <see cref="BeginPropagation"/>/<see cref="EndPropagation"/>.
		/// </remarks>
		private void ApplyObservedResourceField(int templateID, byte mask, byte currentBit, int currentValue, byte maxBit, int maxValue)
		{
			if (templateID == 0) return;

			bool hasCurrent = (mask & currentBit) != 0;
			bool hasMax = (mask & maxBit) != 0;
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
		/// Captures the current resource state as a snapshot for FishNet's Replicate/Reconcile
		/// prediction system. Each resource is sampled independently; a template ID of 0 means
		/// the resource is not present on this entity and its fields remain at the default (0),
		/// which is harmless for the delta serializer.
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
		/// <param name="channel">Transport channel.</param>
		public void OnReplicate(ref CharacterReplicateData input, ReplicateState state, Channel channel)
		{
			// A reference check: the TimeManager whose tick runs this cannot be destroyed under it, and the engine's
			// destroyed-object check (made twice here before) cost a call per character per tick.
			FishNet.Managing.Timing.TimeManager timeManager = base.TimeManager;
			if (timeManager is null)
			{
				hasBatchedCall = false;
				return;
			}

			// Pick up any runtime TickDelta change before processing this tick so
			// client and server cannot diverge after a tick-rate swap.
			EnsureRegenIntervalCurrent(timeManager.TickDelta);

			StepReplicate(input.GetTick(), state, timeManager.Tick);
		}

		/// <summary>
		/// The body of <see cref="OnReplicate"/> after the TimeManager is read: regeneration, breath, and on a dedicated server's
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
		/// <param name="state">The replicate state FishNet invoked the body with.</param>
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
		/// The body of <see cref="OnReplicate"/> after the TimeManager checks, so the tick
		/// acceptance rule and the replay suppression can be driven without a live network.
		/// </summary>
		/// <param name="tick">The replicate's tick.</param>
		/// <param name="state">The replicate state FishNet invoked the body with.</param>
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
			if (base.IsServerStarted || !base.IsOwner)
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

		/// <summary>
		/// Writes the full reconcile snapshot for this tick: resource state plus
		/// the sorted-by-template-ID non-resource attribute snapshot.
		/// </summary>
		/// <param name="reconcileData">Mutable unified reconcile payload.</param>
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
		/// Change gate, rate limit and loss-repair schedule for the observer push.
		/// </summary>
		/// <remarks>
		/// Holds the last state actually sent, the earliest tick the next push may occur on, and
		/// the pending confirmation that repeats the final value of a burst so a dropped unreliable
		/// packet cannot leave observers permanently stale. Kept as one struct so the whole decision
		/// is unit-testable without a live character — see ObservedResourcePushScheduler.
		/// </remarks>
		private ObservedResourcePushScheduler resourcePushScheduler;

		/// <summary>
		/// The last resource message sent for this character, as the field mask's baseline.
		/// </summary>
		/// <remarks>
		/// The MESSAGE, not the float state, so the mask is computed against exactly the whole-unit
		/// numbers the observers are holding. Comparing against the float state instead would set a
		/// bit for a sub-unit difference that rounds to the same wire value, which is both a wasted
		/// field and a lie about what changed.
		/// </remarks>
		private CharacterResourcesBroadcast lastSentObservedResources;

		/// <summary>False until the first resource push, when every field is sent.</summary>
		private bool hasSentObservedResources;

		/// <summary>
		/// Pushes still owing a repeat of the three maxima after one of them changed.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A maximum is the field a packet loss strands for longest: it changes on an equip, a buff
		/// or a level and then not again for minutes, so an omitted-because-unchanged maximum whose
		/// baseline packet was lost leaves the bar drawn against the wrong denominator until the
		/// next confirmation. The push that CHANGES a maximum therefore goes reliable, and the next
		/// few pushes repeat it unreliably — which also closes the one reorder the sequence window
		/// cannot: a reliable packet being retransmitted while an unreliable one with a higher
		/// sequence overtakes it, so the retransmission arrives and is correctly discarded as stale.
		/// </para>
		/// <para>
		/// Costs nothing in the steady state, because in the steady state it is zero.
		/// </para>
		/// </remarks>
		private int observedResourceMaximaResends;

		/// <summary>
		/// How many pushes after a maximum changes repeat it. Three at 5&#160;Hz is about 0.6&#160;s.
		/// </summary>
		private const int ObservedResourceMaximaResendPushes = 3;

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
		/// False before any push has arrived: the health then came from the spawn payload, and the report is all this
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
		/// The resource stream is unreliable, and unreliable means unordered: two pushes sent a few
		/// ticks apart can arrive the other way round, and without this the receiver applied
		/// whichever landed last. Reorders are likeliest exactly when pushes are most frequent —
		/// mid-fight — so the symptom was a health bar that jumped back up after a hit, and at the
		/// end of a fight a corpse still showing health.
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
		/// A copy rather than a reference to the cached snapshot: <see cref="CreateAttributeSnapshot"/>
		/// hands out the same array while nothing has changed, so holding that reference would make
		/// the diff compare the array against itself and never report anything.
		/// </remarks>
		private AttributeReconcileEntry[] lastPushedAttributes;

		/// <summary>Scratch list of changed entries, one per thread.</summary>
		private sealed class AttributePushScratch
		{
			public readonly List<AttributeReconcileEntry> Changed = new List<AttributeReconcileEntry>();
		}

		/// <summary>
		/// Sends this character's resources to observers, rate limited and change gated.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why this exists.</b> Observers learn a peer's health only from the reconcile stream,
		/// and that stream is relayed to them only while state forwarding is on. With forwarding
		/// disabled — which is what makes 100-200 players affordable — a peer's
		/// <see cref="CharacterAttributeController"/> would never be updated on anyone else's
		/// client, and <c>UITKTarget</c> reads exactly that to draw a target's health bar. Enemy
		/// health would freeze at whatever it held when the character spawned.
		/// </para>
		/// <para>
		/// Deliberately the same shape as <c>BuffController.PushObservedBuffs</c>: pushed from
		/// <see cref="OnCreateReconcile"/>, which runs once per tick, server only, and outside the
		/// <c>[Replicate]</c> method — so the RPC can never be dispatched from inside a replay of a
		/// past tick.
		/// </para>
		/// </remarks>
		/// <summary>
		/// Sends attributes that changed since the last push to this character's observers.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is the replacement for what <c>CharacterReconcileData.Attributes</c> used to deliver
		/// while state forwarding was enabled. It runs once per tick from
		/// <see cref="OnCreateReconcile"/> — server only, and outside the <c>[Replicate]</c> method,
		/// so it can never be dispatched from inside a replay of a past tick — but it only puts
		/// anything on the wire when an attribute actually moved.
		/// </para>
		/// <para>
		/// The common case costs nothing at all: <see cref="CreateAttributeSnapshot"/> returns the
		/// same array reference while the sheet is unchanged, so the reference test below exits
		/// before any comparison work is done.
		/// </para>
		/// <para>
		/// The first observer payload seeds the baseline (<see cref="SeedObservedAttributeBaseline"/>): it carried the
		/// full sheet, so a full first push only repeated it (181 bytes per character per observer, measured). A full set is
		/// still sent when there is no baseline (nobody observed the spawn) or the sheet's shape changed.
		/// </para>
		/// </remarks>
		private void MaybePushObservedAttributes()
		{
			if (!base.IsServerStarted)
			{
				return;
			}

			/* Forwarded objects already deliver this. Their observers receive the whole reconcile,
			 * Attributes array included, so broadcasting the same values again is pure duplication.
			 * See ObserverSyncMode. */
			if (!ObserverSyncMode.ShouldBroadcastToObservers(base.NetworkObject))
			{
				return;
			}

			AttributeReconcileEntry[] current = CreateAttributeSnapshot();

			// Nothing has changed since the last push, and usually since many pushes ago.
			if (ReferenceEquals(current, lastPushedAttributes))
			{
				return;
			}

			int currentCount = current?.Length ?? 0;
			int lastCount = lastPushedAttributes?.Length ?? 0;

			/* A full send when there is no comparable baseline: the first push, or a sheet whose
			 * shape changed. The entries are ordered by template id and the set is fixed at spawn,
			 * so a differing length means the character was rebuilt, not that one attribute moved. */
			bool fullSet = lastPushedAttributes == null || lastCount != currentCount;

			List<AttributeReconcileEntry> changed = CopyScratch<AttributePushScratch>.Value.Changed;
			changed.Clear();
			if (fullSet)
			{
				for (int i = 0; i < currentCount; ++i)
				{
					changed.Add(current[i]);
				}
			}
			else
			{
				for (int i = 0; i < currentCount; ++i)
				{
					if (!current[i].Equals(lastPushedAttributes[i]))
					{
						changed.Add(current[i]);
					}
				}
			}

			/* The snapshot was rebuilt but every value landed where it already was — a modifier
			 * added and removed inside one tick, most often. Adopt the new array as the baseline so
			 * the reference test above starts exiting early again, and send nothing. */
			if (changed.Count > 0)
			{
				ObserverBroadcastScope.BroadcastToObserversExceptOwner(base.NetworkObject, new CharacterAttributesBroadcast()
				{
					CharacterObjectID = base.NetworkObject != null ? base.NetworkObject.ObjectId : 0,
					IsFullSet = fullSet,
					Attributes = changed.ToArray(),
				}, Channel.Reliable);
			}

			/* Aliased, not copied. CreateAttributeSnapshot allocates a FRESH array on every rebuild
			 * and hands back the cached one until the sheet dirties, so the reference test at the
			 * top of this method is a true "nothing changed" — but only if this baseline IS that
			 * cached instance. It used to be a copy, taken on the belief that the snapshot was
			 * rebuilt in place, and a copy can never be reference-equal to anything: the fast path
			 * was dead, and every character paid a full element-wise diff and an Array.Copy per
			 * tick to discover it had nothing to send. */
			lastPushedAttributes = currentCount == 0 ? System.Array.Empty<AttributeReconcileEntry>() : current;

			changed.Clear();
		}

		private void MaybePushObservedResources()
		{
			// By reference: a character never outlives its server's clock, and every moving character asks.
			FishNet.Managing.Timing.TimeManager timeManager = base.TimeManager;
			if (!base.IsServerStarted || timeManager is null)
			{
				return;
			}

			// Forwarded objects carry ResourceState in every reconcile; see ObserverSyncMode.
			if (!ObserverSyncMode.ShouldBroadcastToObservers(base.NetworkObject))
			{
				if (resourceInterestRecording)
				{
					CopyOutbox.Post(stopRecordingResourceInterest, this);
				}
				return;
			}

			uint tick = timeManager.LocalTick;
			EnsureObservedResourceTicksCurrent(timeManager.TickDelta);
			ScanResourceInterest(tick);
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

			/* Change gate plus one delayed confirmation.
			 *
			 * These go out unreliably, and the gate compares against what the SERVER last sent
			 * rather than against what any particular observer received. A dropped packet was
			 * therefore unrecoverable: the state never differs again, so nothing is ever re-sent and
			 * that observer keeps the stale value indefinitely. The killing blow is the worst case,
			 * because a character at zero health does not regenerate and so never dirties the gate
			 * again — observers would keep drawing a corpse as alive.
			 *
			 * The scheduler answers Confirm once, shortly after a burst of changes stops, repeating
			 * the final value. That is two packets instead of one for a burst that ends, and still
			 * nothing at all for a character whose resources are not moving. */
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
			 * CLIENT's unsynchronised counter — comparing it against TimeManager.LocalTick is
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

			/* The settling repeat goes RELIABLE; the stream of changes stays unreliable.
			 *
			 * The unreliable stream is self-correcting while a value keeps moving — the next push
			 * is a handful of ticks behind and supersedes whatever was lost. The confirmation is
			 * the one send with nothing behind it: it exists precisely because the value has
			 * STOPPED changing, so losing it strands every observer on the last packet that did
			 * arrive until the character is next touched. At the end of a fight that value is
			 * whatever the victim had before the killing blow, and a corpse standing at half
			 * health is what a double loss looked like — permanently, because the scheduler had
			 * already cleared the pending confirmation. One reliable packet per burst is a price
			 * worth paying for the packet that ends it.
			 *
			 * "A burst that stops" is what regeneration made untrue. It pulses once a second against
			 * a fifteen-tick confirmation delay, so every character below full on any resource sat in
			 * a permanent two-message steady state: an unreliable push on the pulse and a reliable
			 * confirmation halfway to the next one, repairing a value that was already scheduled to
			 * be replaced. The confirmation is now DEFERRED behind a pending pulse rather than
			 * cancelled by it — see ObservedResourcePushScheduler.ResolveConfirmTick for why
			 * cancelling on a forecast is not safe. */
			BroadcastObservedResources(resourcePushScheduler.LastPushed,
				decision == ObservedResourcePushScheduler.Decision.Confirm);
		}

		/// <summary>
		/// Sends the current resources to this character's observers.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Scoped to <c>NetworkObject.Observers</c>, so it reaches exactly the clients that can see
		/// this character and no one else — the interest management already in place therefore
		/// bounds this traffic for free.
		/// </para>
		/// <para>
		/// Every send takes the next sequence number, the confirmation included. A confirmation
		/// that repeated the last push's number would be discarded by the receiver's own staleness
		/// test as a duplicate, which is the opposite of what it is for.
		/// </para>
		/// </remarks>
		/// <param name="state">The resource values to send.</param>
		/// <param name="isConfirm">True for the settling confirmation, which has no repeat behind it.</param>
		private void BroadcastObservedResources(CharacterAttributeResourceState state, bool isConfirm)
		{
			if (base.NetworkManager == null || base.NetworkObject == null)
			{
				return;
			}

			unchecked
			{
				++observedResourceSequence;
			}

			CharacterResourcesBroadcast message = ObservedResourcesMessage(state, observedResourceSequence, base.NetworkObject.ObjectId);

			/* Which fields actually differ from what the observers were last GIVEN. The comparison is
			 * against the previous MESSAGE, so it is against exactly the whole-unit numbers a
			 * receiver is holding and an omitted field can never drift. */
			byte changed = hasSentObservedResources
				? CharacterResourcesMask.ChangedFields(lastSentObservedResources, message)
				: CharacterResourcesMask.All;

			bool maximumChanged = !hasSentObservedResources || CharacterResourcesMask.IncludesMaximum(changed);
			if (maximumChanged)
			{
				/* All three maxima together, and again on the next few pushes.
				 *
				 * A maximum is the field a loss strands for longest — it moves on an equip, a buff or
				 * a level and then not again for minutes — so unlike a current value it has no
				 * successor a few ticks behind to repair it. The push that changes one therefore goes
				 * RELIABLE (below), and the following pushes repeat it unreliably. The repeats are
				 * not belt and braces: they close the one reorder the sequence window cannot, which
				 * is a reliable packet being retransmitted after loss while an unreliable push with a
				 * higher sequence overtakes it — the retransmission then arrives and is correctly
				 * discarded as stale, and without a repeat the maximum would be missed until the next
				 * confirmation. */
				changed |= CharacterResourcesMask.Maxima;
				observedResourceMaximaResends = ObservedResourceMaximaResendPushes;
			}
			else if (observedResourceMaximaResends > 0)
			{
				changed |= CharacterResourcesMask.Maxima;
				--observedResourceMaximaResends;
			}

			/* A confirmation is self-sufficient by definition: it exists to repair an unknown loss,
			 * so it can assume nothing about what the receiver holds and sends every field. It is
			 * also reliable and has nothing behind it, so nothing can overtake it — which makes it
			 * the point at which the maxima repeat has certainly landed. */
			if (isConfirm)
			{
				changed = CharacterResourcesMask.All;
				observedResourceMaximaResends = 0;
			}

			message.Mask = changed;

			/* Nothing moved and this is not a confirmation. The scheduler's change gate is coarser
			 * than the field mask — a mana bucket crossing that rounds to the same whole unit is a
			 * real example — so an empty mask is reachable, and a message that names no fields is a
			 * header for nothing. */
			if (message.Mask == 0)
			{
				return;
			}

			bool reliable = isConfirm || maximumChanged;

			/* Observers only. The owner holds these values authoritatively through the reconcile,
			 * at full precision and every tick, and its client discarded this message on arrival. */
			PostResourceWork(new ResourceWork { Of = this, Message = message, Reliable = reliable });

			/* The baseline is the message as SENT, including fields the mask left out — those were
			 * left out precisely because they equal what the receiver already holds, so recording
			 * them keeps the next comparison honest without a second copy of the omission rule. */
			lastSentObservedResources = message;
			hasSentObservedResources = true;
		}

		/// <summary>
		/// Observers kept current on this character's resources: each has had every push since a full one. An observer
		/// that loses interest (ObserverStreamingRegistry.WantsLiveResources) leaves the set and is sent nothing; one that
		/// gains it gets a full, reliable message first, so an omitted field never means "unchanged" to a receiver that
		/// missed the change.
		/// </summary>
		private readonly HashSet<NetworkConnection> resourceSyncedObservers = new HashSet<NetworkConnection>();

		/// <summary>
		/// Observers that missed a push because they were not interested at the time, and so may hold old values: the ones
		/// the interest scan exists for. While there are none, a sleeping NPC need not wake for the scan (TicksUntilServerStepDue).
		/// </summary>
		private readonly HashSet<NetworkConnection> resourceStaleObservers = new HashSet<NetworkConnection>();

		/* Scratch of SendObservedResources and the interest scan, which only the main thread runs (PostResourceWork). */
		private static readonly HashSet<NetworkConnection> resourceDeltaRecipients = new HashSet<NetworkConnection>();
		private static readonly HashSet<NetworkConnection> resourceFullRecipients = new HashSet<NetworkConnection>();
		private static readonly List<NetworkConnection> resourceSyncedScratch = new List<NetworkConnection>();

		/// <summary>Seconds between scans for observers that became interested in a character whose resources are not moving.</summary>
		internal const float ResourceInterestScanSeconds = 0.1f;

		/// <summary><see cref="ResourceInterestScanSeconds"/> as whole ticks of <paramref name="tickDelta"/>, at least one.</summary>
		internal static uint ResourceInterestScanTicks(float tickDelta) => TickTime.SecondsToTicksUnsigned(ResourceInterestScanSeconds, tickDelta);

		/// <summary>
		/// The object's <see cref="NetworkObject.ObserverRemovals"/> when the synced and stale sets were last checked against
		/// its observers: unchanged, nobody has stopped observing since, so neither set holds a connection to drop.
		/// </summary>
		private uint resourceObserversPrunedAt;
		private bool resourceObserversPruned;
		private uint nextResourceInterestScanTick;

		/// <summary>
		/// A resource send, or an interest scan, with what it needs of this character as it stood when it was asked for. Both ask
		/// the streaming registry who is interested and both send, so during a <see cref="CopyPass"/> they wait in the copy's
		/// outbox; outside one they run at once.
		/// </summary>
		private struct ResourceWork
		{
			public CharacterAttributeController Of;

			/// <summary>The message to send; for a scan, the last one sent.</summary>
			public CharacterResourcesBroadcast Message;
			public bool Reliable;
			public bool Scan;

			/// <summary>For a scan: whether anything had been sent yet.</summary>
			public bool HasSent;
		}

		private static readonly System.Action<ResourceWork> runResourceWork = RunResourceWork;
		private static readonly System.Action<CharacterAttributeController> stopRecordingResourceInterest = of => of.StopRecordingResourceInterest();

		/// <summary>
		/// Resource work posted and not yet run. Until it has, <see cref="resourceStaleObservers"/> may be about to gain an
		/// observer, so an NPC choosing how long to sleep counts on one (<c>ObserverPushTicksUntilDue</c>).
		/// </summary>
		private int resourceWorkWaiting;

		private static void PostResourceWork(ResourceWork work)
		{
			work.Of.resourceWorkWaiting++;
			CopyOutbox.Post(runResourceWork, work);
		}

		private static void RunResourceWork(ResourceWork work)
		{
			work.Of.resourceWorkWaiting--;
			if (work.Scan)
			{
				work.Of.RunResourceInterestScan(work.HasSent, work.Message);
			}
			else
			{
				work.Of.SendObservedResources(work.Message, work.Reliable);
			}
		}

		/// <summary>Sends a resource message to the interested observers: the message to those in sync, a full one to the rest.</summary>
		private void SendObservedResources(CharacterResourcesBroadcast message, bool reliable)
		{
			NetworkObject nob = base.NetworkObject;
			if (!ObserverStreamingPolicy.ResourceInterest)
			{
				ObserverBroadcastScope.BroadcastToObserversExceptOwner(nob, message, reliable ? Channel.Reliable : Channel.Unreliable);
				return;
			}
			if (nob == null || !nob.IsSpawned || base.NetworkManager == null)
			{
				return;
			}
			resourceDeltaRecipients.Clear();
			resourceFullRecipients.Clear();
			foreach (NetworkConnection connection in nob.Observers)
			{
				if (connection == null || ReferenceEquals(connection, nob.Owner))
				{
					continue;
				}
				if (!ObserverStreamingRegistry.WantsLiveResources(connection, nob.ObjectId))
				{
					resourceSyncedObservers.Remove(connection);
					// It misses this change: the interest scan owes it a full message if it becomes interested.
					resourceStaleObservers.Add(connection);
					continue;
				}
				if (resourceSyncedObservers.Contains(connection))
				{
					resourceDeltaRecipients.Add(connection);
				}
				else
				{
					resourceFullRecipients.Add(connection);
					resourceSyncedObservers.Add(connection);
					resourceStaleObservers.Remove(connection);
				}
			}
			if (resourceDeltaRecipients.Count > 0)
			{
				base.NetworkManager.ServerManager.Broadcast(resourceDeltaRecipients, message, true, reliable ? Channel.Reliable : Channel.Unreliable);
				resourceDeltaRecipients.Clear();
			}
			if (resourceFullRecipients.Count > 0)
			{
				CharacterResourcesBroadcast full = message;
				full.Mask = CharacterResourcesMask.All;
				base.NetworkManager.ServerManager.Broadcast(resourceFullRecipients, full, true, Channel.Reliable);
				resourceFullRecipients.Clear();
			}
		}

		/// <summary>Scans between full walks of the observers (<see cref="ScanResourceInterest"/>): the backstop, about once a second.</summary>
		private const int ResourceInterestScansPerWalk = 10;

		/// <summary>Scans since the last full walk of the observers.</summary>
		private int resourceScansSinceWalk;

		/// <summary>True until a full walk has run since this character started sending, or since its records may be incomplete.</summary>
		private bool resourceWalkNeeded = true;

		/// <summary>The object id this character records resource wants under (ObserverStreamingRegistry.ListenForResourceWants), while <see cref="resourceInterestRecording"/>.</summary>
		private int resourceWantListenID;

		/// <summary>True while new observers and resource wants are being recorded for this character.</summary>
		private bool resourceInterestRecording;

		/// <summary>The registry's <see cref="ObserverStreamingRegistry.ResourceWantGeneration"/> and unranked sequence at the last scan.</summary>
		private uint resourceWantGenerationSeen;
		private uint resourceUnrankedSequenceSeen;

		/// <summary>Observers that may have become interested since the last scan.</summary>
		private static readonly List<NetworkConnection> resourceCandidates = new List<NetworkConnection>();

		/// <summary>
		/// Brings observers that became interested since the last push up to date with the last message sent (every field,
		/// reliable), and forgets those that stopped observing. Runs every <see cref="ResourceInterestScanSeconds"/>, so a
		/// character whose bar is not moving still reaches a viewer that has just targeted it.
		/// </summary>
		/// <remarks>
		/// Looks only at the observers that may have become interested since the last scan, not at every observer: the ones
		/// added to the object (<c>NetworkObject.ObserverAdditions</c>), and the viewers the streaming registry recorded as
		/// newly wanting this character (a ranking that pinned or engaged it, a new target, a blow, a viewer back to
		/// unranked; see ObserverStreamingRegistry.ResourceWants). Every <see cref="ResourceInterestScansPerWalk"/> scans,
		/// and whenever the records may be incomplete, it walks every observer as it used to, so a cause the records miss
		/// costs at most a second.
		/// </remarks>
		private void ScanResourceInterest(uint tick)
		{
			if (!ObserverStreamingPolicy.ResourceInterest)
			{
				if (resourceInterestRecording)
				{
					CopyOutbox.Post(stopRecordingResourceInterest, this);
				}
				return;
			}
			if ((int)(tick - nextResourceInterestScanTick) < 0)
			{
				return;
			}
			nextResourceInterestScanTick = tick + observedResourceTicks.InterestScan;
			// Run at once outside a pass, as posting would (the waiting count it keeps would be back where it was).
			if (ResourceScanQuickOut != ResourceScanQuickOutMode.Off && SceneCopy.Current == null)
			{
				RunResourceInterestScan(hasSentObservedResources, lastSentObservedResources);
				return;
			}
			// The baseline as it stands now: the push that follows on this tick may replace it.
			PostResourceWork(new ResourceWork { Of = this, Message = lastSentObservedResources, HasSent = hasSentObservedResources, Scan = true });
		}

		/// <summary>The scan itself, on the main thread, against the baseline as it stood when the scan came due.</summary>
		/// <param name="hasSent">Whether anything had been sent to observers.</param>
		/// <param name="lastSent">The last message sent to them.</param>
		private void RunResourceInterestScan(bool hasSent, CharacterResourcesBroadcast lastSent)
		{
			NetworkObject nob = base.NetworkObject;
			if (nob == null || !nob.IsSpawned || base.NetworkManager == null)
			{
				return;
			}
			if (ResourceScanQuickOut != ResourceScanQuickOutMode.Off && ResourceScanFindsNothing(nob, hasSent))
			{
				if (ResourceScanQuickOut == ResourceScanQuickOutMode.On)
				{
					// All the scan would have done: count itself towards the next walk.
					resourceScansSinceWalk++;
					return;
				}
				CheckResourceScanQuickOut(nob, hasSent, lastSent);
				return;
			}
			ScanResourceObservers(nob, hasSent, lastSent);
		}

		/// <summary>The scan's work on a spawned object (<see cref="RunResourceInterestScan"/>).</summary>
		private void ScanResourceObservers(NetworkObject nob, bool hasSent, CharacterResourcesBroadcast lastSent)
		{
			bool observersLeft = !resourceObserversPruned || nob.ObserverRemovals != resourceObserversPrunedAt;
			resourceObserversPruned = true;
			resourceObserversPrunedAt = nob.ObserverRemovals;
			if (observersLeft && resourceSyncedObservers.Count > 0)
			{
				resourceSyncedScratch.Clear();
				foreach (NetworkConnection connection in resourceSyncedObservers)
				{
					if (connection == null || !nob.Observers.Contains(connection))
					{
						resourceSyncedScratch.Add(connection);
					}
				}
				for (int i = 0; i < resourceSyncedScratch.Count; ++i)
				{
					resourceSyncedObservers.Remove(resourceSyncedScratch[i]);
				}
				resourceSyncedScratch.Clear();
			}
			if (observersLeft && resourceStaleObservers.Count > 0)
			{
				resourceSyncedScratch.Clear();
				foreach (NetworkConnection connection in resourceStaleObservers)
				{
					if (connection == null || !nob.Observers.Contains(connection))
					{
						resourceSyncedScratch.Add(connection);
					}
				}
				for (int i = 0; i < resourceSyncedScratch.Count; ++i)
				{
					resourceStaleObservers.Remove(resourceSyncedScratch[i]);
				}
				resourceSyncedScratch.Clear();
			}
			// Record from now on what the next scans look at; anything before is the walk's.
			if (!resourceInterestRecording || !nob.LogObserverAdditions || resourceWantListenID != nob.ObjectId)
			{
				StopRecordingResourceInterest();
				nob.LogObserverAdditions = true;
				resourceWantListenID = nob.ObjectId;
				resourceInterestRecording = true;
				ObserverStreamingRegistry.ListenForResourceWants(resourceWantListenID);
			}
			if (!hasSent)
			{
				// Nothing sent yet: every observer holds the spawn payload's values, and the first push sends every field.
				TakeResourceCandidates(nob);
				resourceCandidates.Clear();
				resourceWalkNeeded = true;
				return;
			}
			if (resourceWantGenerationSeen != ObserverStreamingRegistry.ResourceWantGeneration ||
				(int)(ObserverStreamingRegistry.OldestUnrankedSequence - resourceUnrankedSequenceSeen) > 1)
			{
				resourceWalkNeeded = true;   // the registry forgot its records, or dropped unranked viewers this has not seen
			}
			bool walk = resourceWalkNeeded || ++resourceScansSinceWalk >= ResourceInterestScansPerWalk;
			TakeResourceCandidates(nob);
			resourceFullRecipients.Clear();
			if (walk)
			{
				resourceWalkNeeded = false;
				resourceScansSinceWalk = 0;
				resourceCandidates.Clear();
				foreach (NetworkConnection connection in nob.Observers)
				{
					AdmitResourceObserver(nob, connection);
				}
			}
			else
			{
				for (int i = 0; i < resourceCandidates.Count; ++i)
				{
					NetworkConnection connection = resourceCandidates[i];
					if (connection != null && nob.Observers.Contains(connection))
					{
						AdmitResourceObserver(nob, connection);
					}
				}
				resourceCandidates.Clear();
			}
			if (resourceFullRecipients.Count > 0)
			{
				CharacterResourcesBroadcast full = lastSent;
				full.Mask = CharacterResourcesMask.All;
				base.NetworkManager.ServerManager.Broadcast(resourceFullRecipients, full, true, Channel.Reliable);
				resourceFullRecipients.Clear();
			}
		}

		/// <summary>Adds an observer that wants this character's resources and has not had them to this scan's full send.</summary>
		private void AdmitResourceObserver(NetworkObject nob, NetworkConnection connection)
		{
			if (connection == null || ReferenceEquals(connection, nob.Owner) || resourceSyncedObservers.Contains(connection) ||
				!ObserverStreamingRegistry.WantsLiveResources(connection, nob.ObjectId))
			{
				return;
			}
			resourceFullRecipients.Add(connection);
			resourceSyncedObservers.Add(connection);
			resourceStaleObservers.Remove(connection);
		}

		/// <summary>Moves what was recorded since the last scan into <see cref="resourceCandidates"/>, emptying the records.</summary>
		private void TakeResourceCandidates(NetworkObject nob)
		{
			List<NetworkConnection> added = nob.ObserverAdditions;
			// Usually nothing was recorded, and adding an empty list still costs a type check.
			if (added.Count > 0)
			{
				resourceCandidates.AddRange(added);
				added.Clear();
			}
			List<NetworkConnection> wanted = ObserverStreamingRegistry.ResourceWantAdditions(resourceWantListenID);
			if (wanted != null && wanted.Count > 0)
			{
				resourceCandidates.AddRange(wanted);
				wanted.Clear();
			}
			ObserverStreamingRegistry.UnrankedViewersSince(resourceUnrankedSequenceSeen, resourceCandidates);
			resourceUnrankedSequenceSeen = ObserverStreamingRegistry.UnrankedSequence;
			resourceWantGenerationSeen = ObserverStreamingRegistry.ResourceWantGeneration;
			// Both records are empty now: what they hold next is told by their counts (ResourceScanFindsNothing).
			resourceAdditionsSeen = nob.ObserverAdditionsLogged;
			resourceWantsSeen = ObserverStreamingRegistry.ResourceWantsRecorded(resourceWantListenID);
			resourceRecordsSeen = true;
		}

		/// <summary>
		/// Server: the spawn ends (a despawn into the pool, a parked scene object, a destroy). The recording stops here, while
		/// the object still holds the id it listens under, so start and stop always pair on the same id.
		/// </summary>
		/// <remarks>
		/// The registry keeps one listening per object id, and FishNet hands a freed id to the next object spawned. A parked
		/// scene object is despawned without the pool's <see cref="ResetState"/>, so its recording used to outlive its spawn:
		/// it went on listening under the old id, the object given that id next shared the listening, and when the parked
		/// one woke under a new id its first scan stopped the old id, dropping the other object's listening and its records
		/// until that one's walk found its viewers (up to a second).
		/// </remarks>
		public override void OnStopServer()
		{
			base.OnStopServer();
			StopRecordingResourceInterest();
		}

		/// <summary>Stops recording new observers and resource wants for this character; the next scan that records walks first.</summary>
		private void StopRecordingResourceInterest()
		{
			NetworkObject nob = base.NetworkObject;
			if (nob != null)
			{
				nob.LogObserverAdditions = false;
				nob.ObserverAdditions.Clear();
			}
			if (resourceInterestRecording)
			{
				ObserverStreamingRegistry.StopListeningForResourceWants(resourceWantListenID);
				resourceInterestRecording = false;
			}
			resourceWalkNeeded = true;
			resourceRecordsSeen = false;
		}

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

		/// <summary>The resource message for a state, in whole units: the same precision the change gate compares at.</summary>
		private static CharacterResourcesBroadcast ObservedResourcesMessage(in CharacterAttributeResourceState state, ushort sequence, int objectId)
		{
			return new CharacterResourcesBroadcast
			{
				Sequence = sequence,
				CharacterObjectID = objectId,
				Health = Mathf.RoundToInt(state.Health),
				MaxHealth = state.MaxHealth,
				Mana = Mathf.RoundToInt(state.Mana),
				MaxMana = state.MaxMana,
				Stamina = Mathf.RoundToInt(state.Stamina),
				MaxStamina = state.MaxStamina,
			};
		}

		/// <summary>
		/// Makes the resources an observer's payload just carried the observed push's baseline, when nothing has been
		/// pushed yet. Without it the first tick pushed every field and a reliable confirmation repeated them half a second
		/// later: two messages per spawned character per observer, both already in the payload. Later observers get their
		/// own payload, and every push carries absolute values, so the first real change is right for all of them.
		/// </summary>
		private void SeedObservedResourceBaseline()
		{
			if (!base.IsServerStarted || resourcePushScheduler.HasPushed || base.NetworkObject == null ||
				!ObserverSyncMode.ShouldBroadcastToObservers(base.NetworkObject))
			{
				return;
			}
			CharacterAttributeResourceState state = GetObservedResourceState();
			resourcePushScheduler.Adopt(state);
			NoteObservedResourcesMoved();
			lastSentObservedResources = ObservedResourcesMessage(state, observedResourceSequence, base.NetworkObject.ObjectId);
			hasSentObservedResources = true;
			observedResourceMaximaResends = 0;
		}

		/// <summary>True once this client has registered the shared broadcast handler.</summary>
		/// <remarks>
		/// Registered once per client rather than once per character. The obvious alternative —
		/// every character registering its own handler and discarding messages whose id does not
		/// match — makes each broadcast cost one delegate invocation per character in the scene,
		/// so a 200-player scene would run 200 handlers to deliver one health update. Registering
		/// once and resolving the id through the spawned-object map is O(1) instead.
		/// </remarks>
		private static bool resourcesBroadcastRegistered;

		/// <summary>Registers the shared resource handler for this client.</summary>
		internal static void RegisterResourcesBroadcast(FishNet.Managing.NetworkManager networkManager)
		{
			if (resourcesBroadcastRegistered || networkManager == null)
			{
				return;
			}
			networkManager.ClientManager.RegisterBroadcast<CharacterResourcesBroadcast>(OnResourcesBroadcast);
			networkManager.ClientManager.RegisterBroadcast<CharacterAttributesBroadcast>(OnAttributesBroadcast);
			resourcesBroadcastRegistered = true;
		}

		/// <summary>
		/// Applies changed attributes to whichever character the message names.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The owner is skipped: its own reconcile carries the same pair of values every tick and is
		/// authoritative, so applying a second copy could only fight it.
		/// </para>
		/// <para>
		/// Entries are applied by <c>TemplateID</c>, so an attribute this character does not have is
		/// ignored rather than mis-applied, and the order entries arrive in does not matter. The
		/// whole batch is bracketed by one propagation scope so a listener sees the sheet settled
		/// once rather than partway through — a maximum-health formula reading strength halfway
		/// through an equip would otherwise publish a value that never really existed.
		/// </para>
		/// </remarks>
		private static void OnAttributesBroadcast(CharacterAttributesBroadcast msg, Channel channel)
		{
			FishNet.Managing.NetworkManager nm = FishNet.InstanceFinder.NetworkManager;
			if (nm == null || nm.ClientManager == null || nm.IsServerStarted)
			{
				/* Never on the server, which holds the authoritative value this message is a
				 * rounded copy of. Every other observer handler in the project states that refusal
				 * and these two did not, so it is written here for the same reason: a broadcast
				 * handler is registered once per process and must never act on a peer that is
				 * authoritative for the state it carries. */
				return;
			}
			if (!nm.ClientManager.Objects.Spawned.TryGetValue(msg.CharacterObjectID, out FishNet.Object.NetworkObject nob) ||
				nob == null)
			{
				return;
			}
			if (nob.IsOwner)
			{
				return;
			}

			CharacterAttributeController controller = nob.GetComponent<CharacterAttributeController>();
			if (controller == null)
			{
				return;
			}

			controller.ApplyObservedAttributes(msg.Attributes, msg.IsFullSet);
		}

		/// <summary>
		/// Applies a set of authoritative attribute entries by template id.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Both the base value and the external modifier are applied, which is what lets the
		/// receiver arrive at the same <c>FinalValue</c> the server holds. Attributes the message
		/// does not name are left alone: the sheet is fixed when the character spawns, so an
		/// omission means "unchanged", never "removed".
		/// </para>
		/// <para>
		/// That is exactly why <paramref name="isFullSet"/> is a diagnostic here rather than a mode.
		/// It travelled on the wire and no consumer read it, which made the sender's one real use of
		/// it silent: <see cref="MaybePushObservedAttributes"/> sets it when the sheet's LENGTH
		/// changed, meaning the character was rebuilt — and a receiver that merges by id cannot
		/// honour that. It cannot drop the attributes the message leaves out, because absence has
		/// always meant "unchanged". Since nothing removes an attribute at runtime the case does not
		/// arise today, so the flag is checked and reported rather than acted on: if the assumption
		/// ever stops holding, this says so instead of the sheets quietly diverging.
		/// </para>
		/// </remarks>
		/// <param name="entries">Entries to apply. Null or empty is a no-op.</param>
		/// <param name="isFullSet">True when <paramref name="entries"/> states the character's entire sheet.</param>
		public void ApplyObservedAttributes(AttributeReconcileEntry[] entries, bool isFullSet = false)
		{
			if (entries == null || entries.Length < 1)
			{
				return;
			}

			if (isFullSet && entries.Length != Attributes.Count)
			{
				Log.Error("CharacterAttributeController",
					$"ApplyObservedAttributes: a full set named {entries.Length} attributes but this character holds " +
					$"{Attributes.Count}. Entries are merged by template id and absence means \"unchanged\", so any " +
					"attribute the server has dropped stays behind here. Investigate the server/client keyset mismatch.");
			}

			BeginPropagation();
			for (int i = 0; i < entries.Length; ++i)
			{
				AttributeReconcileEntry entry = entries[i];
				SetAttribute(entry.TemplateID, entry.Value, entry.ExternalModifier);
			}
			EndPropagation();
		}

		/// <summary>
		/// Applies a broadcast to whichever character it names.
		/// </summary>
		/// <remarks>
		/// The owner is skipped: it already has these values from its own reconcile, which is
		/// authoritative and arrives every tick. Applying a coarser copy on top could stutter the
		/// player's own bar backwards between reconciles.
		/// </remarks>
		private static void OnResourcesBroadcast(CharacterResourcesBroadcast msg, Channel channel)
		{
			FishNet.Managing.NetworkManager nm = FishNet.InstanceFinder.NetworkManager;
			if (nm == null || nm.ClientManager == null || nm.IsServerStarted)
			{
				/* Never on the server, which holds the authoritative value this message is a
				 * rounded copy of. Every other observer handler in the project states that refusal
				 * and these two did not, so it is written here for the same reason: a broadcast
				 * handler is registered once per process and must never act on a peer that is
				 * authoritative for the state it carries. */
				return;
			}
			if (!nm.ClientManager.Objects.Spawned.TryGetValue(msg.CharacterObjectID, out FishNet.Object.NetworkObject nob) ||
				nob == null)
			{
				return;
			}
			if (nob.IsOwner)
			{
				return;
			}

			CharacterAttributeController controller = nob.GetComponent<CharacterAttributeController>();
			if (controller == null)
			{
				return;
			}

			/* The regeneration schedule is deliberately left alone.
			 *
			 * This message carries no meaningful NextRegenTick — observers do not simulate another
			 * character's regeneration, so the sender zeroes it rather than paying for it. Feeding
			 * that zero into the schedule would clear this controller's pulse timing, and on any
			 * peer that DOES simulate (the owner never takes this path, but a forwarded object
			 * would) the next pulse would then be rescheduled from the wrong origin. Values only. */
			if (!controller.AcceptObservedResourceSequence(msg.Sequence))
			{
				return;
			}

			/* Only the fields the mask names. Everything else is absent from the wire and arrives as
			 * zero; applying those would empty a bar, or — for a maximum — stamp the resource's final
			 * value to zero and collapse every bar drawn against it. */
			controller.ApplyObservedResourceFields(msg);
		}

		#endregion

		public void OnCreateReconcile(ref CharacterReconcileData reconcileData)
		{
			reconcileData.ResourceState = GetResourceState();
			reconcileData.Attributes = CreateAttributeSnapshot();
		}

		/// <inheritdoc/>
		public void OnServerTick()
		{
			// Asleep (or not yet run since): the clock the pushes forecast from is the stage's, and the sleep is checked.
			if (stageAsleep || clockAdoptPending)
			{
				StageSleepHousekeeping();
			}
			/* Observers receive resources through their own rate-limited RPC rather than through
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
		/// this character is fed by <see cref="CharacterResourcesBroadcast"/> and
		/// <see cref="CharacterAttributesBroadcast"/> instead, and it would not receive this
		/// reconcile anyway — so the guard states the contract rather than defending against a
		/// message that cannot arrive. Stating it matters because the two paths carry the same
		/// fields at different precisions: the broadcast rounds resources to whole units and zeroes
		/// <c>NextRegenTick</c>, so letting both write would let a coarser value land on top of a
		/// finer one depending on arrival order. See <see cref="ObserverSyncMode"/>.
		/// </para>
		/// </remarks>
		/// <param name="rd">Unified reconcile payload.</param>
		/// <param name="channel">Transport channel.</param>
		public void OnReconcile(CharacterReconcileData rd, Channel channel)
		{
			if (!base.IsOwner && !ObserverSyncMode.ObserversConsumeReconcile(base.NetworkObject))
			{
				return;
			}

			ApplyResourceState(rd.ResourceState);
			ApplyAttributeSnapshot(rd.Attributes);
		}

		/// <summary>
		/// Builds (or returns cached) a sorted-by-TemplateID array of non-resource
		/// attribute entries for the reconcile snapshot.
		/// <para>
		/// The cache is invalidated by <see cref="CharacterAttribute_OnAttributeUpdated"/>
		/// whenever any tracked non-resource attribute mutates. When unchanged, the
		/// same array reference is returned across consecutive ticks, allowing
		/// <see cref="AttributeReconcileEntry.WriteArrayDelta"/> to skip the array
		/// entirely via <c>ReferenceEquals</c>.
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
			// A violation indicates a bug in CreateAttributeSnapshot or WritePayload.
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