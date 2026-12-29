#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// One dungeon of the second kind for every biome: laid round great areas instead of along corridors. Which areas is left
	/// open, so each seed takes one of all that suit the land, a project's own among them.
	/// </summary>
	public static partial class BiomeSuites
	{
		// The biome, its dungeon, what is told of it, and the land it ends in. A dungeon's numbers come from its place in the list, so that no two are laid out alike.
		private const string Vastness = @"
Abyss|Where the Trench Goes On|The paved way does not stop at the bottom. It only gets wider.|Subsurface Ocean Vent
Abyssal Plain|The Hollow under the Ooze|One dome was not a dome. It was the top of something.|Abyss
Alpine|Inside the Pass|The mountain rings when it is struck, and this is why.|Ice Cave
Alpine Meadow|Under the Summer Farms|Every sheep that was ever lost up here fell the same way.|Karst
Badlands|The Ninth Floor Down|The people of the eight floors knew about it. They built the round doors to face inward.|Desert
Bamboo Forest|Behind the Quiet Rooms|The paper wall at the end has a wind behind it.|Jungle Temple
Beach|Below the Wreck Line|The tide goes out further than the sea does.|Coral Reef
Castle|The Siege's Other Side|They dug under the walls for a year, and then they stopped digging and left.|Cave
Cave|The Hall without a Far Wall|People have thrown lamps. People have thrown arrows. One man threw his hat.|Underwater Canyon
Coastal Water|The Bay below the Bay|There are bubbles, and they come up warm.|Abyss
Coral Reef|The Blue Room|What the reef has been growing round all this time.|Subsurface Ocean Vent
Crater|What Arrived|It went on falling long after it had landed.|Volcanic Cave
Cryovolcanic Plain|The Slush Works|The pipes all lead up from one place, and it is not empty.|Tidal Fracture
Deep Ocean|The Lamp That Calls|Whoever built it meant it to be seen from a long way down.|Abyss
Desert|The King's Whole Country|He wanted it with him. All of it.|Lava Tube
Dust Sea|The Drain|Everything that was ever dropped on this plain slides here in the end.|Salt Flat
Estuary|The Great Sluice|It holds back a river nobody has on a map.|Swamp Cave
Farmland|Under the Tithe Barn|A tenth of everything, for six hundred years, and it is still down there.|Cave
Forest|The Wood's Cellar|The roots go down to it, and round it, and none of them goes in.|Karst
Forest Ruins|The Road That Goes Down|Four carts wide, with kerbs, and never a milestone.|Swamp Temple
Fortress|The Magazine|Deep enough that they would not hear it upstairs.|Volcanic Cave
Geyser Basin|The Kettle|One may walk in it between two boilings. There is a timetable, scratched on the wall.|Volcanic
Glacier|The Blue Below|The ice carried the mountain here in pieces and put it together wrong.|Permanent Ice
Grassland|The Great Kurgan's Kurgan|Under the barrow was a barrow, and that one had been built for someone tall.|Wasteland
High Desert|The Mesa Is Hollow|The cliff people knew it. All their doors are on the outside.|Badlands
Hills|The Hill's Own House|It is larger inside, and it is somebody's.|Forest Ruins
Ice Cave|The Clear Hall|One sees the other side at once, and reaches it on the third day.|Glacier
Ice Geyser Field|The Well of the Jets|Between two of them it is very quiet, and one can hear the sea.|Subsurface Ocean Vent
Ice Palace|The Undercourt|There are more guests below than were ever invited.|Permanent Ice
Ice Ruin|The Lower Town|It froze from the bottom up. They had time to climb, and some did.|Ice Cave
Ice Sheet|A Kilometre of Night|What the drill broke into, on the last day of the last season.|Wasteland
Ice Shelf|The Keel|The ice hangs down like a ship's side, and there are ways cut in it.|Deep Ocean
Impact Basin|The Unfilled Sea|The lava never found this part.|Molten Surface
Jungle|The Green Throat|Rain falls in it for an hour after the rain has stopped.|Jungle Temple
Jungle Ruins|The Capital's Capital|The throne room has trees in it. So has the one below, and they are bigger.|Swamp Cave
Jungle Temple|The Pyramid's Shadow|They built it downward too, as deep as it is high.|Volcanic Temple
Karst|The Ponor|The river goes in singing.|Lake
Lake|The Lake's Other Floor|The first one gave way under a bell.|Underwater Canyon
Lava Tube|Where All Pipes Meet|It breathes in at noon and out at midnight.|Molten Surface
Mangrove|The Root Sea|The tide comes in from below here.|Swamp Temple
Marble Palace|The White Descent|The stairs are for show. There are nine hundred of them, and they show it well.|Ice Palace
Methane Lake|The Orange Deep|No fires. The people who wrote that wrote it very small, on a very large wall.|Tholin Plain
Molten Surface|Below the Rafts|There is a floor to the sea of stone, and someone has swept it.|Volcanic Temple
Mountain Slope|The Volcano's Shoulder Blade|The coffee grows so well because the ground is warm. This is the reason.|Volcanic Cave
Nitrogen Ice Field|Under the Turning Ice|One polygon turned over with a hall on its back.|Cryovolcanic Plain
Oasis|The First Cistern|The others are only what it spills.|Desert
Ocean|The Hall of the Shelf Kings|The old sea people had a taste for ceilings.|Seamount
Peat Bog|The Bog's Stomach|It keeps everything, and it has kept it in order.|Wasteland
Permanent Ice|The Oldest Room|It was old when the ice came, and it did not mind the ice.|Ice Palace
Plains|Below the Long Horizon|The land is as deep as it is wide. Nobody had looked.|Badlands
Radiation Plain|The Shaded Side|The only place out of that light, and it was taken.|Impact Basin
Regolith Plain|The Good Seal's Reason|It held for longer than there had been anybody to open it.|Crater
Rille|The River's Bed-chamber|Where the lava slept before it ran.|Lava Tube
River|The Customs House Downstairs|What was not declared.|Karst
Rocky Coast|The Smugglers' Cathedral|They only ever found the porch, and that made them rich.|Underwater Canyon
Rocky Terrain|The Blue Seam|They followed the lapis down until it was the walls.|Fortress
Runaway Greenhouse Plain|The Cool Place|It is only as hot as an oven here, and things have moved in.|Molten Surface
Salt Flat|The White Drop|The floor to the sky has a hole in it.|Sulphur Flats
Savanna|The Pan's Other Lid|The elephants walk round it. They have always walked round it.|Oasis
Scree|The Mountain's Pocket|Stones go in at the top all day long, and none comes out below.|Cave
Scrubland|The Mission's Well|They dug for water, found stairs, and wrote to the bishop.|Karst
Seamount|The Sky below the Mountain|The observatory points down.|Volcanic
Snow|Under All of It|The white stops after forty metres. After that it is black.|Ice Cave
Steppe|The Khan's Pasture|He was buried with ten thousand horses, and room to ride them.|Rocky Terrain
Subsurface Ocean Vent|The Chimney Forest's Root|Where the heat comes from, and who tends it.|Volcanic Cave
Sulphur Flats|The Yellow Stair|The miners go as far as the third landing. It pays enough.|Geyser Basin
Sulphuric Cloud Deck|The Ruin's Long Anchor|Something has to hold it up. Something large, with rooms in it.|Runaway Greenhouse Plain
Swamp|The Dry Place|Everybody in the swamp knows of it, and nobody lives there.|Swamp Ruins
Swamp Cave|Where It Drains To|It does not always leave. This is what keeps it.|Abyss
Swamp Ruins|The Town's Foundations|The town sank, and came to rest on another.|Swamp Temple
Swamp Temple|What Likes the Damp|The temple above is its front door.|Jungle Ruins
Taiga|The Fort's Dry Moat|They dug it to keep something in.|Ice Ruin
Tholin Plain|The Red Vault|Tar snow on the roof, and under the roof, no tar, no snow.|Methane Lake
Tidal Fracture|The Crack That Stays Open|Someone put a wedge in. It is a very big wedge.|Subsurface Ocean Vent
Tundra|The Whale's Barrow|They did not carry it here. They built the shore where it lay.|Permanent Ice
Underwater Canyon|The River's Mouth|It has teeth of a sort.|Subsurface Ocean Vent
Valley|Between the Two Walls|The mills had more wheels below ground than above.|River
Volcanic|The Mountain's Forge Room|It is not a crater. A crater does not have a balcony.|Lava Tube
Volcanic Cave|The Second Chamber|The first one is empty. Something has to have emptied it.|Volcanic Temple
Volcanic Temple|Where the Channels Lead|All that fire went somewhere, for all those years.|Molten Surface
Wasteland|The Works' Works|What the smoke is a by-product of.|Crater
Wetlands|The Ziggurat's Other Half|The stump above is a third of it.|Lake
Woodland|The Way under the Way|So deep the trees close over it, and then the ground does.|Forest Ruins";

		private static readonly string[] styles = { "cavern", "rift", "shaft", "monument" };

		private static void Vast(List<BiomeSuite> suites)
		{
			string[] lines = Vastness.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < lines.Length; i++)
			{
				string[] words = lines[i].Split('|');
				BiomeSuite suite = suites.Find(one => string.Equals(one.Biome, words[0], StringComparison.Ordinal)) ?? throw new FormatException($"There is no biome '{words[0]}'.");
				// Counted down in numbers that share nothing, so the same ones never come together twice.
				string plan = $"cavern {8 + i % 5} {4 + i % 7} {6 + i % 4}, {styles[i % styles.Length]}, areas {(i % 6 == 4 ? 3 : 2)}, {(i % 6 == 5 ? "wander" : "down")}, locks {i % 3}, secrets {2 + i % 5}, loops {3 + i / 5 % 4}, shortcuts {1 + i % 4}, "
					+ $"holes {i / 3 % 5}, champions {1 + i / 4 % 3}, vistas {1 + i / 7 % 6}, traps 0.{1 + i % 4}, scale 1, close 0.{2 + i % 6}, lifts {i % 3}";
				SuitePreset like = suite.Presets[i % suite.Presets.Count];
				bool built = suite.Recipes.Count > 1 && i % 3 == 0;
				suite.Preset(words[1], words[2], plan, built ? "built 60, cave 40; 3" : "cave 65, built 35; 3", string.Join(", ", like.Races) + " > " + like.Boss, "Chapel, Store, Den");
				BiomeSuite into = suites.Find(one => string.Equals(one.Biome, words[3], StringComparison.Ordinal)) ?? throw new FormatException($"There is no biome '{words[3]}'.");
				Blend(suite.Presets[suite.Presets.Count - 1].Settings.Mix, into, i % 3 == 0 ? SpaceForm.Built : SpaceForm.Cave);
				// Whoever lives there is as large as at home.
				DungeonSettings made = suite.Presets[suite.Presets.Count - 1].Settings;
				if (i % 9 == 4)
				{
					// Nothing but labyrinths, one under the other.
					foreach (AreaDesign design in AreaDesigns.All)
					{
						if (design.Walk == AreaWalk.Labyrinth)
						{
							made.AreaKinds.Add(design.Number);
						}
					}
				}
				else if (i % 9 == 1)
				{
					// Buildings one goes into: those of the lands it is built from, or all there are where these have none.
					var own = new List<int>();
					var all = new List<int>();
					foreach (AreaDesign design in AreaDesigns.All)
					{
						if (design.Monument != MonumentKind.None)
						{
							all.Add(design.Number);
							if (made.Mix.Kits.Exists(kit => design.Suits(kit.Kit)))
							{
								own.Add(design.Number);
							}
						}
					}
					made.AreaKinds.AddRange(own.Count > 0 ? own : all);
				}
				made.Fits = like.Settings.Fits;
				made.FitsWide = like.Settings.FitsWide;
				made.BossFits = like.Settings.BossFits;
			}
		}

		/// <summary>
		/// Lets a dungeon end in another land: it is built by its own people at the entrance and goes down into what lies under
		/// them, and whoever waits at the end waits there. One kit of that land only: each land has textures of its own.
		/// </summary>
		/// <param name="wanted">What the other land's part is to be, where that land has such a kit.</param>
		public static void Blend(DungeonMix mix, BiomeSuite into, SpaceForm wanted)
		{
			KitRecipe kit = into.Recipes.Find(one => one.Form == wanted) ?? into.Recipes.Find(one => one.Form != SpaceForm.Open);
			float whole = 0f;
			foreach (DungeonMixKit own in mix.Kits)
			{
				whole += own.Share;
			}
			foreach (DungeonMixKit own in mix.Kits)
			{
				own.Share = whole > 0f ? own.Share / whole * 0.6f : own.Share;
				own.Where = own.Where == MixPlace.End ? MixPlace.Anywhere : own.Where;
			}
			// The hewn part of it first, then whatever that was dug into.
			DungeonMixKit first = mix.Kits.Find(own => own.Forms.Contains(SpaceForm.Built));
			if (first != null && mix.Kits.Count > 1 && !mix.Kits.Exists(own => own.Where == MixPlace.Start))
			{
				first.Where = MixPlace.Start;
			}
			mix.Kits.Add(new DungeonMixKit(kit.Address, mix.Kits.Count > 0 ? 0.4f : 1f, mix.Kits.Count > 0 ? MixPlace.End : MixPlace.Anywhere, kit.Form));
			mix.Changes = Mathf.Max(mix.Changes, mix.Kits.Count - 1);
		}
	}
}
#endif
