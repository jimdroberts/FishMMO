using System.Collections.Generic;
using System.Linq;
using FishMMO.Collision;
using FishMMO.Shared.Dungeons;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// That a dungeon can be played: laid out so every lock can be opened, built so a body fits everywhere it leads, and walked
	/// by the game's own character from the way in to every seal, to the boss and back, up and down every flight on the way.
	/// </summary>
	[TestFixture]
	public class DungeonWalkThroughTests
	{
		private readonly List<Object> made = new List<Object>();

		[SetUp]
		public void SetUp()
		{
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			MotorCollisionWorlds.DisposeAll();
		}

		[TearDown]
		public void TearDown()
		{
			MotorCollisionWorlds.DisposeAll();
			foreach (Object thing in made)
			{
				if (thing != null)
				{
					Object.DestroyImmediate(thing);
				}
			}
			made.Clear();
		}

		private static DungeonSettings Drawn(int number)
		{
			var random = new DungeonRandom((ulong)number * 77 + 5);
			return new DungeonSettings
			{
				MainRooms = random.Range(4, 24), SideRooms = random.Range(0, 24), Floors = random.Range(1, 6), Direction = (DungeonDirection)random.Range(0, 2),
				LockedDoors = random.Range(0, 4), SecretRooms = random.Range(0, 8), Loops = random.Range(0, 8), Shortcuts = random.Range(0, 4), Holes = random.Range(0, 8),
				MiniBosses = random.Range(0, 4), Vistas = random.Range(0, 16), RoomScale = random.Range(0.7f, 1.5f),
			};
		}

		[Test]
		public void EveryLayout_CanBePlayedToTheBossAndBack()
		{
			for (int seed = 0; seed < 250; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(seed % 2 == 0 ? new DungeonSettings() : Drawn(seed), (ulong)seed);
				DungeonReport report = DungeonValidator.Check(plan);
				Assert.IsTrue(report.Ok, $"seed {seed}: {string.Join("; ", report.Errors)}");
			}
		}

		[Test]
		public void TheSameSeed_GivesTheSameDungeon()
		{
			DungeonPlan a = DungeonGenerator.Generate(new DungeonSettings(), 42), b = DungeonGenerator.Generate(new DungeonSettings(), 42);
			Assert.AreEqual(a.SizeX, b.SizeX);
			Assert.AreEqual(a.SizeZ, b.SizeZ);
			foreach (Cell c in a.AllCells())
			{
				Assert.AreEqual(a[c].Use, b[c].Use, c.ToString());
				for (int side = 0; side < 4; side++)
				{
					Assert.AreEqual(a[c][side], b[c][side], $"{c} side {side}");
				}
			}
		}

		[Test]
		public void AFullDungeon_HasEverythingAskedFor()
		{
			int stairs = 0, holes = 0, secrets = 0, locks = 0, views = 0, traps = 0;
			for (ulong seed = 1; seed <= 20; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), seed);
				Assert.GreaterOrEqual(DungeonValidator.Check(plan).FloorsUsed, 3, $"seed {seed}: floors");
				stairs += plan.Stairs.Count;
				holes += plan.Holes.Count;
				secrets += plan.Spaces.Count(s => s.Role == RoomRole.Secret);
				locks += plan.Doors.Count(d => d.Kind == EdgeKind.Locked);
				views += plan.Vistas.Count;
				traps += plan.Traps.Count;
			}
			Assert.GreaterOrEqual(stairs, 40, "stairs");
			Assert.GreaterOrEqual(holes, 20, "broken floors");
			Assert.GreaterOrEqual(secrets, 20, "secret rooms");
			Assert.GreaterOrEqual(locks, 40, "locked doors");
			Assert.GreaterOrEqual(views, 60, "views");
			Assert.GreaterOrEqual(traps, 20, "traps");
		}

		[Test]
		public void EveryTheme_FurnishedWithTheRealPieces_LeavesRoomForTheTallestBody()
		{
			int furniture = 0;
			foreach (DungeonTheme theme in DungeonThemes.Themes)
			{
				for (ulong seed = 1; seed <= 6; seed++)
				{
					DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), seed);
					DungeonMesh mesh = Built(plan, theme.Name);
					furniture += mesh.Props.Count;
					List<Cell> way = new DungeonWalk(plan).Visit(false, out _);
					Assert.IsNull(new DungeonFooting(mesh).Walk(plan, DungeonFooting.WithFlights(plan, way)), $"{theme.Name}, seed {seed}");
				}
			}
			Assert.Greater(furniture, 10 * 6 * 40, "the rooms are furnished");
		}

		/// <summary>A dungeon built from the real prefabs of a theme's kit, or of the kits its settings mix.</summary>
		private DungeonMesh Built(DungeonPlan plan, string theme)
		{
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			made.Add(design);
			design.Theme = theme;
			var notes = new List<string>();
			List<DungeonKit> kits = DungeonAssembler.Kits(design, plan, notes);
			DungeonBuild build = DungeonPlacer.Place(plan, DungeonKit.Snapshot(kits));
			Assert.IsEmpty(DungeonProof.Check(build), string.Join("\n", notes));
			return DungeonAssembler.Plain(build, kits);
		}

		/// <summary>The dungeon's solid parts as they go into a scene, doors left open or standing shut.</summary>
		private GameObject Stand(DungeonMesh mesh, bool shut)
		{
			var root = new GameObject("Dungeon under test");
			made.Add(root);
			foreach (DungeonCollision part in mesh.Collision)
			{
				if (part.Triangles.Count == 0)
				{
					continue;
				}
				var solid = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				made.Add(solid);
				solid.SetVertices(part.Positions);
				solid.SetTriangles(part.Triangles, 0);
				var host = new GameObject("Solid");
				host.transform.SetParent(root.transform, false);
				host.AddComponent<MeshCollider>().sharedMesh = solid;
			}
			foreach (DungeonBarrier barrier in mesh.Barriers)
			{
				var host = new GameObject("Edge");
				host.transform.SetParent(root.transform, false);
				host.transform.position = barrier.Centre;
				host.AddComponent<BoxCollider>().size = barrier.Size;
			}
			if (shut)
			{
				foreach (DungeonLeaf leaf in mesh.Leaves)
				{
					var host = new GameObject("Leaf");
					host.transform.SetParent(root.transform, false);
					host.transform.SetPositionAndRotation(leaf.Hinge + leaf.Across * (leaf.Width * 0.5f) + Vector3.up * (leaf.Height * 0.5f), Quaternion.LookRotation(leaf.Outward));
					host.AddComponent<BoxCollider>().size = new Vector3(leaf.Width, leaf.Height, Mathf.Max(0.12f, leaf.Thickness));
				}
			}
			Physics.SyncTransforms();
			return root;
		}

		/// <summary>Walks a body from floor to floor along a way of cells. Null when it gets there, else where it stopped.</summary>
		private static string Follow(DungeonBody body, DungeonPlan plan, IReadOnlyList<Cell> way, ref int climbs, ref int falls)
		{
			for (int i = 1; i < way.Count; i++)
			{
				Vector3 to = DungeonFooting.Standing(plan, way[i]);
				bool falling = plan[way[i]].Use == CellUse.Hole;
				climbs += plan[way[i]].Use == CellUse.Stair && plan[way[i - 1]].Use != CellUse.Stair ? 1 : 0;
				falls += falling ? 1 : 0;
				int left = 20 * 12;
				while (true)
				{
					Vector3 off = to - body.Feet;
					float up = Mathf.Abs(off.y);
					off.y = 0f;
					if (falling ? body.Feet.y < to.y - 2f : off.magnitude < 0.35f && up < 0.6f && body.Grounded)
					{
						break;
					}
					if (left-- == 0)
					{
						return $"stopped at {body.Feet:0.00}, {off.magnitude:0.00} m short of {way[i]} ({plan[way[i]].Use}) coming from {way[i - 1]}, height off by {up:0.00}";
					}
					body.Step(to);
				}
			}
			return null;
		}

		[Test]
		public void APlayer_WalksToEverySealToTheBossAndBackToTheStart([NUnit.Framework.Range(1, 6)] int seed, [Values(false, true)] bool tallest)
		{
			DungeonTheme theme = DungeonThemes.Themes[seed % DungeonThemes.Themes.Count];
			DungeonPlan plan = DungeonGenerator.Generate(seed <= 3 ? new DungeonSettings() : Drawn(seed), (ulong)seed);
			Stand(Built(plan, theme.Name), false);
			var walk = new DungeonWalk(plan);
			List<Cell> way = walk.Visit(false, out int bossAt);
			Assert.IsNotNull(way, "a way to the boss and back");
			Cell start = way[0];
			Assert.AreEqual(plan.StartSpace, plan[start].Space);
			Assert.AreEqual(plan.BossSpace, plan[way[bossAt]].Space, "the way goes to the boss");
			Assert.AreEqual(start, way[way.Count - 1], "and ends where it began");
			var body = new DungeonBody(plan.Stand(start) + Vector3.up * 0.05f, tallest ? 0.33f : 0.3f, tallest ? 2.14f : 1.6f);
			try
			{
				int climbs = 0, falls = 0;
				string stuck = Follow(body, plan, DungeonFooting.WithFlights(plan, way), ref climbs, ref falls);
				Assert.IsNull(stuck, $"seed {seed}, {theme.Name}");
				Assert.AreEqual(plan.StartSpace, plan[CellAt(body.Feet)].Space, "back in the first room");
				TestContext.WriteLine($"seed {seed}: {way.Count} cells, {climbs} flights walked, {body.Ticks / 20f:0} s of running");
				if (seed <= 3)
				{
					Assert.Greater(climbs, 0, "stairs were walked");
				}
			}
			finally
			{
				body.Remove();
			}
		}

		[Test]
		public void APlayer_WalksADungeonOfSeveralKits([Values(1, 3, 6)] int seed)
		{
			var settings = new DungeonSettings { Mix = new DungeonMix { Changes = 4 } };
			foreach (SpaceForm form in new[] { SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open })
			{
				settings.Mix.Kits.Add(new DungeonMixKit(KitRecipes.All.First(r => r.Form == form).Address, 0.4f, MixPlace.Anywhere, form));
			}
			DungeonPlan plan = DungeonGenerator.Generate(settings, (ulong)seed);
			Stand(Built(plan, null), false);
			List<Cell> way = new DungeonWalk(plan).Visit(false, out _);
			var body = new DungeonBody(plan.Stand(way[0]) + Vector3.up * 0.05f, 0.33f, 2.14f);
			int climbs = 0, falls = 0;
			string stuck = Follow(body, plan, DungeonFooting.WithFlights(plan, way), ref climbs, ref falls);
			body.Remove();
			Assert.IsNull(stuck, $"seed {seed}: {string.Join(", ", plan.Spaces.Select(s => s.Form).Distinct())}");
		}

		[Test]
		public void APlayer_WalksEveryFlightUpAndDown()
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { Floors = 5, MainRooms = 14 }, 9);
			DungeonTheme theme = DungeonThemes.Themes[0];
			Stand(Built(plan, theme.Name), false);
			Assert.Greater(plan.Stairs.Count, 3);
			foreach (DungeonStair flight in plan.Stairs)
			{
				var up = new List<Cell> { flight.Foot, flight.Run(0), flight.Run(1), flight.Head };
				var body = new DungeonBody(plan.Stand(flight.Foot) + Vector3.up * 0.05f, 0.33f, 2.14f);
				int climbs = 0, falls = 0;
				string stuck = Follow(body, plan, up, ref climbs, ref falls);
				Assert.IsNull(stuck, $"up flight {flight.Id}");
				up.Reverse();
				stuck = Follow(body, plan, up, ref climbs, ref falls);
				Assert.IsNull(stuck, $"down flight {flight.Id}");
				body.Remove();
			}
		}

		[Test]
		public void APlayer_FallsThroughEveryBrokenFloor_AndLandsInTheRoomBelow()
		{
			int fallen = 0;
			for (ulong seed = 1; seed <= 4; seed++)
			{
				DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { Holes = 5 }, seed);
				DungeonTheme theme = DungeonThemes.Themes[1];
				GameObject root = Stand(Built(plan, theme.Name), false);
				foreach (DungeonHole hole in plan.Holes)
				{
					var body = new DungeonBody(plan.Stand(hole.Top) + Vector3.up * 0.3f, 0.33f, 2.14f);
					for (int i = 0; i < 60; i++)
					{
						body.Step(body.Feet, false);
					}
					Assert.IsTrue(body.Grounded, $"seed {seed}: on the floor under {hole.Top}");
					Assert.AreEqual(plan.Stand(hole.Landing).y, body.Feet.y, 0.3f, $"seed {seed}: under {hole.Top}");
					body.Remove();
					fallen++;
				}
				Object.DestroyImmediate(root);
				MotorCollisionWorlds.DisposeAll();
			}
			Assert.Greater(fallen, 4);
		}

		[Test]
		public void AShutDoor_AndABrokenWall_StopAPlayer()
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings(), 1);
			DungeonTheme theme = DungeonThemes.Themes[1];
			DungeonMesh mesh = Built(plan, theme.Name);
			Stand(mesh, true);
			int tried = 0;
			foreach (DungeonLeaf leaf in mesh.Leaves)
			{
				Try(DungeonPlan.World(leaf.Door.From), DungeonPlan.World(leaf.Door.To), $"{leaf.Door.Kind} door");
			}
			foreach (DungeonVista view in plan.Vistas)
			{
				Cell c = view.Cells[view.Cells.Count / 2];
				Try(DungeonPlan.World(c), DungeonPlan.World(c.Step(view.Side)), "broken wall");
			}
			Assert.Greater(tried, 5);

			void Try(Vector3 from, Vector3 to, string what)
			{
				var body = new DungeonBody(from + Vector3.up * 0.05f, 0.3f, 1.6f);
				for (int i = 0; i < 80; i++)
				{
					body.Step(to);
				}
				Vector3 along = (to - from).normalized;
				Assert.Less(Vector3.Dot(body.Feet - from, along), DungeonPlan.CellSize * 0.5f + 0.3f, $"nobody walks through a {what} at {from}");
				Assert.Greater(body.Feet.y, from.y - 0.5f, $"nor falls out by a {what} at {from}");
				body.Remove();
				tried++;
			}
		}

		private static Cell CellAt(Vector3 at) => new Cell(Mathf.FloorToInt(at.x / DungeonPlan.CellSize), Mathf.FloorToInt((at.y + 0.5f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(at.z / DungeonPlan.CellSize));
	}
}
