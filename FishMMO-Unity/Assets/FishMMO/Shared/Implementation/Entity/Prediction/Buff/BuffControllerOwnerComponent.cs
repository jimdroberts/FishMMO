using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's buffs as its controlling client predicts them (<c>BuffController</c>): the reconcile's buff list, its
	/// checksum, and the tick the list was written against. Only the controlling client receives this layer; every other
	/// observer receives <see cref="BuffControllerComponent"/>'s instead.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The server writes <see cref="Buffs"/> from its reconcile snapshot whenever that snapshot changes, and both peers write
	/// <see cref="BuffsChecksum"/> on every recorded tick. Nucleus compares the checksums; only a mismatch restores and replays
	/// the character, and the controller then takes the server's buffs back out of <see cref="Buffs"/>. The spawn's full apply carries the
	/// list too, which the owner rebases from <see cref="ReferenceTick"/> to its own tick numbers when the list still needs it.
	/// </para>
	/// <para>Server-written: every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class BuffControllerOwnerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkListMember<BuffReconcileEntry>, List<BuffReconcileEntry>>,
		IMemberWriteValidator<uint>
	{
		/// <summary>The server's reconcile snapshot of the buffs, in the controller's key order.</summary>
		public readonly NetworkListMember<BuffReconcileEntry> Buffs = new();

		/// <summary><see cref="BuffReconcileEntry.Checksum"/> of the tick's snapshot, which Nucleus compares with the server's.</summary>
		public readonly NetworkMember<uint> BuffsChecksum = new(role: PredictionRole.Validate);

		/// <summary>
		/// The tick numbers <see cref="Buffs"/>' absolute ticks are in. While the server has not yet stepped the character on
		/// its controller's ticks the list is in the server's own tick numbers, and this is the server tick it was written at:
		/// the reference the owner's spawn rebases the list from. Afterwards the list is in the controller's own tick numbers,
		/// and this is unset: nothing to rebase.
		/// </summary>
		public readonly NetworkMember<uint> ReferenceTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the part that owns the component.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <summary>The server alone writes the buffs: a client's write is rejected.</summary>
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<BuffReconcileEntry> networkMember, List<BuffReconcileEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <summary>The server alone writes the checksum and the tick: a client's write is rejected.</summary>
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
