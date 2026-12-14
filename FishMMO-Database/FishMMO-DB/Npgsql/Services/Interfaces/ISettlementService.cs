using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database.Data;

namespace FishMMO.Database.Npgsql.Services.Interfaces
{
	/// <summary>
	/// Service interface for settlement control (<c>world_settlements</c>) and its audit
	/// (<c>settlement_history</c>).
	/// </summary>
	/// <remarks>
	/// Rows are overrides: a settlement without one is held by the race it was cut with. Every
	/// scene server of a world reads the rows of the scenes it hosts on load, then polls
	/// <see cref="FetchChangedSinceAsync"/> to pick up changes another server made.
	/// </remarks>
	public interface ISettlementService
	{
		/// <summary>
		/// Fetches every settlement row of one world in the given scenes.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneNames">The scenes to read. Empty reads nothing.</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>The rows, restored (Held) rows included; empty when there are none.</returns>
		Task<DatabaseResult<IReadOnlyList<SettlementData>>> FetchForScenesAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches the settlement rows of one world in the given scenes that changed at or after
		/// <paramref name="sinceUtc"/>, and the database time the read was taken at.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneNames">The scenes to watch. May be empty: the poll still reports its time.</param>
		/// <param name="sinceUtc">
		/// Where the window starts, on the DATABASE clock: a previous poll's
		/// <see cref="SettlementPollData.AsOfUtc"/>, less a margin for writes committed after their
		/// stamp; or <see cref="DateTime.MinValue"/> for every row there is.
		/// </param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <remarks>
		/// The window is inclusive and a row can be returned by more than one poll; readers apply a
		/// row only when its <see cref="SettlementData.Revision"/> is newer than the one they hold.
		/// Restores come back as Held rows (race zero, no name), so readers clear their override.
		/// </remarks>
		Task<DatabaseResult<SettlementPollData>> FetchChangedSinceAsync(long worldServerID, IReadOnlyCollection<string> sceneNames, DateTime sinceUtc, CancellationToken cancellationToken = default);

		/// <summary>
		/// Writes a settlement's state and its history row in one transaction.
		/// </summary>
		/// <param name="row">
		/// The new state. <see cref="SettlementData.Revision"/> and <see cref="SettlementData.UpdatedAt"/>
		/// are ignored: the revision becomes the stored one plus one (1 for a first write) and the time
		/// is the database clock. An empty <see cref="SettlementData.Name"/> is stored as null. Occupied
		/// needs a holder race (any non-zero template ID); Sacked takes the squatters' race and
		/// <see cref="SettlementData.HolderFactionID"/>, or zero for both when nobody squats there.
		/// </param>
		/// <param name="history">
		/// Why and by whom (<see cref="SettlementHistoryData.Cause"/>, <see cref="SettlementHistoryData.Actor"/>).
		/// Its "from" pair is used only when the settlement had no row yet; otherwise the stored row
		/// is what it changed from. See <see cref="SettlementHistoryData.ForWrite"/>.
		/// </param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		/// <returns>The new revision.</returns>
		/// <remarks>
		/// To restore a settlement write <see cref="SettlementData.Restore"/> (Held, race zero, no
		/// name); the row is kept so pollers see the change.
		/// </remarks>
		Task<DatabaseResult<int>> SetAsync(SettlementData row, SettlementHistoryData history, CancellationToken cancellationToken = default);

		/// <summary>
		/// Fetches one settlement's history, newest first.
		/// </summary>
		/// <param name="worldServerID">The world server.</param>
		/// <param name="sceneName">The scene the settlement stands in.</param>
		/// <param name="siteID">The settlement's point-of-interest id.</param>
		/// <param name="limit">At most this many rows (clamped to 1..500).</param>
		/// <param name="cancellationToken">Token to cancel the operation.</param>
		Task<DatabaseResult<IReadOnlyList<SettlementHistoryData>>> HistoryAsync(long worldServerID, string sceneName, int siteID, int limit, CancellationToken cancellationToken = default);
	}
}
