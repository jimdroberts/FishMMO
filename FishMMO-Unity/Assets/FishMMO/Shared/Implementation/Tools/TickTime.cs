using System;

namespace FishMMO.Shared
{
	/// <summary>
	/// Times authored in seconds, as whole network ticks. Anything that waits a real-time span counts it with these, never as a
	/// fixed number of ticks, so a change of the tick rate keeps every span the same length in seconds.
	/// </summary>
	/// <remarks>
	/// Rounds up, as cooldowns and buffs do (<c>CooldownInstance</c>, <c>Buff.DurationToTicks</c>): a span is never shorter than
	/// authored, and any positive span lasts at least one tick. Both peers compute the same count from the same tick delta, so a
	/// count kept in predicted or reconciled state stays deterministic.
	/// </remarks>
	public static class TickTime
	{
		/// <summary>
		/// <paramref name="seconds"/> as whole ticks of <paramref name="tickDelta"/>, rounded up: 0 for a span of zero or less,
		/// at least 1 for any positive span. A tick delta of zero or less (no clock yet) counts as 30 ticks a second.
		/// </summary>
		public static int SecondsToTicks(float seconds, float tickDelta)
		{
			if (!(seconds > 0f))
			{
				return 0;
			}
			if (!(tickDelta > 0f))
			{
				tickDelta = 1f / 30f;
			}
			double ticks = Math.Ceiling(seconds / (double)tickDelta - 1e-6);
			return ticks < 1.0 ? 1 : ticks > int.MaxValue ? int.MaxValue : (int)ticks;
		}

		/// <summary><see cref="SecondsToTicks"/> as an unsigned count.</summary>
		public static uint SecondsToTicksUnsigned(float seconds, float tickDelta) => (uint)SecondsToTicks(seconds, tickDelta);

		/// <summary>The ticks in a second at <paramref name="tickDelta"/>, rounded to the nearest whole tick (at least 1).</summary>
		public static int TicksPerSecond(float tickDelta)
		{
			if (!(tickDelta > 0f))
			{
				return 30;
			}
			int rate = (int)Math.Round(1.0 / tickDelta);
			return rate < 1 ? 1 : rate;
		}
	}
}
