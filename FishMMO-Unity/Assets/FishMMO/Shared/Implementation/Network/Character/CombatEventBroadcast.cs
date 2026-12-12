using FishNet.Broadcast;
using FishNet.CodeGenerating;
using FishNet.Serializing;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a <see cref="CombatEventBroadcast"/> describes.
	/// </summary>
	public enum CombatEventKind : byte
	{
		/// <summary>Health was removed. <see cref="CombatEventBroadcast.DamageTemplateID"/> names the type.</summary>
		Damage = 0,
		/// <summary>Health was restored.</summary>
		Heal = 1,
		/// <summary>
		/// Health was removed by a PERIODIC effect — a damage-over-time tick, not a direct hit.
		/// <see cref="CombatEventBroadcast.DamageTemplateID"/> still names the type.
		/// </summary>
		/// <remarks>
		/// A separate kind, not a flag, because the kind is the coalescer's merge key and the
		/// prediction pairing's match key. The caster's client predicts DIRECT hits and never
		/// predicts DoT ticks (they run server-side on the victim's buff controller) — so a DoT
		/// report of the same damage type used to consume the pending prediction of a projectile
		/// and leave the DoT undrawn while the projectile drew twice. Distinct kinds keep the two
		/// streams apart end to end: they coalesce separately, and <c>PredictedCombatEvents</c>
		/// only pairs against <see cref="Damage"/>/<see cref="Heal"/>.
		/// </remarks>
		PeriodicDamage = 2,
		/// <summary>Health was restored by a periodic effect — a heal-over-time tick. See <see cref="PeriodicDamage"/>.</summary>
		PeriodicHeal = 3,
		/// <summary>
		/// A hit was REFUSED because the target is evading: an NPC walking home after a leash
		/// ended its fight (<c>INPCBrain.IsEvading</c>). <see cref="CombatEventBroadcast.Amount"/>
		/// is zero and <see cref="CombatEventBroadcast.DamageTemplateID"/> names the refused hit's
		/// type. See <see cref="CombatEventRules.IsRefusal"/>.
		/// </summary>
		/// <remarks>
		/// Reported rather than silently dropped because the caster's client cannot know: the brain
		/// exists only on the server, so the caster predicted the hit, drew its number, and — with
		/// nothing coming back — watched that number grey out a second later as if the hit had
		/// been lost. The report tells it why, at once, and lets it turn the number into the word.
		/// </remarks>
		Evade = 4,
		/// <summary>
		/// A hit was REFUSED because the target cannot be hurt at all
		/// (<c>ICharacterDamageController.Immortal</c>): a training dummy, a quest giver, a character
		/// mid-teleport. Amount and type as for <see cref="Evade"/>.
		/// </summary>
		Immune = 5,
	}

	/// <summary>
	/// The rules each <see cref="CombatEventKind"/> carries through the pipeline: whether it moves
	/// health, whether it carries a damage type, and who is told about it.
	/// </summary>
	/// <remarks>
	/// One place rather than a kind test at each of the four stages (coalesce, route, apply,
	/// draw), so a kind added later is classified once. Pure, so every rule is a truth table.
	/// </remarks>
	public static class CombatEventRules
	{
		/// <summary>
		/// True for a report of a hit the target refused (<see cref="CombatEventKind.Evade"/>,
		/// <see cref="CombatEventKind.Immune"/>). Such a report has no amount; it exists to settle
		/// the attacker's prediction and tell them why nothing landed.
		/// </summary>
		/// <param name="kind">The kind to classify.</param>
		/// <returns>True for a refusal.</returns>
		public static bool IsRefusal(this CombatEventKind kind)
		{
			return kind == CombatEventKind.Evade || kind == CombatEventKind.Immune;
		}

		/// <summary>
		/// True when a report of this kind changes the target's health, so an observer may move the
		/// bar from it (<c>CharacterAttributeController.ApplyObservedHealthDelta</c>).
		/// </summary>
		/// <param name="kind">The kind to classify.</param>
		/// <returns>False for a refusal: nothing landed.</returns>
		public static bool MovesHealth(this CombatEventKind kind)
		{
			return !kind.IsRefusal();
		}

		/// <summary>
		/// True when a report of this kind carries <see cref="CombatEventBroadcast.DamageTemplateID"/>.
		/// </summary>
		/// <remarks>
		/// Damage of both kinds carries it for colouring. A refusal carries the type of the hit it
		/// refused, because the type is part of the key the caster's pending prediction is paired
		/// on — without it the refusal could only settle a typeless prediction. Heals carry none.
		/// </remarks>
		/// <param name="kind">The kind to classify.</param>
		/// <returns>True when the damage type is meaningful for this kind.</returns>
		public static bool CarriesDamageType(this CombatEventKind kind)
		{
			return kind == CombatEventKind.Damage ||
				kind == CombatEventKind.PeriodicDamage ||
				kind.IsRefusal();
		}

		/// <summary>
		/// Whether observers other than the attacker's own connection are told about a report of
		/// this kind.
		/// </summary>
		/// <remarks>
		/// A landed number is news to everyone watching the target. A refusal is feedback about one
		/// player's own action, and only that player has a prediction for it to settle, so it goes
		/// to the attacker alone — a training dummy under twenty players does not show every one of
		/// them everyone else's "Immune", and pays nothing on the wire for bystanders.
		/// </remarks>
		/// <param name="kind">The kind to classify.</param>
		/// <returns>True when bystanders receive it.</returns>
		public static bool ReachesBystanders(this CombatEventKind kind)
		{
			return !kind.IsRefusal();
		}

		/// <summary>How one observer of the target receives one report, if at all.</summary>
		public enum Delivery : byte
		{
			/// <summary>Not sent to this observer.</summary>
			None = 0,
			/// <summary>Sent reliably: this observer owns the source and holds its predictions.</summary>
			Reliable = 1,
			/// <summary>Sent unreliably: a bystander's floating number.</summary>
			Unreliable = 2,
		}

		/// <summary>
		/// Routes one report to one observer of its target.
		/// </summary>
		/// <remarks>
		/// Reliable to the connection that owns the SOURCE — for the caster, absence of a report is
		/// the prediction system's only rejection signal, so a lost packet would grey out a landed
		/// hit. Unreliable to every other observer for a kind that reaches bystanders, and nothing
		/// at all for one that does not.
		/// </remarks>
		/// <param name="kind">What the report describes.</param>
		/// <param name="observerOwnsSource">True when this observer is the connection that owns the source.</param>
		/// <returns>How this observer receives the report.</returns>
		public static Delivery ResolveDelivery(CombatEventKind kind, bool observerOwnsSource)
		{
			if (observerOwnsSource)
			{
				return Delivery.Reliable;
			}
			return kind.ReachesBystanders() ? Delivery.Unreliable : Delivery.None;
		}
	}

	/// <summary>
	/// Tells everyone who can see a character that it just took damage or was healed.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Ability hits are resolved on the server only, and <c>CharacterDamageController</c> reports
	/// them through in-process static events — so before this message existed no client ever
	/// learned about a hit it did not simulate itself, and the floating combat numbers were
	/// invisible for every ability on every client. The owner's own predicted damage-over-time
	/// ticks did produce a label, and produced it again on every replay of the same tick.
	/// </para>
	/// <para>
	/// This is the single source of combat numbers on a client. The amount is the server's, after
	/// resistance, so what is shown is what actually happened. Sent unreliably to the target's
	/// observers — one lost label is not worth a resend — and coalesced per target per tick, so a
	/// burst of area hits on one creature costs one message rather than one per hit.
	/// </para>
	/// <para>
	/// It also reports a hit the target REFUSED — <see cref="CombatEventKind.Evade"/> or
	/// <see cref="CombatEventKind.Immune"/>, with a zero amount — to the attacker's connection
	/// only (<see cref="CombatEventRules.ReachesBystanders"/>). The two kinds were added to the
	/// existing byte, so the layout is unchanged; a client built before them reads the new values
	/// as ordinary damage of zero.
	/// </para>
	/// </remarks>
	[UseGlobalCustomSerializer]
	public struct CombatEventBroadcast : IBroadcast
	{
		/// <summary>NetworkObject id of the character that took the damage or the heal.</summary>
		public int TargetObjectID;

		/// <summary>NetworkObject id of the character responsible, or 0 when there was none.</summary>
		/// <remarks>
		/// Zero is FishNet's "unset" object id, so it can never collide with a real one. A damage
		/// tick from a lingering poison whose caster has left, or an environmental hazard, sends 0.
		/// </remarks>
		public int SourceObjectID;

		/// <summary>
		/// The amount, after every modifier the server applies. Never negative, and zero for a
		/// refusal (<see cref="CombatEventRules.IsRefusal"/>).
		/// </summary>
		public int Amount;

		/// <summary>What happened; a <see cref="CombatEventKind"/>.</summary>
		public byte Kind;

		/// <summary>
		/// Cached template id of the <c>DamageAttributeTemplate</c> for a damage event, or 0.
		/// </summary>
		/// <remarks>
		/// The client colours the label by damage type. The template id is the smallest handle that
		/// resolves through the existing scriptable-object cache on the client without a second
		/// table to keep in step.
		/// <para>
		/// It travels UNPACKED. Template ids are a deterministic 32-bit hash
		/// (<c>CachedScriptableObject.AddToCache</c>), so they occupy the whole signed range and
		/// are never small: FishNet's signed-packed form zigzags them past 2^28 and spends FIVE
		/// bytes, where unpacked is exactly four. An earlier version of this remark claimed the
		/// opposite and the packed write it defended was the most frequently paid one in the
		/// game — this message is sent per damage event, per observer of the target.
		/// </para>
		/// </remarks>
		public int DamageTemplateID;

		/// <summary>
		/// How many separate hits <see cref="Amount"/> was summed from. Always at least one.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The caster predicted each of them separately.</b> The coalescer merges every hit
		/// sharing a (source, kind, damage type) within one tick into a single entry, which is right
		/// for display — one readable number instead of a stack of labels. But the caster's client
		/// drew one predicted label PER HIT, and <c>PredictedCombatEvents.TryConfirm</c> consumes one
		/// pending entry per report. A three-projectile volley landing together therefore confirmed
		/// one prediction and left the other two to time out and grey themselves out, marking hits
		/// that landed as hits that were denied — the one place the prediction display lied.
		/// </para>
		/// <para>
		/// One packed byte-ish int, and it is 1 for every hit outside a multi-hit burst, so it costs
		/// a single byte in the overwhelming case.
		/// </para>
		/// </remarks>
		public int Occurrences;

		/// <summary>
		/// The target's resource push sequence (<see cref="CharacterResourcesBroadcast.Sequence"/>) as it stood when the
		/// first hit in this report landed: the newest push that does NOT include it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The report is a delta and the push is an absolute, and they travel separately.</b> An observer moves the
		/// bar by the report's amount the moment it lands (<c>CharacterAttributeController.ApplyObservedHealthDelta</c>),
		/// which is only right while the health it holds is from BEFORE the hit. A push sent after the hit already
		/// carries it, and nothing orders the two on the way: they leave from different places in the server's tick, and
		/// the caster gets the report reliably and the push unreliably. When the push won, the delta was taken a second
		/// time: a 2-point damage-over-time tick moved an enemy's bar by 4 and the next push put 2 back.
		/// </para>
		/// <para>
		/// With this the observer skips the delta once it has applied a push newer than this number: the bar already
		/// shows the hit. Two bytes, unpacked, because the counter runs through its whole range.
		/// </para>
		/// </remarks>
		public ushort ResourceSequence;
	}

	/// <summary>
	/// Custom serializer for <see cref="CombatEventBroadcast"/>.
	/// </summary>
	/// <remarks>
	/// Written by hand rather than generated for two reasons: every field is packed, which the
	/// generated writer does for ints anyway but this makes explicit and testable; and the
	/// EditMode tests can round-trip the message without FishNet's IL post-processor having run.
	/// </remarks>
	public static class CombatEventBroadcastSerializer
	{
		/// <summary>Writes a <see cref="CombatEventBroadcast"/>. Discovered by FishNet's codegen by name.</summary>
		public static void WriteCombatEventBroadcast(this Writer writer, CombatEventBroadcast value)
		{
			writer.WriteInt32(value.TargetObjectID);
			writer.WriteInt32(value.SourceObjectID);
			writer.WriteInt32(value.Amount);
			writer.WriteUInt8Unpacked(value.Kind);
			writer.WriteInt32Unpacked(value.DamageTemplateID);
			/* Written last so the field's arrival does not move any existing one. Clamped to at least
			 * one: a producer that leaves it default must still confirm the single prediction its hit
			 * produced, or every un-updated call site silently stops confirming anything. */
			writer.WriteInt32(value.Occurrences < 1 ? 1 : value.Occurrences);
			writer.WriteUInt16Unpacked(value.ResourceSequence);
		}

		/// <summary>Reads a <see cref="CombatEventBroadcast"/> in the order <see cref="WriteCombatEventBroadcast"/> wrote it.</summary>
		public static CombatEventBroadcast ReadCombatEventBroadcast(this Reader reader)
		{
			return new CombatEventBroadcast()
			{
				TargetObjectID = reader.ReadInt32(),
				SourceObjectID = reader.ReadInt32(),
				Amount = reader.ReadInt32(),
				Kind = reader.ReadUInt8Unpacked(),
				DamageTemplateID = reader.ReadInt32Unpacked(),
				Occurrences = reader.ReadInt32(),
				ResourceSequence = reader.ReadUInt16Unpacked(),
			};
		}
	}
}
