using System;
using System.Runtime.InteropServices;
using FishMMO.Core;
using FishMMO.Shared;
using NUnit.Framework;
using Unity.Jobs.LowLevel.Unsafe;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The Burst bridge for Core systems (<see cref="CoreBurst"/>, <see cref="PinnedStore{T}"/>, <see cref="CoreNativeKernels"/>)
	/// and its first kernel (<see cref="NativeVitalsStageKernel"/>): the Burst job leaves every entity's vitals exactly as
	/// <see cref="VitalsStageSystem"/>'s own loop does, on the workers and on the main thread, and declines cleanly when
	/// Burst may not run.
	/// </summary>
	public class CoreBurstTests
	{
		private const uint RegenInterval = 30u;

		private CoreBurstMode savedMode;

		[SetUp]
		public void SetUp()
		{
			savedMode = CoreBurst.Mode;
			CoreBurst.Mode = CoreBurstMode.Auto;
		}

		[TearDown]
		public void TearDown()
		{
			CoreBurst.Mode = savedMode;
		}

		/// <summary>One world as the stage sees it: entities with vitals, most with a player step, some (NPCs) without.</summary>
		private sealed class Twin
		{
			public readonly World World = new World();
			public readonly VitalsStageSystem System = new VitalsStageSystem();
			public readonly SystemScheduler Scheduler;
			public ComponentStore<CharacterVitals> Vitals => World.Store<CharacterVitals>();
			public ComponentStore<PlayerStep> Steps => World.Store<PlayerStep>();

			public Twin()
			{
				Scheduler = new SystemScheduler(World);
				Scheduler.Add(System);
			}
		}

		/// <summary>Fills both twins identically: same entities in the same order, same values.</summary>
		private static void Populate(Twin a, Twin b, int entities, int seed, uint serverTick)
		{
			var random = new Random(seed);
			for (int i = 0; i < entities; i++)
			{
				Entity ea = a.World.Create();
				Entity eb = b.World.Create();
				Assert.AreEqual(ea, eb);
				CharacterVitals vitals = RandomVitals(random, serverTick);
				a.Vitals.Set(ea, vitals);
				b.Vitals.Set(eb, vitals);
				if (random.Next(5) != 0)
				{
					PlayerStep step = RandomStep(random, serverTick);
					a.Steps.Set(ea, step);
					b.Steps.Set(eb, step);
				}
			}
			// A step for an entity with no vitals: walked by neither loop.
			Entity extraA = a.World.Create();
			Entity extraB = b.World.Create();
			a.Steps.Set(extraA, RandomStep(random, serverTick));
			b.Steps.Set(extraB, a.Steps.Get(extraA));
		}

		private static CharacterVitals RandomVitals(Random random, uint serverTick)
		{
			var vitals = new CharacterVitals
			{
				Health = RandomPool(random),
				Mana = RandomPool(random),
				Stamina = RandomPool(random),
				RegenInterval = random.Next(8) == 0 ? 0u : RegenInterval,
				LockoutTicks = (uint)random.Next(0, 60),
				HasNextRegenTick = (byte)(random.Next(6) == 0 ? 0 : 1),
				NextRegenTick = serverTick + (uint)random.Next(-3, 40),
				HasLastProcessedRegenTick = (byte)random.Next(2),
				LastProcessedRegenTick = serverTick - (uint)random.Next(-1, 5),
				ClampToMax = (byte)random.Next(2),
				RegenTickRate = 1f,
			};
			vitals.Stage.Ready = (byte)(random.Next(5) == 0 ? 0 : 1);
			vitals.Stage.HasSeenCreated = (byte)random.Next(2);
			return vitals;
		}

		private static VitalPool RandomPool(Random random) => new VitalPool
		{
			Present = (byte)(random.Next(4) == 0 ? 0 : 1),
			RegenPresent = (byte)random.Next(2),
			Current = (float)(random.NextDouble() * 200.0),
			Max = 200,
			Regen = random.Next(0, 50),
			HasObserved = (byte)random.Next(2),
			LastObserved = (float)(random.NextDouble() * 200.0),
			HasConsumed = (byte)random.Next(2),
			ConsumedTick = (uint)random.Next(0, 5000),
		};

		private static PlayerStep RandomStep(Random random, uint serverTick) => new PlayerStep
		{
			ServerTick = random.Next(6) == 0 ? serverTick - 1 : serverTick,
			Tick = serverTick - (uint)random.Next(0, 4),
			Batched = (byte)(random.Next(4) == 0 ? 0 : 1),
			Created = (byte)random.Next(2),
		};

		/// <summary>Between ticks: both twins' pools change the same way (spending, healing), as the controllers would.</summary>
		private static void Churn(Twin a, Twin b, Random random, uint serverTick)
		{
			for (int i = 0; i < a.Vitals.Count; i++)
			{
				ref CharacterVitals va = ref a.Vitals.At(i);
				ref CharacterVitals vb = ref b.Vitals.At(i);
				if (random.Next(3) == 0)
				{
					float delta = (float)(random.NextDouble() * 20.0 - 10.0);
					va.Health.Current += delta;
					vb.Health.Current += delta;
				}
				if (random.Next(4) == 0)
				{
					// The controller re-arms after its own step.
					va.Stage.Ready = 1;
					vb.Stage.Ready = 1;
				}
			}
			for (int i = 0; i < a.Steps.Count; i++)
			{
				PlayerStep step = RandomStep(random, serverTick);
				a.Steps.At(i) = step;
				b.Steps.At(i) = step;
			}
		}

		private static void AssertSame(Twin managed, Twin native, string because)
		{
			Assert.AreEqual(managed.Vitals.Count, native.Vitals.Count);
			for (int i = 0; i < managed.Vitals.Count; i++)
			{
				Assert.AreEqual(managed.Vitals.EntityAt(i), native.Vitals.EntityAt(i));
				Assert.AreEqual(managed.Vitals.At(i), native.Vitals.At(i), $"{because}: entity {managed.Vitals.EntityAt(i)}");
			}
			Assert.AreEqual(managed.System.Stepped, native.System.Stepped, $"{because}: stepped count");
		}

		private static void RequireBurst()
		{
			if (!CoreBurst.IsBurstAvailable)
			{
				Assert.Ignore("Burst compilation is off in this editor: the kernel declines and the managed loop runs (covered by the fallback tests).");
			}
		}

		[Test]
		public void Kernel_LeavesTheVitalsExactlyAsTheManagedLoop([Values(10, 63, 64, 65, 1000, 3000)] int entities)
		{
			RequireBurst();
			const uint start = 5000;
			var managed = new Twin();
			var native = new Twin();
			Populate(managed, native, entities, entities, start);
			var kernel = new NativeVitalsStageKernel();
			var random = new Random(entities * 7 + 1);
			bool steppedAny = false;
			for (uint tick = start; tick < start + 40; tick++)
			{
				var context = new TickContext(tick, tick / 30.0, 1f / 30f, true);
				// The managed twin's system has no kernel attached: its own loop.
				Assert.AreEqual(1, managed.Scheduler.RunStage(CoreStages.PlayerState, context));
				Assert.IsTrue(kernel.TryRun(native.System, native.World, in context), "Burst is available: the kernel runs");
				AssertSame(managed, native, $"tick {tick}");
				steppedAny |= managed.System.Stepped > 0;
				Churn(managed, native, random, tick + 1);
			}
			Assert.IsTrue(steppedAny, "the data exercised the stage's step");
			Assert.IsTrue(kernel.LastRunUsedBurst, "the job ran Burst compiled code, not the managed fallback of the job");
		}

		[Test]
		public void Kernel_RunsOnTheWorkers_ForALargeLoop_AndOnTheMainThread_ForASmallOne()
		{
			RequireBurst();
			var a = new Twin();
			var b = new Twin();
			Populate(a, b, 2000, 3, 100);
			var kernel = new NativeVitalsStageKernel();
			var context = new TickContext(100, 0, 1f / 30f, true);

			long workers = CoreBurst.WorkerRuns;
			long main = CoreBurst.MainThreadRuns;
			Assert.IsTrue(kernel.TryRun(b.System, b.World, in context));
			if (JobsUtility.JobWorkerCount > 0)
			{
				Assert.AreEqual(workers + 1, CoreBurst.WorkerRuns, "2000 entities is many ranges: split across the workers");
			}
			else
			{
				Assert.AreEqual(main + 1, CoreBurst.MainThreadRuns, "no workers: the Burst job runs on the main thread");
			}

			var small = new Twin();
			var smallB = new Twin();
			Populate(small, smallB, 30, 4, 100);
			main = CoreBurst.MainThreadRuns;
			Assert.IsTrue(kernel.TryRun(smallB.System, smallB.World, in context));
			Assert.AreEqual(main + 1, CoreBurst.MainThreadRuns, "one range: no point waking the workers");
		}

		[Test]
		public void ManagedMode_Declines_AndChangesNothing()
		{
			var a = new Twin();
			var b = new Twin();
			Populate(a, b, 500, 9, 200);
			var kernel = new NativeVitalsStageKernel();
			var context = new TickContext(200, 0, 1f / 30f, true);
			CoreBurst.Mode = CoreBurstMode.Managed;
			long declined = CoreBurst.Declined;

			Assert.IsFalse(kernel.TryRun(b.System, b.World, in context));
			Assert.AreEqual(declined + 1, CoreBurst.Declined);
			Assert.AreEqual(0, kernel.Runs);
			AssertSame(a, b, "a declined kernel touches nothing");
		}

		[Test]
		public void AKernelFor_AnotherSystem_Declines()
		{
			var kernel = new NativeVitalsStageKernel();
			var world = new World();
			Assert.IsFalse(kernel.TryRun(new OtherSystem(), world, new TickContext(1, 0, 1f / 30f, true)));
		}

		private sealed class OtherSystem : GameSystem
		{
			public override SystemPhase Phase => SystemPhase.Stats;
			public override void Update(World world, in TickContext tick)
			{
			}
		}

		[Test]
		public void WithNothingToStep_TheKernelDoesNothing_AsTheLoopWould()
		{
			RequireBurst();
			var twin = new Twin();
			var kernel = new NativeVitalsStageKernel();
			Assert.IsTrue(kernel.TryRun(twin.System, twin.World, new TickContext(1, 0, 1f / 30f, true)));
			Assert.AreEqual(0, twin.System.Stepped);
		}

		[Test]
		public void Attach_GivesTheVitalsStageItsKernel_Once()
		{
			var world = new World();
			var scheduler = new SystemScheduler(world);
			var system = new VitalsStageSystem();
			scheduler.Add(system);
			scheduler.Add(new OtherSystem());

			Assert.AreEqual(1, CoreNativeKernels.Attach(scheduler));
			Assert.IsInstanceOf<NativeVitalsStageKernel>(system.Native);
			INativeKernel first = system.Native;
			Assert.AreEqual(0, CoreNativeKernels.Attach(scheduler), "a system that has a kernel keeps it");
			Assert.AreSame(first, system.Native);
		}

		[Test]
		public void APin_ReleasedAfterTheStoreChangedShape_Throws()
		{
			var world = new World();
			ComponentStore<CharacterVitals> store = world.Store<CharacterVitals>();
			store.Set(world.Create(), default);

			PinnedStore<CharacterVitals> unchanged = PinnedStore<CharacterVitals>.Pin(store);
			store.At(0).RegenInterval = 7;
			Assert.DoesNotThrow(() => unchanged.Dispose(), "a write in place is not a change of shape");

			PinnedStore<CharacterVitals> pin = PinnedStore<CharacterVitals>.Pin(store);
			store.Set(world.Create(), default);
			Assert.Throws<InvalidOperationException>(() => pin.Dispose());
			Assert.DoesNotThrow(() => pin.Dispose(), "released once; a second release does nothing");
		}

		[Test]
		public void APinnedArena_HandsOutTheColumns_ThatTheSpansRead()
		{
			var world = new World();
			world.CreateTables(1 << 16, 64);
			TableSignature signature = TableSignature.Empty.With<PlayerStep>();
			Assert.IsTrue(world.Tables.TryCreateTable(signature, 0, 8, out Table table));
			for (uint i = 0; i < 5; i++)
			{
				Entity e = world.Create();
				Assert.IsTrue(world.Tables.Insert(e, table));
				world.Tables.Get<PlayerStep>(e).Tick = 1000u + i;
			}
			using (var pinned = new PinnedArena(world.Tables.Arena))
			{
				IntPtr column = pinned.ColumnAddress<PlayerStep>(table, 0);
				IntPtr entities = pinned.EntitiesAddress(table, 0);
				int tickOffset = Marshal.OffsetOf<PlayerStep>(nameof(PlayerStep.Tick)).ToInt32();
				for (int row = 0; row < table.Count; row++)
				{
					IntPtr cell = column + row * ComponentLayout<PlayerStep>.Size;
					Assert.AreEqual((int)table.Column<PlayerStep>()[row].Tick, Marshal.ReadInt32(cell, tickOffset));
					Assert.AreEqual(table.Entities[row].Index, Marshal.ReadInt32(entities + row * Table.EntityStride));
				}
				var other = new World();
				other.CreateTables(1 << 12, 4);
				Assert.IsTrue(other.Tables.TryCreateTable(signature, 0, 2, out Table foreign));
				Assert.Throws<ArgumentException>(() => pinned.ColumnAddress<PlayerStep>(foreign, 0), "another world's table");
			}
		}

		[Test]
		public void StoresTheStagePins_AreBlittable()
		{
			Assert.IsTrue(ComponentStore<CharacterVitals>.IsBlittable);
			Assert.IsTrue(ComponentStore<PlayerStep>.IsBlittable);
			Assert.IsTrue(ComponentStore<NpcStep>.IsBlittable);
		}
	}
}
