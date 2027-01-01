using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Collision;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Dungeons;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;
using FishMMO.Shared.Modular;
using FishMMO.Shared.WorldDesign;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The dungeons that were baked into this project, opened as they were saved: walked by the game's own character from the
	/// start to the boss and back, with ground for the creatures and rock and land nobody can bump into. Nothing is saved.
	/// Without a baked dungeon there is nothing to test. <c>FISHMMO_DUNGEON_NAME</c> picks one.
	/// </summary>
	[TestFixture]
	public class DungeonBakedSceneTests
	{
		private static IEnumerable<string> Baked()
		{
			string only = Environment.GetEnvironmentVariable("FISHMMO_DUNGEON_NAME");
			foreach (DungeonDesign design in DungeonPlaces.Designs().OrderBy(d => d.SceneName, StringComparer.Ordinal))
			{
				if (!string.IsNullOrEmpty(design.ScenePath) && File.Exists(design.ScenePath) && (string.IsNullOrEmpty(only) || design.SceneName.StartsWith(only, StringComparison.Ordinal)))
				{
					yield return design.ScenePath;
				}
			}
		}

		[TearDown]
		public void TearDown()
		{
			MotorCollisionWorlds.DisposeAll();
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		}

		private static DungeonBuilding Open(string path, out Scene scene, out DungeonPlan plan)
		{
			scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
			MotorCollisionWorlds.DisposeAll();
			GameObject root = scene.GetRootGameObjects().First(o => o.name == DungeonAssembler.RootName);
			var building = root.GetComponent<DungeonBuilding>();
			Assert.IsNotNull(building.Layout, "it has its layout");
			building.Raise(true);
			plan = DungeonPlanCodec.Read(building.Layout.PlanBytes);
			// Every door stands open.
			foreach (Collider leaf in root.GetComponentsInChildren<Collider>(true).Where(SceneNavMeshBaker.IsDoorLeaf).ToList())
			{
				UnityEngine.Object.DestroyImmediate(leaf);
			}
			Physics.SyncTransforms();
			return building;
		}

		private static void Each(Action<string> check)
		{
			List<string> scenes = Baked().ToList();
			if (scenes.Count == 0)
			{
				Assert.Ignore("No dungeon is baked in this project.");
			}
			// All of them, however many are wrong.
			var wrong = new List<string>();
			foreach (string scene in scenes)
			{
				try
				{
					check(scene);
				}
				catch (AssertionException e)
				{
					wrong.Add(e.Message.Trim());
				}
			}
			Assert.IsEmpty(wrong, string.Join("\n", wrong));
		}

		[Test]
		public void OnAServer_ItsSceneStaysShut_UntilThereIsAFloorWherePlayersArrive() => Each(path =>
		{
			Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
			MotorCollisionWorlds.DisposeAll();
			var building = scene.GetRootGameObjects().First(o => o.name == DungeonAssembler.RootName).GetComponent<DungeonBuilding>();
			building.Lower();
			var raiser = new BakedDungeonRaiser();
			try
			{
				building.Unseen = true;
				building.RaiseForAll();
				Assert.IsTrue(building.Entire, $"{path}: all of it stands, not what is near one player");
				raiser.Open(scene);
				Assert.IsTrue(SceneOpeningHolds.IsHeld(scene), $"{path}: nobody is sent in yet");
				Assert.IsEmpty(ModularBuilding.Rising, "it is taken");
				var clock = System.Diagnostics.Stopwatch.StartNew();
				while (raiser.Count > 0 && clock.Elapsed.TotalSeconds < 120.0)
				{
					raiser.Advance(2.0);
				}
				Assert.AreEqual(0, raiser.Count, $"{path}: it is finished");
				Assert.IsFalse(SceneOpeningHolds.IsHeld(scene), $"{path}: it is open");
				Physics.SyncTransforms();
				CharacterRespawnPosition[] arrivals = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<CharacterRespawnPosition>(true)).ToArray();
				Assert.IsNotEmpty(arrivals, $"{path}: places to arrive at");
				foreach (CharacterRespawnPosition arrival in arrivals)
				{
					Assert.IsTrue(scene.GetPhysicsScene().Raycast(arrival.transform.position + Vector3.up, Vector3.down, 2.5f, 1 << building.SolidLayer, QueryTriggerInteraction.Ignore),
						$"{path}: a floor under {arrival.name} at {arrival.transform.position}");
				}
			}
			finally
			{
				raiser.Clear();
				building.Lower();
				building.Unseen = false;
				building.Entire = building.Slowly = false;
			}
		});

		[Test]
		public void APlayer_WalksToTheBossAndBack_AndOutThroughTheWayOut() => Each(path =>
		{
			DungeonBuilding building = Open(path, out Scene scene, out DungeonPlan plan);
			Transform root = building.transform;
			float scale = root.localScale.x;
			List<Cell> visit = new DungeonWalk(plan).Visit(false, out _);
			Assert.IsNotNull(visit, $"{path}: a way to the boss and back");
			List<Cell> way = DungeonFooting.WithFlights(plan, visit);
			var body = new DungeonBody(root.TransformPoint(plan.Stand(way[0])) + Vector3.up * 0.3f, 0.33f, 2.14f);
			try
			{
				for (int i = 1; i < way.Count; i++)
				{
					string stuck = Go(body, root.TransformPoint(DungeonFooting.Standing(plan, way[i])), scale, 0.35f);
					Assert.IsNull(stuck, $"{path}: from {way[i - 1]} to {way[i]} ({plan[way[i]].Use}), {i} of {way.Count}: {stuck}");
				}
				TestContext.WriteLine($"{Path.GetFileNameWithoutExtension(path)}: {way.Count} cells to the boss and back, {body.Ticks / 20f:0} s of running");

				// Out: up to the way out until it takes hold, and never past it.
				SceneTeleporter leave = root.GetComponentsInChildren<SceneTeleporter>(true).First(t => t.name == DungeonAssembler.WayOutName);
				var trigger = leave.GetComponent<BoxCollider>();
				Vector3 goal = trigger.transform.TransformPoint(trigger.center);
				DungeonGate? gate = DungeonGate.Of(plan);
				if (gate != null)
				{
					// First in front of its arch, then straight through.
					Assert.IsNull(Go(body, root.TransformPoint(plan.Stand(gate.Value.Cell)), scale, 0.5f), $"{path}: to the way out");
				}
				else
				{
					// It may be on a gallery: round by the stairs, as a player goes.
					Vector3 local = root.InverseTransformPoint(leave.transform.position) + leave.transform.localRotation * Vector3.forward;
					Cell at = new DungeonWalk(plan).Reach(way[0], default).Where(c => plan[c].Space == plan.StartSpace).OrderBy(c => (plan.Stand(c) - local).sqrMagnitude).First();
					List<Cell> there = DungeonFooting.WithFlights(plan, new DungeonWalk(plan).Way(way[0], at, default));
					for (int i = 1; i < there.Count; i++)
					{
						Assert.IsNull(Go(body, root.TransformPoint(DungeonFooting.Standing(plan, there[i])), scale, 0.5f), $"{path}: to the way out by {there[i]}");
					}
				}
				bool taken = false;
				for (int tick = 0; tick < 20 * 30 && !taken; tick++)
				{
					body.Step(goal);
					taken = (trigger.ClosestPoint(body.Feet + Vector3.up) - (body.Feet + Vector3.up)).magnitude < 0.33f;
				}
				Assert.IsTrue(taken, $"{path}: the way out at {goal} is out of reach; stopped at {body.Feet}");
				if (gate != null)
				{
					Vector3 beyond = goal + Quaternion.Euler(0f, 90f * gate.Value.Side, 0f) * Vector3.forward * 60f;
					for (int tick = 0; tick < 20 * 10; tick++)
					{
						body.Step(beyond);
					}
					Vector3 at = root.InverseTransformPoint(body.Feet);
					Assert.Less(gate.Value.Local(at.x, at.z).x, DungeonPlan.CellSize + 0.1f, $"{path}: nobody walks out into the land");
				}
			}
			finally
			{
				body.Remove();
			}
		});

		private static string Go(DungeonBody body, Vector3 to, float scale, float near)
		{
			for (int left = Mathf.CeilToInt(20 * 12 * scale); left > 0; left--)
			{
				Vector3 off = to - body.Feet;
				float up = Mathf.Abs(off.y);
				off.y = 0f;
				if (off.magnitude < near && up < 0.6f * scale && body.Grounded)
				{
					return null;
				}
				body.Step(to);
			}
			return $"stopped at {body.Feet:0.00} on the way to {to:0.00}";
		}

		[Test]
		public void EveryCreature_StandsOnGround_ItCanWalkFrom() => Each(path =>
		{
			DungeonBuilding building = Open(path, out Scene scene, out DungeonPlan plan);
			NavMeshSurface surface = scene.GetRootGameObjects().Select(o => o.GetComponent<NavMeshSurface>()).First(s => s != null);
			Assert.IsNotNull(surface.navMeshData, $"{path}: its ground was baked");
			NavMeshDataInstance added = NavMesh.AddNavMeshData(surface.navMeshData);
			try
			{
				float reach = 2f * building.transform.localScale.x;
				Vector3 start = building.transform.TransformPoint(plan.Stand(new DungeonWalk(plan).StandIn(plan.Spaces[plan.StartSpace])));
				Assert.IsTrue(NavMesh.SamplePosition(start, out NavMeshHit from, reach, NavMesh.AllAreas), $"{path}: there is ground in the start room");
				ObjectSpawner[] spawners = building.GetComponentsInChildren<ObjectSpawner>(true);
				Assert.IsNotEmpty(spawners);
				var way = new NavMeshPath();
				var walk = new DungeonWalk(plan);
				Cell first = walk.StandIn(plan.Spaces[plan.StartSpace]);
				Dictionary<Cell, Cell> came = Tree(walk, first, false), leapt = Tree(walk, first, true);
				var lost = new List<string>();
				foreach (ObjectSpawner spawner in spawners)
				{
					if (!NavMesh.SamplePosition(spawner.transform.position, out NavMeshHit at, reach, NavMesh.AllAreas))
					{
						lost.Add($"no ground under {spawner.name}");
					}
					else if (!NavMesh.CalculatePath(from.position, at.position, NavMesh.AllAreas, way) || way.status != NavMeshPathStatus.PathComplete)
					{
						// One search only looks at so much ground, and a great dungeon has more: then a stretch at a time, as a creature that hunts someone goes.
						string cut = Stretches(building.transform, plan, walk, came, at.position, reach);
						if (cut != null && spawner.name.StartsWith("Treasure ", System.StringComparison.Ordinal))
						{
							// Some chests stand where only who leaps gets to; a creature never does.
							cut = Stretches(building.transform, plan, walk, leapt, at.position, reach);
						}
						if (cut != null)
						{
							lost.Add($"no way from the start to {spawner.name}: {cut}");
						}
					}
				}
				Assert.IsEmpty(lost, $"{path}: {string.Join("; ", lost)}");
			}
			finally
			{
				added.Remove();
			}
		});

		/// <summary>With every door open, dropping down nothing: on foot, or leaping as well.</summary>
		private static DungeonWalk.Means Afoot(bool leaps) => new DungeonWalk.Means { Keys = -1, Secrets = true, OneWaysOpen = true, Leaps = leaps };

		/// <summary>From which cell one comes to each cell on the shortest way from the start.</summary>
		private static Dictionary<Cell, Cell> Tree(DungeonWalk walk, Cell from, bool leaps)
		{
			DungeonWalk.Means means = Afoot(leaps);
			var came = new Dictionary<Cell, Cell> { [from] = from };
			var queue = new Queue<Cell>();
			var next = new List<Cell>();
			queue.Enqueue(from);
			while (queue.Count > 0)
			{
				Cell c = queue.Dequeue();
				walk.Next(c, means, next);
				foreach (Cell n in next)
				{
					if (came.TryAdd(n, c))
					{
						queue.Enqueue(n);
					}
				}
			}
			return came;
		}

		/// <summary>Follows the plan's way to a place over the baked ground, a few cells at a time; null when it holds all along, else where it does not. Over a leap there is no ground: both its ends must have some.</summary>
		private static string Stretches(Transform root, DungeonPlan plan, DungeonWalk walk, Dictionary<Cell, Cell> came, Vector3 to, float reach)
		{
			const int Stretch = 6;
			Vector3 local = root.InverseTransformPoint(to);
			Cell goal = came.Keys.OrderBy(c => (plan.Stand(c) - local).sqrMagnitude).First();
			if ((plan.Stand(goal) - local).magnitude > DungeonPlan.CellSize)
			{
				return "the plan has no way there";
			}
			var cells = new List<Cell> { goal };
			while (came[goal] != goal)
			{
				cells.Add(goal = came[goal]);
			}
			cells.Reverse();
			var way = new NavMeshPath();
			Vector3? last = null;
			Cell before = cells[0];
			var next = new List<Cell>();
			bool Leapt(int i)
			{
				if (i < 1 || i >= cells.Count)
				{
					return false;
				}
				walk.Next(cells[i - 1], Afoot(false), next);
				return !next.Contains(cells[i]);
			}
			for (int i = 0; i < cells.Count; i++)
			{
				bool landed = Leapt(i), end = landed || Leapt(i + 1);
				if (i % Stretch != 0 && i != cells.Count - 1 && !end)
				{
					continue;
				}
				if (!NavMesh.SamplePosition(root.TransformPoint(plan.Stand(cells[i])), out NavMeshHit hit, reach, NavMesh.AllAreas))
				{
					if (end)
					{
						return $"no ground to leap from or to at {cells[i]} in {plan.Spaces[plan[cells[i]].Space].Label}";
					}
					continue;
				}
				if (landed)
				{
					last = null;
				}
				if (last != null && (!NavMesh.CalculatePath(last.Value, hit.position, NavMesh.AllAreas, way) || way.status != NavMeshPathStatus.PathComplete))
				{
					return $"cut between {before} and {cells[i]} in {plan.Spaces[plan[cells[i]].Space].Label}, cell {i} of {cells.Count}";
				}
				last = hit.position;
				before = cells[i];
			}
			return null;
		}

		[Test]
		public void TheLandAndTheRockOutside_AreOnlySeen() => Each(path =>
		{
			Open(path, out Scene scene, out DungeonPlan plan);
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == DungeonOutside.RootName || root.name == DungeonWayIn.FaceRootName || root.GetComponentInChildren<Terrain>(true) != null)
				{
					Assert.IsNotNull(root.GetComponent<ClientOnlyObject>(), $"{path}: '{root.name}' is left out on a server");
					Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), $"{path}: '{root.name}' stops nobody");
				}
			}
			bool seen = plan.Vistas.Count > 0 || DungeonGate.Of(plan) != null || DungeonOutside.HasOpenGround(plan);
			GameObject outside = scene.GetRootGameObjects().FirstOrDefault(o => o.name == DungeonOutside.RootName);
			Assert.AreEqual(seen, outside != null, $"{path}: there is rock outside where one can look out");
			foreach (MeshFilter filter in outside != null ? outside.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0])
			{
				Assert.IsTrue(UnityEditor.AssetDatabase.Contains(filter.sharedMesh), $"{path}: {filter.name} was made at the bake and is saved");
			}
		});
	}
}
