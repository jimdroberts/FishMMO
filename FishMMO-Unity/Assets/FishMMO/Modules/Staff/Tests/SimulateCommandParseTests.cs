using NUnit.Framework;
using FishMMO.Server.Implementation.World.SceneServer;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Activity = FishMMO.Server.Implementation.World.SceneServer.StaffSystem.SimulatedActivity;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <c>/admin simulate &lt;count&gt; [seconds] [walk|combat] [radius] [chat] [wake]</c>: after the count, up to two numbers (the
	/// run's seconds, 0 untimed, then the radius) and the mode words, in any order.
	/// </summary>
	[TestFixture]
	public class SimulateCommandParseTests
	{
		private static StaffSystem.SimulatedSettings Parse(string text, out int seconds)
		{
			string[] words = text.Split(' ');
			LogAssert.IsTrue(StaffSystem.TryParseSimulationOptions(words, out seconds, out StaffSystem.SimulatedSettings settings, out string problem),
				$"'{text}' parses ({problem})");
			return settings;
		}

		private static void AssertRefused(string text)
		{
			LogAssert.IsFalse(StaffSystem.TryParseSimulationOptions(text.Split(' '), out _, out _, out string problem), $"'{text}' is refused");
			LogAssert.IsFalse(string.IsNullOrEmpty(problem), $"and '{text}' says why");
		}

		[Test]
		public void CountAlone_IsAnUntimedWalkNearby()
		{
			StaffSystem.SimulatedSettings settings = Parse("50", out int seconds);
			LogAssert.AreEqual(0, seconds);
			LogAssert.AreEqual(Activity.Walk, settings.Activity);
			LogAssert.AreEqual(25f, settings.Radius);
			LogAssert.IsFalse(settings.Chat);
			LogAssert.IsFalse(settings.Wake, "A plain run measures the players alone: they wake no NPCs.");
		}

		[Test]
		public void Wake_IsItsOwnWord_InAnyOrder()
		{
			StaffSystem.SimulatedSettings settings = Parse("100 300 walk 300 wake", out int seconds);
			LogAssert.AreEqual(300, seconds);
			LogAssert.AreEqual(300f, settings.Radius);
			LogAssert.IsTrue(settings.Wake);
			LogAssert.IsTrue(settings.Describe().Contains("waking NPCs"));

			settings = Parse("100 WAKE combat chat", out seconds);
			LogAssert.IsTrue(settings.Wake);
			LogAssert.IsTrue(settings.Chat);
			LogAssert.AreEqual(Activity.Combat, settings.Activity);
		}

		[Test]
		public void Stepped_IsLinked_AndNeedsARunLength()
		{
			StaffSystem.SimulatedSettings settings = Parse("1500 30 stepped combat copies:6", out _);
			LogAssert.IsTrue(settings.Stepped);
			LogAssert.IsTrue(settings.Linked && settings.Connected, "the clients that take turns with the server are linked ones");
			LogAssert.IsTrue(settings.Describe().Contains("taking turns with the server"));
			LogAssert.IsFalse(Parse("1500 30 linked", out _).Stepped);
			LogAssert.IsFalse(StaffSystem.TryParseSimulationOptions("1500 stepped".Split(' '), out _, out _, out string problem));
			LogAssert.IsTrue(problem.Contains("stepped"));
		}

		[Test]
		public void At_SetsThePlace_AndSaysSo()
		{
			LogAssert.IsFalse(Parse("1000 120 combat", out _).At.HasValue, "Round whoever asked, unless told otherwise.");
			StaffSystem.SimulatedSettings settings = Parse("1000 120 at:1060.5/17/-824 combat", out _);
			LogAssert.AreEqual(new UnityEngine.Vector3(1060.5f, 17f, -824f), settings.At.Value);
			LogAssert.IsTrue(settings.Describe().Contains("within 25 m of 1060.5/17/-824"), settings.Describe());
			AssertRefused("1000 120 at:1060/17");
			AssertRefused("1000 120 at:here/17/0");
			AssertRefused("1000 120 at:nan/17/0");
			AssertRefused("1000 120 at:9999999/17/0");
		}

		[Test]
		public void Lean_LeavesOutTheRunsOwnCounting_AndSaysSo()
		{
			StaffSystem.SimulatedSettings settings = Parse("1000 120 LEAN combat", out _);
			LogAssert.IsTrue(settings.Lean);
			LogAssert.AreEqual(Activity.Combat, settings.Activity);
			LogAssert.IsTrue(settings.Describe().Contains("traffic not counted by type"), settings.Describe());
			settings = Parse("1000 120 combat", out _);
			LogAssert.IsFalse(settings.Lean, "A run counts its traffic unless told not to.");
			LogAssert.IsFalse(settings.Describe().Contains("not counted"), settings.Describe());
		}

		[Test]
		public void Copies_DealTheRunAcrossStackedCopiesOfTheScene()
		{
			LogAssert.AreEqual(1, Parse("200 120 connected", out _).Copies, "One scene unless asked.");
			StaffSystem.SimulatedSettings settings = Parse("2000 120 connected copies:10", out int seconds);
			LogAssert.AreEqual(120, seconds);
			LogAssert.IsTrue(settings.Connected);
			LogAssert.AreEqual(10, settings.Copies);
			LogAssert.IsTrue(settings.Describe().Contains(", dealt across 10 copies of the scene"), settings.Describe());
			LogAssert.IsFalse(Parse("2000 120 connected copies:1", out _).Describe().Contains("copies"), "One copy is the scene itself: nothing to say.");
			AssertRefused("2000 120 connected copies:0");
			AssertRefused("2000 120 connected copies:99");
			AssertRefused("2000 120 connected copies:many");
		}

		[Test]
		public void Linked_GivesEachConnectedPlayerAClient()
		{
			LogAssert.IsFalse(Parse("200 120 connected", out _).Linked, "No clients unless asked.");
			StaffSystem.SimulatedSettings settings = Parse("1000 60 linked combat copies:5", out _);
			LogAssert.IsTrue(settings.Linked);
			LogAssert.IsTrue(settings.Connected, "A client controls a connected player.");
			LogAssert.IsTrue(settings.Describe().Contains(", each with a client of its own"), settings.Describe());
		}

		[Test]
		public void ConnectedCombat_SaysThePlayersCast()
		{
			StaffSystem.SimulatedSettings settings = Parse("1000 120 connected combat copies:5", out _);
			LogAssert.IsTrue(settings.Connected);
			LogAssert.AreEqual(Activity.Combat, settings.Activity);
			LogAssert.IsTrue(settings.Describe().Contains("connected players, walking and casting at each other"), settings.Describe());
			string walking = Parse("1000 120 connected copies:5", out _).Describe();
			LogAssert.IsTrue(walking.Contains("connected players, walking"), walking);
			LogAssert.IsFalse(walking.Contains("casting"), "A walking run casts nothing.");
		}

		[Test]
		public void Connected_KeepsAtAndLean()
		{
			StaffSystem.SimulatedSettings settings = Parse("1000 120 connected copies:5 LEAN at:1060.5/17/-824 combat", out _);
			LogAssert.IsTrue(settings.Connected);
			LogAssert.IsTrue(settings.Lean);
			LogAssert.AreEqual(5, settings.Copies);
			LogAssert.AreEqual(new UnityEngine.Vector3(1060.5f, 17f, -824f), settings.At.Value);
			AssertRefused("1000 120 connected at:1060/17");
		}

		[Test]
		public void TheOldTimedForm_StillWorks()
		{
			Parse("50 120", out int seconds);
			LogAssert.AreEqual(120, seconds);
		}

		[Test]
		public void EverythingTogether_InAnyOrder()
		{
			StaffSystem.SimulatedSettings settings = Parse("100 120 combat 150 chat", out int seconds);
			LogAssert.AreEqual(120, seconds);
			LogAssert.AreEqual(Activity.Combat, settings.Activity);
			LogAssert.AreEqual(150f, settings.Radius);
			LogAssert.IsTrue(settings.Chat);

			settings = Parse("100 chat 0 FIGHT 300", out seconds);
			LogAssert.AreEqual(0, seconds, "0 is untimed, so a radius can follow without a run");
			LogAssert.AreEqual(Activity.Combat, settings.Activity);
			LogAssert.AreEqual(300f, settings.Radius);
		}

		[Test]
		public void OutOfRange_OrUnknown_IsRefused()
		{
			AssertRefused("50 5000");
			AssertRefused("50 -1");
			AssertRefused("50 60 2");
			AssertRefused("50 60 5000");
			AssertRefused("50 60 100 7");
			AssertRefused("50 dance");
		}

		[Test]
		public void CountZero_WithARunLength_IsAMeasureOnlyRun()
		{
			// The external bot clients' measurement: the report over the players, nothing spawned.
			Parse("0 600", out int seconds);
			LogAssert.AreEqual(600, seconds);
			LogAssert.IsNull(StaffSystem.CheckSimulateCount(0, seconds), "0 with a run length is accepted");
		}

		[Test]
		public void CountZero_Untimed_IsRefused_AndSaysWhy()
		{
			string problem = StaffSystem.CheckSimulateCount(0, 0);
			LogAssert.IsNotNull(problem, "0 spawns nothing, so without a run there is nothing to do");
			LogAssert.IsTrue(problem.Contains("/admin simulate 0 600"), "and the reply shows the measure-only form");
		}

		[Test]
		public void CountRule_SpawnCounts_AndNegatives()
		{
			LogAssert.IsNull(StaffSystem.CheckSimulateCount(50, 0), "an untimed spawn");
			LogAssert.IsNull(StaffSystem.CheckSimulateCount(50, 120), "a timed spawn");
			LogAssert.IsNotNull(StaffSystem.CheckSimulateCount(-1, 120), "a negative count");
		}

		/// <summary>
		/// Runs a batch's ramp frame by frame at <paramref name="framesPerSecond"/>, as the staff system's update does: the
		/// frame count until the last is in, the most any one frame spawned, and the seconds from the queue to the last spawn.
		/// </summary>
		private static (int Frames, int MostInAFrame, double LastAt, int Total) RunRamp(int count, double framesPerSecond)
		{
			int started = 0, frames = 0, most = 0;
			double lastAt = 0.0;
			for (int frame = 1; started < count && frame < 100000; ++frame)
			{
				double elapsed = frame / framesPerSecond;
				int due = StaffSystem.SimulatedSpawnRamp.SpawnsDue(count, started, elapsed);
				started += due;
				most = due > most ? due : most;
				frames = frame;
				lastAt = due > 0 ? elapsed : lastAt;
			}
			return (frames, most, lastAt, started);
		}

		[Test]
		public void SpawnRamp_AHundredAt60Hz_TakesAboutTwoSeconds_NeverMoreThanOneAFrame()
		{
			var ramp = RunRamp(100, 60.0);
			LogAssert.AreEqual(100, ramp.Total, "every one spawns, no more");
			LogAssert.AreEqual(1, ramp.MostInAFrame, "50 a second is under one a frame at the 60 Hz tick: no frame takes two");
			LogAssert.IsTrue(ramp.LastAt >= 1.9 && ramp.LastAt <= 2.1, $"the last is in after about 2 s ({ramp.LastAt:0.00} s)");
			LogAssert.IsTrue(System.Math.Abs(StaffSystem.SimulatedSpawnRamp.RampSeconds(100) - 1.98) < 1e-9, "and the reply's estimate says so");
		}

		[Test]
		public void SpawnRamp_IsARate_SoABiggerBatchTakesLonger_NotMorePerFrame()
		{
			var ramp = RunRamp(200, 60.0);
			LogAssert.AreEqual(200, ramp.Total);
			LogAssert.AreEqual(1, ramp.MostInAFrame, "the per-command maximum still spawns at most one a frame");
			LogAssert.IsTrue(ramp.LastAt >= 3.9 && ramp.LastAt <= 4.1, $"over about 4 s ({ramp.LastAt:0.00} s)");
			LogAssert.AreEqual(0.0, StaffSystem.SimulatedSpawnRamp.RampSeconds(1), "one spawns at once");
			LogAssert.AreEqual(0.0, StaffSystem.SimulatedSpawnRamp.RampSeconds(0), "a measure-only run has no ramp");
		}

		[Test]
		public void SpawnRamp_SlowFrames_CatchUpAtMostTheCapAFrame()
		{
			var ramp = RunRamp(100, 20.0);
			LogAssert.AreEqual(100, ramp.Total);
			LogAssert.IsTrue(ramp.MostInAFrame <= StaffSystem.SimulatedSpawnRamp.MaxSpawnsPerFrame,
				$"a 20 fps server spawns at most {StaffSystem.SimulatedSpawnRamp.MaxSpawnsPerFrame} a frame ({ramp.MostInAFrame})");
			LogAssert.AreEqual(StaffSystem.SimulatedSpawnRamp.MaxSpawnsPerFrame, StaffSystem.SimulatedSpawnRamp.SpawnsDue(100, 1, 1.0),
				"a 1 s hitch leaves 50 due, but the next frame takes only the cap");
		}

		[Test]
		public void SpawnRamp_FirstGoesAtOnce_AndNothingPastTheTotal()
		{
			LogAssert.AreEqual(1, StaffSystem.SimulatedSpawnRamp.SpawnsDue(100, 0, 0.0), "the first spawns the frame the batch is queued");
			LogAssert.AreEqual(1, StaffSystem.SimulatedSpawnRamp.SpawnsDue(100, 0, -1.0), "a clock read before the queue counts as 0");
			LogAssert.AreEqual(0, StaffSystem.SimulatedSpawnRamp.SpawnsDue(100, 1, 1.0 / 60.0), "the second waits its 20 ms");
			LogAssert.AreEqual(1, StaffSystem.SimulatedSpawnRamp.SpawnsDue(100, 1, 0.025), "and then goes");
			LogAssert.AreEqual(2, StaffSystem.SimulatedSpawnRamp.SpawnsDue(3, 0, 10.0), "long after, the cap still holds");
			LogAssert.AreEqual(1, StaffSystem.SimulatedSpawnRamp.SpawnsDue(3, 2, 10.0), "only the rest is due");
			LogAssert.AreEqual(0, StaffSystem.SimulatedSpawnRamp.SpawnsDue(3, 3, 10.0), "a finished batch spawns nothing");
			LogAssert.AreEqual(0, StaffSystem.SimulatedSpawnRamp.SpawnsDue(0, 0, 10.0), "a measure-only run spawns nothing");
		}

		[Test]
		public void TheLogLines_TheProfilingWatcherKeysOn_AreKept()
		{
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Staff/Server/StaffSystem.AdminCommands.Simulation.cs");
			LogAssert.IsTrue(source.Contains("s simulation run of {spawned}"), "the start line");
			LogAssert.IsTrue(source.Contains("$\"Simulation run by {run.AdminName}:"), "the summary");
		}
	}
}
