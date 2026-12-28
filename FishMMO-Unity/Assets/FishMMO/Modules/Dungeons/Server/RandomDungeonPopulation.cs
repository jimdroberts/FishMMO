using System.Collections.Generic;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Shared.Dungeons;

namespace FishMMO.Server.Implementation.World.SceneServer.Dungeons
{
	/// <summary>
	/// Who and what lives in a random dungeon: the spawners an authored dungeon's scene would have had baked, written from the
	/// marks of the plan. The spawner host runs them like any other scene's.
	/// </summary>
	public static class RandomDungeonPopulation
	{
		/// <summary>What is killed or opened once stays so for the run.</summary>
		public const float OnceARunSeconds = 7200f;
		/// <summary>The most kinds of one race in a pack.</summary>
		private const int KindsInAPack = 3;
		private const ulong Salt = 0x4477656C6C657273UL;

		/// <summary>A table the caller destroys with the dungeon.</summary>
		/// <param name="without">The spawners nobody of the design fits; empty for a design that was built as it is now.</param>
		public static SceneSpawnTable Table(RandomDungeonDesign design, RandomDungeon dungeon, Vector3 origin, string sceneName, out List<string> without)
		{
			var table = ScriptableObject.CreateInstance<SceneSpawnTable>();
			table.name = $"{sceneName} spawners";
			table.hideFlags = HideFlags.DontSave;
			table.SceneName = sceneName;
			without = new List<string>();
			RandomDungeonDwellers dwellers = design.Variants[dungeon.Variant].Dwellers;
			int packs = 0, champions = 0, chests = 0, lookouts = 0;
			foreach (DungeonMark mark in dungeon.Build.Marks)
			{
				switch (mark.Kind)
				{
					case DungeonMarkKind.Enemies:
						Creatures(table, dungeon, origin, mark, $"Creatures {++packs}", dwellers.Creatures, KindsInAPack, packs, 0f, without);
						break;
					case DungeonMarkKind.Lookout:
						Creatures(table, dungeon, origin, mark, $"Lookout {++lookouts}", dwellers.Creatures, 1, 3000 + lookouts, 0f, without);
						break;
					case DungeonMarkKind.StrongEnemy:
						Creatures(table, dungeon, origin, mark, $"Champion {++champions}", dwellers.Champions, 1, 1000 + champions, OnceARunSeconds, without);
						break;
					case DungeonMarkKind.Boss:
						SpawnerDefinition boss = Creatures(table, dungeon, origin, mark, "Dungeon Boss", dwellers.Bosses, 1, 2000, OnceARunSeconds, without);
						if (boss != null && design.Completed != null)
						{
							((NPCSpawnableSettings)boss.Spawnables[0]).OnKilledTriggers.Add(design.Completed);
						}
						break;
					case DungeonMarkKind.Chest:
						Add(table, $"Treasure {++chests}", origin + mark.Position * dungeon.Scale, mark.Facing, Chest(design), 1);
						break;
				}
			}
			Fit(table.Spawners, SceneSpawnTable.DungeonSlotCap);
			return table;
		}

		private static SpawnerDefinition Add(SceneSpawnTable table, string name, Vector3 at, Vector3 facing, List<SpawnableSettings> spawnables, int count)
		{
			if (spawnables.Count == 0)
			{
				return null;
			}
			facing.y = 0f;
			var made = new SpawnerDefinition
			{
				Name = name,
				Position = at,
				Rotation = facing.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity,
				MaxSpawnCount = count,
				InitialSpawnCount = count,
				SpawnType = spawnables.Count > 1 ? ObjectSpawnType.Weighted : ObjectSpawnType.Linear,
				RandomSpawnPosition = false,
				BoundingBoxSize = new Vector3(1f, 4f, 1f),
				Spawnables = spawnables,
			};
			table.Spawners.Add(made);
			return made;
		}

		/// <summary>
		/// The spawner of one mark: those picked for it, where the largest of them has room, and kept in the room when the doors
		/// are too small for them.
		/// </summary>
		/// <param name="most">Kinds in it: several make it a pack, spread over the mark's floor.</param>
		private static SpawnerDefinition Creatures(SceneSpawnTable table, RandomDungeon dungeon, Vector3 origin, in DungeonMark mark, string name,
			List<RandomDungeonCreature> from, int most, int number, float respawn, List<string> without)
		{
			float scale = dungeon.Scale;
			DungeonPlan plan = dungeon.Plan;
			DungeonSpace space = plan.Spaces[mark.Space];
			List<RandomDungeonCreature> picked = Pick(plan, space, from, most, number);
			if (picked.Count == 0)
			{
				if (from.Count > 0)
				{
					without.Add($"{name} is left out: nobody of the design fits its room. Build the design again on the Dungeons page.");
				}
				return null;
			}
			float heaviest = 0f, wide = 0f;
			Vector3 at = mark.Position;
			foreach (RandomDungeonCreature one in picked)
			{
				heaviest = Mathf.Max(heaviest, one.Weight);
				wide = Mathf.Max(wide, one.Width);
				if (one.Height > 0f && !DungeonBodies.Stands(plan, CellAt(at), one.Height, one.Width, scale) && DungeonBodies.Fits(plan, space, one.Height, one.Width, scale, out Cell roomier))
				{
					// Too close to a wall for one so large.
					at = plan.Stand(roomier);
				}
			}
			var spawnables = new List<SpawnableSettings>();
			foreach (RandomDungeonCreature one in picked)
			{
				var made = new NPCSpawnableSettings
				{
					NetworkObject = one.Prefab.GetComponent<NetworkSystemObject>(),
					SpawnChance = Mathf.Clamp01(one.Weight / heaviest),
					FactionOverride = one.Race,
					MinimumRespawnTime = respawn,
					MaximumRespawnTime = respawn,
				};
				if (one.Height > 0f && DungeonBodies.Check(plan, space, one.Height, one.Width, scale) == DungeonStay.KeptIn)
				{
					made.StaysIn = Inside(space, origin, scale, one.Width * 0.5f);
				}
				// Works out how far its middle stands over its feet, as saving a spawner does.
				made.OnValidate();
				spawnables.Add(made);
			}
			SpawnerDefinition spawner = Add(table, name, origin + at * scale, mark.Facing, spawnables, most > 1 ? Mathf.Max(1, mark.Count) : 1);
			if (most > 1)
			{
				spawner.RandomSpawnPosition = true;
				// Crosses the floor and stays under the ceiling, so the spot is never on the storey above; and off the walls by half
				// a body, which the spots of the usual one are already.
				float shy = Mathf.Max(0f, wide - 1f);
				spawner.BoundingBoxSize = new Vector3(Mathf.Max(1f, mark.Area.x * scale - shy), 4f * scale, Mathf.Max(1f, mark.Area.y * scale - shy));
			}
			return spawner;
		}

		/// <summary>
		/// Those for one spawner: of one race, so a room holds one people, and only those with room for their bodies. The same for
		/// the same plan, so a daily dungeon has the same creatures all day. Empty when nobody fits.
		/// </summary>
		internal static List<RandomDungeonCreature> Pick(DungeonPlan plan, DungeonSpace space, List<RandomDungeonCreature> from, int most, int number)
		{
			float scale = DungeonScale.Of(plan.Settings);
			List<RandomDungeonCreature> fit = from.FindAll(one => one != null && one.Weight > 0f && one.Prefab != null && one.Prefab.TryGetComponent(out NetworkSystemObject _)
				&& (one.Height <= 0f || DungeonBodies.Fits(plan, space, one.Height, one.Width, scale, out _)));
			var picked = new List<RandomDungeonCreature>();
			if (fit.Count == 0)
			{
				return picked;
			}
			var random = new DungeonRandom(DungeonRandom.Mix(DungeonRandom.Mix(plan.Seed, Salt), (ulong)number + 1UL));
			// Races first, each as likely as the next, however many kinds there are of it.
			var races = new List<RaceTemplate>();
			foreach (RandomDungeonCreature one in fit)
			{
				if (!races.Contains(one.Race))
				{
					races.Add(one.Race);
				}
			}
			// Drawn from the room, so all the packs and watchers in it are one people.
			RaceTemplate race = new DungeonRandom(DungeonRandom.Mix(DungeonRandom.Mix(plan.Seed, Salt), ulong.MaxValue - (ulong)space.Id)).Pick(races);
			fit.RemoveAll(one => one.Race != race);
			for (int left = most; left > 0 && fit.Count > 0; left--)
			{
				float whole = 0f;
				fit.ForEach(one => whole += one.Weight);
				float roll = random.Value() * whole;
				int at = 0;
				while (at < fit.Count - 1 && (roll -= fit[at].Weight) >= 0f)
				{
					at++;
				}
				picked.Add(fit[at]);
				fit.RemoveAt(at);
			}
			return picked;
		}

		private static Cell CellAt(Vector3 grid)
		{
			return new Cell(Mathf.FloorToInt(grid.x / DungeonPlan.CellSize), Mathf.FloorToInt((grid.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt(grid.z / DungeonPlan.CellSize));
		}

		/// <summary>A room's cells as a box in the scene, short of the walls by a body's half width.</summary>
		private static Bounds Inside(DungeonSpace space, Vector3 origin, float scale, float shy)
		{
			var cell = new Vector3(DungeonPlan.CellSize, DungeonPlan.StoreyHeight, DungeonPlan.CellSize);
			Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
			foreach (Cell c in space.Floors)
			{
				Vector3 corner = Vector3.Scale(new Vector3(c.X, c.Y, c.Z), cell);
				low = Vector3.Min(low, corner);
				high = Vector3.Max(high, corner + cell);
			}
			// Down to the ground under its feet too, which lies on the box's own edge.
			Vector3 size = (high - low) * scale - new Vector3(shy * 2f, -1f, shy * 2f);
			return new Bounds(origin + (low + high) * (0.5f * scale), new Vector3(Mathf.Max(0.1f, size.x), size.y, Mathf.Max(0.1f, size.z)));
		}

		private static List<SpawnableSettings> Chest(RandomDungeonDesign design)
		{
			var made = new List<SpawnableSettings>();
			if (design.Chest != null && design.Chest.TryGetComponent(out NetworkSystemObject networkObject))
			{
				var chest = new SpawnableSettings { NetworkObject = networkObject, SpawnChance = 1f, MinimumRespawnTime = OnceARunSeconds, MaximumRespawnTime = OnceARunSeconds };
				chest.OnValidate();
				made.Add(chest);
			}
			return made;
		}

		/// <summary>Takes creatures out of the largest packs until the dungeon holds no more than it may.</summary>
		internal static void Fit(List<SpawnerDefinition> spawners, int most)
		{
			int all = SceneSpawnTable.CountSlots(spawners);
			while (all > most)
			{
				SpawnerDefinition largest = null;
				foreach (SpawnerDefinition spawner in spawners)
				{
					if (largest == null || spawner.MaxSpawnCount > largest.MaxSpawnCount)
					{
						largest = spawner;
					}
				}
				if (largest == null || largest.MaxSpawnCount <= 1)
				{
					return;
				}
				largest.MaxSpawnCount--;
				largest.InitialSpawnCount = largest.MaxSpawnCount;
				all--;
			}
		}
	}
}
