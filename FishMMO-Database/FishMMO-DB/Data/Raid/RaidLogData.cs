using System;

namespace FishMMO.Database.Data
{
	/// <summary>
	/// One raid on a settlement (<c>raid_log</c>): the active claim, then the outcome.
	/// </summary>
	/// <remarks>
	/// <para><see cref="Kind"/> is a <c>FishMMO.Shared.RaidKind</c> and <see cref="Outcome"/> a
	/// <c>FishMMO.Shared.RaidOutcome</c>, stored as their underlying values; this assembly cannot
	/// reference the shared enums, so callers cast. Do not renumber either side.</para>
	/// <para>At most one raid per (world server, scene name, target site) is Active at a time; the
	/// database refuses a second claim (see <c>IRaidService.TryClaimAsync</c>).</para>
	/// </remarks>
	public struct RaidLogData
	{
		/// <summary>The <see cref="Kind"/> of a camp's raid on a settlement.</summary>
		public const byte KindRaid = 0;

		/// <summary>The <see cref="Kind"/> of a town's people resettling a sacked settlement.</summary>
		public const byte KindResettle = 1;

		/// <summary>The <see cref="Outcome"/> of a raid still being fought.</summary>
		public const byte OutcomeActive = 0;

		/// <summary>The raiders held the town centre.</summary>
		public const byte OutcomeWon = 1;

		/// <summary>Every raider died.</summary>
		public const byte OutcomeRepelled = 2;

		/// <summary>The deadline passed before the raiders held the centre.</summary>
		public const byte OutcomeTimedOut = 3;

		/// <summary>Staff stopped it.</summary>
		public const byte OutcomeCancelled = 4;

		/// <summary>Its server or scene copy went away, or its claim went stale.</summary>
		public const byte OutcomeAbandoned = 5;

		/// <summary>Primary key. Zero on a claim: the database assigns it.</summary>
		public readonly long ID;

		/// <summary>The world server the raid belongs to.</summary>
		public readonly long WorldServerID;

		/// <summary>The scene the target settlement stands in.</summary>
		public readonly string SceneName;

		/// <summary>The raided settlement's point-of-interest id.</summary>
		public readonly int TargetSiteID;

		/// <summary>Where the raiders came from: the camp's site id, or the resettling town's.</summary>
		public readonly int SourceSiteID;

		/// <summary><see cref="KindRaid"/> or <see cref="KindResettle"/>.</summary>
		public readonly byte Kind;

		/// <summary>The raiding faction's template ID; zero for none.</summary>
		public readonly int RaiderFactionID;

		/// <summary>The raiders' race template ID; zero for none.</summary>
		public readonly int RaiderRaceID;

		/// <summary>One of the <c>Outcome*</c> values. Ignored on a claim: a claim is Active.</summary>
		public readonly byte Outcome;

		/// <summary>When the raid was claimed (UTC, database clock). Ignored on a claim.</summary>
		public readonly DateTime StartedAt;

		/// <summary>When the raid ended (UTC, database clock); null while Active. Ignored on a claim.</summary>
		public readonly DateTime? EndedAt;

		/// <summary>The scene server that claimed and fights the raid.</summary>
		public readonly string ClaimedBy;

		/// <summary>How many raiders were mustered.</summary>
		public readonly int Raiders;

		/// <summary>How many raiders were killed.</summary>
		public readonly int RaidersKilled;

		/// <summary>How many of the town's people were killed.</summary>
		public readonly int DefendersKilled;

		/// <summary>How many players took part.</summary>
		public readonly int PlayersInvolved;

		/// <summary>Free text for the audit; null for none.</summary>
		public readonly string? Note;

		public RaidLogData(long id, long worldServerID, string sceneName, int targetSiteID, int sourceSiteID, byte kind, int raiderFactionID, int raiderRaceID, byte outcome, DateTime startedAt, DateTime? endedAt, string claimedBy, int raiders, int raidersKilled, int defendersKilled, int playersInvolved, string? note)
		{
			ID = id;
			WorldServerID = worldServerID;
			SceneName = sceneName;
			TargetSiteID = targetSiteID;
			SourceSiteID = sourceSiteID;
			Kind = kind;
			RaiderFactionID = raiderFactionID;
			RaiderRaceID = raiderRaceID;
			Outcome = outcome;
			StartedAt = startedAt;
			EndedAt = endedAt;
			ClaimedBy = claimedBy;
			Raiders = raiders;
			RaidersKilled = raidersKilled;
			DefendersKilled = defendersKilled;
			PlayersInvolved = playersInvolved;
			Note = note;
		}

		/// <summary>
		/// The argument of a claim: which raid, by whom. The ID, outcome and times are the database's.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneName">The scene the target stands in.</param>
		/// <param name="targetSiteID">The raided settlement's site id.</param>
		/// <param name="sourceSiteID">The camp's site id, or the resettling town's.</param>
		/// <param name="kind"><see cref="KindRaid"/> or <see cref="KindResettle"/>.</param>
		/// <param name="raiderFactionID">The raiding faction's template ID.</param>
		/// <param name="raiderRaceID">The raiders' race template ID.</param>
		/// <param name="claimedBy">The claiming scene server.</param>
		/// <param name="raiders">How many raiders will be mustered, if known; else zero.</param>
		/// <param name="note">Free text for the audit (a staff start, for instance); null for none.</param>
		public static RaidLogData ForClaim(long worldServerID, string sceneName, int targetSiteID, int sourceSiteID, byte kind, int raiderFactionID, int raiderRaceID, string claimedBy, int raiders = 0, string? note = null)
		{
			return new RaidLogData(0, worldServerID, sceneName, targetSiteID, sourceSiteID, kind, raiderFactionID, raiderRaceID, OutcomeActive, default, null, claimedBy, raiders, 0, 0, 0, note);
		}
	}
}
