using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// The rules of raids, as numbers and pure functions: who can raid, who settles a won town, how a camp's strength grows,
	/// how big a party is, where it musters, which town it marches on, and how a hold is won. Shared by the server's raid
	/// director, the client's notices and the tests; nothing here touches a scene, the network or the clock.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Pressure.</b> A camp's strength runs 0..<see cref="MaxStrength"/>. It grows by <see cref="GrowthPerHour"/> (empty to
	/// full in eight hours) from the moment it was last stored (<see cref="CurrentStrength"/>); each kill of its people costs
	/// <see cref="StrengthPerKill"/>; clearing it, or any raid of it ending, sets it to 0. A camp never seen before starts at
	/// <see cref="InitialStrength"/>. A full camp (<see cref="RaidThreshold"/>) raids when a town is watched.
	/// </para>
	/// <para>
	/// <b>Determinism.</b> Every choice here is a function of its arguments only, in list order where there are ties, so any
	/// server reaches the same answer from the same scene and states.
	/// </para>
	/// </remarks>
	public static class RaidRules
	{
		// ── Who raids, who settles: the one place to tune ──────────────

		/// <summary>
		/// The race categories (<see cref="RaceTemplate.Category"/>) whose people march on towns. Beasts, plants, constructs,
		/// elementals and aquatic peoples never raid: they defend their dens. An NPC sworn to a faction
		/// (an allegiance) raids whatever its race. THE place to tune who raids.
		/// </summary>
		public static readonly string[] RaiderCategories = { "Humanoid", "Beastfolk", "Giant", "Fey", "Undead", "Outsider", "Aberration", "Draconic" };

		/// <summary>
		/// The race categories whose winners OCCUPY a town (move in, rename it); every other winner, and every outlaw
		/// (non-race) faction, SACKS it. THE place to tune who settles.
		/// </summary>
		public static readonly string[] SettlingCategories = { "Humanoid", "Beastfolk", "Giant", "Fey" };

		// ── Pressure ───────────────────────────────────────────────────

		/// <summary>The most a camp's strength can be.</summary>
		public const int MaxStrength = 1000;

		/// <summary>The strength of a camp with nothing stored yet, as of the server's first sight of it.</summary>
		public const int InitialStrength = 500;

		/// <summary>Strength a camp regains per hour (empty to full in eight).</summary>
		public const int GrowthPerHour = 125;

		/// <summary>Strength lost per kill of one of a camp's people or of one of its raiders.</summary>
		public const int StrengthPerKill = 25;

		/// <summary>The strength at which a camp raids (full).</summary>
		public const int RaidThreshold = 1000;

		/// <summary>How often, in seconds, kill deltas are written to the database (one additive call per camp).</summary>
		public const float PressureFlushSeconds = 10f;

		// ── Trigger ────────────────────────────────────────────────────

		/// <summary>How often, in seconds, a server checks a scene for raids to start.</summary>
		public const float CheckSeconds = 15f;

		/// <summary>The furthest, in metres across the ground, a town's centre may be from a camp's for the camp to raid it.</summary>
		public const float MaxRaidDistance = 600f;

		/// <summary>How many living players must be near a town for a raid on it to start: raids happen only when watched.</summary>
		public const int MinWatchers = 1;

		/// <summary>How far beyond a town's radius, in metres, a player still watches it.</summary>
		public const float WatchMargin = 120f;

		/// <summary>How long, in hours, a ruin lies before the nearest settling town sends people to take it back.</summary>
		public const double ResettleAfterHours = 6.0;

		// ── Muster and march ───────────────────────────────────────────

		/// <summary>The fewest raiders a party has.</summary>
		public const int MinPartySize = 4;

		/// <summary>The most raiders a party has (also the cap when a scene has no NPC caps to ask).</summary>
		public const int MaxPartySize = 12;

		/// <summary>Strength per raider above <see cref="MinPartySize"/>.</summary>
		public const int StrengthPerRaider = 125;

		/// <summary>How many raiders a resettlement sends.</summary>
		public const int ResettlePartySize = 6;

		/// <summary>The furthest, in metres, a party musters from a town's edge: further camps muster on the way.</summary>
		public const float MaxMarchDistance = 250f;

		/// <summary>The spacing, in metres, of a march route's waypoints.</summary>
		public const float RouteStep = 25f;

		// ── Hold ───────────────────────────────────────────────────────

		/// <summary>The smallest hold radius, metres.</summary>
		public const float MinHoldRadius = 12f;

		/// <summary>The hold radius as a share of the town's radius.</summary>
		public const float HoldRadiusShare = 0.3f;

		/// <summary>How often, in seconds, the hold is counted.</summary>
		public const float HoldTickSeconds = 0.5f;

		/// <summary>How long, in seconds, raiders must hold the centre with no defender in it to win.</summary>
		public const float HoldSeconds = 90f;

		/// <summary>How long, in seconds from muster, a raid has to win.</summary>
		public const float DeadlineSeconds = 12f * 60f;

		/// <summary>The least time, in seconds, between two progress notices of one raid.</summary>
		public const float ProgressNoticeSeconds = 2f;

		/// <summary>
		/// How long past the deadline an active raid row is trusted: older, its server is taken to have crashed and the next
		/// claim closes it as abandoned.
		/// </summary>
		public static readonly TimeSpan StaleClaimAfter = TimeSpan.FromSeconds(DeadlineSeconds) + TimeSpan.FromMinutes(5);

		// ── End and aftermath ──────────────────────────────────────────

		/// <summary>How long, in seconds, a losing party's survivors walk back before they are taken away.</summary>
		public const float RetreatSeconds = 90f;

		/// <summary>How long, in seconds, a fleeing townsperson runs before they are taken away.</summary>
		public const float FleeSeconds = 60f;

		/// <summary>How far, in metres, a townsperson with no friendly town to run to runs away from the raiders.</summary>
		public const float FleeDistance = 120f;

		/// <summary>How close, in metres, a player must stand to a captive to free them.</summary>
		public const float FreeCaptiveRadius = 3f;

		/// <summary>How long, in seconds, a player must stand by a captive to free them.</summary>
		public const float FreeCaptiveSeconds = 3f;

		/// <summary>No living raider or squatter may be this close, in metres, to a captive being freed.</summary>
		public const float FreeCaptiveClearRadius = 15f;

		/// <summary>Standing with the captive's race faction for freeing one.</summary>
		public const int FreeCaptiveStanding = 150;

		/// <summary>Coins per level of the captive for freeing one.</summary>
		public const int FreeCaptiveCoinsPerLevel = 5;

		/// <summary>Coins for freeing a captive whose level is unknown.</summary>
		public const int FreeCaptiveCoinsFlat = 25;

		/// <summary>How long, in seconds, a captive nobody frees stays.</summary>
		public const float CaptiveLifetimeSeconds = 20f * 60f;

		// ── Rewards ────────────────────────────────────────────────────

		/// <summary>A participant is within this many hold radii of the centre during a hold tick.</summary>
		public const float ParticipantRadiusFactor = 3f;

		/// <summary>Standing with the holders' faction for helping hold a town.</summary>
		public const int DefendStanding = 200;

		/// <summary>Coins for helping hold a town.</summary>
		public const int DefendCoins = 50;

		/// <summary>Standing with the raiders' faction for helping them take a town.</summary>
		public const int RaidStanding = 200;

		/// <summary>Coins for helping raiders take a town.</summary>
		public const int RaidCoins = 50;

		// ── Who ────────────────────────────────────────────────────────

		/// <summary>Whether a race's category is one of <paramref name="categories"/> (ordinal, case ignored).</summary>
		public static bool IsInCategories(RaceTemplate race, string[] categories)
		{
			if (race == null || categories == null || string.IsNullOrWhiteSpace(race.Category))
			{
				return false;
			}
			string category = race.Category.Trim();
			for (int i = 0; i < categories.Length; i++)
			{
				if (string.Equals(categories[i], category, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Whether an NPC entry can march on a town: one sworn to a faction (<paramref name="allegiance"/>) always can;
		/// otherwise its race must be of a raider category (<see cref="RaiderCategories"/>).
		/// </summary>
		public static bool IsRaiderCapable(RaceTemplate race, CachedScriptableObject allegiance)
		{
			return allegiance != null || IsInCategories(race, RaiderCategories);
		}

		/// <summary>Whether a faction is an outlaw banner (a non-race faction: brigands, corsairs...).</summary>
		public static bool IsOutlaw(FactionTemplate faction) => faction != null && faction.Kind == FactionKind.NonRace;

		/// <summary>
		/// The faction a camp raids for: its sworn faction when it has one (and that is a faction), else its race's own
		/// faction; null when neither.
		/// </summary>
		public static FactionTemplate RaidingFactionOf(CachedScriptableObject allegiance, RaceTemplate race)
		{
			if (allegiance is FactionTemplate sworn)
			{
				return sworn;
			}
			return FactionTemplate.InitialFor(race);
		}

		/// <summary>
		/// Whether winners OCCUPY a town (true) or SACK it (false): outlaws sack, and so does every race whose category is
		/// not one of <see cref="SettlingCategories"/>. False without a race.
		/// </summary>
		public static bool Settles(FactionTemplate raidingFaction, RaceTemplate race)
		{
			return !IsOutlaw(raidingFaction) && IsInCategories(race, SettlingCategories);
		}

		/// <summary>Whether a settlement in a condition can be raided: not a capital, and held or occupied (not a ruin).</summary>
		public static bool IsRaidable(SettlementSite site, SettlementCondition condition)
		{
			return site != null && !site.IsCapital &&
				(condition == SettlementCondition.Held || condition == SettlementCondition.Occupied);
		}

		// ── Pressure ───────────────────────────────────────────────────

		/// <summary>A strength kept inside 0..<see cref="MaxStrength"/>.</summary>
		public static int ClampStrength(long strength) => (int)Math.Max(0L, Math.Min(MaxStrength, strength));

		/// <summary>
		/// A camp's strength now: what was stored at <paramref name="atUtc"/> plus <see cref="GrowthPerHour"/> per hour since
		/// (whole points, rounded down), within 0..<see cref="MaxStrength"/>. A time before the stored one grows nothing.
		/// </summary>
		public static int CurrentStrength(int stored, DateTime atUtc, DateTime nowUtc)
		{
			double hours = (nowUtc - atUtc).TotalHours;
			if (!(hours > 0.0))
			{
				return ClampStrength(stored);
			}
			double growth = Math.Floor(Math.Min(hours, MaxStrength) * GrowthPerHour);
			return ClampStrength(stored + (long)growth);
		}

		/// <summary>Whether a camp at a strength raids.</summary>
		public static bool IsReadyToRaid(int strength) => strength >= RaidThreshold;

		// ── Muster ─────────────────────────────────────────────────────

		/// <summary>How many raiders a camp at a strength sends: 4 + strength / 125, within 4..12.</summary>
		public static int PartySize(int strength)
		{
			int size = MinPartySize + Math.Max(0, strength) / StrengthPerRaider;
			return Math.Max(MinPartySize, Math.Min(MaxPartySize, size));
		}

		/// <summary>The radius, metres, of a town's centre that raiders must hold: 0.3 of the town's radius, at least 12.</summary>
		public static float HoldRadius(SettlementSite site)
		{
			return Mathf.Max(MinHoldRadius, site != null ? HoldRadiusShare * site.Radius : 0f);
		}

		/// <summary>How near a town's centre a player must be to watch it: its radius plus <see cref="WatchMargin"/>.</summary>
		public static float WatchRadius(SettlementSite site) => (site != null ? site.Radius : 0f) + WatchMargin;

		/// <summary>How near a town's centre a player must be during a hold tick to count as a participant.</summary>
		public static float ParticipantRadius(SettlementSite site) => HoldRadius(site) * ParticipantRadiusFactor;

		/// <summary>
		/// Where a party musters on its way from a camp to a town (straight line only; the server snaps it to the navmesh):
		/// the camp itself when it is within <see cref="MaxMarchDistance"/> of the town's edge, else the point on the line
		/// from the camp to the town's centre that far from the edge. Measured across the ground; the height is taken
		/// along the line.
		/// </summary>
		public static Vector3 MusterPoint(Vector3 camp, SettlementSite town)
		{
			if (town == null)
			{
				return camp;
			}
			float dx = town.Centre.x - camp.x, dz = town.Centre.z - camp.z;
			float distance = Mathf.Sqrt(dx * dx + dz * dz);
			float fromCentre = town.Radius + MaxMarchDistance;
			if (distance <= fromCentre)
			{
				return camp;
			}
			return Vector3.Lerp(camp, town.Centre, 1f - fromCentre / distance);
		}

		// ── Targets ────────────────────────────────────────────────────

		/// <summary>
		/// The town a camp raids: the nearest (centre to centre, across the ground; list order breaks ties) of
		/// <paramref name="sites"/> that is raidable (<see cref="IsRaidable"/>: not a capital, held or occupied), within
		/// <see cref="MaxRaidDistance"/> of the camp, and whose holders' faction is an ENEMY of
		/// <paramref name="raidingFaction"/> (<see cref="FactionRelations.Level"/>).
		/// </summary>
		/// <param name="camp">The raiding camp.</param>
		/// <param name="raidingFaction">The faction it raids for (<see cref="RaidingFactionOf"/>).</param>
		/// <param name="sites">The scene's settlements.</param>
		/// <param name="conditionOf">A site's condition now.</param>
		/// <param name="holderFactionOf">The faction a site's people fight for now; null for none (never a target).</param>
		/// <param name="target">The town chosen.</param>
		/// <returns>False when no town qualifies.</returns>
		public static bool TryPickTarget(CampSite camp, FactionTemplate raidingFaction, IReadOnlyList<SettlementSite> sites,
			Func<SettlementSite, SettlementCondition> conditionOf, Func<SettlementSite, FactionTemplate> holderFactionOf,
			out SettlementSite target)
		{
			target = null;
			if (camp == null || raidingFaction == null || sites == null || conditionOf == null || holderFactionOf == null)
			{
				return false;
			}
			float best = MaxRaidDistance * MaxRaidDistance;
			bool found = false;
			for (int i = 0; i < sites.Count; i++)
			{
				SettlementSite site = sites[i];
				if (site == null || site.IsCapital)
				{
					continue;
				}
				float distance = site.GroundDistanceSquared(camp.Centre);
				if (distance > best || (found && distance >= best))
				{
					continue;
				}
				if (!IsRaidable(site, conditionOf(site)))
				{
					continue;
				}
				FactionTemplate holder = holderFactionOf(site);
				if (holder == null || FactionRelations.Level(raidingFaction, holder) != FactionAllianceLevel.Enemy)
				{
					continue;
				}
				best = distance;
				target = site;
				found = true;
			}
			return found;
		}

		/// <summary>Whether a ruin has lain long enough (<see cref="ResettleAfterHours"/> since its override was written) to be resettled.</summary>
		public static bool IsResettleDue(DateTime sackedAtUtc, DateTime nowUtc)
		{
			return (nowUtc - sackedAtUtc).TotalHours >= ResettleAfterHours;
		}

		/// <summary>
		/// The town that sends people to take back a ruin: the nearest (centre to centre, across the ground; list order
		/// breaks ties) other settlement of <paramref name="sites"/>, capitals included, that is held or occupied by a race
		/// that settles (<see cref="Settles"/> with that race's faction) and whose faction is not an ALLY of the squatters'
		/// (<paramref name="squatterFaction"/>; any faction will do when the ruin has no squatters). No distance limit.
		/// </summary>
		/// <param name="ruin">The sacked settlement.</param>
		/// <param name="squatterFaction">The faction squatting in it, or null.</param>
		/// <param name="sites">The scene's settlements.</param>
		/// <param name="conditionOf">A site's condition now.</param>
		/// <param name="holderRaceOf">The race holding a site now; null for none (never a source).</param>
		/// <param name="holderFactionOf">The faction a site's people fight for now; null for none (never a source).</param>
		/// <param name="source">The town chosen.</param>
		/// <returns>False when no town qualifies.</returns>
		public static bool TryPickResettler(SettlementSite ruin, FactionTemplate squatterFaction, IReadOnlyList<SettlementSite> sites,
			Func<SettlementSite, SettlementCondition> conditionOf, Func<SettlementSite, RaceTemplate> holderRaceOf,
			Func<SettlementSite, FactionTemplate> holderFactionOf, out SettlementSite source)
		{
			source = null;
			if (ruin == null || sites == null || conditionOf == null || holderRaceOf == null || holderFactionOf == null)
			{
				return false;
			}
			float best = float.PositiveInfinity;
			for (int i = 0; i < sites.Count; i++)
			{
				SettlementSite site = sites[i];
				if (site == null || site.SiteId == ruin.SiteId)
				{
					continue;
				}
				float distance = site.GroundDistanceSquared(ruin.Centre);
				if (distance >= best)
				{
					continue;
				}
				SettlementCondition condition = conditionOf(site);
				if (condition != SettlementCondition.Held && condition != SettlementCondition.Occupied)
				{
					continue;
				}
				RaceTemplate race = holderRaceOf(site);
				FactionTemplate faction = holderFactionOf(site);
				if (race == null || faction == null || !Settles(faction, race))
				{
					continue;
				}
				if (squatterFaction != null && FactionRelations.Level(faction, squatterFaction) == FactionAllianceLevel.Ally)
				{
					continue;
				}
				best = distance;
				source = site;
			}
			return source != null;
		}

		// ── Hold ───────────────────────────────────────────────────────

		/// <summary>Whether a hold tick advances: raiders in the centre and no defender in it. Otherwise it pauses (never resets).</summary>
		public static bool HoldAdvances(int raidersIn, int defendersIn) => raidersIn > 0 && defendersIn <= 0;

		/// <summary>
		/// One hold tick: the seconds held after it (advanced by <paramref name="dt"/> when <see cref="HoldAdvances"/>, else
		/// unchanged; never past <see cref="HoldSeconds"/>), and whether that wins.
		/// </summary>
		public static float HoldStep(int raidersIn, int defendersIn, float heldSeconds, float dt, out bool won)
		{
			float held = Mathf.Clamp(heldSeconds, 0f, HoldSeconds);
			if (dt > 0f && HoldAdvances(raidersIn, defendersIn))
			{
				held = Mathf.Min(HoldSeconds, held + dt);
			}
			won = held >= HoldSeconds;
			return held;
		}

		/// <summary>How far a hold has got, 0..100 (rounded down).</summary>
		public static byte HoldPercent(float heldSeconds)
		{
			int percent = Mathf.FloorToInt(Mathf.Clamp01(heldSeconds / HoldSeconds) * 100f);
			return (byte)Mathf.Clamp(percent, 0, 100);
		}

		/// <summary>Whether a raid has run out of time: <see cref="DeadlineSeconds"/> or more since it mustered.</summary>
		public static bool IsPastDeadline(float secondsSinceMuster) => secondsSinceMuster >= DeadlineSeconds;

		// ── Aftermath ──────────────────────────────────────────────────

		/// <summary>
		/// The fates of every ten civilians, in order: three flee, two are taken captive, five fade. Interleaved so a small
		/// town still sees one of each.
		/// </summary>
		private static readonly RaidCivilianFate[] civilianFates =
		{
			RaidCivilianFate.Flee, RaidCivilianFate.Captive, RaidCivilianFate.Fade, RaidCivilianFate.Flee, RaidCivilianFate.Fade,
			RaidCivilianFate.Captive, RaidCivilianFate.Flee, RaidCivilianFate.Fade, RaidCivilianFate.Fade, RaidCivilianFate.Fade,
		};

		/// <summary>
		/// What becomes of a won town's civilian by their index among its living civilians (a deterministic order, e.g. by
		/// spawner then slot): 30% flee, 20% are taken captive, the rest fade.
		/// </summary>
		public static RaidCivilianFate CivilianFate(int index)
		{
			int slot = index % civilianFates.Length;
			return civilianFates[slot < 0 ? slot + civilianFates.Length : slot];
		}

		/// <summary>Coins for freeing a captive of a level: <see cref="FreeCaptiveCoinsPerLevel"/> a level, or the flat amount when unknown.</summary>
		public static int FreeCaptiveCoins(int captiveLevel)
			=> captiveLevel > 0 ? FreeCaptiveCoinsPerLevel * captiveLevel : FreeCaptiveCoinsFlat;

		// ── Rewards ────────────────────────────────────────────────────

		/// <summary>Whether a participant earns the defence reward: anyone not an enemy of the holders.</summary>
		public static bool EarnsDefenceReward(FactionAllianceLevel towardHolders) => towardHolders != FactionAllianceLevel.Enemy;

		/// <summary>Whether a participant earns the raid reward: an ally of the raiders only.</summary>
		public static bool EarnsRaidReward(FactionAllianceLevel towardRaiders) => towardRaiders == FactionAllianceLevel.Ally;
	}
}
