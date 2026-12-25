using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.WorldServer;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Lookup = FishMMO.Server.Implementation.World.WorldServer.WorldSceneRoutingRules.RowLookup;
using Route = FishMMO.Server.Implementation.World.WorldServer.WorldSceneRoutingRules.InstanceRoute;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the world server's routing decisions: which queued connections a pass takes, when a
	/// placement needs its character row rebound, and where an instanced character goes.
	/// </summary>
	[TestFixture]
	public class WorldSceneRoutingRulesTests
	{
		/// <summary>An arbitrary monotonic-clock origin; only differences mean anything.</summary>
		private const double T0 = 1000.0;
		private const double Grace = 180.0;

		private static WorldSceneRoutingRules.QueueCandidate<string> C(string name, int secondsAfterT0, uint clientId, bool held = false)
		{
			return new WorldSceneRoutingRules.QueueCandidate<string>(name, T0 + secondsAfterT0, clientId, held);
		}

		// ── Open-world selection ──────────────────────────────────────────────

		[Test]
		public void QueueWait_ExpiresOnlyWhenTheLineHasStalled()
		{
			const double ttl = 45.0;

			// Nobody placed yet: timed from joining.
			LogAssert.IsFalse(WorldSceneRoutingRules.QueueWaitExpired(100.0, null, 144.0, ttl), "44 s after joining, not yet");
			LogAssert.IsTrue(WorldSceneRoutingRules.QueueWaitExpired(100.0, null, 145.0, ttl), "45 s after joining with nobody placed");

			// The line moved 10 s ago: a player who joined long before keeps their place.
			LogAssert.IsFalse(WorldSceneRoutingRules.QueueWaitExpired(100.0, 290.0, 300.0, ttl), "a moving line never purges its tail");
			LogAssert.IsTrue(WorldSceneRoutingRules.QueueWaitExpired(100.0, 290.0, 335.0, ttl), "45 s without a placement purges");

			// A placement from before this player joined does not count as progress for them.
			LogAssert.IsTrue(WorldSceneRoutingRules.QueueWaitExpired(100.0, 50.0, 145.0, ttl), "an older placement is ignored");
		}

		[Test]
		public void Selection_TakesOnlyAsManyAsThereIsRoomFor_OldestFirst()
		{
			var candidates = new List<WorldSceneRoutingRules.QueueCandidate<string>>
			{
				C("late", 30, 1), C("first", 0, 9), C("second", 10, 2), C("third", 20, 3),
			};
			var selected = new List<string>();
			WorldSceneRoutingRules.SelectForRouting(candidates, 2, selected);

			LogAssert.AreEqual(2, selected.Count,
				"A pass cannot place more than the free capacity, so it must not read and re-queue the rest.");
			LogAssert.AreEqual("first", selected[0]);
			LogAssert.AreEqual("second", selected[1],
				"Oldest first, in the order the queue positions are reported, whatever order the set enumerates in.");
		}

		[Test]
		public void Selection_TiesAreBrokenByClientId()
		{
			var candidates = new List<WorldSceneRoutingRules.QueueCandidate<string>> { C("b", 0, 7), C("a", 0, 3) };
			var selected = new List<string>();
			WorldSceneRoutingRules.SelectForRouting(candidates, 1, selected);
			LogAssert.AreEqual("a", selected[0], "The same total order the position sweep ranks by.");
		}

		[Test]
		public void Selection_NoRoom_TakesOnlyHeldConnections()
		{
			var candidates = new List<WorldSceneRoutingRules.QueueCandidate<string>>
			{
				C("waiting", 0, 1), C("held", 50, 2, held: true),
			};
			var selected = new List<string>();
			WorldSceneRoutingRules.SelectForRouting(candidates, 0, selected);

			LogAssert.AreEqual(1, selected.Count);
			LogAssert.AreEqual("held", selected[0],
				"A combat-logout hold waits on one instance, not on a free slot, and must be looked at every pass.");
		}

		[Test]
		public void Selection_HeldConnectionsDoNotSpendCapacity()
		{
			var candidates = new List<WorldSceneRoutingRules.QueueCandidate<string>>
			{
				C("held", 0, 1, held: true), C("first", 5, 2), C("second", 6, 3),
			};
			var selected = new List<string>();
			WorldSceneRoutingRules.SelectForRouting(candidates, 1, selected);

			LogAssert.AreEqual(2, selected.Count);
			LogAssert.IsTrue(selected.Contains("held") && selected.Contains("first"),
				"A held connection at the front of the queue would otherwise occupy the only slot for up to the whole hold.");
		}

		// ── Scene binds ───────────────────────────────────────────────────────

		[Test]
		public void SceneBind_OnlyWhenTheRowWouldBeRefused()
		{
			LogAssert.IsFalse(WorldSceneRoutingRules.NeedsSceneBind(5, 100, 5, 100), "already bound to this world and instance");
			LogAssert.IsTrue(WorldSceneRoutingRules.NeedsSceneBind(4, 100, 5, 100), "stale world server, as after a world restart");
			LogAssert.IsTrue(WorldSceneRoutingRules.NeedsSceneBind(5, 100, 5, 101), "a different instance");
		}

		[Test]
		public void WorldBind_OnlyForAStaleWorldServer()
		{
			LogAssert.IsFalse(WorldSceneRoutingRules.NeedsWorldBind(5, 5));
			LogAssert.IsTrue(WorldSceneRoutingRules.NeedsWorldBind(0, 5), "never bound since character creation");
			LogAssert.IsTrue(WorldSceneRoutingRules.NeedsWorldBind(4, 5));
			LogAssert.IsFalse(WorldSceneRoutingRules.NeedsWorldBind(4, 0), "an unknown world server id binds nothing");
		}

		// ── Instance route ────────────────────────────────────────────────────

		[Test]
		public void InstanceRoute_ReadyOnALiveServer_Connects()
		{
			LogAssert.AreEqual(Route.Connect,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, SceneStatus.Ready, 10, Lookup.Found, true, Grace));
		}

		[Test]
		public void InstanceRoute_AFailedReadIsNeverAnAnswer()
		{
			LogAssert.AreEqual(Route.Retry,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Failed, default, 0, Lookup.Absent, false, Grace),
				"A failed scene read must not release a character whose instance may be alive.");
			LogAssert.AreEqual(Route.Retry,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, SceneStatus.Ready, 10, Lookup.Failed, false, Grace),
				"A failed scene-server read must not delete the row of a live, populated instance.");
		}

		[Test]
		public void InstanceRoute_AMissingRowReleases()
		{
			LogAssert.AreEqual(Route.Release,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Absent, default, 0, Lookup.Absent, false, Grace));
		}

		[Test]
		public void InstanceRoute_ReadyOnAGoneOrSilentServer_ReleasesAndDeletesTheRow()
		{
			LogAssert.AreEqual(Route.ReleaseDeletingScene,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, SceneStatus.Ready, 10, Lookup.Absent, false, Grace),
				"no longer registered");
			LogAssert.AreEqual(Route.ReleaseDeletingScene,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, SceneStatus.Ready, 10, Lookup.Found, false, Grace),
				"registered but no longer pulsing");
		}

		[Test]
		public void InstanceRoute_ALoadIsWaitedOnUntilTheRowIsTooOld()
		{
			foreach (SceneStatus status in new[] { SceneStatus.Pending, SceneStatus.Loading })
			{
				LogAssert.AreEqual(Route.WaitForLoad,
					WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, status, Grace - 1, Lookup.Absent, false, Grace),
					$"{status} and young: wait for it");
				LogAssert.AreEqual(Route.Release,
					WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, status, Grace, Lookup.Absent, false, Grace),
					$"{status} for the whole grace: it is not coming");
			}
		}

		[Test]
		public void InstanceRoute_AFailedRowReleases()
		{
			LogAssert.AreEqual(Route.Release,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, SceneStatus.Failed, 1, Lookup.Absent, false, Grace),
				"Nothing makes a failed load ready.");
			LogAssert.AreEqual(Route.Release,
				WorldSceneRoutingRules.DecideInstanceRoute(Lookup.Found, (SceneStatus)99, 1, Lookup.Absent, false, Grace),
				"...or a status this build does not know.");
		}
	
		[Test]
		public void AServerAtItsPlayerCap_HasNoRoom()
		{
			Assert.AreEqual(100, WorldSceneRoutingRules.ServerRoom(600, 500));
			Assert.AreEqual(0, WorldSceneRoutingRules.ServerRoom(600, 600));
			Assert.AreEqual(0, WorldSceneRoutingRules.ServerRoom(600, 650), "past the cap (lingering bodies, a stale count) is no room, not negative");
			Assert.AreEqual(600, WorldSceneRoutingRules.ServerRoom(600, -3));
		}

		[Test]
		public void InstancesOnOneServer_ShareItsRoom()
		{
			int room = 50;
			Assert.AreEqual(40, WorldSceneRoutingRules.AllotFromServer(40, ref room), "the first instance takes what it can");
			Assert.AreEqual(10, WorldSceneRoutingRules.AllotFromServer(40, ref room), "the second only what the server has left");
			Assert.AreEqual(0, WorldSceneRoutingRules.AllotFromServer(40, ref room));
			Assert.AreEqual(0, room);
			int none = 0;
			Assert.AreEqual(0, WorldSceneRoutingRules.AllotFromServer(-5, ref none), "a full instance is allotted nothing");
		}

		[Test]
		public void OpenWorldRouting_AppliesThePerServerCapOnBothAddressPaths()
		{
			string source = ProjectFiles.ReadAllText("Assets/FishMMO/Server/Implementation/World/WorldServer/WorldScene/WorldSceneSystem.cs");
			StringAssert.Contains("capacityByHandle[instanceID] = AllotFor(serverId, maxClientsPerInstance - routedSeats.TakenInScene(instanceID, sceneData.CharacterCount));", source,
				"a cached scene server address still applies the cap");
			StringAssert.Contains("capacityByHandle[instanceID] = AllotFor(serverData.ID, maxClientsPerInstance - routedSeats.TakenInScene(instanceID, sd.CharacterCount));", source,
				"a freshly read scene server applies the cap");
			StringAssert.Contains("runtimeData.SceneServerCharacters[serverData.ID] = serverData.CharacterCount;", source,
				"the count is kept with the address so a cached pass knows it");
			StringAssert.Contains("TryGetInt(\"PlacementHardCapCharacters\"", source, "the world server reads the same key the scene servers do");
		}

		// ── Seats, new copies, bodies left in combat ──────────────────────────

		[Test]
		public void SeatsTaken_CountsEveryoneThereOrOnTheWayOnce()
		{
			Assert.AreEqual(12, WorldSceneRoutingRules.SeatsTaken(0, true, 4, 8), "nothing reported yet: the claims and the held seats");
			Assert.AreEqual(12, WorldSceneRoutingRules.SeatsTaken(10, true, 4, 8), "a report that has some of them adds nothing");
			Assert.AreEqual(30, WorldSceneRoutingRules.SeatsTaken(30, true, 4, 8), "a higher report stands (players who just left, or hold no claim)");
			Assert.AreEqual(18, WorldSceneRoutingRules.SeatsTaken(10, false, 0, 8), "with the claims unread the held ones are added, never assumed reported");
		}

		[Test]
		public void ANewCopy_IsOnlyForPlayersWithoutRoom()
		{
			Assert.AreEqual(7, WorldSceneRoutingRules.WaitingWithoutRoom(7, 0, 0));
			Assert.AreEqual(0, WorldSceneRoutingRules.WaitingWithoutRoom(2, 2, 0), "players held for their bodies cannot use one");
			Assert.AreEqual(0, WorldSceneRoutingRules.WaitingWithoutRoom(3, 0, 5), "players who joined during the pass fit in the seats it left");
			Assert.AreEqual(1, WorldSceneRoutingRules.WaitingWithoutRoom(8, 2, 5));
			Assert.AreEqual(3, WorldSceneRoutingRules.WaitingWithoutRoom(3, 0, -4));
		}

		[Test]
		public void ANewCopy_IsOnlyForSeatsTheServersHave()
		{
			var held = new System.Collections.Generic.Dictionary<long, int> { { 1, 15 }, { 2, 4 } };
			int Taken(long server, int reported) => System.Math.Max(reported, held.TryGetValue(server, out int on) ? on : 0);

			Assert.AreEqual(0, WorldSceneRoutingRules.SeatsForNewCopies(15, new[] { (1L, 2, 8), (2L, 1, 15) }, Taken), "full, though one has only reported those who arrived");
			Assert.AreEqual(11, WorldSceneRoutingRules.SeatsForNewCopies(15, new[] { (1L, 2, 8), (2L, 1, 0) }, Taken));
			Assert.AreEqual(15, WorldSceneRoutingRules.SeatsForNewCopies(15, new[] { (1L, 2, 8), (3L, 0, 0) }, Taken), "a server with no scene yet has all its room");
			Assert.AreEqual(7, WorldSceneRoutingRules.SeatsForNewCopies(15, new[] { (4L, 1, 20), (5L, 0, 8) }, Taken), "one over its cap takes nothing from another");
			Assert.AreEqual(0, WorldSceneRoutingRules.SeatsForNewCopies(15, new (long, int, int)[0], Taken), "no server to load it");
		}

		[Test]
		public void AScene_IsReachedOnItsLanesPort()
		{
			Assert.AreEqual(7790, WorldSceneRoutingRules.PortOf(7790, 0), "a server with one lane");
			Assert.AreEqual(7793, WorldSceneRoutingRules.PortOf(7790, 3));
			Assert.AreEqual(7790, WorldSceneRoutingRules.PortOf(7790, -1), "never a port of something else");
			Assert.AreEqual(ushort.MaxValue, WorldSceneRoutingRules.PortOf(ushort.MaxValue, 1), "nor one that does not exist");
		}

		[Test]
		public void ABodyLeftInCombat_IsWaitedForOnlyWhileAServerHoldsIt()
		{
			Assert.AreEqual(WorldSceneRoutingRules.BodyRoute.Reclaim, WorldSceneRoutingRules.DecideBodyRoute(true, 5, 5), "its scene is up, full or not: back to the body");
			Assert.AreEqual(WorldSceneRoutingRules.BodyRoute.Gone, WorldSceneRoutingRules.DecideBodyRoute(true, 0, 0), "nobody holds it after a restart: let in at once");
			Assert.AreEqual(WorldSceneRoutingRules.BodyRoute.Gone, WorldSceneRoutingRules.DecideBodyRoute(true, 0, 5), "nor when the scene is up but the body has ended");
			Assert.AreEqual(WorldSceneRoutingRules.BodyRoute.Wait, WorldSceneRoutingRules.DecideBodyRoute(true, 5, 0), "a claim that has not lapsed would refuse it anywhere else");
			Assert.AreEqual(WorldSceneRoutingRules.BodyRoute.Wait, WorldSceneRoutingRules.DecideBodyRoute(true, 5, 6));
			Assert.AreEqual(WorldSceneRoutingRules.BodyRoute.Wait, WorldSceneRoutingRules.DecideBodyRoute(false, 0, 5), "a failed read is not an answer");
		}

		[Test]
		public void TheDatabasesFlagMasks_MatchTheCharacterFlags()
		{
			string source = ProjectFiles.ReadAllText("../FishMMO-Database/FishMMO-DB/Npgsql/Services/Scene/Character/CharacterService.cs");
			StringAssert.Contains($"InInstanceFlagMask = 1 << {(int)CharacterFlags.IsInInstance};", source);
			StringAssert.Contains($"CombatLoggedFlagMask = 1 << {(int)CharacterFlags.IsCombatLogged};", source);
		}
}
}
