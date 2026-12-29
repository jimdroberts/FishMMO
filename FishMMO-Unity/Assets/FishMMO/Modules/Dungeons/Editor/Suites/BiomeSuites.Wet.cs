#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Jungle, swamp and tidal ground.</summary>
	public static partial class BiomeSuites
	{
		private static void Wet(List<BiomeSuite> to)
		{
			Add(to, "Jungle", "Red earth, red walls and green over all of it.", "serpentfolk, catfolk, poison frogfolk")
				.Land("r:Laterite", "r:Charnockite", "g:JungleFloorBronze", "g:SoilRedForest", "g:PathRootTrail")
				.Masonry("Plaster#A8502A", "Fieldstone#9A5A36", "Earth#A8603A", "Timber#5A3A24")
				.Built("Earth Palace", "Polished red walls with animals pressed into them.", KitShape.Adobe, SuiteAir.Growing(0.2f), 0.4f, "Roots, Moss", "Chapel, Armoury, Store, Den", "None", "FFBC74")
				.Cave("Buttress Roots", "The space inside a tree's feet, going on much too far.", KitShape.Wood, SuiteAir.Growing(0.45f), 0.25f, "Roots, Roots, Roots, Mushrooms", "Den")
				.Open("River Ravine", "Moss, ferns, falling water, noise.", KitShape.Usual, SuiteAir.Leaves("5A8A34", 0.2f).Hazy("8AA88C", 60f).Misty("A8C4A8", 0.35f, 1.2f), 0.35f, "Moss, Moss, Roots", "Tomb, Tomb, Den")
				.Preset("Leopard King's House", "Courts within courts; the leopards are not decoration.", "halls 14 8 4, court, loops 5, traps 0.35, champions 3", "built 65, open 35 middle; 5", "catfolk, serpentfolk > catfolk", "Chapel, Chapel, Armoury")
				.Preset("Inside the Fig", "It strangled a tree, then a temple, then a hill.", "climb 14 11 10, cavern, traps 0.1, scale 0.8, loops 5, vistas 6", "cave 90, open 10 high; 1", "giant spider, wasp swarm > spider queen")
				.Preset("Gorge Path", "Along the wet ledge, behind the fall, across the rope.", "rift 11 6 7, rift, traps 0.4, vistas 13, holes 4, boss 6.3", "open 60, cave 40; 7", "poison frogfolk, serpentfolk > wyvern");

			Add(to, "Jungle Ruins", "A capital with trees in its throne room.", "serpentfolk, skeleton, giant spider")
				.Land("r:Gneiss", "g:Rock*98A48C", "g:JungleFloor", "g:Moss", "g:PathMud")
				.Masonry("Stone#8E8A76+Mossy", "g:Flagstone*C4C8AC", "Monolith#6A8A5A", "Timber#5A4632")
				.Built("Strangled Halls", "Roots thicker than the pillars are doing the pillars' work.", KitShape.Temple, SuiteAir.Growing(0.35f), 0.9f, "Roots, Roots, Moss, Moss", "Library, Armoury, Chapel, Study", "Mossy")
				.Cave("Swallowed Street", "A lane under a roof of roots; the doors on it still have numbers.", KitShape.Wood, SuiteAir.Growing(0.5f), 0.7f, "Roots, Mushrooms, Moss", "Barracks").Face(DungeonSurface.Trim, "Stone#8E8A76+Mossy")
				.Open("Tree-Broken Plaza", "Paving heaved into waves, a stair that ends in leaves.", KitShape.Usual, SuiteAir.Leaves("6A9A3A", 0.25f).Misty("98B498", 0.4f, 1.4f), 0.95f, "Roots, Moss, Stones").Face(DungeonSurface.Trim, "Monolith#6A8A5A")
				.Preset("The Green Capital", "Palace, plaza, archive; and the trees have a say in all of it.", "ruin 16 10 7, court, vistas 13, holes 6, champions 3, boss 3.5", "built 50, open 30, cave 20 deep; 9", "serpentfolk, giant spider > hydra", "Library, Library, Chapel")
				.Preset("Ball Court", "The rules are carved on the wall. So are the losers.", "grounds 8 4 4, monument, up, scale 1.5, champions 2, vistas 6, loops 2", "open 65, built 35 end; 2", "skeleton, catfolk > minotaur", "Armoury, Chapel")
				.Preset("Numbered Doors", "Every house in the lane is somebody's nest now.", "warren 10 12 3, undercroft, holes 0, traps 0.35, loops 6", "cave 85, built 15 end; 1", "giant spider, spiderkin > spider queen", "Store, Study");

			Add(to, "Jungle Temple", "A stepped pyramid and the older one inside it.", "serpentfolk, lizardfolk, mummy")
				.Land("r:Limestone", "g:Rock*A8AC90", "g:JungleFloor", "g:Mud", "g:PathMud")
				.Masonry("Stone#C8BEA6", "g:Flagstone*D8CCA8", "Monolith#8A4A34", "Timber#6A3A24")
				.Built("Serpent Pyramid", "Painted plaster over limestone, narrow corbelled ways, a stair at every turn.", KitShape.Temple, SuiteAir.Growing(0.12f), 0.35f, "Moss, Bones", "Chapel, Tomb, Library, Chapel", "Mossy", "FFB060")
				.Cave("Sacred Well", "Pale rock, black water, gold thrown in for luck.", KitShape.Karst, SuiteAir.Damp(0.85f).Misty("88B0A8", 0.45f, 0.7f), 0.25f, "Dripstone, Dripstone, Roots, Bones", "Chapel, Ossuary")
				.Open("Pyramid Steps", "Out on the terraces above the leaves, in the sun, in full view.", KitShape.Usual, SuiteAir.Leaves("7AA044", 0.12f).Misty("A8C0A4", 0.25f, 1f), 0.45f, "Moss, Moss, Stones", "Chapel").Face(DungeonSurface.Wall, "Stone#C8BEA6+Mossy").Face(DungeonSurface.Floor, "g:Flagstone*C8C49C")
				.Preset("The Pyramid Inside", "Each king built over the last one's. Go in through five kings.", "vault 15 6 10, monument, up, traps 0.9, secrets 6, scale 0.8", "built 100", "serpentfolk, mummy > naga", "Chapel, Tomb, Library")
				.Preset("Steps of the Sun", "Up the outside, with everyone watching.", "climb 13 2 9, monument, champions 3, holes 0, traps 0.5, vistas 16, secrets 0", "open 70, built 30 end; 5", "lizardfolk, serpentfolk > chimera")
				.Preset("Gold for the Rain", "What they threw into the well did not all sink.", "cavern 11 5 7, drowned, holes 5, scale 1.2, secrets 5, traps 0.2", "built 20 start, cave 80; 1", "eelfolk, lizardfolk > giant serpent", "Ossuary, Chapel");

			Add(to, "Mangrove", "Coral-stone towns between tide and root.", "crabfolk, lizardfolk, sea troll")
				.Land("r:CoralRag", "g:RagCliffNotched", "g:MudMkokoBrown", "g:MudFiddlerFlat", "g:PathMudPoleWalk")
				.Masonry("Stone#8E8A7E", "Plaster#DCD4C0", "Stone#D8CFB4", "Timber#6A3A24")
				.Built("Coral-Stone House", "Lime floors, carved niches, tide marks up to the third shelf.", KitShape.Coral, SuiteAir.Damp(0.55f), 0.55f, "Roots, Coral, Driftwood", "Store, Library, Chapel, Den", "Algae", "FFCA88").Shapes(KitShape.Usual, KitShape.Usual, KitShape.Usual)
				.Cave("Among the Stilts", "Under the trees at low water: legs, arches, mud, clicking.", KitShape.Wood, SuiteAir.Mire("748468", 0.4f), 0.3f, "Roots, Roots, Driftwood, Moss")
				.Open("Low Tide", "Ribbed mud and pencil roots, and a line on the rag to say how long is left.", KitShape.Coral, SuiteAir.Mire("98A890", 0.25f), 0.35f, "Roots, Driftwood, Coral")
				.Preset("Before the Water Comes Back", "Six hours, says the line on the wall.", "gauntlet 10 4 3, drowned, champions 2, traps 0.3, locks 1, loops 3, scale 1.1, boss 2.9", "open 45, cave 55; 6", "crabfolk, giant crab > sea troll")
				.Preset("House of the Pilots", "They knew every channel. They still charge for it.", "sprawl 10 9 6, works, shortcuts 1, holes 5, vistas 6, traps 0.4", "built 75, cave 25 start; 2", "drowned one, human > sea hag", "Library, Store, Chapel")
				.Preset("The Brood Channels", "The roots get closer together. So do the eggs.", "warren 12 4 4, cavern, holes 1, champions 4, secrets 0, boss 3.5", "cave 100", "giant crab, lizardfolk > hydra");

			Add(to, "Swamp", "Black water, leaning walls, lights that are not lamps.", "bog goblin, frogfolk, hag")
				.Land("r:Mudstone*A8AC98", "g:Soil*8A9078", "g:Mud", "g:Peat", "g:PathMud")
				.Masonry("Timber#3A3024", "Timber#4A3A2A", "Log#5A3A24", "Timber#3A3024")
				.Built("Stilt Warren", "Plank rooms on posts, lashed, patched, dripping at both ends.", KitShape.Wood, SuiteAir.Mire("6E7C58", 0.5f), 0.7f, "Moss, Roots, Driftwood", "Den, Store, Den, Study", "Algae", "D8F080")
				.Cave("Sucking Holes", "Tunnels in mud, kept open by something pushing through them.", KitShape.Wood, SuiteAir.Mire("5E6A44", 0.6f), 0.45f, "Roots, Bones, Mushrooms", "Ossuary, Den")
				.Open("Black Pools", "Cypress knees and water like polished slate.", KitShape.Wood, SuiteAir.Mire("7C8A66", 0.65f).And(DungeonMotes.Fireflies(0.12f)), 0.4f, "Moss, Roots, Driftwood")
				.Preset("Hag's Larder", "Jars on jars. Some of them knock back.", "crypt 7 6 3, undercroft, secrets 4, holes 0, traps 0.5, loops 1", "open 30 start, built 70; 1", "hag, boggart > hag", "Store, Study, Study")
				.Preset("Goblin Causeway", "Three villages on one row of posts, all at war.", "sprawl 12 8 4, works, vistas 3, champions 4, locks 2, traps 0.45, boss 2.9", "built 70, open 30; 6", "bog goblin, frogfolk > bog troll", "Barracks, Barracks, Den")
				.Preset("What the Mud Keeps", "It gives back a little at a time.", "descent 10 5 6, drowned, holes 8, locks 0, secrets 3, traps 0.05", "cave 80, open 20 start; 1", "bog mummy, marsh leech > mire shambler");

			Add(to, "Swamp Cave", "Limestone the swamp drains into and does not always leave.", "troglodyte, giant toad, ooze")
				.Land("r:Furrow*A8B490", "g:LimestoneFurrowShelf*C0C898", "g:Mud", "g:Moss", "g:PathMud")
				.Masonry("Fieldstone#5A5E50+Algae", "g:Flagstone*98A088", "Timber#3A3024", "Timber#3A3024")
				.Built("Drowned Shrine", "Somebody paved a cave and prayed in it, until the water rose to listen.", KitShape.Rough, SuiteAir.Damp(0.75f).Misty("788C68", 0.45f, 0.8f), 0.75f, "Moss, Moss, Dripstone", "Chapel, Tomb, Library", "Algae", "C8E890").Shapes(KitShape.Rough, KitShape.Rough, KitShape.Wood)
				.Cave("Slime Curtains", "Green dripstone, soft where it ought to be hard.", KitShape.Karst, SuiteAir.Mire("6C8450", 0.4f).And(DungeonMotes.Spores(0.3f)), 0.3f, "Dripstone, Dripstone, Moss, Mushrooms")
				.Open("Flooded Sink", "A roofless pit with a mat of weed for a floor; most of it bears weight.", KitShape.Karst, SuiteAir.Mire("8A9C70", 0.5f), 0.5f, "Moss, Roots, Driftwood")
				.Preset("Toad Mother", "Down where it is warm and wet, and everything looks up.", "cavern 10 5 6, cavern, loops 2, champions 2, holes 6, secrets 2", "cave 85, open 15 start; 1", "giant toad, frogfolk > giant toad")
				.Preset("The Listening Water", "The shrine goes on below the surface. So do the hymns.", "sanctum 10 5 6, drowned, down, holes 3, secrets 6, champions 1", "built 75, cave 25 end; 1", "drowned one, siren > sea hag", "Chapel, Tomb")
				.Preset("Slow Drain", "Whatever goes down the swamp ends up here, and then gets hungry.", "maze 14 4 7, rift, loops 7, holes 5, secrets 2, traps 0.15", "cave 65, built 15 middle, open 20 end; 4", "ooze, slime, troglodyte > slime king");

			Add(to, "Swamp Ruins", "A drowned town: roofs, chimneys and the tops of doors.", "drowned one, bog mummy, zombie")
				.Land("r:Till*B0B098", "g:Soil*98A088", "g:Mud", "g:Mud*A8B090", "g:PathMud")
				.Masonry("Stone#646A5C+Algae", "g:Flagstone*8A9478", "Timber#3A3024", "Timber#3A3024")
				.Built("Sunken Quarter", "Upstairs rooms are ground floor now, and lean.", KitShape.Usual, SuiteAir.Damp(0.65f).Misty("7A8C6C", 0.55f, 0.9f), 0.95f, "Moss, Driftwood, Roots", "Study, Store, Library, Den", "Algae", "D8E8A0")
				.Cave("Flooded Cellars", "Brick, then mud, then brick again, then no more brick.", KitShape.Wood, SuiteAir.Mire("5E7050", 0.55f), 0.8f, "Roots, Bones, Moss", "Store, Tomb")
				.Open("Roof-High Mud", "A street seen from the gutters.", KitShape.Usual, SuiteAir.Mire("8A9880", 0.7f), 0.9f, "Driftwood, Stones, Moss").Face(DungeonSurface.Wall, "Stone#646A5C+Algae")
				.Preset("High Water", "In at the attic, down as far as there is air.", "descent 11 10 7, drowned, vistas 3, holes 4, ruin 0.95, traps 0.15", "built 75, cave 25 end; 2", "drowned one, zombie > water elemental", "Study, Library, Store")
				.Preset("Roofs of the Lower Town", "Ridge to ridge; the streets belong to someone else.", "ruin 10 5 6, court, up, vistas 14, holes 8, champions 2", "open 55, built 45; 7", "carrion crow, zombie > bog wyrm")
				.Preset("The Ferryman's Round", "He calls at every house, still, for whoever is ready.", "grounds 14 7 3, rift, loops 2, champions 1, secrets 5, locks 3, scale 1.1", "open 60, built 40 middle; 4", "bog mummy, lantern ghost > revenant", "Den, Tomb");

			Add(to, "Swamp Temple", "A temple to something that likes the damp.", "lizardfolk, bog goblin, naga")
				.Land("r:Limestone*B8C4A0", "r:Greenstone*A8B490", "g:Mud", "g:Moss", "g:PathMud")
				.Masonry("Monolith#7A8A7A+Algae", "g:Flagstone*A0AC88", "Monolith#6A8A5A", "Timber#3A5A3A")
				.Built("Coiled Temple", "Rounded green blocks, spiral after spiral, slick with weed.", KitShape.Temple, SuiteAir.Fumes("7C9C54", 0.25f), 0.5f, "Moss, Moss, Bones", "Chapel, Library, Ossuary, Chapel", "Algae", "B0F070")
				.Cave("Hatchery", "Warm mud, soft light, a great many shells.", KitShape.Karst, SuiteAir.Glow("A8E070", 0.3f).Misty("88A860", 0.5f, 0.6f), 0.25f, "Mushrooms, Bones, Moss", "Den", "Algae", "B8F080")
				.Open("Lily Court", "Stepping stones between idols up to their chins in water.", KitShape.Usual, SuiteAir.Mire("90A878", 0.55f), 0.55f, "Moss, Stones, Roots", "Chapel").Face(DungeonSurface.Trim, "Monolith#6A8A5A")
				.Preset("The Coil", "The way in winds left, always left, always down.", "sanctum 11 9 7, vault, down, traps 0.55, holes 1, champions 3", "built 80, open 20 start; 1", "lizardfolk, naga > basilisk", "Chapel, Library")
				.Preset("Clutch", "The eggs are warm. The mother is near. Both are bad news.", "warren 10 5 6, cavern, champions 3, traps 0.25, shortcuts 2, boss 3.5", "cave 75, built 25 start; 1", "lizardfolk, giant serpent > hydra")
				.Preset("Chin-Deep Gods", "Idol to idol over the lilies. They were not facing this way before.", "maze 9 8 3, monument, loops 4, scale 1.15, traps 0.65, vistas 2", "open 55, built 45 end; 3", "bog goblin, living statue > gorgon", "Chapel, Ossuary");

			Add(to, "Wetlands", "Reed halls and ziggurat stumps in the marsh between two rivers.", "reedfolk, mummy, lizardfolk")
				.Land("r:Gypsum", "r:Gypsum*D8D4C4", "g:MudReedbedSilt", "g:MarlShellFlat", "g:PathBundleCauseway")
				.Masonry("Adobe#B49A6A", "g:FlagstoneBitumenBrick", "Stone#2A9A9A", "Reed#A89868")
				.Built("Bitumen Ziggurat", "Sun brick laid in pitch, blue glaze at the doors, reeds between the courses.", KitShape.Adobe, SuiteAir.Damp(0.25f), 0.55f, "Roots, Moss", "Library, Library, Store, Chapel", "None", "FFC47C")
				.Cave("Alabaster Seeps", "White gypsum the marsh is slowly drinking.", KitShape.Crystal, SuiteAir.Damp(0.65f).Lit("2A2E2C"), 0.35f, "Crystals, Dripstone").Face(DungeonSurface.Trim, "c:Mineral_Selenite_Wetlands")
				.Open("Reed Maze", "Walls of reed twice a rider's height, all rustling.", KitShape.Wood, SuiteAir.Mire("A4B08C", 0.35f), 0.2f, "Roots, Driftwood, Moss").Face(DungeonSurface.Wall, "Reed#A89868")
				.Preset("House of Tablets", "Every debt there ever was, baked hard, and a clerk who remembers.", "vault 10 11 6, monument, up, traps 0.3, secrets 6, champions 2, fits 2.9", "built 95, cave 5 secret; 1", "mummy, clay golem > clay golem", "Library, Library, Store")
				.Preset("Reed Walls", "The paths are cut fresh each morning, by no one.", "maze 15 6 3, rift, loops 8, scale 1.05, secrets 1, traps 0.1, holes 0", "open 80, built 20 end; 1", "reedfolk, frogfolk > marsh leech")
				.Preset("The White Drink", "A cave that is a little larger every time it rains.", "cavern 11 7 7, cavern, locks 1, secrets 3, holes 6, shortcuts 2, boss 3.1", "cave 70, open 30 start; 3", "lizardfolk, undine > crystal golem");

			Add(to, "Peat Bog", "Black trenches, bog oak and the very well preserved.", "bog mummy, bog goblin, wisp")
				.Land("r:Gneiss", "g:Peat", "g:Sphagnum", "g:Peat", "g:PathMud")
				.Masonry("Log#2A2420", "Timber#3A2A1A", "Timber#141210", "Timber#141210")
				.Built("Bog-Oak House", "Beams black as iron, five thousand years under, dug up and built with.", KitShape.Wood, SuiteAir.Mire("6A6A48", 0.3f), 0.4f, "Moss, Roots", "Den, Tomb, Store, Chapel", "None", "FFC070")
				.Cave("Peat Cuttings", "Trenches roofed with sods. Faces in the walls, quite peaceful.", KitShape.Wood, SuiteAir.Mire("5A5438", 0.45f), 0.4f, "Roots, Bones, Moss", "Tomb, Den").Face(DungeonSurface.Wall, "g:Peat").Face(DungeonSurface.Ceiling, "g:Peat*C0B8A8")
				.Open("Quaking Moss", "Green, gold and red cushions afloat on nothing.", KitShape.Usual, SuiteAir.Mire("98A084", 0.5f).And(DungeonMotes.Fireflies(0.2f)), 0.3f, "Moss, Moss, Moss")
				.Preset("The Tanned King", "He was given three deaths, and holds a grudge for each.", "crypt 10 4 6, undercroft, traps 0.6, champions 3, locks 3", "cave 60 start, built 40 end; 1", "bog mummy, bog goblin > bog mummy", "Tomb, Chapel")
				.Preset("Follow the Wisp", "It waits when one falls behind. That should be a warning.", "grounds 10 1 4, cavern, holes 5, loops 7, secrets 0, champions 1", "open 85, cave 15 end; 1", "wisp, boggart > willow witch")
				.Preset("Turf-Cutters' Ladder", "Each summer a layer, each layer an age.", "descent 13 8 9, works, traps 0.1, locks 1, scale 0.75, holes 4, boss 5", "cave 90, open 10 start; 1", "zombie, marsh leech > bog giant");

			Add(to, "Estuary", "Brick sluices, salt marsh and dykes with rooms inside.", "drowned one, otterfolk, giant crab")
				.Land("r:Till", "r:Till*D8C8B8", "g:MudSchlickFlat", "g:SiltCreekBank", "g:PathMudWattweg")
				.Masonry("Adobe#8A4430", "g:FlagstoneMoppen", "Stone#8E8A76", "Timber#1E1A14")
				.Built("Sluice House", "Wet brick, tarred oak, great wheels that still turn at slack water.", KitShape.Adobe, SuiteAir.Damp(0.7f), 0.45f, "Driftwood, Salt, Moss", "Store, Forge, Study, Den", "Algae", "FFCC90")
				.Cave("Inside the Dyke", "Clay and brushwood, and burrows where there must not be any.", KitShape.Wood, SuiteAir.Damp(0.5f).Misty("8C9488", 0.3f, 0.6f), 0.55f, "Roots, Driftwood").Face(DungeonSurface.Wall, "g:ClayDykeCrown").Face(DungeonSurface.Ceiling, "g:MudSubtidal")
				.Open("Mudflat", "Shine and samphire out to where the sea waits.", KitShape.Usual, SuiteAir.Leaves("A8A890", 0.03f).Hazy("B4BCB8", 80f).Misty("B8C0BC", 0.4f, 1f), 0.3f, "Driftwood, Salt")
				.Preset("The Sluice Must Hold", "Nine gates. Somebody is opening them, from the sea side.", "gauntlet 13 5 4, works, wander, traps 0.6, shortcuts 4, vistas 2, champions 2", "built 65, open 35; 5", "drowned one, eelfolk > water elemental", "Forge, Store")
				.Preset("Burrow in the Dyke", "It only takes one.", "warren 8 9 4, undercroft, scale 0.7, holes 2, traps 0", "cave 90, open 10 end; 1", "giant rat, otterfolk > giant beetle")
				.Preset("Parish of the Sands", "At the lowest tide of the year one can walk to church.", "ruin 12 4 3, court, holes 0, champions 3, vistas 5, secrets 5, scale 1.25, boss 5.4", "open 70, built 30 end; 3", "drowned one, wraith > sea giant", "Chapel, Store");
		}
	}
}
#endif
