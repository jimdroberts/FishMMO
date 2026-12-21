using Nucleus.Managers.Messages;
using System.Runtime.CompilerServices;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls the character's inventory slots, handling item activation, slot manipulation, and network synchronization.
	/// The slots reach the owner as the container's state (<see cref="ItemContainerComponent"/>); the server's corrections of
	/// a slot the owner's prediction changed arrive as messages.
	/// </summary>
	public class InventoryController : ItemContainer, IInventoryController
	{
		/// <summary>
		/// Called when the inventory controller is initialized. Adds 32 slots for items.
		/// </summary>
		public override void OnAwake()
		{
			AddSlots(null, 32);
		}

		/// <summary>
		/// Resets the state of the inventory controller, clearing all items and calling base reset logic.
		/// </summary>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			Clear();
		}

#if !UNITY_SERVER
		/// <summary>
		/// Called when the character starts. Registers the owner's handlers for the server's slot corrections.
		/// Disables the controller for non-owners.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!base.IsOwner)
			{
				enabled = false;
				return;
			}

			NetworkManager.MessageManager.RegisterMessageHandler<InventorySetItemBroadcast>(OnClientInventorySetItemBroadcastReceived);
			NetworkManager.MessageManager.RegisterMessageHandler<InventoryRemoveItemBroadcast>(OnClientInventoryRemoveItemBroadcastReceived);
		}

		/// <summary>
		/// Called when the character stops. Unregisters the owner's correction handlers.
		/// </summary>
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (base.IsOwner && NetworkManager != null)
			{
				NetworkManager.MessageManager.UnregisterMessageHandler<InventorySetItemBroadcast>(OnClientInventorySetItemBroadcastReceived);
				NetworkManager.MessageManager.UnregisterMessageHandler<InventoryRemoveItemBroadcast>(OnClientInventoryRemoveItemBroadcastReceived);
			}
		}

		/// <summary>
		/// The server's correction of a slot the owner's prediction changed (a consumable use it refused or cancelled): the
		/// slot is put back to what the server holds (<see cref="ItemContainer{TComponent}.ReadSlot(int)"/>).
		/// </summary>
		/// <remarks>
		/// Read from the container's state rather than from the message: the state is never older than the message, so a
		/// correction that arrives late cannot put back a value the slot has since moved on from.
		/// </remarks>
		/// <param name="context">The message's context.</param>
		/// <param name="msg">The slot to correct.</param>
		private void OnClientInventorySetItemBroadcastReceived(in MessageContext context, InventorySetItemBroadcast msg)
		{
			ReadSlot(msg.Slot);
		}

		/// <summary>
		/// The server's correction of a slot it holds empty that the owner's prediction left filled: the slot is put back to
		/// what the server holds (<see cref="ItemContainer{TComponent}.ReadSlot(int)"/>).
		/// </summary>
		/// <param name="context">The message's context.</param>
		/// <param name="msg">The slot to correct.</param>
		private void OnClientInventoryRemoveItemBroadcastReceived(in MessageContext context, InventoryRemoveItemBroadcast msg)
		{
			ReadSlot(msg.Slot);
		}
#endif

		/// <summary>
		/// Activates the item in the specified inventory slot, typically triggering its use effect.
		/// Only activates if the character is alive and the item exists in the slot.
		/// </summary>
		/// <param name="index">The inventory slot index to activate.</param>
		public void Activate(int index)
		{
			if (!Character.TryGet(out ICharacterDamageController damageController) ||
				!damageController.IsAlive)
			{
				// Cannot activate an item while dead.
				return;
			}

			if (!TryGetItem(index, out Item item))
			{
				return;
			}

			/* Consumables go through the ability controller, which is what owns activation.
			 *
			 * This method was a log line and a commented-out call, so the whole consumable
			 * pipeline — the queue, the predicted activation window, the cooldown, the slot lock,
			 * the charge decrement — was unreachable from the game. A potion could be bought,
			 * carried and hotkeyed, and clicking it did nothing at all.
			 *
			 * ActivateConsumable is the only entry point: it pre-filters on the client, queues the
			 * use into the next replicate, and the server re-validates everything authoritatively.
			 * Nothing is consumed here. */
			if (item.Template is ConsumableTemplate &&
				Character.TryGet(out IAbilityController abilityController))
			{
				abilityController.ActivateConsumable(item);
				return;
			}

			/* Anything else has no "use" yet. Said once per attempt rather than silently, because
			 * silence here is what made the consumable gap invisible for so long. */
			Log.Debug("InventoryController", $"Item in slot[{index}] has no use action.");
		}

		/// <summary>
		/// Determines if two item slots can be swapped, preventing swaps within the same inventory slot.
		/// </summary>
		/// <param name="from">The source slot index.</param>
		/// <param name="to">The destination slot index.</param>
		/// <param name="fromInventory">The inventory type of the source slot.</param>
		/// <returns>True if the slots can be swapped, false otherwise.</returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool CanSwapItemSlots(int from, int to, InventoryType fromInventory)
		{
			return !(fromInventory == InventoryType.Inventory && from == to);
		}
	}
}