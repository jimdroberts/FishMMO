using FishNet.Connection;
using FishNet.Managing.Scened;
using SceneManager = FishNet.Managing.Scened.SceneManager;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Logging;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Manages scene server node services, scene loading/unloading, and heartbeat updates to the world server.
	/// Tracks scene instances, handles connection events, and synchronizes scene state with the database.
	/// Game logic and Broadcasts run synchronously on the main thread.
	/// Database operations are async to avoid blocking the main thread.
	/// Results from async DB queries that require main-thread state changes are marshalled
	/// via ISceneServerSystemMainThreadQueueData.
	/// </summary>
	[CreateAssetMenu(fileName = "SceneServerSystem", menuName = "FishMMO/Server/SceneServer/Scene Server System", order = 1)]
	[RequiresDataContainer(typeof(SceneInstanceMappingData))]
	[RequiresDataContainer(typeof(SceneServerRuntimeData))]
	[RequiresDataContainer(typeof(SceneServerSystemMainThreadQueueData))]
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public partial class SceneServerSystem : ServerBehaviour, ISceneServerSystem<NetworkConnection>
	{
		/// <summary>
		/// Maximum number of queued main-thread actions processed per frame.
		/// This time-slices queue draining to avoid frame spikes.
		/// </summary>
		[Header("Main Thread Dispatch")]
		[Tooltip("Max queued scene-server actions drained from main-thread queue per frame")]
		[SerializeField] private int maxMainThreadActionsPerFrame = 100;

		/// <summary>
		/// Maximum time a startup database call may block the main thread before initialization
		/// fails. Matches the LoginServer registration timeout.
		/// </summary>
		private const int dbStartupTimeoutMs = 30_000;

		/// <summary>
		/// Maximum time a shutdown database call may block the main thread. Shorter than startup:
		/// process exit must not wait on an unresponsive database.
		/// </summary>
		private const int dbShutdownTimeoutMs = 5_000;

		/// <summary>Writes this process's bandwidth to the database once a minute. Null until initialised.</summary>
		private ServerBandwidthRecorder bandwidthRecorder;
		private ServerTrafficBreakdown trafficBreakdown;
		/// <summary>Logs collections, heap and the estimated allocation rate once a minute. Null until initialised.</summary>
		private ServerAllocationMeter allocationMeter;
		private ServerTickPhaseMeter tickPhaseMeter;

		/// <summary>
		/// Maximum pending scene load age in seconds before failing and removing the request.
		/// </summary>
		[Header("Pending Scene Protection")]
		[Tooltip("Maximum pending scene load age in seconds before failing the request")]
		[SerializeField] private float pendingSceneTimeoutSeconds = 60.0f;

		/// <summary>
		/// Interval in seconds between bounded pending-scene cleanup sweeps.
		/// </summary>
		[Tooltip("Seconds between bounded pending-scene cleanup sweeps")]
		[SerializeField] private float pendingSceneSweepIntervalSeconds = 2.0f;

		/// <summary>
		/// Maximum number of expired pending scenes removed per sweep pass.
		/// </summary>
		[Tooltip("Maximum expired pending scenes removed per sweep")]
		[SerializeField] private int pendingSceneSweepMaxRemovals = 64;

		/// <summary>
		/// Maximum number of scene load requests dequeued from the database per pulse.
		/// Prevents a flooded DB queue from loading hundreds of scenes in one cycle.
		/// </summary>
		[Header("Scene Load Throttling")]
		[Tooltip("Max scene load requests dequeued from DB per pulse")]
		[SerializeField] private int maxScenesLoadedPerPulse = 3;

		/// <summary>
		/// Interval (in seconds) between heartbeat pulses to the database.
		/// </summary>
		[SerializeField]
		private float pulseRate = 5.0f;

		/// <summary>
		/// Gets or sets the pulse rate for heartbeat updates.
		/// </summary>
		public float PulseRate { get { return pulseRate; } set { pulseRate = value; } }

		/// <summary>How many pulses another scene server may have missed and still be left a scene.</summary>
		private const float PeerPulsesMissed = 3.0f;

		/// <summary>
		/// How long, in pulses, a fresh scene is left for a server with less to do. Just over one, since the other server's
		/// pulse may fall at any point of ours.
		/// </summary>
		private const float PeerPulsesLeft = 1.1f;
		/// <summary>
		/// Cache of world scene details, including max clients per scene.
		/// </summary>
		[SerializeField]
		private WorldSceneDetailsCache worldSceneDetailsCache;

		/// <summary>
		/// Cache of world scene details, including max clients per scene.
		/// </summary>
		public WorldSceneDetailsCache WorldSceneDetailsCache { get { return worldSceneDetailsCache; } }

		/// <summary>
		/// Called once to initialize the scene server system. Registers the server in the database and subscribes to connection and scene events.
		/// </summary>
		/// <summary>
		/// Synchronous entry point. This system registers itself in the database, so it must be
		/// initialized through <see cref="InitializeOnceAsync"/>; reaching this method means the
		/// asynchronous startup chain was bypassed.
		/// </summary>
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			Log.Error("SceneServerSystem",
				"InitializeOnce called directly. This system performs database I/O and must be " +
				"initialized via InitializeOnceAsync (Server drives this through the async startup chain).");
			return ServerComponentInitializationStatus.InitializationFailed;
		}

		/// <summary>
		/// Keys the scene server configuration may set to tune per-observer streaming. Each is
		/// optional; absent keys leave <see cref="ObserverStreamingPolicy"/> at its defaults.
		/// </summary>
		private static readonly string[] ObserverStreamingConfigurationKeys =
		{
			"ObserverFullRateCap",
			"ObserverCombatWeight",
			"ObserverPartyWeight",
			"ObserverGuildWeight",
			"ObserverDistanceWeight",
			"ObserverDensityRadius",
			"ObserverLowDensity",
			"ObserverHighDensity",
			"ObserverRangeScaleAtHighDensity",
			"ObserverMinimumRange",
			"ObserverRescheduleTicks",
			"ObserverLodBands",
			"ObserverEngagementRange",
			"ObserverVisibilityBudget",
			"ObserverVisibilityBudgets",
			"ObserverVisibilityBudgetHysteresis",
			"ObserverEngagedFullRateBudget",
			"ObserverEngagementRangeCeiling",
			"ObserverEngagementRangeMargin",
			"ObserverMaxSendInterval",
			"ObserverByteBudget",
			"ObserverUpdateCostBytes",
			"ObserverIdleCostShare",
			"ObserverResourceInterest",
			"ObserverBlowMemoryTicks",
			"ObserverMinimumVisibleTicks",
			"ObserverMinimumHiddenTicks",
			"ObserverCombatEffectRange",
			"ObserverHoldStandingMargin",
		};

		/// <summary>
		/// Pushes any observer-streaming keys present in the server configuration into
		/// <see cref="ObserverStreamingPolicy"/>. See that type for what each key means.
		/// </summary>
		private void ApplyObserverStreamingConfiguration()
		{
			if (Server.Configuration == null)
			{
				return;
			}

			foreach (string key in ObserverStreamingConfigurationKeys)
			{
				if (!Server.Configuration.TryGetString(key, out string value))
				{
					continue;
				}
				if (!ObserverStreamingPolicy.ApplySetting(key, value))
				{
					_ = Log.Warning("SceneServerSystem", $"Ignoring malformed observer streaming setting {key}={value}");
				}
			}

			_ = Log.Info("SceneServerSystem",
				$"Observer streaming: cap={ObserverStreamingPolicy.FullRateObserverCap} " +
				$"density={ObserverStreamingPolicy.LowDensity}..{ObserverStreamingPolicy.HighDensity}@{ObserverStreamingPolicy.DensityRadius}m " +
				$"scale={ObserverStreamingPolicy.RangeScaleAtHighDensity} minRange={ObserverStreamingPolicy.MinimumRange}m " +
				$"reschedule={ObserverStreamingPolicy.RescheduleIntervalTicks} ticks " +
				$"maxSendInterval={ObserverStreamingPolicy.MaxSendInterval} " +
				$"visibilityBudget(unclassified)={ObserverStreamingPolicy.VisibilityBudget} budgetOverrides={DescribeBudgetOverrides()} " +
				$"byteBudget={(ObserverStreamingPolicy.ByteBudget > 0 ? $"{ObserverStreamingPolicy.ByteBudget}B/s update={ObserverStreamingPolicy.UpdateCostBytes}B idle={ObserverStreamingPolicy.IdleCostShare}" : "off")} " +
				$"hold visible/hidden={ObserverStreamingRegistry.MinimumVisibleTicks}/{ObserverStreamingRegistry.MinimumHiddenTicks} ticks within {ObserverStreamingRegistry.HoldStandingMargin:0.##} of the cut " +
				$"blowMemory={ObserverStreamingPolicy.BlowMemoryTicks} ticks resourceInterest={(ObserverStreamingPolicy.ResourceInterest ? "on" : "off")} " +
				$"combatEffects={(ObserverStreamingPolicy.CombatEffectRange > 0f ? $"{ObserverStreamingPolicy.CombatEffectRange:0}m" : "everyone")}");
		}

		/// <summary>
		/// The per-classification budget overrides in force, or "none (asset values)". Budgets
		/// normally live on the ClassifiedDistanceCondition assets; only an operator override is
		/// worth announcing here, because it is the one thing the assets cannot tell a reader.
		/// </summary>
		private static string DescribeBudgetOverrides()
		{
			System.Text.StringBuilder sb = new System.Text.StringBuilder();
			foreach (ObserverClassification classification in System.Enum.GetValues(typeof(ObserverClassification)))
			{
				if (!ObserverStreamingPolicy.HasVisibilityBudgetOverride(classification))
				{
					continue;
				}
				if (sb.Length > 0)
				{
					sb.Append(',');
				}
				sb.Append(classification).Append(':')
					.Append(ObserverStreamingPolicy.ResolveVisibilityBudget(classification, 0));
			}
			return sb.Length > 0 ? sb.ToString() : "none (asset values)";
		}

		/// <summary>
		/// Keys the scene server configuration may set to tune scene placement. Each is optional;
		/// absent keys leave <see cref="SceneServerPlacementPolicy"/> at its defaults.
		/// </summary>
		private static readonly string[] PlacementConfigurationKeys =
		{
			"PlacementSoftCapScenes",
			"PlacementHardCapScenes",
			"PlacementSoftCapCharacters",
			"PlacementHardCapCharacters",
			"PlacementSoftLoadPercent",
			"PlacementHardLoadPercent",
			"PlacementLoadReleaseSeconds",
			"PlacementLoadSmoothingSeconds",
		};

		/// <summary>The scene server configuration keys <see cref="SceneCapacityLedger.ApplySetting"/> reads.</summary>
		private static readonly string[] CapacityConfigurationKeys =
		{
			"CapacitySpawnSlots",
			"CapacityLiveNpcs",
			"CapacitySceneObjects",
		};

		/// <summary>Monotonic seconds of the last players line, and what it said, so it is written once a minute and only on change.</summary>
		private double lastPlayersLineAt = double.NegativeInfinity;
		private int lastPlayersLogged = -1, lastScenesLogged = -1;

		/// <summary>The capacity that last stopped placement, so the log says so once per change rather than every pulse.</summary>
		private string lastCapacityShortfall;

		/// <summary>Cached so the per-pulse capacity backstop allocates no delegate.</summary>
		private Func<long, bool> isSceneStillHere;

		/// <summary>The mapping the cached <see cref="isSceneStillHere"/> reads; set on the main thread before each use.</summary>
		private ISceneInstanceMappingData capacityMapping;

		/// <summary>
		/// Pushes any placement keys present in the server configuration into
		/// <see cref="SceneServerPlacementPolicy"/>. See that type for what each key means.
		/// </summary>
		private void ApplyPlacementConfiguration()
		{
			if (Server.Configuration == null)
			{
				return;
			}

			for (int i = 0; i < PlacementConfigurationKeys.Length; ++i)
			{
				string key = PlacementConfigurationKeys[i];
				if (!Server.Configuration.TryGetInt(key, out int value))
				{
					continue;
				}
				if (!SceneServerPlacementPolicy.ApplySetting(key, value))
				{
					_ = Log.Warning("SceneServerSystem", $"Ignoring malformed placement setting {key}={value}");
				}
			}

			// The player-owned and transient object caps, here as well as in the modules that count them, so they are
			// configured and summarised whichever modules the server runs.
			ServerObjectCaps.Configure(new ServerObjectCaps.IntSetting(Server.Configuration.TryGetInt));

			SceneCapacityLedger capacity = SceneCapacityLedger.Process;
			for (int i = 0; i < CapacityConfigurationKeys.Length; ++i)
			{
				string key = CapacityConfigurationKeys[i];
				if (Server.Configuration.TryGetInt(key, out int value) && !capacity.ApplySetting(key, value))
				{
					_ = Log.Warning("SceneServerSystem", $"Ignoring malformed capacity setting {key}={value}");
				}
			}
			_ = Log.Info("SceneServerSystem",
				$"Scene capacity: spawn slots {capacity.SpawnSlotBudget}, live NPCs {capacity.LiveBudget} (instances set theirs aside), " +
				$"scene object ids {capacity.SceneObjectBudget}; a scene is claimed only while each has room for the largest scene.");

			/* Logged at startup because a misconfigured cap is otherwise invisible: it does not
			 * error, it just quietly stops this server taking work and the symptom shows up on a
			 * different machine as uneven load. */
			_ = Log.Info("SceneServerSystem",
				$"Scene placement: scenes soft={SceneServerPlacementPolicy.SoftCapScenes} " +
				$"hard={SceneServerPlacementPolicy.HardCapScenes}, " +
				$"characters soft={SceneServerPlacementPolicy.SoftCapCharacters} " +
				$"hard={SceneServerPlacementPolicy.HardCapCharacters}, " +
				(SceneServerPlacementPolicy.LoadBrakeEnabled
					? $"load soft={SceneServerPlacementPolicy.SoftLoad * 100f:0}% hard={SceneServerPlacementPolicy.HardLoad * 100f:0}% of the tick budget " +
						$"(smoothed over {SceneServerPlacementPolicy.LoadSmoothingSeconds:0} s; braked until under soft for {SceneServerPlacementPolicy.LoadReleaseSeconds:0} s" +
						(SceneServerAdmissionColumn.ColumnAvailable ? ")" : "; admission is not reported to the world server until scene_servers.admission_closed exists)")
					: "load brake off (PlacementHardLoadPercent=0)"));
		}

		/// <summary>
		/// Initializes the system and registers it in the database without blocking the Unity
		/// main thread.
		/// </summary>
		/// <remarks>
		/// Awaits here deliberately capture Unity's SynchronizationContext (no
		/// <c>ConfigureAwait(false)</c>), so execution resumes on the main thread and the Unity
		/// and FishNet APIs used below stay legal.
		/// </remarks>
		public override async Task<ServerComponentInitializationStatus> InitializeOnceAsync(CancellationToken cancellationToken)
		{
			if (Server == null)
			{
				_ = Log.Error("SceneServerSystem", "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			ApplyObserverStreamingConfiguration();
			ApplyPlacementConfiguration();
			ApplyNetworkScheduleConfiguration();
			// The first chunk of prop collision sets up its types and methods here, not in the frame the first player arrives.
			PropColliderStreamer.WarmUp();

			if (!Server.DataContainerRegistry.TryGet<ISceneServerSystemMainThreadQueueData>(out _))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ISceneServerSystemMainThreadQueueData not found");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ISceneInstanceMappingData not found");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
			{
				_ = Log.Error("SceneServerSystem", "InitializeOnce: ISceneServerRuntimeData not found");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			if (Server.NetworkWrapper.NetworkManager.SceneManager == null)
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: SceneManager not found");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			if (!Server.AddressProvider.TryGetServerIPAddress(out ServerAddress server))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: Could not get server IP address");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			if (!Server.BehaviourRegistry.TryGet(out ICharacterSystem<NetworkConnection, Scene> characterSystem))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ICharacterSystem not found");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<NetworkConnection>>(out var characterMappingData))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ICharacterMappingData not found");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			if (Server.Database?.ServiceRegistry == null)
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: Database ServiceRegistry is null");
				return ServerComponentInitializationStatus.FailedToGetDbContext;
			}

			if (!Server.Database.ServiceRegistry.TryGet<ISceneServerService>(out var sceneServerService))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ISceneServerService not found");
				return ServerComponentInitializationStatus.FailedToGetDbContext;
			}

			if (!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ISceneService not found");
				return ServerComponentInitializationStatus.FailedToGetDbContext;
			}

			// Scene manager events
			Server.NetworkWrapper.NetworkManager.SceneManager.OnLoadEnd += SceneManager_OnLoadEnd;
			Server.NetworkWrapper.NetworkManager.SceneManager.OnUnloadEnd += SceneManager_OnUnloadEnd;

			// Character system events
			characterSystem.OnDisconnect += CharacterSystem_OnDisconnect;
			characterSystem.OnAfterLoadCharacter += CharacterSystem_OnAfterLoadCharacter;

			// Register scene server in database. UnitySyncOverAsync keeps the async work off
			// Unity's SynchronizationContext (blocking on it here would deadlock startup) and
			// bounds the wait so an unreachable database fails initialization instead of hanging.
			// Capture Unity API values on the main thread before dispatching.
			/* Registered under the configured ServerName, as the login and world servers are. This used
			 * to be the behaviour asset's own name ("SceneServerSystem"), the same on every scene server:
			 * scene_servers upserts ON CONFLICT (name), so every scene server shared one row and one ID,
			 * and each one's startup DeleteBySceneServerAsync(id) below wiped the scenes the others were
			 * hosting. It also never matched the name the health monitor pulses against. */
			if (!Server.Configuration.TryGetString("ServerName", out string serverName) || string.IsNullOrWhiteSpace(serverName))
			{
				_ = Log.Error("SceneServerSystem", "Failed to initialize: ServerName not configured");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}
			string serverAddress = server.Address;
			ushort serverPort = server.Port;
			int characterCount = characterMappingData.ConnectionCharacters.Count;
			DatabaseResult<(long ServerId, SceneServerData ServerData)> persistResult =
				await sceneServerService.PersistAsync(serverName, serverAddress, serverPort, characterCount, runtimeData.IsLocked, cancellationToken);

			if (!persistResult.IsSuccess)
			{
				_ = Log.Error("SceneServerSystem", $"Failed to register scene server in database: [{persistResult.ErrorCode}] {persistResult.ErrorMessage} (IsTransient={persistResult.IsTransient})");
				return ServerComponentInitializationStatus.FailedToGetDbContext;
			}

			long id = persistResult.Data.ServerId;
			runtimeData.ID = id;

			// Delete any stale scenes for this server
			DatabaseResult<int> cleanupResult = await sceneService.DeleteBySceneServerAsync(id, cancellationToken);
			if (!cleanupResult.IsSuccess)
			{
				_ = Log.Warning("SceneServerSystem", $"Failed to clean up stale scenes for server {id}: [{cleanupResult.ErrorCode}] {cleanupResult.ErrorMessage}");
			}

			/* And the characters its previous run still holds. A run that was killed, or crashed, never handed them back, and
			 * until their leases lapse (two minutes) no server lets them in. Nobody has been claimed by this run yet, so every
			 * claim under this id is the old one's. */
			if (Server.Database.ServiceRegistry.TryGet<ICharacterService>(out var characterService))
			{
				DatabaseResult<int> freed = await characterService.ReleaseAllByOwnerAsync(id, cancellationToken);
				if (!freed.IsSuccess)
				{
					_ = Log.Warning("SceneServerSystem", $"Failed to free the characters server {id}'s previous run still held: [{freed.ErrorCode}] {freed.ErrorMessage}");
				}
				else if (freed.Data > 0)
				{
					_ = Log.Warning("SceneServerSystem", $"Freed {freed.Data} character(s) that server {id}'s previous run never handed back: it ended without its shutdown save.");
				}
			}

			// World clock (core), then the modules' services that run on it (the weather). See SceneServerSystem.WorldClock and
			// SceneServerServices.
			InitializeNetworkSchedule(characterSystem);
			InitializeWorldClock(characterSystem);
			InitializeModuleServices(characterSystem, characterMappingData);

			// Periodic callbacks
			if (Server is IPeriodicUpdateSystem periodicSystem)
			{
				periodicSystem.RegisterPeriodicCallback(PulseRate, OnPeriodicPulse);
			}

			maxMainThreadActionsPerFrame = Mathf.Max(1, maxMainThreadActionsPerFrame);
			pendingSceneTimeoutSeconds = Mathf.Max(5.0f, pendingSceneTimeoutSeconds);
			pendingSceneSweepIntervalSeconds = Mathf.Max(0.25f, pendingSceneSweepIntervalSeconds);
			pendingSceneSweepMaxRemovals = Mathf.Max(1, pendingSceneSweepMaxRemovals);
			maxScenesLoadedPerPulse = Mathf.Max(1, maxScenesLoadedPerPulse);
			runtimeData.EndPulse();
			runtimeData.NextPendingSceneSweepAt = MonotonicClock.NowSeconds;

			// Bandwidth statistics for the Control Panel. See ServerBandwidthRecorder.
			bandwidthRecorder = ServerBandwidthRecorder.TryStart(Server, ServerType.Scene);
			// Per-connection traffic by message type, when the configuration asks (TrafficBreakdownSeconds). See ServerTrafficBreakdown.
			trafficBreakdown = ServerTrafficBreakdown.TryStart(Server);
			// Collections, heap and allocation rate once a minute: the live check that the frame and tick paths stay allocation-free. See ServerAllocationMeter.
			allocationMeter = ServerAllocationMeter.TryStart(Server);
			tickPhaseMeter = ServerTickPhaseMeter.TryStart(Server);
			// The overload brake reads the clock the meter just turned on, from the first pulse.
			ResetLoadBrake();
			// How hosted scenes advance physics (SceneServer.cfg PhysicsStep; Simulate unless it says SyncOnly).
			string physicsStep = null;
			Server.Configuration?.TryGetString("PhysicsStep", out physicsStep);
			_ = Log.Info("SceneServerSystem", $"Physics step: {PhysicsTicker.Configure(physicsStep)}.");
			// Whether this process takes queued world scenes (SceneServer.cfg SceneClaims; anything but "false" takes them).
			string sceneClaims = null;
			Server.Configuration?.TryGetString("SceneClaims", out sceneClaims);
			claimsScenes = !string.Equals(sceneClaims?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
			if (!claimsScenes)
			{
				_ = Log.Info("SceneServerSystem", "Taking no queued scenes (SceneServer.cfg SceneClaims=false): only load tests' own copies run here.");
			}
			// Job worker threads (SceneServer.cfg JobWorkerCount; unset keeps Unity's default).
			string jobWorkers = null;
			Server.Configuration?.TryGetString("JobWorkerCount", out jobWorkers);
			_ = Log.Info("SceneServerSystem", ServerJobWorkers.Configure(jobWorkers));
			// The motor's batch shadow (SceneServer.cfg MotorQueryShadowEveryTicks; absent or 0 = off): a diagnostic that reruns
			// one tick in N of the players' motor queries as job batches and compares the answers (MotorQueryShadow).
			string motorShadow = null;
			if (Server.Configuration != null && Server.Configuration.TryGetString("MotorQueryShadowEveryTicks", out motorShadow) &&
				int.TryParse(motorShadow, out int shadowEvery) && shadowEvery > 0)
			{
				KinematicCharacterController.MotorQueryShadow.EveryTicks = shadowEvery;
				_ = Log.Info("SceneServerSystem", $"Motor batch shadow: one tick in {shadowEvery}.");
				// MotorQueryShadowBatch=false skips the PhysX batch comparison; UnityPhysicsShadow=true answers the same queries
				// against Unity Physics mirrors of the scenes as well (FishMMO.Collision.MotorPhysicsShadow).
				if (Server.Configuration.TryGetString("MotorQueryShadowBatch", out string batch) && bool.TryParse(batch, out bool batchOn))
				{
					KinematicCharacterController.MotorQueryShadow.BatchCheck = batchOn;
				}
				if (Server.Configuration.TryGetString("UnityPhysicsShadow", out string unityPhysics) && bool.TryParse(unityPhysics, out bool unityOn) && unityOn)
				{
					if (Server.Configuration.TryGetString("UnityPhysicsShadowFlipTerrain", out string flip) && bool.TryParse(flip, out bool flipOn))
					{
						FishMMO.Collision.SceneAssetCollisionWorld.FlipTerrainDiagonals = flipOn;
					}
					FishMMO.Collision.MotorPhysicsShadow.Enable();
					_ = Log.Info("SceneServerSystem", $"Unity Physics shadow on (terrain diagonals flipped: {FishMMO.Collision.SceneAssetCollisionWorld.FlipTerrainDiagonals}).");
				}
			}

			// MotorCollision=UnityPhysics (the default, as on the client) answers every character motor's collision queries with
			// Unity Physics mirrors of the scenes (FishMMO.Collision.MotorCollisionWorlds); MotorCollision=PhysX keeps PhysX.
			string motorCollision = null;
			Server.Configuration?.TryGetString("MotorCollision", out motorCollision);
			if (UsesUnityPhysicsMotorCollision(motorCollision))
			{
				FishMMO.Collision.MotorCollisionWorlds.Enable();
				if (KinematicCharacterController.MotorQueryShadow.DescribeOther == null)
				{
					KinematicCharacterController.MotorQueryShadow.DescribeOther = FishMMO.Collision.MotorCollisionWorlds.Describe;
				}
				_ = Log.Info("SceneServerSystem", "Motor collision on Unity Physics.");
			}
			else
			{
				_ = Log.Info("SceneServerSystem", "Motor collision on PhysX (SceneServer.cfg MotorCollision=PhysX).");
			}

			// MotorStepMode=Parallel (the default) steps every player's motor in one batch on the job workers between the rest
			// of their ticks (MotorStepBatch); Batched keeps that batch on the main thread; Inline steps each in its own tick.
			string motorStepMode = null;
			Server.Configuration?.TryGetString("MotorStepMode", out motorStepMode);
			MotorStepBatch.Mode = string.IsNullOrWhiteSpace(motorStepMode) ? MotorStepMode.Parallel : MotorStepBatch.Parse(motorStepMode);
			_ = Log.Info("SceneServerSystem", $"Player motors step {MotorStepBatch.Mode}.");
			// The timed observer pass runs on the main thread while the workers step the motors, rather than in Update.
			MotorStepBatch.WhileStepping = RunTimedObserversWhileMotorsStep;
			// The workers begin on the motors already prepared while the main thread prepares the rest.
			MotorStepBatch.StartEvery = 64;
			// The players' reconciles are encoded on the workers while the main thread goes on with the tick. The reconcile's
			// arrays are made anew when they change (ReconcileArrayReuse), and its serializers share nothing.
			FishNet.Object.Prediction.ReconcileEncodeBatch.StartEvery = 32;
			// Packets are compressed on the workers before they are sent.
			FishNet.Managing.Transporting.TransportManager.PrepareOutgoingMinimum = 32;
			// The regions' overlaps are asked together; a region says when its triggers may have changed the world (Region.Fire).
			FishNet.Component.Prediction.NetworkColliderPostPhysicsList.BatchServerQueries = true;
			// Other ways of doing the same work, each a key of SceneServer.cfg by its name; a load test can compare two values.
			// Off: it changes one read (a buff tick's attack direction from a later-finishing attacker), see BatchPoseWrites.
			ServerSwitches.Add("MotorBatchPoseWrites", () => MotorStepBatch.BatchPoseWrites, value => MotorStepBatch.BatchPoseWrites = value, Server.Configuration);
			ServerSwitches.Add("PlayerWalkOrder", () => PlayerWalk.Order, value => PlayerWalk.Order = value, Server.Configuration);
			// The players' walks from the schedule's own rows: pre-ticks without calling the players, passes only for those with work.
			ServerSwitches.Add("PlayerTickRows", () => PlayerWalk.Rows, value => PlayerWalk.Rows = value, Server.Configuration);
			ServerSwitches.Add("PlayerCopyPassMode", () => PlayerCopyPasses.Mode, value => PlayerCopyPasses.Mode = value, Server.Configuration);
			ServerSwitches.Add("HoldReconciles", () => CharacterPredictionController.HoldReconciles, value => CharacterPredictionController.HoldReconciles = value, Server.Configuration);
			ServerSwitches.Add("HeldResourcePushes", () => CharacterAttributeController.HeldResourcePushes, value => CharacterAttributeController.HeldResourcePushes = value, Server.Configuration);
			ServerSwitches.Add("CheckHeldReconciles", () => CharacterPredictionController.CheckHeldReconciles, value => CharacterPredictionController.CheckHeldReconciles = value, Server.Configuration);
			ServerSwitches.Add("FramesEncodedOnWorkers", () => FishNet.Component.Transforming.NetworkTransformFrames.EncodeOnWorkers,
				value => FishNet.Component.Transforming.NetworkTransformFrames.EncodeOnWorkers = value, Server.Configuration);
			ServerSwitches.Add("TimedObserversReadOnce", () => FishNet.Managing.Server.ServerObjects.CacheTimedPassReads,
				value => FishNet.Managing.Server.ServerObjects.CacheTimedPassReads = value, Server.Configuration);
			ServerSwitches.Add("RankingSetsIntervals", () => ObserverStreamingRegistry.ApplyLimitsOnWorkers, value => ObserverStreamingRegistry.ApplyLimitsOnWorkers = value, Server.Configuration);
			ServerSwitches.AddCheck("HoldReconciles", () => CharacterPredictionController.HeldReconcilesChecked, () => CharacterPredictionController.HeldReconcilesChanged);
			ServerSwitches.AddCheck("HeldResourcePushes", () => CharacterAttributeController.HeldPushesChecked, () => CharacterAttributeController.HeldPushDisagreements);
			ServerSwitches.AddCheck("PlayerTickRows", () => PlayerWalk.RowsChecked, () => PlayerWalk.RowsDisagreed);
			ServerSwitches.Add("ReconcileParts", () => CharacterPredictionController.ReconcileParts, value => CharacterPredictionController.ReconcileParts = value, Server.Configuration);
			ServerSwitches.AddCheck("ReconcileParts", () => CharacterPredictionController.ReconcilePartsChecked, () => CharacterPredictionController.ReconcilePartsDisagreed);
			ServerSwitches.Add("ReconcileReports", () => CharacterPredictionController.ReconcileReports, value => CharacterPredictionController.ReconcileReports = value, Server.Configuration);
			ServerSwitches.AddCheck("ReconcileReports", () => CharacterPredictionController.ReconcileReportsChecked, () => CharacterPredictionController.ReconcileReportsMissed);
			ServerSwitches.Add("ResourceScanQuickOut", () => CharacterAttributeController.ResourceScanQuickOut, value => CharacterAttributeController.ResourceScanQuickOut = value, Server.Configuration);
			ServerSwitches.AddCheck("ResourceScanQuickOut", () => CharacterAttributeController.ResourceScanQuickOutsChecked, () => CharacterAttributeController.ResourceScanQuickOutDisagreements);
			ServerSwitches.Add("SendWrittenStatesOnly", () => FishNet.Managing.Predicting.PredictionManager.SendWrittenStatesOnly, value => FishNet.Managing.Predicting.PredictionManager.SendWrittenStatesOnly = value, Server.Configuration);
			// Characters' bodies out of PhysX contact pairs (only with PhysicsStep=SyncOnly, where nothing reads them); queries still find them.
			ServerSwitches.Add("CharacterContacts", () => CharacterContacts.Mode, value => CharacterContacts.Mode = value, Server.Configuration);
			ServerSwitches.AddCheck("CharacterContacts", () => CharacterContacts.Checked, () => CharacterContacts.Missed);
			// A region whose overlap found the same colliders in the same order as last tick keeps its set without reading them again.
			ServerSwitches.Add("RepeatedRegionHits", () => FishNet.Component.Prediction.NetworkCollider.RepeatedHits,
				value => FishNet.Component.Prediction.NetworkCollider.RepeatedHits = value, Server.Configuration);
			ServerSwitches.AddCheck("RepeatedRegionHits", () => FishNet.Component.Prediction.NetworkCollider.RepeatedHitsChecked,
				() => FishNet.Component.Prediction.NetworkCollider.RepeatedHitsWrong);
			ServerSwitches.Add("MotorKernel", () => MotorKernelBatch.Mode, value => MotorKernelBatch.Mode = value, Server.Configuration);
			ServerSwitches.AddCheck("MotorKernel", () => MotorKernelBatch.Checked, () => MotorKernelBatch.Disagreed);
			// The players' weather exposure samples worked out on the workers after the motors; a step takes its own only while it still stands.
			ServerSwitches.Add("WeatherOnWorkers", () => WeatherExposureWorkers.Mode, value => WeatherExposureWorkers.Mode = value, Server.Configuration);
			ServerSwitches.AddCheck("WeatherOnWorkers", () => WeatherExposureWorkers.Checked, () => WeatherExposureWorkers.Disagreed);

			_ = Log.Debug("SceneServerSystem", $"Initialized (ServerID={id}, Address={server.Address}:{server.Port}, CharacterCount={characterCount})");
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <summary>FishNet's timed observer slice for this tick, run while the job workers step the motors (MotorStepBatch.WhileStepping).</summary>
		private void RunTimedObserversWhileMotorsStep()
		{
			FishNet.Managing.NetworkManager networkManager = Server != null && Server.NetworkWrapper != null ? Server.NetworkWrapper.NetworkManager : null;
			if (networkManager != null && networkManager.ServerManager != null && networkManager.ServerManager.Objects != null)
			{
				networkManager.ServerManager.Objects.RunTimedObserversInTick();
			}
		}

		/// <summary>
		/// Called when the system is being destroyed. Unsubscribes from events and deletes scene data from the database.
		/// </summary>
		/// <summary>
		/// Whether SceneServer.cfg's MotorCollision value puts the character motors on Unity Physics: everything but
		/// "PhysX" does, unset included, as on the client (Client.Initialize), so both peers predict against the same backend.
		/// </summary>
		public static bool UsesUnityPhysicsMotorCollision(string value) =>
			!string.Equals(value?.Trim(), "PhysX", StringComparison.OrdinalIgnoreCase);

		public override void OnDeinitialize()
		{
			if (MotorStepBatch.WhileStepping == (System.Action)RunTimedObserversWhileMotorsStep)
			{
				MotorStepBatch.WhileStepping = null;
				MotorStepBatch.StartEvery = 0;
				FishNet.Object.Prediction.ReconcileEncodeBatch.StartEvery = 0;
				FishNet.Managing.Transporting.TransportManager.PrepareOutgoingMinimum = 0;
				FishNet.Component.Prediction.NetworkColliderPostPhysicsList.BatchServerQueries = false;
			}
			if (Server == null)
			{
				Log.Error("SceneServerSystem", "OnDeinitialize: Server is null");
				return;
			}

			// Drain any remaining queued main-thread actions
			DrainMainThreadQueue(drainAll: true);

			/* Drop every published difficulty ruleset.
			 *
			 * Static state, so it survives leaving play mode in the editor when domain reload is
			 * disabled — and a registry carried into the next session would describe the previous
			 * session's scenes, at handles the engine is free to hand out again. */
			DungeonDifficultyRegistry.Clear();
			DungeonRunRegistry.Clear();

			// The same reasoning: the admitted scenes are this session's, and the ledger is per process.
			SceneCapacityLedger.Process.ClearAdmitted();

			// Delete scene server data from database
			if (Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
			{
				Log.Debug("SceneServerSystem", $"Deinitializing: Removing Scene Server scenes (ServerID={runtimeData.ID})");

				if (Server.Database?.ServiceRegistry != null &&
					Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					// Blocking call during shutdown to ensure cleanup completes, bounded so an
					// unresponsive database cannot hold process exit open.
					if (UnitySyncOverAsync.TryRun(
						cancellationToken => sceneService.DeleteBySceneServerAsync(runtimeData.ID, cancellationToken),
						out DatabaseResult<int> cleanupResult,
						dbShutdownTimeoutMs))
					{
						if (!cleanupResult.IsSuccess)
						{
							Log.Warning("SceneServerSystem", $"Failed to clean up scene server from DB during shutdown (ServerID={runtimeData.ID}): [{cleanupResult.ErrorCode}] {cleanupResult.ErrorMessage}");
						}
					}
					else
					{
						Log.Warning("SceneServerSystem", $"Scene server DB cleanup timed out after {dbShutdownTimeoutMs}ms during shutdown (ServerID={runtimeData.ID})");
					}
				}
			}

			DeinitializeModuleServices();
			DeinitializeWorldClock();
			DeinitializeNetworkSchedule();

			// A shutdown that has been carried out must not still be pending in the database, or
			// an automatic restart stops again immediately. See ClearConsumedShutdownOnTeardown.
			ClearConsumedShutdownOnTeardown();

			// Periodic callbacks
			if (Server is IPeriodicUpdateSystem periodicSystem)
			{
				periodicSystem.UnregisterPeriodicCallback(OnPeriodicPulse);
			}

			// Character system events
			if (Server.BehaviourRegistry.TryGet(out ICharacterSystem<NetworkConnection, Scene> characterSystem))
			{
				characterSystem.OnDisconnect -= CharacterSystem_OnDisconnect;
				characterSystem.OnAfterLoadCharacter -= CharacterSystem_OnAfterLoadCharacter;
			}

			// Scene manager events
			var sceneManager = Server.NetworkWrapper?.NetworkManager?.SceneManager;
			if (sceneManager != null)
			{
				sceneManager.OnLoadEnd -= SceneManager_OnLoadEnd;
				sceneManager.OnUnloadEnd -= SceneManager_OnUnloadEnd;
			}

			if (Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeState))
			{
				runtimeState.EndPulse();
			}

			// Last, so the scene cleanup has the shutdown budget first: a bounded final bandwidth sample.
			trafficBreakdown?.Stop();
			trafficBreakdown = null;
			allocationMeter?.Stop();
			allocationMeter = null;
			tickPhaseMeter?.Stop();
			tickPhaseMeter = null;
			NetworkSendSchedule.Reset(Server?.NetworkWrapper?.NetworkManager, asServer: true);
			bandwidthRecorder?.Stop();
			bandwidthRecorder = null;
		}

		/// <summary>
		/// Drains queued main-thread actions from the ISceneServerSystemMainThreadQueueData container.
		/// </summary>
		private void DrainMainThreadQueue(bool drainAll)
		{
			DrainMainThreadQueue<ISceneServerSystemMainThreadQueueData>(maxMainThreadActionsPerFrame, drainAll);
		}

		/// <summary>
		/// Enqueues an action to be executed on the main thread.
		/// </summary>
		/// <param name="action">The action to enqueue.</param>
		private bool TryEnqueueMainThread(Action action)
		{
			return TryEnqueueMainThread<ISceneServerSystemMainThreadQueueData>(action);
		}

		/// <summary>
		/// Drains the main-thread queue each frame.
		/// </summary>
		protected override void OnUpdate(float deltaTime)
		{
			DrainMainThreadQueue(drainAll: false);
			OpenLoadedScenes();
			UpdateWorldClock(deltaTime);
			UpdateModuleServices(deltaTime);
		}

		/// <summary>
		/// Handles character disconnect events, adjusting scene character counts.
		/// </summary>
		/// <param name="conn">Network connection.</param>
		/// <param name="character">Player character that disconnected.</param>
		private void CharacterSystem_OnDisconnect(NetworkConnection conn, IPlayerCharacter character)
		{
			if (character == null)
			{
				return;
			}

			if (character.IsInInstance())
			{
				AdjustSceneCharacterCount(character.WorldServerID, character.InstanceSceneName, character.InstanceSceneHandle, -1);
			}
			else
			{
				AdjustSceneCharacterCount(character.WorldServerID, character.SceneName, character.SceneHandle, -1);
			}
		}

		/// <summary>
		/// Handles character load events, adjusting scene character counts.
		/// </summary>
		/// <param name="conn">Network connection.</param>
		/// <param name="character">Player character that loaded.</param>
		private void CharacterSystem_OnAfterLoadCharacter(NetworkConnection conn, IPlayerCharacter character)
		{
			if (character == null)
			{
				return;
			}

			if (character.IsInInstance())
			{
				AdjustSceneCharacterCount(character.WorldServerID, character.InstanceSceneName, character.InstanceSceneHandle, 1);
			}
			else
			{
				AdjustSceneCharacterCount(character.WorldServerID, character.SceneName, character.SceneHandle, 1);
			}
		}

		/// <summary>
		/// Adjusts the character count for a specific scene instance.
		/// </summary>
		/// <param name="worldServerID">World server ID.</param>
		/// <param name="sceneName">Scene name.</param>
		/// <param name="sceneID">Scene row ID identifying the instance.</param>
		/// <param name="amount">Amount to adjust by (+1 or -1).</param>
		public void AdjustSceneCharacterCount(long worldServerID, string sceneName, long sceneID, int amount)
		{
			if (TryGetSceneInstanceDetails(worldServerID,
											sceneName,
											sceneID,
											out ISceneInstanceDetails instance))
			{
				instance.AddCharacterCount(amount);
			}
			else
			{
				// Hard error: instance must exist after scene load. Silent failure
				// means character count stays 0, pulse reports StalePulse, and the
				// scene may be collected before the client finishes loading.
				Log.Error("SceneServerSystem",
					$"AdjustSceneCharacterCount: scene instance not found for " +
					$"World={worldServerID} Scene={sceneName} SceneID={sceneID} " +
					$"Amount={amount:+0;-#}. Character count will be stale.");
			}
		}

		/// <summary>
		/// Records that an instance's occupant left by choice rather than by losing its connection.
		/// </summary>
		/// <remarks>
		/// Called after the departure has been debited from the instance's population, so if this
		/// was the last occupant the instance is already empty and the next pulse reclaims it
		/// immediately instead of holding it for the idle timeout. See
		/// <see cref="ISceneInstanceDetails.VacatedDeliberately"/> for why the two cases differ.
		/// <para>
		/// A missing instance is not an error here, unlike in
		/// <see cref="AdjustSceneCharacterCount"/>: the instance may already have been unloaded by
		/// the very departure being recorded, and the only consequence of not marking a scene that
		/// no longer exists is nothing at all.
		/// </para>
		/// </remarks>
		/// <param name="worldServerID">World server ID.</param>
		/// <param name="sceneName">Instance scene name.</param>
		/// <param name="sceneID">Scene row ID identifying the instance.</param>
		public void NoteDeliberateInstanceExit(long worldServerID, string sceneName, long sceneID)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return;
			}

			if (TryGetSceneInstanceDetails(worldServerID, sceneName, sceneID, out ISceneInstanceDetails instance))
			{
				instance.VacatedDeliberately = true;
			}
		}

		/// <summary>
		/// Periodic callback that sends heartbeat pulses and processes scene state.
		/// </summary>
		/// <param name="deltaTime">Delta time parameter (unused).</param>
		private void OnPeriodicPulse(float deltaTime)
		{
			if (!Initialized ||
				Server == null ||
				Server.ServerState != ConnectionState.Started ||
				Server.BehaviourRegistry == null)
			{
				return;
			}

			/* Adopt whatever the last pulse read back, and act on any shutdown that is now due.
			 * Ahead of the pulse below so a server past its deadline stops rather than issuing
			 * another heartbeat and another round of scene work. */
			if (!ProcessControlState())
			{
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData) ||
				!Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData) ||
				!Server.DataContainerRegistry.TryGet<ICharacterMappingData<NetworkConnection>>(out var characterMappingData))
			{
				return;
			}

			SweepExpiredPendingScenes(mappingData);

			/* The local sweep runs on every pulse, whatever the database is doing.
			 *
			 * It used to sit behind TryBeginPulse, which is released only when the previous pulse's
			 * database round trips complete. During a database stall — minutes, at a 30s command
			 * timeout per query — expired instances stayed open, idle scenes stayed loaded, and the
			 * closing warnings were skipped, so an instance could close with nobody told. None of
			 * the sweep needs the gate: the buffers it fills are main-thread only, and the async
			 * pulse is handed copies of what it needs. Only that dispatch is gated, below. */
			SweepSceneInstances(mappingData, runtimeData);

			/* Claims recorded by placement for scenes no longer hosted or pending here (a failed load, an unload that did not
			 * release its own) go back after a grace, so a lost release cannot shrink this server's capacity for good. */
			capacityMapping = mappingData;
			isSceneStillHere ??= IsSceneStillHere;
			ServerObjectCaps.Update();
			SceneCapacityLedger.Process.ReleaseUnconfirmed(isSceneStillHere, MonotonicClock.NowSeconds);

			// Fire-and-forget async DB operations. One in flight at a time; a pulse that finds the
			// previous one still running skips its heartbeat and tries again next time.
			if (!runtimeData.TryBeginPulse())
			{
				return;
			}

			// Include bodies left behind by a combat logout. They are not in ConnectionCharacters
			// — they have no connection — but they are still resident, still simulated and still
			// holding a session claim, so reporting without them understates this server's load.
			int characterCount = characterMappingData.ConnectionCharacters.Count;
			if (Server.BehaviourRegistry.TryGet(out ICharacterSystem<NetworkConnection, Scene> lingerCharacterSystem))
			{
				characterCount += lingerCharacterSystem.LingeringCharacterCount;
			}

			LogPlayersIfChanged(characterCount, runtimeData.ScenePulseDataBuffer.Count);

			/* The overload brake: measured here on the main thread, handed to the async pulse by value. A braked process
			 * claims no scenes and reports no room for new players; nobody already here is touched. */
			ReadLoad(characterCount, runtimeData.ScenePulseDataBuffer.Count);
			float load = (float)loadMeter.Load;
			bool loadBraked = loadBrake.Engaged;

			// Snapshot pulse data before passing to async — the reusable buffer is main-thread only
			// and is refilled by the next pulse's sweep whether or not this one has finished.
			var pulseSnapshot = new List<(long SceneID, int CharacterCount)>(runtimeData.ScenePulseDataBuffer);

			/* The worlds this server currently hosts scenes for.
			 *
			 * A scene server is not owned by one world — DequeueAsync hands out whichever pending
			 * row is oldest, whatever world it belongs to — so a world-wide shutdown has to be
			 * looked up per world, and only for the worlds actually represented here. Collected
			 * on the main thread alongside everything else the pulse needs. */
			var hostedWorldIDs = new List<long>(mappingData.WorldScenes != null ? mappingData.WorldScenes.Count : 0);
			if (mappingData.WorldScenes != null)
			{
				foreach (long hostedWorldID in mappingData.WorldScenes.Keys)
				{
					hostedWorldIDs.Add(hostedWorldID);
				}
			}

			if (!TryEnqueueAsyncWork(() => PeriodicPulseAsync(runtimeData.ID, characterCount, load, loadBraked, pulseSnapshot, maxScenesLoadedPerPulse, hostedWorldIDs), runtimeData.ID))
			{
				runtimeData.EndPulse();
			}
		}

		/// <summary>
		/// The local half of the pulse: closes instances past their lifetime cap, warns the ones
		/// approaching it, unloads scenes idle past their timeout, and fills
		/// <see cref="ISceneServerRuntimeData.ScenePulseDataBuffer"/> with the population of every
		/// scene that stays.
		/// </summary>
		/// <remarks>
		/// Main thread only, and no database work of its own: the row deletes for the scenes it
		/// closes go out as one statement at the end.
		/// </remarks>
		private void SweepSceneInstances(ISceneInstanceMappingData mappingData, ISceneServerRuntimeData runtimeData)
		{
			// Collect scene pulse data on the main thread. Reuses runtime-data buffers to avoid
			// per-pulse GC allocations (P9 fix); they are only ever touched from here.
			runtimeData.ScenePulseDataBuffer.Clear();
			runtimeData.ScenesToUnloadBuffer.Clear();

			// Instances past their lifetime cap this pulse. See the use site below.
			List<long> expiredInstances = null;

			double now = MonotonicClock.NowSeconds;

			if (mappingData.WorldScenes != null)
			{
				foreach (var sceneGroup in mappingData.WorldScenes.Values)
				{
					runtimeData.SceneGroupValuesBuffer.Clear();
					foreach (var sceneGroupValue in sceneGroup.Values)
					{
						runtimeData.SceneGroupValuesBuffer.Add(sceneGroupValue);
					}

					for (int g = 0; g < runtimeData.SceneGroupValuesBuffer.Count; g++)
					{
						runtimeData.SceneDetailsValuesBuffer.Clear();
						foreach (var detailsValue in runtimeData.SceneGroupValuesBuffer[g].Values)
						{
							runtimeData.SceneDetailsValuesBuffer.Add(detailsValue);
						}

						for (int d = 0; d < runtimeData.SceneDetailsValuesBuffer.Count; d++)
						{
							ISceneInstanceDetails sceneDetails = runtimeData.SceneDetailsValuesBuffer[d];

							/* A lifetime cap, checked before anything else.
							 *
							 * The stale sweep below only ever removes an EMPTY instance, so an
							 * occupied one had no upper bound at all: a party that kept someone
							 * standing in a dungeon held its scene, its physics simulation and its
							 * row for as long as they cared to, and — now that a party may hold only
							 * one instance — locked itself out of every other dungeon while they
							 * did. This bounds the instance itself rather than its idleness. */
							if (IsInstanceExpired(sceneDetails, now))
							{
								/* Kept apart from the stale list rather than folded into it. The two
								 * are different events — an instance that ran out of time with people
								 * in it, and a scene that has been empty long enough to reclaim — and
								 * an operator reading the log needs to be able to tell which happened.
								 * Allocated only when something actually expires, which is rare. */
								(expiredInstances ??= new List<long>()).Add(sceneDetails.SceneID);
								continue;
							}

							WarnInstanceOfPendingExpiry(sceneDetails, now);

							if (sceneDetails.StalePulse)
							{
								int staleSceneTimeoutMinutes = ResolveStaleTimeoutMinutes(sceneDetails.SceneType);

								/* An instance everybody CHOSE to leave is finished, and the idle
								 * timeout has nothing left to protect: it exists so a dropped
								 * connection can reconnect into its run, and nobody here lost a
								 * connection. Reclaimed on this pulse rather than in two minutes,
								 * which is what frees the placement slot for the next party.
								 *
								 * Open world is excluded deliberately. A zone is shared, so the
								 * last person walking out says nothing about whether anyone else
								 * is about to walk in, and the short timeout is what absorbs a
								 * player crossing a boundary and stepping back. */
								if (sceneDetails.SceneType != SceneType.OpenWorld &&
									sceneDetails.VacatedDeliberately)
								{
									staleSceneTimeoutMinutes = 0;
								}

								if (!SceneInstanceLifetime.IsIdleExpired(now, sceneDetails.LastExitAt, staleSceneTimeoutMinutes * 60.0))
								{
									Log.Debug("SceneServerSystem", $"{sceneDetails.Name}:{sceneDetails.WorldServerID}{sceneDetails.Handle}:{sceneDetails.CharacterCount} Stale Pulse");
									runtimeData.ScenePulseDataBuffer.Add((sceneDetails.SceneID, sceneDetails.CharacterCount));
								}
								else
								{
									// Mark for unload on main thread
									runtimeData.ScenesToUnloadBuffer.Add(sceneDetails.SceneID);
								}
							}
							else
							{
								runtimeData.ScenePulseDataBuffer.Add((sceneDetails.SceneID, sceneDetails.CharacterCount));
							}
						}
					}
				}
			}

			if (runtimeData.ScenesToUnloadBuffer.Count < 1 && expiredInstances == null)
			{
				return;
			}

			/* Unload on the main thread. Everything goes through CloseInstance rather than
			 * UnloadScene: a stale scene is empty by definition, but an expired instance is not, and
			 * destroying a scene with people standing in it is what CloseInstance exists to
			 * prevent.
			 *
			 * The row deletes are collected and written as one statement rather than one queued
			 * write per scene. */
			var closedRows = new List<long>(runtimeData.ScenesToUnloadBuffer.Count + (expiredInstances?.Count ?? 0));
			for (int i = 0; i < runtimeData.ScenesToUnloadBuffer.Count; i++)
			{
				CloseInstance(runtimeData.ScenesToUnloadBuffer[i], "empty for longer than the idle timeout", closedRows);
			}

			if (expiredInstances != null)
			{
				for (int i = 0; i < expiredInstances.Count; i++)
				{
					CloseInstance(expiredInstances[i], "instance lifetime reached", closedRows);
				}
			}

			if (closedRows.Count > 0)
			{
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread. Keyed by the first
				 * row: nothing written about these rows afterwards needs ordering against a delete. */
				EnqueuePersistence(() => DeleteScenesAsync(closedRows), closedRows[0]);
			}
		}

		/// <summary>
		/// How long an empty scene of this type may sit before it is unloaded.
		/// </summary>
		/// <remarks>
		/// Instanced content is not open world and must not be measured as if it were. An
		/// open-world zone is shared and worth holding briefly against the next arrival; a dungeon
		/// instance belongs to one character or party, and once it empties the odds of that exact
		/// group returning fall away quickly.
		/// <para>
		/// The open-world default was an hour, chosen when a scene server hosted few scenes and
		/// respawning one was the expensive event. With placement spreading scenes across a cluster
		/// (<c>SceneServerPlacementPolicy</c>), an idle scene is no longer free — it occupies a slot
		/// in the placement budget that a populated scene could use, so a sparsely visited zone
		/// could hold capacity for an hour after its last visitor left. Five minutes still absorbs
		/// the common case (a player crossing a zone boundary and coming back) without holding a
		/// physics scene and a scene row for a group that has gone.
		/// </para>
		/// <para>
		/// The instance timeout is still generous enough to be a grace period rather than a
		/// reclaim: a party that wipes and runs back, or a player who relogs, keeps the instance
		/// and its progress. It only has to outlast a disconnect-and-return, not a coffee break.
		/// </para>
		/// <para>
		/// Both values come from configuration, and both fall back to a safe default rather than
		/// to zero — <c>TryGetInt</c> leaves its out parameter at 0 when the key is missing, and
		/// a zero timeout unloads every empty scene on the next pulse.
		/// </para>
		/// </remarks>
		/// <param name="sceneType">Type of the scene being considered for unload.</param>
		/// <returns>Timeout in minutes.</returns>
		private int ResolveStaleTimeoutMinutes(SceneType sceneType)
		{
			const int DefaultOpenWorldStaleMinutes = 5;
			const int DefaultInstanceStaleMinutes = 5;

			bool instanced = sceneType != SceneType.OpenWorld;

			string key = instanced ? "StaleInstanceSceneTimeout" : "StaleSceneTimeout";
			int fallback = instanced ? DefaultInstanceStaleMinutes : DefaultOpenWorldStaleMinutes;

			if (!Server.Configuration.TryGetInt(key, out int minutes) || minutes < 1)
			{
				if (!loggedMissingStaleTimeoutKeys.Contains(key))
				{
					loggedMissingStaleTimeoutKeys.Add(key);
					Log.Warning("SceneServerSystem",
						$"Configuration key '{key}' is missing or not a positive number. Using the default of {fallback} minutes.");
				}
				return fallback;
			}

			return minutes;
		}

		/// <summary>
		/// Config keys already reported as missing, so the warning is logged once rather than on
		/// every stale scene on every pulse.
		/// </summary>
		private readonly HashSet<string> loggedMissingStaleTimeoutKeys = new HashSet<string>(StringComparer.Ordinal);

		#region Instance Lifetime

		/// <summary>Default cap on how long one instance may exist, in minutes.</summary>
		/// <remarks>
		/// Generous enough that no ordinary dungeon run reaches it — this is a backstop against an
		/// instance that is never finished, not a completion timer. Operators override it with the
		/// <c>MaxInstanceLifetimeMinutes</c> configuration key.
		/// </remarks>
		private const int DefaultMaxInstanceLifetimeMinutes = 120;

		/// <summary>Remaining-time marks, in seconds, at which occupants are warned.</summary>
		/// <remarks>
		/// Announced on crossing a mark rather than at a fixed interval, so the pulse rate does not
		/// decide how often players are told. Mirrors the maintenance-shutdown countdown.
		/// </remarks>
		private static readonly int[] InstanceExpiryWarnSeconds = { 600, 300, 60 };

		/// <summary>Expiry marks already announced, keyed by scene row.</summary>
		private readonly Dictionary<long, HashSet<int>> announcedInstanceExpiry = new Dictionary<long, HashSet<int>>();

		/// <summary>
		/// How long an instance may exist before it is closed, whoever is still inside.
		/// </summary>
		/// <remarks>
		/// Falls back to a safe default rather than to zero — <c>TryGetInt</c> leaves its out
		/// parameter at 0 when the key is missing, and a zero cap would close every instance on the
		/// pulse after it loaded.
		/// </remarks>
		private int ResolveMaxInstanceLifetimeMinutes()
		{
			const string key = "MaxInstanceLifetimeMinutes";

			if (Server.Configuration == null ||
				!Server.Configuration.TryGetInt(key, out int minutes) ||
				minutes < 1)
			{
				if (!loggedMissingStaleTimeoutKeys.Contains(key))
				{
					loggedMissingStaleTimeoutKeys.Add(key);
					Log.Warning("SceneServerSystem",
						$"Configuration key '{key}' is missing or not a positive number. Using the default of {DefaultMaxInstanceLifetimeMinutes} minutes.");
				}
				return DefaultMaxInstanceLifetimeMinutes;
			}

			return minutes;
		}

		/// <summary>
		/// How long one particular instance may exist, honouring its difficulty's own limit.
		/// </summary>
		/// <remarks>
		/// A difficulty may shorten or lengthen the run it describes — a timed challenge is one of
		/// the few levers that changes how a dungeon plays without touching a single number in
		/// combat — and the figure it declares wins over the server-wide cap when it declares one.
		/// <para>
		/// A difficulty that declares nothing falls through to the configured cap, which is also
		/// what every open-world scene and every dungeon without a template gets. So the cap
		/// remains the backstop it was: whatever a dungeon asks for, an instance is still bounded.
		/// </para>
		/// </remarks>
		private int ResolveInstanceLifetimeMinutes(ISceneInstanceDetails details)
		{
			if (details != null && details.SceneType != SceneType.OpenWorld)
			{
				DungeonTemplate template = DungeonTemplate.GetBySceneName(details.Name);
				if (template != null)
				{
					DungeonDifficultyDefinition difficulty = template.GetDifficulty(details.Difficulty);
					if (difficulty != null && difficulty.LifetimeMinutes > 0)
					{
						return difficulty.LifetimeMinutes;
					}
				}
			}

			return ResolveMaxInstanceLifetimeMinutes();
		}

		/// <summary>
		/// The difficulty rules that apply inside one loaded scene, or null when none do.
		/// </summary>
		/// <remarks>
		/// Null for the open world, for a dungeon with no template, and for a dungeon whose
		/// template declares no difficulties — all three of which are runs with exactly one way to
		/// play them, where a ruleset would only be a set of multipliers of one.
		/// <para>
		/// An index the dungeon no longer offers also resolves to null rather than to a default
		/// ruleset. It means the difficulty list was edited while this instance was queued or
		/// running, and applying somebody else's rules to a run people are already inside is worse
		/// than applying none.
		/// </para>
		/// </remarks>
		private static DungeonDifficultyDefinition ResolveSceneDifficulty(SceneType sceneType, string sceneName, int difficulty)
		{
			if (sceneType == SceneType.OpenWorld)
			{
				return null;
			}

			DungeonTemplate template = DungeonTemplate.GetBySceneName(sceneName);
			if (template == null ||
				template.Difficulties == null ||
				template.Difficulties.Count < 1 ||
				!template.IsValidDifficulty(difficulty))
			{
				return null;
			}

			return template.GetDifficulty(difficulty);
		}

		/// <summary>
		/// Whether an instance has outlived the lifetime cap.
		/// </summary>
		/// <remarks>
		/// Open-world scenes are exempt. They are shared infrastructure with no owner and no end —
		/// closing one would evict everybody in a zone — and their idleness is already bounded by
		/// the stale sweep.
		/// </remarks>
		/// <param name="details">The instance.</param>
		/// <param name="now">The current <see cref="MonotonicClock"/> reading.</param>
		private bool IsInstanceExpired(ISceneInstanceDetails details, double now)
		{
			if (details == null || details.SceneType == SceneType.OpenWorld)
			{
				return false;
			}

			return SceneInstanceLifetime.IsExpired(now, details.CreatedAt, ResolveInstanceLifetimeMinutes(details) * 60.0);
		}

		/// <inheritdoc/>
		public bool TryGetInstanceRemainingSeconds(long sceneID, out double remainingSeconds)
		{
			remainingSeconds = 0.0;

			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData) ||
				!mappingData.SceneInstanceByID.TryGetValue(sceneID, out ISceneInstanceDetails details) ||
				details.SceneType == SceneType.OpenWorld)
			{
				return false;
			}

			double remaining = SceneInstanceLifetime.RemainingSeconds(
				MonotonicClock.NowSeconds, details.CreatedAt, ResolveInstanceLifetimeMinutes(details) * 60.0);
			if (double.IsNaN(remaining))
			{
				return false;
			}

			remainingSeconds = remaining;
			return true;
		}

		/// <summary>
		/// Tells an instance's occupants how long it has left, once per mark crossed.
		/// </summary>
		/// <param name="details">The instance.</param>
		/// <param name="now">The current <see cref="MonotonicClock"/> reading.</param>
		private void WarnInstanceOfPendingExpiry(ISceneInstanceDetails details, double now)
		{
			if (details == null ||
				details.SceneType == SceneType.OpenWorld ||
				details.CharacterCount < 1)
			{
				return;
			}

			double remaining = SceneInstanceLifetime.RemainingSeconds(
				now, details.CreatedAt, ResolveInstanceLifetimeMinutes(details) * 60.0);

			/* Nothing to say yet, which is where an instance spends nearly all of its life. Checked
			 * before the bookkeeping below so the common case is one subtraction and a comparison
			 * rather than a dictionary lookup per instance per pulse. */
			if (!(remaining > 0.0) || remaining > InstanceExpiryWarnSeconds[0])
			{
				return;
			}

			if (!announcedInstanceExpiry.TryGetValue(details.SceneID, out HashSet<int> announced))
			{
				announcedInstanceExpiry[details.SceneID] = announced = new HashSet<int>();
			}

			int announceSeconds = SceneInstanceLifetime.ResolveExpiryWarning(remaining, InstanceExpiryWarnSeconds, announced);
			if (announceSeconds > 0)
			{
				BroadcastToInstance(details,
					$"This dungeon closes in {DescribeDuration(announceSeconds)}.");
			}
		}

		/// <summary>
		/// Returns an instance's occupants to the open world and unloads it.
		/// </summary>
		/// <remarks>
		/// The only way an instance may be unloaded. <see cref="UnloadScene"/> destroys the scene
		/// outright, which was safe while the sole caller was the stale sweep — that only ever
		/// picks empty scenes — but is not once an instance can be closed with people standing in
		/// it. Evicting first sends each of them through the ordinary leave-instance path, so their
		/// state is saved, their session claim released and their client re-routed, rather than
		/// having the ground removed from under them.
		/// </remarks>
		/// <param name="sceneID">Scene row of the instance to close.</param>
		/// <param name="reason">Why it is closing, for diagnostics.</param>
		public void CloseInstance(long sceneID, string reason)
		{
			CloseInstance(sceneID, reason, null);
		}

		/// <summary>
		/// <see cref="CloseInstance(long, string)"/>, optionally leaving the row delete to the caller.
		/// </summary>
		/// <param name="sceneID">Scene row of the instance to close.</param>
		/// <param name="reason">Why it is closing, for diagnostics.</param>
		/// <param name="deferredRowDeletes">
		/// When not null, the scene row is added here for the caller to delete with the others it
		/// closes, instead of being deleted on its own. See <see cref="UnloadScene(long, List{long})"/>.
		/// </param>
		private void CloseInstance(long sceneID, string reason, List<long> deferredRowDeletes)
		{
			announcedInstanceExpiry.Remove(sceneID);

			if (Server.BehaviourRegistry.TryGet(out ICharacterSystem<NetworkConnection, Scene> characterSystem))
			{
				characterSystem.ReturnInstanceOccupantsToWorld(sceneID, reason);
			}

			UnloadScene(sceneID, deferredRowDeletes);
		}

		/// <summary>
		/// Sends a system-channel message to everyone standing in one instance.
		/// </summary>
		/// <remarks>
		/// Addressed by the instance's Unity scene, not by filtering every character the scene
		/// server knows. <c>SceneConnections</c> already holds the exact connection set per loaded
		/// scene — the primitive region chat uses — so this is one dictionary probe instead of a
		/// walk over every connection on the whole server, per instance, per pulse. Handing that set
		/// to the set overload also serialises the message once and reuses the ArraySegment, where
		/// the per-connection overload rebuilt the same bytes for every recipient.
		/// <para>
		/// <see cref="ISceneInstanceDetails.Handle"/> is this process's local scene handle; the
		/// SceneID the rest of the system addresses instances by is a database row and means nothing
		/// to the scene manager. Taking the details rather than the row id keeps that translation out
		/// of this method, which the caller already has in hand.
		/// </para>
		/// </remarks>
		private void BroadcastToInstance(ISceneInstanceDetails details, string text)
		{
			FishNet.Managing.NetworkManager networkManager = Server?.NetworkWrapper?.NetworkManager;
			if (details == null || networkManager == null || networkManager.SceneManager == null)
			{
				return;
			}

			Scene scene = SceneManager.GetScene(details.Handle.GetRawData());
			if (!scene.IsValid() ||
				!networkManager.SceneManager.SceneConnections.TryGetValue(scene, out HashSet<NetworkConnection> connections) ||
				connections.Count < 1)
			{
				return;
			}

			networkManager.ServerManager.Broadcast(connections, new ChatBroadcast()
			{
				Channel = ChatChannel.System,
				Text = text,
			}, true, FishNet.Transporting.Channel.Reliable);
		}

		#endregion

		/// <summary>
		/// Performs a bounded TTL sweep of expired pending scene load requests.
		/// Expired requests are failed in the database and removed from local tracking.
		/// </summary>
		private void SweepExpiredPendingScenes(ISceneInstanceMappingData mappingData)
		{
			if (mappingData == null || mappingData.PendingScenes == null)
			{
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
			{
				return;
			}

			// Monotonic: a duration measured on the wall clock fails every pending load at once
			// when the clock is stepped forward, and stops the sweep when it is stepped back.
			double now = MonotonicClock.NowSeconds;
			if (now < runtimeData.NextPendingSceneSweepAt)
			{
				return;
			}

			runtimeData.NextPendingSceneSweepAt = now + pendingSceneSweepIntervalSeconds;
			double staleBefore = now - pendingSceneTimeoutSeconds;

			runtimeData.ExpiredSceneIdsBuffer.Clear();
			int removed = 0;
			// IMPORTANT: Do not remove from PendingScenes during enumeration.
			// IDs are collected first, then removed in the loop below.
			foreach (var kvp in mappingData.PendingScenes)
			{
				if (removed >= pendingSceneSweepMaxRemovals)
				{
					break;
				}

				if (kvp.Value.EnqueuedAt <= staleBefore)
				{
					runtimeData.ExpiredSceneIdsBuffer.Add(kvp.Key);
					removed++;
				}
			}

			if (runtimeData.ExpiredSceneIdsBuffer.Count < 1)
			{
				return;
			}

			for (int i = 0; i < runtimeData.ExpiredSceneIdsBuffer.Count; ++i)
			{
				long sceneId = runtimeData.ExpiredSceneIdsBuffer[i];
				mappingData.PendingScenes.Remove(sceneId);

				Log.Warning("SceneServerSystem", $"Pending scene request timed out and was failed: SceneID={sceneId}");
			}

			/* One statement for the whole sweep rather than a queued write per row. Copied: the
			 * buffer is reused by the next sweep, which may run before this write does.
			 *
			 * EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
			 * saturated pool must not be unbounded work on the frame thread. Keyed by the first
			 * row. A row failed here is never made ready afterwards — SceneManager_OnLoadEnd refuses
			 * a load whose request is gone — so there is no later write to these rows it could
			 * overtake. */
			var failed = new List<long>(runtimeData.ExpiredSceneIdsBuffer);
			EnqueuePersistence(() => UpdateSceneStatusesAsync(failed, SceneStatus.Failed), failed[0]);
		}

		/// <summary>
		/// Asynchronously sends heartbeat pulses to the database and processes pending scene requests.
		/// Scene pulse data and dequeued scene requests are processed on the main thread via TryEnqueueMainThread.
		/// </summary>
		/// <param name="serverID">Scene server identifier.</param>
		/// <param name="characterCount">Current connected character count.</param>
		/// <param name="load">The smoothed share of the tick budget the main thread uses (<see cref="SceneServerLoadMeter.Load"/>).</param>
		/// <param name="loadBraked">Whether the overload brake is engaged (<see cref="SceneServerLoadBrake.Engaged"/>).</param>
		/// <param name="scenePulseData">Collected pulse payload for tracked scenes.</param>
		/// <param name="hostedWorldServerIDs">World servers this scene server currently hosts scenes for.</param>
		/// <returns>Asynchronous pulse processing task.</returns>
		private async Task PeriodicPulseAsync(long serverID, int characterCount, float load, bool loadBraked,
			List<(long SceneID, int CharacterCount)> pulseSnapshot,
			int maxScenesPerPulse,
			List<long> hostedWorldServerIDs)
		{
			try
			{
				if (Server?.Database?.ServiceRegistry == null)
				{
					return;
				}

				if (!Server.Database.ServiceRegistry.TryGet<ISceneServerService>(out var sceneServerService) ||
					!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					return;
				}

				/* Send the server heartbeat, and read this server's control state back from the
				 * same statement. The pulse no longer writes `locked` from memory: the row is
				 * the authority for it, so that write was erasing whatever an operator set.
				 * The overload brake's closed admission goes with the count (see SceneServerAdmissionColumn). */
				DatabaseResult<ServerControlState> pulseResult = await SceneServerAdmissionColumn.PulseAsync(sceneServerService, serverID, characterCount, loadBraked);
				if (!pulseResult.IsSuccess)
				{
					await Log.Warning("SceneServerSystem", $"PulseAsync DB error (ServerID={serverID}): {pulseResult.ErrorCode} - {pulseResult.ErrorMessage}");
				}
				else
				{
					PublishControlState(pulseResult.Data);
				}

				// Send scene heartbeat pulses (batched) — snapshot already in DB-ready format
				if (pulseSnapshot.Count > 0)
				{
					DatabaseResult<int> batchResult = await sceneService.PulseBatchAsync(pulseSnapshot);
					if (!batchResult.IsSuccess)
					{
						await Log.Warning("SceneServerSystem", $"PulseBatchAsync DB error ({pulseSnapshot.Count} scenes): {batchResult.ErrorCode} - {batchResult.ErrorMessage}");
					}
				}

				// What the worlds this server hosts scenes for have been told to do.
				await FetchWorldControlStatesAsync(hostedWorldServerIDs);

				/* A locked scene server takes no new scene-load requests.
				 *
				 * Locking is a drain: the world server stops routing players here, so a scene
				 * loaded now would be stranded — nobody would be sent to it and it would sit
				 * until the stale sweep removed it. Leaving the row in the queue lets a scene
				 * server that is still accepting work take it instead. */
				if (IsLockedNow())
				{
					return;
				}

				/* Placement. maxScenesPerPulse bounds the DB flood; the policy bounds how much of
				 * that this server should actually take given what it is already hosting.
				 *
				 * DequeueAsync is FOR UPDATE SKIP LOCKED take-the-oldest, so without this every
				 * server races equally and whichever pulses first claims everything in its window —
				 * load plays no part. Tapering the budget by local load is what makes an idle peer
				 * win those races instead. A full server returns 0 and leaves the row queued for
				 * one with room. The measured load is the third pressure: a braked process claims nothing. */
				int dequeueBudget = SceneServerPlacementPolicy.ResolveDequeueBudget(
					pulseSnapshot.Count, characterCount, load, loadBraked, maxScenesPerPulse);

				/* The fixed capacities: the scene is unknown until the row is taken, so claim only while each still has room
				 * for the largest scene there is. See SceneCapacityLedger. */
				SceneCapacityLedger capacity = SceneCapacityLedger.Process;
				if (dequeueBudget > 0 && !HasCapacityForAnotherScene(capacity))
				{
					dequeueBudget = 0;
				}
				// A process set to take no scenes (a second process whose port is not reachable from outside yet) leaves them
				// all to the others.
				if (!claimsScenes)
				{
					dequeueBudget = 0;
				}

				// What the other servers carry, so a fresh scene is left for one with clearly less to do.
				IReadOnlyList<(long ServerID, int Scenes, int Characters)> peers = null;
				if (dequeueBudget > 0)
				{
					DatabaseResult<IReadOnlyList<(long ServerID, int Scenes, int Characters)>> peerResult =
						await sceneServerService.FetchPeerLoadsAsync(serverID, PulseRate * PeerPulsesMissed);
					if (peerResult.IsSuccess)
					{
						peers = peerResult.Data;
					}
					else
					{
						await Log.Warning("SceneServerSystem", $"FetchPeerLoadsAsync DB error (ServerID={serverID}): {peerResult.ErrorCode} - {peerResult.ErrorMessage}");
					}
				}

				for (int s = 0; s < dequeueBudget; s++)
				{
					double minimumAgeSeconds = SceneServerPlacementPolicy.ShouldLeaveForPeer(pulseSnapshot.Count + s, characterCount, peers)
						? PulseRate * PeerPulsesLeft
						: 0.0;

					/* Claimed in this server's name, so a retry after a lost reply returns the row the
					 * first attempt took instead of taking a second, and a restart of this server
					 * (DeleteBySceneServerAsync) cleans up any load it had claimed but not finished.
					 * See ISceneService.DequeueAsync. */
					DatabaseResult<(SceneData Scene, double AgeSeconds)> dequeueResult = await sceneService.DequeueAsync(serverID, minimumAgeSeconds);
					if (!dequeueResult.IsSuccess)
					{
						// NotFound is an empty queue, the ordinary end of this loop. Anything else is a fault.
						if (dequeueResult.ErrorCode != DatabaseErrorCodes.NotFound)
						{
							await Log.Warning("SceneServerSystem", $"DequeueAsync DB error (ServerID={serverID}): {dequeueResult.ErrorCode} - {dequeueResult.ErrorMessage}");
						}
						break;
					}

					SceneData pending = dequeueResult.Data.Scene;

					// Recorded the moment the row is ours, so the next room check below already counts it.
					if (!capacity.Admit(pending.ID, pending.SceneName, (SceneType)pending.SceneType, MonotonicClock.NowSeconds))
					{
						await Log.Warning("SceneServerSystem", $"Claimed scene {pending.SceneName} (SceneID={pending.ID}) is over a fixed capacity; it loads, but its spawners may be refused slots. {capacity.Describe()}");
					}

					/* Where the row's creation falls on this process's monotonic clock, fixed the
					 * moment the database's answer arrives. The age was measured by the database
					 * against the clock that stamped the row, so this is the only place the row's
					 * creation time enters this process, and no host clock is involved in it. See
					 * ISceneInstanceDetails.CreatedAt. */
					double rowCreatedAt = SceneInstanceLifetime.CreatedAt(MonotonicClock.NowSeconds, dequeueResult.Data.AgeSeconds);
					if (!TryEnqueueMainThread(() =>
					{
						Log.Debug("SceneServerSystem", $"Scene Server System: Dequeued Pending Scene Load request World:{pending.WorldServerID} Scene:{pending.SceneName}");
						ProcessSceneLoadRequest(pending, rowCreatedAt);
					}))
					{
						/* The dequeue already moved the row to Loading under this server, so a request
						 * dropped here is one nobody will load — the player waits on it until the world
						 * server's stale sweep gives up. Failed now, the same as any other load this
						 * server cannot carry out, so they are routed on straight away — and no more are
						 * taken this pulse, since the next would meet the same full queue. */
						await Log.Warning("SceneServerSystem", $"Dequeued scene load could not be scheduled; failing it (SceneID={pending.ID}, Scene={pending.SceneName}).");
						EnqueuePersistence(() => UpdateSceneStatusAsync(pending.ID, SceneStatus.Failed), pending.ID);
						capacity.Release(pending.ID);
						break;
					}

					if (s + 1 < dequeueBudget && !HasCapacityForAnotherScene(capacity))
					{
						break;
					}
				}
			}
			catch (Exception ex)
			{
				await Log.Error("SceneServerSystem", $"Error during periodic pulse: {ex}");
			}
			finally
			{
				if (Server != null &&
					Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
				{
					runtimeData.EndPulse();
				}
			}
		}

		/// <summary>
		/// Whether <paramref name="capacity"/> still has room for the largest scene; logs the shortfall once each time it
		/// changes, and that room has come back.
		/// </summary>
		private bool HasCapacityForAnotherScene(SceneCapacityLedger capacity)
		{
			bool room = capacity.HasRoomForAnyScene(out string shortfall);
			if (!string.Equals(shortfall, lastCapacityShortfall, StringComparison.Ordinal))
			{
				lastCapacityShortfall = shortfall;
				_ = room
					? Log.Info("SceneServerSystem", $"Scene capacity has room again; claiming scenes. {capacity.Describe()}")
					: Log.Warning("SceneServerSystem", $"Claiming no more scenes: not enough {shortfall} left for the largest scene. {capacity.Describe()}");
			}
			return room;
		}

		/// <summary>
		/// Once a minute, when it changed: the players this server hosts against its cap, and its scenes. The number a bot run
		/// reads to see where a server stands against <see cref="SceneServerPlacementPolicy.HardCapCharacters"/>.
		/// </summary>
		private void LogPlayersIfChanged(int characters, int scenes)
		{
			double now = MonotonicClock.NowSeconds;
			if (now - lastPlayersLineAt < 60.0 || (characters == lastPlayersLogged && scenes == lastScenesLogged))
			{
				return;
			}
			lastPlayersLineAt = now;
			lastPlayersLogged = characters;
			lastScenesLogged = scenes;
			_ = Log.Info("SceneServerSystem", $"Players: {characters} of {SceneServerPlacementPolicy.HardCapCharacters} (lingering bodies included), {scenes} scene(s) hosted.");
		}

		/// <summary>Whether a scene row id is pending or hosted on this server (the capacity backstop's question).</summary>
		private bool IsSceneStillHere(long sceneId)
		{
			ISceneInstanceMappingData mapping = capacityMapping;
			return mapping != null && (mapping.PendingScenes.ContainsKey(sceneId) || mapping.SceneInstanceByID.ContainsKey(sceneId));
		}

		/// <summary>
		/// Processes a single scene load request from the database, pre-caching and loading the scene.
		/// </summary>
		/// <param name="sceneData">Scene row to load.</param>
		/// <param name="rowCreatedAt">When the row was created, on <see cref="MonotonicClock"/>.</param>
		private void ProcessSceneLoadRequest(SceneData sceneData, double rowCreatedAt)
		{
			if (WorldSceneDetailsCache == null ||
				!WorldSceneDetailsCache.Scenes.Contains(sceneData.SceneName))
			{
				Log.Warning("SceneServerSystem", $"Scene is missing from the cache. Unable to load scene: SceneID={sceneData.ID} Scene={sceneData.SceneName}");
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread. */
				EnqueuePersistence(() => UpdateSceneStatusAsync(sceneData.ID, SceneStatus.Failed), sceneData.ID);

				/* Kick any connected characters assigned to this scene so they don't get stuck.
				 * Characters arriving after this point are handled by CharacterSystem.Loading,
				 * which disconnects when TryGetSceneInstanceDetails returns false.
				 *
				 * Collected before disconnecting rather than disconnected in place. Today
				 * Disconnect(false) is deferred, so mutating the map it is being read from does
				 * not happen synchronously — but that is a property of FishNet's scheduling, not
				 * of this loop, and if it ever stops holding the enumeration throws part-way and
				 * every character after the first is left stuck in a scene that will never
				 * exist. The snapshot costs one small list per failed scene load. */
				if (Server.DataContainerRegistry.TryGet<ICharacterMappingData<NetworkConnection>>(out var charMappingData))
				{
					List<NetworkConnection> stranded = null;
					foreach (var kvp in charMappingData.ConnectionCharacters)
					{
						IPlayerCharacter resident = kvp.Value;
						if (resident == null)
						{
							continue;
						}

						/* A scene server hosts scenes for every world server — DequeueAsync hands
						 * out whichever pending row is oldest, whatever world it belongs to — so
						 * scene name alone does not identify who this failure concerns. Matching
						 * on the name by itself kicked residents of another world's scene that
						 * merely happens to share it. */
						if (resident.WorldServerID != sceneData.WorldServerID)
						{
							continue;
						}

						// An instanced character lives in InstanceSceneName; matching only
						// SceneName left it behind in a scene that failed to load. See
						// CurrentSceneName.
						string residentScene = resident.CurrentSceneName();

						if (string.Equals(residentScene, sceneData.SceneName, StringComparison.Ordinal))
						{
							Log.Warning("SceneServerSystem", $"Kicking character '{resident.CharacterName}' — scene '{sceneData.SceneName}' failed to load.");
							(stranded ??= new List<NetworkConnection>()).Add(kvp.Key);
						}
					}

					if (stranded != null)
					{
						for (int i = 0; i < stranded.Count; ++i)
						{
							stranded[i]?.Disconnect(false);
						}
					}
				}
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData))
			{
				return;
			}

			// Guard against duplicate load requests for the same scene ID.
			// TryAdd is atomic — prevents a race if two queued callbacks both try
			// to load the same scene before the first insert is visible.
			if (!mappingData.PendingScenes.TryAdd(sceneData.ID, new PendingSceneInfo(sceneData, MonotonicClock.NowSeconds, rowCreatedAt)))
			{
				Log.Warning("SceneServerSystem", $"Duplicate scene load request ignored: SceneID={sceneData.ID} Scene={sceneData.SceneName}");
				return;
			}

			// Pre-cache the scene on the server
			SceneLookupData lookupData = new SceneLookupData(sceneData.SceneName);
			SceneLoadData sld = new SceneLoadData(lookupData)
			{
				ReplaceScenes = ReplaceOption.None,
				Options = new LoadOptions
				{
					AllowStacking = true,
					AutomaticallyUnload = false,
					LocalPhysics = LocalPhysicsMode.Physics3D,
				},
				Params = new LoadParams()
				{
					ServerParams = new object[]
					{
						sceneData.ID,
					},
				},
			};
			Server.NetworkWrapper.NetworkManager.SceneManager.LoadConnectionScenes(sld);
		}

		/// <summary>
		/// Handles scene load completion events, updating mappings and database state.
		/// </summary>
		/// <param name="args">Scene load end event arguments.</param>
		private void SceneManager_OnLoadEnd(SceneLoadEndEventArgs args)
		{
			const int UNKNOWN_WORLD_ID = -1;

			// If ServerParams are missing or there are no elements we should ignore processing this scene load.
			if (args.QueueData.SceneLoadData.Params.ServerParams == null)
			{
				Log.Warning("SceneServerSystem", "Failed to process scene. Invalid Server Parameters.");
				return;
			}

			if (args.QueueData.SceneLoadData.Params.ServerParams.Length < 1)
			{
				return;
			}

			// A copy the connected harness opened itself: it wires it (AdoptHarnessCopy); no row, no routing.
			if (ReferenceEquals(args.QueueData.SceneLoadData.Params.ServerParams[0], HarnessSceneCopy))
			{
				return;
			}

			if (!(args.QueueData.SceneLoadData.Params.ServerParams[0] is long sceneDataKey))
			{
				Log.Warning("SceneServerSystem", $"ServerParams[0] is not a long (actual type: {args.QueueData.SceneLoadData.Params.ServerParams[0]?.GetType()}).");
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData) ||
				!mappingData.PendingScenes.TryGetValue(sceneDataKey, out PendingSceneInfo pendingInfo))
			{
				/* The request this load belongs to is gone, so nothing will ever adopt the scene.
				 *
				 * The ordinary way to get here is SweepExpiredPendingScenes: a load that takes
				 * longer than pendingSceneTimeoutSeconds has its request removed and its row failed,
				 * and then finishes anyway. The resulting Unity scene was simply abandoned — never
				 * given a physics ticker, never entered in the instance registry, therefore never
				 * pulsed, never seen as stale and never unloaded. It stayed fully loaded and
				 * simulated for the life of the process, and a scene server that is slow enough to
				 * trip the timeout once is slow enough to do it repeatedly.
				 *
				 * Unload it here instead. Handles already present in the registry are skipped: those
				 * belong to instances that are in service, and unloading one would evict its
				 * occupants. */
				Log.Warning("SceneServerSystem",
					$"Scene load completed for SceneID={sceneDataKey} but its pending request is gone (most likely timed out); unloading the orphaned scene.");
				UnloadOrphanedScenes(mappingData, args.LoadedScenes);
				return;
			}
			if (!Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
			{
				Log.Warning("SceneServerSystem", "Runtime data missing while processing scene load end.");
				mappingData.PendingScenes.Remove(sceneDataKey);
				UnloadOrphanedScenes(mappingData, args.LoadedScenes);
				return;
			}

			SceneData sceneData = pendingInfo.SceneData;
			mappingData.PendingScenes.Remove(sceneData.ID);

			if (sceneData.WorldServerID == UNKNOWN_WORLD_ID)
			{
				Log.Warning("SceneServerSystem", "Failed to get World Server ID.");
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread. */
				EnqueuePersistence(() => UpdateSceneStatusAsync(sceneData.ID, SceneStatus.Failed), sceneData.ID);
				// The row is refused, but the scene may well have loaded. See UnloadOrphanedScenes.
				UnloadOrphanedScenes(mappingData, args.LoadedScenes);
				return;
			}

			SceneType sceneType = (SceneType)sceneData.SceneType;
			if (sceneType == SceneType.Unknown)
			{
				Log.Warning("SceneServerSystem", "Unknown scene type.");
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread. */
				EnqueuePersistence(() => UpdateSceneStatusAsync(sceneData.ID, SceneStatus.Failed), sceneData.ID);
				UnloadOrphanedScenes(mappingData, args.LoadedScenes);
				return;
			}

			// If the load was unsuccessful, args.LoadedScenes will be empty.
			if (args.LoadedScenes == null || args.LoadedScenes.Length < 1)
			{
				Log.Debug("SceneServerSystem", $"Failed to load Database Scene[{sceneData.ID}].");
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread. */
				EnqueuePersistence(() => UpdateSceneStatusAsync(sceneData.ID, SceneStatus.Failed), sceneData.ID);
			}
			else
			{
				Scene scene = args.LoadedScenes[0];

				// Process the scene by adding it to the world dictionary mappings.
				ProcessScene(scene, sceneType, sceneData.WorldServerID, sceneData.ID, pendingInfo.RowCreatedAt, sceneData.CharacterID, sceneData.PartyID, sceneData.Difficulty, sceneData.IsPrivate);

				// Capture Scene.name on the main thread. TryEnqueueAsyncWork runs its lambda
				// on an AsyncWorkerData thread-pool worker, and Unity's Scene.name getter is
				// a main-thread-only native call — closing over `scene` and reading .name
				// inside the lambda throws there and aborts the scene-ready handling.
				// Scene.handle is a plain struct field and is safe either way; it is
				// captured alongside for symmetry.
				string sceneName = scene.name;
				// Recorded on the row for diagnostics; the row's own id is the instance identity.
				SceneHandle sceneHandle = scene.handle;

				long readySceneId = sceneData.ID;

				/* Live-vs-baked waypoint check, deferred one main-thread turn so it runs after
				 * every scene NetworkObject's OnStartServer regardless of where FishNet raises
				 * OnLoadEnd relative to scene-object setup. Refusal to enqueue just skips the
				 * audit; it is a diagnostic, not a gate. */
				WorldSceneDetailsCache auditCache = WorldSceneDetailsCache;
				TryEnqueueMainThread(() => WaypointSceneAudit.Audit(sceneName, sceneHandle, auditCache));

				Log.Debug("SceneServerSystem", $"Saved {sceneType} scene {sceneName}:{sceneHandle} (SceneID={readySceneId}) to the database.");
				/* Keyed by the scene row, not by this server.
				 *
				 * The ordering key names the entity the work is about, and this write is about one
				 * scene. Keying it by the scene server id put every scene-ready write into a single
				 * ordering lane shared with the heartbeat pulse, so a slow pulse delayed every scene
				 * coming into service behind it — and nothing about two different scenes becoming
				 * ready needs to be ordered at all. Per-scene ordering is what matters here: it is
				 * what keeps a ready write from overtaking a status write for the same row. */
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread.
				 *
				 * Not yet: nobody is sent to the scene before its row is ready, so the row waits until what the
				 * first player would otherwise stop the server for is done. See OpenLoadedScenes. */
				openingScenes.Enqueue(new OpeningScene(scene, sceneName, () =>
					EnqueuePersistence(() => SetSceneReadyAsync(readySceneId, runtimeData.ID, sceneData.WorldServerID, sceneName, sceneHandle), readySceneId)));
			}
		}

		/// <summary>
		/// Unloads scenes that finished loading but have no scene row left to belong to.
		/// </summary>
		/// <remarks>
		/// Reached whenever <see cref="SceneManager_OnLoadEnd"/> refuses a completed load: the
		/// pending request timed out and was swept, or the row turned out to be unusable. Nothing
		/// downstream knows about such a scene — it is not in the instance registry, so it is never
		/// pulsed, never detected as stale and never unloaded — so leaving it in place leaks a
		/// fully simulated scene, plus everything in it, for the life of the process. A scene
		/// server slow enough to trip the pending-scene timeout once will trip it again.
		/// <para>
		/// Handles already registered in <see cref="ISceneInstanceMappingData.SceneInstanceByHandle"/>
		/// are skipped. Those describe instances that are in service, and unloading one would
		/// destroy the scene its occupants are standing in.
		/// </para>
		/// </remarks>
		/// <param name="mappingData">Instance registry, or <c>null</c> when it could not be resolved.</param>
		/// <param name="loadedScenes">Scenes reported by the load that is being abandoned.</param>
		private void UnloadOrphanedScenes(ISceneInstanceMappingData mappingData, Scene[] loadedScenes)
		{
			if (loadedScenes == null || loadedScenes.Length < 1)
			{
				return;
			}

			List<SceneLookupData> lookups = null;
			for (int i = 0; i < loadedScenes.Length; ++i)
			{
				Scene scene = loadedScenes[i];
				if (!scene.IsValid())
				{
					continue;
				}

				if (mappingData?.SceneInstanceByHandle != null &&
					mappingData.SceneInstanceByHandle.ContainsKey(scene.handle))
				{
					// In service. Not ours to remove.
					continue;
				}

				(lookups ??= new List<SceneLookupData>(loadedScenes.Length)).Add(new SceneLookupData { Handle = scene.handle.GetRawData() });
			}

			if (lookups == null)
			{
				return;
			}

			Log.Warning("SceneServerSystem", $"Unloading {lookups.Count} orphaned scene(s) left behind by an abandoned load.");

			Server?.NetworkWrapper?.NetworkManager?.SceneManager?.UnloadConnectionScenes(new SceneUnloadData()
			{
				SceneLookupDatas = lookups.ToArray(),
			});
		}

		/// <summary>
		/// Asynchronously updates a scene's status in the database.
		/// </summary>
		/// <param name="sceneId">Database scene identifier.</param>
		/// <param name="status">Status value to apply.</param>
		/// <returns>Asynchronous update task.</returns>
		private async Task UpdateSceneStatusAsync(long sceneId, SceneStatus status)
		{
			try
			{
				if (Server?.Database?.ServiceRegistry == null)
				{
					return;
				}
				if (!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					return;
				}
				// Cast from FishMMO.Shared.SceneStatus to FishMMO.Database.Data.Enums.SceneStatus (same int values)
				DatabaseResult result = await sceneService.UpdateStatusAsync(sceneId, (FishMMO.Database.Data.Enums.SceneStatus)(int)status);
				if (!result.IsSuccess)
				{
					await Log.Warning("SceneServerSystem", $"UpdateSceneStatusAsync DB error (SceneID={sceneId}): {result.ErrorCode} - {result.ErrorMessage}");
				}
			}
			catch (Exception ex)
			{
				await Log.Error("SceneServerSystem", $"Error updating scene status (SceneID={sceneId}): {ex}");
			}
		}

		/// <summary>
		/// Asynchronously sets a scene to ready status in the database.
		/// </summary>
		/// <remarks>
		/// The scene row is named explicitly by <paramref name="sceneId"/> — the row this server
		/// dequeued and just finished loading. It used to be identified by (world, scene name)
		/// and the oldest loading row won, which silently mismatched rows to instances whenever
		/// two loads of the same scene overlapped: an instanced row carries the character it was
		/// created for, so the player was handed somebody else's dungeon.
		/// <para>
		/// A failure here leaves the row in Loading, where the world server's stale-scene sweep
		/// eventually reaps it and any character pointed at it is routed back to the open world,
		/// rather than waiting on an instance that will never become ready.
		/// </para>
		/// </remarks>
		/// <param name="sceneId">Database ID of the scene row being made ready.</param>
		/// <param name="sceneServerId">Owning scene server identifier.</param>
		/// <param name="worldServerId">Owning world server identifier.</param>
		/// <param name="sceneName">Scene name to mark ready.</param>
		/// <param name="sceneHandle">This process's scene-manager handle, recorded for diagnostics only.</param>
		/// <returns>Asynchronous update task.</returns>
		private async Task SetSceneReadyAsync(long sceneId, long sceneServerId, long worldServerId, string sceneName, SceneHandle sceneHandle)
		{
			try
			{
				if (Server?.Database?.ServiceRegistry == null)
				{
					return;
				}
				if (!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					return;
				}
				DatabaseResult result = await sceneService.SetReadyAsync(sceneId, sceneServerId, worldServerId, sceneName, unchecked((long)sceneHandle.GetRawData()));
				if (!result.IsSuccess)
				{
					await Log.Warning("SceneServerSystem", $"SetSceneReadyAsync DB error (SceneID={sceneId}, SceneServerID={sceneServerId}, Scene={sceneName}:{sceneHandle}): {result.ErrorCode} - {result.ErrorMessage}");
				}
			}
			catch (Exception ex)
			{
				await Log.Error("SceneServerSystem", $"Error setting scene ready (SceneID={sceneId}, SceneServerID={sceneServerId}, Scene={sceneName}:{sceneHandle}): {ex}");
			}
		}

		/// <summary>Main-thread time a frame may spend on a scene that is loaded but not open yet, ms.</summary>
		private const double SceneOpeningMilliseconds = 3.0;

		/// <summary>A loaded scene nobody may enter yet, and what opens it.</summary>
		private readonly struct OpeningScene
		{
			public readonly Scene Scene;
			public readonly string Name;
			public readonly Action Open;
			public readonly double LoadedAt;

			public OpeningScene(Scene scene, string name, Action open)
			{
				Scene = scene;
				Name = name;
				Open = open;
				LoadedAt = MonotonicClock.NowSeconds;
			}
		}

		private readonly Queue<OpeningScene> openingScenes = new Queue<OpeningScene>();

		/// <summary>
		/// Each frame: goes on getting the oldest loaded scene ready (its collision, which every character in it moves against),
		/// and opens it once that is done. Built when the first character needed it, a large scene's collision took up to 400 ms
		/// in one frame, and every player in every other scene of this process waited.
		/// </summary>
		private void OpenLoadedScenes()
		{
			if (openingScenes.Count == 0)
			{
				return;
			}
			OpeningScene opening = openingScenes.Peek();
			if (!opening.Scene.IsValid() || !opening.Scene.isLoaded)
			{
				// Unloaded before it opened: there is nothing to send anyone to.
				openingScenes.Dequeue();
				Log.Warning("SceneServerSystem", $"Scene {opening.Name} was unloaded before it opened.");
				return;
			}
			if (Navigation.SceneNavMeshes.IsPending(opening.Name))
			{
				return;
			}
			FishNet.Managing.Timing.TickPhaseClock.Stamp started = FishNet.Managing.Timing.TickPhaseClock.Now();
			bool ready;
			try
			{
				ready = !FishMMO.Collision.MotorCollisionWorlds.Enabled ||
					FishMMO.Collision.MotorCollisionWorlds.Prepare(opening.Scene, SceneOpeningMilliseconds);
			}
			catch (Exception ex)
			{
				// Opened all the same: the first character to need it builds it, as it would have without this.
				Log.Error("SceneServerSystem", $"Could not prepare the collision of scene {opening.Name}: {ex}");
				ready = true;
			}
			FishNet.Managing.Timing.TickPhaseClock.AddSpot(FishNet.Managing.Timing.TickPhaseClock.Spot.SceneOpening, started);
			if (ready)
			{
				openingScenes.Dequeue();
				_ = Log.Info("SceneServerSystem", $"Scene {opening.Name} is open, {MonotonicClock.NowSeconds - opening.LoadedAt:0.0} s after it was loaded.");
				opening.Open();
			}
		}

		/// <summary>Marks a scene load the connected harness asked for itself (its ServerParams[0]); the load handler leaves it alone.</summary>
		public static readonly object HarnessSceneCopy = new object();

		/// <summary>
		/// False when SceneServer.cfg says SceneClaims=false: this process takes no queued world scenes, so no player is ever
		/// sent to it; a load test's own copies still run here.
		/// </summary>
		private bool claimsScenes = true;

		/// <summary>Scene copies the connected harness opened, so their unload is expected rather than warned about.</summary>
		private readonly HashSet<SceneHandle> harnessCopies = new HashSet<SceneHandle>(FishMMO.Core.KeyComparers.For<SceneHandle>());

		/// <summary>
		/// Wires a stacked copy of a scene that the connected harness opened (/admin simulate ... copies:N) the way an instance
		/// is wired for its simulation: a physics ticker. Nothing else: no row, no routing, no capacity claim, so no real
		/// player is ever sent to it and the empty-instance sweep never closes it under a run.
		/// </summary>
		/// <param name="scene">The loaded copy.</param>
		/// <param name="open">Called once players may enter it, as an instance's row is made ready (see <see cref="OpenLoadedScenes"/>).</param>
		public void AdoptHarnessCopy(Scene scene, Action open)
		{
			if (!scene.IsValid() || !harnessCopies.Add(scene.handle))
			{
				return;
			}
			openingScenes.Enqueue(new OpeningScene(scene, scene.name, open));
			GameObject gob = new GameObject("PhysicsTicker");
			gob.hideFlags = HideFlags.DontSave;
			UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gob, scene);
			PhysicsTicker physicsTicker = gob.AddComponent<PhysicsTicker>();
			physicsTicker.InitializeOnce(scene.GetPhysicsScene(), Server.NetworkWrapper.NetworkManager.TimeManager);
		}

		/// <summary>
		/// Adds a loaded scene to the world scene mappings and sets up physics ticking.
		/// </summary>
		/// <param name="scene">The loaded Unity scene.</param>
		/// <param name="sceneType">Type of the scene.</param>
		/// <param name="worldServerID">World server ID.</param>
		private void ProcessScene(Scene scene, SceneType sceneType, long worldServerID, long sceneID, double rowCreatedAt, long ownerCharacterID, long partyID, int difficulty, bool isPrivate)
		{
			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData))
			{
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
			{
				return;
			}

			// The loaded scene's handle is what slot parking knows an instance's set-aside live NPCs by.
			SceneCapacityLedger.Process.Bind(sceneID, scene.handle);

			// Configure the mapping for this specific world scene
			if (!mappingData.WorldScenes.TryGetValue(worldServerID, out Dictionary<string, Dictionary<long, ISceneInstanceDetails>> scenes))
			{
				mappingData.WorldScenes.Add(worldServerID, scenes = new Dictionary<string, Dictionary<long, ISceneInstanceDetails>>());
			}
			if (!scenes.TryGetValue(scene.name, out Dictionary<long, ISceneInstanceDetails> instances))
			{
				scenes.Add(scene.name, instances = new Dictionary<long, ISceneInstanceDetails>());
			}
			if (!instances.TryGetValue(sceneID, out ISceneInstanceDetails existing))
			{
				// Ensure the scene has a physics ticker
				GameObject gob = new GameObject("PhysicsTicker");
				gob.hideFlags = HideFlags.DontSave;
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gob, scene);
				PhysicsTicker physicsTicker = gob.AddComponent<PhysicsTicker>();
				physicsTicker.InitializeOnce(scene.GetPhysicsScene(), Server.NetworkWrapper.NetworkManager.TimeManager);

				// Cache the newly loaded scene
				var details = new SceneInstanceDetails()
				{
					WorldServerID = worldServerID,
					SceneServerID = runtimeData.ID,
					SceneID = sceneID,
					Name = scene.name,
					SceneType = sceneType,
					Handle = scene.handle,
					CharacterCount = 0,
					LastExitAt = MonotonicClock.NowSeconds,
					// The row's creation time, not now: the lifetime cap has to count the queue and
					// the load as part of this instance's life. See ISceneInstanceDetails.CreatedAt.
					CreatedAt = rowCreatedAt,
					// Whose instance this is. See ISceneInstanceDetails.OwnerCharacterID.
					OwnerCharacterID = ownerCharacterID,

					/* The owning party, the difficulty, and whether it is listed, carried from
					 * the row that asked for this scene.
					 *
					 * Read here rather than looked up later because this is the only moment they
					 * are available for free: the scene server dequeued the row to load the scene
					 * and is holding it. Every consumer afterwards — the instance panel, the kick
					 * authority, the difficulty rules applied to what spawns inside — is on the
					 * main thread and cannot go back to the database for them. */
					PartyID = partyID,
					Difficulty = difficulty,
					IsPrivate = isPrivate,
				};
				instances.Add(sceneID, details);

				Log.Debug("SceneServerSystem", $"New scene instance added for {worldServerID}:{scene.name} SceneID={sceneID} (local handle {scene.handle})");

				mappingData.SceneNameByHandle[scene.handle] = scene.name;
				// Unity scene handles may be reused after unload.
				// Always remove mappings in SceneManager_OnUnloadEnd to keep these maps correct.
				mappingData.SceneInstanceByHandle[scene.handle] = details;
				mappingData.SceneInstanceByID[sceneID] = details;

				/* Publish this scene's difficulty rules for the things that will spawn inside it.
				 *
				 * An NPC waking up in a dungeon knows only the Unity scene it is in — not which
				 * row asked for it, not which party owns it, and not what difficulty they chose —
				 * and it cannot ask the server systems, which live in an assembly it does not
				 * reference. This is the one place that knows all of it, at the one moment before
				 * anything has spawned. Withdrawn again in SceneManager_OnUnloadEnd; a handle
				 * outliving its scene would eventually be read as another scene's rules.
				 *
				 * Registering null is a removal, so an open-world scene, or a dungeon with no
				 * template, actively clears anything left at a reused handle. */
				DungeonDifficultyRegistry.Register(scene.handle, ResolveSceneDifficulty(sceneType, scene.name, difficulty));

				// A dungeon's run begins with its scene; anything left at a reused handle goes first.
				DungeonRunRegistry.End(scene.handle);
				if (sceneType == SceneType.Group)
				{
					DungeonRunRegistry.Begin(scene.handle);
				}
			}
			else
			{
				/* Two loads landed on one scene row. The row can only describe one of them, and
				 * the first is the one already wired up — physics ticker, instance registry,
				 * handle maps — so this second Unity scene is unreachable: nothing can route a
				 * character to it and nothing will ever mark it stale, because stale-pulse
				 * detection walks the instance registry it was never added to. Ignoring it
				 * leaked a fully simulated scene for the life of the process. Unload it.
				 *
				 * Deliberately not routed through UnloadScene: that resolves the row ID to the
				 * registered instance and would unload the scene that is actually in service,
				 * and it deletes the database row as well. Only this orphan goes. */
				Log.Error("SceneServerSystem", $"Duplicate scene load detected: {worldServerID}:{scene.name} SceneID={sceneID} (local handle {scene.handle}). Unloading the duplicate.");

				if (existing.Handle != scene.handle && scene.IsValid())
				{
					Server.NetworkWrapper.NetworkManager.SceneManager.UnloadConnectionScenes(new SceneUnloadData()
					{
						SceneLookupDatas = new SceneLookupData[]
						{
							new SceneLookupData { Handle = scene.handle.GetRawData() },
						},
					});
				}
			}
		}

		/// <summary>
		/// Handles scene unload completion events, removing scene mappings and cleaning up.
		/// Uses the flat SceneInstanceByHandle map for O(1) lookup per unloaded scene,
		/// then removes from both the flat map and the nested WorldScenes hierarchy.
		/// </summary>
		/// <param name="args">Scene unload end event arguments.</param>
		public void SceneManager_OnUnloadEnd(SceneUnloadEndEventArgs args)
		{
			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData) ||
				mappingData.WorldScenes == null)
			{
				Log.Warning("SceneServerSystem", "No World Scenes found.");
				return;
			}

			if (args.UnloadedScenesV2.Count < 1)
			{
				Log.Warning("SceneServerSystem", "UnloadedScenesV2 failed to unload any scenes.");
				return;
			}

			for (int i = 0; i < args.UnloadedScenesV2.Count; ++i)
			{
				SceneHandle handle = SceneHandle.FromRawData(args.UnloadedScenesV2[i].Handle);

				/* Withdraw this scene's difficulty rules unconditionally, before anything else.
				 *
				 * Outside the instance-details branch on purpose: a scene that was never tracked
				 * as an instance can still have been registered, and — much more to the point —
				 * Unity reuses scene handles once a scene has gone. An entry that outlived its
				 * scene is not merely stale, it is another dungeon's rules waiting to be applied
				 * to whatever loads at that handle next. */
				DungeonDifficultyRegistry.Unregister(handle);
				DungeonRunRegistry.End(handle);

				// O(1) lookup via flat map — no nested iteration required
				if (mappingData.SceneInstanceByHandle.TryGetValue(handle, out ISceneInstanceDetails details))
				{
					SceneCapacityLedger.Process.Release(details.SceneID);

					// Remove from nested WorldScenes hierarchy
					if (mappingData.WorldScenes.TryGetValue(details.WorldServerID, out var sceneGroup) &&
						sceneGroup.TryGetValue(details.Name, out var instances))
					{
						instances.Remove(details.SceneID);

						// Clean up empty containers to prevent memory leak from scene churn
						if (instances.Count == 0)
						{
							sceneGroup.Remove(details.Name);
						}
						if (sceneGroup.Count == 0)
						{
							mappingData.WorldScenes.Remove(details.WorldServerID);
						}
					}

					// Remove from flat maps.
					// Unity scene handles may be reused after unload — removal here
					// ensures stale handles never resolve to freed instance details.
					mappingData.SceneInstanceByHandle.Remove(handle);
					mappingData.SceneNameByHandle.Remove(handle);
					mappingData.SceneInstanceByID.Remove(details.SceneID);

					// The expiry countdown's bookkeeping goes with the instance. CloseInstance
					// clears it on the path it owns; this covers every other way a scene can leave,
					// so the map cannot accumulate an entry per instance the process ever warned.
					announcedInstanceExpiry.Remove(details.SceneID);

					Log.Debug("SceneServerSystem", $"Unloaded scene SceneID={details.SceneID} (local handle {handle})");
				}
				else if (!harnessCopies.Remove(handle))
				{
					Log.Warning("SceneServerSystem", $"Unloaded scene handle {handle} not found in SceneInstanceByHandle.");
				}
			}
		}

		/// <summary>
		/// Attempts to get scene instance details for a given world server, scene name, and handle.
		/// Uses the flat SceneInstanceByHandle map for O(1) lookup, then validates the world server
		/// and scene name match as a correctness check.
		/// </summary>
		/// <param name="worldServerID">World server ID.</param>
		/// <param name="sceneName">Scene name.</param>
		/// <param name="sceneHandle">Scene handle.</param>
		/// <param name="instanceDetails">Output instance details.</param>
		/// <returns>True if found, false otherwise.</returns>
		public bool TryGetSceneInstanceDetails(long worldServerID, string sceneName, long sceneID, out ISceneInstanceDetails instanceDetails)
		{
			instanceDetails = default;

			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData))
			{
				return false;
			}

			// O(1) flat lookup by scene row ID, which is unique across every scene server.
			if (mappingData.SceneInstanceByID.TryGetValue(sceneID, out instanceDetails))
			{
				// Validate the caller's world/scene expectations match
				if (instanceDetails.WorldServerID == worldServerID &&
					string.Equals(instanceDetails.Name, sceneName, StringComparison.Ordinal))
				{
					return true;
				}

				Log.Warning("SceneServerSystem", $"SceneID {sceneID} found but mismatched: expected {worldServerID}:{sceneName}, got {instanceDetails.WorldServerID}:{instanceDetails.Name}");
				instanceDetails = default;
			}

			return false;
		}

		/// <summary>
		/// Attempts to load a scene for a connection if it is valid and loaded.
		/// </summary>
		/// <param name="connection">Network connection.</param>
		/// <param name="instance">Scene instance details.</param>
		/// <returns>True if scene was loaded for the connection, false otherwise.</returns>
		public bool TryLoadSceneForConnection(NetworkConnection connection, ISceneInstanceDetails instance)
		{
			Scene scene = SceneManager.GetScene(instance.Handle.GetRawData());
			if (scene != null && scene.IsValid() && scene.isLoaded)
			{
				SceneLookupData lookupData = new SceneLookupData { Handle = instance.Handle.GetRawData() };
				SceneLoadData sld = new SceneLoadData(lookupData)
				{
					ReplaceScenes = ReplaceOption.None,
					Options = new LoadOptions
					{
						AutomaticallyUnload = false,
					},
					PreferredActiveScene = new PreferredScene(lookupData),
				};
				Server.NetworkWrapper.NetworkManager.SceneManager.LoadConnectionScenes(connection, sld);
				return true;
			}
			else
			{
				Log.Debug("SceneServerSystem", $"Scene: {instance.Name}|{instance.Handle} not found in SceneManager.");
			}
			return false;
		}

		/// <summary>
		/// Unloads a scene for a connection by scene name.
		/// </summary>
		/// <param name="connection">Network connection.</param>
		/// <param name="sceneName">Name of the scene to unload.</param>
		public void UnloadSceneForConnection(NetworkConnection connection, string sceneName)
		{
			SceneUnloadData sud = new SceneUnloadData()
			{
				SceneLookupDatas = new SceneLookupData[]
				{
					new SceneLookupData(sceneName),
				},
				Options = new UnloadOptions()
				{
					Mode = UnloadOptions.ServerUnloadMode.KeepUnused
				}
			};
			Server.NetworkWrapper.NetworkManager.SceneManager.UnloadConnectionScenes(connection, sud);
		}

		/// <summary>
		/// Unloads a scene by handle and removes its details from the database and server.
		/// </summary>
		/// <param name="sceneID">Scene row to unload.</param>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void UnloadScene(long sceneID)
		{
			UnloadScene(sceneID, null);
		}

		/// <summary>
		/// <see cref="UnloadScene(long)"/>, optionally leaving the row delete to the caller.
		/// </summary>
		/// <param name="sceneID">Scene row to unload.</param>
		/// <param name="deferredRowDeletes">
		/// When not null, the row is added here instead of being deleted on its own, and the caller
		/// deletes everything it collected in one statement. The pulse's sweep does this for every
		/// scene it closes.
		/// </param>
		private void UnloadScene(long sceneID, List<long> deferredRowDeletes)
		{
			if (!Server.DataContainerRegistry.TryGet<ISceneInstanceMappingData>(out var mappingData))
			{
				Log.Warning("SceneServerSystem", "Failed to get ISceneInstanceMappingData during Scene Unload.");
				return;
			}

			/* The scene manager only understands this process's own handle, so the row ID the
			 * caller names has to be translated here. Nothing outside this class holds a local
			 * handle any more, which is the point: it is not an identity anywhere else. */
			if (!mappingData.SceneInstanceByID.TryGetValue(sceneID, out ISceneInstanceDetails details))
			{
				Log.Warning("SceneServerSystem", $"Unload requested for SceneID={sceneID}, which this server does not host.");
				return;
			}

			// Remove the scene details from the database immediately upon an Unload request
			// to prevent new clients from connecting to it.
			if (deferredRowDeletes != null)
			{
				deferredRowDeletes.Add(sceneID);
			}
			else
			{
				/* EnqueuePersistence, not a main-thread fire-and-forget fallback: relief for a
				 * saturated pool must not be unbounded work on the frame thread. */
				EnqueuePersistence(() => DeleteSceneAsync(sceneID), sceneID);
			}

			SceneUnloadData sud = new SceneUnloadData()
			{
				SceneLookupDatas = new SceneLookupData[]
				{
					new SceneLookupData { Handle = details.Handle.GetRawData() },
				},
			};
			Server.NetworkWrapper.NetworkManager.SceneManager.UnloadConnectionScenes(sud);
		}

		/// <summary>
		/// Asynchronously deletes a specific scene by server ID and handle from the database.
		/// </summary>
		/// <param name="sceneServerId">Owning scene server identifier.</param>
		/// <param name="sceneHandle">Scene handle to delete.</param>
		/// <returns>Asynchronous delete task.</returns>
		private async Task DeleteSceneAsync(long sceneID)
		{
			try
			{
				if (Server?.Database?.ServiceRegistry == null)
				{
					return;
				}
				if (!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					return;
				}
				DatabaseResult result = await sceneService.DeleteAsync(sceneID);
				if (!result.IsSuccess)
				{
					await Log.Warning("SceneServerSystem", $"DeleteSceneAsync DB error (SceneID={sceneID}): {result.ErrorCode} - {result.ErrorMessage}");
				}
			}
			catch (Exception ex)
			{
				await Log.Error("SceneServerSystem", $"Error deleting scene (SceneID={sceneID}): {ex}");
			}
		}

		/// <summary>
		/// Deletes several scene rows in one statement. See <see cref="SweepSceneInstances"/>.
		/// </summary>
		/// <param name="sceneIDs">Scene rows to delete.</param>
		private async Task DeleteScenesAsync(List<long> sceneIDs)
		{
			try
			{
				if (Server?.Database?.ServiceRegistry == null ||
					!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					return;
				}
				DatabaseResult<int> result = await sceneService.DeleteManyAsync(sceneIDs);
				if (!result.IsSuccess)
				{
					await Log.Warning("SceneServerSystem", $"DeleteScenesAsync DB error ({sceneIDs.Count} scene(s), first SceneID={sceneIDs[0]}): {result.ErrorCode} - {result.ErrorMessage}");
				}
			}
			catch (Exception ex)
			{
				await Log.Error("SceneServerSystem", $"Error deleting {sceneIDs.Count} scene(s): {ex}");
			}
		}

		/// <summary>
		/// Sets the status of several scene rows in one statement. See
		/// <see cref="SweepExpiredPendingScenes"/>.
		/// </summary>
		/// <param name="sceneIDs">Scene rows to update.</param>
		/// <param name="status">Status value to apply.</param>
		private async Task UpdateSceneStatusesAsync(List<long> sceneIDs, SceneStatus status)
		{
			try
			{
				if (Server?.Database?.ServiceRegistry == null ||
					!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
				{
					return;
				}
				// Cast from FishMMO.Shared.SceneStatus to FishMMO.Database.Data.Enums.SceneStatus (same int values)
				DatabaseResult<int> result = await sceneService.UpdateStatusManyAsync(sceneIDs, (FishMMO.Database.Data.Enums.SceneStatus)(int)status);
				if (!result.IsSuccess)
				{
					await Log.Warning("SceneServerSystem", $"UpdateSceneStatusesAsync DB error ({sceneIDs.Count} scene(s), first SceneID={sceneIDs[0]}): {result.ErrorCode} - {result.ErrorMessage}");
				}
			}
			catch (Exception ex)
			{
				await Log.Error("SceneServerSystem", $"Error updating {sceneIDs.Count} scene status(es): {ex}");
			}
		}
	}
}