using System;
using Nucleus.Components;
using Nucleus.Connections;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// A moving platform's state (<see cref="KCCPlatform"/>): where it stands and which goal it moves toward at the end of each
	/// tick, as Validate members, and its scene object ID, which its spawn payload carried.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The server steps the platform and writes <see cref="Position"/> and <see cref="GoalIndex"/> after every tick; every observing
	/// client predicts the same values on its own ticks (observer prediction), Nucleus compares them with the server's, and a
	/// mismatch restores them and replays the platform with its riders, as the platform's FishNet reconcile did.
	/// </para>
	/// <para>Server-written: every client write is rejected.</para>
	/// </remarks>
	public partial class KCCPlatformComponent : NetworkComponent,
		IMemberWriteValidator<Vector3>, IMemberWriteValidator<byte>, IMemberWriteValidator<long>
	{
		/// <summary>The platform's position at the end of the tick.</summary>
		public readonly NetworkMember<Vector3> Position = new(role: PredictionRole.Validate);

		/// <summary>The index into the platform's goals of the one it moves toward at the end of the tick.</summary>
		public readonly NetworkMember<byte> GoalIndex = new(role: PredictionRole.Validate);

		/// <summary><see cref="KCCPlatform.ID"/>, the platform's scene object ID; the server writes it as it starts.</summary>
		public readonly NetworkMember<long> ID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for <see cref="KCCPlatform"/> (the spawn's values on a client).</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<Vector3> networkMember, Vector3 proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
