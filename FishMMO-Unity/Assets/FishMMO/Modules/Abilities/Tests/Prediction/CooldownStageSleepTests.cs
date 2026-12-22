using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The cooldown controller's sleep on the server's batched player step (<see cref="PlayerStateWake"/>): it sleeps only
	/// from a hand-off the stage takes, never before the first replicate or without an entity for the stage to step, and
	/// every change to its cooldowns from outside, and every replicate, wakes it.
	/// </summary>
	[TestFixture]
	public class CooldownStageSleepTests
	{
		private const BindingFlags PrivateInstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;

		private GameObject host;
		private CooldownController controller;
		private uint[] until;
		private byte[] inputs;

		[SetUp]
		public void SetUp()
		{
			host = new GameObject("CooldownStageSleep");
			controller = host.AddComponent<CooldownController>();
			typeof(CooldownController).GetField("cachedTickDelta", PrivateInstanceFlags).SetValue(controller, 1f / 30f);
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

		/// <summary>Puts the controller to sleep the way a hand-off does.</summary>
		private void Sleep()
		{
			new PlayerStateWake(until, inputs, 0).SleepUntil(PlayerStateWake.NoDueTick);
			LogAssert.IsTrue(controller.IsAsleepOnStage, "asleep");
		}

		[Test]
		public void BeforeTheFirstReplicate_OrWithoutAnEntity_ItNeitherHandsOverNorSleeps()
		{
			LogAssert.IsFalse(controller.HandOffToStage(100u, false), "no replicate yet: cooldowns added before it still need translating");
			LogAssert.IsFalse(controller.IsAsleepOnStage, "and it stays awake");

			typeof(CooldownController).GetField("lastReplicateTick", PrivateInstanceFlags).SetValue(controller, 99u);
			LogAssert.IsFalse(controller.HandOffToStage(NetworkLoopManager.UnsetTick, false), "no tick to record");
			LogAssert.IsFalse(controller.HandOffToStage(100u, false), "no entity for the stage to expire its cooldowns on");
			LogAssert.IsFalse(controller.IsAsleepOnStage, "so it runs its own replicate, awake");
			LogAssert.AreEqual(99u, (uint)typeof(CooldownController).GetField("lastReplicateTick", PrivateInstanceFlags).GetValue(controller),
				"and a refused hand-off records nothing");
		}

		[Test]
		public void AddingACooldown_WakesIt()
		{
			Sleep();
			controller.AddCooldown(55L, new CooldownInstance(300u, 30u, 1f / 30f));
			LogAssert.IsFalse(controller.IsAsleepOnStage, "an added cooldown wakes it");
		}

		[Test]
		public void RemovingACooldown_WakesIt()
		{
			controller.AddCooldown(55L, new CooldownInstance(300u, 30u, 1f / 30f));
			Sleep();
			controller.RemoveCooldown(55L);
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a removed cooldown wakes it");
		}

		[Test]
		public void ClearingTheCooldowns_WakesIt()
		{
			controller.AddCooldown(55L, new CooldownInstance(300u, 30u, 1f / 30f));
			Sleep();
			controller.Clear();
			LogAssert.IsFalse(controller.IsAsleepOnStage, "a clear wakes it");
		}

		[Test]
		public void AReconcileThatChangesThem_WakesIt_AndOneThatDoesNotLeavesItAsleep()
		{
			CooldownReconcileEntry[] entries =
			{
				new CooldownReconcileEntry { AbilityID = 101L, StartTick = 200u, DurationTicks = 30u },
			};
			controller.RestoreFromReconcile(entries);
			Sleep();
			controller.RestoreFromReconcile(entries);
			LogAssert.IsTrue(controller.IsAsleepOnStage, "the same cooldowns change nothing");

			controller.RestoreFromReconcile(new[]
			{
				new CooldownReconcileEntry { AbilityID = 101L, StartTick = 210u, DurationTicks = 30u },
			});
			LogAssert.IsFalse(controller.IsAsleepOnStage, "different ones wake it");
		}

		/// <summary>The paths that need a spawned object (a replicate, a reset, the server's cooldowns arriving) are pinned in the source.</summary>
		[TestCase("public void OnReplicate(ref CharacterReplicateData input, ReplicateState state)", "WakeFromStage();")]
		[TestCase("public override void ResetState(bool asServer)", "stageWake?.Wake();")]
		[TestCase("public void RestoreFromReconcile(IReadOnlyList<CooldownReconcileEntry> entries)", "WakeFromStage();")]
		public void EveryOtherPathFromOutside_WakesIt(string signature, string wake)
		{
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Modules/Abilities/Runtime/Ability/Cooldown/CooldownController.cs").Replace("\r\n", "\n");
			int start = source.IndexOf(signature, System.StringComparison.Ordinal);
			LogAssert.IsTrue(start >= 0, $"{signature} is where it was");
			int end = source.IndexOf("\n\t\t}\n", start, System.StringComparison.Ordinal);
			LogAssert.IsTrue(end > start && source.Substring(start, end - start).Contains(wake), $"{signature} wakes the stage sleep");
		}
	}
}
