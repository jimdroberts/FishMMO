using System;
using System.Text.RegularExpressions;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Mode = FishMMO.Shared.CharacterPredictionController.TickMode;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Prediction is the owning client's feature: an NPC is stepped by the server alone, without FishNet's replicate or
	/// reconcile, and a client runs nothing for a character it does not own.
	/// </summary>
	/// <remarks>
	/// NPCs ran the whole per-object prediction pipeline on the server, 30 times a second, though nobody predicts them:
	/// input queue, replicate history and a reconcile nobody received. Two big scenes loaded on one scene server (about
	/// 2,500 NPCs) took its main thread to 85-90%, and past that it fell behind, which every player felt as desync.
	/// </remarks>
	[TestFixture]
	public class NpcServerStepTests
	{
		private const string ControllerPath = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterPredictionController.cs";
		private const string AttributesPath = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterAttributeController.cs";
		private const string BuffsPath = "Assets/FishMMO/Modules/Buffs/Runtime/Buff/BuffController.cs";

		[TestCase(true, true, false, false, Mode.ServerSimulated, TestName = "An NPC on the server is simulated by the server alone")]
		[TestCase(true, true, false, true, Mode.ServerSimulated, TestName = "An NPC on the server is simulated alone even with forwarding on")]
		[TestCase(false, true, false, false, Mode.Observed, TestName = "An NPC on a client is only observed")]
		[TestCase(false, true, true, true, Mode.Observed, TestName = "An NPC is only observed on a client whatever its ownership")]
		[TestCase(true, false, false, false, Mode.Predicted, TestName = "A player on the server runs its owner's input")]
		[TestCase(false, false, true, false, Mode.Predicted, TestName = "A player predicts itself")]
		[TestCase(false, false, false, false, Mode.Observed, TestName = "Another player is only observed")]
		[TestCase(false, false, false, true, Mode.Predicted, TestName = "Another player is predicted only while forwarding is on")]
		public void TickMode_TruthTable(bool isServerStarted, bool serverDriven, bool isOwner, bool forwarding, Mode expected)
		{
			LogAssert.AreEqual(expected, CharacterPredictionController.ResolveTickMode(isServerStarted, serverDriven, isOwner, forwarding));
		}

		[TestCase(true, false, false, false, true, TestName = "A quiet NPC with nothing due skips its step, seen or not")]
		[TestCase(true, false, false, true, false, TestName = "A quiet NPC with a timer due steps")]
		[TestCase(false, false, false, false, false, TestName = "An NPC whose brain asked for something steps")]
		[TestCase(true, true, false, false, false, TestName = "An NPC mid-cast steps")]
		[TestCase(true, false, true, false, false, TestName = "An NPC in combat steps")]
		public void Skip_OnlyWhenQuietAndNothingDue(bool inert, bool castActive, bool inCombat, bool controllerDue, bool expectedSkip)
		{
			LogAssert.AreEqual(expectedSkip, CharacterPredictionController.CanSkipServerStep(inert, castActive, inCombat, controllerDue));
		}

		[Test]
		public void TheNpcStep_RunsTheControllers_WithoutReplicateOrReconcile()
		{
			string code = SourceScanPins.ReadCode(ControllerPath);
			string body = SourceScanPins.Body(code, "private bool SimulateOnServer(bool toStage)");
			LogAssert.IsNotNull(body, "SimulateOnServer must exist.");
			// The controllers run in their own loop (split around the NPC-state stage), the hooks in the step's end.
			string run = SourceScanPins.Body(code, "private void RunServerStepControllers(int from, int until, ref CharacterReplicateData input, bool staged)");
			string finish = SourceScanPins.Body(code, "private void FinishServerStep(uint tick)");
			LogAssert.IsNotNull(run, "RunServerStepControllers must exist.");
			LogAssert.IsNotNull(finish, "FinishServerStep must exist.");
			LogAssert.IsTrue(run.Contains(".OnReplicate(ref input, ServerStepState"), "each controller steps with the server's input");
			LogAssert.IsTrue(finish.Contains("RunServerTickHooks();"), "then pushes to observers");
			LogAssert.IsTrue(finish.Contains("TicksUntilControllersDue(tick)") && body.Contains("CanSkipServerStep("),
				"a quiet NPC whose controllers have nothing due is not stepped");
			LogAssert.IsTrue(body.Contains("OnServerStepResumed(tick)"), "after a gap the controllers hear of it before they run");
			int resumed = body.IndexOf("OnServerStepResumed(tick)", System.StringComparison.Ordinal);
			int runs = body.IndexOf("RunServerStepControllers(0,", System.StringComparison.Ordinal);
			int finishes = body.IndexOf("FinishServerStep(tick);", System.StringComparison.Ordinal);
			LogAssert.IsTrue(resumed >= 0 && runs > resumed, "before, not after");
			LogAssert.IsTrue(finishes > runs, "the hooks after the controllers");
			LogAssert.IsTrue(body.Contains("nextServerStepDue =") && finish.Contains("nextServerStepDue ="), "the step tells the schedule how long it can sleep");
			int populate = body.IndexOf("PopulateInput", System.StringComparison.Ordinal);
			int skip = body.IndexOf("CanSkipServerStep(", System.StringComparison.Ordinal);
			LogAssert.IsTrue(populate >= 0 && skip > populate, "the brain's input is read before deciding, so a queued cast is never dropped");
			LogAssert.IsFalse(Regex.IsMatch(body, @"\bReplicate\("), "no FishNet replicate for an NPC");
			LogAssert.IsFalse(body.Contains("CreateReconcile") || body.Contains("Reconcile("), "no reconcile for an NPC");
			LogAssert.IsTrue(body.Contains("input.SetTick(tick)"), "its tick is the server's own, as FishNet's ownerless replicate gave it");
		}

		[Test]
		public void ObserverPushes_RunFromTheServerTickHook_NotFromTheReconcile()
		{
			string attributes = SourceScanPins.ReadCode(AttributesPath);
			string attributesReconcile = SourceScanPins.Body(attributes, "public void OnCreateReconcile(ref CharacterReconcileData reconcileData)");
			string attributesHook = SourceScanPins.Body(attributes, "public void OnServerTick()");
			LogAssert.IsFalse(attributesReconcile.Contains("MaybePushObserved"), "an NPC builds no reconcile, so no push may hang on it");
			LogAssert.IsTrue(attributesHook.Contains("MaybePushObservedResources();") && attributesHook.Contains("MaybePushObservedAttributes();"),
				"health bars and attributes reach observers from the hook");

			string buffs = SourceScanPins.ReadCode(BuffsPath);
			LogAssert.IsFalse(SourceScanPins.Body(buffs, "public void OnCreateReconcile(ref CharacterReconcileData reconcileData)").Contains("PushObservedBuffs"),
				"buff pushes do not hang on the reconcile");
			LogAssert.IsTrue(SourceScanPins.Body(buffs, "public void OnServerTick()").Contains("PushObservedBuffs();"), "buff pushes run from the hook");

			string controller = SourceScanPins.ReadCode(ControllerPath);
			string serverTick = SourceScanPins.Body(controller, "protected override void OnLateFixedUpdate(StepDelta stepDelta, SimulationContext simulationContext)");
			LogAssert.IsNotNull(serverTick, "OnLateFixedUpdate must exist.");
			LogAssert.IsTrue(serverTick.Contains("RunServerTickHooks();"), "players push from the same hook");
		}

		[Test]
		public void AnNpc_IsNeverPredictedByAnObserver()
		{
			string onStart = SourceScanPins.Body(SourceScanPins.ReadCode(ControllerPath), "public void OnStartNetwork()");
			LogAssert.IsNotNull(onStart, "OnStartNetwork must exist.");
			LogAssert.IsTrue(Regex.IsMatch(onStart, @"if \(serverDrivenInput && !IsServerStarted[^)]*ObserverPredictionEnabled\)\s*\{\s*networkSystem\.ObserverPredictionEnabled = false;"),
				"a client never predicts an NPC: its observers take the pose the server writes, never a replay of their own");
		}
	}
}
