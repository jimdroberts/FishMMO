using System.Collections.Generic;
using FishMMO.Logging;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// FishMMO's networked object pool, and the authority's spawn and despawn helpers built on it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Installed as Nucleus's prefab pool (<see cref="NucleusUnity.PrefabPool"/>) on the server and the client by
	/// <see cref="Install"/>. Nucleus rents from it for every received spawn and returns every despawned dynamic object to it;
	/// the helpers below rent from it for the authority's own spawns.
	/// </para>
	/// <para>
	/// A returned instance is parked inactive under a root kept in <c>DontDestroyOnLoad</c>, so no scene's unload can destroy
	/// it while the pool still counts it (hot-path audit finding L15). A rent moves it out to the active scene, places it, then reactivates it. A recycled instance runs
	/// no <c>Awake</c>; its <see cref="NetworkSystemObject"/> rents its systems again.
	/// </para>
	/// <para>
	/// <b>Opening values ride the spawn.</b> <see cref="GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/>
	/// rents with <see cref="IsStartHeld"/> set, so FishMMO's networked scripts (<c>BaseCharacter</c>,
	/// <c>CharacterPart&lt;TComponent&gt;</c>, <c>Interactable</c>) return false from <c>CanStartSystem</c>: their systems are
	/// rented and linked but not started. Their link hooks (<c>OnStartServer</c>, the payload write) already ran, so the
	/// caller writes the opening values, then calls <see cref="Spawn"/>, which starts every held system with them.
	/// </para>
	/// <para>
	/// The callers: <see cref="Despawn"/> from the spawner (<c>SpawnerRuntime.Despawn</c>), the spawner-less fallbacks
	/// <c>NPC.ReturnToPool</c> and <c>Interactable.Despawn</c>, pets (<c>Pet.Despawn</c>, <c>PetSystem.DespawnPet</c>), a
	/// boss's adds (<c>BossScriptState.DismissAdds</c>) and characters (<c>CharacterSystem.SaveAndDespawnCharacter</c>,
	/// <c>CharacterSystem.EvictLostCharacter</c>, <c>CharacterSystem.DespawnLingeringBody</c>).
	/// <see cref="StorePooledInstantiated"/> from every path that gives back an instance it never spawned (a rolled-back spawn),
	/// and <see cref="StorePrefabObjects"/> from the spawner's prewarm (<c>SpawnerPool.Reserve</c>).
	/// </para>
	/// <para>
	/// <b>Lanes.</b> An instance belongs to the CoreManager it woke with for as long as it lives, so on a server split into
	/// lanes (<see cref="NetworkLanes"/>) each lane parks and rents its own. An instance that never woke (a prewarmed one)
	/// belongs to none yet and serves whichever lane asks first.
	/// </para>
	/// </remarks>
	public sealed class PersistentPool : INetworkPrefabPool
	{
		/// <summary>
		/// True while <see cref="GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/> wakes or reactivates an
		/// instance. A networked script returns its negation from <c>CanStartSystem</c>, so the systems it rents then wait for
		/// <see cref="Spawn"/>.
		/// </summary>
		public static bool IsStartHeld { get; private set; }

		/// <summary>The one pool <see cref="Install"/> hands Nucleus, so parked instances outlive a restart of the network.</summary>
		private static readonly PersistentPool pool = new PersistentPool();

		/// <summary>The lane of instances that never woke.</summary>
		private const int NoLane = -1;

		/// <summary>Parked instances by lane and prefab identity, oldest first.</summary>
		private readonly Dictionary<(int Lane, ushort PrefabBundleId, ushort PrefabLocalId), Queue<GameObject>> parkedInstances = new Dictionary<(int Lane, ushort PrefabBundleId, ushort PrefabLocalId), Queue<GameObject>>();

		/// <summary>The inactive <c>DontDestroyOnLoad</c> root parked instances wait under.</summary>
		private Transform poolRoot;

		private PersistentPool()
		{
		}

		/// <summary>
		/// Makes this pool Nucleus's prefab pool. Called by the server and the client as they start their network.
		/// </summary>
		public static void Install()
		{
			NucleusUnity.PrefabPool = pool;
		}

		/// <summary>
		/// Makes this pool the prefab pool of one more CoreManager of this process, a lane (<see cref="NetworkLanes"/>).
		/// </summary>
		/// <remarks>
		/// Nucleus wants a pool of its own for each manager, so that no manager is handed another's instance. This one keeps them
		/// apart by lane itself, so each lane gets a door of its own to the one pool, which the prewarmed instances then serve too.
		/// </remarks>
		public static void InstallFor(CoreManager coreManager)
		{
			NucleusUnity.SetPrefabPool(coreManager, new LaneDoor());
		}

		/// <summary>
		/// Finds a registered networked prefab by its identity.
		/// </summary>
		/// <param name="prefabBundleId">The prefab's bundle (<see cref="NetworkSystemObject.PrefabBundleId"/>).</param>
		/// <param name="prefabId">The prefab's id in its bundle (<see cref="NetworkSystemObject.PrefabId"/>).</param>
		/// <param name="prefab">The prefab, or null.</param>
		/// <returns>True when the prefab is registered.</returns>
		public static bool TryGetPrefab(ushort prefabBundleId, ushort prefabId, out NetworkSystemObject prefab)
		{
			prefab = null;
			return NetworkPrefabRegistry.TryGetPrefab(prefabBundleId, prefabId, out GameObject prefabGameObject) &&
				prefabGameObject != null &&
				prefabGameObject.TryGetComponent(out prefab);
		}

		/// <summary>
		/// Takes an instance of a registered networked prefab from the pool, its systems held unstarted until <see cref="Spawn"/>.
		/// Server only.
		/// </summary>
		/// <param name="prefabBundleId">The prefab's bundle.</param>
		/// <param name="prefabId">The prefab's id in its bundle.</param>
		/// <param name="position">Where the instance is placed.</param>
		/// <param name="rotation">How the instance is turned.</param>
		/// <returns>The instance, or null when the prefab is not registered.</returns>
		public static NetworkSystemObject GetPooledInstantiated(ushort prefabBundleId, ushort prefabId, Vector3 position, Quaternion rotation)
		{
			if (!TryGetPrefab(prefabBundleId, prefabId, out NetworkSystemObject prefab))
			{
				Log.Warning("PersistentPool", $"No networked prefab is registered as bundle {prefabBundleId}, id {prefabId}.");
				return null;
			}
			return GetPooledInstantiated(prefab, position, rotation);
		}

		/// <summary>
		/// Takes an instance of a networked prefab from the pool, its
		/// systems held unstarted until <see cref="Spawn"/>. Server only.
		/// </summary>
		/// <remarks>
		/// The instance is awake: its parts are attached and its link hooks have run, so its members take opening values now.
		/// It stands in the active scene; <see cref="Spawn"/> moves it to the scene it is spawned in.
		/// </remarks>
		/// <param name="prefab">The prefab's NetworkSystemObject.</param>
		/// <param name="position">Where the instance is placed.</param>
		/// <param name="rotation">How the instance is turned.</param>
		/// <param name="scene">The scene it will be spawned in, which decides its lane.</param>
		/// <returns>The instance, or null.</returns>
		public static NetworkSystemObject GetPooledInstantiated(NetworkSystemObject prefab, Vector3 position, Quaternion rotation, Scene scene)
		{
			using (NetworkLanes.Enter(scene))
			{
				return GetPooledInstantiated(prefab, position, rotation);
			}
		}

		/// <summary>
		/// As <see cref="GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion, Scene)"/>, for an instance whose lane is
		/// known by its CoreManager: a player's character, which lives where its connection does.
		/// </summary>
		/// <param name="prefab">The prefab's NetworkSystemObject.</param>
		/// <param name="position">Where the instance is placed.</param>
		/// <param name="rotation">How the instance is turned.</param>
		/// <param name="coreManager">The CoreManager the instance will belong to.</param>
		/// <returns>The instance, or null.</returns>
		public static NetworkSystemObject GetPooledInstantiated(NetworkSystemObject prefab, Vector3 position, Quaternion rotation, CoreManager coreManager)
		{
			using (NetworkLanes.Enter(coreManager))
			{
				return GetPooledInstantiated(prefab, position, rotation);
			}
		}

		/// <summary>
		/// Takes an instance of a networked prefab from the pool for the lane at work, its systems held unstarted until
		/// <see cref="Spawn"/>. Server only.
		/// </summary>
		/// <param name="prefab">The prefab's NetworkSystemObject.</param>
		/// <param name="position">Where the instance is placed.</param>
		/// <param name="rotation">How the instance is turned.</param>
		/// <returns>The instance, or null.</returns>
		public static NetworkSystemObject GetPooledInstantiated(NetworkSystemObject prefab, Vector3 position, Quaternion rotation)
		{
			if (prefab == null)
			{
				return null;
			}

			IsStartHeld = true;
			try
			{
				GameObject instance = NucleusUnity.PrefabPool.Rent(prefab.gameObject, prefab.PrefabBundleId, prefab.PrefabId, position, rotation, prefab.transform.localScale);
				return instance != null ? instance.GetComponent<NetworkSystemObject>() : null;
			}
			finally
			{
				IsStartHeld = false;
			}
		}

		/// <summary>
		/// Spawns an instance: moves it into <paramref name="scene"/>,
		/// gives it to <paramref name="controllerConnection"/>, then starts every held system, so observers receive the opening
		/// values with the spawn. Server only.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The scene an object belongs to is the one its GameObject stands in when its systems start, so a held instance is moved
		/// with Unity's <see cref="SceneManager.MoveGameObjectToScene"/>. An instance already spawned is moved with
		/// <c>SystemManager.EnsureMoveSystemToScene</c> instead, which also asks its controlling client into the scene.
		/// </para>
		/// <para>
		/// Give a player its character (<c>NetworkSystem.TrySetController</c>) once <c>ConnectionSceneLoadStateChanged</c>
		/// reports the client in the object's scene.
		/// </para>
		/// </remarks>
		/// <param name="instance">The instance from <see cref="GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/>.</param>
		/// <param name="controllerConnection">The client to give control to, or null to keep it with the server.</param>
		/// <param name="scene">The scene to spawn in, or default to leave the instance where it stands.</param>
		/// <returns>True when every held system started.</returns>
		public static bool Spawn(NetworkSystemObject instance, Connection controllerConnection = null, Scene scene = default)
		{
			if (instance == null)
			{
				return false;
			}

			if (!IsInLaneOf(instance, scene.IsValid() ? scene : instance.gameObject.scene))
			{
				return false;
			}

			if (scene.IsValid() && instance.gameObject.scene != scene)
			{
				if (IsSpawned(instance))
				{
					MoveToScene(instance, scene);
				}
				else if (instance.transform.parent == null)
				{
					SceneManager.MoveGameObjectToScene(instance.gameObject, scene);
				}
				else
				{
					Log.Warning("PersistentPool", $"{instance.name} is not a root object, so it spawns in the scene of its parent.");
				}
			}

			return instance.Spawn(controllerConnection);
		}

		/// <summary>
		/// Despawns a spawned object (<see cref="NetworkSystemObject.Despawn"/>): its systems stop, and once the stop completes
		/// Nucleus returns it to this pool. Server only.
		/// </summary>
		/// <param name="coreManager">The network's CoreManager; on a split server any lane's, the object being stopped through its own.</param>
		/// <param name="instance">The spawned object.</param>
		/// <returns>True when the object was spawned and is despawning.</returns>
		public static bool Despawn(CoreManager coreManager, NetworkSystemObject instance)
		{
			if (coreManager == null || instance == null || !IsSpawned(instance))
			{
				return false;
			}

			instance.Despawn();
			return true;
		}

		/// <summary>
		/// Gives back an instance that was taken from the pool and never spawned. Server only.
		/// </summary>
		/// <remarks>
		/// Its held systems are linked, and its link hooks ran, so it cannot wait in the pool as it is: it is destroyed, which
		/// releases the unstarted systems, and the pool makes a new instance next time. A spawned instance is despawned instead.
		/// </remarks>
		/// <param name="instance">The instance from <see cref="GetPooledInstantiated(NetworkSystemObject, Vector3, Quaternion)"/>.</param>
		public static void StorePooledInstantiated(NetworkSystemObject instance)
		{
			if (instance == null)
			{
				return;
			}

			if (IsSpawned(instance))
			{
				instance.Despawn();
				return;
			}

			Object.Destroy(instance.gameObject);
		}

		/// <summary>
		/// Makes instances of a prefab ahead of their spawns and parks them in the pool, so a spawner's first wave instantiates nothing.
		/// </summary>
		/// <remarks>
		/// A prewarmed instance is created under the inactive pool root and never wakes there: its <c>Awake</c> runs at its
		/// first rent, with the start held as for any other rent. Nothing is made when another pool is installed.
		/// </remarks>
		/// <param name="prefab">The prefab's NetworkSystemObject.</param>
		/// <param name="count">How many instances to make.</param>
		/// <returns>How many instances were made.</returns>
		public static int StorePrefabObjects(NetworkSystemObject prefab, int count)
		{
			if (prefab == null || count < 1 || !ReferenceEquals(NucleusUnity.PrefabPool, pool) || !Application.isPlaying)
			{
				return 0;
			}

			pool.EnsurePoolRoot();
			Queue<GameObject> parked = pool.GetParked(NoLane, prefab.PrefabBundleId, prefab.PrefabId);
			for (int i = 0; i < count; ++i)
			{
				parked.Enqueue(pool.InstantiateAssembled(prefab.gameObject));
			}
			return count;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// A new instance is made under the inactive pool root and assembled there (<see cref="InstantiateAssembled"/>), then
		/// placed and woken like a parked one, so every peer wakes it with the same scripts.
		/// </remarks>
		public GameObject Rent(GameObject prefabGameObject, ushort prefabBundleId, ushort prefabLocalId, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			// The lane's own first; one that never woke becomes the lane's as it wakes here.
			GameObject pooledGameObject = TakeParked(NetworkLanes.Current, prefabBundleId, prefabLocalId);
			if (pooledGameObject == null)
			{
				pooledGameObject = TakeParked(NoLane, prefabBundleId, prefabLocalId);
			}
			if (pooledGameObject == null)
			{
				pooledGameObject = InstantiateAssembled(prefabGameObject);
			}
			return Wake(pooledGameObject, position, rotation, scale);
		}

		/// <summary>Takes the oldest instance a lane has parked for a prefab, skipping any that were destroyed meanwhile; null for none.</summary>
		private GameObject TakeParked(int lane, ushort prefabBundleId, ushort prefabLocalId)
		{
			if (parkedInstances.TryGetValue((lane, prefabBundleId, prefabLocalId), out Queue<GameObject> parked))
			{
				while (parked.Count > 0)
				{
					GameObject pooledGameObject = parked.Dequeue();
					if (pooledGameObject != null)
					{
						return pooledGameObject;
					}
				}
			}
			return null;
		}

		/// <summary>
		/// Makes an instance under the inactive pool root, where it does not wake, and adds a character's parts to it there.
		/// </summary>
		/// <remarks>
		/// The script that wakes first builds the object's first system from every script on the object at that moment, so parts
		/// added before any script wakes join the character's system (<see cref="CharacterParts.Attach"/>) rather than each
		/// declaring one of its own.
		/// </remarks>
		/// <param name="prefabGameObject">The networked prefab.</param>
		/// <returns>The inactive, assembled instance.</returns>
		private GameObject InstantiateAssembled(GameObject prefabGameObject)
		{
			EnsurePoolRoot();
			GameObject instance = Object.Instantiate(prefabGameObject, poolRoot, false);
			if (instance.TryGetComponent(out BaseCharacter character))
			{
				CharacterParts.Attach(character);
			}
			return instance;
		}

		/// <summary>Moves an instance from the pool root to the active scene, places it, then activates it.</summary>
		private static GameObject Wake(GameObject pooledGameObject, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			/* Deactivated first: an instance is active under the inactive root, and would wake as it is unparented, before it is
			 * placed. */
			pooledGameObject.SetActive(false);
			pooledGameObject.transform.SetParent(null, false);

			Scene activeScene = SceneManager.GetActiveScene();
			if (pooledGameObject.scene != activeScene)
			{
				SceneManager.MoveGameObjectToScene(pooledGameObject, activeScene);
			}

			pooledGameObject.transform.SetPositionAndRotation(position, rotation);
			pooledGameObject.transform.localScale = scale;
			pooledGameObject.SetActive(true);
			return pooledGameObject;
		}

		/// <inheritdoc/>
		public void Return(GameObject pooledGameObject, ushort prefabBundleId, ushort prefabLocalId)
		{
			if (pooledGameObject == null)
			{
				return;
			}

			EnsurePoolRoot();
			pooledGameObject.SetActive(false);
			pooledGameObject.transform.SetParent(poolRoot, false);
			GetParked(LaneOf(pooledGameObject), prefabBundleId, prefabLocalId).Enqueue(pooledGameObject);
		}

		/// <summary>The lane an instance woke in, by the CoreManager its networked scripts took then.</summary>
		private static int LaneOf(GameObject instance)
		{
			if (!NetworkLanes.IsSplit)
			{
				return 0;
			}
			NucleusBehaviourBase behaviour = instance.GetComponentInChildren<NucleusBehaviourBase>(true);
			return behaviour != null && behaviour.CoreManager != null ? NetworkLanes.IndexOf(behaviour.CoreManager) : NetworkLanes.Current;
		}

		/// <summary>
		/// Whether <paramref name="instance"/> belongs to the lane of <paramref name="scene"/>. One that does not would be sent
		/// to nobody there, so its spawn is refused and reported.
		/// </summary>
		private static bool IsInLaneOf(NetworkSystemObject instance, Scene scene)
		{
			if (!NetworkLanes.IsSplit || !NetworkLanes.TryGetLane(scene, out int sceneLane))
			{
				return true;
			}
			int instanceLane = LaneOf(instance.gameObject);
			if (instanceLane == sceneLane)
			{
				return true;
			}
			Log.Error("PersistentPool", $"{instance.name} was taken from the pool for lane {instanceLane} and cannot spawn in {scene.name}, which is in lane {sceneLane}: name the scene when renting it.");
			return false;
		}

		/// <summary>Whether <paramref name="instance"/>'s first system is started.</summary>
		private static bool IsSpawned(NetworkSystemObject instance) => instance.FirstSystem != null && instance.FirstSystem.IsStarted;

		/// <summary>Moves a spawned instance's systems, and with them its GameObject, to <paramref name="scene"/>.</summary>
		private static void MoveToScene(NetworkSystemObject instance, Scene scene)
		{
			CoreManager coreManager = instance.FirstSystem.CoreManager;
			if (coreManager == null || !NetworkScenes.TryGetSceneHandle(scene, out uint sceneHandle))
			{
				Log.Warning("PersistentPool", $"{instance.name} could not be moved to {scene.name}: the scene was not opened through Nucleus.");
				return;
			}

			foreach (NetworkSystem networkSystem in instance.Systems)
			{
				coreManager.SystemManager.EnsureMoveSystemToScene(networkSystem, sceneHandle);
			}
		}

		/// <summary>The parked queue of one lane's prefab identity, made when first needed.</summary>
		private Queue<GameObject> GetParked(int lane, ushort prefabBundleId, ushort prefabLocalId)
		{
			if (!parkedInstances.TryGetValue((lane, prefabBundleId, prefabLocalId), out Queue<GameObject> parked))
			{
				parked = new Queue<GameObject>();
				parkedInstances[(lane, prefabBundleId, prefabLocalId)] = parked;
			}
			return parked;
		}

		/// <summary>Makes the inactive <c>DontDestroyOnLoad</c> root parked instances wait under.</summary>
		private void EnsurePoolRoot()
		{
			if (poolRoot != null)
			{
				return;
			}

			GameObject poolRootGameObject = new GameObject(nameof(PersistentPool));
			poolRootGameObject.SetActive(false);
			Object.DontDestroyOnLoad(poolRootGameObject);
			poolRoot = poolRootGameObject.transform;
		}

		/// <summary>One lane's way to the shared pool.</summary>
		private sealed class LaneDoor : INetworkPrefabPool
		{
			public GameObject Rent(GameObject prefabGameObject, ushort prefabBundleId, ushort prefabLocalId, Vector3 position, Quaternion rotation, Vector3 scale) =>
				pool.Rent(prefabGameObject, prefabBundleId, prefabLocalId, position, rotation, scale);

			public void Return(GameObject pooledGameObject, ushort prefabBundleId, ushort prefabLocalId) =>
				pool.Return(pooledGameObject, prefabBundleId, prefabLocalId);
		}
	}
}
