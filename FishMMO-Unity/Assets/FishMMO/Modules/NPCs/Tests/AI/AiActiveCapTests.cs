using System;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using NUnit.Framework;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The soft cap on full-rate brains (<see cref="AiLodPassSettings.MaxActive"/>): past it the farthest Active brains run
	/// at the Nearby rate, the nearest keep full rate, ties at the cut-off never let the cap be exceeded, the honesty rule
	/// still holds, and the pass with the cap engaged allocates nothing.
	/// </summary>
	[TestFixture]
	public class AiActiveCapTests
	{
		private static readonly BrainLodBands Bands = new BrainLodBands { ActiveSqr = 40f * 40f, NearbySqr = 100f * 100f, FarSqr = 300f * 300f };

		private sealed class Rig
		{
			public readonly FishMMO.Core.World World = new FishMMO.Core.World();
			public readonly ViewerFeed Feed = new ViewerFeed(16);
			public readonly AiLodState State;
			private int nextIndex;

			public Rig(int maxActive, int capacity = 512)
			{
				Assert.IsTrue(BrainTables.TryMakeOrFind(World, capacity, out BrainTableSet tables));
				State = new AiLodState(new AiLodPassSettings { MaxActive = maxActive }, tables, Feed, capacity);
				Feed.Known = true;
			}

			public Entity Brain(float x, BrainTier tier = BrainTier.Dormant, AIStateKind kind = AIStateKind.Idle)
			{
				Entity entity = World.Create();
				Assert.IsTrue(World.Tables.Insert(entity, State.Tables.TableFor(tier, kind)));
				World.Tables.Get<BrainState>(entity) = new BrainState { Kind = kind, Settings = -1 };
				World.Tables.Get<BrainRef>(entity) = new BrainRef { Index = nextIndex++ };
				World.Tables.Get<BrainPosition>(entity) = new BrainPosition { X = x, Y = 0f, Z = 0f, Partition = 0 };
				World.Tables.Get<BrainLodBands>(entity) = Bands;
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
		}

		[Test]
		public void PastTheCap_TheFarthestActiveBrainsRunAtTheNearbyRate()
		{
			var rig = new Rig(maxActive: 3);
			Entity[] brains = new Entity[6];
			for (int i = 0; i < brains.Length; i++)
			{
				brains[i] = rig.Brain(5f + i * 5f);   // 5..30 m: all inside the Active band
			}
			rig.Feed.Add(0f, 0f, 0f, 0);

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(brains[0]));
			Assert.AreEqual(BrainTier.Active, rig.TierOf(brains[1]));
			Assert.AreEqual(BrainTier.Active, rig.TierOf(brains[2]), "the three nearest keep full rate");
			Assert.AreEqual(BrainTier.Nearby, rig.TierOf(brains[3]));
			Assert.AreEqual(BrainTier.Nearby, rig.TierOf(brains[4]));
			Assert.AreEqual(BrainTier.Nearby, rig.TierOf(brains[5]), "the farthest run at the Nearby rate");
			Assert.AreEqual(3, rig.State.CappedLastPass);
			Assert.AreEqual(3, rig.State.Tables.CountIn(BrainTier.Active));
		}

		[Test]
		public void UnderTheCap_NothingChanges()
		{
			var rig = new Rig(maxActive: 10);
			Entity a = rig.Brain(5f);
			Entity b = rig.Brain(10f);
			rig.Feed.Add(0f, 0f, 0f, 0);

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(a));
			Assert.AreEqual(BrainTier.Active, rig.TierOf(b));
			Assert.AreEqual(0, rig.State.CappedLastPass);
		}

		[Test]
		public void TiesAtTheCutoff_NeverLetTheCapBeExceeded()
		{
			var rig = new Rig(maxActive: 2);
			Entity nearest = rig.Brain(5f);
			Entity tiedA = rig.Brain(10f);
			Entity tiedB = rig.Brain(10f);
			Entity tiedC = rig.Brain(10f);
			rig.Feed.Add(0f, 0f, 0f, 0);

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(nearest));
			int activeTied = 0;
			foreach (Entity e in new[] { tiedA, tiedB, tiedC })
			{
				if (rig.TierOf(e) == BrainTier.Active)
				{
					activeTied++;
				}
			}
			Assert.AreEqual(1, activeTied, "one of the three at the cut-off distance fills the cap; the other two do not");
			Assert.AreEqual(2, rig.State.Tables.CountIn(BrainTier.Active));
		}

		[Test]
		public void WithNoPositionsKnown_EveryBrainStaysActive_TheHonestyRule()
		{
			var rig = new Rig(maxActive: 1);
			Entity a = rig.Brain(5f);
			Entity b = rig.Brain(500f);
			rig.Feed.Known = false;

			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(a));
			Assert.AreEqual(BrainTier.Active, rig.TierOf(b), "the cap ranks by distance; with none measured it does not guess");
			Assert.AreEqual(0, rig.State.CappedLastPass);
		}

		[Test]
		public void ZeroTurnsTheCapOff()
		{
			var rig = new Rig(maxActive: 0);
			for (int i = 0; i < 20; i++)
			{
				rig.Brain(1f + i);
			}
			rig.Feed.Add(0f, 0f, 0f, 0);

			rig.Pass();

			Assert.AreEqual(20, rig.State.Tables.CountIn(BrainTier.Active));
		}

		[Test]
		public void ACappedBrain_ComesBackToFullRateWhenANearerOneLeaves()
		{
			var rig = new Rig(maxActive: 1);
			Entity near = rig.Brain(5f);
			Entity second = rig.Brain(10f);
			rig.Feed.Add(0f, 0f, 0f, 0);
			rig.Pass();
			Assert.AreEqual(BrainTier.Nearby, rig.TierOf(second));

			rig.World.Tables.Get<BrainPosition>(near) = new BrainPosition { X = 5000f, Y = 0f, Z = 0f, Partition = 0 };
			rig.Pass();

			Assert.AreEqual(BrainTier.Active, rig.TierOf(second));
			Assert.AreEqual(BrainTier.Dormant, rig.TierOf(near));
		}

		[Test]
		public void TheCutoff_IsTheKthSmallest_ForAnyOrder()
		{
			var random = new Random(7);
			float[] values = new float[257];
			float[] sorted = new float[values.Length];
			for (int round = 0; round < 50; round++)
			{
				int count = 1 + random.Next(values.Length);
				for (int i = 0; i < count; i++)
				{
					// Few distinct values, so ties are common.
					values[i] = random.Next(12) * 3f;
					sorted[i] = values[i];
				}
				Array.Sort(sorted, 0, count);
				int keep = 1 + random.Next(count);
				Assert.AreEqual(sorted[keep - 1], ActiveCap.Cutoff(values, count, keep), $"round {round}: {count} values, keep {keep}");
			}
		}

		[Test]
		public void KeptAtCutoff_IsTheCapLessThoseNearer()
		{
			float[] d = { 1f, 4f, 4f, 4f, 9f };
			Assert.AreEqual(1, ActiveCap.KeptAtCutoff(d, d.Length, 2, 4f), "one nearer, so one of the three at 4 keeps full rate");
			Assert.AreEqual(3, ActiveCap.KeptAtCutoff(d, d.Length, 4, 4f));
		}

		[Test]
		public void APassWithTheCapEngaged_AllocatesNothing()
		{
			var rig = new Rig(maxActive: 50);
			for (int i = 0; i < 300; i++)
			{
				rig.Brain(i * 0.1f, kind: (AIStateKind)(1 + i % 8));
			}
			bool near = false;
			FishMMO.UnitTests.Harness.AllocationAssert.Nothing(() =>
			{
				near = !near;
				rig.Feed.Clear();
				rig.Feed.Known = true;
				rig.Feed.Add(near ? 0f : 30f, 0f, 0f, 0);
				rig.Pass();
			}, "an AI LOD pass that applies the Active cap");
			Assert.AreEqual(50, rig.State.Tables.CountIn(BrainTier.Active));
		}

		[Test]
		public void TheDefaultCap_IsThePlansEstimate()
		{
			Assert.AreEqual(5000, AiLodPassSettings.DefaultMaxActive);
			Assert.AreEqual(AiLodPassSettings.DefaultMaxActive, new AiLodPassSettings().MaxActive);
		}
	}
}
