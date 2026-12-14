using System;
using System.Globalization;
using FishMMO.Logging;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.NameGeneration;

namespace FishMMO.Shared
{
	/// <summary>
	/// The words settlements are shown with: the name an occupier gives a town, and the lines the map and the service
	/// refusal use.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A new name is drawn the way the scene cut drew the original (<c>PointOfInterestNaming</c>): a point-of-interest
	/// request for the site's kind in its recorded biome and climate variant, in the holder's race, so an occupied town reads
	/// like a town that race built. Where the site's biome is unknown or carries no naming, a city request in the holder's
	/// race stands in (one of the race's home biomes).
	/// </para>
	/// <para>
	/// Deterministic: seeded from the site's id and the revision that renames it, with nothing of the time or the machine,
	/// so the same occupation names the same everywhere. Only the server draws a name; it is stored and sent with the
	/// override, so a client never needs the generator for it.
	/// </para>
	/// </remarks>
	public static class SettlementNaming
	{
		/// <summary>What a sacked settlement's map label carries after its name.</summary>
		public const string RuinedSuffix = " (ruined)";

		/// <summary>The region key new names are drawn under; the site's id is the object key, the revision the index.</summary>
		public const string RegionSeed = "settlement";

		/// <summary>How many draws are tried for a name that is not the town's old one.</summary>
		private const int Attempts = 8;

		/// <summary>
		/// The name <paramref name="holder"/> gives <paramref name="site"/> when it takes it at <paramref name="revision"/>.
		/// Never the site's original name. Null when there is no holder, the naming templates are not loaded, or no draw
		/// gave a name: the caller then keeps the name it has.
		/// </summary>
		public static string NameFor(SettlementSite site, RaceTemplate holder, int revision)
		{
			if (site == null || holder == null || !NameGenerator.IsReady)
			{
				return null;
			}
			for (int attempt = 0; attempt < Attempts; attempt++)
			{
				string name = Draw(site, holder, revision, attempt)?.Trim();
				if (!string.IsNullOrEmpty(name) && !string.Equals(name, site.OriginalName, StringComparison.OrdinalIgnoreCase))
				{
					return name;
				}
			}
			return null;
		}

		/// <summary>An occupied settlement's description line: "Held by the Orcs". Null without a holder.</summary>
		public static string HeldByLine(RaceTemplate holder)
		{
			string plural = holder != null ? RaceNaming.PluralOf(holder) : null;
			return string.IsNullOrEmpty(plural) ? null : "Held by the " + plural;
		}

		/// <summary>The map label for a settlement's name in a condition: "&lt;Name&gt; (ruined)" when sacked, else the name.</summary>
		public static string MapLabel(string name, SettlementCondition condition)
			=> condition == SettlementCondition.Sacked && !string.IsNullOrEmpty(name) ? name + RuinedSuffix : name;

		/// <summary>What a refusing town's people say: "&lt;Town&gt;'s Orcs will not deal with you."</summary>
		public static string RefusalLine(string townName, RaceTemplate holder)
		{
			string plural = holder != null ? RaceNaming.PluralOf(holder) : null;
			string people = string.IsNullOrEmpty(plural) ? "people" : plural;
			return string.IsNullOrEmpty(townName) ? $"The {people} here will not deal with you." : $"{townName}'s {people} will not deal with you.";
		}

		/// <summary>One draw; null when the generator refused the request.</summary>
		private static string Draw(SettlementSite site, RaceTemplate holder, int revision, int attempt)
		{
			string objectSeed = attempt == 0
				? site.SiteId.ToString(CultureInfo.InvariantCulture)
				: site.SiteId.ToString(CultureInfo.InvariantCulture) + "/" + attempt.ToString(CultureInfo.InvariantCulture);
			try
			{
				var generator = new NameGenerator(Seed(site.SiteId, revision, attempt));
				BiomeTemplate biome = NameableBiome(site.BiomeID);
				if (biome != null)
				{
					return generator.Generate(new POIRequest
					{
						BiomeID = site.BiomeID,
						Variant = VariantOf(biome, site.VariantIndex),
						POIType = site.Kind,
						Race = holder.NamingKey,
						RegionSeed = RegionSeed,
						ObjectSeed = objectSeed,
						Index = revision,
					})?.Name;
				}
				return generator.Generate(new CityRequest
				{
					Race = holder.NamingKey,
					CityType = CityTypeFor(site.Kind),
					UseRaceHomeBiome = true,
					RegionSeed = RegionSeed,
					ObjectSeed = objectSeed,
					Index = revision,
				})?.Name;
			}
			catch (Exception e)
			{
				Log.Warning("SettlementNaming", $"No name for {site} held by {holder.Name}: {e.Message}");
				return null;
			}
		}

		/// <summary>The generator's own seed; unused while a region seed is given, kept fixed so nothing falls back to the clock.</summary>
		private static int Seed(int siteId, int revision, int attempt)
		{
			unchecked
			{
				int hash = (int)2166136261;
				hash = (hash ^ siteId) * 16777619;
				hash = (hash ^ revision) * 16777619;
				hash = (hash ^ attempt) * 16777619;
				return hash & 0x7FFFFFFF;
			}
		}

		private static BiomeTemplate NameableBiome(int biomeID)
		{
			if (biomeID == 0 || !BiomeRegistry.TryGetByID(biomeID, out BiomeTemplate biome))
			{
				return null;
			}
			return biome != null && biome.Naming != null && biome.Naming.IsUsable ? biome : null;
		}

		/// <summary>The biome's own climate variant an index names (index + 1), or null; as the cut reads it.</summary>
		private static BiomeClimateVariant VariantOf(BiomeTemplate biome, byte index)
		{
			if (biome == null || index == 0 || biome.ClimateVariants == null || index > biome.ClimateVariants.Count)
			{
				return null;
			}
			return biome.ClimateVariants[index - 1];
		}

		/// <summary>The city type a settlement kind is named as, when it is named without a biome.</summary>
		internal static CityType CityTypeFor(POIType kind)
		{
			switch (kind)
			{
				case POIType.Capital:
				case POIType.City:
					return CityType.Capital;
				case POIType.Port:
					return CityType.Port;
				case POIType.Monastery:
					return CityType.Sacred;
				case POIType.MountainKingsHall:
					return CityType.Fortress;
				default:
					return CityType.Village;
			}
		}
	}
}
