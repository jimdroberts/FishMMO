using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using FishNet.Object.Prediction;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the reuse of ECA event data on the per-tick and per-hit paths (a region's stay, an ability object's hit, a buff's
	/// tick, a damage or heal trigger, a trigger's fan-out forks): a reused instance must be indistinguishable from the new
	/// one it replaces, and reusing it must allocate nothing.
	/// </summary>
	[TestFixture]
	public class EcaEventReuseTests
	{
		private static StubCharacter Character(long id) => new StubCharacter() { ID = id };

		/// <summary>An event whose every reset-able field has been dirtied, as the triggers run with it would leave it.</summary>
		private static void Dirty(EventData eventData)
		{
			eventData.Add(new SingleTargetEventData(Character(90)));
			eventData.ConditionFilter = _ => false;
			eventData.TargetCharacter = Character(91);
			eventData.RNG = new DeterministicRNG(1234);
			eventData.IndependentRNG(7).Next();
		}

		[Test]
		public void RegionEventData_Reused_MatchesNew()
		{
			StubCharacter first = Character(1);
			StubCharacter second = Character(2);
			var reused = new RegionEventData(first, null, true);
			Dirty(reused);

			reused.Reuse(second, null, false);
			var fresh = new RegionEventData(second, null, false);

			LogAssert.AreSame(fresh.Initiator, reused.Initiator);
			LogAssert.AreEqual(fresh.IsReconciling, reused.IsReconciling);
			LogAssert.IsNull(reused.TargetCharacter, "no target carried over");
			LogAssert.IsNull(reused.ConditionFilter, "no condition filter carried over");
			LogAssert.IsFalse(reused.HasExplicitRNG, "no RNG carried over");
			LogAssert.IsFalse(reused.Contains<SingleTargetEventData>(), "no payload carried over");
			LogAssert.IsTrue(reused.TryGet(out RegionEventData self) && ReferenceEquals(self, reused), "still registered under its own type");
			LogAssert.AreEqual(fresh.IndependentRNG(7).Next(), reused.IndependentRNG(7).Next(),
				"its derived streams restart exactly as a new event's do");
		}

		private class FirstPayload : EventData { public FirstPayload() : base(null) { } }
		private sealed class DerivedPayload : FirstPayload { }
		private sealed class Payload<T> : EventData { public Payload() : base(null) { } }

		/// <summary>
		/// Sub-payloads are held one per concrete type: a second of a type takes the first's place, the exact type is found
		/// before one derived from it, and any number are held.
		/// </summary>
		[Test]
		public void Payloads_AreHeldOnePerType_AndFoundByExactTypeFirst()
		{
			var carrier = new EventData(Character(1));
			LogAssert.IsTrue(carrier.TryGet(out EventData self) && ReferenceEquals(self, carrier), "its own payload");
			LogAssert.IsFalse(carrier.TryGet(out FirstPayload none) || none != null, "none of that type");

			var derived = new DerivedPayload();
			carrier.Add(derived);
			LogAssert.IsTrue(carrier.TryGet(out FirstPayload found) && ReferenceEquals(found, derived), "a derived one answers for its base");
			var exact = new FirstPayload();
			carrier.Add(exact);
			LogAssert.IsTrue(carrier.TryGet(out found) && ReferenceEquals(found, exact), "the exact type is preferred, though added later");
			var second = new FirstPayload();
			carrier.Add(second);
			LogAssert.IsTrue(carrier.TryGet(out found) && ReferenceEquals(found, second), "a second of a type replaces the first");
			LogAssert.IsTrue(carrier.TryGet(out DerivedPayload stillDerived) && ReferenceEquals(stillDerived, derived), "the other type is untouched");

			carrier.AddRange(new EventData[] { new Payload<int>(), null, new Payload<long>(), new Payload<float>(), new Payload<byte>() });
			LogAssert.IsTrue(carrier.Contains<Payload<int>>() && carrier.Contains<Payload<long>>() && carrier.Contains<Payload<float>>() &&
				carrier.Contains<Payload<byte>>() && carrier.Contains<DerivedPayload>(), "all of them are held");
			LogAssert.IsFalse(carrier.Contains<Payload<string>>(), "and no other");
		}

		/// <summary>A fork finds everything its source did, the source itself under the source's type, and nothing is left when it is handed back.</summary>
		[Test]
		public void Fork_CarriesEveryPayload_AndTheSourceUnderItsOwnType()
		{
			var source = new TickEventData(Character(1), new PredictionTick(5u), false);
			var payload = new FirstPayload();
			source.Add(payload);

			EventData fork = source.Fork(null, Character(2));
			LogAssert.IsTrue(fork.TryGet(out TickEventData tick) && ReferenceEquals(tick, source), "the source, under its type");
			LogAssert.IsTrue(fork.TryGet(out FirstPayload carried) && ReferenceEquals(carried, payload), "its payload");

			EventData again = fork.Fork(null, Character(3));
			LogAssert.IsTrue(again.TryGet(out TickEventData tickAgain) && ReferenceEquals(tickAgain, source), "through a second fork");
			LogAssert.IsTrue(again.TryGet(out EventData sameType) && ReferenceEquals(sameType, fork),
				"under the type both share, the one merged in");

			EventData rented = source.RentFork(null, Character(4));
			EventData.ReturnFork(rented);
			EventData next = new EventData(Character(5)).RentFork(null, Character(6));
			LogAssert.IsFalse(next.Contains<FirstPayload>() || next.Contains<TickEventData>(), "nothing carried into the next use");
			EventData.ReturnFork(next);
		}

		[Test]
		public void TickEventData_Reused_MatchesNew()
		{
			StubCharacter character = Character(3);
			var reused = new TickEventData(Character(4), new PredictionTick(5u), true) { ReapplyOnly = true };
			Dirty(reused);

			reused.ReuseServerTick(character, 77u);
			var server = new TickEventData(character, 77u);
			LogAssert.AreEqual(server.Tick.Value, reused.Tick.Value);
			LogAssert.AreEqual(server.IsReplicateTick, reused.IsReplicateTick);
			LogAssert.AreEqual(server.IsReplay, reused.IsReplay);
			LogAssert.AreEqual(server.ReapplyOnly, reused.ReapplyOnly);
			LogAssert.AreSame(character, reused.Initiator);

			reused.Reuse(character, new PredictionTick(88u));
			var replicate = new TickEventData(character, new PredictionTick(88u));
			LogAssert.AreEqual(replicate.Tick.Value, reused.Tick.Value);
			LogAssert.AreEqual(replicate.IsReplicateTick, reused.IsReplicateTick);
			LogAssert.AreEqual(replicate.IsReplay, reused.IsReplay);
		}

		[Test]
		public void DamageAndHealEventData_Reused_MatchNew()
		{
			StubCharacter attacker = Character(5);
			StubCharacter defender = Character(6);
			var damage = new DamageEventData(defender, attacker, 3, null);
			Dirty(damage);
			damage.Reuse(attacker, defender, 42, null);
			LogAssert.AreSame(attacker, damage.Initiator);
			LogAssert.AreSame(defender, damage.TargetCharacter);
			LogAssert.AreEqual(42, damage.Amount);
			LogAssert.IsFalse(damage.Contains<SingleTargetEventData>());

			var heal = new HealEventData(defender, attacker, 3);
			Dirty(heal);
			heal.Reuse(attacker, defender, 17);
			LogAssert.AreSame(attacker, heal.Initiator);
			LogAssert.AreSame(defender, heal.TargetCharacter);
			LogAssert.AreEqual(17, heal.Amount);
			LogAssert.IsNull(heal.ConditionFilter);
		}

		[Test]
		public void RentedFork_MatchesFork()
		{
			StubCharacter initiator = Character(8);
			var parent = new RegionEventData(initiator, null, false);
			parent.Add(new TickEventData(initiator, 12u));
			parent.RNG = new DeterministicRNG(99);
			System.Func<BaseCondition, bool> filter = _ => true;
			parent.ConditionFilter = filter;

			EventData forked = parent.Fork(null);
			EventData rented = parent.RentFork(null);
			try
			{
				LogAssert.AreSame(forked.Initiator, rented.Initiator);
				LogAssert.AreSame(forked.RNG, rented.RNG, "the parent's generator is shared, as a fork shares it");
				LogAssert.AreSame(filter, rented.ConditionFilter);
				LogAssert.IsTrue(rented.TryGet(out RegionEventData region) && ReferenceEquals(region, parent), "the parent's payload");
				LogAssert.IsTrue(rented.TryGet(out TickEventData tick) && tick.Tick.Value == 12u, "and the parent's sub-payloads");
				LogAssert.AreSame(parent.IndependentRNG(3), rented.IndependentRNG(3), "its independent streams are the parent's, as a fork's are");
			}
			finally
			{
				EventData.ReturnFork(rented);
			}
		}

		[Test]
		public void RentedFork_RentAndReturn_AllocatesNothing()
		{
			StubCharacter initiator = Character(9);
			var parent = new RegionEventData(initiator, null, false);
			parent.Add(new TickEventData(initiator, 1u));
			AllocationAssert.Nothing(() =>
			{
				EventData scoped = parent.RentFork(null);
				EventData nested = scoped.RentFork(null);
				EventData.ReturnFork(nested);
				EventData.ReturnFork(scoped);
			}, "EventData.RentFork / ReturnFork (once per selected target and per candidate on every hit)");
		}

		[Test]
		public void ReusedRegionEvent_WithTick_AllocatesNothing()
		{
			StubCharacter character = Character(10);
			var eventData = new RegionEventData(character, null, false);
			var tick = new TickEventData(character, 1u);
			uint t = 0;
			AllocationAssert.Nothing(() =>
			{
				eventData.Reuse(character, null, false);
				tick.ReuseServerTick(character, ++t);
				eventData.Add(tick);
			}, "Region.Fire's reused event data (every member of a stay region, every tick)");
		}

		// ── The fan-out walk ──────────────────────────────────────────

		/// <summary>Yields fixed targets; fills a list when asked to (an eager selector) or not (a lazy one).</summary>
		private sealed class FixedSelector : TargetSelector
		{
			public readonly List<GameObject> Targets = new List<GameObject>();
			public bool Fills;

			public override IEnumerable<GameObject> SelectTargets(EventData eventData)
			{
				for (int i = 0; i < Targets.Count; ++i)
				{
					yield return Targets[i];
				}
			}

			public override bool TryFillTargets(EventData eventData, List<GameObject> into)
			{
				if (!Fills)
				{
					return false;
				}
				into.AddRange(Targets);
				return true;
			}
		}

		[Test]
		public void TargetWalk_VisitsTheSameTargetsInOrder_FilledOrLazy()
		{
			var selector = new FixedSelector();
			selector.Targets.Add(null);
			selector.Targets.Add(null);
			selector.Targets.Add(null);
			var eventData = new EventData(Character(11));

			int lazy = 0;
			foreach (GameObject _ in TargetWalk.Of(selector, eventData))
			{
				++lazy;
			}
			selector.Fills = true;
			int filled = 0;
			foreach (GameObject _ in TargetWalk.Of(selector, eventData))
			{
				++filled;
			}
			LogAssert.AreEqual(3, lazy);
			LogAssert.AreEqual(lazy, filled);
		}

		[Test]
		public void TargetWalk_OverAFillingSelector_AllocatesNothing()
		{
			var selector = new FixedSelector() { Fills = true };
			selector.Targets.Add(null);
			selector.Targets.Add(null);
			var eventData = new EventData(Character(12));
			AllocationAssert.Nothing(() =>
			{
				foreach (GameObject target in TargetWalk.Of(selector, eventData))
				{
					System.GC.KeepAlive(target);
				}
			}, "a trigger's fan-out over a selector that fills its list (every hit with an area, cone, chain... selector)");
		}
	}
}
