using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using Nucleus.Managers.NetworkLoop;
using UnityEngine.Scripting;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The overload brake's readings: once a pulse, the main thread's share of the tick budget and whether the ticks are
	/// falling behind are measured, and the brake moved on. See <see cref="SceneServerLoadMeter"/> and
	/// <see cref="SceneServerLoadBrake"/>.
	/// </summary>
	public partial class SceneServerSystem
	{
		/// <summary>The measured load; main thread only.</summary>
		private readonly SceneServerLoadMeter loadMeter = new SceneServerLoadMeter();

		/// <summary>The overload brake; main thread only. Its state is handed to the async pulse by value.</summary>
		private readonly SceneServerLoadBrake loadBrake = new SceneServerLoadBrake();

		/// <summary>The tick phase totals, the tick and the time at the last reading; no reading yet while the time is NaN.</summary>
		private TickPhaseClock.Snapshot loadPhases;
		private uint loadTick;
		private double loadReadAt = double.NaN;

		/// <summary>The measured load, for the staff tools: smoothed share of the tick budget, and whether the ticks are behind.</summary>
		public SceneServerLoadMeter Load => loadMeter;

		/// <summary>Whether the overload brake is engaged: no scenes claimed, no room reported for new players.</summary>
		public bool LoadBraked => loadBrake.Engaged;

		/// <summary>Starts the readings over (server start).</summary>
		private void ResetLoadBrake()
		{
			loadMeter.Reset();
			loadBrake.Reset();
			loadPhases = default;
			loadTick = 0;
			loadReadAt = double.NaN;
			SetBusy(false);
			ServerJobWorkers.SetQuiet(false);
		}

		/// <summary>Whether a server with little to do runs one job worker (<see cref="ServerJobWorkers.SetQuiet"/>). The QuietWorkers switch.</summary>
		private bool quietWorkers = true;

		/// <summary>Scene loads under way.</summary>
		private int scenesLoading;

		/// <summary>Whether a busy server slows what can wait (<see cref="SetBusy"/>). The BusyPace switch.</summary>
		private bool paceFollowsLoad = true;

		/// <summary>The garbage collector's share of a frame when the server is not busy, in nanoseconds: the engine's own; 0 before the first change.</summary>
		private ulong usualCollectorSlice;

		/// <summary>The same while it is busy. Collections take longer and overlap more allocations; the frames keep their time.</summary>
		private const ulong BusyCollectorSlice = 1_000_000;

		/// <summary>
		/// Sets the pace of what can wait: who sees whom (<see cref="ObserverStreamingPolicy.IsBusy"/>) and the incremental
		/// garbage collector's share of each frame.
		/// </summary>
		private void SetBusy(bool busy)
		{
			if (ObserverStreamingPolicy.IsBusy == busy)
			{
				return;
			}
			ObserverStreamingPolicy.IsBusy = busy;
			// Set again, as it follows the ranking's interval.
			InterestBroadphase.Pace = InterestBroadphase.Pace;
			if (GarbageCollector.isIncremental)
			{
				if (usualCollectorSlice == 0)
				{
					usualCollectorSlice = GarbageCollector.incrementalTimeSliceNanoseconds;
				}
				GarbageCollector.incrementalTimeSliceNanoseconds = busy ? BusyCollectorSlice : usualCollectorSlice;
			}
			_ = Log.Info("SceneServerSystem", busy
				? $"Busy: the main thread uses {loadMeter.Load * 100.0:0}% of the tick budget. Who sees whom is settled every {ObserverStreamingPolicy.PassIntervalTicks} ticks until it is under {SceneServerPlacementPolicy.CalmLoad * 100.0:0}%."
				: $"No longer busy: who sees whom is settled every {ObserverStreamingPolicy.PassIntervalTicks} ticks.");
		}

		/// <summary>
		/// Takes one reading and moves the brake on, logging once when it engages or releases. Main thread, once per pulse.
		/// </summary>
		/// <param name="characters">Characters hosted, for the log line.</param>
		/// <param name="scenes">Scenes hosted, for the log line.</param>
		/// <remarks>
		/// Reads the tick phase totals (the clock <see cref="ServerTickPhaseMeter"/> turns on; it allocates a few small arrays,
		/// once per pulse, not per tick) and the network tick. Without the clock the load reads 0 and only falling behind can
		/// engage the brake, which leaves placement exactly as the counts alone decide it.
		/// </remarks>
		private void ReadLoad(int characters, int scenes)
		{
			NetworkLoopManager networkLoopManager = Server?.NetworkWrapper?.NetworkManager != null ? Server.NetworkWrapper.NetworkManager.NetworkLoopManager : null;
			if (networkLoopManager == null)
			{
				return;
			}

			double now = SteppedFrames.NowSeconds;
			TickPhaseClock.Snapshot phases = TickPhaseClock.Capture();
			uint tick = networkLoopManager.Tick;
			if (!double.IsNaN(loadReadAt))
			{
				double busy = TickPhaseClock.Enabled && loadPhases.IsTaken ? TickPhaseClock.Between(loadPhases, phases).TotalMilliseconds : 0.0;
				long ran = unchecked(tick - loadTick);
				loadMeter.AddWindow(now - loadReadAt, busy, ran, networkLoopManager.TickRate, SceneServerPlacementPolicy.LoadSmoothingSeconds);
			}
			double window = double.IsNaN(loadReadAt) ? 0.0 : now - loadReadAt;
			loadReadAt = now;
			loadPhases = phases;
			loadTick = tick;

			// The last window as well as the smoothed load, so a crowd arriving at once has every worker within one pulse.
			ServerJobWorkers.SetQuiet(quietWorkers && window > 0.0 && ServerJobWorkers.NextQuiet(ServerJobWorkers.Quiet,
				System.Math.Max(loadMeter.Load, loadMeter.LastWindowLoad), openingScenes.Count > 0 || scenesLoading > 0));
			SetBusy(paceFollowsLoad && SceneServerPlacementPolicy.NextBusy(ObserverStreamingPolicy.IsBusy, loadMeter.Load));

			switch (loadBrake.Update(now, loadMeter.Load, loadMeter.Behind))
			{
				case SceneServerLoadBrake.Change.Engaged:
					_ = Log.Warning("SceneServerSystem",
						$"Load brake on: the main thread uses {loadMeter.Load * 100.0:0}% of the tick budget " +
						$"(smoothed over {SceneServerPlacementPolicy.LoadSmoothingSeconds:0} s; the last {window:0} s {loadMeter.LastWindowLoad * 100.0:0}%), " +
						$"{loadMeter.LastDeficit * 100.0:0}% of due ticks missing{(loadMeter.Behind ? $", falling behind for {SceneServerLoadMeter.BehindSustainSeconds:0} s or more" : string.Empty)}; " +
						$"hard {SceneServerPlacementPolicy.HardLoad * 100.0:0}%. Claiming no scenes" +
						(SceneServerAdmissionColumn.ColumnAvailable
							? " and reporting no room for new players"
							: " (new players are still routed here: the world server cannot be told until scene_servers.admission_closed exists)") +
						$" until it stays under {SceneServerPlacementPolicy.SoftLoad * 100.0:0}% for {SceneServerPlacementPolicy.LoadReleaseSeconds:0} s. " +
						$"{characters} players, {scenes} scene(s) hosted; nobody inside is moved.");
					break;
				case SceneServerLoadBrake.Change.Released:
					_ = Log.Info("SceneServerSystem",
						(SceneServerPlacementPolicy.LoadBrakeEnabled
							? $"Load brake off: the main thread stayed under {SceneServerPlacementPolicy.SoftLoad * 100.0:0}% of the tick budget for {SceneServerPlacementPolicy.LoadReleaseSeconds:0} s "
							: "Load brake off: turned off by configuration ") +
						$"(now {loadMeter.Load * 100.0:0}%, {loadMeter.LastDeficit * 100.0:0}% of due ticks missing). Claiming scenes and taking new players again. " +
						$"{characters} players, {scenes} scene(s) hosted.");
					break;
			}
		}
	}
}
