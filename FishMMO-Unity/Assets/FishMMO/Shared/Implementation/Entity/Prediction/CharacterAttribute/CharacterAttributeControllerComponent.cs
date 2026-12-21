using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's attributes and resources as every observer but its controlling client sees them
	/// (<c>CharacterAttributeController</c>): the owner's layer (<see cref="CharacterAttributeControllerOwnerComponent"/>) and,
	/// in this layer, the attribute sheet with the server's total modifiers and the vitals in whole units. Replaces the
	/// attribute and resource broadcasts and the observer shape of the spawn payload: the spawn's full apply is the late
	/// joiner's copy.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Written by the server from its observer pushes: <see cref="ObservedAttributes"/> when the sheet changes, and the
	/// resources at most once per push interval, each push taking the next <see cref="ResourceSequence"/>. A member written
	/// with the value it holds sends nothing, so only what moved goes out.
	/// </para>
	/// <para>
	/// A pure client receives only one of the two layers, and the controller tells which arrived by its role rather than by
	/// the flags.
	/// </para>
	/// <para>Server-written: every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ObserversExceptController)]
	public partial class CharacterAttributeControllerComponent : CharacterAttributeControllerOwnerComponent,
		IMemberWriteValidator<int>,
		IMemberWriteValidator<ushort>
	{
		/// <summary>The attribute sheet with each attribute's base value and the server's total external modifier, in ascending template id order.</summary>
		public readonly NetworkListMember<AttributeReconcileEntry> ObservedAttributes = new();

		/// <summary>Current health, in whole units.</summary>
		public readonly NetworkMember<int> Health = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Maximum health.</summary>
		public readonly NetworkMember<int> MaxHealth = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Current mana, in whole units.</summary>
		public readonly NetworkMember<int> Mana = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Maximum mana.</summary>
		public readonly NetworkMember<int> MaxMana = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Current stamina, in whole units.</summary>
		public readonly NetworkMember<int> Stamina = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Maximum stamina.</summary>
		public readonly NetworkMember<int> MaxStamina = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>
		/// The sequence number of the newest resource push (<c>CharacterAttributeController.ObservedResourceSequence</c>), which a
		/// combat report is stamped with so an observer can tell whether the health it holds already includes the hit.
		/// </summary>
		public readonly NetworkMember<ushort> ResourceSequence = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server alone writes the resources: a client's write is rejected.</summary>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <summary>The server alone writes the sequence: a client's write is rejected.</summary>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<ushort> networkMember, ushort proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
