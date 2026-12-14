using System;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Condition that checks a character's standing with a faction: true when it is at least
	/// <see cref="MinimumStanding"/> (allied, by default).
	/// </summary>
	[Serializable]
	public sealed class HasFactionCondition : BaseCondition
	{
		/// <summary>
		/// The faction template the character must belong to.
		/// </summary>
		public FactionTemplate FactionTemplate;

		/// <summary>
		/// The standing the character must hold with <see cref="FactionTemplate"/> (earned or derived). Every character has a
		/// standing with every faction, so the default asks for an ally: just past the neutral band.
		/// </summary>
		public int MinimumStanding = FactionTemplate.NeutralBand + 1;

		/// <summary>
		/// Evaluates whether the character has the specified faction.
		/// </summary>
		/// <param name="initiator">The character initiating the check.</param>
		/// <param name="eventData">Optional event data for target redirection.</param>
		/// <returns>True if the character has the faction; otherwise, false.</returns>
		public override bool Evaluate(ICharacter initiator, EventData eventData = null)
		{
			if (FactionTemplate == null) return false;

			ICharacter characterToCheck = (eventData?.TargetCharacter ?? initiator);

			if (characterToCheck == null) return false;
			if (!characterToCheck.TryGet(out IFactionStandings factionController)) return false;

			return factionController.GetStanding(FactionTemplate) >= MinimumStanding;
		}

		/// <inheritdoc />
		public override string GetTooltipContribution()
		{
			return FactionTemplate?.Name;
		}
	}
}