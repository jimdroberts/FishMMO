namespace FishMMO.Abilities
{
	/// <summary>
	/// What a full cooldown check proved: that at <see cref="CheckedTick"/> every cooldown in a set was still running,
	/// and the soonest of them had <see cref="QuietTicks"/> ticks left. While the set is unchanged, no tick in that
	/// window can expire anything, so the walk can be skipped.
	/// </summary>
	/// <remarks>Plain numbers and a byte flag only, so a Burst job can read it.</remarks>
	public struct CooldownQuiet
	{
		/// <summary>The tick the full check ran at.</summary>
		public uint CheckedTick;

		/// <summary>Ticks from <see cref="CheckedTick"/> during which every cooldown is still running.</summary>
		public uint QuietTicks;

		/// <summary>The owner's change count for the set when the check ran; any change makes the proof stale.</summary>
		public uint Version;

		/// <summary>1 when the fields above hold a proof.</summary>
		public byte Valid;
	}

	/// <summary>
	/// The cooldown expiry rules: a cooldown is a start tick and a length, running while the ticks since its start, in
	/// unsigned arithmetic, are fewer than its length. A tick before the start therefore counts as expired, which a
	/// replay that steps back past a start depends on.
	/// </summary>
	/// <remarks>Pure and allocation-free, the single implementation every caller uses.</remarks>
	public static class CooldownRules
	{
		/// <summary>True while a cooldown started at <paramref name="startTick"/> is still running at <paramref name="tick"/>.</summary>
		public static bool IsOnCooldown(uint startTick, uint durationTicks, uint tick) =>
			tick - startTick < durationTicks;

		/// <summary>Ticks left on a cooldown at <paramref name="tick"/>; 0 once it has expired.</summary>
		public static uint RemainingTicks(uint startTick, uint durationTicks, uint tick)
		{
			uint elapsed = tick - startTick;
			return elapsed >= durationTicks ? 0u : durationTicks - elapsed;
		}

		/// <summary>
		/// True when <paramref name="quiet"/> proves nothing in the set expires at <paramref name="tick"/>: the set is
		/// unchanged since the check, and <paramref name="tick"/> is inside the window after it. A tick before the check
		/// (a replay) is outside the window.
		/// </summary>
		/// <remarks>
		/// Exact: for each cooldown, ticks since its start at <paramref name="tick"/> are the ticks since its start at the
		/// check plus the ticks since the check, and that sum stays below its length while the latter stays below its
		/// remaining ticks at the check, which is no fewer than <see cref="CooldownQuiet.QuietTicks"/>.
		/// </remarks>
		public static bool IsQuiet(in CooldownQuiet quiet, uint version, uint tick) =>
			quiet.Valid != 0 && quiet.Version == version && tick - quiet.CheckedTick < quiet.QuietTicks;

		/// <summary>Starts a proof at <paramref name="tick"/> for a set at <paramref name="version"/>; add each running cooldown with <see cref="Include"/>.</summary>
		public static void BeginQuiet(ref CooldownQuiet quiet, uint version, uint tick)
		{
			quiet.CheckedTick = tick;
			quiet.QuietTicks = uint.MaxValue;
			quiet.Version = version;
			quiet.Valid = 1;
		}

		/// <summary>Narrows the proof to a cooldown in the set. One that is not running at the check leaves no window.</summary>
		public static void Include(ref CooldownQuiet quiet, uint startTick, uint durationTicks)
		{
			uint remaining = RemainingTicks(startTick, durationTicks, quiet.CheckedTick);
			if (remaining < quiet.QuietTicks)
			{
				quiet.QuietTicks = remaining;
			}
		}
	}
}
