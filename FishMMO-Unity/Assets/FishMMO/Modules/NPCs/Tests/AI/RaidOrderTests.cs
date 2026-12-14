using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// Raid orders pinned without a scene: what each order lets an NPC do, the funnel that keeps it on its errand, its chase
	/// ranges and LOD floor, the marching column, where a march or retreat resumes, and the route's point spacing.
	/// </summary>
	public class RaidOrderTests
	{
		// --- What an order allows ----------------------------------------------------------------------------

		[TestCase(RaidOrder.None, true, true)]
		[TestCase(RaidOrder.March, true, true)]
		[TestCase(RaidOrder.Hold, true, true)]
		[TestCase(RaidOrder.Retreat, true, false)]
		[TestCase(RaidOrder.Flee, false, false)]
		[TestCase(RaidOrder.Captive, false, false)]
		public void AnOrderSaysWhetherItFightsBackAndWhetherItSweeps(RaidOrder order, bool answers, bool sweeps)
		{
			Assert.AreEqual(answers, RaidOrderRules.AnswersThreat(order), "answers a hit");
			Assert.AreEqual(sweeps, RaidOrderRules.Sweeps(order), "sweeps");
		}

		[Test]
		public void NoOrder_KeepsEveryTransition()
		{
			Assert.IsTrue(RaidOrderRules.KeepsTransition(RaidOrder.None, false, false));
			Assert.IsTrue(RaidOrderRules.KeepsTransition(RaidOrder.None, false, true));
		}

		[TestCase(RaidOrder.March)]
		[TestCase(RaidOrder.Hold)]
		[TestCase(RaidOrder.Retreat)]
		public void AnOrderThatFights_KeepsTheFight_ButNotACalmState(RaidOrder order)
		{
			Assert.IsTrue(RaidOrderRules.KeepsTransition(order, false, true), "attacking and combat sub-states stay");
			Assert.IsFalse(RaidOrderRules.KeepsTransition(order, false, false), "idle, wander, return home become the order's state");
			Assert.IsTrue(RaidOrderRules.KeepsTransition(order, true, false), "a raid state stays");
		}

		[TestCase(RaidOrder.Flee)]
		[TestCase(RaidOrder.Captive)]
		public void AnOrderThatNeverFights_TurnsEvenAFightIntoItsOwnState(RaidOrder order)
		{
			Assert.IsFalse(RaidOrderRules.KeepsTransition(order, false, true));
			Assert.IsFalse(RaidOrderRules.KeepsTransition(order, false, false));
			Assert.IsTrue(RaidOrderRules.KeepsTransition(order, true, false));
		}

		[Test]
		public void ChaseRanges_ByOrder()
		{
			Assert.AreEqual(RaidOrderRules.MarchChaseMetres, RaidOrderRules.ChaseRange(RaidOrder.March, 30f));
			Assert.AreEqual(30f + RaidOrderRules.HoldChaseMarginMetres, RaidOrderRules.ChaseRange(RaidOrder.Hold, 30f),
				"a hold chases no further than its radius plus the margin");
			Assert.AreEqual(RaidOrderRules.RetreatChaseMetres, RaidOrderRules.ChaseRange(RaidOrder.Retreat, 30f));
			Assert.IsTrue(float.IsPositiveInfinity(RaidOrderRules.ChaseRange(RaidOrder.None, 30f)));
			Assert.IsTrue(float.IsPositiveInfinity(RaidOrderRules.ChaseRange(RaidOrder.Captive, 30f)));
		}

		[Test]
		public void AnOrder_HoldsTheBrainAtNearbyAtLeast()
		{
			Assert.AreEqual(AILodTier.Dormant, RaidOrderRules.ClampTier(RaidOrder.None, AILodTier.Dormant), "no order: the tier is left alone");
			Assert.AreEqual(AILodTier.Far, RaidOrderRules.ClampTier(RaidOrder.None, AILodTier.Far));
			foreach (RaidOrder order in new[] { RaidOrder.March, RaidOrder.Hold, RaidOrder.Retreat, RaidOrder.Flee, RaidOrder.Captive })
			{
				Assert.AreEqual(AILodTier.Nearby, RaidOrderRules.ClampTier(order, AILodTier.Dormant), order.ToString());
				Assert.AreEqual(AILodTier.Nearby, RaidOrderRules.ClampTier(order, AILodTier.Far), order.ToString());
				Assert.AreEqual(AILodTier.Nearby, RaidOrderRules.ClampTier(order, AILodTier.Nearby), order.ToString());
				Assert.AreEqual(AILodTier.Active, RaidOrderRules.ClampTier(order, AILodTier.Active), order.ToString());
			}
		}

		// --- The column --------------------------------------------------------------------------------------

		[Test]
		public void TheColumn_IsThreeFilesAbreast()
		{
			float s = RaidOrderRules.ColumnSpacingMetres;
			Assert.AreEqual(-s, RaidOrderRules.ColumnOffset(0));
			Assert.AreEqual(0f, RaidOrderRules.ColumnOffset(1));
			Assert.AreEqual(s, RaidOrderRules.ColumnOffset(2));
			Assert.AreEqual(RaidOrderRules.ColumnOffset(0), RaidOrderRules.ColumnOffset(3), "the fourth marcher walks behind the first");
			Assert.AreEqual(RaidOrderRules.ColumnOffset(2), RaidOrderRules.ColumnOffset(-1), "a negative slot still lands on a file");
		}

		[Test]
		public void AFile_IsOffsetAcrossTheLeg_ExceptAtTheEnd()
		{
			Vector3 previous = Vector3.zero;
			Vector3 point = new Vector3(0f, 0f, 25f);
			Vector3 right = RaidOrderRules.FileTarget(previous, point, 2, last: false);
			Assert.AreEqual(RaidOrderRules.ColumnSpacingMetres, right.x, 1e-4f, "walking north, the right file is east of the point");
			Assert.AreEqual(25f, right.z, 1e-4f);
			Vector3 left = RaidOrderRules.FileTarget(previous, point, 0, last: false);
			Assert.AreEqual(-RaidOrderRules.ColumnSpacingMetres, left.x, 1e-4f);
			Assert.AreEqual(point, RaidOrderRules.FileTarget(previous, point, 2, last: true), "the party gathers on the end itself");
			Assert.AreEqual(point, RaidOrderRules.FileTarget(point, point, 2, last: false), "a leg of no length has no across");
		}

		[Test]
		public void AMarcher_WaitsForItsParty_OnlyWhenAhead_AndNotForever()
		{
			Assert.IsFalse(RaidOrderRules.WaitsForParty(3, 3, 0f));
			Assert.IsFalse(RaidOrderRules.WaitsForParty(4, 3, 0f), "one point ahead is still together");
			Assert.IsTrue(RaidOrderRules.WaitsForParty(5, 3, 0f));
			Assert.IsFalse(RaidOrderRules.WaitsForParty(5, 3, RaidOrderRules.MaxWaitSeconds), "a stuck packmate cannot stall the march");
		}

		// --- Resuming a route --------------------------------------------------------------------------------

		private static List<Vector3> Line(int points, float step)
		{
			var route = new List<Vector3>();
			for (int i = 1; i <= points; i++)
			{
				route.Add(new Vector3(0f, 0f, i * step));
			}
			return route;
		}

		[Test]
		public void AMarch_ResumesFromTheNearestPointAhead()
		{
			List<Vector3> route = Line(6, 25f);
			Assert.AreEqual(0, RaidOrderRules.ResumeIndex(route, 0, new Vector3(0f, 0f, 5f)));
			Assert.AreEqual(3, RaidOrderRules.ResumeIndex(route, 1, new Vector3(3f, 0f, 98f)), "a fight carried it along: on from there");
			Assert.AreEqual(4, RaidOrderRules.ResumeIndex(route, 4, new Vector3(0f, 0f, 20f)), "never back to a point already passed");
			Assert.AreEqual(5, RaidOrderRules.ResumeIndex(route, 9, Vector3.zero), "clamped to the route");
			Assert.AreEqual(0, RaidOrderRules.ResumeIndex(new List<Vector3>(), 3, Vector3.zero));
		}

		[Test]
		public void ARetreat_ResumesFromTheNearestPointBehind()
		{
			List<Vector3> route = Line(6, 25f);
			Assert.AreEqual(5, RaidOrderRules.NearestIndex(route, new Vector3(0f, 0f, 160f)));
			Assert.AreEqual(1, RaidOrderRules.ResumeIndexBackward(route, 5, new Vector3(0f, 0f, 52f)));
			Assert.AreEqual(2, RaidOrderRules.ResumeIndexBackward(route, 2, new Vector3(0f, 0f, 150f)), "never forward again");
		}

		// --- Route points ------------------------------------------------------------------------------------

		private static List<Vector3> Resample(float step, params Vector3[] polyline)
		{
			var into = new List<Vector3>();
			RaidRoute.Resample(polyline, polyline.Length, step, into);
			return into;
		}

		[Test]
		public void AStraightRoute_HasAPointEveryStep_EndingOnTheEnd()
		{
			List<Vector3> points = Resample(25f, Vector3.zero, new Vector3(0f, 0f, 100f));
			Assert.AreEqual(4, points.Count);
			for (int i = 0; i < points.Count; i++)
			{
				Assert.AreEqual((i + 1) * 25f, points[i].z, 1e-3f);
			}
		}

		[Test]
		public void ARemainderLongerThanAQuarterStep_AddsTheEnd_AShorterOneIsMergedIntoIt()
		{
			List<Vector3> longer = Resample(25f, Vector3.zero, new Vector3(0f, 0f, 60f));
			Assert.AreEqual(3, longer.Count);
			Assert.AreEqual(50f, longer[1].z, 1e-3f);
			Assert.AreEqual(60f, longer[2].z, 1e-3f);

			List<Vector3> shorter = Resample(25f, Vector3.zero, new Vector3(0f, 0f, 52f));
			Assert.AreEqual(2, shorter.Count, "no point two metres from the end");
			Assert.AreEqual(25f, shorter[0].z, 1e-3f);
			Assert.AreEqual(52f, shorter[1].z, 1e-3f);
		}

		[Test]
		public void PointsAreMeasuredAlongThePath_AroundCorners()
		{
			List<Vector3> points = Resample(25f, Vector3.zero, new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 30f));
			Assert.AreEqual(3, points.Count);
			Assert.AreEqual(25f, points[0].x, 1e-3f);
			Assert.AreEqual(0f, points[0].z, 1e-3f);
			Assert.AreEqual(30f, points[1].x, 1e-3f);
			Assert.AreEqual(20f, points[1].z, 1e-3f, "5 m left of the first leg plus 20 m of the second");
			Assert.AreEqual(new Vector3(30f, 0f, 30f), points[2]);
		}

		[Test]
		public void AShortOrEmptyRoute_IsJustItsEnd_OrNothing()
		{
			Assert.AreEqual(1, Resample(25f, Vector3.zero, new Vector3(0f, 0f, 10f)).Count);
			Assert.AreEqual(1, Resample(25f, Vector3.one, Vector3.one).Count, "a route of no length is its end");
			Assert.AreEqual(0, Resample(25f, Vector3.one).Count, "one point is no route");
			Assert.AreEqual(0, Resample(0f, Vector3.zero, Vector3.one * 50f).Count, "no step, no points");
		}

		[Test]
		public void ARoute_InAnUnloadedScene_IsRefused()
		{
			var into = new List<Vector3> { Vector3.one };
			Assert.IsFalse(RaidRoute.TryBuild(default, Vector3.zero, Vector3.forward * 100f, 25f, into));
			Assert.AreEqual(0, into.Count);
		}

		// --- The states --------------------------------------------------------------------------------------

		[Test]
		public void EveryOrderHasAState_ThatNeverLeashes_AndRunsAsCustom()
		{
			Assert.IsNull(RaidStates.For(RaidOrder.None));
			foreach (RaidOrder order in new[] { RaidOrder.March, RaidOrder.Hold, RaidOrder.Retreat, RaidOrder.Flee, RaidOrder.Captive })
			{
				RaidAIState state = RaidStates.For(order);
				Assert.IsNotNull(state, order.ToString());
				Assert.AreEqual(order, state.Order);
				Assert.AreSame(state, RaidStates.For(order), "one shared instance");
				Assert.AreEqual(0f, state.LeashUpdateRate, "the leash never warps a raider home");
				Assert.IsFalse(state.KeepsCombatTarget);
				Assert.AreEqual(AIStateKind.Custom, AIStateRegistry.ResolveKind(state));
				Assert.Greater(state.GetUpdateRate(), 0f);
			}
		}
	}

	/// <summary>
	/// The settlement override's raid additions: an allegiance for every NPC a site spawns, and a garrison-only ruin whose
	/// civilian spawners stay empty; and finding a site's spawners in a scene copy.
	/// </summary>
	public class SiteSpawnOverrideRaidTests
	{
		[Test]
		public void TheNewFields_AreChanges()
		{
			Assert.IsTrue(default(SiteSpawnOverride).IsNone);
			Assert.IsFalse(new SiteSpawnOverride { GarrisonOnly = true }.IsNone);
			RaceTemplate faction = ScriptableObject.CreateInstance<RaceTemplate>();
			try
			{
				Assert.IsFalse(new SiteSpawnOverride { Allegiance = faction }.IsNone);
			}
			finally
			{
				Object.DestroyImmediate(faction);
			}
		}

		[TestCase(false, false, NPCWardDuty.Civilian, false)]
		[TestCase(false, false, NPCWardDuty.Guard, false)]
		[TestCase(true, false, NPCWardDuty.Guard, true)]
		[TestCase(true, false, NPCWardDuty.Civilian, true)]
		[TestCase(false, true, NPCWardDuty.Civilian, true)]
		[TestCase(false, true, NPCWardDuty.None, true)]
		[TestCase(false, true, NPCWardDuty.Guard, false)]
		[TestCase(false, true, NPCWardDuty.Patrol, false)]
		public void WhoSpawnsNothing(bool suppressed, bool garrisonOnly, NPCWardDuty duty, bool nothing)
		{
			var value = new SiteSpawnOverride { Suppressed = suppressed, GarrisonOnly = garrisonOnly };
			Assert.AreEqual(nothing, SpawnerSiteOverrides.SpawnsNothing(value, duty));
		}

		[Test]
		public void TheSitesAllegiance_WinsOverTheEntrys()
		{
			RaceTemplate site = ScriptableObject.CreateInstance<RaceTemplate>();
			RaceTemplate entry = ScriptableObject.CreateInstance<RaceTemplate>();
			try
			{
				Assert.AreSame(site, SpawnerSiteOverrides.AllegianceFor(site, entry));
				Assert.AreSame(entry, SpawnerSiteOverrides.AllegianceFor(null, entry));
				Assert.IsNull(SpawnerSiteOverrides.AllegianceFor(null, null));
			}
			finally
			{
				Object.DestroyImmediate(site);
				Object.DestroyImmediate(entry);
			}
		}

		private static string CutName(string site, string what, int id) => $"{site} {what} [{(uint)id:x8}]";

		private static void Ward(SpawnerDefinition definition, string name, NPCWardDuty duty)
		{
			definition.Name = name;
			definition.Ward = new NPCWardSettings { Enabled = true, WardId = 7, WardName = "Ashford", Duty = duty };
		}

		[Test]
		public void AGarrisonOnlyRuin_SpawnsItsGuards_ButNotItsTownsfolk()
		{
			System.Func<UnityEngine.SceneManagement.Scene, int, SiteSpawnOverride> before = SpawnerSiteOverrides.Resolver;
			try
			{
				SpawnerSiteOverrides.Resolver = (scene, site) => site == 42 ? new SiteSpawnOverride { GarrisonOnly = true } : default;
				var scheduler = new SpawnerScheduler();

				SpawnerRuntime townsfolk = SpawnerTestKit.NewRuntime(scheduler, 3, d => Ward(d, CutName("Ashford", "Townsfolk Spawner", 42), NPCWardDuty.Civilian));
				Assert.IsTrue(townsfolk.SpawnsNothing);
				Assert.AreEqual(SpawnOutcome.Suppressed, townsfolk.SpawnObject());
				Assert.AreEqual(0, townsfolk.SpawnedCount);

				SpawnerRuntime guards = SpawnerTestKit.NewRuntime(scheduler, 3, d => Ward(d, CutName("Ashford", "Guard Spawner", 42), NPCWardDuty.Guard));
				Assert.IsFalse(guards.SpawnsNothing);
				Assert.AreEqual(SpawnOutcome.Spawned, guards.SpawnObject());

				SpawnerRuntime patrol = SpawnerTestKit.NewRuntime(scheduler, 3, d => Ward(d, CutName("Ashford", "Perimeter Patrol Spawner", 42), NPCWardDuty.Patrol));
				Assert.AreEqual(SpawnOutcome.Spawned, patrol.SpawnObject());

				SpawnerRuntime elsewhere = SpawnerTestKit.NewRuntime(scheduler, 3, d => Ward(d, CutName("Brook", "Townsfolk Spawner", 43), NPCWardDuty.Civilian));
				Assert.AreEqual(SpawnOutcome.Spawned, elsewhere.SpawnObject(), "another site is untouched");
			}
			finally
			{
				SpawnerSiteOverrides.Resolver = before;
			}
		}

		[Test]
		public void ARuntimeKnowsTheSiteItsNameCarries_TownPeopleOrNot()
		{
			var scheduler = new SpawnerScheduler();
			SpawnerRuntime camp = SpawnerTestKit.NewRuntime(scheduler, 3, d => d.Name = CutName("Bandit Camp", "MonsterPack Spawner", 9));
			Assert.AreEqual(9, camp.NamedSiteId);
			Assert.AreEqual(-1, camp.SiteId, "a camp's pack takes no settlement override");
			Assert.IsFalse(camp.IsTownPeople);

			SpawnerRuntime guards = SpawnerTestKit.NewRuntime(scheduler, 3, d => Ward(d, CutName("Ashford", "Guard Spawner", 42), NPCWardDuty.Guard));
			Assert.AreEqual(42, guards.NamedSiteId);
			Assert.AreEqual(42, guards.SiteId);
			Assert.IsTrue(guards.IsTownPeople);
			Assert.AreEqual(NPCWardDuty.Guard, guards.WardDuty);

			SpawnerRuntime plain = SpawnerTestKit.NewRuntime(scheduler, 3);
			Assert.AreEqual(-1, plain.NamedSiteId);
		}

		[Test]
		public void AReleasedOccupant_LeavesTheBooks_WithNoRespawnOwed()
		{
			SpawnerRuntime runtime = SpawnerTestKit.NewRuntime(new SpawnerScheduler(), 3);
			var occupant = new FakeSpawnable(5);
			runtime.Track(occupant, null);
			Assert.IsTrue(runtime.Release(occupant));
			Assert.AreEqual(0, runtime.SpawnedCount);
			Assert.IsNull(occupant.Spawner);
			Assert.AreEqual(0, runtime.PendingRespawnCount);
			Assert.IsFalse(runtime.Release(occupant), "only once");
		}

		[Test]
		public void ASitesSpawners_AreFoundInTheirSceneCopy()
		{
			SpawnerHost host = new SpawnerHost(null, null);
			SceneSpawnTable table = ScriptableObject.CreateInstance<SceneSpawnTable>();
			UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			try
			{
				SpawnerDefinition Def(string name, NPCWardDuty duty)
				{
					var definition = new SpawnerDefinition
					{
						Name = name,
						Spawnables = new List<SpawnableSettings> { new ItemSpawnableSettings { MinimumRespawnTime = 600f, MaximumRespawnTime = 600f } },
					};
					if (duty != NPCWardDuty.None)
					{
						definition.Ward = new NPCWardSettings { Enabled = true, WardId = 7, WardName = "Ashford", Duty = duty };
					}
					return definition;
				}
				table.Spawners.Add(Def(CutName("Ashford", "Guard Spawner", 42), NPCWardDuty.Guard));
				table.Spawners.Add(Def(CutName("Ashford", "Townsfolk Spawner", 42), NPCWardDuty.Civilian));
				table.Spawners.Add(Def(CutName("Bandit Camp", "MonsterPack Spawner", 9), NPCWardDuty.None));
				table.Spawners.Add(Def(CutName("Bandit Camp", "Elite Spawner", 9), NPCWardDuty.None));
				table.Spawners.Add(Def("Hand Placed Wolves", NPCWardDuty.None));
				host.QueueScene(scene, table);

				var into = new List<SpawnerRuntime>();
				Assert.IsTrue(host.TryGetSiteSpawners(scene, 42, true, into));
				Assert.AreEqual(2, into.Count, "the town's guards and townsfolk");
				Assert.IsTrue(host.TryGetSiteSpawners(scene, 9, false, into));
				Assert.AreEqual(2, into.Count, "the camp's pack and elite");
				Assert.IsTrue(host.TryGetSiteSpawners(scene, 42, false, into));
				Assert.AreEqual(0, into.Count, "a town's people are not its other spawners");
				Assert.IsTrue(host.TryGetSiteSpawners(scene, 9, true, into));
				Assert.AreEqual(0, into.Count, "a camp has no town people");

				host.StopScene(scene.handle);
				Assert.IsFalse(host.TryGetSiteSpawners(scene, 42, true, into));
				Assert.AreEqual(0, into.Count);
			}
			finally
			{
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
				Object.DestroyImmediate(table);
			}
		}
	}
}
