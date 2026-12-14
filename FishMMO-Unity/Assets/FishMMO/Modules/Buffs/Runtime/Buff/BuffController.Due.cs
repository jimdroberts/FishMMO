using System.Collections.Generic;
using FishMMO.Core;
using BuffDue = FishMMO.Buffs.BuffDue;
using BuffDueRules = FishMMO.Buffs.BuffDueRules;
using BuffTimerRules = FishMMO.Buffs.BuffTimerRules;
using BuffTimerSet = FishMMO.Buffs.BuffTimerSet;
using BuffTimerSetRules = FishMMO.Buffs.BuffTimerSetRules;

namespace FishMMO.Shared
{
	/// <summary>
	/// When a step of this character's buffs has nothing to do (<see cref="IsQuietTick"/>), proved once and then read from the
	/// <see cref="BuffDue"/> on its Core entity; the proof is made from the buffs' timers written as rows on the same entity
	/// (<see cref="BuffTimerSet"/>), by this controller or by the player-state stage (<c>BuffDueSystem</c>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Almost every server tick steps no buff: nothing fires, nothing expires. Finding that out used to be a walk over every
	/// buff on every character on every tick, and the walk's bookkeeping wrote the same values to every buff again. The
	/// proof says from which tick to which nothing is due, and that the bookkeeping is already in place; it holds while the
	/// change count (<see cref="DueVersion"/>) stands still. While it holds on the server, the controller sleeps
	/// (<see cref="TrySleep"/>): it is not called at all.
	/// </para>
	/// <para>
	/// <b>What raises the count.</b> Every change to the set of buffs (<see cref="buffsVersion"/>: each add and removal here,
	/// and every hand-out of <see cref="Buffs"/>, which a caller may change), and every change to a held buff's timers or
	/// per-step bookkeeping: <see cref="Buff.ExpiryTick"/>, <see cref="Buff.NextTickTick"/>, its step flags and tick length
	/// tell the controller that last wrote them as rows (<see cref="Buff.ClaimTimers"/>), whoever writes them: apply,
	/// stacking, renewal, the periodic tick, expiry, the reconcile restore, the spawn payload, the pre-replicate translation,
	/// a database restore, an observer's countdown, or code outside this module. Writing the rows claims every buff before
	/// reading it, so a buff added since the last rows (which raised the count) is claimed before it is trusted. Every rise
	/// also wakes a sleeping controller.
	/// </para>
	/// </remarks>
	public partial class BuffController
	{
		/// <summary>Raised by every change to a held buff's timers or per-step bookkeeping (<see cref="NoteBuffChanged"/>).</summary>
		private uint timerVersion;

		/// <summary>The proof while the character has no entity with a <see cref="BuffDue"/>: not yet spawned, a client with no Core world, or a test.</summary>
		private BuffDue localDue;

		/// <summary>The timer rows while the character has no entity with a <see cref="BuffTimerSet"/>.</summary>
		private BuffTimerSet localTimers = BuffTimerSet.Create();

		/// <summary>The entity whose components were last found, so the next lookup skips the character.</summary>
		private EntityLink dueLink;

		/// <summary>True when <see cref="dueLink"/>'s entity has a <c>PlayerStep</c>: a player, whose batched steps can sleep.</summary>
		private bool dueLinkSteps;

		/// <summary>A buff this controller wrote as a row changed a timer or its per-step bookkeeping: the proof is stale.</summary>
		internal void NoteBuffChanged()
		{
			unchecked
			{
				timerVersion++;
			}
			WakeStage();
		}

		/// <summary>The set of buffs changed (an add, a removal, or the dictionary handed out): the proof is stale.</summary>
		private void NoteSetChanged()
		{
			unchecked
			{
				buffsVersion++;
			}
			// The set changed: the reconcile's buff list may too (count and order included).
			reconcilePart.Note();
			WakeStage();
			TellBuffSetChanged();
		}

		/// <summary>
		/// The change count a proof is stamped with: the set's count plus the buffs' count. Each only ever rises, so the sum
		/// rises with every change; it comes back to a stamped value only after 2^32 changes.
		/// </summary>
		private uint DueVersion => unchecked(buffsVersion + timerVersion);

		/// <summary>
		/// True when the character has a live Core entity (kept in <see cref="dueLink"/>). Moving to a new entity, or losing
		/// one, raises the change count, so a proof or rows made in the other place are never trusted.
		/// </summary>
		private bool TryLink(out World world, out Entity entity)
		{
			world = dueLink.World;
			if (world is not null)
			{
				if (world.IsAlive(dueLink.Entity))
				{
					entity = dueLink.Entity;
					return true;
				}
				dueLink = EntityLink.None;
				dueLinkSteps = false;
				NoteBuffChanged();
			}
			BaseCharacter host = Host;
			if (host is not null)
			{
				EntityLink link = host.CoreLink;
				if (link.IsValid && link.World.Store<BuffDue>().Has(link.Entity))
				{
					LinkEntity(link);
					world = link.World;
					entity = link.Entity;
					return true;
				}
			}
			world = null;
			entity = default;
			return false;
		}

		/// <summary>Takes <paramref name="link"/>'s entity as this character's (the character's own lookup, or a test's).</summary>
		internal void LinkEntity(EntityLink link)
		{
			dueLink = link;
			dueLinkSteps = link.World is not null && link.World.Store<PlayerStep>().Has(link.Entity);
			NoteBuffChanged();
		}

		/// <summary>
		/// The proof: the <see cref="BuffDue"/> on the character's Core entity when it has one, else <see cref="localDue"/>.
		/// </summary>
		/// <remarks>
		/// A reference into a component store, which moves when the store grows: take it again after anything that could add
		/// an entity, never hold it across one. Nothing between taking it and the end of a step's use of it does.
		/// </remarks>
		private ref BuffDue Due
		{
			get
			{
				if (TryLink(out World world, out Entity entity))
				{
					ComponentStore<BuffDue> store = world.Store<BuffDue>();
					if (store.TryGetIndex(entity, out int index))
					{
						return ref store.At(index);
					}
				}
				return ref localDue;
			}
		}

		/// <summary>
		/// The timer rows: the <see cref="BuffTimerSet"/> on the character's Core entity when it has one, else
		/// <see cref="localTimers"/>. A store reference, like <see cref="Due"/>.
		/// </summary>
		private ref BuffTimerSet Timers
		{
			get
			{
				if (TryLink(out World world, out Entity entity))
				{
					ComponentStore<BuffTimerSet> store = world.Store<BuffTimerSet>();
					if (store.TryGetIndex(entity, out int index))
					{
						return ref store.At(index);
					}
				}
				return ref localTimers;
			}
		}

		/// <summary>
		/// True when <see cref="Tick"/> at <paramref name="currentTick"/> has nothing to do beyond its bookkeeping, which this
		/// then does (when it is not already in place): no buff fires or expires (<see cref="BuffTimerRules.IsDue"/>) and no
		/// one listens to the per-tick event. Almost every tick on the server.
		/// </summary>
		/// <remarks>
		/// The answer is the walk's (every buff read with <see cref="BuffTimerRules.IsDue"/>, a buff without a template never
		/// quiet), taken from the proof while it holds and from the rows (written again when they are stale) when it does not.
		/// The bookkeeping is what the full walk leaves on a buff with nothing due (its tick length, and the replay and
		/// authority flags); once every buff holds it for this kind of step, writing it again would change nothing, and the
		/// proof says so.
		/// </remarks>
		private bool IsQuietTick(uint currentTick)
		{
			if (!isReplayingTick && FishMMO.Shared.Core.IBuffController.OnBuffTick != null)
			{
				return false;
			}
			ref BuffDue due = ref Due;
			uint version = DueVersion;
			int count = buffs.Count;
			bool authoritative = IsAuthoritativePeer;
			byte step = BuffDueRules.Step(isReplayingTick, authoritative);
			if (BuffDueRules.IsQuiet(in due, version, count, currentTick))
			{
				if (BuffDueRules.IsSettled(in due, step, tickDelta))
				{
					return true;
				}
			}
			else if (BuffDueRules.IsKnownDue(in due, version, count, currentTick) ||
				!ProveQuiet(ref due, version, currentTick, isReplayingTick, authoritative))
			{
				return false;
			}
			else if (BuffDueRules.IsSettled(in due, step, tickDelta))
			{
				// The rows said every buff already holds this step's bookkeeping.
				return true;
			}

			// What the full walk does for a buff with nothing due.
			List<Buff> orderedBuffs = OrderedBuffs();
			for (int i = 0; i < orderedBuffs.Count; i++)
			{
				Buff buff = orderedBuffs[i];
				buff.SetTickDelta(tickDelta);
				buff.NoteQuietTick(isReplayingTick, authoritative);
			}
			// The bookkeeping may have raised the count itself; the timers the proof and the rows read are untouched.
			uint settled = DueVersion;
			BuffDueRules.Settle(ref due, settled, step, tickDelta);
			ref BuffTimerSet timers = ref Timers;
			if (BuffTimerSetRules.IsCurrent(in timers, version, count))
			{
				BuffTimerSetRules.Settle(ref timers, settled, step, tickDelta);
			}
			return true;
		}

		/// <summary>
		/// Proves the buffs at <paramref name="tick"/> from their timer rows, written again first when they are not the buffs'
		/// as they are now (<paramref name="version"/>); the proof is stamped with <paramref name="version"/>. True when
		/// nothing is due.
		/// </summary>
		private bool ProveQuiet(ref BuffDue due, uint version, uint tick, bool replaying, bool authoritative)
		{
			ref BuffTimerSet timers = ref Timers;
			if (!BuffTimerSetRules.IsCurrent(in timers, version, buffs.Count))
			{
				WriteTimers(ref timers, version, replaying, authoritative);
			}
			return BuffTimerSetRules.Prove(ref due, in timers, tick);
		}

		/// <summary>
		/// Writes every buff's timers as a row, in key order, stamped with <paramref name="version"/>, claiming each buff first
		/// so its later changes reach this controller; and whether every buff already holds a quiet step's bookkeeping of this
		/// kind (<see cref="Buff.HoldsQuietBookkeeping"/>).
		/// </summary>
		private void WriteTimers(ref BuffTimerSet timers, uint version, bool replaying, bool authoritative)
		{
			List<Buff> orderedBuffs = OrderedBuffs();
			BuffTimerSetRules.Begin(ref timers, orderedBuffs.Count);
			bool held = true;
			for (int i = 0; i < orderedBuffs.Count; i++)
			{
				Buff buff = orderedBuffs[i];
				// Unity's null: a template destroyed under a held buff counts as none, as the step treats it.
				if (buff == null || buff.Template == null)
				{
					BuffTimerSetRules.Add(ref timers, 0, BuffTimerRules.NoTick, BuffTimerRules.NoTick, false);
					held = false;
					continue;
				}
				buff.ClaimTimers(this);
				// A template with no periodic tick never ticks, whatever its next-tick stamp says (Buff.TryTick returns before
				// reading it): a restore stamps one from a saved tick time of zero, which would read as due on every tick.
				uint nextTick = Buff.DurationToTicks(buff.Template.TickRate, tickDelta) == 0u ? BuffTimerRules.NoTick : buff.NextTickTick;
				BuffTimerSetRules.Add(ref timers, buff.Template.ID, buff.ExpiryTick, nextTick, true);
				if (held && !buff.HoldsQuietBookkeeping(replaying, authoritative, tickDelta))
				{
					held = false;
				}
			}
			BuffTimerSetRules.End(ref timers, version, held ? BuffDueRules.Step(replaying, authoritative) : (byte)0, tickDelta);
		}

		/// <summary>
		/// After a batched server step that ran the buffs (something was due, or they changed): writes their timers as rows
		/// for the player-state stage to prove (<c>BuffDueSystem</c>), unless the proof or the rows already describe them.
		/// </summary>
		private void WriteTimersForStage()
		{
			ref BuffDue due = ref Due;
			uint version = DueVersion;
			int count = buffs.Count;
			if (BuffDueRules.IsCurrent(in due, version, count))
			{
				return;
			}
			ref BuffTimerSet timers = ref Timers;
			if (BuffTimerSetRules.IsCurrent(in timers, version, count))
			{
				return;
			}
			WriteTimers(ref timers, version, false, IsAuthoritativePeer);
		}
	}
}
