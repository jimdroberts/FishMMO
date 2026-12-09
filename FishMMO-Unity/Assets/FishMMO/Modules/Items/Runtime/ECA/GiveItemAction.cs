using System;
using UnityEngine;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// ECA action that gives an item to a character's inventory.
	/// Server-only execution.
	/// </summary>
	[Serializable]
	[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
	public class GiveItemAction : BaseAction
	{
		/// <summary>
		/// The item template to give.
		/// </summary>
		[Tooltip("The item template to give to the character.")]
		public BaseItemTemplate ItemTemplate;

		/// <summary>
		/// The amount to give.
		/// </summary>
		[Tooltip("The number of items to give.")]
		[Min(1)]
		public int Amount = 1;

		/// <inheritdoc />
		public override void Execute(ICharacter initiator, EventData eventData)
		{
			/* Server only, decided at runtime rather than by a build define.
			 *
			 * This body was wrapped in `#if UNITY_SERVER`, which is a BUILD TARGET define and is
			 * undefined in the editor the scene server is developed in — so the action compiled away
			 * entirely there and did nothing on the server either. That failure is invisible: the
			 * action still exists, still serialises, and its trigger still fires; it simply never has
			 * an effect, which reads as "the quest/item/achievement hook is broken" rather than as a
			 * build-configuration problem. EcaAuthority asks the question that was meant all along,
			 * of the peer the character actually belongs to. See EcaAuthority's own remarks. */
			if (!EcaAuthority.IsServer(initiator, eventData))
			{
				return;
			}

			if (ItemTemplate == null || initiator == null)
			{
				return;
			}

			if (initiator is not IPlayerCharacter playerCharacter)
			{
				return;
			}

			if (!initiator.TryGet(out IInventoryController inventoryController))
			{
				return;
			}

			/* Through the server's grant funnel, never straight into the container. A bare
			 * TryAddItem placed the item in memory and stopped: nothing wrote the row, nothing told
			 * the owning client, and the item either vanished at the next snapshot (an id it never
			 * had) or turned up after a relog with no history of how. The funnel places, persists,
			 * hands the item its identity and broadcasts the slot — the same path a pickup takes. */
			Item item = new Item(ItemTemplate, (uint)Amount);
			if (ServerItemHooks.GrantInventoryItem == null)
			{
				FishMMO.Logging.Log.Error("GiveItemAction", "No server grant hook is installed; the item was not granted.");
				return;
			}
			ServerItemHooks.GrantInventoryItem(initiator, item);
		}
	}
}