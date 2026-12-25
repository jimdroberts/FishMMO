using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Managers.Server;
using Nucleus.Systems;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using FishMMO.Logging;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer.LoadHarness
{
	/// <summary>
	/// The clients of a connected load test (<c>/admin simulate ... linked</c>): real Nucleus clients in the server's own
	/// process, stepped on worker threads, so the main thread carries exactly what it carries for a remote player except the
	/// QUIC send and receive calls themselves.
	/// </summary>
	/// <remarks>
	/// The server keeps its own transport; this adds a second one that only this process can reach (<see cref="HarnessTransport"/>),
	/// and an authenticator in front of the server's that approves the clients of that transport and passes every other one on.
	/// </remarks>
	public sealed class HarnessClients
	{
		/// <summary>One client's way in: from joining to its character.</summary>
		private sealed class Joining
		{
			public HarnessLinkedClient Client;
			public Way Way;
			public uint SceneHandle;
			public Action<HarnessLinkedClient> Ready;
		}

		/// <summary>The clients' way into one CoreManager: the server's, or one lane of it (<see cref="NetworkLanes"/>).</summary>
		private sealed class Way
		{
			public CoreManager Server;
			public readonly HarnessHub Hub = new HarnessHub();
			public HarnessTransport Transport;

			public bool TryGetNumber(Connection connection, out int number)
			{
				number = 0;
				return Transport.ServerSocket != null && Transport.ServerSocket.TryGetNumber(connection, out number);
			}
		}

		private readonly CoreManager server;
		private readonly List<Way> ways = new List<Way>();
		private readonly Dictionary<int, Joining> joining = new Dictionary<int, Joining>();
		private readonly List<Worker> workers = new List<Worker>();
		private readonly SceneObjectsHidden sceneObjectsHidden;
		private readonly int freeThreads;
		private readonly CountdownEvent turnsLeft = new CountdownEvent(1);
		private volatile bool takesTurns;
		private int nextWorker;

		/// <summary>Clients stepped now.</summary>
		public int Count { get { int count = 0; foreach (Worker worker in workers) { count += worker.Count; } return count; } }

		/// <summary>Ticks the workers started late by more than a tick: the clients, not the server, fell behind.</summary>
		public long LateRounds { get { long late = 0; foreach (Worker worker in workers) { late += Interlocked.Read(ref worker.LateRounds); } return late; } }

		/// <summary>Exceptions the workers caught.</summary>
		public long Failures { get { long failures = 0; foreach (Worker worker in workers) { failures += Interlocked.Read(ref worker.Failures); } return failures; } }

		/// <param name="server">The server's first CoreManager.</param>
		/// <param name="authenticator">The server's own authenticator, for everyone else.</param>
		/// <param name="threads">Threads the clients share while they run beside the server.</param>
		/// <param name="turnThreads">Threads they share while they take turns with it, when the whole processor is theirs.</param>
		public HarnessClients(CoreManager server, IClientAuthenticator authenticator, int threads, int turnThreads)
		{
			this.server = server;
			freeThreads = threads;
			sceneObjectsHidden = new SceneObjectsHidden(this);
			HarnessAuthenticator harnessAuthenticator = new HarnessAuthenticator(this, authenticator);
			foreach (CoreManager coreManager in NetworkLanes.Managers(server))
			{
				Way way = new Way { Server = coreManager };
				way.Transport = (HarnessTransport)coreManager.TransportManager.AddTransportAsync<HarnessTransport>().GetAwaiter().GetResult();
				way.Transport.Hub = way.Hub;
				ways.Add(way);
			}
			foreach (Way way in ways)
			{
				way.Server.ServerManager.SetAuthenticator(harnessAuthenticator);
				way.Server.ServerManager.ClientAuthenticated += Server_OnClientAuthenticated;
				way.Server.SceneManager.ConnectionSceneLoadStateChanged += Server_OnSceneLoadStateChanged;
				way.Transport.ConnectAsync(NetworkRole.Server).GetAwaiter().GetResult();
			}
			for (int i = 0; i < Math.Max(threads, turnThreads); ++i)
			{
				workers.Add(new Worker(this, i, 1000f / server.NetworkLoopManager.TickRate));
			}
		}

		/// <summary>
		/// Whether the clients take a tick only when they are told to (<see cref="TakeTurn"/>) instead of by the clock. Set
		/// before a run's clients join, which are then dealt to every thread.
		/// </summary>
		public bool TakesTurns
		{
			get => takesTurns;
			set
			{
				if (takesTurns == value)
				{
					return;
				}
				takesTurns = value;
				if (!value)
				{
					foreach (Worker worker in workers)
					{
						worker.Turn.Release();
					}
				}
			}
		}

		/// <summary>One tick of every client, on their own threads, while the caller waits.</summary>
		public void TakeTurn()
		{
			turnsLeft.Reset(workers.Count);
			foreach (Worker worker in workers)
			{
				worker.Turn.Release();
			}
			turnsLeft.Wait();
		}

		/// <summary>Whether <paramref name="connection"/> is one of these clients.</summary>
		public bool Owns(Connection connection) => connection != null && WayOf(connection) is Way way && way.TryGetNumber(connection, out _);

		private Way WayOf(Connection connection)
		{
			foreach (Way way in ways)
			{
				if (ReferenceEquals(way.Server, connection.CoreManager))
				{
					return way;
				}
			}
			return null;
		}

		/// <summary>
		/// Connects one client to <paramref name="coreManager"/>, whose scene <paramref name="sceneHandle"/> is, and takes it in; <paramref name="ready"/> runs on the main thread
		/// once it is in, for its character to be spawned under its control.
		/// </summary>
		public HarnessLinkedClient Join(CoreManager coreManager, int number, uint sceneHandle, byte serverSendInterval, byte clientSendInterval, byte redundancy, Action<HarnessLinkedClient> ready)
		{
			var client = new HarnessLinkedClient(number);
			Way way = ways.Find(candidate => ReferenceEquals(candidate.Server, coreManager)) ?? ways[0];
			joining[number] = new Joining { Client = client, Way = way, SceneHandle = sceneHandle, Ready = ready };
			uint tickRate = server.NetworkLoopManager.TickRate;
			Worker worker = workers[nextWorker++ % (takesTurns ? workers.Count : freeThreads)];
			client.Leave = () => worker.Remove(number);
			// Built on its worker, so no part of the client is ever made or run on the main thread.
			worker.Add(number, () => client.Peer = new HarnessClient(way.Hub, number, tickRate, serverSendInterval, clientSendInterval, redundancy));
			return client;
		}

		/// <summary>
		/// Keeps scene-placed objects from these clients: they load no scene, so they have nothing to bind one to. Follows each
		/// object's links, since a scene that was just opened may not have linked them all yet and a parked one links again.
		/// </summary>
		public void HideSceneObjects(IEnumerable<NetworkSystemObject> sceneObjects)
		{
			foreach (NetworkSystemObject sceneObject in sceneObjects)
			{
				sceneObject.SystemLinked += Hide;
				foreach (NetworkSystem networkSystem in sceneObject.Systems)
				{
					Hide(networkSystem);
				}
			}
		}

		/// <summary>A system drops its conditions when it goes back to its pool, so every link registers it.</summary>
		private void Hide(NetworkSystem networkSystem)
		{
			if (networkSystem != null)
			{
				networkSystem.RegisterInterestCondition(sceneObjectsHidden);
			}
		}

		private void Server_OnClientAuthenticated(Connection connection)
		{
			if (WayOf(connection) is Way way && way.TryGetNumber(connection, out int number) && joining.TryGetValue(number, out Joining join) && join.Way == way)
			{
				join.Client.Connection = connection;
				way.Server.SceneManager.TryRequestSceneLoad(connection, join.SceneHandle);
			}
		}

		private void Server_OnSceneLoadStateChanged(Connection connection, uint sceneHandle, bool isLoaded)
		{
			if (isLoaded && connection != null && WayOf(connection) is Way way && way.TryGetNumber(connection, out int number) && joining.TryGetValue(number, out Joining join) && join.Way == way && join.SceneHandle == sceneHandle)
			{
				joining.Remove(number);
				join.Ready(join.Client);
			}
		}

		/// <summary>Approves these clients at once; every other one is the server's own authenticator's.</summary>
		private sealed class HarnessAuthenticator : IClientAuthenticator
		{
			private readonly HarnessClients clients;
			private readonly IClientAuthenticator others;

			public HarnessAuthenticator(HarnessClients clients, IClientAuthenticator others)
			{
				this.clients = clients;
				this.others = others;
			}

			public void OnClientConnecting(Connection connection)
			{
				if (clients.Owns(connection))
				{
					connection.CoreManager.ServerManager.ApproveClient(connection, null);
					return;
				}
				others.OnClientConnecting(connection);
			}
		}

		/// <summary>Vetoes a scene-placed object for these clients and has no opinion for anyone else.</summary>
		private sealed class SceneObjectsHidden : IInterestCondition
		{
			private readonly HarnessClients clients;
			public SceneObjectsHidden(HarnessClients clients) => this.clients = clients;
			public InterestEffect Effects => InterestEffect.Spawn;
			public InterestResult Evaluate(NetworkSystem networkSystem, Connection connection) =>
				clients.Owns(connection) ? InterestResult.Spawn(false) : InterestResult.None;
		}

		/// <summary>One thread stepping its share of the clients, each once a tick, spread over the tick.</summary>
		private sealed class Worker
		{
			/// <summary>Let through once a turn.</summary>
			public readonly SemaphoreSlim Turn = new SemaphoreSlim(0);
			private readonly HarnessClients owner;
			private readonly object gate = new object();
			private readonly List<(int Number, Func<HarnessClient> Make)> adding = new List<(int, Func<HarnessClient>)>();
			private readonly List<int> removing = new List<int>();
			private readonly List<HarnessClient> clients = new List<HarnessClient>();
			private readonly float tickMilliseconds;
			public long LateRounds;
			public long Failures;
			public volatile int Count;

			public Worker(HarnessClients owner, int index, float tickMilliseconds)
			{
				this.owner = owner;
				this.tickMilliseconds = tickMilliseconds;
				new Thread(Run) { IsBackground = true, Name = $"Load harness {index}", Priority = ThreadPriority.BelowNormal }.Start();
			}

			public void Add(int number, Func<HarnessClient> make)
			{
				lock (gate)
				{
					adding.Add((number, make));
				}
			}

			public void Remove(int number)
			{
				lock (gate)
				{
					removing.Add(number);
				}
			}

			private void Run()
			{
				Stopwatch clock = Stopwatch.StartNew();
				double roundStart = 0d;
				while (true)
				{
					if (owner.takesTurns)
					{
						Turn.Wait();
						if (owner.takesTurns)
						{
							TakeChanges();
							for (int i = 0; i < clients.Count; ++i)
							{
								Step(clients[i]);
							}
							owner.turnsLeft.Signal();
						}
						roundStart = clock.Elapsed.TotalMilliseconds;
						continue;
					}
					TakeChanges();
					for (int i = 0; i < clients.Count; ++i)
					{
						double wait = roundStart + tickMilliseconds * i / clients.Count - clock.Elapsed.TotalMilliseconds;
						if (wait >= 1d)
						{
							Thread.Sleep((int)wait);
						}
						Step(clients[i]);
					}
					roundStart += tickMilliseconds;
					double left = roundStart - clock.Elapsed.TotalMilliseconds;
					if (left >= 1d)
					{
						Thread.Sleep((int)left);
					}
					else if (left < -tickMilliseconds)
					{
						Interlocked.Increment(ref LateRounds);
						// Not caught up by running faster: real clients that fall behind do not either.
						roundStart = clock.Elapsed.TotalMilliseconds;
					}
				}
			}

			private void Step(HarnessClient client)
			{
				try
				{
					client.Step(tickMilliseconds);
				}
				catch (Exception exception)
				{
					if (Interlocked.Increment(ref Failures) <= 3)
					{
						Log.Error("LoadHarness", $"Client {client.Number} threw: {exception}");
					}
				}
			}

			private void TakeChanges()
			{
				lock (gate)
				{
					// A few a round: making a client costs far more than stepping one.
					for (int i = 0; i < 4 && adding.Count > 0; ++i)
					{
						(int number, Func<HarnessClient> make) = adding[0];
						adding.RemoveAt(0);
						if (removing.Remove(number))
						{
							continue;
						}
						try
						{
							clients.Add(make());
						}
						catch (Exception exception)
						{
							Interlocked.Increment(ref Failures);
							Log.Error("LoadHarness", $"Client {number} could not be made: {exception}");
						}
					}
					foreach (int number in removing)
					{
						int at = clients.FindIndex(client => client.Number == number);
						if (at >= 0)
						{
							clients[at].Disconnect();
							clients.RemoveAt(at);
						}
					}
					removing.Clear();
				}
				Count = clients.Count;
			}
		}
	}

	/// <summary>What the main thread holds of a simulated client: its connection, and where its input goes.</summary>
	public sealed class HarnessLinkedClient
	{
		public readonly int Number;
		/// <summary>The server's connection to it, once it is let in.</summary>
		public Connection Connection;
		/// <summary>The client itself, made on its worker thread.</summary>
		public volatile HarnessClient Peer;
		/// <summary>Takes the client out.</summary>
		public Action Leave;

		public HarnessLinkedClient(int number) => Number = number;
	}
}
