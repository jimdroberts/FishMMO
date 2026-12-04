using FishMMO.Logging;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Which movement the scene server's NPCs run, chosen per process: the batched <see cref="NpcMovementSystem"/> over the
	/// low-level NavMesh API (the default), or Unity's NavMeshAgent crowd as a fallback that needs no rebuild.
	/// </summary>
	/// <remarks>
	/// Read once from the scene server's configuration by <see cref="AISystem"/> before its brain host starts
	/// (<see cref="UseNavWorldKey"/> = 0 falls back; <see cref="PathNodesPerTickKey"/> sets the search budget), and taken
	/// by each host when it starts. Brains bound under one choice keep it for their pooled life only until their next
	/// preparation by a host that made the other.
	/// </remarks>
	public static class NpcNavigation
	{
		/// <summary>Configuration key: 1 (or missing) for the movement system, 0 for the NavMeshAgent crowd.</summary>
		public const string UseNavWorldKey = "NpcNavWorld";

		/// <summary>Configuration key: NavMesh nodes all path searches together may visit per network tick.</summary>
		public const string PathNodesPerTickKey = "NpcPathNodesPerTick";

		/// <summary>The search budget when none is configured: a few typical searches a tick.</summary>
		public const int DefaultPathNodesPerTick = 4096;

		/// <summary>True to move NPCs with <see cref="NpcMovementSystem"/>; false for the NavMeshAgent crowd.</summary>
		public static bool UseNavWorld = true;

		/// <summary>NavMesh nodes all path searches together may visit per network tick.</summary>
		public static int PathNodesPerTick = DefaultPathNodesPerTick;

		private static bool logged;

		/// <summary>Writes which movement is in use to the log, once per process.</summary>
		public static void LogChoiceOnce()
		{
			if (logged)
			{
				return;
			}
			logged = true;
			Log.Info("NpcNavigation", UseNavWorld
				? $"NPC movement: batched NavWorld movement system (no NavMeshAgent crowd), {PathNodesPerTick} path nodes per tick."
				: "NPC movement: NavMeshAgent crowd (fallback; set NpcNavWorld=1 for the movement system).");
		}
	}
}
