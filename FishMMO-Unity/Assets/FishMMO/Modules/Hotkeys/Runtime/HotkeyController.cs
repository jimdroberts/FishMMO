using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using FishMMO.Shared.Core;

// Every player character carries its hotkey bar (added at wake, not authored on the prefab).
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.HotkeyController), typeof(FishMMO.Shared.Core.IPlayerCharacter))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The owner's view of a player's hotkey bar: the owner-only state of <see cref="HotkeyControllerComponent"/>, which the
	/// server writes from the player's <see cref="HotkeyBar"/> where it used to send the bar.
	/// </summary>
	/// <remarks>
	/// The bar's replies stay messages: the server still answers each set request with the slot it holds
	/// (<see cref="HotkeySetBroadcast"/>, <see cref="HotkeySetMultipleBroadcast"/>), because a refused request changes no state
	/// and the client has already drawn its own binding.
	/// </remarks>
	public class HotkeyController : CharacterPart<HotkeyControllerComponent>, IHotkeyController
	{
		/// <inheritdoc />
		public IReadOnlyList<HotkeyData> Slots => base.Component != null ? base.Component.Slots.Values : Array.Empty<HotkeyData>();

		/// <inheritdoc />
		public void WriteSlots(List<HotkeyData> slots)
		{
			HotkeyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || slots == null)
			{
				return;
			}
			for (int i = 0; i < slots.Count; ++i)
			{
				if (i < component.Slots.Count)
				{
					component.Slots[i] = slots[i];
				}
				else
				{
					component.Slots.Add(slots[i]);
				}
			}
			while (component.Slots.Count > slots.Count)
			{
				component.Slots.RemoveAt(component.Slots.Count - 1);
			}
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also announces the bar at once: its values arrive before
		/// the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadSlots();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The owner's client announces the bar as it arrives: every slot on a spawn (<see cref="ulong.MaxValue"/>), as the
		/// whole-bar message did, or the slots the server set, as the single-slot message did. Only what arrived from the wire
		/// (<see cref="MemberChangeDirection.Read"/>) is announced; the server's own writes are raised as
		/// <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			if (memberFlags == ulong.MaxValue)
			{
				ReadSlots();
				return;
			}
			foreach (NetworkListChange<HotkeyData> change in base.Component.Slots.Changes)
			{
				if (change.Operation == NetworkListOperation.Add || change.Operation == NetworkListOperation.Insert || change.Operation == NetworkListOperation.Set)
				{
					IHotkeyController.OnSetHotkey?.Invoke(Character, change.Item);
				}
			}
		}

		/// <summary>Announces every slot the component carries.</summary>
		private void ReadSlots()
		{
			HotkeyControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			for (int i = 0; i < component.Slots.Count; ++i)
			{
				IHotkeyController.OnSetHotkey?.Invoke(Character, component.Slots[i]);
			}
		}
	}

	/// <summary>
	/// A player's hotkey bar (<see cref="HotkeyController"/>): what the whole-bar message carried, one entry per slot in slot
	/// order. The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class HotkeyControllerComponent : NetworkComponent, ICollectionWriteValidator<NetworkListMember<HotkeyData>, List<HotkeyData>>
	{
		/// <summary>The bar's slots, in slot order.</summary>
		public readonly NetworkListMember<HotkeyData> Slots = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<HotkeyData> networkMember, List<HotkeyData> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
