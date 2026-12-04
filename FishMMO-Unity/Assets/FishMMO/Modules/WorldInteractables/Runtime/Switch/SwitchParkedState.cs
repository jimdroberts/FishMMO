using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// What a parked switch keeps in its parked row: the same state its spawn payload carries to a late arrival
	/// (<see cref="Switch.WritePayload"/>), captured as it parks and checked as it wakes.
	/// </summary>
	/// <remarks>
	/// Pure over <see cref="ISwitchTarget"/>, so the round trip is tested without a scene. The switch is the carrier rather
	/// than its target because the switch is what tells clients the state: whatever its payload would have said on the
	/// tick it parked is what it says on the tick it wakes.
	/// </remarks>
	public static class SwitchParkedState
	{
		/// <summary>The target's state now.</summary>
		/// <param name="target">The switch's target.</param>
		/// <returns>Its state, in parked-row form.</returns>
		public static ParkedSceneState Capture(ISwitchTarget target)
		{
			ParkedSceneState state = default;
			if (target == null)
			{
				return state;
			}
			state.Flag = target.IsActivated;
			if (target is ITimedSwitchTarget timed)
			{
				state.Tick = timed.ChangeTick;
				state.Value = timed.ChangeTravel;
				state.SecondTick = timed.SolidTick;
			}
			return state;
		}

		/// <summary>True when the target already stands in <paramref name="state"/>.</summary>
		/// <param name="target">The switch's target.</param>
		/// <param name="state">A parked row's state.</param>
		/// <returns>Whether nothing needs changing.</returns>
		public static bool Matches(ISwitchTarget target, in ParkedSceneState state)
		{
			if (target == null)
			{
				return true;
			}
			if (target.IsActivated != state.Flag)
			{
				return false;
			}
			if (target is ITimedSwitchTarget timed)
			{
				return timed.ChangeTick == state.Tick && timed.ChangeTravel == state.Value && timed.SolidTick == state.SecondTick;
			}
			return true;
		}

		/// <summary>Puts the target in <paramref name="state"/> when it is not already there.</summary>
		/// <remarks>
		/// A timed target takes the whole change (<see cref="ITimedSwitchTarget.SetState"/>), as a client does from the spawn
		/// payload, so a change that was still settling resumes from the same tick. Any other target is snapped, never
		/// activated: this is history, and replaying it would fire what activation does.
		/// </remarks>
		/// <param name="target">The switch's target.</param>
		/// <param name="state">A parked row's state.</param>
		/// <returns>True when the target differed and was changed.</returns>
		public static bool Restore(ISwitchTarget target, in ParkedSceneState state)
		{
			if (target == null || Matches(target, state))
			{
				return false;
			}
			if (target is ITimedSwitchTarget timed)
			{
				timed.SetState(state.Flag, state.Tick, state.Value, state.SecondTick);
			}
			else
			{
				target.SnapTo(state.Flag);
			}
			return true;
		}
	}
}
