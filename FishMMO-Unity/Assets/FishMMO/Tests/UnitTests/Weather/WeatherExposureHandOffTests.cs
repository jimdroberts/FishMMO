using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Weather;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests.Weather
{
	/// <summary>
	/// The exposure controller hands the server's batched step over (and so is not called) on exactly the ticks its
	/// replicate would have done nothing on, and on no other.
	/// </summary>
	/// <remarks>
	/// The oracle is the controller's sampling line as it was written before the rules moved into Core, with the engine's
	/// own <see cref="Mathf"/>: a tick is skipped when the server's tick is not a multiple of that interval.
	/// </remarks>
	[TestFixture]
	public class WeatherExposureHandOffTests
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

		/// <summary>The sampling interval exactly as OnReplicate computed it before the move.</summary>
		private static uint OldInterval(float sampleSeconds, double tickDelta) =>
			(uint)Mathf.Max(1, Mathf.RoundToInt(sampleSeconds / Mathf.Max(1e-4f, (float)tickDelta)));

		private WeatherExposureController Controller(float sampleSeconds)
		{
			var host = new GameObject("ExposureHandOff");
			created.Add(host);
			WeatherExposureController controller = host.AddComponent<WeatherExposureController>();
			controller.SampleSeconds = sampleSeconds;
			return controller;
		}

		[Test]
		public void HandsOverExactlyTheTicksTheReplicateSkipped()
		{
			float[] settings = { 0.1f, 0.25f, 0.5f, 0.75f, 1f, 1.7f, 2.5f, 5f };
			double[] deltas = { 1.0 / 30.0, 1.0 / 60.0, 1.0 / 20.0, 1.0 / 64.0 };
			uint[] starts = { 0u, 1u, 1_250_000u, uint.MaxValue - 300u };
			foreach (float seconds in settings)
			{
				WeatherExposureController controller = Controller(seconds);
				foreach (double delta in deltas)
				{
					uint interval = OldInterval(seconds, delta);
					LogAssert.AreEqual(interval, FishMMO.Core.WeatherExposureRules.SampleInterval(seconds, delta),
						$"the interval for {seconds} s at {delta}");
					foreach (uint start in starts)
					{
						for (uint step = 0; step < 300u; step++)
						{
							uint tick = unchecked(start + step);
							// The server's weather tick is its own tick (WeatherExposureTick.Resolve's server branch).
							uint weatherTick = WeatherExposureTick.Resolve(true, tick, tick, WeatherExposureTick.Unset, WeatherExposureTick.Unset, 7u);
							bool skipped = weatherTick % interval != 0u;
							LogAssert.AreEqual(skipped, controller.SkipsServerTick(tick, delta),
								$"tick {tick} at {seconds} s and {delta}: handed over exactly when the replicate returned early");
						}
					}
				}
			}
		}

		[Test]
		public void OneTickASecondStillSteps()
		{
			WeatherExposureController controller = Controller(1f);
			int stepped = 0;
			for (uint tick = 3_000u; tick < 3_000u + 30u * 20u; tick++)
			{
				if (!controller.SkipsServerTick(tick, 1.0 / 30.0))
				{
					stepped++;
				}
			}
			LogAssert.AreEqual(20, stepped, "one step a second at thirty ticks a second, as before");
		}

		[Test]
		public void WithAPhase_HandsOverEveryTickButTheShiftedOne()
		{
			// The replicate samples where (weather tick + phase) is a multiple of the interval; the phase is the object id
			// over the interval, so two characters a few ids apart sample on different ticks of the same second.
			const double delta = 1.0 / 30.0;
			WeatherExposureController controller = Controller(1f);
			uint interval = FishMMO.Core.WeatherExposureRules.SampleInterval(1f, delta);
			int[] keys = { 0, 1, 7, 29, 30, 31, 1_000, 65_534 };
			foreach (int key in keys)
			{
				controller.SamplePhaseKey = key;
				uint phase = (uint)key % interval;
				int stepped = 0;
				for (uint tick = 9_000u; tick < 9_000u + interval * 4u; tick++)
				{
					bool skipped = (tick + phase) % interval != 0u;
					LogAssert.AreEqual(skipped, controller.SkipsServerTick(tick, delta), $"key {key}, tick {tick}");
					if (!skipped)
					{
						stepped++;
					}
				}
				LogAssert.AreEqual(4, stepped, $"key {key}: once per interval");
			}
		}

		[Test]
		public void PhasesSpreadAScene_OverTheInterval()
		{
			// Thirty ticks a second and ids 1 to 300: every tick of a second has ten characters sampling, not one tick 300.
			const uint interval = 30u;
			var perTick = new int[interval];
			for (int id = 1; id <= 300; id++)
			{
				uint phase = FishMMO.Core.WeatherExposureRules.SamplePhase(id, interval);
				for (uint tick = 600u; tick < 600u + interval; tick++)
				{
					if (FishMMO.Core.WeatherExposureRules.IsSampleTick(tick, interval, phase))
					{
						perTick[tick - 600u]++;
					}
				}
			}
			for (int t = 0; t < perTick.Length; t++)
			{
				LogAssert.AreEqual(10, perTick[t], $"tick {t} of the second");
			}
		}

		[Test]
		public void ThePhaseRule_WrapsWithTheTick_AndKeepsTheOldRuleAtPhaseZero()
		{
			for (uint interval = 1u; interval <= 60u; interval++)
			{
				foreach (uint tick in new[] { 0u, 1u, 29u, 30u, 1_250_000u, uint.MaxValue - 1u, uint.MaxValue })
				{
					LogAssert.AreEqual(tick % interval == 0u, FishMMO.Core.WeatherExposureRules.IsSampleTick(tick, interval, 0u),
						$"phase 0 is the old rule: tick {tick}, interval {interval}");
				}
				uint phase = FishMMO.Core.WeatherExposureRules.SamplePhase(12_345, interval);
				LogAssert.IsTrue(phase < interval, "the phase is inside the interval");
				int hits = 0;
				for (uint step = 0; step < interval; step++)
				{
					if (FishMMO.Core.WeatherExposureRules.IsSampleTick(5_000_000u + step, interval, phase))
					{
						hits++;
					}
				}
				LogAssert.AreEqual(1, hits, $"one sample in any run of {interval} ticks");
				// Across the tick's wrap (years in) the spacing is the old rule's: a remainder of 2^32 that is not a multiple
				// of the interval shortens one gap, never drops a sample, and is the same number on every peer.
				int wrapHits = 0;
				for (uint step = 0; step < interval; step++)
				{
					if (FishMMO.Core.WeatherExposureRules.IsSampleTick(unchecked(uint.MaxValue - 5u + step), interval, phase))
					{
						wrapHits++;
					}
				}
				LogAssert.IsTrue(wrapHits >= 1 && wrapHits <= 2, $"one or two samples in a run of {interval} across the wrap");
			}
			LogAssert.AreEqual(0u, FishMMO.Core.WeatherExposureRules.SamplePhase(-1, 30u), "an unspawned object has no phase");
			LogAssert.AreEqual(0u, FishMMO.Core.WeatherExposureRules.SamplePhase(45, 1u), "every tick has no phase");
		}

		[Test]
		public void AControllerWithNoStatesHandsEveryTickOver()
		{
			// OnReplicate returns before reading anything for a controller with no states, so there is never a step to keep.
			WeatherExposureController controller = Controller(1f);
			controller.States = new List<WeatherExposureTemplate>();
			for (uint tick = 0; tick < 90u; tick++)
			{
				LogAssert.IsTrue(controller.HandOffToStage(tick, true), $"tick {tick}");
			}
		}

		[Test]
		public void TheReplicatesEarlyReturnComesBeforeAnythingItChanges()
		{
			// The hand-over is exact only while a non-sample tick returns before the server's once-per-tick guard and the step.
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/Weather/WeatherExposureController.cs")
				.Replace("\r\n", "\n");
			int replicate = source.IndexOf("public void OnReplicate(", System.StringComparison.Ordinal);
			LogAssert.IsTrue(replicate >= 0, "OnReplicate is where it was");
			int skip = source.IndexOf("if (!FishMMO.Core.WeatherExposureRules.IsSampleTick(weatherTick, interval, phase))", replicate, System.StringComparison.Ordinal);
			int guard = source.IndexOf("lastServerStepTick = weatherTick;", replicate, System.StringComparison.Ordinal);
			int step = source.IndexOf("Step(weatherTick, seconds,", replicate, System.StringComparison.Ordinal);
			LogAssert.IsTrue(skip > replicate && guard > skip && step > guard,
				"a non-sample tick returns before the server guard and the step, so skipping the call changes nothing");
		}
	}
}
