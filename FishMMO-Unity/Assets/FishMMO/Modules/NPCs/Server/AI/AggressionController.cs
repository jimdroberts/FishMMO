using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Manages an aggression (threat) table for a single NPC. Tracks threat from damage,
	/// healing, resource expenditure, and arbitrary point adjustments. Threat decays over
	/// time. Target selection uses both raw threat points and a vulnerability multiplier
	/// based on the target's current health and mana percentages.
	/// <para>
	/// Plain C# class — one instance per NPC, owned by <see cref="AggressionState"/>.
	/// </para>
	/// </summary>
	public class AggressionController
	{
		/// <summary>Points per 1 damage dealt to the NPC.</summary>
		public float DamageWeight = 1.0f;

		/// <summary>Points per 1 healing witnessed on an enemy of the NPC.</summary>
		public float HealingWeight = 0.6f;

		/// <summary>Points per 1 resource point (mana/stamina) spent casting near the NPC.</summary>
		public float ResourceWeight = 0.4f;

		/// <summary>Flat points added per hit regardless of damage amount.</summary>
		public float HitBonusPoints = 5.0f;

		/// <summary>Points per second each entry decays while no new events arrive.</summary>
		public float DecayRate = 3.0f;

		/// <summary>Seconds after last event before a zero-point entry is removed.</summary>
		public float StaleEntryTimeout = 30.0f;

		/// <summary>Chance (0-1) to pick a secondary target for variety.</summary>
		public float TargetVarietyChance = 0.15f;

		/// <summary>
		/// Multiplier applied to threat points for targets below 30% health.
		/// Makes the AI prefer to finish off wounded enemies.
		/// </summary>
		public float LowHealthThreatMultiplier = 1.5f;

		/// <summary>
		/// Multiplier applied to threat points for targets below 20% mana.
		/// Makes the AI pressure casters who are running out of resources.
		/// </summary>
		public float LowResourceThreatMultiplier = 1.3f;

		/// <summary>Health threshold (0-1) below which LowHealthThreatMultiplier activates.</summary>
		public float LowHealthThreshold = 0.3f;

		/// <summary>Resource threshold (0-1) below which LowResourceThreatMultiplier activates.</summary>
		public float LowResourceThreshold = 0.2f;

		/// <summary>
		/// Hard cap on how many characters this table tracks at once, for fixed-size storage: the archetype's
		/// <c>MaxThreatEntries</c>, otherwise <see cref="NpcStorageCaps.DefaultMaxThreatEntries"/>. Never below 1.
		/// </summary>
		/// <remarks>
		/// A full table takes a new character only by replacing the entry with the LOWEST raw threat, and only when the
		/// newcomer's threat is higher; the current target (<see cref="CurrentTargetId"/>) is never replaced. Lowering
		/// the cap below the current count removes nothing: the table simply takes no one new until it has room.
		/// </remarks>
		public int MaxEntries = NpcStorageCaps.DefaultMaxThreatEntries;

		/// <summary>
		/// The ID of the character this NPC is attacking now, or 0 for none: the one entry a full table never replaces.
		/// Null on a table with no brain (a test's), which protects nobody.
		/// </summary>
		public System.Func<long> CurrentTargetId;

		/// <summary>
		/// Seconds of AI time this table has observed, advanced only by <see cref="Tick"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The staleness clock used to be <see cref="Time.time"/> — Unity's wall clock. That tied
		/// threat expiry to real elapsed time while the decay it is paired with advanced on the AI
		/// tick, so the two disagreed whenever the two rates did: an NPC throttled down to the Far
		/// LOD tier decayed its threat slowly but expired entries at full speed, and a server
		/// hitch expired threat for NPCs that had not run a single update during it.
		/// </para>
		/// <para>
		/// Deriving both from the same tick-advanced clock makes expiry mean "this many seconds of
		/// AI time without an event", which is what the tuning value has always claimed to mean,
		/// and makes the whole table reproducible from a tick count.
		/// </para>
		/// </remarks>
		public float Clock { get; private set; }

		private readonly Dictionary<long, AggressionEntry> table = new Dictionary<long, AggressionEntry>();
		private readonly Stack<AggressionEntry> entryPool = new Stack<AggressionEntry>();
		private readonly List<long> staleKeys = new List<long>();

		/// <summary>
		/// Raised with a character's ID when this table starts tracking it.
		/// </summary>
		/// <remarks>
		/// Together with <see cref="EntryRemoved"/> this is what keeps
		/// <see cref="AggressionDispatcher"/>'s reverse index (character → the NPCs tracking it)
		/// exact. Raised from the one place an entry is created and the three places one is
		/// dropped, so no caller can add or remove threat without the index hearing about it.
		/// Null on a table nothing indexes, such as a test's.
		/// </remarks>
		internal System.Action<long> EntryAdded;

		/// <summary>
		/// Raised with a character's ID when this table stops tracking it: removed, gone stale, or
		/// cleared. See <see cref="EntryAdded"/>.
		/// </summary>
		internal System.Action<long> EntryRemoved;

		/// <summary>The raw aggression table keyed by character ID. Read-only.</summary>
	public IReadOnlyDictionary<long, AggressionEntry> Table => table;

		/// <summary>
		/// The same table as its concrete type, for walks that must not allocate: a <c>foreach</c> over
		/// <see cref="Table"/> boxes the dictionary's enumerator.
		/// </summary>
		internal Dictionary<long, AggressionEntry> Entries => table;
		/// <summary>Number of entries currently tracked in the aggression table.</summary>
	public int Count => table.Count;
		/// <summary>Returns true if any characters are tracked in the table.</summary>
	public bool HasAggression => table.Count > 0;

		/// <summary>
		/// Records damage dealt to this NPC.
		/// </summary>
		/// <returns>False when a full table refused a new attacker (see <see cref="MaxEntries"/>).</returns>
		public bool RecordDamage(long attackerId, int amount)
		{
			float points = amount * DamageWeight + HitBonusPoints;
			if (!TryGetOrCreate(attackerId, points, out AggressionEntry entry))
			{
				return false;
			}
			entry.HitCount++;
			entry.TotalDamage += amount;
			entry.Points += points;
			entry.LastEventTime = Clock;
			return true;
		}

		/// <summary>
		/// Records healing witnessed by this NPC on one of its enemies.
		/// </summary>
		/// <returns>False when a full table refused a new healer (see <see cref="MaxEntries"/>).</returns>
		public bool RecordHealing(long healerId, int amount)
		{
			float points = amount * HealingWeight;
			if (!TryGetOrCreate(healerId, points, out AggressionEntry entry))
			{
				return false;
			}
			entry.TotalHealing += amount;
			entry.Points += points;
			entry.LastEventTime = Clock;
			return true;
		}

		/// <summary>
		/// Records resource expenditure (mana/stamina) from a character casting near this NPC.
		/// Casters who spend heavily to damage or heal draw additional threat.
		/// </summary>
		/// <returns>False when a full table refused a new caster (see <see cref="MaxEntries"/>).</returns>
		public bool RecordResourceSpent(long characterId, int amount)
		{
			float points = amount * ResourceWeight;
			if (!TryGetOrCreate(characterId, points, out AggressionEntry entry))
			{
				return false;
			}
			entry.TotalResourceSpent += amount;
			entry.Points += points;
			entry.LastEventTime = Clock;
			return true;
		}

		/// <summary>
		/// Adds arbitrary points (positive for taunt, negative for de-aggro).
		/// </summary>
		/// <returns>False when a full table refused a new character (see <see cref="MaxEntries"/>).</returns>
		public bool AddPoints(long characterId, float points)
		{
			// A newcomer's entry would start at zero and be clamped, so it brings at most the positive part.
			if (!TryGetOrCreate(characterId, points > 0f ? points : 0f, out AggressionEntry entry))
			{
				return false;
			}
			entry.Points += points;
			if (entry.Points < 0f) entry.Points = 0f;
			entry.LastEventTime = Clock;
			return true;
		}

		/// <summary>
		/// Returns the aggression entry for a character, or null if not tracked.
		/// </summary>
		public AggressionEntry GetEntry(long characterId)
		{
			table.TryGetValue(characterId, out AggressionEntry entry);
			return entry;
		}

		/// <summary>
		/// Returns raw threat points for a character, or 0 if not tracked.
		/// </summary>
		public float GetPoints(long characterId)
		{
			if (table.TryGetValue(characterId, out AggressionEntry entry))
				return entry.Points;
			return 0f;
		}

		/// <summary>
		/// Returns the highest raw threat currently held by any tracked character, optionally
		/// ignoring one of them.
		/// </summary>
		/// <remarks>
		/// Used by <see cref="ApplyTauntAction"/> to place a taunter decisively on top rather than
		/// adding a flat bonus that a long fight has already outgrown.
		/// </remarks>
		/// <param name="excludeCharacterId">Character to leave out of the comparison, or 0 for none.</param>
		/// <returns>The highest threat points, or 0 when nothing is tracked.</returns>
		public float GetHighestPoints(long excludeCharacterId = 0)
		{
			float highest = 0f;
			foreach (KeyValuePair<long, AggressionEntry> pair in table)
			{
				if (pair.Key == excludeCharacterId)
					continue;

				if (pair.Value.Points > highest)
					highest = pair.Value.Points;
			}
			return highest;
		}

		/// <summary>
		/// Computes a threat score for a character, factoring in vulnerability.
		/// Low health and low mana targets get a multiplier so the AI finishes weak enemies
		/// and pressures casters running out of resources.
		/// </summary>
		/// <remarks>
		/// <b>This, not <see cref="GetPoints"/>, is what decides who an NPC attacks</b> — see
		/// <see cref="PickTarget"/>. Anything that means to move a character up or down the target
		/// order has to reason in this space; <c>ApplyTauntAction</c> compared raw points and its
		/// "guarantee" was therefore not one.
		/// </remarks>
		public float GetThreatScore(long characterId, ICharacter character)
		{
			float points = GetPoints(characterId);
			if (points <= 0f || character == null) return points;

			return points * VulnerabilityMultiplier(character);
		}

		/// <summary>
		/// The vulnerability scaling <see cref="GetThreatScore"/> applies to a character's raw points.
		/// </summary>
		/// <remarks>
		/// Split out of <see cref="GetThreatScore"/> so a caller that needs to work backwards from a
		/// desired SCORE to the raw points that produce it uses the same rule the forward direction
		/// does, rather than a second copy of it that can drift.
		/// </remarks>
		/// <param name="character">The character to weigh. Null scores no scaling.</param>
		/// <returns>The multiplier, never less than the neutral 1.</returns>
		public float VulnerabilityMultiplier(ICharacter character)
		{
			float multiplier = 1f;
			if (character == null || !character.TryGet(out ICharacterAttributeController attrs))
			{
				return multiplier;
			}

			if (attrs.TryGetHealthAttribute(out CharacterResourceAttribute health) && health.FinalValue > 0)
			{
				float healthPct = health.CurrentValue / health.FinalValue;
				if (healthPct < LowHealthThreshold)
					multiplier *= LowHealthThreatMultiplier;
			}

			if (attrs.TryGetManaAttribute(out CharacterResourceAttribute mana) && mana.FinalValue > 0)
			{
				float manaPct = mana.CurrentValue / mana.FinalValue;
				if (manaPct < LowResourceThreshold)
					multiplier *= LowResourceThreatMultiplier;
			}

			return multiplier;
		}

		/// <summary>
		/// The largest <see cref="VulnerabilityMultiplier"/> any character could currently receive.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The bound a taunt needs. The table stores raw points and holds no character references,
		/// so it cannot compute another entry's SCORE — but score is bounded above by
		/// <c>raw * this</c> for every entry, so beating <c>highestRaw * this</c> beats every actual
		/// score whichever entry happens to carry it. Both multipliers can apply at once (a caster
		/// that is both wounded and out of mana), so they compound here exactly as they do there.
		/// </para>
		/// <para>
		/// Floored at the neutral 1 per factor, so a multiplier a designer tuned BELOW one cannot
		/// turn this bound into an under-estimate.
		/// </para>
		/// </remarks>
		public float MaximumVulnerabilityMultiplier =>
			Mathf.Max(1f, LowHealthThreatMultiplier) * Mathf.Max(1f, LowResourceThreatMultiplier);

		/// <summary>
		/// Decays all entries and removes stale ones.
		/// </summary>
		public void Tick(float deltaTime)
		{
			// The table's own clock, advanced only here. See the Clock field for why.
			Clock += deltaTime;

			float now = Clock;
			float decay = DecayRate * deltaTime;
			staleKeys.Clear();

			foreach (var kvp in table)
			{
				AggressionEntry entry = kvp.Value;
				entry.Points -= decay;
				if (entry.Points < 0f) entry.Points = 0f;
				if (entry.Points <= 0f && (now - entry.LastEventTime) > StaleEntryTimeout)
					staleKeys.Add(kvp.Key);
			}

			for (int i = 0; i < staleKeys.Count; i++)
			{
				if (table.TryGetValue(staleKeys[i], out AggressionEntry staleEntry))
				{
					table.Remove(staleKeys[i]);
					staleEntry.Reset();
					entryPool.Push(staleEntry);
					EntryRemoved?.Invoke(staleKeys[i]);
				}
			}
		}

		/// <summary>
		/// Selects the best target from candidates using threat scoring with vulnerability.
		/// </summary>
		public ICharacter PickTarget(List<ICharacter> candidates, DeterministicRNG rng = null)
		{
			if (candidates == null || candidates.Count == 0) return null;

			ICharacter bestTarget = null;
			float bestScore = -1f;
			ICharacter secondTarget = null;
			float secondScore = -1f;

			for (int i = 0; i < candidates.Count; i++)
			{
				ICharacter c = candidates[i];
				if (c == null || !c.GameObject.activeSelf) continue;
				if (!c.TryGet(out ICharacterDamageController dmg) || !dmg.IsAlive) continue;

				float score = GetThreatScore(c.ID, c);

				if (score > bestScore)
				{
					secondTarget = bestTarget;
					secondScore = bestScore;
					bestTarget = c;
					bestScore = score;
				}
				else if (score > secondScore)
				{
					secondTarget = c;
					secondScore = score;
				}
			}

			float roll = (rng ?? DeterministicRNG.Shared).NextFloat();
			if (secondTarget != null && roll < TargetVarietyChance)
				return secondTarget;

			return bestTarget;
		}

		/// <summary>
		/// Returns true if candidate should replace current target based on threat delta.
		/// </summary>
		public bool ShouldSwitchTarget(long currentId, long candidateId, float threshold = 50f)
		{
			return GetPoints(candidateId) > GetPoints(currentId) + threshold;
		}

		/// <summary>
		/// Removes a single character's entry, returning it to the pool. No-op when the character
		/// is not tracked — importantly, it does not create an entry in order to remove it.
		/// </summary>
		/// <param name="characterId">The character whose threat should be forgotten.</param>
		/// <returns>True if an entry was removed.</returns>
		public bool RemoveEntry(long characterId)
		{
			if (!table.TryGetValue(characterId, out AggressionEntry entry))
				return false;

			table.Remove(characterId);
			entry.Reset();
			entryPool.Push(entry);
			EntryRemoved?.Invoke(characterId);
			return true;
		}

		/// <summary>
		/// Resets the table and its clock for a pooled NPC being reused.
		/// </summary>
		public void Reset()
		{
			Clear();
			Clock = 0f;
		}

		/// <summary>
		/// Clears all entries and returns them to the pool.
		/// </summary>
		public void Clear()
		{
			foreach (var kvp in table)
			{
				kvp.Value.Reset();
				entryPool.Push(kvp.Value);
				EntryRemoved?.Invoke(kvp.Key);
			}
			table.Clear();
		}

		/// <summary>
		/// The entry for <paramref name="characterId"/>, created if it is new and the table has room or can make it
		/// (<see cref="MaxEntries"/>). False when a full table refuses the newcomer: nothing is recorded.
		/// </summary>
		/// <param name="characterId">The character the event is about.</param>
		/// <param name="incomingPoints">The threat the event would give a new entry: what it must beat to get in.</param>
		/// <param name="entry">The entry, or null when refused.</param>
		private bool TryGetOrCreate(long characterId, float incomingPoints, out AggressionEntry entry)
		{
			if (table.TryGetValue(characterId, out entry))
			{
				return true;
			}

			if (table.Count >= Mathf.Max(1, MaxEntries))
			{
				long protectedId = CurrentTargetId != null ? CurrentTargetId() : 0L;
				if (!TryChooseReplacement(table, protectedId, incomingPoints, out long replacedId))
				{
					return false;
				}
				// The usual removal: the entry goes back to the pool and the dispatcher's reverse index hears of it.
				RemoveEntry(replacedId);
			}

			entry = entryPool.Count > 0 ? entryPool.Pop() : new AggressionEntry();
			entry.Reset();
			table[characterId] = entry;
			EntryAdded?.Invoke(characterId);
			return true;
		}

		/// <summary>
		/// Which entry of a full table a newcomer with <paramref name="incomingPoints"/> replaces: the one with the
		/// lowest raw threat, never <paramref name="protectedId"/> (the current target), and only when the newcomer's
		/// threat is strictly higher. Pure.
		/// </summary>
		/// <remarks>
		/// Raw points, not the vulnerability-weighted score: the table holds no character references, and raw points
		/// are what decay and staleness work on. Ties for lowest go to the lowest character ID, so the choice does not
		/// depend on the dictionary's iteration order.
		/// </remarks>
		/// <param name="entries">The full table.</param>
		/// <param name="protectedId">The character never replaced, or 0 for none.</param>
		/// <param name="incomingPoints">The newcomer's threat.</param>
		/// <param name="replacedId">The character to replace, or 0 when the newcomer is refused.</param>
		/// <returns>True when there is an entry to replace.</returns>
		internal static bool TryChooseReplacement(IReadOnlyDictionary<long, AggressionEntry> entries, long protectedId, float incomingPoints, out long replacedId)
		{
			// The table itself takes the allocation-free walk; any other read-only view (a test's) the interface one.
			if (entries is Dictionary<long, AggressionEntry> concrete)
			{
				return TryChooseReplacement(concrete, protectedId, incomingPoints, out replacedId);
			}
			replacedId = 0L;
			bool found = false;
			float lowest = 0f;
			if (entries == null)
			{
				return false;
			}
			foreach (KeyValuePair<long, AggressionEntry> pair in entries)
			{
				if (pair.Key == protectedId || pair.Value == null)
				{
					continue;
				}
				float points = pair.Value.Points;
				if (!found || points < lowest || (points == lowest && pair.Key < replacedId))
				{
					found = true;
					lowest = points;
					replacedId = pair.Key;
				}
			}
			if (!found || incomingPoints <= lowest)
			{
				replacedId = 0L;
				return false;
			}
			return true;
		}

		/// <summary>
		/// <see cref="TryChooseReplacement(IReadOnlyDictionary{long, AggressionEntry}, long, float, out long)"/> over the
		/// table itself. Walking a <see cref="Dictionary{TKey,TValue}"/> through its concrete type uses its struct
		/// enumerator; through <see cref="IReadOnlyDictionary{TKey,TValue}"/> the enumerator is boxed, one allocation on
		/// every replacement a hit in a full table makes.
		/// </summary>
		internal static bool TryChooseReplacement(Dictionary<long, AggressionEntry> entries, long protectedId, float incomingPoints, out long replacedId)
		{
			replacedId = 0L;
			bool found = false;
			float lowest = 0f;
			if (entries == null)
			{
				return false;
			}
			foreach (KeyValuePair<long, AggressionEntry> pair in entries)
			{
				if (pair.Key == protectedId || pair.Value == null)
				{
					continue;
				}
				float points = pair.Value.Points;
				if (!found || points < lowest || (points == lowest && pair.Key < replacedId))
				{
					found = true;
					lowest = points;
					replacedId = pair.Key;
				}
			}
			if (!found || incomingPoints <= lowest)
			{
				replacedId = 0L;
				return false;
			}
			return true;
		}
	}
}
