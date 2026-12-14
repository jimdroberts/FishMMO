using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database.Data;

namespace FishMMO.Database.Npgsql.Services.Interfaces
{
	/// <summary>
	/// Service interface for raids: camp pressure (<c>world_camps</c>) and the raid claim and audit
	/// (<c>raid_log</c>).
	/// </summary>
	/// <remarks>
	/// Both are shared by every stacked copy of a scene on every scene server of a world, so the
	/// rules that must hold across them live in single SQL statements: a camp's growth and kill
	/// deltas are folded in one upsert on the database clock, and a raid is claimed by an insert a
	/// partial unique index refuses when the target already has an Active raid.
	/// </remarks>
	public interface IRaidService
	{
		/// <summary>
		/// Fetches every camp row of one world in the given scenes.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneNames">The scenes to read. Empty reads nothing.</param>
		/// <param name="ct">Token to cancel the operation.</param>
		/// <returns>The rows; empty when there are none (every camp is then at the initial strength).</returns>
		Task<DatabaseResult<IReadOnlyList<CampData>>> FetchCampsAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, CancellationToken ct = default);

		/// <summary>
		/// Changes one camp's strength in a single atomic upsert, on the database clock, and returns
		/// the row as written.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneName">The scene the camp stands in.</param>
		/// <param name="siteID">The camp's site id.</param>
		/// <param name="delta">
		/// Added to the current strength, which is min(max, stored + growth per hour × hours since
		/// the stored instant), or <paramref name="initial"/> when the camp has no row; the sum is
		/// clamped to 0..<paramref name="max"/>. Ignored when <paramref name="setTo"/> is zero or more.
		/// </param>
		/// <param name="setTo">Zero or more: the strength to set (clamped to 0..max). Negative: apply <paramref name="delta"/>.</param>
		/// <param name="initial">The strength of a camp without a row.</param>
		/// <param name="growthPerHour">Strength gained per hour; zero or more.</param>
		/// <param name="max">The strength cap; above zero.</param>
		/// <param name="by">Who changed it: a server or a staff character name.</param>
		/// <param name="ct">Token to cancel the operation.</param>
		/// <returns>
		/// The row as written. <see cref="CampData.AtUtc"/> is the database time of the write, or a
		/// little before it when a fraction of a point of growth is carried over, so the reader's
		/// derived strength never loses growth to rounding.
		/// </returns>
		Task<DatabaseResult<CampData>> AdjustCampAsync(long worldServerID, string sceneName, int siteID, int delta, int setTo, int initial, int growthPerHour, int max, string by, CancellationToken ct = default);

		/// <summary>
		/// Claims a raid: inserts an Active <c>raid_log</c> row unless the target already has one.
		/// </summary>
		/// <param name="raid">
		/// The raid (<see cref="RaidLogData.ForClaim"/>). Its ID, outcome and times are ignored: the
		/// row is Active and started now on the database clock.
		/// </param>
		/// <param name="staleAfter">
		/// How old an Active row of the same (world, scene, target) must be to count as left by a
		/// crashed server. Such rows are closed as Abandoned (ended now) in the same transaction,
		/// before the insert. Above zero.
		/// </param>
		/// <param name="ct">Token to cancel the operation.</param>
		/// <returns>
		/// The new raid's ID; or a SUCCESS with 0 when the claim is refused because another raid on
		/// that target is Active. Failures are only errors (validation, database).
		/// </returns>
		Task<DatabaseResult<long>> TryClaimAsync(RaidLogData raid, TimeSpan staleAfter, CancellationToken ct = default);

		/// <summary>
		/// Ends an Active raid: writes its outcome, end time (database clock) and tallies.
		/// </summary>
		/// <param name="raidID">The raid's ID, from <see cref="TryClaimAsync"/>.</param>
		/// <param name="outcome">One of the ended outcomes (<see cref="RaidLogData.OutcomeWon"/> .. <see cref="RaidLogData.OutcomeAbandoned"/>).</param>
		/// <param name="raiders">How many raiders were mustered.</param>
		/// <param name="raidersKilled">How many raiders were killed.</param>
		/// <param name="defendersKilled">How many of the town's people were killed.</param>
		/// <param name="playersInvolved">How many players took part.</param>
		/// <param name="note">Free text for the audit; null keeps the claim's note.</param>
		/// <param name="ct">Token to cancel the operation.</param>
		/// <returns>
		/// True when the raid was Active and is now ended; false when it was not Active (already
		/// ended, closed as stale by another claim, or unknown).
		/// </returns>
		Task<DatabaseResult<bool>> FinishAsync(long raidID, byte outcome, int raiders, int raidersKilled, int defendersKilled, int playersInvolved, string? note, CancellationToken ct = default);

		/// <summary>
		/// Fetches the Active raids of one world in the given scenes.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneNames">The scenes to read. Empty reads nothing.</param>
		/// <param name="ct">Token to cancel the operation.</param>
		/// <returns>The Active rows, stale ones included (a later claim closes those).</returns>
		Task<DatabaseResult<IReadOnlyList<RaidLogData>>> ActiveAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, CancellationToken ct = default);

		/// <summary>
		/// Fetches the raid log of one scene, newest first.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneName">The scene.</param>
		/// <param name="targetSiteID">One target settlement's site id, or a negative value (-1) for every target.</param>
		/// <param name="limit">At most this many rows (clamped to 1..500).</param>
		/// <param name="ct">Token to cancel the operation.</param>
		Task<DatabaseResult<IReadOnlyList<RaidLogData>>> HistoryAsync(long worldServerID, string sceneName, int targetSiteID, int limit, CancellationToken ct = default);
	}
}
