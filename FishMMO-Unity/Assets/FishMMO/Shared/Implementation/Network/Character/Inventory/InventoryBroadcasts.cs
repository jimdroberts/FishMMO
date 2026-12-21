using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// The server's correction of one inventory slot the owner's prediction changed (a consumable use it refused or
	/// cancelled): the owner puts the slot back to what the inventory's state holds. Server to owner only.
	/// </summary>
	/// <remarks>
	/// The slots themselves reach the owner as the inventory's state (<c>ItemContainerComponent.Slots</c>); this message
	/// exists because a refused prediction changes nothing on the server, so the state has no change to send. The owner
	/// reads the slot from the state rather than from these fields, which are kept for the sender's log and tests.
	/// </remarks>
	[NetworkType]
	public struct InventorySetItemBroadcast : IMessage
	{
		/// <summary>Unique instance ID of the item.</summary>
		public long InstanceID;
		/// <summary>Template ID of the item type.</summary>
		public int TemplateID;
		/// <summary>Slot index in the inventory.</summary>
		public int Slot;
		/// <summary>Seed value for item randomization or uniqueness.</summary>
		public int Seed;
		/// <summary>Stack size of the item.</summary>
		public uint StackSize;
	}

	/// <summary>
	/// Client request to destroy the item in an inventory slot; from the server, the correction of a slot it holds empty that
	/// the owner's prediction left filled (see <see cref="InventorySetItemBroadcast"/>). The removal itself reaches the owner
	/// as the inventory's state.
	/// </summary>
	[NetworkType]
	public struct InventoryRemoveItemBroadcast : IMessage
	{
		/// <summary>Slot index to remove the item from.</summary>
		public int Slot;
	}

	/// <summary>
	/// Broadcast for swapping two item slots in the inventory or between inventories.
	/// </summary>
	[NetworkType]
	public struct InventorySwapItemSlotsBroadcast : IMessage
	{
		/// <summary>Source slot index.</summary>
		public int From;
		/// <summary>Destination slot index.</summary>
		public int To;
		/// <summary>Type of inventory the item is being moved from.</summary>
		public InventoryType FromInventory;
	}

	/// <summary>
	/// Client request to split part of a stack off into an inventory slot. Issue #198.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Shaped like <see cref="InventorySwapItemSlotsBroadcast"/> on purpose: the destination is
	/// always an inventory slot, <see cref="FromInventory"/> names where the stack is, and the
	/// two indices travel in the same fields — so the failure message, the client's pending-slot
	/// bookkeeping and the server's banker check all treat it exactly as they treat a swap.
	/// </para>
	/// <para>
	/// <b>Never echoed</b>, as a swap no longer is: both slots reach the owner as the inventory's
	/// state, the same way a granted item does.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct InventorySplitItemBroadcast : IMessage
	{
		/// <summary>Slot holding the stack being split, in <see cref="FromInventory"/>.</summary>
		public int From;
		/// <summary>Inventory slot the split half goes to: empty, or a matching stack with room.</summary>
		public int To;
		/// <summary>How much to take. At least 1 and less than the stack holds; anything else is refused.</summary>
		public uint Amount;
		/// <summary>Container holding the stack being split.</summary>
		public InventoryType FromInventory;
	}
}