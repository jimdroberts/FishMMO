using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// An NPC's cooldowns tell the server step when they next need it (<see cref="IServerStepTimed"/>): the earliest
	/// expiry, the tick the per-tick expiry walk removes it on; and that walk allocates nothing once warm (it reads a mirror
	/// of the SortedDictionary, whose enumerator allocates).
	/// </summary>
	[TestFixture]
	public class CooldownServerStepDueTests
	{
		private const BindingFlags PrivateInstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;

		private GameObject gameObject;
		private CooldownController controller;

		[SetUp]
		public void SetUp()
		{
			gameObject = new GameObject("CooldownServerStepDueTest");
			controller = gameObject.AddComponent<CooldownController>();
			typeof(CooldownController).GetField("cachedTickDelta", PrivateInstanceFlags).SetValue(controller, 1f / 30f);
			// Seeded through the reconcile path: AddCooldown's owner gate needs no spawned object either, but this matches
			// the neighbouring cooldown tests.
			controller.RestoreFromReconcile(new[]
			{
				new CooldownReconcileEntry { AbilityID = 101L, StartTick = 200u, DurationTicks = 30u },
				new CooldownReconcileEntry { AbilityID = 102L, StartTick = 200u, DurationTicks = 90u },
				new CooldownReconcileEntry { AbilityID = 7L, StartTick = 210u, DurationTicks = 45u },
			});
		}

		[TearDown]
		public void TearDown()
		{
			if (gameObject != null)
			{
				UnityEngine.Object.DestroyImmediate(gameObject);
			}
		}

		[Test]
		public void TheDueTick_IsTheEarliestExpiry_AndTheWalkRemovesItThere()
		{
			LogAssert.AreEqual(20u, controller.TicksUntilServerStepDue(210u), "101 runs out at 230");
			controller.ExpireElapsed(229u);
			LogAssert.IsTrue(controller.IsOnCooldown(101L, 229u) && controller.Cooldowns.ContainsKey(101L), "not a tick early");
			controller.ExpireElapsed(230u);
			LogAssert.IsFalse(controller.Cooldowns.ContainsKey(101L), "removed on its due tick");
			LogAssert.AreEqual(25u, controller.TicksUntilServerStepDue(230u), "then 7, at 255");
		}

		[Test]
		public void SteppedOnlyWhenDue_CooldownsLeaveOnTheSameTicks_AsSteppedEveryTick()
		{
			var other = new GameObject("CooldownServerStepDueReference");
			try
			{
				CooldownController reference = other.AddComponent<CooldownController>();
				typeof(CooldownController).GetField("cachedTickDelta", PrivateInstanceFlags).SetValue(reference, 1f / 30f);
				reference.RestoreFromReconcile(controller.CreateReconcileSnapshot());

				uint next = 211u;
				for (uint tick = 211u; tick < 400u; tick++)
				{
					reference.ExpireElapsed(tick);
					if (tick == next)
					{
						controller.ExpireElapsed(tick);
						uint due = controller.TicksUntilServerStepDue(tick);
						next = due == ServerStepDue.Never ? 0u : tick + Math.Max(1u, due);
					}
					LogAssert.AreEqual(reference.Cooldowns.Count, controller.Cooldowns.Count, $"tick {tick}");
				}
				LogAssert.AreEqual(0, controller.Cooldowns.Count);
				LogAssert.AreEqual(ServerStepDue.Never, controller.TicksUntilServerStepDue(400u), "nothing left, nothing due");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(other);
			}
		}

		[Test]
		public void TheExpiryWalk_VisitsTheDictionaryOrder()
		{
			var order = new List<long>();
			foreach (long key in controller.Cooldowns.Keys)
			{
				order.Add(key);
			}
			controller.ExpireElapsed(211u);
			var mirror = (SortedDictionaryMirror<long, CooldownInstance>)typeof(CooldownController)
				.GetField("cooldownOrder", PrivateInstanceFlags).GetValue(controller);
			CollectionAssert.AreEqual(order, mirror.Keys);
		}

		[Test]
		public void TheExpiryWalk_AndTheDueQuery_AllocateNothing_OnceWarm()
		{
			controller.ExpireElapsed(211u);
			controller.TicksUntilServerStepDue(211u);
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (uint tick = 212u; tick < 229u; tick++)
			{
				controller.ExpireElapsed(tick);
				controller.TicksUntilServerStepDue(tick);
			}
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
			LogAssert.AreEqual(0L, bytes, "no SortedDictionary enumerator (a Stack each time) on the per-tick path");
		}

		[Test]
		public void ACooldownAdded_WakesTheBoundNpc()
		{
			var waker = new CountingWaker();
			controller.BindServerStep(waker);
			controller.AddCooldown(55L, new CooldownInstance(300u, 30u, 1f / 30f));
			LogAssert.AreEqual(1, waker.Wakes);
			controller.BindServerStep(null);
			controller.AddCooldown(56L, new CooldownInstance(300u, 30u, 1f / 30f));
			LogAssert.AreEqual(1, waker.Wakes, "unbound, nothing is woken");
		}

		private sealed class CountingWaker : IServerStepWaker
		{
			public int Wakes;
			public void WakeServerStep() => ++Wakes;
		}
	}
}
