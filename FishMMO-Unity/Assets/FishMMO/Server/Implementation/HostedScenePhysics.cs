using FishMMO.Logging;
using FishMMO.Shared;
using Nucleus.Integrations.Unity.Managers.Physics;
using Nucleus.Integrations.Unity.Physics;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// What the server adds to Nucleus's physics for its hosted scenes. Every instance is loaded into its own physics scene
	/// (<c>UnitySceneLoader.LocalPhysicsEnabled</c>). Nucleus syncs moved colliders and checks contact sensors every tick, and steps
	/// each of those worlds as often as Stacked World Simulation Interval says on the <see cref="UnityPhysicsManager"/> of the scene
	/// server's scene.
	/// </summary>
	/// <remarks>
	/// The interval is Long, one step every five seconds, with the scenes' steps spread over that time. Nothing on the server
	/// simulates dynamic bodies, so a step changes no game state; it only has PhysX rebuild its scene-query trees. A step costs about
	/// 1.6 ms for a populated scene copy. Trigger callbacks only come from a step, so with any interval but Every Tick the scene
	/// teleporters are polled here instead (<see cref="PollsTeleporters"/>), and characters may be kept out of contact pairs
	/// (<see cref="CharacterContacts"/>), which nothing then reads.
	/// <para>
	/// On a server split into lanes (<see cref="NetworkLanes"/>) every scene's driver is served by the first lane
	/// (<see cref="GiveToFirstLane"/>): Nucleus calls Unity's physics from the lane's own steps, and only the first lane takes
	/// those on the main thread.
	/// </para>
	/// Main thread only.
	/// </remarks>
	public static class HostedScenePhysics
	{
		private static CoreManager coreManager;
		private static Poller poller;

		/// <summary>Whether the scene teleporters have to be polled, because the hosted scenes are not stepped every tick.</summary>
		internal static bool PollsTeleporters(StackedWorldSimulationInterval interval) => interval != StackedWorldSimulationInterval.EveryTick;

		/// <summary>
		/// Reads the interval from the scene's physics manager and starts what goes with it. Call once, before the first scene loads.
		/// </summary>
		/// <returns>The interval in use.</returns>
		public static StackedWorldSimulationInterval Attach(CoreManager manager)
		{
			Detach();
			UnityPhysicsManager physicsManager = Object.FindAnyObjectByType<UnityPhysicsManager>();
			StackedWorldSimulationInterval interval = physicsManager != null
				? physicsManager.StackedWorldSimulationInterval
				: StackedWorldSimulationInterval.EveryTick;
			SceneTeleporter.PollWithoutPhysics = PollsTeleporters(interval);
			if (manager == null || manager.NetworkLoopManager == null)
			{
				return interval;
			}
			coreManager = NetworkLanes.Primary(manager);
			if (SceneTeleporter.PollWithoutPhysics)
			{
				poller = new Poller();
				NetworkLanes.Register(coreManager.NetworkLoopManager, poller);
			}
			if (NetworkLanes.IsSplit)
			{
				NetworkLanes.BeforeWriting += LeaveSync;
				SceneManager.sceneLoaded += OnSceneLoaded;
			}
			return interval;
		}

		/// <summary>Stops what <see cref="Attach"/> started.</summary>
		public static void Detach()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			NetworkLanes.BeforeWriting -= LeaveSync;
			if (poller != null && coreManager != null && coreManager.NetworkLoopManager != null)
			{
				NetworkLanes.Unregister(coreManager.NetworkLoopManager, poller);
			}
			poller = null;
			coreManager = null;
		}

		private static readonly System.Action syncMoved = Physics.SyncTransforms;

		/// <summary>
		/// Split server: moves what this tick moved into the physics world while the lanes write, when the main thread has
		/// nothing else to do. Nucleus syncs as the next tick starts, before anything moves, and then finds nothing left; until
		/// then nothing moves a collider that a query should see at its old place. The lanes read no Unity object.
		/// </summary>
		private static void LeaveSync() => NetworkLanes.Beside(syncMoved);

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			PhysicsScene physics = scene.GetPhysicsScene();
			if (!physics.IsValid() || physics == Physics.defaultPhysicsScene)
			{
				return;
			}
			// The loader has added the driver by now, and it is the scene's own CoreManager that knows it.
			PhysicsSimulationDriver driver = PhysicsSimulationDriver.ResolveForScene(scene);
			if (driver == null)
			{
				_ = Log.Error("HostedScenePhysics", $"'{scene.name}' has no physics driver, so its contact sensors report nothing.");
				return;
			}
			GiveToFirstLane(driver);
		}

		/// <summary>
		/// Has the first lane serve a scene's driver, whichever lane opened the scene. The contact sensors that joined the driver
		/// as the scene loaded stay with it. One switched on later would ask its own lane for a driver and find none, so nothing
		/// on a split server may switch a sensor off and on again (<c>Region.SkipEmptyServerCheck</c>).
		/// </summary>
		private static void GiveToFirstLane(PhysicsSimulationDriver driver)
		{
			if (ReferenceEquals(NetworkLanes.ManagerOf(driver.gameObject.scene, coreManager), coreManager))
			{
				return;
			}
			driver.enabled = false;
			driver.ExpectedCoreManager = coreManager;
			driver.enabled = true;
		}

		/// <summary>Polls the scene teleporters on each tick, with the colliders where the tick put them.</summary>
		private sealed class Poller : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.LateFixedUpdate;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
			{
				// Finds nothing to do when Nucleus has synced this step already.
				Physics.SyncTransforms();
				SceneTeleporter.PollAll();
				// CharacterContacts=Check: a few characters, kept out of contact pairs, asked for where the sync just put them.
				CharacterContacts.CheckSome();
			}
		}
	}
}
