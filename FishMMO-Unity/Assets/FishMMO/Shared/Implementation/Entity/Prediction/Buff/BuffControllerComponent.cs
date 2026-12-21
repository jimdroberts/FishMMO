using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's buffs as every observer but its controlling client sees them (<c>BuffController</c>): the owner's layer
	/// (<see cref="BuffControllerOwnerComponent"/>) and, in this layer, the server-filtered strip of
	/// <see cref="ObservedBuffEntry"/>. Replaces the observed-buff broadcast and the observed shape of the spawn payload: the
	/// spawn's full apply is the late joiner's copy.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Written by the server only when the strip changes structurally (a buff added, removed or restacked) or a renewal would
	/// otherwise run out on the observers, never as a countdown: every peer counts its own bars down. Each write restates the
	/// whole strip, measured at <see cref="ObservedBuffsTick"/>, so a receiver can age every entry by the server ticks since.
	/// </para>
	/// <para>
	/// A pure client receives only one of the two layers, and the controller tells which arrived by its role rather than by
	/// the flags.
	/// </para>
	/// <para>Server-written: every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ObserversExceptController)]
	public partial class BuffControllerComponent : BuffControllerOwnerComponent,
		ICollectionWriteValidator<NetworkListMember<ObservedBuffEntry>, List<ObservedBuffEntry>>
	{
		/// <summary>The visible buffs, in the controller's key order.</summary>
		public readonly NetworkListMember<ObservedBuffEntry> ObservedBuffs = new();

		/// <summary>The server's tick (<c>NetworkLoopManager.Tick</c>) the strip's remaining seconds were measured at.</summary>
		public readonly NetworkMember<uint> ObservedBuffsTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The server alone writes the strip: a client's write is rejected.</summary>
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<ObservedBuffEntry> networkMember, List<ObservedBuffEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
