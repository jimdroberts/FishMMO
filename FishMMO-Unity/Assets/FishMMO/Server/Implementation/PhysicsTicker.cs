using FishMMO.Logging;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// How the server advances its hosted scenes' physics. Every instance is loaded into its own physics scene
	/// (<c>UnitySceneLoader.LocalPhysicsEnabled</c>), and nothing here steps a scene any more. What is left is the mode the
	/// configuration asks for (<see cref="Configure"/>, <see cref="Mode"/>).
	/// </summary>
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
			/// <para>
			/// Not available: <see cref="Configure"/> keeps <see cref="Simulate"/> when this is asked for.
			/// </para>
			/// </summary>
			SyncOnly,
		}

		/// <summary>Seconds between the full steps each hosted scene still takes in <see cref="StepMode.SyncOnly"/>.</summary>
		public const int SyncOnlyStepSeconds = 5;

		/// <summary>The mode for every hosted scene. Set once at server start (<see cref="Configure"/>).</summary>
		public static StepMode Mode { get; private set; } = StepMode.Simulate;

		/// <summary>
		/// Sets the mode from the SceneServer.cfg value PhysicsStep. The mode is always <see cref="StepMode.Simulate"/>:
		/// "SyncOnly" is logged and not taken, and teleporters keep their trigger callbacks
		/// (<see cref="FishMMO.Shared.SceneTeleporter.PollWithoutPhysics"/> stays false).
		/// </summary>
		public static StepMode Configure(string value)
		{
			if (string.Equals(value?.Trim(), nameof(StepMode.SyncOnly), System.StringComparison.OrdinalIgnoreCase))
			{
				_ = Log.Warning("PhysicsTicker", "PhysicsStep=SyncOnly is not available. Running Simulate.");
			}
			Mode = StepMode.Simulate;
			FishMMO.Shared.SceneTeleporter.PollWithoutPhysics = false;
			return Mode;
		}
	}
}