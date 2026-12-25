using System;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Transports;
using Nucleus.Packets;
using Nucleus.Transports;

namespace FishMMO.Shared
{
	/// <summary>
	/// Totals of every packet a <see cref="GamePacketTransform"/> has seen in one direction since it was installed.
	/// </summary>
	public struct PacketTrafficTotals
	{
		/// <summary>Packets.</summary>
		public long Packets;
		/// <summary>Packets on the reliable channel.</summary>
		public long ReliablePackets;
		/// <summary>The packets' bytes as the network engine built them (sent) or reads them (received): before compression.</summary>
		public long GameBytes;
		/// <summary>The packets' bytes as the transport carries them: after compression.</summary>
		public long TransportBytes;

		/// <summary>Adds another transform's totals to these.</summary>
		public void Add(in PacketTrafficTotals other)
		{
			Packets += other.Packets;
			ReliablePackets += other.ReliablePackets;
			GameBytes += other.GameBytes;
			TransportBytes += other.TransportBytes;
		}
	}

	/// <summary>
	/// Watches every packet a <see cref="GamePacketTransform"/> passes, on the thread that sends or reads it. Keep it cheap and
	/// allocation-free: it runs once per packet. An observer of several lanes (<see cref="NetworkLanes"/>) is called by several
	/// threads at once, and takes a lock of its own.
	/// </summary>
	public interface IPacketObserver
	{
		/// <summary>One packet passed.</summary>
		/// <param name="connection">The peer the packet is addressed to, or was received from.</param>
		/// <param name="channel">The channel it travels on.</param>
		/// <param name="outbound">True for a packet this peer sends.</param>
		/// <param name="gameBytes">The packet as the network engine built it or reads it: before compression.</param>
		/// <param name="transportByteCount">The packet's length as the transport carries it: after compression.</param>
		void OnPacket(Connection connection, Channel channel, bool outbound, ReadOnlySpan<byte> gameBytes, int transportByteCount);
	}

	/// <summary>
	/// FishMMO's packet transform: every packet between the game client and a server passes through it, on both peers.
	/// It applies <see cref="PacketCompression"/> when the build has trained tables, and counts the packets either way, for
	/// the client's network statistics overlay and the servers' traffic tools.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Installed before any connection, on every peer of a build.</b> <see cref="TryInstall"/> sets it as the transport
	/// manager's <see cref="TransportManager.PacketTransform"/>; the servers install it before they listen and the client
	/// before its first connect. Whether it compresses is decided once, from <see cref="PacketCompression.Available"/>, so a
	/// client and the servers built with it always agree. Without trained tables it passes every packet through unchanged
	/// and only counts.
	/// </para>
	/// <para>
	/// <b>An engine edition without packet transforms</b> takes no transform: <see cref="TryInstall"/> then returns null,
	/// nothing is compressed or counted, and every packet goes out as the engine built it, on both peers alike.
	/// </para>
	/// <para>
	/// <b>A packet that does not decompress</b> (another build, damage, or a stray sender) is dropped, and counted in
	/// <see cref="RejectedPackets"/>.
	/// </para>
	/// <para>
	/// Not thread-safe: the network engine calls a transform only from its network loop, as it does the observers here. Each
	/// lane of a split server has a transform of its own.
	/// </para>
	/// </remarks>
	public sealed class GamePacketTransform : IPacketTransform
	{
		/// <summary>The most observers watched at once; more is a leak.</summary>
		private const int MaximumObservers = 8;

		private readonly bool isServer;
		private readonly HuffmanCode outboundCode;
		private readonly HuffmanCode inboundCode;
		private readonly IPacketObserver[] observers = new IPacketObserver[MaximumObservers];
		private int observerCount;
		private PacketTrafficTotals sent;
		private PacketTrafficTotals received;

		private GamePacketTransform(bool isServer, bool compressing)
		{
			this.isServer = isServer;
			Compressing = compressing;
			if (compressing)
			{
				outboundCode = isServer ? PacketCompression.ToClients : PacketCompression.ToServer;
				inboundCode = isServer ? PacketCompression.ToServer : PacketCompression.ToClients;
			}
		}

		/// <summary>True on a server's transform, false on the client's.</summary>
		public bool IsServer => isServer;

		/// <summary>True when packets are compressed with the build's trained tables; false when they pass unchanged.</summary>
		public bool Compressing { get; }

		/// <summary>Every packet sent since the transform was installed.</summary>
		public PacketTrafficTotals Sent => sent;

		/// <summary>Every packet received since the transform was installed, rejected ones excluded.</summary>
		public PacketTrafficTotals Received => received;

		/// <summary>Received packets dropped because they did not decompress.</summary>
		public long RejectedPackets { get; private set; }

		/// <summary>
		/// Installs a transform on <paramref name="transportManager"/>, or returns the one already installed. Call it before the
		/// transport starts.
		/// </summary>
		/// <param name="transportManager">The peer's transport manager.</param>
		/// <param name="isServer">True on a server, false on the game client: it picks which table codes which direction.</param>
		/// <param name="reason">Why nothing was installed, or null.</param>
		/// <returns>The installed transform, or null when the transport manager holds another transform or takes none.</returns>
		public static GamePacketTransform TryInstall(TransportManager transportManager, bool isServer, out string reason)
		{
			reason = null;
			if (transportManager == null)
			{
				reason = "there is no transport manager";
				return null;
			}
			IPacketTransform current = transportManager.PacketTransform;
			if (current is GamePacketTransform installed)
			{
				return installed;
			}
			if (current != null)
			{
				reason = $"the transport manager already runs another packet transform ({current.GetType().Name})";
				return null;
			}
			GamePacketTransform transform = new GamePacketTransform(isServer, PacketCompression.Available);
			transportManager.PacketTransform = transform;
			if (transportManager.PacketTransform != transform)
			{
				reason = "this engine edition does not run packet transforms";
				return null;
			}
			return transform;
		}

		/// <summary>The transform installed on <paramref name="transportManager"/>, if any.</summary>
		public static bool TryGet(TransportManager transportManager, out GamePacketTransform transform)
		{
			transform = transportManager?.PacketTransform as GamePacketTransform;
			return transform != null;
		}

		/// <summary>
		/// The totals over every CoreManager of this server (<see cref="NetworkLanes.Managers"/>). False when none runs a transform.
		/// </summary>
		public static bool TryGetTotals(CoreManager coreManager, out PacketTrafficTotals sent, out PacketTrafficTotals received, out bool compressing)
		{
			sent = default;
			received = default;
			compressing = false;
			bool any = false;
			foreach (CoreManager manager in NetworkLanes.Managers(coreManager))
			{
				if (TryGet(manager.TransportManager, out GamePacketTransform transform))
				{
					sent.Add(transform.Sent);
					received.Add(transform.Received);
					compressing |= transform.Compressing;
					any = true;
				}
			}
			return any;
		}

		/// <summary>Starts calling <paramref name="observer"/> for every packet. False when it is already watching or the slots are full.</summary>
		public bool AddObserver(IPacketObserver observer)
		{
			if (observer == null || observerCount >= MaximumObservers)
			{
				return false;
			}
			for (int i = 0; i < observerCount; ++i)
			{
				if (observers[i] == observer)
				{
					return false;
				}
			}
			observers[observerCount++] = observer;
			return true;
		}

		/// <summary>Stops calling <paramref name="observer"/>. False when it was not watching.</summary>
		public bool RemoveObserver(IPacketObserver observer)
		{
			for (int i = 0; i < observerCount; ++i)
			{
				if (observers[i] == observer)
				{
					observers[i] = observers[--observerCount];
					observers[observerCount] = null;
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// The most bytes a packet grows or shrinks by: <see cref="PacketCompression.MaximumShrink"/> while compressing (the
		/// engine withholds it from every packet it builds), none while passing packets through.
		/// </summary>
		public uint ReservedBytes => Compressing ? (uint)PacketCompression.MaximumShrink : 0u;

		/// <inheritdoc/>
		public bool TryTransform(PacketTransformDirection packetTransformDirection, Connection connection, Channel channel, ReadOnlySpan<byte> source, Span<byte> destination, out int writtenByteCount)
		{
			bool outbound = packetTransformDirection == PacketTransformDirection.Outbound;
			ReadOnlySpan<byte> gameBytes;
			if (!Compressing)
			{
				source.CopyTo(destination);
				writtenByteCount = source.Length;
				gameBytes = source;
			}
			else if (outbound)
			{
				writtenByteCount = PacketCompression.Compress(outboundCode, source, destination, PacketCompression.MaximumShrink);
				gameBytes = source;
			}
			else
			{
				int length = PacketCompression.Decompress(inboundCode, source, destination);
				if (length < 0)
				{
					RejectedPackets++;
					writtenByteCount = 0;
					return false;
				}
				writtenByteCount = length;
				gameBytes = destination.Slice(0, length);
			}

			int transportByteCount = outbound ? writtenByteCount : source.Length;
			ref PacketTrafficTotals totals = ref outbound ? ref sent : ref received;
			totals.Packets++;
			if (channel == Channel.Reliable)
			{
				totals.ReliablePackets++;
			}
			totals.GameBytes += gameBytes.Length;
			totals.TransportBytes += transportByteCount;
			for (int i = 0; i < observerCount; ++i)
			{
				observers[i].OnPacket(connection, channel, outbound, gameBytes, transportByteCount);
			}
			return true;
		}
	}
}
