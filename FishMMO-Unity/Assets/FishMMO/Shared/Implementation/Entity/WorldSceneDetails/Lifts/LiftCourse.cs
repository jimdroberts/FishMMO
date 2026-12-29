using System;

namespace FishMMO.Shared
{
	/// <summary>One journey of a lift: which end it goes to, the server tick it sets off at and how far along it stood then.</summary>
	public struct LiftLeg
	{
		/// <summary>True for the journey to the far end, false for the one back.</summary>
		public bool Out;
		/// <summary>The server tick it sets off at; 0 for a lift that has stood at that end since before anyone watched.</summary>
		public uint From;
		/// <summary>How far along the way it stood when it set off, 0 (the near end) to 1 (the far end).</summary>
		public float Travel;
	}

	/// <summary>
	/// Where a lift stands at a server tick, worked out from nothing but the tick, its last journey and its own measures: the
	/// same answer on the server, on every client and in every tick a client replays.
	/// </summary>
	public static class LiftCourse
	{
		/// <summary>Seconds a journey of <paramref name="metres"/> takes, gathering speed and slowing over <paramref name="ramp"/> seconds each.</summary>
		public static double Seconds(double metres, double speed, double ramp)
		{
			if (metres <= 0.0 || speed <= 0.0)
			{
				return 0.0;
			}
			if (ramp <= 0.0)
			{
				return metres / speed;
			}
			// Too short to reach full speed: half of it gathering, half slowing.
			return metres < speed * ramp ? 2.0 * Math.Sqrt(metres * ramp / speed) : metres / speed + ramp;
		}

		/// <summary>Metres covered <paramref name="seconds"/> into a journey of <paramref name="metres"/>.</summary>
		public static double Covered(double seconds, double metres, double speed, double ramp)
		{
			double total = Seconds(metres, speed, ramp);
			if (seconds >= total)
			{
				return Math.Max(0.0, metres);
			}
			if (seconds <= 0.0)
			{
				return 0.0;
			}
			if (ramp <= 0.0)
			{
				return seconds * speed;
			}
			double gain = speed / ramp;
			double gathering = Math.Min(ramp, total * 0.5);
			if (seconds <= gathering)
			{
				return 0.5 * gain * seconds * seconds;
			}
			double left = total - seconds;
			return left <= gathering
				? metres - 0.5 * gain * left * left
				: 0.5 * gain * gathering * gathering + speed * (seconds - gathering);
		}

		/// <summary>How far along a called lift stands at a (fractional) tick, 0 to 1.</summary>
		public static double Travel(in LiftLeg leg, double tick, double tickDelta, double length, double speed, double ramp)
		{
			double end = leg.Out ? 1.0 : 0.0;
			if (leg.From == 0u || length <= 0.0)
			{
				return end;
			}
			double metres = Math.Abs(end - leg.Travel) * length;
			double share = Covered((tick - leg.From) * tickDelta, metres, speed, ramp) / length;
			return leg.Out ? Math.Min(1.0, leg.Travel + share) : Math.Max(0.0, leg.Travel - share);
		}

		/// <summary>The first tick a called lift stands still at the end of its journey.</summary>
		public static uint Arrival(in LiftLeg leg, double tickDelta, double length, double speed, double ramp)
		{
			if (leg.From == 0u || tickDelta <= 0.0)
			{
				return leg.From;
			}
			double metres = Math.Abs((leg.Out ? 1.0 : 0.0) - leg.Travel) * length;
			return leg.From + (uint)Math.Ceiling(Seconds(metres, speed, ramp) / tickDelta);
		}

		/// <summary>
		/// How far along a lift that never stops stands at a (fractional) tick: it waits at the near end, goes, waits at the far
		/// end and comes back, <paramref name="phase"/> (0 to 1) of a round ahead of the shared clock.
		/// </summary>
		public static double Shuttle(double tick, double tickDelta, double length, double speed, double ramp, double wait, double phase)
		{
			double journey = Seconds(length, speed, ramp);
			double round = 2.0 * (journey + Math.Max(0.0, wait));
			if (round <= 0.0 || length <= 0.0)
			{
				return 0.0;
			}
			double t = tick * tickDelta / round + phase;
			t = (t - Math.Floor(t)) * round;
			wait = Math.Max(0.0, wait);
			if (t < wait)
			{
				return 0.0;
			}
			t -= wait;
			if (t < journey)
			{
				return Covered(t, length, speed, ramp) / length;
			}
			t -= journey;
			return t < wait ? 1.0 : 1.0 - Covered(t - wait, length, speed, ramp) / length;
		}
	}
}
