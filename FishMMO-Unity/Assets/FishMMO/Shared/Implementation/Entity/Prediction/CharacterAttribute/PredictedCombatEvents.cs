using System;
using System.Collections.Generic;
using Nucleus.Systems;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Tracks combat numbers a client has drawn from its OWN predicted hits, and reconciles them
	/// against the server's combat report.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why the client draws first.</b> Damage numbers used to come only from
	/// <c>CombatEventBroadcast</c>, so a player's own hit showed nothing until the report came back
	/// — half a round trip of nothing happening, on the one action combat is built around. The
	/// caster predicted the cast and owns the input that produced it, so it can draw the number the
	/// moment its predicted projectile connects.
	/// </para>
	/// <para>
	/// <b>Why the amounts agree.</b> Damage variance is drawn from the ability object's
	/// <c>DeterministicRNG</c> (<c>RandomRangeValue</c> reads <c>EventData.RNG</c>), whose state is
	/// carried in the reconcile and corrected every tick. Client and server draw the same number
	/// from the same state. A hit-count divergence advances the two generators differently until
	/// the next reconcile realigns them, so a mismatch is possible, bounded, and self-healing —
	/// which is why <see cref="TryConfirm"/> matches on source, target and kind rather than on the
	/// amount.
	/// </para>
	/// <para>
	/// <b>Why absence is the general rejection signal.</b> The server cannot tell a client "that
	/// hit did not land", because it never knew the client predicted one — it simply resolves its
	/// own simulation and reports what happened. So a prediction that goes unconfirmed for
	/// <see cref="ConfirmationWindowSeconds"/> is treated as rejected. That costs no bandwidth and
	/// needs no new message.
	/// </para>
	/// <para>
	/// <b>The one exception is a hit the target turned away.</b> An evading NPC or an immortal
	/// one refuses the hit on the server, and the server reports THAT
	/// (<see cref="CombatEventKind.Evade"/>, <see cref="CombatEventKind.Immune"/>) — not because it
	/// knows about the prediction, but because what happened is worth saying. <see cref="TryRefuse"/>
	/// settles the matching predictions at once, as refused, so the display can turn the number
	/// into the reason instead of greying it out a second later with no explanation.
	/// </para>
	/// <para>
	/// Pure bookkeeping with no Unity or rendering dependency, so the policy is unit tested. The
	/// client's display layer subscribes to the events below; nothing here draws anything.
	/// </para>
	/// </remarks>
	public static class PredictedCombatEvents
	{
		/// <summary>
		/// How long a predicted number waits for the server to confirm it before being treated as
		/// rejected.
		/// </summary>
		/// <remarks>
		/// Must comfortably exceed a round trip plus the server's report cadence (combat events
		/// flush every tick, so the cadence term is one tick). Too short invalidates good hits on a
		/// laggy connection — far worse than the occasional wrong number lingering, because it makes
		/// a working hit look broken.
		/// </remarks>
		public static float ConfirmationWindowSeconds { get; set; } = 1.0f;

		/// <summary>What a predicted entry describes.</summary>
		public enum Kind : byte
		{
			/// <summary>Damage dealt to the target.</summary>
			Damage = 0,
			/// <summary>Healing applied to the target.</summary>
			Heal = 1,
		}

		/// <summary>One number this client drew before the server agreed to it.</summary>
		private struct Pending
		{
			public long Id;
			/// <summary>The source's <see cref="NetworkSystem.Id"/>.</summary>
			public uint SourceObjectId;
			/// <summary>The target's <see cref="NetworkSystem.Id"/>.</summary>
			public uint TargetObjectId;
			public Kind Kind;
			/// <summary>Damage attribute template id, 0 for heals and typeless damage. Part of the pairing key.</summary>
			public int DamageTypeId;
			public int Amount;
			public float PredictedAt;
			/// <summary>The target's count of health values received from the server when this was predicted (see <see cref="OnPredictionUndone"/>).</summary>
			public int HealthPushStamp;
			/// <summary>How far this prediction actually moved the target's health bar (clamped at 0 and the maximum).</summary>
			public int MovedHealth;
		}

		private static readonly List<Pending> pending = new List<Pending>();
		private static long nextId = 1;

		/// <summary>
		/// Raised when this client predicts a combat number. The display draws it immediately.
		/// </summary>
		/// <remarks>
		/// The <c>long</c> is a handle the display keeps, so a later
		/// <see cref="OnPredictionRejected"/> can name the number to grey out.
		/// </remarks>
		public static event Action<long, ICharacter, int, Kind, DamageAttributeTemplate> OnPredicted;

		/// <summary>
		/// Raised when a predicted number went unconfirmed past the window. The display should mark
		/// it invalid rather than deleting it — a number that vanishes reads as a rendering glitch,
		/// one that greys out reads as "that did not land".
		/// </summary>
		public static event Action<long> OnPredictionRejected;

		/// <summary>
		/// Raised when a prediction is given up (the server never confirmed it, or refused it): the target's system id
		/// (<see cref="NetworkSystem.Id"/>), the amount this client moved its health by, the kind, and the target's health-push
		/// count when it was predicted.
		/// </summary>
		/// <remarks>
		/// The label was greyed out and the BAR was left where the prediction put it. A hit the server absorbed with a
		/// shield, evaded or refused changes nothing there, so nothing was ever sent to put the bar back, and the caster
		/// watched a target sit at a health it did not have until something else moved it. The listener
		/// (CharacterDamageController) undoes the amount, unless the server has sent that target's health since, in which
		/// case the bar is already the server's.
		/// </remarks>
		public static event Action<uint, int, Kind, int> OnPredictionUndone;

		/// <summary>Reads a target's health-push count when a prediction is made; set by CharacterDamageController.</summary>
		public static Func<ICharacter, int> HealthPushStampOf;

		/// <summary>
		/// Raised when the server's report confirmed a predicted number. Nothing needs redrawing — the
		/// number on screen was already right — but the display holds a handle per prediction so it can
		/// grey one out later, and without this it would only ever release the handles for predictions
		/// that turned out WRONG. A session's worth of correct hits leaked one entry each.
		/// </summary>
		public static event Action<long> OnPredictionConfirmed;

		/// <summary>
		/// Raised when the server reported that the hit a prediction stands for was REFUSED by its
		/// target — the second argument is <see cref="CombatEventKind.Evade"/> or
		/// <see cref="CombatEventKind.Immune"/>. The display should replace the number with the
		/// reason; like a confirmation, this releases the handle.
		/// </summary>
		public static event Action<long, CombatEventKind> OnPredictionRefused;

		/// <summary>Predicted entries still waiting on the server.</summary>
		public static int PendingCount => pending.Count;

		/// <summary>
		/// Records and announces a number this client predicted.
		/// </summary>
		/// <param name="source">The character that dealt it — this client's own, since only an owner predicts.</param>
		/// <param name="target">The character the number belongs to.</param>
		/// <param name="amount">The predicted amount.</param>
		/// <param name="kind">Damage or heal.</param>
		/// <param name="damageAttribute">Damage type, for colouring. Null for heals and typeless damage.</param>
		/// <param name="now">Current unscaled time, in seconds.</param>
		public static void Predict(ICharacter source, ICharacter target, int amount, Kind kind, DamageAttributeTemplate damageAttribute, float now, int movedHealth = -1)
		{
			if (target == null || amount <= 0)
			{
				return;
			}

			uint targetObjectId = ResolveObjectId(target);
			uint sourceObjectId = ResolveObjectId(source);
			if (targetObjectId == NetworkSystem.UnsetId || sourceObjectId == NetworkSystem.UnsetId)
			{
				/* No network identity to match a report against, so this could never be confirmed
				 * and would always end up greyed out. Better to draw nothing than to draw a number
				 * that is guaranteed to be marked wrong. The SOURCE is required for the same reason
				 * now that confirmation matches on it. */
				return;
			}

			long id = nextId++;
			pending.Add(new Pending
			{
				Id = id,
				SourceObjectId = sourceObjectId,
				TargetObjectId = targetObjectId,
				Kind = kind,
				DamageTypeId = damageAttribute != null ? damageAttribute.ID : 0,
				Amount = amount,
				PredictedAt = now,
				HealthPushStamp = HealthPushStampOf != null ? HealthPushStampOf(target) : 0,
				MovedHealth = movedHealth >= 0 ? movedHealth : amount,
			});

			OnPredicted?.Invoke(id, target, amount, kind, damageAttribute);
		}

		/// <summary>
		/// Consumes a pending prediction matching an arriving server report.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Matched on SOURCE, target, kind and damage TYPE</b>, oldest first. The source is what
		/// makes this a pairing rather than a guess: a combat report is broadcast to everyone
		/// observing the victim, so with source ignored any other player's hit on the same target
		/// consumed this client's pending entry. Two players on one mob was enough — the other
		/// player's real number was swallowed (the caller draws nothing on a match) and this
		/// client's own report, arriving to find no pending entry left, was then drawn a second
		/// time. The damage type is in the key for the same reason within one source: the server
		/// coalesces per (source, kind, type), and this caster can have several streams onto one
		/// victim at once — a poison it applied earlier ticks server-side with no prediction here,
		/// and with type ignored that DoT report consumed the pending projectile entry, leaving the
		/// poison undrawn and the projectile drawn twice.
		/// </para>
		/// <para>
		/// Deliberately NOT matched on the amount. The two numbers agree whenever the RNG states
		/// agree, but a transient divergence would otherwise leave the prediction unmatched and
		/// produce the worst outcome available: the predicted number greyed out AND the server's
		/// number drawn beside it, for a hit that landed. Trusting the pairing and letting the amount
		/// differ is the lesser error.
		/// </para>
		/// <para>
		/// The caller draws the server's number only when this returns false — that is, only when the
		/// report settled NOTHING. A report that settles some but not all of what it claims does not
		/// produce a second label: the numbers already on screen are the caster's own predictions of
		/// the same hits, and drawing the server's merged total beside them would show the damage
		/// twice.
		/// </para>
		/// </remarks>
		/// <param name="source">The attacker named by the report. A report with none matches nothing.</param>
		/// <param name="target">The character named by the report.</param>
		/// <param name="kind">Damage or heal.</param>
		/// <param name="occurrences">
		/// How many separate hits the report's amount was merged from — <c>CombatEventBroadcast.Occurrences</c>.
		/// That many pending predictions are settled, because the caster drew one label per hit while
		/// the server sent one message for all of them. Values below one are treated as one.
		/// </param>
		/// <param name="damageAttribute">
		/// Damage type named by the report; null for heals and typeless damage. Matched against the
		/// type recorded at <see cref="Predict"/> time.
		/// </param>
		/// <returns>True when this report was already drawn as a prediction.</returns>
		public static bool TryConfirm(ICharacter source, ICharacter target, Kind kind, int occurrences = 1, DamageAttributeTemplate damageAttribute = null)
		{
			return Settle(source, target, kind, occurrences, damageAttribute, refusal: false, reason: CombatEventKind.Damage) > 0;
		}

		/// <summary>
		/// Settles the pending predictions a REFUSAL report stands for: the hits the target turned
		/// away, <see cref="CombatEventKind.Evade"/> or <see cref="CombatEventKind.Immune"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Paired exactly as <see cref="TryConfirm"/> pairs — source, target, damage type, oldest
		/// first, up to <paramref name="occurrences"/> — against DAMAGE predictions only: a heal is
		/// never refused. Each match raises <see cref="OnPredictionRefused"/> instead of
		/// <see cref="OnPredictionConfirmed"/>, so the number already on screen can become the reason.
		/// </para>
		/// <para>
		/// As with a confirmation, the caller draws the report itself only when this returns false —
		/// nothing was predicted, which is the normal case for an immortal target: the caster's own
		/// copy of the flag refused the hit locally and drew nothing, so the word is new.
		/// </para>
		/// </remarks>
		/// <param name="source">The attacker named by the report. A report with none matches nothing.</param>
		/// <param name="target">The character that refused the hits.</param>
		/// <param name="reason">The refusal kind; anything that is not a refusal matches nothing.</param>
		/// <param name="occurrences">How many hits the report says were refused. Values below one are treated as one.</param>
		/// <param name="damageAttribute">The refused hits' damage type; null for typeless damage.</param>
		/// <returns>True when at least one prediction was settled as refused.</returns>
		public static bool TryRefuse(ICharacter source, ICharacter target, CombatEventKind reason, int occurrences = 1, DamageAttributeTemplate damageAttribute = null)
		{
			if (!reason.IsRefusal())
			{
				return false;
			}
			return Settle(source, target, Kind.Damage, occurrences, damageAttribute, refusal: true, reason: reason) > 0;
		}

		/// <summary>
		/// The pairing both <see cref="TryConfirm"/> and <see cref="TryRefuse"/> use: removes up to
		/// <paramref name="occurrences"/> matching predictions, oldest first, and announces each.
		/// </summary>
		/// <returns>How many predictions were settled.</returns>
		private static int Settle(ICharacter source, ICharacter target, Kind kind, int occurrences, DamageAttributeTemplate damageAttribute, bool refusal, CombatEventKind reason)
		{
			if (source == null || target == null || pending.Count == 0)
			{
				return 0;
			}

			uint targetObjectId = ResolveObjectId(target);
			uint sourceObjectId = ResolveObjectId(source);
			if (targetObjectId == NetworkSystem.UnsetId || sourceObjectId == NetworkSystem.UnsetId)
			{
				return 0;
			}

			/* Settle up to `occurrences` predictions, oldest first.
			 *
			 * The server coalesces every hit sharing a (source, kind, type) within one tick into ONE
			 * report; the caster predicted each of them separately and drew a label for each. Settling
			 * a single prediction per report therefore left the rest of a volley to time out and grey
			 * themselves out — landed hits displayed as denied ones.
			 *
			 * Fewer pending than claimed is normal rather than an error: the client may have predicted
			 * only some of the hits (a replayed tick draws none), and a report can legitimately
			 * describe hits this client never predicted at all. Nothing extra is drawn for the excess:
			 * the numbers already on screen are this caster's own predictions of those same hits, and
			 * the caller draws the server's number only when NOTHING here matched.
			 */
			int damageTypeId = damageAttribute != null ? damageAttribute.ID : 0;
			int remaining = occurrences < 1 ? 1 : occurrences;
			int settled = 0;

			for (int i = 0; i < pending.Count && remaining > 0; )
			{
				if (pending[i].SourceObjectId == sourceObjectId &&
					pending[i].TargetObjectId == targetObjectId &&
					pending[i].Kind == kind &&
					pending[i].DamageTypeId == damageTypeId)
				{
					Pending settledEntry = pending[i];
					long id = settledEntry.Id;
					pending.RemoveAt(i);
					if (refusal)
					{
						OnPredictionRefused?.Invoke(id, reason);
						OnPredictionUndone?.Invoke(settledEntry.TargetObjectId, settledEntry.MovedHealth, settledEntry.Kind, settledEntry.HealthPushStamp);
					}
					else
					{
						OnPredictionConfirmed?.Invoke(id);
					}
					++settled;
					--remaining;
					// Do not advance i: RemoveAt shifted the next candidate into this slot.
					continue;
				}
				++i;
			}
			return settled;
		}

		/// <summary>
		/// How much of a report this client already applied as predictions: the summed amounts of the pending predictions
		/// the report would settle (same pairing as <see cref="TryConfirm"/>: source, target, kind, damage type, oldest
		/// first, up to <paramref name="occurrences"/>). Nothing is settled; the display still does that.
		/// </summary>
		/// <remarks>
		/// The caster's predicted hit already moved the target's health bar on this client, so the report's health delta must
		/// not move it again: the receive seam applies only the part of the report nothing here predicted. Every other
		/// client holds no predictions for this source and gets 0, so it applies the whole report as before.
		/// </remarks>
		/// <returns>The predicted amount the report stands for; 0 when none was predicted.</returns>
		public static int PendingAmount(ICharacter source, ICharacter target, Kind kind, int occurrences = 1, DamageAttributeTemplate damageAttribute = null)
		{
			if (source == null || target == null || pending.Count == 0)
			{
				return 0;
			}
			uint targetObjectId = ResolveObjectId(target);
			uint sourceObjectId = ResolveObjectId(source);
			if (targetObjectId == NetworkSystem.UnsetId || sourceObjectId == NetworkSystem.UnsetId)
			{
				return 0;
			}
			int damageTypeId = damageAttribute != null ? damageAttribute.ID : 0;
			int remaining = occurrences < 1 ? 1 : occurrences;
			int amount = 0;
			for (int i = 0; i < pending.Count && remaining > 0; ++i)
			{
				if (pending[i].SourceObjectId == sourceObjectId &&
					pending[i].TargetObjectId == targetObjectId &&
					pending[i].Kind == kind &&
					pending[i].DamageTypeId == damageTypeId)
				{
					amount += pending[i].Amount;
					--remaining;
				}
			}
			return amount;
		}

		/// <summary>
		/// Rejects predictions the server never confirmed. Call once per frame or tick.
		/// </summary>
		/// <param name="now">Current unscaled time, in seconds.</param>
		public static void Sweep(float now)
		{
			for (int i = pending.Count - 1; i >= 0; --i)
			{
				if (now - pending[i].PredictedAt < ConfirmationWindowSeconds)
				{
					continue;
				}

				Pending rejected = pending[i];
				long id = rejected.Id;
				pending.RemoveAt(i);
				OnPredictionRejected?.Invoke(id);
				OnPredictionUndone?.Invoke(rejected.TargetObjectId, rejected.MovedHealth, rejected.Kind, rejected.HealthPushStamp);
			}
		}

		/// <summary>
		/// Drops every pending prediction without raising rejections.
		/// </summary>
		/// <remarks>
		/// For a scene change or disconnect, where the numbers and the characters they were drawn
		/// over are both gone. Raising rejections here would ask the display to grey out labels that
		/// no longer exist.
		/// </remarks>
		public static void Clear()
		{
			pending.Clear();
		}

		/// <summary>The target's current health on this peer, or NaN when it has none.</summary>
		public static float CurrentHealth(ICharacter target)
		{
			if (target != null && target.TryGet(out ICharacterAttributeController attributes) &&
				attributes.TryGetHealthAttribute(out CharacterResourceAttribute health))
			{
				return health.CurrentValue;
			}
			return float.NaN;
		}

		/// <summary>
		/// How far a prediction moved a bar, from its value before and after: what undoing it must put back. The amount the
		/// prediction asked for is not it: damage of 50 on a target at 10 moves the bar 10, and a heal of 20 on one at 95 of
		/// 100 moves it 5, so undoing the amount left the bar 40 above or 15 below the server's.
		/// </summary>
		public static int HealthMoved(float before, float after)
		{
			if (float.IsNaN(before) || float.IsNaN(after))
			{
				return -1;
			}
			return Math.Max(0, (int)Math.Round(Math.Abs(before - after)));
		}

		/// <summary>A character's system id (<see cref="NetworkSystem.Id"/>), or <see cref="NetworkSystem.UnsetId"/> when it has no network identity.</summary>
		private static uint ResolveObjectId(ICharacter character)
		{
			NetworkSystem networkSystem = character?.NetworkSystem;
			return networkSystem is not null ? networkSystem.Id : NetworkSystem.UnsetId;
		}
	}
}
