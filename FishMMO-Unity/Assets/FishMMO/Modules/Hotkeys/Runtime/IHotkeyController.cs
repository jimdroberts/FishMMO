using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Core
{
	/// <summary>
	/// A player's hotkey bar as its owner sees it: the slots the server holds in the player's <see cref="HotkeyBar"/>.
	/// </summary>
	public interface IHotkeyController : ICharacterBehaviour
	{
		/// <summary>
		/// Owner's client: raised for every slot of the bar as it arrives and for every slot the server changes afterwards.
		/// Parameters: character, the slot's binding.
		/// </summary>
		static Action<ICharacter, HotkeyData> OnSetHotkey;

		/// <summary>The owner's bar as last received, in slot order; empty until the server has written it.</summary>
		IReadOnlyList<HotkeyData> Slots { get; }

		/// <summary>
		/// Server: writes the bar to the owner's replicated bar. Called where the bar used to be sent to the owner.
		/// </summary>
		/// <param name="slots">The bar, one entry per slot in slot order.</param>
		void WriteSlots(List<HotkeyData> slots);
	}
}
