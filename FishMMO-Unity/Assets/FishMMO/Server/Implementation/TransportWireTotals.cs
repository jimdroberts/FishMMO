using System;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// What this process has put on the network and taken off it since its server socket started, as the QUIC library counted
	/// it: every packet, acknowledgments and resends included, and every byte of UDP payload, so framing and encryption too.
	/// </summary>
	/// <remarks>
	/// The transport is not part of this project and need not offer the totals, so nothing here refers to it: one that does
	/// leaves a <c>Func&lt;ulong[]&gt;</c> in the process's application data under <see cref="DataName"/>, and with any other
	/// <see cref="TryRead"/> is false. Main thread only.
	/// </remarks>
	public readonly struct TransportWireTotals
	{
		/// <summary>The application data name the transport leaves its reader under.</summary>
		public const string DataName = "Nucleus.Quic.WireTotals";
		/// <summary>IPv4 (20) and UDP (8) headers, which every packet carries and the library's byte counts leave out.</summary>
		public const int HeaderBytes = 28;

		/// <summary>Packets sent, those that only acknowledge included.</summary>
		public readonly ulong SentPackets;
		/// <summary>Packets sent that carried data; the rest of <see cref="SentPackets"/> only acknowledged.</summary>
		public readonly ulong SentDataPackets;
		/// <summary>UDP payload bytes sent.</summary>
		public readonly ulong SentBytes;
		/// <summary>Packets received.</summary>
		public readonly ulong ReceivedPackets;
		/// <summary>UDP payload bytes received.</summary>
		public readonly ulong ReceivedBytes;

		public TransportWireTotals(ulong sentPackets, ulong sentDataPackets, ulong sentBytes, ulong receivedPackets, ulong receivedBytes)
		{
			SentPackets = sentPackets;
			SentDataPackets = sentDataPackets;
			SentBytes = sentBytes;
			ReceivedPackets = receivedPackets;
			ReceivedBytes = receivedBytes;
		}

		/// <summary>Reads the totals now. False when the transport offers none.</summary>
		public static bool TryRead(out TransportWireTotals totals)
		{
			totals = default;
			if (!(AppDomain.CurrentDomain.GetData(DataName) is Func<ulong[]> read))
			{
				return false;
			}
			ulong[] values = read();
			if (values == null || values.Length < 5)
			{
				return false;
			}
			totals = new TransportWireTotals(values[0], values[1], values[2], values[3], values[4]);
			return true;
		}

		/// <summary>The report line for the time between two readings, per player each way and together, headers included.</summary>
		public static string Describe(in TransportWireTotals from, in TransportWireTotals to, double seconds, int players)
		{
			double each = 1.0 / (Math.Max(0.001, seconds) * Math.Max(1, players));
			double sentPackets = Since(from.SentPackets, to.SentPackets) * each;
			double sentData = Since(from.SentDataPackets, to.SentDataPackets) * each;
			double receivedPackets = Since(from.ReceivedPackets, to.ReceivedPackets) * each;
			double sent = Since(from.SentBytes, to.SentBytes) * each + sentPackets * HeaderBytes;
			double received = Since(from.ReceivedBytes, to.ReceivedBytes) * each + receivedPackets * HeaderBytes;
			return FormattableString.Invariant(
				$"On the wire (counted by QUIC, with {HeaderBytes} B of IP and UDP headers a packet), per real player: ") +
				FormattableString.Invariant($"{(sent + received) / 1000.0:0.00} kB/s in all; out {sent / 1000.0:0.00} kB/s, {sentPackets:0.0} packets/s ") +
				FormattableString.Invariant($"({sentData:0.0} with data, {Math.Max(0.0, sentPackets - sentData):0.0} only acknowledging); ") +
				FormattableString.Invariant($"in {received / 1000.0:0.00} kB/s, {receivedPackets:0.0} packets/s.");
		}

		/// <summary>The growth of a running total; nothing when it went back, which a server socket started again does.</summary>
		private static double Since(ulong from, ulong to)
		{
			return to > from ? to - from : 0.0;
		}
	}
}
