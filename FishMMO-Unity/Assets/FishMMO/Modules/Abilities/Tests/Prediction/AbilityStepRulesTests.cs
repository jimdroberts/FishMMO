using System;
using System.Threading;
using FishMMO.Abilities;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The counting part of the server's ability step (<see cref="AbilityStepRules"/>) against a model of the whole step, over
	/// long random runs of inputs: on every tick it claims, the whole step would have left the very same state and done
	/// nothing; on every tick something is done, it claims nothing and writes nothing.
	/// </summary>
	[TestFixture]
	public class AbilityStepRulesTests
	{
		private const uint Budget = 6u;

		/// <summary>What can happen to a caster on a tick, besides its input.</summary>
		private struct World
		{
			/// <summary>Alive, spawned and free to act.</summary>
			public bool Able;
			public bool Grounded;
			/// <summary>A beam's pulse can be paid for.</summary>
			public bool CanPay;

			public bool MayGoOn(in AbilityCastSettings cast) =>
				Able && (cast.Footing == CastFooting.Any || Grounded == (cast.Footing == CastFooting.Ground));
		}

		/// <summary>The whole step, written out from the controller's: every branch, with what it does reduced to a mark.</summary>
		private sealed class WholeStep
		{
			public AbilityActivation State = AbilityActivation.Idle;
			public AbilityCastCount Count;
			public AbilityCastSettings Cast;
			public bool Held;

			/// <summary>Set by anything that reaches outside the counts: a start, a spawn, a cost, a cancel, a claim.</summary>
			public bool Acted;

			private void Cancel()
			{
				Acted = true;
				State.AbilityId = AbilityActivation.None;
				State.RemainingTicks = 0u;
				State.ChargedHoldTicks = 0u;
				Held = false;
			}

			private void Fire()
			{
				Acted = true;
				State.Seed = unchecked(State.Seed * 31 + 7);
			}

			public void Run(in AbilityStepInput input, in AbilityCastSettings next, uint castTicks, in World world)
			{
				Acted = false;
				if (!input.HasData)
				{
					State.ServerTickWasBlank = true;
					if (State.AbilityId != AbilityActivation.None)
					{
						if (++State.BlankTicksInCast > Cast.BlankTicksAllowed)
						{
							State.BlankTicksInCast = 0;
							Cancel();
						}
						else if (Count.HasLastTick && Cast.PulseTicks == 0u && !Cast.IsChannelled)
						{
							Count.MissedBudget++;
						}
					}
					return;
				}
				State.BlankTicksInCast = 0;
				State.ServerTickWasBlank = false;
				if (input.ClaimsHit)
				{
					Acted = true;
				}
				if (input.Interrupts)
				{
					Cancel();
					return;
				}
				if (State.AbilityId == AbilityActivation.None && input.QueuedAbilityId != AbilityActivation.None &&
					(input.PressNumber == 0 || input.PressNumber != State.PressTaken))
				{
					Acted = true;
					if (input.PressNumber != 0)
					{
						State.PressTaken = input.PressNumber;
					}
					if (world.Able)
					{
						Cast = next;
						State.AbilityId = next.AbilityId;
						State.RemainingTicks = castTicks;
						Count.HasLastTick = false;
						Count.PulseStartTicks = castTicks;
						Held = input.IsHeld && !next.IsConsumable;
					}
					else
					{
						State.WasDenied = true;
					}
				}
				if (State.AbilityId == AbilityActivation.None)
				{
					return;
				}
				if (!world.MayGoOn(in Cast))
				{
					Cancel();
					return;
				}
				if (!CountByNumber(input.Tick))
				{
					return;
				}
				if (State.RemainingTicks > 0u)
				{
					CountDown(in input, in world);
					return;
				}
				if (!Cast.IsConsumable && Cast.IsCharged && Held && input.IsHeld)
				{
					State.ChargedHoldTicks += 1u + Count.MissedHoldTicks;
					Count.MissedHoldTicks = 0u;
					if (State.ChargedHoldTicks >= Cast.MaximumHoldTicks)
					{
						Cancel();
					}
					return;
				}
				Fire();
				Cancel();
			}

			private bool CountByNumber(uint tick)
			{
				Count.MissedHoldTicks = 0u;
				if (!Count.HasLastTick)
				{
					Count.HasLastTick = true;
					Count.LastTick = tick;
					Count.MissedBudget = Budget;
					return true;
				}
				int ahead = unchecked((int)(tick - Count.LastTick));
				if (ahead <= 0)
				{
					return false;
				}
				Count.LastTick = tick;
				for (int missed = 1; missed < ahead && Count.MissedBudget > 0u; missed++)
				{
					Count.MissedBudget--;
					if (State.RemainingTicks > 0u)
					{
						State.RemainingTicks--;
					}
					else
					{
						Count.MissedHoldTicks++;
					}
				}
				return true;
			}

			private void CountDown(in AbilityStepInput input, in World world)
			{
				if (!Cast.IsConsumable)
				{
					if (Cast.IsStagedCharge && !input.IsHeld)
					{
						Fire();
						Cancel();
						return;
					}
					if (Held || Cast.IsHeldThroughout)
					{
						if (Cast.PulseTicks > 0u && (Count.PulseStartTicks - State.RemainingTicks) % Cast.PulseTicks == 0u)
						{
							if (!world.CanPay)
							{
								Cancel();
								return;
							}
							Fire();
						}
						if (!input.IsHeld)
						{
							Cancel();
							return;
						}
						if (Cast.IsChannelled)
						{
							Fire();
						}
					}
				}
				State.RemainingTicks--;
			}
		}

		private static AbilityCastSettings RandomCast(Random random)
		{
			AbilityCastSettings cast = default;
			cast.AbilityId = 1 + random.Next(5);
			cast.BlankTicksAllowed = 3 + random.Next(6);
			cast.Footing = (CastFooting)(random.Next(8) < 6 ? 0 : 1 + random.Next(2));
			switch (random.Next(8))
			{
				case 0: cast.IsConsumable = true; break;
				case 1: cast.IsHeldThroughout = true; break;
				case 2: cast.IsHeldThroughout = true; cast.PulseTicks = 1u + (uint)random.Next(9); break;
				case 3: cast.IsStagedCharge = true; break;
				case 4: cast.IsChannelled = true; break;
				case 5: cast.IsCharged = true; cast.MaximumHoldTicks = 1u + (uint)random.Next(40); break;
			}
			return cast;
		}

		/// <summary>One caster's run: the whole step alone, against the counting with the whole step only where it declines.</summary>
		private static string Run(int seed, int ticks, out int counted, out int acted)
		{
			var random = new Random(seed);
			var whole = new WholeStep();
			var split = new WholeStep();
			uint tick = unchecked((uint)(random.Next(2) == 0 ? 1000 : -200));
			bool key = false;
			int blanksLeft = 0;
			counted = 0;
			acted = 0;
			World world = new World { Able = true, Grounded = true, CanPay = true };
			for (int n = 0; n < ticks; n++)
			{
				if (blanksLeft == 0 && random.Next(60) == 0)
				{
					blanksLeft = 1 + random.Next(12);
				}
				key = random.Next(25) == 0 ? !key : key;
				world.Able = world.Able ? random.Next(150) != 0 : random.Next(4) == 0;
				world.Grounded = random.Next(40) == 0 ? !world.Grounded : world.Grounded;
				world.CanPay = random.Next(10) != 0;
				// The owner's number: mostly the next one, sometimes past a loss, sometimes one already run.
				int step = random.Next(50);
				tick = unchecked(tick + (uint)(step == 0 ? 2 + random.Next(10) : step == 1 ? 0 : step == 2 ? -1 : 1));
				var input = new AbilityStepInput { Tick = tick };
				if (blanksLeft > 0)
				{
					blanksLeft--;
				}
				else
				{
					input.HasData = true;
					input.IsHeld = key;
					input.Interrupts = random.Next(300) == 0;
					input.ClaimsHit = random.Next(100) == 0;
					input.QueuedAbilityId = random.Next(6) == 0 ? 1 : AbilityActivation.None;
					// Few numbers, so that many a press is a repeat of the last one taken; 0 is a press without one.
					input.PressNumber = input.QueuedAbilityId == AbilityActivation.None ? (byte)0 : (byte)random.Next(4);
				}
				AbilityCastSettings next = RandomCast(random);
				uint castTicks = random.Next(6) == 0 ? 0u : (uint)random.Next(50);

				whole.Run(in input, in next, castTicks, in world);

				AbilityActivation before = split.State;
				AbilityCastCount countBefore = split.Count;
				bool counts = AbilityStepRules.TryCount(ref split.State, ref split.Count, in split.Cast, in input, split.Held,
					world.MayGoOn(in split.Cast), Budget);
				if (counts)
				{
					counted++;
					if (whole.Acted)
					{
						return $"seed {seed}, tick {n}: counted a tick on which something was done";
					}
				}
				else
				{
					if (!AbilityStepRules.Same(in before, in split.State) || !AbilityStepRules.Same(in countBefore, in split.Count))
					{
						return $"seed {seed}, tick {n}: declined the tick and had written to the state";
					}
					if (!whole.Acted)
					{
						return $"seed {seed}, tick {n}: declined a tick on which nothing was done";
					}
					acted++;
					split.Run(in input, in next, castTicks, in world);
				}
				if (!AbilityStepRules.Same(in whole.State, in split.State) || !AbilityStepRules.Same(in whole.Count, in split.Count) || whole.Held != split.Held)
				{
					return $"seed {seed}, tick {n}: the states differ (remaining {whole.State.RemainingTicks}/{split.State.RemainingTicks}, " +
						$"hold {whole.State.ChargedHoldTicks}/{split.State.ChargedHoldTicks}, blank {whole.State.BlankTicksInCast}/{split.State.BlankTicksInCast})";
				}
			}
			return null;
		}

		[Test]
		public void OverLongRandomRuns_TheSplitStepIsTheWholeStep()
		{
			int counted = 0, acted = 0;
			for (int seed = 1; seed <= 60; seed++)
			{
				string wrong = Run(seed, 10000, out int c, out int a);
				Assert.IsNull(wrong);
				counted += c;
				acted += a;
			}
			Assert.Greater(counted, 200000, "the runs counted");
			Assert.Greater(acted, 50000, "and acted");
		}

		[Test]
		public void OnSeveralThreadsAtOnce_EachRunIsWhatItIsAlone()
		{
			var wrong = new string[4];
			var threads = new Thread[4];
			for (int t = 0; t < threads.Length; t++)
			{
				int me = t;
				threads[t] = new Thread(() =>
				{
					for (int seed = 0; seed < 10 && wrong[me] == null; seed++)
					{
						wrong[me] = Run(1000 + me * 100 + seed, 5000, out _, out _);
					}
				});
				threads[t].Start();
			}
			foreach (Thread thread in threads)
			{
				thread.Join();
			}
			CollectionAssert.AreEqual(new string[4], wrong);
		}

		[Test]
		public void MissedInputs_ComeOffTheCountdownWithinABudgetForTheWholeCast()
		{
			uint remaining = 100u;
			AbilityCastCount count = default;
			Assert.IsTrue(AbilityStepRules.CountInput(ref remaining, ref count, 10u, Budget));
			Assert.AreEqual(100u, remaining, "the first input only sets the number");
			Assert.IsTrue(AbilityStepRules.CountInput(ref remaining, ref count, 15u, Budget));
			Assert.AreEqual(96u, remaining, "four inputs never came");
			Assert.IsFalse(AbilityStepRules.CountInput(ref remaining, ref count, 15u, Budget), "the same number again");
			Assert.IsTrue(AbilityStepRules.CountInput(ref remaining, ref count, 30u, Budget));
			Assert.AreEqual(94u, remaining, "fourteen more did not, and two were left in the budget");
			Assert.IsTrue(AbilityStepRules.CountInput(ref remaining, ref count, 40u, Budget));
			Assert.AreEqual(94u, remaining, "now it is spent");
		}

		[Test]
		public void TheBlankTickPastTheAllowance_IsNotCounted()
		{
			AbilityActivation state = AbilityActivation.Idle;
			state.AbilityId = 3;
			state.RemainingTicks = 20u;
			AbilityCastCount count = default;
			var cast = new AbilityCastSettings { AbilityId = 3, BlankTicksAllowed = 2 };
			AbilityStepInput blank = default;
			Assert.IsTrue(AbilityStepRules.TryCount(ref state, ref count, in cast, in blank, false, false, Budget));
			Assert.IsTrue(AbilityStepRules.TryCount(ref state, ref count, in cast, in blank, false, false, Budget));
			Assert.IsFalse(AbilityStepRules.TryCount(ref state, ref count, in cast, in blank, false, false, Budget), "the whole step cancels it here");
			Assert.AreEqual(2, state.BlankTicksInCast);
			Assert.AreEqual(20u, state.RemainingTicks, "a blank tick never counts a cast down");
		}

		/// <summary>
		/// An owner whose inputs mostly come too late: the server runs one in five, blank ticks between. The cast ends on the
		/// input the owner ended it on, and after no fewer server ticks than the cast is long, less the budget it began with.
		/// </summary>
		[Test]
		public void BlankTicks_AreMadeUpByTheNextInput_AndNeverShortenTheCast()
		{
			const uint CastTicks = 30u;
			AbilityActivation state = AbilityActivation.Idle;
			state.AbilityId = 3;
			state.RemainingTicks = CastTicks;
			AbilityCastCount count = default;
			var cast = new AbilityCastSettings { AbilityId = 3, BlankTicksAllowed = 30 };
			uint serverTicks = 0u;
			uint owner = 100u;
			while (true)
			{
				bool blank = serverTicks % 5u != 0u;
				var input = new AbilityStepInput { HasData = !blank, Tick = owner + serverTicks };
				if (!AbilityStepRules.TryCount(ref state, ref count, in cast, in input, false, true, 4u))
				{
					break;
				}
				serverTicks++;
				Assert.Less(serverTicks, 200u, "it ends");
			}
			Assert.AreEqual(CastTicks, serverTicks, "it finishes on the owner's own last input");

			// The same silence, then a counter that claims far more ticks than the server waited.
			state.RemainingTicks = 100u;
			count = default;
			var first = new AbilityStepInput { HasData = true, Tick = 500u };
			Assert.IsTrue(AbilityStepRules.TryCount(ref state, ref count, in cast, in first, false, true, 4u));
			for (int i = 0; i < 10; i++)
			{
				AbilityStepInput silent = default;
				Assert.IsTrue(AbilityStepRules.TryCount(ref state, ref count, in cast, in silent, false, true, 4u));
			}
			var leap = new AbilityStepInput { HasData = true, Tick = 1000u };
			Assert.IsTrue(AbilityStepRules.TryCount(ref state, ref count, in cast, in leap, false, true, 4u));
			Assert.AreEqual(100u - 1u - 14u - 1u, state.RemainingTicks, "the ten it waited and the four of the budget, no more");
		}

		/// <summary>A beam or a channel does something on the ticks it counts: its blank ticks are not made up.</summary>
		[Test]
		public void ABeamAndAChannel_MakeUpNothingForBlankTicks()
		{
			var count = new AbilityCastCount { HasLastTick = true, MissedBudget = 4u };
			AbilityStepRules.CountBlankTick(ref count, new AbilityCastSettings { PulseTicks = 5u });
			AbilityStepRules.CountBlankTick(ref count, new AbilityCastSettings { IsChannelled = true });
			Assert.AreEqual(4u, count.MissedBudget);
			AbilityStepRules.CountBlankTick(ref count, default);
			Assert.AreEqual(5u, count.MissedBudget, "any other cast does");
		}

		/// <summary>
		/// The two cheating bounds of a cast are authored in seconds: a fifth of a second made up and a second and a half of
		/// silence, whatever the tick rate.
		/// </summary>
		[TestCase(30, 6u, 45)]
		[TestCase(20, 4u, 30)]
		public void CastBounds_AreTheSameSecondsAtEitherTickRate(int ticksPerSecond, uint missedTicks, int blankTicks)
		{
			float tickDelta = 1f / ticksPerSecond;
			Assert.AreEqual(missedTicks, FishMMO.Shared.AbilityController.MaximumMissedCastTicks(tickDelta), "made-up ticks");
			Assert.AreEqual(blankTicks, FishMMO.Shared.AbilityController.MaximumBlankTicksInCast(tickDelta), "blank ticks");
		}

		/// <summary>No clock yet counts both bounds at 30 ticks a second, never as nothing.</summary>
		[Test]
		public void CastBounds_WithNoClock_AreThoseOfThirtyTicksASecond()
		{
			Assert.AreEqual(6u, FishMMO.Shared.AbilityController.MaximumMissedCastTicks(0f));
			Assert.AreEqual(45, FishMMO.Shared.AbilityController.MaximumBlankTicksInCast(0f));
		}

		/// <summary>
		/// At 20 ticks a second a counter stepped well forward still takes off no more than a fifth of a second of the cast:
		/// four ticks.
		/// </summary>
		[Test]
		public void AtTwentyTicksASecond_ACounterSteppedForward_TakesOffAFifthOfASecondAtMost()
		{
			uint budget = FishMMO.Shared.AbilityController.MaximumMissedCastTicks(1f / 20f);
			uint remaining = 60u;
			AbilityCastCount count = default;
			Assert.IsTrue(AbilityStepRules.CountInput(ref remaining, ref count, 100u, budget));
			Assert.IsTrue(AbilityStepRules.CountInput(ref remaining, ref count, 120u, budget));
			Assert.AreEqual(56u, remaining, "nineteen ticks skipped, four made up");
			Assert.AreEqual(0u, count.MissedBudget, "and the budget is spent");
		}
	}
}
