using System.Collections.Generic;
using System.Linq;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;
using Nucleus.Integrations.Unity.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>A whole dungeon built into a scene: that it holds everything the game needs to run it, once each and wired up.</summary>
	[TestFixture]
	public class DungeonAssemblerTests
	{
		private const string Folder = "Assets/ZzDungeonAssemblerTests";
		private DungeonDesign design;
		private DungeonPlan plan;
		private GameObject root;
		private readonly List<string> wrote = new List<string>(), notes = new List<string>();

		[OneTimeSetUp]
		public void Build()
		{
			AssetDatabase.DeleteAsset(Folder);
			AssetDatabase.CreateFolder("Assets", "ZzDungeonAssemblerTests");
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.SceneName = design.DisplayName = "Assembler Test";
			design.Seed = 3;
			design.Theme = "Crypt";
			plan = design.Generate();
			root = DungeonAssembler.Assemble(scene, design, new DungeonOutlook(plan, new Vector3(10f, 20f, 30f)), Folder, wrote, notes);
		}

		[OneTimeTearDown]
		public void Clear()
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			AssetDatabase.DeleteAsset(Folder);
			Object.DestroyImmediate(design);
		}

		[Test]
		public void TheShader_Compiles()
		{
			Shader shader = Shader.Find(DungeonMaterials.ShaderName);
			Assert.IsNotNull(shader);
			Assert.IsFalse(ShaderUtil.ShaderHasError(shader), string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(m => $"{m.file}:{m.line} {m.message}")));
		}

		[Test]
		public void EveryRoom_IsSeenAndStoodOn_AndNoneOfItIsSaved()
		{
			DungeonBuilding building = root.GetComponent<DungeonBuilding>();
			Assert.IsNotNull(building.Layout);
			// A large one keeps only what is near the camera: here all of it has to stand.
			building.SettleAll();
			Renderer[] seen = root.GetComponentsInChildren<Renderer>().Where(r => (r.gameObject.hideFlags & HideFlags.DontSaveInEditor) != 0).ToArray();
			Assert.GreaterOrEqual(seen.Length, plan.Spaces.Count(s => s.IsRoom), "every room is drawn");
			foreach (Renderer renderer in seen)
			{
				Assert.IsTrue(renderer.sharedMaterials.All(m => m != null), renderer.name);
			}
			Physics.SyncTransforms();
			foreach (DungeonSpace space in plan.Spaces.Where(s => s.IsRoom))
			{
				Cell cell = space.Floors.First(c => plan[c].Use == CellUse.Floor);
				Vector3 over = root.transform.TransformPoint(DungeonPlan.World(cell) + Vector3.up * (2f + plan[cell].Rise * DungeonPlan.Quarter));
				Assert.IsTrue(Physics.Raycast(over, Vector3.down, 3f), $"a floor under {cell}");
			}
		}

		[Test]
		public void TheLayout_IsSmall_AndReadsBackAsItWasPlaced()
		{
			DungeonLayout layout = root.GetComponent<DungeonBuilding>().Layout;
			DungeonBuild build = DungeonPlacer.Place(plan, DungeonKit.Snapshot(layout.DungeonKits));
			List<ModularPiece> back = layout.Unpack();
			Assert.AreEqual(build.Pieces.Count, back.Count);
			Assert.AreEqual(plan.Spaces.Count, DungeonPlanCodec.Read(layout.PlanBytes).Spaces.Count);
			Assert.IsTrue(back.All(p => layout.PrefabOf(p) != null), "every piece is there");
			TestContext.WriteLine($"{back.Count} pieces in {layout.PackedSize} bytes, the plan in {layout.PlanBytes.Length}");
			Assert.Less(layout.PackedSize, back.Count * 6);
		}

		[Test]
		public void TakenApartByHand_AndPutTogether_ItIsTheSame()
		{
			DungeonBuilding building = root.GetComponent<DungeonBuilding>();
			List<string> before = Said(building.Layout);
			Assert.IsNull(DungeonHandwork.Unpack(building));
			Assert.IsTrue(building.Unpacked && building.Layout.Unpacked);
			Assert.IsNull(DungeonHandwork.Pack(building, notes));
			Assert.IsFalse(building.Unpacked || building.Layout.Unpacked);
			CollectionAssert.AreEqual(before, Said(building.Layout));
		}

		[Test]
		public void WhatCannotBePacked_IsRefusedInPlainWords_AndStaysToBePutRight()
		{
			DungeonBuilding building = root.GetComponent<DungeonBuilding>();
			List<string> before = Said(building.Layout);
			Assert.IsNull(DungeonHandwork.Unpack(building));
			Transform room = building.transform.Find(DungeonBuilding.HandName).GetChild(0);
			GameObject stray = GameObject.CreatePrimitive(PrimitiveType.Cube);
			stray.transform.SetParent(room, false);
			StringAssert.Contains("is no prefab", DungeonHandwork.Pack(building, notes));
			Object.DestroyImmediate(stray);
			Quaternion was = room.GetChild(0).localRotation;
			room.GetChild(0).localRotation = Quaternion.Euler(20f, 0f, 0f);
			StringAssert.Contains("leans", DungeonHandwork.Pack(building, notes));
			Assert.IsTrue(building.Unpacked, "it still stands there");
			room.GetChild(0).localRotation = was;
			Assert.IsNull(DungeonHandwork.Pack(building, notes));
			CollectionAssert.AreEqual(before, Said(building.Layout));
		}

		private static List<string> Said(DungeonLayout layout)
		{
			List<string> said = layout.Unpack().Select(p => $"{p.Kit} {p.Slot} {AssetDatabase.GetAssetPath(layout.PrefabOf(p))} {p.Group} {p.Position:0.00} {p.Yaw:0} {p.Scale:0.00}").ToList();
			said.Sort(System.StringComparer.Ordinal);
			return said;
		}

		[Test]
		public void EveryLockedDoor_HasASealThatOpensIt()
		{
			Switch[] switches = root.GetComponentsInChildren<Switch>(true);
			int locks = plan.Doors.Count(d => d.Kind == EdgeKind.Locked), oneWay = plan.Doors.Count(d => d.Kind == EdgeKind.OneWay);
			Assert.Greater(locks, 0);
			Assert.AreEqual(locks, switches.Count(s => s.name.Contains("Seal ")), "a seal for each lock");
			Assert.AreEqual(oneWay, switches.Count(s => s.name.StartsWith("Lever ")), "a lever for each barred door");
			foreach (Switch made in switches)
			{
				Assert.IsNotNull(made.SwitchTarget, $"{made.name} opens something");
				Assert.IsNotNull(made.GetComponent<SwitchState>(), made.name);
				var triggers = new SerializedObject(made).FindProperty("onInteractTriggers");
				bool works = made.name.Contains("Seal ") || made.name.StartsWith("Lever ") || made.transform.root == root.transform && made.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Loose Wall"));
				Assert.AreEqual(works ? 1 : 0, triggers.arraySize, $"{made.name}: only what opens a door can be thrown");
			}
		}

		[Test]
		public void NetworkObjects_HaveTheirOwnNumbers()
		{
			uint[] ids = root.GetComponentsInChildren<NetworkSystemObject>(true).Select(o => o.SceneObjectId).ToArray();
			Assert.Greater(ids.Length, 0);
			Assert.IsTrue(ids.All(id => id != 0));
			Assert.AreEqual(ids.Length, ids.Distinct().Count());
		}

		[Test]
		public void PlayersArrive_AndCanLeaveFromBothEnds()
		{
			CharacterRespawnPosition[] arrivals = root.GetComponentsInChildren<CharacterRespawnPosition>();
			Assert.GreaterOrEqual(arrivals.Length, 1);
			Assert.AreEqual(arrivals.Length, arrivals.Select(a => a.name).Distinct().Count(), "arrivals are found by name");
			SceneTeleporter[] ways = root.GetComponentsInChildren<SceneTeleporter>();
			Assert.AreEqual(2, ways.Length);
			Assert.IsTrue(ways.All(w => w.name.StartsWith(DungeonAssembler.WayOutName)));
			Assert.AreNotEqual(ways[0].name, ways[1].name);
			Physics.SyncTransforms();
			foreach (SceneTeleporter way in ways)
			{
				foreach (CharacterRespawnPosition arrival in arrivals)
				{
					Assert.IsFalse(way.GetComponent<Collider>().bounds.Contains(arrival.transform.position + Vector3.up), "nobody arrives in the way out");
				}
			}
		}

		[Test]
		public void TheBoss_CompletesTheRun_AndEverySpawnerIsReadyOrSaysWhyNot()
		{
			ObjectSpawner[] spawners = root.GetComponentsInChildren<ObjectSpawner>(true);
			ObjectSpawner boss = spawners.Single(s => s.name == "Dungeon Boss");
			foreach (ObjectSpawner spawner in spawners)
			{
				Assert.AreEqual(ObjectSpawner.EditorOnlyTag, spawner.tag, spawner.name);
				Assert.IsTrue(spawner.Spawnables.Count > 0 || spawner.GetComponent<PendingSpawnerContent>() != null, spawner.name);
			}
			Assert.Greater(spawners.Count(s => s.name.StartsWith("Creatures")), 2);
			Assert.Greater(spawners.Count(s => s.name.StartsWith("Treasure")), 0);
			Assert.Greater(boss.Spawnables.Count, 0, string.Join("\n", notes));
			foreach (SpawnableSettings settings in boss.Spawnables)
			{
				var npc = settings as NPCSpawnableSettings;
				Assert.IsNotNull(npc);
				Assert.IsTrue(npc.OnKilledTriggers.Any(t => t.OnConditionsMetActions.Any(a => a is CompleteDungeonAction)));
			}
		}

		[Test]
		public void EveryTrap_HurtsWhoStandsInIt()
		{
			Region[] regions = root.GetComponentsInChildren<Region>();
			Assert.AreEqual(plan.Traps.Count, regions.Length);
			foreach (Region region in regions)
			{
				Assert.IsTrue(region.Collider.isTrigger);
				Assert.IsTrue(region.OnRegionStay.Single().OnConditionsMetActions.Any(a => a is ApplyRegionDamageAction));
			}
		}

		[Test]
		public void NoFire_BurnsTwice()
		{
			// The dungeon draws its own fires; one written for the site lights as well would be drawn over them.
			var sites = AssetDatabase.LoadAssetAtPath<ScenePointsOfInterest>(ScenePointsOfInterest.AssetPath(Folder, design.SceneName));
			Assert.IsTrue(sites == null || sites.Emitters.Count == 0);
		}

		[Test]
		public void EveryDoor_LetsLightThroughAsItOpens()
		{
			Assert.AreEqual(plan.Doors.Count(d => d.Kind != EdgeKind.Arch), root.GetComponentsInChildren<DungeonDoorLight>(true).Length);
		}

		[Test]
		public void EveryAsset_IsListedForAddressables()
		{
			foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { Folder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				Assert.Contains(path, wrote);
			}
		}
	}
}
