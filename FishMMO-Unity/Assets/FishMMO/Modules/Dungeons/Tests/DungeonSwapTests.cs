using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons.Tests
{
	/// <summary>Meshes and textures of one's own in place of the generated ones.</summary>
	public class DungeonSwapTests
	{
		private const string Folder = "Assets/DungeonSwapTests";

		[OneTimeSetUp]
		public void MakeRoom()
		{
			AssetDatabase.CreateFolder("Assets", "DungeonSwapTests");
			DungeonSwaps.Instead = ScriptableObject.CreateInstance<DungeonSwaps>();
		}

		[OneTimeTearDown]
		public void Clear()
		{
			Object.DestroyImmediate(DungeonSwaps.Instead);
			DungeonSwaps.Instead = null;
			KitLook.Forget();
			AssetDatabase.DeleteAsset(Folder);
		}

		[TearDown]
		public void Empty()
		{
			DungeonSwaps.Instead.Meshes.Clear();
			DungeonSwaps.Instead.Pictures.Clear();
		}

		/// <summary>A sheet of bumps that is seen from one side, so many squares each way, standing in the x-y plane and facing +z.</summary>
		private static Mesh Sheet(string name, Vector2 size, int squares, Quaternion turn, bool closed = false)
		{
			var points = new List<Vector3>();
			var uv = new List<Vector2>();
			var triangles = new List<int>();
			for (int side = 0; side < (closed ? 2 : 1); side++)
			{
				int first = points.Count;
				for (int y = 0; y <= squares; y++)
				{
					for (int x = 0; x <= squares; x++)
					{
						var at = new Vector2(x / (float)squares, y / (float)squares);
						points.Add(turn * new Vector3((at.x - 0.5f) * size.x, at.y * size.y, (side == 0 ? 0.1f : -0.1f) + 0.03f * Mathf.Sin(x * 0.7f) * Mathf.Cos(y * 0.9f)));
						uv.Add(at);
					}
				}
				for (int y = 0; y < squares; y++)
				{
					for (int x = 0; x < squares; x++)
					{
						int a = first + y * (squares + 1) + x, b = a + 1, c = a + squares + 1, d = c + 1;
						triangles.AddRange(side == 0 ? new[] { a, b, d, a, d, c } : new[] { a, d, b, a, c, d });
					}
				}
			}
			var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.SetVertices(points);
			mesh.SetUVs(0, uv);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateTangents();
			mesh.RecalculateBounds();
			AssetDatabase.CreateAsset(mesh, $"{Folder}/{name}.asset");
			return mesh;
		}

		private static KitPiece Wall()
		{
			foreach (KitPiece piece in KitShelf.Of(SpaceForm.Built))
			{
				if (piece.Role == DungeonRole.Wall)
				{
					return piece;
				}
			}
			throw new AssertionException("The shelf has no wall.");
		}

		private static string IdOf(KitPiece piece) => DungeonSwaps.IdOf(KitPrefabs.PathOf(KitPrefabs.FolderOf(KitFiles.Pieces, piece), piece));

		private static Vector3 Facing(KitPiece piece) => SwapShape.Of(piece).Faces;

		[Test]
		public void AModel_HoweverItWasMade_StandsWhereTheOldPieceStood([Values(0f, 90f, 180f)] float turned, [Values(1f, 100f)] float units)
		{
			KitPiece wall = Wall();
			SwapShape.Place place = SwapShape.Of(wall);
			// Made at another size, and with its face any way round.
			Mesh mesh = Sheet($"Wall {turned} {units}", new Vector2(3f, 3f) * units, 12, Quaternion.Euler(0f, turned, 0f));
			KitPiece made = SwapShape.Make("Wall", place, DungeonSwapDesk.Suggest(IdOf(wall), wall.Role, mesh), new List<Material>(), null);
			Bounds now = SwapShape.BoundsOf(made.Parts), was = place.Bounds;
			Vector3 flat = new Vector3(1f - Mathf.Abs(Mathf.Round(place.Faces.x)), 1f - Mathf.Abs(Mathf.Round(place.Faces.y)), 1f - Mathf.Abs(Mathf.Round(place.Faces.z)));
			for (int i = 0; i < 3; i++)
			{
				if (flat[i] > 0.5f)
				{
					Assert.That(now.min[i], Is.EqualTo(was.min[i]).Within(0.01f), $"Axis {i}: it does not meet the next wall.");
					Assert.That(now.max[i], Is.EqualTo(was.max[i]).Within(0.01f), $"Axis {i}: it does not meet the next wall.");
				}
			}
			Assert.That(Vector3.Dot(Facing(made).normalized, place.Faces.normalized), Is.GreaterThan(0.9f), "Its back is to the room.");
			Vector3 front = Vector3.Scale(place.Faces.normalized, now.center + Vector3.Scale(now.extents, place.Faces.normalized)), old = Vector3.Scale(place.Faces.normalized, was.center + Vector3.Scale(was.extents, place.Faces.normalized));
			Assert.That((front - old).magnitude, Is.LessThan(0.35f), "It stands out of its wall, or in it.");
		}

		[Test]
		public void AHeavyModel_IsThinned_AndLighterStillFromAfar()
		{
			KitPiece wall = Wall();
			Mesh mesh = Sheet("Heavy", new Vector2(5f, 5f), 160, Quaternion.identity);
			MeshSwap swap = DungeonSwapDesk.Suggest(IdOf(wall), wall.Role, mesh);
			swap.Most = 3000;
			KitPiece made = SwapShape.Make("Wall", SwapShape.Of(wall), swap, new List<Material>(), null);
			Assert.That(made.Triangles, Is.InRange(500, 3000));
			Assert.That(made.Far, Is.Not.SameAs(made));
			Assert.That(made.Far.Triangles, Is.InRange(2, 900));
			swap.Most = 0;
			Assert.That(SwapShape.Make("Wall", SwapShape.Of(wall), swap, new List<Material>(), null).Triangles, Is.EqualTo(51200), "Told to keep all of it.");
		}

		[Test]
		public void Furniture_KeepsItsShape_AndStandsOnTheFloor()
		{
			var place = new SwapShape.Place { Role = DungeonRole.Furnishing, Bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 1f)), Furniture = true, FarTriangles = 20 };
			Mesh mesh = Sheet("Chest", new Vector2(4f, 8f), 6, Quaternion.identity, true);
			KitPiece made = SwapShape.Make("Chest", place, DungeonSwapDesk.Suggest("Furniture/Chest 1", DungeonRole.Furnishing, mesh), new List<Material>(), null);
			Bounds now = SwapShape.BoundsOf(made.Parts);
			Assert.That(now.min.y, Is.EqualTo(0f).Within(0.001f));
			Assert.That(now.max.y, Is.EqualTo(1f).Within(0.001f));
			Assert.That(now.size.y / Mathf.Max(now.size.x, now.size.z), Is.EqualTo(2f).Within(0.02f), "It was stretched.");
			Assert.That(now.center.x, Is.EqualTo(0f).Within(0.01f));
		}

		[Test]
		public void APiece_ShowsWhatIsPutInItsPlace_StaysAsSolid_AndComesBack()
		{
			KitPiece wall = Wall();
			string id = IdOf(wall), path = DungeonSwaps.PathOf(id);
			var old = AssetDatabase.LoadAssetAtPath<GameObject>(path);
			if (old == null)
			{
				Assert.Ignore("The kits are not made on this machine.");
			}
			string guid = AssetDatabase.AssetPathToGUID(path), was = Look(old), solid = Solid(old);
			Mesh mesh = Sheet("Swapped", new Vector2(2f, 2f), 9, Quaternion.identity);
			MeshSwap swap = DungeonSwapDesk.Suggest(id, wall.Role, mesh);
			var notes = new List<string>();
			try
			{
				GameObject now = DungeonSwapDesk.Put(swap, notes);
				Assert.That(notes, Is.Empty);
				Assert.That(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(now)), Is.EqualTo(guid), "Kits and scenes would not find it.");
				Assert.That(now.transform.Find("Near").GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3, Is.EqualTo(162));
				Assert.That(Solid(now), Is.EqualTo(solid), "It stops people otherwise than the old one: the server would not agree.");
				foreach (Renderer renderer in now.GetComponentsInChildren<Renderer>())
				{
					Assert.That(renderer.sharedMaterials, Has.None.Null);
				}
				Assert.That(DungeonSwapDesk.PieceOf(now, out MeshSwap listed), Is.EqualTo(id));
				Assert.That(listed, Is.SameAs(swap));
				// The dungeon's own stone, laid on it in metres.
				swap.Wear = SwapWear.Dungeon;
				now = DungeonSwapDesk.Put(swap, notes);
				Assert.That(now.GetComponentInChildren<MeshRenderer>().sharedMaterials[0], Is.EqualTo(DungeonKitBuilder.BaseOf(SpaceForm.Built).Surfaces.Find(s => s.Surface == SwapShape.Of(wall).Surface).Material));
			}
			finally
			{
				DungeonSwapDesk.Undo(swap, notes);
			}
			Assert.That(notes, Is.Empty);
			Assert.That(Look(AssetDatabase.LoadAssetAtPath<GameObject>(path)), Is.EqualTo(was), "The old piece did not come back as it was.");
		}

		[Test]
		public void Furniture_IsExchangedToo_AndTakesTheSameRoom()
		{
			DungeonKit built = DungeonKitBuilder.BaseOf(SpaceForm.Built);
			DungeonFurnishing one = built != null ? built.Furnishings.Find(f => f.Prefab != null && f.Collides) : null;
			if (one == null)
			{
				Assert.Ignore("The kits are not made on this machine.");
			}
			string id = DungeonSwaps.IdOf(one.Prefab), was = Look(one.Prefab), solid = Solid(one.Prefab);
			MeshSwap swap = DungeonSwapDesk.Suggest(id, DungeonRole.Furnishing, Sheet("Thing", new Vector2(1f, 1f), 7, Quaternion.identity, true));
			var notes = new List<string>();
			try
			{
				GameObject now = DungeonSwapDesk.Put(swap, notes);
				Assert.That(now, Is.EqualTo(one.Prefab));
				Assert.That(now.transform.Find("Near").GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3, Is.EqualTo(196));
				Assert.That(Solid(now), Is.EqualTo(solid));
			}
			finally
			{
				DungeonSwapDesk.Undo(swap, notes);
			}
			Assert.That(notes, Is.Empty);
			Assert.That(Look(one.Prefab), Is.EqualTo(was));
		}

		[Test]
		public void InOneKit_TheMadePieceIsRemembered_UntilItIsBack()
		{
			DungeonKit built = DungeonKitBuilder.BaseOf(SpaceForm.Built);
			if (built == null || built.Prefab((int)DungeonRole.Wall, 0) == null)
			{
				Assert.Ignore("The kits are not made on this machine.");
			}
			var kit = ScriptableObject.CreateInstance<DungeonKit>();
			var own = new GameObject("Own");
			try
			{
				kit.Base = built;
				GameObject made = built.Prefab((int)DungeonRole.Wall, 0), mine = PrefabUtility.SaveAsPrefabAsset(own, $"{Folder}/Own.prefab");
				DungeonKitSlots.Exchange(kit, DungeonRole.Wall, 0, mine);
				DungeonKitPiece line = kit.Slot(DungeonRole.Wall).Pieces[0];
				string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(made));
				Assert.That(line.Instead, Is.EqualTo(guid), "Making the kit again would bring the old one back beside it.");
				DungeonKitSlots.Exchange(kit, DungeonRole.Wall, 0, mine);
				Assert.That(line.Instead, Is.EqualTo(guid));
				DungeonKitSlots.Exchange(kit, DungeonRole.Wall, 0, made);
				Assert.That(line.Instead, Is.Empty);
			}
			finally
			{
				Object.DestroyImmediate(own);
				Object.DestroyImmediate(kit);
			}
		}

		private static string Look(GameObject prefab)
		{
			var text = new System.Text.StringBuilder();
			foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
			{
				text.Append(filter.name).Append(' ').Append(filter.sharedMesh.vertexCount).Append(' ').Append(filter.sharedMesh.bounds.ToString("F4"));
				foreach (Material material in filter.GetComponent<MeshRenderer>().sharedMaterials)
				{
					text.Append(' ').Append(material.name);
				}
			}
			return text.ToString();
		}

		private static string Solid(GameObject prefab)
		{
			var text = new System.Text.StringBuilder();
			foreach (Collider collider in prefab.GetComponentsInChildren<Collider>(true))
			{
				text.Append(collider is BoxCollider box ? $"{box.center:F4} {box.size:F4};" : collider is MeshCollider shell ? $"{shell.sharedMesh.vertexCount} {shell.sharedMesh.bounds:F4};" : "?");
			}
			return text.ToString();
		}

		// ── What is carved in caverns ─────────────────────────────────

		[Test]
		public void WhateverIsCarved_HasANameAFileCanHave()
		{
			List<(string Name, bool Great)> carvings = AreaWorks.Carvings();
			Assert.That(carvings.Count, Is.GreaterThan(12));
			Assert.That(carvings.ConvertAll(c => c.Name), Is.Unique);
			foreach ((string name, bool _) in carvings)
			{
				Assert.That(name.IndexOfAny(Path.GetInvalidFileNameChars()), Is.LessThan(0), name);
			}
		}

		[Test]
		public void AModel_TakesTheHeightAndThePlaceOfWhatWasCarved([Values(false, true)] bool plain)
		{
			var prefab = new GameObject("Carving");
			var stone = new Material(Shader.Find("Hidden/InternalErrorShader"));
			try
			{
				prefab.AddComponent<MeshFilter>().sharedMesh = Sheet($"Figure {plain}", new Vector2(0.4f, 1f), 4, Quaternion.identity, true);
				prefab.AddComponent<MeshRenderer>().sharedMaterial = stone;
				var carver = new DungeonCarver(new DungeonCarving { Name = "Statues", Prefab = prefab, Plain = plain });
				carver.Read();
				Assert.That(carver.Materials, Is.EqualTo(new[] { stone }));
				var old = new WorkMesh(false);
				old.Block(WorkMesh.Trim, new Vector3(20f, 13f, 5f), new Vector3(1f, 3f, 1f));
				Matrix4x4 frame = Matrix4x4.TRS(new Vector3(20f, 10f, 5f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
				var into = new WorkMesh(false);
				DungeonCarver.Joined models = plain ? null : new DungeonCarver.Joined(1);
				carver.Lay(old, frame, 0, into, models);
				Modular.ModularPrefab.Faces faces = models?.Faces();
				IReadOnlyList<Vector3> points = plain ? (IReadOnlyList<Vector3>)into.Positions : faces.Positions;
				Assert.That((plain ? into.Triangles[WorkMesh.Trim].Count : faces.Triangles[0].Length) / 3, Is.EqualTo(64));
				Vector3 low = points[0], high = points[0];
				foreach (Vector3 p in points)
				{
					low = Vector3.Min(low, p);
					high = Vector3.Max(high, p);
				}
				Assert.That(low.y, Is.EqualTo(10f).Within(0.02f));
				Assert.That(high.y, Is.EqualTo(16f).Within(0.02f));
				Assert.That((low.x + high.x) * 0.5f, Is.EqualTo(20f).Within(0.05f));
				Assert.That(high.z - low.z, Is.EqualTo(2.4f).Within(0.05f), "It is not turned the way the carved one looked.");
			}
			finally
			{
				Object.DestroyImmediate(prefab);
				Object.DestroyImmediate(stone);
				Modular.ModularPrefab.Forget();
			}
		}

		[Test]
		public void ACarvedThing_IsExchangedInEveryDungeon_AndComesBack()
		{
			DungeonKit built = DungeonKitBuilder.BaseOf(SpaceForm.Built);
			if (built == null || built.Surfaces.Count == 0)
			{
				Assert.Ignore("The kits are not made on this machine.");
			}
			MeshSwap swap = DungeonSwapDesk.SuggestCarved("Statues", false, Sheet("Hero", new Vector2(1f, 2f), 8, Quaternion.identity, true));
			var notes = new List<string>();
			try
			{
				GameObject shown = DungeonSwapDesk.Put(swap, notes);
				Assert.That(shown, Is.Not.Null);
				Assert.That(notes, Is.Empty);
				DungeonKit open = DungeonKitBuilder.BaseOf(SpaceForm.Open);
				Assert.That(open.CarvingOf("Statues")?.Prefab, Is.EqualTo(shown), "A kit that rests on the others does not know of it.");
				Assert.That(open.CarvingOf("Urns"), Is.Null);
				Assert.That(shown.GetComponentsInChildren<Collider>(true), Is.Empty);
			}
			finally
			{
				DungeonSwapDesk.Undo(swap, notes);
			}
			Assert.That(built.CarvingOf("Statues"), Is.Null);
			Assert.That(File.Exists(DungeonSwaps.PathOf(swap.Piece)), Is.False);
		}

		// ── Textures ──────────────────────────────────────────────────

		private static Texture2D Picture(string name, System.Func<int, int, Color32> paint, string folder = Folder)
		{
			const int side = 32;
			var image = new Texture2D(side, side, TextureFormat.RGBA32, false);
			var pixels = new Color32[side * side];
			for (int i = 0; i < pixels.Length; i++)
			{
				pixels[i] = paint(i % side, i / side);
			}
			image.SetPixels32(pixels);
			string path = $"{folder}/{name}.png";
			File.WriteAllBytes(path, image.EncodeToPNG());
			Object.DestroyImmediate(image);
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
			return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
		}

		[Test]
		public void TheMapsOfATexture_AreFoundByTheirNames()
		{
			AssetDatabase.CreateFolder(Folder, "Names");
			const string folder = Folder + "/Names";
			Color32 White(int x, int y) => new Color32(200, 200, 200, 255);
			Texture2D colour = Picture("Old_Wall_2k_BaseColor", White, folder), bumps = Picture("Old_Wall_2k_NormalGL", White, folder), other = Picture("Old_Wall_2k_NormalDX", White, folder),
				rough = Picture("Old_Wall_2k_Roughness", White, folder), open = Picture("Old_Wall_2k_AO", White, folder), stranger = Picture("New_Wall_2k_Normal", White, folder);
			var swap = new PictureSwap();
			Assert.That(SwapPictures.Gather(new Object[] { colour }, swap), Is.True);
			Assert.That(swap.Colour, Is.EqualTo(colour));
			Assert.That(swap.Normal, Is.EqualTo(bumps), $"Not {other.name}, nor {stranger.name}.");
			Assert.That(swap.Turned, Is.False);
			Assert.That(swap.Smoothness, Is.EqualTo(rough));
			Assert.That(swap.Rough, Is.True);
			Assert.That(swap.Occlusion, Is.EqualTo(open));
			foreach ((string name, bool good) in new[] { ("WallAO", true), ("wall_n", true), ("Thunderstorm", false), ("Colour", false), ("Lantern", false) })
			{
				var alone = new PictureSwap();
				Assert.That(SwapPictures.Gather(new Object[] { colour, Picture(name, White, folder) }, alone), Is.True);
				Assert.That(alone.Occlusion != null || alone.Normal != null || alone.Packed != null || alone.Smoothness != null, Is.EqualTo(good), name);
			}
		}

		[Test]
		public void AModelThatNamesNoPicture_WearsWhatLiesBesideIt()
		{
			string folder = Folder + "/Beside";
			AssetDatabase.CreateFolder(Folder, "Beside");
			var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.gray };
			AssetDatabase.CreateAsset(material, folder + "/Knight.mat");
			Assert.That(SwapPictures.Look(material, null).Colour.Path, Is.Null.Or.Empty);
			Picture("Horse_BaseColor", (x, y) => new Color32(20, 30, 200, 255), folder);
			Picture("Knight_BaseColor", (x, y) => new Color32(200, 40, 30, 255), folder);
			KitLook look = SwapPictures.Look(material, null);
			Assert.That(look.Colour.Path, Is.Not.Null.And.Not.Empty, "it stays grey");
			Assert.That(look.Tint, Is.EqualTo(Color.white), "its grey is mixed into the picture");
			var shown = new Texture2D(2, 2);
			shown.LoadImage(File.ReadAllBytes(look.Colour.Path));
			Color32 middle = shown.GetPixels32()[0];
			Object.DestroyImmediate(shown);
			Assert.That(middle.r, Is.EqualTo(200).Within(6), "another model's picture");
		}

		[Test]
		public void ATextureInPlaceOfAPaintedOne_IsShown_AndOnlyWhereItBelongs()
		{
			const string stone = KitPaintStore.Prefix + "Stone", timber = KitPaintStore.Prefix + "Timber";
			Assert.That(KitPaintStore.GivenPrint(stone), Is.Null);
			Texture2D colour = Picture("Brick", (x, y) => x < 16 ? new Color32(180, 60, 40, 255) : new Color32(40, 60, 180, 255));
			DungeonSwapDesk.Put(new PictureSwap { Body = "Stone", Colour = colour, Metres = 3f });
			Assert.That(KitPaintStore.GivenPrint(stone), Is.Not.Null, "The kits would not be cut again.");
			Assert.That(KitPaintStore.GivenPrint(stone + "+Mossy"), Is.EqualTo(KitPaintStore.GivenPrint(stone)));
			Assert.That(KitPaintStore.GivenPrint(timber), Is.Null);
			Assert.That(DungeonSwaps.MetresOf("Stone"), Is.EqualTo(3f));
			Color32[] map = KitPaintStore.Map(stone, WorldDesign.ProceduralArtLookArrays.Kind.Colour, 64);
			Color32 left = map[64 * 32 + 16], right = map[64 * 32 + 48];
			Assert.That(left.r, Is.EqualTo(180).Within(4), "Its colour is not kept.");
			Assert.That(right.b, Is.EqualTo(180).Within(4));
			Color32[] mossy = KitPaintStore.Map(stone + "+Mossy", WorldDesign.ProceduralArtLookArrays.Kind.Colour, 64);
			Assert.That(mossy, Is.Not.EqualTo(map), "Moss does not grow on it.");
		}

		[Test]
		public void OneKitsOwnTexture_ChangesNoOtherKit()
		{
			KitRecipe one = KitRecipes.All[0], other = KitRecipes.All[1];
			Texture2D colour = Picture("Plaster", (x, y) => new Color32(120, 110, 100, 255));
			string look = DungeonKitBuilder.SurfacesOf(other).Find(s => s.Surface == DungeonSurface.Wall).Look;
			DungeonSwapDesk.Put(new PictureSwap { Body = DungeonSwaps.KitBody(one.Id, DungeonSurface.Wall), Colour = colour });
			KitSurface wall = DungeonKitBuilder.SurfacesOf(one).Find(s => s.Surface == DungeonSurface.Wall);
			KitLook shown = KitLook.Of(wall.Look, null);
			Assert.That(shown.Colour.Path, Does.EndWith("Colour.png"));
			Assert.That(File.Exists(shown.Colour.Path), Is.True);
			Assert.That(DungeonKitBuilder.SurfacesOf(other).Find(s => s.Surface == DungeonSurface.Wall).Look, Is.EqualTo(look));
		}
	}
}
