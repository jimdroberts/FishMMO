using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Data structure representing a hotkey assignment for a character.
	/// </summary>
	[NetworkType]
	public struct HotkeyData
	{
		/// <summary>Type of the hotkey (e.g., ability, item).</summary>
		public byte Type;
		/// <summary>Slot index where the hotkey is assigned.</summary>
		public int Slot;
		/// <summary>Reference ID for the hotkey target (e.g., ability or item ID).</summary>
		/// <remarks>
		/// Use <see cref="UnsetReferenceID"/> (-1) when the hotkey slot is empty.
		/// The C# default (0) is a valid ID; code that checks for "unset" MUST
		/// compare against <see cref="UnsetReferenceID"/>, not zero.
		/// </remarks>
		public long ReferenceID;

		/// <summary>Sentinel value indicating an unset/empty hotkey slot.</summary>
		public const long UnsetReferenceID = -1;
	}

	/// <summary>
	/// Broadcast for setting a single hotkey assignment for a character.
	/// Contains the hotkey data to be set.
	/// </summary>
	[NetworkType]
	public struct HotkeySetBroadcast : IMessage
	{
		/// <summary>Hotkey data to assign.</summary>
		public HotkeyData HotkeyData;
	}

	/// <summary>
	/// Broadcast for setting multiple hotkey assignments at once: the client's bulk request, and the server's answer to it
	/// with the whole bar it holds. The bar itself reaches the owner as state (<c>HotkeyControllerComponent</c>).
	/// </summary>
	[NetworkType]
	public struct HotkeySetMultipleBroadcast : IMessage
	{
		/// <summary>List of hotkey assignments to set.</summary>
		public List<HotkeySetBroadcast> Hotkeys;
	}
}