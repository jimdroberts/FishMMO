using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Nucleus.Integrations.Unity.Systems;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.UnitTests.PointsOfInterest
{
	/// <summary>
	/// Pins the cut's half of the town watch: which duty each settlement spawner takes, the ward id, how many ride the
	/// perimeter patrol, the loop it rides (and when there is none), the race-fitting mount, that a second run changes
	/// nothing, and that every stone-site template carries its Gate Stone.
	/// </summary>
	[TestFixture]
	public class TownWatchTests
	{
		private Scene scene;

		[TearDown]
		public void TearDown()
		{
			if (scene.IsValid())
			{
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				scene = default;
			}
		}

		private static Vector3? Flat(float x, float z) => new Vector3(x, 0.0f, z);

		#region Wards

		[Test]
		public void DutyOf_GuardsGuard_PatrolPatrols_PeopleAreCivilians_HostilesAndThingsAreNone()
		{
			Assert.AreEqual(NPCWardDuty.Guard, PointOfInterestTownWatch.DutyOf("Testford Guard Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.Patrol, PointOfInterestTownWatch.DutyOf("Testford Perimeter Patrol Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.Civilian, PointOfInterestTownWatch.DutyOf("Testford Townsfolk Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.Civilian, PointOfInterestTownWatch.DutyOf("Testford Merchant Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.Civilian, PointOfInterestTownWatch.DutyOf("Testford Stablemaster Spawner [0000abcd]", true), "a module's service NPC is a civilian too");
			Assert.AreEqual(NPCWardDuty.None, PointOfInterestTownWatch.DutyOf("Testford MonsterPack Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.None, PointOfInterestTownWatch.DutyOf("Testford Elite Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.None, PointOfInterestTownWatch.DutyOf("Testford Boss Spawner [0000abcd]", true));
			Assert.AreEqual(NPCWardDuty.None, PointOfInterestTownWatch.DutyOf("Testford Iron Vein Spawner 1 [0000abcd]", false), "a gathering node is no one");
			// A site whose own name says "Guard" is not a guard spawner by that alone.
			Assert.AreEqual(NPCWardDuty.Civilian, PointOfInterestTownWatch.DutyOf("Old Guard Merchant Spawner [0000abcd]", true));
		}

		[Test]
		public void WardId_IsTheUnlockIndex_ElseAboveEveryUnlockIndex()
		{
			Assert.AreEqual(7, PointOfInterestTownWatch.WardIdOf(new PointOfInterestRecord { Id = 123456, UnlockIndex = 7 }));
			int fallback = PointOfInterestTownWatch.WardIdOf(new PointOfInterestRecord { Id = -98765, UnlockIndex = -1 });
			Assert.Greater(fallback, WaypointUnlockMask.MaxIndex, "a fallback id never meets an unlock index");
			Assert.AreEqual(fallback, PointOfInterestTownWatch.WardIdOf(new PointOfInterestRecord { Id = -98765, UnlockIndex = -1 }), "stable");
		}

		[Test]
		public void Wards_AreOnlyThePlacesPeopleLive()
		{
			Assert.IsTrue(PointOfInterestTownWatch.HasWard(new PointOfInterestRecord { Kind = POIType.Village }));
			Assert.IsTrue(PointOfInterestTownWatch.HasWard(new PointOfInterestRecord { Kind = POIType.Capital }));
			Assert.IsTrue(PointOfInterestTownWatch.HasWard(new PointOfInterestRecord { Kind = POIType.Castle }));
			Assert.IsFalse(PointOfInterestTownWatch.HasWard(new PointOfInterestRecord { Kind = POIType.BanditCamp }));
			Assert.IsFalse(PointOfInterestTownWatch.HasWard(new PointOfInterestRecord { Kind = POIType.StoneCircle }));
		}

		[Test]
		public void SameWardAndSameRoute_CompareToTheMillimetreAndCentimetre()
		{
			var record = new PointOfInterestRecord { Name = "Testford", Kind = POIType.Town, Position = new Vector3(1f, 2f, 3f), Radius = 30f, UnlockIndex = 4 };
			NPCWardSettings a = PointOfInterestTownWatch.WardFor(record, NPCWardDuty.Guard);
			NPCWardSettings b = PointOfInterestTownWatch.WardFor(record, NPCWardDuty.Guard);
			Assert.IsTrue(a.Enabled);
			Assert.AreEqual(4, a.WardId);
			Assert.AreEqual("Testford", a.WardName);
			Assert.IsTrue(PointOfInterestTownWatch.SameWard(a, b));
			b.Duty = NPCWardDuty.Civilian;
			Assert.IsFalse(PointOfInterestTownWatch.SameWard(a, b));
			Assert.IsFalse(PointOfInterestTownWatch.SameWard(a, new NPCWardSettings()), "an unwarded spawner is written");

			var route = new List<Vector3> { Vector3.zero, Vector3.right * 10f };
			Assert.IsTrue(PointOfInterestTownWatch.SameRoute(route, new List<Vector3> { new Vector3(0.001f, 0f, 0f), Vector3.right * 10f }));
			Assert.IsFalse(PointOfInterestTownWatch.SameRoute(route, new List<Vector3> { Vector3.zero }));
			Assert.IsFalse(PointOfInterestTownWatch.SameRoute(route, new List<Vector3> { Vector3.zero, Vector3.right * 11f }));
		}

		#endregion

		#region Patrol

		[Test]
		public void PatrolCount_OneAtTheSmallest_FourAtACapital()
		{
			Assert.AreEqual(1, PointOfInterestTownWatch.PatrolCount(POIType.Village, 0));
			Assert.AreEqual(2, PointOfInterestTownWatch.PatrolCount(POIType.Town, 1));
			Assert.AreEqual(3, PointOfInterestTownWatch.PatrolCount(POIType.City, 2));
			Assert.AreEqual(4, PointOfInterestTownWatch.PatrolCount(POIType.Capital, 2));
			Assert.AreEqual(3, PointOfInterestTownWatch.PatrolCount(POIType.City, 9), "size classes past the largest count as the largest");
			Assert.AreEqual(4, PointOfInterestTownWatch.PatrolCount(POIType.Capital, 9));
			Assert.AreEqual(1, PointOfInterestTownWatch.PatrolCount(POIType.Village, -3));
		}

		[Test]
		public void Route_IsAClosedRingJustOutsideTheEdge_OfEightToSixteenPoints()
		{
			var centre = new Vector2(100f, -50f);
			foreach (float radius in new[] { 8f, 30f, 60f, 400f })
			{
				List<Vector3> route = PerimeterPatrolRoute.Build(centre, null, radius, Flat, out int dropped);
				Assert.AreEqual(0, dropped);
				Assert.That(route.Count, Is.InRange(PerimeterPatrolRoute.MinPoints, PerimeterPatrolRoute.MaxPoints), $"radius {radius}");
				float ring = radius * PerimeterPatrolRoute.EdgeScale + PerimeterPatrolRoute.EdgeMarginMetres;
				foreach (Vector3 p in route)
				{
					float d = new Vector2(p.x - centre.x, p.z - centre.y).magnitude;
					Assert.AreEqual(ring, d, 0.01f, "each point stands on the ring, just outside the edge");
					Assert.Greater(d, radius);
				}
			}
			Assert.AreEqual(PerimeterPatrolRoute.MinPoints, PerimeterPatrolRoute.PointCount(null, 8f), "a hamlet still gets a loop");
			Assert.AreEqual(PerimeterPatrolRoute.MaxPoints, PerimeterPatrolRoute.PointCount(null, 400f), "a capital's loop stays cheap");
		}

		[Test]
		public void Route_FollowsTheOutline()
		{
			// Long north-south, narrow east-west.
			float[] outline = new float[PointOfInterestOutline.Bearings];
			for (int k = 0; k < outline.Length; k++)
			{
				Vector2 d = PointOfInterestOutline.Direction(k, outline.Length);
				outline[k] = Mathf.Lerp(15f, 45f, Mathf.Abs(d.y));
			}
			List<Vector3> route = PerimeterPatrolRoute.Build(Vector2.zero, outline, 45f, Flat, out _);
			Vector3 north = route[0];
			Vector3 east = route.OrderByDescending(p => p.x).First();
			Assert.AreEqual(45f * PerimeterPatrolRoute.EdgeScale + PerimeterPatrolRoute.EdgeMarginMetres, north.z, 0.01f, "north, it rides just past the far end");
			// Round its bounding circle the loop would reach 56.75 m east too; hugging the outline it stays far nearer.
			Assert.Less(east.x, 45f, "the loop hugs a long town, not its bounding circle");
		}

		[Test]
		public void Route_NudgesARefusedPointOutward()
		{
			float ring = 30f * PerimeterPatrolRoute.EdgeScale + PerimeterPatrolRoute.EdgeMarginMetres;
			// A ditch round the town: nothing stands within 4 m outside the ring.
			Vector3? Ditch(float x, float z)
			{
				float d = new Vector2(x, z).magnitude;
				return d < ring + 4f ? (Vector3?)null : new Vector3(x, 1f, z);
			}
			List<Vector3> route = PerimeterPatrolRoute.Build(Vector2.zero, null, 30f, Ditch, out int dropped);
			Assert.AreEqual(0, dropped);
			Assert.IsNotEmpty(route);
			foreach (Vector3 p in route)
			{
				Assert.AreEqual(ring + 6f, new Vector2(p.x, p.z).magnitude, 0.01f, "the first outward step that stands");
				Assert.AreEqual(1f, p.y, "on the ground the probe gives");
			}
		}

		[Test]
		public void Route_SkipsPointsWithNoStandingSpot()
		{
			// A lake south of the town: nothing stands below z = -5.
			Vector3? Shore(float x, float z) => z < -5f ? (Vector3?)null : new Vector3(x, 0f, z);
			List<Vector3> route = PerimeterPatrolRoute.Build(Vector2.zero, null, 30f, Shore, out int dropped);
			Assert.Greater(dropped, 0);
			Assert.GreaterOrEqual(route.Count, PerimeterPatrolRoute.MinUsablePoints);
			Assert.IsTrue(route.All(p => p.z >= -5f), "no point in the lake");
		}

		[Test]
		public void Route_WithTooFewPoints_IsNoRoute()
		{
			Assert.IsEmpty(PerimeterPatrolRoute.Build(Vector2.zero, null, 30f, (x, z) => null, out int all));
			Assert.AreEqual(PerimeterPatrolRoute.PointCount(null, 30f), all);

			// Only a narrow wedge to the north stands: two or three points, not a loop.
			Vector3? Wedge(float x, float z) => z > 0f && Mathf.Abs(x) < z * 0.5f ? new Vector3(x, 0f, z) : (Vector3?)null;
			Assert.IsEmpty(PerimeterPatrolRoute.Build(Vector2.zero, null, 30f, Wedge, out _));
			Assert.IsEmpty(PerimeterPatrolRoute.Build(Vector2.zero, null, 30f, null, out _), "no probe, no loop");
		}

		#endregion

		#region Mounts

		[Test]
		public void Mounts_HorseByDefault_AndRaceFitting()
		{
			Assert.AreEqual(TownWatchMounts.Horse, TownWatchMounts.DefaultMount);
			Assert.AreEqual(TownWatchMounts.Horse, TownWatchMounts.MountFor(null, null));
			Assert.AreEqual(TownWatchMounts.Horse, TownWatchMounts.MountFor("human", "Humanoid"));
			Assert.AreEqual(TownWatchMounts.Horse, TownWatchMounts.MountFor("elf", "Humanoid"));
			Assert.AreEqual(TownWatchMounts.Llama, TownWatchMounts.MountFor("dwarf", "Humanoid"));
			Assert.AreEqual(TownWatchMounts.GiantFrog, TownWatchMounts.MountFor("reedfolk", "Humanoid"));
			Assert.AreEqual(TownWatchMounts.GiantFrog, TownWatchMounts.MountFor("merfolk", "Aquatic"), "a category row serves a race with none of its own");
			Assert.AreEqual(TownWatchMounts.Cow, TownWatchMounts.MountFor("frostgiant", "Giant"));
			Assert.AreEqual(TownWatchMounts.OnFoot, TownWatchMounts.MountFor("centaur", "Beastfolk"));
		}

		[Test]
		public void Mounts_NeverADragon_AndEveryNamedMountExists()
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(RaceTemplate)))
			{
				RaceTemplate race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				Assert.AreNotEqual(TownWatchMounts.ForbiddenMount, TownWatchMounts.MountFor(race), race != null ? race.name : guid);
			}
			Assert.AreEqual(TownWatchMounts.Horse, TownWatchMounts.MountFor("dragon", "Draconic"));

			var named = new HashSet<string>(TownWatchMounts.ByRace.Values.Concat(TownWatchMounts.ByCategory.Values)) { TownWatchMounts.DefaultMount };
			named.Remove(TownWatchMounts.OnFoot);
			foreach (string mount in named)
			{
				Assert.AreNotEqual(TownWatchMounts.ForbiddenMount, mount);
				ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(ProjectFiles.Path(TownWatchMounts.PathOf(mount)));
				Assert.IsNotNull(asset, $"no mount asset for '{mount}'");
				Assert.IsTrue(TownWatchMounts.IsBuff(asset), $"'{mount}' is a buff template");
			}
		}

		#endregion

		#region Built on a scene

		private PointOfInterestSiteContext Settlement(POIType kind, byte sizeClass)
		{
			if (!scene.IsValid())
			{
				scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			}
			var record = new PointOfInterestRecord
			{
				Id = 0x2345BCDE,
				Kind = kind,
				Position = new Vector3(10.0f, 0.0f, -20.0f),
				Radius = 30.0f,
				SizeClass = sizeClass,
				Name = "Testford",
				// No race: the NPC table's rows serve the base prefabs, so the test saves no race copy.
				Race = string.Empty,
				SiteSeed = 1,
				UnlockIndex = 5,
			};
			var root = new GameObject("Testford");
			SceneManager.MoveGameObjectToScene(root, scene);
			return new PointOfInterestSiteContext
			{
				Scene = scene,
				Root = root.transform,
				Record = record,
				GroundAt = (x, z) => 0.0f,
				Notes = new List<string>(),
			};
		}

		private static List<SpawnableSettings> Npc(string path)
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(path));
			Assert.IsNotNull(prefab, path);
			return PointOfInterestFeatureKit.NpcSpawnables(new[] { new PointOfInterestNpcChoice { Prefab = prefab, Weight = 1f } }, null);
		}

		[Test]
		public void ApplyToSite_WardsEverySpawner_AddsAMountedPatrol_AndASecondRunChangesNothing()
		{
			PointOfInterestSiteContext context = Settlement(POIType.Town, 1);
			ObjectSpawner guards = PointOfInterestFeatureKit.AddSpawner(context, PointOfInterestFeatureKit.UniqueName(context, "Guard Spawner"),
				Vector2.zero, Npc(PointOfInterestNpcTable.GuardPath), 3, 5f);
			ObjectSpawner merchant = PointOfInterestFeatureKit.AddSpawner(context, PointOfInterestFeatureKit.UniqueName(context, "Merchant Spawner"),
				Vector2.zero, Npc(PointOfInterestNpcTable.MerchantPath), 1, 0f);

			PointOfInterestTownWatch.Outcome first = PointOfInterestTownWatch.ApplyToSite(context, Flat);
			Assert.AreEqual(1, first.PatrolsAdded, string.Join("\n", context.Notes));
			Assert.AreEqual(2, first.WardsWritten);

			Assert.AreEqual(NPCWardDuty.Guard, guards.Ward.Duty);
			Assert.AreEqual(NPCWardDuty.Civilian, merchant.Ward.Duty);
			Assert.AreEqual(5, merchant.Ward.WardId);
			Assert.AreEqual("Testford", merchant.Ward.WardName);
			Assert.AreEqual(30f, merchant.Ward.Radius);

			ObjectSpawner patrol = context.Root.GetComponentsInChildren<ObjectSpawner>(true)
				.Single(s => s.gameObject.name.Contains(PointOfInterestTownWatch.PatrolWhat));
			Assert.AreEqual(ObjectSpawner.EditorOnlyTag, patrol.tag);
			Assert.IsNull(patrol.GetComponent<NetworkSystemObject>(), "a spawner is authoring-only");
			Assert.AreEqual(NPCWardDuty.Patrol, patrol.Ward.Duty);
			Assert.AreEqual(5, patrol.Ward.WardId, "one settlement, one ward");
			Assert.AreEqual(PointOfInterestTownWatch.PatrolCount(POIType.Town, 1), patrol.MaxSpawnCount);
			Assert.That(patrol.PatrolRoute.Count, Is.InRange(PerimeterPatrolRoute.MinPoints, PerimeterPatrolRoute.MaxPoints));
			Assert.AreEqual(patrol.PatrolRoute[0], patrol.transform.position, "the patrol starts on its loop");
			Assert.AreEqual(guards.Spawnables[0].NetworkObject, patrol.Spawnables[0].NetworkObject, "the patrol rides the site's own guards");
			Assert.AreNotSame(guards.Spawnables[0], patrol.Spawnables[0], "a copy, never a shared managed reference");

			var serialized = new SerializedObject(patrol);
			Object mount = serialized.FindProperty("Spawnables").GetArrayElementAtIndex(0).FindPropertyRelative("Mount").objectReferenceValue;
			Assert.IsNotNull(mount, "each rider has a mount: " + string.Join("\n", context.Notes));
			Assert.IsTrue(TownWatchMounts.IsBuff(mount));
			Assert.AreNotEqual(TownWatchMounts.ForbiddenMount, mount.name);

			PointOfInterestTownWatch.Outcome second = PointOfInterestTownWatch.ApplyToSite(context, Flat);
			Assert.IsFalse(second.Changed, second.ToString());
			Assert.AreEqual(1, context.Root.GetComponentsInChildren<ObjectSpawner>(true).Count(s => s.gameObject.name.Contains(PointOfInterestTownWatch.PatrolWhat)));
		}

		[Test]
		public void ApplyToSite_WithNoLoop_PlacesNoPatrolAndSaysSo()
		{
			PointOfInterestSiteContext context = Settlement(POIType.Village, 0);
			PointOfInterestFeatureKit.AddSpawner(context, PointOfInterestFeatureKit.UniqueName(context, "Townsfolk Spawner"),
				Vector2.zero, Npc(PointOfInterestNpcTable.MerchantPath), 2, 5f);

			PointOfInterestTownWatch.Outcome outcome = PointOfInterestTownWatch.ApplyToSite(context, (x, z) => null);

			Assert.AreEqual(1, outcome.PatrolsRefused);
			Assert.AreEqual(0, outcome.PatrolsAdded);
			Assert.IsFalse(context.Root.GetComponentsInChildren<ObjectSpawner>(true).Any(s => s.gameObject.name.Contains(PointOfInterestTownWatch.PatrolWhat)));
			Assert.IsTrue(context.Notes.Any(n => n.Contains("no perimeter patrol")), string.Join("\n", context.Notes));
			Assert.AreEqual(1, outcome.WardsWritten, "the townsfolk are still warded");
		}

		[Test]
		public void ApplyToSite_LeavesAHostileSiteAlone()
		{
			PointOfInterestSiteContext context = Settlement(POIType.BanditCamp, 1);
			ObjectSpawner pack = PointOfInterestFeatureKit.AddSpawner(context, PointOfInterestFeatureKit.UniqueName(context, "MonsterPack Spawner"),
				Vector2.zero, Npc(PointOfInterestNpcTable.MerchantPath), 3, 5f);

			PointOfInterestTownWatch.Outcome outcome = PointOfInterestTownWatch.ApplyToSite(context, Flat);

			Assert.AreEqual(0, outcome.Settlements);
			Assert.IsFalse(pack.Ward.Enabled);
			Assert.AreEqual(1, context.Root.GetComponentsInChildren<ObjectSpawner>(true).Length);
		}

		#endregion

		#region Gate Stones

		[Test]
		public void EveryStoneSiteTemplate_CarriesOneGateStone()
		{
			int checkedTemplates = 0;
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(PointOfInterestTemplate)))
			{
				var template = AssetDatabase.LoadAssetAtPath<PointOfInterestTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (template == null || System.Array.IndexOf(GateStonePlacementTool.GateStoneKinds, template.Kind) < 0)
				{
					continue;
				}
				checkedTemplates++;
				Assert.AreEqual(1, template.Features.Count(f => f is GateStoneFeature), $"{template.name} ({template.Kind}) carries one Gate Stone");
				Assert.IsTrue(PointOfInterestFeatureDefaults.NeedsUnlockIndex(template.Features), template.name);
			}
			Assert.Greater(checkedTemplates, 0, "the stone-site templates were found");
		}

		#endregion
	}
}
