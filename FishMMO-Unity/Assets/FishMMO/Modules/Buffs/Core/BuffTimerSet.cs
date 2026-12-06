using System;

namespace FishMMO.Buffs
{
	/// <summary>One buff's timers in a <see cref="BuffTimerSet"/>: the template it is of, and the two ticks a step compares.</summary>
	public struct BuffTimerRow
	{
		/// <summary>The buff's template id (0 for a buff with no template).</summary>
		public int TemplateId;

		/// <summary>The tick the buff expires on, or <see cref="BuffTimerRules.NoTick"/>.</summary>
		public uint ExpiryTick;

		/// <summary>The tick its periodic effect next fires on, or <see cref="BuffTimerRules.NoTick"/>.</summary>
		public uint NextTickTick;

		/// <summary>1 when the buff can be proved quiet (it has a template); a buff without one is never quiet.</summary>
		public byte Provable;
	}

	/// <summary>
	/// A character's buff timers as plain rows on its Core entity (the Buffs module gives one to every player and NPC), in the
	/// key order the controller walks its buffs, stamped with the owner's change count: what a step needs to know about the
	/// buffs to tell whether it has anything to do, without the managed buffs themselves.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The buffs stay managed objects with the controller (a template, a caster, effects); the controller writes these rows
	/// from them, claiming each buff so every later change to its timers or its per-step bookkeeping raises the owner's
	/// change count. Rows stamped with a count the owner has moved past describe nothing: the proof made from them
	/// (<see cref="BuffDue"/>) carries the same stamp, and the owner trusts a proof only at its own count.
	/// </para>
	/// <para>
	/// <see cref="HeldStep"/> says which kind of quiet step's bookkeeping every buff already held when the rows were written,
	/// so a proof made from the rows can say the bookkeeping is in place (<see cref="BuffDue.SettledStep"/>) without a look at
	/// the buffs.
	/// </para>
	/// <para>Plain numbers only (the row array aside), so a worker or a Burst job can read the rows.</para>
	/// </remarks>
	public struct BuffTimerSet
	{
		/// <summary>The rows; the first <see cref="Count"/> are in use.</summary>
		public BuffTimerRow[] Rows;

		/// <summary>Rows in use: the number of buffs the owner held when it wrote them.</summary>
		public int Count;

		/// <summary>The owner's change count when it wrote the rows.</summary>
		public uint Version;

		/// <summary>1 once rows have been written; a fresh set describes nothing.</summary>
		public byte Valid;

		/// <summary>
		/// The kind of quiet step (<see cref="BuffDueRules.Step"/>) whose bookkeeping every buff held when the rows were
		/// written; 0 when some buff did not.
		/// </summary>
		public byte HeldStep;

		/// <summary>The tick length that bookkeeping was done with (<see cref="HeldStep"/>).</summary>
		public float HeldTickDelta;

		/// <summary>An empty set with room for <paramref name="capacity"/> rows before it grows.</summary>
		public static BuffTimerSet Create(int capacity = 4) =>
			new BuffTimerSet { Rows = new BuffTimerRow[Math.Max(1, capacity)] };
	}

	/// <summary>
	/// Writing a <see cref="BuffTimerSet"/> and proving a <see cref="BuffDue"/> from it: the same proof, row for row, as the
	/// controller's look at its buffs (<see cref="BuffDueRules.Include"/> over every buff, a buff without a template
	/// blocking). Pure and allocation-free except when the rows grow.
	/// </summary>
	public static class BuffTimerSetRules
	{
		/// <summary>Starts writing <paramref name="count"/> rows: the set describes nothing until <see cref="End"/>.</summary>
		public static void Begin(ref BuffTimerSet set, int count)
		{
			if (set.Rows == null || set.Rows.Length < count)
			{
				int capacity = set.Rows == null ? 4 : set.Rows.Length;
				while (capacity < count)
				{
					capacity *= 2;
				}
				set.Rows = new BuffTimerRow[capacity];
			}
			set.Count = 0;
			set.Valid = 0;
			set.HeldStep = 0;
			set.HeldTickDelta = 0f;
		}

		/// <summary>Adds the next buff's row, in the order the owner walks its buffs.</summary>
		public static void Add(ref BuffTimerSet set, int templateId, uint expiryTick, uint nextTickTick, bool provable)
		{
			if (set.Rows == null || set.Count == set.Rows.Length)
			{
				BuffTimerRow[] grown = new BuffTimerRow[set.Rows == null ? 4 : set.Rows.Length * 2];
				if (set.Rows != null)
				{
					Array.Copy(set.Rows, grown, set.Count);
				}
				set.Rows = grown;
			}
			set.Rows[set.Count++] = new BuffTimerRow
			{
				TemplateId = templateId,
				ExpiryTick = expiryTick,
				NextTickTick = nextTickTick,
				Provable = provable ? (byte)1 : (byte)0,
			};
		}

		/// <summary>
		/// Finishes the rows at the owner's change count <paramref name="version"/>, with the kind of quiet step whose
		/// bookkeeping every buff held (0 for none) and the tick length it was done with.
		/// </summary>
		public static void End(ref BuffTimerSet set, uint version, byte heldStep, float heldTickDelta)
		{
			set.Version = version;
			set.HeldStep = heldStep;
			set.HeldTickDelta = heldStep != 0 ? heldTickDelta : 0f;
			set.Valid = 1;
		}

		/// <summary>
		/// Records that every buff now holds a quiet step's bookkeeping for <paramref name="step"/> and
		/// <paramref name="tickDelta"/>, at the owner's change count <paramref name="version"/>: the bookkeeping may have raised
		/// the count, but it moves no timer, so rows that were current stay true. Call it only on rows that were current
		/// before the bookkeeping ran.
		/// </summary>
		public static void Settle(ref BuffTimerSet set, uint version, byte step, float tickDelta)
		{
			set.Version = version;
			set.HeldStep = step;
			set.HeldTickDelta = tickDelta;
		}

		/// <summary>True when the rows describe the owner's buffs as they are now (<paramref name="version"/>, <paramref name="count"/>).</summary>
		public static bool IsCurrent(in BuffTimerSet set, uint version, int count) =>
			set.Valid != 0 && set.Version == version && set.Count == count;

		/// <summary>
		/// Proves <paramref name="due"/> from the rows at <paramref name="tick"/>, stamped with the rows' change count: true when
		/// no buff is due then. A quiet proof also records the bookkeeping the rows say every buff holds
		/// (<see cref="BuffDueRules.Settle"/>).
		/// </summary>
		/// <remarks>
		/// Stops at the first row that is due (or cannot be proved): the proof then says only that this tick has work, as the
		/// controller's own look does.
		/// </remarks>
		public static bool Prove(ref BuffDue due, in BuffTimerSet set, uint tick)
		{
			BuffDueRules.Begin(ref due, set.Version, set.Count, tick);
			BuffTimerRow[] rows = set.Rows;
			for (int i = 0; i < set.Count; i++)
			{
				if (rows[i].Provable == 0)
				{
					BuffDueRules.Block(ref due);
					return false;
				}
				if (!BuffDueRules.Include(ref due, rows[i].ExpiryTick, rows[i].NextTickTick))
				{
					return false;
				}
			}
			if (set.HeldStep != 0)
			{
				BuffDueRules.Settle(ref due, set.Version, set.HeldStep, set.HeldTickDelta);
			}
			return true;
		}

		/// <summary>
		/// The rows that a step at <paramref name="tick"/> would act on (<see cref="BuffTimerRules.IsDue"/>, or no template),
		/// written to <paramref name="into"/> as row indices in walk order while it has room; returns how many there are.
		/// </summary>
		public static int CollectDue(in BuffTimerSet set, uint tick, int[] into)
		{
			int found = 0;
			BuffTimerRow[] rows = set.Rows;
			for (int i = 0; i < set.Count; i++)
			{
				if (rows[i].Provable == 0 || BuffTimerRules.IsDue(rows[i].ExpiryTick, rows[i].NextTickTick, tick))
				{
					if (into != null && found < into.Length)
					{
						into[found] = i;
					}
					found++;
				}
			}
			return found;
		}
	}
}
