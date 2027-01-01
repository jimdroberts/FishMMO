using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Serializers;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// A player's appearance items (<see cref="IAppearanceController"/>), saved in the <see cref="InventoryType.Appearance"/>
	/// container (<see cref="ModuleItemContainers"/>). The server moves them (<see cref="AppearanceSetBroadcast"/>,
	/// <see cref="AppearanceClearBroadcast"/>); the owner receives the items, everyone else what is needed to draw them.
	/// </summary>
	/// <remarks>
	/// Not predicted, as equipment is: nothing in the simulation reads it. An item is only ever put in a slot, never equipped
	/// (<see cref="ItemEquippable.Equip"/>), so its attributes are never applied. What draws a character listens to
	/// <see cref="IItemContainer.OnSlotUpdated"/>.
	/// </remarks>
	public class AppearanceController : ItemContainer<AppearanceControllerComponent>, IAppearanceController
	{
		/// <summary>One slot for every equipment slot.</summary>
		public static readonly int SlotCount = Enum.GetNames(typeof(ItemSlot)).Length;

		/// <inheritdoc />
		public override void OnAwake()
		{
			AddSlots(null, SlotCount);
		}

		/// <inheritdoc />
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			Clear();
		}

		/// <inheritdoc />
		public bool Fits(Item item, int slot) => FitsSlot(item, slot);

		/// <summary>The equipment's own rule: an item goes in the slot its template names, and in no other.</summary>
		public static bool FitsSlot(Item item, int slot)
		{
			return slot >= 0 && slot < SlotCount && item?.Template is EquippableItemTemplate template && (int)template.Slot == slot;
		}

		/// <summary>Server: writes the slot to both layers, the owner's and the one everybody else draws from.</summary>
		protected override void WriteSlot(int slot)
		{
			base.WriteSlot(slot);

			AppearanceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || !IsValidSlot(slot))
			{
				return;
			}
			Item item = Items[slot];
			if (item == null || item.Template == null)
			{
				component.ObservedSlots.Remove((byte)slot);
				return;
			}
			component.ObservedSlots[(byte)slot] = new EquipmentObservedSlotData()
			{
				TemplateID = item.Template.ID,
				Seed = item.IsGenerated ? item.Generator.Seed : 0,
				Dye = item.Dye,
			};
		}

		/// <summary>Client: the owner puts its own layer in, everybody else the observers'.</summary>
		protected override void ReadSlots(AppearanceControllerComponent component, bool isSpawn)
		{
			if (base.IsController(ControllerType.Client))
			{
				base.ReadSlots(component, isSpawn);
				return;
			}
			// Few slots, seldom changed, and one that already shows what it should is left alone: all of them each time.
			for (int slot = 0; slot < Items.Count; ++slot)
			{
				component.ObservedSlots.TryGetValue((byte)slot, out EquipmentObservedSlotData data);
				ShowObserved(slot, data);
			}
		}

		/// <summary>Observer: shows one slot as the server has it. The item made here has no identity and is only drawn.</summary>
		internal void ShowObserved(int slot, EquipmentObservedSlotData data)
		{
			Item current = Items[slot];
			if (data.TemplateID == 0)
			{
				if (current != null)
				{
					SetItemSlot(null, slot);
				}
				return;
			}
			if (current?.Template != null && current.Template.ID == data.TemplateID && (current.IsGenerated ? current.Generator.Seed : 0) == data.Seed)
			{
				if (current.SetDye(data.Dye))
				{
					SetItemSlot(current, slot);
				}
				return;
			}
			BaseItemTemplate template = BaseItemTemplate.Get<BaseItemTemplate>(data.TemplateID);
			if (template == null)
			{
				Log.Warning("AppearanceController", $"No BaseItemTemplate is registered for id {data.TemplateID} (slot {slot}); the slot shows what is equipped.");
				SetItemSlot(null, slot);
				return;
			}
			SetItemSlot(new Item(0, data.Seed, template, 1, data.Dye), slot);
		}
	}

	/// <summary>
	/// A player's appearance slots: the owner's layer (<see cref="ItemContainerComponent.Slots"/>, the items themselves) and,
	/// in this one, what everybody else draws. The server alone writes either.
	/// </summary>
	[Audience(ComponentAudience.ObserversExceptController)]
	public partial class AppearanceControllerComponent : ItemContainerComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<byte, EquipmentObservedSlotData>, Dictionary<byte, EquipmentObservedSlotData>>
	{
		/// <summary>The slots that hold an item, by slot index (a byte cast of <see cref="ItemSlot"/>).</summary>
		public readonly NetworkDictionaryMember<byte, EquipmentObservedSlotData> ObservedSlots = new();

		/// <summary>The server alone writes the slots: a client's write is rejected.</summary>
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<byte, EquipmentObservedSlotData> networkMember, Dictionary<byte, EquipmentObservedSlotData> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
