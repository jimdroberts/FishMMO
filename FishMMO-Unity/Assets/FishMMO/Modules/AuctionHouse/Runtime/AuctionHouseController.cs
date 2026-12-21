using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// A player's auction house state: the player's own listings, which the auction house window's My Listings tab shows and
	/// its Sell tab counts against the limit. The server writes them (<see cref="AuctionHouseControllerComponent"/>) each time
	/// the window asks for them (<see cref="AuctionMyListingsRequestBroadcast"/>); only the player is sent them.
	/// </summary>
	public class AuctionHouseController : CharacterPart<AuctionHouseControllerComponent>, IAuctionHouseController
	{
		/// <inheritdoc />
		public event Action OnMyListingsChanged;

		/// <inheritdoc />
		public IReadOnlyList<AuctionListingEntry> MyListings
		{
			get
			{
				AuctionHouseControllerComponent component = base.Component;
				return component != null ? component.MyListings.Values : Array.Empty<AuctionListingEntry>();
			}
		}

		/// <inheritdoc />
		public int MaxListings
		{
			get
			{
				AuctionHouseControllerComponent component = base.Component;
				return component != null ? component.MaxListings.Value : 0;
			}
		}

		/// <inheritdoc />
		public void SetMyListings(IReadOnlyList<AuctionListingEntry> entries, int maxListings)
		{
			AuctionHouseControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.MyListings.Clear();
			if (entries != null && entries.Count > 0)
			{
				component.MyListings.AddRange(entries);
			}
			// Never below 1, so 0 keeps meaning "not read yet" on the client.
			component.MaxListings.Value = Math.Max(1, maxListings);
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also announces the values the spawn carried at once: its
		/// values arrive before the link, so the spawn's change was raised before anything listened.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				OnMyListingsChanged?.Invoke();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// The owner's client reacts to its listings arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or
		/// a read the server wrote. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the
		/// server's own writes are raised as <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			OnMyListingsChanged?.Invoke();
		}
	}

	/// <summary>
	/// A player's auction house state (<see cref="AuctionHouseController"/>): what the server's my-listings reply carried, the
	/// player's listings and how many they may have. The server writes it; only the controlling client is sent it.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class AuctionHouseControllerComponent : NetworkComponent,
		IMemberWriteValidator<int>, ICollectionWriteValidator<NetworkListMember<AuctionListingEntry>, List<AuctionListingEntry>>
	{
		/// <summary>Every listing the player has, in the order the database returned them.</summary>
		public readonly NetworkListMember<AuctionListingEntry> MyListings = new();

		/// <summary>How many listings the player may have; 0 until the server has read them once.</summary>
		public readonly NetworkMember<int> MaxListings = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<AuctionListingEntry> networkMember, List<AuctionListingEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
