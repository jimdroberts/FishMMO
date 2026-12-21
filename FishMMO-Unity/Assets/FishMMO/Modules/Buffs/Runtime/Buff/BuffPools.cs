using System.Collections.Generic;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>What a full buff pool does with a buff that is not on the character yet.</summary>
	public enum BuffPoolVerdict
	{
		/// <summary>The pool has room: add it.</summary>
		Admit,

		/// <summary>The pool is full: remove the named buff, then add it.</summary>
		Replace,

		/// <summary>The pool is full and nothing may make way: the buff does not land.</summary>
		Refuse,
	}

	/// <summary>One buff in a pool, as <see cref="BuffPools.Decide"/> weighs it.</summary>
	public readonly struct BuffPoolEntry
	{
		/// <summary>The buff's template, which is also its key on the character.</summary>
		public readonly int TemplateID;

		/// <summary>When it was last applied (a refresh or a new stack counts): larger is newer.</summary>
		public readonly ulong ApplicationOrder;

		/// <summary>Its absolute expiry tick, or <see cref="NetworkLoopManager.UnsetTick"/> for one with no end.</summary>
		public readonly uint ExpiryTick;

		public BuffPoolEntry(int templateID, ulong applicationOrder, uint expiryTick)
		{
			TemplateID = templateID;
			ApplicationOrder = applicationOrder;
			ExpiryTick = expiryTick;
		}
	}

	/// <summary>
	/// The rule for a full NPC buff or debuff pool (<see cref="FishMMO.Shared.Core.NpcStorageCaps"/>). Pure: the
	/// controller hands it one pool's entries and acts on the verdict through its normal removal path.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>First applied goes.</b> By default the buff applied longest ago makes way. A refresh or a new stack is an
	/// application, so a buff something keeps renewing (an aura, a channel) is always among the newest.
	/// </para>
	/// <para>
	/// <b>Least time left, by the incoming template's choice.</b> When the INCOMING buff's template sets
	/// <see cref="BaseBuffTemplate.ReplaceLeastTimeLeft"/>, the pool's buff closest to running out makes way instead,
	/// but only for a buff that would outlast it: one that would end sooner is refused, since it would replace a buff
	/// with more of itself left. A buff with no end (permanent, or lasting until removed) counts as never running out.
	/// </para>
	/// </remarks>
	public static class BuffPools
	{
		/// <summary>
		/// Decides what happens to a buff that is not on the character, given the entries already in its pool.
		/// </summary>
		/// <param name="pool">The buffs in the incoming buff's pool (buffs or debuffs), in template order.</param>
		/// <param name="capacity">The pool's cap.</param>
		/// <param name="replaceLeastTimeLeft">The incoming template's <see cref="BaseBuffTemplate.ReplaceLeastTimeLeft"/>.</param>
		/// <param name="incomingExpiryTick">When the incoming buff would expire if applied now.</param>
		/// <param name="currentTick">The tick it is applied on, in the same domain as the expiry ticks.</param>
		/// <param name="replaceTemplateID">The buff to remove for <see cref="BuffPoolVerdict.Replace"/>; 0 otherwise.</param>
		/// <returns>Admit, replace one, or refuse.</returns>
		public static BuffPoolVerdict Decide(IReadOnlyList<BuffPoolEntry> pool, int capacity, bool replaceLeastTimeLeft,
			uint incomingExpiryTick, uint currentTick, out int replaceTemplateID)
		{
			replaceTemplateID = 0;
			int count = pool != null ? pool.Count : 0;
			if (count < capacity)
			{
				return BuffPoolVerdict.Admit;
			}
			if (count == 0)
			{
				// A cap of zero holds nothing.
				return BuffPoolVerdict.Refuse;
			}

			int chosen = 0;
			if (replaceLeastTimeLeft)
			{
				ulong least = RemainingTicks(pool[0].ExpiryTick, currentTick);
				for (int i = 1; i < count; ++i)
				{
					ulong remaining = RemainingTicks(pool[i].ExpiryTick, currentTick);
					// Ties go to the first applied, so the two rules agree whenever time left does not separate them.
					if (remaining < least || (remaining == least && pool[i].ApplicationOrder < pool[chosen].ApplicationOrder))
					{
						least = remaining;
						chosen = i;
					}
				}
				if (RemainingTicks(incomingExpiryTick, currentTick) <= least)
				{
					return BuffPoolVerdict.Refuse;
				}
			}
			else
			{
				for (int i = 1; i < count; ++i)
				{
					if (pool[i].ApplicationOrder < pool[chosen].ApplicationOrder)
					{
						chosen = i;
					}
				}
			}

			replaceTemplateID = pool[chosen].TemplateID;
			return BuffPoolVerdict.Replace;
		}

		/// <summary>
		/// Ticks until <paramref name="expiryTick"/> from <paramref name="currentTick"/>, wrap-safe; 0 once reached, and
		/// <see cref="ulong.MaxValue"/> for a buff with no end.
		/// </summary>
		public static ulong RemainingTicks(uint expiryTick, uint currentTick)
		{
			if (expiryTick == NetworkLoopManager.UnsetTick)
			{
				return ulong.MaxValue;
			}
			int remaining = (int)(expiryTick - currentTick);
			return remaining > 0 ? (ulong)remaining : 0UL;
		}
	}
}
