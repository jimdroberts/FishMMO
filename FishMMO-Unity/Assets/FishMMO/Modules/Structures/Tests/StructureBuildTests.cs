using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Structures.Tools;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The kit as prefabs, the baked house, and the player's own movement code walking through it. Kits and houses are made in
	/// a folder of their own and deleted again; the kits' pieces are the ones the module makes for this machine.
	/// </summary>
	[TestFixture]
	public class StructureBuildTests
	{
		private const string Folder = "Assets/ZzStructureTests";
		private const float Radius = 0.3f, Height = 1.6f, Tick = 1f / 20f;

		private readonly List<GameObject> made = new List<GameObject>();
		private StructureKitSet kits;

		private static IEnumerable<string> PresetNames() => BuiltinPresets.All().Select(p => p.Name);

		[OneTimeSetUp]
		public void MakeKit()
		{
			AssetDatabase.DeleteAsset(Folder);
			kits = KitGenerator.Build(null, Folder + "/Kit");
		}

		[OneTimeTearDown]
		public void DeleteAll()
		{
			AssetDatabase.DeleteAsset(Folder);
		}

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject go in made)
			{
				if (go != null) Object.DestroyImmediate(go);
			}
			made.Clear();
		}

		private StructureSession Session(string preset, int seed)
		{
			StructurePresetData data = BuiltinPresets.Find(preset);
			data.Spec.Seed = seed;
			var session = new StructureSession(kits);
			session.Load(data);
			return session;
		}

		private StructureBaker.Result Bake(StructureSession session, string name)
		{
			return session.Bake(name, Folder + "/Houses");
		}

		// ── The kit ──

		[Test]
		public void TheKitsPrefabs_StandWhereTheBuiltinPiecesDo()
		{
			Assert.AreEqual(BuiltinPieces.All.Count, kits.Kits.Sum(k => k.Slots.Sum(s => s.Pieces.Count)), "a prefab for every built-in piece");
			var placed = new List<StructurePiece>();
			foreach (KitSlot slot in kits.Kits.SelectMany(k => k.Slots))
			{
				for (int i = 0; i < slot.Pieces.Count; i++) placed.Add(new StructurePiece(slot.Role, Facing.Any, Vector3.zero, 0f, 0) { Variant = i });
			}
			// Making all pieces takes the time here; each is made from numbers alone, so several can be made at once.
			var made = new SolidBox[placed.Count][];
			Parallel.For(0, placed.Count, i => made[i] = BuiltinKit.Instance.Piece(placed[i]).Make(0).Solids.ToArray());
			for (int i = 0; i < placed.Count; i++)
			{
				string name = $"{placed[i].Role} {placed[i].Variant}";
				GameObject prefab = kits.Prefab(placed[i]);
				Assert.IsTrue(prefab != null, name);
				Assert.IsTrue(prefab.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh != null && f.sharedMesh.vertexCount > 0), $"{name}: something to see");
				List<SolidBox> has = KitModels.Solids(prefab);
				Assert.AreEqual(made[i].Length, has.Count, $"{name}: solids");
				foreach (SolidBox a in made[i])
				{
					if (!has.Exists(b => (a.Centre - b.Centre).magnitude < 0.01f && (a.Size - b.Size).magnitude < 0.01f && Mathf.Abs(a.Tilt - b.Tilt) < 0.1f))
					{
						Assert.Fail($"{name}: the prefab lost the solid at {a.Centre}, {a.Size}, tilted {a.Tilt}");
					}
				}
			}
		}

		[Test]
		public void PackedMeshes_ReadBackAsTheyWereShaped()
		{
			// The game joins a building's pieces from what it reads out of their meshes, which are stored in small numbers.
			var models = new KitModels(kits);
			foreach (PieceRole role in new[] { PieceRole.Wall, PieceRole.StairSolid, PieceRole.Barrel, PieceRole.Table })
			{
				var placed = new StructurePiece(role, Facing.Any, Vector3.zero, 0f, 0);
				BuiltinKit.Instance.Piece(placed).Make(0).Extent(out Vector3 low, out Vector3 high);
				KitMesh mesh = models.Meshes(placed, 0)[0];
				Vector3[] positions = mesh.Mesh.vertices, normals = mesh.Mesh.normals;
				Assert.AreEqual(positions.Length, normals.Length, role.ToString());
				Assert.AreEqual(positions.Length, mesh.Mesh.tangents.Length, role.ToString());
				Assert.AreEqual(positions.Length, mesh.Mesh.uv.Length, role.ToString());
				Vector3 least = positions.Aggregate(Vector3.Min), most = positions.Aggregate(Vector3.Max);
				Assert.Less((least - low).magnitude + (most - high).magnitude, 0.01f, $"{role}: {least} to {most} for {low} to {high}");
				Assert.IsTrue(normals.All(n => Mathf.Abs(n.magnitude - 1f) < 0.02f), $"{role}: normals one long");
				Assert.IsTrue(mesh.Mesh.isReadable, role.ToString());
			}
		}

		[Test]
		public void MadeAgain_TheKitsAreLeftAsTheyAre()
		{
			string path = AssetDatabase.GetAssetPath(kits.Prefab(new StructurePiece(PieceRole.Wall, Facing.Any, Vector3.zero, 0f, 0)));
			System.DateTime before = System.IO.File.GetLastWriteTimeUtc(path);
			var watch = System.Diagnostics.Stopwatch.StartNew();
			StructureKitSet again = KitGenerator.Build(null, Folder + "/Kit");
			Debug.Log($"Structures: a second build took {watch.Elapsed.TotalSeconds:0.0} s.");
			Assert.AreEqual(before, System.IO.File.GetLastWriteTimeUtc(path), "nothing written");
			Assert.AreEqual(BuiltinPieces.All.Count, again.Kits.Sum(k => k.Slots.Sum(s => s.Pieces.Count)), "no piece listed twice");
			Assert.IsFalse(path.StartsWith(StructureAssets.Root), "the pieces are not kept with the module");
		}

		[Test]
		public void TheKitsMaterials_AreMadeForTheGame()
		{
			Assert.AreEqual(System.Enum.GetValues(typeof(Surface)).Length, kits.Main.Surfaces.Count);
			foreach (KitSurface surface in kits.Main.Surfaces)
			{
				Assert.IsNotNull(surface.Material, surface.Surface.ToString());
				Assert.IsNotNull(surface.Material.GetTexture("_BaseMap"), $"{surface.Surface} is painted");
				Assert.AreEqual("FishMMO/Weather Lit", surface.Material.shader.name, surface.Surface.ToString());
			}
		}

		// ── The page's session ──

		[Test]
		public void AChangeToAPiece_CanBeTakenBackAndMadeAgain()
		{
			StructureSession session = Session("Family House", 4);
			int count = session.Pieces.Count, wall = session.Pieces.ToList().FindIndex(p => p.Role == PieceRole.WallWindow);
			session.Select(wall);
			StructurePiece before = session.Pieces[wall];
			session.Swap(1);
			Assert.AreNotEqual(before.Variant, session.Pieces[wall].Variant, "another look");
			session.Undo();
			Assert.AreEqual(before, session.Pieces[wall], "taken back");
			session.Redo();
			Assert.AreNotEqual(before, session.Pieces[wall], "made again");
			session.Select(wall);
			session.Delete();
			Assert.AreEqual(count - 1, session.Pieces.Count);
			Assert.IsFalse(session.Check().Good, "a wall is missing now, and the check says so");
			session.Undo();
			Assert.AreEqual(count, session.Pieces.Count);
			Assert.IsTrue(session.Edited);

			int found = session.Pick(new Ray(new Vector3(0f, 40f, 0f), Vector3.down), 99, out Vector3 point);
			Assert.GreaterOrEqual(found, 0, "a click on the roof finds a piece");
			Assert.Greater(point.y, 5f);
		}

		[Test]
		public void ADesign_OpensAsItWasSaved()
		{
			StructureSession session = Session("Village Cottage", 9);
			session.Place(PieceRole.Barrel, 0, new Vector3(5f, 0f, 5f), 0f);
			StructureDesign design = session.ToDesign();
			var again = new StructureSession(kits);
			again.Load(design);
			CollectionAssert.AreEqual(session.Pieces, again.Pieces);
			Assert.AreEqual(session.Built.Moving.Count, again.Built.Moving.Count, "the doors too");
			Object.DestroyImmediate(design);
		}

		// ── The baked house ──

		[Test]
		public void ABakedHouse_IsAShortListReadyForAPlot()
		{
			StructureSession session = Session("Family House", 2);
			StructureBaker.Result result = Bake(session, "Test House");
			Debug.Log($"Family House: {result}");
			GameObject prefab = result.Prefab;
			Assert.IsTrue(prefab.activeSelf, "it stands up as soon as it is placed");
			Assert.AreEqual(0, prefab.transform.childCount, "nothing it stands up is saved");
			Assert.AreSame(result.Layout, prefab.GetComponent<StructureBuilding>().Layout);
			Assert.Less(result.Bytes, 12000, "a few kilobytes");
			Assert.AreEqual(1, result.Kits, "a house needs the common kit and no family's");
			Assert.Greater(result.Movers, 3, "its doors");
			Assert.Greater(result.Lights, 0);
			PlotStructureTemplate template = result.Template;
			Assert.AreSame(prefab, template.Prefab);
			Assert.LessOrEqual(template.Footprint.x, session.Data.Spec.Lot.x);
			Assert.LessOrEqual(template.Footprint.y, session.Data.Spec.Lot.y);
			Assert.LessOrEqual(template.Height, StructureMeasures.MaxHeight);
			Assert.IsFalse(StructureBaker.IsOffered(template), "nothing joins the first download by itself");

			template.Price = 12345;
			StructureBaker.Result second = Bake(session, "Test House");
			Assert.AreSame(template, second.Template, "baking again refreshes the same asset");
			Assert.AreSame(result.Layout, second.Layout);
			Assert.AreEqual(12345, second.Template.Price, "and keeps its price");
		}

		[Test]
		public void AHouse_StandsUpWithItsDoorsAndItsLevels()
		{
			StructureSession session = Session("Family House", 2);
			StructureBaker.Result result = Bake(session, "Standing House");
			StructureBuilding house = Stand(result.Prefab, Vector3.zero), copy = Stand(result.Prefab, new Vector3(40f, 0f, 0f));
			Assert.IsTrue(house.Complete);
			Assert.AreSame(house.Shape, copy.Shape, "every copy draws the same meshes");
			LODGroup[] groups = house.GetComponentsInChildren<LODGroup>().Where(g => g.name.StartsWith("Levels")).ToArray();
			Assert.IsNotEmpty(groups);
			foreach (LODGroup group in groups) Assert.AreEqual(KitGenerator.Levels, group.lodCount);
			Assert.AreEqual(result.Movers, house.Parts.Count(p => p != null), "everything that moves stands");
			foreach (Transform part in house.Parts) Assert.IsFalse(part.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), "nothing that moves stops anybody");

			// The furthest detail still covers the same ground.
			Bounds near = Extent(groups, 0), far = Extent(groups, KitGenerator.Levels - 1);
			Assert.Less((near.size - far.size).magnitude, 1.5f);
			Assert.Less((near.size - session.Size.size).magnitude, 1.5f, "what is measured is what stands");
		}

		[Test]
		public void AStylesOwnMaterial_IsWornAsItIs()
		{
			var own = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Own Stone" };
			StructureStyleData temperate = StructureStyles.Find("temperate");
			var style = new StructureStyleData { Id = "own", Ground = temperate.Ground, Upper = temperate.Upper, Roof = temperate.Roof, Pitch = temperate.Pitch, Palette = new StructurePalette { Stone = Color.red } };
			style.Materials.Add(new SurfaceMaterial { Surface = Surface.Stone, Material = own });
			StructureSpec spec = BuiltinPresets.Find("Stone Cottage").Spec;
			var models = new KitModels(kits);
			StructureBuilt built = StructureGenerator.Make(spec, style, kits, models.Model);
			Assert.AreSame(style, built.Style);
			StructureLayout layout = StructureLayout.Of(built, kits, Vector3.zero, models.Model);
			var ground = new GameObject("StructureBuildTests Ground");
			made.Add(ground);
			StructureBuilding building = StructureBuilding.Stand(layout, ground.transform);
			building.Raise(true);
			Material[] worn = building.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Distinct().ToArray();
			CollectionAssert.Contains(worn, own);
			CollectionAssert.DoesNotContain(worn, kits.Main.MaterialOf((int)Surface.Stone), "no wall wears the kit's stone");
			Assert.AreEqual(Color.white, own.GetColor("_BaseColor"), "and no colour is laid over it");
			Object.DestroyImmediate(ground);
			Object.DestroyImmediate(layout);
			Object.DestroyImmediate(own);
		}

		private StructureBuilding Stand(GameObject prefab, Vector3 at)
		{
			GameObject house = Object.Instantiate(prefab, at, Quaternion.identity);
			made.Add(house);
			var building = house.GetComponent<StructureBuilding>();
			// Without a window nothing stands up by itself.
			building.Raise(true);
			return building;
		}

		private static Bounds Extent(LODGroup[] groups, int level)
		{
			Renderer[] all = groups.SelectMany(g => g.GetLODs()[level].renderers).Where(r => r != null).ToArray();
			Bounds bounds = all[0].bounds;
			foreach (Renderer renderer in all) bounds.Encapsulate(renderer.bounds);
			return bounds;
		}

		// ── Walking it with the player's own motor ──

		/// <summary>
		/// From the street through the front door to the furthest spot of every floor and back out again, on what the
		/// standing building is walked on, never falling, sticking or jumping.
		/// </summary>
		[TestCaseSource(nameof(PresetNames))]
		public void APlayer_WalksInUpEveryStairAndOutAgain(string name)
		{
			StructureSession session = Session(name, 5);
			StructureReport report = session.Check();
			Assert.IsTrue(report.Good, report.ToString());
			Stand(Bake(session, "Walk " + name).Prefab, new Vector3(session.Size.center.x, 0f, session.Size.center.z));
			GameObject lawn = new GameObject("StructureBuildTests Lawn");
			lawn.AddComponent<BoxCollider>().size = new Vector3(200f, 1f, 200f);
			lawn.transform.position = new Vector3(0f, -0.5f, 0f);
			made.Add(lawn);
			Physics.SyncTransforms();

			// The spots the check walked, and the shortest way from the first of them (the street) to each.
			List<Vector3> spots = report.Walked;
			var at = new Dictionary<(int, int), List<int>>();
			for (int i = 0; i < spots.Count; i++)
			{
				var key = (Mathf.RoundToInt(spots[i].x * 5f), Mathf.RoundToInt(spots[i].z * 5f));
				if (!at.TryGetValue(key, out List<int> list)) at[key] = list = new List<int>();
				list.Add(i);
			}
			var from = new int[spots.Count];
			var steps = new int[spots.Count];
			for (int i = 0; i < from.Length; i++) from[i] = -1;
			var open = new Queue<int>();
			open.Enqueue(0);
			from[0] = 0;
			while (open.Count > 0)
			{
				int i = open.Dequeue();
				int x = Mathf.RoundToInt(spots[i].x * 5f), z = Mathf.RoundToInt(spots[i].z * 5f);
				foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
				{
					if (!at.TryGetValue((x + dx, z + dz), out List<int> list)) continue;
					foreach (int k in list)
					{
						if (from[k] >= 0 || Mathf.Abs(spots[k].y - spots[i].y) > 0.26f) continue;
						from[k] = i;
						steps[k] = steps[i] + 1;
						open.Enqueue(k);
					}
				}
			}

			Spawn(spots[0]);
			for (int storey = 0; storey < session.Plan.Storeys.Count; storey++)
			{
				float floor = session.Plan.FloorHeight(storey);
				int goal = -1;
				for (int i = 0; i < spots.Count; i++)
				{
					if (from[i] >= 0 && Mathf.Abs(spots[i].y - floor) < 0.05f && session.Plan.Inside(storey, CellAt(session.Plan, spots[i])) && (goal < 0 || steps[i] > steps[goal])) goal = i;
				}
				if (goal < 0)
				{
					// The upper parts of a bell tower have no floor.
					Assert.IsTrue(session.Plan.Rooms.Where(r => r.Storey == storey).All(r => r.Kind == RoomKind.Void), $"{name}: no way to floor {storey + 1}");
					continue;
				}
				var way = new List<Vector3>();
				for (int i = goal; i != 0; i = from[i]) way.Add(spots[i]);
				way.Reverse();
				Follow(way, $"{name}: to floor {storey + 1}");
				way.Reverse();
				way.Add(spots[0]);
				Follow(way, $"{name}: back out from floor {storey + 1}");
			}
		}

		private static PlanCell CellAt(StructurePlan plan, Vector3 p) => new PlanCell(Mathf.FloorToInt((p.x + plan.Width) * 0.5f), Mathf.FloorToInt((p.z + plan.Depth) * 0.5f));

		private GameObject host;
		private KinematicCharacterMotor motor;
		private KCCController controller;

		private void Spawn(Vector3 where)
		{
			host = new GameObject("StructureBuildTests Player");
			made.Add(host);
			host.SetActive(false);
			int player = LayerMask.NameToLayer("Player");
			if (player >= 0) host.layer = player;
			host.AddComponent<CapsuleCollider>();
			Rigidbody body = host.AddComponent<Rigidbody>();
			body.isKinematic = true;
			body.useGravity = false;
			motor = host.AddComponent<KinematicCharacterMotor>();
			motor.MaxStableSlopeAngle = 60f;
			motor.MaxStepHeight = 0.25f;
			motor.MinRequiredStepDepth = 0.1f;
			motor.GroundDetectionExtraDistance = 0.001f;
			motor.CollidableLayers = Physics.DefaultRaycastLayers & ~(player >= 0 ? 1 << player : 0);
			motor.StableGroundLayers = motor.CollidableLayers;
			controller = host.AddComponent<KCCController>();
			controller.Motor = motor;
			controller.StableMovementSharpness = 10000f;
			controller.Facing = FacingMode.Movement;
			controller.MaxAirMoveSpeed = 4f;
			controller.FullCapsuleHeight = Height;
			controller.CapsuleBaseOffset = Height * 0.5f;
			motor.CharacterController = controller;
			host.SetActive(true);
			// EditMode runs no Awake: the motor caches its transform and capsule there.
			typeof(KinematicCharacterMotor).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(motor, null);
			motor.SetCapsuleDimensions(Radius, Height, Height * 0.5f);
			motor.MaxStableDistanceFromLedge = Radius;
			motor.SetPhysicsScene(host.scene.GetPhysicsScene());
			motor.SetPosition(where + new Vector3(0f, 0.02f, 0f));
			host.transform.position = where;
			Physics.SyncTransforms();
			Step(Vector3.forward, 0f, 10);
		}

		private void Step(Vector3 along, float forward, int ticks)
		{
			for (int i = 0; i < ticks; i++)
			{
				int flags = 0;
				flags.EnableBit(KCCMoveFlags.IsActualData);
				var input = new KCCInputReplicateData(forward, 0f, flags, motor.TransientPosition + Vector3.up * Height, Quaternion.LookRotation(along));
				controller.SetInputs(ref input);
				motor.UpdatePhase1(Tick);
				motor.UpdatePhase2(Tick);
				host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
				Physics.SyncTransforms();
			}
		}

		/// <summary>Walks towards the furthest spot ahead that lies a short way off, as a player steers.</summary>
		private void Follow(List<Vector3> way, string what)
		{
			int next = 0, stuck = 0;
			for (int tick = 0; tick < way.Count * 6 + 200; tick++)
			{
				Vector3 at = motor.TransientPosition;
				while (next < way.Count - 1 && Flat(way[next] - at) < 0.32f) next++;
				Vector3 to = way[next] - at;
				if (next == way.Count - 1 && Flat(to) < 0.35f)
				{
					Assert.Less(Mathf.Abs(to.y), 0.45f, $"{what}: arrived {to.y:0.00} m off in height");
					return;
				}
				to.y = 0f;
				Step(to.normalized, 1f, 1);
				float moved = Flat(motor.TransientPosition - at);
				stuck = moved < 0.01f ? stuck + 1 : 0;
				Assert.Less(stuck, 25, $"{what}: stuck at {at}, going to {way[next]} (spot {next} of {way.Count})");
				Assert.Greater(motor.TransientPosition.y, -0.2f, $"{what}: fell through at {at}");
			}
			Assert.Fail($"{what}: never got there; at {motor.TransientPosition}, spot {next} of {way.Count} is {way[next]}");
		}

		private static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
	}
}
