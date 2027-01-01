using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>Server to client: a dye merchant serves this player; the window opens.</summary>
	[NetworkType]
	public struct DyeMerchantBroadcast : IMessage
	{
		/// <summary>ID of the dye merchant.</summary>
		public long InteractableID;
		/// <summary>What one dye costs this player here.</summary>
		public int Price;
	}

	/// <summary>
	/// Client to server: dye an item, or give it its own colours back. The item stays where it is; it is named by its place and
	/// its ID, so a request that crosses a move dyes nothing else.
	/// </summary>
	[NetworkType]
	public struct DyeItemBroadcast : IMessage
	{
		/// <summary>ID of the dye merchant.</summary>
		public long InteractableID;
		/// <summary>Where the item is: the bags, the equipment or the appearance slots.</summary>
		public InventoryType Container;
		/// <summary>Its slot there.</summary>
		public int Slot;
		/// <summary>Its ID.</summary>
		public long ItemID;
		/// <summary>The dye (<see cref="ItemDye"/>); <see cref="ItemDye.None"/> for its own colours.</summary>
		public int Dye;
	}

	/// <summary>Server to client: the answer to a <see cref="DyeItemBroadcast"/>, whatever became of it.</summary>
	[NetworkType]
	public struct DyeItemResultBroadcast : IMessage
	{
		/// <summary>ID of the item the request named.</summary>
		public long ItemID;
		/// <summary>Why it was refused, or <see cref="DyeItemFailure.None"/>.</summary>
		public DyeItemFailure Failure;
		/// <summary>What was charged.</summary>
		public int Charged;
	}

	/// <summary>Why an item was not dyed.</summary>
	public enum DyeItemFailure : byte
	{
		/// <summary>It was dyed.</summary>
		None = 0,
		/// <summary>The dye merchant is gone, too far away, or serves nobody now.</summary>
		Unavailable,
		/// <summary>The character cannot act.</summary>
		CannotAct,
		/// <summary>The item is not where the request said.</summary>
		ItemMoved,
		/// <summary>Only equipment takes a dye.</summary>
		NotEquipment,
		/// <summary>The number is no dye.</summary>
		InvalidDye,
		/// <summary>The item is that colour already.</summary>
		SameDye,
		/// <summary>The character cannot pay.</summary>
		InsufficientFunds,
		/// <summary>The item, or the player's last request, is still being handled.</summary>
		Busy,
	}
}
