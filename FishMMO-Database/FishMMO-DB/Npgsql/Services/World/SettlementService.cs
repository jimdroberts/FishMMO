using System;
using System.Collections.Generic;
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
	/// Persists settlement control: one override row per (world, scene, site) in
	/// <c>world_settlements</c>, and an audit row per change in <c>settlement_history</c>.
	/// </summary>
	/// <remarks>
	/// <para>Rows are stamped by the database clock (<see cref="BaseService{TEntity}.DatabaseUtcClockSql"/>),
	/// never a server's own, because every scene server of the world polls them by time; and the poll
	/// reports the database time it was taken at for the same reason (see <see cref="SettlementPollData"/>).</para>
	/// <para>A write locks the stored row, upserts it with the revision bumped by one, and inserts the
	/// history row, in one transaction: two servers changing the same settlement at once serialise on
	/// the row and each gets its own revision. A write retried after its commit reply was lost bumps
	/// the revision again and records a second history row; both are harmless (readers take the
	/// newest revision, and the audit shows the same change twice).</para>
	/// </remarks>
	public sealed class SettlementService : BaseService<WorldSettlementEntity>, ISettlementService
	{
		/// <summary>Longest scene name a row holds, matching the column.</summary>
		public const int MaxSceneNameLength = 100;

		/// <summary>Longest settlement name a row holds, matching the column.</summary>
		public const int MaxNameLength = 128;

		/// <summary>Longest <c>updated_by</c> / <c>actor</c> a row holds, matching the columns.</summary>
		public const int MaxActorLength = 64;

		/// <summary>Longest history cause a row holds, matching the column.</summary>
		public const int MaxCauseLength = 32;

		/// <summary>Most history rows one <see cref="HistoryAsync"/> call returns.</summary>
		public const int MaxHistoryLimit = 500;

		public SettlementService(INpgsqlDbContextFactory dbContextFactory) : base(dbContextFactory)
		{
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<IReadOnlyList<SettlementData>>> FetchForScenesAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, CancellationToken cancellationToken = default)
		{
			if (worldServerID <= 0)
			{
				return DatabaseResult<IReadOnlyList<SettlementData>>.Failure(DatabaseErrorCodes.ValidationError, "World server ID must be greater than zero.");
			}

			string[] scenes = DistinctScenes(sceneNames);
			if (scenes.Length < 1)
			{
				return DatabaseResult<IReadOnlyList<SettlementData>>.Success(Array.Empty<SettlementData>());
			}

			return await ExecuteReadAsync(async dbContext =>
			{
				List<WorldSettlementEntity> entities = await dbContext.WorldSettlements
					.AsNoTracking()
					.Where(e => e.WorldServerID == worldServerID && scenes.Contains(e.SceneName))
					.ToListAsync(cancellationToken)
					.ConfigureAwait(false);

				return (IReadOnlyList<SettlementData>)ToData(entities);
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<SettlementPollData>> FetchChangedSinceAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, DateTime sinceUtc, CancellationToken cancellationToken = default)
		{
			if (worldServerID <= 0)
			{
				return DatabaseResult<SettlementPollData>.Failure(DatabaseErrorCodes.ValidationError, "World server ID must be greater than zero.");
			}

			string[] scenes = DistinctScenes(sceneNames);
			DateTime since = DateTime.SpecifyKind(sinceUtc, DateTimeKind.Utc);

			return await ExecuteReadAsync(async dbContext =>
			{
				/* The database clock BEFORE the rows are read, so "every row stamped at or after this
				 * is still to be found" is a statement about the clock the writers stamp with. Read
				 * even when there is nothing to watch, so an empty poll still moves the window. */
				DateTime asOfUtc = await ReadDatabaseUtcNowAsync(dbContext, cancellationToken).ConfigureAwait(false);

				if (scenes.Length < 1)
				{
					return new SettlementPollData(Array.Empty<SettlementData>(), asOfUtc);
				}

				List<WorldSettlementEntity> entities = await dbContext.WorldSettlements
					.AsNoTracking()
					.Where(e => e.WorldServerID == worldServerID && e.UpdatedAt >= since && scenes.Contains(e.SceneName))
					.ToListAsync(cancellationToken)
					.ConfigureAwait(false);

				return new SettlementPollData(ToData(entities), asOfUtc);
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<int>> SetAsync(SettlementData row, SettlementHistoryData history, CancellationToken cancellationToken = default)
		{
			string? error = Validate(row, history);
			if (error != null)
			{
				return DatabaseResult<int>.Failure(DatabaseErrorCodes.ValidationError, error);
			}

			long worldServerID = row.WorldServerID;
			string sceneName = row.SceneName;
			int siteID = row.SiteID;
			short condition = row.Condition;
			int holderRaceID = row.HolderRaceID;
			int holderFactionID = row.HolderFactionID;
			string? name = string.IsNullOrWhiteSpace(row.Name) ? null : row.Name!.Trim();
			string updatedBy = row.UpdatedBy ?? string.Empty;
			string cause = history.Cause.Trim();
			string actor = history.Actor ?? string.Empty;

			return await ExecuteTransactionAsync(async dbContext =>
			{
				string historyTable = dbContext.GetTableName<SettlementHistoryEntity>();

				/* What it changes from: the stored row, locked so a concurrent write to the same
				 * settlement waits and records this one as its "from". No row yet means the caller's
				 * "from" (normally Held by the original race). */
				(short Condition, int RaceID, int FactionID)? stored = await ExecuteReturningOrDefaultAsync(
					dbContext,
					$@"SELECT condition, holder_race_id, holder_faction_id FROM {TableName}
						WHERE world_server_id = {{0}} AND scene_name = {{1}} AND site_id = {{2}}
						FOR UPDATE",
					new object[] { worldServerID, sceneName, siteID },
					reader => ((short Condition, int RaceID, int FactionID)?)(reader.GetInt16(0), reader.GetInt32(1), reader.GetInt32(2)),
					cancellationToken).ConfigureAwait(false);

				short fromCondition = stored?.Condition ?? history.FromCondition;
				int fromRaceID = stored?.RaceID ?? history.FromRaceID;
				int fromFactionID = stored?.FactionID ?? history.FromFactionID;

				/* The revision is the stored one plus one, or 1 for a first write; the ON CONFLICT
				 * list is the table's primary key. Stamped by the database clock, which every
				 * poller's window is measured on. */
				(int Revision, DateTime UpdatedAt) written = await ExecuteReturningAsync(
					dbContext,
					$@"INSERT INTO {TableName}
						(world_server_id, scene_name, site_id, condition, holder_race_id, holder_faction_id, name, revision, updated_at, updated_by)
					VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}}, {{6}}::text, 1, {DatabaseUtcClockSql}, {{7}})
					ON CONFLICT (world_server_id, scene_name, site_id)
					DO UPDATE SET
						condition = EXCLUDED.condition,
						holder_race_id = EXCLUDED.holder_race_id,
						holder_faction_id = EXCLUDED.holder_faction_id,
						name = EXCLUDED.name,
						revision = {TableName}.revision + 1,
						updated_at = EXCLUDED.updated_at,
						updated_by = EXCLUDED.updated_by
					RETURNING revision, updated_at",
					new object[] { worldServerID, sceneName, siteID, condition, holderRaceID, holderFactionID, (object?)name ?? DBNull.Value, updatedBy },
					reader => (reader.GetInt32(0), reader.GetDateTime(1)),
					cancellationToken).ConfigureAwait(false);

				/* The name goes as a plain null, never DBNull.Value: EF Core 5's raw-SQL parameters
				 * look up a type mapping for each value's CLR type and have none for DBNull, so a
				 * sack or a restore (no name) would throw before anything was sent. */
				await dbContext.Database.ExecuteSqlRawAsync(
					$@"INSERT INTO {historyTable}
						(world_server_id, scene_name, site_id, from_condition, from_race_id, from_faction_id, to_condition, to_race_id, to_faction_id, name, cause, actor, at)
					VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}}, {{6}}, {{7}}, {{8}}, {{9}}::text, {{10}}, {{11}}, {{12}})",
					new object[] { worldServerID, sceneName, siteID, fromCondition, fromRaceID, fromFactionID, condition, holderRaceID, holderFactionID, (object?)name, cause, actor, written.UpdatedAt },
					cancellationToken).ConfigureAwait(false);

				return written.Revision;
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<IReadOnlyList<SettlementHistoryData>>> HistoryAsync(long worldServerID, string sceneName, int siteID, int limit, CancellationToken cancellationToken = default)
		{
			if (worldServerID <= 0)
			{
				return DatabaseResult<IReadOnlyList<SettlementHistoryData>>.Failure(DatabaseErrorCodes.ValidationError, "World server ID must be greater than zero.");
			}
			if (string.IsNullOrWhiteSpace(sceneName))
			{
				return DatabaseResult<IReadOnlyList<SettlementHistoryData>>.Failure(DatabaseErrorCodes.ValidationError, "Scene name must not be empty.");
			}

			int take = Math.Max(1, Math.Min(MaxHistoryLimit, limit));

			return await ExecuteReadAsync(async dbContext =>
			{
				List<SettlementHistoryEntity> entities = await dbContext.SettlementHistory
					.AsNoTracking()
					.Where(e => e.WorldServerID == worldServerID && e.SceneName == sceneName && e.SiteID == siteID)
					.OrderByDescending(e => e.At)
					.ThenByDescending(e => e.ID)
					.Take(take)
					.ToListAsync(cancellationToken)
					.ConfigureAwait(false);

				var results = new List<SettlementHistoryData>(entities.Count);
				foreach (SettlementHistoryEntity e in entities)
				{
					results.Add(new SettlementHistoryData(
						e.ID,
						e.WorldServerID,
						e.SceneName,
						e.SiteID,
						e.FromCondition,
						e.FromRaceID,
						e.ToCondition,
						e.ToRaceID,
						e.Name,
						e.Cause,
						e.Actor,
						DateTime.SpecifyKind(e.At, DateTimeKind.Utc),
						e.FromFactionID,
						e.ToFactionID));
				}
				return (IReadOnlyList<SettlementHistoryData>)results;
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <summary>
		/// Why a write is refused, or null when it is valid.
		/// </summary>
		internal static string? Validate(SettlementData row, SettlementHistoryData history)
		{
			if (row.WorldServerID <= 0)
			{
				return "World server ID must be greater than zero.";
			}
			if (string.IsNullOrWhiteSpace(row.SceneName))
			{
				return "Scene name must not be empty.";
			}
			if (row.SceneName.Length > MaxSceneNameLength)
			{
				return $"Scene name must be at most {MaxSceneNameLength} characters.";
			}
			if (row.Condition > SettlementData.ConditionSacked)
			{
				return $"Unknown settlement condition {row.Condition}.";
			}
			/* Race and faction IDs are template IDs, deterministic string hashes that are as often
			 * negative as not: zero alone means none, so there is no sign check. A Sacked settlement
			 * may name its squatters (race and faction) or nobody. */
			if (row.Condition == SettlementData.ConditionOccupied && row.HolderRaceID == 0)
			{
				return "An occupied settlement needs a holder race.";
			}
			if (row.Name != null && row.Name.Trim().Length > MaxNameLength)
			{
				return $"Settlement name must be at most {MaxNameLength} characters.";
			}
			if (row.UpdatedBy != null && row.UpdatedBy.Length > MaxActorLength)
			{
				return $"Updated-by must be at most {MaxActorLength} characters.";
			}
			if (string.IsNullOrWhiteSpace(history.Cause))
			{
				return "History cause must not be empty.";
			}
			if (history.Cause.Trim().Length > MaxCauseLength)
			{
				return $"History cause must be at most {MaxCauseLength} characters.";
			}
			if (history.Actor != null && history.Actor.Length > MaxActorLength)
			{
				return $"History actor must be at most {MaxActorLength} characters.";
			}
			if (history.FromCondition > SettlementData.ConditionSacked)
			{
				return $"Unknown settlement condition {history.FromCondition}.";
			}
			return null;
		}

		private static string[] DistinctScenes(IReadOnlyCollection<string> sceneNames)
		{
			return sceneNames == null
				? Array.Empty<string>()
				: sceneNames.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.Ordinal).ToArray();
		}

		private static List<SettlementData> ToData(List<WorldSettlementEntity> entities)
		{
			var results = new List<SettlementData>(entities.Count);
			foreach (WorldSettlementEntity e in entities)
			{
				results.Add(new SettlementData(
					e.WorldServerID,
					e.SceneName,
					e.SiteID,
					e.Condition,
					e.HolderRaceID,
					e.Name,
					e.Revision,
					DateTime.SpecifyKind(e.UpdatedAt, DateTimeKind.Utc),
					e.UpdatedBy,
					e.HolderFactionID));
			}
			return results;
		}
	}
}
