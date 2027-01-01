using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// The dye merchant's window: place a piece of equipment, pick a color, dye it, or give it its own colors back.
	/// </summary>
	/// <remarks>
	/// Placing an item takes it from nowhere: the window keeps the item's ID and finds the item again each time it needs it, in
	/// the bags, worn, or in the appearance slots, so it can be moved while the window is open. The server decides everything.
	/// </remarks>
	public class UITKDyeMerchant : UITKCharacterControl
	{
		private const string CSS_FILLED = "dye-slot--filled";
		private const string CSS_NO_COLOR = "dye-swatch--none";
		private const string CSS_SHORT = "dye-balance--short";
		private const string NO_ITEM_NAME = "No item placed";
		private const string NO_ITEM_META = "Drag equipment here from your bags or your character sheet.";
		private const string OWN_COLORS = "Own colors";

		/// <summary>Seconds to wait for the server's answer.</summary>
		private const float REPLY_TIMEOUT = 10.0f;

		/// <summary>The currency a dye is paid in, to show the balance.</summary>
		[TemplateReference(typeof(CharacterAttributeTemplate))]
		public int CurrencyTemplateID;

		private static readonly InventoryType[] places = { InventoryType.Inventory, InventoryType.Equipment, InventoryType.Appearance };

		private long interactableID;
		private int price;

		/// <summary>The placed item's ID, 0 for none, and where it was last seen.</summary>
		private long placedID;
		private InventoryType placedIn;
		private int placedSlot;

		/// <summary>The color picked, <see cref="ItemDye.None"/> until one is.</summary>
		private int pickedDye = ItemDye.None;
		private string status = string.Empty;
		private readonly PendingReplyGuard pending = new PendingReplyGuard();

		// What the window shows now, so it is only written when that changes.
		private Item shownItem;
		private int shownDye;
		private long shownBalance = -1;

		private VisualElement slot;
		private VisualElement slotIcon;
		private Label slotLabel;
		private Label itemName;
		private Label itemMeta;
		private VisualElement currentSwatch;
		private Label currentValue;
		private Button newSwatch;
		private Label newValue;
		private Label costLabel;
		private Label balanceLabel;
		private Label statusLabel;
		private Button resetButton;
		private Button dyeButton;

		/// <inheritdoc />
		protected override bool OpensInventoryOnShow => true;

		/// <inheritdoc />
		public override void OnClientSet()
		{
			Client.NetworkManager.MessageManager.RegisterMessageHandler<DyeMerchantBroadcast>(OnDyeMerchantReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<DyeItemResultBroadcast>(OnDyeItemResultReceived);
		}

		/// <inheritdoc />
		public override void OnClientUnset()
		{
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<DyeMerchantBroadcast>(OnDyeMerchantReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<DyeItemResultBroadcast>(OnDyeItemResultReceived);
		}

		/// <inheritdoc />
		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}
			slot = root.Q("dye-slot");
			slotIcon = root.Q("dye-slot-icon");
			slotLabel = root.Q<Label>("dye-slot-label");
			itemName = root.Q<Label>("dye-item-name");
			itemMeta = root.Q<Label>("dye-item-meta");
			currentSwatch = root.Q("dye-current-swatch");
			currentValue = root.Q<Label>("dye-current-value");
			newSwatch = root.Q<Button>("dye-new-swatch");
			newValue = root.Q<Label>("dye-new-value");
			costLabel = root.Q<Label>("dye-cost");
			balanceLabel = root.Q<Label>("dye-balance");
			statusLabel = root.Q<Label>("dye-status");
			resetButton = root.Q<Button>("dye-reset-btn");
			dyeButton = root.Q<Button>("dye-confirm-btn");

			if (slot != null)
			{
				// A press on it puts the carried item down, and does not cancel it.
				slot.AddToClassList(SLOT_MARKER_CLASS);
				slot.RegisterCallback<PointerDownEvent>(OnSlotPointerDown);
				slot.RegisterCallback<PointerEnterEvent>(_ => UITKSlotPainter.OpenTooltip(slot, FindPlaced()));
				slot.RegisterCallback<PointerLeaveEvent>(_ => UITKSlotPainter.HideTooltip(slot));
			}
			OnClick(newSwatch, PickColor);
			OnClick(root.Q<Button>("dye-pick-btn"), PickColor);
			OnClick(resetButton, () => Send(ItemDye.None));
			OnClick(dyeButton, () => Send(pickedDye));
			OnClick(root.Q<Button>("close-button"), Hide);
		}

		private static void OnClick(Button button, System.Action action)
		{
			if (button != null)
			{
				button.clicked += action;
			}
		}

		/// <inheritdoc />
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			Refresh();
		}

		/// <inheritdoc />
		protected override void OnAfterShow()
		{
			base.OnAfterShow();
			Refresh();
		}

		/// <inheritdoc />
		public override void OnPreUnsetCharacter()
		{
			base.OnPreUnsetCharacter();
			placedID = 0;
			pending.Clear();
		}

		private void OnDyeMerchantReceived(in MessageContext context, DyeMerchantBroadcast msg)
		{
			interactableID = msg.InteractableID;
			price = msg.Price;
			placedID = 0;
			status = string.Empty;
			pending.Clear();
			Show();
			Refresh();
		}

		// ── The item ──────────────────────────────────────────────────────────

		private void OnSlotPointerDown(PointerDownEvent evt)
		{
			if (evt.button == 1)
			{
				Place(null, default, -1);
				return;
			}
			if (evt.button != 0 || !UIManager.TryGetTK(UITKDragObject.CONTROL_NAME, out UITKDragObject dragObject) || !dragObject.IsDragging)
			{
				return;
			}
			int from = (int)dragObject.ReferenceID;
			ReferenceButtonType type = dragObject.Type;
			if (type == ReferenceButtonType.Bank)
			{
				SetStatus("Take it out of the bank first.");
			}
			else if (TryPlaceOf(type, out InventoryType place) && ContainerOf(place) is IItemContainer container &&
				container.TryGetItem(from, out Item item) && dragObject.MatchesSource(item))
			{
				if (item.Template is not EquippableItemTemplate)
				{
					SetStatus("Only equipment can be dyed.");
				}
				else if (item.ID <= 0)
				{
					SetStatus("That item is still being saved; try again in a moment.");
				}
				else
				{
					Place(item, place, from);
				}
			}
			dragObject.Clear();
		}

		private void Place(Item item, InventoryType place, int itemSlot)
		{
			placedID = item != null ? item.ID : 0;
			placedIn = place;
			placedSlot = itemSlot;
			status = string.Empty;
			Refresh();
		}

		private static bool TryPlaceOf(ReferenceButtonType type, out InventoryType place)
		{
			switch (type)
			{
				case ReferenceButtonType.Inventory: place = InventoryType.Inventory; return true;
				case ReferenceButtonType.Equipment: place = InventoryType.Equipment; return true;
				case ReferenceButtonType.Appearance: place = InventoryType.Appearance; return true;
				default: place = default; return false;
			}
		}

		private IItemContainer ContainerOf(InventoryType place)
		{
			if (Character == null)
			{
				return null;
			}
			switch (place)
			{
				case InventoryType.Inventory: return Character.TryGet(out IInventoryController inventory) ? inventory : null;
				case InventoryType.Equipment: return Character.TryGet(out IEquipmentController equipment) ? equipment : null;
				case InventoryType.Appearance: return Character.TryGet(out IAppearanceController appearance) ? appearance : null;
				default: return null;
			}
		}

		/// <summary>The placed item, wherever it is now; null when none is placed or the player no longer has it.</summary>
		private Item FindPlaced()
		{
			if (placedID == 0)
			{
				return null;
			}
			if (ContainerOf(placedIn) is IItemContainer last && last.TryGetItem(placedSlot, out Item there) && there.ID == placedID)
			{
				return there;
			}
			foreach (InventoryType place in places)
			{
				List<Item> items = ContainerOf(place)?.Items;
				for (int i = 0; items != null && i < items.Count; ++i)
				{
					if (items[i] != null && items[i].ID == placedID)
					{
						placedIn = place;
						placedSlot = i;
						return items[i];
					}
				}
			}
			return null;
		}

		// ── The color ─────────────────────────────────────────────────────────

		private void PickColor()
		{
			if (!UIManager.TryGetTK("UIColorPicker", out UITKColorPicker picker))
			{
				return;
			}
			int from = pickedDye != ItemDye.None ? pickedDye : FindPlaced()?.Dye ?? ItemDye.None;
			ItemDye.TryGetColor(from, out Color32 initial);
			picker.Open(initial, color =>
			{
				pickedDye = ItemDye.Pack(color);
				status = string.Empty;
				Refresh();
			}, picksAlpha: false);
		}

		private void Send(int dye)
		{
			Item item = FindPlaced();
			if (item == null || pending.IsPending || dye == item.Dye || Client == null)
			{
				return;
			}
			Client.Broadcast(new DyeItemBroadcast()
			{
				InteractableID = interactableID,
				Container = placedIn,
				Slot = placedSlot,
				ItemID = item.ID,
				Dye = dye,
			}, Channel.Reliable);
			pending.Begin(REPLY_TIMEOUT);
			SetStatus(dye == ItemDye.None ? "Washing the dye out..." : "Dyeing...");
		}

		private void OnDyeItemResultReceived(in MessageContext context, DyeItemResultBroadcast msg)
		{
			pending.Clear();
			SetStatus(msg.Failure != DyeItemFailure.None ? Describe(msg.Failure)
				: msg.Charged > 0 ? $"Dyed for {msg.Charged}{CurrencyName()}."
				: "Done.");
		}

		private static string Describe(DyeItemFailure failure)
		{
			switch (failure)
			{
				case DyeItemFailure.Unavailable: return "That dye merchant is no longer available.";
				case DyeItemFailure.CannotAct: return "You cannot do that right now.";
				case DyeItemFailure.ItemMoved: return "That item has moved; try again.";
				case DyeItemFailure.NotEquipment: return "Only equipment can be dyed.";
				case DyeItemFailure.SameDye: return "It is that color already.";
				case DyeItemFailure.InsufficientFunds: return "You cannot afford that.";
				case DyeItemFailure.Busy: return "Still working on it; try again in a moment.";
				default: return "The dye merchant refused.";
			}
		}

		// ── What it shows ─────────────────────────────────────────────────────

		/// <inheritdoc />
		protected override void OnTick()
		{
			base.OnTick();
			if (pending.HasExpired())
			{
				pending.Clear();
				SetStatus("No reply from the server; try again.");
			}
			if (!Visible)
			{
				return;
			}
			// The item can be moved or dyed, and the balance spent, while the window is open.
			Item item = FindPlaced();
			TryGetBalance(out long balance);
			if (!ReferenceEquals(item, shownItem) || (item != null && item.Dye != shownDye) || balance != shownBalance)
			{
				Refresh();
			}
		}

		private void SetStatus(string text)
		{
			status = text;
			Refresh();
		}

		private void Refresh()
		{
			if (slot == null)
			{
				return;
			}
			Item item = FindPlaced();
			if (item == null)
			{
				placedID = 0;
			}
			shownItem = item;
			shownDye = item != null ? item.Dye : ItemDye.None;

			slot.EnableInClassList(CSS_FILLED, item != null);
			if (item != null)
			{
				UITKSlotPainter.Paint(slotIcon, null, item, string.Empty);
			}
			else
			{
				UITKSlotPainter.Clear(slotIcon, null, string.Empty);
			}
			UITKSlotPainter.RefreshTooltip(slot, item);
			if (slotLabel != null)
			{
				slotLabel.style.display = item != null ? DisplayStyle.None : DisplayStyle.Flex;
			}
			SetText(itemName, item != null ? item.Name : NO_ITEM_NAME);
			SetText(itemMeta, item?.Template is EquippableItemTemplate equippable
				? $"{ItemSlotNames.DisplayName(equippable.Slot)}. Right-click to take it away."
				: NO_ITEM_META);

			ShowDye(currentSwatch, currentValue, shownDye, item != null ? OWN_COLORS : "-");
			ShowDye(newSwatch, newValue, pickedDye, "-");

			bool isPaid = TryGetBalance(out long balance);
			shownBalance = balance;
			SetText(costLabel, price > 0 ? $"Cost: {price}{CurrencyName()}" : "Cost: Free");
			SetText(balanceLabel, isPaid ? $"You have {balance}" : string.Empty);
			balanceLabel?.EnableInClassList(CSS_SHORT, isPaid && balance < price);
			SetText(statusLabel, status);

			bool isReady = item != null && !pending.IsPending;
			resetButton?.SetEnabled(isReady && item.Dye != ItemDye.None);
			dyeButton?.SetEnabled(isReady && pickedDye != ItemDye.None && pickedDye != item.Dye && (!isPaid || balance >= price));
		}

		private static void ShowDye(VisualElement swatch, Label value, int dye, string none)
		{
			bool isColor = ItemDye.TryGetColor(dye, out Color32 color);
			if (swatch != null)
			{
				swatch.EnableInClassList(CSS_NO_COLOR, !isColor);
				swatch.style.backgroundColor = isColor ? new StyleColor((Color)color) : new StyleColor(StyleKeyword.Null);
			}
			SetText(value, isColor ? $"#{color.r:X2}{color.g:X2}{color.b:X2}" : none);
		}

		private static void SetText(Label label, string text)
		{
			if (label != null)
			{
				label.text = text;
			}
		}

		private CharacterAttributeTemplate Currency() =>
			CurrencyTemplateID != 0 ? CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(CurrencyTemplateID) : null;

		private string CurrencyName()
		{
			CharacterAttributeTemplate currency = Currency();
			return currency != null ? $" {currency.Name}" : string.Empty;
		}

		private bool TryGetBalance(out long balance)
		{
			balance = 0;
			CharacterAttributeTemplate currency = Character != null ? Currency() : null;
			return currency != null && CharacterCurrency.TryGetBalance(Character, currency, out balance);
		}
	}
}
