using System;
using System.Collections.Generic;
using FishMMO.Logging;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Spawns the networked objects that carry a scene's state to every client in it (the weather timeline, the settlements,
	/// the portals) and the world clock's, from the prefab in the <see cref="NetworkPrefabCollection"/> that carries their
	/// behaviour. Server only.
	/// </summary>
	/// <remarks>
	/// <para>
	/// One object per module, each its own prefab with a <see cref="NetworkSystemObject"/> and the module's
	/// <c>NucleusBehaviour&lt;TComponent&gt;</c>: a module removed with its folder takes its prefab and its spawner with it.
	/// The prefab is found by its behaviour, so no setting names it.
	/// </para>
	/// <para>
	/// A rent holds the start (<see cref="PersistentPool.IsStartHeld"/>), so the values written before
	/// <see cref="Spawn"/> ride the spawn: a client entering the scene later reads them from the spawn's full apply. A scene
	/// object is destroyed with its scene (which despawns it); <see cref="Despawn"/> is for a host that stops first.
	/// </para>
	/// </remarks>
	public static class SceneStateObjects
	{
		/// <summary>The prefab found for each behaviour type; null when the collection holds none, so it is looked for once.</summary>
		private static readonly Dictionary<Type, NetworkSystemObject> prefabs = new Dictionary<Type, NetworkSystemObject>();

		/// <summary>
		/// Server: takes an instance of the prefab carrying <typeparamref name="T"/> from the pool, its systems held unstarted, so
		/// its members take opening values before <see cref="Spawn"/>.
		/// </summary>
		/// <typeparam name="T">The state behaviour the prefab carries.</typeparam>
		/// <param name="state">The instance's behaviour, or null.</param>
		/// <param name="scene">The scene it will be spawned in; default for a global object, which belongs to the lane at work.</param>
		/// <returns>True when an instance was rented.</returns>
		public static bool TryRent<T>(out T state, Scene scene = default) where T : NucleusBehaviourBase
		{
			state = null;
			NetworkSystemObject prefab = FindPrefab(typeof(T));
			if (prefab == null)
			{
				return false;
			}
			NetworkSystemObject instance = PersistentPool.GetPooledInstantiated(prefab, Vector3.zero, Quaternion.identity, scene);
			if (instance == null)
			{
				return false;
			}
			state = instance.GetComponent<T>();
			if (state == null)
			{
				PersistentPool.StorePooledInstantiated(instance);
				return false;
			}
			return true;
		}

		/// <summary>
		/// Server: spawns a rented instance in <paramref name="scene"/>, or where it stands for a global object (default), and
		/// gives it back to the pool when the spawn is refused.
		/// </summary>
		/// <param name="state">The behaviour <see cref="TryRent{T}"/> returned.</param>
		/// <param name="scene">The scene the object belongs to; default for a global object.</param>
		/// <returns>True when it spawned.</returns>
		public static bool Spawn(NucleusBehaviourBase state, Scene scene)
		{
			if (state == null)
			{
				return false;
			}
			NetworkSystemObject instance = state.GetComponent<NetworkSystemObject>();
			if (PersistentPool.Spawn(instance, null, scene))
			{
				return true;
			}
			Log.Warning("SceneStateObjects", $"{state.GetType().Name} did not spawn{(scene.IsValid() ? $" in {scene.name}" : string.Empty)}; its state does not replicate.");
			PersistentPool.StorePooledInstantiated(instance);
			return false;
		}

		/// <summary>Server: despawns a spawned instance. Nothing for one already gone with its scene.</summary>
		/// <param name="state">The spawned behaviour.</param>
		public static void Despawn(NucleusBehaviourBase state)
		{
			if (state == null)
			{
				return;
			}
			PersistentPool.Despawn(state.CoreManager, state.GetComponent<NetworkSystemObject>());
		}

		/// <summary>The prefab in the collection that carries a behaviour of <paramref name="type"/>, or null.</summary>
		private static NetworkSystemObject FindPrefab(Type type)
		{
			if (prefabs.TryGetValue(type, out NetworkSystemObject found))
			{
				return found;
			}
			NetworkPrefabCollection collection = NetworkContent.PrefabCollection;
			if (collection != null)
			{
				IReadOnlyList<GameObject> collectionPrefabs = collection.Prefabs;
				for (int i = 0; i < collectionPrefabs.Count && found == null; ++i)
				{
					GameObject prefab = collectionPrefabs[i];
					if (prefab != null && prefab.GetComponent(type) != null && prefab.TryGetComponent(out NetworkSystemObject networkSystemObject))
					{
						found = networkSystemObject;
					}
				}
			}
			if (found == null)
			{
				Log.Warning("SceneStateObjects", $"No prefab in the NetworkPrefabCollection carries {type.Name}: its state does not replicate.");
			}
			prefabs[type] = found;
			return found;
		}
	}
}
