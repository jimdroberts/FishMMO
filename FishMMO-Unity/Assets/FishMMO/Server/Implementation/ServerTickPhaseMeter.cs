using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Logs, once a minute, where the main thread's time went in the network loop: each step of the tick in milliseconds
	/// per tick, the named spots inside them, the share of one core they add up to, and the longest single tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The baseline every per-connection optimisation is measured against: a change that moves work off the main thread
	/// shows up as a smaller phase here, under the same players, without a profiler attached.
	/// </para>
	/// <para>
	/// Turns <see cref="TickPhaseClock"/> on for the process and registers it on the server's network loop (it is off by
	/// default, so clients pay nothing). The clock costs two timestamp reads per step per tick; the line is built once a
	/// minute.
	/// </para>
	/// </remarks>
	public sealed class ServerTickPhaseMeter
	{
		private const string LogCategory = "TickPhases";

		/// <summary>Seconds between log lines.</summary>
		public const float ReportIntervalSeconds = 60f;

		private readonly IPeriodicUpdateSystem periodic;
		private readonly IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server;
		/// <summary>The loop the clock stamps, once the server has one.</summary>
		private NetworkLoopManager networkLoopManager;
		private readonly Action<float> onReport;
		private double windowStart;
		private TickPhaseClock.Snapshot last;
		private NetworkLaneLoop.Times lastLaneTimes;
		private bool stopped;

		/// <summary>A frame this long is logged on its own, with where its time went: at 20 ticks a second one is due every 50 ms, so the server is close to falling behind.</summary>
		public const double SlowFrameMilliseconds = 40.0;

		/// <summary>Slow frames logged per report at most; the rest are counted.</summary>
		public const int SlowFramesLogged = 10;

		private readonly Action<TickPhaseClock.SlowFrame> onSlowFrame;
		private int slowFrames;

		private ServerTickPhaseMeter(IPeriodicUpdateSystem periodic, IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server)
		{
			this.periodic = periodic;
			this.server = server;
			onReport = OnReport;
			onSlowFrame = OnSlowFrame;
		}

		/// <summary>Starts the clock and the minute report on <paramref name="server"/>'s periodic system, or returns null when it has none.</summary>
		public static ServerTickPhaseMeter TryStart(IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server)
		{
			if (!(server is IPeriodicUpdateSystem periodic))
			{
				return null;
			}
			ServerTickPhaseMeter meter = new ServerTickPhaseMeter(periodic, server);
			TickPhaseClock.Enabled = true;
			meter.RegisterClock();
			TickPhaseClock.SlowFrameMilliseconds = SlowFrameMilliseconds;
			TickPhaseClock.OnSlowFrame += meter.onSlowFrame;
			meter.last = TickPhaseClock.Capture();
			meter.lastLaneTimes = NetworkLaneBuilder.Loop?.Capture() ?? default;
			TickPhaseClock.TakeWorstTickMilliseconds();
			meter.windowStart = MonotonicClock.NowSeconds;
			periodic.RegisterPeriodicCallback(ReportIntervalSeconds, meter.onReport);
			_ = Log.Info(LogCategory, $"Logging main-thread time per tick phase every {ReportIntervalSeconds:0} s.");
			return meter;
		}

		/// <summary>Registers the clock on the server's network loop once it has one (at start, else at the next report).</summary>
		private void RegisterClock()
		{
			if (networkLoopManager != null)
			{
				return;
			}
			INetworkManagerWrapper wrapper = server?.NetworkWrapper;
			networkLoopManager = wrapper != null && wrapper.NetworkManager != null ? wrapper.NetworkManager.NetworkLoopManager : null;
			TickPhaseClock.Register(networkLoopManager);
		}

		/// <summary>Stops the report and the clock. Safe to call twice.</summary>
		public void Stop()
		{
			if (stopped)
			{
				return;
			}
			stopped = true;
			periodic?.UnregisterPeriodicCallback(onReport);
			TickPhaseClock.Unregister(networkLoopManager);
			networkLoopManager = null;
			TickPhaseClock.OnSlowFrame -= onSlowFrame;
			TickPhaseClock.SlowFrameMilliseconds = 0;
			TickPhaseClock.Enabled = false;
		}

		private void OnSlowFrame(TickPhaseClock.SlowFrame frame)
		{
			if (++slowFrames <= SlowFramesLogged)
			{
				_ = Log.Info(LogCategory, DescribeSlowFrame(frame));
			}
		}

		/// <summary>A slow frame's line: its length, how much of that the main thread ran, and every part that took a millisecond or more, longest first.</summary>
		public static string DescribeSlowFrame(TickPhaseClock.SlowFrame frame)
		{
			var line = new StringBuilder(300);
			line.Append($"Slow frame: {frame.Milliseconds:0.0} ms");
			if (frame.CpuMilliseconds >= 0)
			{
				line.Append($" ({frame.CpuMilliseconds:0.0} ms of it run by the main thread)");
			}
			line.Append($", {frame.Window.NetworkTicks} tick(s)");
			if (frame.Collections > 0)
			{
				line.Append(", a garbage collection finished in it");
			}
			double queue = frame.Window.SpotMilliseconds[(int)TickPhaseClock.Spot.MainThreadQueue];
			double opening = frame.Window.SpotMilliseconds[(int)TickPhaseClock.Spot.SceneOpening];
			var parts = new List<(double milliseconds, string name)>
			{
				(frame.Milliseconds - frame.Window.TotalMilliseconds - queue - opening, "everything else, waiting for the next frame included"),
				(queue, "work handed to the main thread"),
				(opening, "opening a scene"),
			};
			for (int i = 0; i < TickPhaseClock.PhaseCount; ++i)
			{
				parts.Add((frame.Window.PhaseMilliseconds[i], ((TickPhaseClock.Phase)i).ToString()));
			}
			Append(line, " | ", parts);
			parts.Clear();
			for (int i = 0; i < (int)TickPhaseClock.Spot.MainThreadQueue; ++i)
			{
				parts.Add((frame.Window.SpotMilliseconds[i], ((TickPhaseClock.Spot)i).ToString()));
			}
			Append(line, " | inside those: ", parts);
			return line.Append('.').ToString();
		}

		private static void Append(StringBuilder line, string before, List<(double milliseconds, string name)> parts)
		{
			parts.Sort((a, b) => b.milliseconds.CompareTo(a.milliseconds));
			foreach ((double milliseconds, string name) in parts)
			{
				if (milliseconds < 1.0)
				{
					break;
				}
				line.Append(before).Append($"{name} {milliseconds:0.0}");
				before = ", ";
			}
		}

		private void OnReport(float elapsed)
		{
			RegisterClock();
			double now = MonotonicClock.NowSeconds;
			double seconds = now - windowStart;
			windowStart = now;
			TickPhaseClock.Snapshot current = TickPhaseClock.Capture();
			TickPhaseClock.Window window = TickPhaseClock.Between(last, current);
			last = current;
			string slow = slowFrames > 0 ? $", {slowFrames} frame(s) of {SlowFrameMilliseconds:0} ms or longer" : string.Empty;
			slowFrames = 0;
			_ = Log.Info(LogCategory, Describe(window, seconds, TickPhaseClock.TakeWorstTickMilliseconds()) + slow);
			NetworkLaneLoop lanes = NetworkLaneBuilder.Loop;
			if (lanes != null)
			{
				NetworkLaneLoop.Times times = lanes.Capture();
				_ = Log.Info(LogCategory, lanes.Describe(lastLaneTimes, times, window.NetworkTicks) + ".");
				lastLaneTimes = times;
			}
		}

		/// <summary>
		/// The minute line: per-tick milliseconds for the tick's steps (per frame for the variable update steps), the spots
		/// inside them, the main-thread share of one core over <paramref name="seconds"/>, and the longest tick when
		/// <paramref name="worstTickMilliseconds"/> is not negative.
		/// </summary>
		public static string Describe(TickPhaseClock.Window window, double seconds, double worstTickMilliseconds = -1)
		{
			if (window.NetworkTicks == 0)
			{
				return $"Tick phases: no ticks in {seconds:0} s.";
			}
			bool cpu = window.PhaseCpuMilliseconds != null;
			// "wall/cpu" where the thread CPU clock is read (Linux), wall alone elsewhere.
			string per(double[] wall, double[] cpuValues, int index, long count)
			{
				if (count <= 0)
				{
					return "0.00";
				}
				string text = (wall[index] / count).ToString("0.00");
				return cpu && cpuValues != null ? $"{text}/{cpuValues[index] / count:0.00}" : text;
			}
			string perTick(TickPhaseClock.Phase phase) => per(window.PhaseMilliseconds, window.PhaseCpuMilliseconds, (int)phase, window.NetworkTicks);
			string perFrame(TickPhaseClock.Phase phase) => per(window.PhaseMilliseconds, window.PhaseCpuMilliseconds, (int)phase, window.Frames);
			string spotPerTick(TickPhaseClock.Spot spot) => per(window.SpotMilliseconds, window.SpotCpuMilliseconds, (int)spot, window.NetworkTicks);
			string spotWallPerTick(TickPhaseClock.Spot spot) => per(window.SpotMilliseconds, null, (int)spot, window.NetworkTicks);

			double share = seconds > 0 ? window.TotalMilliseconds / (seconds * 1000.0) : 0;
			var line = new StringBuilder(400);
			line.Append($"Tick phases: {window.NetworkTicks} ticks, {window.Frames} frames in {seconds:0} s");
			line.Append(cpu ? " | ms per tick, wall/cpu: " : " | ms per tick: ");
			// Each label names what its step's phase holds (TickPhaseClock.Phase), the loop's own work after the step's callbacks included.
			line.Append($"tick start {perTick(TickPhaseClock.Phase.EarlyStateUpdate)} (pre-tick, received states and calls applied)");
			line.Append($", after the states {perTick(TickPhaseClock.Phase.LateStateUpdate)}");
			line.Append($", reconcile {perTick(TickPhaseClock.Phase.Reconcile)}");
			line.Append($", fixed {perTick(TickPhaseClock.Phase.EarlyFixedUpdate)} + {perTick(TickPhaseClock.Phase.LateFixedUpdate)} (physics in the second)");
			line.Append($", state writes and serialize {perTick(TickPhaseClock.Phase.EarlySerialize)}");
			line.Append($", post-tick and send {perTick(TickPhaseClock.Phase.LateSerialize)} (lag-comp {spotPerTick(TickPhaseClock.Spot.LagCompensation)}, visibility pass {spotPerTick(TickPhaseClock.Spot.ObserverPass)})");
			line.Append($", advance {perTick(TickPhaseClock.Phase.TickAdvance)}");
			line.Append($" | characters {spotPerTick(TickPhaseClock.Spot.CharacterPrediction)} (motor {spotWallPerTick(TickPhaseClock.Spot.Motor)}, after the motor {spotPerTick(TickPhaseClock.Spot.CharacterFinish)})");
			line.Append($" | ms per frame: read {perFrame(TickPhaseClock.Phase.EarlyVariableUpdate)}");
			line.Append($", update {perFrame(TickPhaseClock.Phase.VariableUpdate)} (every script's Update)");
			line.Append($" | main thread {share * 100.0:0.0}% of a core");
			if (cpu && seconds > 0)
			{
				line.Append($" wall, {window.TotalCpuMilliseconds / (seconds * 1000.0) * 100.0:0.0}% cpu");
			}
			if (worstTickMilliseconds >= 0)
			{
				line.Append($", worst tick {worstTickMilliseconds:0.0} ms");
			}
			return line.ToString();
		}
	}
}
