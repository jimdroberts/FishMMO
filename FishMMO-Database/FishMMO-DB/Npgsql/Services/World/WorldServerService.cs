using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using FishMMO.Database.Data;
using FishMMO.Database.Exceptions;
using FishMMO.Database.Npgsql.Entities;
using FishMMO.Database.Npgsql.Services.Interfaces;

namespace FishMMO.Database.Npgsql.Services
{
	/// <inheritdoc/>
	/// <remarks>
	/// <para><b>Error Handling:</b> All exceptions are classified by <c>BaseService</c> and mapped to <see cref="DatabaseResult"/> error codes
	/// (e.g., UNIQUE_VIOLATION, FOREIGN_KEY_VIOLATION, STALE_STATE, DATABASE_ERROR). Transient failures are retried automatically.</para>
	/// <para>Unique constraint violations are treated as failures; this service generally avoids relying on 23505 by using atomic SQL (<c>ON CONFLICT</c>) where applicable.</para>
	/// </remarks>
	public sealed class WorldServerService : BaseService<WorldServerEntity>, IWorldServerService
	{
		/// <summary>
		/// Initializes a new instance of WorldServerService.
		/// </summary>
		/// <param name="dbContextFactory">DbContext factory for creating contexts.</param>
		/// <exception cref="ArgumentNullException">Thrown when dbContextFactory is null.</exception>
		public WorldServerService(INpgsqlDbContextFactory dbContextFactory) : base(dbContextFactory)
		{
		}

		/// <summary>
		/// How recently a world must have pulsed, in seconds, for its name to be refused to a server
		/// starting at another address or port.
		/// </summary>
		/// <remarks>The age past which the server list and the server board call a server gone.</remarks>
		public const int NameHeldSeconds = 60;

		/// <summary>
		/// How far back <see cref="RetireAsync"/> dates a stopped world's pulse, in seconds: past every
		/// timeout a reader judges a pulse by, so the world reads as offline at once.
		/// </summary>
		public const int RetiredPulseAgeSeconds = 3600;

		/// <inheritdoc/>
		public async Task<DatabaseResult<(long ServerId, WorldServerData ServerData, ServerControlState Control)>> PersistAsync(
			string name,
			string address,
			ushort port,
			int characterCount,
			bool locked,
			CancellationToken cancellationToken = default)
		{
			if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(address))
			{
				return DatabaseResult<(long, WorldServerData, ServerControlState)>.Failure(DatabaseErrorCodes.ValidationError, "Server name and address must not be empty.");
			}

			var result = await ExecuteWriteAsync(async dbContext =>
			{
				/* locked and shutdown_at_utc are deliberately NOT overwritten on conflict.
				 *
				 * They are operator state, and this statement runs on every server startup.
				 * Writing EXCLUDED.locked meant restarting a world server silently unlocked it —
				 * so the one action an operator takes during maintenance undid the lock they had
				 * set to make the maintenance safe. The row keeps whatever the operator last
				 * said; only SetLockedAsync and SetShutdownAsync change it.
				 *
				 * The one exception is a shutdown whose deadline has passed. It has been carried out,
				 * or the process died before it could be, and either way a server starting now would
				 * read it and stop again at once. It is cleared here with the lock scheduling it set,
				 * and not as the old process exits: the scene servers hosting this world read the same
				 * row, and a deadline cleared under them reads as a shutdown called off.
				 *
				 * The row, and so the ID, belongs to the name and outlives the process. Plots,
				 * settlements, camps and parties are all stored under that ID. Two live processes
				 * under one name would therefore be one world run twice, so the WHERE refuses a name
				 * still pulsing from somewhere else. The same address and port is a restart. */
				var sql = $@"INSERT INTO {TableName} AS ws (name, address, port, character_count, locked)
					VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}})
					ON CONFLICT (name)
					DO UPDATE SET
						address = EXCLUDED.address,
						port = EXCLUDED.port,
						character_count = EXCLUDED.character_count,
						locked = CASE WHEN ws.shutdown_at_utc <= timezone('UTC', CURRENT_TIMESTAMP) THEN false ELSE ws.locked END,
						shutdown_at_utc = CASE WHEN ws.shutdown_at_utc <= timezone('UTC', CURRENT_TIMESTAMP) THEN NULL ELSE ws.shutdown_at_utc END,
						last_pulse = timezone('UTC', CURRENT_TIMESTAMP)
					WHERE (ws.address = EXCLUDED.address AND ws.port = EXCLUDED.port)
						OR ws.last_pulse < timezone('UTC', CURRENT_TIMESTAMP) - make_interval(secs => {NameHeldSeconds})
					RETURNING ws.id, ws.name, ws.time_created, ws.last_pulse, ws.address, ws.port, ws.character_count, {ServerControlSql.Columns("ws")}";

				// The control state is read through ServerControlSql so its shutdown countdown is
				// measured by the database clock, as every pulse's is.
				var registered = await ExecuteReturningOrDefaultAsync(
					dbContext,
					sql,
					new object[] { name, address, (int)port, characterCount, locked },
					reader =>
					{
						ServerControlState control = ServerControlSql.Read(reader, 7);
						var entity = new WorldServerEntity
						{
							ID = reader.GetInt64(0),
							Name = reader.GetString(1),
							TimeCreated = reader.GetDateTime(2),
							LastPulse = reader.GetDateTime(3),
							Address = reader.GetString(4),
							Port = reader.GetInt32(5),
							CharacterCount = reader.GetInt32(6),
							Locked = control.Locked,
							ShutdownAtUtc = control.ShutdownAtUtc,
						};
						return (Entity: entity, Control: control);
					},
					cancellationToken).ConfigureAwait(false);

				if (registered.Entity == null)
				{
					throw new DatabaseException(
						$"A world server named '{name}' is already running at another address or port. " +
						"Every world needs its own ServerName. If this world is being moved, stop the old server first, " +
						$"or wait {NameHeldSeconds} seconds if it crashed.",
						errorCode: DatabaseErrorCodes.ValidationError);
				}
				return registered;
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);

			return result.IsSuccess
				? DatabaseResult<(long ServerId, WorldServerData ServerData, ServerControlState Control)>.Success((result.Data.Entity.ID, MapEntityToDto(result.Data.Entity), result.Data.Control))
				: DatabaseResult<(long ServerId, WorldServerData ServerData, ServerControlState Control)>.Failure(result.ErrorCode, result.ErrorMessage, result.IsTransient);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<ServerControlState>> PulseAsync(long serverId, int characterCount, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult<ServerControlState>.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}

			var result = await ExecuteWriteAsync(async dbContext =>
			{
				/* The heartbeat is also how the server learns its own control state.
				 *
				 * RETURNING makes the read part of the write already being made, so adopting an
				 * operator's lock or shutdown costs no extra round trip and cannot observe a
				 * value from between two statements. */
				var sql = $@"UPDATE {TableName}
					SET last_pulse = timezone('UTC', CURRENT_TIMESTAMP), character_count = {{0}}
					WHERE id = {{1}}
					RETURNING {ServerControlSql.Columns(null)}";

				/* Nullable, so "no such row" is distinguishable from "row says unlocked".
				 *
				 * ExecuteReturningOrDefaultAsync yields default(T) when the UPDATE matched
				 * nothing, and default(ServerControlState) is a perfectly plausible healthy
				 * state — unlocked, no shutdown. A deregistered or deleted server would have
				 * read its own disappearance as an all-clear and carried on serving. */
				var state = await ExecuteReturningOrDefaultAsync(
					dbContext,
					sql,
					new object[] { characterCount, serverId },
					reader => (ServerControlState?)ServerControlSql.Read(reader, 0),
					cancellationToken).ConfigureAwait(false);

				if (!state.HasValue)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}

				return state.Value;
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);

			return result;
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult> SetLockedAsync(long serverId, bool locked, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}

			return await ExecuteWriteAsync(async dbContext =>
			{
				var sql = $@"UPDATE {TableName} SET locked = {{0}} WHERE id = {{1}}";

				var rowsAffected = await dbContext.Database.ExecuteSqlRawAsync(
					sql,
					new object[] { locked, serverId },
					cancellationToken).ConfigureAwait(false);

				if (rowsAffected <= 0)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult> SetShutdownAsync(long serverId, DateTime? shutdownAtUtc, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}

			return await ExecuteWriteAsync(async dbContext =>
			{
				/* Scheduling a shutdown locks the server in the same statement. A world that is
				 * about to stop must not be admitting anyone in the meantime, and leaving that
				 * to a second call would leave a window where it does — and a way for the two to
				 * disagree if the second one failed.
				 *
				 * Cancelling deliberately does NOT unlock. "Stop the shutdown" and "reopen to
				 * players" are different decisions: an operator who halts a shutdown because
				 * something looks wrong usually wants the world to stay closed while they look.
				 * Unlocking is its own command. */
				/* Each branch supplies exactly the parameters its statement references.
				 * Passing a placeholder the SQL never uses leaves an unbound parameter on the
				 * command, which is at best pointless and at worst provider-specific. */
				string sql;
				object[] parameters;
				if (shutdownAtUtc.HasValue)
				{
					sql = $@"UPDATE {TableName} SET shutdown_at_utc = {{0}}, locked = true WHERE id = {{1}}";
					parameters = new object[] { shutdownAtUtc.Value, serverId };
				}
				else
				{
					sql = $@"UPDATE {TableName} SET shutdown_at_utc = NULL WHERE id = {{0}}";
					parameters = new object[] { serverId };
				}

				var rowsAffected = await dbContext.Database.ExecuteSqlRawAsync(
					sql,
					parameters,
					cancellationToken).ConfigureAwait(false);

				if (rowsAffected <= 0)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<DateTime>> SetShutdownInAsync(long serverId, int seconds, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult<DateTime>.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}
			if (seconds < 0)
			{
				// A deadline in the past is an immediate shutdown with no warning. See the callers.
				return DatabaseResult<DateTime>.Failure(DatabaseErrorCodes.ValidationError, "The delay cannot be negative.");
			}

			return await ExecuteWriteAsync(async dbContext =>
			{
				// Locks in the same statement, for the reason given on SetShutdownAsync.
				DateTime? deadline = await ExecuteReturningOrDefaultAsync(
					dbContext,
					ServerControlSql.ScheduleIn(TableName),
					new object[] { (double)seconds, serverId },
					ServerControlSql.ReadScheduled,
					cancellationToken).ConfigureAwait(false);

				if (!deadline.HasValue)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}

				return deadline.Value;
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<ServerControlState>> FetchControlStateAsync(long serverId, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult<ServerControlState>.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}

			return await ExecuteReadAsync(async dbContext =>
			{
				/* Raw SQL so the time left before the shutdown is measured by the database clock,
				 * as the world server's own pulse measures it. The scene servers reading this
				 * row clear the world's characters on that deadline, and they must count down
				 * to the same moment the world server stops at, whatever their host clocks say. */
				var sql = $@"SELECT {ServerControlSql.Columns("w")}
					FROM {TableName} AS w
					WHERE w.id = {{0}}";

				var rows = await ReadRowsAsync(
					dbContext,
					sql,
					new object[] { serverId },
					reader => ServerControlSql.Read(reader, 0),
					cancellationToken).ConfigureAwait(false);

				if (rows.Count == 0)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}

				return rows[0];
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult> RetireAsync(long serverId, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}

			return await ExecuteWriteAsync(async dbContext =>
			{
				/* Never a DELETE. The row is what ties the world's name to its ID, and everything the
				 * world owns is stored under that ID: deleting it gave the next start a new ID, and
				 * every house, settlement and camp in the world came back unowned. */
				var sql = $@"UPDATE {TableName}
					SET character_count = 0,
						last_pulse = timezone('UTC', CURRENT_TIMESTAMP) - make_interval(secs => {RetiredPulseAgeSeconds})
					WHERE id = {{0}}";
				var rowsAffected = await dbContext.Database.ExecuteSqlRawAsync(sql, new object[] { serverId }, cancellationToken)
					.ConfigureAwait(false);
				if (rowsAffected <= 0)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<WorldServerData>> FetchAsync(long serverId, CancellationToken cancellationToken = default)
		{
			if (serverId <= 0)
			{
				return DatabaseResult<WorldServerData>.Failure(DatabaseErrorCodes.ValidationError, "Server ID must be greater than 0.");
			}

			return await ExecuteReadAsync(async dbContext =>
			{
				var server = await dbContext.WorldServers
					.AsNoTracking()
					.FirstOrDefaultAsync(s => s.ID == serverId, cancellationToken).ConfigureAwait(false);

				if (server == null)
				{
					throw new DatabaseEntityNotFoundException("WorldServer", serverId.ToString());
				}

				return MapEntityToDto(server);
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult<List<WorldServerData>>> FetchActiveAsync(
			float idleTimeoutSeconds = 60.0f,
			CancellationToken cancellationToken = default)
		{
			return await ExecuteReadAsync(async dbContext =>
			{
				// Use database server time to avoid clock skew issues between application and database servers.
				// Use numeric * interval to keep the timeout value parameterized.
				var sql = $@"SELECT * FROM {TableName}
					WHERE last_pulse >= (timezone('UTC', CURRENT_TIMESTAMP) - ({{0}} * INTERVAL '1 second'))";

				var servers = await dbContext.WorldServers
					.FromSqlRaw(sql, idleTimeoutSeconds)
					.AsNoTracking()
					.OrderBy(s => s.Name)
					.ToListAsync(cancellationToken).ConfigureAwait(false);
				return servers.Select(MapEntityToDto).ToList();
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <summary>
		/// Maps WorldServerEntity to WorldServerData DTO.
		/// </summary>
		/// <param name="entity">World server entity from database.</param>
		/// <returns>World server data DTO.</returns>
		private WorldServerData MapEntityToDto(WorldServerEntity entity)
		{
			return new WorldServerData(
				id: entity.ID,
				name: entity.Name,
				lastPulse: entity.LastPulse,
				address: entity.Address,
				port: entity.Port,
				characterCount: entity.CharacterCount,
				locked: entity.Locked
			);
		}
	}
}