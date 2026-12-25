using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Scenes;
using Nucleus.Systems;
using Nucleus.Transports;
using System;
using System.Threading.Tasks;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer.LoadHarness
{
	/// <summary>
	/// One simulated client of the connected load test: Nucleus's client half and nothing of the game. It joins over
	/// <see cref="HarnessTransport"/>, says it holds whatever scene it is sent to, receives and acknowledges the state the
	/// server sends it like any client, and sends the input its character is given each tick.
	/// </summary>
	/// <remarks>
	/// Stepped on a worker thread (<see cref="HarnessClients"/>) and never on the main one, so it touches nothing of Unity: the
	/// characters it receives are Nucleus systems without a GameObject. <see cref="Input"/> is the one thing both threads
	/// use, under <see cref="inputGate"/>.
	/// </remarks>
	public sealed class HarnessClient : INetworkLoopStepCallback, INetworkSystemSpawnHandler, ISceneLoader
	{
		private readonly CoreManager coreManager;
		private readonly HarnessLoop loop = new HarnessLoop();
		private readonly HarnessTransport transport;
		private readonly object inputGate = new object();
		private CharacterReplicateData input;
		private CharacterReplicateDataComponent inputMembers;
		private NetworkSystem inputSystem;

		/// <summary>
		/// Whether a client keeps the ticks a player's client needs to replay after a correction. These predict nothing, so off
		/// they only do less; on they are as dear as the engine makes any client. Their threads share the server's processor, so
		/// what they cost shows in what a run measures. The LinkedClientHistory switch.
		/// </summary>
		public static bool KeepsPredictionHistory = true;

		/// <summary>The history a member keeps anyway.</summary>
		private const int SpectatorHistoryTicks = 2;

		/// <summary>The client's number, which its link carries.</summary>
		public int Number { get; }

		/// <summary>Ticks on which this client sent an input. Read by the main thread for the report.</summary>
		public long InputTicks;

		public HarnessClient(HarnessHub hub, int number, uint tickRate, byte serverSendInterval, byte clientSendInterval, byte redundancy)
		{
			Number = number;
			coreManager = new CoreManager(tickRate, loop);
			if (!KeepsPredictionHistory)
			{
				// Read as members are made, so before any system comes.
				coreManager.SystemManager.PredictionHistoryTicks = SpectatorHistoryTicks;
			}
			NetworkSendSchedule.EnableDefaultGrouping(coreManager, asServer: false);
			NetworkSendSchedule.Apply(coreManager, serverSendInterval, clientSendInterval, asServer: false);
			NetworkSendSchedule.ApplyClientRedundancy(coreManager, redundancy);
			GamePacketTransform.TryInstall(coreManager.TransportManager, isServer: false, out _);
			coreManager.SystemManager.SetSpawnHandler(this);
			coreManager.SceneManager.SetSceneLoader(this);
			coreManager.NetworkLoopManager.RegisterNetworkLoopStepCallbacks(this);
			transport = (HarnessTransport)coreManager.TransportManager.AddTransportAsync<HarnessTransport>().GetAwaiter().GetResult();
			transport.Hub = hub;
			transport.Link = new HarnessLink { Number = number };
			transport.ConnectAsync(NetworkRole.Client).GetAwaiter().GetResult();
		}

		/// <summary>The input of the coming tick, from the main thread. A cast asked for and not sent yet is kept.</summary>
		public void SetInput(in CharacterReplicateData next)
		{
			lock (inputGate)
			{
				long unsentCast = input.QueuedAbilityID;
				input = next;
				if (input.QueuedAbilityID == 0)
				{
					input.QueuedAbilityID = unsentCast;
				}
			}
		}

		/// <summary>Runs one tick's worth of this client.</summary>
		public void Step(float milliseconds) => loop.Run(milliseconds);

		public void Disconnect() => transport.DisconnectAsync(NetworkRole.Client).GetAwaiter().GetResult();

		/// <inheritdoc/>
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

		/// <inheritdoc/>
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta)
		{
			if (inputMembers == null || !inputSystem.IsStarted || !inputSystem.IsController(ControllerType.Client))
			{
				return;
			}
			CharacterReplicateData next;
			lock (inputGate)
			{
				next = input;
				input.QueuedAbilityID = 0;
			}
			inputMembers.Write(next);
			InputTicks++;
		}

		/// <inheritdoc/>
		public void OnDynamicSystemSpawned(NetworkSystem networkSystem, ushort prefabBundleId, uint prefabLocalId, uint groupId, uint sceneHandle)
		{
			if (networkSystem.IsController(ControllerType.Client) && networkSystem.TryGetComponent(out CharacterReplicateDataComponent members))
			{
				inputSystem = networkSystem;
				inputMembers = members;
			}
		}

		/// <inheritdoc/>
		/// <remarks>Never built here: the server sends these clients no scene-placed object (<see cref="HarnessClients"/>).</remarks>
		public bool TryRemovePendingSceneObject(in SceneObjectKey sceneObjectKey, out NetworkSystem networkSystem)
		{
			networkSystem = null;
			return false;
		}

		/// <inheritdoc/>
		public void OnSystemDespawned(NetworkSystem networkSystem, bool isObjectKept)
		{
			if (networkSystem == inputSystem)
			{
				inputSystem = null;
				inputMembers = null;
			}
		}

		/// <inheritdoc/>
		public void OnSystemSceneChanged(NetworkSystem networkSystem, uint sceneHandle) { }
		/// <inheritdoc/>
		public void OnSystemParentChanged(NetworkSystem networkSystem, NetworkSystem parentNetworkSystem) { }
		/// <inheritdoc/>
		public void OnKeptObjectReleased(uint systemId) { }
		/// <inheritdoc/>
		public void OnPredictedDespawnPendingChanged(NetworkSystem networkSystem, bool isPredictedDespawnPending) { }

		/// <inheritdoc/>
		public uint MaximumConcurrentScenes => SceneManager.UnsetMaximumConcurrentScenes;
		/// <inheritdoc/>
		public Task<bool> TryLoadSceneAsync(uint sceneHandle, ushort sceneId) => Task.FromResult(true);
		/// <inheritdoc/>
		public Task<bool> TryUnloadSceneAsync(uint sceneHandle) => Task.FromResult(true);

		/// <summary>Drives the client's network loop by hand.</summary>
		private sealed class HarnessLoop : INetworkLoopStepProvider
		{
			private readonly NetworkLoopStepDriver driver = new NetworkLoopStepDriver();
			public bool IsStarted { get; private set; }
			public bool IsTickFrame => driver.IsTickFrame;
			public void Initialize(NetworkLoopManager networkLoopManager) => driver.Initialize(networkLoopManager, 1000f / networkLoopManager.TickRate);
			public void OnTickRateChanged(NetworkLoopManager networkLoopManager) => Initialize(networkLoopManager);
			public void Start() => IsStarted = true;
			public void Stop() => IsStarted = false;
			public void Return() { }

			public void Run(float milliseconds)
			{
				if (IsStarted)
				{
					driver.AdvanceEarly(milliseconds, true);
					driver.AdvanceLate(milliseconds, true);
				}
			}
		}
	}
}
