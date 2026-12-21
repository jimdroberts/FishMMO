using System.Collections.Generic;
using FishMMO.Shared;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Client
{
	/// <summary>
	/// The Settlements module on the client: reads each loaded scene's settlements (<see cref="SettlementRegistry"/>) and
	/// camps (<see cref="CampRegistry"/>), renames the places shown on the map, the waypoints and the region toast through
	/// <see cref="PlaceNameOverrides"/>, and tells of raids (<see cref="RaidNoticeBroadcast"/>, <see cref="RaidClient"/>).
	/// The server's overrides arrive with the scene's <see cref="SettlementSceneState"/>, which writes them into
	/// <see cref="SettlementStates"/> itself.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A client service (<see cref="IClientService"/>), so the raid handler is registered when the client starts, before
	/// any scene is joined.
	/// </para>
	/// <para>
	/// <see cref="Clear"/> keeps the overrides. They are keyed by scene name, and every scene joined brings its whole set
	/// again with its object, so stale entries of a scene left behind change nothing; clearing them on a server hand-off
	/// could instead wipe the set the next server's object has already brought. Raids are not kept: they are told as they
	/// happen, so <see cref="Clear"/> forgets them (<see cref="RaidStateCache"/>), and so does leaving their scene.
	/// </para>
	/// </remarks>
	public sealed class SettlementsClient : IClientService
	{
		/// <summary>The service's id among the client's services.</summary>
		public const string ServiceId = "settlements";

		/// <summary>Registers the service and the place-name source, at load.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Install()
		{
			ClientServices.Register(ServiceId, () => new SettlementsClient());
			PlaceNameOverrides.Source = RaidClient.ResolvePlaceName;
		}

		/// <summary>The network manager the handler is registered with, or null when not running.</summary>
		private CoreManager manager;

		/// <summary>The scenes this service registered, so it lets go of only those.</summary>
		private readonly HashSet<int> registered = new HashSet<int>();

		/// <inheritdoc />
		public void Initialize(CoreManager manager)
		{
			if (manager == null || manager.MessageManager == null || this.manager != null)
			{
				return;
			}
			this.manager = manager;
			manager.MessageManager.RegisterMessageHandler<RaidNoticeBroadcast>(RaidClient.OnRaidNotice);
			RaidStateCache.OnChanged += RaidClient.RefreshMarker;

			SceneManager.sceneLoaded += OnSceneLoaded;
			SceneManager.sceneUnloaded += OnSceneUnloaded;
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				RegisterScene(SceneManager.GetSceneAt(i));
			}
		}

		/// <inheritdoc />
		public void Tick(float deltaTime) { }

		/// <inheritdoc />
		public void Clear()
		{
			RaidStateCache.ClearAll();
			RaidClient.ClearMarkers();
		}

		/// <inheritdoc />
		public void Shutdown()
		{
			if (manager == null)
			{
				return;
			}
			if (manager.MessageManager != null)
			{
				manager.MessageManager.UnregisterMessageHandler<RaidNoticeBroadcast>(RaidClient.OnRaidNotice);
			}
			RaidStateCache.OnChanged -= RaidClient.RefreshMarker;
			RaidStateCache.ResetAll();
			RaidClient.ClearMarkers();
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneUnloaded -= OnSceneUnloaded;
			foreach (int handle in registered)
			{
				SettlementRegistry.Unregister(handle);
				CampRegistry.Unregister(handle);
			}
			registered.Clear();
			SettlementStates.ResetAll();
			manager = null;
		}

		private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RegisterScene(scene);

		private void OnSceneUnloaded(Scene scene)
		{
			int handle = SettlementRegistry.HandleOf(scene);
			if (registered.Remove(handle))
			{
				SettlementRegistry.Unregister(handle);
				CampRegistry.Unregister(handle);
			}
			// Left the scene: its raids are no longer told (unless another copy of it is still loaded).
			if (!string.IsNullOrEmpty(scene.name) && !SettlementRegistry.TryGetSites(scene.name, out _) && !CampRegistry.TryGetSites(scene.name, out _))
			{
				RaidStateCache.Clear(scene.name);
			}
		}

		private void RegisterScene(Scene scene)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return;
			}
			int handle = SettlementRegistry.HandleOf(scene);
			SettlementRegistry.Register(scene);
			CampRegistry.Register(scene);
			if (SettlementRegistry.Sites(handle).Count > 0 || CampRegistry.Sites(handle).Count > 0)
			{
				registered.Add(handle);
			}
			else
			{
				// A scene with no settlements or camps (the GUI, the login scenes) is not kept.
				SettlementRegistry.Unregister(handle);
				CampRegistry.Unregister(handle);
			}
		}
	}
}
