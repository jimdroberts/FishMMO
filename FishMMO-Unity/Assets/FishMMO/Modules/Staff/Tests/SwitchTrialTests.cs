using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation;
using FishMMO.Server.Implementation.World.SceneServer;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>The server's named switches, and the comparison of two of their values within one load test.</summary>
	[TestFixture]
	public class SwitchTrialTests
	{
		private enum Way
		{
			Old,
			New,
		}

		private const string WayName = "SwitchTrialTests.Way";
		private const string FlagName = "SwitchTrialTests.Flag";

		[Test]
		public void ASwitch_TakesItsValuesByName_AndRefusesTheRest()
		{
			Way way = Way.Old;
			bool flag = false;
			ServerSwitches.Add(WayName, () => way, value => way = value, null);
			ServerSwitches.Add(FlagName, () => flag, value => flag = value, null);

			Assert.IsTrue(ServerSwitches.TrySet(WayName.ToLowerInvariant(), "new", out string problem), problem);
			Assert.AreEqual(Way.New, way);
			Assert.AreEqual("New", ServerSwitches.Get(WayName));
			Assert.IsFalse(ServerSwitches.TrySet(WayName, "1", out problem), "a number is not a value's name");
			Assert.IsFalse(ServerSwitches.TrySet(WayName, "sideways", out problem));
			StringAssert.Contains("Old, New", problem);
			Assert.AreEqual(Way.New, way, "a refused value changes nothing");

			Assert.IsTrue(ServerSwitches.TrySet(FlagName, "on", out _) && flag);
			Assert.IsTrue(ServerSwitches.TrySet(FlagName, ServerSwitches.Get(FlagName), out _) && flag, "what it reads as can be set again");
			Assert.IsTrue(ServerSwitches.TrySet(FlagName, "off", out _) && !flag);
			Assert.IsFalse(ServerSwitches.TrySet("SwitchTrialTests.Nothing", "on", out problem));
			Assert.IsNull(ServerSwitches.Get("SwitchTrialTests.Nothing"));
		}

		/// <summary>Runs a trial at 30 frames a second with a main thread whose load the clock and the values decide.</summary>
		private static SwitchTrial Run(double seconds, Func<double, bool, double> share, List<bool> turns = null)
		{
			bool second = false;
			double processor = 100.0;
			var trial = new SwitchTrial(on =>
			{
				second = on;
				turns?.Add(on);
			});
			for (double now = 0.0; now < seconds; now += 1.0 / 30.0)
			{
				trial.Update(now, () => processor);
				processor += share(now, second) / 100.0 / 30.0;
			}
			return trial;
		}

		[Test]
		public void TheTurns_AreFirstSecondSecondFirst()
		{
			var turns = new List<bool>();
			Run(41.0, (_, __) => 40.0, turns);
			CollectionAssert.AreEqual(new[] { false, true, true, false, false, true, true, false }, turns.GetRange(0, 8));
		}

		[Test]
		public void ASteadilyRisingLoad_WeighsOnBothAlike()
		{
			SwitchTrial trial = Run(121.0, (now, second) => 40.0 + now * 0.1 - (second ? 1.0 : 0.0));
			Assert.IsTrue(trial.TryResult(out double first, out double other, out double margin, out int pairs));
			Assert.AreEqual(12, pairs);
			Assert.AreEqual(-1.0, other - first, 0.05, "the load rose by twelve points over the run, the switch saved one");
			Assert.Less(margin, 1.0);
		}

		[Test]
		public void WhatTheOtherValuesLeaveBehind_IsNotCounted()
		{
			double changedAt = 0.0;
			bool last = false;
			SwitchTrial trial = Run(81.0, (now, second) =>
			{
				if (second != last)
				{
					last = second;
					changedAt = now;
				}
				return now - changedAt < 0.9 ? 95.0 : 40.0;
			});
			Assert.IsTrue(trial.TryResult(out double first, out double other, out _, out _));
			Assert.AreEqual(40.0, first, 0.2);
			Assert.AreEqual(40.0, other, 0.2);
		}

		[Test]
		public void ARunTooShort_SaysSo()
		{
			SwitchTrial trial = Run(12.0, (_, __) => 40.0);
			Assert.IsFalse(trial.TryResult(out _, out _, out _, out _));
			StringAssert.Contains("too short", trial.Describe("A", "B"));
		}

		[Test]
		public void WhatTheChecksFound_IsToldWithHowManyThereWere()
		{
			long compared = 0;
			ServerSwitches.AddCheck("ProbeCheck", () => compared, () => 2);
			StringAssert.Contains("ProbeCheck 2 of 0", ServerSwitches.DescribeChecks(), "a difference is told whatever was counted");
			ServerSwitches.AddCheck("ProbeCheck", () => compared, () => 0);
			StringAssert.DoesNotContain("ProbeCheck", ServerSwitches.DescribeChecks() ?? string.Empty, "nothing compared, nothing told");
			compared = 1234;
			StringAssert.Contains("ProbeCheck 0 of 1,234", ServerSwitches.DescribeChecks());
			compared = 0;
		}

		[Test]
		public void TheCommand_TakesSwitchesToCompare_InATimedRun()
		{
			Assert.IsTrue(StaffSystem.TryParseSimulationOptions("1000 120 connected combat copies:5 lean ab:AbilityStepSplit=Off/On ab:HoldReconciles=off/on".Split(' '),
				out _, out StaffSystem.SimulatedSettings settings, out string problem), problem);
			Assert.AreEqual(2, settings.Compared.Count);
			Assert.AreEqual("abilitystepsplit=off holdreconciles=off", settings.DescribeCompared(false));
			Assert.AreEqual("abilitystepsplit=on holdreconciles=on", settings.DescribeCompared(true));
			StringAssert.Contains("comparing", settings.Describe());
			foreach (string refused in new[] { "100 0 ab:X=a/b", "100 60 ab:X", "100 60 ab:X=a", "100 60 ab:=a/b", "100 60 ab:X=a/", "100 60 ab:X=/b" })
			{
				Assert.IsFalse(StaffSystem.TryParseSimulationOptions(refused.Split(' '), out _, out _, out problem), refused);
				Assert.IsFalse(string.IsNullOrEmpty(problem));
			}
		}
	}
}
