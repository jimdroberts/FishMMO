using System;
using System.Threading.Tasks;
using FishMMO.Logging;
using Nucleus.Integrations.Unity.Scenes;
using Nucleus.Integrations.Unity.Systems;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FishMMO.Shared
{
	/// <summary>
	/// FishMMO's network content, the scene manifest and the networked prefab collection, loaded from Addressables.
	/// </summary>
	/// <remarks>
	/// <para>
	/// FishMMO keeps no <c>Resources</c> folder: the two assets live at <see cref="SceneManifestPath"/> and
	/// <see cref="PrefabCollectionPath"/> as Addressables under <see cref="SceneManifestAddress"/> and
	/// <see cref="PrefabCollectionAddress"/>, and the editor puts them back there whenever they are rebuilt.
	/// </para>
	/// <para>
	/// Every peer awaits <see cref="LoadAsync"/> before its transport starts. The scene loader (<see cref="AddressableSceneProcessor"/>)
	/// resolves scene ids through <see cref="SceneManifest"/>, and the collection's prefabs are registered for spawning.
	/// </para>
	/// </remarks>
	public static class NetworkContent
	{
		/// <summary>The Addressables address of the scene manifest.</summary>
		public const string SceneManifestAddress = "Network/NetworkSceneManifest";

		/// <summary>The Addressables address of the networked prefab collection.</summary>
		public const string PrefabCollectionAddress = "Network/NetworkPrefabCollection";

		/// <summary>Where the scene manifest asset lives in the project.</summary>
		public const string SceneManifestPath = "Assets/FishMMO/Shared/Network/NetworkSceneManifest.asset";

		/// <summary>Where the networked prefab collection asset lives in the project.</summary>
		public const string PrefabCollectionPath = "Assets/FishMMO/Shared/Network/NetworkPrefabCollection.asset";

		/// <summary>The load in flight or finished, so every caller shares one.</summary>
		private static Task<bool> loadTask;

		/// <summary>The scene manifest, or null until <see cref="LoadAsync"/> has finished.</summary>
		public static NetworkSceneManifest SceneManifest { get; private set; }

		/// <summary>The networked prefab collection, or null until <see cref="LoadAsync"/> has finished.</summary>
		public static NetworkPrefabCollection PrefabCollection { get; private set; }

		/// <summary>True once both assets are loaded and the prefabs registered.</summary>
		public static bool IsLoaded => SceneManifest != null && PrefabCollection != null;

		/// <summary>
		/// Loads the scene manifest and the prefab collection from Addressables and registers the collection's prefabs. Safe to
		/// call more than once: later calls share the first load.
		/// </summary>
		/// <returns>True when both assets loaded.</returns>
		public static Task<bool> LoadAsync()
		{
			if (loadTask == null || (loadTask.IsCompleted && !loadTask.Result))
			{
				loadTask = LoadCoreAsync();
			}
			return loadTask;
		}

		/// <summary>
		/// Forgets the loaded content at the head of every play session, so that with domain reload off the next session loads and
		/// registers the prefabs again.
		/// </summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetForPlaySession()
		{
			loadTask = null;
			SceneManifest = null;
			PrefabCollection = null;
		}

		/// <summary>
		/// The scene entry a scene id names, read from <see cref="SceneManifest"/>.
		/// </summary>
		/// <param name="sceneId">The scene id.</param>
		/// <param name="sceneEntry">The entry, or default.</param>
		/// <returns>True when the manifest is loaded and holds the id.</returns>
		public static bool TryGetSceneEntry(ushort sceneId, out NetworkSceneManifest.SceneEntry sceneEntry)
		{
			if (SceneManifest == null)
			{
				sceneEntry = default;
				return false;
			}
			return SceneManifest.TryGetSceneEntry(sceneId, out sceneEntry);
		}

		/// <summary>
		/// Loads the two assets one after the other. Not through <c>Task.WhenAll</c>, which never completes on the web player for
		/// tasks whose continuations run asynchronously.
		/// </summary>
		private static async Task<bool> LoadCoreAsync()
		{
			try
			{
				if (SceneManifest == null)
				{
					SceneManifest = await LoadAssetAsync<NetworkSceneManifest>(SceneManifestAddress);
				}
				if (PrefabCollection == null)
				{
					PrefabCollection = await LoadAssetAsync<NetworkPrefabCollection>(PrefabCollectionAddress);
					if (PrefabCollection != null)
					{
						PrefabCollection.RegisterAll();
					}
				}
			}
			catch (Exception exception)
			{
				Log.Error("NetworkContent", $"Loading the network content failed: {exception}");
			}

			if (!IsLoaded)
			{
				Log.Error("NetworkContent", $"The network content is missing (manifest {(SceneManifest != null ? "loaded" : "missing")}, prefab collection {(PrefabCollection != null ? "loaded" : "missing")}). Run FishMMO's network content step and rebuild Addressables.");
				return false;
			}

			Log.Debug("NetworkContent", $"Loaded {SceneManifest.Entries.Count} networked scene(s) and the prefab collection.");
			return true;
		}

		/// <summary>
		/// Loads one asset by address. The handle is kept for the life of the process: both assets are needed until it exits.
		/// </summary>
		private static async Task<T> LoadAssetAsync<T>(string address) where T : UnityEngine.Object
		{
			AsyncOperationHandle<T> handle = Addressables.LoadAssetAsync<T>(address);
			T asset = await handle.Task;
			if (handle.Status != AsyncOperationStatus.Succeeded || asset == null)
			{
				Log.Error("NetworkContent", $"Addressables could not load {typeof(T).Name} at [{address}]: {handle.OperationException?.Message ?? "no asset"}.");
				return null;
			}
			return asset;
		}
	}
}
