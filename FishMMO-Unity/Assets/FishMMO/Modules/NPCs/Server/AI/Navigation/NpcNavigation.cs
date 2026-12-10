using FishMMO.Logging;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Which movement the scene server's NPCs run, chosen per process: the batched <see cref="NpcMovementSystem"/> over the
	/// low-level NavMesh API (the default), or Unity's NavMeshAgent crowd as a fallback that needs no rebuild.
	/// </summary>
	/// <remarks>
	/// Read once from the scene server's configuration by <see cref="AISystem"/> before its brain host starts
	/// (<see cref="UseNavWorldKey"/> = 0 falls back; <see cref="PathNodesPerSecondKey"/>, or the older
	/// <see cref="PathNodesPerTickKey"/>, sets the search budget), and taken
	/// by each host when it starts. Brains bound under one choice keep it for their pooled life only until their next
	/// preparation by a host that made the other.
	/// </remarks>
	public static class NpcNavigation
	{
		/// <summary>Configuration key: 1 (or missing) for the movement system, 0 for the NavMeshAgent crowd.</summary>
		public const string UseNavWorldKey = "NpcNavWorld";

		/// <summary>
		/// Configuration key, preferred: NavMesh nodes all path searches together may visit per second, spread over the
		/// network ticks of that second. Wins over <see cref="PathNodesPerTickKey"/> when both are set.
		/// </summary>
		public const string PathNodesPerSecondKey = "NpcPathNodesPerSecond";

		/// <summary>
		/// Configuration key, older: NavMesh nodes all path searches together may visit per network tick, whatever the
		/// tick rate. Honoured as a fixed per-tick budget when <see cref="PathNodesPerSecondKey"/> is not set.
		/// </summary>
		public const string PathNodesPerTickKey = "NpcPathNodesPerTick";

		/// <summary>
		/// The search budget when none is configured: a few typical searches in each thirtieth of a second, the same nodes
		/// per second at any tick rate.
		/// </summary>
		public const int DefaultPathNodesPerSecond = 122880;

		/// <summary>True to move NPCs with <see cref="NpcMovementSystem"/>; false for the NavMeshAgent crowd.</summary>
		public static bool UseNavWorld = true;

		/// <summary>NavMesh nodes all path searches together may visit per second, unless <see cref="PathNodesPerTick"/> is set.</summary>
		public static int PathNodesPerSecond = DefaultPathNodesPerSecond;

		/// <summary>
		/// A fixed per-tick budget from <see cref="PathNodesPerTickKey"/>, or 0 to derive the budget from
		/// <see cref="PathNodesPerSecond"/> and the tick rate.
		/// </summary>
		public static int PathNodesPerTick;

		/// <summary>
		/// NavMesh nodes all path searches together may visit per network tick of <paramref name="tickDelta"/> seconds: the
		/// configured per-tick budget when there is one, otherwise <see cref="PathNodesPerSecond"/> spread over the ticks of a
		/// second.
		/// </summary>
		public static int ResolvePathNodesPerTick(float tickDelta)
		{
			return PathNodesPerTick > 0 ? PathNodesPerTick : PathNodesPerTickFor(PathNodesPerSecond, tickDelta);
		}

		/// <summary>
		/// <paramref name="nodesPerSecond"/> spread over the ticks of a second at <paramref name="tickDelta"/>, rounded to the
		/// nearest node and at least 1; <see cref="DefaultPathNodesPerSecond"/> when <paramref name="nodesPerSecond"/> is not
		/// positive. Pure: the default is 4096 a tick at 30 ticks a second and 6144 at 20.
		/// </summary>
		public static int PathNodesPerTickFor(int nodesPerSecond, float tickDelta)
		{
			if (nodesPerSecond <= 0)
			{
				nodesPerSecond = DefaultPathNodesPerSecond;
			}
			int ticksPerSecond = FishMMO.Shared.TickTime.TicksPerSecond(tickDelta);
			int perTick = (int)((nodesPerSecond + (long)ticksPerSecond / 2) / ticksPerSecond);
			return perTick < 1 ? 1 : perTick;
		}

		private static bool logged;

		/// <summary>Writes which movement is in use to the log, once per process, with the path budget at <paramref name="tickDelta"/>.</summary>
		public static void LogChoiceOnce(float tickDelta)
		{
			if (logged)
			{
				return;
			}
			logged = true;
			Log.Info("NpcNavigation", UseNavWorld
				? $"NPC movement: batched NavWorld movement system (no NavMeshAgent crowd), {ResolvePathNodesPerTick(tickDelta)} path nodes per tick"
					+ (PathNodesPerTick > 0 ? $" (set per tick by {PathNodesPerTickKey})." : $" ({PathNodesPerSecond} per second).")
				: "NPC movement: NavMeshAgent crowd (fallback; set NpcNavWorld=1 for the movement system).");
		}
	}
}
