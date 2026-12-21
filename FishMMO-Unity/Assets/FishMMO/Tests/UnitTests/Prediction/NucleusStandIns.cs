using System.Reflection;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Nucleus identities for edit-mode tests that have no running session.
	/// </summary>
	/// <remarks>
	/// A <see cref="NetworkSystem"/> takes its id when a session starts it, and answers role and controller questions through
	/// the session's transport manager. Neither exists in edit mode, so the id is written onto the public property by reflection
	/// and, where a test needs a peer that is neither server nor controller, the system is rented unstarted from a
	/// <see cref="CoreManager"/> that never starts a transport and whose loop never steps.
	/// </remarks>
	internal static class NucleusStandIns
	{
		/// <summary>
		/// A system with <paramref name="id"/> and no session: enough for code that only reads <see cref="NetworkSystem.Id"/>.
		/// Asking it about roles or controllers throws, as there is no transport manager behind it.
		/// </summary>
		public static NetworkSystem System(uint id)
		{
			NetworkSystem networkSystem = new NetworkSystem();
			SetId(networkSystem, id);
			return networkSystem;
		}

		/// <summary>
		/// A system with <paramref name="id"/> bound to <paramref name="coreManager"/>, so it answers role and controller
		/// questions as that session does: with an idle session, not the server and not the controller.
		/// </summary>
		public static NetworkSystem System(uint id, CoreManager coreManager)
		{
			Assert.IsTrue(NetworkSystemPool.TryRent(coreManager, out NetworkSystem networkSystem, canStartSystem: false), "An idle session must still rent an unstarted system.");
			SetId(networkSystem, id);
			return networkSystem;
		}

		/// <summary>
		/// A connection with <paramref name="id"/> that belongs to no transport: enough for code that keys on a connection or
		/// reads its <see cref="Connection.Id"/>.
		/// </summary>
		public static Connection Peer(uint id)
		{
			Connection connection = new Connection();
			SetId(connection, id);
			return connection;
		}

		/// <summary>
		/// Writes an identity that only a running session would otherwise hand out: nothing public assigns one without a transport.
		/// </summary>
		private static void SetId(object target, uint id)
		{
			target.GetType().GetProperty("Id", BindingFlags.Instance | BindingFlags.Public).SetValue(target, id);
		}

		/// <summary>
		/// A session that never starts a transport and whose loop never steps. Call <see cref="CoreManager.Deinitialize"/> on it
		/// when the test ends.
		/// </summary>
		public static CoreManager IdleCoreManager()
		{
			return new CoreManager(20u, new StillStepProvider());
		}

		/// <summary>A loop step provider that never steps the loop.</summary>
		private sealed class StillStepProvider : INetworkLoopStepProvider
		{
			public bool IsStarted { get; private set; }

			public bool IsTickFrame => false;

			public void Initialize(NetworkLoopManager networkLoopManager) { }

			public void Start() => IsStarted = true;

			public void Stop() => IsStarted = false;

			public void Return() { }
		}
	}
}
