using System;
using System.Globalization;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>The rows of the network statistics overlay, each with one badge and one explanation.</summary>
	public enum NetworkStatsRow : byte
	{
		/// <summary>The packets handed to and received from the transport, as the network manager counts them.</summary>
		App = 0,
		/// <summary>The packets' bytes as the transport carries them: after compression.</summary>
		Transport = 1,
		/// <summary>An estimate of the bytes on the wire: the transport's bytes plus each datagram's QUIC, UDP and IP headers.</summary>
		Wire = 2,
		/// <summary>Packets per second.</summary>
		Packets = 3,
		/// <summary>The share of the game data compression saves.</summary>
		Compression = 4,
		/// <summary>Round-trip time, loss, jitter and transmission unit of the current connection.</summary>
		Link = 5,
	}

	/// <summary>
	/// The text one row shows: a value per direction, a total per direction, and whether its
	/// badge says the figures are known, and estimated.
	/// </summary>
	/// <remarks>
	/// The <see cref="NetworkStatsRow.Link"/> row has no directions; its four slots carry, in order,
	/// the round-trip time, the loss, the jitter and the transmission unit.
	/// </remarks>
	public struct NetworkStatsFigures
	{
		/// <summary>True when the row has figures; false when there are none.</summary>
		public bool Known;
		/// <summary>True when the row's figures are an estimate rather than a count.</summary>
		public bool Estimated;
		/// <summary>True before the first sample, when whether the figures are known is not yet known either.</summary>
		public bool Pending;
		/// <summary>The received rate (Link: round-trip time).</summary>
		public string Down;
		/// <summary>The sent rate (Link: loss).</summary>
		public string Up;
		/// <summary>The received total since launch (Link: jitter).</summary>
		public string DownTotal;
		/// <summary>The sent total since launch (Link: transmission unit).</summary>
		public string UpTotal;
	}

	/// <summary>
	/// Every rule the network statistics overlay applies between the counters and the text on
	/// screen: units, rounding, what "unknown" looks like, which badge a row wears, and what its
	/// tooltip says about why.
	/// </summary>
	/// <remarks>
	/// <para><b>Units are decimal (SI) throughout.</b> 1 kB is 1,000 bytes and 1 Mbps is 1,000,000
	/// bits a second, so a byte rate and the bit rate beside it differ by exactly eight — the way an
	/// internet plan and a network monitor both count. Binary kibibytes would make "1 MB/s" and
	/// "8 Mbps" disagree by five per cent, and a player comparing the overlay against their plan is
	/// the reader this is for.</para>
	///
	/// <para><b>Bytes in the table, bits in the headline.</b> The table's figures are bytes, which is
	/// what the counters count; the headline is the same game data rate in bits, because that is the
	/// unit a connection's speed is sold in. Every tooltip gives both.</para>
	///
	/// <para><b>Measured, or labelled an estimate.</b> The network manager's packet bytes, the
	/// packet transform's counts (packets, and their bytes after compression) and the link's probes
	/// are measured. Nothing beneath the transport is: the wire row adds each packet's datagram
	/// headers to the transport's bytes, wears the estimate badge, and its tooltip says what it
	/// leaves out. The game data rate is never passed off as the rate on the wire.</para>
	///
	/// <para><b>Unknown is a dash, never a zero.</b> A value that is NaN, infinite or negative
	/// reads as <see cref="Unknown"/>. A measured zero is still written as zero.</para>
	///
	/// <para>Culture-invariant, so a comma-decimal machine still reads "1.25 MB".</para>
	/// </remarks>
	public static class NetworkStatsPresentation
	{
		/// <summary>What an unknown value reads as.</summary>
		public const string Unknown = "-";

		private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

		private static readonly string[] ByteUnits = { "B", "kB", "MB", "GB", "TB" };
		private static readonly string[] ByteRateUnits = { "B/s", "kB/s", "MB/s", "GB/s" };
		private static readonly string[] BitRateUnits = { "bps", "kbps", "Mbps", "Gbps" };
		private static readonly string[] CountUnits = { "", "k", "M", "G", "T" };

		/// <summary>An IPv4 header and a UDP header, the bytes every datagram carries beneath QUIC.</summary>
		public const int IpV4UdpHeaderBytes = 28;

		// ── Formatting ──────────────────────────────────────────────────────

		/// <summary>A byte rate, e.g. "43.1 kB/s", or <see cref="Unknown"/>.</summary>
		public static string ByteRate(double bytesPerSecond)
		{
			return IsKnown(bytesPerSecond) ? Scaled(bytesPerSecond, ByteRateUnits) : Unknown;
		}

		/// <summary>A byte rate written in bits, e.g. "345 kbps", or <see cref="Unknown"/>.</summary>
		public static string BitRate(double bytesPerSecond)
		{
			return IsKnown(bytesPerSecond) ? Scaled(bytesPerSecond * 8.0, BitRateUnits) : Unknown;
		}

		/// <summary>A byte count, e.g. "12.4 MB", or <see cref="Unknown"/> when negative.</summary>
		public static string Bytes(long bytes)
		{
			return bytes >= 0 ? Scaled(bytes, ByteUnits) : Unknown;
		}

		/// <summary>Milliseconds, e.g. "42 ms" or "4.2 ms", or <see cref="Unknown"/>.</summary>
		public static string Milliseconds(double ms)
		{
			if (!IsKnown(ms))
			{
				return Unknown;
			}
			return ms.ToString(ms < 9.95 ? "0.0" : "0", Invariant) + " ms";
		}

		/// <summary>A fraction as a percentage, e.g. "0.20%", "1.5%", "12%", or <see cref="Unknown"/>.</summary>
		public static string Percent(double fraction)
		{
			if (!IsKnown(fraction))
			{
				return Unknown;
			}
			double percent = fraction * 100.0;
			string format = percent < 0.995 ? "0.00" : percent < 9.95 ? "0.0" : "0";
			return percent.ToString(format, Invariant) + "%";
		}

		/// <summary>A rate of things, e.g. "24.0/s" or "1.20k/s", or <see cref="Unknown"/>.</summary>
		public static string PerSecond(double perSecond)
		{
			if (!IsKnown(perSecond))
			{
				return Unknown;
			}
			return perSecond < 999.5 ? perSecond.ToString(perSecond < 99.95 ? "0.0" : "0", Invariant) + "/s" : Scaled(perSecond, CountUnits).Replace(" ", string.Empty) + "/s";
		}

		/// <summary>A count, e.g. "812" or "12.4k", or <see cref="Unknown"/> when negative.</summary>
		public static string Count(long count)
		{
			return count >= 0 ? Scaled(count, CountUnits).Replace(" ", string.Empty) : Unknown;
		}

		/// <summary>A byte count each way, as the wire carries it: the bytes plus each datagram's headers. An estimate.</summary>
		/// <param name="transportBytes">The packet bytes the transport carried.</param>
		/// <param name="packets">The packets, taken as one datagram each.</param>
		/// <param name="datagramOverheadBytes">What the transport says it adds to each datagram.</param>
		public static double EstimateWire(double transportBytes, double packets, int datagramOverheadBytes)
		{
			return transportBytes + packets * (Math.Max(0, datagramOverheadBytes) + IpV4UdpHeaderBytes);
		}

		/// <summary>The share of <paramref name="gameBytes"/> compression saved, or NaN with nothing counted.</summary>
		public static double SavedFraction(double gameBytes, double transportBytes)
		{
			return gameBytes > 0.0 ? (gameBytes - transportBytes) / gameBytes : double.NaN;
		}

		/// <summary>True for a finite, non-negative value.</summary>
		public static bool IsKnown(double value)
		{
			return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0.0;
		}

		/// <summary>
		/// Three significant figures in the largest unit that keeps the number under a thousand;
		/// the base unit is written as a whole number.
		/// </summary>
		/// <remarks>
		/// The unit is chosen before rounding would push the number to 1000: 999.6 B reads "1.00
		/// kB", not "1000 B".
		/// </remarks>
		private static string Scaled(double value, string[] units)
		{
			int unit = 0;
			while (unit < units.Length - 1 && value >= 999.5)
			{
				value /= 1000.0;
				++unit;
			}

			string number;
			if (unit == 0)
			{
				number = value.ToString("0", Invariant);
			}
			else if (value < 9.995)
			{
				number = value.ToString("0.00", Invariant);
			}
			else if (value < 99.95)
			{
				number = value.ToString("0.0", Invariant);
			}
			else
			{
				number = value.ToString("0", Invariant);
			}
			return number + " " + units[unit];
		}

		// ── Badges ──────────────────────────────────────────────────────────

		/// <summary>USS class of a badge: measured, estimated, unavailable, or the pending class.</summary>
		/// <param name="known">True when the row's figures are known.</param>
		/// <param name="pending">True before the first sample.</param>
		/// <param name="estimated">True when the known figures are an estimate.</param>
		public static string BadgeClass(bool known, bool pending = false, bool estimated = false)
		{
			if (pending)
			{
				return "netstats-badge--pending";
			}
			if (!known)
			{
				return "netstats-badge--unavailable";
			}
			return estimated ? "netstats-badge--estimated" : "netstats-badge--measured";
		}

		/// <summary>Every badge class, so a refresh can clear the ones that no longer apply.</summary>
		public static readonly string[] BadgeClasses =
		{
			"netstats-badge--measured",
			"netstats-badge--estimated",
			"netstats-badge--unavailable",
			"netstats-badge--pending",
		};

		/// <summary>The word a badge shows.</summary>
		/// <param name="known">True when the row's figures are known.</param>
		/// <param name="pending">True before the first sample.</param>
		/// <param name="estimated">True when the known figures are an estimate.</param>
		public static string BadgeText(bool known, bool pending = false, bool estimated = false)
		{
			if (pending)
			{
				return "...";
			}
			if (!known)
			{
				return "N/A";
			}
			return estimated ? "ESTIMATE" : "MEASURED";
		}

		/// <summary>Whether the figures are known, spelled out for a tooltip's subtitle.</summary>
		/// <param name="known">True when the row's figures are known.</param>
		/// <param name="estimated">True when the known figures are an estimate.</param>
		public static string MeasureName(bool known, bool estimated = false)
		{
			if (!known)
			{
				return "Unavailable";
			}
			return estimated ? "Estimated" : "Measured";
		}

		/// <summary>The row's name as the overlay's first column shows it.</summary>
		public static string RowName(NetworkStatsRow row)
		{
			switch (row)
			{
				case NetworkStatsRow.App: return "App";
				case NetworkStatsRow.Transport: return "Transport";
				case NetworkStatsRow.Wire: return "Wire (IP)";
				case NetworkStatsRow.Packets: return "Packets";
				case NetworkStatsRow.Compression: return "Saved";
				default: return "Link";
			}
		}

		/// <summary>The row's name as a tooltip's title spells it out.</summary>
		public static string RowTitle(NetworkStatsRow row)
		{
			switch (row)
			{
				case NetworkStatsRow.App: return "Game data (application layer)";
				case NetworkStatsRow.Transport: return "Handed to the transport (after compression)";
				case NetworkStatsRow.Wire: return "On the wire (IP level)";
				case NetworkStatsRow.Packets: return "Packets";
				case NetworkStatsRow.Compression: return "Packet compression";
				default: return "Connection";
			}
		}

		/// <summary>The header's caption: whether this client's packets are compressed, or nothing before the first sample.</summary>
		public static string BackendCaption(in NetworkStatsReadout readout)
		{
			if (!readout.HasSnapshot)
			{
				return string.Empty;
			}
			if (!readout.Latest.HasPackets)
			{
				return "QUIC";
			}
			return readout.Latest.Compressing ? "QUIC · COMPRESSED" : "QUIC";
		}

		// ── Figures ─────────────────────────────────────────────────────────

		/// <summary>Whether a row's figures are known, read from the newest snapshot.</summary>
		/// <remarks>
		/// The game data row is known as soon as there is a snapshot: the packet totals are always
		/// counted. The transport, wire and packet rows are known while the client runs its packet
		/// transform, the compression row while that transform compresses. The link row is known
		/// while the client has a server connection whose round trip has been measured.
		/// </remarks>
		public static bool RowKnown(NetworkStatsRow row, in NetworkStatsReadout readout)
		{
			if (!readout.HasSnapshot)
			{
				return false;
			}
			ref readonly NetworkStatsSnapshot s = ref readout.Latest;
			switch (row)
			{
				case NetworkStatsRow.App: return true;
				case NetworkStatsRow.Transport:
				case NetworkStatsRow.Wire:
				case NetworkStatsRow.Packets: return s.HasPackets;
				case NetworkStatsRow.Compression: return s.HasPackets && s.Compressing;
				default: return s.HasLink;
			}
		}

		/// <summary>True for the rows whose figures are an estimate: the wire.</summary>
		public static bool RowEstimated(NetworkStatsRow row)
		{
			return row == NetworkStatsRow.Wire;
		}

		/// <summary>The text a row shows for <paramref name="readout"/>.</summary>
		public static NetworkStatsFigures Describe(NetworkStatsRow row, in NetworkStatsReadout readout)
		{
			NetworkStatsFigures f = new NetworkStatsFigures
			{
				Known = RowKnown(row, in readout),
				Estimated = RowEstimated(row),
				Pending = !readout.HasSnapshot,
				Down = Unknown,
				Up = Unknown,
				DownTotal = Unknown,
				UpTotal = Unknown,
			};

			ref readonly NetworkStatsSnapshot s = ref readout.Latest;
			ref readonly NetworkStatsPacketRates r = ref readout.Packets;
			bool rates = f.Known && readout.HasPacketRates;

			switch (row)
			{
				case NetworkStatsRow.App:
					if (readout.HasRates)
					{
						f.Down = ByteRate(readout.AppRecvBytesPerSecond);
						f.Up = ByteRate(readout.AppSentBytesPerSecond);
					}
					if (readout.HasSnapshot)
					{
						f.DownTotal = Bytes(s.AppRecvBytes);
						f.UpTotal = Bytes(s.AppSentBytes);
					}
					break;

				case NetworkStatsRow.Transport:
					if (rates)
					{
						f.Down = ByteRate(r.RecvTransportBytes);
						f.Up = ByteRate(r.SentTransportBytes);
					}
					if (f.Known)
					{
						f.DownTotal = Bytes(s.RecvTransportBytes);
						f.UpTotal = Bytes(s.SentTransportBytes);
					}
					break;

				case NetworkStatsRow.Wire:
					if (rates)
					{
						f.Down = ByteRate(EstimateWire(r.RecvTransportBytes, r.RecvPackets, s.DatagramOverheadBytes));
						f.Up = ByteRate(EstimateWire(r.SentTransportBytes, r.SentPackets, s.DatagramOverheadBytes));
					}
					if (f.Known)
					{
						f.DownTotal = Bytes((long)EstimateWire(s.RecvTransportBytes, s.RecvPackets, s.DatagramOverheadBytes));
						f.UpTotal = Bytes((long)EstimateWire(s.SentTransportBytes, s.SentPackets, s.DatagramOverheadBytes));
					}
					break;

				case NetworkStatsRow.Packets:
					if (rates)
					{
						f.Down = PerSecond(r.RecvPackets);
						f.Up = PerSecond(r.SentPackets);
					}
					if (f.Known)
					{
						f.DownTotal = Count(s.RecvPackets);
						f.UpTotal = Count(s.SentPackets);
					}
					break;

				case NetworkStatsRow.Compression:
					if (rates)
					{
						f.Down = Percent(SavedFraction(r.RecvGameBytes, r.RecvTransportBytes));
						f.Up = Percent(SavedFraction(r.SentGameBytes, r.SentTransportBytes));
					}
					if (f.Known)
					{
						f.DownTotal = Percent(SavedFraction(s.RecvGameBytes, s.RecvTransportBytes));
						f.UpTotal = Percent(SavedFraction(s.SentGameBytes, s.SentTransportBytes));
					}
					break;

				default:
					if (f.Known)
					{
						f.Down = Milliseconds(s.RoundTripTimeMilliseconds);
						f.Up = Percent(s.PacketLossPercentage / 100.0);
						f.DownTotal = Milliseconds(s.RoundTripTimeDeviationMilliseconds);
					}
					if (readout.HasSnapshot && s.TransmissionUnitBytes > 0)
					{
						f.UpTotal = Bytes(s.TransmissionUnitBytes);
					}
					break;
			}
			return f;
		}

		/// <summary>The game data rate each way in bits, for the headline.</summary>
		/// <remarks>
		/// The packets as handed to the transport, not the rate on the wire: the QUIC, UDP and IP
		/// bytes beneath them are not counted.
		/// </remarks>
		public static void Headline(in NetworkStatsReadout readout, out string down, out string up)
		{
			if (!readout.HasRates)
			{
				down = Unknown;
				up = Unknown;
				return;
			}
			down = BitRate(readout.AppRecvBytesPerSecond);
			up = BitRate(readout.AppSentBytesPerSecond);
		}

		// ── Graph ───────────────────────────────────────────────────────────

		/// <summary>
		/// The graph's vertical scale: the peak rounded up to 1, 2 or 5 times a power of ten, and
		/// never below <paramref name="floor"/> bytes a second.
		/// </summary>
		/// <remarks>
		/// The floor keeps an idle connection's few hundred bytes of acknowledgements from being
		/// drawn as a full-height mountain. The rounding keeps the scale label a number a person
		/// would say ("50 kB/s", not "43.7 kB/s"), and keeps it from twitching every second.
		/// </remarks>
		public static double GraphScale(double peak, double floor = 1000.0)
		{
			double value = IsKnown(peak) ? Math.Max(peak, floor) : floor;
			double magnitude = Math.Pow(10.0, Math.Floor(Math.Log10(value)));
			double normalised = value / magnitude;
			double step = normalised <= 1.0 ? 1.0 : normalised <= 2.0 ? 2.0 : normalised <= 5.0 ? 5.0 : 10.0;
			return step * magnitude;
		}

		/// <summary>
		/// The vertical position of a graph point, 0 at the top, <paramref name="height"/> at the
		/// bottom, or NaN for an unknown point (a break in the line, never a zero).
		/// </summary>
		public static float GraphY(double value, double scale, float height)
		{
			if (!IsKnown(value) || !(scale > 0.0))
			{
				return float.NaN;
			}
			double fraction = Math.Min(1.0, value / scale);
			return (float)(height - fraction * height);
		}

		/// <summary>
		/// Writes the explanation of the traffic graph: what a point is, what the scale is, and
		/// what a gap means.
		/// </summary>
		/// <param name="content">The content being assembled.</param>
		/// <param name="peak">The highest known point in the graph, bytes a second, or NaN.</param>
		/// <param name="known">Whether the game data row is known in the newest snapshot.</param>
		public static void BuildGraphTooltip(TooltipContent content, double peak, bool known)
		{
			double scale = GraphScale(peak);
			content.AddTitle("Traffic, last minute");
			content.AddSubtitle(MeasureName(known), tone: ToneFor(known, false));
			content.AddBody("The game data rate each second, down and up, coloured as in the headline: the packets as this client hands them to the transport and gets them back. Both lines share one scale.");
			content.AddBody("Not the rate on the wire: QUIC, UDP and IP add their own bytes beneath the transport, and those are not counted.", tone: TooltipTone.Muted);
			content.AddBody("A gap is a second that could not be measured, not a second without traffic.", tone: TooltipTone.Muted);
			content.AddStat("Top of the graph", ByteRate(scale) + "  ·  " + BitRate(scale), TooltipPriority.Stats);
			content.AddStat("Peak", IsKnown(peak) ? ByteRate(peak) + "  ·  " + BitRate(peak) : Unknown, TooltipPriority.Stats + 1);
			content.Sort();
		}

		// ── Tooltips ────────────────────────────────────────────────────────

		/// <summary>
		/// Writes the explanation of one row into <paramref name="content"/>: what it counts, how it
		/// was obtained, and why that is the best this process can do.
		/// </summary>
		public static void BuildTooltip(TooltipContent content, NetworkStatsRow row, in NetworkStatsReadout readout)
		{
			NetworkStatsFigures f = Describe(row, in readout);
			ref readonly NetworkStatsSnapshot s = ref readout.Latest;

			content.AddTitle(RowTitle(row));
			content.AddSubtitle(f.Pending ? "Waiting for the first sample" : MeasureName(f.Known, f.Estimated),
				tone: ToneFor(f.Known, f.Pending));

			if (f.Pending)
			{
				content.AddBody("The overlay samples once a second while it is open; figures appear after the first sample, and rates after the second.");
				content.Sort();
				return;
			}

			switch (row)
			{
				case NetworkStatsRow.App:
					content.AddBody("This client's own count of the packets it handed the transport and got from it: each packet's header, the acknowledgements and every resend included.");
					content.AddBody("QUIC, UDP and IP add their own bytes beneath the transport, which are not counted here, so more than this crosses the line.", tone: TooltipTone.Muted);
					AddRateStats(content, in readout, readout.HasRates ? readout.AppRecvBytesPerSecond : double.NaN, readout.HasRates ? readout.AppSentBytesPerSecond : double.NaN);
					AddTotalStats(content, s.AppRecvBytes, s.AppSentBytes);
					break;

				case NetworkStatsRow.Transport:
					content.AddBody(f.Known
						? "The same packets as the transport carries them: after compression on the way out, before decompression on the way in. This is what QUIC encrypts and sends."
						: NoPacketsExplanation);
					if (f.Known)
					{
						AddRateStats(content, in readout, readout.HasPacketRates ? readout.Packets.RecvTransportBytes : double.NaN, readout.HasPacketRates ? readout.Packets.SentTransportBytes : double.NaN);
						AddTotalStats(content, s.RecvTransportBytes, s.SentTransportBytes);
					}
					break;

				case NetworkStatsRow.Wire:
					content.AddBody(f.Known
						? "An estimate of what crosses the line: the transport's bytes, plus for every packet the bytes the transport says QUIC adds to a datagram and an IPv4 and UDP header."
						: NoPacketsExplanation);
					if (f.Known)
					{
						content.AddBody("Not counted: QUIC's own acknowledgements, handshakes and resends, and a large packet split over several datagrams, so the real figure is usually higher. Over IPv6 each header is 20 bytes longer.", tone: TooltipTone.Muted);
						content.AddStat("Per datagram", $"{Math.Max(0, s.DatagramOverheadBytes)} B QUIC + {IpV4UdpHeaderBytes} B IPv4/UDP", TooltipPriority.Stats + 2);
						AddRateStats(content, in readout,
							readout.HasPacketRates ? EstimateWire(readout.Packets.RecvTransportBytes, readout.Packets.RecvPackets, s.DatagramOverheadBytes) : double.NaN,
							readout.HasPacketRates ? EstimateWire(readout.Packets.SentTransportBytes, readout.Packets.SentPackets, s.DatagramOverheadBytes) : double.NaN);
					}
					break;

				case NetworkStatsRow.Packets:
					content.AddBody(f.Known
						? "The packets this client sent its server and received from it each second: each one carries whatever state, messages and calls were ready on that tick."
						: NoPacketsExplanation);
					if (f.Known)
					{
						content.AddStat("Total down / up", Count(s.RecvPackets) + " / " + Count(s.SentPackets), TooltipPriority.Stats + 1);
						if (readout.HasPacketRates)
						{
							content.AddStat("Average size down / up",
								Bytes((long)Math.Round(readout.Packets.RecvPackets > 0 ? readout.Packets.RecvTransportBytes / readout.Packets.RecvPackets : 0)) + " / " +
								Bytes((long)Math.Round(readout.Packets.SentPackets > 0 ? readout.Packets.SentTransportBytes / readout.Packets.SentPackets : 0)),
								TooltipPriority.Stats);
						}
					}
					break;

				case NetworkStatsRow.Compression:
					if (!s.HasPackets)
					{
						content.AddBody(NoPacketsExplanation);
					}
					else if (!s.Compressing)
					{
						content.AddBody("Compression is off in this build: it has no trained compression tables, so packets travel as the game wrote them.");
					}
					else
					{
						content.AddBody("The share of the game data packet compression saves: each packet is coded with a table trained on the game's own traffic, and sent as it is when that would not be shorter.");
						content.AddStat("Saved since launch down / up", f.DownTotal + " / " + f.UpTotal, TooltipPriority.Stats + 1);
					}
					break;

				default:
					content.AddBody(LinkExplanation(f.Known));
					if (f.Known)
					{
						content.AddStat("Round trip", Milliseconds(s.RoundTripTimeMilliseconds), TooltipPriority.Stats);
						content.AddStat("Jitter", Milliseconds(s.RoundTripTimeDeviationMilliseconds), TooltipPriority.Stats + 1);
						content.AddStat("Probes lost", Percent(s.PacketLossPercentage / 100.0), TooltipPriority.Stats + 2);
						content.AddHint("These restart with each server hop: they describe the current connection only.");
					}
					if (s.TransmissionUnitBytes > 0)
					{
						content.AddStat("Largest packet", Bytes(s.TransmissionUnitBytes), TooltipPriority.Stats + 3);
					}
					content.AddBody("The largest packet is the transport's setting less what compression reserves, not a measured path MTU. QUIC's congestion window is not shown.", tone: TooltipTone.Muted);
					break;
			}

			content.Sort();
		}

		/// <summary>Why the packet rows have no figures.</summary>
		private const string NoPacketsExplanation = "No packet figures: this client's packets are not passed through its packet transform, which counts them (the engine in use runs none).";

		/// <summary>What the link row's figures are, or why there are none.</summary>
		/// <param name="known">True when the client has a measured server connection.</param>
		private static string LinkExplanation(bool known)
		{
			return known
				? "This client's own measurement of its link to its server: the smoothed round trip of its probes, how far single round trips typically stray from it (jitter), and the share of recent probes that never came back, lost on the way out or the way back. Each round trip includes the wait for each side's next network poll, so it reads a little above a ping."
				: "No connection figures: not connected, or the first round trip of this connection has not been measured yet.";
		}

		private static void AddRateStats(TooltipContent content, in NetworkStatsReadout readout, double downBytesPerSecond, double upBytesPerSecond)
		{
			string window = Window(in readout);
			content.AddStat("Down, " + window, ByteRate(downBytesPerSecond) + "  ·  " + BitRate(downBytesPerSecond), TooltipPriority.Stats);
			content.AddStat("Up, " + window, ByteRate(upBytesPerSecond) + "  ·  " + BitRate(upBytesPerSecond), TooltipPriority.Stats);
		}

		/// <summary>
		/// The interval the rates actually span, e.g. "last 5 s": shorter for the first seconds
		/// after the overlay opens, longer after a stall.
		/// </summary>
		private static string Window(in NetworkStatsReadout readout)
		{
			if (!readout.HasRates || !IsKnown(readout.RateSeconds))
			{
				return "last " + NetworkStatsSampler.SmoothingWindowSeconds.ToString("0", Invariant) + " s";
			}
			return "last " + Math.Max(1.0, Math.Round(readout.RateSeconds)).ToString("0", Invariant) + " s";
		}

		private static void AddTotalStats(TooltipContent content, long downBytes, long upBytes)
		{
			content.AddStat("Since launch down / up", Bytes(downBytes) + " / " + Bytes(upBytes), TooltipPriority.Stats + 1);
		}

		private static TooltipTone ToneFor(bool known, bool pending)
		{
			if (pending)
			{
				return TooltipTone.Muted;
			}
			return known ? TooltipTone.Good : TooltipTone.Muted;
		}
	}
}
