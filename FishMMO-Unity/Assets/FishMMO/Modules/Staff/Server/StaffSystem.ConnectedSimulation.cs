using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/admin simulate &lt;count&gt; ... connected</c>: simulated players that are players to the server's simulation.
	/// Each is a real player character of a playable race, stepped with the real players (the players' schedule, the batched
	/// motor, the predicted step, the frame recorded for reconciles, lag compensation), driven by input this server writes
	/// for it every tick (<see cref="CharacterPredictionController.ServerInput"/>) as a client's input would arrive.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The walking NPC players this command spawns otherwise cost the server an NPC: a brain, an agent, no player step. This
	/// harness is what measures the player step at hundreds or thousands of players on one machine, which bot clients
	/// cannot (each bot is a Unity player of its own).
	/// </para>
	/// <para>
	/// What it leaves out, and so does not measure: a connection per player. A connection joins a scene when its client
	/// reports the scene loaded (SceneManager.NotifySceneLoaded, a client call) and receives state once
	/// Connection.CanReceiveState holds, which needs a client answering on the link; so the players have no connection, no
	/// observers of their own, nothing written for them, and no place on the send schedule. Their traffic is the bot clients' to measure (<c>-botWorld empty</c> keeps a bot
	/// small; <c>/admin simulate 0 &lt;seconds&gt;</c> measures whoever is connected). Also left out: the character system's
	/// load (no database row: the character has a negative id and is never in the online character maps, so no save,
	/// lease or session can ever touch a real row) and the module hooks a real player's spawn runs (quests, guild,
	/// inventory pushes).
	/// </para>
	/// </remarks>
	public partial class StaffSystem
	{
		/// <summary>Connected players one command may spawn, and the most a server runs: the harness is for thousands.</summary>
		private const int MaxConnectedPerCommand = 3000;
		private const int MaxConnectedSimulated = 3000;

		/// <summary>Most scene copies one run may deal its players across (copies:N).</summary>
		private const int MaxSimulationCopies = 16;

		/// <summary>How long a run waits for its scene copies to load before it gives up.</summary>
		private const double HarnessCopyLoadSeconds = 300.0;

		/// <summary>Harness characters' ids count down from here: negative, so never a database row.</summary>
		private const long HarnessCharacterIdBase = -1_000_000_000L;

		/// <summary>The view lag a harness player claims (ticks), about a live client's round trip plus interpolation.</summary>
		private const byte HarnessViewOffsetTicks = 6;

		/// <summary>A frame longer than this ends a connected run early: the server is past what it can carry.</summary>
		private const double HarnessAbortFrameSeconds = 2.0;

		/// <summary>Milliseconds a frame spends taking the players of an ended run out.</summary>
		private const double LeaveBudgetMilliseconds = 3d;

		/// <summary>Ticks behind the newest after which a player counts as stopped: far more than an input takes to step.</summary>
		private const uint HarnessStoppedTicks = 15;

		private sealed class ConnectedSimulatedPlayer
		{
			public NetworkSystemObject Instance;
			public IPlayerCharacter Character;
			public CharacterPredictionController Prediction;
			public Vector3 Origin;
			public float Radius;
			public Vector3 Target;
			public double RetargetAt;
			public SimulationRun Run;
			/// <summary>The scene copy it stands in.</summary>
			public SceneHandle Scene;
			/// <summary>A fighter's attacks (connected combat); empty for a walker.</summary>
			public readonly List<Ability> Attacks = new List<Ability>();
			public int NextAttack;
			public double NextCastAt;
			/// <summary>Who it is casting at, and until when it stands and aims.</summary>
			public ConnectedSimulatedPlayer Opponent;
			public double AimUntil;
			/// <summary>The input for the coming tick, made at the tick's start (<see cref="Harness_OnPreTick"/>).</summary>
			public CharacterReplicateData Input;
			/// <summary>The writer handed to the character's controller (made once, so the hand-off allocates nothing per tick).</summary>
			public CharacterPredictionController.ServerInputWriter Writer;
			/// <summary>The client that controls it (linked), or null: the server drives it.</summary>
			public LoadHarness.HarnessLinkedClient Client;

			/// <summary>Where it stands, read from its motor: asking the engine for every player every tick shows in what is measured.</summary>
			public Vector3 Position => Character.KCCPlayer is { Motor: not null } movement ? movement.Motor.TransientPosition : Character.Transform.position;

			/// <summary>The character's step: this tick's input. A cast is asked for once, however many steps read it.</summary>
			public void WriteInput(uint tick, ref CharacterReplicateData input)
			{
				input = Input;
				Input.QueuedAbilityID = 0;
			}
		}

		/// <summary>Runs the harness's per-tick input at the start of each tick (<see cref="NetworkLoopSteps.EarlyStateUpdate"/>).</summary>
		private sealed class HarnessTicker : INetworkLoopStepCallback
		{
			private readonly StaffSystem staff;

			public HarnessTicker(StaffSystem staff) => this.staff = staff;

			/// <inheritdoc/>
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate;

			/// <inheritdoc/>
			/// <remarks>In a stepped run the inputs are made in the clients' turn (<see cref="TakeClientsTurn"/>).</remarks>
			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
			{
				if (!SteppedFrames.IsOn)
				{
					staff.Harness_TimedPreTick();
				}
			}
		}

		/// <summary>What the test itself has cost the main thread, in <see cref="System.Diagnostics.Stopwatch"/> ticks: the inputs it makes up. Not a cost of the players.</summary>
		private long harnessOwnTicks;

		/// <summary><see cref="harnessOwnTicks"/> and the server's tick as the run's window opened.</summary>
		private long harnessOwnAtStart;
		private uint harnessTickAtStart;

		private void Harness_TimedPreTick()
		{
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			Harness_OnPreTick();
			harnessOwnTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
		}

		private readonly List<ConnectedSimulatedPlayer> connectedPlayers = new List<ConnectedSimulatedPlayer>();
		/// <summary>Players of a run that has ended, still to be taken out (<see cref="ReleaseLeavingPlayers"/>).</summary>
		private readonly Queue<ConnectedSimulatedPlayer> leavingPlayers = new Queue<ConnectedSimulatedPlayer>();
		private CoreManager harnessNetworkManager;
		private HarnessTicker harnessTicker;
		private bool harnessTicking;
		private List<RaceTemplate> harnessRaces;

		/// <summary>The run whose connected window is open, and what it started from (one timed run at a time).</summary>
		private SimulationRun harnessRun;
		private int harnessConnectedAtStart;
		private long[] harnessHeldAtStart;
		private long harnessCastsAtStart;
		/// <summary>Why the server itself ended the open run early, or null.</summary>
		private string harnessAbortReason;

		/// <summary>Connected harness players running now.</summary>
		private int ConnectedSimulatedCount => connectedPlayers.Count;

		/// <summary>Finds the playable races' bodies and starts the per-tick input. Null when ready, else what is wrong.</summary>
		private string PrepareConnectedHarness(CoreManager networkManager)
		{
			if (harnessRaces == null)
			{
				harnessRaces = new List<RaceTemplate>();
				Dictionary<int, RaceTemplate> races = RaceTemplate.GetCache<RaceTemplate>();
				if (races != null)
				{
					foreach (RaceTemplate race in races.Values)
					{
						if (race != null && race.Playable && race.Prefab != null && race.Prefab.GetComponent<NetworkSystemObject>() != null)
						{
							harnessRaces.Add(race);
						}
					}
				}
			}
			if (harnessRaces.Count == 0)
			{
				harnessRaces = null;
				return "No playable race has a networked prefab; connected players have no body.";
			}
			if (!harnessTicking)
			{
				harnessTicker ??= new HarnessTicker(this);
				harnessNetworkManager = networkManager;
				NetworkLanes.Register(networkManager.NetworkLoopManager, harnessTicker);
				harnessTicking = true;
			}
			return null;
		}

		/// <summary>
		/// Asks for <paramref name="extra"/> copies of the scene, each with its own physics scene, opened as the scene server
		/// opens an instance; the batch's spawning waits until all are in (<see cref="OpenHarnessCopy"/>).
		/// </summary>
		private void OpenHarnessCopies(CoreManager networkManager, Scene scene, int extra, PendingSimulatedSpawns batch)
		{
			batch.CopiesLoading = extra;
			for (int i = 0; i < extra; ++i)
			{
				_ = OpenHarnessCopyAsync(networkManager, scene.name, batch);
			}
		}

		/// <summary>One copy, through <see cref="NetworkScenes"/>; wired like an instance once it is in, then handed to the batch.</summary>
		private async Task OpenHarnessCopyAsync(CoreManager networkManager, string sceneName, PendingSimulatedSpawns batch)
		{
			uint handle;
			networkManager = NetworkLanes.ManagerForNewScene(networkManager);
			try
			{
				handle = await NetworkScenes.OpenSceneAsync(networkManager, sceneName);
			}
			catch (Exception ex)
			{
				Log.Error("SceneServerSystem", $"A simulation copy of '{sceneName}' failed to open: {ex}");
				handle = NetworkSystem.UnsetSceneHandle;
			}
			if (handle == NetworkSystem.UnsetSceneHandle || !NetworkScenes.TryGetScene(networkManager, handle, out Scene copy))
			{
				// Left counted as loading: the batch gives up when its wait runs out (HarnessCopyLoadSeconds).
				Log.Warning("SceneServerSystem", $"A simulation copy of '{sceneName}' did not open.");
				return;
			}
			harnessCopies.Add(copy);
			if (sceneServer != null)
			{
				sceneServer.AdoptHarnessCopy(copy, () => OpenHarnessCopy(batch, copy));
			}
			else
			{
				OpenHarnessCopy(batch, copy);
			}
			if (pendingSpawns != batch && ConnectedSimulatedCount == 0)
			{
				// Its batch was stopped while it loaded: nothing will use it.
				CloseHarnessCopies();
			}
		}

		/// <summary>A copy is ready to be entered: handed to the batch that waits for it.</summary>
		private static void OpenHarnessCopy(PendingSimulatedSpawns batch, Scene copy)
		{
			if (batch != null && batch.CopiesLoading > 0)
			{
				batch.Scenes.Add(copy);
				if (--batch.CopiesLoading == 0)
				{
					// The spawn ramp starts once every copy is in.
					batch.QueuedAt = SteppedFrames.NowSeconds;
				}
			}
		}

		/// <summary>
		/// One connected player: a playable race's body from the pool, made a player character as the character system makes
		/// one (its Core entity, its fields, its scene's physics), given its input writer, and spawned into the scene with no
		/// controlling client. Everything is undone if a step fails. False when it did not join.
		/// </summary>
		private bool SpawnConnectedPlayer(CoreManager networkManager, Scene scene, Vector3 origin, SimulatedSettings settings, int number, SimulationRun run) =>
			settings.Linked ? JoinLinkedClient(networkManager, scene, origin, settings, number, run) : SpawnConnectedPlayer(networkManager, scene, origin, settings, number, run, null);

		private bool SpawnConnectedPlayer(CoreManager networkManager, Scene scene, Vector3 origin, SimulatedSettings settings, int number, SimulationRun run, LoadHarness.HarnessLinkedClient client)
		{
			if (!TryPickSimulatedSpawnPoint(origin, settings.Radius, out Vector3 position))
			{
				return false;
			}
			RaceTemplate race = harnessRaces[number % harnessRaces.Count];
			NetworkSystemObject prefab = race.Prefab.GetComponent<NetworkSystemObject>();
			Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
			NetworkSystemObject instance = PersistentPool.GetPooledInstantiated(prefab, position, rotation, scene);
			if (instance == null)
			{
				return false;
			}
			CharacterPredictionController prediction = null;
			bool spawned = false;
			try
			{
				IPlayerCharacter character = instance.GetComponent<IPlayerCharacter>();
				prediction = instance.GetComponent<CharacterPredictionController>();
				if (character == null || prediction == null || !(character is BaseCharacter linkable) ||
					!CharacterLinks.TryCreate(networkManager, FishMMO.Core.SimulationSide.Server, FishMMO.Core.Archetypes.Player, character, out FishMMO.Core.EntityLink coreLink))
				{
					return false;
				}
				linkable.AttachCoreLink(coreLink);
				character.Motor.SetPositionAndRotationAndVelocity(position, rotation, Vector3.zero);
				character.ID = HarnessCharacterIdBase - number;
				character.CharacterName = $"Harness{number}";
				character.CharacterNameLower = character.CharacterName.ToLowerInvariant();
				character.RaceID = race.ID;
				character.SceneName = scene.name;
				character.Flags = 0;
				character.Motor?.SetPhysicsScene(scene.GetPhysicsScene());
				if (character.TryGet(out ICharacterDamageController damage))
				{
					damage.Immortal = true;
				}
				character.EnableFlags(CharacterFlags.IsLoaded);

				var player = new ConnectedSimulatedPlayer
				{
					Instance = instance,
					Character = character,
					Prediction = prediction,
					Origin = origin,
					Radius = settings.Radius,
					Target = position,
					Run = run,
					Scene = scene.handle,
					Client = client,
				};
				if (client == null)
				{
					player.Writer = player.WriteInput;
					// Before the spawn: its first tick already has input (standing, until the next tick's start fills it).
					prediction.ServerInput = player.Writer;
				}
				if (!PersistentPool.Spawn(instance, client?.Connection, scene))
				{
					return false;
				}
				spawned = true;
				if (settings.Activity == SimulatedActivity.Combat)
				{
					ArmConnectedFighter(player, SteppedFrames.NowSeconds);
				}
				connectedPlayers.Add(player);
				simulatedPlayers.Add(instance);
				run?.Spawned.Add(instance);
				return true;
			}
			catch (Exception ex)
			{
				Log.Error("SceneServerSystem", $"Connected simulated player {number} failed to join: {ex}");
				if (spawned)
				{
					// Spawned, then something after it threw: it is not looked after, so it goes.
					spawned = false;
					connectedPlayers.RemoveAll(p => p.Instance == instance);
					simulatedPlayers.Remove(instance);
					run?.Spawned.Remove(instance);
				}
				return false;
			}
			finally
			{
				if (!spawned)
				{
					if (prediction != null)
					{
						prediction.ServerInput = null;
					}
					if (IsSpawned(instance))
					{
						PersistentPool.Despawn(networkManager, instance);
					}
					else
					{
						PersistentPool.StorePooledInstantiated(instance);
					}
				}
			}
		}

		/// <summary>
		/// At the start of each tick: every connected player's input for it, made on the main thread before any character
		/// steps; each character's step then takes its own (<see cref="ConnectedSimulatedPlayer.WriteInput"/>).
		/// </summary>
		/// <remarks>Each walks toward a point within its radius of where the run started and picks another on arriving.</remarks>
		private void Harness_OnPreTick()
		{
			if (connectedPlayers.Count == 0)
			{
				return;
			}
			double now = SteppedFrames.NowSeconds;
			float forward = MoveAxisCompression.Quantize(1f);
			for (int i = connectedPlayers.Count - 1; i >= 0; --i)
			{
				ConnectedSimulatedPlayer player = connectedPlayers[i];
				if (!IsSpawned(player.Instance))
				{
					ReleaseConnectedPlayer(i);
					continue;
				}
				/* It walked into a gate. The hand-off moves only characters the character system keeps, and it keeps none of
				 * these (no database row), so a character waiting for one would stand in the gate for the rest of the run,
				 * costing less than a player does. It walks on instead. */
				if (player.Character.IsTeleporting)
				{
					player.Character.TeleporterName = string.Empty;
				}
				Vector3 position = player.Position;
				Vector3 toTarget = player.Target - position;
				toTarget.y = 0f;
				if (now >= player.RetargetAt || toTarget.sqrMagnitude < 4f)
				{
					Vector2 offset = UnityEngine.Random.insideUnitCircle * player.Radius;
					player.Target = player.Origin + new Vector3(offset.x, 0f, offset.y);
					player.RetargetAt = now + UnityEngine.Random.Range(8f, 16f);
					toTarget = player.Target - position;
					toTarget.y = 0f;
				}
				Vector3 aim = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.forward;

				var data = new CharacterReplicateData
				{
					MoveAxisForward = forward,
					MoveFlags = 1 << (int)KCCMoveFlags.IsActualData,
					ViewOffsetTicks = HarnessViewOffsetTicks,
					AimDirection = AimDirectionCompression.Quantize(aim),
				};
				AddFightInput(player, position, now, ref data);
				player.Input = data;
				player.Client?.Peer?.SetInput(data);
			}
		}

		/// <summary>The newest tick a player can have stepped: the server's own (its input runs on the server's tick).</summary>
		private uint HarnessNewestTick() => harnessNetworkManager != null ? harnessNetworkManager.NetworkLoopManager.Tick : 0u;

		/// <summary>The player-ticks the motor held, by why (KCCPlayer's counters), in the order <see cref="DescribeStoppedPlayers"/> reads them.</summary>
		private static long[] HarnessHeldTicks() => new[]
		{
			KCCPlayer.TicksHeldTeleporting,
			KCCPlayer.TicksHeldNotLoaded,
			KCCPlayer.TicksWithoutInput,
		};

		/// <summary>
		/// The run's connected players whose input is written and who are not moved by it: how many at the end, the first few
		/// of them, and every player tick of the run that was not stepped, by why. Empty when every tick was stepped.
		/// </summary>
		private string DescribeStoppedPlayers(SimulationRun run, long[] atStart)
		{
			if (atStart == null)
			{
				return string.Empty;
			}
			long[] now = HarnessHeldTicks();
			long teleporting = now[0] - atStart[0], notLoaded = now[1] - atStart[1], withoutInput = now[2] - atStart[2];
			uint newest = HarnessNewestTick();
			int stopped = 0;
			var examples = new System.Text.StringBuilder();
			foreach (ConnectedSimulatedPlayer player in connectedPlayers)
			{
				KCCPlayer movement = player.Run == run && IsSpawned(player.Instance) ? player.Character.KCCPlayer : null;
				// A client's own ticks are not the server's to compare with; its lost ones are in the counts.
				if (movement == null || player.Client != null || !IsStopped(movement.LastSteppedInputTick, newest))
				{
					continue;
				}
				if (stopped++ < 6)
				{
					Vector3 at = player.Character.Transform.position;
					examples.Append(FormattableString.Invariant(
						$" [{player.Character.CharacterName} at {at.x:0} {at.y:0} {at.z:0}, {(at - player.Origin).magnitude:0} m from the middle: stepped {newest - movement.LastSteppedInputTick} ticks ago, input run {newest - movement.TickAimOriginTick} ago, flags 0x{player.Character.Flags:X}, teleporter '{player.Character.TeleporterName}']"));
				}
			}
			return stopped == 0 && teleporting == 0 && notLoaded == 0 && withoutInput == 0 ? string.Empty :
				$" Not moved: {stopped} player(s) at the end; player ticks held for a teleport {teleporting}, not loaded {notLoaded}, without input {withoutInput}.{examples}";
		}

		/// <summary>Whether a player last stepped on <paramref name="stepped"/> (a huge number before its first) is stopped at <paramref name="newest"/>.</summary>
		internal static bool IsStopped(uint stepped, uint newest) => stepped == KCCPlayer.NoTickAimOrigin || newest > stepped && newest - stepped > HarnessStoppedTicks;

		/// <summary>Takes one connected player out: its input writer taken back, despawned to the pool.</summary>
		private void ReleaseConnectedPlayer(int index)
		{
			ConnectedSimulatedPlayer player = connectedPlayers[index];
			connectedPlayers.RemoveAt(index);
			ReleaseConnectedPlayer(player);
		}

		private void ReleaseConnectedPlayer(ConnectedSimulatedPlayer player)
		{
			if (player.Prediction != null && player.Writer != null && player.Prediction.ServerInput == player.Writer)
			{
				player.Prediction.ServerInput = null;
			}
			if (IsSpawned(player.Instance) && harnessNetworkManager != null)
			{
				PersistentPool.Despawn(harnessNetworkManager, player.Instance);
			}
			simulatedPlayers.Remove(player.Instance);
			player.Client?.Leave();
		}

		/// <summary>The connected players of <paramref name="run"/> stop playing now and leave over the next frames.</summary>
		private void SendConnectedPlayersOff(SimulationRun run)
		{
			for (int i = connectedPlayers.Count - 1; i >= 0; --i)
			{
				if (connectedPlayers[i].Run == run)
				{
					leavingPlayers.Enqueue(connectedPlayers[i]);
					connectedPlayers.RemoveAt(i);
				}
			}
			StopHarnessTicksWhenEmpty();
		}

		/// <summary>Each frame: takes out players of an ended run, as many as fit in <see cref="LeaveBudgetMilliseconds"/>.</summary>
		private void ReleaseLeavingPlayers()
		{
			if (leavingPlayers.Count == 0)
			{
				return;
			}
			double end = MonotonicClock.NowSeconds + LeaveBudgetMilliseconds / 1000d;
			do
			{
				ReleaseConnectedPlayer(leavingPlayers.Dequeue());
			}
			while (leavingPlayers.Count > 0 && MonotonicClock.NowSeconds < end);
		}

		/// <summary>Releases every connected player at once (a clear, a shutdown). Returns how many.</summary>
		private int ReleaseConnectedPlayers()
		{
			int released = connectedPlayers.Count + leavingPlayers.Count;
			for (int i = connectedPlayers.Count - 1; i >= 0; --i)
			{
				ReleaseConnectedPlayer(i);
			}
			while (leavingPlayers.Count > 0)
			{
				ReleaseConnectedPlayer(leavingPlayers.Dequeue());
			}
			StopHarnessTicksWhenEmpty();
			return released;
		}

		private void StopHarnessTicksWhenEmpty()
		{
			if (connectedPlayers.Count == 0 && harnessTicking)
			{
				NetworkLanes.Unregister(harnessNetworkManager?.NetworkLoopManager, harnessTicker);
				harnessTicking = false;
			}
		}

		/// <summary>The run's window opened: what its connected players' lines count from.</summary>
		private void BeginConnectedWindow(SimulationRun run)
		{
			harnessRun = run;
			harnessConnectedAtStart = ConnectedSimulatedCount;
			harnessHeldAtStart = HarnessHeldTicks();
			harnessCastsAtStart = harnessCastsAsked;
			harnessOwnAtStart = harnessOwnTicks;
			harnessTickAtStart = HarnessNewestTick();
			linkedSpawnsAtStart = LinkedSpawns();
			harnessAbortReason = null;
		}

		/// <summary>
		/// Each frame of a run: a connected run past what this server can carry stalls everyone else on it, so one frame this
		/// long ends the run (and removes its players) rather than let it run its length. True when it ended the run.
		/// </summary>
		private bool AbortConnectedRunOnLongFrame(SimulationRun run, double frameSeconds)
		{
			if (run != harnessRun || harnessConnectedAtStart <= 0 || frameSeconds <= HarnessAbortFrameSeconds)
			{
				return false;
			}
			harnessAbortReason = $"a {frameSeconds:0.0} s frame (over {HarnessAbortFrameSeconds:0} s) ended the run early";
			FinishSimulationRun(early: true);
			return true;
		}

		/// <summary>Why the server ended <paramref name="run"/> early, as the report's header says it ("" when it did not).</summary>
		private string DescribeConnectedAbort(SimulationRun run) =>
			run == harnessRun && harnessAbortReason != null ? $" ({harnessAbortReason})" : string.Empty;

		/// <summary>
		/// The connected players' lines of a run's report, before its players are taken out: how many, what they asked for,
		/// and whether every one of them kept stepping. Nothing for a run without them. Closes the run's connected window.
		/// </summary>
		private void AddConnectedLines(SimulationRun run, double seconds, List<string> lines)
		{
			if (run != harnessRun)
			{
				return;
			}
			harnessRun = null;
			if (harnessConnectedAtStart <= 0)
			{
				return;
			}
			long casts = harnessCastsAsked - harnessCastsAtStart;
			double ownMilliseconds = (harnessOwnTicks - harnessOwnAtStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Math.Max(1u, HarnessNewestTick() - harnessTickAtStart);
			lines.Add($"Connected players: {harnessConnectedAtStart} player character(s) on the players' step, " +
				(run.Settings != null && run.Settings.Linked ? "each controlled by a client of its own; " : "their input written by this server each tick; ") +
				$"{casts} casts asked ({casts / seconds:0.0}/s). Making their inputs up took {ownMilliseconds:0.00} ms of each {(run.Settings != null && run.Settings.Stepped ? "of the clients' turns" : "tick")}, the test's own cost. " +
				(run.Settings != null && run.Settings.Linked ? DescribeLinkedClients(seconds) : "No connection each, so nothing was written for them: their traffic is the bot clients' to measure.") +
				DescribeStoppedPlayers(run, harnessHeldAtStart));
		}
	}
}
