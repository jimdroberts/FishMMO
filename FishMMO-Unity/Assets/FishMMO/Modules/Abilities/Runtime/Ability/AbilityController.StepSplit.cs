using System;
using System.Collections.Generic;
using System.Threading;
using FishNet.Object.Prediction;
using FishMMO.Abilities;
using FishMMO.Logging;

namespace FishMMO.Shared
{
	/// <summary>How the server steps the abilities of its players (<see cref="AbilityController.StepSplit"/>).</summary>
	public enum AbilityStepSplit : byte
	{
		/// <summary>The whole step, on every tick.</summary>
		Off = 0,
		/// <summary>The whole step decides; the counting alone is worked out beside it, and where the two differ is counted and logged.</summary>
		Check = 1,
		/// <summary>The counting alone on a tick where nothing starts, fires or ends; the whole step on every other.</summary>
		On = 2,
	}

	/// <summary>One player's ability step to plan ahead (<see cref="AbilityController.PlanSteps"/>).</summary>
	public readonly struct AbilityStepRequest
	{
		/// <summary>Whose step.</summary>
		public readonly AbilityController Controller;

		/// <summary>What the input it is about to run with asks for.</summary>
		public readonly AbilityStepInput Input;

		public AbilityStepRequest(AbilityController controller, in CharacterReplicateData input)
		{
			Controller = controller;
			Input = AbilityController.ReadStepInput(in input);
		}
	}

	/// <summary>
	/// The server's ability step in two parts: the counting, which is arithmetic on plain values
	/// (<see cref="AbilityStepRules"/>), and the acting, which is the whole step as it always was.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A cast is counted on every tick and acts on few of them. With <see cref="StepSplit"/> on, a batched step first asks the
	/// rules whether this tick only counts; if so the counts are written and the step is over, without the template, the
	/// attributes, the weather or the aim being looked at. If anything is to be done, nothing has been written and the whole
	/// step runs where it always did. What the acting part does is therefore not changed by this, only how often it is asked.
	/// </para>
	/// <para>
	/// The counting can also be worked out ahead, for a whole scene copy at a time and on any thread
	/// (<see cref="PlanSteps"/>). The answer is only an answer for the state it was worked out from: players act one after
	/// another, and one that acts earlier on the same tick may stun, kill or interrupt one that steps later. So the step takes
	/// a plan only if its own state is still what the plan started from and the caster may still cast; otherwise it works the
	/// tick out again.
	/// </para>
	/// <para>
	/// Only a server's batched step of a player is split. A client's prediction, every replay, and an NPC's step never are.
	/// </para>
	/// </remarks>
	public partial class AbilityController
	{
		/// <summary>How the server steps its players' abilities. Off: the whole step on every tick.</summary>
		public static AbilityStepSplit StepSplit = AbilityStepSplit.Off;

		/// <summary>With <see cref="AbilityStepSplit.Check"/>: the steps compared.</summary>
		public static long StepsChecked;

		/// <summary>With <see cref="AbilityStepSplit.Check"/>: how many of <see cref="StepsChecked"/> only counted.</summary>
		public static long StepsCounted;

		/// <summary>With <see cref="AbilityStepSplit.Check"/>: steps the counting alone would have got wrong. Anything but 0 is a fault in it.</summary>
		public static long StepsDisagreed;

		/// <summary>How the running cast is counted.</summary>
		private AbilityCastCount castCount;

		/// <summary>The settings of the cast under way or of the last one, the ability they were read from, and its version then.</summary>
		private AbilityCastSettings castSettings;
		private Ability castSettingsAbility;
		private long castSettingsVersion;
		private bool castSettingsRead;

		/// <summary>The plan for <see cref="planTick"/>: the state it was made from and, when the tick only counts, the state after it.</summary>
		private bool hasPlan;
		private bool planCounts;
		private uint planTick;
		private AbilityActivation planFrom;
		private AbilityCastCount planCountFrom;
		private AbilityActivation planned;
		private AbilityCastCount plannedCount;

		/// <summary>What <paramref name="input"/> asks of the ability step.</summary>
		internal static AbilityStepInput ReadStepInput(in CharacterReplicateData input)
		{
			int flags = input.ActivationFlags;
			return new AbilityStepInput
			{
				Tick = input.GetTick(),
				QueuedAbilityId = input.QueuedAbilityID,
				HasData = flags.IsFlagged(AbilityActivationFlags.IsActualData),
				IsHeld = flags.IsFlagged(AbilityActivationFlags.IsHeld),
				Interrupts = flags.IsFlagged(AbilityActivationFlags.Interrupt),
				ClaimsHit = input.HitClaimVictim != 0,
			};
		}

		/// <summary>
		/// The split step, when this replicate is one (<see cref="StepSplit"/> is not off): true when the tick is done, false
		/// when the whole step is still to run.
		/// </summary>
		private bool TrySplitStep(ref CharacterReplicateData input, ReplicateState state)
		{
			if (!stagePending || input.GetTick() != stageTick || !IsServerStartedOnTick || state.ContainsReplayed())
			{
				return false;
			}
			AbilityStepInput asked = ReadStepInput(in input);
			bool counts = OnlyCounts(in asked, out AbilityActivation next, out AbilityCastCount nextCount);
			if (StepSplit == AbilityStepSplit.On)
			{
				if (counts)
				{
					if (!asked.HasData && IsActivating)
					{
						Interlocked.Increment(ref BlankCastTicks);
					}
					activation = next;
					castCount = nextCount;
					if (AbilityActivationRules.HasPendingReport(in next))
					{
						NoteReconcileReport();
					}
				}
				return counts;
			}

			ReplicateInternal(ref input, state);
			Interlocked.Increment(ref StepsChecked);
			if (counts)
			{
				Interlocked.Increment(ref StepsCounted);
				if (!AbilityStepRules.Same(in activation, in next) || !AbilityStepRules.Same(in castCount, in nextCount))
				{
					ReportDisagreement(in next, asked.Tick);
				}
			}
			return true;
		}

		/// <summary>
		/// Whether this tick does nothing but count, and the state after it if so. From the plan when there is a good one,
		/// else worked out here. Writes neither the activation nor the count. Main thread.
		/// </summary>
		internal bool OnlyCounts(in AbilityStepInput asked, out AbilityActivation next, out AbilityCastCount nextCount)
		{
			bool activating = IsActivating;
			bool planHere = hasPlan && planTick == asked.Tick;
			hasPlan = false;
			if (planHere && AbilityStepRules.Same(in planFrom, in activation) && AbilityStepRules.Same(in planCountFrom, in castCount))
			{
				next = planned;
				nextCount = plannedCount;
				// A plan to act needs no second look: the whole step looks at everything itself.
				if (!planCounts || !activating || (CastSettingsStand() && CastMayGoOn(in castSettings)))
				{
					return planCounts;
				}
			}

			next = activation;
			nextCount = castCount;
			if (activating)
			{
				if (ProgressIsHeard || (!CastSettingsStand() && !ReadCastSettings()))
				{
					return false;
				}
				if (!asked.HasData)
				{
					// Follows a setting of the network's that can change during a cast. Read on these few ticks alone.
					castSettings.BlankTicksAllowed = BlankTicksAllowedInCast;
				}
			}
			return Count(ref next, ref nextCount, in asked, activating);
		}

		/// <summary>
		/// Somebody listens to the cast's progress and must be told on every tick of it, which the whole step does. A check runs
		/// that step anyway, and compares only state, so it does not matter there.
		/// </summary>
		private bool ProgressIsHeard => OnUpdate != null && StepSplit != AbilityStepSplit.Check;

		private bool Count(ref AbilityActivation next, ref AbilityCastCount nextCount, in AbilityStepInput asked, bool activating) =>
			AbilityStepRules.TryCount(ref next, ref nextCount, in castSettings, in asked,
				next.Flags.IsFlagged(AbilityActivationFlags.IsHeld), activating && asked.HasData && CastMayGoOn(in castSettings), MissedCastBudget);

		/// <summary>
		/// Works out the counting of one scene copy's players ahead of their steps. On any thread, while nothing else touches
		/// those players: it reads their state and writes only each one's own plan, and calls neither the engine nor the network.
		/// </summary>
		/// <remarks>
		/// For after the player-state stage (the casters' health and flags are then what the tick's steps start from) and before
		/// the first of the copy's players acts. Each step then checks its plan and takes it or works the tick out itself, so a
		/// player left out, planned twice or planned for another tick costs time and nothing else.
		/// </remarks>
		public static void PlanSteps(List<AbilityStepRequest> steps)
		{
			for (int i = 0; i < steps.Count; ++i)
			{
				AbilityStepRequest step = steps[i];
				step.Controller?.PlanStep(in step.Input);
			}
		}

		private void PlanStep(in AbilityStepInput asked)
		{
			hasPlan = false;
			bool activating = IsActivating;
			/* Left to the step itself: a cast whose settings are still to be read or whose progress is listened to, and a blank
			 * tick of a cast (OnlyCounts says why). */
			if (activating && (!asked.HasData || ProgressIsHeard || !CastSettingsStand()))
			{
				return;
			}
			planFrom = activation;
			planCountFrom = castCount;
			planned = activation;
			plannedCount = castCount;
			planCounts = Count(ref planned, ref plannedCount, in asked, activating);
			planTick = asked.Tick;
			hasPlan = true;
		}

		/// <summary>
		/// Whether the caster may go on with the cast <paramref name="cast"/> describes: what <see cref="ValidateActiveCast"/>
		/// and <see cref="ValidateActiveConsumable"/> ask of the character. Plain reads only.
		/// </summary>
		private bool CastMayGoOn(in AbilityCastSettings cast)
		{
			if (!CanManipulate() || cachedDamageController == null || !cachedDamageController.IsAlive)
			{
				return false;
			}
			return cast.Footing == CastFooting.Any || PlayerCharacter == null ||
				PlayerCharacter.Motor.GroundingStatus.IsStableOnGround == (cast.Footing == CastFooting.Ground);
		}

		/// <summary>Whether <see cref="castSettings"/> are those of the cast under way. Plain reads only.</summary>
		private bool CastSettingsStand()
		{
			if (!castSettingsRead || castSettings.AbilityId != currentAbilityID ||
				castSettings.IsConsumable != replicatedFlags.IsFlagged(AbilityActivationFlags.IsConsumable))
			{
				return false;
			}
			// An effect added to or taken from the ability moves its version.
			return castSettings.IsConsumable || castSettingsAbility.Version == castSettingsVersion;
		}

		/// <summary>
		/// Reads the running cast's settings; false when what it casts is not there any more (the whole step then cancels it).
		/// Main thread.
		/// </summary>
		private bool ReadCastSettings()
		{
			ForgetCastSettings();
			if (base.TimeManager == null)
			{
				return false;
			}
			castSettings.BlankTicksAllowed = BlankTicksAllowedInCast;
			if (replicatedFlags.IsFlagged(AbilityActivationFlags.IsConsumable))
			{
				if (currentAbilityID < int.MinValue || currentAbilityID > int.MaxValue ||
					BaseItemTemplate.Get<ConsumableTemplate>((int)currentAbilityID) == null)
				{
					return false;
				}
				castSettings.AbilityId = currentAbilityID;
				castSettings.IsConsumable = true;
				castSettingsRead = true;
				return true;
			}
			if (!KnownAbilities.TryGetValue(currentAbilityID, out Ability ability) || ability == null)
			{
				return false;
			}
			int blankTicksAllowed = castSettings.BlankTicksAllowed;
			castSettings = DescribeCast(ability, ChanneledTemplate, ChargedTemplate, base.TimeManager.TickDelta);
			castSettings.AbilityId = currentAbilityID;
			castSettings.BlankTicksAllowed = blankTicksAllowed;
			castSettingsAbility = ability;
			castSettingsVersion = ability.Version;
			castSettingsRead = true;
			return true;
		}

		/// <summary>The settings are read again before they are next used: the known abilities changed.</summary>
		private void ForgetCastSettings()
		{
			castSettings = default;
			castSettingsAbility = null;
			castSettingsRead = false;
		}

		/// <summary>What a tick of casting <paramref name="ability"/> asks of it, as plain values.</summary>
		internal static AbilityCastSettings DescribeCast(Ability ability, AbilityEvent channelled, AbilityEvent charged, double tickDelta)
		{
			AbilityCastSettings cast = default;
			cast.AbilityId = ability.ID;
			cast.IsHeldThroughout = ability.IsHeldGuard || ability.IsHeldPulse;
			cast.IsStagedCharge = ability.IsStagedCharge;
			cast.IsChannelled = channelled != null && ability.HasAbilityEvent(channelled.ID);
			cast.IsCharged = charged != null && ability.HasAbilityEvent(charged.ID);
			cast.PulseTicks = ability.IsHeldPulse ? ComputePulseTicks(ability, tickDelta) : 0u;
			cast.MaximumHoldTicks = cast.IsCharged ? ComputeMaxHoldTicks(ability.ActivationTime, (float)tickDelta) : 0u;
			switch (ability.EffectiveType)
			{
				case AbilityType.GroundedPhysical:
				case AbilityType.GroundedMagic:
					cast.Footing = CastFooting.Ground;
					break;
				case AbilityType.AerialPhysical:
				case AbilityType.AerialMagic:
					cast.Footing = CastFooting.Air;
					break;
			}
			return cast;
		}

		/// <summary>Ticks between the pulses of a held beam (<see cref="AbilityTemplate.PulseSeconds"/>), at least one.</summary>
		private static uint ComputePulseTicks(Ability ability, double tickDelta) =>
			(uint)Math.Max(1, (int)Math.Ceiling(ability.Template.PulseSeconds / tickDelta));

		private void ReportDisagreement(in AbilityActivation counted, uint tick)
		{
			long n = Interlocked.Increment(ref StepsDisagreed);
			// The first, then ever more rarely: a fault repeats every tick.
			if ((n & (n - 1)) == 0)
			{
				Log.Error("AbilityController",
					$"The counted ability step differs from the whole one at tick {tick} ({n} so far): ability {activation.AbilityId}/{counted.AbilityId}, " +
					$"remaining {activation.RemainingTicks}/{counted.RemainingTicks}, hold {activation.ChargedHoldTicks}/{counted.ChargedHoldTicks}, " +
					$"blank {activation.BlankTicksInCast}/{counted.BlankTicksInCast}, seed {activation.Seed}/{counted.Seed}, flags {activation.Flags}/{counted.Flags}.");
			}
		}

		#region Finding a player's controller
		/// <summary>Compares by reference: the keys are engine objects, whose own comparison is the engine's.</summary>
		private sealed class ByReference : IEqualityComparer<CharacterPredictionController>
		{
			public bool Equals(CharacterPredictionController x, CharacterPredictionController y) => ReferenceEquals(x, y);
			public int GetHashCode(CharacterPredictionController value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
		}

		/// <summary>The server's players' ability controllers by the controller that steps them. Written on the main thread, as they start and stop.</summary>
		private static readonly Dictionary<CharacterPredictionController, AbilityController> steppedPlayers =
			new Dictionary<CharacterPredictionController, AbilityController>(new ByReference());

		/// <summary>
		/// The ability controller <paramref name="stepper"/> steps, when it is a player's on this server. On any thread while no
		/// player starts or stops, as during a tick's per-copy work.
		/// </summary>
		public static bool TryGetStepped(CharacterPredictionController stepper, out AbilityController controller)
		{
			if (stepper is null)
			{
				controller = null;
				return false;
			}
			return steppedPlayers.TryGetValue(stepper, out controller);
		}

		private void ListStepped()
		{
			if (base.IsServerStarted && PlayerCharacter != null && predictionController is not null)
			{
				steppedPlayers[predictionController] = this;
			}
		}

		/// <inheritdoc/>
		public override void OnDestroying()
		{
			base.OnDestroying();
			UnlistStepped();
		}

		private void UnlistStepped()
		{
			if (predictionController is not null && steppedPlayers.TryGetValue(predictionController, out AbilityController listed) &&
				ReferenceEquals(listed, this))
			{
				steppedPlayers.Remove(predictionController);
			}
		}
		#endregion
	}
}
