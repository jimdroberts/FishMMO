using System;

namespace FishMMO.Database.Data
{
	/// <summary>
	/// The raid pressure of one hostile camp (<c>world_camps</c>).
	/// </summary>
	/// <remarks>
	/// <para><see cref="Strength"/> is as of <see cref="AtUtc"/>. The camp keeps growing from there:
	/// its current strength is min(max, <see cref="Strength"/> + growth per hour × the hours since
	/// <see cref="AtUtc"/>), worked out by the reader with the game's numbers. A camp without a row
	/// is at the game's initial strength.</para>
	/// <para>Keyed by (world server, scene name, site id) and shared by every stacked copy of the
	/// scene on every scene server of that world.</para>
	/// </remarks>
	public struct CampData
	{
		/// <summary>The world server the camp belongs to.</summary>
		public readonly long WorldServerID;

		/// <summary>The scene the camp stands in.</summary>
		public readonly string SceneName;

		/// <summary>The camp's point-of-interest id within that scene.</summary>
		public readonly int SiteID;

		/// <summary>The camp's strength as of <see cref="AtUtc"/>.</summary>
		public readonly int Strength;

		/// <summary>
		/// The instant (UTC, database clock) <see cref="Strength"/> was true; growth counts from here.
		/// </summary>
		public readonly DateTime AtUtc;

		/// <summary>Who made the last change: a server or a staff character name.</summary>
		public readonly string UpdatedBy;

		public CampData(long worldServerID, string sceneName, int siteID, int strength, DateTime atUtc, string updatedBy)
		{
			WorldServerID = worldServerID;
			SceneName = sceneName;
			SiteID = siteID;
			Strength = strength;
			AtUtc = atUtc;
			UpdatedBy = updatedBy;
		}
	}
}
