using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Action that dispels (removes) a specified number of buffs and/or debuffs from a target character.
	/// </summary>
	[Serializable]
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	public class ApplyDispelAction : BaseAction
	{
		/// <summary>
		/// The value provider that determines the number of buffs and/or debuffs to remove.
		/// </summary>
		[Tooltip("The value provider that determines the number of buffs/debuffs to remove.")]
		[SerializeReference, SubclassSelector]
		public IIntValueProvider AmountToRemoveValue;

		/// <summary>
		/// Whether to include debuffs in the dispel operation.
		/// </summary>
		public bool IncludeDebuffs;

		/// <summary>
		/// Whether to include buffs in the dispel operation.
		/// </summary>
		public bool IncludeBuffs;

		/// <summary>
		/// Salt distinguishing this action's stream from any other consumer of the same event.
		/// </summary>
		/// <remarks>
		/// A constant, deliberately. The seed must be a function of things every peer agrees on —
		/// the initiator's network id and the event's tick — and nothing else. Distinct from
		/// <c>RandomTargetSelector</c>'s salt so a dispel and a random selection in one event chain
		/// walk different sequences rather than the same one.
		/// </remarks>
		private const int DispelSelectionSalt = 0x4453_504C; // "DSPL"

		/// <summary>What this changes is corrected state, so a replayed self-cast applies it again (see BaseAction.ReappliesOnReplay).</summary>
		public override bool ReappliesOnReplay => true;

		/// <summary>
		/// A dispel that may strip buffs is refused outright on a character the harm rule protects (see Execute), so it leaves
		/// a friend as it was (see BaseAction.HarmsOnly). A cleanse of debuffs only is help, and may be what a friend is hit for.
		/// </summary>
		public override bool HarmsOnly => IncludeBuffs;

		/// <summary>
		/// What the dispel removes, in the words a tooltip uses: "Removes up to 2 buffs".
		/// </summary>
		/// <remarks>
		/// Without this a dispel contributed nothing, and an ability whose only effect is a dispel
		/// showed a tooltip with no effect on it at all.
		/// </remarks>
		public override string GetTooltipContribution()
		{
			string what = IncludeBuffs && IncludeDebuffs ? "buffs or debuffs"
				: IncludeBuffs ? "buffs"
				: IncludeDebuffs ? "debuffs"
				: null;
			if (what == null)
			{
				return null;
			}
			string amount = AmountToRemoveValue?.Describe();
			return amount == null ? $"Removes {what}" : $"Removes up to {amount} {what}";
		}

		/// <summary>
		/// Removes a computed number of buffs and/or debuffs from the target character.
		/// </summary>
		/// <param name="initiator">The character initiating the action.</param>
		/// <param name="eventData">The event data containing the target information.</param>
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			if (AmountToRemoveValue == null)
			{
				Log.Warning("ApplyDispelAction", "AmountToRemoveValue provider is null.");
				return;
			}

			/* Drawn BEFORE the peer gate, never after — see AbilityObject.RNG. A provider may
			 * consume the ability object's generator, which every action in the event chain shares,
			 * so evaluating it behind the gate advanced it only on the peers that pass. The null
			 * guard above may precede it: an authoring fault answers the same on every peer,
			 * whereas the gate and the target resolution below do not. */
			int amountToRemove = AmountToRemoveValue.GetValue(initiator, eventData);

			/* Server only. State forwarding is off, so an observer never simulates another
			 * character and has nothing to predict here; the outcome reaches every peer through the
			 * authoritative paths (reconcile, observer broadcast). Running it locally as well would
			 * apply the effect twice on the peer that also happens to be the server, and produce a
			 * value on a client that the server never agreed to. */
			if (!EcaAuthority.IsServer(initiator, eventData))
			{
				return;
			}

			if (!TryResolveTarget(eventData, out ICharacter target))
			{
				return;
			}

			/* Stripping someone's buffs is hostile; stripping only their debuffs is a cleanse, which anyone may give. So a dispel
			 * that may take buffs answers to the harm rule (CharacterEvade, HarmRule) when it lands on another character. */
			if (IncludeBuffs && !ReferenceEquals(target, initiator) && CharacterEvade.RefusesHostileEffects(target, initiator))
			{
				return;
			}

			if (target.TryGet(out IBuffController defenderBuffController))
			{
				/* This event chain's OWN stream, never the shared generator, because this action is
				 * server-only.
				 *
				 * eventData.RNG is threaded onto an ability object's event payloads and is advanced
				 * by side effect, so drawing from it behind a peer gate advances it on the server
				 * alone — and an ungated action later in the same chain (AbilityRicochetHitAction) then
				 * reads a different number, putting an observer's copy of a forking projectile on a
				 * heading the server never took. That is the rule stated on AbilityObject.RNG, and
				 * a dispel is its worst shape: the loop below draws a VARIABLE number of times,
				 * bounded by an authored value and by how many buffs the victim happens to be
				 * carrying, so the two streams do not merely differ by one draw.
				 *
				 * Hoisting the draws above the gate is not available here the way it was for
				 * ConsumeResourceAction — removing buffs IS the server-only effect, not a decision
				 * taken once a value is known. So the effect takes its own stream instead.
				 *
				 * IndependentRNG rather than DeriveRNG: the latter is a pure factory and returns a
				 * fresh generator every call, so the loop below would draw the SAME index every
				 * iteration and strip one buff repeatedly. Memoised per (event chain, salt), the
				 * sequence advances exactly as the shared one would. Seeded from values every peer
				 * agrees on, so which buffs are stripped stays reproducible run to run — all a
				 * server-only roll ever needed. */
				DeterministicRNG rng = eventData != null
					? eventData.IndependentRNG(DispelSelectionSalt)
					: new DeterministicRNG(EventData.DeriveSeed(0, 0u, DispelSelectionSalt));

				// Counted without handing the buffs out (BuffController.ReadBuffs); each removal tells the controller itself.
				SortedDictionary<int, Buff> held = BuffController.ReadBuffs(defenderBuffController);
				for (int i = 0; i < amountToRemove && held != null && held.Count > 0; ++i)
				{
					defenderBuffController.RemoveRandom(rng, IncludeBuffs, IncludeDebuffs);
				}
			}
		}
	}
}