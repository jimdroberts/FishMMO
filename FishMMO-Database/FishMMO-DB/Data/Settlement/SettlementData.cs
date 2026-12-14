using System;

namespace FishMMO.Database.Data
{
	/// <summary>
	/// Who holds one settlement, when that is not the race it was cut with (<c>world_settlements</c>).
	/// </summary>
	/// <remarks>
	/// <para>An override: a settlement without a row is held by its original race under its original
	/// name. Keyed by (world server, scene name, site id) and shared by every stacked copy of the
	/// scene on every scene server of that world.</para>
	/// <para><see cref="Condition"/> is a <c>FishMMO.Shared.SettlementCondition</c> stored as its
	/// underlying value (Held 0, Occupied 1, Sacked 2); this assembly cannot reference the shared
	/// enum, so callers cast. Do not renumber either side.</para>
	/// <para>A restore is a write, not a delete: Held, race zero, no name (<see cref="Restore"/>). It
	/// keeps the row so a poller sees the change and drops its own override.</para>
	/// </remarks>
	public struct SettlementData
	{
		/// <summary>The <see cref="Condition"/> value for a settlement held by its original race.</summary>
		public const byte ConditionHeld = 0;

		/// <summary>The <see cref="Condition"/> value for a settlement occupied by another race.</summary>
		public const byte ConditionOccupied = 1;

		/// <summary>The <see cref="Condition"/> value for a settlement with nobody in it.</summary>
		public const byte ConditionSacked = 2;

		/// <summary>The world server the settlement belongs to.</summary>
		public readonly long WorldServerID;

		/// <summary>The scene the settlement stands in.</summary>
		public readonly string SceneName;

		/// <summary>The settlement's point-of-interest id within that scene.</summary>
		public readonly int SiteID;

		/// <summary>The settlement's condition, as a <c>FishMMO.Shared.SettlementCondition</c> value.</summary>
		public readonly byte Condition;

		/// <summary>
		/// The holding race's template ID: the occupier when Occupied, the squatters when Sacked (zero
		/// when nobody squats there), zero when Held by the original race. Template IDs may be
		/// negative; zero alone means none.
		/// </summary>
		public readonly int HolderRaceID;

		/// <summary>
		/// The holder's faction template ID when it is not the holder race's own: the squatters'
		/// outlaw faction of a Sacked settlement. Zero otherwise (Held, Occupied, or squatters who
		/// fight for their race's faction).
		/// </summary>
		public readonly int HolderFactionID;

		/// <summary>The settlement's name while it differs from the cut name; null for the original.</summary>
		public readonly string? Name;

		/// <summary>
		/// The row's revision, bumped by one on every write. Ignored on write: the database assigns it.
		/// </summary>
		public readonly int Revision;

		/// <summary>When the row last changed (UTC, database clock). Ignored on write.</summary>
		public readonly DateTime UpdatedAt;

		/// <summary>Who made the last change: a character name, or a cause such as "raid".</summary>
		public readonly string UpdatedBy;

		public SettlementData(long worldServerID, string sceneName, int siteID, byte condition, int holderRaceID, string? name, int revision, DateTime updatedAt, string updatedBy, int holderFactionID = 0)
		{
			WorldServerID = worldServerID;
			SceneName = sceneName;
			SiteID = siteID;
			Condition = condition;
			HolderRaceID = holderRaceID;
			Name = name;
			Revision = revision;
			UpdatedAt = updatedAt;
			UpdatedBy = updatedBy;
			HolderFactionID = holderFactionID;
		}

		/// <summary>
		/// The write that hands a settlement back to its original race under its original name
		/// (no holder race, no holder faction).
		/// </summary>
		/// <param name="worldServerID">The world server the settlement belongs to.</param>
		/// <param name="sceneName">The scene the settlement stands in.</param>
		/// <param name="siteID">The settlement's point-of-interest id.</param>
		/// <param name="updatedBy">Who restored it.</param>
		public static SettlementData Restore(long worldServerID, string sceneName, int siteID, string updatedBy)
		{
			return new SettlementData(worldServerID, sceneName, siteID, ConditionHeld, 0, null, 0, default, updatedBy);
		}
	}
}
