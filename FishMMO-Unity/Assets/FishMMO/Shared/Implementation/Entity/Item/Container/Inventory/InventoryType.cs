namespace FishMMO.Shared
{
	/// <summary>
	/// Specifies the types of inventories available to a character, used for item management and slot operations.
	/// </summary>
	public enum InventoryType : byte
	{
		/// <summary>
		/// The main inventory for storing general items.
		/// </summary>
		Inventory = 0,

		/// <summary>
		/// The equipment inventory for storing equipped items (e.g., armor, weapons).
		/// </summary>
		Equipment = 1,

		/// <summary>
		/// The bank inventory for storing items in a bank or safe location.
		/// </summary>
		Bank = 2,

		/// <summary>
		/// The gear a character keeps for its hired mercenary (the Mercenaries module). It stays the character's when the
		/// mercenary dies or rests, and goes onto the next one hired.
		/// </summary>
		MercenaryEquipment = 3,

		/// <summary>
		/// The items a character is seen in instead of what it has equipped, one slot per <see cref="ItemSlot"/>. They change
		/// how it looks and nothing else.
		/// </summary>
		Appearance = 4,
	}
}
