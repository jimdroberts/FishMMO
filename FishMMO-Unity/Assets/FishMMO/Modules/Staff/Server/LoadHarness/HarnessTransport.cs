using CodeBoost.Performance;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Packets;
using Nucleus.Transports;
using Nucleus.Transports.Sockets;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FishMMO.Server.Implementation.World.SceneServer.LoadHarness
{
	/// <summary>One simulated client's link to the server in the same process: a queue each way, written by one side's thread and read by the other's.</summary>
	public sealed class HarnessLink
	{
		internal readonly ConcurrentQueue<(ArraySegment<byte> Payload, Channel Channel)> ToServer = new ConcurrentQueue<(ArraySegment<byte>, Channel)>();
		internal readonly ConcurrentQueue<(ArraySegment<byte> Payload, Channel Channel)> ToClient = new ConcurrentQueue<(ArraySegment<byte>, Channel)>();
		/// <summary>Either side has left.</summary>
		internal volatile bool Closed;
		/// <summary>The number the harness gave this client, and the remote address its connection shows.</summary>
		public int Number;
	}

	/// <summary>Where simulated clients meet the server: the server's transport takes joining links from it.</summary>
	public sealed class HarnessHub
	{
		internal readonly ConcurrentQueue<HarnessLink> Joining = new ConcurrentQueue<HarnessLink>();
	}

	/// <summary>
	/// The transport of the connected load test: simulated clients in the server's own process, over memory. Nothing outside
	/// the process can reach it. The engine sees ordinary remote clients on it.
	/// </summary>
	public sealed class HarnessTransport : SocketPairTransport<HarnessServerSocket, HarnessClientSocket>
	{
		public HarnessHub Hub;
		/// <summary>A client's link. Set before it connects.</summary>
		public HarnessLink Link;

		public override bool IsOfflineTransport() => false;
	}

	public sealed class HarnessServerSocket : CommonSocket
	{
		private readonly DelayedUInt32Pool socketIds = new DelayedUInt32Pool(isOwnTimerEnabled: false);
		private readonly Dictionary<Connection, HarnessLink> links = new Dictionary<Connection, HarnessLink>();
		/// <summary>The same connections in a list, so each pass walks them without a dictionary enumerator.</summary>
		private readonly List<Connection> connections = new List<Connection>();
		private readonly List<Connection> departed = new List<Connection>();
		/// <summary>Packets read beside other lanes that the main thread must handle (<see cref="NetworkLanes.ReceivesStateOnly"/>).</summary>
		private readonly List<IncomingPacket> kept = new List<IncomingPacket>();

		public override bool IsServer { get; protected set; } = true;
		public override bool IsEmulated { get; protected set; } = false;

		public override void Initialize(Transport transport)
		{
			base.Initialize(transport);
			InitializeConnection();
			socketIds.OnRent();
			socketIds.Initialize(returnDelayMinutes: 5, firstRentedValue: Connection.UnsetId + 1);
		}

		protected override void SweepIdPools() => socketIds.Sweep();

		protected override Task<ConnectionStateChangeResult> ConnectAsync() =>
			GetResultTask(TryDriveLocalStateTo(NetworkRole.Server, LocalConnectionState.Connected) ? ConnectionStateChangeResult.Success : ConnectionStateChangeResult.UnspecifiedError);

		protected override Task<ConnectionStateChangeResult> DisconnectAsync()
		{
			while (connections.Count > 0 && TransportManager != null)
			{
				Connection connection = connections[connections.Count - 1];
				links[connection].Closed = true;
				Forget(connection);
			}
			return GetResultTask(TransportManager == null || TryDriveLocalStateTo(NetworkRole.Server, LocalConnectionState.Disconnected) ? ConnectionStateChangeResult.Success : ConnectionStateChangeResult.UnspecifiedError);
		}

		protected override Task<ConnectionStateChangeResult> DisconnectRemoteClientAsync(Connection connection)
		{
			if (connection == null || !links.TryGetValue(connection, out HarnessLink link))
			{
				return GetResultTask(ConnectionStateChangeResult.InvalidConnection);
			}
			// Read as gone at the next receive, which tells the engine.
			link.Closed = true;
			return GetResultTask(ConnectionStateChangeResult.Success);
		}

		protected override void SendPacket(OutgoingPacket packet)
		{
			if (packet.Receiver == null || !links.TryGetValue(packet.Receiver, out HarnessLink link) || link.Closed)
			{
				Nucleus.Managers.Transports.TransportManager.NotifyPacketFailed(packet);
				return;
			}
			link.ToClient.Enqueue((CopyIntoOwnedPayload(packet.Payload, out _), packet.Channel));
			Nucleus.Managers.Transports.TransportManager.NotifyPacketOffloaded(packet);
		}

		protected override void ReceivePackets(ref List<IncomingPacket> received)
		{
			if (State != LocalConnectionState.Connected)
			{
				return;
			}
			HarnessHub hub = ((HarnessTransport)Transport).Hub;
			bool isStateOnly = NetworkLanes.ReceivesStateOnly;
			if (isStateOnly)
			{
				ReceiveState(received);
				if (departed.Count > 0 || kept.Count > 0 || (hub != null && !hub.Joining.IsEmpty))
				{
					NetworkLanes.NoteKept();
				}
				return;
			}
			received.AddRange(kept);
			kept.Clear();
			// Told a pass after they were read: what they sent before leaving is read by the engine after this returns.
			for (int i = 0; i < departed.Count; ++i)
			{
				Forget(departed[i]);
			}
			departed.Clear();
			while (hub != null && hub.Joining.TryDequeue(out HarnessLink joining))
			{
				Admit(joining);
			}
			for (int i = 0; i < connections.Count; ++i)
			{
				Connection connection = connections[i];
				HarnessLink link = links[connection];
				while (link.ToServer.TryDequeue(out (ArraySegment<byte> Payload, Channel Channel) packet))
				{
					received.Add(new IncomingPacket(packet.Payload, packet.Channel, connection));
				}
				if (link.Closed)
				{
					departed.Add(connection);
				}
			}
		}

		/// <summary>Reads what the clients sent beside the other lanes, and keeps what is not plain state.</summary>
		private void ReceiveState(List<IncomingPacket> received)
		{
			for (int i = 0; i < connections.Count; ++i)
			{
				Connection connection = connections[i];
				HarnessLink link = links[connection];
				// Leaves on the main thread, with whatever is still in its queue.
				if (link.Closed)
				{
					NetworkLanes.NoteKept();
					continue;
				}
				while (link.ToServer.TryDequeue(out (ArraySegment<byte> Payload, Channel Channel) packet))
				{
					(NetworkLanes.IsPlainState(connection, packet.Channel) ? received : kept).Add(new IncomingPacket(packet.Payload, packet.Channel, connection));
				}
			}
		}

		/// <summary>The number of the simulated client behind <paramref name="connection"/>, when it is one.</summary>
		public bool TryGetNumber(Connection connection, out int number)
		{
			if (links.TryGetValue(connection, out HarnessLink link))
			{
				number = link.Number;
				return true;
			}
			number = 0;
			return false;
		}

		private void Admit(HarnessLink link)
		{
			if (!socketIds.EnsureRent(out uint socketId))
			{
				link.Closed = true;
				return;
			}
			Connection connection = ResettableObjectPool<Connection>.Rent();
			connection.Initialize(socketId, isEmulated: false, Transport, remoteAddress: "harness-" + link.Number.ToString(System.Globalization.CultureInfo.InvariantCulture));
			links[connection] = link;
			connections.Add(connection);
			if (TransportManager.SetRemoteConnectionStateAsConnected(socketId, connection) == ConnectionStateChangeResult.Success)
			{
				return;
			}
			link.Closed = true;
			links.Remove(connection);
			connections.Remove(connection);
			socketIds.ReturnUnsafe(socketId);
			ResettableObjectPool<Connection>.Return(connection);
		}

		private void Forget(Connection connection)
		{
			if (!links.Remove(connection))
			{
				return;
			}
			connections.Remove(connection);
			uint socketId = connection.SocketId;
			if (SetRemoteConnectionStateAsDisconnected(connection) == ConnectionStateChangeResult.Success && TransportManager != null)
			{
				socketIds.ReturnUnsafe(socketId);
			}
		}

		public override void OnReturn()
		{
			socketIds.OnReturn();
			links.Clear();
			connections.Clear();
			departed.Clear();
			kept.Clear();
			base.OnReturn();
		}
	}

	public sealed class HarnessClientSocket : CommonSocket
	{
		private HarnessLink link;
		private Connection serverConnection;

		public override bool IsServer { get; protected set; } = false;
		public override bool IsEmulated { get; protected set; } = false;

		public override void Initialize(Transport transport)
		{
			base.Initialize(transport);
			InitializeConnection();
		}

		protected override Task<ConnectionStateChangeResult> ConnectAsync()
		{
			HarnessTransport transport = (HarnessTransport)Transport;
			serverConnection = transport.ServerSocket.Connection;
			link = transport.Link;
			transport.Hub.Joining.Enqueue(link);
			return GetResultTask(TryDriveLocalStateTo(NetworkRole.Client, LocalConnectionState.Connected) ? ConnectionStateChangeResult.Success : ConnectionStateChangeResult.UnspecifiedError);
		}

		protected override Task<ConnectionStateChangeResult> DisconnectAsync()
		{
			if (link == null)
			{
				return GetResultTask(ConnectionStateChangeResult.AlreadyInState);
			}
			link.Closed = true;
			link = null;
			return GetResultTask(TryDriveLocalStateTo(NetworkRole.Client, LocalConnectionState.Disconnected) ? ConnectionStateChangeResult.Success : ConnectionStateChangeResult.UnspecifiedError);
		}

		protected override void SendPacket(OutgoingPacket packet)
		{
			if (link == null || link.Closed)
			{
				Nucleus.Managers.Transports.TransportManager.NotifyPacketFailed(packet);
				return;
			}
			link.ToServer.Enqueue((CopyIntoOwnedPayload(packet.Payload, out _), packet.Channel));
			Nucleus.Managers.Transports.TransportManager.NotifyPacketOffloaded(packet);
		}

		protected override void ReceivePackets(ref List<IncomingPacket> received)
		{
			if (link == null || State != LocalConnectionState.Connected)
			{
				return;
			}
			while (link.ToClient.TryDequeue(out (ArraySegment<byte> Payload, Channel Channel) packet))
			{
				received.Add(new IncomingPacket(packet.Payload, packet.Channel, serverConnection));
			}
			if (link.Closed)
			{
				link = null;
				DeferLocalClientLinkDrop();
			}
		}

		public override void OnReturn()
		{
			link = null;
			serverConnection = null;
			base.OnReturn();
		}
	}
}
