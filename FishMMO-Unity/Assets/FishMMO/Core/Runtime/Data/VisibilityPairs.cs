using System;

namespace FishMMO.Core
{
	/// <summary>
	/// What a viewer keeps about one object it may observe: the object's place in the viewer's last ranking, and the
	/// records that outlive a ranking (when it came into view, when the budget took it out, the last blow between them).
	/// One cell of the viewer's <see cref="CellMap{T}"/>, keyed by the object's id.
	/// </summary>
	/// <remarks>
	/// The ranking's part (<see cref="Flags"/>, <see cref="Rank"/>, <see cref="Budget"/>, <see cref="Standing"/>) belongs to
	/// the ranking numbered <see cref="RankingGen"/>: a new ranking moves the viewer's number on, and every cell written by
	/// an older one reads as not ranked, not pinned, not left out, without being visited. The records in
	/// <see cref="Holds"/> are kept until the rules drop them.
	/// </remarks>
	public struct VisibilityPair
	{
		/// <summary>The viewer's ranking the ranking fields were written by.</summary>
		public uint RankingGen;
		/// <summary>Rank within the object's classification, 0 the most relevant (<see cref="VisibilityPairRules.Ranked"/>).</summary>
		public int Rank;
		/// <summary>The classification's visibility budget the rank is measured against; 0 for none.</summary>
		public int Budget;
		/// <summary>Rank over how many of the classification the viewer is shown (<see cref="VisibilityPairRules.HasStanding"/>).</summary>
		public float Standing;
		/// <summary>The tick the object came into view (<see cref="VisibilityPairRules.HeldVisible"/>).</summary>
		public uint VisibleSince;
		/// <summary>The tick the budget took the object out of view (<see cref="VisibilityPairRules.HeldHidden"/>).</summary>
		public uint HiddenSince;
		/// <summary>The tick of the latest blow either way between viewer and object (<see cref="VisibilityPairRules.Blow"/>).</summary>
		public uint BlowTick;
		/// <summary>The ranking's flags, read only while <see cref="RankingGen"/> is the viewer's current ranking.</summary>
		public byte Flags;
		/// <summary>Which of the records that outlive a ranking are set.</summary>
		public byte Holds;
	}

	/// <summary>The settings the visibility rules read: hysteresis and the two minimum times.</summary>
	public struct VisibilityHoldSettings
	{
		/// <summary>How much wider the budget is for an object already in view (0.2 = 20%).</summary>
		public float Hysteresis;
		/// <summary>Least ticks an object the budget let in stays in view before the budget may take it out.</summary>
		public uint MinimumVisibleTicks;
		/// <summary>Least ticks an object the budget took out stays out before the budget may let it back.</summary>
		public uint MinimumHiddenTicks;
		/// <summary>How far from the cut (in standing) an object must be for the holds to let go of it at once.</summary>
		public float StandingMargin;
	}

	/// <summary>
	/// The visibility budget's per-pair decision, over a viewer's <see cref="CellMap{T}"/> of <see cref="VisibilityPair"/>:
	/// pins, the byte budget's evictions, the rank cut with hysteresis, and the minimum times in and out of view.
	/// </summary>
	/// <remarks>
	/// Pure and engine-free: the engine side asks <see cref="Decide"/> for every (viewer, object) pair its observer sweep
	/// tests, and the ranking writes the cells. Equivalent, rule for rule, to the per-viewer dictionaries it replaces
	/// (Core.Tests VisibilityPairTests run both side by side).
	/// </remarks>
	public static class VisibilityPairRules
	{
		/* Ranking flags (VisibilityPair.Flags), valid for the current ranking only. */

		/// <summary>The ranking ranked the object (<see cref="VisibilityPair.Rank"/>, <see cref="VisibilityPair.Budget"/>).</summary>
		public const byte Ranked = 1;
		/// <summary>The ranking gave the object a standing (<see cref="VisibilityPair.Standing"/>).</summary>
		public const byte HasStanding = 2;
		/// <summary>Pinned: never left out (party, target, a fight, an own pet, a fresh blow).</summary>
		public const byte Pinned = 4;
		/// <summary>Left out by the viewer's byte budget.</summary>
		public const byte Evicted = 8;
		/// <summary>Within the viewer's engagement range.</summary>
		public const byte Engaged = 16;

		/* Records (VisibilityPair.Holds), kept across rankings. */

		/// <summary><see cref="VisibilityPair.VisibleSince"/> is set.</summary>
		public const byte HeldVisible = 1;
		/// <summary><see cref="VisibilityPair.HiddenSince"/> is set.</summary>
		public const byte HeldHidden = 2;
		/// <summary><see cref="VisibilityPair.BlowTick"/> is set.</summary>
		public const byte Blow = 4;

		/// <summary>True when the current ranking (<paramref name="gen"/>) set <paramref name="flag"/> on the cell.</summary>
		public static bool Has(in VisibilityPair pair, uint gen, byte flag) => pair.RankingGen == gen && (pair.Flags & flag) != 0;

		/// <summary>
		/// The slot of <paramref name="objectId"/>'s cell for writing the current ranking (<paramref name="gen"/>): added when
		/// missing, and its ranking fields cleared when an older ranking wrote them.
		/// </summary>
		public static int ForRanking(CellMap<VisibilityPair> map, int objectId, uint gen)
		{
			int index = map.GetOrAdd(objectId, out _);
			ref VisibilityPair pair = ref map.At(index);
			if (pair.RankingGen != gen)
			{
				pair.RankingGen = gen;
				pair.Flags = 0;
				pair.Rank = 0;
				pair.Budget = 0;
				pair.Standing = 0f;
			}
			return index;
		}

		/// <summary>The object's standing under the current ranking, when it has one.</summary>
		public static bool TryGetStanding(CellMap<VisibilityPair> map, uint gen, int objectId, out float standing)
		{
			int index = map.IndexOf(objectId);
			if (index >= 0 && Has(map.At(index), gen, HasStanding))
			{
				standing = map.At(index).Standing;
				return true;
			}
			standing = 0f;
			return false;
		}

		/// <summary>
		/// The budget's verdict before the holds, for a viewer that has been ranked: pinned in, left out by the byte budget,
		/// in when unranked (out of range this pass: the distance condition's business, not the budget's), else the rank
		/// against the classification's budget, widened by the hysteresis while the object is in view.
		/// </summary>
		public static bool WithinBudget(CellMap<VisibilityPair> map, uint gen, int objectId, bool currentlyVisible, float hysteresis)
		{
			int index = map.IndexOf(objectId);
			return index < 0 || WithinBudget(map.At(index), gen, currentlyVisible, hysteresis);
		}

		private static bool WithinBudget(in VisibilityPair pair, uint gen, bool currentlyVisible, float hysteresis)
		{
			if (pair.RankingGen != gen)
			{
				return true;
			}
			byte flags = pair.Flags;
			if ((flags & Pinned) != 0)
			{
				return true;
			}
			if ((flags & Evicted) != 0)
			{
				return false;
			}
			if ((flags & Ranked) == 0)
			{
				return true;
			}
			int budget = pair.Budget;
			if (budget <= 0)
			{
				return true;
			}
			if (currentlyVisible)
			{
				budget = (int)Math.Ceiling(budget * (1f + hysteresis));
			}
			return pair.Rank < budget;
		}

		/// <summary>
		/// Whether a ranked viewer may observe the object now: the budget's verdict (<see cref="WithinBudget(CellMap{VisibilityPair}, uint, int, bool, float)"/>),
		/// then the minimum time in view, then the minimum time out of it. Records the moments those times run from.
		/// </summary>
		/// <param name="map">The viewer's cells.</param>
		/// <param name="gen">The viewer's current ranking.</param>
		/// <param name="objectId">The object.</param>
		/// <param name="currentlyVisible">True when the viewer observes the object already.</param>
		/// <param name="now">The tick.</param>
		/// <param name="settings">Hysteresis and minimum times.</param>
		public static bool Decide(CellMap<VisibilityPair> map, uint gen, int objectId, bool currentlyVisible, uint now, in VisibilityHoldSettings settings)
		{
			int index = map.IndexOf(objectId);
			bool within = index < 0 || WithinBudget(map.At(index), gen, currentlyVisible, settings.Hysteresis);

			/* The minimum time in view. Only the budget's own verdict is held: the distance condition still removes anything
			 * out of range, and a pin never reaches a "no" here. */
			bool visible;
			if (!currentlyVisible)
			{
				if (index >= 0)
				{
					map.At(index).Holds &= unchecked((byte)~HeldVisible);
				}
				visible = within;
			}
			else
			{
				if (index < 0)
				{
					index = map.GetOrAdd(objectId, out _);
				}
				ref VisibilityPair pair = ref map.At(index);
				if ((pair.Holds & HeldVisible) == 0)
				{
					pair.VisibleSince = now;
					pair.Holds |= HeldVisible;
				}
				// Well outside what the viewer is shown: it would be holding a place a more relevant object needs.
				bool farOutside = Has(pair, gen, HasStanding) && pair.Standing > 1f + settings.StandingMargin;
				visible = !within && now - pair.VisibleSince < settings.MinimumVisibleTicks && !farOutside || within;
			}

			/* The minimum time out of view: unless pinned, within the viewer's engagement range, or now well inside the cut. */
			if (currentlyVisible)
			{
				if (!visible)
				{
					ref VisibilityPair pair = ref map.At(index);
					pair.HiddenSince = now;
					pair.Holds |= HeldHidden;
				}
				return visible;
			}
			if (!visible || index < 0 || (map.At(index).Holds & HeldHidden) == 0)
			{
				return visible;
			}
			ref VisibilityPair held = ref map.At(index);
			bool exempt = Has(held, gen, Pinned) || Has(held, gen, Engaged) ||
				(Has(held, gen, HasStanding) && held.Standing < 1f - settings.StandingMargin);
			if (!exempt && now - held.HiddenSince < settings.MinimumHiddenTicks)
			{
				return false;
			}
			held.Holds &= unchecked((byte)~HeldHidden);
			return true;
		}

		/// <summary>True when a blow between viewer and object is no more than <paramref name="memoryTicks"/> old.</summary>
		public static bool HasRecentBlow(CellMap<VisibilityPair> map, int objectId, uint now, uint memoryTicks)
		{
			int index = map.IndexOf(objectId);
			if (index < 0)
			{
				return false;
			}
			ref VisibilityPair pair = ref map.At(index);
			return (pair.Holds & Blow) != 0 && now - pair.BlowTick <= memoryTicks;
		}

		/// <summary>Records a blow between viewer and object at <paramref name="now"/>; true when one was already recorded.</summary>
		public static bool NoteBlow(CellMap<VisibilityPair> map, int objectId, uint now)
		{
			int index = map.GetOrAdd(objectId, out _);
			ref VisibilityPair pair = ref map.At(index);
			bool known = (pair.Holds & Blow) != 0;
			pair.BlowTick = now;
			pair.Holds |= Blow;
			return known;
		}

		/// <summary>Drops every blow older than <paramref name="memoryTicks"/>; returns how many blows are left.</summary>
		public static int ForgetOldBlows(CellMap<VisibilityPair> map, uint now, uint memoryTicks)
		{
			int left = 0;
			int[] keys = map.Keys;
			VisibilityPair[] values = map.Values;
			for (int i = 0; i < keys.Length; i++)
			{
				if (keys[i] == CellMap<VisibilityPair>.EmptyKey || (values[i].Holds & Blow) == 0)
				{
					continue;
				}
				if (now - values[i].BlowTick > memoryTicks)
				{
					values[i].Holds &= unchecked((byte)~Blow);
				}
				else
				{
					left++;
				}
			}
			return left;
		}

		/// <summary>
		/// Drops the minimum-time records old enough to hold nothing any more (a hidden record at least
		/// <paramref name="minimumHiddenTicks"/> old lets the object back the moment the budget does, as no record would),
		/// then every cell left with nothing in it: no current ranking and no record.
		/// </summary>
		public static void Compact(CellMap<VisibilityPair> map, uint gen, uint now, uint minimumHiddenTicks)
		{
			int[] keys = map.Keys;
			VisibilityPair[] values = map.Values;
			for (int i = 0; i < keys.Length;)
			{
				if (keys[i] == CellMap<VisibilityPair>.EmptyKey)
				{
					i++;
					continue;
				}
				ref VisibilityPair pair = ref values[i];
				if ((pair.Holds & HeldHidden) != 0 && now - pair.HiddenSince >= minimumHiddenTicks)
				{
					pair.Holds &= unchecked((byte)~HeldHidden);
				}
				if (pair.Holds == 0 && pair.RankingGen != gen)
				{
					// Another cell may move into this slot: look at it again.
					map.RemoveAt(i);
					continue;
				}
				i++;
			}
		}

		/// <summary>Drops the minimum-time records of a viewer no longer ranked (gone): blows are kept until they age out.</summary>
		public static void ForgetHolds(CellMap<VisibilityPair> map)
		{
			int[] keys = map.Keys;
			VisibilityPair[] values = map.Values;
			for (int i = 0; i < keys.Length; i++)
			{
				if (keys[i] != CellMap<VisibilityPair>.EmptyKey)
				{
					values[i].Holds &= Blow;
				}
			}
		}
	}
}
