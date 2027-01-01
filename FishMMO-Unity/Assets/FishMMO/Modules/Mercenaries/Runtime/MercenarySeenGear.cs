using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Serializers;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>The gear a mercenary is seen in, as the mercenary looks it up: behaviours are found by interface.</summary>
	public interface IMercenarySeenGear : ICharacterBehaviour
	{
		/// <summary>Server: what the slot holds now; null for nothing.</summary>
		void Write(ItemSlot slot, Item item);
	}

	/// <summary>
	/// What everyone who sees a mercenary is told of the gear it wears: per slot, the template and seed that choose a model.
	/// The server writes it as the mercenary wears and takes off; a client hands it to the mercenary, whose visuals draw it
	/// (<see cref="IWearsGear"/>).
	/// </summary>
	public class MercenarySeenGear : CharacterPart<MercenarySeenGearComponent>, IMercenarySeenGear
	{
		/// <inheritdoc />
		public void Write(ItemSlot slot, Item item)
		{
			if (base.Component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			if (item?.Template == null)
			{
				base.Component.Slots.Remove((byte)slot);
				return;
			}
			base.Component.Slots[(byte)slot] = new MercenarySeenGearSlot
			{
				TemplateID = item.Template.ID,
				Seed = item.IsGenerated ? item.Generator.Seed : 0,
				Dye = item.Dye,
			};
		}

		/// <inheritdoc />
		protected override void OnSystemLinked()
		{
			if (base.IsStarted(NetworkRole.Server))
			{
				// A recycled mercenary's component starts with what it wears now, not with what the last one did.
				base.Component.Slots.Clear();
				if (Character is Mercenary mercenary)
				{
					foreach (Item item in mercenary.WornGear)
					{
						Write((ItemSlot)MercenaryRules.GearSlotFor(item.Template), item);
					}
				}
				return;
			}
#if !UNITY_SERVER
			base.Component.MembersChanged += OnMembersChanged;
			Read();
#endif
		}

		/// <inheritdoc />
		protected override void OnSystemUnlinked()
		{
#if !UNITY_SERVER
			base.Component.MembersChanged -= OnMembersChanged;
#endif
		}

#if !UNITY_SERVER
		private void OnMembersChanged(ulong memberFlags, MemberChangeDirection direction)
		{
			if (direction == MemberChangeDirection.Read)
			{
				Read();
			}
		}

		/// <inheritdoc />
		public override void OnStartClient()
		{
			base.OnStartClient();
			// The part may have linked before it knew its character.
			Read();
		}

		/// <summary>Client: shows every slot as the server has it. A slot already shown so is left alone.</summary>
		private void Read()
		{
			if (base.Component == null || base.IsStarted(NetworkRole.Server) || Character is not Mercenary mercenary)
			{
				return;
			}
			for (int slot = 0; slot < MercenaryRules.GearSlotCount; ++slot)
			{
				base.Component.Slots.TryGetValue((byte)slot, out MercenarySeenGearSlot seen);
				mercenary.See((ItemSlot)slot, seen.TemplateID, seen.Seed, seen.Dye);
			}
		}
#endif
	}

	/// <summary>One slot of <see cref="MercenarySeenGearComponent.Slots"/>.</summary>
	[NetworkType]
	public struct MercenarySeenGearSlot
	{
		/// <summary>Template in the slot.</summary>
		public int TemplateID;
		/// <summary>Generation seed of the item (0 when not generated).</summary>
		public int Seed;
		/// <summary>The colour the item is dyed; 0 for its own colours.</summary>
		public int Dye;
	}

	/// <summary>The gear a mercenary is seen in (<see cref="MercenarySeenGear"/>). The server alone writes it.</summary>
	public partial class MercenarySeenGearComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<byte, MercenarySeenGearSlot>, Dictionary<byte, MercenarySeenGearSlot>>
	{
		/// <summary>The slots that hold an item, by slot index (a byte cast of <see cref="ItemSlot"/>).</summary>
		public readonly NetworkDictionaryMember<byte, MercenarySeenGearSlot> Slots = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the part.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<byte, MercenarySeenGearSlot> networkMember, Dictionary<byte, MercenarySeenGearSlot> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
