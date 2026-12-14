using System;

namespace FishMMO.Database.Data
{
	/// <summary>
	/// One change of a settlement's holder, condition or name (<c>settlement_history</c>).
	/// </summary>
	/// <remarks>
	/// Conditions are <c>FishMMO.Shared.SettlementCondition</c> values (see
	/// <see cref="SettlementData"/>); race IDs are race template IDs, zero for the original race or
	/// nobody; faction IDs are faction template IDs, zero for the holder race's own faction. When passed to <c>ISettlementService.SetAsync</c>, only <see cref="Cause"/>,
	/// <see cref="Actor"/> and the "from" values (condition, race, faction) are read, and those only
	/// when the settlement had no row yet: otherwise the stored row says what it changed from.
	/// </remarks>
	public struct SettlementHistoryData
	{
		/// <summary>Primary key. Zero on write.</summary>
		public readonly long ID;

		/// <summary>The world server the settlement belongs to.</summary>
		public readonly long WorldServerID;

		/// <summary>The scene the settlement stands in.</summary>
		public readonly string SceneName;

		/// <summary>The settlement's point-of-interest id within that scene.</summary>
		public readonly int SiteID;

		/// <summary>The condition before the change.</summary>
		public readonly byte FromCondition;

		/// <summary>The holding race before the change.</summary>
		public readonly int FromRaceID;

		/// <summary>The holder's faction before the change; zero for the holder race's own.</summary>
		public readonly int FromFactionID;

		/// <summary>The condition after the change.</summary>
		public readonly byte ToCondition;

		/// <summary>The holding race after the change.</summary>
		public readonly int ToRaceID;

		/// <summary>The holder's faction after the change; zero for the holder race's own.</summary>
		public readonly int ToFactionID;

		/// <summary>The name after the change; null for the original name.</summary>
		public readonly string? Name;

		/// <summary>Why it changed: "staff", "raid", ...</summary>
		public readonly string Cause;

		/// <summary>Who changed it: a character name, or empty.</summary>
		public readonly string Actor;

		/// <summary>When it changed (UTC, database clock). Ignored on write.</summary>
		public readonly DateTime At;

		public SettlementHistoryData(long id, long worldServerID, string sceneName, int siteID, byte fromCondition, int fromRaceID, byte toCondition, int toRaceID, string? name, string cause, string actor, DateTime at, int fromFactionID = 0, int toFactionID = 0)
		{
			ID = id;
			WorldServerID = worldServerID;
			SceneName = sceneName;
			SiteID = siteID;
			FromCondition = fromCondition;
			FromRaceID = fromRaceID;
			ToCondition = toCondition;
			ToRaceID = toRaceID;
			Name = name;
			Cause = cause;
			Actor = actor;
			At = at;
			FromFactionID = fromFactionID;
			ToFactionID = toFactionID;
		}

		/// <summary>
		/// The history argument of a write: why and by whom, and what the settlement was before when
		/// it has no row yet (Held by its original race, normally).
		/// </summary>
		/// <param name="cause">Why it changed: "staff", "raid", ...</param>
		/// <param name="actor">Who changed it.</param>
		/// <param name="fromCondition">The condition before, used only when no row exists yet.</param>
		/// <param name="fromRaceID">The holding race before, used only when no row exists yet.</param>
		/// <param name="fromFactionID">The holder's faction before, used only when no row exists yet.</param>
		public static SettlementHistoryData ForWrite(string cause, string actor, byte fromCondition = SettlementData.ConditionHeld, int fromRaceID = 0, int fromFactionID = 0)
		{
			return new SettlementHistoryData(0, 0, null, 0, fromCondition, fromRaceID, 0, 0, null, cause, actor, default, fromFactionID);
		}
	}
}
