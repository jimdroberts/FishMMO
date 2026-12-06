namespace FishMMO.Buffs
{
	/// <summary>
	/// What a character's last full look at its buff timers proved, as a component on its Core entity (the Buffs module
	/// gives one to every player and NPC): from <see cref="CheckedTick"/>, for <see cref="QuietTicks"/> ticks, stepping the
	/// buffs fires no effect and expires nothing, while the buffs stay as they were (<see cref="Version"/>, <see cref="Count"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The buffs themselves are managed objects (a template, a caster, effects) and stay with the controller; this is the
	/// part of them a step needs to know whether it has anything to do, so the answer on almost every server tick is a few
	/// field reads instead of a walk over every buff. It can never be wrong, only stale: the owner raises its change count
	/// for every change to a buff's timers, to the set of buffs, and to the bookkeeping a quiet step leaves on each buff,
	/// and a proof stamped with another count proves nothing.
	/// </para>
	/// <para>Plain numbers and byte flags only, so a Burst job can read it.</para>
	/// </remarks>
	public struct BuffDue
	{
		/// <summary>The tick the full look ran at.</summary>
		public uint CheckedTick;

		/// <summary>
		/// Ticks from <see cref="CheckedTick"/> (itself included) on which no buff is due; 0 when one was due then,
		/// <see cref="BuffDueRules.NoTimers"/> when no buff has a timer at all.
		/// </summary>
		public uint QuietTicks;

		/// <summary>The owner's change count when the look ran (or when the quiet step's bookkeeping was last done).</summary>
		public uint Version;

		/// <summary>How many buffs the owner held when the look ran.</summary>
		public int Count;

		/// <summary>1 once a look has run; a fresh component proves nothing.</summary>
		public byte Valid;

		/// <summary>
		/// The kind of step (<see cref="BuffDueRules.Step"/>) whose quiet bookkeeping every buff already holds at
		/// <see cref="Version"/>, so a quiet step of that kind has nothing left to write; 0 for none.
		/// </summary>
		public byte SettledStep;

		/// <summary>The tick length the quiet bookkeeping was done with (<see cref="SettledStep"/>).</summary>
		public float SettledTickDelta;
	}

	/// <summary>
	/// Building and reading a <see cref="BuffDue"/>: the same answer, buff for buff, as <see cref="BuffTimerRules.IsDue"/>.
	/// Pure and allocation-free.
	/// </summary>
	public static class BuffDueRules
	{
		/// <summary><see cref="BuffDue.QuietTicks"/> for buffs with no timer at all: never due while they stay as they are.</summary>
		public const uint NoTimers = uint.MaxValue;

		/// <summary>The widest quiet window one timer can give: half the tick range, the reach of a signed comparison.</summary>
		public const uint MaxWindow = 0x80000000u;

		/// <summary>
		/// Ticks from <paramref name="tick"/> (itself included) on which a buff with these timers is not due; 0 when it is
		/// due at <paramref name="tick"/>, <see cref="NoTimers"/> when it has no timer.
		/// </summary>
		/// <remarks>
		/// A buff that has not expired is due once the current tick reaches its next periodic tick; one that has expired is due
		/// anyway. So it is quiet exactly while the tick is short of both of its set timers, and the window ends on the nearer.
		/// </remarks>
		public static uint QuietTicksOf(uint expiryTick, uint nextTickTick, uint tick)
		{
			uint quiet = NoTimers;
			if (expiryTick != BuffTimerRules.NoTick)
			{
				if ((int)(tick - expiryTick) >= 0)
				{
					return 0u;
				}
				quiet = expiryTick - tick;
			}
			if (nextTickTick != BuffTimerRules.NoTick)
			{
				if ((int)(tick - nextTickTick) >= 0)
				{
					return 0u;
				}
				uint untilNext = nextTickTick - tick;
				if (untilNext < quiet)
				{
					quiet = untilNext;
				}
			}
			return quiet;
		}

		/// <summary>
		/// Starts a look at <paramref name="tick"/> over <paramref name="count"/> buffs at the owner's change count
		/// <paramref name="version"/>; add each buff with <see cref="Include"/> (or <see cref="Block"/>). Clears the settled
		/// bookkeeping: the buffs are looked at again because something changed.
		/// </summary>
		public static void Begin(ref BuffDue due, uint version, int count, uint tick)
		{
			due.CheckedTick = tick;
			due.QuietTicks = NoTimers;
			due.Version = version;
			due.Count = count;
			due.Valid = 1;
			due.SettledStep = 0;
			due.SettledTickDelta = 0f;
		}

		/// <summary>Adds a buff's timers to the look; true while the window is still open (nothing due at the check yet).</summary>
		public static bool Include(ref BuffDue due, uint expiryTick, uint nextTickTick)
		{
			uint quiet = QuietTicksOf(expiryTick, nextTickTick, due.CheckedTick);
			if (quiet < due.QuietTicks)
			{
				due.QuietTicks = quiet;
			}
			return due.QuietTicks != 0u;
		}

		/// <summary>A buff whose step cannot be proved quiet (one without a template): no tick is quiet while it is held.</summary>
		public static void Block(ref BuffDue due)
		{
			due.QuietTicks = 0u;
		}

		/// <summary>True when the proof holds for the owner's buffs as they are now (<paramref name="version"/>, <paramref name="count"/>).</summary>
		public static bool IsCurrent(in BuffDue due, uint version, int count) =>
			due.Valid != 0 && due.Version == version && due.Count == count;

		/// <summary>
		/// True when the proof says no buff is due at <paramref name="tick"/>. False means only "not proved": look again
		/// (unless <see cref="IsKnownDue"/>).
		/// </summary>
		public static bool IsQuiet(in BuffDue due, uint version, int count, uint tick) =>
			IsCurrent(in due, version, count) && tick - due.CheckedTick < due.QuietTicks;

		/// <summary>
		/// True when the proof says some buff is due at <paramref name="tick"/> (or one cannot be proved quiet), so a step has
		/// work to do and a second look would only find the same: at the checked tick when something was due then, or from the
		/// end of a quiet window for as long as the timer that ended it stays reached.
		/// </summary>
		public static bool IsKnownDue(in BuffDue due, uint version, int count, uint tick)
		{
			if (!IsCurrent(in due, version, count) || due.QuietTicks == NoTimers)
			{
				return false;
			}
			uint since = tick - due.CheckedTick;
			if (due.QuietTicks == 0u)
			{
				return since == 0u;
			}
			return since >= due.QuietTicks && since - due.QuietTicks < MaxWindow;
		}

		/// <summary>
		/// The first tick a current proof does not cover, which is the tick a buff next comes due when the window ended on a
		/// timer: false when no buff has a timer (<see cref="NoTimers"/>), so no tick ever comes due while the buffs stay as
		/// they are. Read it only from a proof that <see cref="IsQuiet"/> at the tick after the caller's last step.
		/// </summary>
		public static bool TryGetWakeTick(in BuffDue due, out uint wakeTick)
		{
			if (due.QuietTicks == NoTimers)
			{
				wakeTick = 0u;
				return false;
			}
			wakeTick = unchecked(due.CheckedTick + due.QuietTicks);
			return true;
		}

		/// <summary>The kind of step a quiet step's bookkeeping depends on: a replay or not, the authority or not. Never 0.</summary>
		public static byte Step(bool replaying, bool authoritative) =>
			(byte)(1 + (replaying ? 1 : 0) + (authoritative ? 2 : 0));

		/// <summary>
		/// Records that every buff now holds a quiet step's bookkeeping for <paramref name="step"/> and
		/// <paramref name="tickDelta"/>, at the owner's change count <paramref name="version"/> (the bookkeeping itself may
		/// have raised it; the timers it proved were not touched).
		/// </summary>
		public static void Settle(ref BuffDue due, uint version, byte step, float tickDelta)
		{
			due.Version = version;
			due.SettledStep = step;
			due.SettledTickDelta = tickDelta;
		}

		/// <summary>True when a quiet step of kind <paramref name="step"/> with <paramref name="tickDelta"/> would write nothing.</summary>
		public static bool IsSettled(in BuffDue due, byte step, float tickDelta) =>
			due.SettledStep == step && due.SettledTickDelta == tickDelta;
	}
}
