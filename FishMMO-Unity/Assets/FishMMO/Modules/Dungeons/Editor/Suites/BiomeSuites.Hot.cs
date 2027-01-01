#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Sand, salt, dry grass and fire.</summary>
	public static partial class BiomeSuites
	{
		private static void Hot(List<BiomeSuite> to)
		{
			Add(to, "Desert", "Tombs cut in Nubian stone, and the sand always coming in after.", "mummy, sandstrider, skeleton")
				.Land("r:Sandstone*E8C49C", "g:CliffNubian", "g:SandErg", "g:SandRedSheet", "g:PathCamelPad")
				.Masonry("Sandstone#B0703E", "g:FlagstoneSlabPaving", "Sandstone#C08A5A", "Timber#8A6A48")
				.Built("Sand Kings' Tomb", "Painted halls, straight shafts, and drifts in every corner.", KitShape.Temple, SuiteAir.Sand(0.12f).Hazy("B08A5C", 90f), 0.35f, "SandDrift, SandDrift, Bones", "Tomb, Tomb, Chapel, Store", "None", "FFC078")
				.Cave("Wind Slots", "Red walls polished in waves, a strip of sky where the roof is thin.", KitShape.Usual, SuiteAir.Dry(0.4f), 0.35f, "SandDrift, Stones")
				.Open("Among the Dunes", "Hollow sand between slip faces, with a wall showing here and there.", KitShape.Usual, SuiteAir.Sand(0.6f), 0.5f, "SandDrift, SandDrift, SandDrift")
				.Preset("Tomb of the Sand King", "Down past the false tomb and the second false tomb.", "vault 11 6 7, monument, traps 0.8, ruin 0.25", "built 90, cave 10 secret; 1", "mummy, skeleton > mummy", "Tomb, Chapel, Store")
				.Preset("Slot Canyon", "One can touch both walls. Something has scratched them higher up.", "rift 12 4 6, rift, holes 3, vistas 7, traps 0.15", "cave 70, open 30 end; 3", "sandstrider, scorpion > giant serpent")
				.Preset("City under the Erg", "The dunes moved on, and there were streets.", "ruin 13 9 4, court, vistas 8, secrets 4, boss 3", "open 45, built 55; 7", "dust wraith, mummy > sand golem", "Store, Library, Forge");

			Add(to, "High Desert", "Cliff houses and juniper mesas: cold nights, long views, no water.", "birdfolk, gnoll, sand elemental")
				.Land("r:Sandstone", "g:Sandstone", "g:Sand", "g:Gravel", "g:PathSand")
				.Masonry("Adobe#C09A80", "Adobe#A08A6A", "Timber#8A6A48", "Timber#8A6A48")
				.Built("Cliff Town", "Mud-plastered rooms in a cave mouth, doorways shaped like keys.", KitShape.Wood, SuiteAir.Dry(0.35f), 0.5f, "SandDrift, Stones", "Den, Store, Chapel, Den", "None", "FFBE80")
				.Cave("Mesa Hollows", "Dry alcoves, soot on the roof, hand prints as high as a hand goes.", KitShape.Usual, SuiteAir.Dry(0.2f), 0.4f, "Stones, Bones")
				.Open("Mesa Top", "Slickrock and gravel, and an edge all the way round.", KitShape.Usual, SuiteAir.Sand(0.2f).Hazy("C8B49C", 180f), 0.55f, "Stones")
				.Preset("The Empty Houses", "They pulled the ladders up. Nobody ever pulled them down.", "climb 13 10 9, shaft, loops 2, vistas 15, traps 0.05", "built 70, cave 30 start; 1", "birdfolk, harpy > cockatrice", "Den, Store")
				.Preset("Mesa to Mesa", "Rock bridge, mesa, rock bridge. Mind the wind.", "grounds 10 2 6, rift, up, vistas 16, holes 2, champions 3, boss 3.3", "open 75, built 25 end; 2", "gnoll, sand elemental > thunder lizard", "Barracks, Forge")
				.Preset("The Ladder Rooms", "Each round room has a hole in its floor. Each hole has a ladder.", "descent 11 4 7, vault, locks 1, traps 0.2, scale 1.15", "built 60, cave 40 end; 2", "spirit, shade > duskherald", "Tomb, Study");

			Add(to, "Oasis", "Mud-brick, palm and cisterns: a garden with its roots in something older.", "sandstrider, naga, human")
				.Land("r:Sandstone", "g:Sandstone*E0D0B0", "g:Grass", "g:Mud", "g:PathLoam")
				.Masonry("Adobe#B8A68A", "Sandstone#D8C4A2", "Timber#8A6A48", "Timber#8A6A48")
				.Built("Cistern House", "Pillared tanks, green at the water line, cool as nowhere else for a week's ride.", KitShape.Adobe, SuiteAir.Damp(0.6f).Misty("8CB0A4", 0.35f, 0.5f), 0.3f, "Moss, SandDrift", "Store, Chapel, Den", "Algae", "FFD094")
				.Cave("Spring Caves", "Maidenhair and wet stone where the water comes up.", KitShape.Karst, SuiteAir.Growing(0.25f), 0.3f, "Moss, Moss, Dripstone")
				.Open("Date Garden", "Small walled plots, running water, too much shade to see far.", KitShape.Usual, SuiteAir.Leaves("A8A048", 0.15f).And(DungeonMotes.Fireflies(0.08f)), 0.15f, "Moss, Driftwood")
				.Preset("The Thousand Pillars", "A lake with a roof, wide as a town, black as a well.", "maze 10 5 4, drowned, scale 1.4, traps 0.25, secrets 3, holes 0", "built 90, cave 10 end; 1", "naga, eelfolk > water elemental", "Store, Chapel")
				.Preset("Garden Tax", "The gardeners take a finger for a fig.", "grounds 7 6 3, court, champions 1, locks 2, secrets 3", "open 65, built 35 end; 3", "sandstrider, serpentfolk > gorgon", "Store, Den")
				.Preset("What Fills the Well", "Follow the water back to where it has no business being.", "cavern 11 3 7, cavern, holes 2, traps 0.15, vistas 0, boss 3.5", "built 25 start, cave 75; 1", "lizardfolk, giant serpent > hydra");

			Add(to, "Badlands", "Tuff country: cities dug downward, chimneys with doors in them.", "molefolk, ratfolk, kobold")
				.Land("r:Tuff", "g:CliffIgnimbrite", "g:AshLapilliSteppe", "g:TuffRilled", "g:PathTuffSteps")
				.Masonry("Sandstone#D8C4A2", "Sandstone#CDB89C", "Monolith#C8A090", "Timber#8A6A48")
				.Built("Underground City", "Rooms scooped from soft rock, round doors that roll shut.", KitShape.Temple, SuiteAir.Dry(0.35f).Lit("26211C"), 0.3f, "Stones", "Store, Den, Chapel, Den, Library", "None", "FFD0A0")
				.Cave("Rain Gullies", "Ash the water has cut into pleats and pipes.", KitShape.Usual, SuiteAir.Dry(0.55f), 0.65f, "AshHeap, Stones", "Mine, Den")
				.Open("Fairy Chimneys", "Cones with stone hats, and windows where no window should be.", KitShape.Usual, SuiteAir.Sand(0.1f).Hazy("D4BCA8", 200f), 0.45f, "Stones, AshHeap")
				.Preset("Eight Floors Down", "A whole people lived here a season at a time, with the door rolled shut.", "descent 15 12 10, undercroft, locks 4, traps 0.35, holes 3, scale 0.8", "built 85, cave 15 start; 1", "molefolk, ratfolk > minotaur", "Store, Den, Chapel, Library")
				.Preset("The Dovecote", "Chimney by chimney, window by window, up.", "climb 13 6 9, shaft, scale 0.75, vistas 12, holes 5", "open 30 start, built 70; 3", "harpy, birdfolk > cockatrice", "Den, Chapel")
				.Preset("Pleated Hills", "Dead ends, all of them; except that one of them is not.", "maze 10 4 6, rift, scale 1, secrets 7, loops 4, vistas 3", "cave 75, open 25 middle; 4", "kobold, carrion bloat > basilisk");

			Add(to, "Savanna", "Stone enclosures on granite whalebacks, and the pans they watch over.", "lionfolk, hyenafolk, catfolk")
				.Land("r:Gneiss*D8B898", "g:CliffMatopo", "g:GrassDryTawnyVeld", "g:SandGraniteSandveld", "g:PathSingleFile")
				.Masonry("Fieldstone#8A8076", "Earth#9A6A40", "Fieldstone#2E2A26", "Timber#5A3A24")
				.Built("Great Enclosure", "Mortarless walls that never meet at a corner, patterned near the top.", KitShape.Rough, SuiteAir.Dry(0.4f), 0.35f, "Stones, SandDrift", "Chapel, Store, Forge, Den", "None", "FFB86C")
				.Cave("Balancing Rocks", "Gaps under boulders that have been about to fall since the beginning.", KitShape.Usual, SuiteAir.Dry(0.25f), 0.5f, "Stones, Bones, Bones")
				.Open("Kill Site", "Tawny grass, white bone, flat-topped shade.", KitShape.Usual, SuiteAir.Leaves("D0A850", 0.08f).Hazy("D8C090", 220f), 0.35f, "Bones, Stones")
				.Preset("The Walls without Corners", "Passage within passage, winding in to a tower with no door.", "maze 7 5 3, undercroft, scale 1.2, loops 3, vistas 5, traps 0.3, boss 3.3", "built 100", "lionfolk, catfolk > rune guardian", "Chapel, Forge, Store")
				.Preset("Hyena Court", "They hold it at night. Everyone is found guilty.", "grounds 13 4 4, court, champions 4, loops 3, traps 0.05", "open 60, cave 40 end; 3", "hyenafolk, gnoll > manticore")
				.Preset("Reef of Gold", "Old workings, thin and steep, that follow one yellow line.", "descent 13 2 9, works, traps 0.55, holes 8, shortcuts 2, boss 3.1", "cave 70, built 30 start; 1", "kobold, giant spider > earth elemental", "Mine, Forge");

			Add(to, "Scrubland", "Missions, caliche cellars and arroyos full of thorns.", "gnoll, scorpion, skeleton")
				.Land("r:Caliche", "g:CliffMylonite", "g:SoilBajadaLoam", "g:CalicheBench", "g:PathClearedTrail")
				.Masonry("Adobe#C8B494", "Fieldstone#CEBEA2", "Plaster#D8B890", "Timber#4A3424")
				.Built("Silent Mission", "Adobe a metre thick, a bell wall, and dust in the font.", KitShape.Adobe, SuiteAir.Dry(0.55f), 0.55f, "SandDrift, Bones", "Chapel, Library, Store, Den", "None", "FFC482")
				.Cave("Caliche Crusts", "Undermined hardpan: a white roof over brown nothing.", KitShape.Salt, SuiteAir.Dry(0.45f), 0.7f, "Stones, Roots, Bones")
				.Open("Arroyo", "A dry river with steep sides and mesquite along its bed.", KitShape.Usual, SuiteAir.Sand(0.25f), 0.45f, "Stones, Driftwood, Roots")
				.Preset("The Bell Wall", "Three bells hung here. One is still rung.", "halls 8 5 4, court, up, champions 2, ruin 0.55, vistas 7", "open 20 start, built 80; 1", "skeleton, specter > hollow priest", "Chapel, Library, Tomb")
				.Preset("Flash Flood", "It was dry this morning, says everyone who ever drowned here.", "rift 15 2 4, rift, holes 2, champions 3, vistas 1, boss 3.3", "open 65, cave 35 middle; 5", "gnoll, giant toad > sand worm")
				.Preset("Nest under the Hardpan", "The crust holds a horse. Usually.", "warren 10 11 6, undercroft, holes 8, champions 2, scale 0.9", "cave 100", "scorpion, giant beetle > scorpion");

			Add(to, "Steppe", "Kurgans and tile-fronted tombs in an ocean of feather grass.", "skeleton, wolffolk, centaur")
				.Land("r:Porphyry", "g:CliffPorphyrySopka", "g:GrassDryKovylSward", "g:SoilChestnut", "g:PathHordeRoad")
				.Masonry("Adobe#B8946A", "g:BrickSquareHorde", "Fieldstone#6A3E3A", "Timber#8A3A24")
				.Built("Horde Tomb", "Square brick, blue tile, a horse for each of the four winds.", KitShape.Adobe, SuiteAir.Dry(0.3f), 0.35f, "Bones, SandDrift", "Tomb, Armoury, Chapel, Store", "None", "FFC67E").Face(DungeonSurface.Trim, "Adobe#3A4A6A")
				.Cave("Log Chambers", "Larch trunks sunk in black earth, everything in them kept by the cold.", KitShape.Wood, SuiteAir.Frost(0.15f), 0.35f, "Roots, Bones, Icicles", "Tomb, Ossuary").Face(DungeonSurface.Wall, "Log#5A3A24").Face(DungeonSurface.Ceiling, "Log#5A3A24")
				.Open("Stone Riders", "Carved figures facing east in the grass, cups in their hands.", KitShape.Usual, SuiteAir.Leaves("D8D0A0", 0.18f).Hazy("C8C4A4", 220f), 0.3f, "Stones")
				.Preset("The Khan's Sleep", "He went down with forty guards. They were not told how long.", "vault 13 5 9, monument, champions 4, secrets 4, scale 1.05", "built 65, cave 35 end; 2", "skeleton, ghost knight > death knight", "Tomb, Armoury")
				.Preset("Four Winds", "A tomb in the middle, a rider at each side, and one has to ask them all.", "grounds 10 6 4, vault, locks 4, vistas 6, loops 5", "open 60, built 40 end; 5", "centaur, wight > headless rider")
				.Preset("Wolf Kurgan", "The wolves dug in from the side and found company.", "crypt 8 9 4, undercroft, secrets 2, loops 4, ruin 0.65", "cave 80, built 20 end; 1", "wolffolk, dire wolf > werewolf", "Tomb, Den");

			Add(to, "Salt Flat", "Everything here was dissolved once: salt halls, brine galleries, a white floor to the sky.", "sand elemental, mummy, glimmerling")
				.Land("r:Saltrock", "g:CliffSaltrock", "g:SaltAmoleCrust", "g:SaltEtchedCrust", "g:PathCuttersTrace")
				.Masonry("IceBlock#D8D2C6", "Fieldstone#3A3632", "Fieldstone#2A2624", "Timber#B8A888")
				.Built("Salt Cutters' Hall", "Blocks of salt on black basalt; the mortar is salt too.", KitShape.Salt, SuiteAir.Dry(0.2f).Lit("302C28"), 0.35f, "Salt, Salt", "Mine, Store, Chapel, Den", "None", "FFD0A8")
				.Cave("Halite Galleries", "Pink and grey bands, cube on cube, sweet air and no echo.", KitShape.Salt, SuiteAir.Dry(0.08f).And(DungeonMotes.FrostGlitter(0.2f)).Lit("302A2A"), 0.3f, "Salt, Salt, Crystals", "Mine", "None", "FFD8C0").Face(DungeonSurface.Trim, "r:Halite")
				.Open("The White Floor", "Flat as water, cracked in plates, with the far side floating.", KitShape.Salt, SuiteAir.Dry(0.1f).Hazy("E8E4DC", 130f), 0.3f, "Salt, Stones")
				.Preset("The Cutters' Cathedral", "They carved saints of it, then a nave for the saints.", "sanctum 11 8 7, monument, down, traps 0.15, champions 1", "built 50, cave 50; 5", "glimmerling, mummy > living statue", "Chapel, Mine, Library")
				.Preset("Brine Deep", "The lower the gallery, the older the sea.", "descent 13 9 9, cavern, holes 5, traps 0.25, champions 1, vistas 0, boss 3.1", "cave 90, open 10 start; 1", "ooze, sand elemental > crystal golem", "Mine")
				.Preset("Mirage Road", "A caravan on the horizon, always, and it is always waiting.", "gauntlet 14 1 3, rift, locks 1, champions 4, traps 0.3, scale 1.3, boss 5.1", "open 80, built 20 end; 1", "dust wraith, mummy > sand giant");

			Add(to, "Wasteland", "Slag, cracked earth and works that still smoke.", "ghoul, orc, plague walker")
				.Land("r:Breccia", "g:Rock*8A7A70", "g:CrackedEarth", "g:Ash", "g:PathRedEarth")
				.Masonry("Stone#5A5248+Charred", "g:Flagstone*8A7E74", "Iron", "Timber#2A2420")
				.Built("Burnt Works", "Furnace halls: soot to the roof beams, iron bent by its own heat.", KitShape.Metal, SuiteAir.AshFall(0.3f), 0.85f, "AshHeap, Stones, Bones", "Forge, Forge, Store, Barracks", "Charred", "FF9C58").Shapes(KitShape.Usual, KitShape.Usual, KitShape.Metal)
				.Cave("Slag Tunnels", "Holes in the heap, warm underfoot.", KitShape.LavaTube, SuiteAir.Fumes("8A7A4A", 0.3f), 0.75f, "AshHeap, Bones").Face(DungeonSurface.Trim, "r:Scoria")
				.Open("Cracked Pan", "Plates of dry mud, posts, wire, wind.", KitShape.Usual, SuiteAir.AshFall(0.25f).Hazy("8A705C", 90f), 0.85f, "Bones, Stones, AshHeap")
				.Preset("The Last Shift", "Bells, heat, hammers. No one has told them it is over.", "gauntlet 12 8 6, works, traps 0.85, champions 2, vistas 2, boss 3.1", "built 80, cave 20 middle; 3", "ashen dead, ghoul > iron golem", "Forge, Store")
				.Preset("Scrap Town", "Built of what the works left. Governed the same way.", "sprawl 10 12 3, court, holes 0, loops 8, ruin 0.8", "open 45, built 55; 8", "orc, goblin, gremlin > ogre", "Den, Forge, Barracks")
				.Preset("Heap", "Tunnels through a hill of ash, and the hill is not dead.", "warren 11 7 7, undercroft, traps 0.3, champions 2, holes 4, boss 3.1", "cave 75, open 25 start; 1", "plague walker, giant beetle > lava elemental");

			Add(to, "Volcanic", "Black columns, warm floors and cinder slopes under a red sky.", "cinderling, fire elemental, kobold")
				.Land("r:Basalt", "g:Basalt", "g:Ash", "g:Cinder", "g:PathAsh")
				.Masonry("Stone#2E2E30", "g:Basalt*B8ACA4", "Monolith#2A2624", "Timber#2A2420+Charred")
				.Built("Ember Hold", "Black ashlar round a heart of slow fire.", KitShape.Basalt, SuiteAir.Embers(0.2f), 0.45f, "AshHeap, Stones", "Forge, Armoury, Forge, Barracks", "Charred", "FF9048").Shapes(KitShape.Usual, KitShape.Usual, KitShape.Basalt)
				.Cave("Column Halls", "Six-sided pillars, floor to roof, fitted closer than any mason could.", KitShape.Basalt, SuiteAir.Embers(0.12f), 0.35f, "Stones, AshHeap")
				.Open("Cinder Slope", "Loose black grit that runs like water, glowing in the cracks.", KitShape.Usual, SuiteAir.AshFall(0.6f), 0.7f, "AshHeap, AshHeap, Stones")
				.Preset("Forge of the Mountain", "They tapped the mountain, and the mountain noticed.", "halls 13 7 7, works, traps 0.45, vistas 4, champions 3, close 1, fits 5.7", "built 70, cave 30 deep; 3", "fire giant, duergar > fire giant", "Forge, Armoury")
				.Preset("Giant's Organ", "The wind plays the columns. Tonight it is not the wind.", "sanctum 12 3 9, monument, vistas 5, secrets 1, holes 2, close 1, fits 5.7", "cave 85, open 15 end; 1", "fire giant, salamander > ember drake")
				.Preset("Over the Cinders", "Two steps up, one step back, to the lip of the crater.", "climb 11 3 4, rift, champions 4, vistas 7, holes 3, scale 1.2", "open 80, built 20 middle; 3", "magma hound, kobold > phoenix");

			Add(to, "Volcanic Cave", "Magma's own plumbing, not wholly cold.", "fire elemental, salamander, magma hound")
				.Land("r:Basalt*F0E2DA", "r:Basalt", "g:Basalt", "g:Pahoehoe", "g:PathGrit")
				.Masonry("Stone#4E4C4A+Charred", "Stone#2E2E30", "c:Magma_Banked", "Timber#1E1A14+Charred")
				.Built("Fire-Keepers' Cells", "Little black rooms round the vents, warm as bread.", KitShape.Basalt, SuiteAir.Embers(0.15f), 0.5f, "AshHeap, Bones", "Forge, Den, Chapel", "Charred", "FF8840").Face(DungeonSurface.Trim, "Stone#2E2E30")
				.Cave("Drained Chamber", "A bubble in the mountain, hung with stone that froze while it dripped.", KitShape.LavaTube, SuiteAir.Embers(0.35f), 0.4f, "AshHeap, Stones", "Den", "None", "FF7A30")
				.Cave("Glass Vents", "Obsidian, knife-bright, and yellow crusts where the gas gets out.", KitShape.Crystal, SuiteAir.Fumes("B8A040", 0.4f), 0.35f, "Crystals, Crystals, AshHeap", "Mine", "None", "FFA050", "glass").Face(DungeonSurface.Wall, "r:Obsidian").Face(DungeonSurface.Trim, "c:Mineral_NativeSulphur")
				.Open("Caldera Floor", "Crust over fire, with walls all round and one star overhead.", KitShape.Basalt, SuiteAir.AshFall(0.4f).And(DungeonMotes.Embers(0.3f)), 0.6f, "AshHeap, Stones").Face(DungeonSurface.Trim, "c:Magma_Banked")
				.Preset("The Mountain's Throat", "Down, and warmer, and down.", "descent 14 3 10, shaft, locks 1, holes 7, traps 0.4, vistas 0, boss 3.1", "cave 60, glass 25 middle, open 15 end; 3", "fire elemental, magma hound > lava elemental")
				.Preset("Knapper's Vein", "The best black glass in the world. Bring gloves.", "maze 10 9 6, works, traps 0.4, secrets 4", "glass 70, built 30 start; 2", "kobold, salamander > gorgon", "Mine, Den")
				.Preset("Crust Walk", "It holds if one keeps moving.", "cavern 8 2 4, rift, holes 6, loops 6, champions 3", "open 45, cave 55; 4", "cinderling, imp > ember drake");

			Add(to, "Volcanic Temple", "Stairs, altars and channels built to lead the fire somewhere.", "hellborn, cinderling, salamander")
				.Land("r:Andesite", "r:Basalt", "g:Cinder", "g:Basalt", "g:PathBasaltTrack")
				.Masonry("Monolith#2A2624", "g:Flagstone*7A706A", "Monolith#8A4A34*81A5CE", "Timber#3A2418")
				.Built("Fire Sanctuary", "Black walls, red posts, a gutter of embers down each side of the way.", KitShape.Temple, SuiteAir.Embers(0.3f), 0.3f, "AshHeap", "Chapel, Chapel, Library, Armoury", "None", "FF8038")
				.Cave("The Offering Shaft", "What was given to the mountain, and the way it was given.", KitShape.LavaTube, SuiteAir.Embers(0.45f), 0.5f, "Bones, AshHeap, Bones", "Ossuary, Den", "None", "FF6A28")
				.Open("Smoke Court", "A stepped court open to the smoke, a black pillar for each king.", KitShape.Basalt, SuiteAir.AshFall(0.3f), 0.45f, "AshHeap, Stones", "Chapel").Shapes(KitShape.Usual, KitShape.Usual, KitShape.Basalt)
				.Preset("The Ninth Altar", "Eight are for show.", "sanctum 13 7 9, monument, locks 4, traps 0.5, champions 4", "open 25 start, built 75; 2", "hellborn, imp > devil", "Chapel, Library")
				.Preset("Given to the Fire", "In where the offerings went in.", "crypt 13 2 9, shaft, holes 6, traps 0.55, secrets 1, down", "cave 65 start, built 35 end; 1", "ashen dead, salamander > pitborn", "Ossuary, Chapel")
				.Preset("Day of Ash", "The festival is on. The guests are part of it.", "gauntlet 11 6 4, court, champions 4, loops 2, scale 1.15, vistas 4", "open 50, built 50 end; 3", "cinderling, hellborn > cambion", "Chapel, Armoury, Barracks");

			Add(to, "Lava Tube", "Black pipes kilometres long, ribbed like a throat.", "kobold, gloomcrawler, basilisk")
				.Land("r:Platebasalt", "g:Basalt", "g:Pahoehoe", "g:Ash", "g:PathGrit")
				.Masonry("Stone#3C3C40", "g:Basalt", "Fieldstone#2A2624", "Timber#3A2A1A")
				.Built("Waystation", "Walls thrown across a tube to make rooms of it: doors, stores, bunks.", KitShape.LavaTube, SuiteAir.Dry(0.2f).Lit("17161A"), 0.4f, "Stones, AshHeap", "Store, Barracks, Den, Store", "None", "FFC088").Shapes(KitShape.LavaTube, KitShape.Usual, KitShape.Usual)
				.Cave("The Pipe", "Ledges mark where the fire stood, one above the other, and sank.", KitShape.LavaTube, SuiteAir.Dry(0.12f).Lit("131216"), 0.3f, "Stones")
				.Cave("Frozen Fire Falls", "Drips and curtains of glazed rock where one tube fell into the next.", KitShape.Karst, SuiteAir.Damp(0.15f).Lit("181416"), 0.35f, "Dripstone, Stones", "Den", "None", null, "falls").Face(DungeonSurface.Wall, "r:Hyaloclastite")
				.Open("Skylights", "The roof fell in here; ferns came to the light.", KitShape.LavaTube, SuiteAir.Leaves("6A8A4A", 0.05f).Misty("A0A8A8", 0.2f, 0.8f), 0.8f, "Stones, Moss, Stones")
				.Preset("The Long Pipe", "One tunnel. It is all one tunnel.", "gauntlet 16 2 4, rift, locks 2, traps 0.2, champions 2, vistas 0", "cave 75, open 25; 7", "gloomcrawler, giant bat > lindworm")
				.Preset("Braided Dark", "Tubes over tubes: the same echo from three directions.", "warren 14 6 9, cavern, holes 8, secrets 1, scale 0.9", "cave 60, falls 40 deep; 5", "kobold, basilisk > basilisk")
				.Preset("Kobold Post", "Tolls, traps, and a very small king.", "vault 8 8 4, fortress, traps 0.95, secrets 4, locks 2, scale 0.75", "built 80, cave 20 start; 1", "kobold > drake", "Store, Barracks, Armoury");

			Add(to, "Molten Surface", "Refuges on rafts of cooled rock. The sea around them is stone.", "lava elemental, fire giant, cinderling")
				.Land("r:Basalt*C8A898", "r:Scoria", "g:Pahoehoe", "g:Cinder", "g:PathAsh")
				.Masonry("Iron", "Stone#2E2E30", "Monolith#2A2624", "Iron")
				.Built("Crucible", "Plates, rivets and shutters round rooms one can just stand in.", KitShape.Metal, SuiteAir.Embers(0.35f).Lit("3A1A10"), 0.35f, "AshHeap", "Forge, Forge, Armoury, Store", "Charred", "FF6A28")
				.Cave("Under the Crust", "Cooled yesterday. Still ticking.", KitShape.LavaTube, SuiteAir.Embers(0.6f).Lit("421C10"), 0.25f, "AshHeap", "Den", "None", "FF5A1C").Face(DungeonSurface.Trim, "c:Magma_Banked")
				.Open("The Raft", "A black floe on a red sea, tilting a little.", KitShape.Basalt, SuiteAir.AshFall(0.3f).And(DungeonMotes.Embers(0.5f)).Lit("40200F").Hazy("A04A20", 60f), 0.55f, "AshHeap, Stones", "Den", "None", "FF6020").Face(DungeonSurface.Trim, "c:Magma_Banked")
				.Preset("Raft to Raft", "Do not stop on the small ones.", "grounds 11 1 4, rift, holes 6, champions 4, vistas 5, traps 0.35, locks 0, fits 3.1", "open 70, cave 30 middle; 6", "lava elemental, magma hound > phoenix")
				.Preset("The Crucible", "An iron house, built downward into the heat by people who need it.", "vault 12 4 9, works, down, traps 0.65, secrets 1, holes 2, close 1, fits 5.7", "built 75, cave 25 end; 1", "fire giant, forgeborn > fire giant", "Forge, Armoury")
				.Preset("Skin of the World", "Rooms that were not here last week and will not be next.", "cavern 10 6 6, cavern, holes 7, loops 8, shortcuts 0, champions 2, fits 3.8, wide 3.8, boss 12", "cave 80, open 20 end; 1", "dragon, cinderling > elder wyrm");

			Add(to, "Geyser Basin", "Turf houses on painted ground, and boiling water under the floor.", "steam elemental, frogfolk, troll")
				.Land("r:Rhyolite", "g:CliffRhyolitePainted", "g:SinterGeyseriteApron", "g:ClaySolfataraClay", "g:PathPonyTrod")
				.Masonry("Fieldstone#3A3836", "g:FlagstoneHella", "Fieldstone#B07A6A", "Timber#8A8478")
				.Built("Turf Bathhouse", "Black stone, silver boards, and steam up through the grates.", KitShape.Wood, SuiteAir.Steam(0.3f), 0.35f, "Moss, Moss", "Den, Store, Chapel", "Mossy", "FFD8B0")
				.Cave("Boiling Pipes", "White sinter, warm rain, and a rumble that keeps time.", KitShape.Karst, SuiteAir.Steam(0.55f), 0.25f, "Dripstone, Salt", "Den, Den, Mine").Face(DungeonSurface.Wall, "r:Sinter").Face(DungeonSurface.Ceiling, "r:Sinter*C8B8A8")
				.Open("Painted Terraces", "Rose, ochre and green shelves, each with its pool.", KitShape.Karst, SuiteAir.Steam(0.35f).Hazy("C8D0D0", 80f), 0.35f, "Moss, Stones, Salt").Face(DungeonSurface.Trim, "g:SinterThermophileMat")
				.Preset("Every Eleven Minutes", "Count, cross, count.", "gauntlet 9 7 4, rift, traps 0.95, champions 1, loops 1, vistas 3", "open 40 start, cave 60; 4", "steam elemental, giant toad > water elemental")
				.Preset("The Troll's Bath", "The water is just right. It is occupied.", "halls 8 6 4, drowned, up, scale 1.35, traps 0.1, champions 2, boss 3", "built 65, open 35 middle; 3", "troll, frogfolk > snow troll", "Barracks, Store")
				.Preset("Sinter Stair", "White steps grown, not cut, going down in clouds.", "cavern 14 8 10, cavern, holes 3, scale 1.1, secrets 4, vistas 0", "cave 100", "frogfolk, steam elemental > giant eel");

			Add(to, "Sulphur Flats", "Yellow ground, bad air, and people who mine it all the same.", "imp, salamander, plague walker")
				.Land("r:Sulphur", "r:Alunite", "g:Sulphur", "g:Sulphur*C8B898", "g:PathAsh")
				.Masonry("Stone#6A6458", "g:Flagstone*C8BC88", "Fieldstone#5A5240", "Timber#4A3A2A")
				.Built("Brimstone Works", "Retorts, chutes and rows of hooks for masks.", KitShape.Usual, SuiteAir.Fumes("C8B848", 0.3f), 0.55f, "Salt, AshHeap", "Forge, Store, Mine, Den", "None", "A8B8FF")
				.Cave("Yellow Throats", "Needles of brimstone round holes that breathe.", KitShape.Crystal, SuiteAir.Fumes("D8C840", 0.5f), 0.35f, "Crystals, Crystals, Salt", "Mine", "None", "90A8FF").Face(DungeonSurface.Trim, "c:Mineral_NativeSulphur")
				.Open("Fumarole Field", "A crust that rings hollow, and blue flames after dark.", KitShape.Salt, SuiteAir.Fumes("D0C468", 0.4f).Hazy("C8BC78", 70f), 0.5f, "Salt, Stones", "Mine", "None", "7C98FF")
				.Preset("The Blue Fires", "At night the ground burns, quite quietly.", "grounds 8 5 4, cavern, champions 3, holes 3, traps 0.55, vistas 2", "open 75, cave 25 end; 2", "imp, salamander > hellborn")
				.Preset("Mask Row", "One mask is missing from its hook.", "halls 11 9 6, works, traps 0.5, secrets 5, vistas 0, ruin 0.6", "built 80, cave 20 deep; 1", "plague walker, zombie > flesh golem", "Forge, Store, Mine")
				.Preset("Breath of the Pit", "It breathes in for longer than it breathes out.", "descent 14 3 10, shaft, scale 1.2, locks 2, holes 5, traps 0.15, boss 2.9", "cave 85, open 15 start; 1", "imp, giant bat > demon");
		}
	}
}
#endif
