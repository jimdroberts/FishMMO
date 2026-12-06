using System;
using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The NPC step schedule's two-pass tick (<see cref="IServerStepStaged"/>): every first half, the NPC-state stage once,
	/// every second half; napping decided from the same answer once each step is whole; members woken after the stage step
	/// whole in the same tick; nothing changes while no member can stop at the stage.
	/// </summary>
	[TestFixture]
	public class ServerStepScheduleStagedTests
	{
		/// <summary>A member that steps whole (the one-pass protocol only).</summary>
		private class Whole : IServerStepped
		{
			public readonly string Name;
			public readonly List<string> Log;
			public int ScheduleSlot { get; set; } = ServerStepSchedule.Unscheduled;
			public int AwakeIndex { get; set; }
			public int NapPhase { get; set; }
			/// <summary>The step's answer: ticks until it next needs one.</summary>
			public uint Due;
			public Action During;
			public int Naps;

			public Whole(string name, List<string> log)
			{
				Name = name;
				Log = log;
			}

			public void ServerPreTick()
			{
			}

			public uint ServerStep()
			{
				Log.Add(Name + ".whole");
				During?.Invoke();
				return Due;
			}

			public void OnNapped() => ++Naps;

			public void OnWoken()
			{
			}
		}

		/// <summary>A member that stops at the stage unless told its step ends in the first half.</summary>
		private sealed class Staged : Whole, IServerStepStaged
		{
			/// <summary>True: the first half ends the step (quiet, nothing staged).</summary>
			public bool EndsInFirstHalf;
			public Action DuringSecond;
			private bool pending;

			public Staged(string name, List<string> log) : base(name, log)
			{
			}

			public bool ServerStepToStage(out uint ticksUntilDue)
			{
				Log.Add(Name + ".first");
				During?.Invoke();
				if (EndsInFirstHalf)
				{
					ticksUntilDue = Due;
					return false;
				}
				pending = true;
				ticksUntilDue = 0;
				return true;
			}

			public uint ServerStepFromStage()
			{
				if (!pending)
				{
					Log.Add(Name + ".second(none)");
					return 0;
				}
				pending = false;
				Log.Add(Name + ".second");
				DuringSecond?.Invoke();
				return Due;
			}
		}

		private uint tick;
		private List<string> log;
		private int stageRuns;
		private ServerStepSchedule schedule;

		[SetUp]
		public void SetUp()
		{
			tick = 1000;
			log = new List<string>();
			stageRuns = 0;
			schedule = new ServerStepSchedule(() => tick, () =>
			{
				++stageRuns;
				log.Add("stage");
			});
		}

		private void RunTick()
		{
			schedule.PreTick();
			schedule.Tick();
			++tick;
		}

		[Test]
		public void FirstHalves_ThenTheStageOnce_ThenSecondHalves_InTheSameOrder()
		{
			var a = new Staged("a", log);
			var b = new Staged("b", log);
			var w = new Whole("w", log);
			schedule.Add(a);
			schedule.Add(w);
			schedule.Add(b);
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "w.whole", "b.first", "stage", "a.second", "b.second" }, log);
			Assert.AreEqual(1, stageRuns);
			Assert.AreEqual(3, schedule.AwakeCount);
		}

		[Test]
		public void WithNoStagedMember_TheTickIsOnePass_AndTheStageNeverRuns()
		{
			var w = new Whole("w", log);
			var v = new Whole("v", log);
			schedule.Add(w);
			schedule.Add(v);
			RunTick();
			CollectionAssert.AreEqual(new[] { "w.whole", "v.whole" }, log);
			Assert.AreEqual(0, stageRuns);

			// A staged member joins, then leaves: back to one pass.
			var s = new Staged("s", log);
			schedule.Add(s);
			schedule.Remove(s);
			log.Clear();
			RunTick();
			CollectionAssert.AreEqual(new[] { "w.whole", "v.whole" }, log);
			Assert.AreEqual(0, stageRuns);
		}

		[Test]
		public void WhenNoMemberStopsAtTheStage_ItDoesNotRun_AndTheFirstHalfsAnswerNaps()
		{
			var a = new Staged("a", log) { EndsInFirstHalf = true, Due = 10 };
			schedule.Add(a);
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first" }, log);
			Assert.AreEqual(0, stageRuns);
			Assert.AreEqual(1, a.Naps, "a quiet NPC naps from its first half, as from its whole step before");
			Assert.IsTrue(schedule.TryGetWakeTick(a, out uint wake));
			Assert.AreEqual(1010u, wake, "to its own due tick, the same as the one-pass tick gives it");
		}

		[Test]
		public void NappingIsDecided_AfterTheSecondHalf_FromItsAnswer()
		{
			var a = new Staged("a", log) { Due = 5, NapPhase = 0 };
			var b = new Staged("b", log) { Due = 0 };
			schedule.Add(a);
			schedule.Add(b);
			RunTick();
			Assert.AreEqual(1, a.Naps);
			Assert.AreEqual(0, b.Naps);
			Assert.AreEqual(1, schedule.AwakeCount);
			Assert.IsTrue(schedule.TryGetWakeTick(a, out uint wake));
			Assert.AreEqual(1005u, wake);

			// It sleeps through the ticks before its due tick, then steps again (both halves).
			log.Clear();
			for (int i = 0; i < 4; i++)
			{
				RunTick();
			}
			CollectionAssert.DoesNotContain(log, "a.first");
			log.Clear();
			RunTick();
			CollectionAssert.Contains(log, "a.first");
			CollectionAssert.Contains(log, "a.second");
		}

		[Test]
		public void AMemberRemovedBetweenItsHalves_GetsNoSecondHalf()
		{
			var a = new Staged("a", log);
			var b = new Staged("b", log);
			b.During = () => schedule.Remove(a);
			schedule.Add(a);
			schedule.Add(b);
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "b.first", "stage", "b.second" }, log);
			Assert.AreEqual(1, schedule.AwakeCount);
		}

		[Test]
		public void AMemberWokenAfterTheStage_StepsWhole_InTheSameTick()
		{
			var sleeper = new Staged("z", log) { EndsInFirstHalf = true, Due = ServerStepDue.Never, NapPhase = 17 };
			var waker = new Staged("a", log);
			// The sleeper last, so its nap moves nobody in the awake list.
			schedule.Add(waker);
			schedule.Add(sleeper);
			RunTick();
			Assert.AreEqual(1, sleeper.Naps);

			log.Clear();
			waker.DuringSecond = () => schedule.Wake(sleeper);
			sleeper.EndsInFirstHalf = false;
			sleeper.Due = 0;
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "stage", "a.second", "z.whole" }, log,
				"woken after the stage ran: its whole step, with nothing handed to a stage that is over");
			Assert.AreEqual(2, schedule.AwakeCount);

			log.Clear();
			waker.DuringSecond = null;
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "z.first", "stage", "a.second", "z.second" }, log, "awake from then on: both halves");
		}

		[Test]
		public void AMemberWokenBeforeTheStage_GetsItsFirstHalfInThatPass()
		{
			var sleeper = new Staged("z", log) { EndsInFirstHalf = true, Due = ServerStepDue.Never, NapPhase = 17 };
			var waker = new Staged("a", log);
			// The sleeper last, so its nap moves nobody in the awake list.
			schedule.Add(waker);
			schedule.Add(sleeper);
			RunTick();

			log.Clear();
			waker.During = () => schedule.Wake(sleeper);
			sleeper.EndsInFirstHalf = false;
			sleeper.Due = 0;
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "z.first", "stage", "a.second", "z.second" }, log);
		}

		[Test]
		public void AMemberAddedAfterTheStage_StepsWhole_InTheSameTick()
		{
			var a = new Staged("a", log);
			var late = new Staged("late", log);
			a.DuringSecond = () => schedule.Add(late);
			schedule.Add(a);
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "stage", "a.second", "late.whole" }, log);
		}

		[Test]
		public void AMemberRemovedAfterTheStage_BeforeItsWholeStep_IsNotStepped()
		{
			var sleeper = new Staged("z", log) { EndsInFirstHalf = true, Due = ServerStepDue.Never, NapPhase = 17 };
			var a = new Staged("a", log);
			var b = new Staged("b", log);
			schedule.Add(a);
			schedule.Add(b);
			schedule.Add(sleeper);
			RunTick();

			log.Clear();
			a.DuringSecond = () => schedule.Wake(sleeper);
			b.DuringSecond = () => schedule.Remove(sleeper);
			RunTick();
			CollectionAssert.AreEqual(new[] { "a.first", "b.first", "stage", "a.second", "b.second" }, log);
		}

		[Test]
		public void AStagedTick_KeepsTheOnePassTicksNaps_ForTheSameAnswers()
		{
			// The same members, the same answers, with and without the split: the same naps and wake ticks.
			uint[] dues = { 0, 1, 2, 7, 29, 30, 31, ServerStepDue.Never };
			var stagedSchedule = schedule;
			var oneLog = new List<string>();
			var oneSchedule = new ServerStepSchedule(() => tick);
			var staged = new List<Staged>();
			var whole = new List<Whole>();
			for (int i = 0; i < dues.Length; i++)
			{
				var s = new Staged("s" + i, log) { Due = dues[i], NapPhase = i * 3 };
				var w = new Whole("w" + i, oneLog) { Due = dues[i], NapPhase = i * 3 };
				staged.Add(s);
				whole.Add(w);
				stagedSchedule.Add(s);
				oneSchedule.Add(w);
			}
			for (int t = 0; t < 90; t++)
			{
				stagedSchedule.PreTick();
				stagedSchedule.Tick();
				oneSchedule.PreTick();
				oneSchedule.Tick();
				for (int i = 0; i < dues.Length; i++)
				{
					Assert.AreEqual(whole[i].Naps, staged[i].Naps, $"member {i} at tick {tick}");
					bool sleepsW = oneSchedule.TryGetWakeTick(whole[i], out uint wakeW);
					bool sleepsS = stagedSchedule.TryGetWakeTick(staged[i], out uint wakeS);
					Assert.AreEqual(sleepsW, sleepsS);
					Assert.AreEqual(wakeW, wakeS);
				}
				++tick;
			}
		}
	}
}
