using FishMMO.Shared.NameGeneration;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// One hostile site of a loaded scene as it was cut (a bandit camp, a goblin warren, a monster den...): read from its
	/// <see cref="ScenePointOfInterest"/> by <see cref="CampRegistry"/>, the same on both peers and in every stacked copy.
	/// Never changes. Whether it can raid is decided on the server from its spawners (<see cref="RaidRules"/>); how strong
	/// it is now is the server's pressure.
	/// </summary>
	public sealed class CampSite
	{
		/// <summary>The site's record id (<see cref="ScenePointOfInterest.Id"/>); spawner names carry it as "[&lt;hex&gt;]".</summary>
		public readonly int SiteId;

		/// <summary>What kind of site it is.</summary>
		public readonly POIType Kind;

		/// <summary>The race it was cut for (<see cref="ScenePointOfInterest.Race"/>, a naming key); empty for a kind that takes none.</summary>
		public readonly string RaceKey;

		/// <summary>Its name as cut (<see cref="ScenePointOfInterest.ResolvedName"/>).</summary>
		public readonly string Name;

		/// <summary>Its anchor, scene space.</summary>
		public readonly Vector3 Centre;

		/// <summary>Its footprint's bounding radius, metres.</summary>
		public readonly float Radius;

		/// <summary>Makes a camp.</summary>
		public CampSite(int siteId, POIType kind, string raceKey, string name, Vector3 centre, float radius)
		{
			SiteId = siteId;
			Kind = kind;
			RaceKey = raceKey ?? string.Empty;
			Name = name ?? string.Empty;
			Centre = centre;
			Radius = Mathf.Max(0.0f, radius);
		}

		/// <summary>The squared distance across the ground (x, z) from the anchor to a position.</summary>
		public float GroundDistanceSquared(Vector3 position)
		{
			float dx = position.x - Centre.x, dz = position.z - Centre.z;
			return dx * dx + dz * dz;
		}

		/// <summary>Whether a position lies within the footprint's radius, measured across the ground.</summary>
		public bool Contains(Vector3 position) => GroundDistanceSquared(position) <= Radius * Radius;

		/// <inheritdoc />
		public override string ToString() => $"{Name} [{(uint)SiteId:x8}] ({Kind}, {RaceKey})";
	}
}
