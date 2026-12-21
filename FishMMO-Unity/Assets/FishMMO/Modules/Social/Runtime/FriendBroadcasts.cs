using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for adding a new friend to a character's friend list.
	/// Contains the character ID of the new friend.
	/// </summary>
	[NetworkType]
	public struct FriendAddNewBroadcast : IMessage
	{
		/// <summary>Character ID of the new friend to add.</summary>
		public long CharacterID;
	}

	/// <summary>
	/// Broadcast for removing a friend from the friend list: the client's request.
	/// Contains the character ID of the friend to remove.
	/// </summary>
	/// <remarks>The list itself, and its removals, reach the client as state (<see cref="FriendControllerComponent"/>).</remarks>
	[NetworkType]
	public struct FriendRemoveBroadcast : IMessage
	{
		/// <summary>Character ID of the friend to remove.</summary>
		public long CharacterID;
	}
}