using System;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA action that applies a buff to a character in a region, and by default takes it off again when the character
	/// leaves. Server-only (gameplay state); suppressed during prediction reconciliation.
	/// </summary>
	/// <remarks>
	/// The removal needs no exit trigger: the region ends it on every path that ends membership (<see cref="RegionBuffCredits"/>),
	/// and only for a buff this region put on, never one the character already had from elsewhere. Untick
	/// <see cref="RemoveOnExit"/> for a buff that lingers after leaving (a blessing that runs its own duration).
	/// </remarks>
	[Serializable]
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	public class ApplyRegionBuffAction : BaseAction
	{
		/// <summary>
		/// The buff template to apply.
		/// </summary>
		[Tooltip("The buff template to apply to the character.")]
		public BaseBuffTemplate Buff;

		/// <summary>True: the buff comes off when the character leaves the region (only if the region put it on).</summary>
		[Tooltip("Take the buff off when the character leaves the region (only one this region put on). Untick for a buff that lingers and runs its own duration.")]
		public bool RemoveOnExit = true;

		/// <inheritdoc />
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			if (initiator == null || Buff == null) return;

			// Server authoritative: buffs are gameplay state and must only be applied on the
			// server (also refuses during reconcile replay as belt-and-braces).
			if (!RegionActionGate.ShouldExecuteGameplay(initiator, eventData))
			{
				return;
			}

			if (!initiator.TryGet(out IBuffController buffController)) return;

			// ApplyAuthoritative self-corrects to the replicate domain via
			// BuffController's last replicate tick. The tick argument is only used as a
			// fallback before the first OnReplicate fires.
			/* No caster: a region applies its buff by virtue of the character standing in it, so
			 * there is nobody to credit for a tick. Damage from an environmental hazard should not
			 * be attributed to the person it happens to be hurting. */
			Region region = RemoveOnExit && eventData != null && eventData.TryGet(out RegionEventData regionEvent) ? regionEvent.Region : null;
			// Credited only when the region is what put it on: a buff already held from elsewhere stays when the character leaves.
			bool credit = region != null &&
				RegionBuffCredits.CreditsApply(region, initiator.ID, Buff.ID, BuffController.Holds(buffController, Buff.ID));
			buffController.ApplyAuthoritative(Buff, initiator.GetLocalTick());
			if (credit && BuffController.Holds(buffController, Buff.ID))
			{
				RegionBuffCredits.Credit(region, initiator.ID, Buff.ID);
			}
		}
	}
}