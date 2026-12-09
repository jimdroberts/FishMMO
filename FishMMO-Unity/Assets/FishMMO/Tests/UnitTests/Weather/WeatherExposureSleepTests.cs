using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Weather;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// The exposure controller's sleep on the server's batched player step (<see cref="PlayerStateWake"/>) and the
	/// schedule that wakes it (<see cref="WeatherExposureWakeSchedule"/>): a sleeping controller is woken on exactly the
	/// server ticks its replicate samples on, which are the ticks it does not hand over
	/// (<see cref="WeatherExposureController.SkipsServerTick"/>), and by every change from outside.
	/// </summary>
	[TestFixture]
	public class WeatherExposureSleepTests
	{
		private readonly List<Object> created = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object item in created)
			{
				if (item != null)
				{
					Object.DestroyImmediate(item);
				}
			}
			created.Clear();
		}

		/// <summary>A controller bound to its own sleep handle, asleep.</summary>
		private WeatherExposureController SleepingController(string name, float sampleSeconds = 1f)
		{
			var host = new GameObject(name);
			created.Add(host);
			WeatherExposureController controller = host.AddComponent<WeatherExposureController>();
			controller.SampleSeconds = sampleSeconds;
			var wake = new PlayerStateWake(new uint[1], new byte[1], 0);
			controller.BindWake(wake);
			wake.SleepUntil(PlayerStateWake.NoDueTick);
			return controller;
		}

		[Test]
		public void TheScheduleWakesEachIntervalOnItsSampleTicks_AndOnNoOthers()
		{
			WeatherExposureController a = SleepingController("A");
			WeatherExposureController b = SleepingController("B");
			WeatherExposureController c = SleepingController("C");
			var schedule = new WeatherExposureWakeSchedule();
			schedule.Add(a, 30u);
			schedule.Add(b, 30u);
			schedule.Add(c, 15u);
			LogAssert.AreEqual(3, schedule.Count, "three listed");

			var controllers = new[] { a, b, c };
			uint[] intervals = { 30u, 30u, 15u };
			for (uint tick = 1_000u; tick < 1_000u + 120u; tick++)
			{
				for (int i = 0; i < controllers.Length; i++)
				{
					RebindAsleep(controllers[i]);
				}
				schedule.WakeDue(tick);
				for (int i = 0; i < controllers.Length; i++)
				{
					// Awake exactly on the ticks its replicate samples on: the ticks it does not hand over.
					bool sample = FishMMO.Core.WeatherExposureRules.IsSampleTick(
						FishMMO.Core.WeatherExposureRules.ServerWeatherTick(tick), intervals[i]);
					LogAssert.AreEqual(sample, !controllers[i].IsAsleepOnStage, $"tick {tick}, controller {i}");
				}
			}
		}

		[Test]
		public void TheScheduleAgreesWithTheHandOff()
		{
			WeatherExposureController controller = SleepingController("Agree", 1f);
			const double tickDelta = 1.0 / 30.0;
			uint interval = FishMMO.Core.WeatherExposureRules.SampleInterval(controller.SampleSeconds, tickDelta);
			var schedule = new WeatherExposureWakeSchedule();
			schedule.Add(controller, interval);
			for (uint tick = 3_000u; tick < 3_000u + 200u; tick++)
			{
				RebindAsleep(controller);
				schedule.WakeDue(tick);
				LogAssert.AreEqual(!controller.SkipsServerTick(tick, tickDelta), !controller.IsAsleepOnStage,
					$"tick {tick}: woken exactly when the step is not handed over");
			}
		}

		[Test]
		public void TheScheduleAgreesWithTheHandOff_ForEveryPhase()
		{
			const double tickDelta = 1.0 / 30.0;
			int[] keys = { 1, 2, 15, 29, 30, 77 };
			var controllers = new WeatherExposureController[keys.Length];
			var schedule = new WeatherExposureWakeSchedule();
			for (int i = 0; i < keys.Length; i++)
			{
				controllers[i] = SleepingController("Phase" + keys[i], 1f);
				controllers[i].SamplePhaseKey = keys[i];
				uint interval = FishMMO.Core.WeatherExposureRules.SampleInterval(1f, tickDelta);
				schedule.Add(controllers[i], interval, FishMMO.Core.WeatherExposureRules.SamplePhase(keys[i], interval));
			}
			for (uint tick = 4_000u; tick < 4_000u + 90u; tick++)
			{
				int woken = 0;
				for (int i = 0; i < controllers.Length; i++)
				{
					RebindAsleep(controllers[i]);
				}
				schedule.WakeDue(tick);
				for (int i = 0; i < controllers.Length; i++)
				{
					bool awake = !controllers[i].IsAsleepOnStage;
					LogAssert.AreEqual(!controllers[i].SkipsServerTick(tick, tickDelta), awake,
						$"tick {tick}, key {keys[i]}: woken exactly when its step is not handed over");
					woken += awake ? 1 : 0;
				}
				LogAssert.IsTrue(woken <= 1, $"tick {tick}: these ids all have different phases, so at most one is due");
			}
		}

		[Test]
		public void ANewPhase_MovesTheControllerToItsGroup()
		{
			WeatherExposureController a = SleepingController("A");
			var schedule = new WeatherExposureWakeSchedule();
			schedule.Add(a, 30u, 4u);
			LogAssert.AreEqual(4u, a.WakePhase, "listed under its phase");
			schedule.WakeDue(26u);
			LogAssert.IsFalse(a.IsAsleepOnStage, "woken on 26: 26 + 4 is a boundary");
			RebindAsleep(a);
			schedule.WakeDue(30u);
			LogAssert.IsTrue(a.IsAsleepOnStage, "not on the boundary itself");
			schedule.Remove(a);
			LogAssert.AreEqual(0u, a.WakePhase, "no phase once off the list");
			schedule.Add(a, 30u, 34u);
			LogAssert.AreEqual(4u, a.WakePhase, "a phase is taken within the interval");
			LogAssert.AreEqual(1, schedule.Count, "listed once");
		}

		[Test]
		public void LeavingTheSchedule_MovesTheLastMemberIntoThePlace()
		{
			WeatherExposureController a = SleepingController("A");
			WeatherExposureController b = SleepingController("B");
			WeatherExposureController c = SleepingController("C");
			var schedule = new WeatherExposureWakeSchedule();
			schedule.Add(a, 30u);
			schedule.Add(b, 30u);
			schedule.Add(c, 30u);
			LogAssert.AreEqual(0, a.WakeIndex, "a first");
			LogAssert.AreEqual(2, c.WakeIndex, "c last");

			schedule.Remove(a);
			LogAssert.AreEqual(-1, a.WakeIndex, "a is off the list");
			LogAssert.AreEqual(0u, a.WakeInterval, "under no interval");
			LogAssert.AreEqual(0, c.WakeIndex, "c took its place");
			LogAssert.AreEqual(1, b.WakeIndex, "b stayed");
			LogAssert.AreEqual(2, schedule.Count, "two left");

			schedule.Remove(a);
			LogAssert.AreEqual(2, schedule.Count, "removing one that is not listed does nothing");

			schedule.WakeDue(60u);
			LogAssert.IsTrue(a.IsAsleepOnStage, "a left: not woken");
			LogAssert.IsFalse(b.IsAsleepOnStage, "b woken");
			LogAssert.IsFalse(c.IsAsleepOnStage, "c woken");
		}

		[Test]
		public void AnIntervalOfZero_IsListedAsEveryTick()
		{
			WeatherExposureController a = SleepingController("A");
			var schedule = new WeatherExposureWakeSchedule();
			schedule.Add(a, 0u);
			LogAssert.AreEqual(1u, a.WakeInterval, "at least one");
			schedule.WakeDue(7u);
			LogAssert.IsFalse(a.IsAsleepOnStage, "woken on any tick");
		}

		[Test]
		public void AControllerWithNoStates_SleepsForGood()
		{
			WeatherExposureController controller = SleepingController("Empty");
			controller.WakeForSample();
			controller.States = new List<WeatherExposureTemplate>();
			LogAssert.IsTrue(controller.HandOffToStage(10u, false), "handed over");
			LogAssert.IsTrue(controller.IsAsleepOnStage, "and asleep without a schedule: its replicate never does anything");
			LogAssert.AreEqual(-1, controller.WakeIndex, "not listed anywhere");
		}

		[Test]
		public void AReconcile_WakesIt()
		{
			WeatherExposureController controller = SleepingController("Reconcile");
			controller.States = new List<WeatherExposureTemplate>();
			LogAssert.IsTrue(controller.IsAsleepOnStage, "asleep");
			controller.RestoreFromReconcile(new ExposureReconcileEntry[0], null);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a reconcile from outside the step wakes it");
		}

		[Test]
		public void AResetWakesIt_AndTakesItOffTheSchedule()
		{
			// Pinned in the source: a reset needs a spawned object.
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Weather/WeatherExposureController.cs")
				.Replace("\r\n", "\n");
			int start = source.IndexOf("public override void ResetState(bool asServer)", System.StringComparison.Ordinal);
			LogAssert.IsTrue(start >= 0, "ResetState is where it was");
			int end = source.IndexOf("\n\t\t}\n", start, System.StringComparison.Ordinal);
			string body = source.Substring(start, end - start);
			LogAssert.IsTrue(body.Contains("LeaveWakeSchedule();") && body.Contains("stageWake?.Wake();"), "a reset leaves the schedule and wakes it");

			int stop = source.IndexOf("public override void OnStopNetwork()", System.StringComparison.Ordinal);
			LogAssert.IsTrue(stop >= 0 && source.IndexOf("LeaveWakeSchedule();", stop, System.StringComparison.Ordinal) > stop,
				"and so does a stop");
		}

		/// <summary>Puts a controller back to sleep through a fresh handle over its own arrays.</summary>
		private static void RebindAsleep(WeatherExposureController controller)
		{
			var wake = new PlayerStateWake(new uint[1], new byte[1], 0);
			controller.BindWake(wake);
			wake.SleepUntil(PlayerStateWake.NoDueTick);
		}
	}
}
