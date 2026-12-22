using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Packets;
using Nucleus.Transports;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// FishMMO's packet transform driven packet by packet, the way the network engine calls it: a client's outbound packet
	/// handed to a server's inbound side, the compression's shrink cap against the buffer an arriving packet gets, and the
	/// totals the network statistics overlay and the servers' traffic tools read.
	/// </summary>
	/// <remarks>
	/// The transforms are made directly rather than installed on a transport manager, so no session is needed and the
	/// engine edition does not matter; <see cref="GamePacketTransform.TryInstall"/> is covered for its refusals only.
	/// </remarks>
	[TestFixture]
	public class GamePacketTransformTests
	{
		private static GamePacketTransform Make(bool isServer, bool compressing)
		{
			ConstructorInfo constructor = typeof(GamePacketTransform).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
				null, new[] { typeof(bool), typeof(bool) }, null);
			LogAssert.IsNotNull(constructor, "GamePacketTransform(bool isServer, bool compressing) must still exist");
			return (GamePacketTransform)constructor.Invoke(new object[] { isServer, compressing });
		}

		/// <summary>Sends <paramref name="packet"/> out of <paramref name="from"/> and into <paramref name="to"/>.</summary>
		/// <returns>The packet <paramref name="to"/> reads, and how many bytes crossed between them.</returns>
		private static (byte[] Read, int WireBytes) Carry(GamePacketTransform from, GamePacketTransform to, byte[] packet, Channel channel = Channel.Unreliable)
		{
			// The engine gives an outbound packet its length plus the declared reserve.
			byte[] wire = new byte[packet.Length + (int)Math.Max(from.ReservedBytes, PacketCompression.MaximumGrowth)];
			LogAssert.IsTrue(from.TryTransform(PacketTransformDirection.Outbound, null, channel, packet, wire, out int written), "outbound");
			LogAssert.IsTrue(written <= packet.Length + PacketCompression.MaximumGrowth, "a packet grows by the header byte at most");

			// And an arriving one only the bytes that crossed plus the reserve.
			byte[] arrived = new byte[written + (int)to.ReservedBytes];
			LogAssert.IsTrue(to.TryTransform(PacketTransformDirection.Inbound, null, channel, new ReadOnlySpan<byte>(wire, 0, written), arrived, out int read),
				"inbound");
			byte[] result = new byte[read];
			Array.Copy(arrived, result, read);
			return (result, written);
		}

		private static byte[] Random(int length, int seed)
		{
			var random = new System.Random(seed);
			byte[] bytes = new byte[length];
			random.NextBytes(bytes);
			return bytes;
		}

		/// <summary>A packet shaped like game traffic: mostly small numbers and zeros, a few larger bytes.</summary>
		private static byte[] GameLike(int length, int seed)
		{
			var random = new System.Random(seed);
			byte[] bytes = new byte[length];
			for (int i = 0; i < length; ++i)
			{
				int roll = random.Next(10);
				bytes[i] = roll < 5 ? (byte)0 : roll < 8 ? (byte)random.Next(1, 8) : (byte)random.Next(256);
			}
			return bytes;
		}

		[Test]
		public void EveryPacket_RoundTripsExactly_BothWays()
		{
			LogAssert.IsTrue(PacketCompression.Available, "the build's tables are baked, so the transforms compress");
			GamePacketTransform client = Make(false, true);
			GamePacketTransform server = Make(true, true);
			LogAssert.IsTrue(client.Compressing && server.Compressing && server.IsServer && !client.IsServer);

			var packets = new List<byte[]> { new byte[0], new byte[] { 0 }, new byte[1200], Random(1, 1), Random(37, 2), Random(1200, 3) };
			for (int i = 0; i < 40; ++i)
			{
				packets.Add(GameLike(1 + (i * 31) % 1200, 100 + i));
			}
			foreach (byte[] packet in packets)
			{
				CollectionAssert.AreEqual(packet, Carry(client, server, packet).Read, $"client to server, {packet.Length} B");
				CollectionAssert.AreEqual(packet, Carry(server, client, packet).Read, $"server to client, {packet.Length} B");
			}
			LogAssert.AreEqual(0L, client.RejectedPackets + server.RejectedPackets, "nothing rejected");
		}

		[Test]
		public void APacketShrinks_ByTheReserveAtMost_SoItFitsTheBufferItArrivesIn()
		{
			GamePacketTransform client = Make(false, true);
			GamePacketTransform server = Make(true, true);
			LogAssert.AreEqual(64, PacketCompression.MaximumShrink, "the reserve both peers declare");
			LogAssert.AreEqual((uint)PacketCompression.MaximumShrink, client.ReservedBytes, "declared while compressing");

			// A long run of zeros is coded in a few bits a byte, far more than the reserve allows.
			byte[] zeros = new byte[1000];
			foreach ((GamePacketTransform from, GamePacketTransform to) in new[] { (client, server), (server, client) })
			{
				(byte[] read, int wire) = Carry(from, to, zeros);
				LogAssert.AreEqual(zeros.Length - PacketCompression.MaximumShrink, wire,
					"padded up to the packet less the reserve, so it still saves the whole reserve");
				CollectionAssert.AreEqual(zeros, read, "and decompresses into the bytes that crossed plus the reserve");
			}

			// A packet shorter than the reserve may shrink as far as the code takes it.
			byte[] small = new byte[40];
			(byte[] smallRead, int smallWire) = Carry(client, server, small);
			LogAssert.IsTrue(smallWire < small.Length, $"a short packet still shrinks ({smallWire} B)");
			CollectionAssert.AreEqual(small, smallRead);
		}

		[Test]
		public void TheTotals_CountGameBytesBeforeCompression_AndTransportBytesAfter()
		{
			GamePacketTransform client = Make(false, true);
			GamePacketTransform server = Make(true, true);
			byte[] zeros = new byte[1000];
			byte[] noise = Random(300, 9);
			int wireA = Carry(client, server, zeros, Channel.Reliable).WireBytes;
			int wireB = Carry(client, server, noise).WireBytes;

			PacketTrafficTotals sent = client.Sent;
			LogAssert.AreEqual(2L, sent.Packets, "two packets out");
			LogAssert.AreEqual(1L, sent.ReliablePackets, "one of them reliable");
			LogAssert.AreEqual(1300L, sent.GameBytes, "as the engine built them");
			LogAssert.AreEqual((long)(wireA + wireB), sent.TransportBytes, "as the transport carries them");
			LogAssert.AreEqual(301L, (long)wireB, "random bytes go raw, one header byte longer");

			PacketTrafficTotals received = server.Received;
			LogAssert.AreEqual(sent.Packets, received.Packets, "the same packets in");
			LogAssert.AreEqual(sent.ReliablePackets, received.ReliablePackets);
			LogAssert.AreEqual(sent.GameBytes, received.GameBytes, "the game bytes the engine reads");
			LogAssert.AreEqual(sent.TransportBytes, received.TransportBytes, "the bytes that crossed");
			LogAssert.AreEqual(0L, client.Received.Packets, "each direction counts on its own");
			LogAssert.AreEqual(0L, server.Sent.Packets);
		}

		[Test]
		public void ADamagedPacket_IsDroppedAndCounted_NotRead()
		{
			GamePacketTransform server = Make(true, true);
			byte[] destination = new byte[256];
			byte[][] damaged =
			{
				new byte[0],
				new byte[] { 7, 1, 2, 3 },
				new byte[] { PacketCompression.HuffmanPacket, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF },
				new byte[] { PacketCompression.HuffmanPacket, 200, 1 },
			};
			foreach (byte[] packet in damaged)
			{
				LogAssert.IsFalse(server.TryTransform(PacketTransformDirection.Inbound, null, Channel.Unreliable, packet, destination, out int written),
					$"{BitConverter.ToString(packet)} is refused");
				LogAssert.AreEqual(0, written, "and writes nothing");
			}
			LogAssert.AreEqual((long)damaged.Length, server.RejectedPackets, "every drop is counted");
			LogAssert.AreEqual(0L, server.Received.Packets, "and none is counted as received");
		}

		[Test]
		public void WithoutCompression_PacketsPassUnchanged_AndAreStillCounted()
		{
			GamePacketTransform client = Make(false, false);
			GamePacketTransform server = Make(true, false);
			LogAssert.AreEqual(0u, client.ReservedBytes, "nothing reserved when nothing grows or shrinks");

			byte[] packet = GameLike(500, 5);
			byte[] wire = new byte[packet.Length];
			LogAssert.IsTrue(client.TryTransform(PacketTransformDirection.Outbound, null, Channel.Reliable, packet, wire, out int written));
			LogAssert.AreEqual(packet.Length, written, "no header, no change");
			CollectionAssert.AreEqual(packet, wire, "the bytes the engine built");

			byte[] arrived = new byte[packet.Length];
			LogAssert.IsTrue(server.TryTransform(PacketTransformDirection.Inbound, null, Channel.Reliable, wire, arrived, out int read));
			LogAssert.AreEqual(packet.Length, read);
			CollectionAssert.AreEqual(packet, arrived);

			LogAssert.AreEqual(1L, client.Sent.Packets);
			LogAssert.AreEqual(500L, client.Sent.GameBytes);
			LogAssert.AreEqual(500L, client.Sent.TransportBytes, "the same bytes either side of the transform");
			LogAssert.AreEqual(500L, server.Received.TransportBytes);
		}

		private sealed class Recorder : IPacketObserver
		{
			public readonly List<(bool Outbound, int GameBytes, int TransportBytes, Channel Channel)> Seen = new List<(bool, int, int, Channel)>();

			public void OnPacket(Connection connection, Channel channel, bool outbound, ReadOnlySpan<byte> gameBytes, int transportByteCount)
			{
				Seen.Add((outbound, gameBytes.Length, transportByteCount, channel));
			}
		}

		[Test]
		public void Observers_SeeEveryPacket_BeforeCompression_UntilRemoved()
		{
			GamePacketTransform client = Make(false, true);
			GamePacketTransform server = Make(true, true);
			var watcher = new Recorder();
			LogAssert.IsTrue(server.AddObserver(watcher), "added");
			LogAssert.IsFalse(server.AddObserver(watcher), "not twice");
			LogAssert.IsFalse(server.AddObserver(null), "not null");

			byte[] zeros = new byte[1000];
			int wire = Carry(client, server, zeros, Channel.Reliable).WireBytes;
			Carry(server, client, zeros);

			LogAssert.AreEqual(2, watcher.Seen.Count, "one packet in, one out");
			LogAssert.IsFalse(watcher.Seen[0].Outbound, "the arriving packet");
			LogAssert.AreEqual(1000, watcher.Seen[0].GameBytes, "seen as the engine reads it");
			LogAssert.AreEqual(wire, watcher.Seen[0].TransportBytes, "with the bytes that crossed");
			LogAssert.AreEqual(Channel.Reliable, watcher.Seen[0].Channel);
			LogAssert.IsTrue(watcher.Seen[1].Outbound, "the packet sent");
			LogAssert.AreEqual(1000, watcher.Seen[1].GameBytes, "seen before compression");
			LogAssert.AreEqual(1000 - PacketCompression.MaximumShrink, watcher.Seen[1].TransportBytes);

			LogAssert.IsTrue(server.RemoveObserver(watcher), "removed");
			LogAssert.IsFalse(server.RemoveObserver(watcher), "only once");
			Carry(client, server, zeros);
			LogAssert.AreEqual(2, watcher.Seen.Count, "and no longer called");
		}

		[Test]
		public void Observers_AreCapped()
		{
			GamePacketTransform server = Make(true, false);
			int added = 0;
			for (int i = 0; i < 20; ++i)
			{
				added += server.AddObserver(new Recorder()) ? 1 : 0;
			}
			LogAssert.AreEqual(8, added, "more than a handful of observers is a leak, and is refused");
		}

		[Test]
		public void Install_WithoutATransportManager_InstallsNothing_AndSaysWhy()
		{
			LogAssert.IsNull(GamePacketTransform.TryInstall(null, false, out string reason), "nothing to install on");
			LogAssert.IsFalse(string.IsNullOrEmpty(reason), "and the reason is given for the log");
			LogAssert.IsFalse(GamePacketTransform.TryGet(null, out GamePacketTransform found), "nothing installed");
			LogAssert.IsNull(found);
		}
	}
}
