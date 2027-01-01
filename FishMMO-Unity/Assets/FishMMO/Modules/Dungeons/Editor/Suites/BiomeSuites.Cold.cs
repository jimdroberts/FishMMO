#if UNITY_EDITOR
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Ice, snow and the high ground.</summary>
	public static partial class BiomeSuites
	{
		private static void Cold(List<BiomeSuite> to)
		{
			Add(to, "Ice Sheet", "Halls cut into a kilometre of ice, and what stood here before the ice came.", "frostkin, ice wraith, frozen dead")
				.Land("i:GlacialBlue", "g:CliffCharnockite", "g:SnowKatabatic", "g:IceBlueField", "g:PathSnowHorseTrace")
				.Masonry("Fieldstone#6A6250", "Fieldstone#6A6250*D8E4EC", "Timber#9A3A20", "Timber#9A3A20")
				.Built("Frozen Halls", "A hold of dark stone whose every joint has filled with ice.", KitShape.Rough, SuiteAir.Frost(0.5f), 0.45f, "Icicles, Icicles, SnowDrift", "Barracks, Store, Chapel, Tomb", "None", "FFD9A8").Shapes(KitShape.Rough, KitShape.Rough, KitShape.Wood)
				.Face(DungeonSurface.Ceiling, "IceBlock#DFE7F0")
				.Cave("Blue Veins", "Tunnels meltwater bored through old blue ice.", KitShape.Ice, SuiteAir.BlueIce(), 0.3f, "Icicles, Icicles, Crystals", "Den, Tomb", "None", "A8D8FF")
				.Open("Whiteout", "Open ice between bare nunataks, where the wind never stops.", KitShape.Usual, SuiteAir.Blizzard(), 0.6f, "SnowDrift, SnowDrift, Stones", "Den")
				.Preset("Frozen Halls", "Through the hold, down into the ice below it and out onto the sheet.", "halls 12 6 6, vault, vistas 2, boss 5.7", "built 50 start, cave 30 middle, open 20 end; 3", "frostkin > frost giant")
				.Preset("Glacier Rift", "One long crack, falling floor under floor into the blue.", "rift 14 2 10, rift, locks 0, holes 8", "cave 100", "ice wraith, frost wolf > frost drake")
				.Preset("Buried Keep", "A keep the ice closed over: walk in at the battlements, find the gate at the bottom.", "descent 14 8 9, fortress, vistas 0, secrets 4", "built 70, cave 30 end; 4", "frozen dead, ice wraith > death knight", "Barracks, Armoury, Tomb");

			Add(to, "Ice Shelf", "Ice afloat: thin in places, with the sea groaning under it.", "frostkin, drowned one, ice wraith")
				.Land("i:Sea", "i:Stratified", "g:Snow", "g:Frost", "g:PathSnow")
				.Masonry("IceBlock#E8EEF4", "g:Ice*DCE8F2", "IceBlock#DFE7F0", "Timber#8A8478")
				.Built("Whaler's Hold", "Rooms sawn from pack ice and shored with ships' timbers.", KitShape.Ice, SuiteAir.Frost(0.3f).Misty("B8D0DC", 0.3f, 0.6f), 0.4f, "Icicles, Driftwood, Bones", "Store, Barracks, Den", "None", "FFC98A")
				.Face(DungeonSurface.Floor, "Timber#7A7468")
				.Cave("Brine Hollows", "Where the tide has eaten the shelf from below; it still drips.", KitShape.Ice, SuiteAir.BlueIce(0.7f).Hazy("3E7486", 45f), 0.4f, "Icicles, Salt", "Den")
				.Open("Pressure Ridges", "Slabs of floe heaved on edge, with snow in their lee.", KitShape.Ice, SuiteAir.Snowfall(0.35f), 0.7f, "SnowDrift, Icicles", "Den")
				.Preset("The Groaning Floor", "Everything creaks and a good deal of it gives way.", "cavern 10 5 4, drowned, holes 8, loops 3, boss 2.9", "cave 60, open 40 middle; 3", "drowned one, ice wraith > sea troll")
				.Preset("Ship in the Ice", "A whaling station grown round a crushed hull.", "warren 10 8 6, works, champions 2", "built 65, cave 35 deep; 3", "frostkin, otterfolk > sea hag", "Store, Barracks, Store")
				.Preset("Calving Edge", "Along the ridges to where the shelf breaks off into the sea.", "grounds 9 2 4, rift, vistas 14, holes 3", "open 60 end, built 40; 3", "frostkin, frost wolf > sea drake");

			Add(to, "Ice Cave", "Rooms of clear ice, lit from nowhere in particular.", "ice wraith, frostling, frozen dead")
				.Land("i:Scalloped", "i:GlacialBlue", "g:Ice", "g:Frost", "g:PathSnow")
				.Masonry("IceBlock#DFE7F0", "IceBlock#EDF2FA", "i:GlacialBlue", "Timber#8A8680")
				.Built("Carved Gallery", "Somebody smoothed the ice, cut niches in it and laid their dead there.", KitShape.Ice, SuiteAir.Frost(0.6f), 0.2f, "Icicles, Crystals", "Tomb, Tomb, Chapel", "None", "B8E4FF")
				.Cave("Scalloped Ways", "Smooth as the inside of a shell, and as pale.", KitShape.Ice, SuiteAir.BlueIce(0.3f).Lit("26465C"), 0.15f, "Icicles, Icicles, Icicles")
				.Open("Fallen Dome", "The roof came down long ago; snow falls through onto the wreck of it.", KitShape.Ice, SuiteAir.Snowfall(0.3f).Hazy("9CC4DC", 90f), 0.8f, "SnowDrift, Icicles, Crystals")
				.Preset("Hall of Still Faces", "The dead look out of the walls, row after row.", "crypt 8 7 4, undercroft, secrets 5, holes 0", "built 60, cave 40 start; 3", "frozen dead, ice wraith > lich", "Tomb, Chapel")
				.Preset("The Hollow Ice", "Room into room into room, with no made thing in it.", "cavern 13 4 7, cavern, scale 1.5, vistas 0, fits 2.9", "cave 85, open 15 end; 1", "frostling, ice elemental > frost drake")
				.Preset("Blue Maze", "Every wall a mirror; the way back looks like the way on.", "maze 11 9 4, cavern, traps 0.2, boss 3.1", "cave 70, built 30 middle; 4", "mirrorling, ice wraith > crystal golem");

			Add(to, "Ice Palace", "A court of ice still kept as if the guests were expected.", "frostkin, ice golem, frostsprite")
				.Land("i:BubblyWhite", "i:StripeBlue", "g:Snow", "g:Ice", "g:PathSnow")
				.Masonry("IceBlock#EDF2FA", "Marble*D4E6F4", "IceBlock#DFE7F0", "Timber#ECEBE4")
				.Built("Winter Court", "Polished floors, tall panes of ice, and never a footprint.", KitShape.Palace, SuiteAir.Frost(0.7f).Lit("2C3A46"), 0.05f, "Crystals, Icicles", "Library, Chapel, Study, Armoury", "None", "CFEFFF").Shapes(KitShape.Ice, KitShape.Usual, KitShape.Palace)
				.Cave("Under-Palace", "The servants' ways: raw ice, and what the court would rather forget.", KitShape.Ice, SuiteAir.BlueIce(0.05f), 0.3f, "Icicles, Bones", "Store, Den")
				.Open("Snow Garden", "Clipped hedges of frost round a frozen fountain.", KitShape.Ice, SuiteAir.Snowfall(0.25f).And(DungeonMotes.FrostGlitter(0.4f)), 0.1f, "SnowDrift, Crystals, Crystals", "Chapel")
				.Preset("The Empty Feast", "Up through the state rooms to a table laid for hundreds.", "sanctum 11 6 7, monument, champions 3, fits 5.7, boss 6.5, close 0.25", "built 80, open 20 middle; 2", "frost giant, frostkin > elder giant", "Library, Chapel, Armoury")
				.Preset("Servants' Stair", "In at the kitchens, up behind the walls, out behind the throne.", "climb 13 5 9, shaft, vistas 4, secrets 6, boss 3.1", "cave 55 start, built 45 end; 2", "frostsprite, frostling > ice golem", "Store, Study")
				.Preset("Garden of Glass", "A walk among frozen trees, and gardeners who mind the grass.", "grounds 8 4 3, court, loops 6, traps 0.4, fits 2.9", "open 70 end, built 30; 3", "frostsprite, ice elemental > unicorn");

			Add(to, "Ice Ruin", "A town the cold took in one night. Doors stand open; tables are set.", "frozen dead, ice wraith, frostling")
				.Land("i:Accreted", "i:BubblyWhite", "g:Snow", "g:Ice", "g:PathSnow")
				.Masonry("Stone#9A9890*D6E2EA", "g:Flagstone*C8D8E2", "Stone#A8A296", "Timber#7A7468")
				.Built("Rimebound Rooms", "Good masonry, split by frost, furred white.", KitShape.Usual, SuiteAir.Frost(0.45f), 0.9f, "Icicles, SnowDrift, SnowDrift", "Store, Library, Forge, Study", "None", "FFE2B8")
				.Cave("Heaved Cellars", "Ice has pushed up through the floors and made rooms of its own.", KitShape.Ice, SuiteAir.BlueIce(0.2f), 0.6f, "Icicles, Stones", "Store, Tomb")
				.Open("Drifted Square", "Roofless walls and a market under a metre of snow.", KitShape.Usual, SuiteAir.Snowfall(0.5f), 0.95f, "SnowDrift, SnowDrift, Stones", "Store")
				.Face(DungeonSurface.Wall, "Stone#9A9890*CCD8E0")
				.Preset("The Night It Came", "House to house across the drifts, the way they fled.", "ruin 11 7 4, court, vistas 12", "built 55, open 45 middle; 5", "frozen dead > ice wraith", "Store, Study, Den")
				.Preset("The Warm Room", "They dug down to get away from it. They nearly did.", "descent 11 5 7, undercroft, holes 3, vistas 0", "built 45 start, cave 55 deep; 2", "frozen dead, frostling > wight", "Store, Forge")
				.Preset("Bell under Snow", "It still rings. Somebody climbs up to ring it.", "climb 11 3 7, shaft, vistas 6, ruin 0.95", "built 75, open 25 start; 2", "ice wraith, specter > hollow priest", "Chapel, Library");

			Add(to, "Permanent Ice", "Ice that has not melted since before there were names, with old things in it.", "ice elemental, frozen dead, snow troll")
				.Land("i:BasalDebris", "r:WaterIce", "g:Ice", "g:Rock*C4D2DC", "g:PathSnow")
				.Masonry("Monolith*AEBECA", "Monolith*9CB0BE", "i:BasalDebris", "Timber#8A8478")
				.Built("Monolith Vaults", "Slabs nobody could have moved, set square and frozen in.", KitShape.Temple, SuiteAir.Frost(0.3f).Lit("1A2028"), 0.35f, "Icicles, Bones", "Tomb, Ossuary, Chapel", "None", "9CC8FF")
				.Cave("Dirty Ice", "Ice full of gravel, teeth and the ends of trees.", KitShape.Ice, SuiteAir.BlueIce(0f).Lit("1A2A36"), 0.65f, "Bones, Stones, Icicles")
				.Open("The Bare Glaze", "Swept ice under a black sky, with a stone here and there.", KitShape.Ice, SuiteAir.Snowfall(0.15f).And(DungeonMotes.BlownSnow(0.6f)), 0.4f, "Stones, SnowDrift")
				.Preset("The First Winter", "Down through years of ice to the year it began.", "descent 16 4 10, shaft, locks 4, holes 4, fits 2.9, boss 12", "cave 60, built 40 end; 4", "ice elemental, frozen dead > elder wyrm")
				.Preset("Bone Layer", "A valley's whole herd lies here, and what followed it.", "warren 10 9 6, cavern, secrets 1, fits 3, boss 5.7", "cave 100", "snow troll, sabre cat > frost giant")
				.Preset("Seven Standing Slabs", "From stone to stone across the glaze, then in under the last.", "gauntlet 9 2 4, monument, vistas 5, champions 4, fits 3.1, boss 3.3", "open 45 start, built 55 end; 2", "ice elemental, ice golem > rune guardian", "Tomb, Chapel");

			Add(to, "Glacier", "Moraine, crevasse and temple: a river of ice that carries mountains down in crumbs.", "frostkin, frost giant, frost wolf")
				.Land("i:StripeBlue", "g:CliffGreenstone", "g:IceAblation", "g:GravelDebrisTongue", "g:PathMoraineTrod")
				.Masonry("Stone#8A8880*DCEAF0", "Stone#9A9890", "i:GlacialBlue", "Timber#5A3A24")
				.Built("Greenstone Temple", "A pilgrim house the glacier has come into: it hangs from the ceilings and stands in the halls as pillars.", KitShape.Temple, SuiteAir.BlueIce(0.3f), 0.4f, "Icicles, Icicles, SnowDrift", "Chapel, Library, Store", "None", "FFD090").Shapes(KitShape.Ice, KitShape.Usual, KitShape.Ice)
				.Face(DungeonSurface.Floor, "g:FlagstoneTempleSlab").Face(DungeonSurface.Ceiling, "i:StripeBlue")
				.Cave("Meltwater Pipes", "The river under the ice made these. It comes back every summer.", KitShape.Ice, SuiteAir.BlueIce(0.8f), 0.3f, "Icicles, Stones, Stones")
				.Open("Moraine Bowl", "Heaps of green boulders with old snow between.", KitShape.Usual, SuiteAir.Snowfall(0.2f), 0.7f, "Stones, Stones, SnowDrift")
				.Preset("Temple of the Slow River", "Stairs up beside the icefall, shrine by shrine.", "climb 13 5 9, monument, vistas 14, traps 0.1, boss 5.7", "built 60, open 40 end; 3", "frostkin, goatfolk > frost giant", "Chapel, Library")
				.Preset("Crevasse Country", "Where one bridge fails the next begins, lower down.", "rift 13 3 9, rift, vistas 10, champions 2", "cave 65, open 35 start; 4", "frost wolf, frostling > lindworm")
				.Preset("The Swallow Hole", "The meltwater goes in here. Follow it.", "cavern 14 6 10, cavern, holes 7, secrets 3, fits 2.9", "cave 80, built 20 end; 2", "ice elemental, eelfolk > giant eel");

			Add(to, "Snow", "Lodges, dens and barrows under a white that hides them all alike.", "wolffolk, snow troll, frost wolf")
				.Land("r:Granodiorite", "g:Rock*D2DAE2", "g:Snow", "g:Rock", "g:PathSnow")
				.Masonry("Log#6A5440", "Timber#6A5440", "Log#5A3A24", "Timber#5A3A24")
				.Built("Snowed-in Lodge", "Notched logs, low beams and a fire somebody has just left.", KitShape.Wood, SuiteAir.Dry(0.2f).And(DungeonMotes.Embers(0.06f)), 0.35f, "SnowDrift, Bones", "Den, Store, Barracks, Den", "None", "FFB870")
				.Cave("Winter Den", "Dry rock, bones, and a smell of wet fur.", KitShape.Usual, SuiteAir.Frost(0.2f), 0.5f, "Bones, Stones, Icicles", "Ossuary, Ossuary, Den")
				.Open("Deep Drifts", "Snow to the waist between granite knuckles.", KitShape.Usual, SuiteAir.Snowfall(0.7f), 0.5f, "SnowDrift, SnowDrift, SnowDrift")
				.Preset("The Long Lodge", "A clan's winter house, one hall leading to the next.", "halls 9 7 3, undercroft, holes 0, vistas 6", "built 80, open 20 start; 1", "wolffolk > werewolf", "Barracks, Store, Armoury")
				.Preset("Wolf Winter", "Tracks lead over the drifts, into the rock, and not out again.", "warren 11 5 4, rift, loops 5, scale 0.95", "open 40 start, cave 60; 3", "frost wolf, wolffolk > dire wolf")
				.Preset("Troll Larder", "Everything they caught since autumn hangs at the back.", "cavern 10 4 6, cavern, champions 3, fits 3", "cave 75, open 25 middle; 2", "snow troll > snow troll");

			Add(to, "Tundra", "Barrows of whale rib and turf on ground that never thaws below the knee.", "wight, frostkin, frost wolf")
				.Land("r:Gneiss", "g:RockFellField", "g:LichenTundraMat", "g:GravelSortedCircles", "g:PathTundraTrod")
				.Masonry("Fieldstone#8A7E7C", "Fieldstone#847A7A", "BoneWork#E0D8C4", "Log#B0A898")
				.Built("Whalebone Barrow", "Ribs for rafters, turf for a roof, and the ones who hunted the whale.", KitShape.Wood, SuiteAir.Frost(0.2f), 0.5f, "Bones, Bones, Moss", "Tomb, Ossuary, Den", "None", "FFC890")
				.Cave("Frost Cellars", "Pits in the frozen ground: black earth, ice lenses, meat.", KitShape.Usual, SuiteAir.Frost(0.35f), 0.5f, "Icicles, Bones", "Store, Den").Face(DungeonSurface.Wall, "r:Permafrost")
				.Open("Ring Ground", "Stones the frost has sorted into circles, lichen between them.", KitShape.Usual, SuiteAir.Leaves("B07A4A", 0.05f).And(DungeonMotes.Snow(0.12f)), 0.6f, "Stones, Moss, Moss")
				.Preset("Rib House", "A barrow with more than one door, and none of them used from outside.", "crypt 9 6 4, undercroft, loops 2, locks 2", "built 85, cave 15 secret; 1", "wight > revenant", "Tomb, Ossuary, Ossuary")
				.Preset("Thaw Pits", "The ground gives under foot, and under that there is another floor.", "warren 11 6 7, cavern, holes 7, traps 0.2, boss 2.9", "cave 70, open 30 start; 3", "frostkin, giant rat > bog troll")
				.Preset("Hunters' Circle", "Follow the herd stones out to where the hunters still wait.", "grounds 11 3 3, monument, champions 3, vistas 7", "open 65, built 35 end; 3", "wight, frost wolf > great elk", "Tomb, Den");

			Add(to, "Taiga", "Spruce, moss and log forts that the forest has begun to eat.", "rootwalker, werewolf, thistlekin")
				.Land("r:Gneiss", "g:Rock*A8B0A4", "g:NeedleLitter", "g:Moss", "g:PathLitter")
				.Masonry("Log#5A3E28", "Timber#5A4430", "Log#8A7A66", "Timber#5A3A24")
				.Built("Log Fort", "Whole trunks, moss in the seams, a palisade on every side.", KitShape.Wood, SuiteAir.Dry(0.25f), 0.45f, "Moss, Roots, SnowDrift", "Barracks, Store, Armoury", "Mossy", "FFC078")
				.Cave("Under the Spruces", "Hollows between granite and root, soft underfoot.", KitShape.Wood, SuiteAir.Damp(0.25f), 0.4f, "Roots, Roots, Mushrooms", "Den")
				.Open("Needle Floor", "Dark aisles of trunks; nothing makes a sound on the needles.", KitShape.Usual, SuiteAir.Leaves("6A5A34", 0.08f).Misty("93A29C", 0.35f, 0.9f), 0.4f, "Moss, Roots, Stones")
				.Preset("Palisade Nine", "The last fort north. The garrison's orders were never changed.", "gauntlet 12 6 4, fortress, locks 3, vistas 5", "built 75, open 25 start; 3", "human, wolffolk > hobgoblin", "Barracks, Armoury, Store")
				.Preset("Roots Below", "The trees lean together here because of what is holding them.", "warren 11 5 7, undercroft, secrets 5", "cave 80, open 20 start; 1", "rootwalker, mosskin > bramble beast")
				.Preset("The Moving Mile", "One path through the wood. It moves.", "maze 10 6 3, rift, loops 7, secrets 2, scale 1.1", "open 70 middle, cave 30; 5", "werewolf, thistlekin > briarwitch");

			Add(to, "Alpine", "Pass forts, saddle caves and a great deal of air.", "goatfolk, cragborn, harpy")
				.Land("r:Gneiss", "g:Rock*D0D4D8", "g:Rock", "g:Gravel", "g:PathGrit")
				.Masonry("Stone#9A9890", "g:Flagstone", "Slate#5A5C60", "Timber#5A4632")
				.Built("Pass Fort", "Grey walls across the only way over.", KitShape.Usual, SuiteAir.Dry(0.15f), 0.5f, "Stones, SnowDrift", "Barracks, Armoury, Store", "None", "FFD0A0")
				.Cave("Marmot Halls", "Splintered gneiss, draughty, with daylight at odd corners.", KitShape.Usual, SuiteAir.Damp(0.2f).And(DungeonMotes.FrostGlitter(0.1f)), 0.6f, "Stones, Stones")
				.Open("High Saddle", "Broken rock and late snow with the valley far below.", KitShape.Usual, SuiteAir.Snowfall(0.1f), 0.8f, "Stones, SnowDrift")
				.Preset("Toll of the Pass", "Gate, yard, gate, yard, and somebody at each with a hand out.", "gauntlet 11 4 6, fortress, up, vistas 9, boss 5", "built 65, open 35 middle; 4", "goatfolk, hobgoblin > hill giant", "Barracks, Armoury")
				.Preset("Eagle Stair", "Steps up a cliff to where the big nests are.", "climb 14 2 10, shaft, vistas 16, locks 1", "open 45 high, cave 55; 5", "harpy, giant eagle > griffin")
				.Preset("Chimney", "A way down through the mountain that climbers named and few finished.", "rift 13 4 9, rift, traps 0, vistas 4, boss 3.1", "cave 90, open 10 start; 1", "cragborn, giant bat > cave troll");

			Add(to, "Alpine Meadow", "Summer farms, sheep holes and pale ribs of dolomite over flowers.", "goatfolk, thistlekin, hareling")
				.Land("r:Dolomite", "r:Dolomite*E8E4DC", "g:GrassMeadowPolonyna", "g:LimestoneKarren", "g:PathSheepTrod")
				.Masonry("Fieldstone#6A6C5E", "Fieldstone#6E7264", "Log#6A4A2E", "Log#6A4A2E")
				.Built("Drovers' Cellars", "Cool stone rooms under the cheese huts, dug deeper than cheese needs.", KitShape.Wood, SuiteAir.Damp(0.15f), 0.35f, "Moss, Stones", "Store, Store, Den, Chapel", "Mossy", "FFCB88")
				.Cave("Sheep Hole", "Every ewe that was ever missed is down here somewhere.", KitShape.Karst, SuiteAir.Damp(0.5f), 0.4f, "Dripstone, Bones, Moss")
				.Open("Flower Basin", "A green bowl ringed with ribs of stone, loud with bees.", KitShape.Usual, SuiteAir.Dusk().And(DungeonMotes.Leaves(SuiteLooks.Colour("E8D8F0"), 0.12f)), 0.25f, "Moss, Stones")
				.Preset("Cheese and Bones", "The best cellar in the mountains, if one stops at the second door.", "crypt 10 6 6, undercroft, traps 0.15, holes 2", "built 60 start, cave 40 deep; 1", "goatfolk, kobold > ghoul", "Store, Store, Den")
				.Preset("Bell Cow's Round", "Meadow to meadow after a bell that never gets nearer.", "grounds 10 5 4, court, champions 1, vistas 11, locks 0", "open 75, cave 25 middle; 4", "thistlekin, satyr > fae", "Chapel, Library")
				.Preset("The Sinking Pasture", "The turf goes in rings, and then it goes.", "cavern 10 7 6, cavern, holes 8, scale 1.15, boss 3.1", "cave 65, open 35 start; 2", "molefolk, giant spider > earth elemental", "Den");

			Add(to, "Mountain Slope", "Cloud wood on the volcano's shoulder: root stairs, coffee terraces, red mud.", "mosskin, treefolk, birdfolk")
				.Land("r:Phonolite", "g:RockPhonoliteLedges", "g:ForestFloorCloudHumus", "g:MudRedClay", "g:PathRootStair")
				.Masonry("Fieldstone#6A705E", "Stone#646A5C", "Monolith#8A4A34", "Timber#3E2A1C")
				.Built("Cloud Terraces", "Retaining walls turned into rooms, red posts at every door.", KitShape.Rough, SuiteAir.Growing(0.15f), 0.45f, "Moss, Moss, Roots", "Store, Chapel, Den, Library", "Mossy", "FFC48C")
				.Cave("Columned Hollow", "Phonolite stands in pipes here, and rings when it is struck.", KitShape.Basalt, SuiteAir.Damp(0.6f), 0.3f, "Moss, Stones", "Chapel, Den")
				.Open("Mist Wood", "Beard moss on every bough and the slope lost ten steps away.", KitShape.Wood, SuiteAir.Leaves("7A8A4A", 0.12f).Hazy("A8B8AE", 40f).Misty("B4C2B8", 0.5f, 1.4f), 0.4f, "Moss, Moss, Mushrooms")
				.Preset("Stair of Roots", "Up the terraces with the cloud, never quite out of it.", "climb 14 7 10, shaft, vistas 5, loops 3, boss 4.4", "built 50, open 50 end; 6", "mosskin, birdfolk > treefolk", "Store, Chapel")
				.Preset("The Ringing Stones", "Strike one and the next room answers.", "sanctum 10 3 6, monument, wander, traps 0.2, boss 3.1", "cave 70, built 30 end; 2", "mosskin, wisp > stone golem", "Chapel, Library")
				.Preset("Mudslide", "Half a village, all of it on its side and lower than it was.", "ruin 10 8 6, court, holes 7, vistas 6, down", "open 35 start, built 45, cave 20 deep; 4", "carrion crow, zombie > mire shambler");

			Add(to, "Scree", "Cairn vaults and breathing holes under a mountain that is still coming down.", "goblin, cragborn, duergar")
				.Land("r:Granodiorite", "r:Granodiorite*D8D4CC", "g:GravelFineScree", "g:RockOpenworkTalus", "g:PathTalusTrace")
				.Masonry("Stone#9A9890", "Stone#8A8882", "Monolith#A8A69C", "Log#8A5A3A")
				.Built("Cairn Vaults", "Dry stone, corbelled; each room was one more pile until it closed.", KitShape.Rough, SuiteAir.Dry(0.45f), 0.6f, "Stones, Stones", "Tomb, Store, Mine", "None", "FFDCA8")
				.Cave("Talus Gaps", "Not a cave: the holes between boulders as big as barns.", KitShape.Usual, SuiteAir.Frost(0.1f), 0.95f, "Stones, Stones, Stones", "Den, Mine").Face(DungeonSurface.Ceiling, "r:Moraine")
				.Open("Running Ground", "Loose to the knee and always moving a little.", KitShape.Usual, SuiteAir.Dry(0.5f), 0.9f, "Stones, Stones")
				.Preset("Goblin Quarry", "They dig where it is easiest, which is where it falls.", "warren 12 7 6, works, holes 6, traps 0.5", "cave 70, open 30 start; 4", "goblin, hill goblin > ogre", "Mine, Den")
				.Preset("The Breathing Hole", "Cold air comes out. That is reason enough to go in.", "descent 13 3 9, undercroft, loops 4, scale 0.8", "cave 60, built 40 end; 2", "duergar, blindkin > cave drake", "Mine, Tomb")
				.Preset("Slope of Cairns", "A cairn for each who did not get up it.", "climb 10 6 6, shaft, vistas 12, holes 4, champions 1, boss 5.4", "open 50 start, built 50 end; 3", "wight, cragborn > mountain giant", "Tomb");

			Add(to, "Rocky Terrain", "Caravan forts and lapis diggings among splintered hornfels.", "cragborn, kobold, gnoll")
				.Land("r:Hornfels", "g:CliffHornfelsSplinter", "g:RockHornstoneShatter", "g:GravelSplinterGrit", "g:PathPackTrail")
				.Masonry("Fieldstone#4A444A", "g:FlagstoneFortStreet", "Timber#8A7A64", "Timber#8A7A64")
				.Built("Caravan Fort", "Black stone laced with pale beams, a yard inside every wall.", KitShape.Rough, SuiteAir.Dry(0.5f), 0.45f, "Stones, SandDrift", "Store, Barracks, Armoury, Study", "None", "FFC488").Shapes(KitShape.Rough, KitShape.Rough, KitShape.Wood)
				.Cave("Lajvard Diggings", "Miners' ways along seams of deep blue.", KitShape.Crystal, SuiteAir.Dry(0.3f).Lit("1C2030"), 0.6f, "Crystals, Stones, Crystals", "Mine, Mine, Den", "None", "FFD8A0").Face(DungeonSurface.Trim, "c:Mineral_Lajvard")
				.Open("Splinter Field", "Edges everywhere, and thin yellow grass between them.", KitShape.Usual, SuiteAir.Sand(0.15f).Hazy("B8AEA4", 150f), 0.7f, "Stones, Stones")
				.Preset("Blue Seam", "The richest working in the hills: down one side of the seam, up the other.", "descent 13 6 7, works, loops 3, traps 0.45", "cave 75, built 25 start; 1", "kobold, duergar > basilisk", "Mine, Mine, Store")
				.Preset("Fort of Two Wells", "Whoever holds the second well holds the fort.", "sprawl 14 7 4, fortress, vistas 8, boss 4.6", "built 75, open 25 middle; 2", "gnoll, hyenafolk > ettin", "Store, Barracks, Armoury")
				.Preset("Knife Mile", "A trail between edges; the ones above it throw them.", "gauntlet 10 3 3, rift, locks 2, vistas 3, scale 1.2, boss 5.4", "open 60, cave 40 end; 3", "cragborn, goatfolk > stone giant");
		}
	}
}
#endif
