using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Server.Implementation;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Serializers;
using Nucleus.Systems;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A scene server split over several CoreManagers (<see cref="NetworkLanes"/>): every lane takes every step at the same
	/// tick, the game's own schedules run once and on the main thread, and ids that repeat between lanes stay apart.
	/// </summary>
	[TestFixture]
	public class NetworkLaneTests
	{
		private const int Lanes = 4;
		private const NetworkLoopSteps EveryStep =
			NetworkLoopSteps.EarlyVariableUpdate | NetworkLoopSteps.EarlyStateUpdate | NetworkLoopSteps.LateStateUpdate |
			NetworkLoopSteps.Reconcile | NetworkLoopSteps.EarlyFixedUpdate | NetworkLoopSteps.LateFixedUpdate |
			NetworkLoopSteps.VariableUpdate | NetworkLoopSteps.EarlySerialize | NetworkLoopSteps.LateSerialize |
			NetworkLoopSteps.TickAdvance | NetworkLoopSteps.LateVariableUpdate;

		private CoreManager[] managers;
		private NetworkLaneLoop loop;

		private int sharedFrom;

		[SetUp]
		public void SetUp()
		{
			sharedFrom = NetworkLanes.SharedFrom;
			NetworkLanes.SharedFrom = 0;
			managers = new CoreManager[Lanes];
			for (int i = 0; i < Lanes; i++)
			{
				managers[i] = NucleusStandIns.IdleCoreManager();
			}
			NetworkLanes.SplitForTests(managers);
			loop = new NetworkLaneLoop(20u, Lanes - 1);
			foreach (CoreManager manager in managers)
			{
				loop.Add(manager);
			}
		}

		[TearDown]
		public void TearDown()
		{
			loop.Dispose();
			NetworkLanes.Reset();
			NetworkLanes.SharedFrom = sharedFrom;
			foreach (CoreManager manager in managers)
			{
				manager.Deinitialize();
			}
		}

		/// <summary>Records the steps it is given and the threads that gave them.</summary>
		private sealed class Recorder : INetworkLoopStepCallback
		{
			public readonly List<NetworkLoopSteps> Steps = new List<NetworkLoopSteps>();
			public readonly HashSet<int> Threads = new HashSet<int>();
			public Action<NetworkLoopSteps> Then;
			private readonly NetworkLoopSteps wanted;

			public Recorder(NetworkLoopSteps wanted)
			{
				this.wanted = wanted;
			}

			public NetworkLoopSteps GetNetworkLoopSteps() => wanted;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
			{
				Steps.Add(networkLoopStep);
				Threads.Add(Thread.CurrentThread.ManagedThreadId);
				Then?.Invoke(networkLoopStep);
			}
		}

		private void Frame(float milliseconds)
		{
			loop.Early(milliseconds);
			loop.Late(milliseconds);
		}

		[Test]
		public void EveryLane_TakesTheSameSteps_InTheSameOrder()
		{
			Recorder[] recorders = new Recorder[Lanes];
			for (int i = 0; i < Lanes; i++)
			{
				recorders[i] = new Recorder(EveryStep);
				managers[i].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(recorders[i]);
			}
			// Short of a tick, one tick, two in a long frame, and the rest of the time carried over.
			foreach (float milliseconds in new[] { 16f, 40f, 104f, 10f, 400f, 1f, 1f })
			{
				Frame(milliseconds);
			}
			Assert.Greater(recorders[0].Steps.Count, 40);
			for (int i = 1; i < Lanes; i++)
			{
				CollectionAssert.AreEqual(recorders[0].Steps, recorders[i].Steps, $"lane {i}");
				Assert.AreEqual(managers[0].NetworkLoopManager.Tick, managers[i].NetworkLoopManager.Tick, $"lane {i} is on the first lane's tick");
			}
		}

		[Test]
		public void AFrame_TakesTheTicksThatAreDue_AndNeverMoreThanTwo()
		{
			Recorder recorder = new Recorder(NetworkLoopSteps.TickAdvance);
			managers[2].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(recorder);
			Frame(49f);
			Assert.AreEqual(0, recorder.Steps.Count, "a tick is 50 ms");
			Frame(1f);
			Assert.AreEqual(1, recorder.Steps.Count);
			Frame(100f);
			Assert.AreEqual(3, recorder.Steps.Count);
			Frame(250f);
			Assert.AreEqual(5, recorder.Steps.Count, "two at the most");
			Frame(0f);
			Frame(0f);
			Assert.AreEqual(8, recorder.Steps.Count, "the other three follow in the next frames");
		}

		[Test]
		public void TheGamesOwnTurns_ComeOnce_OnTheMainThread_BeforeTheLanesWrite()
		{
			int main = Thread.CurrentThread.ManagedThreadId;
			int written = 0;
			Recorder game = new Recorder(NetworkLoopSteps.EarlyFixedUpdate | NetworkLoopSteps.LateSerialize);
			// Joined through the last lane's loop: a character of any lane is stepped by the one schedule.
			NetworkLanes.Register(managers[Lanes - 1].NetworkLoopManager, game);
			for (int i = 0; i < Lanes; i++)
			{
				Recorder writer = new Recorder(NetworkLoopSteps.LateSerialize) { Then = _ => Interlocked.Increment(ref written) };
				managers[i].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(writer);
			}
			game.Then = step =>
			{
				Assert.IsFalse(NetworkLanes.InParallelStep);
				if (step == NetworkLoopSteps.LateSerialize)
				{
					Assert.AreEqual(0, written, "nothing is written before the game has had its turn");
				}
			};
			Frame(50f);
			CollectionAssert.AreEqual(new[] { NetworkLoopSteps.EarlyFixedUpdate, NetworkLoopSteps.LateSerialize }, game.Steps, "once each, not once a lane");
			CollectionAssert.AreEqual(new[] { main }, game.Threads);
			Assert.AreEqual(Lanes, written);

			NetworkLanes.Unregister(managers[0].NetworkLoopManager, game);
			Frame(50f);
			Assert.AreEqual(2, game.Steps.Count, "gone from both parts of the loop");
		}

		private sealed class Left : IAfterParallelStep
		{
			public int Done;
			public int Thread;

			public void AfterParallelStep()
			{
				Assert.IsFalse(NetworkLanes.InParallelStep);
				Done++;
				Thread = System.Threading.Thread.CurrentThread.ManagedThreadId;
			}
		}

		[Test]
		public void WorkALaneLeaves_IsDoneOnTheMainThread_AsTheStepEnds()
		{
			int main = Thread.CurrentThread.ManagedThreadId;
			Left[] left = new Left[Lanes];
			int deferred = 0;
			for (int i = 0; i < Lanes; i++)
			{
				Left mine = left[i] = new Left();
				int lane = i;
				managers[i].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.LateSerialize)
				{
					Then = _ =>
					{
						if (NetworkLanes.Current == lane && NetworkLanes.AfterParallel(mine))
						{
							NetworkLanes.Defer(() => deferred += Thread.CurrentThread.ManagedThreadId == main ? 1 : 1000);
						}
					},
				});
			}
			Frame(50f);
			foreach (Left one in left)
			{
				Assert.AreEqual(1, one.Done);
				Assert.AreEqual(main, one.Thread);
			}
			Assert.AreEqual(Lanes, deferred);
			Assert.IsFalse(NetworkLanes.AfterParallel(left[0]), "outside a parallel step the caller does it at once");
			Assert.IsFalse(NetworkLanes.Defer(() => { }));
		}

		[Test]
		public void WorkBesideTheLanes_IsDoneOnce_OnTheMainThread_WhileTheyWrite()
		{
			int main = Thread.CurrentThread.ManagedThreadId;
			int done = 0;
			Recorder game = new Recorder(NetworkLoopSteps.LateSerialize)
			{
				Then = _ => Assert.IsTrue(NetworkLanes.Beside(() =>
				{
					Assert.AreEqual(main, Thread.CurrentThread.ManagedThreadId);
					Assert.IsTrue(NetworkLanes.InParallelStep, "the lanes are at work");
					done++;
				})),
			};
			NetworkLanes.Register(managers[0].NetworkLoopManager, game);
			Frame(50f);
			Assert.AreEqual(game.Steps.Count, done);
			NetworkLanes.Unregister(managers[0].NetworkLoopManager, game);
			Frame(50f);
			Assert.AreEqual(game.Steps.Count, done, "nothing is kept for the next step");
			NetworkLanes.Reset();
			Assert.IsFalse(NetworkLanes.Beside(() => { }), "with one manager the caller does it at once");
		}

		[Test]
		public void TheSameWorkLeftTwice_IsDoneOnce_InOneStep()
		{
			int done = 0;
			Action work = () => done++;
			Recorder game = new Recorder(NetworkLoopSteps.LateSerialize)
			{
				Then = _ =>
				{
					Assert.IsTrue(NetworkLanes.Beside(work));
					Assert.IsTrue(NetworkLanes.Beside(work));
				},
			};
			NetworkLanes.Register(managers[0].NetworkLoopManager, game);
			Frame(50f);
			Assert.Greater(game.Steps.Count, 0);
			Assert.AreEqual(game.Steps.Count, done);
			NetworkLanes.Unregister(managers[0].NetworkLoopManager, game);
		}

		[Test]
		public void NoLaneWaits_ForTheMainThreadsWorkBesideThem()
		{
			// As many threads as lanes, as a server with cores to spare has.
			loop.Dispose();
			loop = new NetworkLaneLoop(20u, Lanes);
			foreach (CoreManager manager in managers)
			{
				loop.Add(manager);
			}
			using CountdownEvent written = new CountdownEvent(Lanes);
			foreach (CoreManager manager in managers)
			{
				manager.NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.LateSerialize) { Then = _ => written.Signal() });
			}
			bool everyLane = false;
			NetworkLanes.Register(managers[0].NetworkLoopManager, new Recorder(NetworkLoopSteps.LateSerialize)
			{
				Then = _ => NetworkLanes.Beside(() => everyLane = written.Wait(5000)),
			});
			Frame(50f);
			Assert.IsTrue(everyLane, "every lane wrote while the main thread was still at work");
		}

		[Test]
		public void WithFewPlayers_TheMainThreadTakesEveryLane_AndWakesNoOther()
		{
			NetworkLanes.SharedFrom = 1;
			int main = Thread.CurrentThread.ManagedThreadId;
			Recorder[] recorders = new Recorder[Lanes];
			for (int i = 0; i < Lanes; i++)
			{
				recorders[i] = new Recorder(EveryStep);
				managers[i].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(recorders[i]);
			}
			int beside = 0;
			NetworkLanes.Register(managers[0].NetworkLoopManager, new Recorder(NetworkLoopSteps.LateSerialize)
			{
				Then = _ => NetworkLanes.Beside(() => beside++),
			});
			for (int i = 0; i < 20; i++)
			{
				Frame(50f);
			}
			Assert.AreEqual(20, beside, "work left beside the lanes is still done");
			for (int i = 0; i < Lanes; i++)
			{
				CollectionAssert.AreEqual(recorders[0].Steps, recorders[i].Steps, $"lane {i}");
				CollectionAssert.AreEquivalent(new[] { main }, recorders[i].Threads, $"lane {i}");
			}
		}

		[Test]
		public void EachLane_GetsReadyToWrite_OnItsOwnThread_BeforeItWrites()
		{
			int[] ready = new int[Lanes];
			int[] wrote = new int[Lanes];
			bool[] inOrder = new bool[Lanes];
			for (int i = 0; i < Lanes; i++)
			{
				int lane = i;
				managers[i].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.LateSerialize)
				{
					Then = _ =>
					{
						wrote[lane] = Thread.CurrentThread.ManagedThreadId;
						inOrder[lane] = ready[lane] == wrote[lane];
					},
				});
			}
			NetworkLanes.LaneWriting = lane => ready[lane] = Thread.CurrentThread.ManagedThreadId;
			Frame(50f);
			NetworkLanes.LaneWriting = null;
			for (int i = 0; i < Lanes; i++)
			{
				Assert.AreNotEqual(0, wrote[i], $"lane {i} wrote");
				Assert.IsTrue(inOrder[i], $"lane {i} was ready first, on the thread that writes it");
			}
		}

		[Test]
		public void TheLanesReadTheirInputAtOnce_AfterTheFirst_AndGoOnWithItInTheirOrder()
		{
			int main = Thread.CurrentThread.ManagedThreadId;
			List<int> steppedOn = new List<int>();
			bool firstLaneDone = false;
			for (int i = 0; i < Lanes; i++)
			{
				int lane = i;
				Then mine = new Then(() => steppedOn.Add(lane));
				managers[i].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.EarlyFixedUpdate)
				{
					Then = _ =>
					{
						Assert.AreEqual(lane, NetworkLanes.Current);
						if (lane == 0)
						{
							Assert.IsFalse(NetworkLanes.InParallelStep, "it carries the game's own turns");
							Assert.AreEqual(main, Thread.CurrentThread.ManagedThreadId);
							firstLaneDone = true;
							steppedOn.Add(lane);
							return;
						}
						Assert.IsTrue(firstLaneDone);
						Assert.IsTrue(NetworkLanes.AfterParallel(mine));
						Assert.IsTrue(NetworkLanes.AfterParallel(mine));
					},
				});
			}
			Frame(50f);
			CollectionAssert.AreEqual(new[] { 0, 1, 1, 2, 2, 3, 3 }, steppedOn);
		}

		private sealed class Then : IAfterParallelStep
		{
			private readonly Action action;

			public Then(Action action)
			{
				this.action = action;
			}

			public void AfterParallelStep() => action();
		}

		private sealed class Pass : ILanePass
		{
			public readonly int[] Ran = new int[Lanes];
			public readonly List<string> Order = new List<string>();
			public int Main;

			public bool HasWork { get; set; } = true;

			public void RunLane(int lane)
			{
				Assert.IsTrue(NetworkLanes.InParallelStep);
				Assert.AreEqual(lane, NetworkLanes.Current);
				Interlocked.Increment(ref Ran[lane]);
				if (lane == 1)
				{
					throw new InvalidOperationException("one lane's trouble");
				}
			}

			public void Finish()
			{
				Assert.IsFalse(NetworkLanes.InParallelStep);
				Assert.AreEqual(Main, Thread.CurrentThread.ManagedThreadId);
				CollectionAssert.AreEqual(new[] { 1, 1, 1, 1 }, Ran, "every lane first");
				Order.Add("finish");
			}
		}

		[Test]
		public void APassAfterTheFixedSteps_RunsEveryLaneOnce_ThenFinishesOnTheMainThread()
		{
			Pass pass = new Pass { Main = Thread.CurrentThread.ManagedThreadId };
			managers[Lanes - 1].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.LateFixedUpdate | NetworkLoopSteps.EarlySerialize)
			{
				Then = step => pass.Order.Add(step.ToString()),
			});
			NetworkLanes.AfterFixedSteps = pass;
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			try
			{
				Frame(50f);
			}
			finally
			{
				UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
			}
			CollectionAssert.AreEqual(new[] { nameof(NetworkLoopSteps.LateFixedUpdate), "finish", nameof(NetworkLoopSteps.EarlySerialize) }, pass.Order);
			pass.HasWork = false;
			Frame(50f);
			CollectionAssert.AreEqual(new[] { 1, 1, 1, 1 }, pass.Ran, "no thread is woken for nothing");
		}

		[Test]
		public void TheParallelSteps_AreTimed_AndTheWaitingIsToldApart()
		{
			managers[0].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.LateSerialize) { Then = _ => Thread.Sleep(5) });
			NetworkLaneLoop.Times before = loop.Capture();
			for (int i = 0; i < 4; i++)
			{
				Frame(50f);
			}
			NetworkLaneLoop.Times after = loop.Capture();
			long atLeast = System.Diagnostics.Stopwatch.Frequency / 1000 * 4 * 4;
			Assert.Greater(after.Longest - before.Longest, atLeast, "the slow lane");
			Assert.GreaterOrEqual(after.Wall - before.Wall, after.Longest - before.Longest);
			Assert.GreaterOrEqual(after.Wall - before.Wall, after.Waited - before.Waited);
			Assert.GreaterOrEqual(after.Work - before.Work, after.Longest - before.Longest);
			Assert.GreaterOrEqual(after.Waking, before.Waking);
			Assert.GreaterOrEqual(after.Noticing, before.Noticing);
			StringAssert.Contains("waiting for other lanes", loop.Describe(before, after, 4));
			StringAssert.Contains("until the last thread woken had begun", loop.Describe(before, after, 4));
		}

		[Test]
		public void Ids_ThatRepeatBetweenLanes_GetKeysThatDoNot()
		{
			HashSet<uint> keys = new HashSet<uint>();
			for (int lane = 0; lane < NetworkLanes.MaximumLanes; lane++)
			{
				foreach (uint id in new uint[] { 1u, 2u, 4000u, (1u << 24) - 1u })
				{
					Assert.IsTrue(keys.Add(NetworkLanes.KeyFor(lane, id)), $"lane {lane}, id {id}");
				}
			}
			Assert.AreEqual(17u, NetworkLanes.KeyFor(0, 17u), "the first lane's keys are the ids");
			Assert.IsFalse(NetworkLanes.TryGetConnection(managers[0], NetworkLanes.KeyFor(Lanes, 1u), out Connection none), "a lane there is not");
			Assert.IsNull(none);
		}

		[Test]
		public void AnyLane_AnswersWithTheFirstLanesClock_AndAnotherManagerWithItsOwn()
		{
			for (int i = 0; i < Lanes; i++)
			{
				Assert.AreSame(managers[0], NetworkLanes.Primary(managers[i]));
				Assert.AreSame(managers[0].NetworkLoopManager, NetworkLanes.Clock(managers[i].NetworkLoopManager));
				Assert.AreEqual(i, NetworkLanes.IndexOf(managers[i]));
			}
			CoreManager other = NucleusStandIns.IdleCoreManager();
			try
			{
				Assert.AreSame(other, NetworkLanes.Primary(other), "a harness client's manager is no lane");
				Assert.AreSame(other.NetworkLoopManager, NetworkLanes.Clock(other.NetworkLoopManager));
				Assert.AreEqual(-1, NetworkLanes.IndexOf(other));
			}
			finally
			{
				other.Deinitialize();
			}
		}

		[Test]
		public void AScope_ReturnsTheThreadToTheLaneItWorkedFor()
		{
			NetworkLanes.SetCurrentLane(1);
			using (NetworkLanes.Enter(3))
			{
				Assert.AreEqual(3, NetworkLanes.Current);
				using (NetworkLanes.Enter(managers[2]))
				{
					Assert.AreSame(managers[2], NetworkLanes.CurrentManager(null));
				}
				Assert.AreEqual(3, NetworkLanes.Current);
			}
			Assert.AreEqual(1, NetworkLanes.Current);
		}

		[Test]
		public void WithoutASplit_EverythingAnswersForTheOneManager()
		{
			NetworkLanes.Reset();
			Assert.AreEqual(1, NetworkLanes.Count);
			Assert.IsTrue(NetworkLanes.IsMainThread);
			Assert.AreSame(managers[2], NetworkLanes.Primary(managers[2]));
			Assert.AreSame(managers[2].NetworkLoopManager, NetworkLanes.Clock(managers[2].NetworkLoopManager));
			CollectionAssert.AreEqual(new[] { managers[2] }, NetworkLanes.Managers(managers[2]));
			Assert.AreSame(managers[2], NetworkLanes.ManagerForNewScene(managers[2]));
		}

		private static byte[] Written(UnityTransformSpawnPayload payload, NetworkSystem networkSystem)
		{
			Writer writer = WriterPool.Rent(null);
			try
			{
				payload.WriteSpawnPayload(writer, networkSystem);
				PackedBytes packed = writer.ToPackedBytes();
				return packed.Bytes.ToArray();
			}
			finally
			{
				WriterPool.Return(writer);
			}
		}

		[Test]
		public void ASpawnWrittenBesideTheLanes_IsTheOneNucleusWrites_WithoutItsTransform()
		{
			GameObject body = new GameObject("Spawned");
			try
			{
				body.transform.SetPositionAndRotation(new Vector3(812.25f, -3.5f, 1204.75f), Quaternion.Euler(0f, 137f, 12f));
				body.transform.localScale = new Vector3(1f, 2f, 0.5f);
				NetworkSystem networkSystem = NucleusStandIns.System(managers[0]);
				// No object is linked to it, so Nucleus's payload writes what it is given.
				byte[] expected = Written(new UnityTransformSpawnPayload
				{
					Position = body.transform.position,
					Rotation = body.transform.rotation,
					Scale = body.transform.localScale,
				}, networkSystem);

				LanePoseSpawnPayload payload = LanePoseSpawnPayload.For(body.AddComponent<NetworkSystemObject>());
				// Where it started, not where it is: nothing tells a lane that a thing no streaming entry follows has moved.
				body.transform.position = Vector3.zero;
				byte[] written = null;
				managers[Lanes - 1].NetworkLoopManager.RegisterNetworkLoopStepCallbacks(new Recorder(NetworkLoopSteps.LateSerialize)
				{
					Then = _ =>
					{
						// Touching a Transform here throws on any thread but the main one; the comparison below then finds nothing written.
						Assert.IsTrue(NetworkLanes.InParallelStep);
						written = Written(payload, networkSystem);
					},
				});
				Frame(50f);
				CollectionAssert.AreEqual(expected, written);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(body);
			}
		}

		[Test]
		public void EveryLane_TakesTheSharedPrefabPool()
		{
			// Nucleus refuses one custom pool under two managers, so each has a door of its own to it.
			try
			{
				foreach (CoreManager manager in managers)
				{
					NucleusUnity.Initialize(manager);
				}
				foreach (CoreManager manager in managers)
				{
					Assert.DoesNotThrow(() => PersistentPool.InstallFor(manager));
				}
			}
			finally
			{
				foreach (CoreManager manager in managers)
				{
					NucleusUnity.Deinitialize(manager);
				}
			}
		}
	}
}
