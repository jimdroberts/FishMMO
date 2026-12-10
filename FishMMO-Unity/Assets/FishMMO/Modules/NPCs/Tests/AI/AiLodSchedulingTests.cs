using System;
using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The AI LOD pass and brain scheduling on Core tier tables: the pure rules (<see cref="BrainSchedule"/>), the pass
	/// (<see cref="AiLodSystem"/>) on plain Core data, and that the one-gate schedule thinks on exactly the ticks the
	/// brain's own counters did.
	/// </summary>
	[TestFixture]
	public class AiLodSchedulingTests
	{
		// --- The schedule against the brain's own counters ---------------------------------------

		/// <summary>
		/// The ticks a brain prepared on host tick 0 ran its pipeline on, by the counters
		/// <see cref="AIController.Tick"/> keeps: <c>aiTickCounter</c> from <c>staggerID % T</c>, the AI tick index, and the
		/// LOD gate <c>(index + ResolveLodPhase) % interval</c>.
		/// </summary>
		private static List<long> CounterThinkTicks(int stagger, int ticksPerAiUpdate, int interval, long ticks)
		{
			var thinks = new List<long>();
			int counter = ticksPerAiUpdate > 1 ? stagger % ticksPerAiUpdate : 0;
			uint aiTickIndex = 0;
			for (long tick = 1; tick <= ticks; tick++)
			{
				counter++;
				if (counter < ticksPerAiUpdate)
				{
					continue;
				}
				counter = 0;
				aiTickIndex++;
				if (interval > 1 && ((aiTickIndex + (uint)AIController.ResolveLodPhase(stagger, ticksPerAiUpdate)) % (uint)interval) != 0)
				{
					continue;
				}
				thinks.Add(tick);
			}
			return thinks;
		}

		[Test]
		public void TheOneGate_ThinksOnExactlyTheTicksTheBrainsCountersDid()
		{
			int[] ticksPerAi = { 1, 2, 3, 4, 5 };
			int[] intervals = { 1, 2, 3, 10, 40 };
			for (int n = 0; n < 300; n++)
			{
				int stagger = (int)(AIController.MixIdentity(-1000 - 12 * n) & 0x7FFFFFFFU);
				foreach (int t in ticksPerAi)
				{
					foreach (int interval in intervals)
					{
						long horizon = t * interval * 4L + 7;
						List<long> expected = CounterThinkTicks(stagger, t, interval, horizon);
						var actual = new List<long>();
						for (long tick = 1; tick <= horizon; tick++)
						{
							if (BrainSchedule.IsDue(tick, stagger, t * interval))
							{
								actual.Add(tick);
							}
						}
						Assert.AreEqual(expected, actual, $"stagger {stagger}, {t} ticks per AI tick, interval {interval}");
					}
				}
			}
		}

		[TestCase(1f / 30f)]
		[TestCase(1f / 20f)]
		public void APopulation_SpreadsOverEveryTickOfTheCycle(float tickDelta)
		{
			// Default 8 Hz brains (4 network ticks per AI tick at 30 Hz, 3 at 20 Hz), the shipped intervals 1 / 3 / 10.
			int T = AIController.ResolveTicksPerAiUpdate(AIController.DEFAULT_AI_TICK_RATE, tickDelta);
			foreach (int interval in new[] { 1, 3, 10 })
			{
				int period = T * interval;
				int[] perTick = new int[period];
				const int population = 4000;
				for (int n = 0; n < population; n++)
				{
					int stagger = (int)(AIController.MixIdentity(-1000 - 12 * n) & 0x7FFFFFFFU);
					BrainCadence cadence = BrainSchedule.CadenceOf(stagger, T, 1, interval, interval);
					for (int tick = 0; tick < period; tick++)
					{
						if (BrainSchedule.IsDue(tick, cadence.Stagger, cadence.NearbyPeriod))
						{
							perTick[tick]++;
						}
					}
				}
				int share = population / period;
				for (int tick = 0; tick < period; tick++)
				{
					Assert.That(perTick[tick], Is.InRange(share * 0.7, share * 1.3), $"interval {interval}: tick {tick} of the cycle carries its share");
				}
			}
		}

		/// <summary>
		/// The default 8 Hz brain is every 4th tick at 30 Hz (7.5 Hz, as it always was) and every 3rd at 20 Hz (6.67 Hz):
		/// the tick count rounds up, so a slower network tick never makes brains think more often than asked.
		/// </summary>
		[Test]
		public void TheDefaultBrainRate_NeverRunsFasterThanAsked()
		{
			Assert.AreEqual(4, AIController.ResolveTicksPerAiUpdate(AIController.DEFAULT_AI_TICK_RATE, 1f / 30f), "30 Hz: 7.5 Hz brains");
			Assert.AreEqual(3, AIController.ResolveTicksPerAiUpdate(AIController.DEFAULT_AI_TICK_RATE, 1f / 20f), "20 Hz: 6.67 Hz brains, not 10");
			Assert.AreEqual(4, AIController.ResolveTicksPerAiUpdate(AIController.DEFAULT_AI_TICK_RATE, 0f), "no clock yet counts as 30 Hz");
		}

		/// <summary>
		/// An interval that divides the network tick exactly stays exact, the rest round up, and the brain never runs
		/// faster than the network tick or slower than a tenth of a hertz.
		/// </summary>
		[TestCase(7.5f, 30, 4)]
		[TestCase(10f, 30, 3)]
		[TestCase(15f, 30, 2)]
		[TestCase(30f, 30, 1)]
		[TestCase(60f, 30, 1)]
		[TestCase(6f, 30, 5)]
		[TestCase(5f, 20, 4)]
		[TestCase(10f, 20, 2)]
		[TestCase(20f, 20, 1)]
		[TestCase(8f, 20, 3)]
		[TestCase(7f, 20, 3)]
		[TestCase(0.01f, 20, 200)]
		public void TicksPerAiUpdate_RoundUp_ExceptAnExactDivision(float aiTickRate, int networkRate, int expected)
		{
			int ticks = AIController.ResolveTicksPerAiUpdate(aiTickRate, 1f / networkRate);
			Assert.AreEqual(expected, ticks);
			Assert.LessOrEqual((float)networkRate / ticks, Mathf.Max(aiTickRate, 0.1f) + 1e-3f, "never faster than asked");
		}

		[Test]
		public void TheCadence_IsTheAiTickTimesEachTiersInterval()
		{
			BrainCadence cadence = BrainSchedule.CadenceOf(12345, 4, 1, 3, 10);
			Assert.AreEqual(12345, cadence.Stagger);
			Assert.AreEqual(4, BrainSchedule.PeriodOf(cadence, BrainTier.Active));
			Assert.AreEqual(12, BrainSchedule.PeriodOf(cadence, BrainTier.Nearby));
			Assert.AreEqual(40, BrainSchedule.PeriodOf(cadence, BrainTier.Far));
			Assert.AreEqual(0, BrainSchedule.PeriodOf(cadence, BrainTier.Dormant), "Dormant never runs");
			Assert.IsFalse(BrainSchedule.IsDue(0, 0, 0), "a zero period is never due");

			BrainCadence clamped = BrainSchedule.CadenceOf(7, 0, 0, -2, 0);
			Assert.AreEqual(1, clamped.ActivePeriod, "intervals and AI ticks are at least one");
		}

		// --- Which rows do what on a tick ---------------------------------------------------------

		private static BrainLod Measured(float metres) => new BrainLod { NearestSqr = metres * metres, Measured = 1 };

		[Test]
		public void ThePlan_StepsBodiesLikeShouldRestAndShouldStepBody_AndThinksOnlyWhenDue()
		{
			const float view = 125f * 125f;
			BrainCadence cadence = BrainSchedule.CadenceOf(0, 4, 1, 3, 10);
			BrainBody live = new BrainBody { AgentParked = 0 };
			BrainBody parked = new BrainBody { AgentParked = 1 };

			BrainSchedule.Step active = BrainSchedule.Plan(BrainTier.Active, 4, cadence, Measured(10f), parked, view);
			Assert.IsTrue(active.Body && !active.Resting && active.Think && active.Period == 4, "Active: body every tick, thinks when due");
			Assert.IsFalse(BrainSchedule.Plan(BrainTier.Active, 5, cadence, Measured(10f), live, view).Think, "not due on the next tick");

			BrainSchedule.Step farSeen = BrainSchedule.Plan(BrainTier.Far, 40, cadence, Measured(120f), parked, view);
			Assert.IsTrue(farSeen.Body && !farSeen.Resting && farSeen.Think && farSeen.Period == 40, "Far within view: does not rest");

			BrainSchedule.Step farAlone = BrainSchedule.Plan(BrainTier.Far, 41, cadence, Measured(200f), live, view);
			Assert.IsTrue(farAlone.Body && farAlone.Resting && !farAlone.Think, "Far out of view: rests, its agent still steps toward parking");
			Assert.IsFalse(BrainSchedule.Plan(BrainTier.Far, 41, cadence, Measured(200f), parked, view).Body,
				"a resting body with a parked agent has nothing to step");

			BrainSchedule.Step farUnmeasured = BrainSchedule.Plan(BrainTier.Far, 41, cadence, new BrainLod { NearestSqr = float.PositiveInfinity }, parked, view);
			Assert.IsTrue(farUnmeasured.Body && !farUnmeasured.Resting, "unmeasured counts as within view: an unanswered question never lets a body stop");

			for (long tick = 0; tick < 200; tick++)
			{
				BrainSchedule.Step dormant = BrainSchedule.Plan(BrainTier.Dormant, tick, cadence, Measured(5000f), live, view);
				Assert.IsTrue(dormant.Resting && !dormant.Think, "Dormant rests and never thinks");
			}

			foreach (BrainTier tier in new[] { BrainTier.Active, BrainTier.Nearby, BrainTier.Far, BrainTier.Dormant })
			{
				foreach (bool withinView in new[] { false, true })
				{
					Assert.AreEqual(AIController.ShouldRest((AILodTier)tier, withinView), BrainSchedule.Rests(tier, withinView), $"{tier}, within view {withinView}");
				}
			}
		}

		[Test]
		public void BrainTier_HasAILodTiersOrder()
		{
			Assert.AreEqual((int)AILodTier.Active, (int)BrainTier.Active);
			Assert.AreEqual((int)AILodTier.Nearby, (int)BrainTier.Nearby);
			Assert.AreEqual((int)AILodTier.Far, (int)BrainTier.Far);
			Assert.AreEqual((int)AILodTier.Dormant, (int)BrainTier.Dormant);
		}

		[Test]
		public void TheTierRule_IsTheBrainsOwn()
		{
			AILodSettings settings = ScriptableObject.CreateInstance<AILodSettings>();
			try
			{
				BrainLodBands bands = new BrainLodBands { ActiveSqr = settings.ActiveDistanceSqr, NearbySqr = settings.NearbyDistanceSqr, FarSqr = settings.FarDistanceSqr };
				BrainLodBands none = new BrainLodBands { ActiveSqr = float.PositiveInfinity, NearbySqr = float.PositiveInfinity, FarSqr = float.PositiveInfinity };
				foreach (float metres in new[] { 0f, 39.9f, 40f, 40.1f, 99f, 100f, 101f, 299f, 300f, 301f, 5000f, float.PositiveInfinity })
				{
					float d2 = metres * metres;
					foreach (bool measured in new[] { false, true })
					{
						Assert.AreEqual((int)AIController.ResolveLodTier(settings, measured, d2), (int)BrainSchedule.Resolve(bands, measured, d2), $"{metres} m, measured {measured}");
						Assert.AreEqual((int)AIController.ResolveLodTier(null, measured, d2), (int)BrainSchedule.Resolve(none, measured, d2), $"no settings, {metres} m");
					}
				}
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(settings);
			}
		}

		// --- The pass on plain Core data ----------------------------------------------------------

		private static readonly BrainLodBands Bands = new BrainLodBands { ActiveSqr = 40f * 40f, NearbySqr = 100f * 100f, FarSqr = 300f * 300f };

		private sealed class Rig
		{
			public readonly FishMMO.Core.World World = new FishMMO.Core.World();
			public readonly ViewerFeed Feed = new ViewerFeed(16);
			public readonly AiLodState State;
			private int nextIndex;

			public Rig(int capacity = 64)
			{
				Assert.IsTrue(BrainTables.TryMakeOrFind(World, capacity, out BrainTableSet tables));
				State = new AiLodState(new AiLodPassSettings(), tables, Feed, capacity);
				Feed.Known = true;
			}

			public Entity Brain(BrainTier tier, float x, float z, int partition = 0, float y = 0f, BrainLodBands? bands = null, AIStateKind kind = AIStateKind.Idle)
			{
				Entity entity = World.Create();
				Assert.IsTrue(World.Tables.Insert(entity, State.Tables.TableFor(tier, kind)));
				World.Tables.Get<BrainState>(entity) = new BrainState { Kind = kind, Settings = -1 };
				World.Tables.Get<BrainRef>(entity) = new BrainRef { Index = nextIndex++ };
				World.Tables.Get<BrainPosition>(entity) = new BrainPosition { X = x, Y = y, Z = z, Partition = partition };
				World.Tables.Get<BrainLodBands>(entity) = bands ?? Bands;
				return entity;
			}

			public void Pass()
			{
				State.Changes.Clear();
				AiLodSystem.RunPass(State, World.Tables);
				World.Tables.Playback();
			}

			public BrainTier TierOf(Entity entity)
			{
				Assert.IsTrue(World.Tables.TryGetLocation(entity, out Table table, out _));
				return (BrainTier)State.TierOf(table);
			}

			public AIStateKind KindOf(Entity entity)
			{
				Assert.IsTrue(World.Tables.TryGetLocation(entity, out Table table, out _));
				return (AIStateKind)State.Tables.KindOf(table);
			}
		}

		[Test]
		public void ThePass_PutsEachBrainInTheTableOfItsBand()
		{
			var rig = new Rig();
			Entity near = rig.Brain(BrainTier.Dormant, 30f, 0f);
			Entity mid = rig.Brain(BrainTier.Dormant, 0f, 90f);
			Entity far = rig.Brain(BrainTier.Active, 250f, 0f);
			Entity gone = rig.Brain(BrainTier.Active, 900f, 0f);
			Entity above = rig.Brain(BrainTier.Active, 0f, 0f, y: 50f);
			rig.Feed.Add(0f, 0f, 0f, 0);
			rig.Feed.Add(2000f, 0f, 0f, 0);

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(near));
			Assert.AreEqual(BrainTier.Nearby, rig.TierOf(mid));
			Assert.AreEqual(BrainTier.Far, rig.TierOf(far));
			Assert.AreEqual(BrainTier.Dormant, rig.TierOf(gone), "nearest player 900 m away: past the Far band");
			Assert.AreEqual(BrainTier.Nearby, rig.TierOf(above), "the distance is three-dimensional, as the observer registry measured it");
			Assert.AreEqual(30f * 30f, rig.World.Tables.Get<BrainLod>(near).NearestSqr, 0.01f);
			Assert.AreEqual(1, rig.World.Tables.Get<BrainLod>(near).Measured);
			Assert.IsTrue(float.IsPositiveInfinity(rig.World.Tables.Get<BrainLod>(gone).NearestSqr), "nobody within reach");
		}

		[Test]
		public void APlayerCounts_OnlyInItsOwnSceneInstance()
		{
			var rig = new Rig();
			Entity here = rig.Brain(BrainTier.Active, 0f, 0f, partition: 0);
			Entity there = rig.Brain(BrainTier.Dormant, 0f, 0f, partition: 1);
			rig.Feed.Add(5f, 0f, 0f, 1);

			rig.Pass();

			Assert.AreEqual(BrainTier.Dormant, rig.TierOf(here), "a player in another instance of the scene is not near");
			Assert.AreEqual(BrainTier.Active, rig.TierOf(there));
		}

		[Test]
		public void Unmeasured_IsActive_AndNothingGoesDormant()
		{
			var rig = new Rig();
			Entity dormant = rig.Brain(BrainTier.Dormant, 0f, 0f);
			Entity active = rig.Brain(BrainTier.Active, 5000f, 0f);
			rig.Feed.Known = false;

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(dormant), "nothing recording: an unanswered question is not permission to suspend a brain");
			Assert.AreEqual(BrainTier.Active, rig.TierOf(active));
			Assert.AreEqual(0, rig.World.Tables.Get<BrainLod>(active).Measured);

			// Control: the same brains measured, with nobody in the scene, go Dormant.
			rig.Feed.Known = true;
			rig.Pass();
			Assert.AreEqual(BrainTier.Dormant, rig.TierOf(dormant));
			Assert.AreEqual(BrainTier.Dormant, rig.TierOf(active));
		}

		[Test]
		public void ABrainWithoutLodSettings_StaysActive()
		{
			var rig = new Rig();
			var none = new BrainLodBands { ActiveSqr = float.PositiveInfinity, NearbySqr = float.PositiveInfinity, FarSqr = float.PositiveInfinity };
			Entity brain = rig.Brain(BrainTier.Active, 0f, 0f, bands: none);
			rig.Pass();
			Assert.AreEqual(BrainTier.Active, rig.TierOf(brain), "nothing authored a throttle for it");
			Assert.AreEqual(0, rig.State.Changes.Count);
		}

		[Test]
		public void ABandPastTheReach_IsUnmeasuredWhenNobodyIsWithinIt()
		{
			var rig = new Rig();
			rig.State.Settings.MaxReach = 500f;
			var wide = new BrainLodBands { ActiveSqr = 40f * 40f, NearbySqr = 100f * 100f, FarSqr = 3000f * 3000f };
			Entity brain = rig.Brain(BrainTier.Far, 0f, 0f, bands: wide);
			rig.Feed.Add(1000f, 0f, 0f, 0);   // inside its Far band, past the reach

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(brain), "the pass did not look as far as the band: unmeasured, not Dormant");
			Assert.AreEqual(0, rig.World.Tables.Get<BrainLod>(brain).Measured);
		}

		[Test]
		public void EachTierChange_IsQueuedForTheHost_AndAStayIsNot()
		{
			var rig = new Rig();
			Entity stays = rig.Brain(BrainTier.Active, 10f, 0f);
			Entity moves = rig.Brain(BrainTier.Active, 250f, 0f);
			rig.Feed.Add(0f, 0f, 0f, 0);

			rig.State.Changes.Clear();
			AiLodSystem.RunPass(rig.State, rig.World.Tables);

			Assert.AreEqual(1, rig.State.Changes.Count);
			BrainTierChange change = rig.State.Changes[0];
			Assert.AreEqual(moves, change.Entity);
			Assert.AreEqual(rig.World.Tables.Get<BrainRef>(moves).Index, change.Index);
			Assert.AreEqual(BrainTier.Active, change.From);
			Assert.AreEqual(BrainTier.Far, change.To);
			Assert.AreEqual(BrainTier.Active, rig.TierOf(moves), "the move is queued, not made: tables never change mid-phase");
			rig.World.Tables.Playback();
			Assert.AreEqual(BrainTier.Far, rig.TierOf(moves));
			Assert.AreEqual(BrainTier.Active, rig.TierOf(stays));
		}

		[Test]
		public void OnTheSchedule_APassRunsOnlyWhenDue_AndItsMovesLandAtThePhaseEnd()
		{
			var rig = new Rig();
			rig.World.SetResource(rig.State);
			var scheduler = new SystemScheduler(rig.World);
			scheduler.Add(new AiLodSystem());
			Entity brain = rig.Brain(BrainTier.Active, 900f, 0f);
			rig.Feed.Add(0f, 0f, 0f, 0);

			scheduler.Tick(new TickContext(1, 0d, 1f / 30f, true));
			Assert.AreEqual(BrainTier.Active, rig.TierOf(brain), "no pass due: nothing measured");
			Assert.AreEqual(0, rig.State.Passes);

			rig.State.PassDue = true;
			scheduler.Tick(new TickContext(2, 0d, 1f / 30f, true));
			Assert.AreEqual(1, rig.State.Passes);
			Assert.IsFalse(rig.State.PassDue);
			Assert.AreEqual(BrainTier.Dormant, rig.TierOf(brain), "the queued move was played back between phases");
		}

		[Test]
		public void AForgottenBrain_LeavesTheGrid()
		{
			var rig = new Rig();
			Entity brain = rig.Brain(BrainTier.Active, 0f, 0f);
			rig.Pass();
			int index = rig.World.Tables.Get<BrainRef>(brain).Index;
			Assert.IsTrue(rig.State.Brains.Contains(index));
			rig.State.Forget(index);
			Assert.IsFalse(rig.State.Brains.Contains(index));
		}

		[Test]
		public void TheBrainTables_AreATierTimesAStateKind_OverOnePoolSizedForTheBrains()
		{
			var world = new FishMMO.Core.World();
			Assert.IsTrue(BrainTables.TryMakeOrFind(world, 10, out BrainTableSet set));
			Assert.AreEqual(BrainTables.TierCount * BrainStateTags.Count, set.All.Length);
			for (int t = 0; t < BrainTables.TierCount; t++)
			{
				for (int k = 0; k < BrainStateTags.Count; k++)
				{
					Table table = set.TableFor((BrainTier)t, (AIStateKind)k);
					Assert.IsTrue(table.IsBlockTable, "every brain table takes blocks from the pool");
					Assert.AreSame(set.Pool, table.Pool);
					Assert.IsTrue(table.Signature.ContainsAll(BrainTables.Base));
					Assert.AreEqual(t, set.TierOf(table));
					Assert.AreEqual(k, set.KindOf(table));
					Assert.AreEqual(0, table.BlockCount, "an empty table holds no block");
				}
			}
			Assert.AreEqual(0, set.Pool.InUse, "nothing taken until a row arrives");
			Assert.AreEqual(BrainTables.BlocksFor(10), set.Pool.BlockCount);
			Assert.Greater(BrainTables.RowsPerBlock, 64, "a block holds a useful number of brains");
			Assert.AreEqual(world.Tables.Arena.CapacityBytes, BrainTables.BytesFor(10), "a world made without the reservation is sized for the pool alone");
			Assert.IsTrue(BrainTables.TryMakeOrFind(world, 10, out BrainTableSet again) && ReferenceEquals(again.All[7], set.All[7]), "found, not made twice");
		}

		[Test]
		public void APass_MovesARowToItsNewTier_KeepingItsStateKind()
		{
			var rig = new Rig();
			Entity wanderer = rig.Brain(BrainTier.Dormant, 30f, 0f, kind: AIStateKind.Wander);
			rig.World.Tables.Get<BrainTimers>(wanderer).SubState = 4.5f;
			rig.Feed.Add(0f, 0f, 0f, 0);
			rig.Pass();
			Assert.AreEqual(BrainTier.Active, rig.TierOf(wanderer));
			Assert.AreEqual(AIStateKind.Wander, rig.KindOf(wanderer), "the tier is one tag, the state the other");
			Assert.AreEqual(4.5f, rig.World.Tables.Get<BrainTimers>(wanderer).SubState, "the row's data moves with it");
			Assert.AreEqual(AIStateKind.Wander, rig.World.Tables.Get<BrainState>(wanderer).Kind);
		}

		[Test]
		public void APassThatMovesRowsBetweenBlockTables_AllocatesNothing()
		{
			var rig = new Rig(512);
			for (int i = 0; i < 300; i++)
			{
				rig.Brain(BrainTier.Active, i * 0.25f, 0f, kind: (AIStateKind)(1 + i % 8));
			}
			bool near = false;
			// Every call moves every row: near a player (Active) then nobody (Dormant), blocks taken and given back each time.
			FishMMO.UnitTests.Harness.AllocationAssert.Nothing(() =>
			{
				near = !near;
				rig.Feed.Clear();
				rig.Feed.Known = true;
				if (near)
				{
					rig.Feed.Add(0f, 0f, 0f, 0);
				}
				rig.Pass();
			}, "an AI LOD pass moving brain rows between block tables");
			Assert.AreEqual(300, rig.State.Tables.Count, "no row lost on the way");
		}

		[Test]
		public void TheNpcsServerModule_ReservesSlotsAndBrainsInOneArena()
		{
			var world = new FishMMO.Core.World();
			var scheduler = new SystemScheduler(world);
			ModuleInstall install = ModuleCatalog.Resolve(new GameModule[] { new FishMMO.Shared.NpcsModule(), new FishMMO.Server.NpcsServerModule() })
				.Install(world, scheduler, SimulationSide.Server);
			Assert.IsEmpty(install.Problems);
			int expected = BrainTables.BytesFor(BrainTables.DefaultCapacity);
			Assert.IsTrue(world.Tables.TryGetBlockPool(BrainTables.PoolName, out BlockPool pool), "the brain pool is reserved");
			Assert.AreEqual(BrainTables.BlocksFor(BrainTables.DefaultCapacity), pool.BlockCount);
			Assert.AreEqual(0, pool.InUse);
			foreach (TableSignature signature in FishMMO.Server.Implementation.World.SceneServer.Spawner.SlotParkingHost.TableSignatures())
			{
				Assert.IsTrue(world.Tables.TryGetTable(signature, 0, out _), $"{signature} reserved");
			}
			Assert.IsTrue(BrainTables.TryMakeOrFind(world, BrainTables.DefaultCapacity, out BrainTableSet set), "the host's tables are made over the reserved pool");
			Assert.AreSame(pool, set.Pool);
			Assert.GreaterOrEqual(set.TableFor(BrainTier.Active, AIStateKind.Idle).Capacity, BrainTables.DefaultCapacity, "any one table can hold every brain");
			Assert.Greater(world.Tables.Arena.CapacityBytes, expected, "slots and brains share the arena");
			Assert.AreEqual(install.ReservedBytes, world.Tables.Arena.CapacityBytes);
			Assert.AreEqual(0, world.Tables.Arena.RefusedAllocations);
			Assert.IsNotNull(scheduler.Get<AiLodSystem>());

			// A client install reserves nothing.
			var client = new FishMMO.Core.World();
			ModuleCatalog.Resolve(new GameModule[] { new FishMMO.Shared.NpcsModule(), new FishMMO.Server.NpcsServerModule() })
				.Install(client, new SystemScheduler(client), SimulationSide.Client);
			Assert.IsNull(client.Tables);
		}
	}
}
