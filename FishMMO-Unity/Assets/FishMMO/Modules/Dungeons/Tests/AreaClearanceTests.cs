using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.Shared.Dungeons.Tests
{
	/// <summary>
	/// That nothing standing in a great area or a linking hall shuts off a part of its floors: every floor is looked at in
	/// points, those inside something solid are closed, and what is left has to hang together as the bare floors did.
	/// </summary>
	public class AreaClearanceTests
	{
		/// <summary>Points along a cell's side, and how many of a floor's have to be free for it to count as one to stand on.</summary>
		private const int Fine = 8, Enough = 6;
		private const float Between = DungeonPlan.CellSize / Fine, Waist = 0.9f;
		/// <summary>Under a landmark, between the roots of a giant tree, a few floors may be closed in.</summary>
		private const int Allowed = 6;

		private static IEnumerable<int> Kinds() => Enumerable.Range(1, 10);

		/// <summary>What stands in the corners of the walks keeps clear of what stands there already: no boulder lies on a bowl of fire.</summary>
		[Test]
		public void WhatStandsInACorner_StandsThereAlone([Values(6, 12, 85, 92)] int design)
		{
			string[] corners = { nameof(WorkKind.Boulders), nameof(WorkKind.Bowls), nameof(WorkKind.Slabs), nameof(WorkKind.Weapons), nameof(WorkKind.Statues), nameof(WorkKind.Candles) };
			var settings = new DungeonSettings { MainRooms = 5, SideRooms = 1, Floors = 5, Areas = 1, AreaKinds = new System.Collections.Generic.List<int> { design }, RoomScale = 0.7f };
			AreaWorks works = AreaWorks.Of(AreaSurface.Furnished(DungeonGenerator.Generate(settings, 7ul))[0]);
			var standing = new System.Collections.Generic.List<(string Name, Vector3 At)>();
			for (int i = 0; i < works.Count; i++)
			{
				if (System.Array.IndexOf(corners, works.NameOf(i)) >= 0)
				{
					standing.Add((works.NameOf(i), works.PlaceOf(i)));
				}
			}
			Assert.Greater(standing.Count, 20);
			for (int i = 0; i < standing.Count; i++)
			{
				for (int k = 0; k < i; k++)
				{
					Assert.Greater((standing[i].At - standing[k].At).magnitude, 1.5f, $"{standing[i].Name} and {standing[k].Name} at {standing[i].At}");
				}
			}
		}

		[Test, Timeout(600000)]
		public void NoLinkingHall_IsCutInTwoByWhatStandsInIt()
		{
			Look(Kinds().SelectMany(kind => Enumerable.Range(1, 3).Select(seed => ($"{(LinkKind)kind}", kind, seed))), (kind, seed) => DungeonGenerator.Generate(
				new DungeonSettings { MainRooms = 9, SideRooms = 4, Floors = 5, Passages = 1f, Links = 1f, LinkKinds = new List<int> { kind } }, (ulong)seed), (space, kind) => LinkChambers.KindOf(space.Preset) != 0, 0);
		}

		[Test, Timeout(1200000)]
		public void NoGreatArea_IsCutInTwoByWhatStandsInIt()
		{
			Look(AreaDesigns.All.Select(design => (design.Name, design.Number, 1)), (number, seed) => DungeonGenerator.Generate(
				new DungeonSettings { MainRooms = 7, SideRooms = 3, Floors = 4, Areas = 1, AreaKinds = new List<int> { number } }, (ulong)seed), (space, number) => AreaDesign.OfPreset(space.Preset)?.Number == number, Allowed);
		}

		private static void Look(IEnumerable<(string Name, int Kind, int Seed)> all, System.Func<int, int, DungeonPlan> plans, System.Func<DungeonSpace, int, bool> meant, int allowed)
		{
			var problems = new ConcurrentBag<string>();
			int halls = 0;
			Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, job =>
			{
				DungeonPlan plan = plans(job.Kind, job.Seed);
				var walk = new DungeonWalk(plan);
				foreach (AreaSurface area in AreaSurface.Furnished(plan))
				{
					if (!meant(area.Space, job.Kind))
					{
						continue;
					}
					System.Threading.Interlocked.Increment(ref halls);
					List<Cell> cut = CutOff(plan, walk, area);
					if (cut.Count > allowed)
					{
						problems.Add($"{job.Name}, seed {job.Seed}: {cut.Count} floors cannot be come to, the first {cut[0]}");
					}
				}
			});
			Assert.Greater(halls, 0);
			TestContext.WriteLine($"{halls} halls");
			CollectionAssert.IsEmpty(problems);
		}

		private static List<Cell> CutOff(DungeonPlan plan, DungeonWalk walk, AreaSurface area)
		{
			List<Cell> floors = area.Space.Floors.Where(c => !walk.IsBlocked(c)).ToList();
			var index = new Dictionary<Cell, int>();
			for (int i = 0; i < floors.Count; i++)
			{
				index[floors[i]] = i;
			}
			bool[] shut = Shut(plan, area, floors);
			int[] bare = Parts(plan, floors, index, null), left = Parts(plan, floors, index, shut);
			// Of every part of the bare floors, the largest that is still one.
			var most = new Dictionary<int, int>();
			foreach (IGrouping<int, int> part in Enumerable.Range(0, left.Length).Where(p => left[p] != 0).GroupBy(p => bare[p]))
			{
				most[part.Key] = part.GroupBy(p => left[p]).OrderByDescending(g => g.Count()).First().Key;
			}
			var cut = new List<Cell>();
			for (int f = 0; f < floors.Count; f++)
			{
				int[] free = Enumerable.Range(f * Fine * Fine, Fine * Fine).Where(p => left[p] != 0).ToArray();
				if (free.Length >= Enough && !free.Any(p => left[p] == most[bare[p]]))
				{
					cut.Add(floors[f]);
				}
			}
			return cut;
		}

		/// <summary>Which points of the floors lie in something a body cannot pass.</summary>
		private static bool[] Shut(DungeonPlan plan, AreaSurface area, List<Cell> floors)
		{
			var shut = new bool[floors.Count * Fine * Fine];
			ILookup<(int, int), int> columns = Enumerable.Range(0, floors.Count).ToLookup(i => (floors[i].X, floors[i].Z));
			AreaWorks works = AreaWorks.Of(area);
			var rock = new AreaRock(plan, area.Space.Id, Enumerable.Range(0, 8).Select(_ => SculptLook.Of(SculptStyle.Rock)).ToArray());
			for (int i = 0; i < works.Count; i++)
			{
				if (!works.Stops(i))
				{
					continue;
				}
				var mesh = new WorkMesh(true);
				works.Solid(i, rock, mesh);
				if (mesh.SolidPositions.Count == 0)
				{
					continue;
				}
				Vector3 low = mesh.SolidPositions.Aggregate(Vector3.Min), high = mesh.SolidPositions.Aggregate(Vector3.Max);
				for (int cx = Mathf.FloorToInt(low.x / DungeonPlan.CellSize); cx <= Mathf.FloorToInt(high.x / DungeonPlan.CellSize); cx++)
				{
					for (int cz = Mathf.FloorToInt(low.z / DungeonPlan.CellSize); cz <= Mathf.FloorToInt(high.z / DungeonPlan.CellSize); cz++)
					{
						foreach (int f in columns[(cx, cz)])
						{
							float y = plan.Stand(floors[f]).y + Waist;
							for (int k = 0; k < Fine * Fine && y > low.y && y < high.y; k++)
							{
								var at = new Vector3((cx * Fine + k % Fine + 0.5f) * Between, y, (cz * Fine + k / Fine + 0.5f) * Between);
								shut[f * Fine * Fine + k] |= at.x > low.x && at.x < high.x && at.z > low.z && at.z < high.z && Inside(mesh, at);
							}
						}
					}
				}
			}
			return shut;
		}

		/// <summary>Numbers the points by which of them one can walk between; 0 is none.</summary>
		private static int[] Parts(DungeonPlan plan, List<Cell> floors, Dictionary<Cell, int> index, bool[] shut)
		{
			var part = new int[floors.Count * Fine * Fine];
			var next = new Stack<int>();
			int count = 0;
			for (int from = 0; from < part.Length; from++)
			{
				if (part[from] != 0 || shut != null && shut[from])
				{
					continue;
				}
				part[from] = ++count;
				next.Push(from);
				while (next.Count > 0)
				{
					int at = next.Pop(), f = at / (Fine * Fine), x = at % Fine, z = at / Fine % Fine;
					for (int side = 0; side < 4; side++)
					{
						int nx = x + Sides.X[side], nz = z + Sides.Z[side], on = f;
						if (nx < 0 || nz < 0 || nx >= Fine || nz >= Fine)
						{
							EdgeKind way = plan.Way(floors[f], side);
							if (way != EdgeKind.Open && !AreaSites.Way(way) || !plan.Over(floors[f], side, out Cell to) || !index.TryGetValue(to, out on))
							{
								continue;
							}
							nx = (nx + Fine) % Fine;
							nz = (nz + Fine) % Fine;
						}
						int there = (on * Fine + nz) * Fine + nx;
						if (part[there] == 0 && (shut == null || !shut[there]))
						{
							part[there] = count;
							next.Push(there);
						}
					}
				}
			}
			return part;
		}

		/// <summary>Faces are counted by the way they look: solids that lie in each other are still solid.</summary>
		private static bool Inside(WorkMesh mesh, Vector3 at)
		{
			var way = new Vector3(0.0123f, 1f, 0.0077f);
			int depth = 0;
			for (int i = 0; i < mesh.SolidTriangles.Count; i += 3)
			{
				Vector3 a = mesh.SolidPositions[mesh.SolidTriangles[i]], one = mesh.SolidPositions[mesh.SolidTriangles[i + 1]] - a, two = mesh.SolidPositions[mesh.SolidTriangles[i + 2]] - a;
				Vector3 across = Vector3.Cross(way, two);
				float facing = Vector3.Dot(one, across);
				if (Mathf.Abs(facing) < 1e-9f)
				{
					continue;
				}
				Vector3 s = at - a, q = Vector3.Cross(s, one);
				float u = Vector3.Dot(s, across) / facing, v = Vector3.Dot(way, q) / facing;
				if (u >= 0f && v >= 0f && u + v <= 1f && Vector3.Dot(two, q) / facing > 0f)
				{
					depth += facing > 0f ? 1 : -1;
				}
			}
			return depth != 0;
		}
	}
}
