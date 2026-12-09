using System;
using System.Diagnostics;
using System.IO;
using FishMMO.Server.Implementation;
using FishNet.Managing.Timing;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The per-phase tick timer every per-connection optimisation is measured against (stage 1 of the connection plan):
	/// FishNet's tick loop adds each phase's main-thread time to <see cref="TickPhaseClock"/>, and the scene server logs it
	/// once a minute and in the simulate report.
	/// </summary>
	[TestFixture]
	public class TickPhaseClockTests
	{
		private bool wasEnabled;

		[SetUp]
		public void SetUp() => wasEnabled = TickPhaseClock.Enabled;

		[TearDown]
		public void TearDown() => TickPhaseClock.Enabled = wasEnabled;

		[Test]
		public void WhileOff_NothingIsMeasured()
		{
			TickPhaseClock.Enabled = false;
			Assert.AreEqual(0, TickPhaseClock.Now().Wall, "off: no timestamp is read");
			TickPhaseClock.Snapshot before = TickPhaseClock.Capture();
			TickPhaseClock.AddPhase(TickPhaseClock.Phase.Tick, TickPhaseClock.Now());
			TickPhaseClock.AddSpot(TickPhaseClock.Spot.Frames, TickPhaseClock.Now());
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());
			Assert.AreEqual(0, window.TotalMilliseconds);
			Assert.AreEqual(0, window.SpotMilliseconds[(int)TickPhaseClock.Spot.Frames]);
		}

		[Test]
		public void WhileOn_PhasesAndSpotsAddUp_BetweenSnapshots()
		{
			TickPhaseClock.Enabled = true;
			TickPhaseClock.Snapshot before = TickPhaseClock.Capture();
			long ticks = Stopwatch.Frequency / 100; // 10 ms
			TickPhaseClock.AddPhase(TickPhaseClock.Phase.Read, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - ticks, 0));
			TickPhaseClock.AddSpot(TickPhaseClock.Spot.Observers, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - ticks, 0));
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());

			Assert.That(window.PhaseMilliseconds[(int)TickPhaseClock.Phase.Read], Is.InRange(10.0, 15.0));
			Assert.That(window.SpotMilliseconds[(int)TickPhaseClock.Spot.Observers], Is.InRange(10.0, 15.0));
			Assert.That(window.TotalMilliseconds, Is.InRange(10.0, 15.0), "spots are not added to the phase total");
			Assert.AreEqual(0, TickPhaseClock.Between(TickPhaseClock.Capture(), TickPhaseClock.Capture()).TotalMilliseconds,
				"a second reader's window starts where its own snapshot was taken");
		}

		/// <summary>
		/// The CPU clock counts what the thread ran, not time it slept or queued for a core: the wall clock alone tripled
		/// the apparent cost with bot clients on the same machine.
		/// </summary>
		[Test]
		public void TheCpuClock_CountsWork_NotSleep()
		{
			if (!TickPhaseClock.CpuClockAvailable)
			{
				Assert.Ignore("no thread CPU clock on this platform");
			}
			TickPhaseClock.Enabled = true;
			TickPhaseClock.Snapshot before = TickPhaseClock.Capture();
			TickPhaseClock.Stamp start = TickPhaseClock.Now();
			System.Threading.Thread.Sleep(30);
			var spin = Stopwatch.StartNew();
			double sink = 0;
			while (spin.ElapsedMilliseconds < 30)
			{
				sink += Math.Sqrt(sink + 1);
			}
			TickPhaseClock.AddPhase(TickPhaseClock.Phase.Tick, start);
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());

			double wall = window.PhaseMilliseconds[(int)TickPhaseClock.Phase.Tick];
			double cpu = window.PhaseCpuMilliseconds[(int)TickPhaseClock.Phase.Tick];
			Assert.That(wall, Is.GreaterThanOrEqualTo(55.0), "wall: the sleep and the spin");
			Assert.That(cpu, Is.InRange(20.0, 45.0), $"cpu: the spin only (sink {sink:0})");
		}

		[Test]
		public void TheReport_ShowsWallAndCpu_WhenTheCpuClockIsRead()
		{
			var phases = new double[TickPhaseClock.PhaseCount];
			var phasesCpu = new double[TickPhaseClock.PhaseCount];
			var spots = new double[TickPhaseClock.SpotCount];
			var spotsCpu = new double[TickPhaseClock.SpotCount];
			phases[(int)TickPhaseClock.Phase.PrePhysics] = 1800 * 6.8;
			phasesCpu[(int)TickPhaseClock.Phase.PrePhysics] = 1800 * 1.2;
			var window = new TickPhaseClock.Window(phases, spots, 1800, 3600, phasesCpu, spotsCpu);

			string line = ServerTickPhaseMeter.Describe(window, 60);
			StringAssert.Contains("ms per tick, wall/cpu", line);
			StringAssert.Contains("physics 6.80/1.20", line);
			StringAssert.Contains("20.4% of a core wall, 3.6% cpu", line);
		}

		[Test]
		public void TheReport_DividesByTicksAndFrames_AndGivesTheCoreShare()
		{
			var phases = new double[TickPhaseClock.PhaseCount];
			var spots = new double[TickPhaseClock.SpotCount];
			phases[(int)TickPhaseClock.Phase.Read] = 600;      // 1,800 ticks: 0.33 ms a tick
			phases[(int)TickPhaseClock.Phase.Tick] = 3600;     // 2.00 ms a tick
			spots[(int)TickPhaseClock.Spot.CharacterPrediction] = 1800; // 1.00 ms a tick
			phases[(int)TickPhaseClock.Phase.Update] = 1800;   // 3,600 frames: 0.50 ms a frame
			var window = new TickPhaseClock.Window(phases, spots, 1800, 3600);

			string line = ServerTickPhaseMeter.Describe(window, 60, 9.5);
			StringAssert.Contains("1800 ticks, 3600 frames in 60 s", line);
			StringAssert.Contains("read 0.33", line);
			StringAssert.Contains("tick 2.00 (characters 1.00, motor 0.00, after the motor 0.00)", line);
			StringAssert.Contains("(lag-comp 0.00, visibility pass 0.00, transforms 0.00, distance LOD 0.00)", line);
			StringAssert.Contains("update 0.50", line);
			StringAssert.Contains("main thread 10.0% of a core", line, "6,000 ms of 60 s");
			StringAssert.Contains("worst tick 9.5 ms", line);
			StringAssert.DoesNotContain("worst tick", ServerTickPhaseMeter.Describe(window, 60), "no worst tick when none is given (the simulate window)");
			StringAssert.Contains("no ticks", ServerTickPhaseMeter.Describe(new TickPhaseClock.Window(phases, spots, 0, 0), 60));
		}

		[Test]
		public void AFrameTheEngineFoundLong_IsHandedOver_Once()
		{
			double threshold = TickPhaseClock.SlowFrameMilliseconds;
			var seen = new System.Collections.Generic.List<double>();
			Action<TickPhaseClock.SlowFrame> handler = frame => seen.Add(frame.Milliseconds);
			TickPhaseClock.OnSlowFrame += handler;
			try
			{
				TickPhaseClock.Enabled = true;
				TickPhaseClock.SlowFrameMilliseconds = 40;
				long millisecond = Stopwatch.Frequency / 1000;
				long now = Stopwatch.GetTimestamp();
				TickPhaseClock.WatchFrame(now);
				TickPhaseClock.WatchFrame(now += 17 * millisecond, 17);
				seen.Clear();
				// 68 ms by the engine, half of it before the update: 34 ms from this update to the last, 34 to the next.
				TickPhaseClock.WatchFrame(now += 34 * millisecond, 17);
				TickPhaseClock.WatchFrame(now += 34 * millisecond, 68);
				CollectionAssert.AreEqual(new[] { 68.0 }, seen);
				// All of it before the update: long by the stamps first, by the engine one frame later.
				TickPhaseClock.WatchFrame(now += 17 * millisecond, 17);
				seen.Clear();
				TickPhaseClock.WatchFrame(now += 60 * millisecond, 17);
				TickPhaseClock.WatchFrame(now += 17 * millisecond, 60);
				Assert.AreEqual(1, seen.Count);
				Assert.AreEqual(60.0, seen[0], 0.1);
			}
			finally
			{
				TickPhaseClock.OnSlowFrame -= handler;
				TickPhaseClock.SlowFrameMilliseconds = threshold;
			}
		}

		[Test]
		public void ASlowFrame_IsHandedOver_WithWhatWasMeasuredInIt()
		{
			double threshold = TickPhaseClock.SlowFrameMilliseconds;
			TickPhaseClock.SlowFrame? seen = null;
			Action<TickPhaseClock.SlowFrame> handler = frame => seen = frame;
			TickPhaseClock.OnSlowFrame += handler;
			try
			{
				TickPhaseClock.Enabled = true;
				TickPhaseClock.SlowFrameMilliseconds = 40;
				long millisecond = Stopwatch.Frequency / 1000;
				long now = Stopwatch.GetTimestamp();
				// Before the frame: none of it may be counted in it.
				TickPhaseClock.AddPhase(TickPhaseClock.Phase.Tick, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - 500 * millisecond, 0));
				TickPhaseClock.WatchFrame(now);
				seen = null;
				TickPhaseClock.WatchFrame(now + 39 * millisecond);
				Assert.IsNull(seen, "39 ms is not slow");
				TickPhaseClock.AddPhase(TickPhaseClock.Phase.Read, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - 20 * millisecond, 0));
				TickPhaseClock.AddSpot(TickPhaseClock.Spot.SceneOpening, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - 10 * millisecond, 0));
				TickPhaseClock.WatchFrame(now + 100 * millisecond);

				Assert.IsNotNull(seen);
				Assert.AreEqual(61.0, seen.Value.Milliseconds, 0.1);
				Assert.That(seen.Value.Window.TotalMilliseconds, Is.InRange(20.0, 25.0), "only this frame's phases");
				string line = ServerTickPhaseMeter.DescribeSlowFrame(seen.Value);
				StringAssert.Contains("Slow frame: 61.0 ms", line);
				Assert.Less(line.IndexOf("everything else", StringComparison.Ordinal), line.IndexOf("Read 2", StringComparison.Ordinal), "the longest part first");
				StringAssert.Contains("opening a scene 1", line);
				StringAssert.DoesNotContain("Tick ", line, "parts under a millisecond are left out");
			}
			finally
			{
				TickPhaseClock.OnSlowFrame -= handler;
				TickPhaseClock.SlowFrameMilliseconds = threshold;
			}
		}

		[Test]
		public void EveryPhaseAndSpot_IsTimedWhereItRuns()
		{
			string timeManager = File.ReadAllText("Assets/Plugins/FishNet/Runtime/Managing/Timing/TimeManager.cs");
			foreach (TickPhaseClock.Phase phase in Enum.GetValues(typeof(TickPhaseClock.Phase)))
			{
				StringAssert.Contains($"TickPhaseClock.AddPhase(TickPhaseClock.Phase.{phase},", timeManager, $"{phase} is timed in the tick loop");
			}
			StringAssert.Contains("TickPhaseClock.BeginNetworkTick();", timeManager);
			StringAssert.Contains("TickPhaseClock.EndNetworkTick();", timeManager);

			AssertSpot("Assets/Plugins/FishNet/Runtime/Managing/Server/Object/ServerObjects.cs", TickPhaseClock.Spot.Observers);
			AssertSpot("Assets/Plugins/FishNet/Runtime/Generated/Component/NetworkTransform/NetworkTransformFrames.cs", TickPhaseClock.Spot.Frames);
			AssertSpot("Assets/FishMMO/Shared/Implementation/Entity/Prediction/LagCompensation/LagCompensationRegistry.cs", TickPhaseClock.Spot.LagCompensation);
			AssertSpot("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionController.cs", TickPhaseClock.Spot.CharacterPrediction);

			string sceneServer = File.ReadAllText("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			StringAssert.Contains("ServerTickPhaseMeter.TryStart(Server)", sceneServer, "the scene server turns the clock on and reports");
		}

		private static void AssertSpot(string path, TickPhaseClock.Spot spot)
		{
			StringAssert.Contains($"TickPhaseClock.Spot.{spot},", File.ReadAllText(path), $"{spot} is timed in {Path.GetFileName(path)}");
		}
	}
}
