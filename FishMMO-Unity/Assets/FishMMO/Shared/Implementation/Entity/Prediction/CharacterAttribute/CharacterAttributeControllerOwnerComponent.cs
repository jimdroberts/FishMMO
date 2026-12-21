using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's attribute sheet as its controlling client predicts it (<c>CharacterAttributeController</c>): the
	/// reconcile's attribute snapshot and its checksum. Only the controlling client receives this layer; every other observer
	/// receives <see cref="CharacterAttributeControllerComponent"/>'s instead.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The server writes <see cref="Attributes"/> from its reconcile snapshot whenever that snapshot changes, and both peers
	/// write <see cref="AttributesChecksum"/> on every recorded tick. Nucleus compares the checksums; only a mismatch restores
	/// and replays the character, and the controller then takes the server's sheet back out of <see cref="Attributes"/>.
	/// Replaces the reconcile's attribute array and the owner shape of the spawn payload: the spawn's full apply carries the
	/// base values. The resources travel in the prediction frame's own Validate members (<see cref="CharacterAttributeResourceState"/>).
	/// </para>
	/// <para>Server-written: every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class CharacterAttributeControllerOwnerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkListMember<AttributeReconcileEntry>, List<AttributeReconcileEntry>>,
		IMemberWriteValidator<uint>
	{
		/// <summary>The server's reconcile snapshot of the non-resource attributes, in ascending template id order.</summary>
		public readonly NetworkListMember<AttributeReconcileEntry> Attributes = new();

		/// <summary><see cref="AttributeReconcileEntry.Checksum"/> of the tick's snapshot, which Nucleus compares with the server's.</summary>
		public readonly NetworkMember<uint> AttributesChecksum = new(role: PredictionRole.Validate);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller that owns the component.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <summary>The server alone writes the attribute lists, this layer's and the observers': a client's write is rejected.</summary>
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<AttributeReconcileEntry> networkMember, List<AttributeReconcileEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <summary>The server alone writes the checksum: a client's write is rejected.</summary>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
