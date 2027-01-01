using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Transports;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	public partial class CharacterInventorySystem
	{
		/// <summary>Wears a bag item for its looks, in the slot it goes in, swapping out what is there.</summary>
		private void OnServerAppearanceSetBroadcastReceived(Connection conn, AppearanceSetBroadcast msg, Channel channel)
		{
			HandleAppearanceRequest(conn, ItemOperationType.AppearanceSet, InventoryType.Inventory, msg.InventorySlot, -1, (character, inventory, appearance) =>
				inventory.IsValidSlot(msg.InventorySlot) && inventory.TryGetItem(msg.InventorySlot, out Item item) &&
				item.Template is EquippableItemTemplate template && MoveAppearance(character, inventory, msg.InventorySlot, appearance, (int)template.Slot, toAppearance: true));
		}

		/// <summary>Takes an appearance item back into the bags.</summary>
		private void OnServerAppearanceClearBroadcastReceived(Connection conn, AppearanceClearBroadcast msg, Channel channel)
		{
			HandleAppearanceRequest(conn, ItemOperationType.AppearanceClear, InventoryType.Appearance, msg.Slot, msg.InventorySlot, (character, inventory, appearance) =>
			{
				int bagSlot = msg.InventorySlot;
				if (bagSlot < 0)
				{
					bagSlot = inventory.Items.FindIndex(item => item == null);
				}
				return MoveAppearance(character, inventory, bagSlot, appearance, msg.Slot, toAppearance: false);
			});
		}

		private delegate bool AppearanceRequest(IPlayerCharacter character, IInventoryController inventory, IAppearanceController appearance);

		/// <summary>The gates every appearance request passes, and the answer when it is refused.</summary>
		private void HandleAppearanceRequest(Connection conn, ItemOperationType operation, InventoryType container, int slot, int secondarySlot, AppearanceRequest request)
		{
			if (conn == null || conn.FirstObject() == null)
			{
				return;
			}
			if (!TryBeginIngressGuard(conn.Key(), IngressOperation.Appearance, out long guardKey))
			{
				SendItemOperationFailed(conn, operation, ItemOperationFailureReason.Throttled, container, slot, secondarySlot);
				return;
			}
			bool succeeded = false;
			try
			{
				IPlayerCharacter character = conn.FirstObject().GetComponent<IPlayerCharacter>();
				succeeded = character != null && CharacterStateValidation.CanAct(character) &&
					character.TryGet(out IInventoryController inventory) && character.TryGet(out IAppearanceController appearance) &&
					request(character, inventory, appearance);
			}
			finally
			{
				EndIngressGuard(guardKey);
				if (!succeeded)
				{
					SendItemOperationFailed(conn, operation, ItemOperationFailureReason.Rejected, container, slot, secondarySlot);
				}
			}
		}

		/// <summary>
		/// Swaps a bag slot with an appearance slot, both saved together, when what ends up in the appearance slot belongs there
		/// and has the identity its row is written by.
		/// </summary>
		private bool MoveAppearance(IPlayerCharacter character, IInventoryController inventory, int bagSlot, IAppearanceController appearance, int slot, bool toAppearance)
		{
			if (!inventory.IsValidSlot(bagSlot) || !appearance.IsValidSlot(slot))
			{
				return false;
			}
			if (inventory.TryGetItem(bagSlot, out Item incoming) && (incoming.ID <= 0 || !appearance.Fits(incoming, slot)))
			{
				return false;
			}
			// The containers' own state carries both sides to the client.
			return toAppearance
				? TryMoveBetweenContainers(character, inventory, InventoryType.Inventory, bagSlot, appearance, InventoryType.Appearance, slot, "AppearanceSet", out List<Item> _, out List<Item> _)
				: TryMoveBetweenContainers(character, appearance, InventoryType.Appearance, slot, inventory, InventoryType.Inventory, bagSlot, "AppearanceClear", out List<Item> _, out List<Item> _);
		}
	}
}
