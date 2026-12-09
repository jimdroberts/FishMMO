using System;
using FishMMO.Logging;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Condition that checks if a character is in a party, with optional inversion.
	/// </summary>
	[Serializable]
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	public class HasPartyCondition : BaseCondition
	{
		/// <inheritdoc />
		public override bool Evaluate(ICharacter initiator, EventData eventData)
		{
			ICharacter characterToCheck = (eventData?.TargetCharacter ?? initiator);
			if (!characterToCheck.TryGet(out IPartyController partyController))
			{
				Log.Warning("HasPartyCondition", $"Character '{characterToCheck?.Name}' does not have a Party Controller. Condition failed.");
				return false;
			}
			bool isInParty = partyController.ID != 0;
			return isInParty;
		}
	}
}