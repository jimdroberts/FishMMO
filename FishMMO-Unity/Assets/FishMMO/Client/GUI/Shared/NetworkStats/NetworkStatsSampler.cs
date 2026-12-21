using System;
using Nucleus.Connections;
using Nucleus.Managers.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// What the network statistics overlay reads at one moment: the transport manager's running
	/// byte totals and the client's link to its server.
	/// </summary>
	/// <remarks>
	/// The totals are <c>TransportManager.TotalBytesSent</c> and <c>TotalBytesReceived</c>: every
	/// packet this client's network manager handed its transport and got from it, packet headers,
	/// acknowledgements and resends included, and nothing the transport puts around them. The link
	/// figures are the ones on the server connection. The overlay shows no layer beneath these.
	/// </remarks>
	public struct NetworkStatsSnapshot
	{
		/// <summary>When the snapshot was taken, seconds on the caller's clock.</summary>
		public double TimestampSeconds;

		/// <summary>Packet bytes handed to the transport since the network manager started.</summary>
		public long AppSentBytes;

		/// <summary>Packet bytes received from the transport since the network manager started.</summary>
		public long AppRecvBytes;

		/// <summary>True when the client has a server connection whose round trip has been measured.</summary>
		public bool HasLink;

		/// <summary>The link's smoothed round trip time. Meaningful only when <see cref="HasLink"/> is true.</summary>
		public uint RoundTripTimeMilliseconds;

		/// <summary>
		/// How far the link's round trip samples typically stray from <see cref="RoundTripTimeMilliseconds"/>:
		/// its jitter. Meaningful only when <see cref="HasLink"/> is true.
		/// </summary>
		public uint RoundTripTimeDeviationMilliseconds;

		/// <summary>
		/// The share of the link's recent probes that never came back, 0 to 100. Meaningful only when
		/// <see cref="HasLink"/> is true.
		/// </summary>
		public float PacketLossPercentage;

		/// <summary>Reads the byte totals and the server link of <paramref name="coreManager"/>.</summary>
		/// <param name="coreManager">
		/// The client's network manager, or null before there is one: the snapshot then holds zero
		/// totals and no link, which is still a snapshot.
		/// </param>
		/// <param name="timestampSeconds">When the snapshot is taken.</param>
		/// <returns>The snapshot. Allocation-free; main thread, where Nucleus's loop runs.</returns>
		public static NetworkStatsSnapshot Capture(CoreManager coreManager, double timestampSeconds)
		{
			NetworkStatsSnapshot snapshot = new NetworkStatsSnapshot { TimestampSeconds = timestampSeconds };
			if (coreManager == null || coreManager.TransportManager == null)
			{
				return snapshot;
			}
			snapshot.AppSentBytes = coreManager.TransportManager.TotalBytesSent;
			snapshot.AppRecvBytes = coreManager.TransportManager.TotalBytesReceived;
			if (coreManager.TransportManager.TryGetServerConnection(out Connection serverConnection) && !serverConnection.IsRoundTripTimeUnset)
			{
				snapshot.HasLink = true;
				snapshot.RoundTripTimeMilliseconds = serverConnection.RoundTripTimeMilliseconds;
				snapshot.RoundTripTimeDeviationMilliseconds = serverConnection.RoundTripTimeDeviationMilliseconds;
				snapshot.PacketLossPercentage = serverConnection.PacketLossPercentage;
			}
			return snapshot;
		}
	}

	/// <summary>
	/// What the network statistics overlay knows at one moment: the newest snapshot (for the
	/// totals and the connection figures) and the rates smoothed over the last few seconds.
	/// </summary>
	/// <remarks>
	/// A value, taken once per refresh, so every label and every tooltip written in that refresh
	/// describes the same instant. <see cref="HasRates"/> is false until two snapshots of one
	/// averaging window exist; every rate then reads as unknown, never as zero.
	/// </remarks>
	public struct NetworkStatsReadout
	{
		/// <summary>True once at least one snapshot has been taken since the overlay opened.</summary>
		public bool HasSnapshot;

		/// <summary>The newest snapshot. Meaningful only when <see cref="HasSnapshot"/> is true.</summary>
		public NetworkStatsSnapshot Latest;

		/// <summary>True when the rates span a real interval.</summary>
		public bool HasRates;

		/// <summary>The seconds the rates span. Meaningful only when <see cref="HasRates"/> is true.</summary>
		public double RateSeconds;

		/// <summary>Packet bytes received per second over the smoothing window. Meaningful only when <see cref="HasRates"/> is true.</summary>
		public double AppRecvBytesPerSecond;

		/// <summary>Packet bytes sent per second over the smoothing window. Meaningful only when <see cref="HasRates"/> is true.</summary>
		public double AppSentBytesPerSecond;

		/// <summary>A readout with nothing in it: the state before the first sample.</summary>
		public static NetworkStatsReadout Empty => default;
	}

	/// <summary>
	/// The overlay's memory: the last few snapshots, for rates smoothed over about five seconds,
	/// and a minute of one-second game data rates, for the graph.
	/// </summary>
	/// <remarks>
	/// <para><b>Smoothing is a longer interval, not an average of short ones.</b> The rate shown is
	/// the difference between the newest snapshot and the oldest one still inside
	/// <see cref="SmoothingWindowSeconds"/>, divided by the time between them
	/// (<see cref="TryComputeRates"/>). An average of one-second rates would come to the same number
	/// with the rounding of every step in it.</para>
	///
	/// <para><b>A window never spans a restart of the counters.</b> Nucleus's totals belong to one
	/// network manager; a snapshot whose totals are lower than the one before it was read from a new
	/// one, and differencing the two would make a negative rate. The window restarts at the new
	/// snapshot instead, so the rates are unknown for one sample and then correct.</para>
	///
	/// <para><b>The graph keeps its gaps.</b> A second whose rate could not be computed is stored
	/// as NaN and drawn as a break in the line, never as a dip to zero.</para>
	///
	/// <para>Pure: no clock, no Unity object. The overlay feeds it one snapshot a second; tests and
	/// the render harness feed it fabricated ones.</para>
	/// </remarks>
	public sealed class NetworkStatsSampler
	{
		/// <summary>Snapshots kept: enough for a five-second window at one a second.</summary>
		public const int SnapshotCapacity = 6;

		/// <summary>How far back the smoothed rates reach, seconds.</summary>
		public const double SmoothingWindowSeconds = 5.0;

		/// <summary>
		/// Slack allowed on <see cref="SmoothingWindowSeconds"/>. Samples are taken on the first
		/// frame after each second, so five intervals come to a little over five seconds; without
		/// slack the oldest snapshot would fall out of the window by a frame and the average would
		/// quietly shorten to four seconds.
		/// </summary>
		public const double WindowSlackSeconds = 0.5;

		/// <summary>One-second graph points kept: a minute.</summary>
		public const int HistoryCapacity = 60;

		private readonly NetworkStatsSnapshot[] snapshots = new NetworkStatsSnapshot[SnapshotCapacity];
		private int snapshotCount;
		private int newestIndex = -1;

		private readonly double[] historyDown = new double[HistoryCapacity];
		private readonly double[] historyUp = new double[HistoryCapacity];
		private int historyCount;
		private int historyNext;

		/// <summary>Snapshots in the current averaging window.</summary>
		public int Count => snapshotCount;

		/// <summary>Graph points held, at most <see cref="HistoryCapacity"/>.</summary>
		public int HistoryCount => historyCount;

		/// <summary>Forgets everything: the window and the graph. The overlay does this each time it opens.</summary>
		/// <remarks>
		/// Nothing is sampled while the overlay is hidden, so a window or a graph carried across a
		/// hidden spell would join two moments minutes apart as if they were adjacent seconds.
		/// </remarks>
		public void Clear()
		{
			snapshotCount = 0;
			newestIndex = -1;
			historyCount = 0;
			historyNext = 0;
		}

		/// <summary>The newest snapshot, if there is one.</summary>
		public bool TryGetLatest(out NetworkStatsSnapshot latest)
		{
			if (snapshotCount == 0)
			{
				latest = default;
				return false;
			}
			latest = snapshots[newestIndex];
			return true;
		}

		/// <summary>
		/// Adds one snapshot: extends the averaging window, or restarts it when the snapshot cannot
		/// be compared with the previous one, and appends one point to the graph.
		/// </summary>
		/// <param name="snapshot">A snapshot from <see cref="NetworkStatsSnapshot.Capture"/>.</param>
		public void Add(in NetworkStatsSnapshot snapshot)
		{
			if (snapshotCount > 0)
			{
				ref readonly NetworkStatsSnapshot previous = ref snapshots[newestIndex];
				bool comparable = TryComputeRates(in previous, in snapshot, out _, out double down, out double up);

				/* The graph point is this last second, whatever happens to the window: NaN when the
				 * second could not be measured, so the line breaks rather than dips. */
				AppendHistory(down, up);

				if (!comparable)
				{
					snapshotCount = 0;
					newestIndex = -1;
				}
			}

			newestIndex = (newestIndex + 1) % SnapshotCapacity;
			snapshots[newestIndex] = snapshot;
			snapshotCount = Math.Min(snapshotCount + 1, SnapshotCapacity);
		}

		/// <summary>
		/// The packet byte rates between two snapshots, when <paramref name="later"/> can be compared
		/// with <paramref name="earlier"/>: taken later, and with neither total lower. A total only
		/// goes backwards when the network manager was replaced, which restarts its counters.
		/// </summary>
		/// <param name="earlier">The snapshot the interval starts at.</param>
		/// <param name="later">The snapshot the interval ends at.</param>
		/// <param name="seconds">The interval, or NaN when the two cannot be compared.</param>
		/// <param name="recvBytesPerSecond">Bytes received per second, or NaN.</param>
		/// <param name="sentBytesPerSecond">Bytes sent per second, or NaN.</param>
		/// <returns>True when the two snapshots could be compared.</returns>
		public static bool TryComputeRates(in NetworkStatsSnapshot earlier, in NetworkStatsSnapshot later,
			out double seconds, out double recvBytesPerSecond, out double sentBytesPerSecond)
		{
			double interval = later.TimestampSeconds - earlier.TimestampSeconds;
			if (!(interval > 0.0) || later.AppRecvBytes < earlier.AppRecvBytes || later.AppSentBytes < earlier.AppSentBytes)
			{
				seconds = double.NaN;
				recvBytesPerSecond = double.NaN;
				sentBytesPerSecond = double.NaN;
				return false;
			}
			seconds = interval;
			recvBytesPerSecond = (later.AppRecvBytes - earlier.AppRecvBytes) / interval;
			sentBytesPerSecond = (later.AppSentBytes - earlier.AppSentBytes) / interval;
			return true;
		}

		/// <summary>
		/// The traffic between the oldest snapshot inside the smoothing window and the newest.
		/// </summary>
		/// <remarks>
		/// When no older snapshot lies inside the window — a frame hitch longer than the window, so
		/// the previous sample is already too old — the previous snapshot is used anyway: an
		/// average over a slightly longer interval is still the truth about that interval, and
		/// showing nothing would hide a working connection.
		/// </remarks>
		/// <param name="seconds">The interval the rates span, or NaN.</param>
		/// <param name="recvBytesPerSecond">Bytes received per second, or NaN.</param>
		/// <param name="sentBytesPerSecond">Bytes sent per second, or NaN.</param>
		/// <returns>True when the window holds two comparable snapshots.</returns>
		public bool TryGetSmoothedRates(out double seconds, out double recvBytesPerSecond, out double sentBytesPerSecond)
		{
			if (snapshotCount < 2)
			{
				seconds = double.NaN;
				recvBytesPerSecond = double.NaN;
				sentBytesPerSecond = double.NaN;
				return false;
			}

			ref readonly NetworkStatsSnapshot newest = ref snapshots[newestIndex];

			// Walk back from the previous snapshot to the oldest held; keep the furthest in range.
			int chosen = (newestIndex - 1 + SnapshotCapacity) % SnapshotCapacity;
			for (int back = 2; back < snapshotCount; ++back)
			{
				int index = (newestIndex - back + SnapshotCapacity) % SnapshotCapacity;
				double age = newest.TimestampSeconds - snapshots[index].TimestampSeconds;
				if (age > SmoothingWindowSeconds + WindowSlackSeconds)
				{
					break;
				}
				chosen = index;
			}

			return TryComputeRates(in snapshots[chosen], in newest, out seconds, out recvBytesPerSecond, out sentBytesPerSecond);
		}

		/// <summary>The newest snapshot and the smoothed rates, as one value.</summary>
		public NetworkStatsReadout Readout()
		{
			NetworkStatsReadout readout = default;
			readout.HasSnapshot = TryGetLatest(out readout.Latest);
			readout.HasRates = readout.HasSnapshot &&
				TryGetSmoothedRates(out readout.RateSeconds, out readout.AppRecvBytesPerSecond, out readout.AppSentBytesPerSecond);
			return readout;
		}

		/// <summary>One graph point: packet bytes per second each way, NaN where unknown.</summary>
		/// <param name="index">0 is the oldest point held, <see cref="HistoryCount"/> - 1 the newest.</param>
		/// <param name="down">Received bytes per second.</param>
		/// <param name="up">Sent bytes per second.</param>
		public void GetHistory(int index, out double down, out double up)
		{
			if (index < 0 || index >= historyCount)
			{
				down = double.NaN;
				up = double.NaN;
				return;
			}
			int start = historyCount < HistoryCapacity ? 0 : historyNext;
			int slot = (start + index) % HistoryCapacity;
			down = historyDown[slot];
			up = historyUp[slot];
		}

		/// <summary>The highest known point in the graph, either direction, or NaN when none is known.</summary>
		public double HistoryPeak()
		{
			double peak = double.NaN;
			for (int i = 0; i < historyCount; ++i)
			{
				peak = MaxKnown(peak, historyDown[i]);
				peak = MaxKnown(peak, historyUp[i]);
			}
			return peak;
		}

		private static double MaxKnown(double current, double candidate)
		{
			if (double.IsNaN(candidate) || double.IsInfinity(candidate) || candidate < 0)
			{
				return current;
			}
			return double.IsNaN(current) || candidate > current ? candidate : current;
		}

		private void AppendHistory(double down, double up)
		{
			historyDown[historyNext] = down;
			historyUp[historyNext] = up;
			historyNext = (historyNext + 1) % HistoryCapacity;
			historyCount = Math.Min(historyCount + 1, HistoryCapacity);
		}
	}
}
