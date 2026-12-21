using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Managers.NetworkLoop;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An NPC's buffs tell the server step when they next need it (<see cref="IServerStepTimed"/>): stepped only on those
	/// ticks, a buff ticks and expires on exactly the ticks a step every tick would give it, and the per-tick walk
	/// allocates nothing (it reads a mirror of the SortedDictionary, whose enumerator allocates).
	/// </summary>
	[TestFixture]
	public class BuffServerStepDueTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
		private const float TickDelta30 = 1f / 30f;
		private const uint ApplyTick = 100u;

		private readonly List<GameObject> gameObjects = new List<GameObject>();
		private readonly List<BaseBuffTemplate> templates = new List<BaseBuffTemplate>();

		/// <summary>The tick the test is stepping, read by the recording template.</summary>
		private static uint clock;

		/// <summary>(character, tick) of every periodic effect fired.</summary>
		private static readonly List<(ICharacter Target, uint Tick)> fired = new List<(ICharacter, uint)>();

		[TearDown]
		public void TearDown()
		{
			fired.Clear();
			for (int i = 0; i < templates.Count; ++i)
			{
				templates[i].RemoveFromCache();
				Object.DestroyImmediate(templates[i]);
			}
			templates.Clear();
			for (int i = 0; i < gameObjects.Count; ++i)
			{
				if (gameObjects[i] != null)
				{
					Object.DestroyImmediate(gameObjects[i]);
				}
			}
			gameObjects.Clear();
		}

		[Test]
		public void SteppedOnlyWhenDue_BuffsTickAndExpireOnTheSameTicks_AsSteppedEveryTick()
		{
			RecordingBuff slow = MakeTemplate("Slow", duration: 10f, tickRate: 3f);
			RecordingBuff fast = MakeTemplate("Fast", duration: 4f, tickRate: 1f);
			RecordingBuff plain = MakeTemplate("Plain", duration: 7f, tickRate: 0f);

			var referenceCharacter = new StubCharacter();
			var scheduledCharacter = new StubCharacter();
			BuffController reference = MakeController("Reference", referenceCharacter);
			BuffController scheduled = MakeController("Scheduled", scheduledCharacter);
			foreach (BuffController controller in new[] { reference, scheduled })
			{
				controller.ApplyAuthoritative(slow, ApplyTick);
				controller.ApplyAuthoritative(fast, ApplyTick);
				controller.ApplyAuthoritative(plain, ApplyTick);
				Pushed(controller);
			}

			var referenceCounts = new List<int>();
			var scheduledCounts = new List<int>();
			uint next = ApplyTick + 1u;
			int scheduledSteps = 0;
			for (uint tick = ApplyTick + 1u; tick <= ApplyTick + 400u; tick++)
			{
				clock = tick;
				reference.Tick(tick);
				Pushed(reference);
				if (tick == next)
				{
					scheduledSteps++;
					scheduled.Tick(tick);
					Pushed(scheduled);
					uint due = scheduled.TicksUntilServerStepDue(tick);
					next = due == ServerStepDue.Never ? 0u : tick + Math.Max(1u, due);
				}
				referenceCounts.Add(reference.Buffs.Count);
				scheduledCounts.Add(scheduled.Buffs.Count);
			}

			CollectionAssert.AreEqual(Ticks(referenceCharacter), Ticks(scheduledCharacter), "every periodic effect on the same tick");
			LogAssert.IsTrue(Ticks(referenceCharacter).Count > 5, "the script did tick");
			CollectionAssert.AreEqual(referenceCounts, scheduledCounts, "every buff leaves on the same tick");
			LogAssert.AreEqual(0, scheduled.Buffs.Count, "all three ran out");
			LogAssert.IsTrue(scheduledSteps < 20, $"stepped {scheduledSteps} times in 400 ticks");
		}

		[Test]
		public void AnUnpushedChange_IsDueNow_AndNoBuffsIsNeverDue()
		{
			BuffController controller = MakeController("Dirty", new StubCharacter());
			LogAssert.AreEqual(ServerStepDue.Never, controller.TicksUntilServerStepDue(ApplyTick));
			controller.ApplyAuthoritative(MakeTemplate("Dirty", 5f, 1f), ApplyTick);
			LogAssert.AreEqual(ServerStepDue.Now, controller.TicksUntilServerStepDue(ApplyTick), "the strip is owed a push");
			Pushed(controller);
			LogAssert.AreEqual(30u, controller.TicksUntilServerStepDue(ApplyTick), "then its first periodic tick, a second on");
		}

		[Test]
		public void ABuffLanding_WakesTheBoundNpc()
		{
			BuffController controller = MakeController("Wake", new StubCharacter());
			var waker = new CountingWaker();
			controller.BindServerStep(waker);
			controller.ApplyAuthoritative(MakeTemplate("Wake", 5f, 1f), ApplyTick);
			LogAssert.IsTrue(waker.Wakes > 0, "a buff landing on a sleeping NPC wakes it");
			controller.BindServerStep(null);
			int wakes = waker.Wakes;
			controller.Remove(FirstKey(controller));
			LogAssert.AreEqual(wakes, waker.Wakes, "unbound, nothing is woken");
		}

		[TestCase(1000u, 1200u, 1100u, TestName = "A buff renewed past its observers' countdown is due before that countdown empties")]
		[TestCase(1000u, 1102u, 1100u, TestName = "A buff within the margin of what observers hold is never due for a lapse")]
		[TestCase(1000u, NetworkLoopManager.UnsetTick, 1100u, TestName = "A buff made permanent is due before its observers' countdown empties")]
		[TestCase(1000u, 1200u, NetworkLoopManager.UnsetTick, TestName = "A buff observers hold as permanent never lapses")]
		public void TheLapseDueTick_IsTheFirstTickTheLapseRuleFires(uint from, uint serverExpiry, uint observerExpiry)
		{
			const uint margin = 4u;
			uint due = BuffController.ObservedLapseTicksUntilDue(from, serverExpiry, observerExpiry, margin);
			uint first = ServerStepDue.Never;
			for (uint t = from; t < from + 400u; t++)
			{
				if (BuffController.ObservedRenewalNeedsPush(t, serverExpiry, observerExpiry, margin))
				{
					first = t - from;
					break;
				}
			}
			LogAssert.AreEqual(first, due);
		}

		[Test]
		public void TheStepWalk_AndTheDueQuery_AllocateNothing_OnceWarm()
		{
			BuffController controller = MakeController("Alloc", new StubCharacter());
			controller.ApplyAuthoritative(MakeTemplate("AllocA", 60f, 5f), ApplyTick);
			controller.ApplyAuthoritative(MakeTemplate("AllocB", 60f, 7f), ApplyTick);
			controller.ApplyAuthoritative(MakeTemplate("AllocC", 60f, 0f), ApplyTick);
			Pushed(controller);
			uint tick = ApplyTick + 1u;
			// Warm: the mirror is built on the first walk after the set changed.
			controller.Tick(tick);
			controller.TicksUntilServerStepDue(tick);

			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 100; i++)
			{
				++tick;
				controller.TicksUntilServerStepDue(tick);
				controller.Tick(tick);
			}
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
			LogAssert.AreEqual(0L, bytes, "no SortedDictionary enumerator (a Stack each time) on the per-tick path");
		}

		private static int FirstKey(BuffController controller)
		{
			foreach (int key in controller.Buffs.Keys)
			{
				return key;
			}
			return 0;
		}

		private static List<uint> Ticks(ICharacter character)
		{
			var ticks = new List<uint>();
			foreach ((ICharacter target, uint tick) in fired)
			{
				if (ReferenceEquals(target, character))
				{
					ticks.Add(tick);
				}
			}
			return ticks;
		}

		/// <summary>What the server's OnServerTick push leaves: nothing structural owed.</summary>
		private static void Pushed(BuffController controller)
		{
			typeof(BuffController).GetField("observedBuffsDirty", Private).SetValue(controller, false);
		}

		private RecordingBuff MakeTemplate(string name, float duration, float tickRate)
		{
			RecordingBuff template = ScriptableObject.CreateInstance<RecordingBuff>();
			template.name = "BuffServerStepDue_" + name;
			template.Duration = duration;
			template.TickRate = tickRate;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		/// <summary>An unspawned controller on <paramref name="character"/>, ticking at 30 Hz from <see cref="ApplyTick"/>.</summary>
		private BuffController MakeController(string name, ICharacter character)
		{
			GameObject go = new GameObject("BuffServerStepDue_" + name);
			gameObjects.Add(go);
			BuffController controller = go.AddComponent<BuffController>();
			typeof(BuffController).GetField("tickDelta", Private).SetValue(controller, TickDelta30);
			typeof(BuffController).GetField("lastReplicateTick", Private).SetValue(controller, ApplyTick);
			typeof(BuffController).GetField("hasSeenFirstReplicate", Private).SetValue(controller, true);
			controller.InitializeOnce(character);
			return controller;
		}

		private sealed class CountingWaker : IServerStepWaker
		{
			public int Wakes;
			public void WakeServerStep() => ++Wakes;
		}

		/// <summary>A template that records the character and tick of each periodic effect, with no other effect.</summary>
		private sealed class RecordingBuff : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public override void OnApplyStack(Buff buff, ICharacter target) { }
			public override void OnRemoveStack(Buff buff, ICharacter target) { }
			public override void OnTick(Buff buff, ICharacter target) => fired.Add((target, clock));
			public override GameObject OnApplyFX(Buff buff, ICharacter target) => null;
			public override void OnRemoveFX(GameObject fxInstance, ICharacter target) { }
		}
	}
}
