#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Other worlds. Where there is no air there is no flame, no drip and no drift: lamps, hard black shadows, and dust that
	/// lies where it was left.
	/// </summary>
	public static partial class BiomeSuites
	{
		private static void Strange(List<BiomeSuite> to)
		{
			Add(to, "Crater", "A ring of broken hills round something that arrived.", "riftspawn, stone golem, cragborn")
				.Land("r:Suevite", "r:Breccia", "g:Gravel", "g:Ash", "g:PathGrit")
				.Masonry("Stone#4E4C4A", "g:Flagstone*A09890", "Stone#34323E", "Timber#3A2A1E")
				.Built("Impact Vaults", "Digs, props and a wall built in a hurry round the thing at the middle.", KitShape.Rough, SuiteAir.Dry(0.6f), 0.6f, "Stones, AshHeap", "Study, Mine, Store, Barracks", "Charred", "D8C8FF")
				.Cave("Shattered Ground", "Rock broken, melted and set again with the pieces every way up.", KitShape.Crystal, SuiteAir.Dry(0.35f), 0.85f, "Stones, Crystals, Stones", "Mine, Den").Face(DungeonSurface.Trim, "c:Mineral_Tektite")
				.Open("Crater Bowl", "Raked, rayed and scorched, with the rim for a horizon.", KitShape.Regolith, SuiteAir.AshFall(0.15f).Hazy("9C948C", 140f), 0.75f, "Stones, Stones, AshHeap")
				.Preset("What Fell", "Rim, slope, dig, and the hole it made on the way in.", "descent 12 5 6, shaft, vistas 6, holes 2, traps 0.2, champions 3", "open 40 start, built 35 middle, cave 25 end; 3", "riftspawn, human > void spawn", "Study, Mine")
				.Preset("Shock Lines", "Every crack runs away from the middle. Every crack comes back.", "maze 10 11 6, rift, traps 0.05, holes 4, secrets 3, vistas 1, fits 3.1", "cave 85, built 15 start; 1", "stone golem, cragborn > earth elemental")
				.Preset("The Rim Watch", "They built a wall facing inward.", "climb 8 8 4, fortress, vistas 14, champions 3, locks 1, loops 2, boss 3.3", "built 60, open 40 middle; 4", "human, animated armor > rune guardian", "Barracks, Store, Study");

			Add(to, "Impact Basin", "A sea of old lava as wide as a country, with a buried floor.", "stone golem, void spawn, clockwork soldier")
				.Land("r:Norite", "r:Anorthosite*A8A8AC", "g:Regolith", "g:Regolith*B8B4B0", "g:PathGrit")
				.Masonry("g:Regolith*C8C0B8", "Stone#4E4C4A", "Iron", "Iron")
				.Built("Buried Galleries", "Halls sunk in dust to keep the sky's stones off.", KitShape.Regolith, SuiteAir.Airless(0.2f), 0.35f, "Stones", "Store, Barracks, Study, Forge", "None", "E8F0FF").Shapes(KitShape.Metal, KitShape.Usual, KitShape.Metal)
				.Cave("Melt Sheet", "The basin's lid of glassy black rock, cracked as it cooled, hollow below.", KitShape.Basalt, SuiteAir.Airless(0.1f), 0.4f, "Stones, Crystals", "Mine", "None", "D8E4FF")
				.Open("Basin Floor", "Flat grey dust, a boulder's long shadow, stars at noon.", KitShape.Regolith, SuiteAir.Airless(0.3f), 0.5f, "Stones, Stones", "Den", "None", "F0F4FF")
				.Preset("The Second Floor of the World", "Below the dust the lid; below the lid the hole; and in the hole a light.", "descent 17 6 10, shaft, vistas 0, locks 3, holes 5, scale 1.2, fits 3.1, boss 6.5", "open 20 start, built 25, cave 55 deep; 4", "stone golem, void spawn > elder giant", "Mine, Study")
				.Preset("Long Shadow", "It is always one boulder behind.", "grounds 13 2 3, cavern, champions 3, vistas 0, loops 5, traps 0, scale 1.5", "open 85, built 15 end; 1", "void spawn, phantom > void spawn")
				.Preset("Storehouse of a Dead Star", "Everything is labelled. The labels move.", "sprawl 8 8 4, vault, vistas 0, holes 2, traps 0.6, locks 2, champions 2, boss 3.1", "built 90, open 10 middle; 2", "clockwork soldier, gremlin > iron golem", "Store, Forge, Study");

			Add(to, "Regolith Plain", "Grey dust, black sky, and vaults with very good seals.", "clockwork soldier, void spawn, living statue")
				.Land("r:Anorthosite", "g:Rock*B4B4B4", "g:Regolith", "g:Dust", "g:PathGrit*C0C0C0")
				.Masonry("Iron*D8DCE0", "Marble*C8CCD0", "Iron", "Iron")
				.Built("Sealed Vault", "Round doors, white floors, lamps that come on a room ahead.", KitShape.Metal, SuiteAir.Airless(0.08f).Lit("26282C"), 0.1f, "Stones", "Library, Study, Store, Tomb", "None", "D0E8FF")
				.Cave("Dust Hollows", "Voids under the plain with walls like packed snow, holding every print ever made.", KitShape.Regolith, SuiteAir.Airless(0.4f), 0.3f, "Stones", "Den", "None", "E0ECFF")
				.Open("Quiet Field", "Mounds, pits and one straight line of footprints.", KitShape.Regolith, SuiteAir.Airless(0.2f), 0.35f, "Stones", "Den", "None", "F0F4FF")
				.Preset("One Set of Footprints", "They lead in. Whoever left them was barefoot.", "crypt 10 4 6, undercroft, locks 1, secrets 4, traps 0.15, vistas 0, ruin 0.2", "open 25 start, built 75; 1", "living statue, void spawn > gazer", "Tomb, Library")
				.Preset("The Vault That Counts", "Each door says a number. The numbers are going down.", "vault 16 4 7, vault, traps 0.75, holes 0, locks 4, champions 3, vistas 0, ruin 0.05, boss 3.3", "built 90, cave 10 deep; 1", "clockwork soldier, animated armor > rune guardian", "Store, Study, Library")
				.Preset("Soft Ground", "It takes a footprint. It takes the foot.", "cavern 10 9 6, cavern, holes 8, scale 1.05, vistas 0, champions 2, loops 6, boss 3.3", "cave 70, open 30 middle; 4", "sand elemental, void spawn > sand worm");

			Add(to, "Rille", "A dead lava river's trench, roofed over in places, winding out of sight.", "crystal golem, gloomcrawler, void spawn")
				.Land("r:Dolerite", "g:Basalt*A8A4A4", "g:Regolith", "g:Basalt", "g:PathGrit")
				.Masonry("Slate#34383E", "Slate#4A5058", "Iron", "Iron")
				.Built("Bridge House", "A keep hung across the trench from wall to wall.", KitShape.Metal, SuiteAir.Airless(0.12f), 0.3f, "Stones", "Barracks, Armoury, Store, Study", "None", "C8D8FF")
				.Cave("The Roofed Reach", "Where the river of fire skinned over, drained and left its tunnel.", KitShape.LavaTube, SuiteAir.Airless(0.15f).Lit("121216"), 0.35f, "Stones, Crystals", "Den", "None", "B8D0FF")
				.Open("Trench Floor", "Boulder to boulder along the bottom, with a crooked strip of stars above.", KitShape.Basalt, SuiteAir.Airless(0.3f), 0.6f, "Stones, Stones", "Den", "None", "E0E8FF")
				.Preset("The Winding Trench", "In the open, under the roof, in the open; and it never runs straight.", "rift 13 5 4, rift, wander, vistas 0, locks 1, loops 4, holes 3, fits 3.1", "open 50, cave 50; 9", "gloomcrawler, crystal golem > lindworm")
				.Preset("Two Gates", "The house on the bridge has two gates and holds both against each other.", "gauntlet 11 5 7, fortress, up, vistas 0, traps 0.55, champions 4, locks 4, scale 1.05, boss 3.1", "built 75, open 25 start; 1", "animated armor, clockwork soldier > iron golem", "Barracks, Armoury")
				.Preset("Glass Beads", "They glitter all along the tunnel. They roll toward one, uphill.", "cavern 9 4 4, cavern, vistas 0, holes 3, secrets 3, champions 2, scale 1.3, fits 3.1", "cave 90, open 10 end; 1", "crystal golem, void spawn > crystal golem");

			Add(to, "Radiation Plain", "Bright ice and stone under a planet that never stops shouting.", "mindreaver, crystal golem, void spawn")
				.Land("r:Troctolite", "g:Rock*C0A898", "g:Regolith*D8B8A0", "g:Lineae", "g:PathGrit")
				.Masonry("Stone#66646A*D0E0C8", "g:Flagstone*A0A898", "Iron*A8B8A0", "Iron")
				.Built("Lead-Lined Cloister", "Grey plate, thick doors, a dial on each wall and all of them high.", KitShape.Metal, SuiteAir.Airless(0.1f).Lit("1C2A1A"), 0.4f, "Stones, Crystals", "Study, Chapel, Store, Barracks", "None", "B0FF90")
				.Cave("Glowing Fissures", "Rock that has soaked up so much it has begun to give it back.", KitShape.Crystal, SuiteAir.Glow("98F070", 0.15f), 0.45f, "Crystals, Crystals, Stones", "Mine", "None", "A0FF80").Face(DungeonSurface.Trim, "c:Mineral_Antozonite")
				.Open("Burnt-White Plain", "Frost, dust and brown streaks in the glare; the shade is the only door.", KitShape.Regolith, SuiteAir.Airless(0.35f).Lit("282420"), 0.65f, "Stones, Crystals", "Den", "None", "C8FFB0")
				.Preset("Shade to Shade", "Count to forty in the light. No more.", "gauntlet 14 6 3, rift, up, vistas 0, locks 2, traps 0.7, champions 3, scale 1.25, loops 2, fits 3.1", "open 60, built 40; 7", "void spawn, crystal golem > gazer", "Barracks, Store")
				.Preset("Order of the High Needle", "They came to listen. The planet answered.", "sanctum 13 4 6, vault, down, vistas 0, traps 0.4, locks 3, secrets 5, boss 6.5", "built 85, cave 15 end; 1", "mindreaver, hivemind > elder giant", "Chapel, Study")
				.Preset("Green Seam", "It would light a city, or empty one.", "warren 11 8 7, works, vistas 0, holes 3, traps 0.35, scale 0.95, champions 2, fits 3.1", "cave 80, built 20 start; 1", "crystal golem, brain leech > crystal golem", "Mine, Store");

			Add(to, "Dust Sea", "Powder deep enough to sail, over a world that was dry before it was still.", "dust wraith, sand worm, clockwork soldier")
				.Land("r:Carbonatite*E0B890", "g:Rock*C8A890", "g:Dust", "g:Regolith*D0B8A0", "g:PathDryEarth")
				.Masonry("Sandstone#C4B494*E0C8B0", "Sandstone#9A927C", "Iron", "Timber#7A6A52")
				.Built("Dust-Sailors' Port", "Piers, sail lofts and locks for keeping the sea out, if it were a sea.", KitShape.Temple, SuiteAir.Dry(0.8f).Hazy("C0A080", 60f).Lamps(), 0.6f, "SandDrift, SandDrift, Driftwood", "Store, Barracks, Store, Study", "None", "FFD8B0")
				.Cave("Below the Powder", "Caked walls round a hollow nobody should have found.", KitShape.Regolith, SuiteAir.Dry(0.7f).Hazy("A88868", 40f).Lamps(), 0.4f, "SandDrift, Bones")
				.Open("Dust Swell", "Long soft waves that were not there yesterday.", KitShape.Regolith, SuiteAir.Sand(0.9f).Hazy("D0AC88", 35f).Lamps(), 0.3f, "SandDrift, SandDrift, SandDrift, Bones")
				.Preset("Drowned Harbour", "The tide of dust came in over the piers and stopped at the third floor.", "ruin 10 10 6, drowned, down, vistas 4, holes 6, shortcuts 2, champions 2, boss 5.1", "open 30 start, built 70; 3", "dust wraith, skeleton > sand giant", "Store, Barracks")
				.Preset("Wormwake", "The furrow is fresh. It goes the same way.", "cavern 14 1 6, rift, vistas 0, scale 1.45, holes 4, loops 0, champions 3, fits 3.3", "cave 65, open 35 start; 2", "sand worm, scorpion > sand worm")
				.Preset("Dead Calm", "No wind, nine ships, and lights in every one.", "grounds 8 8 3, vault, vistas 1, locks 3, champions 2, secrets 4, loops 4", "open 55, built 45; 6", "clockwork soldier, dust wraith > ghost knight", "Barracks, Study, Store");

			Add(to, "Cryovolcanic Plain", "Volcanoes of slush, and pipes of ice they left behind.", "ice elemental, frostsprite, ice golem")
				.Land("i:AmmoniaHydrate", "g:Ice", "g:Frost", "g:Lineae", "g:PathSnow")
				.Masonry("i:AmmoniaHydrate", "IceBlock#E8EEF4", "Iron", "Iron")
				.Built("Brine Pump Hall", "Machines that drank the volcano, frozen in the middle of a swallow.", KitShape.Metal, SuiteAir.Airless(0.1f).And(DungeonMotes.FrostGlitter(0.3f)).Lit("1E2830"), 0.45f, "Icicles, Salt", "Forge, Store, Study, Forge", "None", "A8E8FF").Shapes(KitShape.Ice, KitShape.Usual, KitShape.Metal)
				.Cave("Slush Pipes", "Ropes, ledges and lobes: a lava tube's every feature, in blue.", KitShape.LavaTube, SuiteAir.BlueIce(0.05f).Lamps(), 0.3f, "Icicles, Crystals", "Den", "None", "90D8FF")
				.Open("Frost Fallout", "A cone, a plume, and its snow coming down perfectly straight.", KitShape.Ice, SuiteAir.Snowfall(0.35f).Lit("22303A").Lamps(), 0.45f, "SnowDrift, SnowDrift, Icicles", "Den", "None", "B0E8FF")
				.Preset("Cold Eruption", "The mountain is filling. One can hear it from inside.", "climb 13 9 9, shaft, vistas 5, holes 5, champions 3, traps 0.35, fits 2.9", "cave 60, open 40 end; 5", "ice elemental, frostsprite > frost drake")
				.Preset("The Frozen Swallow", "The pumps stopped on the stroke. So did the crew.", "halls 10 4 6, works, vistas 0, traps 0.6, ruin 0.45, locks 1, champions 2, boss 3.1", "built 85, cave 15 deep; 1", "frozen dead, clockwork soldier > ice golem", "Forge, Store, Study")
				.Preset("Pipes under Pipes", "Whichever way it once flowed, that is not the way out.", "maze 16 5 9, rift, holes 7, vistas 0, scale 0.9, traps 0.1, secrets 3, loops 5, fits 2.9, boss 3.1", "cave 100", "ice elemental, ice wraith > ice golem");

			Add(to, "Ice Geyser Field", "Cracks that throw the sea at the sky.", "undine, frostsprite, ice wraith")
				.Land("r:SulcusIce", "r:MarineIce", "g:Snow", "g:Ice", "g:PathSnow")
				.Masonry("IceBlock#E0DAD0*D8ECF4", "i:Stratified", "IceBlock#DFE7F0", "Iron")
				.Built("Plume Watchers' House", "Benches, slates and shutters, all facing the crack.", KitShape.Ice, SuiteAir.Frost(0.55f).Lit("22303A").Lamps(), 0.35f, "Icicles, SnowDrift", "Study, Library, Den, Store", "None", "B8F0FF")
				.Cave("Vent Shafts", "Straight sides, a wet floor, and a sound like breath before a word.", KitShape.Ice, SuiteAir.Steam(0.35f).Hazy("8CB8CC", 45f).Lamps(), 0.25f, "Icicles, Icicles, Salt", "Den", "None", "98E0FF")
				.Open("Curtain Field", "Sheets of ice spray standing along the cracks, bright as glass.", KitShape.Ice, SuiteAir.Snowfall(0.6f).And(DungeonMotes.FrostGlitter(0.5f)).Lamps(), 0.4f, "SnowDrift, Icicles, Crystals", "Den", "None", "C0F0FF")
				.Preset("Between Two Breaths", "The shaft fires, rests, fires. It is resting.", "descent 14 2 10, shaft, vistas 0, locks 2, holes 7, traps 0.85, scale 1.1, champions 1", "cave 80, open 20 start; 1", "undine, frostsprite > water elemental")
				.Preset("The Shining Curtains", "Walls of light, with doors in them if one is quick.", "maze 11 4 3, rift, vistas 7, scale 1.3, traps 0.35, holes 0, loops 5, secrets 2", "open 75, cave 25 end; 2", "ice wraith, frostsprite > celestial")
				.Preset("House of Slates", "Each slate has a time on it. The last is now.", "crypt 8 8 4, undercroft, traps 0.25, champions 1, locks 2, up, secrets 5", "built 80, cave 20 secret; 1", "specter, ice wraith > duskherald", "Study, Library, Den");

			Add(to, "Nitrogen Ice Field", "Pale polygons, slowly turning over, too cold for anything one would call alive.", "ice golem, void spawn, phantom")
				.Land("r:NitrogenIce", "r:WaterIce*F0D8C8", "g:Frost", "g:Ice*F0E4DC", "g:PathSnow")
				.Masonry("IceBlock#EDF2FA*F0DCE0", "IceBlock#EDF2FA", "Iron", "Iron")
				.Built("Cold Archive", "Memories kept in glass, where nothing will ever stir them.", KitShape.Crystal, SuiteAir.Airless(0.05f).And(DungeonMotes.FrostGlitter(0.25f)).Lit("2C2A30"), 0.05f, "Crystals, Crystals", "Library, Library, Study, Tomb", "None", "E8D0FF").Shapes(KitShape.Usual, KitShape.Usual, KitShape.Crystal)
				.Cave("Convection Cells", "Round-walled wells where the ice sinks, one beside the next like a honeycomb.", KitShape.Ice, SuiteAir.Airless(0.15f).Lit("302A2C"), 0.1f, "Crystals, Icicles", "Den", "None", "F0D8FF")
				.Open("Pale Polygons", "A floor in tiles as wide as fields, rose at the seams.", KitShape.Ice, SuiteAir.Airless(0.1f).And(DungeonMotes.FrostGlitter(0.2f)).Hazy("D8C8D0", 190f), 0.2f, "SnowDrift, Crystals", "Den", "None", "F8E8FF").Face(DungeonSurface.Trim, "g:Tholin")
				.Preset("The Price of a Memory", "Ask the archive for one. It costs one of the same size.", "vault 10 9 6, vault, vistas 0, holes 0, locks 1, traps 0.5, secrets 8, scale 1.05", "built 100", "phantom, mirrorling > mindreaver", "Library, Study, Tomb")
				.Preset("Honeycomb", "Well after well after well; the ice carries one down while one looks for the stair.", "cavern 16 7 10, cavern, vistas 0, scale 1, holes 8, loops 8, champions 2, fits 3.1, boss 5.7", "cave 85, open 15 start; 1", "ice golem, void spawn > frost giant")
				.Preset("Rose Seams", "Walk on the pale. Never on the red.", "grounds 11 5 3, rift, vistas 5, traps 0.65, champions 2, loops 6, locks 2, fits 3.1", "open 70, built 30 end; 3", "ice golem, wisp > unicorn");

			Add(to, "Methane Lake", "Orange dusk, shores of ice pebbles, and a lake one must not light a match beside.", "ooze, squidfolk, ice golem")
				.Land("r:MethaneIce", "r:IceCobble", "g:TholinDune", "g:Tholin", "g:PathSnow*D8A878")
				.Masonry("Iron*D8B088", "Stone#5A5248", "Iron", "Iron")
				.Built("Lamp-Oil Works", "Tanks, valves, and a notice about flames in eleven languages.", KitShape.Metal, SuiteAir.Fumes("C08840", 0.25f).Lit("2C2014").Lamps(), 0.45f, "Salt, Stones", "Store, Forge, Store, Barracks", "None", "A0D8FF")
				.Cave("Tar Hollows", "Brown drips on ice walls, sticky, slow and very old.", KitShape.Karst, SuiteAir.Fumes("8C6030", 0.35f).Lit("241A12").Lamps(), 0.4f, "Dripstone, Icicles", "Den", "None", "90D0FF")
				.Open("Ice-Pebble Shore", "Round white stones, a black lake without a ripple, rain like falling feathers.", KitShape.Ice, SuiteAir.Fumes("C89050", 0.15f).Hazy("C08C50", 55f).And(DungeonMotes.Snow(0.08f)).Lamps(), 0.4f, "Stones, Stones, SnowDrift", "Den", "None", "B0E0FF")
				.Preset("No Open Flame", "Somebody has broken all the lamps but one, and lit it.", "sprawl 11 4 6, works, vistas 1, traps 0.7, holes 5, locks 4, champions 1", "built 80, open 20 middle; 2", "imp, clockwork soldier > fire elemental", "Store, Forge, Barracks")
				.Preset("Black Mirror", "The lake shows the shore exactly, save for one figure too many.", "grounds 7 3 3, drowned, vistas 9, locks 0, secrets 3, loops 3, champions 2, boss 8.7", "open 80, cave 20 end; 1", "mirrorling, ooze > kraken")
				.Preset("Tar Drip", "One drop in a hundred years. The room is full.", "crypt 14 7 9, cavern, loops 3, holes 4, traps 0.3, vistas 0, scale 0.95", "cave 90, open 10 start; 1", "ooze, slime > slime king");

			Add(to, "Tholin Plain", "Rust-red tar snow on ice as hard as granite.", "sporeling, void spawn, flesh weaver")
				.Land("r:Hazestone", "g:Rock*B07050", "g:Tholin", "g:TholinDune", "g:PathRedEarth")
				.Masonry("Iron*D89070", "g:Flagstone*C08868", "Iron", "Iron")
				.Built("Red Dome", "Bolted plate stained to the colour of old blood by the weather.", KitShape.Metal, SuiteAir.Fumes("A05838", 0.2f).Lit("2C1A14").Lamps(), 0.5f, "SandDrift, Stones", "Study, Den, Store, Barracks", "None", "FFE0C8")
				.Cave("Soft Red Halls", "Walls that give a little when leaned on, and give back.", KitShape.Wood, SuiteAir.Glow("F08060", 0.4f).Hazy("7C3C28", 50f), 0.25f, "Mushrooms, Roots, Mushrooms", "Den", "None", "FFA080")
				.Open("Red Drift Plain", "Dunes of soot-fine tar under an orange lid of sky.", KitShape.Regolith, SuiteAir.Sand(0.35f).Hazy("B0683C", 55f).Lamps(), 0.45f, "SandDrift, SandDrift, Stones", "Mine, Mine, Den", "None", "FFD0A8")
				.Preset("Something Growing in the Dome", "The first door was barred from within, and grown over from within.", "vault 9 7 4, vault, wander, traps 0.25, locks 3, champions 3, ruin 0.55, secrets 2, loops 4", "built 70, cave 30 end; 1", "sporeling, flesh weaver > blightbloom", "Study, Study, Library")
				.Preset("Give and Take", "The passage behind has closed. It was only breathing.", "warren 15 4 7, cavern, loops 8, holes 6, vistas 0, secrets 2, scale 1.05, champions 3", "cave 100", "flesh weaver, gloomcrawler > hivemind")
				.Preset("Red Crossing", "Dome to dome, by the poles, if the poles are still up.", "gauntlet 12 1 3, rift, vistas 4, locks 3, traps 0.2, scale 1.4, champions 4, loops 1, boss 3.3", "open 75, built 25; 5", "void spawn, dust wraith > sand worm", "Barracks, Store");

			Add(to, "Tidal Fracture", "A world being kneaded. The cracks open and shut with the hours.", "ice golem, undine, deepfin")
				.Land("r:RaftIce", "r:SableIce", "g:Ice", "g:Lineae", "g:PathSnow")
				.Masonry("Iron*C0D4DC", "Iron*A8B8C0", "Iron", "Iron")
				.Built("Hinge Station", "Rooms on great pivots, so that when the world bends they only swing.", KitShape.Metal, SuiteAir.Frost(0.3f).Lit("1E2A32").Lamps(), 0.4f, "Icicles, Stones", "Forge, Study, Barracks, Store", "None", "A8E0FF")
				.Cave("Rust Veins", "Blue walls crossed by salt-red lines, wet where they moved last.", KitShape.Ice, SuiteAir.BlueIce(0.45f).Lamps(), 0.55f, "Icicles, Salt, Crystals", "Den", "None", "90D0FF").Face(DungeonSurface.Trim, "g:Lineae")
				.Open("Open Crack", "Two cliffs of ice, an hour apart.", KitShape.Ice, SuiteAir.Airless(0.1f).And(DungeonMotes.FrostGlitter(0.4f)).Lit("202C36"), 0.7f, "Icicles, Stones, SnowDrift", "Den", "None", "B0E0FF")
				.Preset("An Hour Apart", "In when it opens. Out before it does the other thing.", "rift 14 2 10, rift, vistas 9, holes 7, locks 0, shortcuts 4, traps 0.35, champions 2, fits 3.1", "open 55, cave 45 deep; 5", "undine, ice golem > lindworm")
				.Preset("The Hinge", "Every sixth hour, up is a wall.", "maze 13 6 7, vault, wander, traps 0.6, holes 4, loops 6, secrets 2, vistas 0, champions 2, fits 3.1", "built 75, cave 25; 4", "clockwork soldier, ice golem > clockwork soldier", "Forge, Barracks, Study")
				.Preset("Red Line South", "Follow the salt, as it followed the water.", "descent 14 5 9, shaft, vistas 0, scale 1.15, holes 4, locks 2, champions 3, traps 0.05, boss 8.7", "cave 90, built 10 start; 1", "deepfin, undine > leviathan");

			Add(to, "Runaway Greenhouse Plain", "Ovenlight, acid haze, and stone gone soft at the edges.", "fire elemental, stone golem, imp")
				.Land("r:Tessera", "g:Basalt*D0A070", "g:Basalt*C89868", "g:Pahoehoe*D0A880", "g:PathGrit*D8A870")
				.Masonry("Iron*E0B080", "Stone#4E4C4A*E8C098", "Iron", "Iron")
				.Built("Cooled Bunker", "Double walls, frost pipes, and a needle just short of the red.", KitShape.Metal, SuiteAir.Fumes("D8A040", 0.2f).Lit("34240F").Lamps(), 0.55f, "Salt, AshHeap", "Store, Study, Forge, Barracks", "Charred", "C8E8FF")
				.Cave("Folded Ground", "Stone pushed into pleats while it was still thinking about being liquid.", KitShape.Basalt, SuiteAir.Fumes("C88838", 0.35f).Lit("38220E").Lamps(), 0.4f, "Crystals, AshHeap", "Den", "None", "FFB860").Face(DungeonSurface.Trim, "c:Mineral_Leadfeather")
				.Open("Pressed Plain", "The air is thick enough to lean on, and the far rocks bend in it.", KitShape.Usual, SuiteAir.Fumes("E0A850", 0.3f).Hazy("D89840", 38f).Lamps(), 0.65f, "Stones, AshHeap, Salt", "Den", "None", "FFC878")
				.Preset("Two Hours of Cold", "That is what the pipes hold. The bunker is three hours deep.", "gauntlet 13 7 9, vault, down, vistas 0, traps 0.5, shortcuts 3, holes 1, champions 2, boss 3.1", "built 85, open 15 start; 1", "imp, clockwork soldier > iron golem", "Store, Forge, Study")
				.Preset("Pleats", "Each fold hides one more. The heat pools in the low ones.", "warren 10 6 6, rift, wander, loops 5, vistas 0, holes 4, scale 1.2, traps 0.2, fits 3.1", "cave 75, open 25 middle; 4", "stone golem, fire elemental > lava elemental")
				.Preset("Metal Snow", "On the high ground it snows lead. It is still the cooler road.", "climb 11 3 7, shaft, vistas 3, champions 4, locks 2, holes 2, traps 0.3, scale 1.3, boss 6.1", "open 65 high, cave 35 start; 3", "fire elemental, salamander > storm giant");

			Add(to, "Sulphuric Cloud Deck", "Floating ruins between a yellow sea of cloud and a white one.", "sylph, skyfolk, storm elemental")
				.Land("r:Alunite*E8D890", "g:Basalt*D8C890", "g:MetalFrost", "g:Sulphur*F0E8C8", "g:PathAsh*E8DCA8")
				.Masonry("Marble*F4E4B8", "Marble*D8C8A0", "Iron*E8D090", "Timber#C7B899")
				.Built("Drifting Cloister", "White arcades on a rock that has never touched anything.", KitShape.Palace, SuiteAir.Fumes("E8D890", 0.2f).Lit("302C1C").Lamps(), 0.6f, "Stones, Crystals", "Chapel, Library, Study, Den", "None", "FFF0B0")
				.Cave("Float-Stone Heart", "Porous, humming rock; let a pebble go and it rises.", KitShape.Coral, SuiteAir.Glow("F0E070", 0.2f), 0.35f, "Crystals, Crystals", "Mine, Den", "None", "FFF080").Face(DungeonSurface.Trim, "c:Mineral_BrimstoneAmber")
				.Open("Cloud Terrace", "A broken floor, no railing, and lightning walking about underneath.", KitShape.Usual, SuiteAir.Fumes("F0E0A0", 0.45f).Hazy("E8D898", 48f).Misty("F4E8B8", 0.6f, 1.6f).Lamps(), 0.85f, "Stones, Salt", "Chapel", "None", "FFF4C0").Face(DungeonSurface.Wall, "Marble*F0E0B4").Face(DungeonSurface.Floor, "Marble*DCCCA4")
				.Preset("Island to Island", "Bridges once. Now a run, a jump, and a good opinion of oneself.", "ruin 14 3 9, shaft, up, vistas 16, holes 8, champions 3, loops 4, traps 0.05", "open 60, built 40; 9", "skyfolk, harpy > storm drake", "Chapel, Library")
				.Preset("The Abbot's Ascent", "The abbot went up through the white cloud. The shoes came down.", "sanctum 14 3 10, monument, vistas 9, traps 0.2, locks 1, champions 4, boss 5.9", "built 80, open 20 end; 2", "sylph, celestial > cloud giant", "Chapel, Study, Library")
				.Preset("Ballast", "Mine too much of the heart and the island learns to sink.", "descent 10 9 6, works, vistas 2, holes 3, shortcuts 1, traps 0.4, champions 1, scale 0.85, boss 2.9", "built 30 start, cave 70 deep; 1", "stormling, kobold > storm elemental", "Mine, Store");
		}
	}
}
#endif
