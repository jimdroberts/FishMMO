using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// One change of a settlement's holder, condition or name. See <see cref="Data.SettlementHistoryData"/>.
	/// </summary>
	/// <remarks>
	/// Append-only audit, written in the same transaction as the <see cref="WorldSettlementEntity"/>
	/// row it describes. Nothing updates a row once written, so there is no version column.
	/// </remarks>
	public class SettlementHistoryEntity
	{
		/// <summary>Primary key.</summary>
		public long ID { get; set; }

		/// <summary>The world server the settlement belongs to.</summary>
		public long WorldServerID { get; set; }

		/// <summary>The scene the settlement stands in.</summary>
		public string SceneName { get; set; }

		/// <summary>The settlement's point-of-interest id within that scene.</summary>
		public int SiteID { get; set; }

		/// <summary>The condition before the change, as <c>FishMMO.Shared.SettlementCondition</c>.</summary>
		public byte FromCondition { get; set; }

		/// <summary>The holding race before the change; zero for the original race or nobody.</summary>
		public int FromRaceID { get; set; }

		/// <summary>The holder's faction before the change; zero for the holder race's own faction.</summary>
		public int FromFactionID { get; set; }

		/// <summary>The condition after the change, as <c>FishMMO.Shared.SettlementCondition</c>.</summary>
		public byte ToCondition { get; set; }

		/// <summary>The holding race after the change; zero for the original race or nobody.</summary>
		public int ToRaceID { get; set; }

		/// <summary>The holder's faction after the change; zero for the holder race's own faction.</summary>
		public int ToFactionID { get; set; }

		/// <summary>The name after the change; null for the original name.</summary>
		public string? Name { get; set; }

		/// <summary>Why it changed: "staff", "raid", ...</summary>
		public string Cause { get; set; }

		/// <summary>Who changed it: a character name, or empty.</summary>
		public string Actor { get; set; }

		/// <summary>When it changed (UTC), stamped by the database clock.</summary>
		public DateTime At { get; set; }
	}
}
