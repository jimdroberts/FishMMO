using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// When an NPC's cooldowns next need a server step (<see cref="IServerStepTimed"/>): the earliest expiry, the tick
	/// <see cref="ExpireElapsed"/> removes it on.
	/// </summary>
	/// <remarks>Server, NPCs only; an NPC's cooldown ticks are the server's own. A cooldown added from outside the NPC's step
	/// wakes it (<see cref="AddCooldown"/>).</remarks>
	public partial class CooldownController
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
			// Nothing to move: every expiry is a due tick, and expiry compares ticks rather than counting them.
		}

		/// <inheritdoc/>
		public uint TicksUntilServerStepDue(uint tick)
		{
			if (cooldowns.Count == 0)
			{
				return ServerStepDue.Never;
			}
			uint due = ServerStepDue.Never;
			List<CooldownInstance> ordered = cooldownOrder.Sync(cooldowns);
			for (int i = 0; i < ordered.Count && due != ServerStepDue.Now; i++)
			{
				due = ServerStepDue.Min(due, ExpiryTicksUntilDue(tick, ordered[i]));
			}
			return due;
		}

		/// <summary>Ticks from <paramref name="tick"/> until <paramref name="cooldown"/> stops being on cooldown (0 once it has).</summary>
		internal static uint ExpiryTicksUntilDue(uint tick, in CooldownInstance cooldown)
		{
			return cooldown.IsOnCooldown(tick) ? cooldown.RemainingTicks(tick) : ServerStepDue.Now;
		}
	}
}
