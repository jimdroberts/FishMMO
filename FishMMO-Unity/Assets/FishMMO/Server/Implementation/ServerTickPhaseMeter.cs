using System;
using System.Text;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishNet.Connection;
using FishNet.Managing.Timing;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Logs, once a minute, where the main thread's time went in the network tick: each phase of the tick in milliseconds
	/// per tick, the named spots inside them, the share of one core they add up to, and the longest single tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The baseline every per-connection optimisation is measured against: a change that moves work off the main thread
	/// shows up as a smaller phase here, under the same players, without a profiler attached.
	/// </para>
	/// <para>
	/// Turns <see cref="TickPhaseClock"/> on for the process (it is off by default, so clients pay nothing). The clock costs
	/// two timestamp reads per phase per tick; the line is built once a minute.
	/// </para>
	/// </remarks>
	public sealed class ServerTickPhaseMeter
	{
		private const string LogCategory = "TickPhases";

		/// <summary>Seconds between log lines.</summary>
		public const float ReportIntervalSeconds = 60f;

		private readonly IPeriodicUpdateSystem periodic;
		private readonly Action<float> onReport;
		private double windowStart;
		private TickPhaseClock.Snapshot last;
		private bool stopped;

		private ServerTickPhaseMeter(IPeriodicUpdateSystem periodic)
		{
			this.periodic = periodic;
			onReport = OnReport;
		}

		/// <summary>Starts the clock and the minute report on <paramref name="server"/>'s periodic system, or returns null when it has none.</summary>
		public static ServerTickPhaseMeter TryStart(IServer<INetworkManagerWrapper, NetworkConnection, IServerBehaviour> server)
		{
			if (!(server is IPeriodicUpdateSystem periodic))
			{
				return null;
			}
			var meter = new ServerTickPhaseMeter(periodic);
			TickPhaseClock.Enabled = true;
			meter.last = TickPhaseClock.Capture();
			TickPhaseClock.TakeWorstTickMilliseconds();
			meter.windowStart = MonotonicClock.NowSeconds;
			periodic.RegisterPeriodicCallback(ReportIntervalSeconds, meter.onReport);
			_ = Log.Info(LogCategory, $"Logging main-thread time per tick phase every {ReportIntervalSeconds:0} s.");
			return meter;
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
			TickPhaseClock.Enabled = false;
		}

		private void OnReport(float elapsed)
		{
			double now = MonotonicClock.NowSeconds;
			double seconds = now - windowStart;
			windowStart = now;
			TickPhaseClock.Snapshot current = TickPhaseClock.Capture();
			TickPhaseClock.Window window = TickPhaseClock.Between(last, current);
			last = current;
			_ = Log.Info(LogCategory, Describe(window, seconds, TickPhaseClock.TakeWorstTickMilliseconds()));
		}

		/// <summary>
		/// The minute line: per-tick milliseconds for the tick's phases (per frame for the update phases), the spots inside
		/// them in brackets, the main-thread share of one core over <paramref name="seconds"/>, and the longest tick when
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
			string spotPerFrame(TickPhaseClock.Spot spot) => per(window.SpotMilliseconds, window.SpotCpuMilliseconds, (int)spot, window.Frames);

			double share = seconds > 0 ? window.TotalMilliseconds / (seconds * 1000.0) : 0;
			var line = new StringBuilder(400);
			line.Append($"Tick phases: {window.NetworkTicks} ticks, {window.Frames} frames in {seconds:0} s");
			line.Append(cpu ? " | ms per tick, wall/cpu: " : " | ms per tick: ");
			line.Append($"read {perTick(TickPhaseClock.Phase.Read)}");
			line.Append($", tick {perTick(TickPhaseClock.Phase.Tick)} (characters {spotPerTick(TickPhaseClock.Spot.CharacterPrediction)}, motor {spotWallPerTick(TickPhaseClock.Spot.Motor)}, after the motor {spotPerTick(TickPhaseClock.Spot.CharacterFinish)})");
			line.Append($", physics {perTick(TickPhaseClock.Phase.PrePhysics)} + {perTick(TickPhaseClock.Phase.Physics)} + {perTick(TickPhaseClock.Phase.PostPhysics)}");
			line.Append($", post-tick {perTick(TickPhaseClock.Phase.PostTick)} (lag-comp {spotPerTick(TickPhaseClock.Spot.LagCompensation)}, visibility pass {spotPerTick(TickPhaseClock.Spot.ObserverPass)}, transforms {spotPerTick(TickPhaseClock.Spot.TransformSend)}, distance LOD {spotPerTick(TickPhaseClock.Spot.TransformLod)})");
			line.Append($", states {perTick(TickPhaseClock.Phase.SendStates)}");
			line.Append($", send {perTick(TickPhaseClock.Phase.Send)} (frames {spotPerTick(TickPhaseClock.Spot.Frames)})");
			line.Append($", pre-tick {perTick(TickPhaseClock.Phase.PreTick)}, reconcile {perTick(TickPhaseClock.Phase.Reconcile)}");
			line.Append($" | ms per frame: update {perFrame(TickPhaseClock.Phase.Update)} (observers {spotPerFrame(TickPhaseClock.Spot.Observers)})");
			line.Append($", late {perFrame(TickPhaseClock.Phase.LateUpdate)}");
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
