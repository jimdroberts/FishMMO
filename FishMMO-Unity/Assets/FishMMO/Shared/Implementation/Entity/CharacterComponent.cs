using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// The owner's layer of a character's spawn state: where it stands and what it may do, which only the controlling client is
	/// sent (<see cref="PlayerCharacter"/> once wrote these three behind an owner-only shape byte).
	/// </summary>
	/// <remarks>Never written by a client: <see cref="CharacterComponent"/> rejects every client write.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class CharacterOwnerComponent : NetworkComponent
	{
		/// <summary><see cref="PlayerCharacter.SceneName"/>.</summary>
		public readonly NetworkMember<string> SceneName = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="PlayerCharacter.InstanceSceneName"/>, empty when not in an instance.</summary>
		public readonly NetworkMember<string> InstanceSceneName = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="PlayerCharacter.AccessLevel"/>, as its byte.</summary>
		public readonly NetworkMember<byte> AccessLevel = new(options: MemberOptionPresets.ExtrapolationDisabled);
	}

	/// <summary>
	/// A character's spawn state, the main system's component (<see cref="BaseCharacter"/>): what the character's spawn payload
	/// carried, one member per field, for every character type (a member a type does not use stays at its default).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Written by the server only: each field's setter writes its member while the character is started on the server, and
	/// <see cref="BaseCharacter.WritePayload"/> writes them all at the server start. A receiving client reads them once, as the
	/// character links (<see cref="BaseCharacter.ReadPayload"/>), before any of its lifecycle runs, as the payload was.
	/// </para>
	/// <para>
	/// The controlling client could otherwise write any member of a system it controls, so every client write is rejected here.
	/// </para>
	/// </remarks>
	public partial class CharacterComponent : CharacterOwnerComponent,
		IMemberWriteValidator<long>, IMemberWriteValidator<int>, IMemberWriteValidator<string>, IMemberWriteValidator<byte>
	{
		/// <summary><see cref="BaseCharacter.ID"/>.</summary>
		public readonly NetworkMember<long> ID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="BaseCharacter.Flags"/>.</summary>
		public readonly NetworkMember<int> Flags = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The race template ID: <see cref="PlayerCharacter.RaceID"/>, or the NPC's race (a spawner may override the prefab's).</summary>
		public readonly NetworkMember<int> RaceID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="PlayerCharacter.ModelIndex"/>.</summary>
		public readonly NetworkMember<int> ModelIndex = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="PlayerCharacter.Gender"/>, as its byte. An NPC's comes from its namer instead.</summary>
		public readonly NetworkMember<byte> Gender = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="PlayerCharacter.Features"/>, the first eight.</summary>
		public readonly NetworkMember<long> FeaturesLow = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="PlayerCharacter.Features"/>, the rest.</summary>
		public readonly NetworkMember<long> FeaturesHigh = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>An NPC's seed, from which every peer draws its attributes and model.</summary>
		public readonly NetworkMember<int> Seed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The ID of the character a pet or mercenary belongs to, 0 for none.</summary>
		public readonly NetworkMember<long> OwnerID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>A mercenary's kit template ID, 0 for none.</summary>
		public readonly NetworkMember<int> KitID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<string> networkMember, string proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
