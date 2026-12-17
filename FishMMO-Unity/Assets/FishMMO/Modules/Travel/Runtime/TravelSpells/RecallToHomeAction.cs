using System;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// The Recall to Home spell's effect: sends the caster to the housing plot it owns, in this scene or another.
	/// </summary>
	/// <remarks>
	/// <para>Server only, and always the caster: put it on the spawn event of an ability whose object is an invisible pulse at
	/// the caster's feet (<c>PointBlank</c>), like the other travel spells. Castable in combat; the ability should carry
	/// <c>InterruptedByDamage</c>.</para>
	/// <para>Which plot is home is the Housing module's to say and takes a database read, so the move is made by the server's gate
	/// system once it has answered (<see cref="IGateHost.RecallHome"/>). The caster lands on the street in front of its deed
	/// post. Not to be confused with Portal to Bind, which goes to the bindstone the caster last used.</para>
	/// </remarks>
	[Serializable]
	public class RecallToHomeAction : BaseAction
	{
		/// <summary>What the caster is told when it owns no plot.</summary>
		public const string NoHomeText = "You do not own a home. Buy a plot of land first.";

		/// <summary>What the caster is told when its plot could not be looked up or found.</summary>
		public const string UnreachableText = "Your home cannot be reached right now.";

		public override void Execute(ICharacter initiator, EventData eventData)
		{
			if (!EcaAuthority.IsServer(initiator, eventData) || initiator is not IPlayerCharacter player)
			{
				return;
			}

			TravelSpellRefusal refusal = Decide(player, hasHome: true);
			IGateHost host = GateHost.Current;
			if (refusal == TravelSpellRefusal.None && host == null)
			{
				refusal = TravelSpellRefusal.TransferFailed;
			}
			if (refusal != TravelSpellRefusal.None)
			{
				TravelSpellFeedback.Toast(player, TravelSpellRules.Describe(refusal, NoHomeText));
				return;
			}
			host.RecallHome(player);
		}

		/// <summary>The travel spells' shared rules for <paramref name="player"/>: asked when the cast ends, and again once its home is known.</summary>
		public static TravelSpellRefusal Decide(IPlayerCharacter player, bool hasHome)
		{
			return TravelSpellRules.Decide(
				CharacterStateValidation.CanAct(player),
				TravelSpellFeedback.InArena(player),
				NoTravelZone.Blocks(player),
				hasHome);
		}

		public override string GetTooltipContribution()
		{
			return "Returns you to the home you own";
		}
	}
}
