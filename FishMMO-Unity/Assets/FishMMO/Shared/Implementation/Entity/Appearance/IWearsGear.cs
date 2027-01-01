using System;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character other than a player that is seen in what it wears (a hired mercenary). The visuals that dress a player from
	/// its equipment dress one of these from here, on every client that sees it.
	/// </summary>
	public interface IWearsGear
	{
		/// <summary>Raised on a client when an item goes on, with its slot.</summary>
		event Action<Item, ItemSlot> OnGearWorn;

		/// <summary>Raised on a client when an item comes off, with its slot.</summary>
		event Action<Item, ItemSlot> OnGearTakenOff;

		/// <summary>Raised on a client when an item it is seen in changed colour where it is, with its slot.</summary>
		event Action<Item, ItemSlot> OnGearDyed;

		/// <summary>What is seen worn in a slot, on this client.</summary>
		bool TryGetSeenGear(ItemSlot slot, out Item item);
	}
}
