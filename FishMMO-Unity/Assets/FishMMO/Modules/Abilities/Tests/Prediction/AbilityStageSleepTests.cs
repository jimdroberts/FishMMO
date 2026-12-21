using System;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The ability controller's sleep on the server's batched player step (<see cref="PlayerStateWake"/>): it sleeps after a
	/// batched step only when its activation is quiet (<c>AbilityActivationRules.IsQuietUntilInput</c>, proven against a
	/// model of the replicate in the Core tests), only an activation or a hit claim in the input wakes it, and every
	/// change from outside the replicate, and every step outside the batch, wakes it.
	/// </summary>
	[TestFixture]
	public class AbilityStageSleepTests
	{
		private GameObject host;
		private AbilityController controller;
		private uint[] until;
		private byte[] inputs;

		[SetUp]
		public void SetUp()
		{
			host = new GameObject("AbilityStageSleep");
			controller = host.AddComponent<AbilityController>();
			// The role a spawned part has noted before its lifecycle calls: read without a network object.
			((ICharacterPart)controller).NoteNetworkRole(false);
			until = new uint[1];
			inputs = new byte[1];
			controller.BindWake(new PlayerStateWake(until, inputs, 0));
		}

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
		}

		/// <summary>One batched step: the hand-off, then the replicate's settle for the same tick.</summary>
		private void BatchedStep(uint tick)
		{
			LogAssert.IsFalse(controller.HandOffToStage(tick, false), "the replicate still runs the step");
			controller.SettleStageSleep(tick);
		}

		private bool SleepsThrough(uint tick, PlayerStateInputWake input) =>
			PlayerStateWake.Sleeps(until[0], inputs[0], tick, (byte)input);

		[Test]
		public void AQuietBatchedStep_SleepsUntilAnActivationOrAHitClaim()
		{
			BatchedStep(100u);
			LogAssert.IsTrue(controller.IsAsleepOnStage, "nothing cast and nothing to report: asleep");
			LogAssert.IsTrue(SleepsThrough(101u, PlayerStateInputWake.None), "an input that asks for nothing does not call it");
			LogAssert.IsTrue(SleepsThrough(5_000u, PlayerStateInputWake.None), "however long the run");
			LogAssert.IsTrue(SleepsThrough(101u, PlayerStateInputWake.Equipment), "an equipment request is not its business");
			LogAssert.IsFalse(SleepsThrough(101u, PlayerStateInputWake.Activation), "an activation calls it");
			LogAssert.IsFalse(SleepsThrough(101u, PlayerStateInputWake.HitClaim), "and so does a hit claim");
		}

		[Test]
		public void AStateThatIsNotQuiet_StaysAwake()
		{
			(string field, object value)[] busy =
			{
				("currentAbilityID", 5L),
				("wasDenied", true),
				("stickyDenied", true),
				("stickyNoSpawn", true),
				("serverSpawnedNothingTick", 3u),
				("blankTicksInCast", 2),
			};
			uint tick = 200u;
			foreach ((string field, object value) in busy)
			{
				AbilityActivationFieldAccess.ResetToIdle(controller);
				BatchedStep(tick++);
				LogAssert.IsTrue(controller.IsAsleepOnStage, $"{field}: quiet before");

				LogAssert.IsTrue(AbilityActivationFieldAccess.TrySet(controller, field, value), $"{field} is an activation field");
				until[0] = PlayerStateWake.Awake;
				BatchedStep(tick++);
				LogAssert.IsFalse(controller.IsAsleepOnStage, $"{field}: a step that leaves this set keeps it awake");
			}
		}

		[Test]
		public void AStepOutsideTheBatch_WakesIt()
		{
			BatchedStep(300u);
			LogAssert.IsTrue(controller.IsAsleepOnStage, "asleep after a quiet batched step");
			// A replicate the prediction controller ran outside the batch: no hand-off came before it.
			controller.SettleStageSleep(301u);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a step that was not batched cannot leave it asleep");
		}

		[Test]
		public void AReplicateOfAnotherTick_WakesIt_AndSpendsTheHandOff()
		{
			LogAssert.IsFalse(controller.HandOffToStage(400u, false), "the replicate runs the step");
			controller.SettleStageSleep(399u);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a replay of an earlier tick is not the batched step");
			controller.SettleStageSleep(400u);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "and the hand-off was spent by the replicate that followed it");
		}

		[Test]
		public void WithoutABoundWake_NothingSleeps()
		{
			controller.BindWake(null);
			LogAssert.IsFalse(controller.HandOffToStage(500u, false), "the replicate runs the step");
			controller.SettleStageSleep(500u);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a controller the prediction controller has not bound is called every tick");
		}

		[Test]
		public void AChangeFromOutside_WakesIt()
		{
			BatchedStep(600u);
			LogAssert.IsTrue(controller.IsAsleepOnStage, "asleep");
			controller.NoteActivationChanged();
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a change from outside the replicate wakes it");
		}

		[Test]
		public void TheServerInterruptingAPlayer_WakesIt()
		{
			BatchedStep(700u);
			LogAssert.IsTrue(controller.IsAsleepOnStage, "asleep");
			// The direct path (CombatAudit2Tests): the server cancels a player's cast where it stands.
			controller.Interrupt(isServerStarted: true, hasInputAuthority: false);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a cancel from outside wakes it");
		}

		[Test]
		public void APublishedStateFollowsTheController()
		{
			LogAssert.IsTrue(AbilityActivationFieldAccess.TrySet(controller, "stickyDenied", true), "set");
			LogAssert.IsTrue(controller.ActivationState.StickyDenied, "the copy reads the controller's own state");
			LogAssert.AreEqual(-1, controller.ActivationState.ConsumableSlot, "a fresh controller holds no slot");
		}

		/// <summary>
		/// Each change the controller takes from outside its replicate wakes it. The paths that need a spawned object to
		/// run (a reset, a reconcile, a spawn payload, a cast or consumable the server queues) are pinned in the source.
		/// </summary>
		[TestCase("AbilityController.cs", "public override void ResetState(bool asServer)")]
		[TestCase("AbilityController.cs", "public void OnReconcile(CharacterReconcileData rd, Channel channel)")]
		[TestCase("AbilityController.cs", "public void OnReplicate(ref CharacterReplicateData input, ReplicateState state, Channel channel)")]
		[TestCase("AbilityController.Networking.cs", "public override void ReadPayload(NetworkConnection conn, Reader reader)")]
		[TestCase("AbilityController.Activation.cs", "internal void Cancel(ReplicateState state = ReplicateState.Invalid, bool suppressCancelEvent = false)")]
		[TestCase("AbilityController.Activation.cs", "public void ActivateConsumable(Item item)")]
		[TestCase("AbilityController.Activation.cs", "public bool Activate(long referenceID, bool isHeld)")]
		public void EveryPathFromOutsideTheReplicate_WakesIt(string file, string signature)
		{
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Abilities/Runtime/Ability/" + file).Replace("\r\n", "\n");
			int start = source.IndexOf(signature, StringComparison.Ordinal);
			LogAssert.IsTrue(start >= 0, $"{signature} is in {file}");
			int end = source.IndexOf("\n\t\t}\n", start, StringComparison.Ordinal);
			LogAssert.IsTrue(end > start, $"{signature} has a body");
			string body = source.Substring(start, end - start);
			bool wakes = body.Contains("NoteActivationChanged();") || body.Contains("SettleStageSleep(");
			LogAssert.IsTrue(wakes, $"{signature} wakes the stage sleep");
		}
	}
}
