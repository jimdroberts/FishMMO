using System;
using System.Globalization;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The server side of the raid rules, as pure functions (the shared numbers and choices are <see cref="RaidRules"/>):
	/// standings read as sides, what a won raid writes, who of a fallen town flees, is taken or fades, who took part and
	/// what they earn, where each raider stands at the muster, and the staff commands' text.
	/// </summary>
	public static class RaidServerRules
	{
		/// <summary>Raiders stand this far apart at the muster, metres.</summary>
		public const float MusterSpacing = 2.5f;

		// ── Sides ───────────────────────────────────────────────────────────────────────

		/// <summary>
		/// A standing read as a side: an Enemy below -<see cref="FactionStandingBands.NeutralBand"/>, an Ally above it,
		/// Neutral inside (the bands the service gate and the faction window use).
		/// </summary>
		public static FactionAllianceLevel LevelForStanding(int standing)
		{
			if (standing < -FactionStandingBands.NeutralBand)
			{
				return FactionAllianceLevel.Enemy;
			}
			return standing > FactionStandingBands.NeutralBand ? FactionAllianceLevel.Ally : FactionAllianceLevel.Neutral;
		}

		// ── A won raid ──────────────────────────────────────────────────────────────────

		/// <summary>What a won raid writes for its town.</summary>
		public readonly struct WinChange
		{
			/// <summary>The town's new condition.</summary>
			public readonly SettlementCondition Condition;

			/// <summary>The holder (Occupied) or the squatters (Sacked); 0 for a restore.</summary>
			public readonly int HolderRaceID;

			/// <summary>The squatters' sworn faction when they are outlaws; 0 otherwise.</summary>
			public readonly int HolderFactionID;

			/// <summary>Whether the town takes a new name in its holder's style (an occupation).</summary>
			public readonly bool Renames;

			/// <summary>Whether this hands the town back to the race it was cut for, under its old name.</summary>
			public bool IsRestore => Condition == SettlementCondition.Held;

			/// <summary>Makes a change.</summary>
			public WinChange(SettlementCondition condition, int holderRaceID, int holderFactionID, bool renames)
			{
				Condition = condition;
				HolderRaceID = holderRaceID;
				HolderFactionID = holderFactionID;
				Renames = renames;
			}
		}

		/// <summary>
		/// What a won raid does to its town. Settlers OCCUPY it (renamed in their style), or RESTORE it when they are the race
		/// it was cut for; everyone else SACKS it and squats in the ruin, sworn to their faction when that is an outlaw one.
		/// A resettlement always settles (only a settling race resettles).
		/// </summary>
		/// <param name="kind">A raid from a camp or a resettlement from a town.</param>
		/// <param name="settles">Whether the winners settle (<see cref="RaidRules.Settles"/>).</param>
		/// <param name="raiderRaceID">The winners' race; 0 when unknown.</param>
		/// <param name="raiderFactionID">The winners' faction.</param>
		/// <param name="raiderFactionIsOutlaw">Whether that faction is a non-race one (brigands, corsairs...).</param>
		/// <param name="originalRaceID">The race the town was cut for; 0 when unknown.</param>
		public static WinChange ChangeForWin(RaidKind kind, bool settles, int raiderRaceID, int raiderFactionID, bool raiderFactionIsOutlaw, int originalRaceID)
		{
			bool occupies = (kind == RaidKind.Resettle || settles) && raiderRaceID != 0;
			if (occupies)
			{
				return raiderRaceID == originalRaceID
					? new WinChange(SettlementCondition.Held, 0, 0, false)
					: new WinChange(SettlementCondition.Occupied, raiderRaceID, 0, true);
			}
			return new WinChange(SettlementCondition.Sacked, raiderRaceID, raiderFactionIsOutlaw ? raiderFactionID : 0, false);
		}

		// ── Aftermath ───────────────────────────────────────────────────────────────────

		/// <summary>
		/// What becomes of one of a fallen town's people: guards and patrols fade; a civilian's fate is
		/// <see cref="RaidRules.CivilianFate"/> by its index among the town's living civilians.
		/// </summary>
		public static RaidCivilianFate FateOf(NPCWardDuty duty, int civilianIndex)
		{
			return duty == NPCWardDuty.Civilian ? RaidRules.CivilianFate(civilianIndex) : RaidCivilianFate.Fade;
		}

		// ── Rewards ─────────────────────────────────────────────────────────────────────

		/// <summary>What a participant earns at a raid's end.</summary>
		public enum Reward : byte
		{
			/// <summary>Nothing.</summary>
			None = 0,

			/// <summary>The defence reward: standing with the holders and coins.</summary>
			Defence = 1,

			/// <summary>The raid reward: standing with the raiders and coins.</summary>
			Raid = 2,
		}

		/// <summary>
		/// Whether a player took part: one who killed a raider, or who stood near the centre during a hold tick and is alive
		/// at the end.
		/// </summary>
		public static bool IsParticipant(bool killedRaider, bool nearDuringHold, bool aliveAtEnd)
		{
			return killedRaider || (nearDuringHold && aliveAtEnd);
		}

		/// <summary>
		/// What a participant earns: after a defence (repelled or timed out) anyone not an enemy of the holders earns the
		/// defence reward; after a raid won the raiders' allies earn the raid reward. Nothing for a cancelled or abandoned
		/// raid, or toward a side with no faction.
		/// </summary>
		public static Reward RewardFor(RaidOutcome outcome, FactionAllianceLevel towardHolders, FactionAllianceLevel towardRaiders,
			bool holdersHaveFaction, bool raidersHaveFaction)
		{
			switch (outcome)
			{
				case RaidOutcome.Repelled:
				case RaidOutcome.TimedOut:
					return holdersHaveFaction && RaidRules.EarnsDefenceReward(towardHolders) ? Reward.Defence : Reward.None;
				case RaidOutcome.Won:
					return raidersHaveFaction && RaidRules.EarnsRaidReward(towardRaiders) ? Reward.Raid : Reward.None;
				default:
					return Reward.None;
			}
		}

		/// <summary>
		/// Whether a player counts as a defender in the hold: alive, not an enemy of the holders, and an enemy of the raiders.
		/// </summary>
		public static bool IsDefender(bool alive, FactionAllianceLevel towardHolders, FactionAllianceLevel towardRaiders)
		{
			return alive && towardHolders != FactionAllianceLevel.Enemy && towardRaiders == FactionAllianceLevel.Enemy;
		}

		// ── Muster ──────────────────────────────────────────────────────────────────────

		/// <summary>Which of a camp's raider entries the raider at <paramref name="raiderIndex"/> comes from: round robin; -1 when there are none.</summary>
		public static int EntryFor(int raiderIndex, int entryCount)
		{
			return entryCount > 0 ? Math.Abs(raiderIndex) % entryCount : -1;
		}

		/// <summary>
		/// Where the raider at <paramref name="index"/> of <paramref name="count"/> stands at the muster: the first on the point,
		/// the rest on rings <see cref="MusterSpacing"/> apart around it (six on the first ring, twelve on the next).
		/// </summary>
		public static Vector3 MusterSlot(Vector3 muster, int index, int count)
		{
			if (index <= 0 || count <= 1)
			{
				return muster;
			}
			int ring = 1;
			int first = 1;
			while (index >= first + 6 * ring)
			{
				first += 6 * ring;
				ring++;
			}
			int onRing = Math.Min(6 * ring, count - first);
			float angle = (index - first) * (Mathf.PI * 2f) / Math.Max(1, onRing);
			float radius = ring * MusterSpacing;
			return new Vector3(muster.x + Mathf.Cos(angle) * radius, muster.y, muster.z + Mathf.Sin(angle) * radius);
		}

		/// <summary>Whether a camp is cleared: none of its people stands, in the world or parked.</summary>
		public static bool IsCampCleared(int livingInWorld, int parked)
		{
			return livingInWorld <= 0 && parked <= 0;
		}

		/// <summary>
		/// Where a civilian with no friendly town to run to flees: <see cref="RaidRules.FleeDistance"/> away from the town's
		/// centre, along the line from the centre through it (any direction when it stands on the centre). Height kept.
		/// </summary>
		public static Vector3 FleeAway(Vector3 centre, Vector3 from)
		{
			float dx = from.x - centre.x, dz = from.z - centre.z;
			float length = Mathf.Sqrt(dx * dx + dz * dz);
			if (length < 0.01f)
			{
				dx = 1f;
				dz = 0f;
				length = 1f;
			}
			float scale = RaidRules.FleeDistance / length;
			return new Vector3(from.x + dx * scale, from.y, from.z + dz * scale);
		}

		// ── Staff text ──────────────────────────────────────────────────────────────────

		/// <summary>A strength typed by staff: a whole number 0..<see cref="RaidRules.MaxStrength"/>.</summary>
		public static bool TryParseStrength(string text, out int strength, out string error)
		{
			strength = 0;
			error = null;
			string trimmed = (text ?? string.Empty).Trim();
			if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out strength))
			{
				error = $"Strength must be a whole number from 0 to {RaidRules.MaxStrength}.";
				return false;
			}
			if (strength < 0 || strength > RaidRules.MaxStrength)
			{
				error = $"Strength must be from 0 to {RaidRules.MaxStrength}.";
				return false;
			}
			return true;
		}

		/// <summary>
		/// Splits "&lt;camp name&gt; &lt;strength&gt;": the last word is the strength, the rest the camp. False when there are not
		/// two parts.
		/// </summary>
		public static bool TrySplitTrailingWord(string text, out string head, out string last)
		{
			head = string.Empty;
			last = string.Empty;
			string trimmed = (text ?? string.Empty).Trim();
			int space = trimmed.LastIndexOf(' ');
			if (space <= 0)
			{
				return false;
			}
			head = trimmed.Substring(0, space).TrimEnd(',', ' ');
			last = trimmed.Substring(space + 1);
			return head.Length > 0 && last.Length > 0;
		}

		/// <summary>The word for a phase.</summary>
		public static string PhaseName(RaidPhase phase)
		{
			switch (phase)
			{
				case RaidPhase.Mustering:
					return "mustering";
				case RaidPhase.Marching:
					return "marching";
				case RaidPhase.Holding:
					return "holding";
				default:
					return "ended";
			}
		}

		/// <summary>The word for an outcome.</summary>
		public static string OutcomeName(RaidOutcome outcome)
		{
			switch (outcome)
			{
				case RaidOutcome.Active:
					return "active";
				case RaidOutcome.Won:
					return "won";
				case RaidOutcome.Repelled:
					return "repelled";
				case RaidOutcome.TimedOut:
					return "timed out";
				case RaidOutcome.Cancelled:
					return "cancelled";
				case RaidOutcome.Abandoned:
					return "abandoned";
				default:
					return "?";
			}
		}

		/// <summary>"m:ss" for a count of seconds (never negative).</summary>
		public static string Clock(float seconds)
		{
			int whole = Mathf.Max(0, Mathf.CeilToInt(seconds));
			return $"{whole / 60}:{(whole % 60).ToString("00", CultureInfo.InvariantCulture)}";
		}

		/// <summary>One line of <c>raid list</c>: "Ashford by Redfang Camp (raid): holding, 40%, 7:12 left, 9 raiders".</summary>
		public static string ListLine(string town, string raider, RaidKind kind, RaidPhase phase, byte holdPercent, float secondsLeft, int raidersStanding)
		{
			string what = kind == RaidKind.Resettle ? "resettle" : "raid";
			return $"{town} by {raider} ({what}): {PhaseName(phase)}, {holdPercent}%, {Clock(secondsLeft)} left, {raidersStanding} raider(s)";
		}

		/// <summary>One line of <c>raid camps</c>: "Redfang Camp (Brigands, 750/1000 -> Ashford)".</summary>
		public static string CampLine(string camp, string faction, int strength, bool strengthKnown, string target)
		{
			string power = strengthKnown ? $"{strength}/{RaidRules.MaxStrength}" : "strength unread";
			return string.IsNullOrEmpty(target)
				? $"{camp} ({faction}, {power})"
				: $"{camp} ({faction}, {power} -> {target})";
		}

		/// <summary>
		/// One line of <c>raid log</c>: "yyyy-MM-dd HH:mm Ashford raid by Brigands: repelled, 9 raiders, 9 killed, 2 defenders
		/// lost, 3 players".
		/// </summary>
		public static string LogLine(DateTime startedUtc, string town, RaidKind kind, string raiders, RaidOutcome outcome,
			int raiderCount, int raidersKilled, int defendersKilled, int players, string note)
		{
			string what = kind == RaidKind.Resettle ? "resettled" : "raid";
			string line = $"{startedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} {town} {what} by {raiders}: " +
				$"{OutcomeName(outcome)}, {raiderCount} raiders, {raidersKilled} killed, {defendersKilled} defenders lost, {players} players";
			return string.IsNullOrEmpty(note) ? line : $"{line} ({note})";
		}
	}
}
