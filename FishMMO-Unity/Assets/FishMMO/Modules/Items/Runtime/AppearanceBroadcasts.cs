using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Client to server: wear the item in this bag slot for its looks. It goes in the appearance slot of its own kind, and what
	/// was there comes back to the bag slot. The containers' state is the answer; a refusal is an
	/// <see cref="ItemOperationFailedBroadcast"/>.
	/// </summary>
	[NetworkType]
	public struct AppearanceSetBroadcast : IMessage
	{
		/// <summary>The bag slot.</summary>
		public int InventorySlot;
	}

	/// <summary>Client to server: take an appearance item back into the bags.</summary>
	[NetworkType]
	public struct AppearanceClearBroadcast : IMessage
	{
		/// <summary>The appearance slot (an <see cref="ItemSlot"/>).</summary>
		public byte Slot;
		/// <summary>The bag slot it goes to, which must be empty or hold an item for the same slot; -1 for the first empty one.</summary>
		public int InventorySlot;
	}
}
