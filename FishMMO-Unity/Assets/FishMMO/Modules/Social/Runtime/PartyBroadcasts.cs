using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for creating a new party.
	/// Contains the party ID.
	/// </summary>
	[NetworkType]
	public struct PartyCreateBroadcast : IMessage
	{
		/// <summary>ID of the newly created party.</summary>
		public long PartyID;
	}

	/// <summary>
	/// Broadcast for inviting a character to a party.
	/// Contains the inviter and target character IDs.
	/// </summary>
	[NetworkType]
	public struct PartyInviteBroadcast : IMessage
	{
		/// <summary>Character ID of the player sending the invite.</summary>
		public long InviterCharacterID;
		/// <summary>Character ID of the player being invited.</summary>
		public long TargetCharacterID;
	}

	/// <summary>
	/// Broadcast for accepting a party invitation.
	/// </summary>
	/// <remarks>
	/// Carries the identity of the invitation being answered. This used to be an empty struct,
	/// which left the server resolving "whatever invitation is pending for this character" — so a
	/// dialog the player left open past the invitation TTL joined whoever invited them NEXT. The
	/// server re-verifies this against its own pending record and refuses a mismatch; the field is
	/// a claim to be checked, never a value to be trusted.
	/// </remarks>
	[NetworkType]
	public struct PartyAcceptInviteBroadcast : IMessage
	{
		/// <summary>Character ID of the player whose invitation is being accepted.</summary>
		public long InviterCharacterID;
	}
	/// <summary>
	/// Broadcast for declining a party invitation.
	/// </summary>
	/// <remarks>
	/// Carries the same identity as the accept broadcast for the same reason: a decline that
	/// arrives after the pending slot has been refilled would otherwise throw away an invitation
	/// the player has not seen yet.
	/// </remarks>
	[NetworkType]
	public struct PartyDeclineInviteBroadcast : IMessage
	{
		/// <summary>Character ID of the player whose invitation is being declined.</summary>
		public long InviterCharacterID;
	}

	/// <summary>
	/// One party roster row: everything about a member EXCEPT which party they are in.
	/// </summary>
	/// <remarks>
	/// The party identity lives once on the owner's state (<see cref="PartyControllerComponent.ID"/>), not on the row:
	/// a roster describes exactly one party, so repeating its id against every member would restate a value the reader
	/// already had. The rows are the values of <see cref="PartyControllerComponent.Members"/>, keyed by
	/// <see cref="CharacterID"/>.
	/// </remarks>
	[NetworkType]
	public struct PartyAddEntry
	{
		/// <summary>Character ID of the member being added.</summary>
		public long CharacterID;
		/// <summary>Rank of the member within the party.</summary>
		public PartyRank Rank;
		/// <summary>
		/// The member's health fraction, quantised to 0..255.
		/// </summary>
		/// <remarks>
		/// The same quantisation, and for the same reason, as
		/// <see cref="PartyMemberVitalsEntry.HealthPCT"/>: a party bar is a few dozen pixels wide,
		/// so a four-byte float carried three bytes of precision nothing rendered — and the live
		/// updates that overwrite this value seconds later were already sending one byte. Convert
		/// with <see cref="PartyVitalsQuantiser.FractionToByte"/> and
		/// <see cref="PartyVitalsQuantiser.ByteToFraction"/>.
		/// </remarks>
		public byte HealthPCT;
		/// <summary>
		/// The kit of the mercenary this member has seated in the party, or 0 for none. A seated mercenary is listed as a
		/// row of its own under its owner, keyed by <c>PartySeatCompanions.RosterKey</c>.
		/// </summary>
		public int MercenaryKitID;
		/// <summary>The seated mercenary's name; null when none is seated.</summary>
		public string MercenaryName;
	}

	/// <summary>
	/// Broadcast for a member leaving a party: the client's request.
	/// No additional data required.
	/// </summary>
	/// <remarks>The departure reaches the leaver as state: its party ID returning to 0 (<see cref="PartyControllerComponent.ID"/>).</remarks>
	[NetworkType]
	public struct PartyLeaveBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast for removing a member from a party: the client's request.
	/// Contains the character ID to be removed.
	/// </summary>
	[NetworkType]
	public struct PartyRemoveBroadcast : IMessage
	{
		/// <summary>Character ID of the party member to remove.</summary>
		public long CharacterID;
	}

	/// <summary>
	/// Broadcast for changing a member's rank within a party.
	/// Contains the character ID and the new rank.
	/// </summary>
	[NetworkType]
	public struct PartyChangeRankBroadcast : IMessage
	{
		/// <summary>Character ID of the party member whose rank is changing.</summary>
		public long CharacterID;
		/// <summary>New rank to assign to the member.</summary>
		public PartyRank Rank;
	}

	/// <summary>
	/// One party member's live state, as observed on a scene server.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only written for members the writing scene server hosts <b>in the same Unity scene as the
	/// recipient</b>. A member the recipient cannot be standing next to — different zone,
	/// different dungeon instance, different scene server, or offline — is absent from the
	/// recipient's <see cref="PartyControllerComponent.Vitals"/> entirely, and the client greys their row out rather
	/// than drawing values it has no reason to believe. Absence is therefore meaningful: the set is complete for the
	/// recipient's scene, the recipient included.
	/// </para>
	/// <para>
	/// <b>Quantised.</b> Fractions travel as one byte (0..255) and rates as an unsigned short,
	/// because a party bar is a few dozen pixels wide and a meter readout is rounded to the unit
	/// anyway; the previous four-byte floats carried precision nothing rendered. Use
	/// <see cref="PartyVitalsQuantiser"/> to convert in both directions.
	/// </para>
	/// <para>
	/// <b>The buffs are not on the wire here.</b> They are their own collection,
	/// <see cref="PartyControllerComponent.Buffs"/>, written only when a row's set changes; <see cref="BuffsChanged"/>
	/// and <see cref="Buffs"/> are filled by <see cref="PartyController"/> on the receiving client when it raises
	/// <see cref="IPartyMembership.OnUpdatePartyVitals"/>.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct PartyMemberVitalsEntry
	{
		/// <summary>Character ID of the member.</summary>
		public long CharacterID;
		/// <summary>The member's health fraction, quantised to 0..255.</summary>
		public byte HealthPCT;
		/// <summary>The member's mana fraction, quantised to 0..255.</summary>
		public byte ManaPCT;
		/// <summary>The member's stamina fraction, quantised to 0..255.</summary>
		public byte StaminaPCT;
		/// <summary>
		/// Damage the member has dealt in the current encounter, divided by its elapsed length,
		/// rounded and clamped to 0..65535.
		/// </summary>
		/// <remarks>
		/// Zero once the encounter has timed out — the meter is per-encounter, not per-session,
		/// so it must not carry a number from the last fight into the lull after it.
		/// </remarks>
		public ushort DamagePerSecond;
		/// <summary>Healing the member has done in the current encounter, per second, clamped to 0..65535.</summary>
		public ushort HealPerSecond;
		/// <summary>
		/// True when <see cref="Buffs"/> is authoritative for this entry. False means the buff set
		/// has not changed since the last time the event carried it, and <see cref="Buffs"/> is null
		/// and must not be applied.
		/// </summary>
		/// <remarks>
		/// The buff list is by far the largest part of a row and by far the least often
		/// changed, so the server writes it only on change (<see cref="PartyControllerComponent.Buffs"/>). Set by the
		/// receiving client, never sent.
		/// </remarks>
		[NetworkIgnore]
		public bool BuffsChanged;
		/// <summary>
		/// The buffs and debuffs the member is showing, exactly as the SERVER chose them.
		/// </summary>
		/// <remarks>
		/// The same server-filtered list the target frame draws from — already stripped of
		/// nothing beyond what any observer already sees, carrying no tick-domain state and no template
		/// hooks. Buffs and debuffs travel together and are split by the client on the template's
		/// own <c>IsDebuff</c> flag, because that flag is a property of the template rather than
		/// of the wire format and duplicating it into two arrays would let the two disagree.
		/// <para>
		/// <see cref="ObservedBuffEntry.RemainingSeconds"/> is the time left when the server wrote
		/// the row's set, so the client's local countdown starts from the moment the set arrived.
		/// </para>
		/// <para>Only meaningful when <see cref="BuffsChanged"/> is true. Null means "none". Set by the receiving client, never sent.</para>
		/// </remarks>
		[NetworkIgnore]
		public ObservedBuffEntry[] Buffs;
	}

	/// <summary>
	/// One buff or debuff on one row of the party's live state: an <see cref="ObservedBuffEntry"/> with the row it belongs to.
	/// </summary>
	/// <remarks>
	/// The values of <see cref="PartyControllerComponent.Buffs"/>, one collection for every row so a row's set is a run
	/// of entries rather than an array inside a row. The same widths an observed buff entry has always had on the wire: the
	/// stack count as a byte and the time left in deciseconds; the full duration is authored template data the receiver
	/// resolves itself.
	/// </remarks>
	[NetworkType]
	public struct PartyMemberBuffEntry
	{
		/// <summary>The row: a member's character ID, or a seated companion's <c>PartySeatCompanions.RosterKey</c>.</summary>
		public long CharacterID;
		/// <summary>The buff template's cached ID.</summary>
		public int TemplateID;
		/// <summary>The stack count, clamped to <see cref="ObservedBuffEntry.MaxEncodableStacks"/>.</summary>
		public byte Stacks;
		/// <summary>
		/// Time left when the server wrote the row's set, in deciseconds (<see cref="ObservedBuffEntry.EncodeSeconds"/>).
		/// </summary>
		public ushort RemainingDeciseconds;
	}
}
