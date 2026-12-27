namespace FishMMO.Abilities
{
	/// <summary>How a running cast is counted in its owner's input ticks: the part of a cast's state no reconcile carries.</summary>
	public struct AbilityCastCount
	{
		/// <summary>The tick number of the last input the cast was counted on; only when <see cref="HasLastTick"/>.</summary>
		public uint LastTick;

		/// <summary>False until the cast has been counted on an input.</summary>
		public bool HasLastTick;

		/// <summary>
		/// The ticks whose inputs never arrived that the cast may still make up for: what it started with, and one more for every
		/// tick the server ran without input since (<see cref="AbilityStepRules.CountBlankTick"/>).
		/// </summary>
		public uint MissedBudget;

		/// <summary>Made-up ticks of the last input that fell past the countdown, into a charged hold.</summary>
		public uint MissedHoldTicks;

		/// <summary>The countdown a held beam started with; its pulses are counted from there.</summary>
		public uint PulseStartTicks;
	}

	/// <summary>What a caster must stand on for its cast to go on.</summary>
	public enum CastFooting : byte
	{
		/// <summary>Anything.</summary>
		Any = 0,
		/// <summary>Stable ground.</summary>
		Ground = 1,
		/// <summary>Nothing: it must be in the air.</summary>
		Air = 2,
	}

	/// <summary>What a tick of a running cast asks of the ability or item being used, as plain values read once instead of every tick.</summary>
	public struct AbilityCastSettings
	{
		/// <summary>The ability's instance id, or the item's template id: what <see cref="AbilityActivation.AbilityId"/> holds during the cast.</summary>
		public long AbilityId;

		/// <summary>An item is being used: it counts down and finishes, and nothing else here applies.</summary>
		public bool IsConsumable;

		/// <summary>Held whatever its start said: a raised guard or a beam.</summary>
		public bool IsHeldThroughout;

		/// <summary>Fires on release, at the stage reached.</summary>
		public bool IsStagedCharge;

		/// <summary>Spawns on every tick it is held.</summary>
		public bool IsChannelled;

		/// <summary>May be held at full charge for <see cref="MaximumHoldTicks"/>.</summary>
		public bool IsCharged;

		/// <summary>What the caster must stand on.</summary>
		public CastFooting Footing;

		/// <summary>Ticks between a beam's pulses; 0 for anything else.</summary>
		public uint PulseTicks;

		/// <summary>The held ticks past full charge at which a charged ability is cancelled.</summary>
		public uint MaximumHoldTicks;

		/// <summary>Ticks in a row without input that a cast waits out.</summary>
		public int BlankTicksAllowed;
	}

	/// <summary>What one tick's input asks of the ability step.</summary>
	public struct AbilityStepInput
	{
		/// <summary>The input's tick number, the owner's.</summary>
		public uint Tick;

		/// <summary>The ability or item it asks to start; <see cref="AbilityActivation.None"/> for none.</summary>
		public long QueuedAbilityId;

		/// <summary>The number of the press <see cref="QueuedAbilityId"/> belongs to; 0 for one that has none and is always acted on.</summary>
		public byte PressNumber;

		/// <summary>False for a tick the server ran without input.</summary>
		public bool HasData;

		/// <summary>The activation key is held.</summary>
		public bool IsHeld;

		/// <summary>It asks for the running cast to be cancelled.</summary>
		public bool Interrupts;

		/// <summary>It carries a hit claim.</summary>
		public bool ClaimsHit;
	}

	/// <summary>
	/// The server's ability step as arithmetic: what a tick does to a cast when nothing starts, fires or ends on it, and
	/// whether that is the case. Pure, so it runs on any thread.
	/// </summary>
	/// <remarks>
	/// Nearly every tick of nearly every player is such a tick: a countdown loses one, a hold gains one, a blank tick is
	/// noted. Everything else (a start, a pulse, a channel's spawn, a release, a finish, a cancel, an interrupt, a hit claim)
	/// needs the abilities, the engine and the network, and is the controller's own step.
	/// </remarks>
	public static class AbilityStepRules
	{
		/// <summary>
		/// Counts an input on a running cast by its tick number: ticks between the last one counted and this one come off
		/// <paramref name="remainingTicks"/> first, as far as the budget goes. False when the number was already counted.
		/// </summary>
		public static bool CountInput(ref uint remainingTicks, ref AbilityCastCount count, uint inputTick, uint missedBudget)
		{
			count.MissedHoldTicks = 0u;
			if (!count.HasLastTick)
			{
				count.HasLastTick = true;
				count.LastTick = inputTick;
				count.MissedBudget = missedBudget;
				return true;
			}
			int delta = unchecked((int)(inputTick - count.LastTick));
			if (delta <= 0)
			{
				return false;
			}
			count.LastTick = inputTick;
			uint missed = (uint)(delta - 1);
			/* A budget for the CAST, not a limit per input: the tick is the owner's own counter, and a modified client that
			 * stamped every input a few ticks past the last took that many ticks off its cast each time (a three second
			 * cast finished in under half a second). An honest one loses a handful of inputs in a cast at most. */
			if (missed > count.MissedBudget)
			{
				missed = count.MissedBudget;
			}
			count.MissedBudget -= missed;
			if (missed > 0u)
			{
				uint taken = remainingTicks < missed ? remainingTicks : missed;
				remainingTicks -= taken;
				// Whatever the countdown had no room for falls in the hold that follows it (a charged ability at full charge).
				count.MissedHoldTicks = missed - taken;
			}
			return true;
		}

		/// <summary>
		/// A tick of a running cast the server ran without input: the cast waits, and may make up one more missing input when the
		/// next one comes.
		/// </summary>
		/// <remarks>
		/// The time did pass, on the server's own clock, so a cast that makes it up ends no sooner than it would have with every
		/// input on time. Without it an owner at a few frames a second, most of whose inputs come too late to run, waited
		/// several times the cast's length for it. Not for a cast that does something on the ticks it counts (a beam's pulses, a
		/// channel's spawns): made-up ticks would skip those.
		/// </remarks>
		public static void CountBlankTick(ref AbilityCastCount count, in AbilityCastSettings cast)
		{
			if (count.HasLastTick && cast.PulseTicks == 0u && !cast.IsChannelled)
			{
				count.MissedBudget++;
			}
		}

		/// <summary>Whether the press an input carries was already acted on: a repeat of it, which does nothing.</summary>
		public static bool IsPressTaken(in AbilityActivation activation, byte pressNumber) =>
			pressNumber != 0 && pressNumber == activation.PressTaken;

		/// <summary>Ticks a held beam has run, from the countdown it started with.</summary>
		public static uint PulseElapsed(uint pulseStartTicks, uint remainingTicks) =>
			pulseStartTicks >= remainingTicks ? pulseStartTicks - remainingTicks : 0u;

		/// <summary>
		/// Steps the cast when this tick only counts, and says so; false, with nothing written, when something has to be done
		/// on it and the whole step must run instead.
		/// </summary>
		/// <param name="activation">The character's activation state.</param>
		/// <param name="count">How its cast is counted.</param>
		/// <param name="cast">The settings of the cast under way; not read when nothing is being cast.</param>
		/// <param name="input">This tick's input.</param>
		/// <param name="wasHeld">Whether the cast counts as held from its start (the held flag in <see cref="AbilityActivation.Flags"/>).</param>
		/// <param name="castMayGoOn">Whether the caster may still cast: alive, spawned, not incapacitated, on the footing the cast needs.</param>
		/// <param name="missedBudget">The budget a cast starts with (<see cref="CountInput"/>).</param>
		public static bool TryCount(ref AbilityActivation activation, ref AbilityCastCount count, in AbilityCastSettings cast,
			in AbilityStepInput input, bool wasHeld, bool castMayGoOn, uint missedBudget)
		{
			bool activating = AbilityActivationRules.IsActivating(in activation);
			if (!input.HasData)
			{
				// A cast waits for its owner's input, for a while.
				if (activating)
				{
					if (activation.BlankTicksInCast + 1 > cast.BlankTicksAllowed)
					{
						return false;
					}
					activation.BlankTicksInCast++;
					CountBlankTick(ref count, in cast);
				}
				activation.ServerTickWasBlank = true;
				return true;
			}
			if (input.ClaimsHit || input.Interrupts)
			{
				return false;
			}
			if (!activating)
			{
				if (input.QueuedAbilityId != AbilityActivation.None && !IsPressTaken(in activation, input.PressNumber))
				{
					return false;
				}
				activation.BlankTicksInCast = 0;
				activation.ServerTickWasBlank = false;
				return true;
			}
			if (!castMayGoOn)
			{
				return false;
			}

			AbilityCastCount counted = count;
			uint remaining = activation.RemainingTicks;
			uint held = activation.ChargedHoldTicks;
			// A number already counted does nothing more to the cast.
			if (CountInput(ref remaining, ref counted, input.Tick, missedBudget))
			{
				if (remaining > 0u)
				{
					if (!cast.IsConsumable && ActsDuringCountdown(in cast, in input, wasHeld, counted.PulseStartTicks, remaining))
					{
						return false;
					}
					remaining--;
				}
				else
				{
					// Out of ticks: it finishes, unless it is a charge being held at full.
					if (cast.IsConsumable || !cast.IsCharged || !wasHeld || !input.IsHeld)
					{
						return false;
					}
					held += 1u + counted.MissedHoldTicks;
					counted.MissedHoldTicks = 0u;
					if (held >= cast.MaximumHoldTicks)
					{
						return false;
					}
				}
			}
			count = counted;
			activation.RemainingTicks = remaining;
			activation.ChargedHoldTicks = held;
			activation.BlankTicksInCast = 0;
			activation.ServerTickWasBlank = false;
			return true;
		}

		/// <summary>Whether a tick of the countdown fires or ends the cast: a release, a pulse, a channel's spawn.</summary>
		private static bool ActsDuringCountdown(in AbilityCastSettings cast, in AbilityStepInput input, bool wasHeld, uint pulseStartTicks, uint remainingTicks)
		{
			if (cast.IsStagedCharge && !input.IsHeld)
			{
				return true;
			}
			if (!wasHeld && !cast.IsHeldThroughout)
			{
				return false;
			}
			return !input.IsHeld || cast.IsChannelled ||
				(cast.PulseTicks != 0u && PulseElapsed(pulseStartTicks, remainingTicks) % cast.PulseTicks == 0u);
		}

		/// <summary>Whether two activation states are the same in every field.</summary>
		public static bool Same(in AbilityActivation a, in AbilityActivation b) =>
			a.AbilityId == b.AbilityId && a.RemainingTicks == b.RemainingTicks && a.ChargedHoldTicks == b.ChargedHoldTicks &&
			a.Seed == b.Seed && a.Flags == b.Flags && a.ConsumableSlot == b.ConsumableSlot && a.PressTaken == b.PressTaken &&
			a.BlankTicksInCast == b.BlankTicksInCast && a.StickyBlankTicks == b.StickyBlankTicks &&
			a.SpawnedNothingTick == b.SpawnedNothingTick && a.ServerTickWasBlank == b.ServerTickWasBlank &&
			a.WasDenied == b.WasDenied && a.StickyDenied == b.StickyDenied && a.StickyNoSpawn == b.StickyNoSpawn;

		/// <summary>Whether two counts are the same in every field.</summary>
		public static bool Same(in AbilityCastCount a, in AbilityCastCount b) =>
			a.LastTick == b.LastTick && a.HasLastTick == b.HasLastTick && a.MissedBudget == b.MissedBudget &&
			a.MissedHoldTicks == b.MissedHoldTicks && a.PulseStartTicks == b.PulseStartTicks;
	}
}
