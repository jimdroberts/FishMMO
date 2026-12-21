using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using FishMMO.Server.Implementation;
using FishMMO.Shared;
using Nucleus.Managers.NetworkLoop;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The per-phase tick timer every per-connection optimisation is measured against (stage 1 of the connection plan):
	/// the network loop's step callbacks add each step's main-thread time to <see cref="TickPhaseClock"/>, and the scene
	/// server logs it once a minute and in the simulate report.
	/// </summary>
	[TestFixture]
	public class TickPhaseClockTests
	{
		private static readonly MethodInfo StampStepMethod =
			typeof(TickPhaseClock).GetMethod("StampStep", BindingFlags.NonPublic | BindingFlags.Static);

		private bool wasEnabled;

		[SetUp]
		public void SetUp()
		{
			wasEnabled = TickPhaseClock.Enabled;
			// Off for one step clears whatever phase a previous test left open.
			TickPhaseClock.Enabled = false;
			StampStep(NetworkLoopSteps.LateVariableUpdate);
			TickPhaseClock.TakeWorstTickMilliseconds();
		}

		[TearDown]
		public void TearDown() => TickPhaseClock.Enabled = wasEnabled;

		/// <summary>What the loop callback does on <paramref name="step"/>: closes the open phase and opens the step's own.</summary>
		private static void StampStep(NetworkLoopSteps step)
		{
			Assert.IsNotNull(StampStepMethod, "TickPhaseClock must still stamp each loop step in StampStep");
			StampStepMethod.Invoke(null, new object[] { step });
		}

		/// <summary>Keeps the thread busy, so wall and CPU time both pass.</summary>
		private static void Spin(double milliseconds)
		{
			var spin = Stopwatch.StartNew();
			double sink = 0;
			while (spin.Elapsed.TotalMilliseconds < milliseconds)
			{
				sink += Math.Sqrt(sink + 1);
			}
		}

		[Test]
		public void WhileOff_NothingIsMeasured()
		{
			TickPhaseClock.Enabled = false;
			Assert.AreEqual(0, TickPhaseClock.Now().Wall, "off: no timestamp is read");
			TickPhaseClock.Snapshot before = TickPhaseClock.Capture();
			StampStep(NetworkLoopSteps.EarlyStateUpdate);
			Spin(5);
			StampStep(NetworkLoopSteps.LateVariableUpdate);
			TickPhaseClock.AddSpot(TickPhaseClock.Spot.LagCompensation, TickPhaseClock.Now());
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());
			Assert.AreEqual(0, window.TotalMilliseconds);
			Assert.AreEqual(0, window.SpotMilliseconds[(int)TickPhaseClock.Spot.LagCompensation]);
		}

		[Test]
		public void WhileOn_SpotsAddUp_BetweenSnapshots_AndAreNotPhases()
		{
			TickPhaseClock.Enabled = true;
			TickPhaseClock.Snapshot before = TickPhaseClock.Capture();
			long ticks = Stopwatch.Frequency / 100; // 10 ms
			TickPhaseClock.AddSpot(TickPhaseClock.Spot.ObserverPass, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - ticks, 0));
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());

			Assert.That(window.SpotMilliseconds[(int)TickPhaseClock.Spot.ObserverPass], Is.InRange(10.0, 15.0));
			Assert.AreEqual(0, window.TotalMilliseconds, "spots are not added to the phase total");
			Assert.AreEqual(0, TickPhaseClock.Between(TickPhaseClock.Capture(), TickPhaseClock.Capture()).TotalMilliseconds,
				"a second reader's window starts where its own snapshot was taken");
		}

		/// <summary>Each step's time lands in its own phase, and a tick and a frame are counted once each.</summary>
		[Test]
		public void TheLoopSteps_TimeTheirOwnPhase_AndCountTicksAndFrames()
		{
			TickPhaseClock.Enabled = true;
			TickPhaseClock.Snapshot before = TickPhaseClock.Capture();
			StampStep(NetworkLoopSteps.EarlyVariableUpdate);
			Spin(4);
			StampStep(NetworkLoopSteps.EarlyStateUpdate);
			Spin(8);
			StampStep(NetworkLoopSteps.EarlyFixedUpdate);
			Spin(12);
			StampStep(NetworkLoopSteps.TickAdvance);
			StampStep(NetworkLoopSteps.LateVariableUpdate);
			// Between frames: not loop time.
			Spin(10);
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());

			Assert.AreEqual(1, window.NetworkTicks, "one tick ended");
			Assert.AreEqual(1, window.Frames, "in one frame");
			Assert.That(window.PhaseMilliseconds[(int)TickPhaseClock.Phase.EarlyVariableUpdate], Is.InRange(4.0, 7.0));
			Assert.That(window.PhaseMilliseconds[(int)TickPhaseClock.Phase.EarlyStateUpdate], Is.InRange(8.0, 11.0));
			Assert.That(window.PhaseMilliseconds[(int)TickPhaseClock.Phase.EarlyFixedUpdate], Is.InRange(12.0, 15.0));
			Assert.That(window.TotalMilliseconds, Is.InRange(24.0, 30.0), "the time after the last step is not counted");
			Assert.That(TickPhaseClock.TakeWorstTickMilliseconds(), Is.InRange(20.0, 26.0), "the tick ran from its start to its advance");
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
			StampStep(NetworkLoopSteps.EarlyFixedUpdate);
			System.Threading.Thread.Sleep(30);
			Spin(30);
			StampStep(NetworkLoopSteps.LateVariableUpdate);
			TickPhaseClock.Window window = TickPhaseClock.Between(before, TickPhaseClock.Capture());

			double wall = window.PhaseMilliseconds[(int)TickPhaseClock.Phase.EarlyFixedUpdate];
			double cpu = window.PhaseCpuMilliseconds[(int)TickPhaseClock.Phase.EarlyFixedUpdate];
			Assert.That(wall, Is.GreaterThanOrEqualTo(55.0), "wall: the sleep and the spin");
			Assert.That(cpu, Is.InRange(20.0, 45.0), "cpu: the spin only");
		}

		[Test]
		public void TheReport_ShowsWallAndCpu_WhenTheCpuClockIsRead()
		{
			var phases = new double[TickPhaseClock.PhaseCount];
			var phasesCpu = new double[TickPhaseClock.PhaseCount];
			var spots = new double[TickPhaseClock.SpotCount];
			var spotsCpu = new double[TickPhaseClock.SpotCount];
			phases[(int)TickPhaseClock.Phase.LateFixedUpdate] = 1800 * 6.8;
			phasesCpu[(int)TickPhaseClock.Phase.LateFixedUpdate] = 1800 * 1.2;
			var window = new TickPhaseClock.Window(phases, spots, 1800, 3600, phasesCpu, spotsCpu);

			string line = ServerTickPhaseMeter.Describe(window, 60);
			StringAssert.Contains("ms per tick, wall/cpu", line);
			StringAssert.Contains("fixed 0.00/0.00 + 6.80/1.20", line);
			StringAssert.Contains("20.4% of a core wall, 3.6% cpu", line);
		}

		[Test]
		public void TheReport_DividesByTicksAndFrames_AndGivesTheCoreShare()
		{
			var phases = new double[TickPhaseClock.PhaseCount];
			var spots = new double[TickPhaseClock.SpotCount];
			phases[(int)TickPhaseClock.Phase.EarlyStateUpdate] = 600;  // 1,800 ticks: 0.33 ms a tick
			phases[(int)TickPhaseClock.Phase.EarlyFixedUpdate] = 3600; // 2.00 ms a tick
			spots[(int)TickPhaseClock.Spot.CharacterPrediction] = 1800; // 1.00 ms a tick
			phases[(int)TickPhaseClock.Phase.VariableUpdate] = 1800;   // 3,600 frames: 0.50 ms a frame
			var window = new TickPhaseClock.Window(phases, spots, 1800, 3600);

			string line = ServerTickPhaseMeter.Describe(window, 60, 9.5);
			StringAssert.Contains("1800 ticks, 3600 frames in 60 s", line);
			StringAssert.Contains("ms per tick: tick start 0.33", line);
			StringAssert.Contains("fixed 2.00 + 0.00", line);
			StringAssert.Contains("characters 1.00 (motor 0.00, after the motor 0.00)", line);
			StringAssert.Contains("(lag-comp 0.00, visibility pass 0.00)", line);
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
				// Before the frame: none of it may be counted in it.
				StampStep(NetworkLoopSteps.EarlyFixedUpdate);
				Spin(5);
				StampStep(NetworkLoopSteps.LateVariableUpdate);
				long now = Stopwatch.GetTimestamp();
				TickPhaseClock.WatchFrame(now);
				seen = null;
				TickPhaseClock.WatchFrame(now + 39 * millisecond);
				Assert.IsNull(seen, "39 ms is not slow");
				StampStep(NetworkLoopSteps.EarlyStateUpdate);
				Spin(20);
				StampStep(NetworkLoopSteps.LateVariableUpdate);
				TickPhaseClock.AddSpot(TickPhaseClock.Spot.SceneOpening, new TickPhaseClock.Stamp(Stopwatch.GetTimestamp() - 10 * millisecond, 0));
				TickPhaseClock.WatchFrame(now + 100 * millisecond);

				Assert.IsNotNull(seen);
				Assert.AreEqual(61.0, seen.Value.Milliseconds, 0.1);
				Assert.That(seen.Value.Window.TotalMilliseconds, Is.InRange(20.0, 25.0), "only this frame's phases");
				string line = ServerTickPhaseMeter.DescribeSlowFrame(seen.Value);
				StringAssert.Contains("Slow frame: 61.0 ms", line);
				Assert.Less(line.IndexOf("everything else", StringComparison.Ordinal), line.IndexOf("EarlyStateUpdate 2", StringComparison.Ordinal), "the longest part first");
				StringAssert.Contains("opening a scene 1", line);
				StringAssert.DoesNotContain("EarlyFixedUpdate", line, "time before the frame is not in it");
			}
			finally
			{
				TickPhaseClock.OnSlowFrame -= handler;
				TickPhaseClock.SlowFrameMilliseconds = threshold;
			}
		}

		[Test]
		public void EverySpot_IsTimedWhereItRuns()
		{
			AssertSpot("Assets/FishMMO/Shared/Implementation/Entity/Prediction/LagCompensation/LagCompensationRegistry.cs", TickPhaseClock.Spot.LagCompensation);
			AssertSpot("Assets/FishMMO/Shared/Implementation/Entity/Prediction/PlayerTickSchedule.cs", TickPhaseClock.Spot.CharacterPrediction);
			AssertSpot("Assets/FishMMO/Shared/Implementation/Entity/Prediction/PlayerTickSchedule.cs", TickPhaseClock.Spot.CharacterFinish);
			AssertSpot("Assets/FishMMO/Shared/Implementation/Entity/Prediction/ObserverStreaming/ObserverStreamingRegistry.cs", TickPhaseClock.Spot.ObserverPass);
			AssertSpot("Assets/FishMMO/Server/Implementation/ServerBehaviour.cs", TickPhaseClock.Spot.MainThreadQueue);
			AssertSpot("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs", TickPhaseClock.Spot.SceneOpening);

			string sceneServer = File.ReadAllText("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			StringAssert.Contains("ServerTickPhaseMeter.TryStart(Server)", sceneServer, "the scene server turns the clock on and reports");
			string meter = File.ReadAllText("Assets/FishMMO/Server/Implementation/ServerTickPhaseMeter.cs");
			StringAssert.Contains("TickPhaseClock.Register(", meter, "the meter hangs the clock on the server's network loop");
		}

		private static void AssertSpot(string path, TickPhaseClock.Spot spot)
		{
			StringAssert.Contains($"TickPhaseClock.Spot.{spot},", File.ReadAllText(path), $"{spot} is timed in {Path.GetFileName(path)}");
		}
	}
}
