using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// Who holds one settlement, when it is not the race it was cut with. See
	/// <see cref="Data.SettlementData"/>.
	/// </summary>
	/// <remarks>
	/// <para>An override row: a settlement with no row is held by its original race under its
	/// original name, as the scene was cut. A restore writes the row back to Held (race zero, no
	/// name) rather than deleting it, so a poller watching <see cref="UpdatedAt"/> sees the change
	/// and clears its own copy; a deleted row would simply never be read again.</para>
	/// <para>Keyed by world, scene and site, deliberately not by scene <em>instance</em>: every
	/// stacked copy of a scene, on every scene server of the world, shows the same holder.</para>
	/// </remarks>
	public class WorldSettlementEntity
	{
		/// <summary>The world server this settlement belongs to. Part of the primary key.</summary>
		public long WorldServerID { get; set; }

		/// <summary>The scene the settlement stands in. Part of the primary key.</summary>
		public string SceneName { get; set; }

		/// <summary>The settlement's point-of-interest id within that scene. Part of the primary key.</summary>
		public int SiteID { get; set; }

		/// <summary>
		/// The settlement's condition, as <c>FishMMO.Shared.SettlementCondition</c> (Held, Occupied,
		/// Sacked). Stored as its underlying value; this assembly cannot reference the shared enum.
		/// </summary>
		public byte Condition { get; set; }

		/// <summary>
		/// The holding race's template ID: the occupier when Occupied, the squatters when Sacked (zero
		/// when nobody squats there), zero when Held (the original race). Template IDs are hashes and
		/// may be negative; zero alone means none.
		/// </summary>
		public int HolderRaceID { get; set; }

		/// <summary>
		/// The holder's faction template ID when it is not the holder race's own faction: the
		/// squatters' outlaw faction (Brigands, Corsairs, ...) of a Sacked settlement. Zero otherwise,
		/// and always zero when Held or Occupied. May be negative, like every template ID.
		/// </summary>
		public int HolderFactionID { get; set; }

		/// <summary>The settlement's name while it differs from the cut name; null for the original.</summary>
		public string? Name { get; set; }

		/// <summary>Bumped by one on every write, so peers apply only newer states.</summary>
		public int Revision { get; set; }

		/// <summary>When the row last changed (UTC), stamped by the database clock.</summary>
		public DateTime UpdatedAt { get; set; }

		/// <summary>Who made the last change: a character name, or a cause such as "raid".</summary>
		public string UpdatedBy { get; set; }
	}
}
