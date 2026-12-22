using System;
using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// Tick arithmetic over Nucleus's <see cref="NetworkLoopManager"/> (<c>TickDelta</c>, <c>TimeToTicks</c>, <c>TicksToTime</c>),
	/// and the server's tick on this peer's clock.
	/// </summary>
	public static class NetworkLoopManagerExtensions
	{
		/// <summary>The length of one tick in seconds: <c>1 / TickRate</c>.</summary>
		public static double TickDelta(this NetworkLoopManager networkLoopManager) => 1d / networkLoopManager.TickRate;

		/// <summary>Whole ticks in <paramref name="time"/> seconds, rounded to the nearest.</summary>
		public static uint TimeToTicks(this NetworkLoopManager networkLoopManager, double time) => (uint)Math.Round(time / networkLoopManager.TickDelta());

		/// <summary>Seconds in <paramref name="ticks"/> ticks.</summary>
		public static double TicksToTime(this NetworkLoopManager networkLoopManager, uint ticks) => networkLoopManager.TickDelta() * ticks;

		/// <summary>
		/// The server's tick on this peer's clock: the tick itself on the server, a client's estimate of it from the state it has
		/// received. False on a client that has received no state yet.
		/// </summary>
		public static bool TryGetServerTick(this CoreManager coreManager, out uint tick)
		{
			tick = NetworkLoopManager.UnsetTick;
			if (coreManager == null)
			{
				return false;
			}
			uint localTick = coreManager.NetworkLoopManager.Tick;
			if (coreManager.TransportManager.IsServerStarted)
			{
				tick = localTick;
				return true;
			}
			return coreManager.TransportManager.TryGetServerConnection(out Connection serverConnection) && serverConnection.TryGetRemoteTickEstimate(localTick, out tick);
		}
	}
}
