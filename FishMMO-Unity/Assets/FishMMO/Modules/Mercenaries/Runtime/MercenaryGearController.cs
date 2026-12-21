using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// The gear a player keeps for their mercenary: one slot per equipment socket. The items are the player's own (saved in
	/// the <see cref="InventoryType.MercenaryEquipment"/> container), worn by whichever mercenary is hired, and kept when it
	/// dies or rests.
	/// </summary>
	public interface IMercenaryGear : ICharacterBehaviour, IItemContainer
	{
	}

	/// <summary>
	/// The player's mercenary gear container. Server-authoritative: a part of the player's own character, so its slots reach
	/// the owner through the container's owner-only component (<see cref="ItemContainerComponent"/>).
	/// </summary>
	/// <remarks>
	/// Nothing in it is equipped onto the player: the core's item load places it (<see cref="ModuleItemContainers"/>)
	/// without equipping, and the snapshot writes it with the bags in one transaction.
	/// </remarks>
	public class MercenaryGearController : ItemContainer, IMercenaryGear
	{
		/// <inheritdoc />
		public override void OnAwake()
		{
			AddSlots(null, MercenaryRules.GearSlotCount);
		}

		/// <inheritdoc />
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			Clear();
		}

#if !UNITY_SERVER
		/// <inheritdoc />
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();
			if (!base.IsOwner)
			{
				enabled = false;
			}
		}
#endif
	}
}
