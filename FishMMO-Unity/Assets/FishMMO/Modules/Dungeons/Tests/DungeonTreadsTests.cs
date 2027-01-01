using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Flights are solid as slopes and drawn as steps. Feet are put on the step that <see cref="DungeonTreads"/> says is there:
	/// it has to be the one that is drawn.
	/// </summary>
	public class DungeonTreadsTests
	{
		private const int Solid = 30, Seen = 31;

		[Test]
		public void FeetAreGivenTheStepThatIsDrawn()
		{
			var made = new List<Object>();
			var off = new List<float>();
			int none = 0;
			try
			{
				for (int i = 0; i < 3; i++)
				{
					var settings = new DungeonSettings { MainRooms = 7, SideRooms = 5 };
					settings.Mix.Kits.Add(new DungeonMixKit("A", 1f, MixPlace.Anywhere, SpaceForm.Built));
					DungeonPlan plan = DungeonGenerator.Generate(settings, (ulong)(i + 41));
					var set = new KitPieceSet(new[] { DungeonShapesTests.Kit(SpaceForm.Built) });
					DungeonMesh whole = DungeonJoin.Of(DungeonPlacer.Place(plan, set), p => set.Variants(p.Kit, (DungeonRole)p.Slot) > p.Variant ? DungeonShapesTests.Kit(SpaceForm.Built).Of((DungeonRole)p.Slot)[p.Variant] : null);
					GameObject stand = Stand(whole, made);
					Physics.SyncTransforms();
					foreach (Cell c in plan.AllCells())
					{
						CellUse use = plan[c].Use;
						if (use != CellUse.Stair && use != CellUse.Step)
						{
							continue;
						}
						for (int x = -7; x <= 7; x++)
						{
							for (int z = -7; z <= 7; z++)
							{
								Vector3 from = DungeonPlan.World(c) + new Vector3(x * 0.27f + 0.013f, 4.4f, z * 0.27f + 0.017f);
								if (!Physics.Raycast(from, Vector3.down, out RaycastHit slope, 7f, 1 << Solid) || slope.normal.y < 0.68f || slope.normal.y > 0.985f
									|| !Physics.Raycast(slope.point + Vector3.up * 0.6f, Vector3.down, out RaycastHit step, 1.6f, 1 << Seen) || step.normal.y < 0.9f)
								{
									continue;
								}
								if (!DungeonTreads.TryAt(plan, slope.point, slope.normal, 1f, out float tread, out float nose))
								{
									none++;
									continue;
								}
								off.Add(Mathf.Abs(tread - step.point.y));
								Assert.GreaterOrEqual(nose, tread - 0.02f, "A foot swung over the steps' edges would go through one.");
							}
						}
					}
					Object.DestroyImmediate(stand);
				}
			}
			finally
			{
				foreach (Object one in made.Where(o => o != null))
				{
					Object.DestroyImmediate(one);
				}
			}
			Assert.Greater(off.Count, 1000, "There were hardly any flights to look at.");
			Assert.Less(none, off.Count / 50, $"{none} of {off.Count + none} places on flights have no step.");
			off.Sort();
			// At the very edge of a step the one before it may be meant.
			Assert.Less(off[(int)(off.Count * 0.9f)], 0.04f, $"Median {off[off.Count / 2]:0.000} m, worst {off[off.Count - 1]:0.000} m.");
		}

		[Test]
		public void LevelGroundAndWalls_HaveNoSteps()
		{
			DungeonPlan plan = DungeonGenerator.Generate(new DungeonSettings { MainRooms = 7, SideRooms = 5 }, 41);
			Cell stair = plan.AllCells().First(c => plan[c].Use == CellUse.Stair), floor = plan.AllCells().First(c => plan[c].Use == CellUse.Floor);
			Vector3 slope = new Vector3(0f, 0.8f, 0.6f), on = DungeonPlan.World(stair) + Vector3.up;
			Assert.IsTrue(DungeonTreads.TryAt(plan, on, slope, 1f, out _, out _));
			Assert.IsFalse(DungeonTreads.TryAt(plan, on, Vector3.up, 1f, out _, out _), "level ground");
			Assert.IsFalse(DungeonTreads.TryAt(plan, on, Vector3.right, 1f, out _, out _), "a wall");
			Assert.IsFalse(DungeonTreads.TryAt(plan, DungeonPlan.World(floor) + Vector3.up * 0.1f, slope, 1f, out _, out _), "a heap on the floor");
			Assert.IsFalse(DungeonTreads.TryAt(null, on, slope, 1f, out float same, out _), "outside of dungeons");
			Assert.AreEqual(on.y, same);
		}

		private static GameObject Stand(DungeonMesh whole, List<Object> made)
		{
			var stand = new GameObject("Flights");
			made.Add(stand);
			foreach (DungeonCollision part in whole.Collision)
			{
				Add(stand, Solid, part.Positions, part.Triangles, made);
			}
			foreach (DungeonMeshPart part in whole.Parts)
			{
				Add(stand, Seen, part.Positions, part.Triangles, made);
			}
			return stand;
		}

		private static void Add(GameObject stand, int layer, List<Vector3> vertices, List<int> triangles, List<Object> made)
		{
			if (triangles.Count == 0)
			{
				return;
			}
			var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0);
			made.Add(mesh);
			var child = new GameObject("Part") { layer = layer };
			child.transform.SetParent(stand.transform, false);
			child.AddComponent<MeshCollider>().sharedMesh = mesh;
		}
	}
}
