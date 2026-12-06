using System;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The observer resource push evaluated only when something moved, is held back, or is due, against the same push
	/// evaluated on every tick: the same sends, on the same ticks, with the same values.
	/// </summary>
	public class ObservedResourceQuietTests
	{
		private const uint Primary = 12u;
		private const uint PrimaryInCombat = 3u;
		private const uint Secondary = 30u;

		[Test]
		public void SkippingQuietTicks_SendsTheSameThingsOnTheSameTicks()
		{
			MethodInfo quietUntil = typeof(CharacterAttributeController).GetMethod("ObservedQuietUntil", BindingFlags.NonPublic | BindingFlags.Static);
			LogAssert.IsNotNull(quietUntil);

			var random = new Random(97);
			int sends = 0;
			int skipped = 0;
			for (int run = 0; run < 20; run++)
			{
				var everyTick = new ObservedResourcePushScheduler();
				var whenNeeded = new ObservedResourcePushScheduler();
				bool? combatEvery = null, combatNeeded = null;
				var state = new CharacterAttributeResourceState { Health = 80f, MaxHealth = 100, Mana = 50f, MaxMana = 50, Stamina = 60f, MaxStamina = 60 };
				bool moved = true, inCombat = false, hasQuiet = false;
				uint until = 0u;
				uint combatLeaves = 0u;
				uint tick = uint.MaxValue - 900u;
				for (int i = 0; i < 3000; i++, tick++)
				{
					int roll = random.Next(100);
					if (roll < 6)
					{
						state.Health = Math.Max(0f, Math.Min(state.MaxHealth, state.Health + random.Next(-30, 30) * 0.4f));
						moved = true;
					}
					else if (roll < 14)
					{
						state.Stamina = Math.Max(0f, Math.Min(state.MaxStamina, state.Stamina + random.Next(-8, 8) * 0.5f));
						moved = true;
					}
					else if (roll == 14)
					{
						state.MaxHealth = 90 + random.Next(20);
						moved = true;
					}
					// A fight lasts seconds: it is entered, and left only well after.
					if (!inCombat && random.Next(150) == 0)
					{
						inCombat = true;
						combatLeaves = tick + 150u;
					}
					else if (inCombat && (int)(tick - combatLeaves) >= 0)
					{
						inCombat = false;
					}

					ObservedResourcePushScheduler.Decision expected = Evaluate(ref everyTick, ref combatEvery, tick, state, inCombat);

					var actual = ObservedResourcePushScheduler.Decision.None;
					bool unmoved = !moved && whenNeeded.HasPushed && !whenNeeded.ChangeHeld;
					if (hasQuiet && unmoved && (int)(tick - until) < 0)
					{
						skipped++;
					}
					else
					{
						if (!unmoved || whenNeeded.ConfirmDue(tick))
						{
							moved = false;
							actual = Evaluate(ref whenNeeded, ref combatNeeded, tick, state, inCombat);
						}
						until = (uint)quietUntil.Invoke(null, new object[] { tick, 0u, false, whenNeeded.ConfirmPending, whenNeeded.ConfirmTick });
						hasQuiet = true;
					}

					LogAssert.AreEqual(expected, actual, $"run {run}, tick {tick}");
					if (expected != ObservedResourcePushScheduler.Decision.None)
					{
						sends++;
						LogAssert.AreEqual(everyTick.LastPushed.Health, whenNeeded.LastPushed.Health, "the same health");
						LogAssert.AreEqual(everyTick.LastPushed.Stamina, whenNeeded.LastPushed.Stamina, "the same stamina");
						LogAssert.AreEqual(everyTick.LastPushed.MaxHealth, whenNeeded.LastPushed.MaxHealth, "the same maximum");
					}
				}
			}
			LogAssert.IsTrue(sends > 500, $"Pushes were sent ({sends}), or this proves nothing.");
			LogAssert.IsTrue(skipped > 10000, $"Ticks were skipped ({skipped}), or this proves nothing.");
		}

		/// <summary>One evaluation as <c>MaybePushObservedResources</c> makes it.</summary>
		private static ObservedResourcePushScheduler.Decision Evaluate(ref ObservedResourcePushScheduler scheduler, ref bool? lastCombat, uint tick,
			in CharacterAttributeResourceState state, bool inCombat)
		{
			if (lastCombat.HasValue && inCombat && !lastCombat.Value)
			{
				scheduler.AllowImmediatePush(tick);
			}
			lastCombat = inCombat;
			return scheduler.Evaluate(tick, state, new ObservedResourcePushScheduler.Schedule(inCombat ? PrimaryInCombat : Primary, Secondary, 0u, false));
		}

		[Test]
		public void TheNextLook_IsTheFirstOfTheScanTheConfirmationAndThreeTicks()
		{
			MethodInfo method = typeof(CharacterAttributeController).GetMethod("ObservedQuietUntil", BindingFlags.NonPublic | BindingFlags.Static);
			uint Until(uint tick, uint scan, bool scans, bool confirm, uint confirmTick) =>
				(uint)method.Invoke(null, new object[] { tick, scan, scans, confirm, confirmTick });

			LogAssert.AreEqual(103u, Until(100u, 0u, false, false, 0u), "nothing pending: never put off further than a scan interval");
			LogAssert.AreEqual(101u, Until(100u, 101u, true, false, 0u), "the scan keeps its tick");
			LogAssert.AreEqual(102u, Until(100u, 103u, true, true, 102u), "a confirmation goes on its own tick");
			LogAssert.AreEqual(103u, Until(100u, 103u, true, true, 140u), "a later confirmation waits its turn");
			LogAssert.AreEqual(1u, Until(uint.MaxValue - 1u, 1u, true, false, 0u), "across the counter's wrap");
		}
	}
}
