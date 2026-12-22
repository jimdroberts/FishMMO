using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// Every spawner of one world scene, baked out of the scene for the server.
	/// </summary>
	/// <remarks>
	/// Generated — never edit by hand. The baker rewrites it from the scene's
	/// <see cref="ObjectSpawner"/> components whenever the scene is saved, when a build starts, or
	/// from <c>FishMMO Dashboard → World → Spawn Tables → Rebuild Spawn Tables</c>. Referenced only from
	/// <see cref="SpawnTableCatalogue"/>, which lives in a server-only addressable group.
	/// </remarks>
	public class SceneSpawnTable : ScriptableObject
	{
		/// <summary>
		/// The name of the scene this table was baked from; the key a loading scene is matched by.
		/// </summary>
		public string SceneName;

		/// <summary>
		/// The scene's asset path when it was baked, for tooling.
		/// </summary>
		public string ScenePath;

		/// <summary>
		/// The scene's spawners, in a stable order. A <see cref="RespawnCondition"/> refers to its
		/// siblings by index into this list.
		/// </summary>
		public List<SpawnerDefinition> Spawners = new List<SpawnerDefinition>();

		/// <summary>
		/// Network objects placed in the scene itself (not made by a spawner), counted when the table was baked: each counts in
		/// the process's object budget for as long as the scene is loaded, so placement counts them against the process's scene object
		/// budget before it claims the scene (<c>SceneCapacityLedger</c>).
		/// </summary>
		public int SceneNetworkObjects;

		/// <summary>The most NPC slots a dungeon instance's spawners may hold together: a hard cap, checked by the bake.</summary>
		public const int DungeonSlotCap = 256;

		/// <summary>Every slot the spawners can fill at once: the sum of their <see cref="SpawnerDefinition.MaxSpawnCount"/>.</summary>
		/// <param name="definitions">A scene's spawners.</param>
		/// <returns>The total.</returns>
		public static int CountSlots(IReadOnlyList<SpawnerDefinition> definitions)
		{
			int slots = 0;
			if (definitions != null)
			{
				for (int i = 0; i < definitions.Count; i++)
				{
					if (definitions[i] != null)
					{
						slots += Mathf.Max(0, definitions[i].MaxSpawnCount);
					}
				}
			}
			return slots;
		}

		/// <summary>True when a dungeon's spawners hold more slots than <see cref="DungeonSlotCap"/>.</summary>
		/// <param name="isDungeon">Whether a dungeon template names the scene.</param>
		/// <param name="slots">Its slot total (<see cref="CountSlots"/>).</param>
		/// <returns>Whether the bake must refuse it.</returns>
		public static bool ExceedsDungeonCap(bool isDungeon, int slots) => isDungeon && slots > DungeonSlotCap;
	}
}
