using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// An in-process transport for the connected load harness (<c>/admin simulate &lt;count&gt; connected</c>): each
	/// connection it raises is a real FishNet connection with no client behind it. The server writes to it exactly as to a
	/// player's (bundles, splits, reliable and unreliable channels); this transport counts the bytes and drops them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Added to the server's Multipass at run time (<see cref="Multipass.AddTransport"/>), so its connections get Multipass
	/// ids from the same pool as real players' and can never collide with one. It reports the MTU of Multipass's first
	/// transport, the one every real player's bundles are cut to.
	/// </para>
	/// <para>
	/// Stops are raised from <see cref="IterateIncoming"/>, as a socket transport raises them, never inside the call that
	/// asked for them: FishNet kicks from inside its own loops over the connections.
	/// </para>
	/// </remarks>
	public sealed class LoadHarnessTransport : Transport
	{
		private int transportIndex = -1;
		private int nextConnectionId;
		private int mtu = 1024;
		private readonly HashSet<int> live = new HashSet<int>();
		private readonly List<int> pendingStops = new List<int>();

		/// <summary>Bytes and segments the server handed this transport for its connections, since it was added.</summary>
		public long BytesSent { get; private set; }
		public long SegmentsSent { get; private set; }

		/// <summary>Connections open now.</summary>
		public int Count => live.Count;

		/// <summary>True while a closed connection's stop has not reached FishNet yet: it still counts as in its scene.</summary>
		public bool StopsPending => pendingStops.Count > 0;

		/// <summary>This transport's index in Multipass, or -1 before it is added.</summary>
		public int Index => transportIndex;

		public override event Action<ClientConnectionStateArgs> OnClientConnectionState;
		public override event Action<ServerConnectionStateArgs> OnServerConnectionState;
		public override event Action<RemoteConnectionStateArgs> OnRemoteConnectionState;
		public override event Action<ClientReceivedDataArgs> OnClientReceivedData;
		public override event Action<ServerReceivedDataArgs> OnServerReceivedData;

		/// <summary>
		/// Finds the server's Multipass and adds a harness transport to it, or returns the one already added. Null when
		/// the server does not run Multipass.
		/// </summary>
		public static LoadHarnessTransport Attach(NetworkManager networkManager)
		{
			Multipass multipass = networkManager != null ? networkManager.TransportManager.GetTransport<Multipass>() : null;
			if (multipass == null)
			{
				return null;
			}
			if (!multipass.TryGetComponent(out LoadHarnessTransport harness))
			{
				harness = multipass.gameObject.AddComponent<LoadHarnessTransport>();
			}
			if (harness.transportIndex < 0)
			{
				harness.mtu = multipass.GetMTU((byte)Channel.Reliable);
				harness.transportIndex = multipass.AddTransport(harness);
			}
			return harness.transportIndex >= 0 ? harness : null;
		}

		public override void Initialize(NetworkManager networkManager, int transportIndex)
		{
			base.Initialize(networkManager, transportIndex);
			this.transportIndex = transportIndex;
		}

		/// <summary>Opens a connection: FishNet makes its NetworkConnection before this returns. Returns its id here.</summary>
		public int Connect()
		{
			int id = nextConnectionId++;
			live.Add(id);
			HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Started, id, transportIndex));
			return id;
		}

		/// <summary>Closes a connection; FishNet hears of it on the next incoming pass.</summary>
		public void Disconnect(int id)
		{
			if (live.Remove(id))
			{
				pendingStops.Add(id);
			}
		}

		public override void IterateIncoming(bool asServer)
		{
			if (!asServer || pendingStops.Count == 0)
			{
				return;
			}
			for (int i = 0; i < pendingStops.Count; ++i)
			{
				HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Stopped, pendingStops[i], transportIndex));
			}
			pendingStops.Clear();
		}

		public override void IterateOutgoing(bool asServer) { }

		public override void SendToClient(byte channelId, ArraySegment<byte> segment, int connectionId)
		{
			if (live.Contains(connectionId))
			{
				BytesSent += segment.Count;
				SegmentsSent++;
			}
		}

		public override void SendToServer(byte channelId, ArraySegment<byte> segment) { }

		public override string GetConnectionAddress(int connectionId) => "127.0.0.1";

		public override LocalConnectionState GetConnectionState(bool server) => server ? LocalConnectionState.Started : LocalConnectionState.Stopped;

		public override RemoteConnectionState GetConnectionState(int connectionId) =>
			live.Contains(connectionId) ? RemoteConnectionState.Started : RemoteConnectionState.Stopped;

		public override void HandleClientConnectionState(ClientConnectionStateArgs connectionStateArgs) => OnClientConnectionState?.Invoke(connectionStateArgs);
		public override void HandleServerConnectionState(ServerConnectionStateArgs connectionStateArgs) => OnServerConnectionState?.Invoke(connectionStateArgs);
		public override void HandleRemoteConnectionState(RemoteConnectionStateArgs connectionStateArgs) => OnRemoteConnectionState?.Invoke(connectionStateArgs);
		public override void HandleClientReceivedDataArgs(ClientReceivedDataArgs receivedDataArgs) => OnClientReceivedData?.Invoke(receivedDataArgs);
		public override void HandleServerReceivedDataArgs(ServerReceivedDataArgs receivedDataArgs) => OnServerReceivedData?.Invoke(receivedDataArgs);

		public override bool StartConnection(bool server) => server;

		public override bool StopConnection(bool server)
		{
			if (!server)
			{
				return false;
			}
			foreach (int id in live)
			{
				pendingStops.Add(id);
			}
			live.Clear();
			return true;
		}

		public override bool StopConnection(int connectionId, bool immediately)
		{
			Disconnect(connectionId);
			return true;
		}

		public override void Shutdown() => StopConnection(true);

		public override int GetMTU(byte channel) => mtu;

		public override int GetMaximumClients() => int.MaxValue;
		public override void SetMaximumClients(int value) { }
		public override void SetClientAddress(string address) { }
		public override void SetServerBindAddress(string address, IPAddressType addressType) { }
		public override void SetPort(ushort port) { }
	}
}
