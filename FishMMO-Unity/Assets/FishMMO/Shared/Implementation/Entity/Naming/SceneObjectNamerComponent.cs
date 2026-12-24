using System;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a scene object's generated name is drawn from (<see cref="SceneObjectNamer"/>): the seed and gender, and for a
	/// biome-driven mode the biome and climate variant. Every peer regenerates the same name from them, so the name itself never
	/// crosses the wire.
	/// </summary>
	/// <remarks>Written by the server only; a controlling client's write is rejected, as the object may share a system a client controls.</remarks>
	public partial class SceneObjectNamerComponent : NetworkComponent, IMemberWriteValidator<int>, IMemberWriteValidator<byte>
	{
		/// <summary>The seed; 0 means no generated name (the authored one stands).</summary>
		public readonly NetworkMember<int> Seed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The gender behind the name and the model set, as its byte.</summary>
		public readonly NetworkMember<byte> Gender = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The biome the name was read from, or 0.</summary>
		public readonly NetworkMember<int> BiomeID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The climate variant (index plus one), or 0.</summary>
		public readonly NetworkMember<byte> Variant = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for <see cref="SceneObjectNamer"/> (the spawn's values on a client).</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
