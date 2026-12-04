using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using FishMMO.Shared;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The server's player schedule: one pre-tick and one tick subscription step every player in join order. A player that
	/// leaves mid-loop is never stepped again, one that joins mid-loop first steps next tick, and one player's fault does not
	/// stop the others.
	/// </summary>
	[TestFixture]
	public class PlayerTickScheduleTests
	{
		private sealed class Player : IPlayerStepped, IDeferredMotorStep
		{
			public readonly string Name;
			public readonly List<string> Log;
			public int PlayerScheduleIndex { get; set; } = PlayerTickSchedule.Unscheduled;
			public Action DuringTick;
			public bool Throw;
			public int PreTicks, Ticks;
			/// <summary>Holds its motor back when the schedule collects (as a player's movement does on the server).</summary>
			public bool HasMotor = true;
			public bool ThrowInMotor;
			/// <summary>Whether its motor may step on a worker (its collision is thread-safe).</summary>
			public bool ThreadSafe = true;
			public int Prepared, Steps;
			/// <summary>Whether its last step ran marked off the main thread, and on which thread.</summary>
			public bool SteppedOffMain;
			public int SteppedOnThread;
			private bool held, stepped;

			public bool MotorPending => held && !stepped;

			public bool PrepareParallel()
			{
				++Prepared;
				return ThreadSafe;
			}

			public void StepDeferredMotor()
			{
				stepped = true;
				System.Threading.Interlocked.Increment(ref Steps);
				SteppedOffMain = MotorStepBatch.OffMain;
				SteppedOnThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
				lock (Log)
				{
					Log.Add("motor " + Name);
				}
				if (ThrowInMotor)
				{
					throw new InvalidOperationException("test motor fault " + Name);
				}
			}

			public void FinishDeferredMotor()
			{
				if (!stepped)
				{
					StepDeferredMotor();
				}
				held = stepped = false;
				Log.Add("finish " + Name);
			}

			public void ScheduledTickFinish()
			{
				if (held)
				{
					FinishDeferredMotor();
				}
			}

			public Player(string name, List<string> log)
			{
				Name = name;
				Log = log;
			}

			public void ScheduledPreTick()
			{
				++PreTicks;
				Log.Add("pre " + Name);
			}

			public void ScheduledTick()
			{
				++Ticks;
				Log.Add(Name);
				if (HasMotor && MotorStepBatch.Collecting)
				{
					held = true;
					MotorStepBatch.Defer(this);
					MotorStepBatch.TakeRequest();
				}
				DuringTick?.Invoke();
				if (Throw)
				{
					throw new InvalidOperationException("test fault " + Name);
				}
			}
		}

		private List<string> log;
		private PlayerTickSchedule schedule;

		[SetUp]
		public void SetUp()
		{
			log = new List<string>();
			schedule = new PlayerTickSchedule();
			// The fault test's step logs an error on purpose (the schedule reports it and carries on).
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
		}

		[TearDown]
		public void TearDown()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
			MotorStepBatch.Mode = MotorStepMode.Inline;
			MotorStepBatch.Clear();
		}

		private Player Add(string name)
		{
			Player player = new Player(name, log);
			schedule.Add(player);
			return player;
		}

		private void RunTick()
		{
			schedule.PreTick();
			schedule.Tick();
		}

		[Test]
		public void PlayersStep_InJoinOrder_PreTickBeforeTick()
		{
			Add("a");
			Add("b");
			Add("c");
			RunTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre b", "pre c", "a", "b", "c" }, log);
			Assert.AreEqual(3, schedule.Count);
		}

		[Test]
		public void AddingTwice_StepsOnce()
		{
			Player a = Add("a");
			schedule.Add(a);
			RunTick();
			Assert.AreEqual(1, a.Ticks);
			Assert.AreEqual(1, schedule.Count);
		}

		[Test]
		public void Removing_KeepsTheOthersInOrder_AndIndicesTrue()
		{
			Player a = Add("a");
			Player b = Add("b");
			Player c = Add("c");
			schedule.Remove(a);
			Assert.AreEqual(PlayerTickSchedule.Unscheduled, a.PlayerScheduleIndex);
			Assert.AreEqual(0, b.PlayerScheduleIndex);
			Assert.AreEqual(1, c.PlayerScheduleIndex);
			Assert.AreSame(b, schedule[0]);
			Assert.AreSame(c, schedule[1]);
			RunTick();
			CollectionAssert.AreEqual(new[] { "pre b", "pre c", "b", "c" }, log);
		}

		[Test]
		public void RemovingOneNotInIt_ChangesNothing()
		{
			Player a = Add("a");
			Player stranger = new Player("x", log) { PlayerScheduleIndex = 0 };
			schedule.Remove(stranger);
			Assert.AreEqual(1, schedule.Count);
			Assert.AreEqual(0, a.PlayerScheduleIndex);
			schedule.Remove(null);
			Assert.AreEqual(1, schedule.Count);
		}

		/// <summary>A player that leaves while the loop runs (its tick despawns another, or itself) is not stepped after it.</summary>
		[Test]
		public void LeavingMidLoop_IsNotSteppedAgain_NoOneIsSkipped()
		{
			Player a = Add("a");
			Player b = Add("b");
			Player c = Add("c");
			Player d = Add("d");
			a.DuringTick = () => schedule.Remove(c);
			b.DuringTick = () => schedule.Remove(b);
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b", "d" }, log);
			Assert.AreEqual(2, schedule.Count);
			Assert.AreSame(a, schedule[0]);
			Assert.AreSame(d, schedule[1]);
			Assert.AreEqual(0, a.PlayerScheduleIndex);
			Assert.AreEqual(1, d.PlayerScheduleIndex);
			Assert.AreEqual(PlayerTickSchedule.Unscheduled, b.PlayerScheduleIndex);
			Assert.AreEqual(PlayerTickSchedule.Unscheduled, c.PlayerScheduleIndex);

			log.Clear();
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "d" }, log);
		}

		[Test]
		public void JoiningMidLoop_StepsFromTheNextTick()
		{
			Add("a");
			Player late = new Player("late", log);
			Player b = Add("b");
			b.DuringTick = () => schedule.Add(late);
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b" }, log);
			Assert.AreEqual(3, schedule.Count);

			log.Clear();
			b.DuringTick = null;
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b", "late" }, log);
		}

		/// <summary>Leave and rejoin in one loop: the slot left behind is cleared, the player steps once, from next tick.</summary>
		[Test]
		public void LeavingAndRejoiningMidLoop_StepsOnceNextTick()
		{
			Player a = Add("a");
			Player b = Add("b");
			a.DuringTick = () =>
			{
				schedule.Remove(b);
				schedule.Add(b);
			};
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a" }, log);
			Assert.AreEqual(2, schedule.Count);
			Assert.AreSame(b, schedule[1]);
			Assert.AreEqual(1, b.PlayerScheduleIndex);

			log.Clear();
			a.DuringTick = null;
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b" }, log);
		}

		[Test]
		public void OnePlayersFault_DoesNotStopTheOthers()
		{
			Add("a");
			Player b = Add("b");
			Add("c");
			b.Throw = true;
			long before = PlayerTickSchedule.Failures;
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b", "c" }, log);
			Assert.AreEqual(before + 1, PlayerTickSchedule.Failures);
			Assert.AreEqual(3, schedule.Count, "a fault does not remove the player");
		}

		[Test]
		public void GrowsPastItsFirstCapacity()
		{
			var players = new List<Player>();
			for (int i = 0; i < 600; ++i)
			{
				players.Add(Add("p" + i));
			}
			schedule.Tick();
			Assert.AreEqual(600, log.Count);
			Assert.AreEqual("p599", log[599]);
			for (int i = 0; i < 600; i += 2)
			{
				schedule.Remove(players[i]);
			}
			Assert.AreEqual(300, schedule.Count);
			for (int i = 0; i < 300; ++i)
			{
				Assert.AreEqual(i, players[i * 2 + 1].PlayerScheduleIndex);
			}
		}

		/// <summary>Batched: every tick up to its motor, then every motor in join order, then the rest of every tick.</summary>
		[Test]
		public void Batched_TicksThenMotorsThenFinishes()
		{
			MotorStepBatch.Mode = MotorStepMode.Batched;
			Add("a");
			Add("b");
			Add("c");
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b", "c", "motor a", "motor b", "motor c", "finish a", "finish b", "finish c" }, log);
			Assert.AreEqual(0, MotorStepBatch.Count, "the batch is cleared after the tick");
			Assert.IsFalse(MotorStepBatch.Collecting);
		}

		/// <summary>Inline (the default): nothing is held back; each tick is whole.</summary>
		[Test]
		public void Inline_HoldsNothingBack()
		{
			Add("a");
			Add("b");
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "b" }, log);
		}

		/// <summary>A motor finished early (a second input the same tick) is not stepped again by the batch.</summary>
		[Test]
		public void Batched_AMotorFinishedEarly_IsNotSteppedTwice()
		{
			MotorStepBatch.Mode = MotorStepMode.Batched;
			Player a = Add("a");
			Add("b");
			a.DuringTick = () => a.FinishDeferredMotor();
			schedule.Tick();
			CollectionAssert.AreEqual(new[] { "a", "motor a", "finish a", "b", "motor b", "finish b" }, log);
		}

		/// <summary>One player's motor fault costs the others nothing.</summary>
		[Test]
		public void Batched_AMotorFault_StaysItsOwn()
		{
			MotorStepBatch.Mode = MotorStepMode.Batched;
			Add("a").ThrowInMotor = true;
			Add("b");
			schedule.Tick();
			Assert.Contains("finish b", log);
			Assert.Contains("motor b", log);
		}

		/// <summary>
		/// Parallel: every held motor steps exactly once, marked off the main thread, before any player finishes; each is
		/// prepared on the main thread first. A motor whose collision is not thread-safe steps on the main thread, unmarked.
		/// </summary>
		[Test]
		public void Parallel_StepsEveryMotorOnce_OffTheMainThread()
		{
			MotorStepBatch.Mode = MotorStepMode.Parallel;
			var players = new List<Player>();
			for (int i = 0; i < 64; ++i)
			{
				players.Add(Add("p" + i));
			}
			Player main = players[17];
			main.ThreadSafe = false;
			players[30].ThrowInMotor = true;
			long parallelBefore = MotorStepBatch.ParallelSteps, mainBefore = MotorStepBatch.MainSteps;
			int mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;

			schedule.Tick();

			int firstFinish = log.FindIndex(l => l.StartsWith("finish ", StringComparison.Ordinal));
			int lastMotor = log.FindLastIndex(l => l.StartsWith("motor ", StringComparison.Ordinal));
			Assert.That(lastMotor, Is.LessThan(firstFinish), "every motor before any finish");
			foreach (Player player in players)
			{
				Assert.AreEqual(1, player.Steps, player.Name + " stepped once");
				Assert.AreEqual(1, player.Prepared, player.Name + " prepared once");
				Assert.AreEqual(1, player.Ticks, player.Name + " ticked once");
				Assert.AreEqual(player != main, player.SteppedOffMain, player.Name + " marked off the main thread");
			}
			Assert.AreEqual(mainThread, main.SteppedOnThread, "a motor that cannot leave the main thread steps on it");
			Assert.AreEqual(63, MotorStepBatch.ParallelSteps - parallelBefore);
			Assert.AreEqual(1, MotorStepBatch.MainSteps - mainBefore);
			Assert.IsFalse(MotorStepBatch.OffMain, "the main thread is not left marked");
			Assert.Contains("finish p31", log, "a fault stays its own");
			TestContext.WriteLine($"threads used: {new HashSet<int>(players.ConvertAll(p => p.SteppedOnThread)).Count}");
		}

		/// <summary>Parallel with a single held motor steps it in place, with no job.</summary>
		[Test]
		public void Parallel_OneMotor_StepsOnTheMainThread()
		{
			MotorStepBatch.Mode = MotorStepMode.Parallel;
			Player only = Add("only");
			schedule.Tick();
			Assert.AreEqual(1, only.Steps);
			Assert.IsFalse(only.SteppedOffMain);
			Assert.AreEqual(0, only.Prepared, "nothing to prepare for a step that stays put");
		}

		/// <summary>The setting's names, case ignored; anything else is inline.</summary>
		[Test]
		public void Mode_ParsesTheSetting()
		{
			Assert.AreEqual(MotorStepMode.Batched, MotorStepBatch.Parse("batched"));
			Assert.AreEqual(MotorStepMode.Parallel, MotorStepBatch.Parse("Parallel"));
			Assert.AreEqual(MotorStepMode.Inline, MotorStepBatch.Parse("sideways"));
			Assert.AreEqual(MotorStepMode.Inline, MotorStepBatch.Parse("7"));
		}

		/// <summary>The controller steps from the schedule on the server only; NPCs keep the NPC schedule, clients their own subscriptions.</summary>
		[Test]
		public void TheController_StepsFromTheScheduleOnTheServer()
		{
			string cpc = File.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionController.cs");
			StringAssert.Contains("IServerStepWaker, IPlayerStepped", cpc);
			int npc = cpc.IndexOf("stepSchedule.Add(this)", StringComparison.Ordinal);
			int player = cpc.IndexOf("playerSchedule = PlayerTickSchedule.For(base.TimeManager);", StringComparison.Ordinal);
			int client = cpc.IndexOf("base.TimeManager.OnTick += TimeManager_OnTick;", StringComparison.Ordinal);
			Assert.That(npc, Is.GreaterThan(0));
			Assert.That(player, Is.GreaterThan(npc), "an NPC takes the NPC schedule first");
			Assert.That(client, Is.GreaterThan(player), "a client keeps its own subscription");
			StringAssert.Contains("playerSchedule.Remove(this);", cpc);
		}
	}
}
