using System;
using System.Collections.Generic;
using FishMMO.Core;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Transports;
using Unity.Profiling;

namespace FishMMO.Shared
{
	/// <summary>
	/// Runs a <see cref="FishMMO.Core.World"/> on the network tick: the adapter between Nucleus and the
	/// engine-free simulation. One per <see cref="CoreManager"/> and side (server, client), made on first use
	/// and stopped with that side's connection.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Its systems come from every installed <see cref="GameModule"/>'s side; the host names none.
	/// One registration on the network loop's tick step (<see cref="NetworkLoopSteps.EarlyFixedUpdate"/>) ticks every
	/// Core system, in phase order, instead of each object subscribing for itself. Simulation
	/// time is the tick times the tick length, so it is a pure function of the shared clock.
	/// </para>
	/// <para>
	/// A system that throws is logged and the rest of the tick skipped; the exception does not escape into
	/// the loop's step, so the step's later callbacks still run.
	/// </para>
	/// </remarks>
	public sealed class CoreWorldHost : INetworkLoopStepCallback
	{
		private static readonly Dictionary<(CoreManager, SimulationSide), CoreWorldHost> hosts = new Dictionary<(CoreManager, SimulationSide), CoreWorldHost>();

		private static ModuleCatalog catalog;

		private readonly CoreManager coreManager;
		private NetworkLoopManager networkLoopManager;
		private bool running;
		private LiveWorld listing;

		private CoreWorldHost(CoreManager coreManager, SimulationSide side)
		{
			this.coreManager = coreManager;
			Side = side;
			World = new World();
			Timings = new SystemTimings { Inner = new MarkerProfiler() };
			Scheduler = new SystemScheduler(World) { Profiler = Timings };
			World.Resource<Signals>().HandlerFailed = (signal, ex) =>
				FishMMO.Logging.Log.Error("CoreWorldHost", $"A {signal.Name} listener threw; the other listeners still ran: {ex}");
			// Core systems split their loops across the job workers on either side; with none (the browser) every range
			// runs inline on the main thread, as before.
			World.Jobs = UnityJobRunner.Instance;
			Install = Catalog.Install(World, Scheduler, side);
			for (int i = 0; i < Install.Problems.Count; i++)
			{
				FishMMO.Logging.Log.Warning("CoreWorldHost", Install.Problems[i]);
			}
			// Burst versions of the installed systems' loops, where this engine has one; each declines where Burst cannot
			// run (the browser), and the system runs its managed loop.
			CoreNativeKernels.Attach(Scheduler);
		}

		/// <summary>
		/// Every module declared on a loaded assembly (<see cref="GameModuleAttribute"/>), checked and in
		/// dependency order. Read once per process: modules come with assemblies, which do not change while it runs.
		/// </summary>
		public static ModuleCatalog Catalog
		{
			get
			{
				if (catalog == null)
				{
					var problems = new List<string>();
					List<GameModule> found = ModuleCatalog.Discover(AppDomain.CurrentDomain.GetAssemblies(), problems);
					catalog = ModuleCatalog.Resolve(found, problems);
				}
				return catalog;
			}
		}

		/// <summary>The side this world simulates: <see cref="SimulationSide.Server"/> or <see cref="SimulationSide.Client"/>.</summary>
		public SimulationSide Side { get; }

		/// <summary>Which modules this world installed, and why any stayed out.</summary>
		public ModuleInstall Install { get; }

		/// <summary>How long each system took.</summary>
		public SystemTimings Timings { get; }

		/// <summary>The simulation.</summary>
		public World World { get; }

		/// <summary>The systems that tick it.</summary>
		public SystemScheduler Scheduler { get; }

		/// <summary>Simulation time of the latest tick, in seconds: the tick times the tick length.</summary>
		public double Now => networkLoopManager != null ? CurrentTick() * networkLoopManager.TickDelta() : 0d;

		/// <summary>Ticks run since the host started.</summary>
		public long TicksRun { get; private set; }

		/// <summary>
		/// The host for <paramref name="coreManager"/>'s server, started now if it is not yet running.
		/// False when that server is not running.
		/// </summary>
		public static bool TryGetOrStart(CoreManager coreManager, out CoreWorldHost host) =>
			TryGetOrStart(coreManager, SimulationSide.Server, out host);

		/// <summary>
		/// The host for <paramref name="coreManager"/>'s <paramref name="side"/>, started now if it is not yet
		/// running. False when that side is not running.
		/// </summary>
		public static bool TryGetOrStart(CoreManager coreManager, SimulationSide side, out CoreWorldHost host)
		{
			// One game world however many CoreManagers its scenes are split over.
			coreManager = NetworkLanes.Primary(coreManager);
			if (TryGet(coreManager, side, out host))
			{
				return true;
			}
			host = null;
			if (coreManager == null || !IsSideStarted(coreManager, side))
			{
				return false;
			}
			host = new CoreWorldHost(coreManager, side);
			host.Start();
			return true;
		}

		/// <summary>The running server host for <paramref name="coreManager"/>, if there is one.</summary>
		public static bool TryGet(CoreManager coreManager, out CoreWorldHost host) =>
			TryGet(coreManager, SimulationSide.Server, out host);

		/// <summary>The running host for <paramref name="coreManager"/>'s <paramref name="side"/>, if there is one.</summary>
		public static bool TryGet(CoreManager coreManager, SimulationSide side, out CoreWorldHost host)
		{
			host = null;
			return coreManager != null && hosts.TryGetValue((NetworkLanes.Primary(coreManager), side), out host) && host.running;
		}

		private static bool IsSideStarted(CoreManager coreManager, SimulationSide side) =>
			side == SimulationSide.Server ? coreManager.TransportManager.IsServerStarted :
			side == SimulationSide.Client && coreManager.TransportManager.IsClientStarted;

		/// <summary>
		/// The tick this side's world runs on: the server's tick, which a client estimates from the state it receives, or the
		/// client's own tick until it has an estimate.
		/// </summary>
		private uint CurrentTick()
		{
			if (Side == SimulationSide.Client && coreManager.TryGetServerTick(out uint serverTick))
			{
				return serverTick;
			}
			return networkLoopManager.Tick;
		}

		private void Start()
		{
			hosts[(coreManager, Side)] = this;
			networkLoopManager = coreManager.NetworkLoopManager;
			NetworkLanes.Register(networkLoopManager, this);
			if (Side == SimulationSide.Server)
			{
				coreManager.TransportManager.ConnectionLocalStateChanged += OnServerConnectionState;
			}
			else
			{
				coreManager.TransportManager.ConnectionLocalStateChanged += OnClientConnectionState;
			}
			listing = LiveWorlds.Register($"{(Side == SimulationSide.Server ? "Server" : "Client")}", World, Scheduler, Timings);
			running = true;
		}

		/// <summary>Stops ticking and forgets the world. Done for you when the server stops.</summary>
		public void Stop()
		{
			if (!running)
			{
				return;
			}
			running = false;
			if (listing != null)
			{
				LiveWorlds.Unregister(listing);
				listing = null;
			}
			if (networkLoopManager != null)
			{
				NetworkLanes.Unregister(networkLoopManager, this);
			}
			coreManager.TransportManager.ConnectionLocalStateChanged -= OnServerConnectionState;
			coreManager.TransportManager.ConnectionLocalStateChanged -= OnClientConnectionState;
			if (hosts.TryGetValue((coreManager, Side), out CoreWorldHost current) && current == this)
			{
				hosts.Remove((coreManager, Side));
			}
		}

		private void OnClientConnectionState(ConnectionStateChange change)
		{
			if (change.NetworkRole != NetworkRole.Client) return;
			if (change.Connection.LocalState == LocalConnectionState.Disconnected)
			{
				Stop();
			}
		}

		private void OnServerConnectionState(ConnectionStateChange change)
		{
			if (change.NetworkRole != NetworkRole.Server) return;
			if (change.Connection.LocalState == LocalConnectionState.Disconnected && !coreManager.TransportManager.IsServerStarted)
			{
				Stop();
			}
		}

		/// <summary>
		/// Runs the systems of <paramref name="stage"/> (<see cref="CoreStages"/>) now, at the caller's point in the tick.
		/// False when none ran or one threw (logged; the exception does not escape into the caller's tick).
		/// </summary>
		public bool RunStage(int stage)
		{
			if (!running || networkLoopManager == null)
			{
				return false;
			}
			uint tick = CurrentTick();
			double delta = networkLoopManager.TickDelta();
			try
			{
				return Scheduler.RunStage(stage, new TickContext(tick, tick * delta, (float)delta, Side == SimulationSide.Server)) > 0;
			}
			catch (Exception ex)
			{
				FishMMO.Logging.Log.Error("CoreWorldHost", $"A Core system of stage {stage} threw on tick {tick}: {ex}");
				return false;
			}
		}

		/// <inheritdoc />
		public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

		/// <inheritdoc />
		public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => OnTick();

		private void OnTick()
		{
			uint tick = CurrentTick();
			double delta = networkLoopManager.TickDelta();
			try
			{
				Scheduler.Tick(new TickContext(tick, tick * delta, (float)delta, Side == SimulationSide.Server));
				TicksRun++;
			}
			catch (Exception ex)
			{
				FishMMO.Logging.Log.Error("CoreWorldHost", $"A Core system threw on tick {tick}; the rest of the tick was skipped: {ex}");
			}
		}

		/// <summary>Shows each Core system in the Unity profiler as <c>Core.&lt;system&gt;</c>.</summary>
		private sealed class MarkerProfiler : ISystemProfiler
		{
			private readonly Dictionary<GameSystem, ProfilerMarker> markers = new Dictionary<GameSystem, ProfilerMarker>();

			public void Begin(GameSystem system)
			{
				if (!markers.TryGetValue(system, out ProfilerMarker marker))
				{
					marker = new ProfilerMarker("Core." + system.Name);
					markers[system] = marker;
				}
				marker.Begin();
			}

			public void End(GameSystem system)
			{
				if (markers.TryGetValue(system, out ProfilerMarker marker))
				{
					marker.End();
				}
			}
		}
	}
}
