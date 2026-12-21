using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server's combat ticks kept per scene copy (<see cref="CombatTickRun"/>): a member that is skipped had nothing to do,
	/// what a pass takes from a character is what it had then, and a send asked for inside a pass waits in the copy's outbox.
	/// </summary>
	/// <remarks>
	/// No server runs here: the fighters are made in preview scenes with no network behind them, so every send stops at its
	/// started check and what is asserted is the per-copy bookkeeping around it.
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

		[Test]
		public void APassTakesTheEventsQueuedByThen_AndLeavesALaterOneForTheNextTick()
		{
			Scene scene = NewScene();
			CharacterDamageController victim = MakeFighter(scene, 1, out PlayerCharacter _);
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
				handed = ObserverBroadcastScope.BroadcastToObserversExceptOwner(null, new CombatEventBroadcast { Amount = 1 });
				waiting = worked.Outbox.Count;
			}, CopyPassMode.Main);
			LogAssert.IsTrue(handed);
			LogAssert.AreEqual(1, waiting);
			LogAssert.AreEqual(0, copy.Outbox.Count, "and is gone after the pass");
			LogAssert.IsFalse(ObserverBroadcastScope.BroadcastToObserversExceptOwner(null, new CombatEventBroadcast()),
				"outside a pass the answer is given at once");
		}

		private Scene NewScene()
		{
			Scene scene = EditorSceneManager.NewPreviewScene();
			scenes.Add(scene);
			SceneCopy.For(scene);
			return scene;
		}

		private CharacterDamageController MakeFighter(Scene scene, long id, out PlayerCharacter character)
		{
			var go = new GameObject("CombatTickCopy_" + id);
			go.SetActive(false);
			gameObjects.Add(go);
			SceneManager.MoveGameObjectToScene(go, scene);
			// Adding a networked character outside a session logs edit-mode noise. Said here: what SetUp sets does not reach the test.
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			character = go.AddComponent<PlayerCharacter>();
			character.ID = id;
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
	}
}
