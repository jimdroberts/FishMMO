using System;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishNet.Connection;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Logs, once a minute, how hard the managed heap is being worked: collections, the heap in use and an estimate of the
	/// bytes allocated per second. The live check for the rule that nothing on the frame or tick path allocates, so
	/// allocation that grows with players or NPCs shows up in the server log without a profiler.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What IL2CPP offers.</b> The thread allocation counter (<c>GC.GetAllocatedBytesForCurrentThread</c>) is not
	/// implemented there and reads zero, so the rate is estimated instead: the heap in use (<c>GC.GetTotalMemory(false)</c>)
	/// is sampled once a second and, over each second in which no collection completed (<c>GC.CollectionCount(0)</c> did
	/// not move), its growth is what was allocated. Seconds that contain a collection, or in which the heap shrank (the
	/// incremental collector sweeping as it goes), say nothing about the rate and are left out; the rate is the clean
	/// seconds' total over their duration. When every second of the minute held a collection the rate is reported as
	/// unknown rather than guessed.
	/// </para>
	/// <para>
	/// <b>Cost.</b> One periodic callback a second that reads two counters into fields; the log line is built once a
	/// minute. Nothing here allocates between reports.
	/// </para>
	/// </remarks>
	public sealed class ServerAllocationMeter
	{
		private const string LogCategory = "GC";

		/// <summary>Seconds between heap samples.</summary>
		public const float SampleIntervalSeconds = 1f;

		/// <summary>Seconds between log lines.</summary>
		public const double ReportIntervalSeconds = 60.0;

		private readonly IPeriodicUpdateSystem periodic;
		private readonly AllocationRateEstimator estimator = new AllocationRateEstimator();
		private readonly Action<float> onSample;
		private bool stopped;

		private ServerAllocationMeter(IPeriodicUpdateSystem periodic)
		{
			this.periodic = periodic;
			onSample = OnSample;
		}

		/// <summary>Starts the meter on <paramref name="server"/>'s periodic system, or returns null when it has none.</summary>
		public static ServerAllocationMeter TryStart(IServer<INetworkManagerWrapper, NetworkConnection, IServerBehaviour> server)
		{
			if (!(server is IPeriodicUpdateSystem periodic))
			{
				return null;
			}
			var meter = new ServerAllocationMeter(periodic);
			meter.estimator.Sample(MonotonicClock.NowSeconds, GC.GetTotalMemory(false), GC.CollectionCount(0));
			periodic.RegisterPeriodicCallback(SampleIntervalSeconds, meter.onSample);
			_ = Log.Info(LogCategory, $"Logging collections, heap in use and the estimated allocation rate every {ReportIntervalSeconds:0} s.");
			return meter;
		}

		/// <summary>Stops sampling. Safe to call twice.</summary>
		public void Stop()
		{
			if (stopped)
			{
				return;
			}
			stopped = true;
			periodic?.UnregisterPeriodicCallback(onSample);
		}

		private void OnSample(float elapsed)
		{
			estimator.Sample(MonotonicClock.NowSeconds, GC.GetTotalMemory(false), GC.CollectionCount(0));
			if (estimator.WindowSeconds >= ReportIntervalSeconds)
			{
				_ = Log.Info(LogCategory, AllocationRateEstimator.Describe(estimator.EndWindow()));
			}
		}
	}

	/// <summary>One report's worth of heap samples, from <see cref="AllocationRateEstimator.EndWindow"/>.</summary>
	public readonly struct AllocationWindow
	{
		/// <summary>Seconds the window covered.</summary>
		public readonly double Seconds;

		/// <summary>Collections that completed in the window.</summary>
		public readonly int Collections;

		/// <summary>Heap in use at the last sample, in bytes.</summary>
		public readonly long UsedBytes;

		/// <summary>Largest heap in use seen in the window, in bytes.</summary>
		public readonly long PeakUsedBytes;

		/// <summary>Seconds of the window with no collection and no shrink: the ones the rate is measured over.</summary>
		public readonly double CleanSeconds;

		/// <summary>Bytes the heap grew by over <see cref="CleanSeconds"/>.</summary>
		public readonly long CleanBytes;

		public AllocationWindow(double seconds, int collections, long usedBytes, long peakUsedBytes, double cleanSeconds, long cleanBytes)
		{
			Seconds = seconds;
			Collections = collections;
			UsedBytes = usedBytes;
			PeakUsedBytes = peakUsedBytes;
			CleanSeconds = cleanSeconds;
			CleanBytes = cleanBytes;
		}

		/// <summary>Whether any second of the window could be measured.</summary>
		public bool HasRate => CleanSeconds > 0.0;

		/// <summary>Estimated bytes allocated per second; 0 when <see cref="HasRate"/> is false.</summary>
		public double BytesPerSecond => CleanSeconds > 0.0 ? CleanBytes / CleanSeconds : 0.0;
	}

	/// <summary>
	/// The arithmetic behind <see cref="ServerAllocationMeter"/>, apart from the clock and the GC so it can be tested. See
	/// the meter's remarks for why a second that holds a collection is left out.
	/// </summary>
	public sealed class AllocationRateEstimator
	{
		private bool primed;
		private double lastAt;
		private long lastUsed;
		private int lastCollections;

		private double windowSeconds;
		private int windowCollections;
		private long peakUsed;
		private double cleanSeconds;
		private long cleanBytes;

		/// <summary>Seconds covered since the last <see cref="EndWindow"/> (or the first sample).</summary>
		public double WindowSeconds => windowSeconds;

		/// <summary>Records one sample. The first only sets the baseline. Allocates nothing.</summary>
		/// <param name="now">Monotonic time, in seconds.</param>
		/// <param name="usedBytes">Heap in use (<c>GC.GetTotalMemory(false)</c>).</param>
		/// <param name="collections">Completed collections so far (<c>GC.CollectionCount(0)</c>).</param>
		public void Sample(double now, long usedBytes, int collections)
		{
			if (usedBytes > peakUsed)
			{
				peakUsed = usedBytes;
			}
			if (!primed)
			{
				primed = true;
				lastAt = now;
				lastUsed = usedBytes;
				lastCollections = collections;
				return;
			}

			double seconds = now - lastAt;
			if (seconds > 0.0)
			{
				windowSeconds += seconds;
				int collected = collections - lastCollections;
				if (collected > 0)
				{
					windowCollections += collected;
				}
				long grown = usedBytes - lastUsed;
				if (collected == 0 && grown >= 0)
				{
					cleanSeconds += seconds;
					cleanBytes += grown;
				}
			}
			lastAt = now;
			lastUsed = usedBytes;
			lastCollections = collections;
		}

		/// <summary>Closes the current window and starts the next from the last sample.</summary>
		public AllocationWindow EndWindow()
		{
			var window = new AllocationWindow(windowSeconds, windowCollections, lastUsed, Math.Max(peakUsed, lastUsed), cleanSeconds, cleanBytes);
			windowSeconds = 0.0;
			windowCollections = 0;
			cleanSeconds = 0.0;
			cleanBytes = 0;
			peakUsed = lastUsed;
			return window;
		}

		/// <summary>The log line for one window.</summary>
		public static string Describe(AllocationWindow window)
		{
			const double MB = 1024.0 * 1024.0;
			string rate = window.HasRate
				? $"~{window.BytesPerSecond / 1024.0:0.0} KB/s allocated (est. over {window.CleanSeconds:0} s without a collection)"
				: "allocation rate unknown (a collection in every sample)";
			return $"GC: {window.Collections} collections in {window.Seconds:0} s, heap {window.UsedBytes / MB:0.0} MB " +
				$"(peak {window.PeakUsedBytes / MB:0.0} MB), {rate}";
		}
	}
}
