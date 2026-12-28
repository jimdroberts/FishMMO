using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Weather;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.UnitTests
{
	/// <summary>A dungeon's place on the planet, the land outside its broken walls, and what a second bake keeps.</summary>
	public class DungeonBakeTests
	{
		private const string Scratch = "Assets/DungeonBakeTests";
		private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

		private T Make<T>() where T : ScriptableObject
		{
			var asset = ScriptableObject.CreateInstance<T>();
			made.Add(asset);
			return asset;
		}

		private DungeonDesign Design(long seed, DungeonExterior exterior)
		{
			DungeonDesign design = Make<DungeonDesign>();
			design.SceneName = $"A Test Dungeon {seed}";
			design.Seed = seed;
			design.Exterior = exterior;
			return design;
		}

		[TearDown]
		public void TearDown()
		{
			foreach (UnityEngine.Object asset in made)
			{
				if (asset != null && !AssetDatabase.Contains(asset))
				{
					UnityEngine.Object.DestroyImmediate(asset);
				}
			}
			made.Clear();
			AssetDatabase.DeleteAsset(Scratch);
		}

		// ── Its place ────────────────────────────────────────────────

		[Test]
		public void APlace_IsWhereItsSceneSaysItIs()
		{
			WorldAtlasScene entry = Make<WorldAtlasScene>();
			entry.Placed = true;
			entry.Latitude = 10.0;
			entry.Longitude = 20.0;
			entry.SizeKm = new Vector2(4f, 4f);
			entry.CutRadiusKm = 100f;
			double degreesPerKm = 180.0 / Math.PI / 100.0;

			var middle = new DungeonPlace();
			DungeonPlaces.Locate(middle, entry);
			Assert.AreEqual(10.0, middle.Latitude, 1e-4);
			Assert.AreEqual(20.0, middle.Longitude, 1e-4);

			var north = new DungeonPlace { Position = new Vector3(0f, 50f, 1000f) };
			DungeonPlaces.Locate(north, entry);
			Assert.AreEqual(10.0 + degreesPerKm, north.Latitude, 0.01, "a kilometre up the scene is a kilometre north");
			Assert.AreEqual(20.0, north.Longitude, 0.01);

			var east = new DungeonPlace { Position = new Vector3(1000f, 0f, 0f) };
			DungeonPlaces.Locate(east, entry);
			Assert.AreEqual(20.0 + degreesPerKm / Math.Cos(10.0 * Math.PI / 180.0), east.Longitude, 0.02);
			Assert.AreEqual(10.0, east.Latitude, 0.02);
		}

		[Test]
		public void EveryEntrance_IsInsideItsScenesPieceOfThePlanet()
		{
			foreach (DungeonPlace place in DungeonPlaces.Entrances())
			{
				WorldAtlasScene entry = WorldAtlasScene.Find(place.HostScene);
				Assert.IsNotEmpty(place.SiteId, $"{place} has its site, so a cut can link it again");
				if (entry == null || !entry.Placed)
				{
					continue;
				}
				double radius = entry.CutRadiusKm > 0f ? entry.CutRadiusKm : PlanetSurface.SceneRadiusKm(place.Body);
				double away = Vector3.Angle(Direction(place.Latitude, place.Longitude), Direction(entry.Latitude, entry.Longitude)) * Math.PI / 180.0 * radius;
				double flat = new Vector2(place.Position.x, place.Position.z).magnitude / 1000.0;
				Assert.AreEqual(flat, away, 0.05 + flat * 0.05, $"{place} is as far from its scene's middle on the globe as in the scene");
			}
		}

		private static Vector3 Direction(double latitude, double longitude)
		{
			return Quaternion.Euler(0f, (float)longitude, 0f) * Quaternion.Euler(-(float)latitude, 0f, 0f) * Vector3.forward;
		}

		[Test]
		public void TheEntry_IsInTheDungeonLayer_ExactlyAtTheEntrance()
		{
			DungeonDesign design = Design(3, DungeonExterior.Canyon);
			design.Body = SceneWorldSystems.HomeWorld();
			design.Layer = WorldEditorAssets.FindFirst<WorldAtlas>()?.DungeonLayerOf(design.Body);
			Assert.IsNotNull(design.Layer, "the home world has a dungeon layer");
			design.Latitude = 12.345678;
			design.Longitude = -98.765432;
			design.HeadingDegrees = 77f;
			design.Entry = Make<WorldAtlasScene>();
			DungeonOutlook outlook = DungeonLand.Place(design, design.Generate());

			WorldAtlasScene entry = DungeonSceneBaker.EnsureEntry(design, outlook, default, new List<string>());
			Assert.AreSame(design.Entry, entry);
			Assert.IsTrue(entry.Placed);
			Assert.AreSame(design.Layer, entry.Layer);
			Assert.AreSame(design.Body, entry.Body);
			Assert.AreEqual(design.SceneName, entry.SceneName);
			Assert.AreEqual(12.345678, entry.Latitude, 1e-9);
			Assert.AreEqual(-98.765432, entry.Longitude, 1e-9);
			Assert.AreEqual(77f, entry.HeadingDegrees);
			Assert.AreEqual(outlook.Bounds.size.x / 1000f, entry.SizeKm.x, 1e-4f);
			Assert.AreEqual(outlook.Bounds.size.z / 1000f, entry.SizeKm.y, 1e-4f);
			bool open = outlook.Plan.Spaces.Exists(s => s.Form == SpaceForm.Open);
			Assert.AreEqual(open ? WeatherSceneMode.Own : WeatherSceneMode.None, entry.Weather, "it rains where there is open ground, and nowhere else");
			Assert.AreEqual(open, entry.WeatherDirector);
		}

		// ── The entrance's link ──────────────────────────────────────

		[Test]
		public void ACut_IsToldWhereAnEntranceLeads_OnceItsDungeonIsBaked()
		{
			Assert.IsNotNull(DungeonEntranceFeature.LinkFor, "the hook is set when the editor loads");
			AssetDatabase.CreateFolder("Assets", "DungeonBakeTests");
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.SceneName = "A Linked Test Dungeon";
			design.HostScene = "A Test Host";
			design.HostSite = "site-test";
			AssetDatabase.CreateAsset(design, Scratch + "/Design.asset");
			Assert.IsNull(DungeonEntranceFeature.LinkFor("A Test Host", "site-test"), "a design with no scene yet leads nowhere");

			var template = ScriptableObject.CreateInstance<DungeonTemplate>();
			AssetDatabase.CreateAsset(template, Scratch + "/Template.asset");
			design.Template = template;
			(string dungeonName, DungeonTemplate template)? link = DungeonEntranceFeature.LinkFor("A Test Host", "site-test");
			Assert.IsTrue(link.HasValue);
			Assert.AreEqual("A Linked Test Dungeon", link.Value.dungeonName);
			Assert.AreSame(template, link.Value.template);
			Assert.IsNull(DungeonEntranceFeature.LinkFor("A Test Host", "another site"));
			Assert.IsNull(DungeonEntranceFeature.LinkFor("Another Host", "site-test"));
		}

		[Test]
		public void TheWaysOut_LeadBackToTheEntrance_AndStayThereAfterARecut()
		{
			DungeonDesign design = Design(5, DungeonExterior.None);
			Assert.IsNull(DungeonPlaces.WayBack(design), "no entrance, no way back");
			design.HostScene = "A Test Host";
			design.HostSite = "77";
			string back = DungeonPlaces.WayBack(design);
			Assert.AreEqual(back, DungeonEntranceFeature.ArrivalId("A Test Host", "77"));
			Assert.AreNotEqual(back, DungeonEntranceFeature.ArrivalId("A Test Host", "78"));
			Assert.AreNotEqual(back, DungeonEntranceFeature.ArrivalId("Another Host", "77"));

			var site = new GameObject("Site");
			var root = new GameObject(DungeonAssembler.RootName);
			try
			{
				var entrance = new GameObject("Entrance");
				entrance.transform.SetParent(site.transform);
				entrance.transform.SetPositionAndRotation(new Vector3(10f, 22f, 30f), Quaternion.Euler(0f, 90f, 0f));
				entrance.AddComponent<BoxCollider>().size = new Vector3(3f, 4f, 1f);
				for (int cut = 0; cut < 2; cut++)
				{
					TeleporterDestination arrival = DungeonEntranceFeature.PlaceArrival(entrance, "A Test Host", "77", near => 19f);
					Assert.AreEqual(back, arrival.DestinationID);
					Assert.Less(arrival.transform.position.x, 6f, "out in front of the door, which faces into the rock");
					Assert.AreEqual(19.1f, arrival.transform.position.y, 0.001f);
					Assert.Less(Vector3.Dot(arrival.transform.forward, entrance.transform.forward), -0.99f, "facing away from it");
				}
				Assert.AreEqual(1, site.GetComponentsInChildren<TeleporterDestination>().Length);

				var way = new GameObject("Way Out Beyond", typeof(BoxCollider), typeof(SceneTeleporter));
				way.transform.SetParent(root.transform);
				var other = new GameObject("A portal", typeof(BoxCollider), typeof(SceneTeleporter));
				other.transform.SetParent(root.transform);
				Assert.AreEqual(1, DungeonPlaces.SetWaysOut(root.scene, back));
				Assert.AreEqual(back, way.GetComponent<SceneTeleporter>().DestinationID);
				Assert.IsTrue(string.IsNullOrEmpty(other.GetComponent<SceneTeleporter>().DestinationID));
				Assert.AreEqual(0, DungeonPlaces.SetWaysOut(root.scene, back), "nothing to change the second time");
			}
			finally
			{
				TeleporterCache.UnregisterDestination(back);
				UnityEngine.Object.DestroyImmediate(site);
				UnityEngine.Object.DestroyImmediate(root);
			}
		}

		[Test]
		public void AName_IsNotTakenTwice()
		{
			AssetDatabase.CreateFolder("Assets", "DungeonBakeTests");
			var first = ScriptableObject.CreateInstance<DungeonDesign>();
			first.SceneName = "A Claimed Test Dungeon";
			AssetDatabase.CreateAsset(first, Scratch + "/First.asset");
			DungeonDesign second = Design(1, DungeonExterior.None);
			second.SceneName = first.SceneName;
			Assert.IsNull(DungeonPlaces.NameProblem(first), "its own claim is not in its way");
			Assert.IsNotNull(DungeonPlaces.NameProblem(second), "another design has claimed it");
			foreach (string scene in SceneGenerator.ExistingSceneNames())
			{
				second.SceneName = scene;
				Assert.IsNotNull(DungeonPlaces.NameProblem(second), $"'{scene}' is another scene's name");
			}
		}

		[Test]
		public void ASuggestedName_IsFree()
		{
			DungeonPlace place = DungeonPlaces.Free(SceneWorldSystems.HomeWorld(), 24.0, 120.0);
			string name = DungeonPlaces.SuggestName(place);
			Assert.IsNotNull(name);
			Assert.IsNull(SceneGeneration.NameProblem(name, DungeonPlaces.TakenNames()));
		}

		// ── What cannot be finished ──────────────────────────────────

		[Test]
		public void ADungeonNobodyCanFinish_IsRefused_BeforeAnythingIsMade()
		{
			AssetDatabase.CreateFolder("Assets", "DungeonBakeTests");
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.SceneName = "A Refused Test Dungeon";
			design.Exterior = DungeonExterior.None;
			design.Seed = 1;
			AssetDatabase.CreateAsset(design, Scratch + "/Refused.asset");
			DungeonPlan plan = design.Generate();
			while (!plan.Spaces.Exists(s => s.Key >= 0))
			{
				design.Seed++;
				plan = design.Generate();
			}
			Assert.IsNull(DungeonAssembler.Refusal(design, plan), "as it was generated it can be finished");

			// A locked door whose seal was never put down.
			plan.Spaces.Find(s => s.Key >= 0).Key = -1;
			string refusal = DungeonAssembler.Refusal(design, plan);
			StringAssert.Contains("0 seals", refusal);

			var said = new List<string>();
			DungeonBakeResult result = DungeonSceneBaker.Bake(design, () => plan, (what, at) => said.Add(what), null);
			Assert.IsFalse(result.Success);
			Assert.AreEqual(refusal, result.Problem);
			CollectionAssert.AreEqual(new[] { "Planning" }, said, "it goes no further than the plan");
			Assert.IsNull(design.Template);
			Assert.IsNull(design.Entry);
			Assert.IsTrue(string.IsNullOrEmpty(design.ScenePath));
			Assert.IsEmpty(result.Wrote);
			Assert.IsFalse(File.Exists($"{SceneGenerator.WorldFolder(design.Body)}/{design.SceneName}.unity"));
			Assert.IsFalse(AssetDatabase.IsValidFolder(SceneGenerator.TerrainFolder(design.Body, design.SceneName)));
		}

		// ── The land ─────────────────────────────────────────────────

		[Test]
		public void TheLand_NeverStandsHigherThanTheDungeonAllows(
			[Values(DungeonExterior.Canyon, DungeonExterior.Peaks, DungeonExterior.Valley, DungeonExterior.Planet)] DungeonExterior exterior,
			[Values(1, 7, 12)] long seed)
		{
			DungeonDesign design = Design(seed, exterior);
			DungeonPlan plan = design.Generate();
			var outlook = new DungeonOutlook(plan, DungeonOutlook.CentredOrigin(plan, 140f));
			var shape = new DungeonLandShape(outlook, exterior, DungeonLand.SeedOf(design));
			var random = new System.Random((int)seed);
			float worst = float.NegativeInfinity;
			for (int i = 0; i < 60000; i++)
			{
				float side = i % 2 == 0 ? 160f : 520f;
				float x = ((float)random.NextDouble() * 2f - 1f) * side, z = ((float)random.NextDouble() * 2f - 1f) * side;
				// A planet with a mountain where the dungeon goes.
				float planet = 60f + 240f * (float)random.NextDouble();
				float limit = outlook.HighestLand(x, z);
				worst = Mathf.Max(worst, shape.LimitAt(x, z) - limit);
				worst = Mathf.Max(worst, Mathf.Min(shape.GroundAt(x, z, planet), shape.LimitAt(x, z)) - limit);
			}
			Assert.LessOrEqual(worst, 0.001f);
		}

		// ── What a bake keeps ────────────────────────────────────────

		[Test]
		public void WhatAPersonLaid_IsInTheNextScene()
		{
			SceneSetup[] before = EditorSceneManager.GetSceneManagerSetup();
			AssetDatabase.CreateFolder("Assets", "DungeonBakeTests");
			AssetDatabase.CreateFolder(Scratch, "Old Terrain");
			string kept = null;
			try
			{
				// The last bake's scene, with a rock of the person's own whose mesh lies in the folder the next bake clears.
				Scene old = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				GameObject yours = DungeonLand.EnsureYours(old);
				var mesh = new Mesh { name = "Rock", vertices = new[] { Vector3.zero, Vector3.up, Vector3.right }, triangles = new[] { 0, 1, 2 } };
				AssetDatabase.CreateAsset(mesh, Scratch + "/Old Terrain/Rock.asset");
				var rock = new GameObject("My rock");
				rock.transform.SetParent(yours.transform);
				rock.transform.position = new Vector3(120f, 30f, -40f);
				rock.AddComponent<MeshFilter>().sharedMesh = mesh;
				EditorSceneManager.SaveScene(old, Scratch + "/Old.unity");

				var notes = new List<string>();
				kept = DungeonSceneBaker.KeepYours("Old", Scratch + "/Old.unity", Scratch + "/Old Terrain", notes);
				Assert.IsNotNull(kept);
				AssetDatabase.DeleteAsset(Scratch + "/Old Terrain");
				AssetDatabase.DeleteAsset(Scratch + "/Old.unity");

				Scene next = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				DungeonSceneBaker.TakeYours(next, kept);
				DungeonLand.EnsureYours(next);
				EditorSceneManager.SaveScene(next, Scratch + "/Next.unity");
				DungeonSceneBaker.DropKept(kept);
				Assert.IsFalse(File.Exists(kept));

				next = EditorSceneManager.OpenScene(Scratch + "/Next.unity", OpenSceneMode.Single);
				yours = DungeonLand.FindYours(next);
				Assert.IsNotNull(yours);
				Assert.AreEqual(1, next.rootCount, "one object for what is laid by hand, not one a bake");
				Transform again = yours.transform.Find("My rock");
				Assert.IsNotNull(again);
				Assert.AreEqual(new Vector3(120f, 30f, -40f), again.position);
				Assert.IsNotNull(again.GetComponent<MeshFilter>().sharedMesh, "its mesh was moved out of the folder the bake cleared");
				Assert.IsNotNull(yours.GetComponent<ClientOnlyObject>());
			}
			finally
			{
				DungeonSceneBaker.DropKept(kept);
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				if (before.Length > 0)
				{
					EditorSceneManager.RestoreSceneManagerSetup(before);
				}
			}
		}

		[Test]
		public void AShutDoor_DoesNotCutTheNavMesh_ButADrawbridgeIsGround()
		{
			var door = new GameObject("Leaf");
			try
			{
				var panel = new GameObject("Panel");
				panel.transform.SetParent(door.transform);
				BoxCollider leaf = panel.AddComponent<BoxCollider>(), frame = door.AddComponent<BoxCollider>();
				var mover = new SerializedObject(door.AddComponent<SwitchTargetMover>());
				SerializedProperty solid = mover.FindProperty("solidWhenClosed");
				solid.arraySize = 1;
				solid.GetArrayElementAtIndex(0).objectReferenceValue = leaf;
				mover.ApplyModifiedPropertiesWithoutUndo();
				Assert.IsTrue(SceneNavMeshBaker.IsDoorLeaf(leaf));
				Assert.IsFalse(SceneNavMeshBaker.IsDoorLeaf(frame), "what does not open stays in the way");
				mover.FindProperty("solidWhenOpenToo").boolValue = true;
				mover.ApplyModifiedPropertiesWithoutUndo();
				Assert.IsFalse(SceneNavMeshBaker.IsDoorLeaf(leaf));
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(door);
			}
		}

		// ── Indoors, and open ground ─────────────────────────────────

		/// <summary>The settings of a dungeon that goes from halls into caves and out under the sky.</summary>
		private DungeonDesign Mixed(long seed, DungeonExterior exterior)
		{
			DungeonDesign design = Design(seed, exterior);
			design.Settings.Mix = new DungeonMix { Changes = 5 };
			design.Settings.Mix.Kits.Add(new DungeonMixKit("Halls", 0.5f, MixPlace.Anywhere, SpaceForm.Built));
			design.Settings.Mix.Kits.Add(new DungeonMixKit("Caves", 0.4f, MixPlace.Anywhere, SpaceForm.Cave));
			design.Settings.Mix.Kits.Add(new DungeonMixKit("Ground", 0.4f, MixPlace.Anywhere, SpaceForm.Open));
			return design;
		}

		private static float Dark(List<SceneRoom> rooms, Vector3 at)
		{
			float dark = 0f;
			foreach (SceneRoom room in rooms)
			{
				Vector3 to = at - room.Centre;
				float far = Mathf.Max(Mathf.Abs(to.x) / room.HalfSize.x, Mathf.Max(Mathf.Abs(to.y) / room.HalfSize.y, Mathf.Abs(to.z) / room.HalfSize.z));
				dark = Mathf.Max(dark, Mathf.Clamp01((1f - far) / 0.2f));
			}
			return dark;
		}

		[Test]
		public void ARoom_IsDark_AndOpenGroundIsNot([Values(false, true)] bool mixed)
		{
			int grounds = 0;
			for (long seed = 1; seed <= 25; seed++)
			{
				DungeonPlan plan = (mixed ? Mixed(seed, DungeonExterior.Canyon) : Design(seed, DungeonExterior.Canyon)).Generate();
				var outlook = new DungeonOutlook(plan, DungeonOutlook.CentredOrigin(plan, 100f));
				List<SceneRoom> rooms = DungeonRooms.Of(outlook);
				foreach (Cell cell in plan.AllCells())
				{
					if (plan[cell].Use == CellUse.Empty)
					{
						continue;
					}
					Vector3 at = outlook.World(cell) + Vector3.up * 1.6f;
					if (plan.FormAt(cell) == SpaceForm.Open)
					{
						grounds++;
						Assert.AreEqual(0f, Dark(rooms, at), $"{cell} of dungeon {seed} lies under the sky");
					}
					else if (!plan.Vistas.Exists(v => v.Cells.Contains(cell) || v.Cells.Contains(cell.Up(-1))))
					{
						Assert.Greater(Dark(rooms, at), 0f, $"{cell} ({plan[cell].Use}) of dungeon {seed} is indoors");
					}
				}
			}
			Assert.AreEqual(mixed, grounds > 0);
		}

		[Test]
		public void TheRain_FallsOnOpenGround_AndNowhereElse()
		{
			for (long seed = 1; seed <= 10; seed++)
			{
				DungeonPlan plan = Mixed(seed, DungeonExterior.None).Generate();
				var outlook = new DungeonOutlook(plan, DungeonOutlook.CentredOrigin(plan, 100f));
				SceneShelterMap map = Make<SceneShelterMap>();
				(int[] keys, ushort[] heights) = DungeonOutside.Shelter(outlook);
				map.Set(keys, heights);
				foreach (Cell cell in plan.AllCells())
				{
					if (plan[cell].Use != CellUse.Empty)
					{
						Assert.AreEqual(plan.FormAt(cell) != SpaceForm.Open, map.IsCovered(outlook.World(cell) + Vector3.up * 1.7f), $"{cell} ({plan.FormAt(cell)}) of dungeon {seed}");
					}
				}
			}
		}

		// ── The rock outside ─────────────────────────────────────────

		[Test]
		public void TheOutside_IsNeeded_OnlyWhereItCanBeSeen()
		{
			Assert.IsEmpty(DungeonCrag.Build(Design(4, DungeonExterior.None).Generate()), "a sealed dungeon has none");
			DungeonDesign viewed = Design(4, DungeonExterior.Canyon);
			Assert.IsNotEmpty(viewed.Generate().Vistas);
			Assert.IsNotEmpty(DungeonCrag.Build(viewed.Generate()));
			List<DungeonCrag.Part> once = DungeonCrag.Build(viewed.Generate()), again = DungeonCrag.Build(viewed.Generate());
			Assert.AreEqual(once.Count, again.Count);
			for (int i = 0; i < once.Count; i++)
			{
				CollectionAssert.AreEqual(once[i].Points, again[i].Points, "the same dungeon has the same rock");
				CollectionAssert.AreEqual(once[i].Triangles.Keys, again[i].Triangles.Keys);
			}
		}

		[Test]
		public void OpenGround_HasTheSkyOverIt_AndCliffsNobodyClimbs()
		{
			int grounds = 0;
			for (long seed = 1; seed <= 4; seed++)
			{
				DungeonPlan plan = Mixed(seed, DungeonExterior.Canyon).Generate();
				List<DungeonCrag.Part> rock = DungeonCrag.Build(plan);
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.Form != SpaceForm.Open)
					{
						continue;
					}
					grounds++;
					float rim = DungeonCrag.RimOf(space);
					var over = new HashSet<(int, int)>();
					foreach (Cell cell in space.Floors)
					{
						over.Add((cell.X, cell.Z));
						Assert.GreaterOrEqual(rim - cell.Y * DungeonPlan.StoreyHeight, 9.9f, $"the cliffs round {cell} of dungeon {seed}");
					}
					foreach (DungeonCrag.Part part in rock)
					{
						foreach (Vector3 at in part.Points)
						{
							if (part.Level > 0 || at.y < space.Level * DungeonPlan.StoreyHeight || !over.Contains((Mathf.FloorToInt(at.x / 5f), Mathf.FloorToInt(at.z / 5f))))
							{
								continue;
							}
							// Only the lip, over the cliff's own thickness.
							float x = Mathf.Repeat(at.x, 5f), z = Mathf.Repeat(at.z, 5f);
							Assert.Less(Mathf.Min(Mathf.Min(x, 5f - x), Mathf.Min(z, 5f - z)), 0.45f, $"nothing hangs over the middle of open ground: {at}, dungeon {seed}");
						}
					}
				}
			}
			Assert.Greater(grounds, 0);
		}

		[Test]
		public void TheRims_OfOpenGround_AreFencedAllRound_AndLeftOpenAbove()
		{
			for (long seed = 1; seed <= 10; seed++)
			{
				DungeonPlan plan = Mixed(seed, DungeonExterior.Canyon).Generate();
				const float top = 90f;
				List<Bounds> fences = DungeonCrag.Fences(plan, top);
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.Form != SpaceForm.Open)
					{
						continue;
					}
					foreach (Cell cell in space.Floors)
					{
						Vector3 middle = DungeonPlan.World(cell);
						middle.y = (DungeonCrag.RimOf(space) + top) * 0.5f;
						Assert.IsFalse(fences.Exists(f => f.Contains(middle)), "rain comes down");
						for (int side = 0; side < 4; side++)
						{
							Cell next = cell.Step(side);
							bool within = false;
							for (int y = space.Level; y < space.Level + space.Height; y++)
							{
								within |= plan[new Cell(next.X, y, next.Z)].Space == space.Id;
							}
							for (float along = -2.4f; along <= 2.4f && !within; along += 0.8f)
							{
								Vector3 rim = middle + Sides.Out(side) * 2.6f + Sides.Right(side) * along;
								Assert.IsTrue(fences.Exists(f => f.Contains(rim)), $"side {side} of {cell}, dungeon {seed}");
							}
						}
					}
				}
			}
		}

		// ── The kits of the land it is in ────────────────────────────

		[Test]
		public void ADungeonThatNamesNoKits_TakesThoseOfItsBiome()
		{
			int mixes = 0;
			foreach (BiomeTemplate biome in WorldEditorAssets.FindAll<BiomeTemplate>())
			{
				DungeonMix mix = DungeonPlaces.MixFor(biome, 11);
				if (mix == null)
				{
					continue;
				}
				mixes++;
				Assert.IsTrue(mix.Any);
				Assert.IsTrue(mix.Kits.Exists(k => k.Forms.Exists(f => f != SpaceForm.Open)), $"{biome.name}: something has a roof");
				CollectionAssert.AreEqual(mix.Names(), DungeonPlaces.MixFor(biome, 11).Names(), "the same seed, the same kits");
			}
			Assert.Greater(mixes, 0);

			DungeonDesign design = Mixed(11, DungeonExterior.None);
			CollectionAssert.AreEqual(new[] { "Halls", "Caves", "Ground" }, DungeonPlaces.Plan(design).Settings.Mix.Names(), "a design's own kits come first");
			DungeonDesign plain = Design(11, DungeonExterior.None);
			plain.Body = SceneWorldSystems.HomeWorld();
			plain.Latitude = 24.4;
			plain.Longitude = 120.6;
			DungeonMix land = DungeonPlaces.MixFor(DungeonPlaces.BiomeOf(plain), plain.Seed);
			CollectionAssert.AreEqual(land?.Names() ?? new List<string>(), DungeonPlaces.Plan(plain).Settings.Mix.Names());
			Assert.IsFalse(plain.Settings.Mix.Any, "the design itself is not changed");
		}

		/// <summary>The enumerated places of the two modules, which cannot see each other, have to stay one list.</summary>
		[Test]
		public void ABiomesPlaces_AreTheGeneratorsPlaces()
		{
			CollectionAssert.AreEqual(Enum.GetNames(typeof(BiomeKitPlace)), Enum.GetNames(typeof(MixPlace)));
		}

		// ── For larger bodies ────────────────────────────────────────

		[Test]
		public void ALargerDungeon_HasTheSameLandAndRooms_OnlyLarger([Values(1.6f, 2.4f)] float scale)
		{
			var random = new System.Random(5);
			for (long seed = 1; seed <= 5; seed++)
			{
				DungeonPlan plan = Mixed(seed, DungeonExterior.Canyon).Generate();
				DungeonGate.Open(plan, DungeonGateShape.Usual);
				var usual = new DungeonOutlook(plan, Vector3.zero, 1f, DungeonGateShape.Usual);
				var large = new DungeonOutlook(plan, Vector3.zero, scale, DungeonGateShape.Usual);
				Bounds area = usual.Bounds;
				for (int i = 0; i < 4000; i++)
				{
					float x = Mathf.Lerp(area.min.x - 60f, area.max.x + 60f, (float)random.NextDouble()), z = Mathf.Lerp(area.min.z - 60f, area.max.z + 60f, (float)random.NextDouble());
					Assert.AreEqual(usual.HighestLand(x, z) * scale, large.HighestLand(x * scale, z * scale), 0.05f, $"the land at {x:0.0}, {z:0.0} of dungeon {seed}");
				}
				List<SceneRoom> rooms = DungeonRooms.Of(large);
				foreach (Cell cell in plan.AllCells())
				{
					if (plan[cell].Use != CellUse.Empty && plan.FormAt(cell) == SpaceForm.Open)
					{
						Assert.AreEqual(0f, Dark(rooms, large.World(cell) + Vector3.up * 1.6f), $"{cell} of dungeon {seed} lies under the sky");
					}
				}
			}
		}

		[Test]
		public void TheWalker_KeepsEveryDoorwayOpen([Values(0f, 2f, 3.2f, 4.5f, 6f, 8f)] float height)
		{
			var settings = new DungeonSettings { Fits = height };
			float scale = DungeonScale.Of(settings);
			(float radius, float tall, float voxel) = DungeonSceneBaker.Walker(settings);
			Assert.Greater(voxel, 0f);
			Assert.LessOrEqual(radius + 2f * voxel, DungeonMesher.WayHalfWidth * scale, "ground is left between the posts, and between the rock in a cave");
			Assert.Less(tall, DungeonMesher.DoorSpring * scale, "it goes under the arch");
			if (height > 0f)
			{
				Assert.Greater(radius, 0f);
				Assert.Greater(tall, 0f);
			}
		}

		// ── Who lives in it ──────────────────────────────────────────

		private static DungeonDweller Dweller(string name, RaceTemplate race, float height, float width) => new DungeonDweller { Race = race, Body = new DungeonGuest(name, height, width) };

		[Test]
		public void ARoom_IsGivenOnlyThoseWhoFit_OfOneRace_AndTheSameTwice()
		{
			RaceTemplate small = Make<RaceTemplate>(), other = Make<RaceTemplate>();
			DungeonPlan plan = Design(3, DungeonExterior.None).Generate();
			var from = new List<DungeonDweller> { Dweller("Guard", small, 1.8f, 0.7f), Dweller("Archer", small, 1.8f, 0.7f), Dweller("Miner", other, 1.4f, 0.7f), Dweller("Titan", null, 60f, 40f) };
			int number = 0;
			var seen = new HashSet<RaceTemplate>();
			foreach (DungeonSpace space in plan.Spaces.FindAll(s => s.IsRoom))
			{
				List<DungeonDweller> picked = DungeonDwellers.Pick(plan, space, from, true, number), again = DungeonDwellers.Pick(plan, space, from, true, number);
				number++;
				CollectionAssert.AreEqual(picked, again);
				Assert.IsNotEmpty(picked, $"somebody fits room {space.Id}");
				Assert.IsFalse(picked.Exists(one => one.Body.Name == "Titan"), "nobody stands in the ceiling");
				Assert.IsTrue(picked.TrueForAll(one => one.Race == picked[0].Race), "a room holds one people");
				seen.Add(picked[0].Race);
				Assert.LessOrEqual(DungeonDwellers.Pick(plan, space, from, false, number).Count, 1);
			}
			Assert.AreEqual(2, seen.Count, "each race has rooms of its own");
			Assert.IsEmpty(DungeonDwellers.Pick(plan, plan.Spaces[plan.StartSpace], from.FindAll(one => one.Body.Name == "Titan"), true, 0));
		}

		/// <summary>One that fits its room and not the doors is given that room to stay in, and one that fits both may go anywhere.</summary>
		[Test]
		public void OneTooBigForTheDoors_IsKeptInItsRoom()
		{
			var brute = new GameObject("Brute");
			made.Add(brute);
			brute.AddComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>();
			int kept = 0;
			for (long seed = 1; seed <= 12; seed++)
			{
				DungeonPlan plan = Design(seed, DungeonExterior.None).Generate();
				var outlook = new DungeonOutlook(plan, new Vector3(30f, 100f, -20f));
				foreach (DungeonSpace space in plan.Spaces.FindAll(s => s.IsRoom))
				{
					foreach (float height in new[] { 1.8f, 4.4f })
					{
						var one = new DungeonDweller { Prefab = brute, Body = new DungeonGuest("Brute", height, height * 0.4f) };
						DungeonStay stay = DungeonBodies.Check(plan, space, one.Body.Height, one.Body.Width, 1f);
						if (stay == DungeonStay.TooBig)
						{
							continue;
						}
						var entry = (NPCSpawnableSettings)DungeonDwellers.Entries(outlook, space, new List<DungeonDweller> { one }, null)[0];
						Assert.AreEqual(stay == DungeonStay.KeptIn, entry.StaysIn.size != Vector3.zero, $"{height} m in room {space.Id} of dungeon {seed}");
						if (stay != DungeonStay.KeptIn)
						{
							continue;
						}
						kept++;
						var room = new Bounds(outlook.World(space.Floors[0]), Vector3.zero);
						foreach (Cell cell in space.Floors)
						{
							room.Encapsulate(new Bounds(outlook.World(cell), new Vector3(outlook.CellMetres, 0f, outlook.CellMetres)));
						}
						Assert.GreaterOrEqual(entry.StaysIn.min.x, room.min.x);
						Assert.GreaterOrEqual(entry.StaysIn.min.z, room.min.z);
						Assert.LessOrEqual(entry.StaysIn.max.x, room.max.x);
						Assert.LessOrEqual(entry.StaysIn.max.z, room.max.z);
						Assert.IsTrue(DungeonBodies.Fits(plan, space, one.Body.Height, one.Body.Width, 1f, out Cell at));
						Assert.IsTrue(entry.StaysIn.Contains(outlook.World(at)), "where it stands is within");
					}
				}
			}
			Assert.Greater(kept, 0, "some room is higher than its doors");
		}

		[Test]
		public void ABossTooBigForItsRoom_IsRefused_ByName()
		{
			var titan = new GameObject("Titan");
			made.Add(titan);
			titan.AddComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>();
			CapsuleCollider body = titan.AddComponent<CapsuleCollider>();
			body.height = 60f;
			body.radius = 15f;
			DungeonDesign design = Design(3, DungeonExterior.None);
			design.Boss = titan;
			string problem = DungeonDwellers.Refusal(design, design.Generate());
			Assert.IsNotNull(problem);
			StringAssert.Contains("Titan (60 m tall", problem);
			StringAssert.Contains("the boss's room", problem);
			body.height = 1.8f;
			body.radius = 0.35f;
			Assert.IsFalse((DungeonDwellers.Refusal(design, design.Generate()) ?? string.Empty).Contains("Titan"));
		}

		/// <summary>A design made of a suite's kits with nobody chosen is lived in by whoever those kits are the home of.</summary>
		[Test]
		public void ADungeonNobodyWasChosenFor_IsLivedIn_ByThoseItsKitsAreTheHomeOf()
		{
			PointOfInterestNpcTable table = PointOfInterestNpcTable.LoadOrDefaults();
			int homes = 0;
			foreach (KitRecipe kit in BiomeSuites.Recipes())
			{
				DungeonDesign design = Design(11, DungeonExterior.None);
				design.Settings.Mix = new DungeonMix();
				design.Settings.Mix.Kits.Add(new DungeonMixKit(kit.Address, 1f, MixPlace.Anywhere, kit.Form));
				List<RaceTemplate> suiting = DungeonWho.Suiting(design.Settings);
				if (suiting.Count == 0)
				{
					continue;
				}
				homes++;
				foreach (PointOfInterestNpcRole role in new[] { PointOfInterestNpcRole.MonsterPack, PointOfInterestNpcRole.Elite, PointOfInterestNpcRole.Boss })
				{
					List<DungeonDweller> living = DungeonDwellers.Of(design, role, table);
					Assert.IsNotEmpty(living, $"{kit.Name}: nobody is the {role}");
					if (suiting.Exists(race => table.Find(race.NamingKey, race.Category, role) != null))
					{
						Assert.IsTrue(living.TrueForAll(one => one.Race == null || suiting.Contains(one.Race)), $"{kit.Name}: the {role} is at home there");
					}
				}
				Assert.LessOrEqual(new HashSet<RaceTemplate>(DungeonDwellers.Of(design, PointOfInterestNpcRole.Boss, table).ConvertAll(one => one.Race)).Count, 1, $"{kit.Name}: its boss is of one people");
			}
			Assert.Greater(homes, 0);
		}

		/// <summary>Open ground can have a ledge over a room: that room is dry.</summary>
		[Test]
		public void ARoomUnderALedgeOfOpenGround_IsDry()
		{
			int under = 0;
			for (long seed = 1; seed <= 40; seed++)
			{
				DungeonPlan plan = Mixed(seed, DungeonExterior.None).Generate();
				foreach (Cell cell in plan.AllCells())
				{
					if (plan[cell].Use == CellUse.Empty || plan.FormAt(cell) == SpaceForm.Open)
					{
						continue;
					}
					Assert.Greater(DungeonCrag.RoofOver(plan, cell.X, cell.Z), cell.Y * DungeonPlan.StoreyHeight + 2f, $"{cell} of dungeon {seed}");
					under += plan[cell.Up()].Use != CellUse.Empty && plan.FormAt(cell.Up()) == SpaceForm.Open ? 1 : 0;
				}
			}
			Assert.Greater(under, 0, "some room lies under open ground");
		}

		// ── The entrance, from inside ────────────────────────────────

		[Test]
		public void TheEntrance_IsOpenedInTheStartRoom_TheSameTwice_AndSpoilsNothing()
		{
			int opened = 0;
			for (long seed = 1; seed <= 20; seed++)
			{
				DungeonPlan plan = Design(seed, DungeonExterior.Canyon).Generate(), again = Design(seed, DungeonExterior.Canyon).Generate();
				bool open = DungeonGate.Open(plan, DungeonGateShape.Usual);
				Assert.AreEqual(open, DungeonGate.Open(again, DungeonGateShape.Usual));
				byte[] kept = DungeonPlanCodec.Write(plan);
				CollectionAssert.AreEqual(kept, DungeonPlanCodec.Write(again), $"dungeon {seed} is the same twice");
				Assert.AreEqual(open, DungeonGate.Of(plan) != null);
				if (!open)
				{
					continue;
				}
				opened++;
				DungeonGate gate = DungeonGate.Of(plan).Value;
				Assert.AreEqual(plan.StartSpace, plan[gate.Cell].Space, "it is the start room's");
				Assert.AreEqual(gate, DungeonGate.Of(DungeonPlanCodec.Read(kept)), "a saved plan still has it");
				Assert.IsNotNull(new DungeonWalk(plan).Visit(false, out _), "the boss is still in reach");
			}
			Assert.Greater(opened, 10, "most start rooms have an outer wall for it");
		}

		[Test]
		public void ABake_KeepsWhichEntranceItHas_AndLeavesAChosenOneAlone()
		{
			DungeonDesign design = Design(4, DungeonExterior.Canyon);
			DungeonWayIn.Open(design, design.Generate(), null);
			Assert.AreEqual(0UL, design.EntranceSeed, "one with no entrance has none");
			design.HostScene = "Somewhere";
			design.HostSite = "A Hole";
			DungeonWayIn.Open(design, design.Generate(), null);
			Assert.AreEqual(DungeonEntrancePick.SeedOf("Somewhere", "A Hole"), design.EntranceSeed);
			Assert.IsNotNull(EntranceFaces.Find(design.EntranceFace), $"'{design.EntranceFace}' is a kind of entrance");
			string chosen = design.EntranceFace;
			design.EntranceSeed = 77UL;
			DungeonWayIn.Open(design, design.Generate(), null);
			Assert.AreEqual(77UL, design.EntranceSeed);
			Assert.AreEqual(chosen, design.EntranceFace);
			design.Exterior = DungeonExterior.None;
			Assert.IsFalse(DungeonWayIn.IsSeen(design), "a sealed dungeon has nothing to see through it");
		}

		[Test]
		public void ANewDungeonsNumber_IsOneWhoseStartRoomLooksOut_AndAlwaysTheSame()
		{
			int found = 0;
			for (long seed = 1; seed <= 15; seed++)
			{
				DungeonDesign design = Mixed(seed, DungeonExterior.Canyon), again = Mixed(seed, DungeonExterior.Canyon);
				design.HostScene = again.HostScene = "Somewhere";
				bool has = DungeonWayIn.FindSeed(design);
				Assert.AreEqual(has, DungeonWayIn.FindSeed(again));
				Assert.AreEqual(design.Seed, again.Seed, "the same entrance, the same dungeon");
				if (!has)
				{
					Assert.AreEqual(seed, design.Seed, "nothing better was found");
					continue;
				}
				found++;
				Assert.IsTrue(DungeonWayIn.Open(design, DungeonPlaces.Plan(design), null), $"dungeon {design.Seed}");
				Assert.AreEqual(DungeonEntrancePick.SeedOf("Somewhere", string.Empty), design.EntranceSeed, "its entrance keeps its own number");
			}
			Assert.Greater(found, 12);
		}
	}
}
