using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// The Social module's side of a character's party: changing the membership, invitations, live vitals and the
	/// party triggers. The core reads the membership through <see cref="IPartyController"/>.
	/// </summary>
	public interface IPartyMembership : IPartyController
	{
		/// <summary>The party's ID; 0 when the character is in no party. Set by the party system only.</summary>
		new long ID { get; set; }

		/// <summary>The character's rank in its party. Set by the party system only.</summary>
		new PartyRank Rank { get; set; }

		/// <summary>Client: the local character created a party.</summary>
		event Action OnPartyCreated;

		/// <summary>Client: an invitation arrived; the inviter's character ID.</summary>
		event Action<long> OnReceivePartyInvite;

		/// <summary>
		/// Client: live state for the party members sharing the local character's scene, the whole set at once.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Distinct from <see cref="IPartyController.OnAddPartyMember"/>, which also carries a health figure but gets it
		/// from the party database row, written only on connect and disconnect. This is the live value, written by the
		/// scene server hosting the member.
		/// </para>
		/// <para>
		/// Raised with the WHOLE set rather than once per member, because the set is complete for the
		/// recipient's scene and its completeness is the point: a roster member absent from it is a member who is
		/// somewhere else.
		/// </para>
		/// </remarks>
		event Action<PartyMemberVitalsEntry[]> OnUpdatePartyVitals;

		/// <summary>Server: writes one roster row to the owner's client, adding it or replacing the row it held for that member.</summary>
		/// <param name="member">The row.</param>
		void WriteMember(PartyAddEntry member);

		/// <summary>
		/// Server: writes the whole roster to the owner's client, replacing the one it held; the live state of a row that left
		/// it goes with the row.
		/// </summary>
		/// <param name="members">Every row of the party.</param>
		void WriteMembers(IReadOnlyList<PartyAddEntry> members);

		/// <summary>
		/// Server: writes the live state of the party members sharing the character's scene, the character included, replacing
		/// the set it held: a row missing from <paramref name="vitals"/> reads on the owner's client as being elsewhere. The buffs
		/// on the rows are not written (<see cref="WriteBuffs"/>).
		/// </summary>
		/// <param name="vitals">Every row in the character's scene.</param>
		void WriteVitals(IReadOnlyList<PartyMemberVitalsEntry> vitals);

		/// <summary>Server: writes the buffs and debuffs one vitals row shows, replacing the ones it held.</summary>
		/// <param name="characterID">The row: a member's character ID, or a seated companion's <c>PartySeatCompanions.RosterKey</c>.</param>
		/// <param name="buffs">The buffs, in the server's order; null or empty for none.</param>
		void WriteBuffs(long characterID, IReadOnlyList<ObservedBuffEntry> buffs);

		/// <summary>
		/// Raised for each roster row with the mercenary that member has seated: owner ID, kit (0 for none) and name. A
		/// seated mercenary takes a party seat and is listed under <c>PartySeatCompanions.RosterKey(owner)</c>.
		/// </summary>
		event Action<long, int, string> OnPartyMercenarySeat;

		/// <summary>Triggers invoked when the character joins or creates a party.</summary>
		List<Trigger> OnPartyJoinTriggers { get; }

		/// <summary>Triggers invoked when the character leaves a party.</summary>
		List<Trigger> OnPartyLeaveTriggers { get; }
	}
}
