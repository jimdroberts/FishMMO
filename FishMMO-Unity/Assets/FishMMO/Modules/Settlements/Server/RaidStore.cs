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
	/// Every call the raid director (<see cref="RaidSystem"/>) makes to the database, in one place: camp strength (read,
	/// adjusted, set), the claim that makes a raid the only one on its town, its end, and the raid log. Worker thread;
	/// nothing here touches Unity.
	/// </summary>
	/// <remarks>
	/// Camp strength is stored with the moment it was stored (<c>world_camps</c>), and grows on the database clock between
	/// writes, so every adjustment is one additive statement that folds the growth in (<see cref="AdjustCampAsync"/>).
	/// The raid log (<c>raid_log</c>) holds one Active row per (world, scene, target) at most: a second claim is refused,
	/// and a claim older than a raid can run (a crashed server's) is closed as Abandoned inside the next claim.
	/// </remarks>
	internal static class RaidStore
	{
		/// <summary>Longest note the raid log keeps.</summary>
		public const int MaxNoteLength = 256;

		/// <summary>Longest "updated by" / "claimed by" the tables keep.</summary>
		public const int MaxByLength = 64;

		/// <summary>The stored strength of every camp that has a row, of one world's scenes.</summary>
		public static async Task<SettlementStore.Read<IReadOnlyList<CampData>>> FetchCampsAsync(IRaidService service, long worldServerID, IReadOnlyCollection<string> sceneNames)
		{
			DatabaseResult<IReadOnlyList<CampData>> result = await service.FetchCampsAsync(worldServerID, sceneNames);
			return result.IsSuccess
				? new SettlementStore.Read<IReadOnlyList<CampData>>(true, result.Data ?? Array.Empty<CampData>(), null)
				: new SettlementStore.Read<IReadOnlyList<CampData>>(false, Array.Empty<CampData>(), Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>
		/// Moves a camp's strength by <paramref name="delta"/> (growth since its last write folded in), or sets it to
		/// <paramref name="setTo"/> when that is zero or more, and returns the row as written. A camp without a row starts at
		/// <see cref="RaidRules.InitialStrength"/>.
		/// </summary>
		public static async Task<SettlementStore.Read<CampData>> AdjustCampAsync(IRaidService service, long worldServerID, string sceneName, int siteID,
			int delta, int setTo, string by)
		{
			DatabaseResult<CampData> result = await service.AdjustCampAsync(worldServerID, sceneName, siteID, delta, setTo,
				RaidRules.InitialStrength, RaidRules.GrowthPerHour, RaidRules.MaxStrength, Clip(by, MaxByLength));
			return result.IsSuccess
				? new SettlementStore.Read<CampData>(true, result.Data, null)
				: new SettlementStore.Read<CampData>(false, default, Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>
		/// Claims a town for a raid: writes its Active log row unless one is already active for the same (world, scene,
		/// target). Returns the new row's id, or 0 when refused.
		/// </summary>
		public static async Task<SettlementStore.Read<long>> TryClaimAsync(IRaidService service, long worldServerID, string sceneName,
			int targetSiteID, int sourceSiteID, RaidKind kind, int raiderFactionID, int raiderRaceID, string claimedBy, string note)
		{
			RaidLogData claim = RaidLogData.ForClaim(worldServerID, sceneName, targetSiteID, sourceSiteID, (byte)kind,
				raiderFactionID, raiderRaceID, Clip(claimedBy, MaxByLength), 0, string.IsNullOrEmpty(note) ? null : Clip(note, MaxNoteLength));
			DatabaseResult<long> result = await service.TryClaimAsync(claim, RaidRules.StaleClaimAfter);
			return result.IsSuccess
				? new SettlementStore.Read<long>(true, result.Data, null)
				: new SettlementStore.Read<long>(false, 0, Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>Closes a raid's log row with how it ended and what it cost.</summary>
		public static async Task<SettlementStore.Read<bool>> FinishAsync(IRaidService service, long raidID, RaidOutcome outcome, int raiders,
			int raidersKilled, int defendersKilled, int playersInvolved, string note)
		{
			DatabaseResult<bool> result = await service.FinishAsync(raidID, (byte)outcome, raiders, raidersKilled, defendersKilled, playersInvolved,
				string.IsNullOrEmpty(note) ? null : Clip(note, MaxNoteLength));
			return result.IsSuccess
				? new SettlementStore.Read<bool>(true, result.Data, null)
				: new SettlementStore.Read<bool>(false, false, Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>The raids active in one world's scenes, on any server.</summary>
		public static async Task<SettlementStore.Read<IReadOnlyList<RaidLogData>>> ActiveAsync(IRaidService service, long worldServerID, IReadOnlyCollection<string> sceneNames)
		{
			DatabaseResult<IReadOnlyList<RaidLogData>> result = await service.ActiveAsync(worldServerID, sceneNames);
			return result.IsSuccess
				? new SettlementStore.Read<IReadOnlyList<RaidLogData>>(true, result.Data ?? Array.Empty<RaidLogData>(), null)
				: new SettlementStore.Read<IReadOnlyList<RaidLogData>>(false, Array.Empty<RaidLogData>(), Describe(result.ErrorCode, result.ErrorMessage));
		}

		/// <summary>A scene's raid log, newest first; one town's when <paramref name="targetSiteID"/> is not -1.</summary>
		public static async Task<SettlementStore.Read<IReadOnlyList<RaidLogData>>> HistoryAsync(IRaidService service, long worldServerID, string sceneName, int targetSiteID, int limit)
		{
			DatabaseResult<IReadOnlyList<RaidLogData>> result = await service.HistoryAsync(worldServerID, sceneName, targetSiteID, limit);
			return result.IsSuccess
				? new SettlementStore.Read<IReadOnlyList<RaidLogData>>(true, result.Data ?? Array.Empty<RaidLogData>(), null)
				: new SettlementStore.Read<IReadOnlyList<RaidLogData>>(false, Array.Empty<RaidLogData>(), Describe(result.ErrorCode, result.ErrorMessage));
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
