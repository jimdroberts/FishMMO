using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Logging;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Scenes;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// FishMMO's scene loader on the server and the client: Nucleus's <see cref="UnitySceneLoader"/>, which loads a scene the
	/// manifest marks Addressable through Addressables (by its GUID, the group named by Full Path) and reports its progress,
	/// download included, through <c>SceneManager.SceneLoadProgressed</c>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// On the server <see cref="UnitySceneLoader.LocalPhysicsEnabled"/> is on: every instance gets its own physics scene
	/// (<c>LocalPhysicsMode.Physics3D</c>), so stacked copies never collide. FishMMO adds one thing: a scene's terrain copies are
	/// freed once it unloads.
	/// </para>
	/// <para>
	/// Installed with <see cref="Install"/>, which makes it the CoreManager's loader (<c>SceneManager.SetSceneLoader</c>).
	/// </para>
	/// </remarks>
	public sealed class AddressableSceneProcessor : UnitySceneLoader
	{
		/// <summary>
		/// The download of the scene load in flight, in bytes. This reports none; follow the load's progress
		/// (<c>SceneManager.SceneLoadProgressed</c>), which includes the download.
		/// </summary>
		/// <param name="downloadedBytes">Always 0.</param>
		/// <param name="totalBytes">Always 0.</param>
		/// <returns>Always false.</returns>
		public static bool TryGetDownload(out long downloadedBytes, out long totalBytes)
		{
			downloadedBytes = 0;
			totalBytes = 0;
			return false;
		}

		/// <summary>
		/// Adds the loader to the Nucleus manager object, when it is not there already, and makes it the CoreManager's loader.
		/// </summary>
		/// <param name="unityCoreManager">The Nucleus manager.</param>
		/// <param name="localPhysicsEnabled">True on the server, where each instance has its own physics scene.</param>
		/// <returns>The loader, or null when the manager has no CoreManager.</returns>
		public static AddressableSceneProcessor Install(UnityCoreManager unityCoreManager, bool localPhysicsEnabled)
		{
			if (unityCoreManager == null || unityCoreManager.CoreManager == null)
			{
				return null;
			}

			if (!unityCoreManager.TryGetComponent(out AddressableSceneProcessor processor))
			{
				processor = unityCoreManager.gameObject.AddComponent<AddressableSceneProcessor>();
			}
			processor.LocalPhysicsEnabled = localPhysicsEnabled;
			processor.Initialize(unityCoreManager.CoreManager);
			return processor;
		}

		/// <inheritdoc/>
		/// <remarks>
		/// Reads the manifest <see cref="NetworkContent"/> loaded from Addressables, as FishMMO loads no content from
		/// <c>Resources</c>.
		/// </remarks>
		protected override bool TryGetSceneEntry(ushort sceneId, out NetworkSceneManifest.SceneEntry sceneEntry)
		{
			if (NetworkContent.SceneManifest == null)
			{
				Log.Error("AddressableSceneProcessor", $"Scene [{sceneId}] cannot be loaded: the scene manifest has not been loaded from Addressables. The transport must not start before NetworkContent.LoadAsync finishes.");
				sceneEntry = default;
				return false;
			}
			if (NetworkContent.TryGetSceneEntry(sceneId, out sceneEntry))
			{
				return true;
			}
			Log.Error("AddressableSceneProcessor", $"Scene [{sceneId}] is not in the scene manifest; this build's Addressables content was built from a different manifest than the server's.");
			return false;
		}

		/// <inheritdoc/>
		protected override async Task<bool> TryUnloadSceneCoreAsync(uint sceneHandle)
		{
			List<UnityEngine.Object> ownTerrain = NetworkScenes.TryGetScene(CoreManager, sceneHandle, out Scene scene) ? SceneTerrainCopies.OwnedBy(scene) : null;
			bool isUnloaded = await base.TryUnloadSceneCoreAsync(sceneHandle);
			if (isUnloaded && ownTerrain != null)
			{
				SceneTerrainCopies.Free(ownTerrain);
			}
			return isUnloaded;
		}
	}
}
