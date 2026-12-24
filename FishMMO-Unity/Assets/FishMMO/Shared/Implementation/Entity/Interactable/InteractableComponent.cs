using System;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// An interactable's spawn state (<see cref="Interactable"/>): what its spawn payload carried, its scene object ID, and a
	/// <see cref="WorldItem"/>'s template, stack and seed.
	/// </summary>
	/// <remarks>
	/// Written by the server only (<see cref="Interactable.WritePayload"/>); a controlling client's write is rejected, as the
	/// object may share a system a client controls. The item members stay at their defaults on every other interactable.
	/// </remarks>
	public partial class InteractableComponent : NetworkComponent, IMemberWriteValidator<long>, IMemberWriteValidator<int>, IMemberWriteValidator<uint>
	{
		/// <summary><see cref="Interactable.ID"/>.</summary>
		public readonly NetworkMember<long> ID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>A <see cref="WorldItem"/>'s template ID; -1 for none.</summary>
		public readonly NetworkMember<int> TemplateID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="WorldItem.Amount"/>.</summary>
		public readonly NetworkMember<uint> Amount = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="WorldItem.Seed"/>.</summary>
		public readonly NetworkMember<int> Seed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for <see cref="Interactable"/> (the spawn's values on a client).</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
