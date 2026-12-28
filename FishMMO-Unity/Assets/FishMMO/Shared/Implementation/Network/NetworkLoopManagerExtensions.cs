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

		/// <summary>
		/// The server's tick as a frame draws it: <see cref="TryGetServerTick"/> with how far the frame is into it. Anything
		/// drawn from the shared tick reads this, never <see cref="TryGetServerTick"/> plus
		/// <see cref="NetworkLoopManager.SubtickPercentage"/>.
		/// </summary>
		/// <remarks>
		/// On a frame that runs a tick the fraction starts over before the game's own updates and
		/// <see cref="NetworkLoopManager.Tick"/> moves on after them, so for that one frame the two together are a whole tick
		/// too early, and whatever is drawn from them jumps back once a tick. <see cref="NetworkLoopManager.PresentedTick"/>
		/// moves on with the fraction.
		/// </remarks>
		public static bool TryGetDrawnServerTick(this CoreManager coreManager, out double tick)
		{
			tick = 0d;
			if (!coreManager.TryGetServerTick(out uint serverTick))
			{
				return false;
			}
			NetworkLoopManager loop = coreManager.NetworkLoopManager;
			tick = DrawnTick(serverTick, loop.Tick, loop.PresentedTick, loop.SubtickPercentage);
			return true;
		}

		/// <summary>This peer's own tick as a frame draws it; see <see cref="TryGetDrawnServerTick"/>.</summary>
		public static double DrawnTick(this NetworkLoopManager loop) => DrawnTick(loop.Tick, loop.Tick, loop.PresentedTick, loop.SubtickPercentage);

		/// <summary>
		/// <paramref name="tick"/>, which belongs to the local <paramref name="localTick"/>, as a frame draws it: one more while
		/// the local tick's state is on screen and the tick has not moved on yet.
		/// </summary>
		internal static double DrawnTick(uint tick, uint localTick, uint presentedTick, float subtick) =>
			tick + (presentedTick == localTick ? 1d : 0d) + subtick;
	}
}
