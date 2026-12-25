using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using FishMMO.Server.Implementation;
using FishMMO.Server.Implementation.World.SceneServer.LoadHarness;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Transports;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The lanes of a split server read what their clients sent at once (<see cref="NetworkLanes.IsReadingShared"/>): only
	/// plain state leaves the main thread, and nothing a client sent is lost, doubled or put out of order by it.
	/// </summary>
	[TestFixture]
	public class LaneReceiveTests
	{
		private const int Lanes = 3;
		private const int ClientsPerLane = 2;
		private const float FrameMilliseconds = 17f;

		private sealed class ClientLoop : INetworkLoopStepProvider
		{
			private readonly NetworkLoopStepDriver driver = new NetworkLoopStepDriver();
			public bool IsStarted { get; private set; }
			public bool IsTickFrame => driver.IsTickFrame;
			public void Initialize(NetworkLoopManager manager) => driver.Initialize(manager, 1000f / manager.TickRate);
			public void OnTickRateChanged(NetworkLoopManager manager) => Initialize(manager);
			public void Start() => IsStarted = true;
			public void Stop() => IsStarted = false;
			public void Return() { }

			public void Run(float milliseconds)
			{
				if (IsStarted)
				{
					driver.AdvanceEarly(milliseconds, true);
					driver.AdvanceLate(milliseconds, true);
				}
			}
		}

		private sealed class Client
		{
			public int Lane;
			public ClientLoop Loop;
			public CoreManager CoreManager;
			public HarnessTransport Transport;

			public void Send(Channel channel, int number)
			{
				Assert.IsTrue(CoreManager.TransportManager.TryGetServerConnection(out Connection server));
				server.SendMessage(channel, new LoginQueuePositionBroadcast { QueuePosition = number });
			}
		}

		private readonly List<Client> clients = new List<Client>();
		private readonly List<Connection> connected = new List<Connection>();
		private readonly List<(Channel Channel, int Number, bool Beside)> received = new List<(Channel, int, bool)>();
		private readonly List<string> wrong = new List<string>();
		private CoreManager[] managers;
		private NetworkLaneLoop loop;
		private int main, left, sharedFrom;

		[SetUp]
		public void SetUp()
		{
			main = Thread.CurrentThread.ManagedThreadId;
			left = 0;
			sharedFrom = NetworkLanes.SharedFrom;
			NetworkLanes.SharedFrom = 1;
			managers = new CoreManager[Lanes];
			for (int i = 0; i < Lanes; i++)
			{
				managers[i] = NucleusStandIns.IdleCoreManager();
			}
			NetworkLanes.SplitForTests(managers);
			Assume.That(NetworkLanes.CanReceiveShared, "an unedited Nucleus-Quic is read lane after lane");
			loop = new NetworkLaneLoop(20u, Lanes - 1);
			for (int i = 0; i < Lanes; i++)
			{
				loop.Add(managers[i]);
				HarnessHub hub = new HarnessHub();
				managers[i].ServerManager.ClientAuthenticated += connection => OnMain("arrival", () => connected.Add(connection));
				managers[i].ServerManager.ClientDisconnecting += connection => OnMain("departure", () => left++);
				managers[i].MessageManager.RegisterMessageHandler<LoginQueuePositionBroadcast>(OnMessage);
				HarnessTransport transport = Transport(managers[i], hub);
				transport.ConnectAsync(NetworkRole.Server).GetAwaiter().GetResult();
				for (int c = 0; c < ClientsPerLane; c++)
				{
					Client client = new Client { Lane = i, Loop = new ClientLoop() };
					client.CoreManager = new CoreManager(20u, client.Loop);
					client.Transport = Transport(client.CoreManager, hub);
					client.Transport.Link = new HarnessLink { Number = clients.Count };
					client.Transport.ConnectAsync(NetworkRole.Client).GetAwaiter().GetResult();
					clients.Add(client);
				}
			}
			Frames(400, () => connected.Count == clients.Count && connected.All(connection => connection.CanReceiveState));
			Assert.AreEqual(clients.Count, connected.Count);
			for (int i = 0; i < Lanes; i++)
			{
				Assert.IsTrue(NetworkLanes.IsLaneSettled(i));
			}
		}

		[TearDown]
		public void TearDown()
		{
			foreach (Client client in clients)
			{
				client.CoreManager.Deinitialize();
			}
			clients.Clear();
			connected.Clear();
			received.Clear();
			wrong.Clear();
			loop.Dispose();
			NetworkLanes.Reset();
			NetworkLanes.SharedFrom = sharedFrom;
			foreach (CoreManager manager in managers)
			{
				manager.Deinitialize();
			}
		}

		private static HarnessTransport Transport(CoreManager coreManager, HarnessHub hub)
		{
			HarnessTransport transport = (HarnessTransport)coreManager.TransportManager.AddTransportAsync<HarnessTransport>().GetAwaiter().GetResult();
			transport.Hub = hub;
			return transport;
		}

		private void OnMain(string what, Action then)
		{
			lock (wrong)
			{
				if (NetworkLanes.InParallelStep || Thread.CurrentThread.ManagedThreadId != main)
				{
					wrong.Add(what + " told beside other lanes");
				}
				then();
			}
		}

		private void OnMessage(in MessageContext context, LoginQueuePositionBroadcast message)
		{
			lock (received)
			{
				received.Add((context.Channel, message.QueuePosition, NetworkLanes.InParallelStep));
			}
		}

		private void Frames(int count, Func<bool> until = null)
		{
			for (int i = 0; i < count && (until == null || !until()); i++)
			{
				loop.Early(FrameMilliseconds);
				loop.Late(FrameMilliseconds);
				foreach (Client client in clients)
				{
					client.Loop.Run(FrameMilliseconds);
				}
				// The round trip is measured on the wall clock, and a client is streamed to only once it is known.
				Thread.Sleep(1);
			}
		}

		[Test]
		public void ReliableMessages_ComeOnTheMainThread_OnceEach_InOrder()
		{
			const int Each = 40;
			for (int n = 0; n < Each; n++)
			{
				for (int c = 0; c < clients.Count; c++)
				{
					clients[c].Send(Channel.Reliable, c * 1000 + n);
				}
				if (n % 3 == 0)
				{
					Frames(1);
				}
			}
			Frames(20);
			Assert.AreEqual(Each * clients.Count, received.Count);
			Assert.IsFalse(received.Any(one => one.Beside), "a message runs the game's code, so it waits for the main thread");
			for (int c = 0; c < clients.Count; c++)
			{
				CollectionAssert.AreEqual(Enumerable.Range(c * 1000, Each), received.Where(one => one.Number / 1000 == c).Select(one => one.Number), $"client {c}");
			}
		}

		[Test]
		public void PlainState_IsReadBesideTheOtherLanes_AndTheFirstLaneOnTheMainThread()
		{
			for (int c = 0; c < clients.Count; c++)
			{
				clients[c].Send(Channel.Unreliable, c);
			}
			Frames(20);
			Assert.AreEqual(clients.Count, received.Count);
			foreach ((Channel channel, int number, bool beside) in received)
			{
				Assert.AreEqual(Channel.Unreliable, channel);
				Assert.AreEqual(clients[number].Lane != 0, beside, $"client {number}");
			}
			received.Clear();
			NetworkLanes.SharedFrom = clients.Count + 1;
			for (int c = 0; c < clients.Count; c++)
			{
				clients[c].Send(Channel.Unreliable, c);
			}
			Frames(20);
			Assert.AreEqual(clients.Count, received.Count);
			Assert.IsFalse(received.Any(one => one.Beside), "too few to share");
		}

		[Test]
		public void Departures_AreToldOnTheMainThread_WhetherTheClientLeavesOrIsKicked()
		{
			clients[^1].Transport.DisconnectAsync(NetworkRole.Client).GetAwaiter().GetResult();
			clients.RemoveAt(clients.Count - 1);
			Frames(200, () => left == 1);
			Assert.AreEqual(1, left, "it left");
			Connection kicked = connected.First(connection => connection.CoreManager == managers[1]);
			kicked.Kick();
			Assert.IsFalse(NetworkLanes.IsLaneSettled(1));
			Frames(400, () => left == 2);
			Assert.AreEqual(2, left, "it was removed");
			CollectionAssert.IsEmpty(wrong);
		}
	}
}
