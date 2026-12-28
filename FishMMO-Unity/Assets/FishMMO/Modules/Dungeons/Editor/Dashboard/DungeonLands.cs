#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The dungeon that belongs behind an entrance, by the land the entrance stands in.</summary>
	public sealed class DungeonLandChoice
	{
		/// <summary>The biome, by its asset's name.</summary>
		public string Biome;
		public SuitePreset Preset;
		/// <summary>The dungeon's number, and the entrance's; 0 while nothing says.</summary>
		public ulong Seed;
		/// <summary>Why this land, in a line.</summary>
		public string Why;
	}

	/// <summary>Which land a dungeon belongs to: the one its entrance stands in, unless somebody chose another.</summary>
	public static class DungeonLands
	{
		/// <summary>Why a dungeon is of a land, in plain words.</summary>
		/// <param name="biome">The biome at the entrance, by its asset's name.</param>
		/// <param name="atEntrance">Whether an entrance stands there, or it is only a point of the globe.</param>
		public static string Why(string biome, bool atEntrance)
		{
			string name = DungeonKitBook.Spaced(biome);
			return atEntrance ? $"{name}, because the entrance stands in the {name}." : $"{name}, because that is the land there.";
		}

		private static bool Has(string biome) => !string.IsNullOrEmpty(biome) && BiomeSuites.Find(biome) != null;

		/// <summary>The lands a dungeon's kits come from, the one there is most of first; none for kits of somebody's own.</summary>
		public static List<string> Of(DungeonSettings settings)
		{
			var lands = new List<string>();
			var shares = new Dictionary<string, float>(StringComparer.Ordinal);
			DungeonMix mix = settings.Mix;
			for (int i = 0; i < (mix?.Kits?.Count ?? 0); i++)
			{
				string land = mix.Kits[i] != null && mix.Kits[i].Share > 0f ? DungeonKitBook.BiomeOf(mix.NameOf(i)) : null;
				if (land == null)
				{
					continue;
				}
				if (!shares.ContainsKey(land))
				{
					lands.Add(land);
					shares.Add(land, 0f);
				}
				shares[land] += mix.Kits[i].Share;
			}
			lands.Sort((a, b) => shares[a] != shares[b] ? shares[b].CompareTo(shares[a]) : string.CompareOrdinal(a, b));
			return lands;
		}

		/// <summary>Says that a dungeon is of another land than its entrance; null when it is of the same, or nothing says.</summary>
		public static string Other(DungeonSettings settings, string biome)
		{
			List<string> lands = Of(settings);
			return !Has(biome) || lands.Count == 0 || lands.Contains(biome) ? null
				: $"It is built for the {DungeonKitBook.Spaced(lands[0])}, and its entrance stands in the {DungeonKitBook.Spaced(biome)}. You can leave it so.";
		}
	}
}
#endif
