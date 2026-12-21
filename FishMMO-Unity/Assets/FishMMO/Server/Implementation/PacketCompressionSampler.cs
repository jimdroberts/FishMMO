using System;
using System.Collections.Generic;
using System.Text;
using FishMMO.Logging;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Transports;
using Nucleus.Packets;
using Nucleus.Transports;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Counts every byte of every packet the server sends and receives over a window, to measure what
	/// <see cref="PacketCompression"/> would save and to train its tables (<see cref="PacketCompressionTables"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Observes the server's own packets through Nucleus's packet transform seam (<see cref="TransportManager.PacketTransform"/>):
	/// while sampling it is the transform, and writes every packet through unchanged with no reserve, counting its bytes on the
	/// way. So the histogram is exactly what the engine hands the transport and gets from it, the true distribution a table
	/// must code. The estimate is for a code trained on this same sample, so it is the best a static table could do on it: a
	/// table trained on one run and used on another does a little worse.
	/// </para>
	/// <para>
	/// Nucleus warns when a transform is set or cleared while the server runs, because one that changed the bytes would leave
	/// open connections unable to read each other. This one changes nothing, so the two warnings of a sampled run are harmless.
	/// The seam holds one transform: a server running another one is not sampled.
	/// </para>
	/// </remarks>
	public sealed class PacketCompressionSampler : IPacketTransform
	{
		private const string LogCategory = "PacketCompression";

		private readonly long[] toClients = new long[256];
		private readonly long[] toServer = new long[256];
		private long toClientsPackets, toServerPackets;
		private long toClientsBytes, toServerBytes;
		/// <summary>The transport manager this sampler is the transform of while running, or null.</summary>
		private TransportManager transportManager;

		/// <summary>
		/// Starts counting the packets of <paramref name="networkManager"/>. Only one sampler can observe at a time; a second
		/// start replaces the first. Counts nothing when the server runs a packet transform of its own, or the transport manager
		/// does not take this one.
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
			TransportManager manager = networkManager.TransportManager;
			IPacketTransform current = manager.PacketTransform;
			if (current != null && !(current is PacketCompressionSampler))
			{
				_ = Log.Warning(LogCategory, "Packet compression is not sampled: the server already runs a packet transform.");
				return;
			}
			manager.PacketTransform = this;
			if (manager.PacketTransform == this)
			{
				transportManager = manager;
			}
		}

		/// <summary>Stops counting.</summary>
		public void Stop()
		{
			if (transportManager != null && transportManager.PacketTransform == this)
			{
				transportManager.PacketTransform = null;
			}
			transportManager = null;
		}

		/// <summary>None: every packet is written through unchanged.</summary>
		uint IPacketTransform.ReservedBytes => 0;

		/// <summary>Counts one packet's bytes and writes it through unchanged.</summary>
		bool IPacketTransform.TryTransform(PacketTransformDirection packetTransformDirection, Connection connection, Channel channel, ReadOnlySpan<byte> source, Span<byte> destination, out int writtenByteCount)
		{
			Observe(source, packetTransformDirection == PacketTransformDirection.Outbound);
			source.CopyTo(destination);
			writtenByteCount = source.Length;
			return true;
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
