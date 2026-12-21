using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Decides which of the two observer synchronisation systems owns a character's state.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A character's state reaches its observers one of two ways, and exactly one of them must be
	/// active at a time:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <b>Forwarded.</b> Nucleus's observer prediction (<c>NetworkSystem.ObserverPredictionEnabled</c>, once FishNet's
	/// <c>EnableStateForwarding</c>) is on, so observers simulate their peers from the forwarded input and the server's
	/// validated state. Exact, and expensive: measured under FishNet at ~2,610 B/s
	/// per observed peer against ~409 B/s for the alternative, scaling with observers times
	/// entities. Intended for small, precision-critical scenes — an arena or a tournament match. The prediction components
	/// are ControllerOnly today, so this mode needs them made observer-visible first.
	/// </item>
	/// <item>
	/// <b>Interpolated.</b> Observer prediction is off. The validated state goes to the controller alone, the pose
	/// arrives through <see cref="CharacterMotorPoseComponent"/>, and each controller publishes what observers
	/// actually need through its own members. This is the open-world mode.
	/// </item>
	/// </list>
	/// <para>
	/// <b>Why this type exists.</b> The two systems overlap completely. Turning forwarding on
	/// without silencing the broadcasts does not merely pay for both — for equipment and buffs it
	/// produces conflicting writes, because the reconcile path and the broadcast path build
	/// different objects for the same slot and build items carrying different identities for the same slot.
	/// Every push site and every reconcile consumer asks this type whose turn it is, so the flag is
	/// a real switch rather than a trap for whoever flips it.
	/// </para>
	/// <para>
	/// <b>The flag is read live, never cached.</b> <c>ObserverPredictionEnabled</c> can flip at runtime, so these helpers
	/// read it on every call. A controller that cached the answer in <c>OnStartNetwork</c> would keep broadcasting into a
	/// scene that had since switched modes.
	/// </para>
	/// </remarks>
	public static class ObserverSyncMode
	{
		/// <summary>
		/// True when this character's observers are fed by its own members rather than by the
		/// forwarded, predicted state.
		/// </summary>
		/// <remarks>
		/// A null or unspawned character answers true. Such a character has no observers to send to, so
		/// the answer is only reached by callers that then find nothing to do — and answering false
		/// would silently disable the observer path for a character whose system had not
		/// been linked yet, which is the harder failure to notice.
		/// </remarks>
		public static bool ShouldBroadcastToObservers(BaseCharacter character)
		{
			NetworkSystem networkSystem = character is not null ? character.NetworkSystem : null;
			return networkSystem is null || !networkSystem.ObserverPredictionEnabled;
		}

		/// <summary>
		/// True when this object's observers receive — and must act on — the forwarded reconcile.
		/// </summary>
		/// <remarks>
		/// Used by reconcile consumers that mutate observer-visible state, so a non-owner applies
		/// reconcile data only in the mode where that data is the authority for it. In the
		/// interpolated mode the same fields arrive through a broadcast instead, and letting both
		/// write is what produces duplicate effects and phantom items.
		/// </remarks>
		public static bool ObserversConsumeReconcile(BaseCharacter character)
		{
			NetworkSystem networkSystem = character is not null ? character.NetworkSystem : null;
			return networkSystem is not null && networkSystem.ObserverPredictionEnabled;
		}
	}
}
