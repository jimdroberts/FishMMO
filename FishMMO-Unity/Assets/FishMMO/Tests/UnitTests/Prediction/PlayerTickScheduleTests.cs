using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using FishMMO.Shared;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The server's player schedule: its walks (the pre-tick, and the batch's phases around every player's own step) take every
	/// player in join order. A player that leaves mid-walk is never stepped again, one that joins mid-walk first steps next
	/// tick, and one player's fault does not stop the others.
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
			/// <summary>Runs inside its pre-tick, while the schedule walks the players.</summary>
			public Action DuringPreTick;
			public bool ThrowInPreTick;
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

			public void ScheduledTickResume()
			{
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
				DuringPreTick?.Invoke();
				if (ThrowInPreTick)
				{
					throw new InvalidOperationException("test fault " + Name);
				}
			}

			/// <summary>
			/// The player's own step (the network loop's fixed update of its system, between the batch's opening and its phases):
			/// up to its motor, which it holds back when the motors are batched, as the prediction controller's replicate does.
			/// </summary>
			public void OwnStep()
			{
				bool collecting = MotorStepBatch.Mode != MotorStepMode.Inline;
				MotorStepBatch.Collecting = collecting;
				MotorStepBatch.DeferAllowed = collecting;
				try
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
				}
				finally
				{
					MotorStepBatch.Collecting = false;
					MotorStepBatch.DeferAllowed = false;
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
			Tick();
		}

		/// <summary>
		/// One tick's fixed update: the schedule opens the batch, every player takes its own step in join order (the network
		/// loop steps each player's system), then the schedule works the batch's phases.
		/// </summary>
		private void Tick()
		{
			schedule.BeginTick();
			for (int i = 0; i < schedule.Count; ++i)
			{
				((Player)schedule[i]).OwnStep();
			}
			schedule.FinishTick();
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

		/// <summary>A player that leaves while the walk runs (its pre-tick despawns another, or itself) is not stepped after it.</summary>
		[Test]
		public void LeavingMidLoop_IsNotSteppedAgain_NoOneIsSkipped()
		{
			Player a = Add("a");
			Player b = Add("b");
			Player c = Add("c");
			Player d = Add("d");
			a.DuringPreTick = () => schedule.Remove(c);
			b.DuringPreTick = () => schedule.Remove(b);
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre b", "pre d" }, log);
			Assert.AreEqual(2, schedule.Count);
			Assert.AreSame(a, schedule[0]);
			Assert.AreSame(d, schedule[1]);
			Assert.AreEqual(0, a.PlayerScheduleIndex);
			Assert.AreEqual(1, d.PlayerScheduleIndex);
			Assert.AreEqual(PlayerTickSchedule.Unscheduled, b.PlayerScheduleIndex);
			Assert.AreEqual(PlayerTickSchedule.Unscheduled, c.PlayerScheduleIndex);

			log.Clear();
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre d" }, log);
		}

		[Test]
		public void JoiningMidLoop_StepsFromTheNextTick()
		{
			Add("a");
			Player late = new Player("late", log);
			Player b = Add("b");
			b.DuringPreTick = () => schedule.Add(late);
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre b" }, log);
			Assert.AreEqual(3, schedule.Count);

			log.Clear();
			b.DuringPreTick = null;
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre b", "pre late" }, log);
		}

		/// <summary>Leave and rejoin in one walk: the slot left behind is cleared, the player steps once, from next tick.</summary>
		[Test]
		public void LeavingAndRejoiningMidLoop_StepsOnceNextTick()
		{
			Player a = Add("a");
			Player b = Add("b");
			a.DuringPreTick = () =>
			{
				schedule.Remove(b);
				schedule.Add(b);
			};
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a" }, log);
			Assert.AreEqual(2, schedule.Count);
			Assert.AreSame(b, schedule[1]);
			Assert.AreEqual(1, b.PlayerScheduleIndex);

			log.Clear();
			a.DuringPreTick = null;
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre b" }, log);
		}

		[Test]
		public void OnePlayersFault_DoesNotStopTheOthers()
		{
			Add("a");
			Player b = Add("b");
			Add("c");
			b.ThrowInPreTick = true;
			long before = PlayerTickSchedule.Failures;
			schedule.PreTick();
			CollectionAssert.AreEqual(new[] { "pre a", "pre b", "pre c" }, log);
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
			schedule.PreTick();
			Assert.AreEqual(600, log.Count);
			Assert.AreEqual("pre p599", log[599]);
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
			Tick();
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
			Tick();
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
			Tick();
			CollectionAssert.AreEqual(new[] { "a", "motor a", "finish a", "b", "motor b", "finish b" }, log);
		}

		/// <summary>One player's motor fault costs the others nothing.</summary>
		[Test]
		public void Batched_AMotorFault_StaysItsOwn()
		{
			MotorStepBatch.Mode = MotorStepMode.Batched;
			Add("a").ThrowInMotor = true;
			Add("b");
			Tick();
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

			Tick();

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

		/// <summary>
		/// Parallel: the main thread's work while the workers step (WhileStepping) runs once per pass, on the main thread,
		/// before any player finishes; one that throws still lets every motor step and every player finish.
		/// </summary>
		[Test]
		public void Parallel_RunsTheMainThreadWorkWhileStepping_OnceAndSafely()
		{
			MotorStepBatch.Mode = MotorStepMode.Parallel;
			var players = new List<Player>();
			for (int i = 0; i < 16; ++i)
			{
				players.Add(Add("p" + i));
			}
			int mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
			int calls = 0, calledOn = -1;
			bool offMainWhenCalled = true;
			System.Action previous = MotorStepBatch.WhileStepping;
			try
			{
				MotorStepBatch.WhileStepping = () =>
				{
					calls++;
					calledOn = System.Threading.Thread.CurrentThread.ManagedThreadId;
					offMainWhenCalled = MotorStepBatch.OffMain;
					lock (log)
					{
						log.Add("while stepping");
					}
				};
				Tick();
				Assert.AreEqual(1, calls, "once per pass");
				Assert.AreEqual(mainThread, calledOn, "on the main thread");
				Assert.IsFalse(offMainWhenCalled, "the main thread is not marked off it");
				Assert.That(log.IndexOf("while stepping"), Is.LessThan(log.FindIndex(l => l.StartsWith("finish ", StringComparison.Ordinal))),
					"before any player finishes");

				long faultsBefore = MotorStepBatch.WhileSteppingFaults;
				MotorStepBatch.WhileStepping = () => throw new InvalidOperationException("test while-stepping fault");
				// Logged as it happens; the pass goes on.
				UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception, new System.Text.RegularExpressions.Regex("test while-stepping fault"));
				Tick();
				Assert.AreEqual(1, MotorStepBatch.WhileSteppingFaults - faultsBefore, "the fault is counted");
				foreach (Player player in players)
				{
					Assert.AreEqual(2, player.Steps, player.Name + " stepped on both ticks");
					Assert.AreEqual(2, log.FindAll(l => l == "finish " + player.Name).Count, player.Name + " finished on both ticks");
				}
			}
			finally
			{
				MotorStepBatch.WhileStepping = previous;
			}
		}

		/// <summary>
		/// Parallel, the workers given the motors a few at a time while the rest are prepared: each is still prepared and stepped
		/// once, before any player finishes, and one that cannot leave the main thread steps there once the workers are done.
		/// </summary>
		[TestCase(1)]
		[TestCase(8)]
		[TestCase(50)]
		[TestCase(500)]
		public void Parallel_StartedInParts_StepsEveryMotorOnce(int every)
		{
			MotorStepBatch.Mode = MotorStepMode.Parallel;
			int everyWas = MotorStepBatch.StartEvery;
			Action whileWas = MotorStepBatch.WhileStepping;
			try
			{
				MotorStepBatch.StartEvery = every;
				int calls = 0;
				MotorStepBatch.WhileStepping = () => calls++;
				var players = new List<Player>();
				for (int i = 0; i < 100; ++i)
				{
					players.Add(Add("p" + i));
				}
				Player first = players[0], middle = players[60];
				first.ThreadSafe = middle.ThreadSafe = false;
				players[30].ThrowInMotor = true;
				int mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
				for (int tick = 1; tick <= 3; ++tick)
				{
					log.Clear();
					long parallelBefore = MotorStepBatch.ParallelSteps, mainBefore = MotorStepBatch.MainSteps;
					Tick();
					int firstFinish = log.FindIndex(l => l.StartsWith("finish ", StringComparison.Ordinal));
					int lastMotor = log.FindLastIndex(l => l.StartsWith("motor ", StringComparison.Ordinal));
					Assert.That(lastMotor, Is.LessThan(firstFinish), "every motor before any finish");
					foreach (Player player in players)
					{
						Assert.AreEqual(tick, player.Steps, player.Name + " stepped once a tick");
						Assert.AreEqual(tick, player.Prepared, player.Name + " prepared once a tick");
						Assert.AreEqual(player != first && player != middle, player.SteppedOffMain, player.Name + " marked off the main thread");
					}
					Assert.AreEqual(mainThread, first.SteppedOnThread);
					Assert.AreEqual(mainThread, middle.SteppedOnThread);
					Assert.AreEqual(98, MotorStepBatch.ParallelSteps - parallelBefore);
					Assert.AreEqual(2, MotorStepBatch.MainSteps - mainBefore);
					Assert.AreEqual(tick, calls, "the main thread's own work runs once a pass");
					if (every <= 8)
					{
						Assert.AreEqual(99, log.FindAll(l => l.StartsWith("motor ", StringComparison.Ordinal)).IndexOf("motor p60"),
							"one that must stay on the main thread waits for the workers already stepping");
					}
				}
			}
			finally
			{
				MotorStepBatch.StartEvery = everyWas;
				MotorStepBatch.WhileStepping = whileWas;
			}
		}

		/// <summary>Parallel with a single held motor steps it in place, with no job.</summary>
		[Test]
		public void Parallel_OneMotor_StepsOnTheMainThread()
		{
			MotorStepBatch.Mode = MotorStepMode.Parallel;
			Player only = Add("only");
			Tick();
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

		/// <summary>
		/// The scene server's defaults: motors on Unity Physics (as the client predicts) unless the cfg says PhysX, and stepped
		/// in parallel unless the cfg names another mode.
		/// </summary>
		[Test]
		public void SceneServer_DefaultsToUnityPhysics_AndParallelMotors()
		{
			Assert.IsTrue(FishMMO.Server.Implementation.World.SceneServer.SceneServerSystem.UsesUnityPhysicsMotorCollision(null));
			Assert.IsTrue(FishMMO.Server.Implementation.World.SceneServer.SceneServerSystem.UsesUnityPhysicsMotorCollision("UnityPhysics"));
			Assert.IsFalse(FishMMO.Server.Implementation.World.SceneServer.SceneServerSystem.UsesUnityPhysicsMotorCollision(" physx "));
			string sceneServer = File.ReadAllText("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			StringAssert.Contains("string.IsNullOrWhiteSpace(motorStepMode) ? MotorStepMode.Parallel : MotorStepBatch.Parse(motorStepMode)", sceneServer,
				"an unset MotorStepMode steps the motors in parallel");
		}

		/// <summary>The controller joins the players' schedule on the server only; NPCs keep the NPC schedule, clients none.</summary>
		[Test]
		public void TheController_StepsFromTheScheduleOnTheServer()
		{
			string cpc = File.ReadAllText("Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionController.cs");
			StringAssert.Contains("IServerStepWaker, IPlayerStepped", cpc);
			int npc = cpc.IndexOf("stepSchedule.Add(this)", StringComparison.Ordinal);
			int player = cpc.IndexOf("playerSchedule = PlayerTickSchedule.For(NetworkLoopManager);", StringComparison.Ordinal);
			int serverOnly = cpc.LastIndexOf("else if (IsServerStarted && NetworkLoopManager != null)", player, StringComparison.Ordinal);
			Assert.That(npc, Is.GreaterThan(0));
			Assert.That(player, Is.GreaterThan(npc), "an NPC takes the NPC schedule first");
			Assert.That(serverOnly, Is.GreaterThan(npc), "only a server's player joins the players' schedule");
			StringAssert.Contains("playerSchedule.Remove(this);", cpc);
		}
	}
}
