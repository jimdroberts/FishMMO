using System;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>ECA action that opens the dye merchant's window for the interacting player. Server only.</summary>
	[Serializable]
	public class SendDyeMerchantBroadcastAction : BaseAction
	{
		/// <inheritdoc />
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			if (!IsServer(initiator) || initiator is not IPlayerCharacter player ||
				!eventData.TryGet(out PlayerInteractionEventData data) || data.Interactable is not DyeMerchant merchant)
			{
				return;
			}
			SendToOwner(player, new DyeMerchantBroadcast() { InteractableID = merchant.ID, Price = merchant.PriceFor(player) });
		}
	}
}
