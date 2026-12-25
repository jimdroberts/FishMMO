using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Logging;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Transports;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Counts every byte of every packet the server sends and receives over a window, to measure what
	/// <see cref="PacketCompression"/> would save and to train its tables (<see cref="PacketCompressionTables"/>).
	/// </summary>
	/// <remarks>
	/// Watches the server's packets through <see cref="GamePacketTransform"/>, as the network engine built them and before
	/// any compression, so the histogram is the true distribution a table must code whether this build compresses or not.
	/// The estimate is for a code trained on this same sample, so it is the best a static table could do on it: a table
	/// trained on one run and used on another does a little worse. A server without the transform (an engine edition
	/// without packet transforms) is not sampled.
	/// </remarks>
	public sealed class PacketCompressionSampler : IPacketObserver
	{
		private const string LogCategory = "PacketCompression";

		private readonly long[] toClients = new long[256];
		private readonly long[] toServer = new long[256];
		private long toClientsPackets, toServerPackets;
		private long toClientsBytes, toServerBytes;
		/// <summary>The transforms this sampler watches while running: one a lane (<see cref="NetworkLanes"/>).</summary>
		private readonly List<GamePacketTransform> transforms = new List<GamePacketTransform>();
		/// <summary>The lanes of a split server send at once.</summary>
		private readonly object packetGate = new object();

		/// <summary>
		/// Starts counting the packets of <paramref name="networkManager"/>. Several samplers may run at once; each counts
		/// every packet. Counts nothing when the server has no <see cref="GamePacketTransform"/>.
		/// </summary>
		/// <param name="networkManager">The server's network manager.</param>
		public void Start(CoreManager networkManager)
		{
			Stop();
			Array.Clear(toClients, 0, toClients.Length);
			Array.Clear(toServer, 0, toServer.Length);
			toClientsPackets = toServerPackets = toClientsBytes = toServerBytes = 0;
			if (networkManager == null)
			{
				return;
			}
			foreach (CoreManager coreManager in NetworkLanes.Managers(networkManager))
			{
				if (!GamePacketTransform.TryGet(coreManager.TransportManager, out GamePacketTransform installed))
				{
					_ = Log.Warning(LogCategory, "Packet compression is not sampled: the server runs no packet transform.");
					return;
				}
				if (installed.AddObserver(this))
				{
					transforms.Add(installed);
				}
			}
		}

		/// <summary>Stops counting.</summary>
		public void Stop()
		{
			foreach (GamePacketTransform transform in transforms)
			{
				transform.RemoveObserver(this);
			}
			transforms.Clear();
		}

		/// <summary>Counts one packet's bytes, as the engine built or reads it.</summary>
		void IPacketObserver.OnPacket(Connection connection, Channel channel, bool outbound, ReadOnlySpan<byte> gameBytes, int transportByteCount)
		{
			lock (packetGate)
			{
				Observe(gameBytes, outbound);
			}
		}

		private void Observe(ReadOnlySpan<byte> packet, bool outbound)
		{
			long[] histogram = outbound ? toClients : toServer;
			for (int i = 0; i < packet.Length; ++i)
			{
				histogram[packet[i]]++;
			}
			if (outbound)
			{
				toClientsPackets++;
				toClientsBytes += packet.Length;
			}
			else
			{
				toServerPackets++;
				toServerBytes += packet.Length;
			}
		}

		/// <summary>
		/// Stops and reports: a summary line per direction for <paramref name="summary"/>, and the full histograms (the
		/// training data) as the returned text for the log.
		/// </summary>
		public string Finish(List<string> summary)
		{
			Stop();
			summary.Add(Estimate("to clients", toClients, toClientsPackets, toClientsBytes, PacketCompression.ToClients));
			summary.Add(Estimate("to server", toServer, toServerPackets, toServerBytes, PacketCompression.ToServer));
			var log = new StringBuilder();
			log.Append("Packet compression sample (byte histograms; train PacketCompressionTables with HuffmanCode.BuildLengths):\n");
			AppendHistogram(log, "ToClients", toClients);
			AppendHistogram(log, "ToServer", toServer);
			return log.ToString();
		}

		/// <summary>
		/// One direction's saving: the packets as the engine wrote them against the same packets with a header and length per
		/// packet and a Huffman code trained on this sample (and against the build's own table, when it has one).
		/// </summary>
		internal static string Estimate(string direction, long[] histogram, long packets, long bytes, HuffmanCode current)
		{
			if (packets == 0 || bytes == 0)
			{
				return $"Packet compression {direction}: no packets sampled.";
			}
			// Header byte plus a length varint (1 byte under 128, else 2) per packet; the average size decides which.
			double perPacketOverhead = 1 + PacketCompression.VarintLength((int)Math.Min(int.MaxValue, bytes / packets));
			HuffmanCode trained = new HuffmanCode(HuffmanCode.BuildLengths(histogram));
			double trainedBytes = trained.EncodedBits(histogram) / 8.0 + perPacketOverhead * packets;
			string text = $"Packet compression {direction}: {packets} packets avg {bytes / (double)packets:0} B; a code trained on them saves " +
				$"{100.0 * (1.0 - trainedBytes / bytes):0.0}%";
			if (current != null)
			{
				double currentBytes = current.EncodedBits(histogram) / 8.0 + perPacketOverhead * packets;
				text += $", this build's table {100.0 * (1.0 - currentBytes / bytes):0.0}%";
			}
			return text + " (before transport headers).";
		}

		private static void AppendHistogram(StringBuilder log, string name, long[] histogram)
		{
			log.Append("  ").Append(name).Append(':');
			for (int i = 0; i < histogram.Length; ++i)
			{
				log.Append(i == 0 ? ' ' : ',').Append(histogram[i]);
			}
			log.Append('\n');
		}
	}
}
