using FishMMO.Shared.NameGeneration;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// One settlement of a loaded scene as it was cut: read from its <see cref="ScenePointOfInterest"/> by
	/// <see cref="SettlementRegistry"/>, the same on both peers and in every stacked copy. Never changes; who holds it now is
	/// <see cref="SettlementStates"/>.
	/// </summary>
	public sealed class SettlementSite
	{
		/// <summary>The site's record id (<see cref="ScenePointOfInterest.Id"/>); spawner names carry it as "[&lt;hex&gt;]".</summary>
		public readonly int SiteId;

		/// <summary>What kind of settlement it is.</summary>
		public readonly POIType Kind;

		/// <summary>The race it was cut for (<see cref="ScenePointOfInterest.Race"/>, a naming key); empty for a kind that takes none.</summary>
		public readonly string OriginalRaceKey;

		/// <summary>Its name as cut (<see cref="ScenePointOfInterest.ResolvedName"/>).</summary>
		public readonly string OriginalName;

		/// <summary>Its anchor, scene space.</summary>
		public readonly Vector3 Centre;

		/// <summary>Its footprint's bounding radius, metres.</summary>
		public readonly float Radius;

		/// <summary>A capital: it never changes hands.</summary>
		public readonly bool IsCapital;

		/// <summary>The biome at the anchor as the cut recorded it (<see cref="PointOfInterestRecord.BiomeID"/>), 0 when unknown.</summary>
		public readonly int BiomeID;

		/// <summary>The biome's climate variant as index + 1, 0 for none (<see cref="PointOfInterestRecord.VariantIndex"/>).</summary>
		public readonly byte VariantIndex;

		/// <summary>Makes a site.</summary>
		public SettlementSite(int siteId, POIType kind, string originalRaceKey, string originalName, Vector3 centre, float radius,
			int biomeID = 0, byte variantIndex = 0)
		{
			SiteId = siteId;
			Kind = kind;
			OriginalRaceKey = originalRaceKey ?? string.Empty;
			OriginalName = originalName ?? string.Empty;
			Centre = centre;
			Radius = Mathf.Max(0.0f, radius);
			IsCapital = kind == POIType.Capital;
			BiomeID = biomeID;
			VariantIndex = variantIndex;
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
		public override string ToString() => $"{OriginalName} [{(uint)SiteId:x8}] ({Kind}, {OriginalRaceKey})";
	}
}
