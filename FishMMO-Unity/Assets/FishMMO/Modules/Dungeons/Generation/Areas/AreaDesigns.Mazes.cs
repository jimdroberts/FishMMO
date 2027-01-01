using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Labyrinths: the way on lies on their floor, and one sees all of it only from above.
	public static partial class AreaDesigns
	{
		static partial void AddMazes(List<AreaDesign> into)
		{
			into.Add(new AreaDesign(81, "The Bull's House", "Whoever built it was paid by the corner. Something heavy breathes on the other side of whichever wall one stands at.")
			{
				Lands = new[] { "Desert", "Jungle Temple", "Castle", "Marble Palace", "Badlands", "High Desert", "Savanna", "Salt Flat", "Dust Sea", "Oasis", "Scrubland" },
				Hollow = AreaHollow.Hall, Walk = AreaWalk.Labyrinth, Below = AreaBelow.Ground, Ways = Cut | AreaWays.Rails, Places = 1, PlaceLeast = 1, PlaceMost = 1, Middle = -1, Wild = 0, Loops = 2, Form = SpaceForm.Built,
				Mark = AreaMark.Colossus, Glow = new Color(1f, 0.72f, 0.36f), Stone = new Color(0.96f, 0.84f, 0.66f), Cover = new Color(0.36f, 0.26f, 0.14f), Covered = 0.35f, Cloth = new Color(0.50f, 0.07f, 0.04f),
				Works = new[] { Of(WorkKind.Beams, 1.6f, 1.3f), Of(WorkKind.Bowls, 2.4f, 1.1f), Of(WorkKind.Statues, 1.6f, 1.1f), Of(WorkKind.Banners, 1.4f, 1.2f), Of(WorkKind.Arcades, 1f), Of(WorkKind.Bones, 1.8f, 1.2f), Of(WorkKind.Weapons, 0.8f), Of(WorkKind.Urns, 1.2f), Of(WorkKind.Slabs, 0.8f), Of(WorkKind.Candles, 0.8f), Of(WorkKind.Lamps, 0.6f, 1.1f) },
				Air = new AreaAir { Under = new Color(0.30f, 0.20f, 0.11f), Over = new Color(0.98f, 0.78f, 0.50f), Ambient = new Color(0.33f, 0.28f, 0.22f), Haze = new Color(0.17f, 0.14f, 0.11f), See = 290f, Mist = new Color(0.34f, 0.27f, 0.18f), Thick = 0.12f, High = 4f, Motes = AreaMotes.Dust | AreaMotes.Sand },
			});
			into.Add(new AreaDesign(82, "The Overgrown Turnings", "The hedges won. There were gardeners once, and there are still their ladders, a long way up.")
			{
				Lands = new[] { "Forest", "Woodland", "Jungle", "Jungle Ruins", "Forest Ruins", "Bamboo Forest", "Farmland", "Mangrove", "Swamp", "Taiga", "Valley", "Grassland", "Plains", "Hills", "Alpine Meadow" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Eight, Walk = AreaWalk.Labyrinth, Below = AreaBelow.Ground, Ways = Stood, Places = 1, PlaceMost = 1, Middle = -1, Wild = 25, Loops = 3,
				Mark = AreaMark.Tree, Glow = new Color(0.62f, 1f, 0.52f), Stone = new Color(0.62f, 0.72f, 0.50f), Cover = new Color(0.09f, 0.17f, 0.04f), Covered = 0.9f, Leaf = new Color(0.12f, 0.28f, 0.06f), Cloth = new Color(0.20f, 0.30f, 0.10f),
				Works = new[] { Of(WorkKind.Tufts, 3.2f, 1.4f), Of(WorkKind.Roots, 1.8f, 1.3f), Of(WorkKind.Strands, 1.6f, 1.2f), Of(WorkKind.Beams, 1.8f, 1.4f), Of(WorkKind.Fungi, 0.8f, 1f), Of(WorkKind.Statues, 0.9f), Of(WorkKind.Boulders, 0.8f), Of(WorkKind.Falls, 0.6f), Of(WorkKind.Lamps, 0.7f), Of(WorkKind.Slabs, 0.6f) },
				Air = new AreaAir { Under = new Color(0.16f, 0.26f, 0.12f), Over = new Color(0.82f, 0.88f, 0.56f), Ambient = new Color(0.24f, 0.31f, 0.22f), Haze = new Color(0.22f, 0.29f, 0.20f), See = 250f, Mist = new Color(0.24f, 0.34f, 0.22f), Thick = 0.3f, High = 5f, Motes = AreaMotes.Fireflies | AreaMotes.Leaves },
			});
			into.Add(new AreaDesign(83, "The Clear Maze", "One sees the way out from the first step, through eleven walls.")
			{
				Lands = new[] { "Ice Cave", "Glacier", "Ice Palace", "Ice Sheet", "Permanent Ice", "Snow", "Ice Ruin", "Ice Shelf", "Tundra", "Alpine", "Cryovolcanic Plain", "Ice Geyser Field", "Nitrogen Ice Field", "Tidal Fracture" },
				Hollow = AreaHollow.Dome, Plan = AreaPlan.Hourglass, Walk = AreaWalk.Labyrinth, Below = AreaBelow.Ground, Ways = Cut, Places = 2, PlaceMost = 1, Middle = -1, Wild = 30, Loops = 3,
				Mark = AreaMark.Crystal, Glow = new Color(0.46f, 0.86f, 1f), Stone = new Color(0.72f, 0.90f, 1f), Cover = new Color(0.72f, 0.82f, 0.90f), Covered = 0.75f, Cloth = new Color(0.10f, 0.22f, 0.42f),
				Works = new[] { Of(WorkKind.Crystals, 2.6f, 1.3f), Of(WorkKind.Teeth, 1.6f, 1.2f), Of(WorkKind.Fans, 1f), Of(WorkKind.Beams, 1.2f, 1.2f), Of(WorkKind.Spires, 0.6f), Of(WorkKind.Boulders, 0.7f), Of(WorkKind.Bones, 0.6f), Of(WorkKind.Lamps, 0.5f), Of(WorkKind.Columns, 0.7f) },
				Air = new AreaAir { Under = new Color(0.16f, 0.34f, 0.46f), Over = new Color(0.60f, 0.78f, 0.92f), Ambient = new Color(0.26f, 0.35f, 0.42f), Haze = new Color(0.30f, 0.41f, 0.48f), See = 260f, Mist = new Color(0.36f, 0.48f, 0.56f), Thick = 0.2f, High = 4f, Motes = AreaMotes.Snow | AreaMotes.Glitter },
			});
			into.Add(new AreaDesign(84, "Streets of the Dead", "Every house has a number and nobody has a name. The lamps are lit, and not by the living.")
			{
				Lands = new[] { "Wasteland", "Cave", "Karst", "Peat Bog", "Swamp Ruins", "Swamp Cave", "Rocky Terrain", "Fortress", "Steppe", "Crater", "Scree", "Radiation Plain", "Regolith Plain", "Rille", "Tholin Plain" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Trefoil, Walk = AreaWalk.Labyrinth, Below = AreaBelow.Ground, Ways = Stood | AreaWays.Pillars, Places = 2, PlaceMost = 1, Middle = -1, Wild = 40, Loops = 2,
				Mark = AreaMark.Skull, Glow = new Color(0.52f, 1f, 0.76f), Stone = new Color(0.66f, 0.68f, 0.66f), Cover = new Color(0.12f, 0.13f, 0.11f), Covered = 0.5f, Cloth = new Color(0.14f, 0.12f, 0.16f),
				Works = new[] { Of(WorkKind.Tombs, 2.4f, 1.1f), Of(WorkKind.Candles, 2.4f, 1.1f), Of(WorkKind.Bones, 2.2f, 1.1f), Of(WorkKind.Fronts, 0.9f), Of(WorkKind.Statues, 1.2f), Of(WorkKind.Obelisks, 0.8f), Of(WorkKind.Lamps, 1f), Of(WorkKind.Urns, 1f), Of(WorkKind.Strands, 0.8f), Of(WorkKind.Chains, 0.5f), Of(WorkKind.Teeth, 0.6f) },
				Air = new AreaAir { Under = new Color(0.12f, 0.26f, 0.20f), Over = new Color(0.44f, 0.50f, 0.48f), Ambient = new Color(0.25f, 0.29f, 0.28f), Haze = new Color(0.17f, 0.21f, 0.20f), See = 250f, Mist = new Color(0.20f, 0.29f, 0.25f), Thick = 0.35f, High = 4f, Motes = AreaMotes.Dust | AreaMotes.Sparks },
			});
			into.Add(new AreaDesign(85, "The Smelter's Rows", "They poured the walls. Some of them have not set.")
			{
				Lands = new[] { "Volcanic", "Volcanic Cave", "Volcanic Temple", "Lava Tube", "Molten Surface", "Geyser Basin", "Sulphur Flats", "Runaway Greenhouse Plain", "Sulphuric Cloud Deck", "Impact Basin", "Mountain Slope" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Keyhole, Walk = AreaWalk.Labyrinth, Below = AreaBelow.Ground, Ways = Stood, Places = 1, PlaceMost = 1, Middle = -1, Wild = 30, Loops = 3,
				Mark = AreaMark.Anvil, Fall = FallKind.Lava, Glow = new Color(1f, 0.36f, 0.08f), Stone = new Color(0.34f, 0.30f, 0.32f), Cover = new Color(0.055f, 0.05f, 0.05f), Covered = 0.4f, Cloth = new Color(0.30f, 0.06f, 0.03f),
				Works = new[] { Of(WorkKind.Falls, 2.2f, 1.2f), Of(WorkKind.Bowls, 2.2f, 1.1f), Of(WorkKind.Columns, 1.2f, 1.1f), Of(WorkKind.Chains, 1.2f, 1.2f), Of(WorkKind.Weapons, 1f), Of(WorkKind.Beams, 0.9f, 1.2f), Of(WorkKind.Teeth, 1f), Of(WorkKind.Boulders, 1f), Of(WorkKind.Slabs, 0.8f), Of(WorkKind.Lamps, 0.6f), Of(WorkKind.Crystals, 0.6f) },
				Air = new AreaAir { Under = new Color(0.62f, 0.20f, 0.05f), Over = new Color(0.46f, 0.34f, 0.32f), Ambient = new Color(0.18f, 0.13f, 0.14f), Haze = new Color(0.14f, 0.075f, 0.065f), See = 230f, Mist = new Color(0.40f, 0.14f, 0.05f), Thick = 0.12f, High = 4f, Heat = 0.6f, Motes = AreaMotes.Embers | AreaMotes.Ash },
			});
			into.Add(new AreaDesign(86, "The Drowned Passages", "At low water one may walk it. There are marks on the walls for how long that lasts, each lower than the one before.")
			{
				Lands = new[] { "Ocean", "Deep Ocean", "Abyssal Plain", "Abyss", "Coral Reef", "Coastal Water", "Rocky Coast", "Beach", "Lake", "River", "Estuary", "Wetlands", "Swamp Temple", "Underwater Canyon", "Seamount", "Subsurface Ocean Vent", "Methane Lake" },
				Hollow = AreaHollow.Dome, Plan = AreaPlan.Crescent, Walk = AreaWalk.Labyrinth, Below = AreaBelow.Water, Ways = Stood | AreaWays.Piers, Places = 1, PlaceMost = 1, Middle = -1, Wild = 35, Loops = 2,
				Mark = AreaMark.Bell, Glow = new Color(0.32f, 0.94f, 0.86f), Stone = new Color(0.58f, 0.70f, 0.72f), Cover = new Color(0.06f, 0.15f, 0.11f), Covered = 0.65f, Leaf = new Color(0.10f, 0.24f, 0.14f),
				Works = new[] { Of(AreaPieces.Coral, 2f, 1.2f), Of(WorkKind.Strands, 1.4f, 1.2f), Of(WorkKind.Falls, 1.2f), Of(AreaPieces.Wrecks, 0.6f), Of(WorkKind.Fans, 1f), Of(WorkKind.Beams, 1.2f, 1.2f), Of(WorkKind.Statues, 0.8f), Of(WorkKind.Bones, 0.8f), Of(WorkKind.Crystals, 1.2f), Of(WorkKind.Lamps, 1f), Of(WorkKind.Boulders, 0.7f) },
				Air = new AreaAir { Under = new Color(0.08f, 0.32f, 0.32f), Over = new Color(0.46f, 0.60f, 0.62f), Ambient = new Color(0.24f, 0.33f, 0.35f), Haze = new Color(0.12f, 0.20f, 0.22f), See = 250f, Mist = new Color(0.20f, 0.34f, 0.35f), Thick = 0.28f, High = 4f, Motes = AreaMotes.Bubbles | AreaMotes.Glitter },
			});
		}
	}
}
