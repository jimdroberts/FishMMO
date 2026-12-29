#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The sea and its floor. One walks here: the built rooms and the caves hold air, sealed or trapped, and on the open
	/// ground an old ward keeps the water standing off, a wall of it on every side. No flame is lit in any of them.
	/// </summary>
	public static partial class BiomeSuites
	{
		private static void Sea(List<BiomeSuite> to)
		{
			Add(to, "Ocean", "The shelf: trawled mud, wreck cargo and the sunk halls of an old sea people.", "drowned one, merfolk, fishfolk")
				.Land("r:Mudstone", "g:MudstoneScarp", "g:MudNephrops", "g:SandShelfEdge", "g:PebblesCoralGrit")
				.Masonry("Sandstone#B8A888", "Fieldstone#94846A", "Sandstone#C4B494", "Timber#5A4632")
				.Built("Sunken Hall", "Pale stone, sealed with wax and spells; the doors sweat.", KitShape.Temple, SuiteAir.Sunken("4A8494", 0.6f), 0.45f, "Coral, Driftwood, Salt", "Chapel, Store, Library, Armoury", "Algae", "90E0E8")
				.Cave("Air Pockets", "Hollows under the scarp where a breath from long ago is still waiting.", KitShape.Usual, SuiteAir.Sunken("3E7080", 0.85f), 0.5f, "Coral, Stones", "Den", "Algae", "80D8E0")
				.Open("Held-Back Sea", "Ripple marks, wreckage, and the water standing up all round like a wall.", KitShape.Usual, SuiteAir.Undersea("3C7C90", 45f), 0.45f, "Driftwood, Coral, Stones", "Den", "Algae", "88E0F0")
				.Preset("Hall of the Shelf Kings", "Gate, hall and throne, all at one level, all below fishing depth.", "halls 12 7 2, monument, secrets 4, vistas 0, holes 0, champions 2, fits 5.4", "built 65, open 20 start, cave 15 deep; 3", "sea giant, merfolk > sea giant", "Chapel, Library, Armoury")
				.Preset("Hold Number Three", "What a drowned fleet was carrying, and who came along with it.", "ruin 8 7 4, drowned, vistas 0, holes 4, traps 0.35, secrets 4, boss 8.7", "open 60, built 40; 5", "drowned one, fishfolk > kraken", "Store, Armoury")
				.Preset("One Breath", "From pocket to pocket. Do not count on there being a next one.", "rift 11 1 7, rift, vistas 0, loops 0, holes 5, scale 0.9, traps 0.25", "cave 80, open 20 middle; 3", "sharkfolk, eelfolk > giant eel");

			Add(to, "Deep Ocean", "Below the light: pressure doors, lamps that call things, and slow snow.", "deepfin, squidfolk, drowned one")
				.Land("r:Nodule", "g:Basalt*98A8B4", "g:Silt", "g:Mud*8898A4", "g:PathMud")
				.Masonry("Iron*A0B4BC", "Stone#3A3E3A", "Iron", "Iron")
				.Built("Pressure Hold", "Ribbed iron and round doors, groaning in a language one starts to follow.", KitShape.Metal, SuiteAir.Sunken("1E4454", 0.5f), 0.35f, "Salt, Coral", "Barracks, Store, Study, Forge", "Algae", "A0F0D0")
				.Cave("Nodule Caves", "Black lumps underfoot by the million, and walls that drink the light.", KitShape.Usual, SuiteAir.Sunken("142C3C", 0.7f).Lit("0E161E"), 0.45f, "Stones, Stones", "Den", "Algae", "7CD8F0")
				.Open("Lantern Field", "Grey ooze under a bubble of ward; past it, small lights come to see.", KitShape.Usual, SuiteAir.Undersea("0E2C40", 26f, 0.08f), 0.3f, "Stones, Bones", "Den", "Algae", "78E8FF")
				.Preset("Station of the Last Watch", "The log's final entry is a knock at the outer door.", "descent 11 7 7, vault, vistas 0, holes 1, traps 0.4, scale 0.85", "built 85, cave 15 deep; 1", "drowned one, deepfin > mindreaver", "Barracks, Study, Store")
				.Preset("Bone Fall", "A whale came down here. Everyone for a hundred miles came to dinner.", "grounds 7 5 3, drowned, vistas 0, champions 3, loops 3, traps 0, boss 8.7", "open 75, cave 25 end; 2", "sharkfolk, giant crab > leviathan")
				.Preset("The Lamplighters", "Put one out and another comes on, a little further down.", "warren 13 3 9, cavern, vistas 0, holes 5, secrets 5, champions 2, boss 8.7", "cave 65, built 35 middle; 4", "squidfolk, wisp > kraken");

			Add(to, "Abyss", "The trench: serpentine walls, cold seeps, and a paved way going down.", "abyssal dreamer, deep grasper, deepfin")
				.Land("r:Serpentinite", "g:PeridotiteTrenchWall", "g:SiltHadalOoze", "g:MudSeepSediment", "g:FlagstoneProcessional")
				.Masonry("Stone#1E2226", "g:FlagstoneProcessional", "Marble#4A4E50", "Timber#141210")
				.Built("Hadal Sanctum", "Black stone whose corners do not add up.", KitShape.Temple, SuiteAir.Sunken("0C2430", 0.3f).Lit("0E1418"), 0.2f, "Coral, Bones", "Chapel, Tomb, Library, Chapel", "Algae", "70FFD0")
				.Cave("Seep Vents", "Green rock greased with cold, burning ice in the cracks.", KitShape.Usual, SuiteAir.Fumes("2E5A58", 0.3f).Lit("0E1A1A").Lamps(), 0.4f, "Crystals, Coral", "Den", "Algae", "58F0D8").Face(DungeonSurface.Trim, "c:Mineral_Hadalite")
				.Open("Processional", "Great flags in the ooze, two and two, to the edge and over.", KitShape.Usual, SuiteAir.Undersea("081C2A", 20f, 0.05f).Lit("0A1218"), 0.35f, "Bones, Stones", "Chapel", "Algae", "60F0E0")
				.Preset("The Paved Way Down", "Someone laid a road to the bottom of the sea. It is worn.", "descent 13 5 10, shaft, vistas 0, locks 4, holes 5, champions 3, close 1, fits 4.4, boss 8.7", "open 25 start, built 45, cave 30 deep; 6", "abyssal dreamer, deep grasper > leviathan", "Chapel, Tomb")
				.Preset("The Sleeper's House", "Do not wake it. Do not listen to it, either.", "sanctum 10 9 6, monument, down, traps 0.6, secrets 7, vistas 0, ruin 0.25, fits 4.4", "built 100", "abyssal dreamer, brain leech > abyssal dreamer", "Chapel, Library, Tomb")
				.Preset("Burning Ice", "The seeps are lit. That cannot be, down here.", "cavern 13 2 9, drowned, vistas 0, holes 7, loops 1, champions 3, boss 3.3", "cave 85, open 15 end; 1", "deepfin, squidfolk > sea serpent");

			Add(to, "Abyssal Plain", "Flat grey ooze from here to anywhere, and domes nobody remembers sealing.", "deepfin, void spawn, drowned one")
				.Land("r:Mangancrust", "g:Basalt*88949C", "g:Silt*C0C4C0", "g:Silt", "g:PathMud*A0A8A8")
				.Masonry("IceBlock#E8EEF4*8CC4B4", "Marble*8C9CA4", "Iron*8CA0A4", "Iron")
				.Built("Glass Domes", "Green panes in black ribs, a dry garden under each.", KitShape.Metal, SuiteAir.Sunken("28505C", 0.25f).Lit("1A2A30"), 0.3f, "Moss, Salt", "Study, Library, Den, Store", "Algae", "B0F8E0")
				.Cave("Worm Halls", "Smooth tunnels in the crust, all of the same width.", KitShape.LavaTube, SuiteAir.Sunken("1C343E", 0.4f).Lit("10181C"), 0.2f, "Stones", "Den", "Algae", "80D0D8")
				.Open("The Even Dark", "No slope, no stone, no sound: a path of lamps, going.", KitShape.Usual, SuiteAir.Undersea("0C2230", 32f, 0.02f), 0.15f, "Stones", "Den", "Algae", "90E8F0")
				.Preset("Garden Nine", "The domes are joined by glass. Something has learned to knock on it.", "sprawl 13 5 3, vault, vistas 0, holes 0, locks 3, champions 2, scale 1.2", "built 70, open 30; 6", "deepfin, sporeling > brain leech", "Study, Library, Store")
				.Preset("Follow the Lamps", "They were hung a stride apart. Then two strides. Then three.", "gauntlet 15 3 3, rift, locks 0, traps 0.1, champions 3, scale 1.4, vistas 0, boss 8.7", "open 85, cave 15 end; 1", "drowned one, void spawn > leviathan")
				.Preset("Same Tunnel Twice", "It bores in circles. One should hope to be behind it.", "maze 12 3 7, cavern, loops 8, holes 6, vistas 0, traps 0, secrets 1, boss 3.3", "cave 100", "gloomcrawler, void spawn > sand worm");

			Add(to, "Coastal Water", "A drowned forest, kelp cellars and tin under the bay.", "crabfolk, kelp lurker, drowned one")
				.Land("r:Dolerite", "r:Dolerite*C0CCD0", "g:SandShellGravel", "g:DoleriteKelpReef", "g:RockSkerry")
				.Masonry("Stone#9A7A70", "Fieldstone#8A746A", "Stone#3A3E3A", "Timber#1E1A14")
				.Built("Lost Parish", "Rose granite cottages behind a wall of green water.", KitShape.Rough, SuiteAir.Sunken("5C9C90", 0.75f), 0.65f, "Driftwood, Coral, Moss", "Chapel, Store, Den, Study", "Algae", "B8F0C8")
				.Cave("Undersea Lode", "Tin miners followed it out below the bay, and one day broke through.", KitShape.Usual, SuiteAir.Sunken("4C7C78", 0.95f), 0.65f, "Driftwood, Stones", "Mine, Mine, Store", "Algae", "A0E8D0").Face(DungeonSurface.Trim, "c:Mineral_Cassiterite")
				.Open("Kelp Glade", "Amber trunks swaying just outside, their light moving on the sand.", KitShape.Wood, SuiteAir.Undersea("5CA08C", 38f, 0.3f).Lit("1E3430"), 0.3f, "Coral, Driftwood, Moss", "Den", "Algae", "C0F0B0")
				.Preset("Bells of the Lost Parish", "Church, green, smithy: all as it was, with the tide for a sky.", "halls 8 8 4, drowned, vistas 0, locks 1, secrets 4, ruin 0.65, traps 0.1", "built 70, open 30 start; 2", "drowned one, siren > sea hag", "Chapel, Den, Store")
				.Preset("The Wet Lode", "Drip. Drip. Then a good deal more than drip.", "descent 13 7 7, works, vistas 0, traps 0.5, holes 5, locks 2, scale 0.8, boss 2.9", "cave 85, built 15 start; 1", "crabfolk, kobold > sea troll", "Mine, Store")
				.Preset("Amber Forest", "Between the trunks nothing is still, so nothing is seen moving.", "maze 8 4 3, cavern, vistas 0, loops 6, scale 1.25, traps 0.2, secrets 1, champions 2", "open 80, cave 20 end; 2", "kelp lurker, merfolk > sea drake");

			Add(to, "Coral Reef", "Bright, busy and sharp: a city grown rather than built.", "reefborn, merfolk, crabfolk")
				.Land("r:Coralstone", "g:CliffDropOff", "g:SandAtoll", "g:ReefFramework", "g:PathSweptSand")
				.Masonry("Stone#E4DCC4", "Stone#C8BEA6", "Stone#A29884", "Timber#6A4A2E")
				.Built("Grown Palace", "Arches trained over centuries, windows of thin shell.", KitShape.Coral, SuiteAir.Sunken("58B8C0", 0.35f).Lit("203438"), 0.15f, "Coral, Coral, Crystals", "Chapel, Library, Study, Den", "Algae", "FFD0C0").Shapes(KitShape.Coral, KitShape.Usual, KitShape.Coral)
				.Cave("Reef Hollows", "Brain, horn and fan, floor to roof, with small eyes in every hole.", KitShape.Coral, SuiteAir.Sunken("48A0B0", 0.55f).Lit("1E3238"), 0.25f, "Coral, Coral, Coral", "Den", "Algae", "FFC0D0")
				.Open("Lagoon Floor", "White sand and dancing light; the blue begins at arm's length.", KitShape.Coral, SuiteAir.Undersea("50B8C8", 60f, 0.35f).Lit("2A4448"), 0.2f, "Coral, Coral, Stones", "Den", "Algae", "FFE0D0")
				.Preset("Court of a Thousand Colours", "Every guest is dressed to be noticed. Some are dressed to be left alone.", "sanctum 11 6 7, court, vistas 0, traps 0.3, champions 3, scale 1.35", "built 60, open 40 start; 2", "reefborn, merfolk > siren", "Chapel, Library")
				.Preset("Sharp Garden", "In through the lagoon, and thinner, and thinner.", "warren 13 5 6, cavern, vistas 0, scale 0.85, traps 0.4, loops 4, champions 2", "open 25 start, cave 75; 1", "crabfolk, eelfolk > giant eel")
				.Preset("The Bleached Wing", "Nobody goes there now. It has gone white, and it is very quiet.", "ruin 10 6 6, drowned, vistas 0, ruin 0.75, secrets 3, holes 3, champions 2, down, boss 3.3", "built 55, cave 45 deep; 3", "wraith, reefborn > sea serpent", "Study, Den");

			Add(to, "Seamount", "A mountain that never reached the air, with observatories for a sky it cannot see.", "tidewalker, merfolk, sharkfolk")
				.Land("r:Guyotstone", "g:Basalt", "g:Basalt*98B0B8", "g:Silt", "g:PathGrit")
				.Masonry("Marble#4A4E50", "Stone#2A2E32", "Stone#2A9A9A", "Iron")
				.Built("Tide Observatory", "Round rooms, brass rings, holes in the roof aimed at the moon's pull.", KitShape.Palace, SuiteAir.Sunken("2E6478", 0.35f), 0.25f, "Crystals, Coral", "Study, Library, Study, Chapel", "Algae", "A0D0FF")
				.Cave("Pillow Caves", "Lava that met the sea and set in cushions, hollow ones among them.", KitShape.LavaTube, SuiteAir.Sunken("2A5464", 0.6f), 0.35f, "Coral, Stones", "Den", "Algae", "90C8F0").Face(DungeonSurface.Trim, "r:Variolite")
				.Open("Current Shoulder", "Swept bare rock where the whole ocean leans on the ward.", KitShape.Basalt, SuiteAir.Undersea("2C6A84", 50f, 0.12f), 0.5f, "Coral, Stones", "Den", "Algae", "98D8FF")
				.Preset("Climb to the Unseen Moon", "Three thousand metres up, and still below the waves.", "climb 14 4 10, shaft, vistas 0, holes 4, traps 0.25, loops 3, close 1, fits 6.1", "cave 40 start, open 30 middle, built 30 high; 3", "storm giant, tidewalker > storm giant", "Study, Library")
				.Preset("The Brass Tide", "The rings turn. The doors turn with them.", "vault 10 7 6, vault, vistas 0, up, traps 0.7, locks 2, loops 2, scale 1.1, boss 3.1", "built 100", "clockwork soldier, tidewalker > bronze golem", "Study, Library, Chapel")
				.Preset("Where Sharks Turn", "They circle the summit. One goes across the middle.", "grounds 9 3 4, drowned, vistas 0, champions 4, holes 4, locks 0, loops 6", "open 60, cave 40; 5", "sharkfolk, merfolk > sharkfolk");

			Add(to, "Subsurface Ocean Vent", "Chimneys of metal and heat in a sea under a sky of ice.", "steam elemental, deepfin, crystal golem")
				.Land("r:Sulphide", "r:Chemoherm", "g:Basalt", "g:Silt*8C8478", "g:PathGrit")
				.Masonry("Iron*B89878", "Stone#4E4C4A", "Iron", "Iron")
				.Built("Smelter Bell", "A great iron bell let down over a vent, warm, wet, and working.", KitShape.Metal, SuiteAir.Steam(0.35f).Hazy("5C6C68", 45f).Lamps(), 0.5f, "Salt, AshHeap", "Forge, Store, Forge, Study", "Algae", "FFB060")
				.Cave("Chimney Hearts", "Inside the smokers: gold-flecked pipes and a wind of hot water held off by a hair.", KitShape.LavaTube, SuiteAir.Steam(0.5f).Hazy("4A4844", 40f).Lit("2A1E18").Lamps(), 0.35f, "Crystals, Salt, Coral", "Den", "None", "FF9850").Face(DungeonSurface.Trim, "c:Mineral_Chalcopyrite")
				.Open("Smoker Field", "Black towers pouring black cloud, white crabs on every ledge.", KitShape.Karst, SuiteAir.Undersea("22343C", 24f, 0.6f).Lit("1E1A18"), 0.45f, "Coral, Coral, Salt", "Den", "None", "FFA868").Face(DungeonSurface.Wall, "r:Sulphide")
				.Preset("Bell over the Fire", "They came for the metal. The bell has not been raised since.", "gauntlet 10 7 6, works, down, traps 0.8, vistas 0, holes 3, champions 2, boss 3.1", "built 70, cave 30 end; 1", "deepfin, steam elemental > iron golem", "Forge, Store")
				.Preset("The Black Towers", "In at the foot of one, out at the top of another.", "climb 14 7 10, shaft, vistas 0, scale 0.8, holes 6, champions 3, traps 0.3, boss 3.1", "open 35, cave 65; 6", "steam elemental, giant crab > lava elemental")
				.Preset("White Crab Pastures", "It is warm here. In all that dark, everything knows it.", "cavern 8 9 4, drowned, vistas 0, holes 1, champions 3, loops 4", "open 55, cave 45; 4", "giant crab, squidfolk > giant crab");

			Add(to, "Underwater Canyon", "A river's bed with no river in it: the sea keeps the shape.", "eelfolk, sharkfolk, drowned one")
				.Land("r:Limestone*A8C0C0", "r:Greywacke*A0B8BC", "g:Silt", "g:Gravel", "g:PathMud")
				.Masonry("Stone#8E8A7E", "g:Flagstone*A0B0AC", "Stone#6A665A", "Timber#5A4A38")
				.Built("Canyon Wall Cells", "Doors halfway up a cliff that only fish could reach.", KitShape.Temple, SuiteAir.Sunken("3C6C74", 0.55f), 0.5f, "Coral, Bones", "Tomb, Chapel, Tomb, Store", "Algae", "A8E8E0")
				.Cave("Scour Holes", "Kettles and pipes ground smooth by gravel that rode the floods.", KitShape.Karst, SuiteAir.Sunken("345C64", 0.8f), 0.3f, "Stones, Stones", "Den", "Algae", "98E0E0")
				.Open("Canyon Bed", "Boulders and silt between two walls of rock and one of water overhead.", KitShape.Usual, SuiteAir.Undersea("24505C", 34f, 0.1f), 0.5f, "Stones, Stones, Driftwood", "Den", "Algae", "90E0E8")
				.Preset("The Mud River", "It comes down once an age, all at once. It is late.", "rift 16 3 9, rift, vistas 0, holes 6, champions 3, locks 2, scale 1.25, boss 3.3", "open 55, cave 45; 8", "eelfolk, sharkfolk > sea serpent")
				.Preset("Doors in the Wall", "The canyon people buried their dead where the current would talk to them.", "crypt 13 6 9, undercroft, vistas 0, up, loops 2, traps 0.3, champions 2", "built 75, cave 25 start; 2", "drowned one, specter > wraith", "Tomb, Chapel, Ossuary")
				.Preset("Kettle and Chain", "A hole, a pool, a hole.", "descent 14 2 10, drowned, vistas 0, holes 8, locks 1, scale 1.05, secrets 1, boss 3.5", "cave 90, built 10 end; 1", "eelfolk, giant eel > hydra");
		}
	}
}
#endif
