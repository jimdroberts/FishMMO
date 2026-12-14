using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Entities;
using FishMMO.Database.Npgsql.Services.Interfaces;

namespace FishMMO.Database.Npgsql.Services
{
	/// <summary>
	/// Persists raids: camp pressure in <c>world_camps</c>, one row per (world, scene, site), and
	/// the raid claim and audit in <c>raid_log</c>.
	/// </summary>
	/// <remarks>
	/// <para>Every time is the database clock (<see cref="BaseService{TEntity}.DatabaseUtcClockSql"/>),
	/// never a server's own: camp growth is counted between two stamps, and a claim's staleness is
	/// measured against its start, both by every scene server of the world.</para>
	/// <para>A camp change is one upsert whose DO UPDATE reads the locked row, so concurrent flushes
	/// from two servers serialise and neither loses the other's kills. A claim is one transaction:
	/// close the target's stale Active rows, then insert with ON CONFLICT ... DO NOTHING on the
	/// partial unique index, so a second claim on the same target returns no row instead of
	/// raising a unique violation (which would abort the transaction).</para>
	/// </remarks>
	public sealed class RaidService : BaseService<RaidLogEntity>, IRaidService
	{
		/// <summary>Longest scene name a row holds, matching the columns.</summary>
		public const int MaxSceneNameLength = 100;

		/// <summary>Longest <c>updated_by</c> / <c>claimed_by</c> a row holds, matching the columns.</summary>
		public const int MaxActorLength = 64;

		/// <summary>Longest note a raid row holds, matching the column.</summary>
		public const int MaxNoteLength = 256;

		/// <summary>Most rows one <see cref="HistoryAsync"/> call returns.</summary>
		public const int MaxHistoryLimit = 500;

		/// <summary>The note written on an Active row a later claim closes as stale.</summary>
		public const string StaleNote = "stale claim closed by a later claim";

		/* A camp's current strength in the DO UPDATE of AdjustCampAsync, as double precision:
		 * min(max, stored + growth per hour x the hours from the stored instant to this write's
		 * instant (EXCLUDED.at_utc), never negative). Parameters: {6} growth per hour, {7} max. */
		private const string GrownSql =
			"LEAST({7}::double precision, c.strength + {6}::double precision * GREATEST(0, EXTRACT(EPOCH FROM (EXCLUDED.at_utc - c.at_utc))::double precision) / 3600.0)";

		public RaidService(INpgsqlDbContextFactory dbContextFactory) : base(dbContextFactory)
		{
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<IReadOnlyList<CampData>>> FetchCampsAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, CancellationToken ct = default)
		{
			if (worldServerID <= 0)
			{
				return DatabaseResult<IReadOnlyList<CampData>>.Failure(DatabaseErrorCodes.ValidationError, "World server ID must be greater than zero.");
			}

			string[] scenes = DistinctScenes(sceneNames);
			if (scenes.Length < 1)
			{
				return DatabaseResult<IReadOnlyList<CampData>>.Success(Array.Empty<CampData>());
			}

			return await ExecuteReadAsync(async dbContext =>
			{
				List<WorldCampEntity> entities = await dbContext.WorldCamps
					.AsNoTracking()
					.Where(e => e.WorldServerID == worldServerID && scenes.Contains(e.SceneName))
					.ToListAsync(ct)
					.ConfigureAwait(false);

				var results = new List<CampData>(entities.Count);
				foreach (WorldCampEntity e in entities)
				{
					results.Add(new CampData(
						e.WorldServerID,
						e.SceneName,
						e.SiteID,
						e.Strength,
						DateTime.SpecifyKind(e.AtUtc, DateTimeKind.Utc),
						e.UpdatedBy));
				}
				return (IReadOnlyList<CampData>)results;
			}, cancellationToken: ct).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<CampData>> AdjustCampAsync(long worldServerID, string sceneName, int siteID, int delta, int setTo, int initial, int growthPerHour, int max, string by, CancellationToken ct = default)
		{
			string? error = ValidateScene(worldServerID, sceneName);
			if (error == null && max <= 0)
			{
				error = "Camp maximum strength must be greater than zero.";
			}
			if (error == null && growthPerHour < 0)
			{
				error = "Camp growth per hour must not be negative.";
			}
			if (error == null && by != null && by.Length > MaxActorLength)
			{
				error = $"Updated-by must be at most {MaxActorLength} characters.";
			}
			if (error != null)
			{
				return DatabaseResult<CampData>.Failure(DatabaseErrorCodes.ValidationError, error);
			}

			string updatedBy = by ?? string.Empty;

			return await ExecuteWriteAsync(async dbContext =>
			{
				string campTable = dbContext.GetTableName<WorldCampEntity>();

				/* One statement, so it is atomic on its own. The instant is read once (the CTE) and
				 * travels as EXCLUDED.at_utc; the DO UPDATE reads the stored row under its lock, so a
				 * concurrent flush of the same camp waits and then builds on this one's result.
				 * Strength: setTo when {4} >= 0, else clamp(current + delta, 0, max), where current is
				 * the grown stored value (GrownSql) or the initial strength for a new row.
				 * at_utc: the write's instant, set back by the fraction of a point the growth had made
				 * past its whole points, so the next reader's growth picks up where this one stopped;
				 * a set, no growth, or a camp at its cap carries no fraction. */
				string sql = $@"WITH clock AS (SELECT {DatabaseUtcClockSql} AS t)
					INSERT INTO {campTable} AS c (world_server_id, scene_name, site_id, strength, at_utc, updated_by)
					SELECT {{0}}, {{1}}, {{2}},
						CASE WHEN {{4}} >= 0 THEN LEAST(GREATEST({{4}}, 0), {{7}})
							ELSE LEAST(GREATEST({{5}} + {{3}}, 0), {{7}}) END,
						clock.t, {{8}}
					FROM clock
					ON CONFLICT (world_server_id, scene_name, site_id)
					DO UPDATE SET
						strength = CASE WHEN {{4}} >= 0 THEN LEAST(GREATEST({{4}}, 0), {{7}})
							ELSE LEAST(GREATEST(floor({GrownSql})::integer + {{3}}, 0), {{7}}) END,
						at_utc = CASE WHEN {{4}} >= 0 OR {{6}} <= 0 THEN EXCLUDED.at_utc
							ELSE EXCLUDED.at_utc - make_interval(secs => ({GrownSql} - floor({GrownSql})) * 3600.0 / {{6}}) END,
						updated_by = EXCLUDED.updated_by
					RETURNING world_server_id, scene_name, site_id, strength, at_utc, updated_by";

				return await ExecuteReturningAsync(
					dbContext,
					sql,
					new object[] { worldServerID, sceneName, siteID, delta, setTo, initial, growthPerHour, max, updatedBy },
					reader => new CampData(
						reader.GetInt64(0),
						reader.GetString(1),
						reader.GetInt32(2),
						reader.GetInt32(3),
						DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc),
						reader.GetString(5)),
					ct).ConfigureAwait(false);
			}, saveChanges: false, cancellationToken: ct).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<long>> TryClaimAsync(RaidLogData raid, TimeSpan staleAfter, CancellationToken ct = default)
		{
			string? error = ValidateScene(raid.WorldServerID, raid.SceneName);
			if (error == null && raid.Kind > RaidLogData.KindResettle)
			{
				error = $"Unknown raid kind {raid.Kind}.";
			}
			if (error == null && staleAfter <= TimeSpan.Zero)
			{
				error = "The stale-claim age must be greater than zero.";
			}
			if (error == null && raid.ClaimedBy != null && raid.ClaimedBy.Length > MaxActorLength)
			{
				error = $"Claimed-by must be at most {MaxActorLength} characters.";
			}
			if (error == null && raid.Note != null && raid.Note.Length > MaxNoteLength)
			{
				error = $"Raid note must be at most {MaxNoteLength} characters.";
			}
			if (error == null && (raid.Raiders < 0 || raid.RaidersKilled < 0 || raid.DefendersKilled < 0 || raid.PlayersInvolved < 0))
			{
				error = "Raid tallies must not be negative.";
			}
			if (error != null)
			{
				return DatabaseResult<long>.Failure(DatabaseErrorCodes.ValidationError, error);
			}

			long worldServerID = raid.WorldServerID;
			string sceneName = raid.SceneName;
			int targetSiteID = raid.TargetSiteID;
			double staleSeconds = staleAfter.TotalSeconds;
			string claimedBy = raid.ClaimedBy ?? string.Empty;
			string? note = string.IsNullOrWhiteSpace(raid.Note) ? null : raid.Note;

			return await ExecuteTransactionAsync(async dbContext =>
			{
				/* A crashed server's claim: an Active row of this target older than the caller's
				 * stale age. Closed first so the insert below can take its place. A row another live
				 * claim is closing at this moment is locked; this waits, re-reads it as no longer
				 * Active, and leaves it. */
				await dbContext.Database.ExecuteSqlRawAsync(
					$@"UPDATE {TableName}
					SET outcome = {RaidLogData.OutcomeAbandoned},
						ended_at = {DatabaseUtcClockSql},
						note = COALESCE(note, {{4}})
					WHERE world_server_id = {{0}} AND scene_name = {{1}} AND target_site_id = {{2}}
						AND outcome = {RaidLogData.OutcomeActive}
						AND started_at < {DatabaseUtcClockSql} - make_interval(secs => {{3}})",
					new object[] { worldServerID, sceneName, targetSiteID, staleSeconds, StaleNote },
					ct).ConfigureAwait(false);

				/* The claim. ON CONFLICT names the partial unique index's columns and predicate, so
				 * a target with a live Active raid yields no row: refused, not an error. */
				long? id = await ExecuteReturningOrDefaultAsync(
					dbContext,
					$@"INSERT INTO {TableName}
						(world_server_id, scene_name, target_site_id, source_site_id, kind, raider_faction_id, raider_race_id,
						 outcome, started_at, ended_at, claimed_by, raiders, raiders_killed, defenders_killed, players_involved, note)
					VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}}, {{6}},
						{RaidLogData.OutcomeActive}, {DatabaseUtcClockSql}, NULL, {{7}}, {{8}}, {{9}}, {{10}}, {{11}}, {{12}}::text)
					ON CONFLICT (world_server_id, scene_name, target_site_id) WHERE outcome = {RaidLogData.OutcomeActive}
					DO NOTHING
					RETURNING id",
					new object[]
					{
						worldServerID, sceneName, targetSiteID, raid.SourceSiteID, (short)raid.Kind, raid.RaiderFactionID, raid.RaiderRaceID,
						claimedBy, raid.Raiders, raid.RaidersKilled, raid.DefendersKilled, raid.PlayersInvolved, (object?)note ?? DBNull.Value,
					},
					reader => (long?)reader.GetInt64(0),
					ct).ConfigureAwait(false);

				return id ?? 0L;
			}, saveChanges: false, cancellationToken: ct).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<bool>> FinishAsync(long raidID, byte outcome, int raiders, int raidersKilled, int defendersKilled, int playersInvolved, string? note, CancellationToken ct = default)
		{
			string? error = null;
			if (raidID <= 0)
			{
				error = "Raid ID must be greater than zero.";
			}
			else if (outcome < RaidLogData.OutcomeWon || outcome > RaidLogData.OutcomeAbandoned)
			{
				error = $"A raid cannot end with outcome {outcome}.";
			}
			else if (raiders < 0 || raidersKilled < 0 || defendersKilled < 0 || playersInvolved < 0)
			{
				error = "Raid tallies must not be negative.";
			}
			else if (note != null && note.Length > MaxNoteLength)
			{
				error = $"Raid note must be at most {MaxNoteLength} characters.";
			}
			if (error != null)
			{
				return DatabaseResult<bool>.Failure(DatabaseErrorCodes.ValidationError, error);
			}

			string? finalNote = string.IsNullOrWhiteSpace(note) ? null : note;

			return await ExecuteWriteAsync(async dbContext =>
			{
				/* Only an Active row ends, and only once: a retry after a lost reply, or a finish
				 * racing a later claim that closed this row as stale, matches nothing. The note goes
				 * as a plain null, never DBNull.Value, which EF Core 5's raw SQL cannot map. */
				int rows = await dbContext.Database.ExecuteSqlRawAsync(
					$@"UPDATE {TableName}
					SET outcome = {{1}},
						ended_at = {DatabaseUtcClockSql},
						raiders = {{2}},
						raiders_killed = {{3}},
						defenders_killed = {{4}},
						players_involved = {{5}},
						note = COALESCE({{6}}::text, note)
					WHERE id = {{0}} AND outcome = {RaidLogData.OutcomeActive}",
					new object[] { raidID, (short)outcome, raiders, raidersKilled, defendersKilled, playersInvolved, (object?)finalNote },
					ct).ConfigureAwait(false);

				return rows > 0;
			}, saveChanges: false, cancellationToken: ct).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<IReadOnlyList<RaidLogData>>> ActiveAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, CancellationToken ct = default)
		{
			if (worldServerID <= 0)
			{
				return DatabaseResult<IReadOnlyList<RaidLogData>>.Failure(DatabaseErrorCodes.ValidationError, "World server ID must be greater than zero.");
			}

			string[] scenes = DistinctScenes(sceneNames);
			if (scenes.Length < 1)
			{
				return DatabaseResult<IReadOnlyList<RaidLogData>>.Success(Array.Empty<RaidLogData>());
			}

			return await ExecuteReadAsync(async dbContext =>
			{
				List<RaidLogEntity> entities = await dbContext.RaidLog
					.AsNoTracking()
					.Where(e => e.WorldServerID == worldServerID && e.Outcome == RaidLogData.OutcomeActive && scenes.Contains(e.SceneName))
					.OrderBy(e => e.StartedAt)
					.ThenBy(e => e.ID)
					.ToListAsync(ct)
					.ConfigureAwait(false);

				return (IReadOnlyList<RaidLogData>)ToData(entities);
			}, cancellationToken: ct).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<IReadOnlyList<RaidLogData>>> HistoryAsync(long worldServerID, string sceneName, int targetSiteID, int limit, CancellationToken ct = default)
		{
			string? error = ValidateScene(worldServerID, sceneName);
			if (error != null)
			{
				return DatabaseResult<IReadOnlyList<RaidLogData>>.Failure(DatabaseErrorCodes.ValidationError, error);
			}

			int take = Math.Max(1, Math.Min(MaxHistoryLimit, limit));
			bool allTargets = targetSiteID < 0;

			return await ExecuteReadAsync(async dbContext =>
			{
				IQueryable<RaidLogEntity> query = dbContext.RaidLog
					.AsNoTracking()
					.Where(e => e.WorldServerID == worldServerID && e.SceneName == sceneName);
				if (!allTargets)
				{
					query = query.Where(e => e.TargetSiteID == targetSiteID);
				}

				List<RaidLogEntity> entities = await query
					.OrderByDescending(e => e.StartedAt)
					.ThenByDescending(e => e.ID)
					.Take(take)
					.ToListAsync(ct)
					.ConfigureAwait(false);

				return (IReadOnlyList<RaidLogData>)ToData(entities);
			}, cancellationToken: ct).ConfigureAwait(false);
		}

		/// <summary>
		/// Why a world and scene pair is refused, or null when it is valid.
		/// </summary>
		internal static string? ValidateScene(long worldServerID, string sceneName)
		{
			if (worldServerID <= 0)
			{
				return "World server ID must be greater than zero.";
			}
			if (string.IsNullOrWhiteSpace(sceneName))
			{
				return "Scene name must not be empty.";
			}
			if (sceneName.Length > MaxSceneNameLength)
			{
				return $"Scene name must be at most {MaxSceneNameLength} characters.";
			}
			return null;
		}

		private static string[] DistinctScenes(IReadOnlyCollection<string> sceneNames)
		{
			return sceneNames == null
				? Array.Empty<string>()
				: sceneNames.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToArray();
		}

		private static List<RaidLogData> ToData(List<RaidLogEntity> entities)
		{
			var results = new List<RaidLogData>(entities.Count);
			foreach (RaidLogEntity e in entities)
			{
				results.Add(new RaidLogData(
					e.ID,
					e.WorldServerID,
					e.SceneName,
					e.TargetSiteID,
					e.SourceSiteID,
					e.Kind,
					e.RaiderFactionID,
					e.RaiderRaceID,
					e.Outcome,
					DateTime.SpecifyKind(e.StartedAt, DateTimeKind.Utc),
					e.EndedAt.HasValue ? DateTime.SpecifyKind(e.EndedAt.Value, DateTimeKind.Utc) : (DateTime?)null,
					e.ClaimedBy,
					e.Raiders,
					e.RaidersKilled,
					e.DefendersKilled,
					e.PlayersInvolved,
					e.Note));
			}
			return results;
		}
	}
}
