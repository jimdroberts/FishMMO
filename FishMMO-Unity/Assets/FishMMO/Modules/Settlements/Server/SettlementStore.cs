using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Every call the Settlements server makes to the database, in one place: the read of a scene's settlements, the poll
	/// for changes made elsewhere, a staff change with its history row, and a settlement's history. Worker thread; nothing
	/// here touches Unity.
	/// </summary>
	/// <remarks>
	/// The rows are overrides (<c>world_settlements</c>): a settlement without one is held by the race it was cut with. A
	/// restore is written, not deleted (Held, race 0, no name), so a poller sees it and drops its override.
	/// </remarks>
	internal static class SettlementStore
	{
		/// <summary>Why the history says a change was made from a staff command.</summary>
		public const string StaffCause = "staff";

		/// <summary>Why the history says a change was made by a raid won (or a ruin resettled).</summary>
		public const string RaidCause = "raid";

		/// <summary>Longest name the table keeps.</summary>
		public const int MaxNameLength = 128;

		/// <summary>Longest actor or updated-by the table keeps.</summary>
		public const int MaxActorLength = 64;

		/// <summary>One read's outcome: the rows, or why there are none.</summary>
		public readonly struct Read<T>
		{
			public readonly bool Ok;
			public readonly T Data;
			public readonly string Error;

			public Read(bool ok, T data, string error)
			{
				Ok = ok;
				Data = data;
				Error = error;
			}
		}

		/// <summary>Every settlement row of one world in <paramref name="sceneNames"/>.</summary>
		public static async Task<Read<IReadOnlyList<SettlementData>>> FetchForScenesAsync(ISettlementService service, long worldServerID, IReadOnlyCollection<string> sceneNames)
		{
			DatabaseResult<IReadOnlyList<SettlementData>> result = await service.FetchForScenesAsync(worldServerID, sceneNames);
			return result.IsSuccess
				? new Read<IReadOnlyList<SettlementData>>(true, result.Data ?? Array.Empty<SettlementData>(), null)
				: new Read<IReadOnlyList<SettlementData>>(false, Array.Empty<SettlementData>(), Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>
		/// The rows of one world in <paramref name="sceneNames"/> changed at or after <paramref name="sinceUtc"/> (database
		/// clock, inclusive), and the database time the poll was taken at.
		/// </summary>
		public static async Task<Read<SettlementPollData>> FetchChangedSinceAsync(ISettlementService service, long worldServerID, IReadOnlyCollection<string> sceneNames, DateTime sinceUtc)
		{
			DatabaseResult<SettlementPollData> result = await service.FetchChangedSinceAsync(worldServerID, sceneNames, sinceUtc);
			return result.IsSuccess
				? new Read<SettlementPollData>(true, result.Data, null)
				: new Read<SettlementPollData>(false, default, Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>
		/// Writes a settlement's new state with its history row (cause <see cref="StaffCause"/> unless told otherwise) in one
		/// transaction.
		/// </summary>
		/// <param name="service">The settlement service.</param>
		/// <param name="worldServerID">The world.</param>
		/// <param name="sceneName">The scene the settlement stands in.</param>
		/// <param name="siteID">The settlement's site id.</param>
		/// <param name="condition">The new condition.</param>
		/// <param name="holderRaceID">The holder's race id when Occupied, the squatters' when Sacked (zero for nobody); ignored when Held.</param>
		/// <param name="name">The new name; null or empty for the original.</param>
		/// <param name="actor">Who made the change (the staff character's name).</param>
		/// <param name="originalRaceID">The race the settlement was cut with: the history's "from" race when it has no row yet.</param>
		/// <param name="cause">The history's cause: <see cref="StaffCause"/> or <see cref="RaidCause"/>.</param>
		/// <param name="holderFactionID">The squatters' sworn faction when Sacked (0 for their race's own, or nobody); ignored otherwise.</param>
		/// <returns>The new revision, or the reason the write failed.</returns>
		public static async Task<Read<int>> SetAsync(ISettlementService service, long worldServerID, string sceneName, int siteID,
			SettlementCondition condition, int holderRaceID, string name, string actor, int originalRaceID,
			string cause = StaffCause, int holderFactionID = 0)
		{
			SettlementData row = RowFor(worldServerID, sceneName, siteID, condition, holderRaceID, name, actor, 0, default, holderFactionID);
			SettlementHistoryData history = SettlementHistoryData.ForWrite(string.IsNullOrEmpty(cause) ? StaffCause : cause, row.UpdatedBy,
				SettlementData.ConditionHeld, originalRaceID);

			DatabaseResult<int> result = await service.SetAsync(row, history);
			return result.IsSuccess
				? new Read<int>(true, result.Data, null)
				: new Read<int>(false, 0, Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>
		/// The row a change is written as (and applied as, with the revision the write returned): a restore when Held under
		/// the cut name; the holder race kept for Occupied and Sacked (the squatters, 0 for nobody); the sworn faction only
		/// for Sacked.
		/// </summary>
		public static SettlementData RowFor(long worldServerID, string sceneName, int siteID, SettlementCondition condition, int holderRaceID,
			string name, string actor, int revision, DateTime updatedAtUtc, int holderFactionID = 0)
		{
			string by = Clip(actor, MaxActorLength);
			if (condition == SettlementCondition.Held && string.IsNullOrEmpty(name))
			{
				SettlementData restore = SettlementData.Restore(worldServerID, sceneName, siteID, by);
				return new SettlementData(worldServerID, sceneName, siteID, restore.Condition, 0, null, revision, updatedAtUtc, by);
			}
			return new SettlementData(worldServerID, sceneName, siteID, (byte)condition,
				condition == SettlementCondition.Held ? 0 : holderRaceID,
				string.IsNullOrEmpty(name) ? null : Clip(name, MaxNameLength), revision, updatedAtUtc, by,
				condition == SettlementCondition.Sacked ? holderFactionID : 0);
		}

		/// <summary>One settlement's history, newest first.</summary>
		public static async Task<Read<IReadOnlyList<SettlementHistoryData>>> HistoryAsync(ISettlementService service, long worldServerID, string sceneName, int siteID, int limit)
		{
			DatabaseResult<IReadOnlyList<SettlementHistoryData>> result = await service.HistoryAsync(worldServerID, sceneName, siteID, limit);
			return result.IsSuccess
				? new Read<IReadOnlyList<SettlementHistoryData>>(true, result.Data ?? Array.Empty<SettlementHistoryData>(), null)
				: new Read<IReadOnlyList<SettlementHistoryData>>(false, Array.Empty<SettlementHistoryData>(), Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>
		/// The state a row stands for, applied as it is: a restore (Held, race 0, no name) is stored too, so its revision
		/// orders it against anything older that arrives later, and it reads exactly as no override.
		/// </summary>
		public static SettlementState ToState(in SettlementData row)
		{
			return new SettlementState
			{
				SiteId = row.SiteID,
				Condition = (SettlementCondition)row.Condition,
				// Occupied: the occupier; Sacked: the squatters (0 for nobody); Held: the race it was cut with.
				HolderRaceID = row.Condition == SettlementData.ConditionHeld ? 0 : row.HolderRaceID,
				HolderFactionID = row.Condition == SettlementData.ConditionSacked ? row.HolderFactionID : 0,
				Name = string.IsNullOrEmpty(row.Name) ? null : row.Name,
				Revision = row.Revision,
			};
		}

		private static string Clip(string text, int length)
		{
			text = text ?? string.Empty;
			return text.Length <= length ? text : text.Substring(0, length);
		}

		private static string Describe(string code, string message)
		{
			return $"[{code}] {message}";
		}
	}
}
