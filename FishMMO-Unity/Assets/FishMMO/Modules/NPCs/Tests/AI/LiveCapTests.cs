using System.Collections.Generic;
using System.IO;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The live NPC cap as one process-wide number: the open world's share once instances set theirs aside
	/// (<see cref="LiveRoomRule"/>), the host's wiring of it (one cap over both live tables, parking a new occupant at the
	/// cap), and the spawn tables reporting each scene's claim to placement.
	/// </summary>
	[TestFixture]
	public class LiveCapTests
	{
		[Test]
		public void TheOpenWorld_SharesWhatTheInstancesLeave()
		{
			Assert.IsTrue(LiveRoomRule.OpenWorldHasRoom(live: 99, reservedInUse: 0, liveCap: 100, reservedTotal: 0));
			Assert.IsFalse(LiveRoomRule.OpenWorldHasRoom(live: 100, reservedInUse: 0, liveCap: 100, reservedTotal: 0), "at the cap");
			Assert.IsFalse(LiveRoomRule.OpenWorldHasRoom(live: 70, reservedInUse: 0, liveCap: 100, reservedTotal: 30),
				"an instance set 30 aside, unused: the open world still has only 70");
			Assert.IsTrue(LiveRoomRule.OpenWorldHasRoom(live: 89, reservedInUse: 20, liveCap: 100, reservedTotal: 30),
				"69 open-world live of the 70 it may have; the instance's own live do not count against it");
		}

		[Test]
		public void MovingAndStaticLive_ShareOneCap_InTheHost()
		{
			string source = File.ReadAllText("Assets/FishMMO/Modules/NPCs/Server/Spawner/Parking/SlotParkingHost.cs");
			StringAssert.Contains("!HasLiveRoom(runtime, slot.Partition, out bool reserved)", source,
				"a wake asks the process-wide rule, not only its own table's size (which let moving and static each fill the cap)");
			StringAssert.Contains(".Append('/').Append(liveCapacity)", source, "the summary reports the one cap, not the two tables' sum");
			StringAssert.DoesNotContain("liveMoving.Capacity + liveStatic.Capacity", source);
			StringAssert.Contains("parkForCap = true;", source, "a new occupant near a player but over the cap waits parked for the wake queue");
		}

		[Test]
		public void TheSpawnTables_ReportEachScenesClaim()
		{
			var catalogue = ScriptableObject.CreateInstance<SpawnTableCatalogue>();
			var town = ScriptableObject.CreateInstance<SceneSpawnTable>();
			town.SceneName = "Town";
			town.SceneNetworkObjects = 37;
			town.Spawners = new List<SpawnerDefinition> { new SpawnerDefinition { MaxSpawnCount = 5 }, new SpawnerDefinition { MaxSpawnCount = 7 } };
			catalogue.Tables.Add(town);
			catalogue.Tables.Add(null);
			var ledger = new SceneCapacityLedger();
			try
			{
				SpawnerSystem.ReportSceneClaims(catalogue, ledger);

				SceneCapacityClaim claim = ledger.ClaimFor("Town", SceneType.OpenWorld);
				Assert.AreEqual(12, claim.SpawnSlots);
				Assert.AreEqual(37, claim.SceneObjects);
				Assert.AreEqual(12, ledger.ClaimFor("Town", SceneType.Group).ReservedLive);
			}
			finally
			{
				Object.DestroyImmediate(town);
				Object.DestroyImmediate(catalogue);
			}
		}

		[Test]
		public void TheBake_CountsTheScenesNetworkObjects()
		{
			string source = File.ReadAllText("Assets/FishMMO/Modules/NPCs/Editor/Spawner/SpawnTableBaker.cs");
			StringAssert.Contains("table.SceneNetworkObjects = CountSceneNetworkObjects(scene);", source,
				"every bake refreshes the count placement reads");
		}
	}
}
