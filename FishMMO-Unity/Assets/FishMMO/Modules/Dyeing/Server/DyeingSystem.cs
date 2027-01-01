using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.Interactable
{
	/// <summary>
	/// Dyes a player's equipment at a dye merchant, for the merchant's price, and gives it its own colours back for nothing.
	/// </summary>
	/// <remarks>
	/// The item stays where it is, in the bags, worn, or in an appearance slot: its dye changes, its row is saved, and its slot is
	/// written again, which is what carries the dye to its owner and to everybody who sees it.
	/// </remarks>
	[CreateAssetMenu(fileName = "DyeingSystem", menuName = "FishMMO/Server/SceneServer/Dyeing System", order = 1)]
	[RequiresDataContainer(typeof(DyeingSystemRuntimeData))]
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public class DyeingSystem : ServerBehaviour
	{
		[Header("Request Protection")]
		[Tooltip("Minimum milliseconds between two dye requests from one connection.")]
		[SerializeField] [Min(0)] private int requestDebounceMilliseconds = 250;
		[Tooltip("Seconds between sweeps of stale request-guard entries.")]
		[SerializeField] [Min(0.25f)] private float debounceSweepIntervalSeconds = 5.0f;
		[Tooltip("Seconds before a request-guard entry is stale.")]
		[SerializeField] [Min(1.0f)] private float debounceEntryTtlSeconds = 30.0f;
		[Tooltip("Most stale request-guard entries removed per sweep.")]
		[SerializeField] [Min(1)] private int debounceSweepMaxRemovals = 128;

		/// <summary>The currency attribute a dye is paid in.</summary>
		[Header("Economy")]
		[SerializeField] private CharacterAttributeTemplate currencyTemplate;

		/// <inheritdoc />
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				Log.Error("DyeingSystem", "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}
			if (!Server.DataContainerRegistry.TryGet<IDyeingSystemRuntimeData>(out _))
			{
				Log.Error("DyeingSystem", "InitializeOnce: its runtime data is missing");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}
			Server.NetworkWrapper.RegisterBroadcast<DyeItemBroadcast>(OnServerDyeItemBroadcastReceived);
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <inheritdoc />
		public override void OnDeinitialize()
		{
			if (Server == null)
			{
				return;
			}
			if (Server.DataContainerRegistry.TryGet<IDyeingSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.IngressGuard?.Clear();
			}
			Server.NetworkWrapper.UnregisterBroadcast<DyeItemBroadcast>(OnServerDyeItemBroadcastReceived);
		}

		/// <inheritdoc />
		protected override void OnUpdate(float deltaTime)
		{
			if (TryGetContainer<IDyeingSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.IngressGuard.Sweep(debounceSweepIntervalSeconds, debounceEntryTtlSeconds, debounceSweepMaxRemovals);
			}
		}

		/// <summary>Handles a dye request. Every request is answered, whatever became of it.</summary>
		public void OnServerDyeItemBroadcastReceived(Connection conn, DyeItemBroadcast msg, Channel channel)
		{
			if (conn == null)
			{
				return;
			}
			int charged = 0;
			DyeItemFailure failure = DyeItemFailure.Busy;
			if (Server.DataContainerRegistry.TryGet<IDyeingSystemRuntimeData>(out var runtimeData) &&
				runtimeData.IngressGuard.TryBegin(conn.Key(), 0, requestDebounceMilliseconds, out long guardKey))
			{
				try
				{
					failure = Dye(conn, msg, out charged);
				}
				finally
				{
					runtimeData.IngressGuard.End(guardKey);
				}
			}
			conn.SendMessage(Channel.Reliable, new DyeItemResultBroadcast() { ItemID = msg.ItemID, Failure = failure, Charged = charged });
		}

		/// <summary>Dyes the item the request names, if everything about the request holds.</summary>
		private DyeItemFailure Dye(Connection conn, DyeItemBroadcast msg, out int charged)
		{
			charged = 0;
			IPlayerCharacter character = conn.FirstObject() != null ? conn.FirstObject().GetComponent<IPlayerCharacter>() : null;
			if (character == null)
			{
				return DyeItemFailure.Unavailable;
			}
			if (!CharacterStateValidation.CanAct(character))
			{
				return DyeItemFailure.CannotAct;
			}
			if (currencyTemplate == null || !TryGetMerchant(character, msg.InteractableID, out DyeMerchant merchant) ||
				!Server.BehaviourRegistry.TryGet(out ICharacterInventorySystem inventorySystem))
			{
				return DyeItemFailure.Unavailable;
			}

			IItemContainer container = ContainerOf(character, msg.Container);
			if (container == null || msg.ItemID <= 0 || !container.IsValidSlot(msg.Slot) ||
				!container.TryGetItem(msg.Slot, out Item item) || item.ID != msg.ItemID)
			{
				return DyeItemFailure.ItemMoved;
			}
			DyeItemFailure refusal = Check(item, msg.Dye);
			if (refusal != DyeItemFailure.None)
			{
				return refusal;
			}
			if (container.IsSlotLocked(msg.Slot))
			{
				return DyeItemFailure.Busy;
			}

			// Its own colours back are free.
			int price = msg.Dye == ItemDye.None ? 0 : merchant.PriceFor(character);
			if (price > 0)
			{
				if (!CharacterCurrency.TrySpend(character, currencyTemplate, price, () => TryPersistCharacterAttributes(character)))
				{
					return DyeItemFailure.InsufficientFunds;
				}
				RecordCurrencyMovement(character.ID, price, CurrencyMovementReason.ItemDye, absorbed: true);
				charged = price;
			}

			item.SetDye(msg.Dye);
			inventorySystem.TryPersistGrantedItems(character, new List<Item>(1) { item }, msg.Container, "ItemDye");
			// Set where it is already: that writes the slot again, for the owner and everybody watching.
			container.SetItemSlot(item, msg.Slot);
			return DyeItemFailure.None;
		}

		/// <summary>Whether <paramref name="item"/> can take <paramref name="dye"/>.</summary>
		internal static DyeItemFailure Check(Item item, int dye)
		{
			if (item?.Template is not EquippableItemTemplate)
			{
				return DyeItemFailure.NotEquipment;
			}
			if (!ItemDye.IsValid(dye))
			{
				return DyeItemFailure.InvalidDye;
			}
			return item.Dye == dye ? DyeItemFailure.SameDye : DyeItemFailure.None;
		}

		/// <summary>The containers whose items a merchant dyes. The bank is not one: its items are not here.</summary>
		private static IItemContainer ContainerOf(IPlayerCharacter character, InventoryType container)
		{
			switch (container)
			{
				case InventoryType.Inventory:
					return character.TryGet(out IInventoryController inventory) ? inventory : null;
				case InventoryType.Equipment:
					return character.TryGet(out IEquipmentController equipment) ? equipment : null;
				case InventoryType.Appearance:
					return character.TryGet(out IAppearanceController appearance) ? appearance : null;
				default:
					return null;
			}
		}

		/// <summary>The dye merchant the request names, when it stands in the character's scene and serves them.</summary>
		private static bool TryGetMerchant(IPlayerCharacter character, long interactableID, out DyeMerchant merchant)
		{
			merchant = null;
			if (!SceneObject.Objects.TryGetValue(interactableID, out ISceneObject sceneObject))
			{
				return false;
			}
			// A pooled object keeps its ID, so it must be live as well as known.
			GameObject gameObject = sceneObject.GameObject;
			if (gameObject == null || !gameObject.activeInHierarchy || gameObject.scene.handle != character.GameObject.scene.handle)
			{
				return false;
			}
			merchant = InteractableResolver.Resolve(sceneObject) as DyeMerchant;
			return merchant != null && merchant.CanInteract(character);
		}
	}
}
