#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Every kit the project can make: the biomes' suites, the old themes, and kits of no particular land to mix with any.</summary>
	public static class KitRecipes
	{
		private static List<KitRecipe> all;

		public static IReadOnlyList<KitRecipe> All
		{
			get
			{
				if (all == null)
				{
					var made = new List<KitRecipe>();
					foreach (DungeonTheme theme in DungeonThemes.Themes)
					{
						made.Add(Of(theme));
					}
					Common(made);
					made.AddRange(BiomeSuites.Recipes());
					all = made;
				}
				return all;
			}
		}

		/// <summary>The recipe at an address, or null.</summary>
		public static KitRecipe Find(string address)
		{
			foreach (KitRecipe recipe in All)
			{
				if (string.Equals(recipe.Address, address, StringComparison.Ordinal))
				{
					return recipe;
				}
			}
			return null;
		}

		public static KitRecipe Of(DungeonTheme theme)
		{
			var recipe = new KitRecipe { Id = theme.Name, About = theme.About, Fire = theme.Fire, Finish = theme.Finish.ToString() };
			foreach (DungeonSurface surface in new[] { DungeonSurface.Floor, DungeonSurface.Steps, DungeonSurface.Wall, DungeonSurface.Trim, DungeonSurface.Ceiling, DungeonSurface.Wood, DungeonSurface.Iron, DungeonSurface.Rubble, DungeonSurface.Rock })
			{
				DungeonTheme.Look look = theme.Of(surface);
				recipe.With(surface, "Structure_" + look.Material, look.Tint);
				if (KitMasonry.Cut(surface))
				{
					recipe.Surfaces[recipe.Surfaces.Count - 1] = KitMasonry.Dressed(recipe.Surfaces[recipe.Surfaces.Count - 1]);
				}
			}
			Shaped(recipe);
			recipe.Uses.AddRange(theme.Uses);
			recipe.Races.AddRange(theme.Races);
			recipe.Lands.AddRange(theme.Lands);
			if (theme.Finish == WorldDesign.StructureFinish.Algae)
			{
				recipe.Air = SuiteAir.Damp();
			}
			else if (theme.Finish == WorldDesign.StructureFinish.Mossy)
			{
				recipe.Air = SuiteAir.Growing();
			}
			else if (theme.Finish == WorldDesign.StructureFinish.Charred)
			{
				recipe.Air = SuiteAir.Embers();
			}
			return recipe;
		}

		/// <summary>How the people of a theme built: no two of them alike.</summary>
		private static void Shaped(KitRecipe recipe)
		{
			void As(KitShape walls, KitShape ceilings, KitShape pillars)
			{
				recipe.Walls = walls;
				recipe.Ceilings = ceilings;
				recipe.Pillars = pillars;
			}
			switch (recipe.Id)
			{
				case "Fallen Keep": As(KitShape.Rough, KitShape.Usual, KitShape.Rough); break;
				case "Sunken Temple": As(KitShape.Temple, KitShape.Temple, KitShape.Temple); break;
				case "Mountain Hold": As(KitShape.Temple, KitShape.Rough, KitShape.Temple); break;
				case "Old Mine": As(KitShape.Wood, KitShape.Wood, KitShape.Wood); break;
				case "Frozen Vault": As(KitShape.Usual, KitShape.Ice, KitShape.Ice); break;
				case "Ember Forge": As(KitShape.Usual, KitShape.Metal, KitShape.Metal); break;
			}
		}

		private static void Common(List<KitRecipe> to)
		{
			Add("Rock Cave", "Grey limestone, broken and dry.", SpaceForm.Cave, KitShape.Usual, SuiteAir.Dry(), 0.4f, "g:Gravel", "r:Limestone", "r:Limestone", "Timber", "Stones, Stones", "kobold, goblin, orc", "cave, rock, hill");
			Add("Dripstone Cave", "Curtains and columns the water has built.", SpaceForm.Cave, KitShape.Karst, SuiteAir.Damp(), 0.3f, "g:Limestone", "r:Limestone*E8DCC4", "r:Limestone*E8DCC4", "Timber", "Dripstone, Dripstone", "troglodyte, kobold", "karst, limestone");
			Add("Ice Cave", "Blue ice, scalloped by the wind that melts it.", SpaceForm.Cave, KitShape.Ice, SuiteAir.BlueIce(), 0.2f, "g:IceBlueField", "i:GlacialBlue", "i:GlacialBlue", "Timber", "Icicles, Icicles", "frozendead, skeleton", "ice, glacier, frost");
			Add("Root Cave", "Earth held together by roots, and moss on everything.", SpaceForm.Cave, KitShape.Wood, SuiteAir.Growing(), 0.3f, "g:MossBlanket", "Timber+Mossy", "g:ForestFloor", "Timber+Mossy", "Roots, Roots, Moss, Mushrooms", "goblin, giant spider", "forest, jungle, wood");
			Add("Lava Cave", "Tubes the lava left, with the glow of the next flow under the floor.", SpaceForm.Cave, KitShape.LavaTube, SuiteAir.Embers(), 0.4f, "g:Pahoehoe", "r:Basalt", "r:Basalt", "Timber+Charred", "AshHeap, Stones", "cinderling, duergar", "volcan, lava, basalt");
			Add("Basalt Cave", "Halls of six-sided columns.", SpaceForm.Cave, KitShape.Basalt, SuiteAir.Dry(0.2f), 0.4f, "g:Basalt", "r:Basalt", "r:Basalt", "Timber", "Stones", "duergar, orc", "basalt, columns");
			Add("Sand Cave", "Red sandstone polished by the sand that blows through.", SpaceForm.Cave, KitShape.Usual, SuiteAir.Sand(0.2f), 0.3f, "g:Sand", "r:Sandstone", "r:Sandstone", "Timber", "SandDrift, SandDrift, Bones", "mummy, scorpion", "desert, dune, mesa");
			Add("Crystal Cave", "Blades as long as a person, lit from somewhere inside.", SpaceForm.Cave, KitShape.Crystal, SuiteAir.Glow("8C6CFF"), 0.2f, "g:GravelCrestQuartz", "r:Quartzite", "c:Crystal_Violet", "Timber", "Crystals, Crystals, Crystals", "earth elemental, kobold", "crystal, quartz");
			Add("Flooded Cave", "Black water stood here a week ago, and will again.", SpaceForm.Cave, KitShape.Karst, SuiteAir.Sunken("4C6A6E"), 0.5f, "g:MudWetMargin", "r:Slate", "r:Slate", "Timber+Algae", "Driftwood, Moss, Dripstone", "drownedone, naga", "swamp, coast, sea", "Algae");
			Add("Coral Cave", "Brain, horn and fan from floor to roof, and the sea just outside.", SpaceForm.Cave, KitShape.Coral, SuiteAir.Sunken("48A0B0", 0.45f), 0.25f, "g:SandAtoll", "r:Coralstone", "r:Limestone", "Timber+Algae", "Coral, Coral, Coral", "reefborn, merfolk", "coral, reef, sea", "Algae");
			Add("Salt Cave", "Cube on cube in pink and grey, and air that tastes of it.", SpaceForm.Cave, KitShape.Salt, SuiteAir.Dry(0.1f), 0.3f, "g:SaltAmoleCrust", "r:Saltrock", "r:Halite", "Timber", "Salt, Salt, Crystals", "glimmerling, mummy", "salt, evaporite, brine");
			Add("Dust Cave", "Voids under airless ground, with walls like packed snow.", SpaceForm.Cave, KitShape.Regolith, SuiteAir.Airless(0.3f), 0.3f, "g:Regolith", "r:Anorthosite", "r:Anorthosite", "Iron", "Stones", "voidspawn, stonegolem", "regolith, crater, moon, lunar");

			Add("Snowfield", "Snow to the knee between ice-hung cliffs.", SpaceForm.Open, KitShape.Ice, SuiteAir.Snowfall(), 0.3f, "g:Frost", "r:Firn", "r:Grey", "Timber", "SnowDrift, SnowDrift, Icicles", "frozendead, winter wolf", "snow, tundra, arctic");
			Add("Forest Floor", "Leaf litter and roots in a hollow under old trees.", SpaceForm.Open, KitShape.Wood, SuiteAir.Leaves("9A7A3A"), 0.3f, "g:ForestFloor", "g:MossRavine", "r:Greenstone", "Timber+Mossy", "Roots, Moss, Mushrooms, Driftwood", "goblin, dire wolf", "forest, wood, grove");
			Add("Desert Hollow", "A dry basin with sand in its corners.", SpaceForm.Open, KitShape.Usual, SuiteAir.Sand(), 0.4f, "g:Sand", "g:CliffNubian", "r:Sandstone", "Timber", "SandDrift, SandDrift, Bones", "sandstrider, scorpion", "desert, dune, arid");
			Add("Ash Field", "Grey ground that is still warm.", SpaceForm.Open, KitShape.Basalt, SuiteAir.AshFall(), 0.5f, "g:Ash", "r:Scoria", "r:Basalt", "Timber+Charred", "AshHeap, AshHeap, Stones", "cinderling, hell hound", "volcan, ash, scorched", "Charred");
			Add("Bog", "Peat, still water and mist.", SpaceForm.Open, KitShape.Wood, SuiteAir.Mire(), 0.4f, "g:MudWetMargin", "g:LoessBank", "g:MossCushion", "Timber+Algae", "Moss, Moss, Driftwood", "drownedone, giant toad", "bog, swamp, marsh", "Algae");
			Add("Meadow Ruins", "Grass over what was a hall once.", SpaceForm.Open, KitShape.Masonry, SuiteAir.Leaves("C8C070", 0.06f), 0.6f, "g:GrassMeadow", "Fieldstone+Mossy", "Fieldstone+Mossy", "Timber+Mossy", "Stones, Moss", "wolf, bandit", "grass, meadow, plain", "Mossy");
			Add("Courtyard", "Paved ground between standing walls, open to the sky.", SpaceForm.Open, KitShape.Masonry, SuiteAir.Dry(0.2f), 0.4f, "g:Flagstone", "Stone", "Fieldstone", "Timber", "Stones, Moss", "skeleton, orc", "city, ruin");
			Add("Reef", "White sand between coral heads, and light that ripples.", SpaceForm.Open, KitShape.Coral, SuiteAir.Sunken("48A0B0", 0.45f), 0.25f, "g:SandAtoll", "r:Limestone", "r:Coralstone", "Timber+Algae", "Coral, Coral, Coral", "reefborn, merfolk", "coral, reef, sea, ocean, lagoon", "Algae");
			Add("Salt Pan", "A white floor cracked into plates, and banks of cubes round it.", SpaceForm.Open, KitShape.Salt, SuiteAir.Dry(0.15f), 0.3f, "g:SaltAmoleCrust", "r:Saltrock", "r:Halite", "Timber", "Salt, Salt, Stones", "glimmerling, mummy", "salt, evaporite, playa");
			Add("Crystal Hollow", "A dell with blades standing round it like a fence.", SpaceForm.Open, KitShape.Crystal, SuiteAir.Glow("8C6CFF", 0.12f), 0.25f, "g:GravelCrestQuartz", "r:Quartzite", "c:Crystal_Violet", "Timber", "Crystals, Crystals, Stones", "earth elemental, kobold", "crystal, quartz");
			Add("Karst Garden", "Grass in the pockets of fluted grey rock.", SpaceForm.Open, KitShape.Karst, SuiteAir.Leaves("A8B878", 0.06f), 0.35f, "g:GrassMeadow", "r:Limestone", "r:Limestone", "Timber+Mossy", "Moss, Stones, Stones", "wolf, goblin", "karst, limestone, hill", "Mossy");
			Add("Crater Floor", "Dust that has kept every footprint, inside a ring of thrown rock.", SpaceForm.Open, KitShape.Regolith, SuiteAir.Airless(0.35f), 0.4f, "g:Regolith", "r:Anorthosite", "r:Anorthosite", "Iron", "Stones, Stones", "voidspawn, stonegolem", "regolith, crater, moon, lunar");

			void Add(string id, string about, SpaceForm form, KitShape shape, DungeonAir air, float wear, string ground, string rock, string rubble, string wood, string dressing, string races, string lands, string finish = "None")
			{
				var recipe = new KitRecipe
				{
					Id = id, About = about, Form = form, Walls = shape, Ceilings = shape, Floors = shape, Pillars = shape, Air = air, Wear = wear, Finish = finish,
					Dressing = Split(dressing), Uses = new List<string> { "Den" }, Races = Split(races), Lands = Split(lands),
				};
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Floor, ground));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Steps, rubble, 0.9f));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Wall, rock));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Trim, rubble, 0.94f));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Ceiling, rock, 0.8f));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Rubble, rubble, 0.92f));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Rock, rock));
				recipe.Surfaces.Add(SuiteLooks.Surface(DungeonSurface.Wood, wood));
				to.Add(recipe);
			}
		}

		private static List<string> Split(string text)
		{
			var list = new List<string>();
			foreach (string part in text.Split(','))
			{
				list.Add(part.Trim());
			}
			return list;
		}
	}
}
#endif
