using System.Runtime.CompilerServices;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>How a resource change waiting for its rate limit is looked at (<see cref="CharacterAttributeController.HeldResourcePushes"/>).</summary>
	public enum HeldResourcePushMode
	{
		/// <summary>Evaluated again on every tick until it goes.</summary>
		EveryTick = 0,
		/// <summary>Left alone until it may go, the resources move again, or the character enters or leaves combat.</summary>
		Wait = 1,
		/// <summary>As <see cref="EveryTick"/>, counting the looks <see cref="Wait"/> would have left out and any that sent something.</summary>
		Check = 2,
	}

	/// <summary>
	/// When the observer pushes (<see cref="OnServerTick"/>) have nothing to do: a character whose resources and attributes
	/// have not moved since they were last looked at is not looked at again until one scan interval has passed.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Building the resource state and comparing it with what was last pushed, for every character on every tick, was the
	/// largest reader of resource values on a busy scene, to find that nothing had changed. Every write to a resource's value
	/// reaches <see cref="MirrorVitalValue"/> and every change to the attribute graph begins at <see cref="BeginPropagation"/>,
	/// so both say so here instead.
	/// </para>
	/// <para>
	/// <b>What is sent, and when, is unchanged.</b> A moved value is evaluated on the tick it moved; a change the rate limit
	/// holds back is evaluated every tick until it goes (so entering combat still releases it at once). There is no
	/// confirmation and no interest scan now (the observers' members reach every observer). The look is never put off past
	/// one scan interval (<see cref="ResourceInterestScanSeconds"/>).
	/// </para>
	/// <para>
	/// <b>A held change</b> is the one thing left that a fight evaluates on every tick: a spent tenth of mana or stamina waits up
	/// to a second, and the whole resource state was built again on each of those ticks to find it still waiting. With
	/// <see cref="HeldResourcePushMode.Wait"/> it is left alone while nothing that decides it has moved.
	/// </para>
	/// </remarks>
	public partial class CharacterAttributeController
	{
		/// <summary>True when a resource value or maximum may have moved since the pushes last evaluated them.</summary>
		private bool observedResourcesMoved = true;

		/// <summary>The server tick before which the pushes have nothing to do, if nothing moves; only read while <see cref="hasObservedQuietUntil"/>.</summary>
		private uint observedQuietUntil;
		private bool hasObservedQuietUntil;

		/// <summary>The resources, or their maxima, may have moved: the pushes look again at the end of this tick.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void NoteObservedResourcesMoved()
		{
			observedResourcesMoved = true;
		}

		/// <summary>
		/// True when the resource state is known to be, for observers, the one last pushed. Only while the resources report
		/// their changes (<see cref="vitalsMirrored"/>), and once there is a push to compare with.
		/// </summary>
		private bool ObservedResourcesUnmoved =>
			!observedResourcesMoved && vitalsMirrored && resourcePushScheduler.HasPushed && !resourcePushScheduler.ChangeHeld;

		/// <summary>How a change held back by the rate limit is looked at while it waits.</summary>
		public static HeldResourcePushMode HeldResourcePushes = HeldResourcePushMode.EveryTick;

		/// <summary>
		/// With <see cref="HeldResourcePushMode.Check"/>: the evaluations waiting would have left out, and those of them that did
		/// anything but hold the same change back again. The second must stay 0.
		/// </summary>
		public static long HeldPushesChecked;
		/// <inheritdoc cref="HeldPushesChecked"/>
		public static long HeldPushDisagreements;

		/// <summary>
		/// True when an evaluation on <paramref name="tick"/> could only hold the same change back again: the resources have not
		/// moved since the last one, its deadline is ahead, and the character is in or out of combat as it was then (entering
		/// combat releases a held change at once).
		/// </summary>
		private bool ObservedResourcesStillHeld(uint tick) =>
			!observedResourcesMoved && vitalsMirrored && resourcePushScheduler.StillHeld(tick) &&
			lastObservedResourceCombatState.HasValue && lastObservedResourceCombatState.Value == IsInCombatForObservedResources;

		/// <summary>Counts an evaluation that <see cref="HeldResourcePushMode.Wait"/> would have left out.</summary>
		private static void CountHeldPushCheck(bool agreed)
		{
			System.Threading.Interlocked.Increment(ref HeldPushesChecked);
			if (!agreed)
			{
				System.Threading.Interlocked.Increment(ref HeldPushDisagreements);
			}
		}

		/// <summary>True when evaluating the resources on <paramref name="tick"/> could ask for a send.</summary>
		private bool ObservedResourcesMayPush(uint tick) => !ObservedResourcesUnmoved || resourcePushScheduler.ConfirmDue(tick);

		/// <summary>True when neither push has anything to do this tick.</summary>
		private bool ObservedPushesQuiet()
		{
			if (!hasObservedQuietUntil)
			{
				return false;
			}
			bool unmoved = ObservedResourcesUnmoved;
			if ((!unmoved && HeldResourcePushes != HeldResourcePushMode.Wait) || ObservedAttributesPushPending())
			{
				return false;
			}
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (networkLoopManager is null)
			{
				return false;
			}
			uint tick = networkLoopManager.Tick;
			return (int)(tick - observedQuietUntil) < 0 && (unmoved || ObservedResourcesStillHeld(tick));
		}

		/// <summary>After the pushes ran: when they next need to, if nothing moves before.</summary>
		private void NoteObservedPushesRun()
		{
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			hasObservedQuietUntil = networkLoopManager is not null;
			if (!hasObservedQuietUntil)
			{
				return;
			}
			// No scan (the members reach every observer): the next scan is never sooner than the bound.
			observedQuietUntil = ObservedQuietUntil(networkLoopManager.Tick, 0u, false,
				resourcePushScheduler.ConfirmPending, resourcePushScheduler.ConfirmTick, ResourceInterestScanTicks((float)networkLoopManager.TickDelta()));
		}

		/// <summary>
		/// The first tick after <paramref name="tick"/> the pushes have something to do on their own: the next scan, the pending
		/// confirmation, or <paramref name="scanTicks"/> (one scan interval, <see cref="ResourceInterestScanTicks"/>) from now,
		/// whichever is first. The controller passes no scan now (<paramref name="scans"/> false).
		/// </summary>
		internal static uint ObservedQuietUntil(uint tick, uint nextScan, bool scans, bool confirmPending, uint confirmTick, uint scanTicks)
		{
			uint until = tick + scanTicks;
			if (scans && (int)(nextScan - until) < 0)
			{
				until = nextScan;
			}
			if (confirmPending && (int)(confirmTick - until) < 0)
			{
				until = confirmTick;
			}
			return until;
		}
	}
}
