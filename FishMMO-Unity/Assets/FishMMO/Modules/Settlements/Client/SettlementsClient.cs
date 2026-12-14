using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Client
{
	/// <summary>
	/// The Settlements module on the client: reads each loaded scene's settlements (<see cref="SettlementRegistry"/>) and
	/// camps (<see cref="CampRegistry"/>), keeps the server's overrides (<see cref="SettlementStatesBroadcast"/> into
	/// <see cref="SettlementStates"/>), renames the places shown on the map, the waypoints and the region toast through
	/// <see cref="PlaceNameOverrides"/>, and tells of raids (<see cref="RaidNoticeBroadcast"/>, <see cref="RaidClient"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// A client service (<see cref="IClientService"/>), so the broadcast handler is registered when the client starts,
	/// before any scene is joined: the server sends a scene's full set the moment the client joins a copy of it.
	/// </para>
	/// <para>
	/// <see cref="Clear"/> keeps the overrides. They are keyed by scene name, and every scene joined is sent its full set
	/// again (<see cref="SettlementStatesBroadcast.Replace"/>), so stale entries of a scene left behind change nothing;
	/// clearing them on a server hand-off could instead wipe the set the next server has already sent. Raids are not kept:
	/// they are told as they happen, so <see cref="Clear"/> forgets them (<see cref="RaidStateCache"/>), and so does
	/// leaving their scene.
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
		private NetworkManager manager;

		/// <summary>The scenes this service registered, so it lets go of only those.</summary>
		private readonly HashSet<int> registered = new HashSet<int>();

		/// <inheritdoc />
		public void Initialize(NetworkManager manager)
		{
			if (manager == null || manager.ClientManager == null || this.manager != null)
			{
				return;
			}
			this.manager = manager;
			manager.ClientManager.RegisterBroadcast<SettlementStatesBroadcast>(OnSettlementStates);
			manager.ClientManager.RegisterBroadcast<RaidNoticeBroadcast>(RaidClient.OnRaidNotice);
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
			if (manager.ClientManager != null)
			{
				manager.ClientManager.UnregisterBroadcast<SettlementStatesBroadcast>(OnSettlementStates);
				manager.ClientManager.UnregisterBroadcast<RaidNoticeBroadcast>(RaidClient.OnRaidNotice);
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

		/// <summary>Applies the server's overrides: the whole set of the scene, or the sites that changed.</summary>
		internal static void OnSettlementStates(SettlementStatesBroadcast msg, Channel channel)
		{
			if (string.IsNullOrEmpty(msg.SceneName))
			{
				return;
			}
			if (msg.Replace)
			{
				SettlementStates.ReplaceScene(msg.SceneName, msg.States);
				return;
			}
			if (msg.States == null)
			{
				return;
			}
			for (int i = 0; i < msg.States.Count; i++)
			{
				SettlementStates.Apply(msg.SceneName, msg.States[i]);
			}
		}
	}
}
