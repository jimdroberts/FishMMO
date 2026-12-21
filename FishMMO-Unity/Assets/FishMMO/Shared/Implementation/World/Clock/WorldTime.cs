using System;
using Nucleus.Managers.Core;

namespace FishMMO.Shared.Celestial
{
	/// <summary>The world time, in real hours since the calendar epoch, from wherever it is known.</summary>
	public static class WorldTime
	{
		/// <summary>
		/// The world time now, hours, at the tick the connection's clock is read at (<see cref="WorldMotion.NetworkManager"/>):
		/// for code that has no <see cref="CoreManager"/> of its own.
		/// </summary>
		public static double Hours => CurrentHours(WorldMotion.NetworkManager);

		/// <summary>
		/// From the world clock at the server's current (fractional) tick when it is anchored; offline, at the
		/// <see cref="LocalWorldClock"/>'s tick when one is active; otherwise from this machine's clock.
		/// </summary>
		public static double CurrentHours(CoreManager networkManager)
		{
			WorldClock clock = WorldClock.Shared;
			if (clock.HasAnchor && networkManager != null && networkManager.TryGetServerTick(out uint tick))
			{
				return clock.WorldHoursAt(tick + (double)networkManager.NetworkLoopManager.SubtickPercentage);
			}
			// Offline (the editor's World Sim bed): its own tick, driving the same clock.
			LocalWorldClock local = LocalWorldClock.Active;
			if (local != null && clock.HasAnchor)
			{
				return clock.WorldHoursAt(local.Tick);
			}
			return UnanchoredHours();
		}

		/// <summary>World hours from the local UTC clock.</summary>
		public static double UnanchoredHours()
		{
			return WorldClock.WorldSecondsFromUtc(DateTime.UtcNow, WorldEpoch.UnixSeconds) / 3600.0;
		}
	}
}
