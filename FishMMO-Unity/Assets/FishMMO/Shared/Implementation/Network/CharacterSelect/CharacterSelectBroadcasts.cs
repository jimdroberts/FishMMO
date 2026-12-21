using Nucleus.Managers.Messages;
using Nucleus.Serializers;
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for requesting the list of available characters for the account.
	/// No additional data required.
	/// </summary>
	[NetworkType]
	public struct CharacterRequestListBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast for sending the list of available characters to the client.
	/// Contains a list of character details.
	/// </summary>
	[NetworkType]
	public struct CharacterListBroadcast : IMessage
	{
		/// <summary>List of character details for selection.</summary>
		public List<CharacterDetails> Characters;
	}

	/// <summary>
	/// Why a character-list request could not be answered with a list.
	/// </summary>
	public enum CharacterListResult : byte
	{
		/// <summary>
		/// The server is refusing the request for now — a per-connection cooldown, another
		/// request for the same connection still in flight, or a saturated worker pool. Nothing
		/// is wrong with the account and retrying shortly will work.
		/// </summary>
		Busy = 0,
		/// <summary>
		/// The list could not be produced: the character service was unavailable, or the fetch
		/// itself failed. Not the same as an account with no characters.
		/// </summary>
		Failed = 1,
	}

	/// <summary>
	/// Broadcast sent when a <see cref="CharacterRequestListBroadcast"/> cannot be answered with
	/// a <see cref="CharacterListBroadcast"/>.
	/// </summary>
	/// <remarks>
	/// The request had three silent-return paths on the server — the per-connection cooldown, the
	/// in-flight refusal, and the async handler's catch-all — and the client armed nothing when it
	/// sent the request. Between them that is a permanent hang on the one screen with no panel
	/// behind it: the login panel has already hidden itself by the time the request goes out, so
	/// the player was left with an empty scene.
	/// <para>
	/// An empty <see cref="CharacterListBroadcast"/> is deliberately <b>not</b> used to unblock
	/// these cases. It does unblock the client, but it is indistinguishable from "this account has
	/// no characters", so a database outage reached the player as their characters having been
	/// deleted — and nothing is logged client-side, because from the client's point of view the
	/// request succeeded.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct CharacterListResultBroadcast : IMessage
	{
		/// <summary>Why the list could not be sent.</summary>
		public CharacterListResult Result;
	}

	/// <summary>
	/// Broadcast for deleting a character from the account.
	/// Contains the name of the character to delete.
	/// </summary>
	[NetworkType]
	public struct CharacterDeleteBroadcast : IMessage
	{
		/// <summary>Name of the character to delete.</summary>
		public string CharacterName;
	}

	/// <summary>
	/// Broadcast for selecting a character to play.
	/// Contains the name of the character to select.
	/// </summary>
	[NetworkType]
	public struct CharacterSelectBroadcast : IMessage
	{
		/// <summary>Name of the character to select.</summary>
		public string CharacterName;
	}

	/// <summary>
	/// Why a character selection could not be honoured.
	/// </summary>
	public enum CharacterSelectResult : byte
	{
		/// <summary>Selection was accepted; the world server list follows.</summary>
		Success = 0,
		/// <summary>
		/// A different character on this account is still in the world — either playing or
		/// running out a combat-logout timer — so the account cannot switch to another one yet.
		/// </summary>
		OtherCharacterInWorld = 1,
		/// <summary>
		/// The selection could not be completed for a reason the player cannot act on — a
		/// database failure, a saturated worker pool, or a request refused by the server's
		/// per-connection cooldown. Retrying is the only useful advice.
		/// </summary>
		Failed = 2,
		/// <summary>
		/// Staff have locked this character out of the world while they work on it. The lock lapses
		/// at <see cref="CharacterSelectResultBroadcast.LockedUntilUtcTicks"/>; the other characters on
		/// the account are unaffected.
		/// </summary>
		CharacterLocked = 3,
	}

	/// <summary>
	/// Broadcast sent for every character selection — accepted or refused — so the client
	/// always has a terminal answer instead of appearing to hang on an unanswered request.
	/// </summary>
	/// <remarks>
	/// The success case matters as much as the refusals. The client disables its connect
	/// button and arms a reply deadline when the request goes out, and only this message ends
	/// that wait: a selection that succeeded but said nothing left the deadline armed, so the
	/// character-select panel reappeared over the server list (or over world entry) half a
	/// minute later claiming the server had not responded.
	/// </remarks>
	[NetworkType]
	public struct CharacterSelectResultBroadcast : IMessage
	{
		/// <summary>Outcome of the selection.</summary>
		public CharacterSelectResult Result;
		/// <summary>Name of the character responsible for the refusal, when applicable.</summary>
		public string CharacterName;
		/// <summary>
		/// For <see cref="CharacterSelectResult.CharacterLocked"/>: when the lock lapses, as UTC ticks.
		/// Zero otherwise. Ticks rather than a <c>DateTime</c> so the wire carries one plain number.
		/// </summary>
		public long LockedUntilUtcTicks;
	}
}