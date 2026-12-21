using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Core
{
	/// <summary>
	/// Interface for friend controllers, providing access and management for a character's friend list.
	/// Used to add, remove, and track friends, and handle related events.
	/// </summary>
	public interface IFriendController : ICharacterBehaviour
	{
		/// <summary>
		/// Event invoked when a friend is added. Parameters: friend ID, online status.
		/// </summary>
		event Action<long, bool> OnAddFriend;

		/// <summary>
		/// Event invoked when a friend is removed. Parameter: friend ID.
		/// </summary>
		event Action<long> OnRemoveFriend;

		/// <summary>
		/// Set of friend IDs for this character.
		/// </summary>
		HashSet<long> Friends { get; }

		/// <summary>
		/// Adds a friend by ID if not already present.
		/// </summary>
		/// <param name="friendID">The ID of the friend to add.</param>
		void AddFriend(long friendID);

		/// <summary>
		/// Server: adds a friend and writes it, with its online state, to the list the owner's client receives.
		/// </summary>
		/// <param name="friendID">The ID of the friend.</param>
		/// <param name="online">Whether the friend is online.</param>
		void WriteFriend(long friendID, bool online);

		/// <summary>
		/// Server: removes a friend, from <see cref="Friends"/> and from the list the owner's client receives.
		/// </summary>
		/// <param name="friendID">The ID of the friend to remove.</param>
		void RemoveFriend(long friendID);
	}
}