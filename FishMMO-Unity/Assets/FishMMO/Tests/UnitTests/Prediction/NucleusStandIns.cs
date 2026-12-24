using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using Nucleus.Testing;
using NUnit.Framework;
using NUnit.Framework.Interfaces;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Nucleus identities for edit-mode tests.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Only a running session hands out a <see cref="NetworkSystem.Id"/> or a <see cref="Connection.Id"/>. Tests that need real
	/// ids get them from an in-process <see cref="BridgeNetwork"/>: a server, started on first use, with one client joined per
	/// <see cref="Peer"/> label and one system started per <see cref="System(uint)"/> label. The ids are the ones that server
	/// assigns, so a test may compare them with each other but never with its labels.
	/// </para>
	/// <para>
	/// The session is per test. Every fixture that asks for a peer or a system carries <see cref="NucleusStandInSessionAttribute"/>,
	/// which shuts the session down after each test so no session, and no <see cref="CoreManager.Instance"/>, outlives it.
	/// </para>
	/// </remarks>
	internal static class NucleusStandIns
	{
		/// <summary>The tick rate the stand-in session runs at.</summary>
		private const uint SessionTickRate = 20u;

		/// <summary>How long a start, join or shutdown may take before the test fails instead of hanging.</summary>
		private const int SessionTimeoutMilliseconds = 10000;

		/// <summary>The stand-in session, or null while no test has asked for a peer or a system.</summary>
		private static BridgeNetwork network;

		/// <summary>The server's connection for each peer label this test asked for.</summary>
		private static readonly Dictionary<uint, Connection> peers = new Dictionary<uint, Connection>();

		/// <summary>The system started for each system label this test asked for.</summary>
		private static readonly Dictionary<uint, NetworkSystem> systems = new Dictionary<uint, NetworkSystem>();

		/// <summary>
		/// A system started on the stand-in server, the same one for every call with <paramref name="label"/> in a test, with an
		/// id the server assigned. Distinct labels give distinct ids, and none is the unset id.
		/// </summary>
		/// <remarks>The system is the server's own, so it answers role questions as the server with no controller.</remarks>
		public static NetworkSystem System(uint label)
		{
			if (systems.TryGetValue(label, out NetworkSystem cached))
			{
				return cached;
			}

			CoreManager server = Server();
			Assert.IsTrue(NetworkSystemPool.TryRent<NetworkSystem, TransformComponent>(server, out NetworkSystem networkSystem, canStartSystem: false), "The stand-in server must rent a system.");
			Assert.IsTrue(server.SystemManager.EnsureStartSystem(networkSystem), "The stand-in server must start a system.");
			if (networkSystem.Id == NetworkSystem.UnsetId)
			{
				network.AdvanceTicks(1u);
			}
			Assert.AreNotEqual(NetworkSystem.UnsetId, networkSystem.Id, "A started system must carry an id.");

			systems.Add(label, networkSystem);
			return networkSystem;
		}

		/// <summary>
		/// A system bound to <paramref name="coreManager"/> and never started, so it answers role and controller questions as that
		/// session does: with an idle session, not the server and not the controller. Its id is unset.
		/// </summary>
		public static NetworkSystem System(CoreManager coreManager)
		{
			Assert.IsTrue(NetworkSystemPool.TryRent(coreManager, out NetworkSystem networkSystem, canStartSystem: false), "An idle session must still rent an unstarted system.");
			return networkSystem;
		}

		/// <summary>
		/// A <typeparamref name="T0"/> on a system started on the stand-in server, so its members take values as they do in a
		/// session. A component no system holds refuses every write.
		/// </summary>
		public static T0 Component<T0>() where T0 : NetworkComponent, new()
		{
			CoreManager server = Server();
			Assert.IsTrue(NetworkSystemPool.TryRent<NetworkSystem, T0>(server, out NetworkSystem networkSystem, canStartSystem: false), "The stand-in server must rent a system.");
			Assert.IsTrue(server.SystemManager.EnsureStartSystem(networkSystem), "The stand-in server must start a system.");
			Assert.IsTrue(networkSystem.TryGetComponent(out T0 component), "The rented system must carry the component.");
			return component;
		}

		/// <summary>
		/// The server's connection for a client joined to the stand-in server, the same one for every call with
		/// <paramref name="label"/> in a test. Distinct labels give distinct connections with distinct ids.
		/// </summary>
		public static Connection Peer(uint label)
		{
			if (peers.TryGetValue(label, out Connection cached))
			{
				return cached;
			}

			Server();
			CoreManager client = Complete(() => network.AddClientAsync(null, SessionTickRate), "join a client");
			Connection connection = network.GetRemoteClientConnection(client);
			Assert.IsNotNull(connection, "The stand-in server must know the client it just accepted.");
			Assert.AreNotEqual(Connection.UnsetId, connection.Id, "An accepted client's connection must carry an id.");

			peers.Add(label, connection);
			return connection;
		}

		/// <summary>
		/// A session that never starts a transport and whose loop never steps. Call <see cref="CoreManager.Deinitialize"/> on it
		/// when the test ends.
		/// </summary>
		public static CoreManager IdleCoreManager()
		{
			return new CoreManager(SessionTickRate, new StillStepProvider());
		}

		/// <summary>
		/// Shuts the stand-in session down and forgets its peers and systems. Does nothing when no session is running.
		/// </summary>
		public static void Shutdown()
		{
			peers.Clear();
			systems.Clear();

			if (network == null)
			{
				return;
			}

			BridgeNetwork closing = network;
			network = null;
			Complete(closing.ShutdownAsync, "shut the session down");
		}

		/// <summary>The stand-in server, started on first use.</summary>
		private static CoreManager Server()
		{
			if (network == null)
			{
				// Kept only once started, so a failed start is reported again by the next test rather than handed on half-made.
				BridgeNetwork starting = new BridgeNetwork();
				Complete(() => starting.StartServerAsync(null, SessionTickRate), "start the server");
				network = starting;
			}
			return network.Server;
		}

		/// <summary>
		/// Runs a session call to completion on this thread.
		/// </summary>
		/// <remarks>
		/// The call runs with no synchronization context, so nothing it awaits waits on the editor's main-thread queue, which
		/// does not run while a test is blocked here.
		/// </remarks>
		private static void Complete(Func<Task> start, string what)
		{
			Task task = Run(start);
			Assert.IsTrue(task.Wait(SessionTimeoutMilliseconds), $"The stand-in session did not {what} in time.");
		}

		/// <inheritdoc cref="Complete(Func{Task}, string)"/>
		private static T0 Complete<T0>(Func<Task<T0>> start, string what)
		{
			Task<T0> task = Run(start);
			Assert.IsTrue(task.Wait(SessionTimeoutMilliseconds), $"The stand-in session did not {what} in time.");
			return task.Result;
		}

		/// <summary>Starts a session call with no synchronization context.</summary>
		private static T0 Run<T0>(Func<T0> start) where T0 : Task
		{
			SynchronizationContext previous = SynchronizationContext.Current;
			SynchronizationContext.SetSynchronizationContext(null);
			try
			{
				return start();
			}
			finally
			{
				SynchronizationContext.SetSynchronizationContext(previous);
			}
		}

		/// <summary>A loop step provider that never steps the loop.</summary>
		private sealed class StillStepProvider : INetworkLoopStepProvider
		{
			public bool IsStarted { get; private set; }

			public bool IsTickFrame => false;

			public void Initialize(NetworkLoopManager networkLoopManager) { }

			public void OnTickRateChanged(NetworkLoopManager networkLoopManager) { }

			public void Start() => IsStarted = true;

			public void Stop() => IsStarted = false;

			public void Return() { }
		}
	}

	/// <summary>
	/// Shuts the <see cref="NucleusStandIns"/> session down after each test of the fixture it marks.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
	internal sealed class NucleusStandInSessionAttribute : Attribute, ITestAction
	{
		public ActionTargets Targets => ActionTargets.Test;

		public void BeforeTest(ITest test) { }

		public void AfterTest(ITest test) => NucleusStandIns.Shutdown();
	}
}
