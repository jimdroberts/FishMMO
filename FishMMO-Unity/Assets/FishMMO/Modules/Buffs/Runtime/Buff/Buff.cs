using System.Runtime.CompilerServices;
using Nucleus.Managers.NetworkLoop;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Represents a single instance of a buff applied to a character, tracking time, stacks, and template.
	/// All state is deterministic — timing is tick-based (<see cref="ExpiryTick"/>,
	/// <see cref="NextTickTick"/>) rather than float-second accumulators, eliminating
	/// floating-point drift across prediction ticks.
	/// </summary>
	public class Buff
	{
		/* No persistence version. A character's buffs are saved as one set with its character row
		 * and ordered by the row's version (CharacterData.Buffs); a per-instance counter could not
		 * order a set, because a buff re-applied after it ended starts counting again. */

		/// <summary>
		/// The absolute network tick at which this buff expires.
		/// A buff has expired when <c>(int)(currentTick - ExpiryTick) &gt;= 0</c>.
		/// Permanent buffs use <see cref="NetworkLoopManager.UnsetTick"/>.
		/// </summary>
		/// <remarks>A change tells the controller that holds the buff (<see cref="NoteChanged"/>).</remarks>
		public uint ExpiryTick
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get => expiryTick;
			set
			{
				if (expiryTick != value)
				{
					expiryTick = value;
					NoteChanged();
				}
			}
		}

		/// <summary>
		/// The absolute network tick at which the next <see cref="BaseBuffTemplate.OnTick"/>
		/// should fire. Advances by one tick-rate interval after each fire so missed
		/// intervals catch up without drifting the cadence to the late current tick.
		/// </summary>
		/// <remarks>A change tells the controller that holds the buff (<see cref="NoteChanged"/>).</remarks>
		public uint NextTickTick
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get => nextTickTick;
			set
			{
				if (nextTickTick != value)
				{
					nextTickTick = value;
					NoteChanged();
				}
			}
		}

		private uint expiryTick;
		private uint nextTickTick;

		/// <summary>
		/// The controller whose quiet-step proof read this buff's timers last (<see cref="ClaimTimers"/>), told of every change
		/// to them and to the per-step bookkeeping below; null until one has. Reference checks only: a destroyed controller
		/// told of a change is harmless.
		/// </summary>
		private BuffController timerOwner;

		/// <summary>
		/// Makes <paramref name="owner"/> the controller told of this buff's changes. One that held it before is told too, so a
		/// proof it made while the buff was its own is not trusted again; if it still holds the buff, its next look claims the
		/// buff back the same way, so neither holder can keep a proof the other's changes went unseen by.
		/// </summary>
		internal void ClaimTimers(BuffController owner)
		{
			BuffController previous = timerOwner;
			if (ReferenceEquals(previous, owner))
			{
				return;
			}
			timerOwner = owner;
			previous?.NoteBuffChanged();
		}

		/// <summary>Tells the owning controller that a timer or the per-step bookkeeping changed.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void NoteChanged()
		{
			timerOwner?.NoteBuffChanged();
		}

		/// <summary>
		/// The current number of stacks of this buff.
		/// </summary>
		public int Stacks;

		/// <summary>
		/// The number of ticks that have fired for this buff instance.
		/// Used by cumulative tick templates to track total applied modifiers for clean reversal.
		/// Serialized in payload for deterministic restoration.
		/// </summary>
		public int TickCount;

		/// <summary>
		/// Running sum of <c>(1 + Stacks)</c> for every tick that has fired on this buff instance.
		/// Tracks the exact cumulative multiplier applied by templates such as
		/// <see cref="AttributeTickBuffTemplate"/> so that <c>OnRemove</c> can reverse
		/// the precise total modifier regardless of how many times <see cref="Stacks"/>
		/// changed between tick firings. Reconciled via
		/// <see cref="BuffReconcileEntry.CumulativeTickMultiplier"/> so rollback replay
		/// and post-reconcile removal both produce correct reversal.
		/// </summary>
		public int CumulativeTickMultiplier;

		/// <summary>
		/// What is LEFT of a buff that is spent rather than merely timed — damage points a shield
		/// can still absorb, deflections a guard can still make. Zero for every buff that counts
		/// nothing.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The unit belongs to the template, not to this field.</b>
		/// <see cref="DamageNegationBuffTemplate"/> counts damage points and
		/// <see cref="DeflectBuffTemplate"/> counts deflections; a template that spends nothing
		/// leaves <see cref="BaseBuffTemplate.InitialCharges"/> at zero and never looks at this.
		/// One counter rather than one per template is what keeps the reconcile entry from growing
		/// a field every time a new consumable effect is authored — and the reconcile is where the
		/// cost of this really lives.
		/// </para>
		/// <para>
		/// <b>Predicted state, so it has to travel.</b> Spending happens on the server — the
		/// defender's own client does not resolve incoming hits — but REFILLING happens on the owner
		/// too: <c>BuffController</c> calls <see cref="RefreshCharges"/> every time a buff is
		/// re-applied, which for a channelled block is every tick the button is held. Without an
		/// authoritative value coming back, the owner's pool would be topped up locally and never
		/// told what the server had spent, so its shield would read full while the server's was
		/// empty. It rides <see cref="BuffReconcileEntry.RemainingCharges"/> for the same reason
		/// <see cref="CumulativeTickMultiplier"/> does: both are per-buff state the two peers can
		/// move independently.
		/// </para>
		/// <para>
		/// <b>It is not sent to observers.</b> <c>ObservedBuffEntry</c> carries the strip a peer
		/// DRAWS, and no observer resolves damage against somebody else's shield — the server does,
		/// and tells them the resulting health. Sending it would disclose exactly how much more a
		/// player has to hit through, which is information the game does not otherwise give.
		/// </para>
		/// </remarks>
		public int RemainingCharges;

		/// <summary>
		/// When the controller last applied this buff (a new stack or a refresh counts), from its own counter: larger is
		/// newer. What a full NPC pool replaces first (<see cref="BuffPools"/>). Local bookkeeping, never sent or saved.
		/// </summary>
		internal ulong ApplicationOrder;

		/// <summary>
		/// The template that defines this buff's behavior and properties.
		/// </summary>
		public BaseBuffTemplate Template { get; private set; }

		/// <summary>
		/// The character that applied this buff, snapshotted at application time. May be null.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Attribution for periodic effects. A damage-over-time tick routed through
		/// <see cref="ICharacterDamageController.Damage"/> needs somebody to credit — for threat,
		/// for kill credit, and for the attacker's own combat state — and the buff is the only
		/// thing that still exists by the time the tick fires. The ability that applied it is long
		/// gone.
		/// </para>
		/// <para>
		/// Deliberately <b>not</b> serialized into the reconcile payload or the database. The
		/// server holds the authoritative buff instance for the whole of its life, which is the
		/// only place attribution is acted on; a client has no use for it, and a DoT restored from
		/// the database after a relog has outlived any sensible claim to credit a kill.
		/// </para>
		/// <para>
		/// A missing caster never suppresses the effect — see <see cref="Caster"/>.
		/// </para>
		/// </remarks>
		private ICharacter caster;

		/// <summary>
		/// True while this buff is ticking inside a prediction replay rather than for the first time.
		/// </summary>
		/// <remarks>
		/// Reconcile replays every input since the last authoritative state, so a DoT's tick fires
		/// again on each pass. The resource mutation must repeat — that is what keeps the client's
		/// predicted health in step — but the ECA triggers hanging off it must not, or a single
		/// tick of poison counts a dozen times toward an achievement.
		/// </remarks>
		public bool IsReplaying => isReplaying;

		private bool isReplaying;

		/// <summary>
		/// True while the tick currently executing on this buff runs on the authoritative
		/// simulation (the server). False on every client, replayed or not.
		/// </summary>
		/// <remarks>
		/// With state forwarding off, only the owning client (prediction) and the server tick a
		/// buff. The owner's tick keeps predicted health responsive, but everything that is not a
		/// pure resource mutation — ECA tick triggers, threat, kill credit, achievements — must
		/// happen exactly once, on the server. <see cref="IsReplaying"/> alone cannot express that:
		/// the owner's first, non-replayed pass is still not authoritative. Set by
		/// <see cref="TryTick"/> from the value the controller passes.
		/// </remarks>
		public bool IsAuthoritative => isAuthoritative;

		private bool isAuthoritative = true;

		/// <summary>Records the step flags a tick leaves on the buff (<see cref="IsReplaying"/>, <see cref="IsAuthoritative"/>).</summary>
		private void SetStepFlags(bool replaying, bool authoritative)
		{
			if (isReplaying != replaying || isAuthoritative != authoritative)
			{
				isReplaying = replaying;
				isAuthoritative = authoritative;
				NoteChanged();
			}
		}

		/// <summary>
		/// The character to credit for this buff's periodic effects, or null when there is nobody
		/// left to credit.
		/// </summary>
		/// <remarks>
		/// Returns null once the caster has been destroyed — a player who disconnected, an NPC that
		/// despawned. That is deliberately <em>not</em> treated as a reason to stop ticking: a
		/// lingering poison is part of the simulation whether or not the person who applied it is
		/// still in the scene, so the effect lands with a null attacker and simply generates no
		/// threat and no kill credit.
		/// <para>
		/// The null check goes through <see cref="UnityEngine.Object"/> on purpose. A destroyed
		/// component compared through an interface reference uses reference equality and reports
		/// itself as non-null, so the plain test would hand out a dead object.
		/// </para>
		/// </remarks>
		public ICharacter Caster
		{
			get
			{
				if (caster == null)
				{
					return null;
				}

				if (caster is UnityEngine.Object unityObject && unityObject == null)
				{
					// Drop the reference so a destroyed character is not kept alive by this buff.
					caster = null;
					return null;
				}

				return caster;
			}
		}

		/// <summary>
		/// Snapshots the character responsible for this buff.
		/// </summary>
		/// <remarks>
		/// Called again when an existing buff is re-applied or stacked, so a fresh application
		/// re-points attribution at whoever cast it most recently. A null is ignored rather than
		/// clearing an existing caster: a re-application from a source that does not know its
		/// initiator (a region trigger, a database restore) should not strip credit from one that
		/// did.
		/// </remarks>
		/// <param name="caster">The character applying the buff, or null if unknown.</param>
		public void SetCaster(ICharacter caster)
		{
			if (caster != null)
			{
				this.caster = caster;
			}
		}

		/// <summary>
		/// Fixed time step per tick for duration UI conversions.
		/// Cached from <c>NetworkLoopManager.TickDelta()</c> at application time and refreshed every
		/// tick by <see cref="BuffController.Tick"/> so that <see cref="RemainingSeconds"/>
		/// always reports against the latest tick rate even if this buff was constructed
		/// before the network loop was ready (the constructor may have been handed 0).
		/// </summary>
		private float tickDelta;

		/// <summary>
		/// Updates the cached tick-delta used by <see cref="RemainingSeconds"/>. Called by
		/// <see cref="BuffController.Tick"/> every tick so UI duration bars never get stuck
		/// reporting 0 when a buff was constructed before the network loop became available.
		/// Ignores non-positive values to preserve the last good delta.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void SetTickDelta(float tickDelta)
		{
			if (tickDelta > 0f && this.tickDelta != tickDelta)
			{
				this.tickDelta = tickDelta;
				NoteChanged();
			}
		}

		/// <summary>
		/// Creates a new buff instance from a fresh application.
		/// <see cref="ExpiryTick"/> and <see cref="NextTickTick"/> are computed from
		/// the template's duration and tick-rate via <c>ceil(seconds / tickDelta)</c>,
		/// matching <see cref="CooldownInstance"/>'s convention.
		/// </summary>
		/// <param name="templateID">The template ID for the buff.</param>
		/// <param name="currentTick">The network tick at the moment of application.</param>
		/// <param name="tickDelta">Fixed seconds-per-tick for the active session.</param>
		/// <param name="stacks">The initial stack count.</param>
		/// <param name="tickCount">The number of ticks that have already fired (for restoration).</param>
		public Buff(int templateID, uint currentTick, float tickDelta, int stacks = 0, int tickCount = 0)
		{
			// Defensive guard: if a caller constructs a buff before NetworkLoopManager.TickDelta()
			// is available, tickDelta arrives as 0. DurationToTicks(_, 0) returns 0, which
			// collapses ExpiryTick / NextTickTick onto currentTick and causes the buff to
			// expire on the same tick it was applied. Fall back to a 30 tps assumption so
			// the buff still survives at least one Tick() evaluation; SetTickDelta will
			// repair the cached value on the next BuffController.Tick.
			if (tickDelta <= 0f)
			{
				tickDelta = 1f / 30f;
			}
			this.tickDelta = tickDelta;
			Template = BaseBuffTemplate.Get<BaseBuffTemplate>(templateID);
			if (Template == null)
			{
				ExpiryTick = currentTick;  // treat missing template as instantly expired
				NextTickTick = NetworkLoopManager.UnsetTick;
				Stacks = stacks;
				TickCount = tickCount;
				return;
			}
			ExpiryTick = GetExpiryTick(Template, currentTick, tickDelta);
			NextTickTick = GetNextTickTick(Template, currentTick, tickDelta);
			Stacks = stacks;
			TickCount = tickCount;
			/* A fresh application arrives with a full pool. The restore constructor deliberately
			 * does NOT do this — it is handed the server's remaining value and must not overwrite
			 * it with a full one. See RefreshCharges. */
			RefreshCharges();
		}

		/// <summary>
		/// Restores a buff from serialized absolute-tick values (reconcile / payload restore).
		/// Does not recompute tick values from the template — uses the provided values directly.
		/// </summary>
		/// <param name="templateID">The template ID for the buff.</param>
		/// <param name="expiryTick">Absolute tick at which the buff expires.</param>
		/// <param name="nextTickTick">Absolute tick at which the next OnTick fires.</param>
		/// <param name="tickDelta">Fixed seconds-per-tick (for <see cref="RemainingSeconds"/> UI conversion).</param>
		/// <param name="stacks">The current stack count.</param>
		/// <param name="tickCount">The number of ticks that have already fired.</param>
		public Buff(int templateID, uint expiryTick, uint nextTickTick, float tickDelta, int stacks, int tickCount)
		{
			// Defensive guard: never let a stuck-at-zero tickDelta corrupt the UI duration
			// bar (RemainingSeconds would always return 0). SetTickDelta repairs the cache
			// on the next BuffController.Tick once the network loop is available.
			if (tickDelta <= 0f)
			{
				tickDelta = 1f / 30f;
			}
			this.tickDelta = tickDelta;
			Template = BaseBuffTemplate.Get<BaseBuffTemplate>(templateID);
			ExpiryTick = expiryTick;
			NextTickTick = nextTickTick;
			Stacks = stacks;
			TickCount = tickCount;
		}

		/// <summary>
		/// Fills <see cref="RemainingCharges"/> from the template, at this buff's current stack count.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Called on a fresh application and again whenever an existing buff is re-applied, so
		/// holding a block up refreshes the shield rather than continuing to spend a pool that is
		/// already half gone. Re-applying is the ONLY thing that refills it; nothing regenerates.
		/// </para>
		/// <para>
		/// Scales as <c>1 + Stacks</c>, the same multiplier <see cref="AttributeBuffTemplate"/>
		/// applies to its bonuses, so two applications of a stacking absorb shield hold twice the
		/// damage rather than the same amount twice. A template with no charges stays at zero
		/// whatever the stack count.
		/// </para>
		/// </remarks>
		public void RefreshCharges()
		{
			int initial = Template != null ? Template.InitialCharges : 0;
			RemainingCharges = initial <= 0 ? 0 : initial * (1 + (Stacks < 0 ? 0 : Stacks));
		}

		/// <summary>
		/// Spends up to <paramref name="requested"/> charges and reports how many were available.
		/// </summary>
		/// <remarks>
		/// Never spends more than it holds and never goes negative, so a caller can hand it the whole
		/// incoming amount and read the return value as "how much this buff absorbed". A buff that
		/// lands on zero is not removed here — <see cref="IsSpent"/> is what the caller tests,
		/// because removal has to happen outside the loop walking the buff container.
		/// </remarks>
		/// <param name="requested">How many charges the caller would like to spend.</param>
		/// <returns>How many were spent.</returns>
		public int SpendCharges(int requested)
		{
			if (requested <= 0 || RemainingCharges <= 0)
			{
				return 0;
			}
			int spent = requested < RemainingCharges ? requested : RemainingCharges;
			RemainingCharges -= spent;
			return spent;
		}

		/// <summary>
		/// True when this buff counted charges and has none left — the "disappears when the
		/// remaining amount hits 0" half of a consumable shield.
		/// </summary>
		/// <remarks>
		/// Asks the TEMPLATE whether charges were ever the point. A buff whose template counts
		/// nothing sits at zero for its whole life and must not be mistaken for a spent one.
		/// </remarks>
		public bool IsSpent => Template != null && Template.InitialCharges > 0 && RemainingCharges <= 0;

		/// <summary>
		/// Returns true when this buff has expired at the given tick.
		/// Uses a signed cast for overflow-safe wrap-around comparison; safe for any
		/// duration &lt; 2^31 ticks (~828 days at 30 tps).
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool HasExpired(uint currentTick) =>
			FishMMO.Buffs.BuffTimerRules.HasExpired(ExpiryTick, currentTick);

		/// <summary>
		/// Computes the remaining buff duration in seconds for the given tick.
		/// Returns zero if the buff has already expired. Used by the UI duration slider.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public float RemainingSeconds(uint currentTick)
		{
			if (ExpiryTick == NetworkLoopManager.UnsetTick)
			{
				return Template != null && Template.Duration > 0f ? Template.Duration : 0f;
			}
			if (HasExpired(currentTick))
			{
				return 0f;
			}
			return (ExpiryTick - currentTick) * tickDelta;
		}

		/// <summary>
		/// Tries to trigger a tick for the buff if <see cref="NextTickTick"/> has been reached,
		/// then advances <see cref="NextTickTick"/> by the template tick-rate in ticks.
		/// </summary>
		/// <param name="target">The character affected by the buff.</param>
		/// <param name="currentTick">The current network tick.</param>
		/// <param name="tickDelta">Fixed seconds-per-tick of the active session.</param>
		/// <param name="isReplaying">
		/// True when this tick is part of a prediction replay. Exposed to templates via
		/// <see cref="IsReplaying"/> so effects that raise events can suppress them.
		/// </param>
		/// <param name="isAuthoritative">
		/// True when the caller is the server. Exposed to templates via <see cref="IsAuthoritative"/>
		/// so ECA triggers and other non-idempotent side effects run on the server only. Defaults
		/// to true for direct callers; <see cref="BuffController.Tick"/> always passes its own
		/// server state explicitly.
		/// </param>
		/// <returns>True if tick state changed (snapshot must be marked dirty).</returns>
		// AggressiveInlining intentionally absent: the try/catch prevents the JIT from
		// inlining this method regardless, so the attribute would be silently ignored.
		public bool TryTick(ICharacter target, uint currentTick, float tickDelta, bool isReplaying = false, bool isAuthoritative = true)
		{
			if (Template == null || NextTickTick == NetworkLoopManager.UnsetTick)
			{
				return false;
			}

			SetStepFlags(isReplaying, isAuthoritative);

			uint tickRateTicks = DurationToTicks(Template.TickRate, tickDelta);
			if (tickRateTicks == 0u)
			{
				return false;
			}

			uint lastEligibleTick = FishMMO.Buffs.BuffTimerRules.LastEligibleTick(ExpiryTick, currentTick);
			bool changed = false;
			while ((int)(lastEligibleTick - NextTickTick) >= 0)
			{
				bool tickSucceeded = false;
				try
				{
					Template.OnTick(this, target);
					tickSucceeded = true;
				}
				catch (System.Exception ex)
				{
					// Failed ticks are skipped rather than retried every game tick. Template
					// implementations must keep OnTick atomic; generic rollback is not possible here.
					Log.Warning("Buff", $"OnTick threw on template {Template?.ID.ToString() ?? "unknown"}: {ex}");
				}
				if (tickSucceeded)
				{
					TickCount++;
					// Accumulate the per-tick multiplier using Stacks as it was when OnTick
					// fired. AttributeTickBuffTemplate.OnTick uses (1 + Stacks) as its
					// multiplier; recording that same value here lets OnRemove reverse the
					// exact total modifier regardless of stack changes during the buff's life.
					CumulativeTickMultiplier += (1 + Stacks);
				}
				NextTickTick += tickRateTicks;
				changed = true;
			}
			return changed;
		}

		/// <summary>
		/// True when a quiet step with these flags and this tick length would write nothing to this buff
		/// (<see cref="SetTickDelta"/> then <see cref="NoteQuietTick"/>): its bookkeeping is already in place.
		/// </summary>
		internal bool HoldsQuietBookkeeping(bool isReplaying, bool isAuthoritative, float tickDelta)
		{
			if (tickDelta > 0f && this.tickDelta != tickDelta)
			{
				return false;
			}
			if (Template == null || NextTickTick == NetworkLoopManager.UnsetTick)
			{
				return true;
			}
			return this.isReplaying == isReplaying && this.isAuthoritative == isAuthoritative;
		}

		/// <summary>
		/// What <see cref="TryTick"/> leaves behind on a tick where nothing is due: the replay and authority flags it
		/// records before looking at the clock. <see cref="BuffController.Tick"/> calls this instead when it has found that
		/// no buff is due, so templates that read the flags outside their tick see the same values either way.
		/// </summary>
		internal void NoteQuietTick(bool isReplaying, bool isAuthoritative)
		{
			if (Template == null || NextTickTick == NetworkLoopManager.UnsetTick)
			{
				return;
			}
			SetStepFlags(isReplaying, isAuthoritative);
		}

		/// <summary>
		/// Resets the expiry to <c>currentTick + durationTicks</c>, refreshing the buff's lifetime.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void ResetDuration(uint currentTick, float tickDelta)
		{
			ExpiryTick = GetExpiryTick(Template, currentTick, tickDelta);
		}

		/// <summary>
		/// Resets <see cref="NextTickTick"/> to <c>currentTick + tickRateTicks</c>.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void ResetTickTime(uint currentTick, float tickDelta)
		{
			NextTickTick = GetNextTickTick(Template, currentTick, tickDelta);
		}

		/// <summary>
		/// Computes the absolute network tick at which this buff expires based on the template's duration.
		/// Returns <see cref="NetworkLoopManager.UnsetTick"/> for permanent buffs, or
		/// <c>currentTick + ceil(duration / tickDelta)</c> for timed buffs.
		/// </summary>
		/// <param name="template">The buff template providing duration and permanent flag.</param>
		/// <param name="currentTick">The application tick.</param>
		/// <param name="tickDelta">Fixed seconds-per-tick for the active session.</param>
		/// <returns>The expiry tick, or <see cref="NetworkLoopManager.UnsetTick"/> for permanent buffs.</returns>
		internal static uint GetExpiryTick(BaseBuffTemplate template, uint currentTick, float tickDelta)
		{
			if (template == null)
			{
				return currentTick;
			}
			if (template.IsPermanent || template.LastsUntilRemoved)
			{
				return NetworkLoopManager.UnsetTick;
			}
			return currentTick + DurationToTicks(template.Duration, tickDelta);
		}

		/// <summary>
		/// Computes the absolute network tick at which the next <see cref="BaseBuffTemplate.OnTick"/>
		/// should fire, based on the template's tick rate.
		/// Returns <see cref="NetworkLoopManager.UnsetTick"/> when the template or tick rate yields zero ticks.
		/// </summary>
		/// <param name="template">The buff template providing the tick rate.</param>
		/// <param name="currentTick">The application tick.</param>
		/// <param name="tickDelta">Fixed seconds-per-tick for the active session.</param>
		/// <returns>The next tick tick, or <see cref="NetworkLoopManager.UnsetTick"/> if no tick is scheduled.</returns>
		internal static uint GetNextTickTick(BaseBuffTemplate template, uint currentTick, float tickDelta)
		{
			if (template == null)
			{
				return NetworkLoopManager.UnsetTick;
			}
			uint tickRateTicks = DurationToTicks(template.TickRate, tickDelta);
			return tickRateTicks == 0u ? NetworkLoopManager.UnsetTick : currentTick + tickRateTicks;
		}

		/// <summary>
		/// Applies the buff's effects to the target character.
		/// </summary>
		/// <param name="target">The character receiving the buff.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Apply(ICharacter target)
		{
			Template.OnApply(this, target);
		}

		/// <summary>
		/// Removes the buff's effects from the target character.
		/// </summary>
		/// <param name="target">The character losing the buff.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Remove(ICharacter target)
		{
			Template.OnRemove(this, target);
		}

		/// <summary>
		/// Adds a stack to the buff and applies stack effects to the target.
		/// </summary>
		/// <param name="target">The character receiving the stack.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void AddStack(ICharacter target)
		{
			Template.OnApplyStack(this, target);
			++Stacks;
		}

		/// <summary>
		/// Removes a stack from the buff and removes stack effects from the target.
		/// </summary>
		/// <param name="target">The character losing the stack.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void RemoveStack(ICharacter target)
		{
			Template.OnRemoveStack(this, target);
			--Stacks;
		}

		/// <summary>
		/// Converts a duration in seconds to a tick count using ceiling division,
		/// matching <see cref="CooldownInstance"/>'s convention. Returns at least 1 tick
		/// for any positive duration so the buff always survives at least one tick.
		/// </summary>
		/// <remarks>
		/// Exposed as <c>internal</c> so the unit test assembly can validate this
		/// formula against production rather than re-implementing it. Production
		/// callers remain within <see cref="Buff"/>.
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		internal static uint DurationToTicks(float seconds, float tickDelta)
		{
			if (tickDelta <= 0f || seconds <= 0f)
			{
				return 0u;
			}
			uint ticks = (uint)System.Math.Ceiling(seconds / tickDelta);
			return ticks < 1u ? 1u : ticks;
		}
	}
}