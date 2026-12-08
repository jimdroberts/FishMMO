#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishNet.Transporting;

namespace FishMMO.TestHarness
{
	/// <summary>
	/// A transport with no network behind it: the server writes to its connections as to players', and what it wrote is kept
	/// as one hash and byte count per connection and tick (<see cref="Sent"/>).
	/// </summary>
	public sealed class RecordingTransport : Transport
	{
		/// <summary>What one connection was sent in one tick: every segment's channel and bytes, in order.</summary>
		public struct TickBytes
		{
			public uint Tick;
			public int Bytes;
			public int Segments;
			public ulong Hash;
		}

		/// <summary>The tick <see cref="SendToClient"/> files under; the replay sets it before each tick.</summary>
		public uint CurrentTick;

		/// <summary>Each connection's record, by the order the connections were opened.</summary>
		public readonly List<List<TickBytes>> Sent = new List<List<TickBytes>>();

		/// <summary>When set, the raw segments of this tick are kept in <see cref="Kept"/>: (connection, channel, bytes).</summary>
		public uint KeepTick = uint.MaxValue;
		public readonly List<(int Connection, byte Channel, byte[] Bytes)> Kept = new List<(int, byte, byte[])>();

		private readonly HashSet<int> live = new HashSet<int>();
		private readonly List<int> stopping = new List<int>();
		private bool started;

		public override event Action<ClientConnectionStateArgs> OnClientConnectionState;
		public override event Action<ServerConnectionStateArgs> OnServerConnectionState;
		public override event Action<RemoteConnectionStateArgs> OnRemoteConnectionState;
		public override event Action<ClientReceivedDataArgs> OnClientReceivedData;
		public override event Action<ServerReceivedDataArgs> OnServerReceivedData;

		/// <summary>Opens a connection; FishNet makes its NetworkConnection before this returns.</summary>
		public int Connect()
		{
			int id = Sent.Count;
			Sent.Add(new List<TickBytes>());
			live.Add(id);
			HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Started, id, Index));
			return id;
		}

		public override void SendToClient(byte channelId, ArraySegment<byte> segment, int connectionId)
		{
			if (!live.Contains(connectionId))
			{
				return;
			}
			List<TickBytes> record = Sent[connectionId];
			if (record.Count == 0 || record[record.Count - 1].Tick != CurrentTick)
			{
				record.Add(new TickBytes { Tick = CurrentTick, Hash = 14695981039346656037UL });
			}
			TickBytes tick = record[record.Count - 1];
			tick.Bytes += segment.Count;
			tick.Segments++;
			ulong hash = (tick.Hash ^ channelId) * 1099511628211UL;
			for (int i = 0; i < segment.Count; i++)
			{
				hash = (hash ^ segment.Array[segment.Offset + i]) * 1099511628211UL;
			}
			tick.Hash = hash;
			record[record.Count - 1] = tick;
			if (CurrentTick == KeepTick)
			{
				Kept.Add((connectionId, channelId, segment.ToArray()));
			}
		}

		public override void IterateIncoming(bool asServer)
		{
			if (!asServer || stopping.Count == 0)
			{
				return;
			}
			int[] stopped = stopping.ToArray();
			stopping.Clear();
			foreach (int id in stopped)
			{
				HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Stopped, id, Index));
			}
		}

		public override bool StartConnection(bool server)
		{
			if (!server || started)
			{
				return false;
			}
			HandleServerConnectionState(new ServerConnectionStateArgs(LocalConnectionState.Starting, Index));
			started = true;
			HandleServerConnectionState(new ServerConnectionStateArgs(LocalConnectionState.Started, Index));
			return true;
		}

		public override bool StopConnection(bool server)
		{
			if (!server || !started)
			{
				return false;
			}
			live.Clear();
			stopping.Clear();
			started = false;
			HandleServerConnectionState(new ServerConnectionStateArgs(LocalConnectionState.Stopped, Index));
			return true;
		}

		public override bool StopConnection(int connectionId, bool immediately)
		{
			if (live.Remove(connectionId))
			{
				stopping.Add(connectionId);
			}
			return true;
		}

		public override LocalConnectionState GetConnectionState(bool server) =>
			server && started ? LocalConnectionState.Started : LocalConnectionState.Stopped;
		public override RemoteConnectionState GetConnectionState(int connectionId) =>
			live.Contains(connectionId) ? RemoteConnectionState.Started : RemoteConnectionState.Stopped;
		public override string GetConnectionAddress(int connectionId) => "127.0.0.1";
		public override void IterateOutgoing(bool asServer) { }
		public override void SendToServer(byte channelId, ArraySegment<byte> segment) { }
		public override void HandleClientConnectionState(ClientConnectionStateArgs args) => OnClientConnectionState?.Invoke(args);
		public override void HandleServerConnectionState(ServerConnectionStateArgs args) => OnServerConnectionState?.Invoke(args);
		public override void HandleRemoteConnectionState(RemoteConnectionStateArgs args) => OnRemoteConnectionState?.Invoke(args);
		public override void HandleClientReceivedDataArgs(ClientReceivedDataArgs args) => OnClientReceivedData?.Invoke(args);
		public override void HandleServerReceivedDataArgs(ServerReceivedDataArgs args) => OnServerReceivedData?.Invoke(args);
		public override void Shutdown() => StopConnection(true);
		public override int GetMTU(byte channel) => 1024;
		public override int GetMaximumClients() => int.MaxValue;
		public override void SetMaximumClients(int value) { }
		public override void SetClientAddress(string address) { }
		public override void SetServerBindAddress(string address, IPAddressType addressType) { }
		public override void SetPort(ushort port) { }
	}
}
#endif
