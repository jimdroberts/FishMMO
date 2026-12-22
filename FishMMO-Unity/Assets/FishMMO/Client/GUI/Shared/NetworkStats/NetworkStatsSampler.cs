using System;
using FishMMO.Shared;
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
	/// acknowledgements and resends included, and nothing the transport puts around them. The packet
	/// figures are <see cref="GamePacketTransform"/>'s: how many packets, and their bytes before and
	/// after compression. The link figures are the ones on the server connection. Nothing beneath the
	/// transport (QUIC, UDP, IP) is measured; the overlay estimates the wire from these.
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

		/// <summary>
		/// The largest packet the network manager builds for the server's transport, bytes: the
		/// transport's transmission unit less what the packet transform reserves. Zero when unknown.
		/// </summary>
		public long TransmissionUnitBytes;

		/// <summary>
		/// The bytes the server's transport says it adds to each datagram it sends, for the wire
		/// estimate. Zero when unknown.
		/// </summary>
		public int DatagramOverheadBytes;

		/// <summary>True when the client runs <see cref="GamePacketTransform"/>, so the packet figures below are counted.</summary>
		public bool HasPackets;

		/// <summary>True when the packets are compressed. Meaningful only when <see cref="HasPackets"/> is true.</summary>
		public bool Compressing;

		/// <summary>Packets sent since the transform was installed.</summary>
		public long SentPackets;

		/// <summary>Packets received since the transform was installed.</summary>
		public long RecvPackets;

		/// <summary>Sent packet bytes as the network manager built them: before compression.</summary>
		public long SentGameBytes;

		/// <summary>Received packet bytes as the network manager reads them: after decompression.</summary>
		public long RecvGameBytes;

		/// <summary>Sent packet bytes as the transport carries them: after compression.</summary>
		public long SentTransportBytes;

		/// <summary>Received packet bytes as the transport delivered them: before decompression.</summary>
		public long RecvTransportBytes;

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
			if (coreManager.TransportManager.TryGetServerConnection(out Connection serverConnection))
			{
				if (!serverConnection.IsRoundTripTimeUnset)
				{
					snapshot.HasLink = true;
					snapshot.RoundTripTimeMilliseconds = serverConnection.RoundTripTimeMilliseconds;
					snapshot.RoundTripTimeDeviationMilliseconds = serverConnection.RoundTripTimeDeviationMilliseconds;
					snapshot.PacketLossPercentage = serverConnection.PacketLossPercentage;
				}
				if (serverConnection.Transport != null)
				{
					snapshot.TransmissionUnitBytes = coreManager.TransportManager.ResolveMaximumTransmissionUnit(serverConnection.Transport);
					snapshot.DatagramOverheadBytes = (int)serverConnection.Transport.DatagramOverheadBytes;
				}
			}
			if (GamePacketTransform.TryGet(coreManager.TransportManager, out GamePacketTransform transform))
			{
				PacketTrafficTotals sent = transform.Sent;
				PacketTrafficTotals received = transform.Received;
				snapshot.HasPackets = true;
				snapshot.Compressing = transform.Compressing;
				snapshot.SentPackets = sent.Packets;
				snapshot.RecvPackets = received.Packets;
				snapshot.SentGameBytes = sent.GameBytes;
				snapshot.RecvGameBytes = received.GameBytes;
				snapshot.SentTransportBytes = sent.TransportBytes;
				snapshot.RecvTransportBytes = received.TransportBytes;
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

		/// <summary>True when <see cref="Packets"/> spans a real interval.</summary>
		public bool HasPacketRates;

		/// <summary>The packet transform's figures per second over the smoothing window. Meaningful only when <see cref="HasPacketRates"/> is true.</summary>
		public NetworkStatsPacketRates Packets;

		/// <summary>A readout with nothing in it: the state before the first sample.</summary>
		public static NetworkStatsReadout Empty => default;
	}

	/// <summary>The packet transform's figures per second between two snapshots.</summary>
	public struct NetworkStatsPacketRates
	{
		/// <summary>Packets received per second.</summary>
		public double RecvPackets;
		/// <summary>Packets sent per second.</summary>
		public double SentPackets;
		/// <summary>Received bytes per second, after decompression.</summary>
		public double RecvGameBytes;
		/// <summary>Sent bytes per second, before compression.</summary>
		public double SentGameBytes;
		/// <summary>Received bytes per second, as the transport delivered them.</summary>
		public double RecvTransportBytes;
		/// <summary>Sent bytes per second, as the transport carries them.</summary>
		public double SentTransportBytes;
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
				// A packet transform that appeared, went or restarted counts from a different start: no window spans that.
				comparable &= previous.HasPackets == snapshot.HasPackets &&
					(!snapshot.HasPackets || TryComputePacketRates(in previous, in snapshot, out _));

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
		/// The packet transform's rates between two snapshots, when both carry its figures and
		/// <paramref name="later"/> is later with no total lower.
		/// </summary>
		/// <param name="earlier">The snapshot the interval starts at.</param>
		/// <param name="later">The snapshot the interval ends at.</param>
		/// <param name="rates">The rates, or default when the two cannot be compared.</param>
		/// <returns>True when the two snapshots could be compared.</returns>
		public static bool TryComputePacketRates(in NetworkStatsSnapshot earlier, in NetworkStatsSnapshot later, out NetworkStatsPacketRates rates)
		{
			rates = default;
			double interval = later.TimestampSeconds - earlier.TimestampSeconds;
			if (!(interval > 0.0) || !earlier.HasPackets || !later.HasPackets ||
				later.SentPackets < earlier.SentPackets || later.RecvPackets < earlier.RecvPackets ||
				later.SentGameBytes < earlier.SentGameBytes || later.RecvGameBytes < earlier.RecvGameBytes ||
				later.SentTransportBytes < earlier.SentTransportBytes || later.RecvTransportBytes < earlier.RecvTransportBytes)
			{
				return false;
			}
			rates.RecvPackets = (later.RecvPackets - earlier.RecvPackets) / interval;
			rates.SentPackets = (later.SentPackets - earlier.SentPackets) / interval;
			rates.RecvGameBytes = (later.RecvGameBytes - earlier.RecvGameBytes) / interval;
			rates.SentGameBytes = (later.SentGameBytes - earlier.SentGameBytes) / interval;
			rates.RecvTransportBytes = (later.RecvTransportBytes - earlier.RecvTransportBytes) / interval;
			rates.SentTransportBytes = (later.SentTransportBytes - earlier.SentTransportBytes) / interval;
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

			return TryComputeRates(in snapshots[OldestInWindow()], in snapshots[newestIndex], out seconds, out recvBytesPerSecond, out sentBytesPerSecond);
		}

		/// <summary>
		/// The packet transform's figures between the oldest snapshot inside the smoothing window and
		/// the newest, chosen as <see cref="TryGetSmoothedRates"/> chooses it.
		/// </summary>
		/// <param name="rates">The rates, or default.</param>
		/// <returns>True when the window holds two snapshots carrying the transform's figures.</returns>
		public bool TryGetSmoothedPacketRates(out NetworkStatsPacketRates rates)
		{
			if (snapshotCount < 2)
			{
				rates = default;
				return false;
			}
			return TryComputePacketRates(in snapshots[OldestInWindow()], in snapshots[newestIndex], out rates);
		}

		/// <summary>
		/// The oldest snapshot still inside the smoothing window, or the one before the newest when
		/// none older is. Needs two snapshots.
		/// </summary>
		private int OldestInWindow()
		{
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
			return chosen;
		}

		/// <summary>The newest snapshot and the smoothed rates, as one value.</summary>
		public NetworkStatsReadout Readout()
		{
			NetworkStatsReadout readout = default;
			readout.HasSnapshot = TryGetLatest(out readout.Latest);
			readout.HasRates = readout.HasSnapshot &&
				TryGetSmoothedRates(out readout.RateSeconds, out readout.AppRecvBytesPerSecond, out readout.AppSentBytesPerSecond);
			readout.HasPacketRates = readout.HasSnapshot && TryGetSmoothedPacketRates(out readout.Packets);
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
