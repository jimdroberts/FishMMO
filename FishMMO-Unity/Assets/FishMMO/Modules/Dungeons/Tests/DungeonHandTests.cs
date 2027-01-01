using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Server.Implementation.World.SceneServer.Dungeons;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What somebody changes by hand in a built dungeon is there again when it is built anew, and one of a random design's
	/// dungeons can be kept as a design of its own.
	/// </summary>
	[TestFixture]
	public class DungeonHandTests
	{
		private const string Folder = "Assets/ZzDungeonHandTests", Terrain = Folder + "/Hand Terrain", ScenePath = Folder + "/Hand.unity";
		private readonly List<Object> made = new List<Object>();
		private DungeonDesign design;
		private DungeonPlan plan;
		private List<string> notes;

		[SetUp]
		public void SetUp()
		{
			AssetDatabase.DeleteAsset(Folder);
			AssetDatabase.CreateFolder("Assets", "ZzDungeonHandTests");
			AssetDatabase.CreateFolder(Folder, "Hand Terrain");
			notes = new List<string>();
			design = ScriptableObject.CreateInstance<DungeonDesign>();
			// Opening a scene takes what is neither saved nor kept.
			design.hideFlags = HideFlags.HideAndDontSave;
			made.Add(design);
			design.SceneName = design.DisplayName = "Hand";
			design.Seed = 3;
			design.Theme = "Crypt";
			plan = design.Generate();
		}

		[TearDown]
		public void TearDown()
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			made.ForEach(Object.DestroyImmediate);
			made.Clear();
			AssetDatabase.DeleteAsset(Folder);
		}

		/// <summary>Builds the design's dungeon into a scene as the baker does, with whatever was changed in the scene before it.</summary>
		private DungeonBuilding Build()
		{
			var things = new DungeonHandThings(design.Hand);
			string kept = null;
			if (System.IO.File.Exists(ScenePath))
			{
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
				kept = DungeonSceneBaker.KeepYours("Hand", ScenePath, Terrain, notes, things);
				AssetDatabase.DeleteAsset(Terrain);
				AssetDatabase.CreateFolder(Folder, "Hand Terrain");
			}
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			DungeonSceneBaker.TakeYours(scene, kept);
			var building = DungeonAssembler.Assemble(scene, design, new DungeonOutlook(plan, new Vector3(10f, 20f, 30f)), Terrain, new List<string>(), notes).GetComponent<DungeonBuilding>();
			DungeonSceneBaker.TakeThings(building, kept, things, notes);
			things.Know(scene);
			Assert.IsTrue(EditorSceneManager.SaveScene(scene, ScenePath));
			DungeonSceneBaker.DropKept(kept);
			things.Remember(design.Hand, ScenePath);
			return Open();
		}

		private static DungeonBuilding Open()
		{
			Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
			return scene.GetRootGameObjects().First(root => root.name == DungeonAssembler.RootName).GetComponent<DungeonBuilding>();
		}

		private static void Save(DungeonBuilding building)
		{
			EditorSceneManager.MarkSceneDirty(building.gameObject.scene);
			Assert.IsTrue(EditorSceneManager.SaveScene(building.gameObject.scene));
		}

		private static List<string> Said(DungeonLayout layout)
		{
			List<string> said = layout.Unpack().Select(p => $"{p.Kit} {p.Slot} {p.Variant} {p.Group} {p.Position:0.000} {p.Yaw:0.0} {p.Scale:0.000}").ToList();
			said.Sort(StringComparer.Ordinal);
			return said;
		}

		private static List<DungeonHandPiece> Dressing(DungeonBuilding building) => building.GetComponentsInChildren<DungeonHandPiece>(true)
			.Where(piece => piece.Made > 0 && piece.Slot >= (int)DungeonRole.Furnishing && piece.Slot < (int)DungeonRole.CutWall).ToList();

		// ── Its pieces ────────────────────────────────────────────────

		[Test]
		public void PiecesChangedByHand_AreChangedAgain_InTheNextBuild()
		{
			DungeonBuilding building = Build();
			List<string> laid = Said(building.Layout);
			Assert.IsNull(DungeonHandwork.Unpack(building));
			List<DungeonHandPiece> pieces = Dressing(building);
			Assert.Greater(pieces.Count, 3, "it is furnished");
			Vector3 was = pieces[0].transform.localPosition;
			pieces[0].transform.localPosition = was + new Vector3(0.25f, 0f, 0.125f);
			int number = pieces[0].Made;
			Object.DestroyImmediate(pieces[1].gameObject);
			var copy = (GameObject)PrefabUtility.InstantiatePrefab(PrefabUtility.GetCorrespondingObjectFromSource(pieces[2].gameObject), pieces[2].transform.parent);
			copy.transform.localPosition = pieces[2].transform.localPosition + new Vector3(0.5f, 0f, 0f);
			copy.transform.localRotation = pieces[2].transform.localRotation;
			Assert.IsNull(DungeonHandwork.Pack(building, notes, design));
			Assert.AreEqual(3, design.Hand.Pieces.Count);
			Assert.AreEqual("3 pieces", design.Hand.Words);
			Assert.IsTrue(building.Layout.ByHand);
			List<string> changed = Said(building.Layout);
			CollectionAssert.AreNotEqual(laid, changed);
			Save(building);

			building = Build();
			CollectionAssert.AreEqual(changed, Said(building.Layout), "the next build is as it was left");
			Assert.IsTrue(building.Layout.ByHand);

			// Taken apart and put together with nothing changed, the book says the same.
			Assert.IsNull(DungeonHandwork.Unpack(building));
			Assert.IsNull(DungeonHandwork.Pack(building, notes, design));
			Assert.AreEqual(3, design.Hand.Pieces.Count);
			CollectionAssert.AreEqual(changed, Said(building.Layout));

			// Put back where the generator laid it, there is nothing left to say of it.
			Assert.IsNull(DungeonHandwork.Unpack(building));
			DungeonPieceChange moved = design.Hand.Pieces.Find(change => change.Had && change.Has);
			Transform back = building.GetComponentsInChildren<DungeonHandPiece>(true).Select(piece => piece.transform).OrderBy(piece => (piece.localPosition - moved.Now.At).sqrMagnitude).First();
			back.localPosition = moved.Was.At;
			Assert.IsNull(DungeonHandwork.Pack(building, notes, design));
			Assert.AreEqual(2, design.Hand.Pieces.Count, $"piece {number}");

			// And forgotten, the dungeon is the generator's again.
			DungeonHandwork.Forget(design);
			Assert.IsFalse(design.Hand.Any);
			Save(building);
			CollectionAssert.AreEqual(laid, Said(Build().Layout));
		}

		[Test]
		public void InAnotherDungeon_ChangesThatDoNotFit_AreLeftOutAndSaid()
		{
			DungeonBuilding building = Build();
			Assert.IsNull(DungeonHandwork.Unpack(building));
			foreach (DungeonHandPiece piece in Dressing(building).Take(4).ToList())
			{
				piece.transform.localPosition += new Vector3(0.25f, 0f, 0f);
			}
			Assert.IsNull(DungeonHandwork.Pack(building, notes, design));
			Save(building);
			design.Seed = 11;
			plan = design.Generate();
			List<string> laid = DungeonPlacer.Place(plan, DungeonKit.Snapshot(building.Layout.DungeonKits)).Pieces.Select(p => $"{p.Slot} {p.Position:0.00}").OrderBy(p => p, StringComparer.Ordinal).ToList();
			notes.Clear();
			building = Build();
			Assert.IsTrue(notes.Any(note => note.Contains("made by hand to pieces no longer")), string.Join("\n", notes));
			Assert.AreEqual(4, design.Hand.Pieces.Count, "they are kept, should the old number come back");
			Assert.AreEqual(laid.Count, building.Layout.Unpack().Count);
		}

		// ── What else stands in it ────────────────────────────────────

		[Test]
		public void NothingChanged_NothingIsCarried()
		{
			Build();
			Assert.IsFalse(design.Hand.Any);
			Assert.Greater(design.Hand.Things.Count, 5);
			Save(Open());
			notes.Clear();
			Build();
			Assert.IsFalse(design.Hand.Any, string.Join(", ", design.Hand.Things.Where(thing => thing.Changed || thing.Gone).Select(thing => thing.Name)));
			Assert.IsFalse(notes.Any(note => note.Contains("Kept")), string.Join("\n", notes));
		}

		[Test]
		public void ThingsChangedInTheScene_StandInTheNextOne_AndStillWorkTogether()
		{
			DungeonBuilding building = Build();
			Transform root = building.transform;
			Transform door = root.Cast<Transform>().First(thing => thing.name.Contains(" Door ") && !thing.name.StartsWith("Barred", StringComparison.Ordinal));
			string doorName = door.name;
			Switch Opener() => building.transform.Cast<Transform>().Where(thing => thing.name.Contains(" Seal ")).Select(thing => thing.GetComponent<Switch>())
				.First(one => TargetOf(one).transform.parent.name == doorName);
			Assert.IsNotNull(Opener());
			// A wider door, creatures elsewhere, one pack gone, a lamp more, and something of one's own that points at the door.
			door.localPosition += new Vector3(0f, 0.5f, 0f);
			Vector3 doorAt = door.localPosition;
			Transform pack = root.Find("Creatures 1"), other = root.Find("Creatures 2");
			Vector3 packAt = pack.localPosition += new Vector3(1f, 0f, 0f);
			Object.DestroyImmediate(other.gameObject);
			var lamp = new GameObject("My lamp");
			lamp.transform.SetParent(root, false);
			lamp.transform.localPosition = new Vector3(3f, 4f, 5f);
			lamp.AddComponent<Light>().range = 7f;
			var own = new GameObject("My switch");
			own.transform.position = new Vector3(70f, 8f, 9f);
			var hinge = own.AddComponent<SwitchTargetMover>();
			var serialized = new SerializedObject(hinge);
			serialized.FindProperty("movedTransform").objectReferenceValue = door.Find("Leaf");
			serialized.ApplyModifiedPropertiesWithoutUndo();
			int count = Saved(root);
			Save(building);

			for (int round = 1; round <= 2; round++)
			{
				notes.Clear();
				building = Build();
				root = building.transform;
				string said = $"round {round}: {string.Join("\n", notes)}";
				Assert.AreEqual(count, Saved(root), said);
				Assert.Less((root.Find(doorName).localPosition - doorAt).magnitude, 0.001f, said);
				Assert.Less((root.Find("Creatures 1").localPosition - packAt).magnitude, 0.001f, said);
				Assert.IsNull(root.Find("Creatures 2"), said);
				Assert.AreEqual(1, root.Cast<Transform>().Count(thing => thing.name == doorName), "the door just made has made room");
				Assert.AreEqual(7f, root.Find("My lamp").GetComponent<Light>().range);
				Assert.Less((root.Find("My lamp").localPosition - new Vector3(3f, 4f, 5f)).magnitude, 0.001f);
				Assert.AreSame(root.Find(doorName).Find("Leaf").gameObject, TargetOf(Opener()), "its seal, which nobody touched, opens the changed door");
				GameObject mine = building.gameObject.scene.GetRootGameObjects().Single(one => one.name == "My switch");
				Assert.Less((mine.transform.position - new Vector3(70f, 8f, 9f)).magnitude, 0.001f);
				Assert.AreSame(root.Find(doorName).Find("Leaf"), new SerializedObject(mine.GetComponent<SwitchTargetMover>()).FindProperty("movedTransform").objectReferenceValue, "what is one's own still points at it");
				Assert.IsTrue(notes.Any(note => note.Contains(doorName)), said);
				Assert.AreEqual("3 things", design.Hand.Words, "the door and two packs; what was added is not the dungeon's");
			}
		}

		private static int Saved(Transform root) => root.Cast<Transform>().Count(thing => (thing.gameObject.hideFlags & HideFlags.DontSaveInEditor) == 0);

		private static GameObject TargetOf(Switch one) => (GameObject)new SerializedObject(one).FindProperty("target").objectReferenceValue;

		[Test]
		public void ThingsThatBelongNowhere_InAnotherDungeon_AreSaid_AndOnesOwnStay()
		{
			DungeonBuilding building = Build();
			building.transform.Find("Creatures 1").localPosition += new Vector3(1f, 0f, 0f);
			new GameObject("My lamp").transform.SetParent(building.transform, false);
			Save(building);
			design.Seed = 11;
			plan = design.Generate();
			notes.Clear();
			building = Build();
			Assert.IsTrue(notes.Any(note => note.StartsWith("Not kept", StringComparison.Ordinal) && note.Contains("Creatures 1")), string.Join("\n", notes));
			Assert.IsNotNull(building.transform.Find("My lamp"));
			Assert.IsFalse(design.Hand.Any);
		}

		[Test]
		public void APrint_IsAnother_WithAnythingAPersonSets()
		{
			var thing = new GameObject("Thing");
			made.Add(thing);
			Light light = thing.AddComponent<Light>();
			string was = DungeonHandThings.Print(thing.transform);
			Assert.AreEqual(was, DungeonHandThings.Print(thing.transform));
			light.intensity += 0.5f;
			string brighter = DungeonHandThings.Print(thing.transform);
			Assert.AreNotEqual(was, brighter);
			var under = new GameObject("Under");
			under.transform.SetParent(thing.transform, false);
			string more = DungeonHandThings.Print(thing.transform);
			Assert.AreNotEqual(brighter, more);
			under.SetActive(false);
			Assert.AreNotEqual(more, DungeonHandThings.Print(thing.transform));
			under.hideFlags = HideFlags.DontSave;
			Assert.AreEqual(brighter, DungeonHandThings.Print(thing.transform), "what is never saved does not count");
		}

		// ── A random one, kept ────────────────────────────────────────

		private static RandomDungeonDesign Template()
		{
			// The smallest there is, as long as its kits are made on this machine.
			RandomDungeonDesign found = DungeonRandomLibrary.All().Where(one => RandomDungeonCheck.Problems(one).Count == 0)
				.OrderBy(one => one.Variants[0].Settings.Areas).ThenBy(one => one.Variants[0].Settings.MainRooms).ThenBy(one => one.name, StringComparer.Ordinal).FirstOrDefault();
			if (found == null)
			{
				Assert.Ignore("No random dungeon has its kits on this machine.");
			}
			return found;
		}

		private static DungeonPageServices Services() => new DungeonPageServices { Free = (body, north, east, heading) => new DungeonPlace { Body = body, Latitude = north, Longitude = east } };

		[Test]
		public void OneOfARandomDesignsDungeons_IsKept_AsTheVerySameDungeon([Values(7UL, 18446744073709551557UL)] ulong seed)
		{
			RandomDungeonDesign random = Template();
			RandomDungeon dungeon = RandomDungeonCheck.Plan(random, seed);
			Assert.IsNull(DungeonFromRandom.Make(random, dungeon, "  Kept Hall ", Services(), notes, out DungeonDesign kept, Folder));
			Assert.AreEqual(("Kept Hall", "Kept Hall"), (kept.DisplayName, kept.SceneName));
			Assert.AreEqual(seed, unchecked((ulong)kept.Seed));
			Assert.AreEqual(DungeonExterior.None, kept.Exterior);
			Assert.IsEmpty(kept.HostScene, "it takes no entrance from anybody");
			DungeonPlan again = DungeonPlaces.Plan(kept);
			Assert.AreEqual(dungeon.Plan.Spaces.Count, again.Spaces.Count);
			again.Settings = dungeon.Plan.Settings;
			CollectionAssert.AreEqual(dungeon.PlanBytes, DungeonPlanCodec.Write(again));
			CollectionAssert.AreEqual(random.Variants[dungeon.Variant].Kits, DungeonAssembler.Kits(kept, again, notes));
			// Changing it changes nothing in the random one.
			int rooms = random.Variants[dungeon.Variant].Settings.MainRooms;
			kept.Settings.MainRooms++;
			kept.Settings.Mix.Changes++;
			Assert.AreEqual(rooms, random.Variants[dungeon.Variant].Settings.MainRooms);
			Assert.IsNull(DungeonFromRandom.Make(random, dungeon, null, Services(), notes, out DungeonDesign second, Folder));
			Assert.AreEqual(DungeonFromRandom.NameFor(random, seed), second.DisplayName);
		}

		[Test]
		public void OneWhoseKitsAreOthersThanItsSettingsName_IsNotKept()
		{
			RandomDungeonDesign random = Object.Instantiate(Template());
			made.Add(random);
			RandomDungeon dungeon = RandomDungeonCheck.Plan(random, 7);
			RandomDungeonVariant variant = random.Variants[dungeon.Variant];
			if (!variant.Settings.Mix.Any)
			{
				Assert.Ignore("It names no kits.");
			}
			variant.Settings = variant.Settings.Clone();
			variant.Settings.Mix.Kits[0].Kit += " that is gone";
			StringAssert.Contains("other kits", DungeonFromRandom.Make(random, dungeon, null, Services(), notes, out DungeonDesign kept, Folder));
			Assert.IsNull(kept);
			Assert.IsEmpty(AssetDatabase.FindAssets("t:DungeonDesign", new[] { Folder }));
		}

		[Test]
		public void ASeedTypedIn_ShowsThatDungeon_AndTheCommandSaysIt()
		{
			RandomDungeonDesign random = Template();
			var view = new DungeonRandomView(new DungeonsPage(Services()));
			RandomDungeonDesign before = view.Design;
			view.Select(random);
			Assert.IsFalse(view.Want("a hall") || view.Want("-4") || view.Want(string.Empty));
			Assert.IsTrue(view.Want(" 4711 "));
			Assert.AreEqual(4711UL, view.Dungeon.Seed);
			view.Refresh();
			Assert.AreEqual(4711UL, view.Dungeon.Seed, "it stays until another is asked for");

			var host = new GameObject("Host").AddComponent<RandomDungeonHost>();
			made.Add(host.gameObject);
			CollectionAssert.AreEqual(new[] { "You are not in a random dungeon." }, DungeonOperatorCommands.Words(host));
			host.Design = random;
			host.Stand(view.Dungeon, Vector3.zero);
			StringAssert.EndsWith(", seed 4711.", DungeonOperatorCommands.Words(host)[0]);
			host.Clear();
			view.Select(before);
		}
	}
}
