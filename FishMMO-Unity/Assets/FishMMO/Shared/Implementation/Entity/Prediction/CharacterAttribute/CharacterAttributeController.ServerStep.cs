using System;

namespace FishMMO.Shared
{
	/// <summary>
	/// When an NPC's attributes next need a server step (<see cref="IServerStepTimed"/>): the next regeneration pulse while
	/// a resource is below full, and any push its observers are still owed.
	/// </summary>
	/// <remarks>
	/// Server, NPCs only: the server's step for an NPC asks these, and a player's predicted replicate never does. Nothing
	/// here changes what a step does; it only says which ticks a step would do something on.
	/// </remarks>
	public partial class CharacterAttributeController
	{
		/// <summary>The NPC's waker while it steps from a schedule; null otherwise (every player, every client).</summary>
		private IServerStepWaker serverStepWaker;

		/// <summary>The resource change handler that wakes the NPC, made once so binding allocates nothing after the first time.</summary>
		private Action<CharacterAttribute> wakeOnResourceChange;

		/// <inheritdoc/>
		public void BindServerStep(IServerStepWaker waker)
		{
			if (ReferenceEquals(serverStepWaker, waker))
			{
				return;
			}
			wakeOnResourceChange ??= WakeOnResourceChange;
			foreach (CharacterResourceAttribute resource in resourceAttributes.Values)
			{
				resource.OnAttributeUpdated -= wakeOnResourceChange;
				if (waker != null)
				{
					resource.OnAttributeUpdated += wakeOnResourceChange;
				}
			}
			serverStepWaker = waker;
		}

		/// <summary>
		/// A resource moved from outside the NPC's step (damage, a heal, a drain, a maximum falling with a buff): wake it, so
		/// its regeneration and its observers see the change on the tick it happened, as a step every tick would.
		/// </summary>
		private void WakeOnResourceChange(CharacterAttribute attribute)
		{
			serverStepWaker?.WakeServerStep();
		}

		/// <inheritdoc/>
		public uint TicksUntilServerStepDue(uint tick)
		{
			uint due = RegenerationTicksUntilDue(tick);
			if (due == ServerStepDue.Now || base.NetworkObject == null || !base.IsServerStarted || base.TimeManager == null)
			{
				return due;
			}
			return ServerStepDue.Min(due, ObserverPushTicksUntilDue(base.TimeManager.LocalTick));
		}

		/// <inheritdoc/>
		public void OnServerStepResumed(uint tick)
		{
			SkipSleptRegenerationPulses(tick);
		}

		/// <summary>
		/// Ticks until <see cref="Regenerate"/> next has work: the next pulse while any resource it would move is not where
		/// the pulse would leave it; <see cref="ServerStepDue.Never"/> while every one is (full, or the character dead).
		/// </summary>
		/// <remarks>
		/// <para>
		/// A pulse on a full resource changes nothing (the gain clamps), so sleeping through it is the same as stepping it;
		/// <see cref="SkipSleptRegenerationPulses"/> then moves the schedule on as the stepped pulses would have. Anything that
		/// drops a resource below full while the NPC sleeps wakes it (<see cref="WakeOnResourceChange"/>), on that tick.
		/// </para>
		/// <para>
		/// Due now until the first tick has run: that step anchors the pulse schedule, which every later pulse keeps.
		/// </para>
		/// </remarks>
		internal uint RegenerationTicksUntilDue(uint tick)
		{
			// A player's clock may be the stage's while its controller sleeps (never an NPC's: no-op there).
			AdoptStagedClock();
			if (regenTickInterval == 0u)
			{
				return ServerStepDue.Never;
			}
			if (!hasLastProcessedRegenTick || !hasNextRegenTick)
			{
				return ServerStepDue.Now;
			}
			if (ResourceMovedSinceSample(HealthResourceTemplateID) || ResourceMovedSinceSample(ManaResourceTemplateID) ||
				ResourceMovedSinceSample(StaminaResourceTemplateID))
			{
				// Regenerate samples every tick for spending (the consumption lockout): a value that moved is sampled now, on
				// the tick it moved, as a step every tick would have.
				return ServerStepDue.Now;
			}
			if (IsHealthDepleted() || !AnyResourceRegenerates())
			{
				return ServerStepDue.Never;
			}
			return ServerStepDue.Until(tick, nextRegenTick);
		}

		/// <summary>Whether a resource's value differs from the one <see cref="Regenerate"/> last sampled.</summary>
		private bool ResourceMovedSinceSample(int resourceTemplateID)
		{
			if (resourceTemplateID == 0 ||
				!resourceAttributes.TryGetValue(resourceTemplateID, out CharacterResourceAttribute resource))
			{
				return false;
			}
			return !TryGetObservedValue(resourceTemplateID, out float sampled) || sampled != resource.CurrentValue;
		}

		/// <summary>Whether the next pulse would move any resource: one below full with a positive rate, or above zero with a negative one.</summary>
		private bool AnyResourceRegenerates()
		{
			return ResourceRegenerates(HealthResourceTemplateID, cachedHealthRegen) ||
				ResourceRegenerates(ManaResourceTemplateID, cachedManaRegen) ||
				ResourceRegenerates(StaminaResourceTemplateID, cachedStaminaRegen);
		}

		private bool ResourceRegenerates(int resourceTemplateID, CharacterAttribute regen)
		{
			if (resourceTemplateID == 0 || regen == null ||
				!resourceAttributes.TryGetValue(resourceTemplateID, out CharacterResourceAttribute resource))
			{
				return false;
			}
			int rate = regen.FinalValue;
			return rate > 0 ? resource.CurrentValue < resource.FinalValue : rate < 0 && resource.CurrentValue > 0f;
		}

		/// <summary>
		/// After a gap, moves the next pulse to the first beat at or after <paramref name="tick"/>, keeping the cadence: the
		/// beats slept through were pulses that changed nothing (<see cref="RegenerationTicksUntilDue"/> let the NPC sleep past
		/// them only then), and stepped, each would have advanced the schedule by one interval and no more.
		/// </summary>
		/// <remarks>Without it the schedule would be behind on waking, and <see cref="Regenerate"/> catches up one missed pulse
		/// per tick: a burst of regeneration the per-tick steps never gave.</remarks>
		internal void SkipSleptRegenerationPulses(uint tick)
		{
			AdoptStagedClock();
			if (regenTickInterval == 0u || !hasNextRegenTick)
			{
				return;
			}
			int behind = (int)(tick - nextRegenTick);
			if (behind <= 0)
			{
				return;
			}
			uint beats = (uint)behind / regenTickInterval;
			nextRegenTick += beats * regenTickInterval;
			if ((int)(tick - nextRegenTick) > 0)
			{
				nextRegenTick += regenTickInterval;
			}
			// The schedule moved outside a step: the player-state stage leaves the vitals to the next one.
			FishMMO.Core.VitalsStageRules.NoteScheduleWritten(ref Vitals, nextRegenTick, hasNextRegenTick);
			DisarmVitalsStage();
		}

		/// <summary>
		/// Ticks until the observer pushes (<see cref="OnServerTick"/>) next have something to do: an attribute sheet not yet
		/// sent, a resource change held by the rate limit, the settling confirmation, or the interest scan while an observer
		/// may hold old values.
		/// </summary>
		private uint ObserverPushTicksUntilDue(uint tick)
		{
			if (!ObserverSyncMode.ShouldBroadcastToObservers(base.NetworkObject))
			{
				return ServerStepDue.Never;
			}
			if (ObservedAttributesPushPending())
			{
				return ServerStepDue.Now;
			}
			if (!resourcePushScheduler.HasPushed)
			{
				return ServerStepDue.Now;
			}

			uint due = ServerStepDue.Never;
			// Untouched since an evaluation that held nothing back: what observers have is what there is.
			ObservedResourcePushScheduler.ChangeKind change = ObservedResourcesUnmoved
				? ObservedResourcePushScheduler.ChangeKind.None
				: ObservedResourcePushScheduler.ClassifyChange(resourcePushScheduler.LastPushed, GetObservedResourceState());
			if (change != ObservedResourcePushScheduler.ChangeKind.None)
			{
				uint deadline = change == ObservedResourcePushScheduler.ChangeKind.Primary
					? resourcePushScheduler.NextPushTick
					: resourcePushScheduler.NextSecondaryPushTick;
				due = ServerStepDue.Min(due, ServerStepDue.Until(tick, deadline));
			}
			if (resourcePushScheduler.ConfirmPending)
			{
				due = ServerStepDue.Min(due, ServerStepDue.Until(tick, resourcePushScheduler.ConfirmTick));
			}
			if ((resourceStaleObservers.Count > 0 || resourceWorkWaiting > 0) && ObserverStreamingPolicy.ResourceInterest && hasSentObservedResources)
			{
				due = ServerStepDue.Min(due, ServerStepDue.Until(tick, nextResourceInterestScanTick));
			}
			return due;
		}

		/// <summary>True when <see cref="MaybePushObservedAttributes"/> would find a sheet its observers have not been given.</summary>
		private bool ObservedAttributesPushPending()
		{
			// The count last: asked of every player every tick, and nearly always settled by the fields here.
			return (attributeSnapshotDirty || cachedAttributeSnapshot == null ||
				!ReferenceEquals(cachedAttributeSnapshot, lastPushedAttributes)) && attributes.Count > 0;
		}
	}
}
