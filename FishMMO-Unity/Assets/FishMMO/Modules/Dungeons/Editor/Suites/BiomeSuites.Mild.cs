#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Woods, fields, hills, rivers, and what people built there.</summary>
	public static partial class BiomeSuites
	{
		private static void Mild(List<BiomeSuite> to)
		{
			Add(to, "Forest", "Old sandstone under beech roots: halls the wood has let itself into.", "mosskin, skeleton, goblin")
				.Land("r:Sarsen*E8D4A0", "r:Sarsen*C8C4A8", "g:ForestFloorBeech", "g:SoilRootHumus", "g:PathBeechLitter")
				.Masonry("Sandstone#9A927C", "Sandstone#8E8670", "Fieldstone#8A8270", "Timber")
				.Built("Rootbound Halls", "Roots have come through every ceiling and gone out through every floor.", KitShape.Usual, SuiteAir.Growing(0.2f), 0.55f, "Roots, Roots, Moss", "Tomb, Chapel, Den, Library", "Mossy", "FFC890")
				.Cave("Badger Deeps", "Earth, root and soft yellow stone; low, warm, and lived in.", KitShape.Wood, SuiteAir.Damp(0.25f), 0.35f, "Roots, Mushrooms, Moss")
				.Open("Beech Hollow", "A sunken glade walled with sandstone, copper leaves to the ankle.", KitShape.Usual, SuiteAir.Leaves("B0672C", 0.25f), 0.4f, "Moss, Roots, Stones")
				.Preset("The Rootbound Hall", "Chapel, hall and crypt, with a tree standing in all three.", "halls 10 6 6, undercroft, vistas 4, boss 4.4", "built 60, cave 25 end, open 15 start; 3", "mosskin, skeleton > treefolk", "Chapel, Tomb, Library")
				.Preset("Badger Sett", "Forty doors, and whatever dug them was bigger than a badger.", "warren 13 9 6, cavern, scale 0.8", "cave 85, open 15 middle; 2", "goblin, giant rat > dire boar")
				.Preset("Hart's Dance", "Three glades, a white stag, and no way out while it is watching.", "grounds 8 3 4, court, loops 5, secrets 2", "open 70, built 30 end; 2", "dryad, satyr > stagfolk");

			Add(to, "Forest Ruins", "A city's edge the forest walked over. Its roads still go somewhere.", "skeleton, goblin, forest giant")
				.Land("r:Limestone", "g:Rock*A4AC98", "g:ForestFloor", "g:Moss", "g:PathLitter")
				.Masonry("Stone#8A8A7C+Mossy", "g:Flagstone", "Monolith#7A8A7A", "Timber#5A4632")
				.Built("Overgrown Quarter", "Street walls, stair wells and halls, all of it furred with green.", KitShape.Usual, SuiteAir.Growing(0.3f), 0.9f, "Moss, Moss, Roots, Stones", "Library, Study, Store, Forge", "Mossy")
				.Cave("Sunken Sewers", "Where the drains fell in, the drains and the rock are the same thing now.", KitShape.Karst, SuiteAir.Damp(0.7f), 0.7f, "Moss, Dripstone, Mushrooms")
				.Open("Broken Forum", "Column stumps in the leaf litter under a hole in the wood.", KitShape.Usual, SuiteAir.Leaves("8A7A34", 0.2f), 0.95f, "Stones, Moss, Roots").Face(DungeonSurface.Floor, "g:Flagstone*B8C0A4")
				.Preset("The Forgotten Quarter", "Street by street through a district nobody has swept for a thousand years.", "sprawl 15 9 6, court, ruin 0.95, vistas 7, boss 5.2", "built 60, open 25 middle, cave 15 end; 6", "goblin, skeleton > forest giant", "Library, Study, Forge")
				.Preset("Under the Forum", "The good things rolled down into the drains.", "descent 11 6 7, works, traps 0.25, holes 7", "open 25 start, cave 75; 2", "ratfolk, ooze > rat king")
				.Preset("Watchtower Stump", "Half a tower is still higher than any tree.", "climb 13 2 9, shaft, ruin 0.9, champions 1", "built 100", "goblin, harpy > gargoyle", "Barracks, Study");

			Add(to, "Woodland", "Chalk under bluebells: flint mines, hollow ways and barrows with good doors.", "thistlekin, wight, foxfolk")
				.Land("r:Chalk", "r:Chalk", "g:GrassWoodPasture", "g:ChalkWoodland", "g:PathGreenLane")
				.Masonry("Fieldstone#4A4A4C", "Fieldstone#5A5A5C", "Stone#D8D2C0", "Timber#5A4430")
				.Built("Flint and Oak", "Black knapped flint between pale quoins; oak doors gone silver.", KitShape.Rough, SuiteAir.Dry(0.3f), 0.35f, "Moss, Roots", "Chapel, Library, Store, Tomb", "Mossy", "FFD29C")
				.Cave("Flint Mine", "White galleries, black seams, antler picks still leaning at the face.", KitShape.Usual, SuiteAir.Dry(0.2f).Lit("2C2C2A"), 0.45f, "Stones, Stones", "Mine, Mine, Den").Face(DungeonSurface.Rubble, "r:Flint")
				.Open("Bluebell Ride", "A hollow lane between chalk banks, blue in spring and quiet always.", KitShape.Wood, SuiteAir.Dusk().And(DungeonMotes.Leaves(SuiteLooks.Colour("7C78C8"), 0.12f)), 0.25f, "Moss, Roots")
				.Preset("Barrow of the Good Door", "Someone still oils the hinges.", "crypt 8 6 4, undercroft, locks 2, secrets 6, ruin 0.2", "built 75, cave 25 secret; 1", "wight > ghost knight", "Tomb, Library, Chapel")
				.Preset("White Galleries", "A mine as wide as a parish and never more than one floor from the grass.", "maze 12 8 2, works, traps 0.3, vistas 2, boss 3.1", "cave 80, open 20 end; 2", "foxfolk, kobold > earth elemental", "Mine")
				.Preset("The Hollow Way", "Down the lane, through the gatehouse, under the hill.", "halls 13 3 7, rift, wander, loops 1, holes 3", "open 35 start, built 40 middle, cave 25 end; 2", "thistlekin, brownie > headless rider");

			Add(to, "Grassland", "Brick, limewash and loess: cellars, kurgans and dugouts under a flat green sea.", "skeleton, hareling, human")
				.Land("r:Loess", "g:LoessBank", "g:GrassPusztaSward", "g:LoessBank", "g:PathHerdTrail")
				.Masonry("Adobe#F2F0E8", "g:BrickHerringbone", "Adobe#9A4A30", "Timber#4A3A2A")
				.Built("Limewashed Cellars", "Barrel vaults of brick under white plaster, cool all summer.", KitShape.Adobe, SuiteAir.Dry(0.25f), 0.3f, "Stones", "Store, Store, Den, Study", "None", "FFD090")
				.Cave("Loess Dugouts", "Yellow earth that stands like a wall for as long as nobody leans on it.", KitShape.Usual, SuiteAir.Dry(0.6f), 0.5f, "Roots, Bones", "Den, Tomb")
				.Open("Sod Rampart", "A ring bank in the grass, higher inside than out.", KitShape.Usual, SuiteAir.Leaves("C8B45A", 0.1f), 0.3f, "Stones")
				.Preset("Kurgan of the Rider", "Horse, rider, and everybody who knew where they were buried.", "vault 8 4 4, monument, traps 0.7, secrets 3", "cave 55 start, built 45 end; 1", "skeleton > ghost knight", "Tomb, Armoury")
				.Preset("Smugglers' Vaults", "Every inn on the plain has the same cellar. It is one cellar.", "sprawl 13 11 4, undercroft, holes 1, vistas 0, locks 2", "built 80, cave 20 secret; 2", "human, ratfolk > doppelganger", "Store, Store, Study")
				.Preset("Ring in the Grass", "Round the rampart, over it, and down the well in the middle.", "grounds 10 4 6, fortress, down, champions 3, traps 0.2", "open 60 start, built 40 end; 2", "hareling, centaur > harpy");

			Add(to, "Plains", "Redbeds and gypsum below a long horizon: rimrock towns and buffalo jumps.", "lionfolk, gnoll, wight")
				.Land("r:Redbed", "g:CliffRedbedGypsum", "g:GrassDryMixedPrairie", "g:RedbedGypSlope", "g:PathBisonTrail")
				.Masonry("Sandstone#9A4A30", "g:FlagstoneRedbed", "Plaster#A88A62", "Timber#8A2A1A")
				.Built("Rimrock House", "Rooms stacked in the shade of an overhang, one family's roof the next one's yard.", KitShape.Usual, SuiteAir.Dry(0.45f), 0.55f, "Stones, SandDrift", "Den, Store, Store, Chapel")
				.Cave("Gypsum Holes", "Red walls stitched with white satin, crumbling to the touch.", KitShape.Crystal, SuiteAir.Dry(0.3f), 0.55f, "Crystals, Stones").Face(DungeonSurface.Trim, "c:Mineral_SatinSpar")
				.Open("Buffalo Jump", "The foot of a cliff that whole herds were driven over.", KitShape.Usual, SuiteAir.Sand(0.2f), 0.5f, "Bones, Bones, Bones")
				.Preset("Town under the Rim", "Ladders up and up to the oldest house of all.", "climb 11 8 7, shaft, vistas 13, loops 4, traps 0.1, boss 3.3", "built 80, open 20 start; 1", "lionfolk, birdfolk > thunder lizard", "Den, Store, Chapel")
				.Preset("The Drive", "They ran them this way, and at the end there was no ground.", "gauntlet 13 2 4, rift, down, holes 6, traps 0.35", "open 65, cave 35 end; 3", "gnoll, hyenafolk > minotaur")
				.Preset("Prairie Sinks", "Holes in the grass that open on white rooms.", "cavern 11 6 6, cavern, scale 1.25, champions 2, vistas 0, boss 3.3", "cave 100", "scorpion, giant serpent > sand worm");

			Add(to, "Hills", "Stone farms, garnet drifts and the hollow hills themselves.", "goblin, hillfolk, fae")
				.Land("r:Eclogite", "r:Quartzite", "g:GrassHillPasture", "g:RockSchistShatter", "g:PathSchistShard")
				.Masonry("Fieldstone#4E4A40", "Fieldstone#605C54", "Stone#B0AA9E", "Timber#3E2E22")
				.Built("Hollow Hill", "Drystone passages that ring true, with pale quoins at every door.", KitShape.Rough, SuiteAir.Dry(0.2f).And(DungeonMotes.Fireflies(0.08f)), 0.25f, "Moss, Roots", "Chapel, Den, Library, Armoury", "Mossy", "D8F0A8")
				.Cave("Garnet Drift", "Glittering green-black rock, dark red where a lamp comes near.", KitShape.Crystal, SuiteAir.Damp(0.3f), 0.5f, "Crystals, Stones", "Mine, Den").Face(DungeonSurface.Trim, "c:Mineral_Garnet")
				.Open("Terrace Field", "Walled steps of pasture going up into the weather.", KitShape.Usual, SuiteAir.Leaves("9AA04C", 0.06f).Misty("A8B2A8", 0.25f, 1f), 0.45f, "Stones, Moss")
				.Preset("Under the Green Door", "The music is always one room further in.", "sanctum 8 7 4, undercroft, down, loops 3, traps 0.25", "built 90, open 10 start; 1", "fae, sprite > duskherald", "Chapel, Den")
				.Preset("Red Drift", "Goblins with new picks and a very old mine.", "descent 13 8 9, works, champions 3, scale 0.85", "cave 80, built 20 start; 1", "goblin, hill goblin > ogre", "Mine, Store")
				.Preset("Seven Walls Up", "Field over field over field, and the hill's owner at the top.", "climb 10 4 6, fortress, holes 0, vistas 8, traps 0.3, boss 5", "open 70, built 30 end; 4", "hillfolk, giant beetle > hill giant");

			Add(to, "Valley", "Mills, vaults and river terraces between two walls of conglomerate.", "human, foxfolk, otterfolk")
				.Land("r:Conglomerate", "g:Rock*B4AC9C", "g:GrassMeadow", "g:Pebbles", "g:PathLoam")
				.Masonry("Fieldstone#8A8270", "g:Flagstone", "Timber#6A4A2E", "Timber#6A4A2E")
				.Built("Mill Vaults", "River cobbles in mortar, big wheels, and rooms that hum.", KitShape.Rough, SuiteAir.Damp(0.35f).And(DungeonMotes.Dust(0.4f)), 0.3f, "Moss, Driftwood", "Store, Forge, Store, Den", "Mossy", "FFCF92").Shapes(KitShape.Rough, KitShape.Rough, KitShape.Wood)
				.Cave("Pudding Caves", "Pebbles stand out of every wall like plums.", KitShape.Usual, SuiteAir.Damp(0.55f), 0.55f, "Stones, Moss")
				.Open("Water Meadow", "Lush, flat and one spade above the river.", KitShape.Usual, SuiteAir.Dusk(), 0.2f, "Moss, Driftwood")
				.Preset("The Miller's Second Floor", "Down. The second floor is down.", "vault 10 5 6, works, traps 0.45, ruin 0.3", "built 100", "human, gremlin > clockwork soldier", "Store, Forge, Study")
				.Preset("Between the Weirs", "Meadow, millrace, cave behind the fall.", "halls 9 9 4, rift, wander, loops 4, traps 0.15", "open 40 start, built 35 middle, cave 25 end; 4", "otterfolk, foxfolk > undine")
				.Preset("Plumstone Deep", "A cave that drops its walls on people, a pebble at a time.", "cavern 13 5 9, cavern, champions 1, holes 4", "cave 90, open 10 start; 1", "giant toad, giant bat > cave bear");

			Add(to, "Farmland", "Root cellars, tithe barns and what the plough turned up.", "scarecrow, giant rat, ghoul")
				.Land("r:Rhine", "g:Soil", "g:Grass", "g:Soil", "g:PathDryEarth")
				.Masonry("Plaster#DCD4C0", "g:Flagstone*D0C4A8", "Timber#5A3E28", "Timber#5A3E28")
				.Built("Tithe Cellars", "Beam and plaster above, brick below, and hooks in the ceiling.", KitShape.Wood, SuiteAir.Dry(0.5f), 0.4f, "Roots", "Store, Store, Den, Study", "None", "FFC67C")
				.Cave("Turned Earth", "Brown soil, white roots, and tunnels no mole made.", KitShape.Wood, SuiteAir.Damp(0.1f), 0.35f, "Roots, Roots, Bones").Face(DungeonSurface.Wall, "g:Soil").Face(DungeonSurface.Ceiling, "Earth#4A4034")
				.Open("Fallow Yard", "Walls, a well, a cart without wheels.", KitShape.Usual, SuiteAir.Leaves("C8A24A", 0.15f), 0.5f, "Stones, Driftwood", "Store").Face(DungeonSurface.Wall, "Fieldstone#8A8270")
				.Preset("What the Plough Found", "A stair, in the middle of the barley.", "crypt 11 3 7, undercroft, holes 2, loops 1", "cave 40 start, built 60 deep; 2", "ghoul, skeleton > gravewalker", "Tomb, Ossuary")
				.Preset("Rat Year", "The granary is empty and very, very loud.", "warren 8 10 4, works, secrets 4, traps 0.05", "built 45, cave 55; 5", "giant rat, ratfolk > rat king", "Store")
				.Preset("The Tenth Sheaf", "Barns, yards and cellars of an abbey that took its tenth and more.", "sprawl 11 10 4, court, vistas 6, champions 1, shortcuts 2", "built 65, open 35 middle; 5", "scarecrow, carrion crow, human > hollow priest", "Store, Chapel, Library");

			Add(to, "Karst", "Limestone with more inside than outside.", "troglodyte, blindkin, batfolk")
				.Land("r:Limestone", "g:LimestoneKarren", "g:Grass", "g:Limestone", "g:PathKarrenSteps")
				.Masonry("Stone#B8B4A8", "g:Flagstone", "Stone#D8D2C0", "Timber#6A5E50")
				.Built("Hermit Cells", "White rooms squared out of the cave, a lamp shelf in each.", KitShape.Usual, SuiteAir.Damp(0.35f), 0.3f, "Dripstone", "Chapel, Study, Library, Tomb", "None", "FFE0B0")
				.Cave("Dripstone Halls", "Curtains, columns and pools, all of it still being made.", KitShape.Karst, SuiteAir.Damp(0.9f), 0.2f, "Dripstone, Dripstone, Dripstone")
				.Open("Doline", "A round hole in the plateau with a small wood at the bottom.", KitShape.Karst, SuiteAir.Leaves("7A9A4A", 0.1f).Misty("A4B4AA", 0.35f, 1.2f), 0.4f, "Moss, Moss, Stones")
				.Preset("Cathedral Under the Hill", "No one built it. They only brought the candles.", "cavern 14 6 9, cavern, scale 1.5, vistas 0, holes 3", "cave 75, built 25 end; 2", "blindkin, batfolk > cave drake", "Chapel")
				.Preset("String of Sinkholes", "From light to dark to light, down one hole and up the next.", "rift 11 4 7, shaft, wander, loops 3, vistas 3", "open 45, cave 55; 7", "troglodyte, giant spider > spider queen")
				.Preset("The Anchorites", "Each cell has one door, walled up from inside.", "crypt 11 8 6, undercroft, secrets 8, traps 0.2, shortcuts 2", "built 70, cave 30 deep; 3", "specter, skeleton > lich", "Study, Chapel, Tomb");

			Add(to, "River", "Greywacke narrows, basalt quays and customs houses with their feet wet.", "otterfolk, human, nixie")
				.Land("r:Greywacke", "g:GreywackeBankLedge", "g:MudFloodLoam", "g:GravelScourBank", "g:PathBarTrack")
				.Masonry("Fieldstone#E6E2D8", "g:BasaltRhenishSetts", "Stone#2E2E30", "Timber#5A4A38")
				.Built("Toll House", "Pale walls on black basalt, iron rings, flood marks up the stairs.", KitShape.Rough, SuiteAir.Damp(0.4f), 0.35f, "Moss, Driftwood", "Store, Study, Barracks, Armoury", "None", "FFCE94")
				.Cave("Undercut", "Rooms the river scoured out and comes back to look at.", KitShape.Usual, SuiteAir.Damp(0.8f).Misty("8EA4A8", 0.4f, 0.7f), 0.4f, "Stones, Driftwood")
				.Open("Gravel Bar", "Shingle and wrack between grey cliffs, the river on both sides.", KitShape.Usual, SuiteAir.Leaves("A8A060", 0.05f).Misty("A2B0B4", 0.35f, 1.1f), 0.5f, "Driftwood, Driftwood, Stones")
				.Preset("Robbers' Toll", "A chain across the river, a tower at each end of it.", "gauntlet 10 5 6, fortress, up, locks 3, vistas 7", "built 75, open 25 middle; 2", "human, hobgoblin > troll", "Barracks, Store, Armoury")
				.Preset("Where the Gold Went", "It lies in the narrows, and she who sank it is still counting.", "rift 10 5 6, rift, holes 5, secrets 3, vistas 2", "open 30 start, cave 70; 2", "nixie, eelfolk > lindworm")
				.Preset("The Drowned Ledger", "The customs house has eleven floors on paper and three above water.", "vault 12 7 7, drowned, traps 0.35, holes 3, scale 1", "built 80 start, cave 20 end; 2", "drowned one, otterfolk > kelp lurker", "Study, Library, Store");

			Add(to, "Lake", "Stilt villages, limestone cellars and bells below the water line.", "reedfolk, nixie, drowned one")
				.Land("r:Furrow", "g:LimestoneFurrowShelf", "g:PebblesStrandShingle", "g:LimestoneFurrowShelf*D0D4CC", "g:PathStrandTrod")
				.Masonry("Stone#747C6C", "Timber#6A5E50", "Plaster#DCD8C8", "Timber#6A5E50")
				.Built("Pile Village Cellars", "Green stone, wet boards, and the lake knocking underneath.", KitShape.Wood, SuiteAir.Damp(0.6f), 0.45f, "Driftwood, Moss", "Store, Den, Store, Chapel", "Mossy", "FFD49C").Face(DungeonSurface.Floor, "g:FlagstoneBollenstein")
				.Cave("Honeycomb Shore", "Soft rock the waves have eaten into bowls and windows.", KitShape.Karst, SuiteAir.Damp(0.5f).Hazy("7E9AA0", 90f), 0.5f, "Stones, Moss")
				.Open("Shingle Bay", "A crescent of pale stones, dead reeds, still water.", KitShape.Usual, SuiteAir.Leaves("B8B080", 0.04f).Misty("B0BEC2", 0.55f, 1.3f), 0.3f, "Driftwood, Stones")
				.Preset("The Sunken Bell", "It rings for the drowned parish, and the parish comes.", "crypt 11 5 7, drowned, locks 2, holes 3, ruin 0.6", "built 65, cave 35 start; 2", "drowned one, siren > sea hag", "Chapel, Store")
				.Preset("House on Legs", "Hut to hut along the boards, over a lake that is watching.", "maze 8 7 3, works, loops 6, traps 0.25, vistas 9", "built 60, open 40; 6", "reedfolk, frogfolk > giant toad", "Den, Store")
				.Preset("Window Rock", "The cliff looks at the lake through a hundred eyes.", "climb 10 4 6, shaft, vistas 15, secrets 3, locks 0, boss 3.3", "cave 80, open 20 start; 1", "nixie, birdfolk > sea serpent");

			Add(to, "Bamboo Forest", "Mossed steps, red gates and quiet rooms with paper walls.", "foxfolk, spirit, ravenfolk")
				.Land("r:Andesite", "g:RockAndesiteTalus", "g:ForestFloorBambooGrove", "g:SoilKuroboku", "g:PathTobiishi")
				.Masonry("Plaster#ECE8DE", "Fieldstone#6A6A64", "Timber#C8402A", "Bamboo")
				.Built("Red Gate Shrine", "White panels in vermilion frames, black stone underfoot, one bell.", KitShape.Wood, SuiteAir.Dry(0.15f).And(DungeonMotes.Fireflies(0.1f)), 0.15f, "Moss", "Chapel, Library, Study, Chapel", "None", "FFB468")
				.Cave("Foxfire Caves", "Damp black rock where small green lights come and go.", KitShape.Usual, SuiteAir.Glow("8CF0A0", 0.35f), 0.4f, "Mushrooms, Moss, Moss", "Den", "Mossy", "9CFFB0").Face(DungeonSurface.Trim, "g:MossSugigoke")
				.Open("Bamboo Court", "Raked gravel, stepping stones, and a wall of green all round.", KitShape.Wood, SuiteAir.Leaves("A8B85A", 0.22f).Misty("AEBFAE", 0.2f, 0.8f), 0.15f, "Moss, Stones", "Chapel")
				.Preset("A Thousand Gates", "Up the hill beneath red gates; count them, or don't.", "climb 16 3 7, monument, champions 3, vistas 7, traps 0.15, holes 0", "open 55, built 45 end; 6", "foxfolk, spirit > foxfolk", "Chapel, Study")
				.Preset("The Paper House", "Every wall slides. Some of them slide back.", "maze 13 10 3, court, scale 0.75, ruin 0.05", "built 85, open 15 middle; 2", "ravenfolk, spirit > phantom", "Study, Library, Chapel")
				.Preset("Fox's Lantern", "Follow the green light. Do not let it follow you.", "warren 10 8 6, cavern, loops 4, shortcuts 0", "cave 75, open 25 end; 2", "foxfolk, wisp > lantern ghost");

			Add(to, "Castle", "Curtain walls, undercrofts and the parts of a siege nobody dug out.", "human, ghost knight, skeleton")
				.Land("r:Limestone", "Stone", "g:Flagstone", "g:Gravel", "g:PathGrit")
				.Masonry("Stone", "g:Flagstone", "Slate#5A5C60", "Timber#4A3622")
				.Built("The Old Garrison", "Dressed grey stone, arrow slits, a hearth in every hall.", KitShape.Usual, SuiteAir.Dry(0.25f), 0.35f, "Stones", "Barracks, Armoury, Chapel, Store, Library")
				.Cave("Siege Mines", "Props, pick marks and the charred end of a tunnel under the wall.", KitShape.Usual, SuiteAir.Dry(0.55f), 0.7f, "Stones, Stones", "Mine, Store", "Charred")
				.Open("Bailey", "A walled yard with a well and more windows than one can watch.", KitShape.Usual, SuiteAir.Leaves("9A9068", 0.05f), 0.35f, "Stones, Moss", "Barracks").Face(DungeonSurface.Wall, "Stone#A8A296")
				.Preset("Keep and Bailey", "Gate, yard, hall, stair, and the one who never gave up the keys.", "climb 12 9 7, fortress, vistas 11, locks 3", "open 25 start, built 75; 2", "human, animated armor > death knight", "Barracks, Armoury, Library, Chapel")
				.Preset("The Oubliette", "Three floors of doors that only shut.", "vault 11 9 7, vault, traps 0.5, ruin 0.4", "built 100", "skeleton, ghoul > specter", "Tomb, Store, Ossuary")
				.Preset("Sappers' Way", "In under the wall, as they came in the last siege.", "gauntlet 10 3 6, undercroft, up, champions 2, traps 0.65, boss 3.1", "cave 45 start, built 55 end; 1", "hobgoblin, kobold > iron golem", "Mine, Armoury");

			Add(to, "Fortress", "Casemates and magazines, sunk where guns cannot reach.", "hobgoblin, clockwork soldier, human")
				.Land("r:Gneiss", "g:Limestone*C8C4BC", "g:Gravel", "g:Gravel", "g:PathFortressCauseway")
				.Masonry("Stone#66646A", "Stone#4E4C4A", "Iron", "Timber#3A2A1E")
				.Built("Casemates", "Thick, low and bolted; iron on every edge.", KitShape.Metal, SuiteAir.Dry(0.3f).Lit("1A1A1E"), 0.2f, "Stones", "Armoury, Barracks, Store, Forge", "None", "FFB878").Shapes(KitShape.Usual, KitShape.Usual, KitShape.Metal)
				.Cave("Countermines", "Listening tunnels under the glacis, blind and very quiet.", KitShape.Usual, SuiteAir.Damp(0.2f), 0.45f, "Stones", "Mine, Barracks")
				.Open("Killing Ground", "A dry moat between two walls. One is supposed to be here only once.", KitShape.Usual, SuiteAir.Dry(0.4f).And(DungeonMotes.Embers(0.03f)), 0.55f, "Stones, Bones").Face(DungeonSurface.Wall, "Stone#66646A").Face(DungeonSurface.Floor, "g:Gravel")
				.Preset("The Star Fort", "Bastion to bastion, every approach covered by the last.", "sprawl 16 6 4, fortress, locks 4, traps 0.6, holes 0, boss 3.1", "built 65, open 35 middle; 6", "hobgoblin, orc > iron golem", "Barracks, Armoury, Forge")
				.Preset("Powder Below", "Please leave the torches upstairs.", "vault 13 3 9, vault, champions 3, ruin 0.1, secrets 2, boss 3.1", "built 80, cave 20 end; 1", "clockwork soldier, duergar > bronze golem", "Store, Armoury")
				.Preset("First over the Ditch", "Straight at the gate, as the drill book says.", "gauntlet 8 2 4, fortress, up, vistas 6, traps 0.9, shortcuts 1", "open 45 start, built 55 end; 1", "orc, hobgoblin > ogre", "Barracks");

			Add(to, "Marble Palace", "Colonnades, baths and a treasury under a white palace.", "celestial, living statue, human")
				.Land("r:Marble", "r:Marble*F0ECE4", "g:Grass", "g:Limestone", "g:PathSlabCauseway")
				.Masonry("Marble", "Marble*F2E8DC", "Marble#4A4E50", "Timber#7A2A22")
				.Built("White Apartments", "Veined marble, dark bases, bronze that somebody still polishes.", KitShape.Palace, SuiteAir.Dry(0.12f).Lit("2A2826"), 0.05f, "Crystals", "Library, Study, Chapel, Armoury", "None", "FFE8C4")
				.Cave("The Quarry Beneath", "The palace came out of this hole; it is the same white, unpolished.", KitShape.Usual, SuiteAir.Damp(0.15f).Lit("24262A"), 0.45f, "Stones, Stones", "Mine, Store")
				.Open("Peristyle", "Clipped lawn, a long pool, statues that were elsewhere yesterday.", KitShape.Usual, SuiteAir.Leaves("F0E0E0", 0.15f), 0.1f, "Moss", "Chapel").Face(DungeonSurface.Wall, "Marble")
				.Preset("The Statue Walk", "Nobody has seen them move. Everybody has counted twice.", "sanctum 12 5 6, court, traps 0.45, vistas 6", "built 65, open 35 middle; 4", "living statue, celestial > angel", "Library, Chapel")
				.Preset("The Queen's Treasury", "Seven doors, seven keys, and a tax collector at each.", "vault 14 8 6, vault, traps 0.8, secrets 7", "built 90, cave 10 deep; 1", "animated armor, mimic > gorgon", "Store, Armoury, Study")
				.Preset("Quarry Stairs", "Up out of the white pit by the way the blocks went.", "climb 14 4 10, shaft, scale 1.3, holes 4, champions 1, vistas 3, fits 3.1", "cave 60 start, built 40 high; 1", "clay golem, stone golem > minotaur", "Mine, Store, Chapel");

			Add(to, "Cave", "Country that is all inside: no weather, no seasons, plenty of neighbours.", "deepfolk, sporeling, dark elf")
				.Land("g:Limestone*A89F90", "r:Limestone*B8B8AC", "g:Rock", "g:Mud", "g:PathGrit")
				.Masonry("Stone#4E4C4A", "Stone#5A5248", "Stone#66646A", "Timber#4A3A2A")
				.Built("Lamplit Hold", "Cut straight, floored true, with a line of runes to walk by.", KitShape.Usual, SuiteAir.Dry(0.2f), 0.25f, "Stones", "Forge, Barracks, Library, Store", "None", "A8D0FF")
				.Cave("The Long Dark", "Mud, breakdown and a great deal of nothing past the lamp.", KitShape.Karst, SuiteAir.Damp(0.6f).Lit("12141A"), 0.5f, "Stones, Dripstone", "Mine, Mine, Den")
				.Cave("Mushroom Country", "Caps as wide as carts, breathing out blue light.", KitShape.Wood, SuiteAir.Glow("6CB8F0", 0.55f), 0.2f, "Mushrooms, Mushrooms, Mushrooms, Moss", "Den, Den", "Mossy", "8CD0FF", "fungus").Face(DungeonSurface.Trim, "c:Fungus_Blue").Face(DungeonSurface.Floor, "g:Mud*8AA0B0")
				.Open("Skylight", "One shaft of day, and everything that grows crowding into it.", KitShape.Karst, SuiteAir.Leaves("8AA05A", 0.08f).Misty("A8B4B0", 0.4f, 1.5f), 0.55f, "Moss, Moss, Roots, Stones")
				.Preset("Road to the Undermarket", "Hold, tunnel, grove, hold: five days' walk to a town without a sun.", "sprawl 17 8 9, rift, vistas 0, holes 5, champions 4", "built 35, cave 35, fungus 30; 8", "deepfolk, dark elf, deep gnome > mindreaver", "Store, Store, Barracks")
				.Preset("Glowcap Grove", "The light is the bait.", "cavern 8 9 4, cavern, loops 7, holes 1, vistas 0", "fungus 90, open 10 end; 1", "sporeling, gloomcrawler > flesh weaver")
				.Preset("The Drop", "Thirty fathoms of rope, then a choice.", "rift 14 1 10, shaft, locks 2, traps 0.2, vistas 0, boss 3.1", "open 15 start, cave 85; 1", "troglodyte, giant bat > cave troll");

			Add(to, "Rocky Coast", "Smugglers' stairs, sea caves and a light that has been dark for years.", "crabfolk, drowned one, sea troll")
				.Land("r:Dolerite", "r:Greenstone*B8C0C0", "g:Rock", "g:Pebbles", "g:PathGrit")
				.Masonry("Stone#8A8880", "g:Flagstone", "Timber#7A7468", "Timber#7A7468")
				.Built("Smugglers' Cellars", "Barrels, block and tackle, and a lookout slit to seaward.", KitShape.Wood, SuiteAir.Damp(0.4f), 0.5f, "Driftwood, Salt", "Store, Store, Barracks, Study", "Algae", "FFC480")
				.Cave("Sea Caves", "Wet black walls, weed to the tide line, a boom like a slow drum.", KitShape.Usual, SuiteAir.Damp(0.8f).Hazy("7C949C", 70f), 0.5f, "Driftwood, Stones, Moss")
				.Open("Storm Cove", "Pebbles, spray and three walls of rock.", KitShape.Usual, SuiteAir.Leaves("C8D0D0", 0.02f).Hazy("A8B8BE", 100f).Misty("B4C4C8", 0.3f, 1f), 0.6f, "Driftwood, Driftwood, Stones")
				.Preset("The Dark Light", "Up the lighthouse. Something up there prefers it off.", "climb 14 4 10, shaft, vistas 10, locks 1, scale 0.85", "built 85, open 15 start; 1", "drowned one, wraith > siren", "Study, Store")
				.Preset("Moonless Landing", "Boat, cove, cave, stair, cellar, inn.", "halls 11 5 7, fortress, up, traps 0.35, holes 2, vistas 5", "open 20 start, cave 40 middle, built 40 end; 3", "human, crabfolk > sea hag", "Store, Barracks")
				.Preset("Blowhole", "The way in is wet twice a day. So is the way out.", "cavern 10 3 6, drowned, holes 6, loops 3, champions 2, fits 2.9", "cave 85, open 15 middle; 2", "giant crab, sea troll > giant crab");

			Add(to, "Beach", "Wrecks, beachrock and brick batteries that the dunes have half forgotten.", "crabfolk, drowned one, merfolk")
				.Land("r:Moundstone*E8DCC0", "r:Tuff*F0E4D0", "g:SandSinging", "g:SandSwash", "g:PathDuneTrod")
				.Masonry("Stone#9A4A32", "g:FlagstoneErraticCobbles", "Fieldstone#8A7A72", "Timber#8A4A26")
				.Built("Buried Battery", "Red brick gun rooms with sand to the sills.", KitShape.Usual, SuiteAir.Dry(0.4f), 0.6f, "SandDrift, SandDrift, Driftwood", "Armoury, Store, Barracks", "None", "FFCB90")
				.Cave("Beachrock Overhang", "Ledges of set sand, shells and all, with cold pools beneath.", KitShape.Salt, SuiteAir.Damp(0.5f), 0.4f, "SandDrift, Stones, Driftwood")
				.Open("Wreck Strand", "Ribs of ships standing in singing sand.", KitShape.Usual, SuiteAir.Sand(0.25f).Hazy("C8CCC4", 160f), 0.5f, "Driftwood, Driftwood, Driftwood, SandDrift")
				.Preset("Nine Wrecks", "Hull to hull along the tide line before it turns.", "grounds 12 3 3, drowned, champions 4, secrets 3, vistas 3, boss 5.4", "open 80, cave 20 end; 1", "drowned one, giant crab > sea giant")
				.Preset("Battery Forty", "The guns are gone. The shells are not.", "maze 9 5 4, fortress, traps 0.7, loops 5, vistas 4", "open 20 start, built 80; 1", "crabfolk, human > clockwork soldier", "Armoury, Barracks, Store")
				.Preset("Amber Pits", "They sank shafts for amber, and struck somebody else's cellar.", "descent 10 7 6, works, secrets 4, holes 4, champions 1", "cave 65 start, built 35 end; 2", "merfolk, giant beetle > scorpion", "Mine, Store");
		}
	}
}
#endif
