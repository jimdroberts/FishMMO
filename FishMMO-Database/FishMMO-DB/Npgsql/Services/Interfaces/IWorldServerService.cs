using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces.Actions;

namespace FishMMO.Database.Npgsql.Services.Interfaces
{
	/// <summary>
	/// Service interface for world server registration and management operations.
	/// Provides async methods for server registration, heartbeat updates, and retrieval.
	/// </summary>
	/// <remarks>
	/// <para><b>Execution Strategy:</b> All write operations (PersistAsync, PulseAsync, RetireAsync) use execution strategy wrappers to handle transient database failures with automatic retry. FromSqlRaw and ExecuteSqlRawAsync calls do not automatically retry without manual wrapping.</para>
	/// <para><b>Read Operations:</b> Read operations use LINQ queries and are executed via BaseService execution wrappers for consistent exception mapping. Explicit transactions are used only when a write requires multiple database statements.</para>
	/// <para><b>Error Handling:</b> All database operations return <see cref="DatabaseResult"/> or <see cref="DatabaseResult{T}"/> with structured error codes (e.g., STALE_STATE, NOT_FOUND, UNIQUE_VIOLATION, DATABASE_ERROR) for comprehensive, safe error handling.</para>
	/// </remarks>
	public interface IWorldServerService : IFetchByKeyAction<long, WorldServerData>
	{
		/// <summary>
		/// Registers a world server under its name: the first start of a name creates its row, and
		/// every later start takes the same row, and so the same ID, back.
		/// </summary>
		/// <param name="name">Server name. It identifies the world: another name is another world, with nothing in it.</param>
		/// <param name="address">Server IP address or hostname.</param>
		/// <param name="port">Server port number.</param>
		/// <param name="characterCount">Current character count on server.</param>
		/// <param name="locked">Whether server is locked from accepting new connections.</param>
		/// <param name="cancellationToken">Cancellation token for async operation.</param>
		/// <returns>
		/// DatabaseResult containing (ServerId, ServerData, Control) if successful. Control is the
		/// row's operator state — the lock and any scheduled shutdown — read in the same statement,
		/// the same state <see cref="PulseAsync"/> returns, so a server adopts it from the moment it
		/// registers rather than from its first heartbeat.
		/// </returns>
		/// <remarks>
		/// <para><b>Operation:</b> One <c>INSERT ... ON CONFLICT (name) DO UPDATE</c>.</para>
		/// <para><b>Operator state:</b> An existing row keeps its lock and any shutdown still to come. A shutdown whose deadline has passed is cleared, with the lock it set, so the server does not stop again as it starts.</para>
		/// <para><b>Refused:</b> A validation error while the name is still pulsing from another address or port: two processes under one name would share one world's ID.</para>
		/// <para><b>Returns:</b> Failure if name/address empty or operation fails; Success with (ServerId, ServerData, Control) on success.</para>
		/// </remarks>
		Task<DatabaseResult<(long ServerId, WorldServerData ServerData, ServerControlState Control)>> PersistAsync(
			string name,
			string address,
			ushort port,
			int characterCount,
			bool locked,
			CancellationToken cancellationToken = default);

		/// <summary>
		/// Updates the last pulse timestamp and character count for a world server (heartbeat).
		/// Keeps server registration alive by updating last_pulse to prevent timeout.
		/// </summary>
		/// <param name="serverId">Server ID to pulse.</param>
		/// <param name="characterCount">Current character count on server.</param>
		/// <param name="cancellationToken">Cancellation token for async operation.</param>
		/// <returns>
		/// The row's <see cref="ServerControlState"/>, read back by the same statement: its lock, and
		/// any scheduled shutdown with the seconds left before it as the database clock measured
		/// them (<see cref="ServerControlState.ShutdownInSeconds"/>).
		/// </returns>
		/// <remarks>
		/// <para><b>Operation:</b> Uses ExecuteSqlRawAsync to UPDATE last_pulse and character_count.</para>
		/// <para><b>Execution Strategy:</b> Wrapped with CreateExecutionStrategy().ExecuteAsync() for transient failure retry (ExecuteSqlRawAsync doesn't auto-retry).</para>
		/// <para><b>Returns:</b> Failure if serverId <= 0; DatabaseEntityNotFoundException if no rows affected; Success if updated.</para>
		/// </remarks>
		Task<DatabaseResult<ServerControlState>> PulseAsync(long serverId, int characterCount, CancellationToken cancellationToken = default);

		/// <summary>
		/// Opens or closes this world server to new connections.
		/// </summary>
		/// <param name="serverId">World server row to update.</param>
		/// <param name="locked">True to close it to new arrivals.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Success, or NotFound when the row is gone.</returns>
		/// <remarks>
		/// The row is the authority; the server adopts it on its next pulse. Locking drains
		/// rather than evicts — see <see cref="ServerControlState.Locked"/>.
		/// </remarks>
		Task<DatabaseResult> SetLockedAsync(long serverId, bool locked, CancellationToken cancellationToken = default);

		/// <summary>
		/// Schedules or cancels this world server's shutdown.
		/// </summary>
		/// <param name="serverId">World server row to update.</param>
		/// <param name="shutdownAtUtc">Absolute UTC stop time, or <c>null</c> to cancel.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Success, or NotFound when the row is gone.</returns>
		/// <remarks>
		/// <para>
		/// Scheduling also locks the server, in the same statement. Cancelling does not unlock
		/// it: halting a shutdown and reopening to players are separate decisions.
		/// </para>
		/// <para>
		/// For a caller that already holds an absolute instant shared by several rows, such as a
		/// maintenance window stopping every target at one deadline. A request phrased as "in N
		/// seconds" belongs on <see cref="SetShutdownInAsync"/>: turning it into an instant here
		/// means adding the seconds to the caller's own clock, which moves the deadline by that
		/// clock's skew from the database the servers count down against.
		/// </para>
		/// </remarks>
		Task<DatabaseResult> SetShutdownAsync(long serverId, DateTime? shutdownAtUtc, CancellationToken cancellationToken = default);

		/// <summary>
		/// Schedules this world server's shutdown a number of seconds from now by the database
		/// clock, and locks it.
		/// </summary>
		/// <param name="serverId">World server row to update.</param>
		/// <param name="seconds">Delay in seconds. Zero means now; negative is refused.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>The UTC deadline written, or NotFound when the row is gone.</returns>
		/// <remarks>
		/// <para>
		/// The deadline is the database's own time plus <paramref name="seconds"/>, taken inside
		/// the statement that writes it. Every server counts a shutdown down against the database
		/// clock (<see cref="ServerControlState.ShutdownInSeconds"/>), so the delay asked for is the
		/// delay that elapses, whatever the requesting host's clock says. Locks in the same
		/// statement, as <see cref="SetShutdownAsync"/> does.
		/// </para>
		/// <para>
		/// A retry after a connection lost past the commit writes the deadline again from the
		/// retry's own instant: later by the reconnect, never earlier, and the returned deadline is
		/// the one the row holds.
		/// </para>
		/// </remarks>
		Task<DatabaseResult<DateTime>> SetShutdownInAsync(long serverId, int seconds, CancellationToken cancellationToken = default);

		/// <summary>
		/// Reads a world server's lock and shutdown state without writing a pulse.
		/// </summary>
		/// <param name="serverId">World server row to read.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>
		/// The control state, with the time left before any scheduled shutdown measured by the
		/// database clock, or NotFound when the row is gone.
		/// </returns>
		/// <remarks>
		/// For scene servers, which host scenes on behalf of a world but do not pulse its row.
		/// A world-wide shutdown has to reach them so they can warn their players and clear the
		/// world's characters out on the same deadline.
		/// </remarks>
		Task<DatabaseResult<ServerControlState>> FetchControlStateAsync(long serverId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Marks a world server as stopped: no characters, and a pulse old enough that it leaves the
		/// server list at once. The row stays, and with it the world's ID.
		/// </summary>
		/// <param name="serverId">World server row to update.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Success, or NotFound when the row is gone.</returns>
		/// <remarks>
		/// <para>
		/// There is deliberately no delete. Plots, settlements, camps, raids and parties are stored
		/// under the world's ID, and <see cref="PersistAsync"/> finds that ID again by the server's
		/// name, so a row removed on a clean stop would orphan all of them on the next start.
		/// </para>
		/// <para>
		/// The lock and any scheduled shutdown are left as they are: an operator's lock is meant to
		/// outlast the restart, and a shutdown that has been carried out is cleared by the next
		/// registration.
		/// </para>
		/// </remarks>
		Task<DatabaseResult> RetireAsync(long serverId, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches active world servers that have pulsed within the timeout window.
		/// Filters servers by last_pulse timestamp to return only servers that are currently online.
		/// </summary>
		/// <param name="idleTimeoutSeconds">Idle timeout in seconds before server considered inactive (default 60).</param>
		/// <param name="cancellationToken">Cancellation token for async operation.</param>
		/// <returns>DatabaseResult containing List of active WorldServerData ordered by name; empty list if no active servers.</returns>
		/// <remarks>
		/// <para><b>Operation:</b> LINQ query filtering by last_pulse >= (UtcNow - timeout), ordered by name.</para>
		/// <para><b>Execution Strategy:</b> BaseService handles retries and centralized exception mapping; explicit transactions are used only when a write requires multiple database statements.</para>
		/// </remarks>
		Task<DatabaseResult<List<WorldServerData>>> FetchActiveAsync(
			float idleTimeoutSeconds = 60.0f,
			CancellationToken cancellationToken = default);
	}
}