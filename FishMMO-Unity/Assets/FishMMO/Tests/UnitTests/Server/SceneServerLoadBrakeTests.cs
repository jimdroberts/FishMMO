using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.WorldServer;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the scene server's overload brake: the load measure, the load as a third placement pressure, the brake's
	/// hysteresis, the admission it reports, and that none of it changes anything for a process under its thresholds.
	/// </summary>
	/// <remarks>
	/// The placement settings are static and shared, so every test starts from and returns to the defaults.
	/// </remarks>
	[TestFixture]
	public class SceneServerLoadBrakeTests
	{
		private const int MaxPerPulse = 3;
		private const double Pulse = 5.0;
		private const double TickRate = 20.0;
		private const double Smoothing = 10.0;

		[SetUp]
		public void SetUp()
		{
			SceneServerPlacementPolicy.ResetToDefaults();
		}

		[TearDown]
		public void TearDown()
		{
			SceneServerPlacementPolicy.ResetToDefaults();
		}

		/// <summary>A pulse-long window in which the main thread was busy for <paramref name="share"/> of it and every tick ran.</summary>
		private static void Feed(SceneServerLoadMeter meter, double share, double ticksShare = 1.0)
		{
			meter.AddWindow(Pulse, share * Pulse * 1000.0, (long)System.Math.Round(Pulse * TickRate * ticksShare), TickRate, Smoothing);
		}

		#region The measure

		[Test]
		public void Meter_FirstWindowSetsTheLoadOutright()
		{
			var meter = new SceneServerLoadMeter();
			Feed(meter, 0.83);
			LogAssert.AreEqual(0.83, System.Math.Round(meter.Load, 6),
				"the first reading is the load: a process must not spend its first minute reading lighter than it is");
			LogAssert.IsFalse(meter.Behind, "every tick ran");
		}

		[Test]
		public void Meter_ASustainedLoadIsReachedAndOneLongWindowIsNot()
		{
			var meter = new SceneServerLoadMeter();
			Feed(meter, 0.1);
			Feed(meter, 0.9);
			LogAssert.IsTrue(meter.Load > 0.1 && meter.Load < 0.6,
				$"one heavy window (a collection, a swap stall) moves the smoothed load part of the way, not all of it: {meter.Load:0.000}");
			for (int i = 0; i < 12; i++)
			{
				Feed(meter, 0.9);
			}
			LogAssert.IsTrue(meter.Load > 0.89, $"a minute of 90% is read as 90%: {meter.Load:0.000}");
		}

		[Test]
		public void Meter_GarbageWindowsAreIgnored()
		{
			var meter = new SceneServerLoadMeter();
			Feed(meter, 0.3);
			meter.AddWindow(0.0, 5000.0, 0, TickRate, Smoothing);
			meter.AddWindow(-1.0, 5000.0, 0, TickRate, Smoothing);
			meter.AddWindow(Pulse, double.NaN, 0, TickRate, Smoothing);
			meter.AddWindow(Pulse, -10.0, 0, TickRate, Smoothing);
			LogAssert.AreEqual(0.3, System.Math.Round(meter.Load, 6), "a reading of no length or a nonsense busy time must not move the load");
			LogAssert.AreEqual(1L, meter.Windows, "only the real window counted");
		}

		[Test]
		public void Meter_BehindOnlyWhenTheTicksStayShort()
		{
			var meter = new SceneServerLoadMeter();
			Feed(meter, 0.5, ticksShare: 0.99);
			LogAssert.IsFalse(meter.Behind, "a tick of rounding at a window's edge is not falling behind");

			Feed(meter, 0.5, ticksShare: 0.6);
			LogAssert.IsFalse(meter.Behind, "one short window is a stall, which recovers");

			Feed(meter, 0.5, ticksShare: 1.0);
			Feed(meter, 0.5, ticksShare: 0.6);
			LogAssert.IsFalse(meter.Behind, "a window on time in between starts the count again");

			Feed(meter, 0.5, ticksShare: 0.6);
			LogAssert.IsTrue(meter.Behind, "two pulses short of ticks in a row is the spiral");
			LogAssert.IsTrue(meter.LastDeficit > 0.39 && meter.LastDeficit < 0.41, $"40% of the due ticks missing: {meter.LastDeficit:0.000}");

			Feed(meter, 0.5, ticksShare: 1.0);
			LogAssert.IsFalse(meter.Behind, "back on time");
		}

		#endregion

		#region Placement: the third pressure

		[Test]
		public void UnderTheSoftLoad_PlacementIsExactlyAsTheCountsDecide()
		{
			float[] loads = { 0f, 0.3f, SceneServerPlacementPolicy.SoftLoad };
			foreach (float load in loads)
			{
				for (int scenes = 0; scenes <= SceneServerPlacementPolicy.HardCapScenes + 1; scenes++)
				{
					for (int characters = 0; characters <= SceneServerPlacementPolicy.HardCapCharacters + 50; characters += 25)
					{
						LogAssert.AreEqual(
							SceneServerPlacementPolicy.ResolveDequeueBudget(scenes, characters, MaxPerPulse),
							SceneServerPlacementPolicy.ResolveDequeueBudget(scenes, characters, load, false, MaxPerPulse),
							$"at load {load} with {scenes} scenes and {characters} characters the brake must change nothing");
					}
				}
			}
		}

		[Test]
		public void AtTheHardLoad_OrBraked_NothingIsClaimed()
		{
			LogAssert.AreEqual(0, SceneServerPlacementPolicy.ResolveDequeueBudget(0, 0, SceneServerPlacementPolicy.HardLoad, false, MaxPerPulse),
				"an idle-looking server (no scenes, no characters) whose main thread is at the hard load is full");
			LogAssert.AreEqual(0, SceneServerPlacementPolicy.ResolveDequeueBudget(0, 0, 0.1f, true, MaxPerPulse),
				"a braked server claims nothing until the brake releases, even with the load back down");
		}

		[Test]
		public void BetweenTheLoads_TapersButNeverToZero()
		{
			int previous = MaxPerPulse;
			for (float load = SceneServerPlacementPolicy.SoftLoad; load < SceneServerPlacementPolicy.HardLoad; load += 0.01f)
			{
				int budget = SceneServerPlacementPolicy.ResolveDequeueBudget(0, 0, load, false, MaxPerPulse);
				LogAssert.IsTrue(budget >= 1, $"at load {load:0.00} below the hard threshold the budget must not be 0 (it was {budget})");
				LogAssert.IsTrue(budget <= previous, $"the budget rose from {previous} to {budget} at load {load:0.00}");
				previous = budget;
			}
			LogAssert.IsTrue(previous < MaxPerPulse, "near the hard load the budget has tapered");
		}

		[Test]
		public void TheMostLoadedPressureDecides()
		{
			int countsOnly = SceneServerPlacementPolicy.ResolveDequeueBudget(10, 0, 0f, false, MaxPerPulse);
			LogAssert.IsTrue(countsOnly < MaxPerPulse, "ten scenes taper on their own");
			LogAssert.AreEqual(countsOnly, SceneServerPlacementPolicy.ResolveDequeueBudget(10, 0, 0.61f, false, MaxPerPulse),
				"a load just past soft must not loosen what the scene count already tightened");

			int loadOnly = SceneServerPlacementPolicy.ResolveDequeueBudget(0, 0, 0.79f, false, MaxPerPulse);
			LogAssert.IsTrue(loadOnly < MaxPerPulse, "a load near hard tapers a server whose counts look idle");
			LogAssert.AreEqual(loadOnly, SceneServerPlacementPolicy.ResolveDequeueBudget(5, 210, 0.79f, false, MaxPerPulse),
				"counts just past their soft caps must not loosen what the load already tightened");
		}

		[Test]
		public void TurnedOff_TheLoadIsIgnored()
		{
			SceneServerPlacementPolicy.ApplySetting("PlacementHardLoadPercent", 0);
			LogAssert.IsFalse(SceneServerPlacementPolicy.LoadBrakeEnabled, "0 turns it off");
			LogAssert.AreEqual(MaxPerPulse, SceneServerPlacementPolicy.ResolveDequeueBudget(0, 0, 1f, true, MaxPerPulse),
				"with the brake off neither the load nor a stale braked flag refuses work");
			LogAssert.AreEqual(0f, SceneServerPlacementPolicy.ResolveLoadPressure(1f));
		}

		[Test]
		public void ApplySetting_ReadsTheLoadKeys()
		{
			LogAssert.IsTrue(SceneServerPlacementPolicy.ApplySetting("PlacementSoftLoadPercent", 55));
			LogAssert.IsTrue(SceneServerPlacementPolicy.ApplySetting("PlacementHardLoadPercent", 85));
			LogAssert.IsTrue(SceneServerPlacementPolicy.ApplySetting("PlacementLoadReleaseSeconds", 45));
			LogAssert.IsTrue(SceneServerPlacementPolicy.ApplySetting("PlacementLoadSmoothingSeconds", 20));
			LogAssert.AreEqual(0.55f, SceneServerPlacementPolicy.SoftLoad, "percent of the tick budget, as a share");
			LogAssert.AreEqual(0.85f, SceneServerPlacementPolicy.HardLoad);
			LogAssert.AreEqual(45f, SceneServerPlacementPolicy.LoadReleaseSeconds);
			LogAssert.AreEqual(20f, SceneServerPlacementPolicy.LoadSmoothingSeconds);

			SceneServerPlacementPolicy.ApplySetting("PlacementHardLoadPercent", 250);
			SceneServerPlacementPolicy.ApplySetting("PlacementLoadSmoothingSeconds", 0);
			SceneServerPlacementPolicy.ApplySetting("PlacementLoadReleaseSeconds", -5);
			LogAssert.AreEqual(1f, SceneServerPlacementPolicy.HardLoad, "no more than the whole budget");
			LogAssert.AreEqual(1f, SceneServerPlacementPolicy.LoadSmoothingSeconds, "smoothing over no time would divide by zero");
			LogAssert.AreEqual(0f, SceneServerPlacementPolicy.LoadReleaseSeconds, "a negative wait is no wait");
		}

		[Test]
		public void TheDefaultsLeaveRoomBeforeTheMeasuredSpiral()
		{
			/* Measured: 2,400 fighting players ran the main thread at 83% and held 20 Hz; 2,800 spiralled. The hard
			 * threshold has to be under where a process stops keeping up, with the rest as room for the players already
			 * inside to start fighting after the brake is on. */
			LogAssert.IsTrue(SceneServerPlacementPolicy.HardLoad <= 0.83f, "braked no later than the load measured at 2,400 fighting");
			LogAssert.IsTrue(SceneServerPlacementPolicy.SoftLoad < SceneServerPlacementPolicy.HardLoad, "a gap between the thresholds is the hysteresis");
			LogAssert.IsTrue(SceneServerPlacementPolicy.LoadReleaseSeconds >= 2 * SceneServerPlacementPolicy.LoadSmoothingSeconds,
				"released only after the smoothed load has had time to settle under soft");
		}

		#endregion

		#region The brake

		[Test]
		public void Brake_EngagesAtTheHardLoad()
		{
			var brake = new SceneServerLoadBrake();
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(0, 0.79, false), "under hard: nothing");
			LogAssert.IsFalse(brake.Engaged);
			LogAssert.AreEqual(SceneServerLoadBrake.Change.Engaged, brake.Update(5, 0.8, false), "at hard: on, said once");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(10, 0.9, false), "still on: said once only");
			LogAssert.IsTrue(brake.Engaged && brake.AdmissionClosed, "a braked process reports no room");
		}

		[Test]
		public void Brake_EngagesWhenTheTicksFallBehindWhateverTheLoad()
		{
			var brake = new SceneServerLoadBrake();
			LogAssert.AreEqual(SceneServerLoadBrake.Change.Engaged, brake.Update(0, 0.2, true),
				"falling behind is the spiral itself, whatever the phases add up to");
		}

		[Test]
		public void Brake_DoesNotFlapNearTheThreshold()
		{
			var brake = new SceneServerLoadBrake();
			brake.Update(0, 0.85, false);
			double now = 0;
			for (int i = 0; i < 20; i++)
			{
				now += Pulse;
				// Wavering round the hard threshold, never under soft.
				brake.Update(now, i % 2 == 0 ? 0.78 : 0.82, false);
				LogAssert.IsTrue(brake.Engaged, $"between the thresholds it stays on ({now} s)");
			}
		}

		[Test]
		public void Brake_ReleasesOnlyAfterTheReleaseTimeUnderSoft()
		{
			float release = SceneServerPlacementPolicy.LoadReleaseSeconds;
			var brake = new SceneServerLoadBrake();
			brake.Update(0, 0.85, false);

			double now = 100;
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(now, 0.5, false), "the first calm reading starts the clock");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(now + release - 1, 0.5, false), "not yet");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(now + release - 0.5, 0.65, false), "a reading over soft...");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(now + release, 0.5, false), "...starts the calm over");
			LogAssert.IsTrue(brake.Engaged);
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(now + 2 * release - 1, 0.5, false), "still counting");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.Released, brake.Update(now + 2 * release, 0.5, false), "calm for the whole release time: off, said once");
			LogAssert.IsFalse(brake.Engaged || brake.AdmissionClosed, "open again");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(now + 2 * release + 5, 0.5, false));
		}

		[Test]
		public void Brake_StaysOnWhileTheTicksAreBehind()
		{
			var brake = new SceneServerLoadBrake();
			brake.Update(0, 0.1, true);
			for (int i = 1; i <= 20; i++)
			{
				brake.Update(i * Pulse, 0.1, true);
			}
			LogAssert.IsTrue(brake.Engaged, "a low reading with the ticks behind is not calm");
		}

		[Test]
		public void Brake_TurnedOff_ReleasesAndStaysOff()
		{
			var brake = new SceneServerLoadBrake();
			brake.Update(0, 0.95, false);
			SceneServerPlacementPolicy.HardLoad = 0f;
			LogAssert.AreEqual(SceneServerLoadBrake.Change.Released, brake.Update(5, 0.95, false), "turning it off cannot leave a server closed");
			LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(10, 1.0, true));
			LogAssert.IsFalse(brake.Engaged);
		}

		[Test]
		public void Brake_UnderTheThresholds_NeverEngages()
		{
			var brake = new SceneServerLoadBrake();
			var meter = new SceneServerLoadMeter();
			for (int i = 0; i < 100; i++)
			{
				Feed(meter, i % 7 == 0 ? 0.75 : 0.5);
				LogAssert.AreEqual(SceneServerLoadBrake.Change.None, brake.Update(i * Pulse, meter.Load, meter.Behind),
					$"a process under its thresholds is never braked (reading {i}, load {meter.Load:0.000})");
			}
		}

		[Test]
		public void MeterAndBrake_EngageOnASpiralAndReleaseAfterIt()
		{
			var brake = new SceneServerLoadBrake();
			var meter = new SceneServerLoadMeter();
			double now = 0;
			bool engaged = false;
			// A spiral: the main thread at 100%, ticks dropping.
			for (int i = 0; i < 4 && !engaged; i++)
			{
				Feed(meter, 1.0, ticksShare: 0.7);
				now += Pulse;
				engaged = brake.Update(now, meter.Load, meter.Behind) == SceneServerLoadBrake.Change.Engaged;
			}
			LogAssert.IsTrue(engaged, "a spiralling process brakes within a few pulses");

			bool released = false;
			int pulses = 0;
			while (!released && pulses < 100)
			{
				Feed(meter, 0.3);
				now += Pulse;
				pulses++;
				released = brake.Update(now, meter.Load, meter.Behind) == SceneServerLoadBrake.Change.Released;
			}
			LogAssert.IsTrue(released, "once the load is down for good the brake lets go");
			LogAssert.IsTrue(pulses * Pulse >= SceneServerPlacementPolicy.LoadReleaseSeconds,
				$"but not before the release time ({pulses * Pulse} s)");
		}

		#endregion

		#region Admission

		[Test]
		public void ClosedAdmission_IsNoRoom()
		{
			LogAssert.AreEqual(0, WorldSceneRoutingRules.ServerRoom(600, 10, true), "a braked server takes nobody new, however few it holds");
			LogAssert.AreEqual(0, WorldSceneRoutingRules.ServerRoom(600, 0, true));
			int room = WorldSceneRoutingRules.ServerRoom(600, 10, true);
			LogAssert.AreEqual(0, WorldSceneRoutingRules.AllotFromServer(50, ref room), "so its instances are allotted nobody: routed elsewhere");
		}

		[Test]
		public void OpenAdmission_IsTheRoomUnderTheCap()
		{
			for (int characters = -5; characters <= 700; characters += 35)
			{
				LogAssert.AreEqual(WorldSceneRoutingRules.ServerRoom(600, characters), WorldSceneRoutingRules.ServerRoom(600, characters, false),
					$"an open server's room is exactly what it was ({characters} characters)");
			}
		}

		[Test]
		public void TheWorldServerUsesTheReportedAdmission()
		{
			string world = ProjectFiles.ReadAllText("Assets/FishMMO/Server/Implementation/World/WorldServer/WorldScene/WorldSceneSystem.cs");
			StringAssert.Contains("runtimeData.SceneServerAdmissionClosed[serverData.ID] = SceneServerAdmissionColumn.IsClosed(serverData);", world,
				"read with the server's row, beside its count");
			StringAssert.Contains("WorldSceneRoutingRules.ServerRoom(playerCap, routedSeats.TakenOnServer(serverId, hosted), admissionClosed)", world, "and applied with the cap");

			string scene = ProjectFiles.ReadAllText("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			StringAssert.Contains("SceneServerAdmissionColumn.PulseAsync(sceneServerService, serverID, characterCount, loadBraked)", scene,
				"the scene server reports it with its heartbeat");
			StringAssert.Contains("pulseSnapshot.Count, characterCount, load, loadBraked, maxScenesPerPulse", scene,
				"and the load is the third placement pressure");
		}

		#endregion

		#region The load-test harness

		/// <summary>
		/// The load-test harness overloads a process on purpose to measure it, and must not be stopped by the brake. It
		/// places its players its own way: it opens its scene copies itself (NetworkScenes, not the scene queue)
		/// and joins its players straight into them (spawned there by the server, not routed by the world server). The brake only
		/// touches the queue claim and the reported admission, so neither path can see it.
		/// </summary>
		[Test]
		public void TheHarnessPlacesItsPlayersWithoutTheQueueOrRouting()
		{
			string[] harness =
			{
				"Assets/FishMMO/Modules/Staff/Server/StaffSystem.AdminCommands.Simulation.cs",
				"Assets/FishMMO/Modules/Staff/Server/StaffSystem.SimulationRequest.cs",
				"Assets/FishMMO/Modules/Staff/Server/StaffSystem.ConnectedSimulation.cs",
			};
			foreach (string path in harness)
			{
				string source = ProjectFiles.ReadAllText(path);
				foreach (string brakeOnly in new[] { "LoadBraked", "SceneServerLoadBrake", "SceneServerAdmissionColumn", "ResolveDequeueBudget", "DequeueAsync" })
				{
					LogAssert.IsFalse(source.Contains(brakeOnly), $"{path} must not go through {brakeOnly}: the harness places its players itself");
				}
			}
			StringAssert.Contains("NetworkScenes.OpenSceneAsync(networkManager, sceneName)", ProjectFiles.ReadAllText(harness[1]), "the harness opens its own copies");
			StringAssert.Contains("PersistentPool.Spawn(instance, client?.Connection, scene)", ProjectFiles.ReadAllText(harness[2]), "and spawns its players into them itself");
		}

		#endregion
	}
}
