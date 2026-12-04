using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// One spawner as the server runs it: the authored values of an <see cref="ObjectSpawner"/>,
	/// plus where it stood, with no reference back to the scene.
	/// </summary>
	/// <remarks>
	/// Baked from the scene into a <see cref="SceneSpawnTable"/>. Spawners are stripped from every
	/// shipped scene, so this copy is the only one a running server — or a client, which never gets
	/// it — can see. See <see cref="ObjectSpawner"/> for what each value means.
	/// </remarks>
	[Serializable]
	public class SpawnerDefinition
	{
		/// <summary>The authoring GameObject's name, for logs.</summary>
		public string Name;

		/// <summary>World position of the spawner; the centre of its spawn area.</summary>
		public Vector3 Position;

		/// <summary>World rotation of the spawner; spawned objects face this way.</summary>
		public Quaternion Rotation = Quaternion.identity;

		/// <summary>See <see cref="ObjectSpawner.OrConditions"/>.</summary>
		[SerializeReference, SubclassSelector]
		public List<RespawnCondition> OrConditions = new List<RespawnCondition>();

		/// <summary>See <see cref="ObjectSpawner.TrueConditions"/>.</summary>
		[SerializeReference, SubclassSelector]
		public List<RespawnCondition> TrueConditions = new List<RespawnCondition>();

		/// <summary>See <see cref="ObjectSpawner.InitialRespawnTime"/>.</summary>
		public float InitialRespawnTime;

		/// <summary>See <see cref="ObjectSpawner.InitialSpawnCount"/>.</summary>
		public int InitialSpawnCount;

		/// <summary>See <see cref="ObjectSpawner.MaxSpawnCount"/>.</summary>
		public int MaxSpawnCount = 1;

		/// <summary>See <see cref="ObjectSpawner.UniqueSpawnables"/>.</summary>
		public bool UniqueSpawnables;

		/// <summary>See <see cref="ObjectSpawner.SpawnType"/>.</summary>
		public ObjectSpawnType SpawnType = ObjectSpawnType.Linear;

		/// <summary>See <see cref="ObjectSpawner.PrewarmPool"/>.</summary>
		public bool PrewarmPool = true;

		/// <summary>See <see cref="ObjectSpawner.PrewarmHeadroom"/>.</summary>
		public int PrewarmHeadroom = 1;

		/// <summary>See <see cref="ObjectSpawner.RandomRespawnTime"/>.</summary>
		public bool RandomRespawnTime = true;

		/// <summary>See <see cref="ObjectSpawner.RespawnCheckIntervalMinimum"/>.</summary>
		public float RespawnCheckIntervalMinimum = 3.0f;

		/// <summary>See <see cref="ObjectSpawner.RespawnCheckIntervalMaximum"/>.</summary>
		public float RespawnCheckIntervalMaximum = 6.0f;

		/// <summary>See <see cref="ObjectSpawner.RandomSpawnPosition"/>.</summary>
		public bool RandomSpawnPosition = true;

		/// <summary>See <see cref="ObjectSpawner.SphereRadius"/>.</summary>
		public float SphereRadius = 0.5f;

		/// <summary>See <see cref="ObjectSpawner.BoundingBoxSize"/>.</summary>
		public Vector3 BoundingBoxSize = Vector3.one;

		/// <summary>See <see cref="ObjectSpawner.Spawnables"/>.</summary>
		[SerializeReference, SubclassSelector]
		public List<SpawnableSettings> Spawnables = new List<SpawnableSettings>();

		/// <summary>
		/// See <see cref="ObjectSpawner.Pack"/>. A table baked before packs existed has none, and
		/// deserializes a disabled block, so its spawners run exactly as they did.
		/// </summary>
		public NPCPackSettings Pack = new NPCPackSettings();

		/// <summary>
		/// Circles (x, keep-clear radius, z) nothing from this spawner may spawn inside: the towns a wildlife area reaches into,
		/// written by the cut (WildlifeSpawnerCut). Empty for every other spawner.
		/// </summary>
		[Tooltip("Circles (x, radius, z) nothing spawns inside: settlements a wildlife area overlaps. Written by the cut.")]
		public List<Vector3> KeepOutCircles = new List<Vector3>();

		/// <summary>Whether occupants nobody is near are parked as data (the default) or always kept in the world.</summary>
		[Tooltip("Default: occupants nobody is near are parked as data and spawned when a player comes close. AlwaysLive: always in the world (scripted events, escort targets).")]
		public SpawnerParkingPolicy Parking = SpawnerParkingPolicy.Default;

		/// <summary>
		/// The settlement (ward) this spawner's NPCs belong to and their duty in its watch. Written by the cut; a table baked
		/// before wards existed deserializes a disabled block.
		/// </summary>
		public NPCWardSettings Ward = new NPCWardSettings();

		/// <summary>
		/// A closed patrol loop (world space) this spawner's NPCs ride or walk, in order, back to the first point. Written by
		/// the cut for a settlement's perimeter patrol; empty for every other spawner.
		/// </summary>
		public List<Vector3> PatrolRoute = new List<Vector3>();

		/// <summary>Half of <see cref="BoundingBoxSize"/>.</summary>
		public Vector3 BoundingBoxExtents => BoundingBoxSize * 0.5f;
	}
}
