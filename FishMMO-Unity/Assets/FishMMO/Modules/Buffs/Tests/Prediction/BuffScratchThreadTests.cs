using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Buff work of two scene copies on two threads: the shields a hit empties, and the event data a tick hands its triggers,
	/// are each thread's own, though both use the same templates; and a tick inside a tick leaves the outer one's data alone.
	/// </summary>
	[TestFixture]
	public class BuffScratchThreadTests
	{
		private const float TickDelta30 = 1f / 30f;

		private readonly List<BaseBuffTemplate> templates = new List<BaseBuffTemplate>();
		private HookedTickEvent tickEvent;

		[SetUp]
		public void SetUp()
		{
			tickEvent = ScriptableObject.CreateInstance<HookedTickEvent>();
			tickEvent.name = "BuffScratchThread_Event";
			tickEvent.AddToCache(tickEvent.name);
		}

		[TearDown]
		public void TearDown()
		{
			foreach (BaseBuffTemplate template in templates)
			{
				template.RemoveFromCache();
				UnityEngine.Object.DestroyImmediate(template);
			}
			templates.Clear();
			tickEvent.RemoveFromCache();
			UnityEngine.Object.DestroyImmediate(tickEvent);
		}

		[Test]
		public void HitsOnTwoThreads_EachRemoveTheirOwnEmptiedShields()
		{
			const int rounds = 200;
			DamageNegationBuffTemplate[] shields = { MakeShield("A", 50), MakeShield("B", 30), MakeShield("C", 20) };
			var barrier = new Barrier(2);

			// Built here: making a buff looks its template up.
			var defenders = new StubCharacter[2, rounds];
			for (int side = 0; side < 2; side++)
			{
				for (int i = 0; i < rounds; i++)
				{
					var buffs = new ListedBuffs(barrier);
					foreach (DamageNegationBuffTemplate shield in shields)
					{
						buffs.Buffs[shield.ID] = new Buff(shield.ID, 100u, TickDelta30);
					}
					defenders[side, i] = new StubCharacter { ID = side * 1000 + i + 1, Behaviour = buffs };
				}
			}

			var survived = new int[2, rounds];
			RunTwo(side =>
			{
				for (int i = 0; i < rounds; i++)
				{
					// Empties all three. Each removal waits for the other thread's, so both lists are being walked at once.
					survived[side, i] = DamageMitigation.Negate(defenders[side, i], null, 100 + side, mutate: true);
				}
			});

			for (int side = 0; side < 2; side++)
			{
				for (int i = 0; i < rounds; i++)
				{
					var buffs = (ListedBuffs)defenders[side, i].Behaviour;
					Assert.AreEqual(side, survived[side, i], "what three shields of 100 leave of the hit");
					Assert.AreEqual(0, buffs.Buffs.Count, $"side {side} round {i}: every emptied shield is gone");
					Assert.AreEqual(3, buffs.Removed, $"side {side} round {i}: each removed once");
				}
			}
		}

		[Test]
		public void TicksOfOneTemplateOnTwoThreads_HandTheirTriggersTheirOwnBuff()
		{
			const int rounds = 200;
			TickingBuff template = MakeTicking("Shared");
			var barrier = new Barrier(2);
			var targets = new StubCharacter[2];
			var buffs = new Buff[2];
			for (int side = 0; side < 2; side++)
			{
				targets[side] = new StubCharacter { ID = side + 1 };
				buffs[side] = Ticked(template, targets[side]);
			}

			int wrong = 0;
			int ran = 0;
			tickEvent.OnExecute = data =>
			{
				Buff before = ((BuffEventData)data).Buff;
				ICharacter target = data.TargetCharacter;
				Meet(barrier);
				// The other thread has set its own by now.
				if (!ReferenceEquals(before, ((BuffEventData)data).Buff) || !ReferenceEquals(target, data.TargetCharacter) ||
					!ReferenceEquals(before, buffs[target.ID - 1]))
				{
					Interlocked.Increment(ref wrong);
				}
				Interlocked.Increment(ref ran);
				Meet(barrier);
			};
			RunTwo(side =>
			{
				for (int i = 0; i < rounds; i++)
				{
					template.RunTickEvents(buffs[side], targets[side]);
				}
			});

			LogAssert.AreEqual(rounds * 2, ran);
			LogAssert.AreEqual(0, wrong);
		}

		[Test]
		public void ATickInsideATick_LeavesTheOuterTicksDataAlone()
		{
			TickingBuff outerTemplate = MakeTicking("Outer");
			TickingBuff innerTemplate = MakeTicking("Inner");
			var outerTarget = new StubCharacter { ID = 1 };
			var innerTarget = new StubCharacter { ID = 2 };
			Buff outer = Ticked(outerTemplate, outerTarget);
			Buff inner = Ticked(innerTemplate, innerTarget);

			var seen = new List<Buff>();
			tickEvent.OnExecute = data =>
			{
				seen.Add(((BuffEventData)data).Buff);
				if (seen.Count == 1)
				{
					innerTemplate.RunTickEvents(inner, innerTarget);
					// The same template again, from inside its own tick.
					outerTemplate.RunTickEvents(inner, innerTarget);
					LogAssert.AreSame(outer, ((BuffEventData)data).Buff, "the outer tick's buff");
					LogAssert.AreSame(outerTarget, data.TargetCharacter, "and its target");
				}
			};
			outerTemplate.RunTickEvents(outer, outerTarget);
			outerTemplate.RunTickEvents(outer, outerTarget);
			CollectionAssert.AreEqual(new[] { outer, inner, inner, outer }, seen);
		}

		/// <summary>Runs <paramref name="work"/> for sides 0 and 1, each on its own thread, and fails with what either threw.</summary>
		private static void RunTwo(Action<int> work)
		{
			var failures = new List<Exception>();
			var threads = new Thread[2];
			for (int i = 0; i < 2; i++)
			{
				int side = i;
				threads[i] = new Thread(() =>
				{
					try
					{
						work(side);
					}
					catch (Exception ex)
					{
						lock (failures)
						{
							failures.Add(ex);
						}
					}
				});
			}
			threads[0].Start();
			threads[1].Start();
			threads[0].Join();
			threads[1].Join();
			CollectionAssert.IsEmpty(failures);
		}

		/// <summary>Waits for the other thread; a failure there must not hang the run.</summary>
		private static void Meet(Barrier barrier)
		{
			if (!barrier.SignalAndWait(10000))
			{
				throw new TimeoutException("The other thread stopped.");
			}
		}

		/// <summary>A buff on its server's first pass over a tick: the one pass whose events fire.</summary>
		private static Buff Ticked(BaseBuffTemplate template, ICharacter target)
		{
			var buff = new Buff(template.ID, 100u, TickDelta30);
			buff.TryTick(target, 100u, TickDelta30, false, true);
			return buff;
		}

		private DamageNegationBuffTemplate MakeShield(string name, int amount)
		{
			DamageNegationBuffTemplate shield = ScriptableObject.CreateInstance<DamageNegationBuffTemplate>();
			shield.Mode = DamageNegationMode.Absorb;
			shield.Amount = amount;
			shield.RequiresFacing = false;
			shield.Duration = 10f;
			return Keep(shield, name);
		}

		private TickingBuff MakeTicking(string name)
		{
			TickingBuff template = ScriptableObject.CreateInstance<TickingBuff>();
			template.Duration = 10f;
			template.TickRate = 1f;
			template.OnTickEvents = new List<BuffTickEvent> { tickEvent };
			return Keep(template, name);
		}

		private T Keep<T>(T template, string name) where T : BaseBuffTemplate
		{
			template.name = "BuffScratchThread_" + name;
			template.AddToCache(template.name);
			templates.Add(template);
			return template;
		}

		private sealed class TickingBuff : BaseBuffTemplate
		{
			public override void OnApply(Buff buff, ICharacter target) { }
			public override void OnRemove(Buff buff, ICharacter target) { }
			public void RunTickEvents(Buff buff, ICharacter target) => InvokeTickEvents(buff, target);
		}

		private sealed class HookedTickEvent : BuffTickEvent
		{
			public Action<EventData> OnExecute;

			public override void Execute(EventData eventData) => OnExecute(eventData);
		}

		/// <summary>A plain dictionary of buffs whose removals wait for the other thread's.</summary>
		private sealed class ListedBuffs : IBuffController
		{
			private readonly Barrier barrier;
			public int Removed;

			public ListedBuffs(Barrier barrier)
			{
				this.barrier = barrier;
			}

			public SortedDictionary<int, Buff> Buffs { get; } = new SortedDictionary<int, Buff>();

			public void Remove(int buffID)
			{
				Meet(barrier);
				if (Buffs.Remove(buffID))
				{
					Removed++;
				}
				Meet(barrier);
			}

			public ICharacter Character => null;
			public bool Initialized => true;
			public List<Trigger> OnBuffApplyTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnBuffRemoveTriggers { get; } = new List<Trigger>();
			public bool SimulatesBuffEffects => true;
			public IReadOnlyList<ObservedBuffEntry> ObservedBuffs { get; } = new List<ObservedBuffEntry>();
			public bool HasBuff(int templateID) => Buffs.ContainsKey(templateID);
			public void ApplyTemplate(IBuffTemplateInfo template, PredictionTick currentTick, ICharacter caster = null) { }
			public void CaptureObserved(List<ObservedBuffEntry> into) { }
			public bool TryDismissByPlayer(int templateID) => false;
			public void MarkBuffStateDirty() { }
			public void InitializeOnce(ICharacter character) { }
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }
			public uint GetCurrentDomainTick() => 100u;
			public void Tick(uint currentTick) { }
			public void Apply(BaseBuffTemplate template, PredictionTick currentTick, ICharacter caster = null) { }
			public void ApplyAuthoritative(BaseBuffTemplate template, uint serverTick, ICharacter caster = null) { }
			public uint ResolveAuthoritativeTick(uint serverTick) => serverTick;
			public void Apply(Buff buff, bool suppressFX = false) { }
			public void RemoveRandom(DeterministicRNG rng, bool includeBuffs = false, bool includeDebuffs = false) { }
			public void RemoveAll(bool ignoreInvokeRemove = false, bool includePermanent = false, bool preserveFX = false) { }
			public BuffReconcileEntry[] CreateReconcileSnapshot() => null;
			public void RestoreFromReconcile(BuffReconcileEntry[] entries, uint reconcileTick) { }
		}
	}
}
