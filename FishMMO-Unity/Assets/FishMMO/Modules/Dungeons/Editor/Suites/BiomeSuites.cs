#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The dungeons of every biome: their kits, which the kit builder makes, and their ready-made layouts. All of it is data
	/// over shapes the kits share. A biome added to the project needs a suite here; the tests name the ones without.
	/// </summary>
	/// <remarks>
	/// What a line may say: looks are written as <see cref="SuiteLooks"/> reads them, layouts as <see cref="SuitePlans"/>
	/// does, mixes and inhabitants as <see cref="BiomeSuite.Preset"/> does. A kit's id is its biome and its key, so its name
	/// can be changed at will.
	/// </remarks>
	public static partial class BiomeSuites
	{
		private static List<BiomeSuite> all;

		/// <summary>Every suite, by its biome's name.</summary>
		public static IReadOnlyList<BiomeSuite> All
		{
			get
			{
				if (all == null)
				{
					var made = new List<BiomeSuite>();
					Mild(made);
					Cold(made);
					Hot(made);
					Wet(made);
					Sea(made);
					Strange(made);
					Vast(made);
					made.Sort((a, b) => string.CompareOrdinal(a.Biome, b.Biome));
					all = made;
				}
				return all;
			}
		}

		/// <summary>Every kit of every suite, for the kit builder.</summary>
		public static List<KitRecipe> Recipes()
		{
			var recipes = new List<KitRecipe>();
			foreach (BiomeSuite suite in All)
			{
				recipes.AddRange(suite.Recipes);
			}
			return recipes;
		}

		/// <summary>The suite of the biome with that asset name, or null.</summary>
		public static BiomeSuite Find(string biome)
		{
			foreach (BiomeSuite suite in All)
			{
				if (string.Equals(suite.Biome, biome, StringComparison.Ordinal))
				{
					return suite;
				}
			}
			return null;
		}

		private static BiomeSuite Add(List<BiomeSuite> to, string biome, string about, string races)
		{
			var suite = new BiomeSuite(biome, about, races);
			to.Add(suite);
			return suite;
		}
	}
}
#endif
