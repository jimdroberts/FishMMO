using System.Collections.Generic;
using System.Linq;
using FishMMO.Shared.Modular;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>Putting a building together from a kit's prefabs.</summary>
	[TestFixture]
	public class ModularBuildingTests
	{
		private readonly List<Object> made = new List<Object>();
		private Material stone, wood, ice;
		private TestKit kit;

		[SetUp]
		public void SetUp()
		{
			Shader shader = Shader.Find("Hidden/InternalErrorShader");
			stone = Keep(new Material(shader) { name = "Stone" });
			wood = Keep(new Material(shader) { name = "Wood" });
			ice = Keep(new Material(shader) { name = "Ice" });
			kit = Keep(ScriptableObject.CreateInstance<TestKit>());
			kit.Prefabs = new[] { Block("Wall", stone), Block("Beam", wood), Block("Door", wood) };
			kit.Surfaces = new[] { stone, wood };
		}

		[TearDown]
		public void TearDown()
		{
			foreach (Object thing in Enumerable.Reverse(made))
			{
				if (thing != null)
				{
					Object.DestroyImmediate(thing);
				}
			}
			made.Clear();
			ModularPrefab.Forget();
		}

		private T Keep<T>(T thing) where T : Object
		{
			made.Add(thing);
			return thing;
		}

		/// <summary>A cube of one metre round its place, with a box to walk into.</summary>
		private GameObject Block(string blockName, Material material)
		{
			GameObject cube = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
			cube.name = blockName;
			cube.GetComponent<MeshRenderer>().sharedMaterial = material;
			return cube;
		}

		private TestDesign Design(params ModularPiece[] pieces)
		{
			TestDesign design = Keep(ScriptableObject.CreateInstance<TestDesign>());
			design.Used = new ModularKit[] { kit };
			design.Pack(pieces);
			return design;
		}

		private ModularBuilding Stand(ModularDesign design)
		{
			GameObject host = Keep(new GameObject("Building"));
			ModularBuilding building = host.AddComponent<ModularBuilding>();
			building.Design = design;
			building.Raise(true);
			return building;
		}

		[Test]
		public void AWallOfPieces_IsOneMeshAMaterial_AndOneBox()
		{
			List<ModularPiece> pieces = Enumerable.Range(0, 20).Select(x => new ModularPiece(0, 0, new Vector3(x, 0f, 0f), 90f * (x % 4), 0)).ToList();
			pieces.AddRange(Enumerable.Range(0, 5).Select(x => new ModularPiece(1, 0, new Vector3(x * 3f, 4f, 0f), 0f, 0)));
			ModularBuilding building = Stand(Design(pieces.ToArray()));
			Assert.IsTrue(building.Complete);
			ModularShape.Drawn drawn = building.Shape.Meshes.Single();
			CollectionAssert.AreEquivalent(new[] { stone, wood }, drawn.Materials);
			Assert.AreEqual(25 * 12, building.Shape.Triangles);
			Assert.AreEqual(6, building.Shape.Blocks.Count, "the wall's boxes joined, the five beams apart");
			Assert.AreEqual(6, building.GetComponentsInChildren<BoxCollider>().Length);
			Bounds bounds = drawn.Mesh.bounds;
			Assert.AreEqual(-0.5f, bounds.min.x, 1e-3f);
			Assert.AreEqual(19.5f, bounds.max.x, 1e-3f);
		}

		[Test]
		public void JoinedBoxes_CoverWhatThePiecesCovered_AndNothingElse([NUnit.Framework.Range(1, 5)] int seed)
		{
			var random = new System.Random(seed);
			var filled = new bool[9, 5, 7];
			var pieces = new List<ModularPiece>();
			for (int x = 0; x < 9; x++)
			for (int y = 0; y < 5; y++)
			for (int z = 0; z < 7; z++)
			{
				if (filled[x, y, z] = random.Next(4) != 0)
				{
					pieces.Add(new ModularPiece(0, 0, new Vector3(x, y, z), 90f * random.Next(4), x / 5));
				}
			}
			List<ModularShape.Block> blocks = Stand(Design(pieces.ToArray())).Shape.Blocks;
			Assert.Less(blocks.Count, pieces.Count * 0.75f, "joining leaves clearly fewer boxes");
			for (int x = 0; x < 9; x++)
			for (int y = 0; y < 5; y++)
			for (int z = 0; z < 7; z++)
			{
				var at = new Vector3(x, y, z);
				int over = blocks.Count(b => at.x > b.Low.x && at.x < b.High.x && at.y > b.Low.y && at.y < b.High.y && at.z > b.Low.z && at.z < b.High.z);
				Assert.AreEqual(filled[x, y, z] ? 1 : 0, over, $"at {at}");
			}
		}

		[Test]
		public void AMirroredOrTurnedPiece_StillFacesOutward()
		{
			var mirrored = new ModularPiece(0, 0, new Vector3(4f, 0f, 0f), 37f, 0) { Scale = new Vector3(-1f, 2f, 1f) };
			ModularBuilding building = Stand(Design(new ModularPiece(0, 0, Vector3.zero, 0f, 0), mirrored));
			Mesh mesh = building.Shape.Meshes.Single().Mesh;
			Vector3[] positions = mesh.vertices, normals = mesh.normals;
			int[] triangles = mesh.triangles;
			for (int i = 0; i < triangles.Length; i += 3)
			{
				Vector3 a = positions[triangles[i]], b = positions[triangles[i + 1]], c = positions[triangles[i + 2]];
				Vector3 middle = (a + b + c) / 3f, centre = middle.x > 2f ? new Vector3(4f, 0f, 0f) : Vector3.zero;
				Vector3 face = Vector3.Cross(b - a, c - a).normalized;
				Assert.Greater(Vector3.Dot(face, middle - centre), 0f, "a triangle faces inward");
				Assert.Greater(Vector3.Dot(face, normals[triangles[i]]), 0.98f, "a normal does not follow its face");
			}
		}

		[Test]
		public void APieceAtAnAngle_KeepsItsBoxAtThatAngle()
		{
			ModularBuilding building = Stand(Design(new ModularPiece(0, 0, Vector3.zero, 30f, 0)));
			Assert.IsEmpty(building.Shape.Blocks);
			Assert.AreEqual(1, building.Shape.Slopes.Count);
			BoxCollider box = building.GetComponentsInChildren<BoxCollider>().Single();
			Assert.Less((box.size - Vector3.one).magnitude, 1e-3f);
			Assert.Less(Mathf.Abs(Mathf.DeltaAngle(box.transform.localEulerAngles.y, 30f)), 0.05f);
		}

		[Test]
		public void CopiesOfADesign_ShareTheirMeshes_UntilTheLastIsGone()
		{
			TestDesign design = Design(new ModularPiece(0, 0, Vector3.zero, 0f, 0));
			ModularBuilding first = Stand(design), second = Stand(design);
			Assert.AreSame(first.Shape, second.Shape);
			Mesh mesh = first.Shape.Meshes[0].Mesh;
			first.Lower();
			Assert.IsTrue(mesh != null, "the second copy still draws it");
			Assert.AreEqual(0, first.transform.childCount);
			second.Lower();
			Assert.IsTrue(mesh == null, "nobody draws it any more");
		}

		[Test]
		public void AKitOverAnother_WearsItsOwnSurfaces_AndFillsOnlyWhatItHas()
		{
			TestKit cold = Keep(ScriptableObject.CreateInstance<TestKit>());
			GameObject carved = Block("Carved", stone);
			cold.Base = kit;
			cold.Prefabs = new[] { null, carved };
			cold.Surfaces = new[] { ice };
			Assert.AreSame(kit.Prefabs[0], cold.Prefab(0, 0));
			Assert.AreSame(carved, cold.Prefab(1, 0));
			Assert.AreSame(ice, cold.Wear(stone));
			Assert.AreSame(wood, cold.Wear(wood));
			TestDesign design = Design(new ModularPiece(0, 0, Vector3.zero, 0f, 0), new ModularPiece(0, 0, Vector3.right * 3f, 0f, 0, 1));
			design.Used = new ModularKit[] { kit, cold };
			CollectionAssert.AreEquivalent(new[] { stone, ice }, Stand(design).Shape.Meshes.Single().Materials);
		}

		[Test]
		public void SurfacesThatCarryInk_DrawAsOne_AndRoomsStayApart()
		{
			TestDesign design = Design(new ModularPiece(0, 0, Vector3.zero, 0f, 0), new ModularPiece(1, 0, Vector3.right * 3f, 0f, 0), new ModularPiece(1, 0, Vector3.right * 6f, 0f, 1));
			design.Ink = ice;
			design.Split = true;
			ModularShape shape = Stand(design).Shape;
			Assert.AreEqual(2, shape.Meshes.Count);
			foreach (ModularShape.Drawn drawn in shape.Meshes)
			{
				CollectionAssert.AreEqual(new[] { ice }, drawn.Materials);
			}
			Color32[] colours = shape.Meshes[0].Mesh.colors32;
			Assert.AreEqual(2, colours.Select(c => (c.r, c.g, c.b)).Distinct().Count(), "stone and wood keep their own colours");
		}

		[Test]
		public void ADoor_StaysAnObjectOfItsOwn()
		{
			kit.LooseSlot = 2;
			ModularBuilding building = Stand(Design(new ModularPiece(0, 0, Vector3.zero, 0f, 0), new ModularPiece(2, 0, new Vector3(0f, 1f, 5f), 90f, 0)));
			Assert.AreEqual(1, building.Shape.Loose.Count);
			Assert.AreEqual(12, building.Shape.Triangles);
			Transform door = building.GetComponentsInChildren<Transform>().Single(t => t.name.StartsWith("Door"));
			Assert.Less((door.localPosition - new Vector3(0f, 1f, 5f)).magnitude, 1e-3f);
		}

		private sealed class TestKit : ModularKit
		{
			public GameObject[] Prefabs;
			public Material[] Surfaces;
			public int LooseSlot = -1;

			public override int SlotCount => 3;
			protected override int OwnVariants(int slot) => slot < Prefabs.Length && Prefabs[slot] != null ? 1 : 0;
			protected override GameObject OwnPrefab(int slot, int variant) => Prefabs[slot];
			protected override int OwnSurface(Material material) => System.Array.IndexOf(Surfaces, material);
			protected override Material OwnMaterial(int surface) => surface < Surfaces.Length ? Surfaces[surface] : null;
			public override bool IsLoose(int slot) => slot == LooseSlot;
		}

		private sealed class TestDesign : ModularDesign
		{
			public ModularKit[] Used;
			public Material Ink;
			public bool Split;

			public override IReadOnlyList<ModularKit> Kits => Used;
			public override bool SplitGroups => Split;

			public override bool TryInk(Material material, out ModularInk ink, out Material shared)
			{
				ink = new ModularInk { Colour = material.name == "Wood" ? new Color32(120, 80, 40, 255) : new Color32(90, 90, 100, 255) };
				shared = Ink;
				return Ink != null;
			}
		}
	}
}
