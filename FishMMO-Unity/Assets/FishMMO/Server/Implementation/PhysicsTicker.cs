using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared;
using Nucleus.Integrations.Unity.Physics;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// How the server advances its hosted scenes' physics. Every instance is loaded into its own physics scene
	/// (<c>UnitySceneLoader.LocalPhysicsEnabled</c>), which Nucleus steps every tick through the
	/// <see cref="PhysicsSimulationDriver"/> it puts there. In <see cref="StepMode.SyncOnly"/> this class takes those steps over.
	/// </summary>
	/// <remarks>
	/// A driver steps the physics world of the scene its object is in now, but goes on serving the scene it registered for:
	/// contact sensors (platforms, and regions whose shape the server cannot work out itself) are checked through it every
	/// tick, with queries of their own. So a hosted scene's driver is moved out of the scene
	/// (<see cref="TakeOver"/>) instead of being switched off: the sensors keep working and the world is stepped only when
	/// <see cref="Step"/> does it. Nucleus still syncs moved colliders every tick.
	/// <para>
	/// On a server split into lanes (<see cref="NetworkLanes"/>) every scene's driver is served by the first lane, in either mode
	/// (<see cref="GiveToFirstLane"/>): Nucleus calls Unity's physics from the lane's own steps, and only the first lane takes
	/// those on the main thread.
	/// </para>
	/// Main thread only.
	/// </remarks>
	public static class PhysicsTicker
	{
		/// <summary>How the server advances physics each tick.</summary>
		public enum StepMode
		{
			/// <summary>
			/// A full PhysicsScene.Simulate per hosted scene per tick: the default. The step itself costs little on the server
			/// (no dynamic bodies), but it is where PhysX rebuilds its scene-query trees. Without it, every collider spawned
			/// after the scene loaded stays in PhysX's incremental side tree and the main tree is only refitted as characters
			/// walk, so each movement query walks more nodes: at 350 walking players, SyncOnly saved 0.5 ms of step a tick
			/// and lost 3.6 ms to slower character-motor queries.
			/// </summary>
			Simulate,
			/// <summary>
			/// Sync moved colliders into the physics world once a tick (Physics.SyncTransforms) and poll scene teleporters,
			/// with a full step for each hosted scene only every <see cref="SyncOnlyStepSeconds"/> s (staggered across scenes) so
			/// PhysX still rebuilds its query trees (see <see cref="Simulate"/>). Character motors query Unity Physics, not PhysX, so the slower-query
			/// cost noted there no longer applies to them: at 1000 walking players over 5 copies, SyncOnly took the
			/// pre-physics phase from 2.19 to 0.42 ms a tick with motor and lag-compensation times unchanged. Nothing on the
			/// server simulates dynamic bodies, and teleporters ignore trigger callbacks in this mode (they are polled), so the
			/// occasional step changes no game state. Each costs about 1.6 ms for a populated scene copy: once a second it
			/// added 0.32 ms a tick across 6 scenes. Only in this mode may characters be kept out of contact pairs
			/// (<see cref="FishMMO.Shared.CharacterContacts"/>), which nothing then reads.
			/// </summary>
			SyncOnly,
		}

		/// <summary>Seconds between the full steps each hosted scene still takes in <see cref="StepMode.SyncOnly"/>.</summary>
		public const int SyncOnlyStepSeconds = 5;

		/// <summary>The mode for every hosted scene. Set once at server start (<see cref="Configure"/>).</summary>
		public static StepMode Mode { get; private set; } = StepMode.Simulate;

		/// <summary>A hosted scene whose steps are taken here.</summary>
		private struct HostedWorld
		{
			public Scene Scene;
			public PhysicsScene Physics;
			public PhysicsSimulationDriver Driver;
			public uint Stagger;
		}

		private static readonly List<HostedWorld> worlds = new List<HostedWorld>();
		private static CoreManager coreManager;
		private static Stepper stepper;
		private static uint worldsMade;

		/// <summary>Hosted scenes stepped here rather than by Nucleus.</summary>
		public static int WorldCount => worlds.Count;

		/// <summary>
		/// Sets the mode from the SceneServer.cfg value PhysicsStep: "SyncOnly" skips the step; anything else, or nothing,
		/// is Simulate. <see cref="Attach"/> puts it to work.
		/// </summary>
		public static StepMode Configure(string value)
		{
			Mode = string.Equals(value?.Trim(), nameof(StepMode.SyncOnly), System.StringComparison.OrdinalIgnoreCase) ? StepMode.SyncOnly : StepMode.Simulate;
			SceneTeleporter.PollWithoutPhysics = Mode == StepMode.SyncOnly;
			return Mode;
		}

		/// <summary>
		/// Starts taking hosted scenes' steps over as they load, when the mode is <see cref="StepMode.SyncOnly"/>; does nothing
		/// otherwise, except on a split server. Call once, after <see cref="Configure"/> and before the first scene loads.
		/// </summary>
		public static void Attach(CoreManager manager)
		{
			Detach();
			if ((Mode != StepMode.SyncOnly && !NetworkLanes.IsSplit) || manager == null || manager.NetworkLoopManager == null)
			{
				return;
			}
			coreManager = NetworkLanes.Primary(manager);
			if (Mode == StepMode.SyncOnly)
			{
				stepper = new Stepper();
				NetworkLanes.Register(coreManager.NetworkLoopManager, stepper);
			}
			if (NetworkLanes.IsSplit)
			{
				NetworkLanes.BeforeWriting += LeaveSync;
			}
			SceneManager.sceneLoaded += OnSceneLoaded;
			SceneManager.sceneUnloaded += OnSceneUnloaded;
		}

		/// <summary>Stops taking steps over. Scenes already taken over are not given back: the server is going down.</summary>
		public static void Detach()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneUnloaded -= OnSceneUnloaded;
			NetworkLanes.BeforeWriting -= LeaveSync;
			if (stepper != null && coreManager != null && coreManager.NetworkLoopManager != null)
			{
				NetworkLanes.Unregister(coreManager.NetworkLoopManager, stepper);
			}
			stepper = null;
			coreManager = null;
			worlds.Clear();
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
			if (NetworkLanes.IsSplit)
			{
				// The loader has added the driver by now, and it is the scene's own CoreManager that knows it.
				PhysicsSimulationDriver own = PhysicsSimulationDriver.ResolveForScene(scene);
				if (own == null)
				{
					_ = Log.Error("PhysicsTicker", $"'{scene.name}' has no physics driver, so its contact sensors report nothing.");
					return;
				}
				GiveToFirstLane(own);
				if (Mode == StepMode.SyncOnly)
				{
					TakeOver(scene, own);
				}
				return;
			}
			// Runs now when the loader has added the driver already, or when it does.
			PhysicsSimulationDriver.RegisterDriverReadyHandler(scene, driver => TakeOver(scene, driver), coreManager);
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

		/// <summary>
		/// Moves <paramref name="scene"/>'s driver out of it, so Nucleus no longer steps the scene, and steps it here from now on.
		/// </summary>
		internal static void TakeOver(Scene scene, PhysicsSimulationDriver driver)
		{
			if (driver == null || driver.gameObject.scene != scene || driver.transform.parent != null)
			{
				_ = Log.Warning("PhysicsTicker", $"'{scene.name}' has no driver of its own to take over: it keeps a full physics step every tick.");
				return;
			}
			PhysicsScene physics = scene.GetPhysicsScene();
			Object.DontDestroyOnLoad(driver.gameObject);
			worlds.Add(new HostedWorld { Scene = scene, Physics = physics, Driver = driver, Stagger = worldsMade++ * StaggerTicks });
			_ = Log.Info("PhysicsTicker", $"'{scene.name}': colliders synced every tick, a full physics step every {SyncOnlyStepSeconds} s ({worlds.Count} scene(s)).");
		}

		/// <summary>The driver no longer goes with its scene, so it is destroyed here.</summary>
		private static void OnSceneUnloaded(Scene scene)
		{
			for (int i = worlds.Count - 1; i >= 0; i--)
			{
				if (worlds[i].Scene != scene)
				{
					continue;
				}
				if (worlds[i].Driver != null)
				{
					Object.Destroy(worlds[i].Driver.gameObject);
				}
				worlds.RemoveAt(i);
			}
		}

		/// <summary>Ticks between two hosted scenes' full steps, so they do not fall on one tick. Shares no factor with the usual intervals.</summary>
		private const uint StaggerTicks = 7;

		/// <summary>True on the ticks a hosted scene takes its full step: once every <see cref="SyncOnlyStepSeconds"/> s.</summary>
		internal static bool IsStepDue(uint tick, uint stagger, uint tickRate)
		{
			uint interval = (tickRate > 0u ? tickRate : 1u) * SyncOnlyStepSeconds;
			return (tick + stagger) % interval == 0u;
		}

		private static void Step()
		{
			// Nucleus synced moved colliders before its own step this tick; this finds nothing left to do unless something moved since.
			Physics.SyncTransforms();
			SceneTeleporter.PollAll();
			// CharacterContacts=Check: a few characters, kept out of contact pairs, asked for where the sync just put them.
			CharacterContacts.CheckSome();

			NetworkLoopManager loop = coreManager.NetworkLoopManager;
			for (int i = 0; i < worlds.Count; i++)
			{
				HostedWorld world = worlds[i];
				if (IsStepDue(loop.Tick, world.Stagger, loop.TickRate) && world.Physics.IsValid())
				{
					world.Physics.Simulate(loop.TickDelta);
				}
			}
		}

		/// <summary>Calls <see cref="Step"/> on each tick.</summary>
		private sealed class Stepper : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.LateFixedUpdate;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Step();
		}
	}
}
