using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An NPC stepped only when its attributes say a step is due (<see cref="IServerStepTimed"/>) regenerates exactly as one
	/// stepped every tick: the same value on every tick of a scripted minute of spending, healing and standing still.
	/// </summary>
	/// <remarks>
	/// Two real controllers with a real stamina resource, as <see cref="ResourceRegenerationTests"/> builds them. The
	/// reference runs <c>Regenerate</c> every tick. The scheduled one runs the server step's rules: it is stepped on its due
	/// tick, on its periodic look, and on any tick something changes its resources (the change wakes it); on a step it runs
	/// regeneration only when something is due, and after a gap it first moves past the pulses it slept through.
	/// </remarks>
	[TestFixture]
	public class NpcRegenerationScheduleTests
	{
		private const int TickRate = 30;
		private const int StaminaRegenPerWindow = 20;
		private const int LookPhase = 7;

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private CharacterAttributeTemplate staminaTemplate;
		private CharacterAttributeTemplate staminaRegenTemplate;

		[SetUp]
		public void SetUp()
		{
			staminaRegenTemplate = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
			staminaRegenTemplate.name = "NpcRegenScheduleStaminaRegeneration";
			staminaRegenTemplate.InitialValue = StaminaRegenPerWindow;
			staminaRegenTemplate.AddToCache(staminaRegenTemplate.name);

			staminaTemplate = ScriptableObject.CreateInstance<CharacterAttributeTemplate>();
			staminaTemplate.name = "NpcRegenScheduleStamina";
			staminaTemplate.InitialValue = 100;
			staminaTemplate.AddToCache(staminaTemplate.name);
		}

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject go in gameObjects)
			{
				if (go != null)
				{
					UnityEngine.Object.DestroyImmediate(go);
				}
			}
			gameObjects.Clear();
			foreach (CharacterAttributeTemplate template in new[] { staminaTemplate, staminaRegenTemplate })
			{
				if (template != null)
				{
					template.RemoveFromCache();
					UnityEngine.Object.DestroyImmediate(template);
				}
			}
		}

		/// <summary>What happens to the resource at the start of a tick, before the NPC's step: damage, a heal.</summary>
		private static readonly Dictionary<uint, float> Script = new Dictionary<uint, float>
		{
			{ 300u, -50f },
			{ 330u, -5f },
			{ 345u, -5f },
			{ 900u, -100f },
			{ 1210u, 30f },
			{ 1215u, -2f },
		};

		[Test]
		public void AMinuteOfScriptedSpendingAndRest_MatchesStepsEveryTick_OnEveryTick()
		{
			CharacterAttributeController reference = Arm("Reference", out CharacterResourceAttribute referenceStamina);
			CharacterAttributeController scheduled = Arm("Scheduled", out CharacterResourceAttribute scheduledStamina);

			uint next = 1u;
			uint lastRun = 0u;
			bool hasRun = false;
			int steps = 0;
			int regenerations = 0;
			const uint end = TickRate * 60u;
			for (uint tick = 1u; tick <= end; tick++)
			{
				bool woken = false;
				if (Script.TryGetValue(tick, out float change))
				{
					Change(referenceStamina, change);
					Change(scheduledStamina, change);
					woken = true; // the change wakes a sleeping NPC (CharacterAttributeController.WakeOnResourceChange)
				}

				reference.Regenerate(tick);

				if (woken || tick == next)
				{
					steps++;
					// The step's rule (CharacterPredictionController.SimulateOnServer): the controllers run only when due.
					if (scheduled.RegenerationTicksUntilDue(tick) == ServerStepDue.Now)
					{
						if (hasRun && tick - lastRun > 1u)
						{
							scheduled.OnServerStepResumed(tick);
						}
						scheduled.Regenerate(tick);
						lastRun = tick;
						hasRun = true;
						regenerations++;
					}
					uint due = scheduled.RegenerationTicksUntilDue(tick);
					uint look = ServerStepSchedule.TicksToLook(tick, LookPhase);
					next = tick + (due < look ? Math.Max(1u, due) : look);
				}

				LogAssert.AreEqual(referenceStamina.CurrentValue, scheduledStamina.CurrentValue, $"stamina at tick {tick}");
			}

			LogAssert.AreEqual(100f, scheduledStamina.CurrentValue, "back to full by the end of the minute");
			LogAssert.IsTrue(regenerations < end / 4, $"regeneration ran on {regenerations} of {end} ticks");
			LogAssert.IsTrue(steps < end / 4, $"stepped on {steps} of {end} ticks");
		}

		[Test]
		public void AFullResource_IsNeverDue_AndABelowFullOne_IsDueOnItsPulse()
		{
			CharacterAttributeController controller = Arm("Due", out CharacterResourceAttribute stamina);
			LogAssert.AreEqual(ServerStepDue.Now, controller.RegenerationTicksUntilDue(1u), "the first tick anchors the schedule");
			controller.Regenerate(1u);
			LogAssert.AreEqual(ServerStepDue.Never, controller.RegenerationTicksUntilDue(1u), "full: a pulse changes nothing");
			stamina.Consume(10f);
			LogAssert.AreEqual(ServerStepDue.Now, controller.RegenerationTicksUntilDue(2u), "a change is sampled on its tick");
			controller.Regenerate(2u);
			LogAssert.AreEqual((uint)TickRate - 1u, controller.RegenerationTicksUntilDue(2u), "then the next pulse, at 31");
		}

		[Test]
		public void AfterASleepAtFull_TheScheduleMovesOnByWholeBeats()
		{
			CharacterAttributeController controller = Arm("Beats", out _);
			controller.Regenerate(1u); // first pulse at 31, then 61, 91, ...
			controller.SkipSleptRegenerationPulses(100u);
			LogAssert.AreEqual(121u, NextRegenTick(controller), "the first beat at or after the tick, on the old cadence");
			controller.SkipSleptRegenerationPulses(151u);
			LogAssert.AreEqual(151u, NextRegenTick(controller), "a beat on the tick itself is kept, so it pulses there");
			controller.SkipSleptRegenerationPulses(140u);
			LogAssert.AreEqual(151u, NextRegenTick(controller), "never moved backwards");
		}

		[Test]
		public void AResourceChange_WakesTheBoundNpc_AndNotOnceUnbound()
		{
			CharacterAttributeController controller = Arm("Wake", out CharacterResourceAttribute stamina);
			var waker = new CountingWaker();
			controller.BindServerStep(waker);
			stamina.Consume(5f);
			LogAssert.AreEqual(1, waker.Wakes);
			controller.BindServerStep(null);
			stamina.Consume(5f);
			LogAssert.AreEqual(1, waker.Wakes);
		}

		[Test]
		public void TheDueQuery_AllocatesNothing()
		{
			CharacterAttributeController controller = Arm("Alloc", out CharacterResourceAttribute stamina);
			controller.Regenerate(1u);
			stamina.Consume(40f);
			controller.Regenerate(2u);
			controller.TicksUntilServerStepDue(2u);
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (uint tick = 3u; tick < 200u; tick++)
			{
				controller.TicksUntilServerStepDue(tick);
				controller.RegenerationTicksUntilDue(tick);
			}
			LogAssert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
		}

		private static void Change(CharacterResourceAttribute resource, float amount)
		{
			if (amount < 0f)
			{
				resource.Consume(-amount);
			}
			else
			{
				resource.Gain(amount);
			}
		}

		private static uint NextRegenTick(CharacterAttributeController controller)
		{
			return (uint)typeof(CharacterAttributeController)
				.GetField("nextRegenTick", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
		}

		private static void SetField(object target, string name, object value)
		{
			FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			LogAssert.IsNotNull(field, $"{target.GetType().Name} must declare '{name}'.");
			field.SetValue(target, value);
		}

		/// <summary>A real controller with a real stamina resource at full, pulsing once a second at <see cref="TickRate"/>.</summary>
		private CharacterAttributeController Arm(string name, out CharacterResourceAttribute stamina)
		{
			GameObject go = new GameObject("NpcRegenerationSchedule_" + name);
			gameObjects.Add(go);
			CharacterAttributeController controller = go.AddComponent<CharacterAttributeController>();

			// Loaded, so the resource clamps at its maximum as it does in the world.
			int flags = 0;
			flags.EnableBit(CharacterFlags.IsLoaded);
			typeof(CharacterAttributeController)
				.GetProperty("Character", BindingFlags.Instance | BindingFlags.Public)
				.SetValue(controller, new Harness.StubCharacter { Flags = flags });

			stamina = new CharacterResourceAttribute(controller, staminaTemplate.ID, initialValue: 100, currentValue: 100f, modifier: 0);
			CharacterAttribute regen = new CharacterAttribute(controller, staminaRegenTemplate.ID, StaminaRegenPerWindow, initialModifier: 0);
			controller.StaminaResourceTemplateID = staminaTemplate.ID;
			((Dictionary<int, CharacterResourceAttribute>)typeof(CharacterAttributeController)
				.GetField("resourceAttributes", BindingFlags.Instance | BindingFlags.NonPublic)
				.GetValue(controller))[staminaTemplate.ID] = stamina;
			SetField(controller, "cachedStaminaRegen", regen);
			SetField(controller, "regenTickInterval", (uint)TickRate);
			SetField(controller, "regenConsumptionLockoutTicks", (uint)TickRate);
			return controller;
		}

		private sealed class CountingWaker : IServerStepWaker
		{
			public int Wakes;
			public void WakeServerStep() => ++Wakes;
		}
	}
}
