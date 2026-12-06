namespace FishMMO.Buffs
{
	/// <summary>
	/// The buff timer rules: a buff expires on its expiry tick, and fires its periodic effect on each tick from its next
	/// tick tick up to the current tick (or up to its expiry, once that has passed). Ticks compare signed, so they wrap.
	/// </summary>
	/// <remarks>
	/// Pure and allocation-free, the single implementation every caller uses. What the effect does is the buff template's
	/// and stays with the template; these rules only say when.
	/// </remarks>
	public static class BuffTimerRules
	{
		/// <summary>The tick value that means "not set": a buff that never expires, or one with no periodic effect.</summary>
		public const uint NoTick = 0u;

		/// <summary>True when a buff expiring on <paramref name="expiryTick"/> has expired at <paramref name="tick"/>.</summary>
		public static bool HasExpired(uint expiryTick, uint tick) =>
			expiryTick != NoTick && (int)(tick - expiryTick) >= 0;

		/// <summary>The last tick whose periodic effect may fire at <paramref name="tick"/>: the expiry once it has passed.</summary>
		public static uint LastEligibleTick(uint expiryTick, uint tick) =>
			HasExpired(expiryTick, tick) ? expiryTick : tick;

		/// <summary>True when a periodic effect due on <paramref name="nextTickTick"/> fires at least once at <paramref name="tick"/>.</summary>
		public static bool IsTickDue(uint expiryTick, uint nextTickTick, uint tick) =>
			nextTickTick != NoTick && (int)(LastEligibleTick(expiryTick, tick) - nextTickTick) >= 0;

		/// <summary>True when stepping a buff at <paramref name="tick"/> may do anything: fire its effect or expire it.</summary>
		public static bool IsDue(uint expiryTick, uint nextTickTick, uint tick) =>
			HasExpired(expiryTick, tick) || IsTickDue(expiryTick, nextTickTick, tick);
	}
}
