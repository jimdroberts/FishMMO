using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Halls with a building in them that is walked into, through and up onto.
	public static partial class AreaDesigns
	{
		/// <summary>What the areas with a building have in common.</summary>
		private static AreaDesign Standing(int id, string name, string about, MonumentKind kind, AreaHollow hollow, params string[] lands) => new AreaDesign(id, name, about)
		{
			Lands = lands, Hollow = hollow, Walk = AreaWalk.Monument, Monument = kind, Below = AreaBelow.Ground, Ways = Stood, Places = 2, PlaceLeast = 1, PlaceMost = 1, Middle = -1, Wild = 25, Loops = 2,
		};

		static partial void AddMonuments(List<AreaDesign> into)
		{
			AreaDesign one = Standing(87, "The Stair of a Thousand Kings", "Each of them added a terrace and is buried under it. The top one is still empty.", MonumentKind.Pyramid, AreaHollow.Cavern,
				"Jungle Temple", "Jungle", "Jungle Ruins", "Mangrove", "Swamp Temple", "Swamp Ruins", "Bamboo Forest", "Forest Ruins", "Valley", "Hills", "Karst");
			one.Mark = AreaMark.None;
			one.Glow = new Color(1f, 0.66f, 0.30f);
			one.Stone = new Color(0.96f, 0.94f, 0.82f);
			one.Cover = new Color(0.10f, 0.17f, 0.05f);
			one.Covered = 0.2f;
			one.Leaf = new Color(0.12f, 0.27f, 0.07f);
			one.Cloth = new Color(0.44f, 0.09f, 0.04f);
			one.Works = new[] { Of(WorkKind.Tufts, 2.4f, 1.3f), Of(WorkKind.Roots, 0.8f, 1.1f), Of(WorkKind.Strands, 1.6f, 1.2f), Of(WorkKind.Beams, 1.6f, 1.4f), Of(WorkKind.Statues, 1.2f, 1.1f), Of(WorkKind.Bowls, 1.4f), Of(WorkKind.Falls, 0.8f), Of(WorkKind.Boulders, 0.6f), Of(WorkKind.Obelisks, 0.25f) };
			one.Air = new AreaAir { Under = new Color(0.20f, 0.26f, 0.13f), Over = new Color(0.90f, 0.86f, 0.58f), Ambient = new Color(0.41f, 0.46f, 0.35f), Haze = new Color(0.14f, 0.18f, 0.13f), See = 810f, Mist = new Color(0.25f, 0.33f, 0.21f), Thick = 0.20f, High = 5f, Motes = AreaMotes.Fireflies | AreaMotes.Leaves };
			into.Add(one);

			one = Standing(88, "The Buried Sun", "It was built in the open. The desert closed over it in one night, and left it its light.", MonumentKind.Pyramid, AreaHollow.Dome,
				"Desert", "Dust Sea", "Oasis", "Salt Flat", "High Desert", "Badlands", "Savanna", "Scrubland", "Regolith Plain", "Crater", "Impact Basin");
			one.Masonry = MonumentStone.Yellow;
			one.Glow = new Color(1f, 0.74f, 0.34f);
			one.Stone = new Color(1f, 0.86f, 0.62f);
			one.Cover = new Color(0.52f, 0.38f, 0.21f);
			one.Covered = 0.18f;
			one.Cloth = new Color(0.10f, 0.22f, 0.42f);
			one.Works = new[] { Of(WorkKind.Beams, 2f, 1.5f), Of(WorkKind.Obelisks, 1.6f, 1.2f), Of(WorkKind.Statues, 1.6f, 1.2f), Of(WorkKind.Bowls, 1.8f, 1.1f), Of(WorkKind.Urns, 1.4f), Of(WorkKind.Bones, 0.8f), Of(WorkKind.Boulders, 0.6f), Of(WorkKind.Columns, 0.8f) };
			one.Air = new AreaAir { Under = new Color(0.34f, 0.23f, 0.11f), Over = new Color(1f, 0.82f, 0.52f), Ambient = new Color(0.51f, 0.43f, 0.33f), Haze = new Color(0.17f, 0.13f, 0.08f), See = 850f, Mist = new Color(0.40f, 0.30f, 0.18f), Thick = 0.08f, High = 4f, Motes = AreaMotes.Dust | AreaMotes.Sand };
			into.Add(one);

			one = Standing(89, "The Unlit Sanctuary", "Seven doors to the innermost room, and the last one opens outwards.", MonumentKind.Temple, AreaHollow.Hall,
				"Marble Palace", "Grassland", "Plains", "Farmland", "Alpine Meadow", "Alpine", "Rocky Coast", "Beach", "Steppe", "Lake", "River");
			one.Form = SpaceForm.Built;
			one.Ways = Cut | AreaWays.Rails;
			one.Wild = 0;
			one.Masonry = MonumentStone.White;
			one.Glow = new Color(1f, 0.80f, 0.48f);
			one.Stone = new Color(0.94f, 0.92f, 0.86f);
			one.Cover = new Color(0.20f, 0.24f, 0.12f);
			one.Covered = 0.14f;
			one.Cloth = new Color(0.12f, 0.16f, 0.40f);
			one.Works = new[] { Of(WorkKind.Columns, 1.6f, 1.2f), Of(WorkKind.Statues, 1.8f, 1.2f), Of(WorkKind.Bowls, 1.8f, 1.1f), Of(WorkKind.Beams, 1.6f, 1.4f), Of(WorkKind.Banners, 1.2f, 1.2f), Of(WorkKind.Arcades, 1f), Of(WorkKind.Urns, 1f), Of(WorkKind.Lamps, 0.8f) };
			one.Air = new AreaAir { Under = new Color(0.24f, 0.24f, 0.26f), Over = new Color(0.98f, 0.90f, 0.74f), Ambient = new Color(0.48f, 0.48f, 0.49f), Haze = new Color(0.16f, 0.16f, 0.17f), See = 810f, Mist = new Color(0.34f, 0.34f, 0.35f), Thick = 0.10f, High = 4f, Motes = AreaMotes.Dust | AreaMotes.Glitter };
			into.Add(one);

			one = Standing(90, "The Drowned Court", "The tide keeps the hours here, and the priests kept them with it, all of them, to the last.", MonumentKind.Temple, AreaHollow.Cavern,
				"Ocean", "Deep Ocean", "Abyssal Plain", "Abyss", "Coral Reef", "Coastal Water", "Estuary", "Wetlands", "Underwater Canyon", "Seamount", "Subsurface Ocean Vent", "Methane Lake");
			one.Below = AreaBelow.Water;
			one.Ways = Stood | AreaWays.Piers;
			one.Masonry = MonumentStone.White;
			one.Glow = new Color(0.34f, 0.94f, 0.88f);
			one.Stone = new Color(0.62f, 0.74f, 0.74f);
			one.Cover = new Color(0.06f, 0.15f, 0.11f);
			one.Covered = 0.25f;
			one.Leaf = new Color(0.10f, 0.24f, 0.14f);
			one.Works = new[] { Of(AreaPieces.Coral, 2f, 1.2f), Of(WorkKind.Strands, 1.4f, 1.2f), Of(WorkKind.Statues, 1.2f, 1.1f), Of(WorkKind.Falls, 1.2f), Of(WorkKind.Fans, 1f), Of(WorkKind.Beams, 1.4f, 1.3f), Of(AreaPieces.Wrecks, 0.5f), Of(WorkKind.Crystals, 1f), Of(WorkKind.Lamps, 0.9f) };
			one.Air = new AreaAir { Under = new Color(0.08f, 0.30f, 0.32f), Over = new Color(0.48f, 0.64f, 0.66f), Ambient = new Color(0.35f, 0.48f, 0.52f), Haze = new Color(0.09f, 0.14f, 0.17f), See = 750f, Mist = new Color(0.20f, 0.34f, 0.36f), Thick = 0.20f, High = 4f, Motes = AreaMotes.Bubbles | AreaMotes.Glitter };
			into.Add(one);

			one = Standing(91, "The Castle Under the Hill", "The hill is younger. Those inside did not notice for some time.", MonumentKind.Castle, AreaHollow.Cavern,
				"Castle", "Fortress", "Forest", "Woodland", "Mountain Slope", "Rocky Terrain", "Taiga", "Scree", "Cave", "Wasteland", "Peat Bog", "Swamp");
			one.Glow = new Color(1f, 0.62f, 0.28f);
			one.Stone = new Color(1f, 0.97f, 0.92f);
			one.Cover = new Color(0.11f, 0.14f, 0.07f);
			one.Covered = 0.16f;
			one.Leaf = new Color(0.12f, 0.22f, 0.08f);
			one.Cloth = new Color(0.40f, 0.05f, 0.05f);
			one.Works = new[] { Of(WorkKind.Banners, 1.4f, 1.3f), Of(WorkKind.Bowls, 1.6f), Of(WorkKind.Beams, 1.4f, 1.4f), Of(WorkKind.Weapons, 1f), Of(WorkKind.Tufts, 1.4f), Of(WorkKind.Teeth, 0.8f), Of(WorkKind.Boulders, 0.8f), Of(WorkKind.Chains, 0.2f), Of(WorkKind.Roots, 0.3f), Of(WorkKind.Lamps, 0.4f) };
			one.Air = new AreaAir { Under = new Color(0.17f, 0.20f, 0.24f), Over = new Color(0.72f, 0.76f, 0.80f), Ambient = new Color(0.41f, 0.43f, 0.48f), Haze = new Color(0.13f, 0.15f, 0.17f), See = 810f, Mist = new Color(0.27f, 0.31f, 0.35f), Thick = 0.21f, High = 5f, Motes = AreaMotes.Dust | AreaMotes.Fireflies };
			into.Add(one);

			one = Standing(92, "The Cinder Keep", "The garrison was told to hold it whatever came. What came is still under the gate, and still warm.", MonumentKind.Castle, AreaHollow.Cavern,
				"Volcanic", "Volcanic Cave", "Volcanic Temple", "Lava Tube", "Molten Surface", "Geyser Basin", "Sulphur Flats", "Runaway Greenhouse Plain", "Sulphuric Cloud Deck", "Radiation Plain");
			one.Masonry = MonumentStone.Dark;
			one.Glow = new Color(1f, 0.38f, 0.10f);
			one.Stone = new Color(0.36f, 0.32f, 0.33f);
			one.Cover = new Color(0.06f, 0.055f, 0.055f);
			one.Covered = 0.16f;
			one.Cloth = new Color(0.34f, 0.06f, 0.03f);
			one.Works = new[] { Of(WorkKind.Falls, 1.8f, 1.2f), Of(WorkKind.Bowls, 2f, 1.1f), Of(WorkKind.Chains, 1.2f, 1.2f), Of(WorkKind.Banners, 1f, 1.2f), Of(WorkKind.Weapons, 1.2f), Of(WorkKind.Teeth, 1f), Of(WorkKind.Boulders, 1f), Of(WorkKind.Beams, 0.8f, 1.2f), Of(WorkKind.Bones, 0.8f) };
			one.Air = new AreaAir { Under = new Color(0.58f, 0.19f, 0.05f), Over = new Color(0.48f, 0.35f, 0.32f), Ambient = new Color(0.30f, 0.21f, 0.22f), Haze = new Color(0.11f, 0.06f, 0.05f), See = 720f, Mist = new Color(0.40f, 0.15f, 0.06f), Thick = 0.10f, High = 4f, Heat = 0.5f, Motes = AreaMotes.Embers | AreaMotes.Ash };
			into.Add(one);

			one = Standing(93, "The Tower That Goes Down", "From its top one saw the stars, and then the roof of the world, and then this.", MonumentKind.Tower, AreaHollow.Dome,
				"Ice Cave", "Glacier", "Ice Palace", "Ice Sheet", "Permanent Ice", "Snow", "Ice Ruin", "Ice Shelf", "Tundra", "Cryovolcanic Plain", "Ice Geyser Field", "Nitrogen Ice Field", "Tidal Fracture", "Tholin Plain", "Rille");
			one.Glow = new Color(0.50f, 0.84f, 1f);
			one.Stone = new Color(0.76f, 0.88f, 0.98f);
			one.Cover = new Color(0.74f, 0.83f, 0.91f);
			one.Covered = 0.3f;
			one.Cloth = new Color(0.10f, 0.20f, 0.42f);
			one.Works = new[] { Of(WorkKind.Crystals, 2.4f, 1.3f), Of(WorkKind.Teeth, 1.4f, 1.2f), Of(WorkKind.Beams, 1.6f, 1.4f), Of(WorkKind.Spires, 1f, 1.1f), Of(WorkKind.Fans, 0.8f), Of(WorkKind.Boulders, 0.8f), Of(WorkKind.Statues, 0.8f), Of(WorkKind.Lamps, 0.8f) };
			one.Air = new AreaAir { Under = new Color(0.17f, 0.33f, 0.45f), Over = new Color(0.62f, 0.79f, 0.92f), Ambient = new Color(0.33f, 0.43f, 0.52f), Haze = new Color(0.20f, 0.28f, 0.34f), See = 780f, Mist = new Color(0.36f, 0.47f, 0.56f), Thick = 0.14f, High = 4f, Motes = AreaMotes.Snow | AreaMotes.Glitter };
			into.Add(one);

			one = Standing(94, "The Caps of the Moon Temple", "Nobody planted them. Somebody hollowed them, and prays there still, very quietly.", MonumentKind.Mushrooms, AreaHollow.Cavern,
				"Swamp Cave", "Cave", "Swamp", "Peat Bog", "Karst", "Woodland", "Mangrove", "Wetlands", "Jungle Ruins");
			one.Glow = new Color(0.46f, 0.86f, 1f);
			one.Masonry = MonumentStone.Flesh;
			one.Stone = new Color(0.94f, 0.92f, 0.94f);
			one.Cover = new Color(0.08f, 0.13f, 0.12f);
			one.Covered = 0.2f;
			one.Leaf = new Color(0.10f, 0.22f, 0.18f);
			one.Cloth = new Color(0.36f, 0.12f, 0.34f);
			one.Works = new[] { Of(WorkKind.Fungi, 3.4f, 1.3f), Of(WorkKind.Tufts, 1.8f, 1.2f), Of(WorkKind.Strands, 0.8f, 1.3f), Of(WorkKind.Roots, 0.4f, 1.2f), Of(WorkKind.Crystals, 0.8f), Of(WorkKind.Falls, 0.8f), Of(WorkKind.Boulders, 0.7f), Of(WorkKind.Statues, 0.6f) };
			one.Air = new AreaAir { Under = new Color(0.17f, 0.33f, 0.42f), Over = new Color(0.66f, 0.66f, 0.92f), Ambient = new Color(0.47f, 0.52f, 0.64f), Haze = new Color(0.10f, 0.14f, 0.19f), See = 720f, Mist = new Color(0.19f, 0.30f, 0.38f), Thick = 0.22f, High = 5f, Motes = AreaMotes.Fireflies | AreaMotes.Glitter };
			into.Add(one);

			one = Standing(95, "The Village in the Boughs", "They went up when the water came and saw no reason to come down.", MonumentKind.Trees, AreaHollow.Cavern,
				"Forest", "Woodland", "Jungle", "Bamboo Forest", "Taiga", "Mangrove", "Forest Ruins", "Farmland", "Valley", "Grassland", "Swamp Ruins");
			one.Glow = new Color(1f, 0.78f, 0.40f);
			one.Masonry = MonumentStone.Bark;
			one.Stone = new Color(0.94f, 0.90f, 0.82f);
			one.Cover = new Color(0.075f, 0.105f, 0.035f);
			one.Covered = 0.16f;
			one.Leaf = new Color(0.13f, 0.28f, 0.06f);
			one.Cloth = new Color(0.44f, 0.24f, 0.08f);
			one.Works = new[] { Of(WorkKind.Tufts, 3f, 1.4f), Of(WorkKind.Roots, 0.6f, 1f), Of(WorkKind.Beams, 2f, 1.5f), Of(WorkKind.Strands, 0.7f, 1.2f), Of(WorkKind.Fungi, 1f), Of(WorkKind.Falls, 0.9f), Of(WorkKind.Boulders, 0.8f), Of(WorkKind.Lamps, 0.8f) };
			one.Air = new AreaAir { Under = new Color(0.16f, 0.25f, 0.12f), Over = new Color(0.86f, 0.88f, 0.58f), Ambient = new Color(0.39f, 0.48f, 0.35f), Haze = new Color(0.15f, 0.20f, 0.14f), See = 750f, Mist = new Color(0.25f, 0.35f, 0.23f), Thick = 0.20f, High = 5f, Motes = AreaMotes.Fireflies | AreaMotes.Leaves };
			into.Add(one);

			one = Standing(96, "The Counting Tower", "One lamp for every year. The keeper has run out of floors.", MonumentKind.Tower, AreaHollow.Cavern,
				"Castle", "Fortress", "Marble Palace", "Mountain Slope", "Hills", "Rocky Coast", "Rocky Terrain", "Steppe", "Alpine", "Wasteland", "Badlands");
			one.Glow = new Color(1f, 0.70f, 0.36f);
			one.Stone = new Color(0.94f, 0.90f, 0.83f);
			one.Cover = new Color(0.14f, 0.15f, 0.08f);
			one.Covered = 0.16f;
			one.Cloth = new Color(0.16f, 0.10f, 0.34f);
			one.Works = new[] { Of(WorkKind.Lamps, 1.6f, 1.1f), Of(WorkKind.Beams, 1.6f, 1.4f), Of(WorkKind.Banners, 1f, 1.2f), Of(WorkKind.Bowls, 1.2f), Of(WorkKind.Teeth, 1f), Of(WorkKind.Boulders, 1f), Of(WorkKind.Tufts, 1f), Of(WorkKind.Chains, 0.7f), Of(WorkKind.Statues, 0.8f) };
			one.Air = new AreaAir { Under = new Color(0.20f, 0.19f, 0.22f), Over = new Color(0.86f, 0.78f, 0.66f), Ambient = new Color(0.52f, 0.51f, 0.54f), Haze = new Color(0.14f, 0.14f, 0.15f), See = 810f, Mist = new Color(0.30f, 0.29f, 0.32f), Thick = 0.15f, High = 4f, Motes = AreaMotes.Dust | AreaMotes.Sparks };
			into.Add(one);
		}
	}
}
