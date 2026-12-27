using System;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// The light the player's character wears (<see cref="ItemSlot.LightSource"/>): whether it is lit, stepped by its key and
	/// remembered between sessions, and the hand it is held in, an option.
	/// </summary>
	/// <remarks>
	/// How this player likes to be seen and to see, so it is kept in the settings store and comes back on every character;
	/// the torch itself is the character's (<see cref="IEquipmentController.SetLight"/> tells the other players).
	/// </remarks>
	public static class ClientLightSettings
	{
		/// <summary>Labels for the hand's dropdown, as stored: index 0 is the left hand, 1 the right.</summary>
		public static readonly string[] HandLabels = { "Left", "Right" };

		private static ICharacter character;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			character = null;
		}

		/// <summary>The hand the light is held in.</summary>
		public static LightHand Hand => ClientSettings.GetInt(ClientSettings.LightHandKey, 0) == 1 ? LightHand.Right : LightHand.Left;

		/// <summary>Whether the player last left it lit.</summary>
		public static bool Lit => ClientSettings.GetBool(ClientSettings.LightLitKey, false);

		/// <summary>Lights what the local character wears as it enters the world, if it was left lit.</summary>
		public static void Begin(ICharacter local)
		{
			character = local;
			Apply();
		}

		/// <summary>Forgets the local character as it leaves.</summary>
		public static void End()
		{
			character = null;
		}

		/// <summary>Holds the light in the other hand, at once if it is lit.</summary>
		public static void SetHand(LightHand hand)
		{
			ClientSettings.Set(ClientSettings.LightHandKey, hand == LightHand.Right ? 1 : 0);
			Apply();
		}

		/// <summary>
		/// The light key: lights the light worn, or puts it away. With none worn, one in the bags is put on and lit; with none
		/// at all, <paramref name="tell"/> says so.
		/// </summary>
		public static void Toggle(Action<string> tell)
		{
			if (character == null || !character.TryGet(out IEquipmentController equipment))
			{
				return;
			}
			bool worn = equipment.TryGetItem((int)ItemSlot.LightSource, out Item item) && item != null;
			if (worn)
			{
				SetLit(equipment.Light == LightHand.Away);
				return;
			}
			if (character.TryGet(out IInventoryController inventory) && inventory.Items != null)
			{
				for (int i = 0; i < inventory.Items.Count; i++)
				{
					Item carried = inventory.Items[i];
					if (carried != null && carried.Template is LightSourceTemplate)
					{
						if (equipment.RequestEquip(carried, i, InventoryType.Inventory, ItemSlot.LightSource))
						{
							// Shows as soon as it is in its slot.
							SetLit(true);
						}
						return;
					}
				}
			}
			tell?.Invoke("You have no torch. General merchants sell them.");
		}

		private static void SetLit(bool lit)
		{
			ClientSettings.Set(ClientSettings.LightLitKey, lit);
			Apply(lit);
		}

		private static void Apply()
		{
			Apply(Lit);
		}

		private static void Apply(bool lit)
		{
			if (character != null && character.TryGet(out IEquipmentController equipment))
			{
				equipment.SetLight(lit ? Hand : LightHand.Away);
			}
		}
	}
}
