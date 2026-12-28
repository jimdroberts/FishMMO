#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What a dungeon is built of and what it was for: the structure kit's material for each surface, the rooms' furniture,
	/// the colour of its fires and who lives there when the design does not say.
	/// </summary>
	public sealed class DungeonTheme
	{
		/// <summary>A surface's material: a look of the structure kit, tinted.</summary>
		public readonly struct Look
		{
			/// <summary>A generated material's name without its "Structure_".</summary>
			public readonly string Material;
			public readonly Color Tint;

			public Look(string material, float red = 1f, float green = 1f, float blue = 1f)
			{
				Material = material;
				Tint = new Color(red, green, blue, 1f);
			}
		}

		public string Name;
		/// <summary>One line for the page.</summary>
		public string About;
		public readonly Dictionary<DungeonSurface, Look> Surfaces = new Dictionary<DungeonSurface, Look>();
		/// <summary>Names from <see cref="DungeonDressing.RoomNames"/>; one named twice is likelier.</summary>
		public string[] Uses;
		/// <summary>The fires' light, over what a fire gives by itself.</summary>
		public Color Fire = Color.white;
		/// <summary>The finish its furniture and lamps wear: the kit's own word for it.</summary>
		public WorldDesign.StructureFinish Finish;
		/// <summary>Races (naming keys) that live here, the first that has bodies made for it.</summary>
		public string[] Races;
		/// <summary>Words of a biome's name that ask for this theme.</summary>
		public string[] Lands;

		public Look Of(DungeonSurface surface) => Surfaces.TryGetValue(surface, out Look look) ? look : new Look("Stone");
	}

	/// <summary>The themes a dungeon can be built in.</summary>
	public static class DungeonThemes
	{
		private static List<DungeonTheme> themes;

		/// <summary>Every theme, in the page's order.</summary>
		public static IReadOnlyList<DungeonTheme> Themes => themes ??= Make();

		/// <summary>Every theme's name.</summary>
		public static List<string> All
		{
			get
			{
				var names = new List<string>();
				foreach (DungeonTheme theme in Themes)
				{
					names.Add(theme.Name);
				}
				return names;
			}
		}

		/// <summary>The theme of that name, or null.</summary>
		public static DungeonTheme Find(string name)
		{
			foreach (DungeonTheme theme in Themes)
			{
				if (string.Equals(theme.Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return theme;
				}
			}
			return null;
		}

		/// <summary>The theme a design is built in: its own, else the one that suits the land at its entrance, else one drawn from its seed.</summary>
		public static DungeonTheme Of(DungeonDesign design)
		{
			DungeonTheme named = Find(design.Theme);
			return named ?? For(DungeonPlaces.Of(design)?.BiomeName, design.Seed);
		}

		/// <summary>The theme for a biome's name; where none asks for it, one of the plain ones by <paramref name="seed"/>.</summary>
		public static DungeonTheme For(string biome, long seed)
		{
			if (!string.IsNullOrEmpty(biome))
			{
				foreach (DungeonTheme theme in Themes)
				{
					foreach (string land in theme.Lands)
					{
						if (biome.IndexOf(land, StringComparison.OrdinalIgnoreCase) >= 0)
						{
							return theme;
						}
					}
				}
			}
			return Themes[(int)((ulong)seed % 3UL)];
		}

		private static List<DungeonTheme> Make()
		{
			var list = new List<DungeonTheme>();

			Add("Crypt", "Grey burial halls: coffins, bones and candle racks.",
				new[] { "Tomb", "Tomb", "Ossuary", "Chapel" }, new[] { "skeleton", "ghoul" }, new[] { "moor", "heath", "steppe", "grave" },
				floor: new DungeonTheme.Look("Slate", 0.95f, 0.95f, 1f), wall: new DungeonTheme.Look("Stone", 0.86f, 0.86f, 0.9f), trim: new DungeonTheme.Look("Stone_B0AA9EFF"),
				ceiling: new DungeonTheme.Look("Stone", 0.6f, 0.6f, 0.64f), rubble: new DungeonTheme.Look("Fieldstone", 0.85f, 0.85f, 0.88f));

			Add("Fallen Keep", "A castle's cellars: barracks, armouries and stores.",
				new[] { "Barracks", "Armoury", "Store", "Library" }, new[] { "orc", "hobgoblin" }, new[] { "grass", "plain", "meadow", "prairie", "savanna", "hill" },
				floor: new DungeonTheme.Look("Stone", 0.8f, 0.77f, 0.72f), wall: new DungeonTheme.Look("Fieldstone"), trim: new DungeonTheme.Look("Stone_C8BEA6FF"),
				ceiling: new DungeonTheme.Look("Fieldstone", 0.62f, 0.6f, 0.58f), rubble: new DungeonTheme.Look("Fieldstone"));

			Add("Mountain Hold", "Great square halls cut by masons: forges, treasuries and barracks.",
				new[] { "Forge", "Armoury", "Barracks", "Mine" }, new[] { "duergar", "orc" }, new[] { "alpine", "mountain", "highland", "rock", "barren", "crag", "scree", "crater", "regolith", "impact", "rille", "karst" },
				floor: new DungeonTheme.Look("Slate", 0.9f, 0.86f, 0.8f), wall: new DungeonTheme.Look("Monolith", 0.86f, 0.83f, 0.78f), trim: new DungeonTheme.Look("Sandstone", 0.9f, 0.82f, 0.7f),
				ceiling: new DungeonTheme.Look("Monolith", 0.6f, 0.58f, 0.55f), rubble: new DungeonTheme.Look("Stone", 0.8f, 0.78f, 0.74f));

			Add("Sunken Temple", "Pale sandstone colonnades: chapels, libraries and altars.",
				new[] { "Chapel", "Library", "Study", "Tomb" }, new[] { "mummy", "serpentfolk", "skeleton" }, new[] { "desert", "dune", "sand", "mesa", "badland", "canyon", "oasis", "dust", "salt", "arid", "erg" },
				floor: new DungeonTheme.Look("Sandstone", 0.86f, 0.82f, 0.76f), wall: new DungeonTheme.Look("Sandstone"), trim: new DungeonTheme.Look("Marble", 0.95f, 0.9f, 0.8f),
				ceiling: new DungeonTheme.Look("Sandstone", 0.66f, 0.62f, 0.56f), rubble: new DungeonTheme.Look("Sandstone", 0.85f, 0.8f, 0.72f));

			Add("Overgrown Ruin", "Mossy halls the forest is taking back.",
				new[] { "Den", "Store", "Chapel", "Library" }, new[] { "goblin", "orc" }, new[] { "forest", "jungle", "wood", "rain", "grove", "taiga", "boreal" },
				floor: new DungeonTheme.Look("Stone_Mossy", 0.85f, 0.88f, 0.82f), wall: new DungeonTheme.Look("Stone_Mossy"), trim: new DungeonTheme.Look("Fieldstone_Mossy"),
				ceiling: new DungeonTheme.Look("Stone_Mossy", 0.62f, 0.66f, 0.6f), rubble: new DungeonTheme.Look("Fieldstone_Mossy"), finish: WorldDesign.StructureFinish.Mossy);

			Add("Drowned Halls", "Dark, slick stone under a film of weed.",
				new[] { "Den", "Tomb", "Store", "Chapel" }, new[] { "drownedone", "drowned one", "skeleton" }, new[] { "swamp", "marsh", "bog", "mangrove", "fen", "wetland", "coast", "beach", "ocean", "sea", "reef", "kelp" },
				floor: new DungeonTheme.Look("Stone_Algae", 0.85f, 0.9f, 0.88f), wall: new DungeonTheme.Look("Stone_Algae"), trim: new DungeonTheme.Look("Fieldstone_Algae"),
				ceiling: new DungeonTheme.Look("Stone_Algae", 0.6f, 0.66f, 0.66f), rubble: new DungeonTheme.Look("Fieldstone_Algae"), finish: WorldDesign.StructureFinish.Algae, fire: new Color(0.92f, 1f, 0.86f));

			Add("Frozen Vault", "Rooms walled in blue ice, with frost on the fires.",
				new[] { "Tomb", "Ossuary", "Store", "Den" }, new[] { "frozendead", "frozen dead", "skeleton" }, new[] { "ice", "snow", "tundra", "glacier", "frost", "polar", "arctic", "frozen" },
				floor: new DungeonTheme.Look("Slate", 0.86f, 0.94f, 1f), wall: new DungeonTheme.Look("IceBlock", 0.86f, 0.93f, 1f), trim: new DungeonTheme.Look("Marble", 0.86f, 0.94f, 1f),
				ceiling: new DungeonTheme.Look("IceBlock", 0.62f, 0.7f, 0.8f), rubble: new DungeonTheme.Look("IceBlock", 0.9f, 0.95f, 1f), fire: new Color(0.95f, 1.05f, 1.35f));

			Add("Ember Forge", "Burnt stone and iron over old fires.",
				new[] { "Forge", "Forge", "Armoury", "Mine" }, new[] { "cinderling", "duergar", "orc" }, new[] { "volcan", "lava", "ash", "basalt", "ember", "magma", "scorched" },
				floor: new DungeonTheme.Look("Stone_Charred"), wall: new DungeonTheme.Look("Stone_Charred", 1.05f, 0.95f, 0.9f), trim: new DungeonTheme.Look("Iron", 0.7f, 0.62f, 0.56f),
				ceiling: new DungeonTheme.Look("Stone_Charred", 0.7f, 0.64f, 0.6f), rubble: new DungeonTheme.Look("Fieldstone_Charred"), finish: WorldDesign.StructureFinish.Charred, fire: new Color(1.15f, 0.85f, 0.7f));

			Add("Old Mine", "Earth walls held up by timbers: ore, tools and carts.",
				new[] { "Mine", "Mine", "Store", "Den" }, new[] { "kobold", "goblin", "orc" }, new[] { "cave", "cavern", "tunnel", "quarry", "underground", "deep" },
				floor: new DungeonTheme.Look("Earth", 0.75f, 0.7f, 0.66f), wall: new DungeonTheme.Look("Earth", 0.85f, 0.78f, 0.72f), trim: new DungeonTheme.Look("Timber", 0.85f, 0.75f, 0.64f),
				ceiling: new DungeonTheme.Look("Earth", 0.55f, 0.5f, 0.46f), rubble: new DungeonTheme.Look("Fieldstone", 0.8f, 0.74f, 0.68f), steps: new DungeonTheme.Look("Fieldstone", 0.8f, 0.76f, 0.7f));

			Add("Bone Cathedral", "White vaults raised from bones.",
				new[] { "Ossuary", "Ossuary", "Chapel", "Tomb" }, new[] { "skeleton", "bonecaller" }, new[] { "bone", "dead", "blight", "corrupt", "wither", "waste" },
				floor: new DungeonTheme.Look("Stone", 0.62f, 0.6f, 0.6f), wall: new DungeonTheme.Look("Stone", 0.72f, 0.7f, 0.68f), trim: new DungeonTheme.Look("BoneWork"),
				ceiling: new DungeonTheme.Look("Stone", 0.5f, 0.48f, 0.48f), rubble: new DungeonTheme.Look("BoneWork", 0.9f, 0.88f, 0.84f), fire: new Color(0.9f, 1.1f, 0.85f));

			return list;

			void Add(string name, string about, string[] uses, string[] races, string[] lands, DungeonTheme.Look floor, DungeonTheme.Look wall, DungeonTheme.Look trim,
				DungeonTheme.Look ceiling, DungeonTheme.Look rubble, DungeonTheme.Look? steps = null, WorldDesign.StructureFinish finish = WorldDesign.StructureFinish.None, Color? fire = null)
			{
				var theme = new DungeonTheme { Name = name, About = about, Uses = uses, Races = races, Lands = lands, Finish = finish, Fire = fire ?? Color.white };
				theme.Surfaces[DungeonSurface.Floor] = floor;
				theme.Surfaces[DungeonSurface.Steps] = steps ?? floor;
				theme.Surfaces[DungeonSurface.Wall] = wall;
				theme.Surfaces[DungeonSurface.Trim] = trim;
				theme.Surfaces[DungeonSurface.Ceiling] = ceiling;
				theme.Surfaces[DungeonSurface.Rubble] = rubble;
				theme.Surfaces[DungeonSurface.Rock] = rubble;
				theme.Surfaces[DungeonSurface.Wood] = new DungeonTheme.Look("Timber", 0.6f, 0.52f, 0.45f);
				theme.Surfaces[DungeonSurface.Iron] = new DungeonTheme.Look("Iron", 0.5f, 0.5f, 0.52f);
				theme.Surfaces[DungeonSurface.Sign] = new DungeonTheme.Look("Runelight");
				list.Add(theme);
			}
		}

		/// <summary>The colours a lock and its seal share, and what they are called.</summary>
		public static readonly (string Name, Color Colour)[] Seals =
		{
			("Crimson", new Color(1f, 0.12f, 0.08f)),
			("Azure", new Color(0.12f, 0.45f, 1f)),
			("Emerald", new Color(0.1f, 0.95f, 0.3f)),
			("Golden", new Color(1f, 0.72f, 0.1f)),
			("Violet", new Color(0.7f, 0.2f, 1f)),
			("Pale", new Color(0.85f, 0.95f, 1f)),
		};

		/// <summary>A lock's colour and name; locks past the last share them again.</summary>
		public static (string Name, Color Colour) Seal(int index) => Seals[((index % Seals.Length) + Seals.Length) % Seals.Length];
	}
}
#endif
