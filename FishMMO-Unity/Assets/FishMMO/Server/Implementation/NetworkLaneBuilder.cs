using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Physics;
using Nucleus.Managers.Scenes;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Makes the extra CoreManagers of a scene server that splits its scene copies over several (<see cref="NetworkLanes"/>).
	/// </summary>
	/// <remarks>
	/// Each is a copy of the scene's own manager object, so it has the same settings. What the process needs only one of stays on
	/// the first: the authenticator, the physics driver and the step provider (<see cref="NetworkLaneLoop"/> steps every lane).
	/// </remarks>
	public static class NetworkLaneBuilder
	{
		/// <summary>The setting that says how many lanes a scene server runs (default 1, which is no split at all).</summary>
		public const string LanesSetting = "NetworkLanes";

		/// <summary>The setting that says how many threads besides the main one the lanes share. 0 picks by the processor.</summary>
		public const string WorkersSetting = "NetworkLaneWorkers";

		/// <summary>The setting for <see cref="NetworkLanes.SharedFrom"/>.</summary>
		public const string SharedFromSetting = "NetworkLaneSharedFrom";

		/// <summary>The loop the lanes step on, or null while the process is not split.</summary>
		public static NetworkLaneLoop Loop { get; private set; }

		/// <summary>How many lanes the settings ask for.</summary>
		public static int WantedLanes(IServerConfiguration configuration) =>
			Mathf.Clamp(configuration.GetInt(LanesSetting, 1), 1, NetworkLanes.MaximumLanes);

		/// <summary>
		/// Splits this server over as many lanes as its settings ask for. Called once, before anything opens a scene or joins the loop.
		/// </summary>
		/// <param name="first">The scene's own manager, which becomes the first lane.</param>
		/// <param name="configuration">The server's settings.</param>
		public static void Split(UnityCoreManager first, IServerConfiguration configuration)
		{
			Loop = null;
			int wanted = WantedLanes(configuration);
			if (wanted < 2)
			{
				return;
			}
			if (!NetworkLanes.TryBeginSessions(out string reason))
			{
				Log.Warning("NetworkLanes", $"{wanted} lanes were asked for, but {reason}. The server runs in one.");
				return;
			}

			List<UnityCoreManager> managers = new List<UnityCoreManager> { first };
			for (int i = 1; i < wanted; i++)
			{
				managers.Add(Copy(first, i));
			}
			NetworkLanes.Split(managers);

			NetworkLanes.SharedFrom = configuration.GetInt(SharedFromSetting, NetworkLanes.SharedFrom);
			int workers = configuration.GetInt(WorkersSetting, 0);
			if (workers <= 0)
			{
				// Half the hardware threads are the processor's real cores, and one of those is the main thread's.
				workers = Mathf.Max(1, Environment.ProcessorCount / 2 - 1);
			}
			Loop = new NetworkLaneLoop(first.CoreManager.NetworkLoopManager.TickRate, Mathf.Min(workers, wanted - 1));
			foreach (UnityCoreManager manager in managers)
			{
				Loop.Add(manager.CoreManager);
			}
			first.gameObject.AddComponent<NetworkLaneDriver>().Loop = Loop;
			Log.Info("NetworkLanes", $"Scene copies are split over {wanted} lanes, written by the main thread and {Loop.WorkerCount} more.");
		}

		/// <summary>A copy of the manager object with a CoreManager of its own.</summary>
		private static UnityCoreManager Copy(UnityCoreManager first, int lane)
		{
			// Made under an inactive object, so nothing on it wakes until what it must not have is gone.
			GameObject holder = new GameObject("Network lane");
			holder.SetActive(false);
			GameObject copy = UnityEngine.Object.Instantiate(first.gameObject, holder.transform, false);
			copy.name = $"{first.gameObject.name} (lane {lane + 1})";
			foreach (BaseServerAuthenticator authenticator in copy.GetComponentsInChildren<BaseServerAuthenticator>(true))
			{
				UnityEngine.Object.DestroyImmediate(authenticator);
			}
			foreach (PhysicsSimulationDriver driver in copy.GetComponentsInChildren<PhysicsSimulationDriver>(true))
			{
				UnityEngine.Object.DestroyImmediate(driver);
			}
			foreach (MonoBehaviour behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
			{
				// The first manager's own, copied with it: the copy's CoreManager adds one for itself.
				if (behaviour is Nucleus.Managers.NetworkLoop.INetworkLoopStepProvider)
				{
					UnityEngine.Object.DestroyImmediate(behaviour);
				}
			}

			copy.transform.SetParent(null, false);
			UnityEngine.Object.DontDestroyOnLoad(copy);
			UnityEngine.Object.Destroy(holder);

			UnityCoreManager manager = copy.GetComponent<UnityCoreManager>();
			if (manager.CoreManager == null)
			{
				throw new UnityException($"Lane {lane + 1}'s CoreManager was not built.");
			}
			// Its physics manager adds a driver for the boot scene, which the first lane's already steps.
			foreach (PhysicsSimulationDriver driver in copy.GetComponentsInChildren<PhysicsSimulationDriver>(true))
			{
				UnityEngine.Object.DestroyImmediate(driver);
			}
			AddressableSceneProcessor.Install(manager, true);
			manager.CoreManager.SceneManager.JoinPlacement = JoinScenePlacement.None;
			return manager;
		}
	}
}
