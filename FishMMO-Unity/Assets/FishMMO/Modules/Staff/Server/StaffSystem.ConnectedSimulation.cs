using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Scened;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// <c>/admin simulate &lt;count&gt; ... connected</c>: simulated players that are players to the server. Each is a real
	/// FishNet connection (<see cref="LoadHarnessTransport"/>) owning a real player character of a playable race, driven by
	/// input put on its replicate queue every tick as if read from its client. The server runs everything it runs for a
	/// player: the predicted step from owner input, the reconcile back to the owner, lag compensation, the observer pass
	/// with the connection as a viewer, every object's updates written into the connection's bundles, and the send
	/// schedule. The bytes are counted at the transport and dropped.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The walking NPC players this command spawns otherwise cost a viewer what a player costs, but cost the server an NPC:
	/// no connection, no owner input, no reconcile. This harness is what measures the server at hundreds or thousands of
	/// players on one machine, which bot clients cannot (each bot is a Unity player of its own).
	/// </para>
	/// <para>
	/// What it leaves out, and so does not measure: reading and decoding each input packet (FishNet's replicate reader), the
	/// transport's own encryption and sends, and the character system's load (no database row: the character has a negative
	/// id and is never in the online character maps, so no save, lease or session can ever touch a real row). Module hooks
	/// that run on a real player's spawn (quests, guild, inventory pushes) do not run. Reconcile acknowledgements are not
	/// sent, so every reconcile is written as the full kind, a little larger than a live client's.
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

		/// <summary>The scene copies the harness opened (copies:N); closed when the last connected player goes.</summary>
		private readonly List<Scene> harnessCopies = new List<Scene>();
		/// <summary>Copies to close once the players' disconnects have reached FishNet, which keeps an occupied scene loaded.</summary>
		private readonly List<Scene> closingCopies = new List<Scene>();
		private bool harnessCopyHandler;

		/// <summary>Harness characters' ids count down from here: negative, so never a database row.</summary>
		private const long HarnessCharacterIdBase = -1_000_000_000L;

		/// <summary>How far ahead of the server's tick a harness client's input tick runs, as a live client's does.</summary>
		private const uint HarnessInputLeadTicks = 3;

		/// <summary>The view lag a harness client claims (ticks), about a live client's round trip plus interpolation.</summary>
		private const byte HarnessViewOffsetTicks = 6;

		/// <summary>A frame longer than this ends a connected run early: the server is past what it can carry.</summary>
		private const double HarnessAbortFrameSeconds = 2.0;

		private sealed class ConnectedSimulatedPlayer
		{
			public int TransportId;
			public NetworkConnection Connection;
			public NetworkObject Instance;
			public IPlayerCharacter Character;
			public ReplicateInjector<CharacterReplicateData> Input;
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
		}

		private readonly List<ConnectedSimulatedPlayer> connectedPlayers = new List<ConnectedSimulatedPlayer>();
		/// <summary>Players of a run that has ended, still to be taken out (<see cref="ReleaseLeavingPlayers"/>).</summary>
		private readonly Queue<ConnectedSimulatedPlayer> leavingPlayers = new Queue<ConnectedSimulatedPlayer>();
		/// <summary>Milliseconds a frame spends taking the players of an ended run out.</summary>
		private const double LeaveBudgetMilliseconds = 3d;
		private LoadHarnessTransport harnessTransport;
		private NetworkManager harnessNetworkManager;
		private bool harnessTicking;
		/// <summary>The connection the harness transport just raised, caught from the server's connection event.</summary>
		private NetworkConnection harnessJoining;
		private List<RaceTemplate> harnessRaces;

		/// <summary>Connected harness players running now.</summary>
		private int ConnectedSimulatedCount => connectedPlayers.Count;

		/// <summary>Adds the harness transport to the server's Multipass and starts the per-tick input. Null when it cannot.</summary>
		private string PrepareConnectedHarness(NetworkManager networkManager)
		{
			if (!(networkManager.ServerManager.GetAuthenticator() is BaseServerAuthenticator))
			{
				return "This server has no authenticator to admit connected players.";
			}
			if (harnessTransport == null)
			{
				harnessTransport = LoadHarnessTransport.Attach(networkManager);
				if (harnessTransport == null)
				{
					return "This server does not run Multipass; the harness transport cannot be added.";
				}
				harnessNetworkManager = networkManager;
				networkManager.ServerManager.OnRemoteConnectionState += Harness_OnRemoteConnectionState;
			}
			if (harnessRaces == null)
			{
				harnessRaces = new List<RaceTemplate>();
				foreach (RaceTemplate race in RaceTemplate.GetCache<RaceTemplate>().Values)
				{
					if (race != null && race.Playable && race.Prefab != null)
					{
						harnessRaces.Add(race);
					}
				}
			}
			if (harnessRaces.Count == 0)
			{
				return "No playable race has a prefab; connected players have no body.";
			}
			if (!harnessTicking)
			{
				networkManager.TimeManager.OnPreTick += Harness_OnPreTick;
				harnessTicking = true;
			}
			return null;
		}

		private void Harness_OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
		{
			if (args.ConnectionState == RemoteConnectionState.Started && harnessTransport != null && args.TransportIndex == harnessTransport.Index)
			{
				harnessJoining = connection;
			}
		}

		/// <summary>
		/// Asks for <paramref name="extra"/> stacked copies of the scene, each with its own physics scene, as the scene server
		/// loads an instance; the batch's spawning waits until all are in (<see cref="Harness_OnLoadEnd"/>).
		/// </summary>
		private void OpenHarnessCopies(NetworkManager networkManager, Scene scene, int extra, PendingSimulatedSpawns batch)
		{
			if (!harnessCopyHandler)
			{
				networkManager.SceneManager.OnLoadEnd += Harness_OnLoadEnd;
				harnessCopyHandler = true;
			}
			batch.CopiesLoading = extra;
			for (int i = 0; i < extra; ++i)
			{
				networkManager.SceneManager.LoadConnectionScenes(new SceneLoadData(new SceneLookupData(scene.name))
				{
					ReplaceScenes = ReplaceOption.None,
					Options = new LoadOptions
					{
						AllowStacking = true,
						AutomaticallyUnload = false,
						LocalPhysics = LocalPhysicsMode.Physics3D,
					},
					Params = new LoadParams { ServerParams = new object[] { SceneServerSystem.HarnessSceneCopy } },
				});
			}
		}

		/// <summary>A copy the harness asked for is in: wired like an instance, and handed to the batch waiting for it.</summary>
		private void Harness_OnLoadEnd(SceneLoadEndEventArgs args)
		{
			object[] serverParams = args.QueueData.SceneLoadData.Params.ServerParams;
			if (serverParams == null || serverParams.Length < 1 || !ReferenceEquals(serverParams[0], SceneServerSystem.HarnessSceneCopy) ||
				args.LoadedScenes == null)
			{
				return;
			}
			if (serverParams.Length > 1 && ReferenceEquals(serverParams[1], AnchorSceneCopy))
			{
				// The copy a request opened to run in, not one of a batch's (OpenAnchorCopy).
				for (int i = 0; i < args.LoadedScenes.Length; ++i)
				{
					OpenAnchoredRun(args.LoadedScenes[i]);
				}
				return;
			}
			PendingSimulatedSpawns batch = pendingSpawns;
			for (int i = 0; i < args.LoadedScenes.Length; ++i)
			{
				Scene copy = args.LoadedScenes[i];
				harnessCopies.Add(copy);
				if (sceneServer != null)
				{
					sceneServer.AdoptHarnessCopy(copy, () => OpenHarnessCopy(batch, copy));
				}
				else
				{
					OpenHarnessCopy(batch, copy);
				}
			}
			if (batch == null && ConnectedSimulatedCount == 0)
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
					batch.QueuedAt = MonotonicClock.NowSeconds;
				}
			}
		}

		/// <summary>
		/// Closes every scene copy the harness opened (their NPCs go with them), from <see cref="UnloadClosingCopies"/>.
		/// </summary>
		private void CloseHarnessCopies()
		{
			closingCopies.AddRange(harnessCopies);
			harnessCopies.Clear();
		}

		/// <summary>
		/// Each frame: unloads the copies waiting to close, once no disconnect is still on its way. FishNet leaves an occupied
		/// scene loaded, and the harness's players stay in theirs until the transport's next incoming pass.
		/// </summary>
		private void UnloadClosingCopies()
		{
			if (closingCopies.Count == 0 || leavingPlayers.Count > 0 || (harnessTransport != null && harnessTransport.StopsPending))
			{
				return;
			}
			List<SceneLookupData> lookups = new List<SceneLookupData>(closingCopies.Count);
			for (int i = 0; i < closingCopies.Count; ++i)
			{
				if (closingCopies[i].IsValid())
				{
					lookups.Add(new SceneLookupData { Handle = closingCopies[i].handle.GetRawData() });
				}
			}
			closingCopies.Clear();
			FishNet.Managing.Scened.SceneManager sceneManager = Server?.NetworkWrapper?.NetworkManager?.SceneManager;
			if (sceneManager != null && lookups.Count > 0)
			{
				sceneManager.UnloadConnectionScenes(new SceneUnloadData { SceneLookupDatas = lookups.ToArray() });
				_ = Log.Info("SceneServerSystem", $"Closing {lookups.Count} scene cop{(lookups.Count == 1 ? "y" : "ies")} the simulation opened.");
			}
		}

		/// <summary>
		/// One connected player: a connection opened and admitted, placed in the scene, and its character spawned as the
		/// character system spawns a player's. Everything is undone if a step fails. False when it did not join.
		/// </summary>
		private bool SpawnConnectedPlayer(NetworkManager networkManager, Scene scene, Vector3 origin, SimulatedSettings settings, int number, SimulationRun run)
		{
			if (!TryPickSimulatedSpawnPoint(origin, settings.Radius, out Vector3 position))
			{
				return false;
			}
			harnessJoining = null;
			int transportId = harnessTransport.Connect();
			NetworkConnection connection = harnessJoining;
			harnessJoining = null;
			if (connection == null || !connection.IsActive)
			{
				harnessTransport.Disconnect(transportId);
				return false;
			}
			NetworkObject instance = null;
			try
			{
				((BaseServerAuthenticator)networkManager.ServerManager.GetAuthenticator()).OnAuthentication(connection, true);
				if (!connection.IsAuthenticated)
				{
					harnessTransport.Disconnect(transportId);
					return false;
				}
				// No client loads scenes for it: it is placed in its scene directly, as a client's report of the load would.
				connection.SetLoadedStartScenesWithoutNotice();
				networkManager.SceneManager.AddConnectionToScene(connection, scene);

				RaceTemplate race = harnessRaces[number % harnessRaces.Count];
				Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
				instance = networkManager.GetPooledInstantiated(race.Prefab, position, rotation, true);
				IPlayerCharacter character = instance != null ? instance.GetComponent<IPlayerCharacter>() : null;
				CharacterPredictionController prediction = instance != null ? instance.GetComponent<CharacterPredictionController>() : null;
				if (character == null || prediction == null || !(character is BaseCharacter linkable) ||
					!CharacterLinks.TryCreate(networkManager, FishMMO.Core.SimulationSide.Server, FishMMO.Core.Archetypes.Player, character, out FishMMO.Core.EntityLink coreLink))
				{
					if (instance != null)
					{
						networkManager.StorePooledInstantiated(instance, true);
					}
					harnessTransport.Disconnect(transportId);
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
				character.GameObject.SetActive(true);
				character.EnableFlags(CharacterFlags.IsLoaded);
				networkManager.ServerManager.Spawn(instance, connection, scene);
				// After the spawn: FishNet makes the replicate queue when the object is first initialized.
				ReplicateInjector<CharacterReplicateData> input = prediction.CreateReplicateInjector<CharacterReplicateData>();
				if (input == null)
				{
					Log.Error("SceneServerSystem", "A connected simulated player's replicate queue was not found; it is removed.");
					PersistentPool.Despawn(networkManager, instance);
					harnessTransport.Disconnect(transportId);
					return false;
				}
				sceneServer?.ScheduleHarnessPlayer(connection, character);

				var player = new ConnectedSimulatedPlayer
				{
					TransportId = transportId,
					Connection = connection,
					Instance = instance,
					Character = character,
					Input = input,
					Origin = origin,
					Radius = settings.Radius,
					Target = position,
					Run = run,
					Scene = scene.handle,
				};
				if (settings.Activity == SimulatedActivity.Combat)
				{
					ArmConnectedFighter(player, MonotonicClock.NowSeconds);
				}
				connectedPlayers.Add(player);
				simulatedPlayers.Add(instance);
				run?.Spawned.Add(instance);
				return true;
			}
			catch (Exception ex)
			{
				Log.Error("SceneServerSystem", $"Connected simulated player {number} failed to join: {ex}");
				if (instance != null && instance.IsSpawned)
				{
					PersistentPool.Despawn(networkManager, instance);
				}
				harnessTransport.Disconnect(transportId);
				return false;
			}
		}

		/// <summary>
		/// Before each tick is read: every connected player's input for it, queued as FishNet queues an input read from its
		/// owner (with every check a read input passes), and its connection's ticks moved on as a packet's arrival moves them.
		/// </summary>
		/// <remarks>Each walks toward a point within its radius of where the run started and picks another on arriving.</remarks>
		private void Harness_OnPreTick()
		{
			if (connectedPlayers.Count == 0 || harnessNetworkManager == null)
			{
				return;
			}
			TimeManager timeManager = harnessNetworkManager.TimeManager;
			uint inputTick = timeManager.LocalTick + HarnessInputLeadTicks;
			double now = MonotonicClock.NowSeconds;
			float forward = MoveAxisCompression.Decode(MoveAxisCompression.Encode(1f));
			for (int i = connectedPlayers.Count - 1; i >= 0; --i)
			{
				ConnectedSimulatedPlayer player = connectedPlayers[i];
				if (player.Instance == null || !player.Instance.IsSpawned || player.Connection == null || !player.Connection.IsActive)
				{
					ReleaseConnectedPlayer(i);
					continue;
				}
				/* It walked into a gate. The hand-off moves only characters the character system keeps, and it keeps none of
				 * these (no database row), so it drops them, and a character waiting for one is not moved: it stood in the
				 * gate for the rest of the run, costing less than a player does. It walks on instead. */
				if (player.Character.IsTeleporting)
				{
					player.Character.TeleporterName = string.Empty;
				}
				Vector3 position = player.Character.Transform.position;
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
				player.Input.Enqueue(data, inputTick);
				player.Connection.LocalTick.Update(timeManager, inputTick, EstimatedTick.OldTickOption.Discard);
				player.Connection.PacketTick.Update(timeManager, inputTick, EstimatedTick.OldTickOption.SetLastRemoteTick);
			}
		}

		/// <summary>Ticks behind its newest input after which a player counts as stopped: far more than the input queue holds.</summary>
		private const uint HarnessStoppedTicks = 15;

		/// <summary>
		/// The run's connected players whose input arrives and who are not moved by it: how many at the end, the first few of
		/// them, and every player tick of the run that was not stepped, by why. Nothing when every tick was stepped.
		/// </summary>
		private string DescribeStoppedPlayers(SimulationRun run, long[] atStart)
		{
			if (atStart == null || harnessNetworkManager == null)
			{
				return string.Empty;
			}
			long teleporting = KCCPlayer.TicksHeldTeleporting - atStart[20], notLoaded = KCCPlayer.TicksHeldNotLoaded - atStart[21],
				withoutInput = KCCPlayer.TicksWithoutInput - atStart[22];
			uint newest = harnessNetworkManager.TimeManager.LocalTick + HarnessInputLeadTicks;
			int stopped = 0;
			var examples = new System.Text.StringBuilder();
			foreach (ConnectedSimulatedPlayer player in connectedPlayers)
			{
				KCCPlayer movement = player.Run == run && player.Instance != null && player.Instance.IsSpawned ? player.Character.KCCPlayer : null;
				if (movement == null || !IsStopped(movement.LastSteppedInputTick, newest))
				{
					continue;
				}
				if (stopped++ < 6)
				{
					Vector3 at = player.Character.Transform.position;
					examples.Append(FormattableString.Invariant(
						$" [{player.Character.CharacterName} scene {player.Scene} at {at.x:0} {at.y:0} {at.z:0}, {(at - player.Origin).magnitude:0} m from the middle: stepped {newest - movement.LastSteppedInputTick} ticks ago, input run {newest - movement.TickAimOriginTick} ago, flags 0x{player.Character.Flags:X}, teleporter '{player.Character.TeleporterName}']"));
				}
			}
			return stopped == 0 && teleporting == 0 && notLoaded == 0 && withoutInput == 0 ? string.Empty :
				$" Not moved: {stopped} player(s) at the end; player ticks held for a teleport {teleporting}, not loaded {notLoaded}, without input {withoutInput}.{examples}";
		}

		/// <summary>Whether a player last stepped on <paramref name="stepped"/> (a huge number before its first) is stopped at <paramref name="newest"/>.</summary>
		internal static bool IsStopped(uint stepped, uint newest) => stepped == KCCPlayer.NoTickAimOrigin || newest > stepped && newest - stepped > HarnessStoppedTicks;

		/// <summary>Takes one connected player out: off the send schedule, despawned to the pool, its connection closed.</summary>
		private void ReleaseConnectedPlayer(int index)
		{
			ConnectedSimulatedPlayer player = connectedPlayers[index];
			connectedPlayers.RemoveAt(index);
			ReleaseConnectedPlayer(player);
		}

		private void ReleaseConnectedPlayer(ConnectedSimulatedPlayer player)
		{
			if (player.Connection != null)
			{
				sceneServer?.UnscheduleHarnessPlayer(player.Connection);
			}
			if (player.Instance != null && player.Instance.IsSpawned && harnessNetworkManager != null)
			{
				PersistentPool.Despawn(harnessNetworkManager, player.Instance);
			}
			simulatedPlayers.Remove(player.Instance);
			harnessTransport?.Disconnect(player.TransportId);
		}

		/// <summary>
		/// The connected players of <paramref name="run"/> stop playing now and leave over the next frames; players who
		/// disconnect in numbers are taken out the same way (<see cref="FishNet.Transporting.PacedStops"/>).
		/// </summary>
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
			if (connectedPlayers.Count == 0 && harnessTicking && harnessNetworkManager != null)
			{
				harnessNetworkManager.TimeManager.OnPreTick -= Harness_OnPreTick;
				harnessTicking = false;
			}
		}

		/// <summary>The harness's line for a run's report: what the server wrote for its connections, per connection.</summary>
		private string DescribeHarnessTraffic(SimulationRun run, double seconds)
		{
			if (harnessTransport == null || run.HarnessConnections <= 0)
			{
				return null;
			}
			long bytes = harnessTransport.BytesSent - run.HarnessBytesAtStart;
			long segments = harnessTransport.SegmentsSent - run.HarnessSegmentsAtStart;
			int count = run.HarnessConnections;
			return $"Connected harness: {count} connection(s); the server wrote {bytes / seconds / 1000.0:0.0} kB/s of game data to them, " +
				$"{bytes / seconds / count / 1000.0:0.00} kB/s and {segments / seconds / count:0.0} segments/s each (counted at the transport and dropped, no wire overhead).";
		}
	}
}
