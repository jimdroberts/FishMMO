using Nucleus.Components;
using Nucleus.Connections;
using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Character friend controller. Manages the player's friend list: the server's own set, and the list the owner's client
	/// reads from <see cref="FriendControllerComponent"/>.
	/// </summary>
	public class FriendController : CharacterPart<FriendControllerComponent>, IFriendController
	{
		/// <summary>
		/// Event invoked when a friend is added. Parameters: friend ID, online status.
		/// </summary>
		public event Action<long, bool> OnAddFriend;

		/// <summary>
		/// Event invoked when a friend is removed. Parameter: friend ID.
		/// </summary>
		public event Action<long> OnRemoveFriend;

		/// <summary>
		/// Set of friend IDs for this character.
		/// </summary>
		public HashSet<long> Friends { get; private set; } = new HashSet<long>();

		/// <summary>
		/// Client: the list as last read from the component, friend ID to online state.
		/// </summary>
		/// <remarks>
		/// Kept apart from <see cref="Friends"/>, which on a host is the server's own set: the server has already changed it
		/// by the time the host's client reads the same change, so a diff against it would find nothing to raise.
		/// </remarks>
		private readonly Dictionary<long, bool> readFriends = new Dictionary<long, bool>();

		/// <summary>Client scratch: friends <see cref="ReadFriends"/> found gone.</summary>
		private readonly List<long> removedFriends = new List<long>();

		/// <summary>
		/// Resets the friend list state, clearing all friends.
		/// </summary>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);
			Friends.Clear();
			readFriends.Clear();
		}

		/// <summary>
		/// Adds a friend by ID if not already present.
		/// </summary>
		/// <param name="friendID">The ID of the friend to add.</param>
		public void AddFriend(long friendID)
		{
			Friends.Add(friendID);
		}

		/// <inheritdoc />
		public void WriteFriend(long friendID, bool online)
		{
			Friends.Add(friendID);

			FriendControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Friends[friendID] = online;
		}

		/// <inheritdoc />
		public void RemoveFriend(long friendID)
		{
			Friends.Remove(friendID);

			FriendControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Friends.Remove(friendID);
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the list the spawn carried at once: its values
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadFriends();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>A client reacts to the list arriving or changing; only what was read from the wire is taken.</summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			ReadFriends();
		}

		/// <summary>
		/// Client: raises <see cref="OnRemoveFriend"/> for every friend the component no longer holds and
		/// <see cref="OnAddFriend"/> for every friend it holds that is new or whose online state moved, as the add, add-multiple
		/// and remove broadcasts did.
		/// </summary>
		/// <remarks>
		/// Diffed against <see cref="readFriends"/> rather than taken from the collection's change list: the whole list can
		/// arrive with no change list at all.
		/// </remarks>
		private void ReadFriends()
		{
			FriendControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			bool isServer = base.IsStarted(NetworkRole.Server);
			IReadOnlyDictionary<long, bool> friends = component.Friends.Values;

			removedFriends.Clear();
			foreach (long friendID in readFriends.Keys)
			{
				if (!friends.ContainsKey(friendID))
				{
					removedFriends.Add(friendID);
				}
			}
			for (int i = 0; i < removedFriends.Count; ++i)
			{
				long friendID = removedFriends[i];
				readFriends.Remove(friendID);
				if (!isServer)
				{
					Friends.Remove(friendID);
				}
				OnRemoveFriend?.Invoke(friendID);
			}
			removedFriends.Clear();

			foreach (KeyValuePair<long, bool> friend in friends)
			{
				if (readFriends.TryGetValue(friend.Key, out bool online) && online == friend.Value)
				{
					continue;
				}
				readFriends[friend.Key] = friend.Value;
				if (!isServer)
				{
					Friends.Add(friend.Key);
				}
				OnAddFriend?.Invoke(friend.Key, friend.Value);
			}
		}

#if !UNITY_SERVER
		/// <summary>
		/// Client: the owner's character started, after the UI bound to it. The list is raised again from the start, because
		/// this part's system may have linked, and its list been read, before anything was listening.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!base.IsOwner)
			{
				return;
			}

			readFriends.Clear();
			ReadFriends();
		}
#endif
	}

	/// <summary>
	/// A character's friend list (<see cref="FriendController"/>): what the friend add, add-multiple and remove broadcasts
	/// carried, friend character ID to whether that friend was online when it was written. The server writes it; only the
	/// owner receives it.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class FriendControllerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<long, bool>, Dictionary<long, bool>>
	{
		/// <summary>The friend list: friend character ID to online state.</summary>
		public readonly NetworkDictionaryMember<long, bool> Friends = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, bool> networkMember, Dictionary<long, bool> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}