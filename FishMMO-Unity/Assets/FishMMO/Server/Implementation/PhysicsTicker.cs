using FishNet.Managing.Timing;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Handles ticking the physics simulation for a specific PhysicsScene using FishNet's TimeManager events.
	/// </summary>
	public class PhysicsTicker : MonoBehaviour
	{
		/// <summary>
		/// The physics scene to simulate.
		/// </summary>
		private PhysicsScene physicsScene;
		/// <summary>
		/// Reference to the TimeManager that provides simulation events.
		/// </summary>
		private TimeManager timeManager;
		/// <summary>This ticker's offset in the occasional step SyncOnly still takes, so hosted scenes take theirs on different ticks.</summary>
		private uint stagger;
		/// <summary>Tickers made so far, for <see cref="stagger"/>.</summary>
		private static uint tickersMade;

		/// <summary>
		/// Initializes the PhysicsTicker with the given physics scene and time manager.
		/// Subscribes to the OnPrePhysicsSimulation event.
		/// </summary>
		/// <param name="physicsScene">The physics scene to simulate.</param>
		/// <param name="timeManager">The time manager providing simulation events.</param>
		internal void InitializeOnce(PhysicsScene physicsScene, TimeManager timeManager)
		{
			if (timeManager != null)
			{
				this.timeManager = timeManager;
				// Subscribe to pre-physics simulation event to manually tick the physics scene.
				this.timeManager.OnPrePhysicsSimulation += TimeManager_OnPrePhysicsSimulation;
				this.physicsScene = physicsScene;
				stagger = tickersMade++;
			}
		}

		/// <summary>
		/// Unity OnDestroy callback. Unsubscribes from the OnPrePhysicsSimulation event and clears references.
		/// </summary>
		void OnDestroy()
		{
			if (this.timeManager != null)
			{
				this.timeManager.OnPrePhysicsSimulation -= TimeManager_OnPrePhysicsSimulation;
				this.timeManager = null;
			}
		}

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

		/// <summary>The tick the last sync ran on: one sync serves every hosted scene.</summary>
		private static uint lastSyncTick = uint.MaxValue;

		/// <summary>
		/// Sets the mode from the SceneServer.cfg value PhysicsStep: "SyncOnly" skips the step; anything else, or nothing,
		/// is Simulate.
		/// </summary>
		public static StepMode Configure(string value)
		{
			Mode = string.Equals(value?.Trim(), nameof(StepMode.SyncOnly), System.StringComparison.OrdinalIgnoreCase) ? StepMode.SyncOnly : StepMode.Simulate;
			FishMMO.Shared.SceneTeleporter.PollWithoutPhysics = Mode == StepMode.SyncOnly;
			return Mode;
		}

		/// <summary>
		/// Advances this scene's physics before the tick's physics phase, as <see cref="Mode"/> says.
		/// </summary>
		/// <param name="deltaTime">The time step for the simulation.</param>
		void TimeManager_OnPrePhysicsSimulation(float deltaTime)
		{
			if (Mode == StepMode.Simulate)
			{
				physicsScene.Simulate(deltaTime);
				return;
			}
			uint tick = timeManager.LocalTick;
			if (tick != lastSyncTick)
			{
				lastSyncTick = tick;
				Physics.SyncTransforms();
				FishMMO.Shared.SceneTeleporter.PollAll();
				// CharacterContacts=Check: a few characters, kept out of contact pairs, asked for where the sync just put them.
				FishMMO.Shared.CharacterContacts.CheckSome();
			}
			uint interval = (timeManager.TickRate > 0 ? timeManager.TickRate : 1u) * SyncOnlyStepSeconds;
			if ((tick + stagger) % interval == 0u)
			{
				physicsScene.Simulate(deltaTime);
			}
		}
	}
}