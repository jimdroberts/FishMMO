using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using FishMMO.Abilities;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Systems;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An ability step planned ahead (<see cref="AbilityController.PlanSteps"/>) and the step that takes it: the plan counts for
	/// the state it was made from and for no other. What the arithmetic itself does is <see cref="AbilityStepRulesTests"/>.
	/// </summary>
	[TestFixture]
	public class AbilityStepPlanTests
	{
		private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		private const double TickDelta = 1.0 / 30.0;

		/// <summary>A countdown no step here reaches: it shows whether an answer came from the plan.</summary>
		private const uint FromThePlan = 9_000u;

		private readonly List<Object> created = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			AbilityController.StepSplit = AbilityStepSplit.Off;
			foreach (Object made in created)
			{
				if (made != null)
				{
					Object.DestroyImmediate(made);
				}
			}
			created.Clear();
		}

		#region Building a caster
		private sealed class Caster
		{
			public AbilityController Controller;
			public Body Body;
			public Life Life;
			public Ability Ability;
		}

		private static FieldInfo Field(string name)
		{
			FieldInfo field = typeof(AbilityController).GetField(name, Any);
			LogAssert.IsNotNull(field, $"AbilityController.{name} must exist");
			return field;
		}

		private static void Set(AbilityController controller, string name, object value) => Field(name).SetValue(controller, value);
		private static T Get<T>(AbilityController controller, string name) => (T)Field(name).GetValue(controller);

		private Ability MakeAbility(long id, Action<AbilityTemplate> author = null)
		{
			AbilityTemplate template = ScriptableObject.CreateInstance<AbilityTemplate>();
			template.name = "StepPlan" + id;
			created.Add(template);
			author?.Invoke(template);
			return new Ability(id, template);
		}

		/// <summary>A caster in the middle of a plain cast with <paramref name="remaining"/> ticks to go, last counted on tick 100.</summary>
		private Caster MakeCaster(long abilityId = 7L, uint remaining = 50u)
		{
			GameObject host = new GameObject("StepPlanCaster");
			created.Add(host);
			Caster caster = new Caster
			{
				Controller = host.AddComponent<AbilityController>(),
				Body = new Body(),
				Life = new Life(),
				Ability = MakeAbility(abilityId),
			};
			if (caster.Controller.KnownAbilities == null)
			{
				caster.Controller.OnAwake();
			}
			caster.Controller.InitializeOnce(caster.Body);
			Set(caster.Controller, "cachedDamageController", caster.Life);

			AbilityActivation casting = AbilityActivation.Idle;
			casting.AbilityId = abilityId;
			casting.RemainingTicks = remaining;
			Set(caster.Controller, "activation", casting);
			Set(caster.Controller, "castCount", new AbilityCastCount { HasLastTick = true, LastTick = 100u, MissedBudget = AbilityController.MaximumMissedCastTicks((float)TickDelta) });

			AbilityCastSettings settings = AbilityController.DescribeCast(caster.Ability, null, null, TickDelta);
			settings.BlankTicksAllowed = AbilityController.MaximumBlankTicksInCast((float)TickDelta);
			Set(caster.Controller, "castSettings", settings);
			Set(caster.Controller, "castSettingsAbility", caster.Ability);
			Set(caster.Controller, "castSettingsVersion", caster.Ability.Version);
			Set(caster.Controller, "castSettingsRead", true);
			return caster;
		}

		private static CharacterReplicateData Input(uint tick, bool interrupts = false)
		{
			CharacterReplicateData input = default;
			input.QueuedAbilityID = AbilityActivation.None;
			input.ActivationFlags.EnableBit(AbilityActivationFlags.IsActualData);
			if (interrupts)
			{
				input.ActivationFlags.EnableBit(AbilityActivationFlags.Interrupt);
			}
			input.SetTick(tick);
			return input;
		}

		private static void Plan(Caster caster, uint tick)
		{
			CharacterReplicateData input = Input(tick);
			AbilityController.PlanSteps(new List<AbilityStepRequest> { new AbilityStepRequest(caster.Controller, in input) });
		}

		/// <summary>Plans tick 101 and marks the plan, so that an answer taken from it is told from one worked out.</summary>
		private static void PlanMarked(Caster caster)
		{
			Plan(caster, 101u);
			LogAssert.IsTrue(Get<bool>(caster.Controller, "hasPlan"), "there is a plan");
			LogAssert.IsTrue(Get<bool>(caster.Controller, "planCounts"), "and it says the tick only counts");
			AbilityActivation planned = Get<AbilityActivation>(caster.Controller, "planned");
			LogAssert.AreEqual(49u, planned.RemainingTicks, "one tick off the countdown");
			planned.RemainingTicks = FromThePlan;
			Set(caster.Controller, "planned", planned);
		}

		private static bool Step(Caster caster, uint tick, out AbilityActivation next, bool interrupts = false)
		{
			CharacterReplicateData input = Input(tick, interrupts);
			AbilityStepInput asked = AbilityController.ReadStepInput(in input);
			return caster.Controller.OnlyCounts(in asked, out next, out _);
		}
		#endregion

		[Test]
		public void TheSplitIsOffByDefault()
		{
			LogAssert.AreEqual(AbilityStepSplit.Off, default(AbilityStepSplit), "off is what an unset switch says");
			LogAssert.AreEqual(AbilityStepSplit.Off, AbilityController.StepSplit, "the whole step runs unless it is switched on");
		}

		[Test]
		public void APlan_WritesNothingButItself()
		{
			Caster caster = MakeCaster();
			AbilityActivation before = Get<AbilityActivation>(caster.Controller, "activation");
			AbilityCastCount countBefore = Get<AbilityCastCount>(caster.Controller, "castCount");
			Plan(caster, 101u);
			AbilityActivation after = Get<AbilityActivation>(caster.Controller, "activation");
			AbilityCastCount countAfter = Get<AbilityCastCount>(caster.Controller, "castCount");
			LogAssert.IsTrue(AbilityStepRules.Same(in before, in after), "the cast is as it was");
			LogAssert.IsTrue(AbilityStepRules.Same(in countBefore, in countAfter), "and so is its count");
		}

		[Test]
		public void APlan_SaysWhatTheStepWouldHaveWorkedOut()
		{
			Caster planned = MakeCaster();
			Caster alone = MakeCaster();
			for (uint tick = 101u; tick < 150u; ++tick)
			{
				Plan(planned, tick);
				CharacterReplicateData input = Input(tick);
				AbilityStepInput asked = AbilityController.ReadStepInput(in input);
				bool a = planned.Controller.OnlyCounts(in asked, out AbilityActivation nextA, out AbilityCastCount countA);
				bool b = alone.Controller.OnlyCounts(in asked, out AbilityActivation nextB, out AbilityCastCount countB);
				LogAssert.AreEqual(b, a, $"tick {tick}: the same verdict");
				LogAssert.IsTrue(a, $"tick {tick}: the cast is still counting down");
				LogAssert.IsTrue(AbilityStepRules.Same(in nextA, in nextB) && AbilityStepRules.Same(in countA, in countB), $"tick {tick}: the same state");
				foreach (Caster caster in new[] { planned, alone })
				{
					Set(caster.Controller, "activation", nextA);
					Set(caster.Controller, "castCount", countA);
				}
			}
		}

		[Test]
		public void AnUntouchedCaster_TakesItsPlan_Once()
		{
			Caster caster = MakeCaster();
			PlanMarked(caster);
			LogAssert.IsTrue(Step(caster, 101u, out AbilityActivation next), "the tick only counts");
			LogAssert.AreEqual(FromThePlan, next.RemainingTicks, "the answer is the plan's");
			LogAssert.IsTrue(Step(caster, 101u, out next), "asked again");
			LogAssert.AreEqual(49u, next.RemainingTicks, "the plan was spent: worked out");
		}

		[Test]
		public void APlanForAnotherTick_IsNotTaken()
		{
			Caster caster = MakeCaster();
			PlanMarked(caster);
			LogAssert.IsTrue(Step(caster, 102u, out AbilityActivation next), "the tick only counts");
			LogAssert.AreEqual(48u, next.RemainingTicks, "worked out: the missed tick comes off as well");
		}

		[Test]
		public void WhatHappensToTheCasterAfterThePlan_IsNotLost()
		{
			(string what, Action<Caster> happens)[] blows =
			{
				("stunned", c => c.Body.EnableFlags(CharacterFlags.IsStunned)),
				("frozen", c => c.Body.EnableFlags(CharacterFlags.IsFrozen)),
				("mesmerized", c => c.Body.EnableFlags(CharacterFlags.IsMesmerized)),
				("killed", c => c.Life.Alive = false),
				("despawned", c => c.Body.Spawned = false),
				("teleported", c => c.Body.Teleporting = true),
			};
			foreach ((string what, Action<Caster> happens) in blows)
			{
				Caster caster = MakeCaster();
				PlanMarked(caster);
				happens(caster);
				LogAssert.IsFalse(Step(caster, 101u, out _), $"{what} after the plan: the whole step runs, and cancels the cast");
			}
		}

		[Test]
		public void ACastCancelledAfterThePlan_IsNotBroughtBack()
		{
			Caster caster = MakeCaster();
			PlanMarked(caster);
			Set(caster.Controller, "activation", AbilityActivation.Idle);
			LogAssert.IsTrue(Step(caster, 101u, out AbilityActivation next), "nothing is cast and nothing asked for");
			LogAssert.AreEqual(AbilityActivation.None, next.AbilityId, "the cancelled cast stays cancelled");
			LogAssert.AreNotEqual(FromThePlan, next.RemainingTicks, "nothing of the plan is used");
		}

		[Test]
		public void AStateChangedAfterThePlan_IsCountedFromTheNewState()
		{
			Caster caster = MakeCaster();
			PlanMarked(caster);
			AbilityActivation changed = Get<AbilityActivation>(caster.Controller, "activation");
			changed.RemainingTicks = 30u;
			Set(caster.Controller, "activation", changed);
			LogAssert.IsTrue(Step(caster, 101u, out AbilityActivation next), "the tick only counts");
			LogAssert.AreEqual(29u, next.RemainingTicks, "from the countdown as it now stands");
		}

		/// <summary>Counts the presses that reach it, as the Mount ability's does while mounted.</summary>
		private sealed class PressCounter : IAbilityPressOverride
		{
			public ICharacter Of;
			public int Presses;
			public bool Applies(ICharacter caster, Ability ability) => ReferenceEquals(caster, Of);
			public void Press(ICharacter caster, Ability ability) => Presses++;
		}

		private static void Run(Caster caster, uint tick, long pressed, byte number)
		{
			CharacterReplicateData input = Input(tick);
			input.QueuedAbilityID = pressed;
			input.ActivationFlags = AbilityPressNumber.Write(input.ActivationFlags, number);
			caster.Controller.OnReplicate(ref input, ReplicateState.Ticked | ReplicateState.Created);
		}

		/// <summary>
		/// The server's step on inputs that repeat one press: acted on once, on whichever input comes first, and the number goes
		/// out with the state. A second press, or one without a number, is acted on for itself.
		/// </summary>
		[Test]
		public void ARepeatedPress_IsActedOnOnce()
		{
			Caster caster = MakeCaster();
			Set(caster.Controller, "activation", AbilityActivation.Idle);
			caster.Controller.KnownAbilities[7L] = caster.Ability;
			var counter = new PressCounter { Of = caster.Body };
			AbilityPressOverrides.Register(counter);
			try
			{
				// The first two inputs of the press never came.
				for (uint tick = 103u; tick < 107u; ++tick)
				{
					Run(caster, tick, 7L, 4);
				}
				LogAssert.AreEqual(1, counter.Presses, "four inputs with one press");
				CharacterReconcileData state = default;
				caster.Controller.OnCreateReconcile(ref state);
				LogAssert.AreEqual((byte)4, AbilityPressNumber.Read(state.UnpackFlags), "the state says which press was taken");
				LogAssert.AreEqual((short)-1, state.UnpackConsumableSlot, "and nothing else of it is touched");

				Run(caster, 107u, 7L, 5);
				LogAssert.AreEqual(2, counter.Presses, "another press");
				Run(caster, 108u, 7L, 0);
				Run(caster, 109u, 7L, 0);
				LogAssert.AreEqual(4, counter.Presses, "presses without a number are each their own");
			}
			finally
			{
				AbilityPressOverrides.Unregister(counter);
			}
		}

		private static long Casting(Caster caster) => Get<AbilityActivation>(caster.Controller, "activation").AbilityId;

		/// <summary>
		/// The Cancel key, through every way of losing its inputs: the server ends the cast on the first that comes, and the ones
		/// after it leave alone what is cast by then.
		/// </summary>
		[Test]
		public void ARepeatedCancel_EndsTheCastOnce()
		{
			for (int lost = 0; lost < 63; ++lost)
			{
				Caster caster = MakeCaster();
				AbilityActivation cast = Get<AbilityActivation>(caster.Controller, "activation");
				int interrupts = 0;
				caster.Controller.OnInterrupt += () => interrupts++;
				AbilityPressOffer offer = default;
				bool cancelled = false;
				for (int i = 0; i < 8; ++i)
				{
					uint tick = 101u + (uint)i;
					CharacterReplicateData input = Input(tick, interrupts: i == 0);
					AbilityController.OfferPress(ref offer, 0, tick, ref input.QueuedAbilityID, ref input.ActivationFlags);
					if ((lost & (1 << i)) != 0)
					{
						continue;
					}
					if (cancelled)
					{
						// The decision alone: a whole step of a cast in progress needs a network clock, which this caster has not.
						var asked = new AbilityActivationReplicateData(input.ActivationFlags, input.QueuedAbilityID);
						bool ended = (bool)typeof(AbilityController).GetMethod("ProcessInterrupt", Any)
							.Invoke(caster.Controller, new object[] { asked, ReplicateState.Ticked | ReplicateState.Created });
						LogAssert.IsFalse(ended, $"lost {lost}: input {i} ends nothing");
					}
					else
					{
						caster.Controller.OnReplicate(ref input, ReplicateState.Ticked | ReplicateState.Created);
						LogAssert.AreEqual(AbilityActivation.None, Casting(caster), $"lost {lost}: ended by the first input that came");
						cancelled = true;
						// Something else is being cast from here on.
						AbilityActivation other = Get<AbilityActivation>(caster.Controller, "activation");
						LogAssert.AreEqual((byte)1, other.PressTaken, "the state says the cancel was taken");
						other.AbilityId = cast.AbilityId;
						other.RemainingTicks = cast.RemainingTicks;
						Set(caster.Controller, "activation", other);
					}
				}
				LogAssert.AreEqual(1, interrupts, $"lost {lost}: one cancel");
				LogAssert.AreEqual(cast.AbilityId, Casting(caster), $"lost {lost}: the next cast goes on");
			}
		}

		/// <summary>Cancel, then a press at once, and the server hears only the press: it ends the old cast and takes the press.</summary>
		[Test]
		public void APressThatReplacedAnUnheardCancel_EndsTheOldCast_AndIsActedOnOnce()
		{
			Caster caster = MakeCaster();
			caster.Controller.KnownAbilities[7L] = caster.Ability;
			var counter = new PressCounter { Of = caster.Body };
			AbilityPressOverrides.Register(counter);
			try
			{
				AbilityPressOffer offer = default;
				for (uint tick = 101u; tick < 110u; ++tick)
				{
					CharacterReplicateData input = Input(tick, interrupts: tick == 101u);
					if (tick == 102u)
					{
						input.QueuedAbilityID = 7L;
					}
					AbilityController.OfferPress(ref offer, tick == 101u ? (byte)0 : (byte)1, tick, ref input.QueuedAbilityID, ref input.ActivationFlags);
					if (tick < 104u)
					{
						continue;
					}
					caster.Controller.OnReplicate(ref input, ReplicateState.Ticked | ReplicateState.Created);
					LogAssert.AreEqual(AbilityActivation.None, Casting(caster), "the old cast has ended");
					LogAssert.AreEqual(1, counter.Presses, "and the press was acted on, once");
				}
			}
			finally
			{
				AbilityPressOverrides.Unregister(counter);
			}
		}

		/// <summary>What the server cancels for itself, or a brain does for its creature, has no number: each is its own.</summary>
		[Test]
		public void AnInterruptWithoutANumber_EndsEveryCast()
		{
			Caster caster = MakeCaster();
			AbilityActivation cast = Get<AbilityActivation>(caster.Controller, "activation");
			for (uint tick = 101u; tick < 104u; ++tick)
			{
				CharacterReplicateData input = Input(tick, interrupts: true);
				caster.Controller.OnReplicate(ref input, ReplicateState.Ticked | ReplicateState.Created);
				LogAssert.AreEqual(AbilityActivation.None, Casting(caster), $"tick {tick}");
				Set(caster.Controller, "activation", cast);
			}
		}

		[Test]
		public void AnInterrupt_IsTheWholeSteps()
		{
			Caster caster = MakeCaster();
			LogAssert.IsFalse(Step(caster, 101u, out _, interrupts: true), "an interrupt ends the cast: not a tick that only counts");
		}

		[Test]
		public void AProgressListener_IsToldByTheWholeStep()
		{
			Caster caster = MakeCaster();
			caster.Controller.OnUpdate += (name, remaining, total) => { };
			AbilityController.StepSplit = AbilityStepSplit.On;
			Plan(caster, 101u);
			LogAssert.IsFalse(Get<bool>(caster.Controller, "hasPlan"), "its ticks are not planned");
			LogAssert.IsFalse(Step(caster, 101u, out _), "and not only counted");
			AbilityController.StepSplit = AbilityStepSplit.Check;
			LogAssert.IsTrue(Step(caster, 101u, out _), "a check compares them: it runs the whole step as well");
		}

		/// <summary>Two scene copies planned at once, many times over, casting from one shared template.</summary>
		[Test]
		public void TwoCopiesPlannedAtOnce_EachGetTheirOwnPlans()
		{
			const int PerCopy = 40;
			AbilityTemplate shared = ScriptableObject.CreateInstance<AbilityTemplate>();
			created.Add(shared);
			List<AbilityStepRequest>[] copies = { new List<AbilityStepRequest>(), new List<AbilityStepRequest>() };
			List<uint>[] expected = { new List<uint>(), new List<uint>() };
			for (int copy = 0; copy < copies.Length; ++copy)
			{
				for (int i = 0; i < PerCopy; ++i)
				{
					uint remaining = (uint)(10 + copy * 1_000 + i);
					Caster caster = MakeCaster(7L, remaining);
					caster.Ability = new Ability(7L, shared);
					Set(caster.Controller, "castSettingsAbility", caster.Ability);
					Set(caster.Controller, "castSettingsVersion", caster.Ability.Version);
					CharacterReplicateData input = Input(101u);
					copies[copy].Add(new AbilityStepRequest(caster.Controller, in input));
					expected[copy].Add(remaining - 1u);
				}
			}

			Exception[] failures = new Exception[copies.Length];
			Thread[] threads = new Thread[copies.Length];
			for (int copy = 0; copy < threads.Length; ++copy)
			{
				int own = copy;
				threads[copy] = new Thread(() =>
				{
					try
					{
						for (int pass = 0; pass < 2_000; ++pass)
						{
							AbilityController.PlanSteps(copies[own]);
						}
					}
					catch (Exception e)
					{
						failures[own] = e;
					}
				});
			}
			foreach (Thread thread in threads)
			{
				thread.Start();
			}
			foreach (Thread thread in threads)
			{
				thread.Join();
			}

			for (int copy = 0; copy < copies.Length; ++copy)
			{
				LogAssert.IsNull(failures[copy], $"copy {copy} planned off the main thread without an engine call: {failures[copy]}");
				for (int i = 0; i < PerCopy; ++i)
				{
					AbilityController controller = copies[copy][i].Controller;
					LogAssert.IsTrue(Get<bool>(controller, "hasPlan") && Get<bool>(controller, "planCounts"), $"copy {copy}, player {i}: planned");
					LogAssert.AreEqual(expected[copy][i], Get<AbilityActivation>(controller, "planned").RemainingTicks, $"copy {copy}, player {i}: its own countdown");
				}
			}
		}

		[Test]
		public void ACastIsDescribedAsItsAbilityIsAuthored()
		{
			AbilityCastSettings plain = AbilityController.DescribeCast(MakeAbility(1L, t => t.Type = AbilityType.Magic), null, null, TickDelta);
			LogAssert.AreEqual(1L, plain.AbilityId, "the instance");
			LogAssert.IsFalse(plain.IsHeldThroughout || plain.IsStagedCharge || plain.IsChannelled || plain.IsCharged || plain.IsConsumable, "a plain cast is none of these");
			LogAssert.AreEqual(0u, plain.PulseTicks, "and has no pulses");
			LogAssert.AreEqual(CastFooting.Any, plain.Footing, "on any footing");

			AbilityCastSettings guard = AbilityController.DescribeCast(MakeAbility(2L, t => t.Type = AbilityType.Block), null, null, TickDelta);
			LogAssert.IsTrue(guard.IsHeldThroughout, "a guard is held");
			LogAssert.AreEqual(0u, guard.PulseTicks, "without pulses");

			AbilityCastSettings beam = AbilityController.DescribeCast(MakeAbility(3L, t => t.PulseSeconds = 0.25f), null, null, TickDelta);
			LogAssert.IsTrue(beam.IsHeldThroughout, "a beam is held");
			LogAssert.AreEqual(8u, beam.PulseTicks, "a quarter second at 30 a second is 7.5 ticks, rounded up");

			AbilityCastSettings staged = AbilityController.DescribeCast(MakeAbility(4L, t => t.ChargeStages = 3), null, null, TickDelta);
			LogAssert.IsTrue(staged.IsStagedCharge, "three stages");

			LogAssert.AreEqual(CastFooting.Ground, AbilityController.DescribeCast(MakeAbility(5L, t => t.Type = AbilityType.GroundedPhysical), null, null, TickDelta).Footing, "grounded, physical");
			LogAssert.AreEqual(CastFooting.Ground, AbilityController.DescribeCast(MakeAbility(6L, t => t.Type = AbilityType.GroundedMagic), null, null, TickDelta).Footing, "grounded, magic");
			LogAssert.AreEqual(CastFooting.Air, AbilityController.DescribeCast(MakeAbility(7L, t => t.Type = AbilityType.AerialPhysical), null, null, TickDelta).Footing, "aerial, physical");
			LogAssert.AreEqual(CastFooting.Air, AbilityController.DescribeCast(MakeAbility(8L, t => t.Type = AbilityType.AerialMagic), null, null, TickDelta).Footing, "aerial, magic");
		}

		[Test]
		public void AChannelAndAChargeAreKnownByTheirEffects()
		{
			AbilityOnTickEvent channelled = ScriptableObject.CreateInstance<AbilityOnTickEvent>();
			AbilityOnTickEvent charged = ScriptableObject.CreateInstance<AbilityOnTickEvent>();
			created.Add(channelled);
			created.Add(charged);
			channelled.name = "StepPlanChannelled";
			charged.name = "StepPlanCharged";
			channelled.AddToCache(channelled.name);
			charged.AddToCache(charged.name);
			try
			{
				Ability channel = MakeAbility(1L);
				Ability charge = MakeAbility(2L);
				charge.ActivationTime = 2f;
				// Put in directly: which effects an ability accepts is not the question here.
				channel.AbilityEvents[channelled.ID] = channelled;
				charge.AbilityEvents[charged.ID] = charged;

				AbilityCastSettings a = AbilityController.DescribeCast(channel, channelled, charged, TickDelta);
				LogAssert.IsTrue(a.IsChannelled && !a.IsCharged, "a channel");
				LogAssert.AreEqual(0u, a.MaximumHoldTicks, "with no hold at full charge");

				AbilityCastSettings b = AbilityController.DescribeCast(charge, channelled, charged, TickDelta);
				LogAssert.IsTrue(b.IsCharged && !b.IsChannelled, "a charge");
				LogAssert.AreEqual(AbilityController.ComputeMaxHoldTicks(2f, (float)TickDelta), b.MaximumHoldTicks, "held as long as the whole step allows");
			}
			finally
			{
				channelled.RemoveFromCache();
				charged.RemoveFromCache();
			}
		}

		#region Stand-ins
		/// <summary>A character that is spawned, with flags that can be set.</summary>
		private sealed class Body : ICharacter
		{
			public bool Spawned = true;
			public bool Teleporting;
			private readonly HashSet<CharacterFlags> raised = new HashSet<CharacterFlags>();

			public bool IsSpawned => Spawned;
			public bool IsTeleporting => Teleporting;
			public void EnableFlags(CharacterFlags flags) => raised.Add(flags);
			public void DisableFlags(CharacterFlags flags) => raised.Remove(flags);
			public bool IsFlagged(CharacterFlags flags) => raised.Contains(flags);

			public long ID { get; set; }
			public int Flags { get; set; }
			public string Name => "StepPlanBody";
			public Transform Transform => null;
			public GameObject GameObject => null;
			public Collider Collider { get; set; }
			public Connection Owner => null;
			public NetworkSystemObject NetworkObject => null;
			public NetworkSystem NetworkSystem => null;
			public HashSet<Connection> Observers => null;
			public Nameplate CharacterNameplate { get; set; }
			public Transform MeshRoot => null;
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex) { }
			public void InstantiateRaceModelFromIndex(RaceTemplate raceTemplate, int modelIndex, CharacterGender gender) { }
			public void RegisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public void UnregisterCharacterBehaviour(ICharacterBehaviour characterBehaviour) { }
			public bool TryGet<T>(out T control) where T : class, ICharacterBehaviour
			{
				control = null;
				return false;
			}
		}

		/// <summary>Alive until a test says otherwise.</summary>
		private sealed class Life : ICharacterDamageController
		{
			public bool Alive = true;
			public bool IsAlive => Alive;

			public int Damage(ICharacter attacker, int amount, DamageAttributeTemplate damageAttribute, bool ignoreAchievements = false, bool periodic = false) => 0;
			public int Heal(ICharacter healer, int amount, bool ignoreAchievements = false, bool periodic = false) => 0;
			public bool Immortal { get; set; }
			public CharacterResourceAttribute ResourceInstance => null;
			public List<Trigger> OnDamageTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnDamagedTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnHealTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnHealedTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnKillTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnKilledTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnResurrectTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnResurrectedTriggers { get; } = new List<Trigger>();
			public void Kill(ICharacter killer) { }
			public void CompleteHeal() { }
			public void Revive(ICharacter resurrector, int amount) { }
			public bool IsInCombat => false;
			public bool IsEngaged { get; set; }
			public uint LastCombatTick => 0u;
			public uint CombatDurationTicks => 0u;
			public void EnterCombat() { }
			public void RecordCombatContribution(ICharacter contributor, CombatContributionKind kind) { }
			public void PropagateCombatContribution(ICharacter supporter) { }
			public bool TryConsumeContributors(out List<long> contributors) { contributors = null; return false; }
			public bool HasCombatContributor(long characterID) => false;
			public void ClearCombatContributions() { }
			public ICharacter Character => null;
			public bool Initialized => true;
			public void InitializeOnce(ICharacter character) { }
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }
		}
		#endregion
	}
}
