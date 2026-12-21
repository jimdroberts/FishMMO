using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Transports;
using FishMMO.Shared;
using FishMMO.Shared.Celestial;

namespace FishMMO.Client
{
	/// <summary>
	/// The client's mirror of the world clock: reads the scene server's anchor at the server's tick. The anchor itself is
	/// adopted by the server's clock object (<see cref="WorldClockState"/>), which every client receives as it connects.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Core, so the world's time exists on the client whatever world content is installed: the sky and the weather run on
	/// it, and so do the sea, a mill's sails and the modules' own clocks. Nothing here predicts or decides anything.
	/// </para>
	/// <para>
	/// <b>The anchor belongs to one server.</b> It names a tick of the server it came from, and FishNet restarts the tick
	/// at 0 on a disconnect and counts the next server's ticks after — so a scene hop or a reconnect read the old server's
	/// anchor against the new server's tick, and the sky (and everything on the world's clock) was off by the two servers'
	/// difference in uptime, often days, until the new anchor came with the character. It is forgotten the moment the
	/// connection stops (<see cref="Reset"/>); without one the clock is this machine's UTC, a fraction of a second out at
	/// most, and the next server's anchor arrives with its clock object as the client connects.
	/// </para>
	/// </remarks>
	public sealed class ClientWorldClock
	{
		private CoreManager networkManager;

		public void Initialize(CoreManager manager)
		{
			networkManager = manager;
			if (networkManager == null)
			{
				return;
			}
			networkManager.TransportManager.ConnectionLocalStateChanged += OnConnectionState;
			// The server's tick, as this client estimates it (FishNet's client Tick): the anchor names a tick of the server.
			WorldTick.Source = () => networkManager != null && networkManager.TryGetServerTick(out uint tick) ? tick : 0u;
			// The tick the world's motion (waves, wind, fog banks) reads the shared clock at.
			WorldMotion.NetworkManager = networkManager;
		}

		public void Shutdown()
		{
			if (networkManager != null)
			{
				networkManager.TransportManager.ConnectionLocalStateChanged -= OnConnectionState;
			}
			Reset();
			WorldTick.Source = null;
			WorldMotion.NetworkManager = null;
			networkManager = null;
		}

		/// <summary>Forgets the anchor: the connection to its server ended (see the remarks).</summary>
		public void Reset()
		{
			WorldClock.Shared.Reset();
		}

		private void OnConnectionState(ConnectionStateChange change)
		{
			if (change.NetworkRole != NetworkRole.Client) return;
			if (change.Connection.LocalState == LocalConnectionState.Disconnected || change.Connection.LocalState == LocalConnectionState.Disconnecting)
			{
				Reset();
			}
		}
	}
}
