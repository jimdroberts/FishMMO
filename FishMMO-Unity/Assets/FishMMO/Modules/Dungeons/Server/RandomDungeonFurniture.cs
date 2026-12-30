using System.Collections.Generic;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Integrations.Unity.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// Puts the working parts into a random dungeon on the server: doors and what opens them, the ways out, the traps. All of
	/// it goes with the scene.
	/// </summary>
	public static class RandomDungeonFurniture
	{
		/// <summary>How far over its altar a seal floats, for each time its own size, as in an authored dungeon.</summary>
		public const float SealHeight = 0.38f;
		public const string WayOutName = "Way Out", WayOutBeyondName = "Way Out Beyond";

		/// <summary>Spawns the doors, seals and levers and stands up the rest.</summary>
		/// <param name="problems">What could not be put up: a dungeon with one of these might not be finished by its players, and is not opened.</param>
		/// <returns>How many networked objects were spawned.</returns>
		public static int Put(RandomDungeonHost host, List<string> problems)
		{
			int spawned = 0;
			IEnumerator<int> steps = Steps(host, problems);
			while (steps.MoveNext())
			{
				spawned = steps.Current;
			}
			return spawned;
		}

		/// <summary>The same one thing a step, for a server that is being played on. Each step gives how many networked objects there are by then.</summary>
		public static IEnumerator<int> Steps(RandomDungeonHost host, List<string> problems)
		{
			RandomDungeon dungeon = host.Dungeon;
			RandomDungeonFixtures fixtures = host.Design.Fixtures;
			Scene scene = host.gameObject.scene;
			int spawned = 0;
			if (fixtures == null)
			{
				problems.Add("The design has no fixtures.");
				yield break;
			}
			List<DungeonDoor> planned = dungeon.Plan.Doors;
			var doors = new RandomDungeonDoor[planned.Count];
			foreach (DungeonLeaf leaf in dungeon.Build.Leaves)
			{
				int index = planned.IndexOf(leaf.Door);
				GameObject made = Rent(fixtures.Door(leaf.Door.Kind, leaf.Door.Lock), host.World(leaf.Hinge), leaf.Outward, host);
				RandomDungeonDoor door = made != null ? made.GetComponent<RandomDungeonDoor>() : null;
				if (door == null)
				{
					problems.Add($"Door {index + 1} ({leaf.Door.Kind}) has no prefab.");
					continue;
				}
				// One used before may have been left open.
				door.SnapTo(false);
				if (Spawn(made, scene, problems))
				{
					doors[index] = door;
					spawned++;
				}
				yield return spawned;
			}
			var plain = new GameObject("Dungeon Fixtures");
			plain.SetActive(false);
			SceneManager.MoveGameObjectToScene(plain, scene);
			// What hangs under it is given in the plan's metres.
			plain.transform.position = host.Origin;
			plain.transform.localScale = Vector3.one * host.Scale;
			float handy = RandomDungeonPart.Handy(host.Scale);
			foreach (DungeonMark mark in dungeon.Build.Marks)
			{
				switch (mark.Kind)
				{
					case DungeonMarkKind.Key:
						int locked = planned.FindIndex(d => d.Kind == EdgeKind.Locked && d.Lock == mark.Index);
						spawned += Lock(fixtures.Seal(mark.Index), mark, host.World(mark.Position) + Vector3.up * (SealHeight * handy), locked, doors, host, problems);
						break;
					case DungeonMarkKind.Lever:
						// No higher on its wall than a person reaches, however high the wall.
						float floor = Mathf.Floor((mark.Position.y + 0.1f) / DungeonPlan.StoreyHeight) * DungeonPlan.StoreyHeight;
						Vector3 at = host.World(new Vector3(mark.Position.x, floor, mark.Position.z)) + Vector3.up * ((mark.Position.y - floor) * handy);
						spawned += Lock(fixtures.Lever, mark, at, mark.Index, doors, host, problems);
						break;
					case DungeonMarkKind.WayOut:
						WayOut(plain.transform, mark);
						break;
					default:
						continue;
				}
				yield return spawned;
			}
			for (int i = 0; i < dungeon.Plan.Traps.Count; i++)
			{
				Trap(plain.transform, fixtures, dungeon.Plan, dungeon.Plan.Traps[i], problems);
				yield return spawned;
			}
			plain.SetActive(true);
			yield return spawned;
		}

		private static int Lock(GameObject prefab, in DungeonMark mark, Vector3 at, int door, RandomDungeonDoor[] doors, RandomDungeonHost host, List<string> problems)
		{
			if (door < 0 || door >= doors.Length || doors[door] == null)
			{
				problems.Add($"{mark.Kind} {mark.Index} opens no door.");
				return 0;
			}
			GameObject made = Rent(prefab, at, mark.Facing, host);
			if (made == null || !made.TryGetComponent(out RandomDungeonLock opens))
			{
				problems.Add($"{mark.Kind} {mark.Index} has no prefab.");
				return 0;
			}
			opens.SnapTo(false);
			opens.Door = doors[door];
			return Spawn(made, host.gameObject.scene, problems) ? 1 : 0;
		}

		private static GameObject Rent(GameObject prefab, Vector3 at, Vector3 facing, RandomDungeonHost host)
		{
			if (prefab == null || !prefab.TryGetComponent(out NetworkSystemObject networkObject))
			{
				return null;
			}
			NetworkSystemObject made = PersistentPool.GetPooledInstantiated(networkObject, at, Turn(facing), host.gameObject.scene);
			if (made == null)
			{
				return null;
			}
			if (made.TryGetComponent(out RandomDungeonPart part))
			{
				part.Fit(host.Scale);
			}
			return made.gameObject;
		}

		private static bool Spawn(GameObject made, Scene scene, List<string> problems)
		{
			var networkObject = made.GetComponent<NetworkSystemObject>();
			if (PersistentPool.Spawn(networkObject, null, scene))
			{
				return true;
			}
			problems.Add($"{made.name} did not spawn.");
			PersistentPool.StorePooledInstantiated(networkObject);
			return false;
		}

		private static Quaternion Turn(Vector3 facing)
		{
			facing.y = 0f;
			return Quaternion.LookRotation(facing.sqrMagnitude > 1e-4f ? facing : Vector3.back, Vector3.up);
		}

		/// <summary>
		/// A way out. No scene details know it, because its scene was read empty: such a one, in an instance, leads back to where
		/// the character came in from (CharacterSystem). A dungeon with several entrances has the right way out for each.
		/// </summary>
		private static void WayOut(Transform parent, in DungeonMark mark)
		{
			var way = new GameObject(mark.Index == 0 ? WayOutName : WayOutBeyondName);
			way.transform.SetParent(parent, false);
			way.transform.localPosition = mark.Position;
			way.transform.localRotation = Turn(mark.Facing);
			BoxCollider box = way.AddComponent<BoxCollider>();
			box.isTrigger = true;
			box.center = new Vector3(0f, 1.2f, 0f);
			box.size = new Vector3(1.3f, 2.4f, 0.7f);
			way.AddComponent<SceneTeleporter>();
		}

		private static void Trap(Transform parent, RandomDungeonFixtures fixtures, DungeonPlan plan, DungeonTrap trap, List<string> problems)
		{
			GameObject prefab = fixtures.Trap(trap.Kind);
			if (prefab == null)
			{
				problems.Add($"No {trap.Kind} trap.");
				return;
			}
			Bounds zone = DungeonTraps.Zone(trap, plan.Stand(trap.Cell));
			GameObject made = Object.Instantiate(prefab, parent, false);
			made.transform.localPosition = zone.center;
			if (made.TryGetComponent(out BoxCollider box))
			{
				box.size = zone.size;
			}
			if (made.TryGetComponent(out PredictedContactSensor sensor))
			{
				// The region looks for its players itself on a server; a sensor here would never find its scene's physics.
				sensor.enabled = false;
			}
		}
	}
}
