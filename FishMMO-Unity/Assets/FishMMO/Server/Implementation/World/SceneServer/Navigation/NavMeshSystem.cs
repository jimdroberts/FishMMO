using System.Collections.Generic;
using FishMMO.Server.Core;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.Navigation
{
	/// <summary>
	/// Puts each world scene's NavMesh into the world while the scene is loaded on this scene server.
	/// </summary>
	/// <remarks>
	/// Scenes never carry their NavMesh data (see <see cref="SceneNavMeshCatalogue"/>); this is the only thing that
	/// adds it, on the server's open and close of a scene (<see cref="NetworkScenes.SceneOpened"/>,
	/// <see cref="NetworkScenes.SceneClosed"/>). A scene's spawners start, and players are let in, only once its
	/// NavMesh is in place (<see cref="SceneNavMeshes.IsPending"/>), so it is there before the first NPC is warped onto it.
	/// </remarks>
	[CreateAssetMenu(fileName = "NavMeshSystem", menuName = "FishMMO/Server/Scene Server/NavMesh System", order = 1)]
	public class NavMeshSystem : ServerBehaviour, IFrameWork
	{
		[Tooltip("Every world scene's NavMesh. Kept in step by the editor when a scene with a baked NavMesh surface is saved, and by the scene generator's bake.")]
		public SceneNavMeshCatalogue Catalogue;

		/// <summary>The scenes' NavMeshes currently in the world.</summary>
		public SceneNavMeshes NavMeshes { get; private set; }

		/// <summary>
		/// The name of each scene this system began, by its Unity handle: a closed scene no longer tells its own. Not by its
		/// network handle, which two network lanes both hand out.
		/// </summary>
		private readonly Dictionary<UnityEngine.SceneManagement.SceneHandle, string> sceneNameByHandle =
			new Dictionary<UnityEngine.SceneManagement.SceneHandle, string>();

		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServer;
			}
			Nucleus.Managers.Core.CoreManager networkManager = Server.NetworkWrapper?.NetworkManager;
			if (networkManager == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServerManager;
			}
			if (Catalogue == null)
			{
				FishMMO.Logging.Log.Warning("NavMeshSystem", "No NavMesh catalogue is assigned; NPCs will have no NavMesh in any world scene.");
			}
			NavMeshes = new SceneNavMeshes(Catalogue);
			NetworkScenes.SceneOpened += OnLoadEnd;
			NetworkScenes.SceneClosed += OnUnloadEnd;
			return ServerComponentInitializationStatus.Initialized;
		}

		public override void OnDeinitialize()
		{
			NetworkScenes.SceneOpened -= OnLoadEnd;
			NetworkScenes.SceneClosed -= OnUnloadEnd;
			sceneNameByHandle.Clear();
			NavMeshes?.Clear();
			NavMeshes = null;
		}

		private void OnLoadEnd(UnityEngine.SceneManagement.Scene scene, uint sceneHandle)
		{
			if (NavMeshes == null)
			{
				return;
			}
			// The scene's climbables are registered by now (its objects enabled as it loaded): they become its NavMesh's links.
			SceneClimbables.TryGetAll(scene, out IReadOnlyList<SceneClimbable> climbables);
			sceneNameByHandle[scene.handle] = scene.name;
			NavMeshes.Begin(scene.name, climbables);
		}

		protected override void OnUpdate(float deltaTime) => NavMeshes?.Advance();

		/// <inheritdoc/>
		public void OnFrameBetweenUpdates() => NavMeshes?.Advance();

		private void OnUnloadEnd(UnityEngine.SceneManagement.Scene scene, uint sceneHandle)
		{
			if (NavMeshes == null || !sceneNameByHandle.TryGetValue(scene.handle, out string sceneName))
			{
				return;
			}
			sceneNameByHandle.Remove(scene.handle);
			NavMeshes.Remove(sceneName);
		}
	}
}
