using System.Runtime.CompilerServices;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls the player's bank inventory, handling currency and item slots.
	/// The slots reach the owner as the container's state (<see cref="ItemContainerComponent"/>).
	/// </summary>
	public class BankController : ItemContainer, IBankController
	{
		/// <summary>
		/// The ID of the last interactable bank object used by the player.
		/// Used for tracking which bank was accessed most recently.
		/// </summary>
		public long LastInteractableID { get; set; }

		/// <summary>
		/// Called when the bank controller is initialized. Resets currency and adds 100 item slots.
		/// </summary>
		public override void OnAwake()
		{
			AddSlots(null, 100);
		}

		/// <summary>
		/// Resets the state of the bank controller, clearing all items and calling base reset logic.
		/// </summary>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			LastInteractableID = 0;
			Clear();
		}

#if !UNITY_SERVER
		/// <summary>
		/// Called when the character starts. Disables the controller for non-owners; the owner's slots arrive as the
		/// container's state.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!base.IsOwner)
			{
				enabled = false;
			}
		}
#endif

		/// <summary>
		/// Determines if two item slots can be swapped, preventing swaps within the same bank slot.
		/// </summary>
		/// <param name="from">The source slot index.</param>
		/// <param name="to">The destination slot index.</param>
		/// <param name="fromInventory">The inventory type of the source slot.</param>
		/// <returns>True if the slots can be swapped, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool CanSwapItemSlots(int from, int to, InventoryType fromInventory)
		{
			return !(fromInventory == InventoryType.Bank && from == to);
		}
	}
}