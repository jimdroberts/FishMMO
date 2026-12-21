using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>Server to client: a Mercenary was spoken to; ask the player whether to hire it.</summary>
	[NetworkType]
	public struct MercenaryOfferBroadcast : IMessage
	{
		/// <summary>The Mercenary spoken to; the hire names it back.</summary>
		public long InteractableID;
		/// <summary>The kit it offers.</summary>
		public int KitID;
		/// <summary>Its name.</summary>
		public string Name;
		/// <summary>What hiring costs.</summary>
		public long Cost;
	}

	/// <summary>Client to server: hire the Mercenary at <see cref="InteractableID"/>.</summary>
	[NetworkType]
	public struct MercenaryHireBroadcast : IMessage
	{
		/// <summary>The Mercenary spoken to.</summary>
		public long InteractableID;
	}

	/// <summary>Client to server: send the mercenary to rest (a temporary dismissal, which frees its party seat).</summary>
	[NetworkType]
	public struct MercenaryDismissBroadcast : IMessage
	{
	}

	/// <summary>Client to server: bring the resting mercenary back (it takes a party seat again).</summary>
	[NetworkType]
	public struct MercenaryReturnBroadcast : IMessage
	{
	}

	/// <summary>Client to server: let the mercenary go for good. Its gear is kept.</summary>
	[NetworkType]
	public struct MercenaryReleaseBroadcast : IMessage
	{
	}

	/// <summary>Client to server (a request) and server to client (the stance now in force).</summary>
	[NetworkType]
	public struct MercenaryStanceBroadcast : IMessage
	{
		/// <summary>When it fights.</summary>
		public PetStance Stance;
	}

	/// <summary>Client to server: put the item in this bag slot on the mercenary (in the gear slot it goes in).</summary>
	[NetworkType]
	public struct MercenaryEquipBroadcast : IMessage
	{
		/// <summary>The inventory slot.</summary>
		public int InventorySlot;
	}

	/// <summary>Client to server: take the item in this gear slot back into the bags.</summary>
	[NetworkType]
	public struct MercenaryUnequipBroadcast : IMessage
	{
		/// <summary>The gear slot (an <see cref="ItemSlot"/>).</summary>
		public byte GearSlot;
	}

	/// <summary>Server to client: the answer to a mercenary request, or news (it died, it went to rest).</summary>
	[NetworkType]
	public struct MercenaryResultBroadcast : IMessage
	{
		/// <summary>What happened.</summary>
		public MercenaryResult Result;
		/// <summary>The mercenary's or kit's name, for the message.</summary>
		public string Name;
	}

	/* The player's mercenary state (kit, name, resting, stance) is MercenaryControllerComponent's, and its gear is the
	 * gear container's own slots (ItemContainerComponent): both on the player's character, reaching its owner. */
}
