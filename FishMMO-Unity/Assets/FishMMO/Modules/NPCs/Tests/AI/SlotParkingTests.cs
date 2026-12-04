using System.Collections.Generic;
using NUnit.Framework;
using FishMMO.Core;
using FishMMO.Shared.Core;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// Slot parking: the proximity rules on plain Core data, and a spawner's bookkeeping when its occupants are parked.
	/// </summary>
	public class SlotParkingTests
	{
		#region Proximity system (pure data)

		private sealed class Rig
		{
			public FishMMO.Core.World World;
			public SlotParkingState State;
			public Table ParkedMoving, ParkedStatic, LiveMoving, LiveStatic;
			private int nextSlot;

			public Rig(int slots = 64, int viewers = 16)
			{
				World = new FishMMO.Core.World();
				TableSignature parked = TableSignature.Empty.With<SpawnSlot>().With<SlotPosition>();
				TableSignature live = parked.With<LiveSlot>();
				World.CreateTables(4 * TableStorage.BytesFor(live.With<StaticSlot>(), slots), slots);
				World.Tables.TryCreateTable(parked, 0, slots, out ParkedMoving);
				World.Tables.TryCreateTable(parked.With<StaticSlot>(), 0, slots, out ParkedStatic);
				World.Tables.TryCreateTable(live, 0, slots, out LiveMoving);
				World.Tables.TryCreateTable(live.With<StaticSlot>(), 0, slots, out LiveStatic);
				State = new SlotParkingState(new SlotParkingSettings(), World.Tables, slots, viewers) { ViewersKnown = true };
			}

			public Entity Slot(Table table, float x, float z, int partition = 0)
			{
				int id = nextSlot++;
				Entity entity = World.Create();
				World.Tables.Insert(entity, table);
				World.Tables.Get<SpawnSlot>(entity) = new SpawnSlot { Id = id, Spawner = 0, Partition = partition };
				World.Tables.Get<SlotPosition>(entity) = new SlotPosition { X = x, Z = z };
				State.SlotEntities[id] = entity;
				if (table == ParkedMoving)
				{
					State.ParkedMoving.Set(id, x, z, partition);
				}
				else if (table == ParkedStatic)
				{
					State.ParkedStatic.Set(id, x, z, partition);
				}
				return entity;
			}

			public void Pass(float seconds = 0.5f)
			{
				State.PassSeconds = seconds;
				SlotProximitySystem.RunPass(State, World.Tables);
			}
		}

		[Test]
		public void ParkedSlotsWakeWithinTheirDistance_NearestFirst_OncePerPass()
		{
			var rig = new Rig();
			Entity far = rig.Slot(rig.ParkedMoving, 125f, 0f);
			Entity near = rig.Slot(rig.ParkedMoving, 20f, 0f);
			rig.Slot(rig.ParkedMoving, 140f, 0f);              // beyond the 130 m wake distance
			Entity node = rig.Slot(rig.ParkedStatic, 105f, 0f);
			rig.Slot(rig.ParkedStatic, 115f, 0f);              // beyond the 110 m static wake distance
			rig.State.AddViewer(0f, 0f, 0);
			rig.State.AddViewer(0f, 10f, 0);                   // a second player near the same slots

			rig.Pass();

			var woken = new List<Entity>();
			foreach (WakeRequest request in rig.State.WakeQueue)
			{
				woken.Add(request.Entity);
			}
			Assert.That(woken, Is.EqualTo(new[] { near, node, far }), "nearest first, each slot once, static slots at 110 m");
			Assert.That(rig.State.WakeQueue[0].DistanceSquared, Is.EqualTo(400f).Within(1e-3f), "measured from the nearest player");
		}

		[Test]
		public void APlayerInAnotherSceneInstanceWakesNothingHere()
		{
			var rig = new Rig();
			rig.Slot(rig.ParkedMoving, 5f, 5f, partition: 1);
			rig.State.AddViewer(0f, 0f, 2);
			rig.Pass();
			Assert.That(rig.State.WakeQueue, Is.Empty);
		}

		[Test]
		public void LiveSlotsParkOnlyAfterTheDelayWithNobodyNear()
		{
			var rig = new Rig();
			Entity lonely = rig.Slot(rig.LiveMoving, 500f, 0f);
			Entity watched = rig.Slot(rig.LiveMoving, 140f, 0f); // inside 150 m: stays
			Entity node = rig.Slot(rig.LiveStatic, 130f, 0f);    // beyond 125 m static: parks
			Entity seenNode = rig.Slot(rig.LiveStatic, 120f, 0f); // inside 125 m static: stays
			rig.State.AddViewer(0f, 0f, 0);

			int passes = Mathf.CeilToInt(rig.State.Settings.ParkDelaySeconds / 0.5f);
			for (int i = 0; i < passes - 1; i++)
			{
				rig.Pass();
				Assert.That(rig.State.ParkQueue, Is.Empty, $"not before the delay (pass {i})");
			}
			rig.Pass();
			Assert.That(rig.State.ParkQueue, Is.EquivalentTo(new[] { lonely, node }));
			Assert.That(rig.State.ParkQueue, Has.No.Member(watched));
			Assert.That(rig.State.ParkQueue, Has.No.Member(seenNode));
		}

		[Test]
		public void APlayerComingNearRestartsTheParkDelay()
		{
			var rig = new Rig();
			Entity npc = rig.Slot(rig.LiveMoving, 500f, 0f);
			rig.State.AddViewer(0f, 0f, 0);
			for (int i = 0; i < 40; i++)
			{
				rig.Pass();
			}
			rig.State.ClearViewers();
			rig.State.AddViewer(450f, 0f, 0);
			rig.Pass();
			Assert.That(rig.World.Tables.Get<LiveSlot>(npc).FarSeconds, Is.EqualTo(0f));
			Assert.That(rig.State.ParkQueue, Is.Empty);
		}

		[Test]
		public void NothingParksWhenPlayerPositionsAreNotKnown()
		{
			var rig = new Rig();
			rig.Slot(rig.LiveMoving, 500f, 0f);
			rig.State.ViewersKnown = false;
			for (int i = 0; i < 100; i++)
			{
				rig.Pass();
			}
			Assert.That(rig.State.ParkQueue, Is.Empty, "an unmeasured 'nobody near' is never an answer");
		}

		#endregion

		#region Spawner bookkeeping (fake parking)

		private sealed class FakeParking : ISlotParking
		{
			public bool ParkNew = true;
			public int NextSlot;
			public int LiveSpawned;
			public int Gone;
			public bool Forgotten;

			public bool Applies(SpawnerRuntime runtime) => true;

			public bool TryParkNew(SpawnerRuntime runtime, bool isStatic, Vector3 position, out int slotId)
			{
				slotId = ParkNew ? NextSlot++ : -1;
				return ParkNew;
			}

			public void OnLiveSpawned(SpawnerRuntime runtime, ISpawnable view, bool isStatic, Vector3 position) => LiveSpawned++;

			public void OnViewGone(SpawnerRuntime runtime, ISpawnable view) => Gone++;

			public void ForgetRuntime(SpawnerRuntime runtime) => Forgotten = true;
		}

		private static SpawnerRuntime Parked(FakeParking parking, int max, System.Action<SpawnerDefinition> tune = null)
		{
			SpawnerRuntime runtime = SpawnerTestKit.NewRuntime(new SpawnerScheduler(), max, tune);
			runtime.Parking = parking;
			return runtime;
		}

		[Test]
		public void PopulatingWithNobodyNearParksEveryOccupantAndOwesNothing()
		{
			var parking = new FakeParking();
			SpawnerRuntime runtime = Parked(parking, 5, d => d.InitialSpawnCount = 5);
			runtime.Populate();
			Assert.That(runtime.SpawnedCount, Is.EqualTo(0));
			Assert.That(runtime.ParkedCount, Is.EqualTo(5));
			Assert.That(runtime.OccupiedCount, Is.EqualTo(5));
			Assert.That(runtime.PendingRespawnCount, Is.EqualTo(0), "parked occupants fill the cap; no respawn is owed");
			Assert.That(runtime.HasRespawnWork(), Is.False);
		}

		[Test]
		public void ParkedAndSpawnedTogetherRespectTheCap()
		{
			var parking = new FakeParking();
			SpawnerRuntime runtime = Parked(parking, 3);
			Assert.That(runtime.SpawnObject(), Is.EqualTo(SpawnOutcome.Parked));
			Assert.That(runtime.SpawnObject(), Is.EqualTo(SpawnOutcome.Parked));
			parking.ParkNew = false;
			Assert.That(runtime.SpawnObject(), Is.EqualTo(SpawnOutcome.Spawned));
			Assert.That(parking.LiveSpawned, Is.EqualTo(1), "a direct spawn gets its live slot");
			Assert.That(runtime.SpawnObject(), Is.EqualTo(SpawnOutcome.AtCapacity));
			Assert.That(SpawnerRuntime.ConsumesTimer(SpawnOutcome.Parked), Is.True, "a parked respawn spends its timer like a spawn");
		}

		[Test]
		public void AParkedOccupantCountsAsAliveForAUniqueEntry()
		{
			var parking = new FakeParking();
			SpawnerRuntime runtime = Parked(parking, 3);
			SpawnableSettings entry = runtime.Definition.Spawnables[0];
			System.Reflection.MethodInfo isLive = typeof(SpawnerRuntime).GetMethod("IsSpawnableLive",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			Assert.That(isLive.Invoke(runtime, new object[] { entry }), Is.False);
			Assert.That(runtime.SpawnObject(), Is.EqualTo(SpawnOutcome.Parked));
			Assert.That(isLive.Invoke(runtime, new object[] { entry }), Is.True,
				"a parked occupant is alive, so a unique entry is not drawn twice");
		}

		[Test]
		public void ACampWithParkedOccupantsIsNotCleared()
		{
			var parking = new FakeParking();
			var siblings = new List<SpawnerRuntime>();
			var scheduler = new SpawnerScheduler();
			SpawnerRuntime camp = new SpawnerRuntime(new SpawnerDefinition
			{
				Name = "Camp",
				MaxSpawnCount = 2,
				Spawnables = new List<SpawnableSettings> { new ItemSpawnableSettings() },
			}, default, null, scheduler, siblings);
			camp.NetworkSpawnOverride = _ => new FakeSpawnable(42);
			camp.Parking = parking;
			siblings.Add(camp);
			var condition = new SpawnersClearedCondition();
			condition.SpawnerIndices.Add(0);

			Assert.That(condition.OnCheckCondition(camp), Is.True, "an empty camp is cleared");
			camp.SpawnObject();
			Assert.That(camp.ParkedCount, Is.EqualTo(1));
			Assert.That(condition.OnCheckCondition(camp), Is.False, "a parked occupant is alive, so the camp is not cleared");
		}

		[Test]
		public void StoppingForgetsParkedOccupants()
		{
			var parking = new FakeParking();
			SpawnerRuntime runtime = Parked(parking, 2, d => d.InitialSpawnCount = 2);
			runtime.Populate();
			runtime.Stop();
			Assert.That(runtime.ParkedCount, Is.EqualTo(0));
			Assert.That(parking.Forgotten, Is.True);
		}

		#endregion
	}
}
