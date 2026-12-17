#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared.NameGeneration;
using UnityEngine;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>Whether a kind is found in the generated ground or budgeted and placed.</summary>
	public enum PointOfInterestPlacement : byte
	{
		/// <summary>Found in the data (a fall, a lake, a peak, a biome's heart); never budgeted.</summary>
		Detected,
		/// <summary>Sited on a scored grid against a budget per square kilometre.</summary>
		Placed,
	}

	/// <summary>How a detected kind is found.</summary>
	public enum PointOfInterestDetector : byte
	{
		None,
		Falls,
		Rapids,
		Rivers,
		Lakes,
		Springs,
		HotSprings,
		RiverMouths,
		Deltas,
		Peaks,
		Passes,
		Gorges,
		Mesas,
		Buttes,
		Islands,
		Bays,
		Headlands,
		Sinkholes,
		/// <summary>Connected ground of the rule's biomes, marked at the cell nearest its centroid.</summary>
		BiomeCluster,
		/// <summary>As <see cref="BiomeCluster"/>, marked at its highest cell (a volcano's summit).</summary>
		BiomeClusterHighest,
		/// <summary>As <see cref="BiomeCluster"/>, marked at its lowest cell (a lake of something other than water).</summary>
		BiomeClusterLowest,
	}

	/// <summary>
	/// One biome's default weight for a kind or a template variant, matched by the biome asset's name (case ignored): what the
	/// biome art authoring writes onto the biome's template; the cut reads the template's.
	/// </summary>
	[Serializable]
	public struct PointOfInterestBiomeWeight
	{
		public string Biome;
		public float Weight;

		public PointOfInterestBiomeWeight(string biome, float weight)
		{
			Biome = biome;
			Weight = weight;
		}
	}

	/// <summary>
	/// What one point-of-interest kind needs and how many a scene gets: the catalogue's row for it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Plain data so the planner stays pure and testable: the defaults are code
	/// (<see cref="PointOfInterestRules.Defaults"/>), a <see cref="PointOfInterestCatalogue"/> asset may replace any row,
	/// and a scene's <see cref="PointOfInterestSettings"/> may change a row's budget for that scene alone.
	/// </para>
	/// <para>
	/// <b>Budgets are per square kilometre at Normal density</b>, multiplied by the density preset and the scene's
	/// multiplier, then clamped to [<see cref="Min"/>, <see cref="Max"/>]. A Min is a wish, never a promise: a kind
	/// whose ground the scene does not have gets none.
	/// </para>
	/// </remarks>
	[Serializable]
	public sealed class PointOfInterestKindRule
	{
		/// <summary>No altitude limit.</summary>
		public const float Unbounded = 100000f;

		public POIType Kind;
		public PointOfInterestPlacement Placement = PointOfInterestPlacement.Placed;
		public bool Enabled = true;

		/// <summary>Sites per km² at Normal density.</summary>
		[Header("Budget")]
		public float PerKm2;
		public int Min;
		public int Max = 4;
		/// <summary>Least distance between two sites of this kind, metres.</summary>
		public float SpacingMetres = 400f;

		/// <summary>Smallest and largest footprint radius, metres; each site draws its own between them.</summary>
		[Header("Footprint")]
		public float FootprintMin = 10f;
		public float FootprintMax = 20f;
		/// <summary>Steepest ground anywhere in the footprint, degrees.</summary>
		public float MaxSlopeDegrees = 22f;
		/// <summary>Most height difference across the footprint, metres; 0 derives it from the radius and slope.</summary>
		public float MaxReliefMetres;

		/// <summary>Altitude band of the site's anchor, metres above sea level.</summary>
		[Header("Ground")]
		public float MinAltitude = -Unbounded;
		public float MaxAltitude = Unbounded;
		/// <summary>On the sea floor: <see cref="MinDepth"/> … <see cref="MaxDepth"/> metres under sea level.</summary>
		public bool Underwater;
		public float MinDepth = 4f;
		public float MaxDepth = 40f;
		/// <summary>Hardest-rock requirement, 0 … 1 (geology hardness); 0 for none.</summary>
		public float MinHardness;
		/// <summary>Needs a steep, hard rock face with standable ground at its foot (caves, overhangs, mines).</summary>
		public bool Face;
		/// <summary>Stands where a river crosses the way between two settlements (a bridge).</summary>
		public bool RiverCrossing;
		/// <summary>
		/// Stands on a river's bank, its front to the water (a watermill, a sawmill), on a steady reach well
		/// clear of any fall, where the bank stands a little over the water.
		/// </summary>
		public bool RiverBank;
		/// <summary>Prefers ground standing over its surroundings, open to the wind (a windmill).</summary>
		public bool Exposed;

		/// <summary>
		/// May stand IN a river's current (<see cref="PointOfInterestWaterSites.TryChannelSpot"/>): a ship
		/// mill, a lift-net stage, a toll keep, moored <see cref="ChannelBankMetres"/> off a bank where the channel is
		/// <see cref="ChannelMinDepth"/> deep and runs <see cref="ChannelMinSpeed"/>. Off for every rule until the in-stream pieces exist.
		/// </summary>
		[Header("In the Water")]
		public bool InStream;
		public float ChannelMinDepth = 1.5f;
		public float ChannelMinSpeed = 0.8f;
		public float ChannelBankMetres = 10f;
		/// <summary>May stand astride a river's bank, half over the water (a river staple's quay: <see cref="PointOfInterestWaterSites.TryBankQuay"/>).</summary>
		public bool BankStraddle;
		/// <summary>
		/// May stand on piles over a lake's shallows, <see cref="ShallowsMinDepth"/> … <see cref="ShallowsMaxDepth"/> deep, joined to the
		/// strand by a causeway no longer than <see cref="ShallowsShoreMetres"/> (<see cref="PointOfInterestWaterSites.TryShallows"/>).
		/// </summary>
		public bool Shallows;
		public float ShallowsMinDepth = 0.5f;
		public float ShallowsMaxDepth = 3f;
		public float ShallowsShoreMetres = 300f;
		/// <summary>
		/// An underwater kind (<see cref="Underwater"/>) that may also lie under a lake, by its depth below THAT lake's level;
		/// off: under the sea only, as every sunken kind was.
		/// </summary>
		public bool InLakes;
		/// <summary>
		/// Afloat on the open sea's SURFACE: sited as an <see cref="Underwater"/> kind over at least <see cref="MinDepth"/>
		/// of water by the kind's OWN band (never the biome's UnderwaterSiteDepth), but stood at sea level, not on the floor.
		/// </summary>
		public bool Afloat;
		/// <summary>At least this far from anything but the open sea (ground, a shut-in basin), metres; 0 for no such rule.</summary>
		public float OffshoreMetres;

		/// <summary>Within this of a settlement, metres; 0 for no such rule. The site's parent is that settlement.</summary>
		[Header("Neighbours")]
		public float NearSettlementMetres;
		/// <summary>At least this far from every settlement, metres; 0 for no such rule.</summary>
		public float AwayFromSettlementsMetres;
		/// <summary>Within this of the open sea's edge, metres (never a basin shut in from the ocean); 0 for no such rule.</summary>
		public float CoastMetres;
		/// <summary>
		/// The share of open sea a harbour's square about it needs (<see cref="PointOfInterestOpenSea.HarbourShare"/>): on the
		/// open coast, not up an inlet's narrows; 0 for no such rule.
		/// </summary>
		public float OpenWaterShare;
		/// <summary>Within this of a river, a lake or the sea, metres; 0 for no such rule.</summary>
		public float NearWaterMetres;

		/// <summary>
		/// Stands beside a way (a road, a cart track, a trail) the path planner laid, its footprint's edge within this of the way's
		/// verge, metres; 0 for no such rule (a toll gate, an ambush, a wrecked caravan). The ways are
		/// laid after the sites, so such a kind is sited after them (<see cref="PointOfInterestPlanner.PlaceBesideWays"/>), on the
		/// ways themselves, never on a guess at them.
		/// </summary>
		[Header("Ways")]
		public float OnWayMetres;
		/// <summary>
		/// Stands at a meeting of ways out in the country (a crossroads), its footprint's edge within this of the junction, metres;
		/// 0 for no such rule. Sited after the ways, as <see cref="OnWayMetres"/>.
		/// </summary>
		public float JunctionMetres;

		/// <summary>
		/// Stands within <see cref="NearDetectedMetres"/> of what a detector finds (a pass, a peak, a headland), whether or
		/// not that detected kind was marked there; <see cref="PointOfInterestDetector.None"/> for no such rule.
		/// </summary>
		[Header("Landform")]
		public PointOfInterestDetector NearDetector;
		public float NearDetectedMetres;

		/// <summary>
		/// Stands on a small island joined to the mainland by a causeway the low tide uncovers (a tidal island's abbey), the
		/// island's shore within this of the mainland's across shallow sea, metres; 0 for no such rule
		/// (<see cref="PointOfInterestPlanner"/>'s tidal islands; the causeway is the site's shaper's).
		/// </summary>
		[Header("Tidal island")]
		public float TidalIslandMetres;

		/// <summary>Whether the kind is sited against the planned ways (<see cref="OnWayMetres"/>, <see cref="JunctionMetres"/>), after them.</summary>
		public bool BesideWays => OnWayMetres > 0f || JunctionMetres > 0f;

		/// <summary>
		/// Weight of a biome the list does not name: 1 for a kind found anywhere, 0 for a biome-specific kind. Also the weight on
		/// ground with no biome.
		/// </summary>
		/// <remarks>
		/// The list is the kind's DEFAULT biomes: the biome art authoring writes the weight it gives each biome onto
		/// that biome's template (BiomeTemplate.SiteKinds), and the cut reads the template's. A template never authored with
		/// them still takes these, by its name, with a warning (BiomeTemplateArt.SiteKinds).
		/// </remarks>
		[Header("Biomes")]
		public float DefaultBiomeWeight = 1f;
		public List<PointOfInterestBiomeWeight> Biomes = new List<PointOfInterestBiomeWeight>();

		/// <summary>RaceTemplate.Category values a site's race is drawn from, in preference; empty for any.</summary>
		[Header("Race")]
		public List<string> RaceCategories = new List<string>();
		/// <summary>The races (naming keys, "hillgoblin") whose site this is by its very name: a goblin warren's goblins. Set, they come
		/// before <see cref="RaceCategories"/>.</summary>
		public List<string> RacePeoples = new List<string>();

		[Header("Detection")]
		public PointOfInterestDetector Detector;
		/// <summary>Smallest biome cluster (or plateau, island) a detected kind marks, m².</summary>
		public float MinAreaM2;

		/// <summary>The weight this rule gives a biome, by its asset name; a later entry for the same biome wins.</summary>
		public float BiomeWeight(string biomeName)
		{
			float weight = DefaultBiomeWeight;
			if (!string.IsNullOrEmpty(biomeName))
			{
				foreach (PointOfInterestBiomeWeight entry in Biomes)
				{
					if (string.Equals(entry.Biome, biomeName, StringComparison.OrdinalIgnoreCase))
					{
						weight = entry.Weight;
					}
				}
			}
			return weight;
		}

		/// <summary>The relief a footprint may span: the stated one, else what its slope allows over half its radius.</summary>
		public float ReliefFor(float radius)
			=> MaxReliefMetres > 0f ? MaxReliefMetres : Mathf.Max(3f, radius * 0.5f * Mathf.Tan(MaxSlopeDegrees * Mathf.Deg2Rad));

		public PointOfInterestKindRule Clone()
		{
			var copy = (PointOfInterestKindRule)MemberwiseClone();
			copy.Biomes = new List<PointOfInterestBiomeWeight>(Biomes);
			copy.RaceCategories = new List<string>(RaceCategories);
			copy.RacePeoples = new List<string>(RacePeoples);
			return copy;
		}

		// ── Fluent setup, for the defaults table ─────────────────────

		public PointOfInterestKindRule Footprint(float min, float max, float slope)
		{
			FootprintMin = min;
			FootprintMax = max;
			MaxSlopeDegrees = slope;
			return this;
		}

		/// <summary>Only in these biomes (weight 1 each, 0 elsewhere), replacing any weights set before.</summary>
		public PointOfInterestKindRule Only(params string[] biomes)
		{
			DefaultBiomeWeight = 0f;
			Biomes.Clear();
			foreach (string biome in biomes)
			{
				Biomes.Add(new PointOfInterestBiomeWeight(biome, 1f));
			}
			return this;
		}

		/// <summary>These biomes at <paramref name="weight"/>; the default weight unchanged.</summary>
		public PointOfInterestKindRule Weigh(float weight, params string[] biomes)
		{
			foreach (string biome in biomes)
			{
				Biomes.Add(new PointOfInterestBiomeWeight(biome, weight));
			}
			return this;
		}

		public PointOfInterestKindRule Races(params string[] categories)
		{
			RaceCategories.AddRange(categories);
			return this;
		}

		/// <summary>Only these races, by naming key, whatever the biome (<see cref="RacePeoples"/>).</summary>
		public PointOfInterestKindRule Peoples(params string[] namingKeys)
		{
			RacePeoples.AddRange(namingKeys);
			return this;
		}

		public PointOfInterestKindRule Altitude(float min, float max)
		{
			MinAltitude = min;
			MaxAltitude = max;
			return this;
		}

		public PointOfInterestKindRule Sea(float minDepth, float maxDepth)
		{
			Underwater = true;
			MinDepth = minDepth;
			MaxDepth = maxDepth;
			return this;
		}

		public PointOfInterestKindRule Hard(float hardness, bool face = false)
		{
			MinHardness = hardness;
			Face = face;
			return this;
		}

		public PointOfInterestKindRule NearSettlement(float metres)
		{
			NearSettlementMetres = metres;
			return this;
		}

		public PointOfInterestKindRule AwayFromSettlements(float metres)
		{
			AwayFromSettlementsMetres = metres;
			return this;
		}

		public PointOfInterestKindRule Coast(float metres)
		{
			CoastMetres = metres;
			return this;
		}

		/// <summary>On the open coast (<see cref="OpenWaterShare"/>): a harbour's, where ships come in from the sea.</summary>
		public PointOfInterestKindRule OpenWater(float share = PointOfInterestOpenSea.HarbourShare)
		{
			OpenWaterShare = share;
			return this;
		}

		public PointOfInterestKindRule NearWater(float metres)
		{
			NearWaterMetres = metres;
			return this;
		}

		/// <summary>Beside a planned way, its edge within <paramref name="metres"/> of the verge (<see cref="OnWayMetres"/>).</summary>
		public PointOfInterestKindRule OnWay(float metres = 6f)
		{
			OnWayMetres = Mathf.Max(0.5f, metres);
			return this;
		}

		/// <summary>At a meeting of planned ways, its edge within <paramref name="metres"/> of the junction (<see cref="JunctionMetres"/>).</summary>
		public PointOfInterestKindRule AtJunction(float metres = 12f)
		{
			JunctionMetres = Mathf.Max(0.5f, metres);
			return this;
		}

		/// <summary>Where a river crosses the way between two settlements, as a bridge is (<see cref="RiverCrossing"/>).</summary>
		public PointOfInterestKindRule AtCrossing()
		{
			RiverCrossing = true;
			return this;
		}

		/// <summary>Within <paramref name="metres"/> of what <paramref name="detector"/> finds (<see cref="NearDetector"/>).</summary>
		public PointOfInterestKindRule AtDetected(PointOfInterestDetector detector, float metres)
		{
			NearDetector = detector;
			NearDetectedMetres = Mathf.Max(1f, metres);
			return this;
		}

		/// <summary>
		/// Within <paramref name="metres"/> of a landform of the detected kind <paramref name="landform"/> (Pass, Peak, Headland, Island,
		/// Gorge, Mesa, Butte, Bay, Sinkhole): <see cref="AtDetected"/> by the detector that finds it.
		/// </summary>
		public PointOfInterestKindRule NearLandform(POIType landform, float metres) => AtDetected(DetectorOf(landform), metres);

		/// <summary>The detector that finds a landform kind; None for a kind no detector finds by its ground.</summary>
		public static PointOfInterestDetector DetectorOf(POIType landform)
		{
			switch (landform)
			{
				case POIType.Peak: return PointOfInterestDetector.Peaks;
				case POIType.Pass: return PointOfInterestDetector.Passes;
				case POIType.Headland: return PointOfInterestDetector.Headlands;
				case POIType.Bay: return PointOfInterestDetector.Bays;
				case POIType.Island: return PointOfInterestDetector.Islands;
				case POIType.Gorge: return PointOfInterestDetector.Gorges;
				case POIType.Mesa: return PointOfInterestDetector.Mesas;
				case POIType.Butte: return PointOfInterestDetector.Buttes;
				case POIType.Sinkhole: return PointOfInterestDetector.Sinkholes;
				case POIType.Waterfall: return PointOfInterestDetector.Falls;
				case POIType.Spring: return PointOfInterestDetector.Springs;
				case POIType.RiverMouth: return PointOfInterestDetector.RiverMouths;
				default: return PointOfInterestDetector.None;
			}
		}

		/// <summary>On a small island a causeway joins to the mainland at low tide, within <paramref name="shoreMetres"/> of it (<see cref="TidalIslandMetres"/>).</summary>
		public PointOfInterestKindRule OnTidalIsland(float shoreMetres = 150f)
		{
			TidalIslandMetres = Mathf.Max(16f, shoreMetres);
			return this;
		}

		public PointOfInterestKindRule OnRiverBank()
		{
			RiverBank = true;
			return this;
		}

		public PointOfInterestKindRule OnExposedGround()
		{
			Exposed = true;
			return this;
		}

		/// <summary>May stand in a river's current (<see cref="InStream"/>).</summary>
		public PointOfInterestKindRule InChannel(float minDepth = 1.5f, float minSpeed = 0.8f, float bankMetres = 10f)
		{
			InStream = true;
			ChannelMinDepth = minDepth;
			ChannelMinSpeed = minSpeed;
			ChannelBankMetres = bankMetres;
			return this;
		}

		/// <summary>May stand astride a river's bank (<see cref="BankStraddle"/>).</summary>
		public PointOfInterestKindRule StraddlesBank()
		{
			BankStraddle = true;
			return this;
		}

		/// <summary>May stand on piles over a lake's shallows (<see cref="Shallows"/>).</summary>
		public PointOfInterestKindRule OverShallows(float minDepth = 0.5f, float maxDepth = 3f, float shoreMetres = 300f)
		{
			Shallows = true;
			ShallowsMinDepth = minDepth;
			ShallowsMaxDepth = maxDepth;
			ShallowsShoreMetres = shoreMetres;
			return this;
		}

		/// <summary>An underwater kind that may also lie under a lake, by the lake's own depth (<see cref="InLakes"/>).</summary>
		public PointOfInterestKindRule UnderLakes()
		{
			InLakes = true;
			return this;
		}

		/// <summary>Afloat on the open sea (<see cref="Afloat"/>): over <paramref name="minDepth"/> m of water or more, <paramref name="offshoreMetres"/> from any shore.</summary>
		public PointOfInterestKindRule Adrift(float minDepth, float offshoreMetres)
		{
			Sea(minDepth, Unbounded);
			Afloat = true;
			OffshoreMetres = offshoreMetres;
			return this;
		}

		public PointOfInterestKindRule Area(float m2)
		{
			MinAreaM2 = m2;
			return this;
		}
	}
}
#endif
