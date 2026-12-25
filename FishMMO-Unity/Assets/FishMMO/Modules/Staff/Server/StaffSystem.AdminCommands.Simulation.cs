using System;
using System.Collections.Generic;
using System.Globalization;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/admin simulate &lt;count&gt;</c> and <c>/admin simclear</c>: simulated players for stress tests. Each is the
	/// "Simulated Player" NPC (SimulatedPlayerBuilder): a humanoid that keeps walking around where it was placed, streamed to
	/// every viewer under the PLAYER observer classification, so it costs a viewer what a player would (transform updates,
	/// broadcasts, the player visibility and byte budgets) and costs this server the simulation of a moving character.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Modes, for bandwidth tests: <c>walk</c> (the default) wanders; <c>combat</c> splits them into two teams that fight
	/// with real combat NPCs' kits and brains, so casts, projectiles, combat reports, buffs and health bars are in the
	/// traffic; a radius spreads them out to test streaming range and the per-viewer budgets instead of one dense crowd;
	/// <c>chat</c> has each say a line in local chat every 20 to 40 s, as a talkative player would.
	/// </para>
	/// <para>
	/// What they do not load: a client connection each (login, its own reconcile stream, encryption). That is a separate,
	/// external bot-client test.
	/// </para>
	/// <para>
	/// Spawned the way a boss spawns its adds: from the network manager's pool, moved into the admin's scene, brain prepared
	/// on the NavMesh at its spot (its home, which it wanders around), then spawned. Capped per command and per server so a
	/// typo cannot spawn a server to death. Listed in the staff console with every other /admin command.
	/// </para>
	/// </remarks>
	public partial class StaffSystem
	{
		private const string SimulatedPlayerPrefabName = "Simulated Player";
		private const int MaxSimulatedPlayersPerCommand = 200;
		private const int MaxSimulatedPlayers = 2000;
		private const float SimulatedPlayerSpawnRadius = 25f;
		private const int MinSimulatedSpawnRadius = 5;
		private const int MaxSimulatedSpawnRadius = 1000;
		/// <summary>Seconds before a fallen combat simulated player is replaced, so a fight keeps its numbers.</summary>
		private const double SimulatedRespawnSeconds = 6.0;
		/// <summary>How often the teams are paired up, the dead counted and the chatter run.</summary>
		private const double SimulatedUpkeepSeconds = 1.0;
		private const float SimulatedChatMinSeconds = 20f;
		private const float SimulatedChatMaxSeconds = 40f;

		internal enum SimulatedActivity { Walk, Combat }

		/// <summary>What a batch of simulated players does: how they behave, how far out they stand, whether they talk.</summary>
		internal sealed class SimulatedSettings
		{
			public SimulatedActivity Activity = SimulatedActivity.Walk;
			public float Radius = SimulatedPlayerSpawnRadius;
			public bool Chat;

			/// <summary>
			/// Whether they count as players for waking NPCs: slot parking wakes and parks NPCs around them and brains near
			/// them run as near a player (AddedViewers). Off by default, so a plain run measures the players alone.
			/// </summary>
			public bool Wake;

			/// <summary>
			/// Whether they are connected players (StaffSystem.ConnectedSimulation): player characters on the players' step,
			/// driven by input this server writes for them each tick. Off by default: walking NPC players.
			/// </summary>
			public bool Connected;

			/// <summary>
			/// Whether each connected player is a client's (linked; connected only): a Nucleus client of its own in this process
			/// controls it, sends its input and receives its state (<see cref="LoadHarness.HarnessClients"/>).
			/// </summary>
			public bool Linked;

			/// <summary>
			/// Whether the server and those clients take turns (stepped; linked only), so the server's ticks are timed with the
			/// processor to themselves (<see cref="SteppedFrames"/>).
			/// </summary>
			public bool Stepped;

			/// <summary>
			/// Copies of the scene the players are dealt across (copies:N, connected only): the admin's own and N - 1 stacked
			/// copies the run opens, each with its own physics scene and NPCs, the way a scene server hosts instances.
			/// </summary>
			public int Copies = 1;

			/// <summary>
			/// Leaves out the run's own counting of every message by type and player (lean): it runs on the main thread, and its
			/// time counts as the server's. The report then has no traffic by type; the transport's totals stay.
			/// </summary>
			public bool Lean;

			/// <summary>
			/// Server switches to compare within the run (ab:Name=first/second, as often as wanted; timed runs only): its slices take
			/// turns with all the first values and all the second (<see cref="SwitchTrial"/>).
			/// </summary>
			public readonly List<(string Name, string First, string Second)> Compared = new List<(string, string, string)>();

			/// <summary>
			/// Where the players gather (at:x/y/z), instead of round whoever asked: a place decides much of what a crowd costs,
			/// so runs are only comparable on the same one.
			/// </summary>
			public Vector3? At;

			internal string DescribeCompared(bool second) =>
				string.Join(" ", Compared.ConvertAll(c => $"{c.Name}={(second ? c.Second : c.First)}"));

			public string Describe() =>
				$"{(Connected ? (Activity == SimulatedActivity.Combat ? "connected players, walking and casting at each other" : "connected players, walking") : Activity == SimulatedActivity.Combat ? "combat, two teams" : "walking")}, within {Radius:0} m{(At.HasValue ? FormattableString.Invariant($" of {At.Value.x:0.#}/{At.Value.y:0.#}/{At.Value.z:0.#}") : string.Empty)}{(Linked ? ", each with a client of its own" : string.Empty)}{(Stepped ? ", taking turns with the server" : string.Empty)}{(Chat ? ", chatting" : string.Empty)}{(Wake ? ", waking NPCs" : string.Empty)}{(Copies > 1 ? $", dealt across {Copies} copies of the scene" : string.Empty)}{(Lean ? ", traffic not counted by type" : string.Empty)}{(Compared.Count > 0 ? $", comparing {DescribeCompared(false)} with {DescribeCompared(true)}" : string.Empty)}";
		}

		/// <summary>One simulated player the upkeep looks after: its team, its chatter, its replacement when it falls.</summary>
		private sealed class SimulatedMember
		{
			public NetworkSystemObject Instance;
			public NPC Npc;
			public AIController Ai;
			public SimulatedSettings Settings;
			public int Number;
			public int Team;
			public Vector3 Origin;
			public Scene Scene;
			public SimulationRun Run;
			public double NextChatAt;
			public double DiedAt = -1.0;
		}

		/// <summary>A real combat NPC's ability kit and brain, which a combat simulated player borrows.</summary>
		private sealed class SimulatedCombatKit
		{
			public AIArchetypeTemplate Archetype;
			public List<CachedScriptableObject> Abilities;
		}

		private readonly List<SimulatedMember> simulatedMembers = new List<SimulatedMember>();
		private List<SimulatedCombatKit> simulatedCombatKits;
		private int simulatedNumber;
		private double nextSimulatedUpkeepAt;

		private static readonly string[] SimulatedChatLines =
		{
			"Anyone heading to the market?",
			"Watch the ridge, there are wolves about.",
			"Selling iron ore, fair price.",
			"Has anyone seen the ferryman?",
			"Need one more for the crypt.",
			"The smith is out of nails again.",
			"Fine weather for the road.",
			"Who left the gate open?",
			"Looking for a guild that raids.",
			"Mind the bridge, it creaks.",
			"Bring torches, the mine is dark.",
			"Thanks for the heal, friend.",
		};

		private const int MaxSimulationRunSeconds = 3600;

		/// <summary>
		/// Seconds after the window opens that the load is given to settle before the worst frame counts: the new players'
		/// first visibility passes, their observers and spawns going out. At most a quarter of the run.
		/// </summary>
		private const double LoadSettleSeconds = 10.0;

		/// <summary>The settle time for a run of this length: <see cref="LoadSettleSeconds"/>, at most a quarter of the run.</summary>
		internal static double SettleSecondsFor(double runSeconds) => Math.Max(0.0, Math.Min(LoadSettleSeconds, runSeconds * 0.25));

		private readonly List<NetworkSystemObject> simulatedPlayers = new List<NetworkSystemObject>();

		/// <summary>A timed stress run: its simulated players, and what is measured over exactly its window.</summary>
		private sealed class SimulationRun
		{
			public IPlayerCharacter Admin;
			public string AdminName;
			public string SceneName;
			/// <summary>Where the players gathered.</summary>
			public Vector3 Middle;
			public readonly List<NetworkSystemObject> Spawned = new List<NetworkSystemObject>();
			public double StartedAt;
			public double EndsAt;
			public int Seconds;
			public SimulatedSettings Settings;
			/// <summary>The comparison of switches under way, or null, and the values they had before it.</summary>
			public SwitchTrial Trial;
			public List<string> SwitchesBefore;
			/// <summary>Combat upkeep and chatter over the window: pairings made, deaths, replacements, chat lines said.</summary>
			public long Pairings, Deaths, Respawns, ChatLines;
			public int RealPlayersAtStart;
			/// <summary>
			/// The transport's running payload totals at the window's start (<c>TransportManager.TotalBytesSent</c> and
			/// <c>TotalBytesReceived</c>): every packet sent or received, resends and arrivals included.
			/// </summary>
			public long BytesSentAtStart, BytesReceivedAtStart;
			/// <summary>The packet transform's totals each way when the window opened; meaningful when the server has one.</summary>
			public PacketTrafficTotals PacketsSentAtStart, PacketsReceivedAtStart;
			/// <summary>What was on the wire when the window opened; null when the transport does not count it.</summary>
			public FishMMO.Server.Implementation.TransportWireTotals? WireAtStart;
			/// <summary>Player-ticks scheduled, and those at the idle send interval, at the start.</summary>
			public long PlayerTicksAtStart, IdleTicksAtStart;
			/// <summary>The character motor's query counters at the start (KinematicCharacterMotor.Stat*): steps, overlaps, sweeps, ground sweeps, raycasts, other.</summary>
			public long[] MotorStatsAtStart;
			/// <summary>Batched player steps, the calls to each controller, and how the attribute steps ended, at the start (<see cref="ControllerStats"/>).</summary>
			public long[] ControllerStatsAtStart;
			/// <summary>Ability objects and rewound hit checks at the start (<see cref="FightStats"/>).</summary>
			public long[] FightStatsAtStart;
			/// <summary>Combat's timed parts when the window opened (<see cref="CombatPartClock"/>, on for the window).</summary>
			public long[] CombatPartsAtStart;
			/// <summary>Hit claims granted and refused, and casts held or cancelled for missing input, when the window opened.</summary>
			public long HitClaimsGrantedAtStart, HitClaimsRefusedAtStart, HitClaimsAgreedAtStart, BlankCastTicksAtStart, BlankCastCancelsAtStart;
			/// <summary>Main-thread time per tick phase when the window opened (TickPhaseClock running totals).</summary>
			public TickPhaseClock.Snapshot TickPhasesAtStart;
			public FishMMO.Server.Implementation.NetworkLaneLoop.Times LaneTimesAtStart;
			/// <summary>Process CPU time at the window's start; null where it cannot be read.</summary>
			public TimeSpan? CpuAtStart;
			/// <summary>Cast and ability-object messages kept from observers out of range, at the start (<see cref="CombatEffectAudience.FilteredOut"/>).</summary>
			public long CombatFilteredAtStart;
			public ServerTrafficBreakdown Breakdown;
			/// <summary>Every packet's bytes over the run, for the compression estimate and its training sample.</summary>
			public PacketCompressionSampler Compression;
			/// <summary>
			/// Seconds the batch took to spawn before the window opened (the ramp, SimulatedSpawnRamp); none of it is measured.
			/// </summary>
			public double RampSeconds;
			/// <summary>False until the first frame after the window opened has passed: that frame's delta timed spawn work.</summary>
			public bool FrameTimingStarted;
			public int Frames;
			public double FrameSeconds;
			/// <summary>The worst frame since the load settled (<see cref="SettlesAt"/>); before that, the load's worst.</summary>
			public double LongestFrame;
			/// <summary>Garbage collections counted so far (per generation), to say whether the worst frame had one.</summary>
			public int Gc0, Gc1, Gc2;
			/// <summary>When the last frame was timed, and the server's tick then.</summary>
			public double LastFrameAt;
			/// <summary>Real seconds spent between stepped frames until then, and since the load settled.</summary>
			public double HeldAtLastFrame, SteppedHeldSeconds;
			/// <summary>How long each stepped frame since the load settled took, in milliseconds.</summary>
			public readonly List<float> SteppedFrameTimes = new List<float>();
			public uint LastFrameTick;
			/// <summary>Frames after the load that ran more than one tick because the server had fallen behind, and the most ticks one ran.</summary>
			public int CatchUpFrames;
			public int MostTicksInFrame;
			/// <summary>Which generation collected in the worst frame; -1 for none.</summary>
			public int WorstFrameGcGeneration = -1;
			/// <summary>
			/// When the load is taken as over (<see cref="LoadSettleSeconds"/> after the window opened): the worst frame and the
			/// longest visibility pass start counting again from here, so a load-time spike is reported apart from the steady state.
			/// </summary>
			public double SettlesAt;
			/// <summary>True once <see cref="SettlesAt"/> has passed and the load's worst numbers have been set aside.</summary>
			public bool Settled;
			/// <summary>Seconds after the window opened that the load was given to settle.</summary>
			public double SettleSeconds;
			/// <summary>The worst frame, its GC, and the longest visibility pass while the load settled.</summary>
			public double LoadLongestFrame;
			public int LoadWorstFrameGcGeneration = -1;
			public double LoadLongestPass;
			/// <summary>Frames after the load in which a collection ran, and the longest of them (seconds): what a collection costs a frame.</summary>
			public int GcFrames;
			public double LongestGcFrame;
		}

		private SimulationRun simulationRun;

		/// <summary>What the run's combat effects cost: the cast and ability-object messages kept from observers out of range.</summary>
		/// <param name="run">The run, with its counter at the window's start.</param>
		/// <param name="seconds">The window's length.</param>
		/// <returns>The report's combat effects line.</returns>
		private static string DescribeCombatEffects(SimulationRun run, double seconds)
		{
			long combatFiltered = CombatEffectAudience.FilteredOut - run.CombatFilteredAtStart;
			return ObserverStreamingPolicy.CombatEffectRange > 0f
				? $"Combat effects: {combatFiltered / seconds:0.0}/s cast and ability-object messages kept from observers beyond {ObserverStreamingPolicy.CombatEffectRange:0} m."
				: "Combat effects: sent to every observer (ObserverCombatEffectRange 0).";
		}

		/// <summary>The ability objects' spawns, steps and step time (microseconds), then the rewound hit checks, so far.</summary>
		/// <returns>The counters, in the order <see cref="DescribeFight"/> reads them.</returns>
		private static long[] FightStats() => new[]
		{
			AbilityObject.ServerObjectsSpawned,
			AbilityObject.ServerObjectSteps,
			(long)(AbilityObject.ServerStepMilliseconds * 1000.0),
			RewoundBodies.Queries,
			RewoundBodies.Placements,
			RewoundBodies.Declined,
			LagCompensationRegistry.RewindsOpened,
		};

		/// <summary>The ability objects' line of a run's report.</summary>
		/// <param name="atStart">The counters at the window's start (<see cref="FightStats"/>).</param>
		/// <param name="seconds">The window's length.</param>
		/// <returns>The line.</returns>
		private static string DescribeFight(long[] atStart, double seconds)
		{
			if (atStart == null || seconds <= 0.0)
			{
				return "Ability objects: not measured.";
			}
			long[] now = FightStats();
			long steps = now[1] - atStart[1];
			double milliseconds = (now[2] - atStart[2]) / 1000.0;
			return $"Ability objects: {now[0] - atStart[0]} objects spawned, {steps} steps " +
				$"({steps / seconds:0} a second), {(steps > 0 ? milliseconds * 1000.0 / steps : 0.0):0.0} us each, {milliseconds / seconds:0.00} ms of every second. " +
				$"Rewound hit checks: {now[3] - atStart[3]} by stand-ins ({(double)(now[4] - atStart[4]) / Math.Max(1L, now[3] - atStart[3]):0.00} placed each), " +
				$"{now[5] - atStart[5]} declined; {now[6] - atStart[6]} rewinds moved characters ({(now[6] - atStart[6]) / seconds:0.0} a second, two physics syncs each).";
		}

		/// <summary>
		/// This process's CPU time (user + system, all threads). Linux: /proc/self/stat, because the IL2CPP player's
		/// <c>Process.TotalProcessorTime</c> throws NotSupportedException ("file handle duplication"). Elsewhere the
		/// Process API, guarded. False when neither works.
		/// </summary>
		private static bool TryReadProcessCpuTime(out TimeSpan cpu)
		{
			cpu = TimeSpan.Zero;
			try
			{
				const string StatPath = "/proc/self/stat";
				if (System.IO.File.Exists(StatPath))
				{
					// Fields after the command name, which is in parentheses and may contain spaces: state is field 3,
					// utime 14 and stime 15, in clock ticks (USER_HZ, 100 on Linux x86-64 and arm64).
					string stat = System.IO.File.ReadAllText(StatPath);
					string[] fields = stat.Substring(stat.LastIndexOf(')') + 2).Split(' ');
					long ticks = long.Parse(fields[14 - 3], CultureInfo.InvariantCulture) + long.Parse(fields[15 - 3], CultureInfo.InvariantCulture);
					cpu = TimeSpan.FromSeconds(ticks / 100.0);
					return true;
				}
				cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private IEnumerable<OperatorCommand> BuildAdminSimulationCommands()
		{
			return new List<OperatorCommand>
			{
				new OperatorCommand
				{
					Name = "simulate", Aliases = new[] { "simplayers", "bots" }, Category = "Testing",
					Summary = "Spawns simulated players: walk/combat, radius, chat, wake. Timed: traffic and CPU report; 0 with seconds only measures.",
					Arguments = "count:Integer;seconds:Integer?;mode:Choice=walk,combat?;radius:Integer?;chat:Choice=chat?;wake:Choice=wake?",
					Run = SpawnSimulatedPlayers,
				},
				new OperatorCommand
				{
					Name = "simclear", Aliases = new[] { "clearsim", "clearbots" }, Category = "Testing",
					Summary = "Removes every simulated player on this scene server.",
					Run = (c, a) => ClearSimulatedPlayers(c),
				},
			};
		}

		private void SpawnSimulatedPlayers(IPlayerCharacter character, string arguments)
		{
			StartSimulation(character, arguments, character.GameObject.scene, character.Transform.position, character.CharacterName);
		}

		/// <summary>
		/// Runs a simulate command (the same arguments as /admin simulate) in <paramref name="scene"/>, spawning around
		/// <paramref name="origin"/>. <paramref name="character"/> is who hears the replies and the report, or null when
		/// the run was requested without a player (<see cref="PollSimulationRequest"/>): everything then goes to the log.
		/// </summary>
		private void StartSimulation(IPlayerCharacter character, string arguments, Scene scene, Vector3 origin, string requester)
		{
			string[] words = (arguments ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
			if (words.Length < 1 || !int.TryParse(words[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int requested))
			{
				Reply(character, $"Give a count, 1 to {MaxSimulatedPlayersPerCommand}, and optionally seconds: /admin simulate 50 120. 0 with seconds only measures.");
				return;
			}
			if (!TryParseSimulationOptions(words, out int seconds, out SimulatedSettings settings, out string problem))
			{
				Reply(character, problem);
				return;
			}
			if (settings.Connected && (settings.Chat || settings.Wake))
			{
				Reply(character, "Connected players walk or fight: no chat or wake with connected.");
				return;
			}
			if (settings.Stepped && FishMMO.Server.Implementation.NetworkLaneBuilder.Loop == null)
			{
				Reply(character, "stepped needs a server with more than one network lane (NetworkLanes).");
				return;
			}
			if (settings.Copies > 1 && !settings.Connected)
			{
				Reply(character, "copies:N is for connected players: add connected.");
				return;
			}
			origin = settings.At ?? origin;
			string switchProblem = CheckComparedSwitches(settings);
			if (switchProblem != null)
			{
				Reply(character, switchProblem);
				return;
			}
			string countProblem = CheckSimulateCount(requested, seconds);
			if (countProblem != null)
			{
				Reply(character, countProblem);
				return;
			}
			if (seconds > 0 && (simulationRun != null || simulationRunPending))
			{
				Reply(character, simulationRun != null
					? $"A timed run is already measuring ({simulationRun.EndsAt - SteppedFrames.NowSeconds:0} s left). /admin simclear ends it early."
					: "A timed run's players are still spawning. /admin simclear stops it.");
				return;
			}
			PruneSimulatedPlayers();
			// Measure only: a timed run with nothing spawned, for the players already connected (bot clients, say).
			bool measureOnly = requested == 0;
			int count = measureOnly ? 0 : settings.Connected
				? Mathf.Min(requested, MaxConnectedPerCommand, MaxConnectedSimulated - ConnectedSimulatedCount)
				: Mathf.Min(requested, MaxSimulatedPlayersPerCommand, MaxSimulatedPlayers - simulatedPlayers.Count);
			if (!measureOnly && count <= 0)
			{
				Reply(character, $"This server already runs {(settings.Connected ? ConnectedSimulatedCount : simulatedPlayers.Count)} {(settings.Connected ? "connected" : "simulated")} players, the most allowed. /admin simclear removes them.");
				return;
			}

			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			if (networkManager == null)
			{
				Reply(character, "This server has no network manager to measure.");
				return;
			}
			AIBrainHost host = null;
			NetworkSystemObject prefab = null;
			// Nothing spawns in a measure-only run, so it needs neither the brain host nor the prefab.
			if (!measureOnly && settings.Connected)
			{
				string harnessProblem = PrepareConnectedHarness(networkManager);
				if (harnessProblem == null && settings.Linked)
				{
					harnessProblem = PrepareLinkedClients(networkManager);
				}
				if (harnessProblem == null && settings.Activity == SimulatedActivity.Combat)
				{
					harnessProblem = PrepareConnectedFight(networkManager);
				}
				if (harnessProblem != null)
				{
					Reply(character, harnessProblem);
					return;
				}
			}
			else if (!measureOnly)
			{
				if (!AIBrainHost.TryGet(networkManager, out host) || host.Catalogue == null)
				{
					Reply(character, "This server has no AI brain host; simulated players cannot walk.");
					return;
				}
				prefab = FindSimulatedPlayerPrefab(host.Catalogue);
				if (prefab == null)
				{
					Reply(character, $"No '{SimulatedPlayerPrefabName}' prefab in the brain catalogue. Build it: Dashboard -> Maintenance -> Testing -> Build simulated player.");
					return;
				}
			}

			if (pendingSpawns != null)
			{
				Reply(character, $"Still spawning the last batch ({pendingSpawns.Remaining} to go). /admin simclear stops it.");
				return;
			}
			SimulationRun run = seconds > 0 ? new SimulationRun
			{
				Admin = character,
				AdminName = requester,
				SceneName = scene.name,
				Middle = origin,
				Seconds = seconds,
				Settings = settings,
			} : null;
			pendingSpawns = new PendingSimulatedSpawns
			{
				Admin = character,
				AdminName = requester,
				Requested = requested,
				Total = count,
				Remaining = count,
				QueuedAt = SteppedFrames.NowSeconds,
				Origin = origin,
				Scene = scene,
				Run = run,
				NetworkManager = networkManager,
				Host = host,
				Prefab = prefab,
				Settings = settings,
			};
			pendingSpawns.Scenes.Add(scene);
			if (!measureOnly && settings.Copies > 1)
			{
				OpenHarnessCopies(networkManager, scene, settings.Copies - 1, pendingSpawns);
				Reply(character, $"Opening {settings.Copies - 1} more cop{(settings.Copies == 2 ? "y" : "ies")} of '{scene.name}' first; spawning starts once they are in.");
			}
			if (run != null)
			{
				simulationRunPending = true;
			}
			Reply(character, measureOnly
				? $"Measure-only run: {seconds} s over the connected players, nothing spawned."
				: $"Spawning {count} simulated player(s), {settings.Describe()}, over about {SimulatedSpawnRamp.RampSeconds(count):0.0} s" +
					$"{(run != null ? $"; the {seconds} s measurement starts the frame after the last is in" : string.Empty)}.");
		}

		/// <summary>
		/// The count's rule: 1 or more spawns that many; 0 is a measure-only run, so it needs a run length. Null when the
		/// count is usable, otherwise why it is not.
		/// </summary>
		/// <remarks>
		/// A measure-only run (<c>/admin simulate 0 600</c>) is the report without the simulated players: the traffic and
		/// CPU of whoever is connected, which is how a run of external bot clients is measured.
		/// </remarks>
		/// <param name="requested">The count typed.</param>
		/// <param name="seconds">The run length parsed after it (0 untimed).</param>
		internal static string CheckSimulateCount(int requested, int seconds)
		{
			if (requested < 0)
			{
				return $"Give how many to spawn, 1 to {MaxSimulatedPlayersPerCommand}, or 0 with a run length to measure only: /admin simulate 0 600.";
			}
			if (requested == 0 && seconds <= 0)
			{
				return "A count of 0 spawns nothing and only measures, so it needs a run length: /admin simulate 0 600.";
			}
			return null;
		}

		/// <summary>Simulated players still to spawn, on the ramp's schedule, and what to do when they are all in.</summary>
		private sealed class PendingSimulatedSpawns
		{
			public IPlayerCharacter Admin;
			public string AdminName;
			public int Requested;
			/// <summary>How many the batch spawns in all (after the caps); the ramp's schedule runs over this.</summary>
			public int Total;
			public int Remaining;
			public int Spawned;
			/// <summary>When the command queued the batch: the ramp's clock starts here.</summary>
			public double QueuedAt;
			/// <summary>When the last spawn went in; the window opens on the next frame, so the batch's spawn work is not in it.</summary>
			public double AllInAt = -1.0;
			public Vector3 Origin;
			public Scene Scene;
			public SimulationRun Run;
			public CoreManager NetworkManager;
			public AIBrainHost Host;
			public NetworkSystemObject Prefab;
			public SimulatedSettings Settings;
			/// <summary>The scenes the players are dealt across, in turn: the admin's, then any copies the run opened.</summary>
			public readonly List<Scene> Scenes = new List<Scene>();
			/// <summary>Copies asked for and not loaded yet; spawning waits for them.</summary>
			public int CopiesLoading;
		}

		private PendingSimulatedSpawns pendingSpawns;
		/// <summary>True while a timed run's players are still spawning (no second run may start).</summary>
		private bool simulationRunPending;

		/// <summary>
		/// When each simulated player of a batch spawns: at a steady rate from the command on, a frame at most taking a
		/// couple, so a crowd arrives over seconds the way real players would instead of in one frame. Pure, for the tests.
		/// </summary>
		/// <remarks>
		/// A spawn is one body's whole arrival: a pooled (or, the first time, instantiated) humanoid, its brain placed on the
		/// NavMesh, its spawn message to every viewer, and with <c>wake</c> the NPCs around it woken. Five a frame (100 in a
		/// third of a second) left 50-66 ms worst frames at the start of runs on a 16.7 ms budget, and the wake bodies' NPC
		/// wakes all came within that third of a second. 50 a second is under one a frame at the 60 Hz tick, so 100 take 2 s and the 200 a
		/// command allows 4 s; a constant rate rather than a fixed ramp length, because it is the cost per frame that matters
		/// and a big batch must not squeeze more into each frame. The per-frame cap only bounds the catch-up after a hitch.
		/// </remarks>
		internal static class SimulatedSpawnRamp
		{
			/// <summary>Spawns a second, on average; see the remarks.</summary>
			public const double SpawnsPerSecond = 50.0;

			/// <summary>The most one frame spawns, however far behind the schedule a long frame left the batch.</summary>
			public const int MaxSpawnsPerFrame = 2;

			/// <summary>Seconds from the first spawn of <paramref name="count"/> to the last on schedule (the first goes at once).</summary>
			public static double RampSeconds(int count)
			{
				return count <= 1 ? 0.0 : (count - 1) / SpawnsPerSecond;
			}

			/// <summary>
			/// How many to spawn this frame: the batch's schedule at <paramref name="elapsedSeconds"/> since it was queued (the
			/// first at once, then one every 1/<see cref="SpawnsPerSecond"/> s), less what is already started, capped per frame.
			/// </summary>
			/// <param name="total">The batch's size.</param>
			/// <param name="started">Spawns already tried (a failed try counts: its turn is used).</param>
			/// <param name="elapsedSeconds">Seconds since the batch was queued.</param>
			public static int SpawnsDue(int total, int started, double elapsedSeconds)
			{
				if (total <= 0 || started >= total)
				{
					return 0;
				}
				double scheduled = 1.0 + Math.Floor(Math.Max(0.0, elapsedSeconds) * SpawnsPerSecond);
				int due = scheduled >= total ? total : (int)scheduled;
				int now = due - started;
				return now <= 0 ? 0 : now > MaxSpawnsPerFrame ? MaxSpawnsPerFrame : now;
			}
		}

		/// <summary>
		/// Each frame: spawns what the ramp has due of a pending batch. The frame after the last is in it finishes the batch
		/// (and opens its run's window), so the window holds none of the batch's spawn work.
		/// </summary>
		/// <remarks>Allocates nothing itself; only the spawns do.</remarks>
		private void SpawnPendingSimulatedPlayers()
		{
			PendingSimulatedSpawns batch = pendingSpawns;
			if (batch == null)
			{
				return;
			}
			if (batch.NetworkManager == null || !batch.Scene.IsValid() || !batch.Scene.isLoaded)
			{
				Reply(batch.Admin, "The simulation's scene is gone; its spawning stopped.");
				CancelPendingSimulatedSpawns();
				if (batch.Run != null)
				{
					// A timed batch's players were only ever for its run, whose window never opened: they go with it.
					DespawnRunPlayers(batch.Run, batch.NetworkManager);
				}
				return;
			}
			if (batch.CopiesLoading > 0)
			{
				if (SteppedFrames.NowSeconds - batch.QueuedAt > HarnessCopyLoadSeconds)
				{
					Reply(batch.Admin, $"{batch.CopiesLoading} scene cop{(batch.CopiesLoading == 1 ? "y" : "ies")} did not load in {HarnessCopyLoadSeconds:0} s; the simulation stopped.");
					CancelPendingSimulatedSpawns();
					CloseHarnessCopies();
				}
				return;
			}
			StartStepping(batch);
			if (batch.Remaining > 0)
			{
				double now = SteppedFrames.NowSeconds;
				int due = SimulatedSpawnRamp.SpawnsDue(batch.Total, batch.Total - batch.Remaining, now - batch.QueuedAt);
				for (int i = 0; i < due && batch.Remaining > 0; ++i)
				{
					batch.Remaining--;
					int number = ++simulatedNumber;
					// Dealt across the copies in turn (only the admin's scene without copies:N).
					Scene target = batch.Scenes.Count > 1 ? batch.Scenes[number % batch.Scenes.Count] : batch.Scene;
					if (!target.IsValid() || !target.isLoaded)
					{
						continue;
					}
					if (batch.Settings.Connected
						? SpawnConnectedPlayer(batch.NetworkManager, target, batch.Origin, batch.Settings, number, batch.Run)
						: SpawnSimulatedMember(batch.NetworkManager, batch.Host, batch.Prefab, target, batch.Origin, batch.Settings, number, number % 2, batch.Run) != null)
					{
						batch.Spawned++;
					}
				}
				if (batch.Remaining == 0)
				{
					// This frame holds the last spawns; the window opens next frame.
					batch.AllInAt = now;
				}
				return;
			}
			if (WaitForLinkedClients(batch))
			{
				return;
			}
			pendingSpawns = null;
			simulationRunPending = false;
			FinishSpawning(batch);
		}

		/// <summary>
		/// Stops a batch still spawning (a clear, shutdown, or its scene gone): nothing more of it spawns and its run never
		/// opens. What it already spawned is in <see cref="simulatedPlayers"/>, for the caller to despawn.
		/// </summary>
		private void CancelPendingSimulatedSpawns()
		{
			StopStepping();
			pendingSpawns = null;
			simulationRunPending = false;
		}

		/// <summary>
		/// Despawns a run's simulated players and stops looking after them, and closes a scene copy opened for the run
		/// (<see cref="OpenAnchorCopy"/>). Allocates nothing.
		/// </summary>
		private void DespawnRunPlayers(SimulationRun run, CoreManager networkManager)
		{
			StopStepping();
			SendConnectedPlayersOff(run);
			// Connected players leave over the next frames (ReleaseLeavingPlayers), a few milliseconds' worth a frame.
			if (run.Settings == null || !run.Settings.Connected)
			{
				foreach (NetworkSystemObject n in run.Spawned)
				{
					if (IsSpawned(n) && networkManager != null)
					{
						PersistentPool.Despawn(networkManager, n);
					}
					simulatedPlayers.Remove(n);
				}
			}
			for (int i = simulatedMembers.Count - 1; i >= 0; --i)
			{
				if (simulatedMembers[i].Run == run)
				{
					simulatedMembers.RemoveAt(i);
				}
			}
			// Copies close once no connected player is left playing in them; those still leaving hold the unload back.
			if (ConnectedSimulatedCount == 0)
			{
				CloseHarnessCopies();
			}
		}

		/// <summary>The batch is all in: starts its timed run, or reports the spawn.</summary>
		private void FinishSpawning(PendingSimulatedSpawns batch)
		{
			IPlayerCharacter character = batch.Admin;
			CoreManager networkManager = batch.NetworkManager;
			SimulationRun run = batch.Run;
			Scene scene = batch.Scene;
			int spawned = batch.Spawned;
			int requested = batch.Requested;
			int seconds = run != null ? run.Seconds : 0;
			// The ramp as it ran: queued to the last spawn (0 when nothing spawned).
			double ramp = batch.AllInAt >= 0.0 ? batch.AllInAt - batch.QueuedAt : 0.0;
			if (run != null)
			{
				/* The window opens only now, the frame after the last spawn: none of the ramp's spawn frames are in the
				 * measurement, and UpdateSimulationRun leaves out this frame's own delta (it timed the frame before). */
				run.RampSeconds = ramp;
				run.FrameTimingStarted = false;
				run.StartedAt = SteppedFrames.NowSeconds;
				run.EndsAt = run.StartedAt + seconds;
				run.SettleSeconds = SettleSecondsFor(seconds);
				run.SettlesAt = run.StartedAt + run.SettleSeconds;
				run.RealPlayersAtStart = NetworkLanes.ConnectionCount(networkManager);
				run.BytesSentAtStart = NetworkLanes.TotalBytesSent(networkManager);
				run.BytesReceivedAtStart = NetworkLanes.TotalBytesReceived(networkManager);
				GamePacketTransform.TryGetTotals(networkManager, out run.PacketsSentAtStart, out run.PacketsReceivedAtStart, out _);
				run.WireAtStart = FishMMO.Server.Implementation.TransportWireTotals.TryRead(out var wireAtStart) ? wireAtStart : null;
				run.MotorStatsAtStart = MotorStats();
				run.ControllerStatsAtStart = ControllerStats();
				run.FightStatsAtStart = FightStats();
				BeginConnectedWindow(run);
				CombatPartClock.Enabled = true;
				run.CombatPartsAtStart = CombatPartClock.Snapshot();
				run.HitClaimsGrantedAtStart = AbilityController.HitClaimsGranted;
				run.HitClaimsAgreedAtStart = AbilityController.HitClaimsAgreed;
				run.TickPhasesAtStart = TickPhaseClock.Capture();
				run.LaneTimesAtStart = FishMMO.Server.Implementation.NetworkLaneBuilder.Loop?.Capture() ?? default;
				run.HitClaimsRefusedAtStart = AbilityController.HitClaimsRefused;
				run.BlankCastTicksAtStart = AbilityController.BlankCastTicks;
				run.BlankCastCancelsAtStart = AbilityController.BlankCastCancels;
				run.PlayerTicksAtStart = sceneServer.ScheduledPlayerTicks;
				run.IdleTicksAtStart = sceneServer.IdleIntervalPlayerTicks;
				run.CpuAtStart = TryReadProcessCpuTime(out TimeSpan cpuNow) ? cpuNow : (TimeSpan?)null;
				run.Gc0 = GC.CollectionCount(0);
				run.Gc1 = GC.CollectionCount(1);
				run.Gc2 = GC.CollectionCount(2);
				ObserverStreamingRegistry.ResetLongestPass();
				run.CombatFilteredAtStart = CombatEffectAudience.FilteredOut;
				if (run.Settings == null || !run.Settings.Lean)
				{
					run.Breakdown = ServerTrafficBreakdown.BeginWindow(networkManager);
					run.Compression = new PacketCompressionSampler();
					run.Compression.Start(networkManager);
				}
				simulationRun = run;
				Reply(character, $"Measuring {spawned} simulated player(s) for {seconds} s (spawned over {ramp:0.0} s, not measured); the report follows here and in the server log. /admin simclear ends it early.");
				// The profiling watcher keys on "s simulation run of": keep that wording.
				_ = Log.Info("SceneServerSystem", $"{batch.AdminName} started a {seconds} s simulation run of {spawned} ({run.Settings.Describe()}) in '{scene.name}', spawned over {ramp:0.0} s before the window.");
				return;
			}
			string capped = spawned < requested ? $" (asked for {requested}; at most {MaxSimulatedPlayersPerCommand} a command and {MaxSimulatedPlayers} in all)" : string.Empty;
			Reply(character, $"Spawned {spawned} simulated player(s) over {ramp:0.0} s, {batch.Settings.Describe()}{capped}. {simulatedPlayers.Count} running on this server.");
			_ = Log.Info("SceneServerSystem", $"{batch.AdminName} spawned {spawned} simulated players in '{scene.name}' over {ramp:0.0} s; {simulatedPlayers.Count} running.");
		}

		/// <summary>One simulated player, spawned as a boss spawns an add; rolled back into the pool if anything interrupts it.</summary>
		private static bool TrySpawnSimulatedPlayer(CoreManager networkManager, AIBrainHost host, NetworkSystemObject prefab, Scene scene, Vector3 position, Quaternion rotation, SimulatedCombatKit kit, out NetworkSystemObject instance)
		{
			instance = PersistentPool.GetPooledInstantiated(prefab, position, rotation, scene);
			if (instance == null)
			{
				return false;
			}
			bool completed = false;
			try
			{
				SceneManager.MoveGameObjectToScene(instance.gameObject, scene);
				NPC npc = instance.GetComponent<NPC>();
				if (npc != null)
				{
					/* The kit is set on every spawn, not only a combat one: the instance comes from a pool, and a walker must
					 * not keep the kit a fighter left on it. Equipped when the spawn starts it on the server. */
					NPC authored = prefab.GetComponent<NPC>();
					List<CachedScriptableObject> abilities = kit != null ? kit.Abilities : authored != null ? authored.Abilities : null;
					npc.Abilities = abilities != null ? new List<CachedScriptableObject>(abilities) : new List<CachedScriptableObject>();
					// Warped onto the NavMesh at its spot, which becomes the home it wanders around; a fighter thinks as its kit's NPC does.
					host.Prepare(npc, position, kit?.Archetype);
				}
				completed = PersistentPool.Spawn(instance, null, scene);
			}
			finally
			{
				if (!completed)
				{
					if (IsSpawned(instance))
					{
						PersistentPool.Despawn(networkManager, instance);
					}
					else
					{
						AIBrainHost.RetireBrainOf(networkManager, instance);
						PersistentPool.StorePooledInstantiated(instance);
					}
					instance = null;
				}
			}
			return completed;
		}

		private void ClearSimulatedPlayers(IPlayerCharacter character)
		{
			// A batch still spawning stops here: what it already spawned is despawned below.
			CancelPendingSimulatedSpawns();
			if (simulationRun != null)
			{
				FinishSimulationRun(early: true);
			}
			int removed = DespawnSimulatedPlayers();
			Reply(character, removed > 0 ? $"Removed {removed} simulated player(s)." : "No simulated players are running on this server.");
			if (removed > 0)
			{
				_ = Log.Info("SceneServerSystem", $"{character.CharacterName} removed {removed} simulated players.");
			}
		}

		/// <summary>Despawns every simulated player this server spawned (also on shutdown). Returns how many.</summary>
		private int DespawnSimulatedPlayers()
		{
			CancelPendingSimulatedSpawns();
			if (simulationRun != null)
			{
				// Shutting down mid-run: the report is logged with what was measured so far.
				FinishSimulationRun(early: true);
			}
			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			// Connected players first, all at once: their input hook comes off before their bodies go back to the pool.
			int removed = ReleaseConnectedPlayers();
			foreach (NetworkSystemObject instance in simulatedPlayers)
			{
				/* Only this command spawns the prefab, so a spawned instance in the list is still one of ours even if it died
				 * and came back from the pool. */
				if (IsSpawned(instance) && networkManager != null)
				{
					PersistentPool.Despawn(networkManager, instance);
					removed++;
				}
			}
			simulatedPlayers.Clear();
			simulatedMembers.Clear();
			CloseHarnessCopies();
			if (AddedViewers.Source == wakingViewerCollector)
			{
				AddedViewers.Source = null;
			}
			return removed;
		}

		/// <summary>Each frame: the run's frame timing, and its end on the second.</summary>
		private void UpdateSimulationRun()
		{
			SpawnPendingSimulatedPlayers();
			UpkeepSimulatedMembers();
			ReleaseLeavingPlayers();
			UnloadClosingCopies();
			SimulationRun run = simulationRun;
			if (run == null)
			{
				return;
			}
			if (!run.FrameTimingStarted)
			{
				/* The window opened in this very call, and this delta timed the frame before it (the batch's last spawns):
				 * frame timing starts with the next one. */
				run.FrameTimingStarted = true;
				run.LastFrameAt = MonotonicClock.NowSeconds;
				run.HeldAtLastFrame = SteppedFrames.HeldSeconds;
				run.LastFrameTick = ServerTick();
				return;
			}
			/* Timed here from one call to the next: the engine's delta is capped, so a long freeze would read as a short one. What
			 * has been collected and ticked since the last call belongs to this same stretch. */
			double timedAt = MonotonicClock.NowSeconds, held = SteppedFrames.HeldSeconds;
			double heldSeconds = held - run.HeldAtLastFrame;
			double frameSeconds = timedAt - run.LastFrameAt - heldSeconds;
			run.LastFrameAt = timedAt;
			run.HeldAtLastFrame = held;
			double now = SteppedFrames.NowSeconds;
			uint tick = ServerTick();
			int ticks = unchecked((int)(tick - run.LastFrameTick));
			run.LastFrameTick = tick;
			run.Frames++;
			run.FrameSeconds += frameSeconds;
			int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
			int collected = gc2 != run.Gc2 ? 2 : gc1 != run.Gc1 ? 1 : gc0 != run.Gc0 ? 0 : -1;
			run.Gc0 = gc0;
			run.Gc1 = gc1;
			run.Gc2 = gc2;
			if (!run.Settled && now >= run.SettlesAt)
			{
				// The load is over: its worst frame and longest visibility pass are set aside, and both count afresh from here.
				run.Settled = true;
				run.LoadLongestFrame = run.LongestFrame;
				run.LoadWorstFrameGcGeneration = run.WorstFrameGcGeneration;
				run.LoadLongestPass = ObserverStreamingRegistry.LongestPassMilliseconds;
				run.LongestFrame = 0.0;
				run.WorstFrameGcGeneration = -1;
				ObserverStreamingRegistry.ResetLongestPass();
			}
			if (run.Settled && SteppedFrames.IsOn)
			{
				run.SteppedFrameTimes.Add((float)(1000.0 * frameSeconds));
				run.SteppedHeldSeconds += heldSeconds;
			}
			UpdateSwitchTrial(run, now);
			if (frameSeconds > run.LongestFrame)
			{
				run.LongestFrame = frameSeconds;
				run.WorstFrameGcGeneration = collected;
			}
			if (run.Settled && collected >= 0)
			{
				run.GcFrames++;
				run.LongestGcFrame = Math.Max(run.LongestGcFrame, frameSeconds);
			}
			if (run.Settled && ticks > 1)
			{
				run.CatchUpFrames++;
				run.MostTicksInFrame = Math.Max(run.MostTicksInFrame, ticks);
			}
			if (AbortConnectedRunOnLongFrame(run, frameSeconds))
			{
				return;
			}
			if (now >= run.EndsAt)
			{
				FinishSimulationRun(early: false);
			}
		}

		/// <summary>
		/// The packets each way over the run as the packet transform passed them: how many, the reliable share, and the bytes
		/// after compression when the build compresses.
		/// </summary>
		private static string DescribePackets(SimulationRun run, CoreManager networkManager, double seconds, int players)
		{
			if (networkManager == null || !GamePacketTransform.TryGetTotals(networkManager, out PacketTrafficTotals sent, out PacketTrafficTotals received, out bool compressing))
			{
				return "Packets: not counted (the server runs no packet transform).";
			}
			long sentPackets = sent.Packets - run.PacketsSentAtStart.Packets;
			long sentReliable = sent.ReliablePackets - run.PacketsSentAtStart.ReliablePackets;
			long sentGame = sent.GameBytes - run.PacketsSentAtStart.GameBytes;
			long sentTransport = sent.TransportBytes - run.PacketsSentAtStart.TransportBytes;
			long receivedPackets = received.Packets - run.PacketsReceivedAtStart.Packets;
			long receivedGame = received.GameBytes - run.PacketsReceivedAtStart.GameBytes;
			long receivedTransport = received.TransportBytes - run.PacketsReceivedAtStart.TransportBytes;
			string text = $"Packets: {sentPackets / seconds:0} out/s ({sentPackets / seconds / players:0.0} per real player, " +
				$"{(sentPackets > 0 ? 100.0 * sentReliable / sentPackets : 0.0):0}% reliable, avg {sentGame / (double)Math.Max(1, sentPackets):0} B), " +
				$"{receivedPackets / seconds:0} in/s (avg {receivedGame / (double)Math.Max(1, receivedPackets):0} B)";
			if (!compressing)
			{
				return text + "; compression off (no trained tables in this build).";
			}
			return text + $"; after compression {sentTransport / seconds / 1000.0:0.0} kB/s out ({SavedPercent(sentGame, sentTransport)} saved), " +
				$"{receivedTransport / seconds / 1000.0:0.0} kB/s in ({SavedPercent(receivedGame, receivedTransport)} saved).";
		}

		/// <summary>What the run really put on the network, from the QUIC library's own totals.</summary>
		private static string DescribeWire(SimulationRun run, double seconds, int players)
		{
			return run.WireAtStart.HasValue && FishMMO.Server.Implementation.TransportWireTotals.TryRead(out var now)
				? FishMMO.Server.Implementation.TransportWireTotals.Describe(run.WireAtStart.Value, now, seconds, players)
				: "On the wire: not counted (this transport offers no totals).";
		}

		/// <summary>The share compression saved, e.g. "7.1%", or "-" with nothing counted.</summary>
		private static string SavedPercent(long gameBytes, long transportBytes)
		{
			return gameBytes > 0 ? $"{100.0 * (gameBytes - transportBytes) / gameBytes:0.0}%" : "-";
		}

		/// <summary>
		/// Ends the timed run: measures, despawns its simulated players, and reports to the admin (when still online) and the
		/// log. Traffic is this scene server's packet payloads both ways, counted by its transport manager, per player connected.
		/// </summary>
		private void FinishSimulationRun(bool early)
		{
			SimulationRun run = simulationRun;
			simulationRun = null;
			if (run == null)
			{
				return;
			}
			EndSwitchTrial(run);
			double seconds = Math.Max(1.0, SteppedFrames.NowSeconds - run.StartedAt);
			string cpuText = run.CpuAtStart.HasValue && TryReadProcessCpuTime(out TimeSpan cpuEnd)
				? $"{100.0 * (cpuEnd - run.CpuAtStart.Value).TotalSeconds / seconds:0}% of one core"
				: "unavailable on this platform";
			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			int players = Math.Max(1, networkManager != null ? NetworkLanes.ConnectionCount(networkManager) : run.RealPlayersAtStart);

			/* Packet payloads as the transport manager hands them to its transports and takes them back, resends and
			 * arrivals included. Not the wire: the transport's own framing, encryption, QUIC, UDP and IP headers are on top.
			 * Upload is what the players send (inputs, acks), which counts against the same monthly cap when the host bills
			 * both directions. */
			long sentBytes = networkManager != null ? NetworkLanes.TotalBytesSent(networkManager) - run.BytesSentAtStart : 0;
			long receivedBytes = networkManager != null ? NetworkLanes.TotalBytesReceived(networkManager) - run.BytesReceivedAtStart : 0;
			long claimsGranted = AbilityController.HitClaimsGranted - run.HitClaimsGrantedAtStart;
			long claimsRefused = AbilityController.HitClaimsRefused - run.HitClaimsRefusedAtStart;
			long claimsAgreed = AbilityController.HitClaimsAgreed - run.HitClaimsAgreedAtStart;
			long blankCastTicks = AbilityController.BlankCastTicks - run.BlankCastTicksAtStart;
			long blankCastCancels = AbilityController.BlankCastCancels - run.BlankCastCancelsAtStart;
			long playerTicks = sceneServer.ScheduledPlayerTicks - run.PlayerTicksAtStart;
			long idleTicks = sceneServer.IdleIntervalPlayerTicks - run.IdleTicksAtStart;
			var summary = new List<string>();
			string full = run.Breakdown != null ? run.Breakdown.FinishWindow(6, summary) : string.Empty;
			var compressionSummary = new List<string>();
			string compressionSample = run.Compression != null ? run.Compression.Finish(compressionSummary) : string.Empty;

			int alive = 0;
			foreach (NetworkSystemObject n in run.Spawned)
			{
				alive += IsSpawned(n) ? 1 : 0;
			}
			var lines = new List<string>
			{
				$"Simulation {(early ? "ended early" : "done")}{DescribeConnectedAbort(run)}: {run.Spawned.Count} simulated ({alive} still up; {run.Settings?.Describe()}), {players} real player(s), {seconds:0} s in '{run.SceneName}', round {run.Middle.x:0}/{run.Middle.y:0}/{run.Middle.z:0}.",
				$"Window: opened the frame after the last spawn (spawned over {run.RampSeconds:0.0} s, not measured); every rate, the CPU and the frame times below cover only the {seconds:0} s after it, and the worst frame only what follows the first {run.SettleSeconds:0} s (the load settling).",
				$"Simulated activity: {run.Pairings} pairings, {run.Deaths} fell, {run.Respawns} replaced; {run.ChatLines} chat lines ({run.ChatLines / seconds:0.00}/s).",
				$"Server egress (packet payloads, before the transport's own framing and headers): {sentBytes / seconds / 1000.0:0.0} kB/s; per real player {sentBytes / seconds / players / 1000.0:0.00} kB/s.",
				$"Server ingress (packet payloads, before the transport's own framing and headers): {receivedBytes / seconds / 1000.0:0.0} kB/s; per real player {receivedBytes / seconds / players / 1000.0:0.00} kB/s.",
				DescribePackets(run, networkManager, seconds, players),
				DescribeWire(run, seconds, players),
				$"Server CPU: {cpuText}; frames avg {1000.0 * run.FrameSeconds / Math.Max(1, run.Frames):0.0} ms, {DescribeWorstFrames(run)}; {DescribeCatchUp(run.Settled, run.CatchUpFrames, run.MostTicksInFrame)}.",
				FishMMO.Server.Implementation.ServerTickPhaseMeter.Describe(
					TickPhaseClock.Between(run.TickPhasesAtStart, TickPhaseClock.Capture()), seconds) + ".",
				DescribeLanes(run),
				$"Worst frame{(run.Settled ? " after load" : " (the load never settled)")}: {(run.WorstFrameGcGeneration >= 0 ? $"a gen-{run.WorstFrameGcGeneration} GC ran in it" : "no GC")}; " +
					$"{(run.GcFrames > 0 ? $"{run.GcFrames} frames after load ran a collection, the longest {1000.0 * run.LongestGcFrame:0.0} ms" : "no collection after load")} ({(UnityEngine.Scripting.GarbageCollector.isIncremental ? "incremental" : "stop-the-world")} GC); longest visibility pass {ObserverStreamingRegistry.LongestPassMilliseconds:0.0} ms" +
					$"{(run.Settled ? $" (load: {run.LoadLongestPass:0.0} ms{(run.LoadWorstFrameGcGeneration >= 0 ? $", a gen-{run.LoadWorstFrameGcGeneration} GC in its worst frame" : string.Empty)})" : string.Empty)}; " +
					$"{NetworkLanes.StartedSystemCount(networkManager)} networked systems started in this process.",
				$"Players on the idle send interval {(playerTicks > 0 ? 100.0 * idleTicks / playerTicks : 0):0}% of the time.",
				DescribeMotorQueries(run.MotorStatsAtStart),
				DescribeControllerSleep(run.ControllerStatsAtStart),
				DescribeFight(run.FightStatsAtStart, seconds),
				CombatPartClock.Describe(run.CombatPartsAtStart, CombatPartClock.Snapshot(), seconds),
				KinematicCharacterController.MotorQueryShadow.Describe() ?? "Batch shadow: off (SceneServer.cfg MotorQueryShadowEveryTicks).",
				// Granted = a hit the owner saw that the server's own rewound sweep had not made; refused = outside what it could have seen.
				$"Hit claims: {claimsAgreed} agreed (the server had made the hit), {claimsGranted} granted, {claimsRefused} refused; casts held for late input on {blankCastTicks} tick(s), {blankCastCancels} cancelled for input that never came.",
				$"Byte budget {(ObserverStreamingPolicy.ByteBudget > 0 ? $"{ObserverStreamingPolicy.ByteBudget} B/s per viewer" : "off")}; last pass left out {ObserverStreamingRegistry.LastPassByteEvicted}, slowed {ObserverStreamingRegistry.LastPassByteSlowed}.",
			};
			if (run.Settings != null && run.Settings.Stepped)
			{
				lines.Insert(1, DescribeStepped(run.SteppedFrameTimes, 1000.0 / networkManager.NetworkLoopManager.TickRate, run.SteppedHeldSeconds));
			}
			// Timed for the window only.
			CombatPartClock.Enabled = false;
			if (run.Settings != null && run.Settings.Compared.Count > 0)
			{
				lines.Add(run.Trial != null
					? run.Trial.Describe(run.Settings.DescribeCompared(false), run.Settings.DescribeCompared(true))
					: "Switches compared: the load never settled.");
			}
			string checkLine = ServerSwitches.DescribeChecks();
			if (checkLine != null)
			{
				lines.Add(checkLine);
			}
			lines.AddRange(compressionSummary);
			lines.Add(DescribeCombatEffects(run, seconds));
			lines.Add("Game data: all connections, the busiest connections, then per player by kind (top):");
			lines.AddRange(summary);

			AddConnectedLines(run, seconds, lines);
			// Removed here so a timed run leaves nothing behind; any untimed simulated players stay.
			DespawnRunPlayers(run, networkManager);
			lines.Add($"Removed the run's {alive} simulated player(s).");

			_ = Log.Info("SceneServerSystem", $"Simulation run by {run.AdminName}:\n" + string.Join("\n", lines) + "\n" + full + compressionSample);
			IPlayerCharacter admin = run.Admin;
			if (admin != null && admin.NetworkObject != null && admin.IsSpawned)
			{
				foreach (string line in lines)
				{
					Reply(admin, line.Length <= ChatBroadcast.MaxTextLength ? line : line.Substring(0, ChatBroadcast.MaxTextLength));
				}
			}
		}

		/// <summary>The batched player steps so far, then the calls to each controller, then the attribute steps by outcome.</summary>
		private static long[] ControllerStats()
		{
			long[] calls = CharacterPredictionController.BatchedCalls;
			long[] outcomes = CharacterAttributeController.StageSleepOutcomes;
			var stats = new long[1 + calls.Length + outcomes.Length];
			stats[0] = CharacterPredictionController.BatchedSteps;
			calls.CopyTo(stats, 1);
			outcomes.CopyTo(stats, 1 + calls.Length);
			return stats;
		}

		/// <summary>How often each controller after the motor was called on a batched player step (a sleeping one is not), and what kept the attributes awake.</summary>
		private static string DescribeControllerSleep(long[] atStart)
		{
			long[] now = ControllerStats();
			long steps = atStart != null ? now[0] - atStart[0] : 0;
			if (steps <= 0)
			{
				return "Controllers after the motor: no batched steps.";
			}
			var text = new System.Text.StringBuilder($"Controllers called per batched step ({steps} steps):");
			IReadOnlyList<IPredictableController> controllers = CharacterPredictionController.BatchedControllers;
			int calls = CharacterPredictionController.BatchedCalls.Length;
			for (int i = 0; i < controllers.Count && i < calls; i++)
			{
				long called = now[1 + i] - atStart[1 + i];
				if (called > 0)
				{
					text.Append($" {controllers[i].GetType().Name} {(double)called / steps:0.000};");
				}
			}
			text.Append(" attribute steps ended:");
			for (int i = 0; i < (int)CharacterAttributeController.StageSleepOutcome.Count; i++)
			{
				long count = now[1 + calls + i] - atStart[1 + calls + i];
				if (count > 0)
				{
					text.Append($" {(CharacterAttributeController.StageSleepOutcome)i} {count};");
				}
			}
			text[text.Length - 1] = '.';
			return text.ToString();
		}

		/// <summary>The character motor's query counters, in the order the report reads them.</summary>
		private static long[] MotorStats() => new long[]
		{
			KinematicCharacterController.KinematicCharacterMotor.StatSteps,
			KinematicCharacterController.KinematicCharacterMotor.StatOverlaps,
			KinematicCharacterController.KinematicCharacterMotor.StatSweeps,
			KinematicCharacterController.KinematicCharacterMotor.StatGroundSweeps,
			KinematicCharacterController.KinematicCharacterMotor.StatRaycasts,
			KinematicCharacterController.KinematicCharacterMotor.StatOther,
			MotorStepBatch.Batches,
			MotorStepBatch.ParallelSteps,
			MotorStepBatch.MainSteps,
			MotorStepBatch.Faults,
			(long)(MotorStepBatch.Milliseconds * 1000.0),
			ObserverStreamingRegistry.ParallelRankedViewers,
			ObserverStreamingRegistry.MainRankedViewers,
			ObserverStreamingRegistry.RankFaults,
			HitPoseBatch.Batches,
			HitPoseBatch.Steps,
			HitPoseBatch.Faults,
			MotorStepBatch.PrepareTicks,
			MotorStepBatch.WhileSteppingTicks,
			MotorStepBatch.WaitTicks,
			MotorStepBatch.AfterTicks,
		};

		/// <summary>Physics queries per character step during the run, by kind: what batching the motor's queries would batch.</summary>
		private static string DescribeMotorQueries(long[] atStart)
		{
			long[] now = MotorStats();
			long steps = atStart != null ? now[0] - atStart[0] : 0;
			if (steps <= 0)
			{
				return "Motor queries: no character steps.";
			}
			double per(int i) => (double)(now[i] - atStart[i]) / steps;
			long batches = now[6] - atStart[6];
			string batching = batches > 0
				? $" Motors {MotorStepBatch.Mode}: {batches} batches, {(now[10] - atStart[10]) / 1000.0 / batches:0.000} ms each; {now[7] - atStart[7]} stepped on the workers, {now[8] - atStart[8]} kept on the main thread, {now[9] - atStart[9]} faults.{DescribeMotorWait(atStart, now, batches)}"
				: $" Motors {MotorStepBatch.Mode}.";
			return $"Motor queries per character step ({steps} steps): {per(1) + per(2) + per(3) + per(4) + per(5):0.00} in all; overlaps {per(1):0.00}, sweeps {per(2):0.00}, ground sweeps {per(3):0.00}, raycasts {per(4):0.00}, controller {per(5):0.00}.{batching}{DescribeRanking(atStart, now)}";
		}

		/// <summary>
		/// The main thread's share of a parallel motor pass, per batch: preparing, the work run while the workers step, waiting
		/// on them, and the motors kept on the main thread after them. Only the waiting could be given to other work.
		/// </summary>
		private static string DescribeMotorWait(long[] atStart, long[] now, long batches)
		{
			double ms(int i) => (now[i] - atStart[i]) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / batches;
			return now.Length > 20 && batches > 0
				? $" Main thread per batch: preparing {ms(17):0.000} ms, alongside the workers {ms(18):0.000} ms, waiting {ms(19):0.000} ms, after them {ms(20):0.000} ms."
				: "";
		}

		/// <summary>Where the visibility pass ranked its viewers during the run: on the job workers or on the main thread.</summary>
		private static string DescribeRanking(long[] atStart, long[] now)
		{
			long workers = now[11] - atStart[11], main = now[12] - atStart[12], faults = now[13] - atStart[13];
			string ranking = workers + main > 0
				? $" Visibility ranking ({(ObserverStreamingPolicy.ParallelRanking ? "parallel" : "main thread")}): {workers} viewers ranked on the workers, {main} on the main thread, {faults} faults."
				: "";
			long poseBatches = now[14] - atStart[14], poseSteps = now[15] - atStart[15], poseFaults = now[16] - atStart[16];
			return poseBatches > 0
				? $"{ranking} Hit poses: {poseSteps} stepped on the workers in {poseBatches} batches, {poseFaults} faults."
				: ranking;
		}

		/// <summary>What the lanes' shared steps took in the run's window, the waiting for each other told apart.</summary>
		private static string DescribeLanes(SimulationRun run)
		{
			FishMMO.Server.Implementation.NetworkLaneLoop lanes = FishMMO.Server.Implementation.NetworkLaneBuilder.Loop;
			return lanes == null
				? "Network lanes: one, on the main thread."
				: lanes.Describe(run.LaneTimesAtStart, lanes.Capture(), TickPhaseClock.Between(run.TickPhasesAtStart, TickPhaseClock.Capture()).NetworkTicks) + ".";
		}

		/// <summary>The server's tick now; 0 without a network manager.</summary>
		private uint ServerTick()
		{
			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			return networkManager != null ? networkManager.NetworkLoopManager.Tick : 0u;
		}

		/// <summary>Whether a networked object is spawned: its systems started.</summary>
		private static bool IsSpawned(NetworkSystemObject instance) => instance != null && instance.FirstSystem != null && instance.FirstSystem.IsStarted;

		/// <summary>Whether the server fell behind its ticks after the load: a frame that runs several is making up for lost time.</summary>
		internal static string DescribeCatchUp(bool settled, int frames, int mostTicks) =>
			!settled ? "catching up not counted (the load never settled)"
			: frames == 0 ? "never had to catch up"
			: $"caught up in {frames} frames (at most {mostTicks} ticks in one)";

		/// <summary>The run's worst frames: after the load settled, and the load's own worst beside it.</summary>
		private static string DescribeWorstFrames(SimulationRun run) =>
			DescribeWorstFrames(run.Settled, run.SettleSeconds, run.LongestFrame, run.LoadLongestFrame);

		/// <summary>
		/// "worst X ms after load (from S s in; the load's worst Y ms)", or, when the run ended before the load settled, the
		/// worst over the whole run marked as such. Times in seconds.
		/// </summary>
		internal static string DescribeWorstFrames(bool settled, double settleSeconds, double steadyWorst, double loadWorst)
		{
			return settled
				? $"worst {1000.0 * steadyWorst:0.0} ms after load (counted from {settleSeconds:0} s in; the load's worst {1000.0 * loadWorst:0.0} ms)"
				: $"worst {1000.0 * steadyWorst:0.0} ms, all of it in the load (the run ended within the first {settleSeconds:0} s)";
		}

		/// <summary>
		/// Reads what follows the count, in any order: up to two numbers (the run's seconds, 0 for untimed, then the radius in
		/// metres) and the words <c>walk</c>, <c>combat</c>, <c>chat</c>, <c>wake</c>, <c>connected</c>, <c>linked</c>, <c>stepped</c>, <c>copies:N</c>, <c>at:x/y/z</c>, <c>lean</c> and <c>ab:Name=first/second</c>.
		/// </summary>
		internal static bool TryParseSimulationOptions(string[] words, out int seconds, out SimulatedSettings settings, out string problem)
		{
			seconds = 0;
			settings = new SimulatedSettings();
			problem = null;
			int numbers = 0;
			for (int i = 1; i < words.Length; ++i)
			{
				string word = words[i].ToLowerInvariant();
				if (int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
				{
					if (numbers == 0)
					{
						if (value < 0 || value > MaxSimulationRunSeconds)
						{
							problem = $"The run length must be 0 (untimed) to {MaxSimulationRunSeconds} seconds.";
							return false;
						}
						seconds = value;
					}
					else if (numbers == 1)
					{
						if (value < MinSimulatedSpawnRadius || value > MaxSimulatedSpawnRadius)
						{
							problem = $"The radius must be {MinSimulatedSpawnRadius} to {MaxSimulatedSpawnRadius} metres.";
							return false;
						}
						settings.Radius = value;
					}
					else
					{
						problem = SimulationUsage;
						return false;
					}
					numbers++;
					continue;
				}
				switch (word)
				{
					case "walk":
						settings.Activity = SimulatedActivity.Walk;
						break;
					case "combat":
					case "fight":
						settings.Activity = SimulatedActivity.Combat;
						break;
					case "chat":
						settings.Chat = true;
						break;
					case "wake":
						settings.Wake = true;
						break;
					case "connected":
						settings.Connected = true;
						break;
					case "linked":
						settings.Connected = true;
						settings.Linked = true;
						break;
					case "stepped":
						settings.Connected = true;
						settings.Linked = true;
						settings.Stepped = true;
						break;
					case "lean":
						settings.Lean = true;
						break;
					default:
						if (word.StartsWith("copies:", StringComparison.Ordinal) &&
							int.TryParse(word.Substring("copies:".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int copies))
						{
							if (copies < 1 || copies > MaxSimulationCopies)
							{
								problem = $"copies:N takes 1 to {MaxSimulationCopies}.";
								return false;
							}
							settings.Copies = copies;
							break;
						}
						if (word.StartsWith("at:", StringComparison.Ordinal))
						{
							string[] place = word.Substring("at:".Length).Split('/');
							if (place.Length != 3 || !TryParseMetres(place[0], out float x) || !TryParseMetres(place[1], out float y) || !TryParseMetres(place[2], out float z))
							{
								problem = "at:x/y/z is a place in the scene, in metres.";
								return false;
							}
							settings.At = new Vector3(x, y, z);
							break;
						}
						if (word.StartsWith("ab:", StringComparison.Ordinal))
						{
							int equals = word.IndexOf('='), slash = word.IndexOf('/');
							if (equals <= "ab:".Length || slash <= equals + 1 || slash == word.Length - 1)
							{
								problem = "ab:Name=first/second compares two values of a server switch.";
								return false;
							}
							settings.Compared.Add((word.Substring("ab:".Length, equals - "ab:".Length), word.Substring(equals + 1, slash - equals - 1), word.Substring(slash + 1)));
							break;
						}
						problem = SimulationUsage;
						return false;
				}
			}
			if (settings.Stepped && seconds <= 0)
			{
				problem = "stepped measures a timed run: give the run's seconds.";
				return false;
			}
			if (settings.Compared.Count > 0 && seconds <= 0)
			{
				problem = "ab: compares within a timed run: give the run's seconds.";
				return false;
			}
			return true;
		}

		/// <summary>A coordinate: a plain number no scene is too small for.</summary>
		private static bool TryParseMetres(string text, out float metres) =>
			float.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out metres) && Mathf.Abs(metres) <= 100_000f;

		/// <summary>Why a run's switches cannot be compared, or null when they can. Leaves them as they were.</summary>
		private static string CheckComparedSwitches(SimulatedSettings settings)
		{
			if (settings.Compared.Count > 0 && !SwitchTrial.TryReadMainThread(out _))
			{
				return "This system does not tell the main thread's processor time, so switches cannot be compared.";
			}
			foreach ((string name, string first, string second) in settings.Compared)
			{
				string before = ServerSwitches.Get(name);
				bool known = ServerSwitches.TrySet(name, first, out string problem) && ServerSwitches.TrySet(name, second, out problem);
				if (before != null)
				{
					ServerSwitches.TrySet(name, before, out _);
				}
				if (!known)
				{
					return problem;
				}
			}
			return null;
		}

		private static double MainThreadSeconds() => SwitchTrial.TryReadMainThread(out double seconds) ? seconds : 0.0;
		private static readonly Func<double> mainThreadSeconds = MainThreadSeconds;

		/// <summary>The next frame of the run's comparison, begun once the load has settled.</summary>
		private static void UpdateSwitchTrial(SimulationRun run, double now)
		{
			if (!run.Settled || run.Settings == null || run.Settings.Compared.Count == 0)
			{
				return;
			}
			if (run.Trial == null)
			{
				run.SwitchesBefore = run.Settings.Compared.ConvertAll(c => ServerSwitches.Get(c.Name));
				SimulatedSettings settings = run.Settings;
				run.Trial = new SwitchTrial(second =>
				{
					foreach ((string name, string one, string other) in settings.Compared)
					{
						ServerSwitches.TrySet(name, second ? other : one, out _);
					}
				});
			}
			run.Trial.Update(now, mainThreadSeconds);
		}

		/// <summary>Puts the compared switches back as the run found them, the last first (one may be named twice).</summary>
		private static void EndSwitchTrial(SimulationRun run)
		{
			for (int i = run.SwitchesBefore != null ? run.SwitchesBefore.Count - 1 : -1; i >= 0; --i)
			{
				ServerSwitches.TrySet(run.Settings.Compared[i].Name, run.SwitchesBefore[i], out _);
			}
			run.SwitchesBefore = null;
		}

		private const string SimulationUsage =
			"/admin simulate <count> [seconds, 0 untimed] [walk|combat] [radius m] [chat] [wake] [connected] [linked] [stepped] [copies:N] [at:x/y/z] [lean] [ab:Name=first/second], e.g. /admin simulate 100 120 combat 150 chat. wake: they wake NPCs as players do. connected: player characters on the players' step (up to 3000), their input written by the server, walking or casting; no connection each, so no traffic of their own. linked: connected, each with a real client in this process. stepped: linked, and the server and the clients take turns, so its ticks are timed with the processor to themselves (a server with more than one network lane). copies:N (connected only): the players dealt across this scene and N - 1 stacked copies of it the run opens and closes. at:x/y/z: they gather there instead of round you. lean: the traffic is not counted by message type, which costs main-thread time. ab: a timed run takes turns with two values of a server switch and reports what each costs the main thread.";

		/// <summary>
		/// A point on the NavMesh within the radius of the origin, the ground's height found by the NavMesh rather than
		/// assumed level with the admin. False when none of a few tries lands on it (open sea, say).
		/// </summary>
		private static bool TryPickSimulatedSpawnPoint(Vector3 origin, float radius, out Vector3 point)
		{
			float search = Mathf.Clamp(10f + radius * 0.2f, 10f, 200f);
			for (int attempt = 0; attempt < 6; ++attempt)
			{
				Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
				Vector3 candidate = origin + new Vector3(offset.x, 0f, offset.y);
				if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, search, AIController.LandAreas))
				{
					point = hit.position;
					return true;
				}
			}
			point = origin;
			return false;
		}

		/// <summary>
		/// The kits of the catalogue's combat NPCs (the "Enemy - " archetypes with abilities), one per archetype, found once.
		/// </summary>
		private List<SimulatedCombatKit> SimulatedCombatKits(AIBrainCatalogue catalogue)
		{
			if (simulatedCombatKits != null)
			{
				return simulatedCombatKits;
			}
			simulatedCombatKits = new List<SimulatedCombatKit>();
			if (catalogue == null)
			{
				return simulatedCombatKits;
			}
			foreach (AIBrainCatalogue.Entry entry in catalogue.Entries)
			{
				if (entry?.Prefab == null || entry.Archetype == null || !entry.Archetype.name.StartsWith("Enemy - ", StringComparison.Ordinal))
				{
					continue;
				}
				NPC authored = entry.Prefab.GetComponent<NPC>();
				if (authored == null || authored.Abilities == null || authored.Abilities.Count == 0 ||
					simulatedCombatKits.Exists(k => k.Archetype == entry.Archetype))
				{
					continue;
				}
				simulatedCombatKits.Add(new SimulatedCombatKit { Archetype = entry.Archetype, Abilities = authored.Abilities });
			}
			return simulatedCombatKits;
		}

		/// <summary>Spawns one simulated player with its batch's settings and starts looking after it. Null when it could not.</summary>
		private SimulatedMember SpawnSimulatedMember(CoreManager networkManager, AIBrainHost host, NetworkSystemObject prefab, Scene scene,
			Vector3 origin, SimulatedSettings settings, int number, int team, SimulationRun run)
		{
			if (!TryPickSimulatedSpawnPoint(origin, settings.Radius, out Vector3 position))
			{
				return null;
			}
			SimulatedCombatKit kit = null;
			if (settings.Activity == SimulatedActivity.Combat)
			{
				List<SimulatedCombatKit> kits = SimulatedCombatKits(host.Catalogue);
				// Roles spread across both teams: consecutive numbers alternate teams, so each team gets every role in turn.
				kit = kits.Count > 0 ? kits[(number / 2) % kits.Count] : null;
			}
			Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
			if (!TrySpawnSimulatedPlayer(networkManager, host, prefab, scene, position, rotation, kit, out NetworkSystemObject instance))
			{
				return null;
			}
			NPC npc = instance.GetComponent<NPC>();
			/* Aggression is the game's own way to strike a neutral: both teams are one faction, and the harm rule otherwise lets
			 * every blow land for nothing. Set either way, since a pooled instance may carry a fighter's. */
			if (npc != null && npc.TryGet(out IFactionController faction))
			{
				faction.TrySetAggression(settings.Activity == SimulatedActivity.Combat, out _);
			}
			SimulatedMember member = new SimulatedMember
			{
				Instance = instance,
				Npc = npc,
				Ai = instance.GetComponent<AIController>(),
				Settings = settings,
				Number = number,
				Team = team,
				Origin = origin,
				Scene = scene,
				Run = run,
				NextChatAt = SteppedFrames.NowSeconds + UnityEngine.Random.Range(1f, SimulatedChatMaxSeconds),
			};
			simulatedPlayers.Add(instance);
			run?.Spawned.Add(instance);
			if (settings.Activity == SimulatedActivity.Combat || settings.Chat || settings.Wake)
			{
				simulatedMembers.Add(member);
			}
			if (settings.Wake)
			{
				AddedViewers.Source = wakingViewerCollector ??= CollectWakingSimulatedPlayers;
			}
			return member;
		}

		/// <summary>The cached collector handed to <see cref="AddedViewers"/>, so setting it allocates once.</summary>
		private AddedViewers.Collector wakingViewerCollector;

		/// <summary>The live simulated players run with the wake option, for the NPCs' viewer feed.</summary>
		private void CollectWakingSimulatedPlayers(List<AddedViewers.Viewer> into)
		{
			for (int i = 0; i < simulatedMembers.Count; ++i)
			{
				SimulatedMember member = simulatedMembers[i];
				if (!member.Settings.Wake || !IsSimulatedMemberUp(member))
				{
					continue;
				}
				Transform body = member.Npc.transform;
				into.Add(new AddedViewers.Viewer { Scene = body.gameObject.scene, Position = body.position });
			}
		}

		private static bool IsSimulatedMemberUp(SimulatedMember member)
		{
			return IsSpawned(member.Instance) && member.Npc != null && !member.Npc.IsFlagged(CharacterFlags.IsDead);
		}

		/// <summary>
		/// Once a second: pairs every idle fighter with the nearest one of the other team, replaces the fallen after a few
		/// seconds, and lets the chatty speak.
		/// </summary>
		private void UpkeepSimulatedMembers()
		{
			if (simulatedMembers.Count == 0)
			{
				return;
			}
			double now = SteppedFrames.NowSeconds;
			if (now < nextSimulatedUpkeepAt)
			{
				return;
			}
			nextSimulatedUpkeepAt = now + SimulatedUpkeepSeconds;

			CoreManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			AIBrainHost host = null;
			NetworkSystemObject prefab = null;
			if (networkManager != null && AIBrainHost.TryGet(networkManager, out host) && host.Catalogue != null)
			{
				prefab = FindSimulatedPlayerPrefab(host.Catalogue);
			}

			for (int i = simulatedMembers.Count - 1; i >= 0; --i)
			{
				SimulatedMember member = simulatedMembers[i];
				if (IsSimulatedMemberUp(member))
				{
					continue;
				}
				if (member.DiedAt < 0.0)
				{
					member.DiedAt = now;
					if (member.Run != null)
					{
						member.Run.Deaths++;
					}
					/* Out of the list now: the corpse is the death system's to decay and pool, and a clear must not despawn
					 * an instance that system still owns. */
					simulatedPlayers.Remove(member.Instance);
					member.Run?.Spawned.Remove(member.Instance);
				}
				if (member.Settings.Activity != SimulatedActivity.Combat)
				{
					// Only a fight replaces its fallen; anything else that died is simply no longer looked after.
					simulatedMembers.RemoveAt(i);
					continue;
				}
				if (now - member.DiedAt < SimulatedRespawnSeconds)
				{
					continue;
				}
				simulatedMembers.RemoveAt(i);
				if (prefab == null || !member.Scene.IsValid() || !member.Scene.isLoaded || simulatedPlayers.Count >= MaxSimulatedPlayers)
				{
					continue;
				}
				SimulatedMember replacement = SpawnSimulatedMember(networkManager, host, prefab, member.Scene, member.Origin, member.Settings,
					++simulatedNumber, member.Team, member.Run);
				if (replacement != null && member.Run != null)
				{
					member.Run.Respawns++;
				}
			}

			for (int i = 0; i < simulatedMembers.Count; ++i)
			{
				SimulatedMember member = simulatedMembers[i];
				if (!IsSimulatedMemberUp(member))
				{
					continue;
				}
				if (member.Settings.Activity == SimulatedActivity.Combat && member.Ai != null && member.Ai.Target == null)
				{
					SimulatedMember enemy = NearestSimulatedEnemy(member);
					if (enemy != null)
					{
						member.Ai.OnThreatReceived(enemy.Npc);
						if (member.Run != null)
						{
							member.Run.Pairings++;
						}
					}
				}
				if (member.Settings.Chat && now >= member.NextChatAt)
				{
					member.NextChatAt = now + UnityEngine.Random.Range(SimulatedChatMinSeconds, SimulatedChatMaxSeconds);
					SaySimulatedLine(member);
				}
			}
		}

		/// <summary>The nearest standing member of the other team in the same scene, within reach of the batch's spread.</summary>
		private SimulatedMember NearestSimulatedEnemy(SimulatedMember of)
		{
			Vector3 position = of.Instance.transform.position;
			float reach = of.Settings.Radius * 2f + 30f;
			float best = reach * reach;
			SimulatedMember nearest = null;
			for (int i = 0; i < simulatedMembers.Count; ++i)
			{
				SimulatedMember candidate = simulatedMembers[i];
				if (candidate == of || candidate.Team == of.Team || candidate.Settings.Activity != SimulatedActivity.Combat ||
					candidate.Scene != of.Scene || !IsSimulatedMemberUp(candidate))
				{
					continue;
				}
				float distance = (candidate.Instance.transform.position - position).sqrMagnitude;
				if (distance < best)
				{
					best = distance;
					nearest = candidate;
				}
			}
			return nearest;
		}

		/// <summary>
		/// One line of local chat, sent as a player's Say is: once, to everyone observing the speaker. Sender 0, so clients show
		/// it without asking the server for a name, and sent here rather than through the chat channels so it never reaches the
		/// chat log.
		/// </summary>
		private void SaySimulatedLine(SimulatedMember member)
		{
			// The character's observers, kept from its interest changes (BaseCharacter.Observers).
			HashSet<Nucleus.Connections.Connection> observers = member.Npc != null ? member.Npc.Observers : null;
			if (observers == null || observers.Count == 0 || Server?.NetworkWrapper == null)
			{
				return;
			}
			string line = SimulatedChatLines[UnityEngine.Random.Range(0, SimulatedChatLines.Length)];
			Server.NetworkWrapper.Broadcast(observers, new ChatBroadcast
			{
				Channel = ChatChannel.Say,
				SenderID = 0,
				Text = $"[Sim {member.Number}] {line}",
			}, Nucleus.Transports.Channel.Reliable);
			if (member.Run != null)
			{
				member.Run.ChatLines++;
			}
		}

		/// <summary>Forgets entries that are gone (died into the pool, or destroyed).</summary>
		private void PruneSimulatedPlayers()
		{
			simulatedPlayers.RemoveAll(n => !IsSpawned(n));
		}

		private static NetworkSystemObject FindSimulatedPlayerPrefab(AIBrainCatalogue catalogue)
		{
			foreach (AIBrainCatalogue.Entry entry in catalogue.Entries)
			{
				if (entry?.Prefab != null && entry.Prefab.name == SimulatedPlayerPrefabName)
				{
					return entry.Prefab;
				}
			}
			return null;
		}
	}
}
