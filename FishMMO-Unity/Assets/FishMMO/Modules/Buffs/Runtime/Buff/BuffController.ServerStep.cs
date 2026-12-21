using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// When an NPC's buffs next need a server step (<see cref="IServerStepTimed"/>): a buff's next tick or its expiry, a
	/// renewal its observers must hear of before their countdown empties, or a change not yet pushed.
	/// </summary>
	/// <remarks>
	/// Server, NPCs only. An NPC's buff ticks are in the server's own tick domain (its step's input tick is the server
	/// tick), so the buffs' absolute ticks compare directly with the step's tick. A buff landing, renewing or leaving wakes a
	/// sleeping NPC (<see cref="MarkObservedBuffsDirty"/>, <see cref="ApplyResolved"/>), so the timers counted at sleep time
	/// are the ones that hold.
	/// </remarks>
	public partial class BuffController
	{
		/// <summary>The NPC's waker while it steps from a schedule; null otherwise (every player, every client).</summary>
		private IServerStepWaker serverStepWaker;

		/// <inheritdoc/>
		public void BindServerStep(IServerStepWaker waker)
		{
			serverStepWaker = waker;
		}

		/// <inheritdoc/>
		public void OnServerStepResumed(uint tick)
		{
			// Nothing to move: every buff tick and expiry is a due tick, so none is slept through.
		}

		/// <inheritdoc/>
		public uint TicksUntilServerStepDue(uint tick)
		{
			if (observedBuffsDirty)
			{
				// A structural change not yet pushed: the step's server hook sends it.
				return ServerStepDue.Now;
			}
			if (buffs.Count == 0)
			{
				return ServerStepDue.Never;
			}

			uint due = ServerStepDue.Never;
			List<Buff> ordered = OrderedBuffs();
			for (int i = 0; i < ordered.Count && due != ServerStepDue.Now; i++)
			{
				Buff buff = ordered[i];
				BaseBuffTemplate template = buff?.Template;
				if (template == null)
				{
					// Tick would expire it at once (a missing template counts as expired): let it run.
					return ServerStepDue.Now;
				}
				if (buff.NextTickTick != NetworkLoopManager.UnsetTick)
				{
					due = ServerStepDue.Min(due, ServerStepDue.Until(tick, buff.NextTickTick));
				}
				if (buff.ExpiryTick != NetworkLoopManager.UnsetTick)
				{
					due = ServerStepDue.Min(due, ServerStepDue.Until(tick, buff.ExpiryTick));
				}
				if (hasObservedBuffBaseline && lastPushedObservedBuffs.TryGetValue(template.ID, out PushedObservedBuff sent))
				{
					due = ServerStepDue.Min(due, ObservedLapseTicksUntilDue(tick, buff.ExpiryTick, sent.ObserverExpiryTick,
						OBSERVED_BUFF_RENEWAL_MARGIN_TICKS));
				}
			}
			return due;
		}

		/// <summary>
		/// Ticks from <paramref name="tick"/> until <see cref="ObservedRenewalNeedsPush"/> would first answer true for a buff
		/// that stays as it is, or <see cref="ServerStepDue.Never"/> when it never would.
		/// </summary>
		/// <remarks>The rule's only clock-dependent half is "within the margin of the observers' expiry"; the other half (the
		/// buff was renewed past what the observers were told) does not move while nothing touches the buff, and a touch wakes
		/// the NPC. A renewal that the buff's own expiry overtakes is caught at the expiry, which is a due tick anyway.</remarks>
		internal static uint ObservedLapseTicksUntilDue(uint tick, uint serverExpiryTick, uint observerExpiryTick, uint marginTicks)
		{
			if (observerExpiryTick == NetworkLoopManager.UnsetTick)
			{
				return ServerStepDue.Never;
			}
			bool renewedPastObservers = serverExpiryTick == NetworkLoopManager.UnsetTick ||
				(int)(serverExpiryTick - observerExpiryTick) > (int)marginTicks;
			return renewedPastObservers ? ServerStepDue.Until(tick, observerExpiryTick - marginTicks) : ServerStepDue.Never;
		}
	}
}
