using System;
using System.Collections.Generic;
using UnityEngine;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using Nucleus.Transports;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using CharacterDamageControllerComponentFlags = FishMMO.Shared.CharacterDamageControllerComponent.CharacterDamageControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls damage, healing, kill, and resurrection logic. Handles resistance
	/// calculation, ECA trigger dispatch, immortal state, combat state transitions,
	/// and combat-escape prevention via the <see cref="CharacterFlags.IsInCombat"/> flag. The combat and death state reach every
	/// observer, the owner included, as state (<see cref="CharacterDamageControllerComponent"/>); the combat events stay messages.
	/// </summary>
	public partial class CharacterDamageController : CharacterPart<CharacterDamageControllerComponent>, ICharacterDamageController
	{
		/* A part, not a behaviour authored on the prefab (the Combat module): the character adds it as it wakes, players and NPCs
		 * alike, so the module's removal leaves every prefab whole. Its trigger lists are no longer authored per prefab: a
		 * player's come from the module's PlayerCombatTriggers asset (the race prefabs' achievement counters). */

		/// <summary>The component's member that carries the combat state.</summary>
		private const ulong InCombatFlags = (ulong)CharacterDamageControllerComponentFlags.InCombat;

		/// <summary>The component's member that carries the death state.</summary>
		private const ulong DeadFlags = (ulong)CharacterDamageControllerComponentFlags.Dead;
		public override void InitializeOnce()
		{
			base.InitializeOnce();
			if (PlayerCharacter != null)
			{
				PlayerCombatTriggers.Active?.ApplyTo(this);
			}
		}

		// ───── ECA Trigger Lists ─────────────────────────────────────────────

		[Header("ECA - Damage")]
		[Tooltip("Triggers invoked when this character deals damage to another.")]
		/// <summary>Triggers invoked when this character deals damage to another.</summary>
		[SerializeField]
		private List<Trigger> onDamageTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when this character receives damage from another.")]
		/// <summary>Triggers invoked when this character receives damage from another.</summary>
		[SerializeField]
		private List<Trigger> onDamagedTriggers = new List<Trigger>();

		[Header("ECA - Healing")]
		[Tooltip("Triggers invoked when this character heals another.")]
		/// <summary>Triggers invoked when this character heals another.</summary>
		[SerializeField]
		private List<Trigger> onHealTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when this character is healed by another.")]
		/// <summary>Triggers invoked when this character is healed by another.</summary>
		[SerializeField]
		private List<Trigger> onHealedTriggers = new List<Trigger>();

		[Header("ECA - Kill")]
		[Tooltip("Triggers invoked when this character kills another.")]
		/// <summary>Triggers invoked when this character kills another.</summary>
		[SerializeField]
		private List<Trigger> onKillTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when this character is killed by another.")]
		/// <summary>Triggers invoked when this character is killed by another.</summary>
		[SerializeField]
		private List<Trigger> onKilledTriggers = new List<Trigger>();

		[Header("ECA - Resurrect")]
		[Tooltip("Triggers invoked when this character resurrects another.")]
		/// <summary>Triggers invoked when this character resurrects another.</summary>
		[SerializeField]
		private List<Trigger> onResurrectTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when this character is resurrected by another.")]
		/// <summary>Triggers invoked when this character is resurrected by another.</summary>
		[SerializeField]
		private List<Trigger> onResurrectedTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnDamageTriggers => onDamageTriggers;
		/// <inheritdoc />
		public List<Trigger> OnDamagedTriggers => onDamagedTriggers;
		/// <inheritdoc />
		public List<Trigger> OnHealTriggers => onHealTriggers;
		/// <inheritdoc />
		public List<Trigger> OnHealedTriggers => onHealedTriggers;
		/// <inheritdoc />
		public List<Trigger> OnKillTriggers => onKillTriggers;
		/// <inheritdoc />
		public List<Trigger> OnKilledTriggers => onKilledTriggers;
		/// <inheritdoc />
		public List<Trigger> OnResurrectTriggers => onResurrectTriggers;
		/// <inheritdoc />
		public List<Trigger> OnResurrectedTriggers => onResurrectedTriggers;

		/// <summary>
		/// If true, this character cannot be damaged or killed.
		/// </summary>
		[SerializeField]
		private bool immortal = false;

		/// <summary>
		/// The <see cref="immortal"/> value as authored on the prefab, captured before anything can
		/// change it at runtime so <see cref="ResetState"/> can restore it rather than force false.
		/// </summary>
		private bool authoredImmortal;

		/// <summary>True once <see cref="authoredImmortal"/> has been captured.</summary>
		private bool hasAuthoredImmortal;
		/// <summary>
		/// Gets or sets whether the character is immortal (cannot be damaged or killed).
		/// </summary>
		public bool Immortal { get { return this.immortal; } set { this.immortal = value; } }

		/// <summary>
		/// True while this character's server brain has it evading: an NPC walking home after a
		/// leash, which takes no damage. See <see cref="INPCBrain.IsEvading"/>.
		/// </summary>
		/// <remarks>
		/// The same question the debuff and knockback paths ask (<see cref="CharacterEvade"/>), so
		/// the three hostile routes cannot disagree about who is evading. On a client an NPC has no
		/// brain, so this is false there.
		/// </remarks>
		private bool IsEvading()
		{
			return CharacterEvade.RefusesHostileEffects(Character);
		}

		// ───── Combat State ─────────────────────────────────────────────────

		[Header("Combat")]
		[Tooltip("Seconds without a combat action before combat ends.")]
		/// <summary>Seconds without a combat action before combat ends.</summary>
		[SerializeField]
		[Min(0f)]
		private float combatDurationSeconds = DefaultCombatDurationSeconds;

		/// <summary>The shipped combat duration: twenty seconds.</summary>
		internal const float DefaultCombatDurationSeconds = 20f;

		/// <summary>
		/// <see cref="combatDurationSeconds"/> as whole ticks of the server's clock (<see cref="CombatDurationToTicks"/>), counted
		/// when the character starts on the network, so the window is the same length in seconds at any tick rate. The combat
		/// ticks read this rather than the clock: every fighter asks on every tick.
		/// </summary>
		private uint combatDurationTicks = CombatDurationToTicks(DefaultCombatDurationSeconds, 0d);

		/// <summary>
		/// The replicate-domain tick of the last combat action (damage dealt/received, or healing an in-combat ally).
		/// Used with <see cref="combatDurationTicks"/> to manage the <see cref="CharacterFlags.IsInCombat"/> flag.
		/// </summary>
		private uint lastCombatTick = 0;

		/// <summary>
		/// True while the character has seen at least one combat action and the timer has not expired.
		/// </summary>
		private bool combatTimerActive = false;

		/// <summary>
		/// Cached reference to the prediction controller for replicate-domain tick resolution.
		/// </summary>
		private CharacterPredictionController predictionController;

		// ───── Loot Contribution State ──────────────────────────────────────

		/// <summary>
		/// One entry per character credited with a share of this character's death.
		/// </summary>
		private struct ContributorEntry
		{
			/// <summary>The contributor's own damage controller, held so the link can be undone from either end.</summary>
			public CharacterDamageController Controller;
			/// <summary>How the credit was first earned.</summary>
			public CombatContributionKind Kind;
		}

		/// <summary>
		/// Characters credited with a share of THIS character's death, keyed by character ID.
		/// Server-only; null until the first contribution is recorded.
		/// </summary>
		private Dictionary<long, ContributorEntry> contributors;

		/// <summary>
		/// The characters THIS character is credited against — the reverse of
		/// <see cref="contributors"/>, kept so a heal can find everything the healed character is
		/// fighting without a global index, and so either end can undo the link.
		/// </summary>
		private HashSet<CharacterDamageController> contributionTargets;

		/// <summary>
		/// Scratch for iterating <see cref="contributionTargets"/> while recording into it, one per thread. Recording calls
		/// nothing that could come back here.
		/// </summary>
		private sealed class ContributionScratch
		{
			public readonly List<CharacterDamageController> Victims = new List<CharacterDamageController>();
		}

		/// <summary>
		/// Gets whether this character is currently in combat (within the combat duration window).
		/// </summary>
		public bool IsInCombat => combatTimerActive;

		/// <summary>Server: what <see cref="IsEngaged"/> was last set to.</summary>
		private bool engaged;

		/// <inheritdoc />
		public bool IsEngaged
		{
			get
			{
				if (base.IsStarted(NetworkRole.Server))
				{
					return engaged;
				}
				CharacterDamageControllerComponent component = base.Component;
				return component != null && component.Engaged.Value;
			}
			set
			{
				if (engaged == value)
				{
					return;
				}
				engaged = value;
				// Posted, as the combat state is: a brain may change state inside a pass over its copy.
				CopyOutbox.Post(sendEngagedState, this);
			}
		}

		private static readonly Action<CharacterDamageController> sendEngagedState = controller => controller.SendEngagedState();

		/// <summary>Server: writes <see cref="IsEngaged"/> to the component every observer receives; an equal write sends nothing.</summary>
		private void SendEngagedState()
		{
			CharacterDamageControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Engaged.Value = engaged;
		}

		/// <summary>
		/// Gets the tick of the last combat action.
		/// </summary>
		public uint LastCombatTick => lastCombatTick;

		/// <summary>
		/// Gets the configured combat duration in ticks of the current tick rate (<see cref="combatDurationSeconds"/>).
		/// </summary>
		public uint CombatDurationTicks => combatDurationTicks;

		/// <summary>The configured combat duration in seconds.</summary>
		public float CombatDurationSeconds => combatDurationSeconds;

		/// <summary>
		/// A combat duration of <paramref name="seconds"/> as whole ticks of <paramref name="tickDelta"/>, rounded up
		/// (<see cref="TickTime.SecondsToTicks"/>; no clock counts as 30 ticks a second).
		/// </summary>
		internal static uint CombatDurationToTicks(float seconds, double tickDelta) =>
			TickTime.SecondsToTicksUnsigned(seconds, (float)tickDelta);

		/// <summary>Counts <see cref="combatDurationTicks"/> again from the authored seconds and the server's tick length.</summary>
		private void RefreshCombatDurationTicks(NetworkLoopManager networkLoopManager)
		{
			combatDurationTicks = CombatDurationToTicks(combatDurationSeconds, networkLoopManager is not null ? networkLoopManager.TickDelta() : 0d);
		}

		/// <summary>
		/// Returns true if the character is alive (resource attribute's current value is above zero).
		/// </summary>
		public bool IsAlive
		{
			get
			{
				if (ResourceInstance == null)
				{
					return false;
				}
				return ResourceInstance.CurrentValue > 0;
			}
		}

		//public List<Character> Attackers; // Uncomment and implement if tracking attackers is needed.

		/// <summary>
		/// Cached reference to the character's health resource attribute.
		/// Lazily initialized on first access.
		/// </summary>
		private CharacterResourceAttribute resourceInstance;

		/// <summary>
		/// Whether the missing-health report has already been made for the current failure.
		/// </summary>
		/// <remarks>
		/// The lookup is retried on every access but reported only once, and those are deliberately
		/// separate decisions. The resolve has to keep trying because health can arrive after this
		/// component does — a client reads <see cref="IsAlive"/> before reconcile has populated the
		/// attribute controller — so latching the failure itself would leave a character reporting
		/// as dead over what was only a timing gap.
		/// <para>
		/// Reported once because the alternative is unbounded. <see cref="IsAlive"/> is read from AI
		/// target selection, inventory checks and input handling, all per tick, so one entity with
		/// no health attribute logged roughly 28 lines a second: a scene server holding three
		/// misconfigured NPCs wrote 153 MB in five and a half minutes, and a client logged ~39,000
		/// copies in one session (issue #157). One bad entity could fill a disk.
		/// </para>
		/// <para>
		/// Cleared once the attribute resolves, so a genuinely new failure later is still reported
		/// rather than swallowed by a flag set hours earlier.
		/// </para>
		/// </remarks>
		private bool loggedMissingResource;

		/// <summary>
		/// Gets the cached health resource attribute for this character.
		/// Returns null when the attribute controller or health attribute is missing, reporting the
		/// first occurrence only.
		/// </summary>
		public CharacterResourceAttribute ResourceInstance
		{
			get
			{
				if (resourceInstance == null)
				{
					if (!Character.TryGet(out ICharacterAttributeController attributeController) ||
						!attributeController.TryGetHealthAttribute(out resourceInstance))
					{
						if (!loggedMissingResource)
						{
							loggedMissingResource = true;

							/* Warning, not Error. This is a content-authoring fault in a prefab, not a
							 * runtime failure of this code: the entity is already handled safely,
							 * because Damage and Kill both return early on a null resource. Error is
							 * the level that says "an engineer should look at the running system
							 * now", and reserving it for that is what keeps it worth reading -- a
							 * misconfigured NPC firing Error means every real fault competes with it
							 * during triage. It stays a Warning rather than Info because the entity
							 * genuinely cannot be damaged or killed, which is not something to
							 * discover from a player report. */
							Log.Warning("CharacterDamageController",
								$"{gameObject.name} is missing ICharacterAttributeController or Health Resource Attribute. " +
								"It cannot be damaged or killed. Further occurrences on this object are suppressed until it resolves.");
						}
					}
					else
					{
						// Re-arm so a later, different failure is not silently swallowed.
						loggedMissingResource = false;
					}
				}
				return resourceInstance;
			}
		}

		// ───── Network Lifecycle ────────────────────────────────────────────

		/// <summary>
		/// Caches the prediction controller reference and subscribes to tick events for combat timer management.
		/// </summary>
		public override void OnStartNetwork()
		{
			base.OnStartNetwork();

			/* Capture the authored immortal value once, on the first spawn, before anything runtime
			 * can change it — ResetState restores this rather than forcing false. Guarded by the
			 * flag so a second spawn cannot capture a value some system set at runtime. */
			if (!hasAuthoredImmortal)
			{
				authoredImmortal = immortal;
				hasAuthoredImmortal = true;
			}

			predictionController = GetComponent<CharacterPredictionController>();
			resourcePushes = GetComponent<CharacterAttributeController>();
			RefreshCombatDurationTicks(base.NetworkLoopManager);

			/* Register the shared combat-event handler the first time any character starts on this
			 * client. Never unregistered: MessageManager does not clear handlers on stop, so a
			 * per-character unregister would have to be reference counted or the first despawn
			 * would leave every remaining character unable to show a combat number. The combat and
			 * death state need no handler: they are this part's component (OnComponentMembersChanged). */
			if (base.IsClientStarted)
			{
				RegisterCombatEventBroadcast(NucleusUnity.CoreManager);
			}

		}

		/// <summary>
		/// Server: the opening value of the combat and death state, which observers arriving later are spawned with. The
		/// character forwards its server start, after this part's own system has started.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();
			if (Character == null)
			{
				return;
			}
			SendCombatState(combatTimerActive);
			SendDeathState(Character.IsFlagged(CharacterFlags.IsDead));
			SendEngagedState();
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the state the spawn carried at once: its values
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadState(ulong.MaxValue);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reacts to the combat and death state arriving or changing; only what was read from the wire is taken. A
		/// host's server applied its own change as it made it (<see cref="AnnounceCombatState"/>, <see cref="BroadcastDeathState"/>),
		/// so it takes nothing here.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			ReadState(memberFlags);
		}

		/// <summary>
		/// Client: applies the combat and death state the component carries: the flags, then <see cref="ICharacterDamageController.OnCombatStateChanged"/> and the death pose.
		/// </summary>
		/// <remarks>
		/// A spawn (<see cref="ulong.MaxValue"/>) sets the flags and raises nothing: the state is not
		/// a transition there, and the animation controller lays down a character that arrives dead from the flag itself
		/// (<c>RestorePoseForCurrentState</c>). A change is a transition, and raises it.
		/// </remarks>
		/// <param name="memberFlags">The members that changed; <see cref="ulong.MaxValue"/> for all of them (a spawn).</param>
		private void ReadState(ulong memberFlags)
		{
			CharacterDamageControllerComponent component = base.Component;
			if (component == null || Character == null)
			{
				return;
			}
			bool isChange = memberFlags != ulong.MaxValue;

			if ((memberFlags & InCombatFlags) != 0)
			{
				bool inCombat = component.InCombat.Value;
				if (inCombat)
				{
					Character.EnableFlags(CharacterFlags.IsInCombat);
				}
				else
				{
					Character.DisableFlags(CharacterFlags.IsInCombat);
				}
				if (isChange)
				{
					ICharacterDamageController.OnCombatStateChanged?.Invoke(Character, inCombat);
				}
			}

			if ((memberFlags & DeadFlags) != 0)
			{
				bool dead = component.Dead.Value;
				if (isChange)
				{
					ApplyDeathState(dead);
				}
				else if (dead)
				{
					Character.EnableFlags(CharacterFlags.IsDead);
				}
				else
				{
					Character.DisableFlags(CharacterFlags.IsDead);
				}
			}
		}

		/// <summary>
		/// Unsubscribes from tick events and clears cached references.
		/// </summary>
		public override void OnStopNetwork()
		{
			CombatTickList.Leave(this);
			engaged = false;

			/* A character leaving the world must not stay on other characters' contributor lists.
			 * A logged-out player holds no loot rights worth preserving, and the stale entry would
			 * otherwise survive as a reference to a despawned controller. */
			ClearCombatContributions();

			predictionController = null;

			base.OnStopNetwork();
		}

		// ───── Combat events (floating numbers) ─────────────────────────────

		/// <summary>
		/// Raised on a client for each combat event the server reported against a character.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Deliberately separate from <see cref="ICharacterDamageController.OnDamaged"/>. That event
		/// fires wherever the arithmetic happens: on the server for everything, and additionally on
		/// the owning client for its own predicted damage-over-time ticks. Feeding floating text
		/// from it produced no numbers at all for the common case — an ability's hit is resolved
		/// only on the server, whose events reach no client — and duplicate numbers for the case it
		/// did cover, since the owner re-ran its own ticks on every reconcile replay.
		/// </para>
		/// <para>
		/// This event is raised only from the server's report, so a number appears exactly once, for
		/// the amount that actually landed, on every client that can see the target.
		/// </para>
		/// <para>
		/// Arguments: source (may be null for environmental damage or an unobserved attacker),
		/// target, amount, damage type (null for heals), the kind, and how many separate hits the
		/// amount was merged from — always at least one. The last is what lets the caster's display
		/// settle every predicted label a coalesced report stands for rather than only the first.
		/// For a refusal (<see cref="CombatEventRules.IsRefusal"/>) the amount is zero, the type is
		/// the refused hit's, and the count is how many hits were refused.
		/// </para>
		/// </remarks>
		public static event Action<ICharacter, ICharacter, int, DamageAttributeTemplate, CombatEventKind, int> OnCombatEventReceived;

		/// <summary>Per-tick merge buffer for events landing on this character. Server only.</summary>
		private readonly CombatEventCoalescer combatEvents = new CombatEventCoalescer();

		/// <summary>Scratch list for <see cref="FlushCombatEvents"/>, which only the main thread runs.</summary>
		private static readonly List<CombatEventCoalescer.Entry> combatEventFlushBuffer = new List<CombatEventCoalescer.Entry>();

		/// <summary>True once the shared client handler has been registered on this process.</summary>
		private static bool combatEventBroadcastRegistered;

		/// <summary>
		/// Records a landed hit or heal for this tick's report to observers.
		/// </summary>
		/// <remarks>
		/// Server only: this is the authoritative amount, after resistances and after the early
		/// returns for immortal, dead and fully-resisted. Merged rather than sent immediately so a
		/// multi-target ability that hits the same character several times in one tick, or a
		/// stack of damage-over-time effects expiring together, costs one entry per (source, type)
		/// rather than one message each.
		/// <para>
		/// A refusal (<see cref="CombatEventRules.IsRefusal"/>) has no amount and is queued anyway;
		/// every other kind needs a positive one. See <see cref="ReportRefusal"/>.
		/// </para>
		/// </remarks>
		private void QueueCombatEvent(ICharacter source, CombatEventKind kind, DamageAttributeTemplate damageAttribute, int amount)
		{
			if (!base.IsServerStarted || (amount <= 0 && !kind.IsRefusal()))
			{
				return;
			}

			// The source's NetworkSystem.Id, its bits in the coalescer's int (CombatEventCoalescer.Entry.SourceObjectID).
			int sourceObjectID = 0;
			if (source != null && source.NetworkSystem != null)
			{
				sourceObjectID = unchecked((int)source.NetworkSystem.Id);
			}

			int damageTemplateID = damageAttribute != null ? damageAttribute.ID : 0;
			combatEvents.Add(sourceObjectID, kind, damageTemplateID, amount, CurrentResourcePushSequence());
			CombatTickList.Join(this);
		}

		/// <summary>
		/// This character's attribute controller, for its resource push sequence. Resolved in <see cref="OnStartNetwork"/>:
		/// damage can land on a copy's worker thread, where a component lookup is not allowed.
		/// </summary>
		private CharacterAttributeController resourcePushes;

		/// <summary>
		/// Server: the newest resource push this character has sent, which by construction does not include a hit landing
		/// now. Stamped on the combat report (<see cref="CombatEventBroadcast.ResourceSequence"/>) so an observer whose bar
		/// already came from a later push does not take the hit off it a second time.
		/// </summary>
		private ushort CurrentResourcePushSequence()
		{
			return resourcePushes != null ? resourcePushes.ObservedResourceSequence : (ushort)0;
		}

		/// <summary>
		/// Queues the report for a hit this character refused, if the refusal is one to report.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Server only (<see cref="QueueCombatEvent"/> checks), and only with an attacker: the report
		/// goes to the attacker's connection alone (<see cref="CombatEventRules.ReachesBystanders"/>),
		/// so environmental damage, which has nobody to tell, queues nothing.
		/// </para>
		/// <para>
		/// Periodic ticks are reported under the same kinds as direct hits. The caster never
		/// predicted a tick, so there is nothing of its own for one to settle, but a
		/// damage-over-time effect that silently stops doing anything is the same unexplained
		/// silence the report exists to remove. The cost is that a refused tick may settle a
		/// pending direct-hit prediction of the same type on the same target — which, while the
		/// target is refusing everything that source sends, is the right answer for that
		/// prediction too.
		/// </para>
		/// </remarks>
		/// <param name="attacker">The character whose hit was refused.</param>
		/// <param name="damageAttribute">The refused hit's damage type; the caster's prediction pairs on it.</param>
		/// <summary>Server: tells threat an allowed attack landed for no damage (<see cref="ICharacterDamageController.OnAttackAbsorbed"/>).</summary>
		private void RaiseAttackAbsorbed(ICharacter attacker)
		{
			if (attacker == null || !base.IsServerStarted || ReferenceEquals(attacker, Character))
			{
				return;
			}
			ICharacterDamageController.OnAttackAbsorbed?.Invoke(attacker, Character);
		}

		private void ReportRefusal(ICharacter attacker, DamageAttributeTemplate damageAttribute)
		{
			if (attacker == null || !base.IsServerStarted)
			{
				return;
			}

			if (TryResolveRefusalReport(Immortal, IsEvading(), IsAlive, out CombatEventKind kind))
			{
				QueueCombatEvent(attacker, kind, damageAttribute, 0);
			}
		}

		/// <summary>
		/// What a refused hit reports, if anything.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>A dead target reports nothing.</b> <see cref="Immortal"/> is also how a corpse is kept
		/// from dying twice (<c>NPC.Despawn</c> sets it), and a hit on a corpse is not an immunity —
		/// the thing is dead. The report is for a live target that turned the hit away.
		/// </para>
		/// <para>
		/// <b>Evade before Immune.</b> A character can be both — a boss made immortal for a phase
		/// that then leashes — and the evade is the more informative answer: it says why, and it
		/// ends when the NPC gets home.
		/// </para>
		/// <para>Pure, so the rule is a truth table.</para>
		/// </remarks>
		/// <param name="immortal">True when the target is <see cref="Immortal"/>.</param>
		/// <param name="evading">True when the target is evading (<see cref="CharacterEvade"/>).</param>
		/// <param name="alive">True when the target has health left (<see cref="IsAlive"/>).</param>
		/// <param name="kind">The refusal to report, when this returns true.</param>
		/// <returns>True when the refusal is reported.</returns>
		public static bool TryResolveRefusalReport(bool immortal, bool evading, bool alive, out CombatEventKind kind)
		{
			kind = CombatEventKind.Damage;
			if (!alive)
			{
				return false;
			}
			if (evading)
			{
				kind = CombatEventKind.Evade;
				return true;
			}
			if (immortal)
			{
				kind = CombatEventKind.Immune;
				return true;
			}
			return false;
		}

		/// <summary>
		/// True when this peer runs THIS character's buff effects, and may therefore spend what a
		/// mitigation buff is holding.
		/// </summary>
		/// <remarks>
		/// A character with no buff controller answers false, which is the safe direction: it has
		/// nothing to spend either way.
		/// </remarks>
		private bool SimulatesOwnBuffEffects()
		{
			return Character != null &&
				Character.TryGet(out ICharacterBuffs buffController) &&
				buffController.SimulatesBuffEffects;
		}

		/// <summary>
		/// Sends this tick's merged combat events to everyone who can see this character.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Sent to the target's observers, which includes its owner — a player wants to see the
		/// damage landing on them, and it is the server's number rather than the one they predicted.
		/// </para>
		/// <para>
		/// Unreliable to observers — a lost number is a number nobody sees, and resending it late
		/// would place stale text over a character that has since moved. But RELIABLE to the
		/// connection that owns the SOURCE of each entry: for the caster, absence of a report is
		/// the prediction system's only rejection signal, so a lost packet used to grey out a
		/// landed hit as denied. One reliable send per entry to one connection is cheap; the
		/// health bar has its own delivery path either way.
		/// </para>
		/// <para>
		/// <b>Two sends per entry, not one per observer.</b> The channel is the only thing that
		/// differs between recipients, so the observers are partitioned into the source's owner and
		/// everybody else and each half goes out through the set overload — which serialises the
		/// message ONCE and hands the same buffer to every connection in the set. The per-connection
		/// loop this replaced re-serialised the whole message for each observer, on what is the
		/// hottest path in combat: an area hit on a creature watched by sixty players wrote sixty
		/// copies of an identical payload. The two scratch sets are static and reused for the same
		/// reason <c>ObserverBroadcastScope</c>'s is — the server sends on the main thread only and
		/// they are fully consumed inside the call.
		/// </para>
		/// <para>
		/// An attacker standing outside the target's observer set — sniping from beyond the
		/// streaming range — is not covered here and would need its own send. That case does not
		/// arise while ability range is inside observer range (and the streaming pass now floors
		/// in-combat ranges at the engagement ceiling to keep it true).
		/// </para>
		/// </remarks>
		private void FlushCombatEvents()
		{
			// The count first: it is a field read, and nearly every character has nothing to flush on nearly every tick.
			CombatEventCoalescer events = takenCombatEvents ?? combatEvents;
			if (events.Count < 1 || !base.IsServerStarted)
			{
				return;
			}

			// The character's main system: its Id names the target, and its manager sends.
			NetworkSystem networkSystem = Character != null ? Character.NetworkSystem : null;
			CoreManager coreManager = networkSystem != null ? networkSystem.CoreManager : null;
			if (networkSystem == null || !networkSystem.IsStarted || coreManager == null)
			{
				events.Clear();
				return;
			}

			combatEventFlushBuffer.Clear();
			ushort resourceSequence = events.ResourceSequence;
			events.Flush(combatEventFlushBuffer);

			/* Copied before sending — the same discipline ObserverBroadcastScope documents. The
			 * sends below must not iterate the live observer set while it is free to change. */
			combatEventObserverBuffer.Clear();
			foreach (Connection observer in Character.Observers)
			{
				combatEventObserverBuffer.Add(observer);
			}

			for (int i = 0; i < combatEventFlushBuffer.Count; ++i)
			{
				CombatEventCoalescer.Entry entry = combatEventFlushBuffer[i];
				CombatEventBroadcast message = new CombatEventBroadcast()
				{
					TargetObjectID = networkSystem.Id,
					SourceObjectID = unchecked((uint)entry.SourceObjectID),
					Amount = entry.Amount,
					Kind = (byte)entry.Kind,
					DamageTemplateID = entry.DamageTemplateID,
					// How many predicted labels this one report settles. See CombatEventBroadcast.
					Occurrences = entry.Occurrences,
					// The newest health push without these hits: an observer holding a later one skips the delta.
					ResourceSequence = resourceSequence,
				};

				/* The one connection whose predictions this entry settles. Resolved per entry:
				 * different entries in one flush can have different sources. */
				Connection sourceOwner = null;
				if (entry.SourceObjectID != 0 &&
					NetworkObjects.TryGetSpawned(coreManager, message.SourceObjectID, out NetworkSystemObject sourceNob) &&
					sourceNob != null && sourceNob.FirstSystem != null)
				{
					sourceOwner = sourceNob.FirstSystem.ControllerConnection;
				}

				/* A refusal is for the attacker alone. With no connection behind the source — an NPC
				 * attacker, or a source that has since despawned — there is nobody to tell. */
				if (!entry.Kind.ReachesBystanders() && (sourceOwner == null || sourceOwner.IsIdUnset))
				{
					continue;
				}

				/* Partitioned by channel, then one set broadcast per channel. The reliable half holds
				 * at most the source's own connection; the unreliable half is empty for a kind that
				 * does not reach bystanders. */
				combatEventReliableRecipients.Clear();
				combatEventUnreliableRecipients.Clear();
				for (int o = 0; o < combatEventObserverBuffer.Count; ++o)
				{
					Connection conn = combatEventObserverBuffer[o];
					if (conn == null || conn.IsIdUnset)
					{
						continue;
					}
					// By Id, not by reference: the observer set and the system may hold separate Connection objects for one player.
					switch (CombatEventRules.ResolveDelivery(entry.Kind, sourceOwner != null && conn.Key() == sourceOwner.Key()))
					{
						case CombatEventRules.Delivery.Reliable:
							combatEventReliableRecipients.Add(conn);
							break;
						case CombatEventRules.Delivery.Unreliable:
							combatEventUnreliableRecipients.Add(conn);
							break;
					}
				}

				if (combatEventReliableRecipients.Count > 0)
				{
					coreManager.ServerManager.SendMessage(Channel.Reliable, message, combatEventReliableRecipients);
				}
				if (combatEventUnreliableRecipients.Count > 0)
				{
					coreManager.ServerManager.SendMessage(Channel.Unreliable, message, combatEventUnreliableRecipients);
				}
			}

			combatEventReliableRecipients.Clear();
			combatEventUnreliableRecipients.Clear();
			combatEventObserverBuffer.Clear();
			combatEventFlushBuffer.Clear();
		}

		/// <summary>
		/// The events <see cref="FlushCombatEvents"/> reports when a copy's pass took them earlier
		/// (<see cref="ReportCombatEvents"/>); null when it reports <see cref="combatEvents"/> themselves.
		/// </summary>
		private CombatEventCoalescer takenCombatEvents;

		/// <summary>
		/// Reports this tick's events: at once, or after the pass when one is working this copy. Taken now in either case, so
		/// a blow that lands later in the pass is the next tick's report, as it would have been.
		/// </summary>
		private void ReportCombatEvents()
		{
			if (combatEvents.Count < 1)
			{
				return;
			}
			SceneCopy copy = SceneCopy.Current;
			if (copy == null)
			{
				FlushCombatEvents();
				return;
			}
			CombatEventReports reports = copy.Part<CombatEventReports>();
			CombatEventCoalescer taken = reports.Spare.Count > 0 ? reports.Spare.Pop() : new CombatEventCoalescer();
			combatEvents.MoveTo(taken);
			copy.Outbox.Add(sendTakenCombatEvents, new TakenCombatEvents { Victim = this, Events = taken, Reports = reports });
		}

		/// <summary>A copy's emptied reports, for its next ones.</summary>
		private sealed class CombatEventReports
		{
			public readonly Stack<CombatEventCoalescer> Spare = new Stack<CombatEventCoalescer>();
		}

		/// <summary>One character's events on their way through the outbox.</summary>
		private struct TakenCombatEvents
		{
			public CharacterDamageController Victim;
			public CombatEventCoalescer Events;
			public CombatEventReports Reports;
		}

		private static readonly Action<TakenCombatEvents> sendTakenCombatEvents = SendTakenCombatEvents;

		private static void SendTakenCombatEvents(TakenCombatEvents taken)
		{
			taken.Victim.takenCombatEvents = taken.Events;
			try
			{
				taken.Victim.FlushCombatEvents();
			}
			finally
			{
				taken.Victim.takenCombatEvents = null;
				taken.Events.Clear();
				taken.Reports.Spare.Push(taken.Events);
			}
		}

		/// <summary>Scratch copy of the observer set for <see cref="FlushCombatEvents"/>, which only the main thread runs.</summary>
		private static readonly List<Connection> combatEventObserverBuffer = new List<Connection>();

		/// <summary>Scratch recipient set for the reliable half of one combat entry: the source's owner.</summary>
		/// <remarks>
		/// A set rather than a single connection because that is what the serialise-once broadcast
		/// overload takes. Reused rather than allocated per entry — this runs once per damaged
		/// character per tick, which in an area fight is every creature in the pull.
		/// </remarks>
		private static readonly HashSet<Connection> combatEventReliableRecipients = new HashSet<Connection>();

		/// <summary>Scratch recipient set for the unreliable half of one combat entry: every other observer.</summary>
		private static readonly HashSet<Connection> combatEventUnreliableRecipients = new HashSet<Connection>();

		/// <summary>
		/// Registers the process-wide client handler for <see cref="CombatEventBroadcast"/>.
		/// </summary>
		/// <remarks>
		/// Registered once and never removed, for the same reason as the death-state handler: the
		/// MessageManager does not clear handlers on stop, so a per-character unregister would leave
		/// every remaining character unable to show combat numbers after the first despawn.
		/// </remarks>
		private static void RegisterCombatEventBroadcast(CoreManager networkManager)
		{
			if (combatEventBroadcastRegistered || networkManager == null)
			{
				return;
			}
			combatEventBroadcastRegistered = true;
			networkManager.MessageManager.RegisterMessageHandler<CombatEventBroadcast>(OnCombatEventBroadcast);
			PredictedCombatEvents.HealthPushStampOf = HealthPushStampOf;
			PredictedCombatEvents.OnPredictionUndone += OnPredictionUndone;
			// Predictions name characters by object id, and ids mean nothing on the next server: dropped with the connection.
			networkManager.TransportManager.ConnectionLocalStateChanged += change =>
			{
				if (change.NetworkRole != NetworkRole.Client)
				{
					return;
				}
				PredictedCombatEvents.Clear();
			};
		}

		private static int HealthPushStampOf(ICharacter target)
		{
			return target != null && target.GameObject != null &&
				target.GameObject.TryGetComponent(out CharacterAttributeController attributes)
				? attributes.ObservedHealthPushCount
				: 0;
		}

		/// <summary>
		/// A prediction of this client's on ANOTHER character was given up: its health goes back by what the prediction
		/// moved it (see <see cref="PredictedCombatEvents.OnPredictionUndone"/>).
		/// </summary>
		private static void OnPredictionUndone(uint targetObjectId, int amount, PredictedCombatEvents.Kind kind, int healthPushStamp)
		{
			CoreManager nm = NucleusUnity.CoreManager;
			if (amount <= 0 || nm == null || nm.TransportManager.IsServerStarted || nm.ClientManager == null ||
				!NetworkObjects.TryGetSpawned(nm, targetObjectId, out NetworkSystemObject targetNob) ||
				targetNob == null || IsLocalClientController(targetNob))
			{
				// Its own character is corrected by the reconcile, not here.
				return;
			}
			CharacterAttributeController attributes = targetNob.GetComponent<CharacterAttributeController>();
			// The server has sent this target's health since the prediction: the bar is already the server's.
			if (attributes == null || attributes.ObservedHealthPushCount != healthPushStamp)
			{
				return;
			}
			// Undoing damage restores; undoing a heal takes it away.
			attributes.ApplyObservedHealthDelta(amount, restoresHealth: kind == PredictedCombatEvents.Kind.Damage);
		}

		/// <summary>
		/// The part of a direct damage or heal report this client already applied as its own predictions (0 for periodic
		/// kinds, which are never predicted, and on every client but the caster's). See
		/// <see cref="PredictedCombatEvents.PendingAmount"/>.
		/// </summary>
		private static int PredictedReportAmount(CoreManager nm, CombatEventBroadcast msg, CombatEventKind kind, NetworkSystemObject targetNob)
		{
			if ((kind != CombatEventKind.Damage && kind != CombatEventKind.Heal) || msg.SourceObjectID == NetworkSystem.UnsetId ||
				!NetworkObjects.TryGetSpawned(nm, msg.SourceObjectID, out NetworkSystemObject sourceNob) ||
				sourceNob == null || !IsLocalClientController(sourceNob))
			{
				return 0;
			}
			ICharacter source = sourceNob.GetComponent<ICharacter>();
			ICharacter target = targetNob.GetComponent<ICharacter>();
			bool heal = kind == CombatEventKind.Heal;
			DamageAttributeTemplate damageAttribute = !heal && msg.DamageTemplateID != 0
				? DamageAttributeTemplate.Get<DamageAttributeTemplate>(msg.DamageTemplateID)
				: null;
			return PredictedCombatEvents.PendingAmount(source, target,
				heal ? PredictedCombatEvents.Kind.Heal : PredictedCombatEvents.Kind.Damage,
				msg.Occurrences < 1 ? 1 : msg.Occurrences, damageAttribute);
		}

		/// <summary>
		/// Applies a server combat report: the victim's health first, then the client-side event the
		/// UI listens to.
		/// </summary>
		/// <remarks>
		/// A target that is not spawned here is dropped: the character left this client's view
		/// between the hit and the message, so there is nowhere to draw the number and nothing to
		/// move. An unresolved SOURCE is not a reason to drop — environmental damage has none, and an
		/// attacker outside this client's view still produces a number over the victim it can see.
		/// <para>
		/// The health application is deliberately ahead of the display's subscription test. A client
		/// with combat numbers switched off still has to draw correct health bars.
		/// </para>
		/// </remarks>
		private static void OnCombatEventBroadcast(in MessageContext context, CombatEventBroadcast msg)
		{
			CoreManager nm = NucleusUnity.CoreManager;
			if (nm == null || !NetworkObjects.TryGetSpawned(nm, msg.TargetObjectID, out NetworkSystemObject targetNob) ||
				targetNob == null)
			{
				return;
			}

			CombatEventKind eventKind = (CombatEventKind)msg.Kind;

			/* Ahead of the display, and ahead of the has-anyone-subscribed test below, because this
			 * is state rather than presentation. The report carries the exact post-mitigation health
			 * delta the server applied, so an observer can move the bar on the tick the report lands
			 * instead of waiting up to a full push interval for the next absolute. The resource push
			 * remains authoritative and overwrites this when it arrives — it carries an absolute, so
			 * the two cannot compound. See CharacterAttributeController.ApplyObservedHealthDelta.
			 *
			 * The owner is skipped: its own reconcile is authoritative and arrives every tick, and a
			 * second writer on the same value could only fight it. A refusal moved nothing, and says
			 * so by kind rather than by trusting its amount to be zero. */
			if (!IsLocalClientController(targetNob))
			{
				CharacterAttributeController attributeController = targetNob.GetComponent<CharacterAttributeController>();
				/* Not when the health this client holds came from a push sent after the hit: it already includes it. The two
				 * travel separately and either can arrive first, and taking the report off a bar that already showed it moved a
				 * 2-point damage-over-time tick by 4 until the next push put 2 back. See CombatEventBroadcast.ResourceSequence. */
				if (attributeController != null && eventKind.MovesHealth() &&
					!attributeController.ObservedPushIncludes(msg.ResourceSequence))
				{
					/* Less what this client already applied. The caster predicts its own direct hits and heals on the
					 * target's bar (ApplyDamageAction / ApplyHealAction), so the report of the same hit moved the bar a
					 * second time: 85 -> 82 predicted, -> 79 on the report, back to 82 on the next resource push. The
					 * pending predictions the report will settle say exactly how much of it is already on the bar; only
					 * the rest (hits this client did not predict) is applied. Periodic ticks are never predicted. */
					int unpredicted = msg.Amount - PredictedReportAmount(nm, msg, eventKind, targetNob);
					if (unpredicted > 0)
					{
						attributeController.ApplyObservedHealthDelta(unpredicted,
							eventKind == CombatEventKind.Heal || eventKind == CombatEventKind.PeriodicHeal);
					}
				}
			}

			if (OnCombatEventReceived == null && !CombatAudioEvents.ListeningForHits)
			{
				return;
			}

			ICharacter target = targetNob.GetComponent<ICharacter>();
			if (target == null)
			{
				return;
			}

			ICharacter source = null;
			if (msg.SourceObjectID != NetworkSystem.UnsetId &&
				NetworkObjects.TryGetSpawned(nm, msg.SourceObjectID, out NetworkSystemObject sourceNob) &&
				sourceNob != null)
			{
				source = sourceNob.GetComponent<ICharacter>();
			}

			CombatEventKind kind = eventKind;
			/* A refusal carries the refused hit's type too: the caster's pending prediction is keyed
			 * on it, and a refusal that dropped it could settle only a typeless prediction. */
			DamageAttributeTemplate damageAttribute =
				kind.CarriesDamageType() && msg.DamageTemplateID != 0
				? DamageAttributeTemplate.Get<DamageAttributeTemplate>(msg.DamageTemplateID)
				: null;

			/* Occurrences rides along so the display can settle every predicted label this one
			 * report stands for. Clamped on read as well as on write: a report from a peer that has
			 * not been updated carries zero, and confirming zero predictions would grey out a hit
			 * that landed — the exact failure the field exists to remove. */
			int occurrences = msg.Occurrences < 1 ? 1 : msg.Occurrences;
			if (kind == CombatEventKind.Damage && target.Transform != null)
			{
				bool distant = source?.Transform != null && (source.Transform.position - target.Transform.position).sqrMagnitude > 36f;
				CombatAudioEvents.Hit(target.Transform.position, damageAttribute != null ? damageAttribute.name : null, distant);
			}
			OnCombatEventReceived?.Invoke(source, target, msg.Amount, damageAttribute, kind, occurrences);
		}

		/// <summary>True when this client controls <paramref name="networkObject"/>: it owns that character.</summary>
		private static bool IsLocalClientController(NetworkSystemObject networkObject)
		{
			NetworkSystem networkSystem = networkObject.FirstSystem;
			return networkSystem != null && networkSystem.IsController(ControllerType.Client);
		}

		// ───── Combat Timer ─────────────────────────────────────────────────

		/// <summary>
		/// Tick-aligned combat timer, run on the server for a character on the <see cref="CombatTickList"/>.
		/// Clears the <see cref="CharacterFlags.IsInCombat"/> flag when the combat duration
		/// has elapsed since the last combat action.
		/// </summary>
		private void CombatTick()
		{
			/* Ahead of the combat-timer early return: events are queued by damage that may have
			 * landed on a character whose combat timer is not running (a heal out of combat, a
			 * hazard that does not engage), and those numbers still have to be reported. */
			ReportCombatEvents();

			if (!combatTimerActive || Character == null)
			{
				return;
			}

			uint currentTick = ResolveCurrentCombatTick();
			if (currentTick == NetworkLoopManager.UnsetTick)
			{
				return;
			}

			if (EvaluateCombatTimer(currentTick, combatDurationTicks, ref lastCombatTick) == CombatTimerStep.Expired)
			{
				combatTimerActive = false;
				Character.DisableFlags(CharacterFlags.IsInCombat);
				BroadcastCombatState(false);

				/* Leaving combat expires loot rights in both directions. Without this, tagging a
				 * creature for one point of damage and walking away would still entitle the
				 * tagger to loot it half an hour later when somebody else finally killed it. The
				 * combat window is already the game's definition of "engaged", so reusing it
				 * keeps tag expiry and combat state from ever disagreeing. */
				ClearCombatContributions();
			}
		}

		/// <summary>
		/// Outcome of one evaluation of the combat timer.
		/// </summary>
		public enum CombatTimerStep
		{
			/// <summary>Still in combat; the window has not elapsed.</summary>
			Continue = 0,
			/// <summary>
			/// The reference tick moved backwards, so the window was re-measured from the new
			/// value. The character stays in combat.
			/// </summary>
			Rebaselined = 1,
			/// <summary>The window elapsed; the character should leave combat.</summary>
			Expired = 2,
		}

		/// <summary>
		/// Decides whether the combat window has elapsed, tolerating a reference tick that moves
		/// backwards.
		/// </summary>
		/// <remarks>
		/// Pure and static so the arithmetic can be proven in isolation — the surrounding
		/// behaviour needs a live NetworkLoopManager, which would otherwise make this logic
		/// untestable.
		/// <para>
		/// The subtraction is unsigned, so a regression of even one tick becomes a value near
		/// <see cref="uint.MaxValue"/>, trivially satisfies the expiry test, and silently drops
		/// the character out of combat. That is the state the teleport gate and the
		/// combat-logout hold both key off, so it reads as a combat-escape exploit rather than a
		/// clock glitch.
		/// </para>
		/// <para>
		/// The regression is not hypothetical. <c>ResolveCurrentCombatTick</c> prefers the
		/// owner's replicate tick, which in client-side prediction runs AHEAD of the server's
		/// local tick; the moment ownership is removed — which is exactly what starting a
		/// combat-logout linger does — <c>IsController</c> flips true on the server and the
		/// resolver falls back to that slower local tick. A client hitch or a reconnect moves it
		/// backwards the same way.
		/// </para>
		/// <para>
		/// Re-baselining rather than expiring means the character stays in combat and the window
		/// is measured afresh from the new domain, so an ownership handover costs the player a
		/// fresh combat window instead of instantly clearing their combat state.
		/// </para>
		/// </remarks>
		/// <param name="currentTick">The tick to evaluate against.</param>
		/// <param name="combatDurationTicks">Ticks of inactivity before combat ends.</param>
		/// <param name="lastCombatTick">Tick of the last combat action; re-baselined on regression.</param>
		/// <returns>What the caller should do about this tick.</returns>
		public static CombatTimerStep EvaluateCombatTimer(uint currentTick, uint combatDurationTicks, ref uint lastCombatTick)
		{
			if (currentTick < lastCombatTick)
			{
				lastCombatTick = currentTick;
				return CombatTimerStep.Rebaselined;
			}

			return currentTick - lastCombatTick >= combatDurationTicks
				? CombatTimerStep.Expired
				: CombatTimerStep.Continue;
		}

		/// <summary>
		/// Resolves the tick the combat timer is stamped and evaluated in: always the LOCAL tick.
		/// </summary>
		/// <remarks>
		/// One domain, not "the best available". This used to prefer the replicate-domain snapshot
		/// and fall back to the local tick, which meant the domain depended on where the call came
		/// from — <c>EnterCombat</c> reached from inside a replicate (a buff's damage-over-time tick)
		/// stamped a replicate tick, while the same call from an ability object's own tick
		/// callback stamped whichever snapshot happened to be set. Worse, the expiry check in
		/// the combat tick read the same resolver, so which domain it compared against was
		/// decided by whether this behaviour's tick callback ran before or after
		/// <c>CharacterPredictionController</c>'s — i.e. by component order on the prefab.
		/// <para>
		/// The two domains differ on the server by the client's queued-input depth, so mixing them
		/// shortened a lagging player's combat window by exactly that much. The local tick is the
		/// right one here: the combat timer is a server-side wall-clock-ish window, not part of the
		/// replayed simulation, and nothing reconciles it.
		/// </para>
		/// </remarks>
		private uint ResolveCurrentCombatTick()
		{
			// By reference: read for every blow and every ending fight, and a character never outlives its server's clock.
			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			if (networkLoopManager is not null)
			{
				return networkLoopManager.Tick;
			}
			if (predictionController is not null &&
				predictionController.CurrentLocalTickSnapshot != NetworkLoopManager.UnsetTick)
			{
				return predictionController.CurrentLocalTickSnapshot;
			}
			return NetworkLoopManager.UnsetTick;
		}

		/// <summary>
		/// Enters combat state, refreshing the timer. Sets <see cref="CharacterFlags.IsInCombat"/>
		/// and records the current tick. Safe to call every combat action — repeated calls
		/// within the combat window simply refresh the expiry.
		/// </summary>
		public void EnterCombat()
		{
			if (Character == null)
			{
				return;
			}

			/* Server only, and never from a replay.
			 *
			 * The owning client reaches this through its predicted damage-over-time ticks, and a
			 * reconcile replays those — so a replayed tick stamped lastCombatTick with a tick in the
			 * PAST and the client's combat state expired earlier than the server's. Combat state is
			 * server-authoritative (it reaches other peers through the death/vitals broadcasts), so
			 * the client has no business advancing or rewinding it locally. */
			if (!base.IsServerStarted)
			{
				return;
			}

			uint currentTick = ResolveCurrentCombatTick();
			if (currentTick == NetworkLoopManager.UnsetTick)
			{
				// No tick source available (NetworkLoopManager not yet wired, prediction
				// controller not present). Defer combat entry until the first tick
				// where ResolveCurrentCombatTick returns a valid value.
				return;
			}

			lastCombatTick = currentTick;

			if (!combatTimerActive)
			{
				combatTimerActive = true;
				Character.EnableFlags(CharacterFlags.IsInCombat);
				BroadcastCombatState(true);
				CombatTickList.Join(this);
				// An NPC napping out of the tick (nobody near, nothing to do) fights from now on.
				predictionController?.WakeServerStep();
			}
		}

		// ───── Loot Contribution ────────────────────────────────────────────

		/// <summary>
		/// Resolves the character that should actually be credited for an action.
		/// </summary>
		/// <remarks>
		/// A pet's kills belong to its owner, and nothing that is not ultimately a player can be
		/// credited at all — loot rights exist to decide who may open a window, and an NPC has no
		/// window to open. Returning null is the normal answer for NPC-on-NPC combat.
		/// </remarks>
		/// <param name="contributor">The character that performed the action.</param>
		/// <returns>The player to credit, or null when no player is responsible.</returns>
		private static IPlayerCharacter ResolveContributionCredit(ICharacter contributor)
		{
			if (contributor == null)
			{
				return null;
			}

			if (contributor is IPlayerCharacter player)
			{
				return player;
			}

			/* A pet is an NPC, so without this it would be discarded by the test above and a
			 * hunter who killed something entirely through their pet would earn no loot rights on
			 * their own kill. */
			if (contributor is NPC companion && companion.CompanionOwner != null)
			{
				return companion.CompanionOwner as IPlayerCharacter;
			}

			return null;
		}

		/// <summary>
		/// Resolves the character a kill should be attributed to.
		/// </summary>
		/// <remarks>
		/// The mirror of <see cref="ResolveContributionCredit"/> for the kill itself. It differs
		/// in one way: this one falls back to the killer rather than to null, because an NPC
		/// killing another NPC still legitimately runs its own kill triggers — there is simply
		/// no loot window involved.
		/// </remarks>
		/// <param name="killer">The character that landed the killing blow.</param>
		/// <returns>The character to credit, or null when there was no killer.</returns>
		private static ICharacter ResolveKillCredit(ICharacter killer)
		{
			if (killer is NPC companion && companion.CompanionOwner != null)
			{
				return companion.CompanionOwner;
			}

			return killer;
		}

		/// <inheritdoc />
		public void RecordCombatContribution(ICharacter contributor, CombatContributionKind kind)
		{
			// Contribution decides loot rights, so it is authoritative state and is tracked only
			// where loot is granted. A client tracking it would just be building a list nothing reads.
			if (!base.IsServerStarted)
			{
				return;
			}

			IPlayerCharacter credit = ResolveContributionCredit(contributor);
			if (credit == null || ReferenceEquals(credit, Character))
			{
				return;
			}

			if (!credit.TryGet(out ICharacterDamageController creditDamageController))
			{
				return;
			}
			CharacterDamageController creditController = creditDamageController as CharacterDamageController;

			contributors ??= new Dictionary<long, ContributorEntry>();

			/* First credit wins. Overwriting would let a stray debuff late in a fight relabel a
			 * contributor who had been hitting the target since the pull — which matters only for
			 * diagnostics today, but silently rewriting recorded history is not worth the saving
			 * of a dictionary probe. */
			if (!contributors.ContainsKey(credit.ID))
			{
				contributors[credit.ID] = new ContributorEntry()
				{
					Controller = creditController,
					Kind = kind,
				};
			}

			if (creditController != null)
			{
				creditController.contributionTargets ??= new HashSet<CharacterDamageController>();
				creditController.contributionTargets.Add(this);
			}
		}

		/// <inheritdoc />
		public void PropagateCombatContribution(ICharacter supporter)
		{
			if (!base.IsServerStarted ||
				contributionTargets == null ||
				contributionTargets.Count < 1)
			{
				return;
			}

			IPlayerCharacter credit = ResolveContributionCredit(supporter);
			if (credit == null || ReferenceEquals(credit, Character))
			{
				// Self-healing earns nothing new: the healer is already on every list this
				// character is on, which is precisely the set being iterated below.
				return;
			}

			/* Snapshot before iterating. RecordCombatContribution writes into the SUPPORTER's
			 * contributionTargets rather than this one, so the collection being walked is not the
			 * one being mutated — but that is a property of the current call graph rather than of
			 * the data structure, and a buffered walk costs nothing to make it unconditional. */
			List<CharacterDamageController> victims = CopyScratch<ContributionScratch>.Value.Victims;
			victims.Clear();
			victims.AddRange(contributionTargets);

			for (int i = 0; i < victims.Count; ++i)
			{
				CharacterDamageController victim = victims[i];
				if (victim == null)
				{
					continue;
				}
				victim.RecordCombatContribution(supporter, CombatContributionKind.Healing);
			}

			victims.Clear();
		}

		/// <inheritdoc />
		public bool TryConsumeContributors(out List<long> contributorIDs)
		{
			if (contributors == null || contributors.Count < 1)
			{
				contributorIDs = null;
				ClearCombatContributions();
				return false;
			}

			contributorIDs = new List<long>(contributors.Keys);
			ClearCombatContributions();
			return true;
		}

		/// <inheritdoc />
		public bool HasCombatContributor(long characterID)
		{
			return contributors != null && contributors.ContainsKey(characterID);
		}

		/// <inheritdoc />
		public void ClearCombatContributions()
		{
			/* Both directions, and each from the side that owns the reference. Clearing only this
			 * character's own dictionary would leave every contributor still holding a link back
			 * to it, so a later heal would push credit onto a corpse whose rights had already been
			 * handed out — and, on a pooled NPC, onto whatever creature next occupied the slot. */
			if (contributors != null)
			{
				foreach (ContributorEntry entry in contributors.Values)
				{
					entry.Controller?.contributionTargets?.Remove(this);
				}
				contributors.Clear();
			}

			if (contributionTargets != null)
			{
				// Character can be null while the behaviour is being torn down; without an ID
				// there is nothing to remove and the far side's entry is cleared by its own reset.
				long selfID = Character != null ? Character.ID : 0;
				if (selfID != 0)
				{
					foreach (CharacterDamageController victim in contributionTargets)
					{
						victim?.contributors?.Remove(selfID);
					}
				}
				contributionTargets.Clear();
			}
		}

		// ───── Death Replication ────────────────────────────────────────────

		/// <summary>
		/// Tells observers this character has just died so they can pose it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Death was previously invisible to everyone except the dying player. <see cref="Kill"/>
		/// runs only on the server, and <c>TriggerDeath</c> compiles out of server builds, so the
		/// only thing that ever posed a corpse was <c>RestorePoseForCurrentState</c> reading
		/// <see cref="CharacterFlags.IsDead"/> out of a spawn payload — which covers a client that
		/// arrives after the death and nobody who was already watching. An NPC killed in front of
		/// a player simply stopped moving, upright.
		/// </para>
		/// <para>
		/// State, not a message: the component's <see cref="CharacterDamageControllerComponent.Dead"/> member. Late observers
		/// are spawned with it, and a pooled NPC's next creature is written its own value at its server start
		/// (<see cref="OnStartServer"/>).
		/// </para>
		/// </remarks>
		/// <param name="dead">True on death, false when the character is revived.</param>
		/// <summary>
		/// Announces a combat-state transition locally and to this character's observers.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Raised locally before the write, because a member's change reaches clients only (a host's server reads nothing
		/// back, <see cref="OnComponentMembersChanged"/>) — without it the server would announce a transition it never raised
		/// on itself, and anything server-side listening would miss it.
		/// </para>
		/// <para>
		/// <b>To every observer INCLUDING the owner, and in both sync modes</b> — the two departures
		/// from the observer-push pattern next to it, and both are deliberate.
		/// <c>CharacterFlags</c> is not part of the reconcile, and a client takes the character's own flags only once, as it
		/// links, so neither gives observers this transition by another route. The owner is included because the flag drives
		/// its own combat UI and its regeneration rate, and the server is the authority on when its timer expired.
		/// </para>
		/// </remarks>
		/// <param name="inCombat">True on entering combat, false on leaving.</param>
		private void BroadcastCombatState(bool inCombat)
		{
			// After the pass when a pass is working this copy: nothing in a copy's tick listens to the announcement.
			CopyOutbox.Post(announceCombatState, new StateAnnouncement { Of = this, On = inCombat });
		}

		/// <summary>A combat or death state on its way to this character's observers.</summary>
		private struct StateAnnouncement
		{
			public CharacterDamageController Of;
			public bool On;
		}

		private static readonly Action<StateAnnouncement> announceCombatState = state => state.Of.AnnounceCombatState(state.On);
		private static readonly Action<StateAnnouncement> sendDeathState = state => state.Of.SendDeathState(state.On);

		private void AnnounceCombatState(bool inCombat)
		{
			ICharacterDamageController.OnCombatStateChanged?.Invoke(Character, inCombat);
			SendCombatState(inCombat);
		}

		/// <summary>
		/// Server: writes the combat state to the component every observer receives, the owner included. On the main thread
		/// (<see cref="AnnounceCombatState"/> is posted); an equal write sends nothing.
		/// </summary>
		private void SendCombatState(bool inCombat)
		{
			CharacterDamageControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.InCombat.Value = inCombat;
		}

		private void BroadcastDeathState(bool dead)
		{
			ApplyDeathState(dead);
			CopyOutbox.Post(sendDeathState, new StateAnnouncement { Of = this, On = dead });
		}

		/// <summary>
		/// Server: writes the death state to the component every observer receives, the owner included. On the main thread
		/// (<see cref="BroadcastDeathState"/> posts it); an equal write sends nothing.
		/// </summary>
		private void SendDeathState(bool dead)
		{
			CharacterDamageControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Dead.Value = dead;
		}

		/// <summary>Applies a death state locally, on the server or on a receiving client.</summary>
		/// <remarks>
		/// Applied locally by the server before the write, because the member's change reaches clients only — without this
		/// the server would send a death it never applied to itself. A client applies it from the component
		/// (<see cref="ReadState"/>).
		/// </remarks>
		private void ApplyDeathState(bool dead)
		{
			if (Character == null)
			{
				return;
			}

			if (dead)
			{
				Character.EnableFlags(CharacterFlags.IsDead);
			}
			else
			{
				Character.DisableFlags(CharacterFlags.IsDead);
			}

			if (Character.TryGet(out ICharacterAnimationController animationController))
			{
				if (dead)
				{
					animationController.TriggerDeath();
				}
				else
				{
					animationController.ResetDeath();
				}
			}
		}

		// ───── Damage / Resistance ──────────────────────────────────────────

		/// <summary>
		/// Applies resistance modifiers to the damage amount for the target character.
		/// Subtracts the target's resistance value from the incoming damage and clamps the result.
		/// <para>
		/// If <paramref name="target"/> has no <see cref="ICharacterAttributeController"/> or
		/// <paramref name="damageAttribute"/> is null, the resistance lookup is skipped and the
		/// original <paramref name="amount"/> is returned unchanged — absence of resistance
		/// metadata means untyped damage, not immunity.
		/// </para>
		/// </summary>
		/// <param name="target">The character receiving damage.</param>
		/// <param name="amount">The base damage amount.</param>
		/// <param name="damageAttribute">The damage type being applied.</param>
		/// <returns>The modified damage amount after resistance is applied.</returns>
		public int ApplyModifiers(ICharacter target, int amount, DamageAttributeTemplate damageAttribute)
		{
			const int MIN_DAMAGE = 0;
			const int MAX_DAMAGE = 999999;

			if (target == null || damageAttribute == null)
			{
				return amount;
			}

			// A race immune to this damage takes none of it, whatever its resistances (a fire race in lava).
			RaceTemplate race = RaceTemplate.Of(target);
			if (race != null && race.IsImmuneTo(damageAttribute))
			{
				return MIN_DAMAGE;
			}

			// No attribute controller means no resistance stats — pass through at full value.
			// Returning 0 here would make the character silently invulnerable, which is wrong.
			if (!target.TryGet(out ICharacterAttributeController attributeController))
			{
				return amount;
			}

			// Resistance may be null for damage types that intentionally bypass all resistance
			// (environmental hazards, true damage, etc.). Guard before accessing .ID to prevent NPE.
			if (damageAttribute.Resistance != null &&
				attributeController.TryGetAttribute(damageAttribute.Resistance.ID, out CharacterAttribute resistance))
			{
				amount = (amount - resistance.FinalValue).Clamp(MIN_DAMAGE, MAX_DAMAGE);
			}
			return amount;
		}

		/// <summary>A blow for the streaming registry, which every copy shares.</summary>
		private struct Blow
		{
			public NetworkSystemObject Attacker;
			public NetworkSystemObject Victim;
		}

		/// <summary>
		/// Records a blow with the registry. Posted: the registry acts on it in its post tick, and the only thing that reads it
		/// sooner, who wants a character's live resources, is asked from the outbox too
		/// (<c>CharacterAttributeController.SendObservedResources</c>), behind every blow posted before it.
		/// </summary>
		private static readonly Action<Blow> noteBlow = blow => ObserverStreamingRegistry.NoteBlow(blow.Attacker, blow.Victim);

		/// <summary>
		/// Applies damage to this character from an attacker. Handles resistance calculation,
		/// kill detection, combat state, and ECA trigger dispatch. Does nothing if the character
		/// is immortal, evading (an NPC walking home after a leash, see
		/// <see cref="INPCBrain.IsEvading"/>) or already dead. An immortal or evading refusal is
		/// reported to the attacker as <see cref="CombatEventKind.Immune"/> or
		/// <see cref="CombatEventKind.Evade"/> (<see cref="TryResolveRefusalReport"/>).
		/// Resistance-reduced damage below 1 is silently discarded.
		/// </summary>
		/// <param name="attacker">The character dealing damage, or null for environmental damage.</param>
		/// <param name="amount">Base damage before resistance is applied.</param>
		/// <param name="damageAttribute">The damage type; determines which resistance stat is checked.</param>
		/// <param name="ignoreAchievements">If true, suppresses ECA trigger dispatch for this hit.</param>
		/// <param name="periodic">True for a DoT tick — reported as <see cref="CombatEventKind.PeriodicDamage"/>. See <see cref="IDamageable.Damage"/>.</param>
		/// <returns>The post-resistance, post-mitigation amount that landed; zero when nothing did. See <see cref="IDamageable.Damage"/>.</returns>
		public int Damage(ICharacter attacker, int amount, DamageAttributeTemplate damageAttribute, bool ignoreAchievements = false, bool periodic = false)
		{
			/* An evading NPC is refused exactly as an immortal one is: before resistance, combat
			 * entry, contribution, the landed-damage report and the OnDamaged event, so the hit
			 * raises no threat and moves no bar anywhere. What it does raise is a REFUSAL report to
			 * the attacker alone — "Evade" or "Immune". The brain exists only on the server, so for
			 * an evade the caster's client predicted the hit and drew its number, and without the
			 * report that number simply greyed out a second later as if the hit had been lost; for
			 * an immortal target the client refused too and drew nothing, and the word is all the
			 * attacker learns. */
			if (Immortal || IsEvading())
			{
				ReportRefusal(attacker, damageAttribute);
				return 0;
			}

			/* Only who the attacker may harm (HarmRule): an enemy, or anyone while either side's aggression is on. Every
			 * damage source passes here, so no ability needs an authored condition to spare its caster's friends — none of
			 * the shipped ones had one, and every hit landed on neutrals, allies, party and guild alike. Refused as silently
			 * as a miss: no threat, no combat entry, no number. */
			if (!HarmRule.Allows(attacker, Character))
			{
				return 0;
			}

			if (ResourceInstance == null)
			{
				return 0;
			}

			// We are already dead.
			if (ResourceInstance.CurrentValue <= 0.0f)
			{
				return 0;
			}

			amount = ApplyModifiers(Character, amount, damageAttribute);

			/* Block, after resistances and before anything is spent.
			 *
			 * Resistances are a property of the character sheet and negation is a property of what
			 * the character is DOING right now, so a shield that says "absorbs 500" absorbs 500 of
			 * the damage that was actually going to land rather than 500 of a number armour was
			 * about to reduce anyway.
			 *
			 * The pool is spent only where this peer simulates the DEFENDER's buffs. The caster's
			 * client reaches this method too (ApplyDamageAction predicts on the owner) and it holds
			 * real Buff instances for the peer it is hitting — so it can and should compute the
			 * reduction, and draw an honest blocked number, but it must never drain a pool it does
			 * not own. An absorb pool it cannot see the remainder of is the one case it will
			 * over-predict; the server's resource push corrects that on the next tick, which is the
			 * same bound every other predicted damage number carries. */
			amount = DamageMitigation.Negate(Character, attacker, amount, SimulatesOwnBuffEffects());

			/* A held guard (a Block ability) next, on what the buffs left: it takes its share off a blow from in front and
			 * charges stamina for it, or breaks when the stamina is not there. Never a periodic tick: a burn is not a blow. */
			if (!periodic)
			{
				int beforeGuard = amount;
				amount = DamageMitigation.Guard(Character, attacker, amount, SimulatesOwnBuffEffects());
#if !UNITY_SERVER
				// A fully guarded hit has no damage broadcast. Only the client resolving
				// this blow can hear the contact without adding a network message.
				if (amount < beforeGuard && base.IsClientStarted && Character.Transform != null)
				{
					CombatAudioEvents.Block(Character.Transform.position);
				}
#endif
			}

			/* A blow that would kill, from a side a relation spares (a duel opponent), leaves the defender standing on
			 * what is left of its last point instead: a duel is won, never killed. Decided on what actually lands, after
			 * every reduction, so a blow the guard would have stopped anyway is not counted as the finishing one. The
			 * caster's client predicts the same clamp from the same relation, so its number agrees with the server's. */
			IHarmRelation sparedBy = null;
			if (amount >= 1 && amount >= ResourceInstance.CurrentValue && HarmRule.TrySpare(attacker, Character, out sparedBy))
			{
				amount = Mathf.Max(0, Mathf.CeilToInt(ResourceInstance.CurrentValue) - 1);
			}

			if (amount < 1)
			{
				/* A fully blocked hit still ENGAGES. Standing behind a shield does not mean nobody
				 * attacked you, and returning before EnterCombat would let a blocking player leave
				 * combat, regenerate and expire the attacker's loot rights mid-fight. Nothing else
				 * runs: no damage was dealt, so there is no combat event, no contribution and no
				 * death check.
				 *
				 * But it is an attack, and threat hears it (OnAttackAbsorbed): a pet defends its owner and an NPC answers.
				 * A wolf's 5-point Punch against 5 Armor used to raise nothing, so the player's pet never moved. */
				RaiseAttackAbsorbed(attacker);
				EnterCombat();
				if (attacker != null && base.IsServerStarted)
				{
					CopyOutbox.Post(noteBlow, new Blow { Attacker = attacker.NetworkObject, Victim = base.NetworkObject });
				}
				if (attacker != null &&
					attacker.TryGet(out ICharacterDamageController blockedAttackerDamageController))
				{
					blockedAttackerDamageController.EnterCombat();
				}
				HarmRule.NoteSpared(sparedBy, attacker, Character);
				return 0;
			}
			ResourceInstance.Consume(amount);

			// Enter combat: both defender (self) and attacker.
			EnterCombat();
			if (attacker != null &&
				attacker.TryGet(out ICharacterDamageController attackerDamageController))
			{
				attackerDamageController.EnterCombat();
			}

			/* Recorded after the damage has actually landed, so the early returns above — immortal,
			 * already dead, fully resisted — do not hand out loot rights for a hit that did
			 * nothing. */
			RecordCombatContribution(attacker, CombatContributionKind.Damage);

			/* Both sides see each other now, whatever the crowd: a player struck by something outside its view gets the
			 * attacker spawned on this server's next post tick rather than at the next visibility pass. */
			if (attacker != null && base.IsServerStarted)
			{
				CopyOutbox.Post(noteBlow, new Blow { Attacker = attacker.NetworkObject, Victim = base.NetworkObject });
			}

			/* Queued for this tick's observer message before the local event, because the local
			 * event no longer reaches anybody's floating text — see QueueCombatEvent. Periodic
			 * ticks report under their own kind so they coalesce and pair separately from the
			 * direct hits the caster's client actually predicted. */
			QueueCombatEvent(attacker, periodic ? CombatEventKind.PeriodicDamage : CombatEventKind.Damage, damageAttribute, amount);

			/* Suppressed on a replayed tick along with the triggers below.
			 *
			 * This used to fire ahead of the ignoreAchievements guard, so a reconcile that replayed
			 * ten ticks re-raised every damage-over-time tick inside them, and anything listening —
			 * the client's floating combat text most visibly — repeated the whole burst on every
			 * reconcile. Server-side listeners (party meters, pets, aggression) are unaffected by
			 * the move: the server never replays. */
			if (!ignoreAchievements)
			{
				ICharacterDamageController.OnDamaged?.Invoke(attacker, Character, amount, damageAttribute);
			}

			if (!ignoreAchievements)
			{
				// Invoke attacker's OnDamage triggers (e.g. achievements for dealing damage)
				// Event data only when a list has triggers: this runs for every hit and DoT tick, and most lists are empty.
				if (attacker != null &&
					attacker.TryGet(out ICharacterDamageController attackerDamage) &&
					Trigger.WouldDispatch(attackerDamage.OnDamageTriggers))
				{
					InvokeDamageTriggers(attackerDamage.OnDamageTriggers, ref dealtDamageEvent, ref dealtDamageEventInUse, attacker, Character, amount, damageAttribute);
				}

				// Invoke defender's OnDamaged triggers (e.g. achievements for receiving damage)
				if (Trigger.WouldDispatch(OnDamagedTriggers))
				{
					InvokeDamageTriggers(OnDamagedTriggers, ref takenDamageEvent, ref takenDamageEventInUse, Character, attacker, amount, damageAttribute);
				}
			}

			// Check if we died after taking damage.
			if (ResourceInstance.CurrentValue <= 0.0f)
			{
				Kill(attacker);
			}
			else
			{
				HarmRule.NoteSpared(sparedBy, attacker, Character);
			}

			/* The number that landed — the exact value QueueCombatEvent put in the server's report,
			 * so a predicted label drawn from this return can never disagree with the report that
			 * later confirms it. */
			return amount;
		}

		/// <summary>
		/// Kills this character. Handles faction rewards, ECA triggers, ability cancellation,
		/// death animation, and the OnKilled event. Buff removal and pet despawning are handled
		/// by the server-side OnKilled subscriber (CharacterSystem.Connection.cs).
		/// </summary>
		/// <param name="killer">The character responsible for the kill, or null for non-player kills.</param>
		public void Kill(ICharacter killer)
		{
			if (Immortal) return;
			if (!base.IsServerStarted) return;

			/* No health resource means there is nothing this death could be the end of.
			 *
			 * Damage already refuses on a null ResourceInstance, so a misconfigured entity could
			 * not be worn down — but Kill never consulted it, so the same entity could still be
			 * killed outright and run the whole death path: flagged dead, OnKilled dispatched, ECA
			 * triggers fired and, for an NPC, a corpse built and a loot table rolled. A corpse for
			 * something that was never alive. Refusing here mirrors the guard Damage has and keeps
			 * the two paths agreeing about what a health-less entity can have happen to it. */
			if (ResourceInstance == null) return;

			// Already dead — prevent duplicate OnKilled events and ECA triggers.
			if (Character.IsFlagged(CharacterFlags.IsDead)) return;

			/* Set the flag the guard above reads, here, rather than trusting a subscriber to do
			 * it. CharacterSystem's OnKilled handler sets it for players and for players only, so
			 * an NPC never carried it: the guard was permanently false for every NPC in the game
			 * and a second Kill call ran the whole death path again — duplicate OnKilled, duplicate
			 * ECA triggers, and with corpse looting, a second roll of the loot table. It also has
			 * to be set before the subscribers run, because NPC.Despawn is one of them and the
			 * corpse it creates is only correct for something already marked dead. */
			Character.EnableFlags(CharacterFlags.IsDead);

			/* The dead are at zero health, however they died. Damage only gets here with nothing left, but a death that
			 * was not damage (an operator's kill, a fall into a cloud world's deck) found the health still standing, and
			 * left a corpse that was alive to everything reading the value rather than the flag: KCCPlayer handed it its
			 * controls back, regeneration kept ticking, and Revive, which ADDS its amount on the understanding that the dead
			 * are at zero, topped up a pool that was never emptied. After the flag, so anything the change notifies finds
			 * the character already dead. */
			if (ResourceInstance.CurrentValue > 0.0f)
			{
				ResourceInstance.SetCurrentValue(0.0f);
			}

			/* Clear combat state on death — and TELL the clients. The timer-expiry path can never
			 * fire for this engagement once the timer is cleared here, and that path was the only
			 * sender of InCombat=false: every client that saw this character enter combat kept its
			 * IsInCombat flag set on the corpse, through revive, until the character's NEXT fight
			 * ended by timer. Guarded so a character killed outside combat broadcasts nothing. */
			bool wasInCombat = Character.IsFlagged(CharacterFlags.IsInCombat);
			combatTimerActive = false;
			Character.DisableFlags(CharacterFlags.IsInCombat);
			if (wasInCombat)
			{
				BroadcastCombatState(false);
			}

			/* Credit the owner, not the pet.
			 *
			 * Quest objectives, achievements and faction gains are all driven off the killer's
			 * OnKillTriggers, and a pet is an NPC whose prefab carries none — so a player who
			 * killed something entirely through their pet advanced no quest, earned no
			 * achievement and gained no standing. FactionController also refuses adjustments for
			 * anything that is an NPC, so even a pet with triggers configured could not have
			 * earned the standing. Loot rights already resolved through to the owner
			 * (ResolveContributionCredit); this is the other half of the same rule. */
			ICharacter creditedKiller = ResolveKillCredit(killer);
			if (creditedKiller != null)
			{
				if (creditedKiller.TryGet(out IFactionController fc) &&
					Character.TryGet(out IFactionController dfc))
					fc.AdjustFaction(dfc, 0.01f, 0.01f);

				if (creditedKiller.TryGet(out ICharacterDamageController kdc))
					Trigger.InvokeAll(kdc.OnKillTriggers, new EventData(creditedKiller, Character));
			}

			Trigger.InvokeAll(OnKilledTriggers, new EventData(Character, killer));

			if (base.IsServerStarted && Character.TryGet(out IAbilityController ac))
				ac.Cancel();

			/* Death is a full reset: every cooldown goes with it. Resurrection is therefore a
			 * way to wipe a long cooldown, deliberately — the cost of dying is what discourages
			 * it. Server-authoritative: the owner learns of it through the next cooldown
			 * reconcile, whose restore raises OnRemoveCooldown for every entry that vanished, so
			 * the hotkey bar clears without a separate message. */
			if (base.IsServerStarted && Character.TryGet(out ICooldownController cooldowns))
				cooldowns.Clear();

			if (Character.TryGet(out ICharacterAnimationController anim))
				anim.TriggerDeath();

			// Observers pose the corpse from here; the owner and late joiners are covered by the
			// death broadcast and the spawn payload respectively.
			BroadcastDeathState(true);

			InvokeKilledIsolated(killer, Character);
		}

		/// <summary>
		/// Raises <see cref="ICharacterDamageController.OnKilled"/>, invoking each subscriber
		/// independently so one failure cannot suppress the rest.
		/// </summary>
		/// <remarks>
		/// A plain multicast invoke abandons the remainder of the list at the first exception.
		/// That is unusually costly for this event: its subscribers are the scene server's
		/// <c>CharacterSystem</c> — which sends the client its <c>DeathBroadcast</c> — plus the pet
		/// and arena systems and the AI's <c>AggressionDispatcher</c>, whose one subscription serves
		/// every NPC's threat table. A single throwing handler could therefore stop a player ever
		/// being told they died, leaving them with no death dialog and no way to respawn.
		/// <para>
		/// The re-entry guard does not depend on any of them: <see cref="Kill"/> sets
		/// <see cref="CharacterFlags.IsDead"/> itself before this runs.
		/// </para>
		/// <para>
		/// Applied here and not to <c>OnDamaged</c>/<c>OnHealed</c> deliberately.
		/// <see cref="Delegate.GetInvocationList"/> allocates an array per call, which is
		/// acceptable for a death and not for something raised on every hit.
		/// </para>
		/// </remarks>
		private static void InvokeKilledIsolated(ICharacter killer, ICharacter victim)
		{
			Action<ICharacter, ICharacter> handler = ICharacterDamageController.OnKilled;
			if (handler == null)
			{
				return;
			}

			Delegate[] subscribers = handler.GetInvocationList();
			for (int i = 0; i < subscribers.Length; ++i)
			{
				try
				{
					((Action<ICharacter, ICharacter>)subscribers[i]).Invoke(killer, victim);
				}
				catch (Exception ex)
				{
					Log.Error("CharacterDamageController",
						$"An OnKilled subscriber threw while handling the death of {victim?.ID}: {ex}");
				}
			}
		}

		/// <summary>
		/// Heals this character by the specified amount. Events and ECA triggers are only
		/// fired when healing actually changes the resource value; healing a dead character,
		/// healing for zero, or attempting to heal a full-health character are all silent no-ops.
		/// If the target is in combat, the healer also enters combat.
		/// </summary>
		/// <param name="healer">The character providing the healing, or null.</param>
		/// <param name="amount">The amount to heal.</param>
		/// <param name="ignoreAchievements">If true, suppresses ECA trigger dispatch.</param>
		public int Heal(ICharacter healer, int amount, bool ignoreAchievements = false, bool periodic = false)
		{
			/* A character at zero health is dead and cannot be healed — only revived.
			 *
			 * The test is the health value rather than CharacterFlags.IsDead on purpose. This
			 * runs in the prediction path, and Flags travels only in the spawn payload and is
			 * never re-synced, so a client's copy is stale from the first death onward; gating
			 * on it here would make client and server disagree about every later heal. The
			 * health value is replicated each reconcile, so both sides agree.
			 *
			 * That equivalence is only sound because nothing else raises health off zero
			 * behind this guard: Revive is the single sanctioned route (and it clears the dead
			 * flag), CompleteHeal applies the same zero test, and regeneration is skipped
			 * entirely while health is depleted — see CharacterAttributeController.Regenerate. */
			if (ResourceInstance == null || ResourceInstance.CurrentValue <= 0.0f)
			{
				return 0;
			}

			float valueBefore = ResourceInstance.CurrentValue;
			ResourceInstance.Gain(amount);

			// Suppress events if nothing actually changed (amount == 0 or resource was already full).
			// Firing OnHealed/achievement triggers for 0-effective healing wastes ECA evaluation
			// and can cause false achievement awards.
			if (ResourceInstance.CurrentValue <= valueBefore)
			{
				return 0;
			}

			// Enter combat: the healed target always enters combat.
			// Capture combat state BEFORE EnterCombat so we know if the defender
			// was already fighting — the healer only joins an existing combat.
			bool defenderWasInCombat = combatTimerActive;
			EnterCombat();

			// If the healer is healing someone who is already in combat, the healer also enters combat.
			if (healer != null && defenderWasInCombat &&
				healer.TryGet(out ICharacterDamageController healerDamageController))
			{
				healerDamageController.EnterCombat();
			}

			/* Healing earns loot rights on everything the healed character is fighting. Gated on
			 * the target already being in combat for the same reason the healer's own combat entry
			 * is: topping someone up between pulls is not participation in a kill. */
			if (healer != null && defenderWasInCombat)
			{
				PropagateCombatContribution(healer);
			}

			// See the matching call in Damage for why this precedes the local event.
			QueueCombatEvent(healer, periodic ? CombatEventKind.PeriodicHeal : CombatEventKind.Heal, null, amount);

			// Suppressed on a replayed tick for the same reason as the damage path above.
			if (!ignoreAchievements)
			{
				ICharacterDamageController.OnHealed?.Invoke(healer, Character, amount);
			}

			if (!ignoreAchievements)
			{
				// Invoke healer's OnHeal triggers (e.g. achievements for healing)
				// Event data only when a list has triggers, as on the damage path.
				if (healer != null &&
					healer.TryGet(out ICharacterDamageController healerDamage) &&
					Trigger.WouldDispatch(healerDamage.OnHealTriggers))
				{
					InvokeHealTriggers(healerDamage.OnHealTriggers, ref givenHealEvent, ref givenHealEventInUse, healer, Character, amount);
				}

				// Invoke healed character's OnHealed triggers (e.g. achievements for being healed)
				if (Trigger.WouldDispatch(OnHealedTriggers))
				{
					InvokeHealTriggers(OnHealedTriggers, ref takenHealEvent, ref takenHealEventInUse, Character, healer, amount);
				}
			}

			/* The amount QueueCombatEvent reported — the raw request, since the report carries the
			 * requested heal rather than the clipped delta. Returning the same number keeps a
			 * predicted label identical to the report that confirms it. */
			return amount;
		}

		/// <summary>
		/// Fully restores this character's health resource to its maximum (final) value.
		/// Does nothing if the character is dead.
		/// </summary>
		public void CompleteHeal()
		{
			// Server-authoritative, like Kill. Every current caller is server-side; the guard stops
			// the next one from healing on a client and being corrected by the reconcile.
			if (!base.IsServerStarted)
			{
				return;
			}

			if (ResourceInstance != null && ResourceInstance.CurrentValue > 0.0f)
			{
				float toHeal = ResourceInstance.FinalValue - ResourceInstance.CurrentValue;
				ResourceInstance.Gain(toHeal);
			}
		}

		/// <inheritdoc />
		public void Revive(ICharacter resurrector, int amount)
		{
			// Server-authoritative, like Kill — see CompleteHeal.
			if (!base.IsServerStarted)
			{
				return;
			}

			if (ResourceInstance == null || amount <= 0) return;

			/* Clearing the flag is part of reviving, not a step callers are trusted to remember.
			 *
			 * It used to be done by the two CharacterSystem broadcast handlers and nowhere else,
			 * so any other caller — an ability's ApplyReviveAction, a future system revive —
			 * restored health while leaving CharacterFlags.IsDead set. That character is then
			 * alive to everything that tests health and dead to everything that tests the flag:
			 * Kill() early-returns on the flag, so it can never be killed again, while Heal()
			 * sees a non-zero value and starts working. Doing it here makes "has health" and
			 * "is not dead" impossible to disagree, whoever performs the revive. */
			Character.DisableFlags(CharacterFlags.IsDead);

			// Gain bypasses Heal() dead-character guard -- works on CurrentValue == 0.
			ResourceInstance.Gain(amount);

			// Reset death animation on the client.
			if (Character.TryGet(out ICharacterAnimationController animController))
			{
				animController.ResetDeath();
			}

			// Observers are holding the death pose from BroadcastDeathState(true); without the
			// matching clear, a resurrected character stands up on its own screen and stays a
			// corpse on everyone else's.
			if (base.IsServerStarted)
			{
				BroadcastDeathState(false);
			}

			// Fire ECA resurrect triggers.
			if (resurrector != null)
			{
				Trigger.InvokeAll(onResurrectTriggers, new EventData(resurrector, Character));
			}
			Trigger.InvokeAll(onResurrectedTriggers, new EventData(Character, resurrector));

			ICharacterDamageController.OnResurrected?.Invoke(resurrector, Character);
		}

		/// <summary>
		/// Clears the cached health resource attribute reference and combat state
		/// so it is re-resolved on the next access. Prevents a stale object reference
		/// if the <see cref="CharacterAttributeController"/> is re-initialized
		/// (character pooling, hot-reload, or any scenario where attribute instances
		/// are recreated).
		/// </summary>
		public override void ResetState(bool asServer)
		{
			/* Before base.ResetState, which is where Character is liable to be dropped — the
			 * cleanup needs the character ID to unhook this controller from the far side of every
			 * contribution link. */
			ClearCombatContributions();

			base.ResetState(asServer);
			resourceInstance = null;
			/* Re-armed with the cache it guards. A pooled object respawns as a different character,
			 * and leaving this set would suppress the new occupant's own misconfiguration behind a
			 * flag raised by the previous one. */
			loggedMissingResource = false;
			combatTimerActive = false;
			lastCombatTick = 0;
			Character?.DisableFlags(CharacterFlags.IsInCombat);
			/* Restore what the PREFAB authored, not false. Forcing false here silently un-immortalised
			 * every prefab authored Immortal (a training dummy, an invulnerable quest NPC) the first
			 * time its pooled instance was reused. Runtime changes still do not survive. */
			immortal = hasAuthoredImmortal ? authoredImmortal : immortal;
		}

		// ── Trigger event data, reused per hit ─────────────────────────────

		/* One instance per slot, reset for each hit exactly as a new one would be (see EventData.ResetEventData): a hit or a
		 * heal with triggers to run allocated two event datas and their dictionaries every time. A slot asked for while
		 * it is out (a trigger whose effect lands on this character again) gets a new instance. */
		private DamageEventData dealtDamageEvent;
		private bool dealtDamageEventInUse;
		private DamageEventData takenDamageEvent;
		private bool takenDamageEventInUse;
		private HealEventData givenHealEvent;
		private bool givenHealEventInUse;
		private HealEventData takenHealEvent;
		private bool takenHealEventInUse;

		/// <summary>Runs damage triggers with what <c>new DamageEventData(initiator, target, amount, damageAttribute)</c> would carry.</summary>
		private static void InvokeDamageTriggers(List<Trigger> triggers, ref DamageEventData slot, ref bool slotInUse,
			ICharacter initiator, ICharacter target, int amount, DamageAttributeTemplate damageAttribute)
		{
			if (slotInUse)
			{
				Trigger.InvokeAll(triggers, new DamageEventData(initiator, target, amount, damageAttribute));
				return;
			}
			DamageEventData eventData = slot ??= new DamageEventData(initiator, target, amount, damageAttribute);
			eventData.Reuse(initiator, target, amount, damageAttribute);
			slotInUse = true;
			try
			{
				Trigger.InvokeAll(triggers, eventData);
			}
			finally
			{
				slotInUse = false;
			}
		}

		/// <summary>Runs heal triggers with what <c>new HealEventData(initiator, target, amount)</c> would carry.</summary>
		private static void InvokeHealTriggers(List<Trigger> triggers, ref HealEventData slot, ref bool slotInUse,
			ICharacter initiator, ICharacter target, int amount)
		{
			if (slotInUse)
			{
				Trigger.InvokeAll(triggers, new HealEventData(initiator, target, amount));
				return;
			}
			HealEventData eventData = slot ??= new HealEventData(initiator, target, amount);
			eventData.Reuse(initiator, target, amount);
			slotInUse = true;
			try
			{
				Trigger.InvokeAll(triggers, eventData);
			}
			finally
			{
				slotInUse = false;
			}
		}
	}

	/// <summary>
	/// A character's combat and death state (<see cref="CharacterDamageController"/>). The server writes it; every peer that observes the character receives it, the owner included.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One layer for the owner and the observers.</b> It goes to every observer, the owner included: the
	/// owner's combat UI and regeneration read the flag too, and the server is the authority on when its timer expired.
	/// </para>
	/// <para>
	/// The same two bits travel in <c>CharacterComponent.Flags</c> as spawn state, which a client takes only once, as the
	/// character links; these members carry every change after that.
	/// </para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	public partial class CharacterDamageControllerComponent : NetworkComponent, IMemberWriteValidator<bool>
	{
		/// <summary>True while the character is in combat (<see cref="CharacterFlags.IsInCombat"/>).</summary>
		public readonly NetworkMember<bool> InCombat = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>True while the character is dead (<see cref="CharacterFlags.IsDead"/>).</summary>
		public readonly NetworkMember<bool> Dead = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>True while an NPC is after an enemy (<see cref="ICharacterDamageController.IsEngaged"/>).</summary>
		public readonly NetworkMember<bool> Engaged = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}