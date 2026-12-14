using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// The raid pressure of one hostile camp. See <see cref="Data.CampData"/>.
	/// </summary>
	/// <remarks>
	/// <para>The stored <see cref="Strength"/> is as of <see cref="AtUtc"/>; the camp keeps growing
	/// from there, so its current strength is derived by the reader (stored + growth per hour times
	/// the hours since, capped). A camp with no row is at the game's initial strength as of the
	/// first time a server sees it; the server writes the row on first need.</para>
	/// <para>Keyed by world, scene and site, like <see cref="WorldSettlementEntity"/>: every stacked
	/// copy of a scene, on every scene server of the world, shares one camp strength.</para>
	/// </remarks>
	public class WorldCampEntity
	{
		/// <summary>The world server this camp belongs to. Part of the primary key.</summary>
		public long WorldServerID { get; set; }

		/// <summary>The scene the camp stands in. Part of the primary key.</summary>
		public string SceneName { get; set; }

		/// <summary>The camp's point-of-interest id within that scene. Part of the primary key.</summary>
		public int SiteID { get; set; }

		/// <summary>The camp's strength as of <see cref="AtUtc"/>, never below zero.</summary>
		public int Strength { get; set; }

		/// <summary>
		/// The instant (UTC, database clock) <see cref="Strength"/> was true. Growth is counted from
		/// here; a write may set it a little in the past to carry a fraction of a point of growth.
		/// </summary>
		public DateTime AtUtc { get; set; }

		/// <summary>Who made the last change: a server or a staff character name.</summary>
		public string UpdatedBy { get; set; }
	}
}
