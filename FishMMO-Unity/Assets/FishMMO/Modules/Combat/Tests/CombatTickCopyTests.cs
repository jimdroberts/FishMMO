using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishNet.Managing;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server's combat ticks kept per scene copy: every way of running them (<see cref="CombatTickRun"/>) ends each fight on
	/// the same tick and in the same order within its copy as one list walked in joining order does; a member that is skipped
	/// had nothing to do; and what a pass takes from a character is what it had then.
	/// </summary>
	/// <remarks>
	/// The server is three objects made without their constructors: the managers read as running, while the engine counts them as
	/// destroyed, so every send stops at its null check and the rest of the tick runs as it does on a server.
	/// </remarks>
	[TestFixture]
	public class CombatTickCopyTests
	{
		private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		private const uint Duration = 9u;

		private readonly List<Scene> scenes = new List<Scene>();
		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private CombatTickRun savedRun;
		private Action<ICharacter, bool> savedOnCombatState;

		[SetUp]
		public void SetUp()
		{
			savedRun = CharacterDamageController.CombatTickRun;
			savedOnCombatState = ICharacterDamageController.OnCombatStateChanged;
			ICharacterDamageController.OnCombatStateChanged = null;
		}

		[TearDown]
		public void TearDown()
		{
			CharacterDamageController.CombatTickRun = savedRun;
			ICharacterDamageController.OnCombatStateChanged = savedOnCombatState;
			foreach (GameObject go in gameObjects)
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
			gameObjects.Clear();
			foreach (Scene scene in scenes)
			{
				SceneCopy.Forget(scene);
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		[Test]
		public void TheShippedChoiceRunsTheTicksDirectly()
		{
			LogAssert.AreEqual(CombatTickRun.Direct, savedRun);
		}

		[Test]
		public void ASkippedMember_IsOneWhoseTimerWouldOnlyContinue()
		{
			var random = new System.Random(41);
			int idle = 0;
			int expired = 0;
			int wentBack = 0;
			for (int i = 0; i < 200000; i++)
			{
				uint last = random.Next(4) == 0 ? uint.MaxValue - (uint)random.Next(50) : (uint)random.Next(2000);
				uint tick = unchecked(last + (uint)random.Next(-30, 60));
				uint duration = (uint)random.Next(0, 40);
				uint evaluated = last;
				CharacterDamageController.CombatTimerStep step = CharacterDamageController.EvaluateCombatTimer(tick, duration, ref evaluated);
				bool skipped = CharacterDamageController.IsIdleCombatTick(0, true, tick, last, duration);
				Assert.AreEqual(step == CharacterDamageController.CombatTimerStep.Continue, skipped, $"tick {tick} last {last} duration {duration}");
				if (skipped)
				{
					Assert.AreEqual(last, evaluated, "and it would have written nothing");
					idle++;
				}
				expired += step == CharacterDamageController.CombatTimerStep.Expired ? 1 : 0;
				wentBack += step == CharacterDamageController.CombatTimerStep.Rebaselined ? 1 : 0;
				Assert.IsFalse(CharacterDamageController.IsIdleCombatTick(1, true, tick, last, duration), "an event to report is never skipped");
				Assert.IsFalse(CharacterDamageController.IsIdleCombatTick(0, false, tick, last, duration), "one with no timer is run, so that it leaves the list");
			}
			LogAssert.IsTrue(idle > 1000 && expired > 1000 && wentBack > 1000, $"every answer came up ({idle}, {expired}, {wentBack})");
		}

		[TestCase(CombatTickRun.Direct)]
		[TestCase(CombatTickRun.CopiesOnMain)]
		[TestCase(CombatTickRun.CopiesOnWorkers)]
		public void EveryCopysFightsEnd_OnTheTicksAndInTheOrder_OfOneListInJoiningOrder(CombatTickRun run)
		{
			const int copies = 4;
			const int fighters = 7;
			CharacterDamageController.CombatTickRun = run;
			var server = new Server(1000u);
			var controllers = new CharacterDamageController[copies, fighters];
			var ids = new Dictionary<ICharacter, (int Copy, int Fighter)>();
			for (int c = 0; c < copies; c++)
			{
				Scene scene = NewScene();
				for (int f = 0; f < fighters; f++)
				{
					controllers[c, f] = MakeFighter(server, scene, c * 100 + f + 1, out PlayerCharacter character);
					ids[character] = (c, f);
				}
			}

			uint tick = 1000u;
			var actual = new List<string>[copies];
			var expected = new List<string>[copies];
			var joined = new List<int>[copies];
			var last = new uint[copies, fighters];
			for (int c = 0; c < copies; c++)
			{
				actual[c] = new List<string>();
				expected[c] = new List<string>();
				joined[c] = new List<int>();
			}
			ICharacterDamageController.OnCombatStateChanged = (character, fighting) =>
			{
				(int copy, int fighter) = ids[character];
				actual[copy].Add($"{tick}:{fighter}:{fighting}");
			};

			var random = new System.Random(77);
			int ended = 0;
			for (int n = 0; n < 600; n++)
			{
				tick++;
				server.SetTick(tick);
				for (int blows = random.Next(4); blows > 0; blows--)
				{
					int c = random.Next(copies);
					int f = random.Next(fighters);
					if (!joined[c].Contains(f))
					{
						joined[c].Add(f);
						expected[c].Add($"{tick}:{f}:True");
					}
					last[c, f] = tick;
					controllers[c, f].EnterCombat();
				}
				for (int c = 0; c < copies; c++)
				{
					for (int i = 0; i < joined[c].Count; i++)
					{
						int f = joined[c][i];
						if (tick - last[c, f] >= Duration)
						{
							expected[c].Add($"{tick}:{f}:False");
							joined[c].RemoveAt(i--);
							ended++;
						}
					}
				}
				server.RaiseTick();
				for (int c = 0; c < copies; c++)
				{
					for (int f = 0; f < fighters; f++)
					{
						Assert.AreEqual(joined[c].Contains(f), controllers[c, f].IsInCombat, $"{run} tick {tick} copy {c} fighter {f}");
					}
				}
			}

			for (int c = 0; c < copies; c++)
			{
				CollectionAssert.AreEqual(expected[c], actual[c], $"{run}: copy {c}");
			}
			LogAssert.IsTrue(ended > 60, $"fights ended ({ended}), or this proves nothing");
		}

		[Test]
		public void APassTakesTheEventsQueuedByThen_AndLeavesALaterOneForTheNextTick()
		{
			var server = new Server(50u);
			Scene scene = NewScene();
			CharacterDamageController victim = MakeFighter(server, scene, 1, out PlayerCharacter _);
			var queued = (CombatEventCoalescer)typeof(CharacterDamageController).GetField("combatEvents", Any).GetValue(victim);
			MethodInfo report = typeof(CharacterDamageController).GetMethod("ReportCombatEvents", Any);
			FieldInfo taken = typeof(CharacterDamageController).GetField("takenCombatEvents", Any);

			SceneCopy copy = SceneCopy.For(scene);
			queued.Add(7, CombatEventKind.Damage, 3, 10);
			int waiting = 0;
			CopyPass.Run(new List<SceneCopy> { copy }, worked =>
			{
				report.Invoke(victim, null);
				waiting = worked.Outbox.Count;
				Assert.AreEqual(0, queued.Count, "taken at once");
				queued.Add(8, CombatEventKind.Damage, 3, 20);
				report.Invoke(victim, null);
				queued.Add(9, CombatEventKind.Damage, 3, 30);
			}, CopyPassMode.Main);

			LogAssert.AreEqual(1, waiting, "one report waits for the main thread");
			LogAssert.AreEqual(1, queued.Count, "the event that came after the last report is still the character's");
			var left = new List<CombatEventCoalescer.Entry>();
			queued.Flush(left);
			LogAssert.AreEqual(30, left[0].Amount);
			LogAssert.IsNull(taken.GetValue(victim), "nothing stays taken");

			report.Invoke(victim, null);
			LogAssert.AreEqual(0, copy.Outbox.Count, "nothing to report posts nothing");
		}

		[Test]
		public void MovedEvents_KeepTheirOrderAndCounts()
		{
			var from = new CombatEventCoalescer();
			var to = new CombatEventCoalescer();
			from.Add(1, CombatEventKind.Damage, 5, 10);
			from.Add(2, CombatEventKind.Damage, 5, 4);
			from.Add(1, CombatEventKind.Damage, 5, 6);
			from.MoveTo(to);
			LogAssert.AreEqual(0, from.Count);
			var entries = new List<CombatEventCoalescer.Entry>();
			to.Flush(entries);
			LogAssert.AreEqual(2, entries.Count);
			LogAssert.AreEqual(1, entries[0].SourceObjectID);
			LogAssert.AreEqual(16, entries[0].Amount);
			LogAssert.AreEqual(2, entries[0].Occurrences);
			LogAssert.AreEqual(2, entries[1].SourceObjectID);
		}

		[Test]
		public void AnObserverMessageSentInsideAPass_WaitsInTheCopysOutbox()
		{
			SceneCopy copy = SceneCopy.For(NewScene());
			bool handed = false;
			int waiting = 0;
			CopyPass.Run(new List<SceneCopy> { copy }, worked =>
			{
				handed = ObserverBroadcastScope.BroadcastToObserversExceptOwner(null, new CharacterCombatStateBroadcast { InCombat = true });
				waiting = worked.Outbox.Count;
			}, CopyPassMode.Main);
			LogAssert.IsTrue(handed);
			LogAssert.AreEqual(1, waiting);
			LogAssert.AreEqual(0, copy.Outbox.Count, "and is gone after the pass");
			LogAssert.IsFalse(ObserverBroadcastScope.BroadcastToObserversExceptOwner(null, new CharacterCombatStateBroadcast()),
				"outside a pass the answer is given at once");
		}

		private Scene NewScene()
		{
			Scene scene = EditorSceneManager.NewPreviewScene();
			scenes.Add(scene);
			SceneCopy.For(scene);
			return scene;
		}

		private CharacterDamageController MakeFighter(Server server, Scene scene, long id, out PlayerCharacter character)
		{
			var go = new GameObject("CombatTickCopy_" + id);
			go.SetActive(false);
			gameObjects.Add(go);
			SceneManager.MoveGameObjectToScene(go, scene);
			// FishNet logs edit-mode noise for its RequireComponents. Said here: what SetUp sets does not reach the test.
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			character = go.AddComponent<PlayerCharacter>();
			character.ID = id;
			server.Attach(character);
			CharacterDamageController controller = go.GetComponent<CharacterDamageController>();
			if (controller == null)
			{
				controller = go.AddComponent<CharacterDamageController>();
			}
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
			controller.InitializeOnce(character);
			typeof(CharacterDamageController).GetField("combatDurationTicks", Any).SetValue(controller, Duration);
			return controller;
		}

		/// <summary>A running server's managers with nothing behind them: see the fixture's remarks.</summary>
		private sealed class Server
		{
			private static readonly FieldInfo HostObject = typeof(NetworkBehaviour).GetField("_networkObjectCache", Any);
			private static readonly FieldInfo OnTick = typeof(TimeManager).GetField("OnTick", Any);

			private readonly NetworkManager manager = Make<NetworkManager>();
			private readonly ServerManager serverManager = Make<ServerManager>();
			private readonly TimeManager time = Make<TimeManager>();

			public Server(uint tick)
			{
				Set(serverManager, nameof(ServerManager.Started), true);
				Set(manager, nameof(NetworkManager.ServerManager), serverManager);
				Set(manager, nameof(NetworkManager.TimeManager), time);
				Set(time, nameof(TimeManager.NetworkManager), manager);
				SetTick(tick);
			}

			public void Attach(NetworkBehaviour host)
			{
				NetworkObject networkObject = Make<NetworkObject>();
				Set(networkObject, nameof(NetworkObject.NetworkManager), manager);
				Set(networkObject, nameof(NetworkObject.ServerManager), serverManager);
				Set(networkObject, nameof(NetworkObject.TimeManager), time);
				HostObject.SetValue(host, networkObject);
			}

			public void SetTick(uint tick) => Set(time, nameof(TimeManager.Tick), tick);

			public void RaiseTick() => ((Action)OnTick.GetValue(time))?.Invoke();

			private static T Make<T>() where T : class => (T)FormatterServices.GetUninitializedObject(typeof(T));

			private static void Set(object on, string property, object value) =>
				on.GetType().GetProperty(property, Any).GetSetMethod(true).Invoke(on, new[] { value });
		}
	}
}
