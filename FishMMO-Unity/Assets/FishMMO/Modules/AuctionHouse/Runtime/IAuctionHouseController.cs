using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// A player's auction house state (<see cref="AuctionHouseController"/>): the player's own listings, as the server last
	/// read them, which only the player is sent.
	/// </summary>
	public interface IAuctionHouseController : ICharacterBehaviour
	{
		/// <summary>Raised on the owner's client when its listings arrive from the server.</summary>
		event Action OnMyListingsChanged;

		/// <summary>Every listing the player has, as the server last read them. Copy what is kept: the list changes as the next read arrives.</summary>
		IReadOnlyList<AuctionListingEntry> MyListings { get; }

		/// <summary>How many listings the player may have; 0 until the server has read them once.</summary>
		int MaxListings { get; }

		/// <summary>Server: writes the player's listings, read from the database, and how many they may have.</summary>
		/// <param name="entries">Every listing the player has.</param>
		/// <param name="maxListings">How many they may have.</param>
		void SetMyListings(IReadOnlyList<AuctionListingEntry> entries, int maxListings);
	}
}
