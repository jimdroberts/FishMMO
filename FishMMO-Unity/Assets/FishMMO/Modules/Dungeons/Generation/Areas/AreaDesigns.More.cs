using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	public static partial class AreaDesigns
	{
		private const AreaWays Open = AreaWays.Isles | AreaWays.Bridges, Cut = AreaWays.Shelves | AreaWays.Bridges, Stood = Cut | AreaWays.Pillars;

		private static AreaWork Of(WorkKind kind, float much, float size = 1f) => new AreaWork(kind, much, size);
		private static AreaWork Of(AreaPiece piece, float much = 1f, float size = 1f) => new AreaWork(piece, much, size);

		static partial void AddMore(List<AreaDesign> into)
		{
			// ── Fire and stone ─────────────────────────────────────────
			into.Add(new AreaDesign(2, "Obsidian Falls", "A fall of lava froze to black glass on its way down, stairs are cut beside it, and it still glows from behind.")
			{
				Lands = new[] { "Volcanic", "Volcanic Cave", "Molten Surface", "Volcanic Temple", "Runaway Greenhouse Plain" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Crescent, Walk = AreaWalk.Switchback, Below = AreaBelow.Lava, Ways = Stood, Places = 2, PlaceMost = 1, Middle = 2, MiddleHigh = 25, Wild = 35, Loops = 2,
				Landmark = AreaPieces.StillColumn, Stone = new Color(0.20f, 0.18f, 0.24f), Glow = new Color(1f, 0.30f, 0.06f),
				Works = new[] { Of(AreaPieces.StillFalls, 1.6f, 1.2f), Of(WorkKind.Crystals, 1.2f, 1.1f), Of(WorkKind.Columns, 0.5f), Of(WorkKind.Falls, 0.6f), Of(WorkKind.Teeth, 1.2f, 1.1f), Of(WorkKind.Slabs, 0.4f), Of(WorkKind.Boulders, 1.2f), Of(WorkKind.Bowls, 0.8f), Of(WorkKind.Lamps, 0.4f) },
				Air = new AreaAir { Under = new Color(2.1f, 0.52f, 0.10f), UnderReach = 30f, Over = new Color(0.40f, 0.30f, 0.36f), Ambient = new Color(0.15f, 0.12f, 0.19f), Haze = new Color(0.10f, 0.05f, 0.075f), See = 260f, Mist = new Color(0.45f, 0.10f, 0.03f), Thick = 0.1f, High = 6f, Heat = 0.7f, Motes = AreaMotes.Embers | AreaMotes.Glitter },
			});
			into.Add(new AreaDesign(4, "Steam Organ", "Pipes of brass and mineral climb out of a boiling spring, and the whole hall breathes through them.")
			{
				Lands = new[] { "Geyser Basin", "Sulphur Flats", "Volcanic Temple", "Ice Geyser Field", "Cryovolcanic Plain", "Runaway Greenhouse Plain" },
				Hollow = AreaHollow.Shaft, Plan = AreaPlan.Horseshoe, Walk = AreaWalk.Terraces, Below = AreaBelow.Water, Ways = Stood | AreaWays.Rails, Places = 3, PlaceMost = 1, Middle = 2, MiddleHigh = 30, Wild = 30, Loops = 2,
				Moves = MoverKinds.Draft | MoverKinds.Stones, Landmark = AreaPieces.Organ, Stone = new Color(0.92f, 0.82f, 0.66f), Cover = new Color(0.44f, 0.26f, 0.06f), Covered = 0.5f, Glow = new Color(0.40f, 0.95f, 0.88f),
				Works = new[] { Of(AreaPieces.Pipes, 1.4f), Of(AreaPieces.Vents, 1.6f), Of(WorkKind.Wheels, 0.6f), Of(WorkKind.Fans, 1f), Of(AreaPieces.Stores, 0.5f), Of(WorkKind.Falls, 0.7f), Of(WorkKind.Lamps, 0.25f), Of(WorkKind.Boulders, 0.6f), Of(WorkKind.Bowls, 1.3f) },
				Air = new AreaAir { Under = new Color(0.16f, 0.52f, 0.50f), Over = new Color(0.62f, 0.52f, 0.38f), Ambient = new Color(0.24f, 0.22f, 0.18f), Haze = new Color(0.34f, 0.3f, 0.24f), See = 210f, Mist = new Color(0.52f, 0.56f, 0.52f), Thick = 0.22f, High = 7f, Heat = 0.8f, Motes = AreaMotes.Fumes },
			});
			// ── Water ──────────────────────────────────────────────────
			into.Add(new AreaDesign(14, "Lamplit Sea", "A sea under the earth with a lighthouse still burning, and boats that somebody keeps lit.")
			{
				Lands = new[] { "Rocky Coast", "Coastal Water", "Subsurface Ocean Vent", "Cave", "Estuary", "Methane Lake", "Deep Ocean" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Horseshoe, Below = AreaBelow.Water, Ways = Stood | AreaWays.Piers, Places = 5, PlaceMost = 2, Middle = 3, MiddleHigh = 12, Wild = 65, Loops = 2,
				Landmark = AreaPieces.Lighthouse, Stone = new Color(0.70f, 0.80f, 0.86f), Cover = new Color(0.05f, 0.11f, 0.08f), Covered = 0.4f, Glow = new Color(1f, 0.80f, 0.48f),
				Works = new[] { Of(AreaPieces.Boats, 2.2f), Of(AreaPieces.Wrecks, 1f), Of(WorkKind.Teeth, 1.4f, 1.3f), Of(WorkKind.Spires, 1f), Of(AreaPieces.Stores, 1.2f), Of(WorkKind.Lamps, 0.5f), Of(WorkKind.Bowls, 1f), Of(AreaPieces.Lanterns, 0.6f), Of(WorkKind.Boulders, 1f), Of(WorkKind.Tufts, 0.5f), Of(WorkKind.Falls, 0.4f) },
				Air = new AreaAir { Under = new Color(0.05f, 0.18f, 0.26f), Over = new Color(0.26f, 0.36f, 0.50f), Ambient = new Color(0.17f, 0.24f, 0.33f), Haze = new Color(0.17f, 0.25f, 0.33f), See = 240f, Mist = new Color(0.22f, 0.30f, 0.36f), Thick = 0.35f, High = 4f, Motes = AreaMotes.Dust },
			});
			into.Add(new AreaDesign(15, "Curtain Falls", "Water comes down in a ring from every edge, and behind it stands a temple that never dried.")
			{
				Lands = new[] { "Jungle Temple", "River", "Wetlands", "Alpine", "Swamp Temple" },
				Hollow = AreaHollow.Bowl, Plan = AreaPlan.Trefoil, Walk = AreaWalk.Causeway, Below = AreaBelow.Water, Ways = Stood | AreaWays.Piers, Places = 3, PlaceLeast = 1, PlaceMost = 1, Middle = 3, MiddleHigh = 15, Wild = 25, Loops = 2,
				Landmark = AreaPieces.Temple, Stone = new Color(0.72f, 0.82f, 0.72f), Cover = new Color(0.06f, 0.20f, 0.04f), Covered = 0.8f, Glow = new Color(0.52f, 0.95f, 1f), Leaf = new Color(0.11f, 0.32f, 0.08f),
				Works = new[] { Of(WorkKind.Falls, 3.6f, 1.3f), Of(WorkKind.Arcades, 0.6f), Of(WorkKind.Tufts, 1.6f, 1.2f), Of(WorkKind.Strands, 1f, 1.1f), Of(AreaPieces.Flowers, 0.7f), Of(WorkKind.Statues, 0.5f), Of(WorkKind.Slabs, 0.8f), Of(WorkKind.Beams, 1.2f, 1.2f), Of(WorkKind.Roots, 0.5f), Of(WorkKind.Boulders, 0.6f) },
				Cloth = new Color(0.55f, 0.28f, 0.48f),
				Air = new AreaAir { Under = new Color(0.10f, 0.34f, 0.36f), Over = new Color(0.70f, 0.74f, 0.58f), Ambient = new Color(0.3f, 0.34f, 0.31f), Haze = new Color(0.26f, 0.33f, 0.32f), See = 240f, Mist = new Color(0.52f, 0.62f, 0.62f), Thick = 0.28f, High = 8f, Motes = AreaMotes.Glitter | AreaMotes.Fireflies },
			});
			into.Add(new AreaDesign(17, "Leviathan's Ribs", "Something swam in here once and was too large to turn round; its bones hold up the bridges.")
			{
				Lands = new[] { "Underwater Canyon", "Beach", "Ocean", "Coral Reef", "Estuary", "Deep Ocean", "Abyssal Plain" },
				Hollow = AreaHollow.Rift, Walk = AreaWalk.Ribs, Below = AreaBelow.Water, Ways = Stood, Places = 3, PlaceMost = 1, Middle = 2, MiddleHigh = 22, Wild = 40, Loops = 2,
				Mark = AreaMark.Skull, Stone = new Color(0.60f, 0.72f, 0.72f), Cover = new Color(0.07f, 0.17f, 0.12f), Covered = 0.5f, Glow = new Color(0.30f, 0.95f, 0.78f), Leaf = new Color(0.10f, 0.22f, 0.12f),
				Works = new[] { Of(WorkKind.Beams, 0.7f, 1.3f), Of(WorkKind.Ribs, 3f, 1.5f), Of(AreaPieces.Coral, 1.6f, 1.2f), Of(WorkKind.Bones, 1.8f, 1.6f), Of(WorkKind.Strands, 0.3f, 1.2f), Of(AreaPieces.Wrecks, 0.8f), Of(WorkKind.Fans, 0.7f), Of(AreaPieces.Pods, 0.4f), Of(WorkKind.Crystals, 1.8f, 1.3f), Of(WorkKind.Lamps, 1.1f), Of(WorkKind.Falls, 0.5f) },
				Air = new AreaAir { Under = new Color(0.08f, 0.38f, 0.36f), Over = new Color(0.52f, 0.66f, 0.66f), Ambient = new Color(0.28f, 0.37f, 0.38f), Haze = new Color(0.1f, 0.16f, 0.19f), See = 300f, Mist = new Color(0.18f, 0.32f, 0.32f), Thick = 0.3f, High = 5f, Motes = AreaMotes.Bubbles | AreaMotes.Dust },
			});
			// ── Built ──────────────────────────────────────────────────
			into.Add(new AreaDesign(21, "Clockwork Deep", "Wheels as wide as market squares turn in the dark, and somebody oils them.")
			{
				Lands = new[] { "Fortress", "Castle", "Mountain Slope", "Regolith Plain" },
				Hollow = AreaHollow.Shaft, Plan = AreaPlan.Trefoil, Walk = AreaWalk.Rings, Below = AreaBelow.Abyss, Ways = Stood | AreaWays.Isles | AreaWays.Rails, Places = 4, PlaceLeast = 1, PlaceMost = 1, Middle = 2, MiddleHigh = 45, Wild = 10, Loops = 3, Form = SpaceForm.Built, Moves = MoverKinds.Ferry | MoverKinds.Riser,
				Landmark = AreaPieces.GreatGear, Glow = new Color(1f, 0.62f, 0.22f), Stone = new Color(0.80f, 0.74f, 0.66f),
				Works = new[] { Of(AreaPieces.Gears, 3f, 1.3f), Of(WorkKind.Wheels, 2f, 1.2f), Of(AreaPieces.Pipes, 0.5f), Of(WorkKind.Chains, 0.8f, 1.2f), Of(AreaPieces.Stores, 0.6f), Of(AreaPieces.Carts, 0.4f), Of(WorkKind.Lamps, 1.2f), Of(WorkKind.Bowls, 0.5f), Of(AreaPieces.Scaffolds, 0.3f) },
				Air = new AreaAir { Under = new Color(0.42f, 0.22f, 0.08f), Over = new Color(0.62f, 0.52f, 0.38f), Ambient = new Color(0.31f, 0.26f, 0.2f), Haze = new Color(0.16f, 0.13f, 0.1f), See = 260f, Mist = new Color(0.20f, 0.13f, 0.08f), Thick = 0.35f, High = 7f, Heat = 0.2f, Motes = AreaMotes.Dust | AreaMotes.Sparks },
			});
			into.Add(new AreaDesign(23, "Lantern Town", "A market hung over a gulf: rope bridges, awnings, and a lamp for everyone who ever crossed.")
			{
				Lands = new[] { "Bamboo Forest", "Karst", "Hills", "Swamp Cave" },
				Hollow = AreaHollow.Rift, Plan = AreaPlan.Snake, Walk = AreaWalk.Lattice, Below = AreaBelow.Abyss, Ways = Stood | AreaWays.Rails, Places = 5, PlaceMost = 1, Middle = 2, MiddleHigh = 50, Wild = 45, Loops = 4,
				Landmark = AreaPieces.GreatLantern, Glow = new Color(1f, 0.56f, 0.22f), Cloth = new Color(0.55f, 0.10f, 0.05f),
				Works = new[] { Of(AreaPieces.Lanterns, 3.4f), Of(AreaPieces.Stalls, 2.4f), Of(AreaPieces.Pennants, 1.4f), Of(WorkKind.Fronts, 0.55f, 0.8f), Of(AreaPieces.Stores, 1.6f), Of(AreaPieces.Scaffolds, 0.8f), Of(AreaPieces.Carts, 0.7f), Of(WorkKind.Lamps, 0.8f, 0.9f), Of(WorkKind.Urns, 0.6f), Of(WorkKind.Bowls, 1.4f) },
				Air = new AreaAir { Under = new Color(0.26f, 0.12f, 0.20f), Over = new Color(0.40f, 0.30f, 0.40f), Ambient = new Color(0.24f, 0.17f, 0.23f), Haze = new Color(0.25f, 0.14f, 0.13f), See = 190f, Mist = new Color(0.16f, 0.09f, 0.14f), Thick = 0.35f, High = 7f, Motes = AreaMotes.Fireflies | AreaMotes.Dust },
			});
			into.Add(new AreaDesign(25, "Hanging Keep", "The keep was built down from the roof, so that no army could ever stand in front of its gate.")
			{
				Lands = new[] { "Fortress", "Castle", "Alpine", "Rocky Terrain" },
				Hollow = AreaHollow.Dome, Plan = AreaPlan.Hourglass, Rise = AreaRise.Chimney, Walk = AreaWalk.Towers, Below = AreaBelow.Abyss, Ways = Stood | AreaWays.Rails, Places = 3, PlaceLeast = 1, PlaceMost = 2, Middle = 2, MiddleHigh = 60, Wild = 20, Loops = 2, Form = SpaceForm.Built,
				Landmark = AreaPieces.Keep, Glow = new Color(1f, 0.64f, 0.30f), Cloth = new Color(0.10f, 0.13f, 0.34f), Stone = new Color(0.72f, 0.75f, 0.82f),
				Works = new[] { Of(AreaPieces.Turrets, 1.8f, 1.1f), Of(WorkKind.Chains, 0.5f, 1.4f), Of(WorkKind.Banners, 1.2f, 1.2f), Of(WorkKind.Giants, 0.4f), Of(WorkKind.Statues, 0.6f), Of(WorkKind.Weapons, 0.5f), Of(AreaPieces.Stores, 0.8f), Of(WorkKind.Bowls, 1.2f), Of(WorkKind.Lamps, 0.8f), Of(WorkKind.Teeth, 0.5f) },
				Air = new AreaAir { Under = new Color(0.13f, 0.18f, 0.30f), Over = new Color(0.40f, 0.44f, 0.56f), Ambient = new Color(0.19f, 0.22f, 0.3f), Haze = new Color(0.22f, 0.26f, 0.34f), See = 260f, Mist = new Color(0.16f, 0.20f, 0.28f), Thick = 0.35f, High = 7f, Motes = AreaMotes.Dust },
			});
			// ── Ice ────────────────────────────────────────────────────
			into.Add(new AreaDesign(27, "The Caught Army", "Two armies met under a waterfall on the coldest night there ever was, and are still at it.")
			{
				Lands = new[] { "Glacier", "Ice Cave", "Permanent Ice", "Snow" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Hourglass, Rise = AreaRise.Cascade, Walk = AreaWalk.Terraces, Below = AreaBelow.Ground, Ways = Cut, Places = 1, PlaceLeast = 1, PlaceMost = 1, Middle = 3, MiddleHigh = 10, Wild = 45, Loops = 2,
				Landmark = AreaPieces.StillColumn, Glow = new Color(0.45f, 0.78f, 1f), Stone = new Color(0.72f, 0.82f, 0.94f), Cover = new Color(0.72f, 0.80f, 0.90f), Covered = 0.9f, Cloth = new Color(0.30f, 0.06f, 0.07f),
				Works = new[] { Of(AreaPieces.Caught, 2.2f), Of(AreaPieces.StillFalls, 1.6f, 1.2f), Of(AreaPieces.Icicles, 1.8f), Of(WorkKind.Weapons, 1.8f), Of(WorkKind.Banners, 0.7f), Of(WorkKind.Crystals, 0.4f), Of(WorkKind.Bones, 0.4f), Of(WorkKind.Beams, 0.8f, 1.2f), Of(WorkKind.Lamps, 0.4f), Of(WorkKind.Boulders, 0.8f) },
				Air = new AreaAir { Under = new Color(0.20f, 0.34f, 0.46f), Over = new Color(0.56f, 0.68f, 0.86f), Haze = new Color(0.12f, 0.17f, 0.23f), See = 230f, Mist = new Color(0.52f, 0.62f, 0.72f), Thick = 0.25f, High = 4f, Motes = AreaMotes.Snow | AreaMotes.Glitter },
			});
			into.Add(new AreaDesign(28, "Blue Crevasse", "The ice opened under a ship and closed again before it had fallen; the bridges are no older than last winter.")
			{
				Lands = new[] { "Ice Shelf", "Glacier", "Ice Sheet", "Tidal Fracture", "Cryovolcanic Plain" },
				Hollow = AreaHollow.Rift, Plan = AreaPlan.Fork, Walk = AreaWalk.Lattice, Below = AreaBelow.Abyss, Ways = Cut, Places = 1, PlaceMost = 1, Middle = 1, MiddleHigh = 35, Wild = 55, Loops = 4, Broken = 16, Moves = MoverKinds.Slabs,
				Landmark = AreaPieces.WedgedShip, Glow = new Color(0.22f, 0.62f, 1f), Stone = new Color(0.46f, 0.70f, 0.96f), Cover = new Color(0.70f, 0.82f, 0.94f), Covered = 0.8f,
				Works = new[] { Of(AreaPieces.Icicles, 2.4f, 1.3f), Of(AreaPieces.StillFalls, 0.8f), Of(WorkKind.Fans, 1.6f, 1.2f), Of(WorkKind.Crystals, 0.7f), Of(WorkKind.Beams, 1.4f, 1f), Of(WorkKind.Boulders, 0.9f), Of(AreaPieces.Stores, 0.3f), Of(WorkKind.Lamps, 0.4f) },
				Air = new AreaAir { Under = new Color(0.05f, 0.20f, 0.52f), Over = new Color(0.66f, 0.82f, 1f), Ambient = new Color(0.12f, 0.20f, 0.32f), Haze = new Color(0.22f, 0.42f, 0.66f), See = 190f, Mist = new Color(0.12f, 0.28f, 0.52f), Thick = 0.35f, High = 8f, Motes = AreaMotes.Snow },
			});
			into.Add(new AreaDesign(29, "Aurora Vault", "The northern lights are kept in here, over black water, between columns of ice that hum.")
			{
				Lands = new[] { "Ice Palace", "Tundra", "Ice Ruin", "Nitrogen Ice Field", "Methane Lake" },
				Hollow = AreaHollow.Dome, Plan = AreaPlan.Columns, Walk = AreaWalk.Causeway, Below = AreaBelow.Water, Ways = Stood | AreaWays.Isles, Places = 5, PlaceMost = 1, Middle = 2, MiddleHigh = 30, Wild = 15, Loops = 2,
				Mark = AreaMark.Crystal, Glow = new Color(0.30f, 1f, 0.70f), Stone = new Color(0.60f, 0.70f, 0.88f), Cover = new Color(0.58f, 0.68f, 0.84f), Covered = 0.7f,
				Works = new[] { Of(AreaPieces.Aurora, 3.4f, 1.6f), Of(WorkKind.Giants, 1.2f), Of(AreaPieces.Icicles, 1.2f), Of(WorkKind.Crystals, 1f), Of(WorkKind.Obelisks, 0.8f), Of(WorkKind.Hoops, 0.3f), Of(WorkKind.Boulders, 0.5f), Of(AreaPieces.StillFalls, 0.5f) },
				Air = new AreaAir { Under = new Color(0.08f, 0.30f, 0.32f), Over = new Color(0.30f, 0.56f, 0.62f), Ambient = new Color(0.17f, 0.24f, 0.34f), Haze = new Color(0.08f, 0.15f, 0.24f), See = 260f, Mist = new Color(0.12f, 0.26f, 0.30f), Thick = 0.2f, High = 4f, Motes = AreaMotes.Snow | AreaMotes.Sparks },
			});
			// ── What lives ─────────────────────────────────────────────
			into.Add(new AreaDesign(31, "Glowcap Forest", "Mushrooms as tall as towers, and under each cap an evening of its own.")
			{
				Lands = new[] { "Swamp Cave", "Cave", "Swamp", "Forest", "Swamp Ruins", "Peat Bog" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Beads, Rise = AreaRise.Cascade, Below = AreaBelow.Ground, Ways = Stood, Places = 3, PlaceMost = 2, Middle = 2, MiddleHigh = 25, Wild = 65, Loops = 2,
				Moves = MoverKinds.Draft | MoverKinds.Riser, Landmark = AreaPieces.GreatCap, Glow = new Color(0.34f, 0.72f, 1f), Stone = new Color(0.62f, 0.60f, 0.74f), Cover = new Color(0.05f, 0.14f, 0.13f), Covered = 0.8f, Leaf = new Color(0.08f, 0.24f, 0.22f), Cloth = new Color(0.40f, 0.14f, 0.52f),
				Works = new[] { Of(WorkKind.Beams, 0.4f, 1.2f), Of(AreaPieces.Caps, 1.6f, 1.1f), Of(AreaPieces.TallCaps, 2.6f, 1.3f), Of(WorkKind.Tufts, 1.8f, 1.2f), Of(AreaPieces.Flowers, 0.8f), Of(AreaPieces.Pods, 0.6f), Of(WorkKind.Strands, 0.4f, 1.2f), Of(WorkKind.Roots, 0.4f), Of(WorkKind.Teeth, 0.6f), Of(WorkKind.Boulders, 0.8f), Of(WorkKind.Falls, 0.3f) },
				Air = new AreaAir { Under = new Color(0.12f, 0.30f, 0.46f), Over = new Color(0.36f, 0.30f, 0.56f), Ambient = new Color(0.26f, 0.31f, 0.45f), Haze = new Color(0.17f, 0.24f, 0.4f), See = 230f, Mist = new Color(0.14f, 0.24f, 0.36f), Thick = 0.25f, High = 5f, Motes = AreaMotes.Spores | AreaMotes.Fireflies },
			});
			into.Add(new AreaDesign(32, "The Hive", "Wax and amber from wall to wall, warm to the hand, with a hum one feels before one hears it.")
			{
				Lands = new[] { "Savanna", "Scrubland", "Grassland", "Badlands", "Sulphuric Cloud Deck", "Plains" },
				Hollow = AreaHollow.Shaft, Plan = AreaPlan.Eight, Rise = AreaRise.Waist, Walk = AreaWalk.Galleries, Below = AreaBelow.Abyss, Ways = Stood | AreaWays.Isles, Places = 4, PlaceMost = 1, Middle = 2, MiddleHigh = 40, Wild = 40, Loops = 3,
				Landmark = AreaPieces.Hive, Glow = new Color(1f, 0.60f, 0.15f), Stone = new Color(0.86f, 0.60f, 0.28f), Cover = new Color(0.36f, 0.20f, 0.04f), Covered = 0.5f,
				Works = new[] { Of(AreaPieces.Comb, 1.5f), Of(AreaPieces.Eggs, 1.6f, 1.2f), Of(AreaPieces.Pods, 0.8f), Of(AreaPieces.StillFalls, 0.6f), Of(AreaPieces.Cocoons, 0.4f), Of(WorkKind.Teeth, 0.8f), Of(WorkKind.Boulders, 0.4f), Of(WorkKind.Beams, 0.4f) },
				Air = new AreaAir { Under = new Color(0.56f, 0.28f, 0.06f), Over = new Color(0.66f, 0.44f, 0.18f), Ambient = new Color(0.24f, 0.15f, 0.07f), Haze = new Color(0.36f, 0.20f, 0.07f), See = 170f, Mist = new Color(0.32f, 0.17f, 0.05f), Thick = 0.35f, High = 7f, Heat = 0.2f, Motes = AreaMotes.Spores | AreaMotes.Dust },
			});
			into.Add(new AreaDesign(33, "Silk Gallery", "Every bridge here was spun, not built, and something at the middle feels each step.")
			{
				Lands = new[] { "Cave", "Jungle Ruins", "Woodland", "Mangrove", "Swamp Ruins", "Swamp Temple" },
				Hollow = AreaHollow.Shaft, Plan = AreaPlan.Star, Walk = AreaWalk.Rings, Below = AreaBelow.Abyss, Ways = Cut | AreaWays.Isles, Places = 3, PlaceMost = 1, Middle = 2, MiddleHigh = 30, Wild = 60, Loops = 4, Broken = 10,
				Landmark = AreaPieces.Weaver, Glow = new Color(0.66f, 0.95f, 0.34f), Stone = new Color(0.56f, 0.56f, 0.58f), Cover = new Color(0.34f, 0.35f, 0.34f), Covered = 0.45f,
				Works = new[] { Of(AreaPieces.Webs, 12f, 1.3f), Of(AreaPieces.Cocoons, 2.4f, 1.1f), Of(AreaPieces.Eggs, 1.4f), Of(WorkKind.Bones, 1.4f), Of(WorkKind.Teeth, 1f), Of(WorkKind.Weapons, 0.3f), Of(WorkKind.Fungi, 0.6f), Of(WorkKind.Boulders, 0.7f), Of(WorkKind.Beams, 0.5f) },
				Air = new AreaAir { Under = new Color(0.12f, 0.20f, 0.10f), Over = new Color(0.62f, 0.66f, 0.62f), Ambient = new Color(0.29f, 0.31f, 0.3f), Haze = new Color(0.15f, 0.17f, 0.17f), See = 260f, Mist = new Color(0.14f, 0.18f, 0.13f), Thick = 0.4f, High = 7f, Motes = AreaMotes.Dust },
			});
			into.Add(new AreaDesign(34, "Sleeping Titan", "These are not caves. It has not noticed anyone yet.")
			{
				Lands = new[] { "Wasteland", "Badlands", "Crater", "Tholin Plain", "Peat Bog", "Radiation Plain" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Beads, Below = AreaBelow.Blight, Ways = Cut, Places = 2, PlaceMost = 1, Middle = 2, MiddleHigh = 30, Wild = 80, Loops = 2,
				Landmark = AreaPieces.Heart, Glow = new Color(1f, 0.26f, 0.20f), Stone = new Color(0.74f, 0.32f, 0.28f), Cover = new Color(0.22f, 0.05f, 0.05f), Covered = 0.6f,
				Works = new[] { Of(AreaPieces.Sinews, 2.6f, 1.2f), Of(WorkKind.Ribs, 1.8f, 1.4f), Of(AreaPieces.Pods, 1.6f, 1.1f), Of(AreaPieces.Eggs, 0.4f), Of(WorkKind.Bones, 0.8f), Of(WorkKind.Teeth, 0.7f), Of(WorkKind.Falls, 0.6f), Of(WorkKind.Weapons, 0.2f) },
				Rubble = 0.4f,
				Air = new AreaAir { Under = new Color(0.62f, 0.20f, 0.10f), Over = new Color(0.66f, 0.42f, 0.38f), Ambient = new Color(0.3f, 0.21f, 0.22f), Haze = new Color(0.13f, 0.07f, 0.08f), See = 270f, Mist = new Color(0.36f, 0.12f, 0.08f), Thick = 0.35f, High = 6f, Heat = 0.4f, Motes = AreaMotes.Spores | AreaMotes.Fumes },
			});
			into.Add(new AreaDesign(37, "Dragon's Hoard", "A hill of gold, and the marks of whoever has slept on it for a thousand years.")
			{
				Lands = new[] { "Mountain Slope", "Alpine", "Volcanic Cave", "Scree" },
				Hollow = AreaHollow.Dome, Plan = AreaPlan.Keyhole, Walk = AreaWalk.Switchback, Below = AreaBelow.Ground, Ways = Cut, Places = 1, PlaceMost = 1, Middle = 3, MiddleHigh = 6, Wild = 50, Loops = 2,
				Landmark = AreaPieces.Hoard, Glow = new Color(1f, 0.74f, 0.30f), Stone = new Color(0.72f, 0.62f, 0.54f),
				Works = new[] { Of(WorkKind.Gold, 2.6f, 1.3f), Of(AreaPieces.Nests, 1.6f, 1.2f), Of(WorkKind.Bones, 1.6f, 1.4f), Of(WorkKind.Weapons, 1f), Of(AreaPieces.Stores, 0.8f), Of(WorkKind.Beams, 1.2f, 1.3f), Of(WorkKind.Teeth, 1f, 1.2f), Of(WorkKind.Bowls, 1f), Of(WorkKind.Statues, 0.3f), Of(WorkKind.Boulders, 1f), Of(WorkKind.Banners, 0.3f) },
				Air = new AreaAir { Under = new Color(0.36f, 0.22f, 0.08f), Over = new Color(0.86f, 0.64f, 0.34f), Ambient = new Color(0.2f, 0.16f, 0.12f), Haze = new Color(0.34f, 0.24f, 0.14f), See = 200f, Mist = new Color(0.30f, 0.20f, 0.10f), Thick = 0.12f, High = 4f, Heat = 0.25f, Motes = AreaMotes.Glitter | AreaMotes.Embers },
			});
			// ── Strange ────────────────────────────────────────────────
			into.Add(new AreaDesign(38, "The Geode", "One steps through a crack in a plain stone and stands inside a jewel.")
			{
				Lands = new[] { "Karst", "Impact Basin", "Cave", "Rille", "Radiation Plain" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Star, Below = AreaBelow.Water, Ways = Stood, Places = 4, PlaceMost = 1, Middle = 2, MiddleHigh = 30, Wild = 30, Loops = 2,
				Mark = AreaMark.Crystal, Glow = new Color(0.78f, 0.36f, 1f), Stone = new Color(0.58f, 0.44f, 0.74f), Cover = new Color(0.40f, 0.26f, 0.52f), Covered = 0.4f,
				Works = new[] { Of(WorkKind.Crystals, 5f, 1.7f), Of(WorkKind.Beams, 1.4f), Of(WorkKind.Adrift, 0.4f), Of(WorkKind.Fans, 0.8f), Of(WorkKind.Teeth, 0.5f), Of(WorkKind.Boulders, 0.6f), Of(WorkKind.Lamps, 0.3f) },
				Air = new AreaAir { Under = new Color(0.34f, 0.18f, 0.56f), Over = new Color(0.62f, 0.50f, 0.80f), Ambient = new Color(0.14f, 0.10f, 0.20f), Haze = new Color(0.30f, 0.20f, 0.42f), See = 210f, Mist = new Color(0.30f, 0.18f, 0.44f), Thick = 0.2f, High = 4f, Motes = AreaMotes.Glitter | AreaMotes.Sparks },
			});
			into.Add(new AreaDesign(76, "Salt Cathedral", "Miners cut a church out of the salt while they dug, down to the candles.")
			{
				Lands = new[] { "Salt Flat", "Dust Sea", "Steppe", "Desert" },
				Hollow = AreaHollow.Hall, Plan = AreaPlan.Cross, Walk = AreaWalk.Galleries, Below = AreaBelow.Water, Ways = Stood | AreaWays.Piers | AreaWays.Rails, Places = 2, PlaceLeast = 1, PlaceMost = 1, Middle = 2, MiddleHigh = 18, Wild = 0, Loops = 3, Form = SpaceForm.Built,
				Landmark = AreaPieces.Chandelier, Glow = new Color(1f, 0.80f, 0.72f), Stone = new Color(1f, 0.90f, 0.86f), Cover = new Color(0.80f, 0.72f, 0.70f), Covered = 0.6f, Cloth = new Color(0.44f, 0.36f, 0.30f),
				Works = new[] { Of(AreaPieces.Salt, 2.4f, 1.2f), Of(WorkKind.Giants, 1.2f), Of(WorkKind.Arcades, 1.2f), Of(WorkKind.Candles, 2f), Of(WorkKind.Statues, 0.9f), Of(WorkKind.Fans, 0.6f), Of(AreaPieces.Scaffolds, 0.5f), Of(AreaPieces.Carts, 0.6f), Of(AreaPieces.Icicles, 0.5f), Of(WorkKind.Lamps, 0.7f) },
				Air = new AreaAir { Under = new Color(0.36f, 0.30f, 0.30f), Over = new Color(0.72f, 0.60f, 0.52f), Haze = new Color(0.56f, 0.46f, 0.42f), See = 170f, Mist = new Color(0.46f, 0.38f, 0.36f), Thick = 0.15f, High = 3f, Motes = AreaMotes.Glitter | AreaMotes.Dust },
			});
			into.Add(new AreaDesign(77, "Petrified Forest", "A wood that turned to stone between one breath and the next; the leaves lie where they fell, and ring.")
			{
				Lands = new[] { "Badlands", "Forest Ruins", "Taiga", "High Desert" },
				Hollow = AreaHollow.Cavern, Plan = AreaPlan.Horseshoe, Rise = AreaRise.Cascade, Below = AreaBelow.Ground, Ways = Stood, Places = 2, PlaceMost = 2, Middle = 2, MiddleHigh = 20, Wild = 55, Loops = 2,
				Landmark = AreaPieces.StoneMother, Glow = new Color(0.50f, 1f, 0.86f), Stone = new Color(0.80f, 0.70f, 0.62f), Leaf = new Color(0.26f, 0.22f, 0.17f), Cloth = new Color(0.40f, 0.28f, 0.16f),
				Works = new[] { Of(AreaPieces.StoneTrees, 2.6f, 1.2f), Of(WorkKind.Roots, 1.2f, 1.2f), Of(WorkKind.Crystals, 0.6f), Of(WorkKind.Tufts, 1f), Of(WorkKind.Slabs, 0.4f), Of(WorkKind.Beams, 1.4f, 1.2f), Of(WorkKind.Boulders, 1.2f), Of(WorkKind.Bones, 0.4f), Of(WorkKind.Falls, 0.3f) },
				Air = new AreaAir { Under = new Color(0.22f, 0.26f, 0.24f), Over = new Color(0.72f, 0.66f, 0.54f), Haze = new Color(0.44f, 0.42f, 0.37f), See = 170f, Mist = new Color(0.40f, 0.40f, 0.36f), Thick = 0.35f, High = 4f, Motes = AreaMotes.Leaves | AreaMotes.Dust },
			});
			into.Add(new AreaDesign(78, "Sunken Colosseum", "The tiers are full of water up to the good seats, and the last sword is still where it was thrown down.")
			{
				Lands = new[] { "Coastal Water", "Oasis", "Marble Palace", "Seamount" },
				Hollow = AreaHollow.Bowl, Walk = AreaWalk.Galleries, Below = AreaBelow.Water, Ways = Stood | AreaWays.Piers | AreaWays.Rails, Places = 1, PlaceLeast = 1, PlaceMost = 2, Middle = 3, MiddleHigh = 8, Wild = 0, Loops = 4, Form = SpaceForm.Built,
				Mark = AreaMark.Sword, Glow = new Color(0.46f, 0.90f, 1f), Stone = new Color(0.88f, 0.86f, 0.76f), Cover = new Color(0.10f, 0.17f, 0.08f), Covered = 0.5f, Cloth = new Color(0.42f, 0.06f, 0.05f),
				Works = new[] { Of(WorkKind.Arcades, 2f), Of(WorkKind.Statues, 1.2f, 1.2f), Of(WorkKind.Banners, 1.2f, 1.2f), Of(WorkKind.Weapons, 1f), Of(AreaPieces.Pennants, 0.8f), Of(WorkKind.Slabs, 1.2f), Of(WorkKind.Falls, 0.9f), Of(WorkKind.Beams, 1.2f, 1.3f), Of(WorkKind.Cages, 0.5f), Of(WorkKind.Bowls, 1f), Of(WorkKind.Tufts, 0.6f), Of(AreaPieces.Coral, 0.4f) },
				Air = new AreaAir { Under = new Color(0.10f, 0.32f, 0.38f), Over = new Color(0.82f, 0.72f, 0.52f), Haze = new Color(0.50f, 0.54f, 0.52f), See = 190f, Mist = new Color(0.34f, 0.44f, 0.46f), Thick = 0.2f, High = 3f, Motes = AreaMotes.Dust | AreaMotes.Glitter },
			});
			into.Add(new AreaDesign(79, "Giants' Kitchen", "Pots a village would fit in, one of them on the fire, and everything within reach of somebody very tall.")
			{
				Lands = new[] { "Hills", "Farmland", "Castle", "Mountain Slope", "Plains" },
				Hollow = AreaHollow.Hall, Plan = AreaPlan.Ell, Walk = AreaWalk.Floors, Below = AreaBelow.Ground, Ways = Cut | AreaWays.Pillars, Places = 2, PlaceLeast = 1, PlaceMost = 2, Middle = 2, MiddleHigh = 25, Wild = 5, Loops = 3, Form = SpaceForm.Built,
				Landmark = AreaPieces.Cauldron, Glow = new Color(0.62f, 1f, 0.26f), Stone = new Color(0.82f, 0.70f, 0.56f), Cloth = new Color(0.36f, 0.24f, 0.10f),
				Works = new[] { Of(WorkKind.Beams, 1.6f, 1.5f), Of(AreaPieces.Utensils, 3f, 1.6f), Of(AreaPieces.Stores, 2.4f, 2.2f), Of(WorkKind.Urns, 1.4f, 2.2f), Of(WorkKind.Shelves, 0.7f, 1.4f), Of(WorkKind.Bones, 1.8f, 2f), Of(WorkKind.Cages, 1f, 1.2f), Of(AreaPieces.Carts, 0.4f, 1.3f), Of(WorkKind.Bowls, 2.4f, 1.6f), Of(WorkKind.Lamps, 1.2f, 1.3f), Of(WorkKind.Chains, 0.6f) },
				Air = new AreaAir { Under = new Color(0.34f, 0.18f, 0.07f), Over = new Color(0.95f, 0.72f, 0.46f), Ambient = new Color(0.34f, 0.27f, 0.2f), Haze = new Color(0.13f, 0.105f, 0.085f), See = 300f, Mist = new Color(0.30f, 0.24f, 0.15f), Thick = 0.15f, High = 4f, Heat = 0.4f, Motes = AreaMotes.Fumes | AreaMotes.Embers },
			});
			into.Add(new AreaDesign(80, "The Bell Deep", "Bells hang all the way down, the largest at the bottom, and nobody has ever heard that one twice.")
			{
				Lands = new[] { "Alpine Meadow", "Castle", "Valley", "Mountain Slope" },
				Hollow = AreaHollow.Shaft, Walk = AreaWalk.Spiral, Below = AreaBelow.Abyss, Ways = Stood | AreaWays.Isles | AreaWays.Rails, Places = 4, PlaceMost = 1, Middle = 2, MiddleHigh = 35, Wild = 20, Loops = 3,
				Mark = AreaMark.Bell, Glow = new Color(1f, 0.82f, 0.50f), Stone = new Color(0.62f, 0.74f, 0.72f), Cover = new Color(0.10f, 0.16f, 0.13f), Covered = 0.5f, Cloth = new Color(0.12f, 0.28f, 0.26f),
				Works = new[] { Of(AreaPieces.Bells, 3.2f, 1.2f), Of(WorkKind.Chains, 1f, 1.1f), Of(WorkKind.Drapes, 0.2f, 0.8f), Of(WorkKind.Obelisks, 0.6f), Of(WorkKind.Candles, 1.6f), Of(WorkKind.Statues, 0.6f), Of(WorkKind.Arcades, 0.4f), Of(WorkKind.Lamps, 0.8f), Of(WorkKind.Beams, 0.6f, 1.1f), Of(WorkKind.Boulders, 0.4f) },
				Air = new AreaAir { Under = new Color(0.16f, 0.26f, 0.28f), Over = new Color(0.52f, 0.52f, 0.44f), Ambient = new Color(0.27f, 0.31f, 0.31f), Haze = new Color(0.25f, 0.32f, 0.32f), See = 270f, Mist = new Color(0.18f, 0.27f, 0.27f), Thick = 0.28f, High = 8f, Motes = AreaMotes.Dust | AreaMotes.Sparks },
			});
		}
	}
}
