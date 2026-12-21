using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/* The owner's pets (ID and slot) and their orders (stance, movement order, attack priority) are
	 * PetControllerComponent's, on the owner's own character: what the pet add, pet remove and movement order broadcasts,
	 * and the stance confirmation, carried. */

	/// <summary>
	/// Broadcast for commanding a pet to follow its owner.
	/// No additional data required.
	/// </summary>
	[NetworkType]
	public struct PetFollowBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast for commanding a pet to stay in its current location.
	/// No additional data required.
	/// </summary>
	[NetworkType]
	public struct PetStayBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast for summoning a pet to the owner's location.
	/// No additional data required.
	/// </summary>
	[NetworkType]
	public struct PetSummonBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast for releasing a pet (removing it from ownership).
	/// No additional data required.
	/// </summary>
	[NetworkType]
	public struct PetReleaseBroadcast : IMessage
	{
	}

	/// <summary>
	/// Client-to-server: send the pet at the owner's target.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Carries the owner's pinned and hovered targets separately, each as a network system id or
	/// 0, because the owner's attack priority (see <c>PetAttackPriority</c>) may try them in
	/// either order. Both are claims, not orders: the server accepts one only if it resolves to
	/// a spawned character in the owner's own scene, within
	/// <see cref="FishMMO.Shared.TargetController.MAX_TARGET_DISTANCE"/> of the owner, and passes
	/// every pet-target rule (alive, hostile by faction, not the owner or the pet). A client can
	/// therefore point but cannot name an arbitrary entity — including one it cannot see or
	/// reach — as its pet's victim.
	/// </para>
	/// <para>
	/// Sent in the message rather than read from the server's copy of the target frame because
	/// that copy is rate-limited and de-duplicated on the way up, so the click can beat it by up
	/// to a report interval. The server still uses its own copy for the "current" step when the
	/// message names nothing, and the highest-threat step needs nothing from the client.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct PetAttackBroadcast : IMessage
	{
		/// <summary>The network system id (<c>FirstSystem.Id</c>) of the owner's pinned target, or 0.</summary>
		public uint PinnedTargetObjectID;

		/// <summary>The network system id (<c>FirstSystem.Id</c>) of the owner's hovered target, or 0.</summary>
		public uint HoveredTargetObjectID;
	}

	/// <summary>
	/// Client-to-server: set the order the pet attack command tries its target choices in.
	/// Also sent server-to-client when a request is refused, to restore the order in force.
	/// </summary>
	/// <remarks>
	/// The value is a packed <c>PetAttackPriority</c>. The server rejects anything that is not a
	/// permutation of the three steps. An accepted order reaches the owner as
	/// <c>PetControllerComponent.AttackPriority</c>; a refused one changes nothing there, so this message corrects the
	/// panel, which applied the request at once.
	/// </remarks>
	[NetworkType]
	public struct PetAttackPriorityBroadcast : IMessage
	{
		/// <summary>The requested (or, from the server, the authoritative) packed order.</summary>
		public int Priority;
	}

	/// <summary>
	/// Client-to-server: change the pet's combat stance. The stance in force reaches the owner as
	/// <c>PetControllerComponent.Stance</c>.
	/// </summary>
	[NetworkType]
	public struct PetStanceBroadcast : IMessage
	{
		/// <summary>The requested stance.</summary>
		public PetStance Stance;
	}
}

namespace FishMMO.Shared
{
	/// <summary>What a pet has just started doing, for its owner's chat (<see cref="PetActionBroadcast"/>).</summary>
	public enum PetAction : byte
	{
		/// <summary>Went for the target the owner ordered it at.</summary>
		Attacking = 1,
		/// <summary>Went for something that attacked its owner or itself (a defensive pet).</summary>
		Defending = 2,
		/// <summary>Went for something on its own (an aggressive pet hunting).</summary>
		Engaging = 3,
		/// <summary>The owner's attack order found nothing it may attack.</summary>
		NoTarget = 4,
	}

	/// <summary>
	/// Server → owner: what their pet has just started doing, so the client can have the pet say it in chat. Only the owner
	/// gets it, and only for what the client cannot see for itself: which target the server chose (the attack priority
	/// decides it) and when the pet joined a fight on its own. Stance and movement confirmations already say the rest.
	/// </summary>
	[NetworkType]
	public struct PetActionBroadcast : IMessage
	{
		/// <summary>Which pet (its ID): an owner with several pets hears each by name.</summary>
		public long PetID;

		/// <summary>The <see cref="PetAction"/>.</summary>
		public byte Action;

		/// <summary>The character the pet went for (its ID, players and NPCs alike); 0 for none.</summary>
		public long TargetID;
	}
}
