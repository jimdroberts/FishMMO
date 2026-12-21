using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The players grouped by scene copy: the schedule's walks (the pre-tick and the batch's phases), taken copy by copy, give
	/// each copy exactly the order a walk in join order gives it, whoever joins, leaves or changes copy meanwhile, and the
	/// per-copy passes run once over each copy's players between the player-state stage and the first player that acts.
	/// </summary>
	[TestFixture]
	public class PlayerCopyWalkTests
	{
		private sealed class Player : IPlayerStepped, IDeferredMotorStep
		{
			public string Name;
			public Scene Scene;
			public List<string> Log;
			/// <summary>What it does in a part of its tick, by the part's name.</summary>
			public readonly Dictionary<string, Action> During = new Dictionary<string, Action>();

			public int PlayerScheduleIndex { get; set; } = PlayerTickSchedule.Unscheduled;
			Scene IPlayerStepped.StepScene => Scene;

			private void Run(string part)
			{
				Log.Add(part + " " + Name);
				if (During.TryGetValue(part, out Action action))
				{
					action();
				}
			}

			public void ScheduledPreTick() => Run("pre");

			/// <summary>
			/// Its own step (the network loop's fixed update of its system, between the batch's opening and its phases), holding
			/// its motor back for the batch as the prediction controller's replicate does.
			/// </summary>
			public void OwnStep()
			{
				MotorStepBatch.Collecting = MotorStepBatch.Mode != MotorStepMode.Inline;
				try
				{
					Run("tick");
					if (MotorStepBatch.Collecting)
					{
						MotorStepBatch.Defer(this);
						MotorStepBatch.TakeRequest();
					}
				}
				finally
				{
					MotorStepBatch.Collecting = false;
				}
			}

			public void ScheduledTickFinish() => Run("finish");
			public void ScheduledTickResume() => Run("resume");

			public bool MotorPending => false;
			public bool PrepareParallel() => false;
			public void StepDeferredMotor() { }
			public void FinishDeferredMotor() { }
		}

		private sealed class Pass : IPlayerCopyPass
		{
			public int Order { get; set; }
			public Func<List<PlayerCopy>, bool> OnBegin = _ => true;
			public Action<PlayerCopy> OnStep = _ => { };
			public bool Begin(List<PlayerCopy> copies) => OnBegin(copies);
			public void StepCopy(PlayerCopy players) => OnStep(players);
		}

		private readonly List<Scene> scenes = new List<Scene>();

		[SetUp]
		public void SetUp()
		{
			PlayerCopyPasses.Clear();
			MotorStepBatch.Mode = MotorStepMode.Batched;
			for (int i = 0; i < 3; i++)
			{
				Scene scene = EditorSceneManager.NewPreviewScene();
				scenes.Add(scene);
				SceneCopy.For(scene);
			}
		}

		[TearDown]
		public void TearDown()
		{
			PlayerCopyPasses.Clear();
			PlayerWalk.Order = PlayerWalkOrder.Joined;
			MotorStepBatch.Mode = MotorStepMode.Inline;
			MotorStepBatch.Clear();
			foreach (Scene scene in scenes)
			{
				SceneCopy.Forget(scene);
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
		}

		private static Player Add(PlayerTickSchedule schedule, List<string> log, string name, Scene scene)
		{
			var player = new Player { Name = name, Scene = scene, Log = log };
			schedule.Add(player);
			return player;
		}

		/// <summary>
		/// One tick's fixed update: the schedule opens the batch, every player takes its own step in join order (the network
		/// loop steps each player's system), then the schedule works the batch's phases.
		/// </summary>
		private static void Tick(PlayerTickSchedule schedule)
		{
			schedule.BeginTick();
			for (int i = 0; i < schedule.Count; ++i)
			{
				((Player)schedule[i]).OwnStep();
			}
			schedule.FinishTick();
		}

		/// <summary>The lines about the players whose name starts with a copy's letter, in order.</summary>
		private static List<string> Of(List<string> log, char copy) => log.FindAll(line => line[line.IndexOf(' ') + 1] == copy);

		/// <summary>
		/// The same events on both walks: in copy a one leaves (during a pre-tick) and one joins, in copy b one leaves the moment
		/// it resumes, in copy c nothing happens. The names say the copy.
		/// </summary>
		private List<string> RunWithChurn(PlayerWalkOrder order)
		{
			PlayerWalk.Order = order;
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			var players = new Dictionary<string, Player>();
			foreach (string name in new[] { "b0", "a0", "c0", "a1", "b1", "a2", "c1", "b2", "a3" })
			{
				players[name] = Add(schedule, log, name, scenes[name[0] - 'a']);
			}
			bool joined = false;
			players["a0"].During["pre"] = () => schedule.Remove(players["a2"]);
			players["a1"].During["finish"] = () =>
			{
				if (!joined)
				{
					joined = true;
					Add(schedule, log, "a4", scenes[0]);
				}
			};
			players["b1"].During["resume"] = () => schedule.Remove(players["b1"]);
			players["b0"].During["pre"] = () => throw new InvalidOperationException("test fault");
			for (int tick = 0; tick < 3; tick++)
			{
				schedule.PreTick();
				Tick(schedule);
			}
			Assert.AreEqual(8, schedule.Count, "nine, less two that left, and one that joined");
			return log;
		}

		[Test]
		public void InsideACopyTheOrderIsTheSameWhicheverWayTheyAreWalked()
		{
			LogAssert.ignoreFailingMessages = true;
			try
			{
				List<string> joinedOrder = RunWithChurn(PlayerWalkOrder.Joined);
				List<string> byCopy = RunWithChurn(PlayerWalkOrder.ByCopy);
				foreach (char copy in "abc")
				{
					Assert.AreEqual(Of(joinedOrder, copy), Of(byCopy, copy), "copy " + copy);
				}
				Assert.AreEqual(joinedOrder.Count, byCopy.Count);
				Assert.AreNotEqual(joinedOrder, byCopy, "between copies the walks do differ, or this proves nothing");
				Assert.IsFalse(byCopy.Contains("finish a2"), "gone in the pre-tick, not finished");
				Assert.AreEqual(2, byCopy.FindAll(line => line == "tick a4").Count, "joined during the first tick, stepped from the second");
				Assert.AreEqual(1, byCopy.FindAll(line => line == "resume b1").Count, "gone while resuming, not asked again");
				Assert.AreEqual(1, byCopy.FindAll(line => line == "pre b1").Count, "gone while resuming, not walked the next tick");
			}
			finally
			{
				LogAssert.ignoreFailingMessages = false;
			}
		}

		[Test]
		public void ByCopyEachPartWalksOneCopyAfterAnother()
		{
			PlayerWalk.Order = PlayerWalkOrder.ByCopy;
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			foreach (string name in new[] { "b0", "a0", "b1", "a1" })
			{
				Add(schedule, log, name, scenes[name[0] - 'a']);
			}
			Add(schedule, log, "n0", default);
			schedule.PreTick();
			Tick(schedule);
			Assert.AreEqual(new[]
			{
				"pre n0", "pre a0", "pre a1", "pre b0", "pre b1",
				"tick b0", "tick a0", "tick b1", "tick a1", "tick n0",
				"finish n0", "finish a0", "finish a1", "finish b0", "finish b1",
				"resume n0", "resume a0", "resume a1", "resume b0", "resume b1",
			}, log, "those in no copy first, then the copies by number; each player's own step is the network loop's, in join order");
		}

		[Test]
		public void OneThatChangesCopyDuringAPartIsSteppedOnceInEveryPart([Values] PlayerWalkOrder order)
		{
			PlayerWalk.Order = order;
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			Player first = Add(schedule, log, "a0", scenes[0]);
			Player mover = Add(schedule, log, "a1", scenes[0]);
			Add(schedule, log, "b0", scenes[1]);
			// Forward into a copy not yet walked, then back into one already walked.
			first.During["pre"] = () => mover.Scene = scenes[1];
			mover.During["finish"] = () => mover.Scene = scenes[0];
			mover.During["resume"] = () => mover.Scene = scenes[2];
			schedule.PreTick();
			Tick(schedule);
			foreach (string part in new[] { "pre", "tick", "finish", "resume" })
			{
				foreach (string name in new[] { "a0", "a1", "b0" })
				{
					Assert.AreEqual(1, log.FindAll(line => line == part + " " + name).Count, part + " " + name);
				}
			}
		}

		[Test]
		public void WithNothingAskingForCopiesNoneAreGathered()
		{
			var schedule = new PlayerTickSchedule();
			Add(schedule, new List<string>(), "a0", scenes[0]);
			Tick(schedule);
			Assert.AreEqual(0, schedule.Groups.Copies.Count);
		}

		[Test]
		public void AfterATickNoPlayerIsKept()
		{
			PlayerWalk.Order = PlayerWalkOrder.ByCopy;
			var schedule = new PlayerTickSchedule();
			Add(schedule, new List<string>(), "a0", scenes[0]);
			PlayerCopy kept = schedule.GatherCopies(1).Copies[0];
			Assert.AreEqual(1, kept.Count);
			Tick(schedule);
			Assert.AreEqual(0, kept.Count);
			Assert.IsNull(kept.Copy);
		}

		[Test]
		public void APassRunsOnceOverEachCopyBetweenTheFinishAndTheFirstResume([Values] CopyPassMode mode, [Values] PlayerWalkOrder order)
		{
			PlayerWalk.Order = order;
			PlayerCopyPasses.Mode = mode;
			PlayerCopyPasses.ParallelMinimum = 1;
			try
			{
				var log = new List<string>();
				var schedule = new PlayerTickSchedule();
				foreach (string name in new[] { "b0", "a0", "c0", "a1", "b1", "a2" })
				{
					Add(schedule, log, name, scenes[name[0] - 'a']);
				}
				int main = Thread.CurrentThread.ManagedThreadId;
				var second = new Pass
				{
					Order = 2,
					OnStep = players => CopyOutbox.Post(log.Add, "second " + Names(players)),
				};
				var first = new Pass
				{
					Order = 1,
					OnBegin = copies =>
					{
						Assert.AreEqual(main, Thread.CurrentThread.ManagedThreadId);
						log.Add("begin " + copies.Count);
						return true;
					},
					OnStep = players =>
					{
						Assert.AreSame(players.Copy, SceneCopy.Current);
						CopyOutbox.Post(log.Add, "first " + Names(players));
					},
				};
				PlayerCopyPasses.Register(second);
				PlayerCopyPasses.Register(first);
				PlayerCopyPasses.Register(first);
				PlayerCopyPasses.Register(new Pass { Order = 0, OnBegin = _ => false, OnStep = _ => throw new InvalidOperationException("sat out") });
				Tick(schedule);

				int begin = log.IndexOf("begin 3");
				Assert.AreEqual(new[]
				{
					"begin 3",
					"first a0,a1,a2", "second a0,a1,a2",
					"first b0,b1", "second b0,b1",
					"first c0", "second c0",
				}, log.GetRange(begin, 7), "each copy's passes in order, their posts in copy order");
				Assert.IsTrue(log.FindLastIndex(line => line.StartsWith("finish ", StringComparison.Ordinal)) < begin);
				Assert.IsTrue(log.FindIndex(line => line.StartsWith("resume ", StringComparison.Ordinal)) == begin + 7);
			}
			finally
			{
				PlayerCopyPasses.ParallelMinimum = 32;
			}
		}

		private static string Names(PlayerCopy players)
		{
			var names = new List<string>();
			for (int i = 0; i < players.Count; i++)
			{
				names.Add(((Player)players.Member(i)).Name);
			}
			return string.Join(",", names);
		}

		[Test]
		public void PlayersInNoCopyAreWorkedOnTheMainThread()
		{
			PlayerCopyPasses.Mode = CopyPassMode.Parallel;
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			Add(schedule, log, "n0", default);
			Add(schedule, log, "a0", scenes[0]);
			int main = Thread.CurrentThread.ManagedThreadId, workedOn = -1;
			PlayerCopyPasses.Register(new Pass
			{
				OnStep = players =>
				{
					if (players.Copy == null)
					{
						workedOn = Thread.CurrentThread.ManagedThreadId;
						Assert.AreEqual("n0", Names(players));
					}
				},
			});
			Tick(schedule);
			Assert.AreEqual(main, workedOn);
		}

		[Test]
		public void AFaultInOnePassCostsTheNextPassAndThePlayersNothing()
		{
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			Add(schedule, log, "a0", scenes[0]);
			Add(schedule, log, "b0", scenes[1]);
			PlayerCopyPasses.Register(new Pass { Order = 0, OnBegin = _ => throw new InvalidOperationException("begin fault") });
			PlayerCopyPasses.Register(new Pass
			{
				Order = 1,
				OnStep = players =>
				{
					if (players.Copy.Scene == scenes[0])
					{
						throw new InvalidOperationException("step fault");
					}
				},
			});
			PlayerCopyPasses.Register(new Pass { Order = 2, OnStep = players => CopyOutbox.Post(log.Add, "stepped " + Names(players)) });
			LogAssert.Expect(LogType.Exception, new Regex("begin fault"));
			LogAssert.Expect(LogType.Exception, new Regex("step fault"));
			Tick(schedule);
			Assert.IsTrue(log.Contains("stepped a0"));
			Assert.IsTrue(log.Contains("stepped b0"));
			Assert.IsTrue(log.Contains("resume a0"));
			Assert.IsTrue(log.Contains("resume b0"));
		}

		/// <summary>One a pass's post takes out is not resumed, and the places of the others still hold.</summary>
		[Test]
		public void OneTakenOutByAPostIsNotResumed([Values] PlayerWalkOrder order)
		{
			PlayerWalk.Order = order;
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			Player gone = Add(schedule, log, "a0", scenes[0]);
			Add(schedule, log, "a1", scenes[0]);
			PlayerCopyPasses.Register(new Pass { OnStep = _ => CopyOutbox.Post(schedule.Remove, (IPlayerStepped)gone) });
			Tick(schedule);
			Assert.IsFalse(log.Contains("resume a0"));
			Assert.IsTrue(log.Contains("resume a1"));
			Assert.AreEqual(1, schedule.Count);
		}

		/// <summary>Two copies are really worked at the same time, each on a thread of its own, with the same answer as one after the other.</summary>
		[Test]
		public void TwoCopiesOnTwoThreadsGiveWhatOneThreadGives()
		{
			if (Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount < 1)
			{
				Assert.Ignore("No job workers here.");
			}
			PlayerCopyPasses.ParallelMinimum = 1;
			try
			{
				List<string> alone = RunTwo(CopyPassMode.Main, false, out _);
				List<string> together = RunTwo(CopyPassMode.Parallel, true, out HashSet<int> threads);
				Assert.AreEqual(alone, together);
				Assert.AreEqual(2, threads.Count, "each copy had a thread of its own");
			}
			finally
			{
				PlayerCopyPasses.ParallelMinimum = 32;
			}
		}

		private List<string> RunTwo(CopyPassMode mode, bool wait, out HashSet<int> threads)
		{
			PlayerCopyPasses.Clear();
			PlayerCopyPasses.Mode = mode;
			var log = new List<string>();
			var schedule = new PlayerTickSchedule();
			for (int i = 0; i < 40; i++)
			{
				Add(schedule, log, (i % 2 == 0 ? "a" : "b") + i, scenes[i % 2]);
			}
			var seen = new HashSet<int>();
			using (var both = new CountdownEvent(2))
			{
				PlayerCopyPasses.Register(new Pass
				{
					OnStep = players =>
					{
						lock (seen)
						{
							seen.Add(Thread.CurrentThread.ManagedThreadId);
						}
						if (wait)
						{
							both.Signal();
							Assert.IsTrue(both.Wait(TimeSpan.FromSeconds(10)), "the other copy never started");
						}
						for (int i = 0; i < players.Count; i++)
						{
							CopyOutbox.Post(log.Add, "stepped " + ((Player)players.Member(i)).Name);
						}
					},
				});
				Tick(schedule);
			}
			threads = seen;
			return log;
		}
	}
}
