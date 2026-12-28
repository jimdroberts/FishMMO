#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The kits and the biomes' suites as people read them: names instead of addresses, colours, and a search.</summary>
	public static class DungeonKitBook
	{
		private static readonly string Prefix = KitRecipe.AddressOf(string.Empty);
		private static Dictionary<string, KitRecipe> recipes;
		/// <summary>The addresses of the kits that belong to one land.</summary>
		private static HashSet<string> landed;
		private static Dictionary<string, string> search;

		/// <summary>The recipe of a kit by its address, or null for a kit somebody made by hand.</summary>
		public static KitRecipe Recipe(string address)
		{
			if (recipes == null)
			{
				recipes = new Dictionary<string, KitRecipe>(StringComparer.Ordinal);
				landed = new HashSet<string>(StringComparer.Ordinal);
				foreach (KitRecipe recipe in KitRecipes.All)
				{
					recipes[recipe.Address] = recipe;
				}
				foreach (KitRecipe recipe in BiomeSuites.Recipes())
				{
					landed.Add(recipe.Address);
				}
			}
			return address != null && recipes.TryGetValue(address, out KitRecipe found) ? found : null;
		}

		/// <summary>A kit's id out of its address: the name of its asset.</summary>
		public static string IdOf(string address)
			=> address != null && address.StartsWith(Prefix, StringComparison.Ordinal) ? address.Substring(Prefix.Length) : address ?? string.Empty;

		/// <summary>What people call a kit.</summary>
		public static string Name(string address)
		{
			string name = Recipe(address)?.Title ?? IdOf(address);
			return name.Length > 0 ? name : "No kit yet";
		}

		/// <summary>Whether it is one of the kits the others take their shapes from.</summary>
		public static bool IsBase(string address) => Recipe(address) == null && IdOf(address).StartsWith("Base ", StringComparison.Ordinal);

		/// <summary>Whom a kit is for, in a line: "Snowy Taiga, cave", "Any land, built", "Your own".</summary>
		public static string LandWords(string address)
		{
			KitRecipe recipe = Recipe(address);
			string land = BiomeOf(address);
			return recipe != null ? $"{(land != null ? Spaced(land) : "Any land")}, {FormWords(recipe.Form).ToLowerInvariant()}" : IsBase(address) ? "The shapes the others share" : "Your own";
		}

		/// <summary>The biome a kit was made for, or null for one that goes with any, or that somebody made by hand.</summary>
		public static string BiomeOf(string address)
		{
			KitRecipe recipe = Recipe(address);
			return recipe != null && landed.Contains(recipe.Address) && recipe.Lands.Count > 0 ? recipe.Lands[0] : null;
		}

		/// <summary>"SnowyTaiga" as "Snowy Taiga".</summary>
		public static string Spaced(string name) => Regex.Replace(name ?? string.Empty, "(?<=[a-z0-9])(?=[A-Z])", " ");

		/// <summary>A note of the generator with the kits' names in place of their addresses.</summary>
		public static string Plain(string note)
		{
			int at = note.IndexOf(Prefix, StringComparison.Ordinal);
			if (at < 0)
			{
				return note;
			}
			// The longest first: one id may begin with another.
			string best = null;
			Recipe(null);
			foreach (string address in recipes.Keys)
			{
				if (string.CompareOrdinal(note, at, address, 0, address.Length) == 0 && (best == null || address.Length > best.Length))
				{
					best = address;
				}
			}
			return best != null
				? Plain(note.Substring(0, at) + "\"" + Name(best) + "\"" + note.Substring(at + best.Length))
				: note.Substring(0, at) + Plain(note.Substring(at + Prefix.Length));
		}

		public static List<string> Plain(IEnumerable<string> notes)
		{
			var plain = new List<string>();
			foreach (string note in notes)
			{
				plain.Add(Plain(note));
			}
			return plain;
		}

		public static string FormWords(SpaceForm form)
			=> form == SpaceForm.Built ? "Built" : form == SpaceForm.Cave ? "Cave" : "Open air";

		// ── The biomes ────────────────────────────────────────────────

		/// <summary>
		/// The biomes every word of a search is found for: in the name, in what is said of it, or in the names of its kits, its
		/// dungeons and who lives there. Those found by name come first.
		/// </summary>
		public static List<BiomeSuite> Find(string text)
		{
			string[] words = (text ?? string.Empty).ToLowerInvariant().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
			var named = new List<BiomeSuite>();
			var others = new List<BiomeSuite>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				string all = SearchText(suite), name = Spaced(suite.Biome).ToLowerInvariant() + " " + suite.Biome.ToLowerInvariant();
				if (Array.TrueForAll(words, word => name.Contains(word)))
				{
					named.Add(suite);
				}
				else if (Array.TrueForAll(words, word => all.Contains(word)))
				{
					others.Add(suite);
				}
			}
			named.AddRange(others);
			return named;
		}

		private static string SearchText(BiomeSuite suite)
		{
			search ??= new Dictionary<string, string>(StringComparer.Ordinal);
			if (search.TryGetValue(suite.Biome, out string text))
			{
				return text;
			}
			var words = new List<string> { suite.Biome, Spaced(suite.Biome), suite.About };
			foreach (KitRecipe recipe in suite.Recipes)
			{
				words.Add(recipe.Title);
				words.AddRange(recipe.Races);
			}
			foreach (SuitePreset preset in suite.Presets)
			{
				words.Add(preset.Name);
				words.Add(preset.Boss);
				words.AddRange(preset.Races);
			}
			return search[suite.Biome] = string.Join(" ", words).ToLowerInvariant();
		}

		/// <summary>"Large: 14 rooms to the boss, 5 floors down, 3 locked doors".</summary>
		public static string Shape(DungeonSettings s, DungeonSize size)
		{
			string way = s.Floors < 2 ? "one floor" : $"{s.Floors} floors " + (s.Direction == DungeonDirection.Down ? "down" : s.Direction == DungeonDirection.Up ? "up" : "up and down");
			string locks = s.LockedDoors == 0 ? string.Empty : $", {s.LockedDoors} locked {DungeonFacts.Plural(s.LockedDoors, "door")}";
			return $"{SizeWords(size)}: {s.MainRooms} rooms to the boss, {way}{locks}";
		}

		/// <summary>". Hill Giant, boss: Elder Giant. Built 1.8 times the usual size.", for one line about a ready-made dungeon.</summary>
		public static string Living(SuitePreset preset)
		{
			string words = preset.Races.Count > 0 ? ". " + string.Join(", ", preset.Races.ConvertAll(Titled)) : string.Empty;
			if (!string.IsNullOrEmpty(preset.Boss))
			{
				words += (words.Length > 0 ? ", boss: " : ". The boss: ") + Titled(preset.Boss);
			}
			float scale = DungeonScale.Of(preset.Settings);
			return words + (scale > 1f ? $". Built {scale.ToString("0.##", CultureInfo.InvariantCulture)} times the usual size." : ".");
		}

		private static string Titled(string race) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(race ?? string.Empty);

		public static string SizeWords(DungeonSize size) => size == DungeonSize.Small ? "Small" : size == DungeonSize.Large ? "Large" : "Medium";

		// ── Colours ───────────────────────────────────────────────────

		/// <summary>
		/// About what colour a surface of a kit is: its look's own (asked of <paramref name="lookColour"/>, else read from the
		/// look's name) under the recipe's tint.
		/// </summary>
		public static Color Colour(KitRecipe recipe, DungeonSurface surface, Func<string, Color?> lookColour = null)
		{
			foreach (KitSurface worn in recipe.Surfaces)
			{
				if (worn.Surface == surface)
				{
					Color colour = lookColour?.Invoke(worn.Look) ?? Guess(worn.Look);
					return new Color(colour.r * worn.Tint.r, colour.g * worn.Tint.g, colour.b * worn.Tint.b, 1f);
				}
			}
			return Guess(string.Empty);
		}

		private static readonly (string word, Color32 colour)[] Guesses =
		{
			("Ice", new Color32(168, 200, 222, 255)), ("Glacier", new Color32(176, 204, 224, 255)), ("Snow", new Color32(226, 232, 240, 255)), ("Basalt", new Color32(66, 66, 72, 255)),
			("Lava", new Color32(74, 54, 50, 255)), ("Ash", new Color32(92, 90, 90, 255)), ("Obsidian", new Color32(44, 42, 52, 255)), ("Sand", new Color32(206, 178, 132, 255)),
			("Erg", new Color32(214, 178, 122, 255)), ("Limestone", new Color32(196, 188, 170, 255)), ("Marble", new Color32(222, 218, 210, 255)), ("Salt", new Color32(228, 224, 216, 255)),
			("Slate", new Color32(92, 98, 108, 255)), ("Granite", new Color32(140, 136, 134, 255)), ("Moss", new Color32(96, 112, 70, 255)), ("Grass", new Color32(98, 122, 62, 255)),
			("Mud", new Color32(98, 80, 60, 255)), ("Clay", new Color32(156, 104, 76, 255)), ("Dirt", new Color32(112, 90, 68, 255)), ("Soil", new Color32(104, 84, 64, 255)),
			("Coral", new Color32(208, 142, 128, 255)), ("Crystal", new Color32(158, 124, 206, 255)), ("Timber", new Color32(124, 94, 64, 255)), ("Wood", new Color32(124, 94, 64, 255)),
			("Metal", new Color32(120, 124, 130, 255)), ("Rust", new Color32(142, 88, 58, 255)), ("Regolith", new Color32(134, 130, 126, 255)), ("Forest", new Color32(86, 78, 54, 255)),
		};

		/// <summary>A colour for a look nothing else is known of: the one written in its name, or the usual one of what it names.</summary>
		public static Color Guess(string look)
		{
			look ??= string.Empty;
			Match written = Regex.Match(look, "_([0-9A-F]{6})FF");
			if (written.Success)
			{
				int value = int.Parse(written.Groups[1].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
				return new Color((value >> 16 & 255) / 255f, (value >> 8 & 255) / 255f, (value & 255) / 255f, 1f);
			}
			string name = look.Substring(look.LastIndexOf('/') + 1);
			foreach ((string word, Color32 colour) in Guesses)
			{
				if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return colour;
				}
			}
			return new Color32(136, 130, 122, 255);
		}
	}
}
#endif
