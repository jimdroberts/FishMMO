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
			ref FishMMO.Abilities.CooldownSet set = ref Set;
			uint due = ServerStepDue.Never;
			for (int i = 0; i < set.Count && due != ServerStepDue.Now; i++)
			{
				ref FishMMO.Abilities.CooldownEntry entry = ref set.Entries[i];
				due = ServerStepDue.Min(due, FishMMO.Abilities.CooldownRules.IsOnCooldown(entry.StartTick, entry.DurationTicks, tick)
					? FishMMO.Abilities.CooldownRules.RemainingTicks(entry.StartTick, entry.DurationTicks, tick)
					: ServerStepDue.Now);
			}
			return due;
		}
	}
}
