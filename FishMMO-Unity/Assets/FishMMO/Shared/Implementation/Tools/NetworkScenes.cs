using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FishMMO.Logging;
using Nucleus.Integrations.Unity.Managers.Scenes;
using Nucleus.Integrations.Unity.Scenes;
using Nucleus.Managers.Core;
using Nucleus.Managers.Scenes;
using Nucleus.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// FishMMO's scene helpers on Nucleus: a scene's id by its name, the network handle of a Unity scene and back, and the
	/// server's open and close of a scene with the events module hosts follow.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Nucleus names an open scene instance by a <c>uint</c> handle the authority issues, and a scene asset by the <c>ushort</c>
	/// id the <see cref="NetworkSceneManifest"/> gives it. FishMMO keeps addressing scenes by name and keeps Unity's own
	/// <see cref="SceneHandle"/> for its bookkeeping; these helpers translate at the Nucleus boundary.
	/// </para>
	/// <para>
	/// The server opens and closes through <see cref="OpenSceneAsync"/> and <see cref="CloseSceneAsync"/>, which raise
	/// <see cref="SceneOpened"/> and <see cref="SceneClosed"/> once the instance is loaded or unloaded.
	/// A client follows <c>SceneManager.SceneLoaded</c> and <c>SceneUnloaded</c>.
	/// </para>
	/// </remarks>
	public static class NetworkScenes
	{
		/// <summary>
		/// Raised on the server once a scene opened through <see cref="OpenSceneAsync"/> has loaded, with the scene and its
		/// network handle.
		/// </summary>
		public static event Action<Scene, uint> SceneOpened;

		/// <summary>
		/// Raised on the server once a scene closed through <see cref="CloseSceneAsync"/> has unloaded, with the scene as it was
		/// and its network handle. The scene is gone: read only its <see cref="Scene.handle"/>.
		/// </summary>
		public static event Action<Scene, uint> SceneClosed;

		/// <summary>The scene manager component on the Nucleus manager object, found when first needed.</summary>
		private static UnitySceneManager unitySceneManager;

		/// <summary>Scene ids by scene name, read from the manifest when first needed.</summary>
		private static Dictionary<string, ushort> sceneIdsByName;

		/// <summary>
		/// The manifest id of a scene, by its name (the file name of its asset, as FishMMO's world scene details store it).
		/// </summary>
		/// <param name="sceneName">The scene's name.</param>
		/// <param name="sceneId">The scene's id, or <see cref="NetworkSceneManifest.UnsetSceneId"/>.</param>
		/// <returns>True when the manifest holds the scene.</returns>
		public static bool TryGetSceneId(string sceneName, out ushort sceneId)
		{
			sceneId = NetworkSceneManifest.UnsetSceneId;
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}

			if (sceneIdsByName == null)
			{
				NetworkSceneManifest manifest = NetworkContent.SceneManifest;
				if (manifest == null)
				{
					Log.Error("NetworkScenes", "The scene manifest is not loaded yet: await NetworkContent.LoadAsync before naming scenes.");
					return false;
				}

				sceneIdsByName = new Dictionary<string, ushort>(manifest.Entries.Count, StringComparer.Ordinal);
				foreach (NetworkSceneManifest.SceneEntry entry in manifest.Entries)
				{
					sceneIdsByName[Path.GetFileNameWithoutExtension(entry.ScenePath)] = entry.SceneId;
				}
			}

			return sceneIdsByName.TryGetValue(sceneName, out sceneId);
		}

		/// <summary>
		/// The network handle of a Unity scene that was opened or loaded through Nucleus.
		/// </summary>
		/// <param name="scene">The Unity scene.</param>
		/// <param name="sceneHandle">The network handle, or <see cref="NetworkSystem.UnsetSceneHandle"/>.</param>
		/// <returns>True when the scene is one Nucleus holds.</returns>
		public static bool TryGetSceneHandle(Scene scene, out uint sceneHandle)
		{
			sceneHandle = NetworkSystem.UnsetSceneHandle;
			if (NetworkLanes.IsSplit)
			{
				return NetworkLanes.TryGetSceneHandle(scene, out sceneHandle);
			}
			return scene.IsValid() && TryGetUnitySceneManager(out UnitySceneManager manager) && manager.TryGetSceneHandle(scene, out sceneHandle);
		}

		/// <summary>
		/// The Unity scene of a network handle of <paramref name="coreManager"/>. Each CoreManager numbers its own scenes, so on
		/// a server split over several (<see cref="NetworkLanes"/>) a handle means nothing without the one that issued it.
		/// </summary>
		/// <param name="coreManager">The CoreManager the handle came from.</param>
		/// <param name="sceneHandle">The network handle.</param>
		/// <param name="scene">The Unity scene, or default.</param>
		/// <returns>True when the scene is loaded here.</returns>
		public static bool TryGetScene(CoreManager coreManager, uint sceneHandle, out Scene scene)
		{
			if (NetworkLanes.IsSplit && NetworkLanes.IndexOf(coreManager) is int lane && lane >= 0)
			{
				scene = default;
				return sceneHandle != NetworkSystem.UnsetSceneHandle && NetworkLanes.All[lane].SceneManager.TryGetScene(sceneHandle, out scene);
			}
			return TryGetScene(sceneHandle, out scene);
		}

		/// <summary>
		/// The Unity scene of a network handle, in a process with one CoreManager. Server code that may be split over several
		/// asks with the one the handle came from.
		/// </summary>
		/// <param name="sceneHandle">The network handle.</param>
		/// <param name="scene">The Unity scene, or default.</param>
		/// <returns>True when the scene is loaded here.</returns>
		public static bool TryGetScene(uint sceneHandle, out Scene scene)
		{
			scene = default;
			return sceneHandle != NetworkSystem.UnsetSceneHandle && TryGetUnitySceneManager(out UnitySceneManager manager) && manager.TryGetScene(sceneHandle, out scene);
		}

		/// <summary>
		/// Opens an instance of a scene on the server and loads it (<c>SceneManager.OpenSceneAsync</c>),
		/// then raises <see cref="SceneOpened"/>. Nobody is placed in it: a client is asked in with
		/// <c>SceneManager.TryRequestSceneLoad</c>.
		/// </summary>
		/// <param name="coreManager">The server's CoreManager.</param>
		/// <param name="sceneName">The scene's name.</param>
		/// <param name="sceneScope">Who the instance is opened for.</param>
		/// <returns>The instance's network handle, or <see cref="NetworkSystem.UnsetSceneHandle"/> when it could not be opened.</returns>
		public static async Task<uint> OpenSceneAsync(CoreManager coreManager, string sceneName, SceneScope sceneScope = SceneScope.Connections)
		{
			if (coreManager == null || !TryGetSceneId(sceneName, out ushort sceneId))
			{
				Log.Error("NetworkScenes", $"Scene {sceneName} is not in the scene manifest, so it cannot be opened.");
				return NetworkSystem.UnsetSceneHandle;
			}

			NetworkLanes.CountScene(coreManager, 1);
			uint sceneHandle = NetworkSystem.UnsetSceneHandle;
			try
			{
				Task<uint> opening;
				// Left again before the wait: other lanes' work runs on this thread meanwhile.
				using (NetworkLanes.Enter(coreManager))
				{
					opening = coreManager.SceneManager.OpenSceneAsync(sceneId, sceneScope);
				}
				sceneHandle = await opening;
			}
			finally
			{
				if (sceneHandle == NetworkSystem.UnsetSceneHandle)
				{
					NetworkLanes.CountScene(coreManager, -1);
				}
			}
			if (sceneHandle != NetworkSystem.UnsetSceneHandle && TryGetScene(coreManager, sceneHandle, out Scene scene))
			{
				if (NetworkLanes.IsSplit)
				{
					int openedIn = NetworkLanes.IndexOf(coreManager);
					if (!NetworkLanes.TryGetLane(scene, out int lane) || lane != openedIn)
					{
						// Its players would be sent to another lane's scene that happens to have the same number.
						Log.Error("NetworkScenes", $"{sceneName} was opened in lane {openedIn} as instance {sceneHandle}, but is taken for a scene of lane {lane}.");
					}
					else
					{
						Log.Info("NetworkScenes", $"{sceneName} is instance {sceneHandle} of lane {lane}.");
					}
				}
				SceneOpened?.Invoke(scene, sceneHandle);
			}
			return sceneHandle;
		}

		/// <summary>
		/// Closes a scene instance the server opened, which asks every client in it to leave and unloads it here,
		/// then raises <see cref="SceneClosed"/>.
		/// </summary>
		/// <param name="coreManager">The server's CoreManager.</param>
		/// <param name="sceneHandle">The instance's network handle.</param>
		/// <returns>True when the instance was closed.</returns>
		public static async Task<bool> CloseSceneAsync(CoreManager coreManager, uint sceneHandle)
		{
			if (coreManager == null || sceneHandle == NetworkSystem.UnsetSceneHandle)
			{
				return false;
			}

			TryGetScene(coreManager, sceneHandle, out Scene scene);
			Task<bool> closing;
			using (NetworkLanes.Enter(coreManager))
			{
				closing = coreManager.SceneManager.CloseSceneAsync(sceneHandle);
			}
			bool isClosed = await closing;
			if (isClosed)
			{
				NetworkLanes.CountScene(coreManager, -1);
				SceneClosed?.Invoke(scene, sceneHandle);
			}
			return isClosed;
		}

		/// <summary>Finds the scene manager component on the Nucleus manager object.</summary>
		private static bool TryGetUnitySceneManager(out UnitySceneManager manager)
		{
			if (unitySceneManager == null)
			{
				unitySceneManager = UnityEngine.Object.FindAnyObjectByType<UnitySceneManager>();
			}
			manager = unitySceneManager;
			return manager != null;
		}
	}
}
