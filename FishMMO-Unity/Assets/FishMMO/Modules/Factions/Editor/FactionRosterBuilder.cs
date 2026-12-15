#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Builds the world's factions from the tables below: every race's own faction, the non-race factions (brigands,
	/// corsairs...), and the kin groups they belong to, with their places in affinity space and the lore bonds between them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Relations are not authored: <see cref="FactionRelations"/> works them out from affinity and bonds. The tables here
	/// say which kin each race belongs to, where each kin sits, and the lore that bends the distances (Seelie and Unseelie,
	/// dragons and giants). A race's faction sits near its kin's centre, spread a little by a hash of its name so kin
	/// neighbours are close allies without all being one point.
	/// </para>
	/// <para>
	/// <b>Adding a race.</b> Add it to a kin's race list and build: its faction is created at its kin's place, registered
	/// in Addressables, and every relation follows. The build refuses (and saves nothing) when any race is in no kin or in
	/// two. <b>Adding a non-race faction.</b> Add it to <see cref="NonRace"/> (and any bonds) and build, or create a faction
	/// asset by hand (Kind NonRace, a kin, an affinity): <see cref="FactionAssetGuard"/> registers it in Addressables, and
	/// the Check on the Dashboard's Faction Groups page says what it still needs. The window and every rule pick it up from the asset alone.
	/// </para>
	/// <para>
	/// <b>Hand tuning survives.</b> The tables seed new assets only. An existing group keeps its temperament and bonds, and an
	/// existing faction its group, affinity, bonds and description, so what is authored in the Dashboard's Faction
	/// Groups page or the inspector is not undone by the next build.
	/// </para>
	/// <para>
	/// Faction IDs are hashes of their asset names, so factions are never renamed here: a renamed faction would orphan
	/// every character's earned standing with it.
	/// </para>
	/// </remarks>
	public static class FactionRosterBuilder
	{
		/// <summary>Where faction templates live.</summary>
		public const string TemplateFolder = "Assets/FishMMO/Modules/Factions/Templates";

		/// <summary>Kin group assets.</summary>
		public const string KinFolder = TemplateFolder + "/Kin";

		/// <summary>Race factions, one per race, named as the race.</summary>
		public const string RaceFolder = TemplateFolder + "/Races";

		/// <summary>Non-race factions.</summary>
		public const string NonRaceFolder = TemplateFolder + "/NonRace";

		/// <summary>The kin of the non-race factions.</summary>
		public const string LawlessKin = "Lawless";

		/// <summary>How far a race's faction may sit from its kin's centre on each axis.</summary>
		public const int Spread = 14;

		/// <summary>Assets of the earlier roster (factions by bloc and their matrix), deleted by a build.</summary>
		public static readonly string[] Retired =
		{
			"Kingdom of Men", "Highborn Nations", "Lords of the Deep", "Celestial Host", "Sanctuary", "Free Peoples",
			"Sea Kingdoms", "Fey Courts", "Giant Kin", "Dragonflights", "Elemental Planes", "Wild Beasts", "Orc Horde",
			"Undead Legion", "Infernal Pact", "Underdark Dominion", "Aberrant Deep", "Unseelie Court", "Chaos Warbands",
			"FactionMatrix",
		};

		/// <summary>A kin group: its place, colour, description (applied when created) and races.</summary>
		public sealed class KinSpec
		{
			public readonly string Name;
			public readonly Vector3Int Centre;
			public readonly int Disposition;
			public readonly bool NeutralToOthers;
			public readonly string Color;
			public readonly string Description;
			public readonly string[] Races;

			public KinSpec(string name, int chaosToOrder, int wildToCivilised, int darkToLight, string color, string description, params string[] races)
				: this(name, new Vector3Int(chaosToOrder, wildToCivilised, darkToLight), 0, false, color, description, races)
			{
			}

			public KinSpec(string name, Vector3Int centre, int disposition, bool neutralToOthers, string color, string description, string[] races)
			{
				Name = name;
				Centre = centre;
				Disposition = disposition;
				NeutralToOthers = neutralToOthers;
				Color = color;
				Description = description;
				Races = races;
			}
		}

		/// <summary>A non-race faction: its place and disposition (added to the Lawless kin's), and its description.</summary>
		public sealed class NonRaceSpec
		{
			public readonly string Name;
			public readonly Vector3Int Affinity;
			public readonly int Disposition;
			public readonly string Description;

			public NonRaceSpec(string name, int chaosToOrder, int wildToCivilised, int darkToLight, int disposition, string description)
			{
				Name = name;
				Affinity = new Vector3Int(chaosToOrder, wildToCivilised, darkToLight);
				Disposition = disposition;
				Description = description;
			}
		}

		/// <summary>
		/// Every kin group, in the Factions window's order, and its races. Axes: Chaos (-) to Order (+), Wild (-) to
		/// Civilised (+), Dark (-) to Light (+).
		/// </summary>
		public static readonly KinSpec[] Kins =
		{
			new KinSpec("Realms of Men", 60, 80, 55, "#d9b26a",
				"The many realms of men and their near kin: hill and moor, sand and frost, sky and tide, each its own crown.",
				"Human", "Half-Elf", "Halfling", "Hillfolk", "Moorfolk", "Tidewalker", "Sandstrider", "Frostkin", "Ashenfolk",
				"Skyfolk", "Reedfolk", "Wildblood", "Elementborn"),
			new KinSpec("Highborn Nations", 50, 40, 80, "#8fd6a0",
				"The elder peoples of the forests and their sacred beasts.",
				"Elf", "Wood Elf", "Dryad", "Treefolk", "Unicorn"),
			new KinSpec("Lords of the Deep", 80, 70, 40, "#c98f5a",
				"Dwarves, gnomes and the stone-born of the mountain halls.",
				"Dwarf", "Gnome", "Deep Gnome", "Cragborn", "Forgeborn", "Molefolk"),
			new KinSpec("Celestial Host", 90, 50, 100, "#f3e7a1",
				"The bright host of the higher realms and the mortals of its blood: heralds, guardians and judges sworn against the pit and the grave.",
				"Angel", "Celestial", "Seraph", "Dawnborn", "Phoenix"),
			new KinSpec("Sanctuary", new Vector3Int(40, 20, 10), 0, true, "#a8b4c4",
				"Golems, guardians and living statues that keep the old places and take no side.",
				new[] { "Animated Armor", "Bronze Golem", "Clay Golem", "Clockwork Soldier", "Crystal Golem", "Gargoyle", "Golem",
				"Ice Golem", "Iron Golem", "Living Statue", "Rune Guardian", "Sand Golem", "Scarecrow", "Stone Golem",
				"Wood Golem", "Duskherald" }),
			new KinSpec("Beastfolk Tribes", 0, 10, 40, "#b7c46a",
				"The free tribes and towns of the beastfolk: traders, hunters and wanderers who bow to no crown.",
				"Bearfolk", "Birdfolk", "Boarfolk", "Catfolk", "Centaur", "Elephantfolk", "Foxfolk", "Frogfolk",
				"Poison Frogfolk", "Goatfolk", "Hareling", "Lionfolk", "Lizardfolk", "Mantisfolk", "Owlfolk", "Ravenfolk",
				"Stagfolk", "Wolffolk"),
			new KinSpec("Nightkin Holds", 10, 20, -20, "#8b86c9",
				"The cave cities of the night-dwelling peoples, wary of the sun and of those who hunt in it.",
				"Batfolk", "Naga", "Nightkin"),
			new KinSpec("Sea Kingdoms", 20, 30, 30, "#5fb7d4",
				"The peoples of reef, river and trench, ruled from coral courts beneath the waves.",
				"Merfolk", "Deepfin", "Fishfolk", "Reefborn", "Otterfolk", "Turtlefolk", "Crabfolk", "Squidfolk", "Eelfolk",
				"Undine", "Nixie"),
			new KinSpec("Fey Courts", -40, -10, 60, "#d79be0",
				"The Seelie courts of the fey: tricksters and keepers of glade, dew and dusk, sworn foes of the Unseelie.",
				"Fae", "Pixie", "Sprite", "Dewling", "Glimmerling", "Sylph", "Satyr", "Brownie", "Frostsprite", "Mirrorling",
				"Mothkin", "Duskdancer", "Changeling", "Mosskin", "Sporeling", "Thistlekin"),
			new KinSpec("Giant Kin", 10, -40, 10, "#9fb0bf",
				"The old giant clans of mountain, sea and storm, who remember the world before kingdoms.",
				"Storm Giant", "Cloud Giant", "Stone Giant", "Mountain Giant", "Elder Giant", "Forest Giant", "Sea Giant",
				"Sand Giant", "Frost Giant", "Bog Giant"),
			new KinSpec("Dragonflights", 20, -50, -10, "#e07a5f",
				"Dragons, drakes and their kobold servants, each flight loyal to its eldest wyrm.",
				"Dragon", "Elder Wyrm", "Drake", "Drakekin", "Ember Drake", "Frost Drake", "Storm Drake", "Sea Drake",
				"Cave Drake", "Wyvern", "Lindworm", "Bog Wyrm", "Kobold"),
			new KinSpec("Elemental Planes", 0, -70, 0, "#f0a35e",
				"Living fire, stone, water and storm that answer to no mortal power.",
				"Air Elemental", "Earth Elemental", "Fire Elemental", "Ice Elemental", "Lava Elemental", "Lightning Elemental",
				"Sand Elemental", "Steam Elemental", "Storm Elemental", "Water Elemental", "Cinderling", "Frostling",
				"Stormling", "Magma Hound", "Salamander"),
			new KinSpec("Beasts", -20, -100, 10, "#a3a37a",
				"The great beasts of the wilds, loyal to nothing but hunger and territory.",
				"Arachnid", "Boar", "Carrion Crow", "Cave Bear", "Cave Lion", "Dire Boar", "Dire Hound", "Dire Wolf",
				"Frost Wolf", "Giant Bat", "Giant Beetle", "Giant Eagle", "Giant Rat", "Giant Serpent", "Giant Spider",
				"Giant Toad", "Grave Moth", "Great Elk", "Griffin", "Marsh Leech", "Rock Tortoise", "Sabre Cat", "Scorpion",
				"Talonbear", "Thunder Lizard", "Wasp Swarm"),
			new KinSpec("Monstrosities", -50, -90, -40, "#b06a6a",
				"Hunting horrors bred of old magic: many-headed, stone-eyed, devouring.",
				"Basilisk", "Chimera", "Cockatrice", "Hydra", "Manticore", "Rat King", "Sand Worm"),
			new KinSpec("Verdant Blight", -30, -80, -20, "#6f9a55",
				"Thorn, vine and rot grown hungry: the green that strangles.",
				"Bramble Beast", "Thornbeast", "Vine Horror", "Mire Shambler", "Rootwalker", "Mandrake", "Blightbloom"),
			new KinSpec("Leviathans", -20, -90, -30, "#4f86a8",
				"The great hunters of the deep water.",
				"Kraken", "Leviathan", "Sea Serpent", "Giant Eel", "Giant Crab", "Kelp Lurker"),
			new KinSpec("Orc Horde", -30, 20, -60, "#a85b3c",
				"Orcs, ogres and trolls under the warlords' banners.",
				"Orc", "Hobgoblin", "Bugbear", "Ogre", "Troll", "Cave Troll", "Bog Troll", "Snow Troll", "Sea Troll",
				"Sharkfolk", "Troglodyte"),
			new KinSpec("Goblin Warrens", -60, 10, -40, "#9c9a46",
				"The goblin tunnels and their endless squabbling clans.",
				"Goblin", "Hill Goblin", "Bog Goblin"),
			new KinSpec("Gnoll Packs", -60, -40, -50, "#b08a4a",
				"Gnolls and hyenafolk, ranging packs that follow the hungry moon.",
				"Gnoll", "Hyenafolk"),
			new KinSpec("Giant Tyrants", -10, -20, -60, "#8a5a4a",
				"Fire and hill giants, ettins and cyclopes who rule by fear.",
				"Fire Giant", "Hill Giant", "Ettin", "Cyclops"),
			new KinSpec("Undead Legion", 50, 10, -100, "#7d8a7a",
				"The marching dead and the masters of the grave.",
				"Ashen Dead", "Banshee", "Bog Mummy", "Bonecaller", "Bone Golem", "Bone Wyrm", "Death Knight", "Drowned One",
				"Dust Wraith", "Frozen Dead", "Ghast", "Ghost", "Ghost Knight", "Ghoul", "Gravewalker", "Headless Rider",
				"Hollow Priest", "Ice Wraith", "Lantern Ghost", "Lich", "Mummy", "Phantom", "Plague Walker", "Poltergeist",
				"Revenant", "Shade", "Skeleton", "Specter", "Spirit", "Undead", "Vampire", "Wailer", "Wight", "Wraith",
				"Zombie", "Flesh Golem"),
			new KinSpec("Infernal Pact", 30, 40, -90, "#c2413b",
				"The fiends of the pit and the mortals bound to them by blood and contract.",
				"Demon", "Devil", "Imp", "Succubus", "Pitborn", "Wrathspawn", "Hellhound", "Nightmare", "Soulbroker",
				"Hellborn", "Cambion"),
			new KinSpec("Underdark Dominion", 60, 60, -70, "#7a5fa8",
				"The dark elf and duergar cities of the lightless deep and the spider cult that rules them.",
				"Dark Elf", "Spider Elf", "Duergar", "Spiderkin", "Blindkin"),
			new KinSpec("Aberrant Deep", -90, -70, -80, "#9a4f8f",
				"Things from beyond the world and below it: slimes, eyes and mind-eaters that hate all thinking life.",
				"Abyssal Dreamer", "Brain Leech", "Carrion Bloat", "Deep Grasper", "Flesh Weaver", "Gazer", "Gloomcrawler",
				"Hivemind", "Jelly", "Mimic", "Mindreaver", "Ooze", "Riftspawn", "Slime", "Slime King", "Spider Queen",
				"Void Spawn", "Wall Crawler", "Deepfolk"),
			new KinSpec("Unseelie Court", -70, -20, -50, "#6c4f7c",
				"The cruel court of the fey: redcaps, hags and sirens who feed on fear and drowning.",
				"Redcap", "Gremlin", "Boggart", "Wisp", "Briarwitch", "Hag", "Sea Hag", "Siren", "Willow Witch",
				"Doppelganger"),
			new KinSpec("Chaos Warbands", -100, -30, -50, "#b8443a",
				"Chaos-tainted beastmen and cursed hunters who raid the free tribes and the kingdoms of men.",
				"Beastman", "Werewolf", "Ratfolk", "Harpy", "Gorgon", "Serpentfolk", "Minotaur"),
			new KinSpec(LawlessKin, new Vector3Int(-40, 50, -40), -4000, false, "#8c8c8c",
				"Banners of no one race: outlaws, mercenaries and cults whose members come from anywhere.",
				new string[0]),
		};

		/// <summary>The non-race factions (all of the <see cref="LawlessKin"/> kin).</summary>
		public static readonly NonRaceSpec[] NonRace =
		{
			new NonRaceSpec("Brigands", -60, 50, -30, 0, "Highway robbers and bandit camps that prey on roads and villages."),
			new NonRaceSpec("Corsairs", -50, 30, -20, 0, "Pirates of the coasts and their hidden coves."),
			new NonRaceSpec("Smugglers' Ring", -20, 70, -10, 1000, "Runners of contraband through tunnels and coves, friendly to whoever pays."),
			new NonRaceSpec("Cults", -60, 10, -80, -1000, "Secret worshippers of the pit and the void, meeting in hidden places."),
			new NonRaceSpec("Thieves' Guild", -10, 90, -30, 1000, "The organised thieves of the cities."),
			new NonRaceSpec("Slavers", -30, 60, -70, -2000, "Takers and sellers of captives, hated by the free tribes."),
			new NonRaceSpec("Assassins' Order", 40, 80, -50, 0, "Killers for hire, bound by their own strict order."),
			new NonRaceSpec("Free Companies", 0, 60, 0, 4000, "Mercenary bands who fight for coin and keep their word."),
			new NonRaceSpec("Witch Covens", -50, -30, -40, 0, "Hedge witches and darker sisterhoods of the wild places."),
			new NonRaceSpec("Reavers", -90, 20, -40, -1000, "Raiders who burn and plunder for the warbands."),
			new NonRaceSpec("Poachers", -30, -20, -20, 1000, "Hunters of the forbidden game of the wilds."),
			new NonRaceSpec("Grave Robbers", -20, 40, -60, 0, "Diggers of tombs, and suppliers of the necromancers."),
		};

		/// <summary>Lore between whole kin groups in standing units (positive allies, negative enemies), added to every pair of their factions.</summary>
		public static readonly (string, string, int)[] KinBonds =
		{
			("Realms of Men", "Highborn Nations", 3500),    // the old alliance of men and elves
			("Realms of Men", "Lords of the Deep", 3500),   // trade and the long war against the horde
			("Realms of Men", "Celestial Host", 2500),
			("Highborn Nations", "Celestial Host", 2500),
			("Lords of the Deep", "Celestial Host", 2500),
			("Highborn Nations", "Fey Courts", 4500),       // elves and the Seelie share the old forests
			("Realms of Men", "Beastfolk Tribes", 3000),    // the roads and markets the free towns live on
			("Beastfolk Tribes", "Nightkin Holds", 3000),
			("Orc Horde", "Goblin Warrens", 6000),
			("Orc Horde", "Gnoll Packs", 4000),
			("Orc Horde", "Giant Tyrants", 5000),
			("Orc Horde", "Chaos Warbands", 5000),          // the warbands march with the horde
			("Underdark Dominion", "Infernal Pact", 5000),   // the spider cult's demon pacts
			("Beasts", "Leviathans", 2000),
			("Fey Courts", "Unseelie Court", -6000),        // Seelie against Unseelie
			("Fey Courts", "Undead Legion", -5000),         // the living green against the grave
			("Celestial Host", "Undead Legion", -4000),
			("Celestial Host", "Infernal Pact", -6000),
			("Beastfolk Tribes", "Chaos Warbands", -6000),  // the warbands raid the free tribes first
			("Sea Kingdoms", "Aberrant Deep", -6000),       // the trench horrors rise into the coral courts
			("Sea Kingdoms", "Orc Horde", -4000),           // shark and troll reavers on the coasts
			("Sea Kingdoms", "Leviathans", -3000),
			("Dragonflights", "Giant Kin", -6000),          // the oldest war in the world
			("Dragonflights", "Lords of the Deep", -5000),  // hoards, and the halls dragons took
			("Underdark Dominion", "Aberrant Deep", -6000), // rivals for the lightless deep
			("Giant Kin", "Giant Tyrants", -4000),          // the old clans and the tyrants who left them
			("Lords of the Deep", "Goblin Warrens", -3000), // the tunnel wars
			("Highborn Nations", "Verdant Blight", -4000),
		};

		/// <summary>Lore between particular factions (by name: a race or a non-race faction).</summary>
		public static readonly (string, string, int)[] FactionBonds =
		{
			("Smugglers' Ring", "Corsairs", 4000),
			("Thieves' Guild", "Smugglers' Ring", 4000),
			("Brigands", "Free Companies", -5000),
			("Elf", "Dark Elf", -6000),
			("Dwarf", "Duergar", -5000),
		};

		/// <summary>Lore between a faction (by name) and every faction of a kin group.</summary>
		public static readonly (string, string, int)[] FactionKinBonds =
		{
			("Cults", "Infernal Pact", 7000),
			("Cults", "Celestial Host", -4000),
			("Grave Robbers", "Undead Legion", 5000),
			("Witch Covens", "Unseelie Court", 5000),
			("Reavers", "Orc Horde", 6000),
			("Reavers", "Chaos Warbands", 4000),
			("Assassins' Order", "Underdark Dominion", 5000),
			("Free Companies", "Realms of Men", 3000),
			("Brigands", "Realms of Men", -3000),
			("Corsairs", "Sea Kingdoms", -4000),
			("Slavers", "Beastfolk Tribes", -6000),
			("Poachers", "Beasts", -6000),
			("Poachers", "Highborn Nations", -3000),
		};

		/// <summary>The Dashboard's button: builds, and shows what went wrong if anything did.</summary>
		public static void BuildWithDialog()
		{
			List<string> errors = Build();
			if (errors.Count > 0)
			{
				EditorUtility.DisplayDialog("Faction roster", string.Join("\n", errors.Take(30)), "OK");
			}
		}

		/// <summary>For <c>-executeMethod</c>: builds, logs, and exits 0 on success, 1 on any error.</summary>
		public static void BuildBatch()
		{
			List<string> errors = Build();
			foreach (string error in errors)
			{
				Debug.LogError("[FactionRosterBuilder] " + error);
			}
			EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
		}

		/// <summary>
		/// A race faction's place: its kin's centre moved by up to <see cref="Spread"/> on each axis, by a hash of the race's
		/// name (so the same race always lands in the same place), kept inside -100..100.
		/// </summary>
		public static Vector3Int RaceAffinity(Vector3Int centre, string race)
		{
			uint hash = (uint)("FactionAffinity" + race).GetDeterministicHashCode();
			uint span = Spread * 2 + 1;
			int x = (int)(hash % span) - Spread;
			int y = (int)(hash / span % span) - Spread;
			int z = (int)(hash / (span * span) % span) - Spread;
			return new Vector3Int(Mathf.Clamp(centre.x + x, -100, 100), Mathf.Clamp(centre.y + y, -100, 100), Mathf.Clamp(centre.z + z, -100, 100));
		}

		/// <summary>
		/// Checks the tables against the race assets: every race in exactly one kin, every name real, every bond naming a
		/// real kin or faction, no faction name used twice. Saves nothing.
		/// </summary>
		public static List<string> Validate(IReadOnlyDictionary<string, RaceTemplate> races)
		{
			var errors = new List<string>();
			var seen = new Dictionary<string, string>(StringComparer.Ordinal);
			var kinNames = new HashSet<string>(StringComparer.Ordinal);
			foreach (KinSpec kin in Kins)
			{
				if (!kinNames.Add(kin.Name))
				{
					errors.Add($"Kin '{kin.Name}' is listed twice.");
				}
				foreach (string race in kin.Races)
				{
					if (!races.ContainsKey(race))
					{
						errors.Add($"Kin '{kin.Name}' lists '{race}', which is no race asset.");
					}
					if (seen.TryGetValue(race, out string other))
					{
						errors.Add($"'{race}' is in both '{other}' and '{kin.Name}'.");
					}
					else
					{
						seen[race] = kin.Name;
					}
				}
			}
			foreach (string race in races.Keys)
			{
				if (!seen.ContainsKey(race))
				{
					errors.Add($"Race '{race}' is in no kin group (add it to one in FactionRosterBuilder.Kins).");
				}
			}
			if (!kinNames.Contains(LawlessKin))
			{
				errors.Add($"The '{LawlessKin}' kin of the non-race factions is missing.");
			}
			var factionNames = new HashSet<string>(races.Keys, StringComparer.Ordinal);
			foreach (NonRaceSpec spec in NonRace)
			{
				if (!factionNames.Add(spec.Name))
				{
					errors.Add($"Non-race faction '{spec.Name}' shares its name with a race or another faction.");
				}
			}
			foreach ((string a, string b, int _) in KinBonds)
			{
				if (!kinNames.Contains(a) || !kinNames.Contains(b) || a == b)
				{
					errors.Add($"Kin bond ({a}, {b}) names a kin that does not exist, or the same kin twice.");
				}
			}
			foreach ((string a, string b, int _) in FactionBonds)
			{
				if (!factionNames.Contains(a) || !factionNames.Contains(b) || a == b)
				{
					errors.Add($"Faction bond ({a}, {b}) names a faction that does not exist, or the same faction twice.");
				}
			}
			foreach ((string a, string b, int _) in FactionKinBonds)
			{
				if (!factionNames.Contains(a) || !kinNames.Contains(b))
				{
					errors.Add($"Faction-to-kin bond ({a}, {b}) names a faction or kin that does not exist.");
				}
			}
			return errors;
		}

		/// <summary>Every race asset in the project by name.</summary>
		public static Dictionary<string, RaceTemplate> LoadRaces(List<string> errors)
		{
			var races = new Dictionary<string, RaceTemplate>(StringComparer.Ordinal);
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(RaceTemplate)))
			{
				RaceTemplate race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (race == null)
				{
					continue;
				}
				if (races.ContainsKey(race.name))
				{
					errors?.Add($"Two race assets are named '{race.name}'.");
					continue;
				}
				races[race.name] = race;
			}
			return races;
		}

		/// <summary>Builds and saves the roster; the list of errors (nothing is saved when it is not empty).</summary>
		public static List<string> Build()
		{
			var errors = new List<string>();
			Dictionary<string, RaceTemplate> races = LoadRaces(errors);
			errors.AddRange(Validate(races));
			if (errors.Count > 0)
			{
				return errors;
			}

			EnsureFolder(KinFolder);
			EnsureFolder(RaceFolder);
			EnsureFolder(NonRaceFolder);

			// Kin groups first: factions point at them.
			/* The tables seed what is missing. A group's temperament and bonds and a faction's group are authored in the
			 * assets afterwards (the Dashboard's Faction Groups page), so what already exists keeps them. */
			var newKins = new HashSet<string>(StringComparer.Ordinal);
			var kins = new Dictionary<string, FactionKinTemplate>(StringComparer.Ordinal);
			for (int i = 0; i < Kins.Length; ++i)
			{
				KinSpec spec = Kins[i];
				string path = $"{KinFolder}/{spec.Name}.asset";
				FactionKinTemplate kin = AssetDatabase.LoadAssetAtPath<FactionKinTemplate>(path);
				if (kin == null)
				{
					kin = ScriptableObject.CreateInstance<FactionKinTemplate>();
					kin.Description = spec.Description;
					kin.Centre = spec.Centre;
					if (ColorUtility.TryParseHtmlString(spec.Color, out Color color))
					{
						kin.Color = color;
					}
					kin.Disposition = spec.Disposition;
					kin.NeutralToOthers = spec.NeutralToOthers;
					AssetDatabase.CreateAsset(kin, path);
					newKins.Add(spec.Name);
				}
				kin.DisplayOrder = i;
				kins[spec.Name] = kin;
			}
			foreach (KinSpec spec in Kins)
			{
				FactionKinTemplate kin = kins[spec.Name];
				kin.Bonds ??= new List<FactionKinBond>();
				foreach ((string a, string b, int shift) in KinBonds)
				{
					if (a == spec.Name && (newKins.Contains(a) || newKins.Contains(b)))
					{
						SetKinBond(kin.Bonds, kins[b], shift);
					}
				}
				EditorUtility.SetDirty(kin);
			}

			var factions = new Dictionary<string, FactionTemplate>(StringComparer.Ordinal);
			var created = new List<FactionTemplate>();
			foreach (KinSpec spec in Kins)
			{
				FactionKinTemplate kin = kins[spec.Name];
				foreach (string raceName in spec.Races)
				{
					FactionTemplate faction = LoadOrCreate($"{RaceFolder}/{raceName}.asset", created, out bool isNew);
					if (faction.Kin == null)
					{
						faction.Kin = kin;
						faction.Affinity = RaceAffinity(kin.Centre, raceName);
					}
					if (isNew && string.IsNullOrEmpty(faction.Description))
					{
						faction.Description = spec.Description;
					}
					faction.Kind = FactionKind.Race;
					faction.StartingRaces = new List<RaceTemplate> { races[raceName] };
					factions[raceName] = faction;
				}
			}
			FactionKinTemplate lawless = kins[LawlessKin];
			foreach (NonRaceSpec spec in NonRace)
			{
				FactionTemplate faction = LoadOrCreate($"{NonRaceFolder}/{spec.Name}.asset", created, out bool isNew);
				if (faction.Kin == null)
				{
					faction.Kin = lawless;
					faction.Affinity = spec.Affinity;
					faction.Disposition = spec.Disposition;
				}
				if (isNew)
				{
					faction.Description = spec.Description;
				}
				faction.Kind = FactionKind.NonRace;
				faction.StartingRaces = new List<RaceTemplate>();
				factions[spec.Name] = faction;
			}

			var isCreated = new HashSet<FactionTemplate>(created);
			foreach ((string a, string b, int shift) in FactionBonds)
			{
				if (isCreated.Contains(factions[a]) || isCreated.Contains(factions[b]))
				{
					SetFactionBond(factions[a], new FactionBond(factions[b], shift));
				}
			}
			foreach ((string a, string b, int shift) in FactionKinBonds)
			{
				if (isCreated.Contains(factions[a]) || newKins.Contains(b))
				{
					SetFactionBond(factions[a], new FactionBond(kins[b], shift));
				}
			}
			foreach (FactionTemplate faction in factions.Values)
			{
				EditorUtility.SetDirty(faction);
			}

			string addressableError = RegisterAddressables(factions.Values);
			if (addressableError != null)
			{
				errors.Add(addressableError);
				return errors;
			}

			int retired = 0;
			foreach (string name in Retired)
			{
				string path = $"{TemplateFolder}/{name}.asset";
				if (AssetDatabase.LoadMainAssetAtPath(path) != null && AssetDatabase.DeleteAsset(path))
				{
					++retired;
				}
			}

			// Any faction asset the tables do not know (made by hand) is kept; reported so it is not a surprise.
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(FactionTemplate)))
			{
				FactionTemplate other = AssetDatabase.LoadAssetAtPath<FactionTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (other != null && !factions.ContainsKey(other.name))
				{
					Debug.Log($"[FactionRosterBuilder] Kept '{other.name}', a faction the tables do not list.");
					if (other.Kin == null)
					{
						errors.Add($"Faction '{other.name}' has no kin group.");
					}
				}
			}

			AssetDatabase.SaveAssets();
			FactionTemplate.InvalidateStartingRaces();
			FactionRelations.Invalidate();
			Debug.Log($"[FactionRosterBuilder] {factions.Count} factions ({created.Count} new), {kins.Count} kin groups, {races.Count} races, {retired} retired assets deleted.");

			// What the whole project's factions still lack (a hand-made one's kin, say); reported, not fatal.
			foreach (string problem in FactionRosterValidation.Validate())
			{
				Debug.LogWarning("[FactionRosterBuilder] " + problem);
			}
			return errors;
		}

		private static FactionTemplate LoadOrCreate(string path, List<FactionTemplate> created, out bool isNew)
		{
			FactionTemplate faction = AssetDatabase.LoadAssetAtPath<FactionTemplate>(path);
			isNew = faction == null;
			if (isNew)
			{
				faction = ScriptableObject.CreateInstance<FactionTemplate>();
				AssetDatabase.CreateAsset(faction, path);
				created.Add(faction);
			}
			faction.Bonds ??= new List<FactionBond>();
			return faction;
		}

		private static void SetKinBond(List<FactionKinBond> bonds, FactionKinTemplate kin, int shift)
		{
			for (int i = 0; i < bonds.Count; ++i)
			{
				if (bonds[i].Kin == kin)
				{
					bonds[i] = new FactionKinBond(kin, shift);
					return;
				}
			}
			bonds.Add(new FactionKinBond(kin, shift));
		}

		/// <summary>Sets the bond with the same target (faction, or kin), adding it if there is none; other bonds are kept.</summary>
		private static void SetFactionBond(FactionTemplate faction, FactionBond bond)
		{
			for (int i = 0; i < faction.Bonds.Count; ++i)
			{
				FactionBond existing = faction.Bonds[i];
				bool same = bond.Faction != null ? existing.Faction == bond.Faction : existing.Faction == null && existing.Kin == bond.Kin;
				if (same)
				{
					faction.Bonds[i] = bond;
					return;
				}
			}
			faction.Bonds.Add(bond);
		}

		private static void EnsureFolder(string path)
		{
			if (AssetDatabase.IsValidFolder(path))
			{
				return;
			}
			int slash = path.LastIndexOf('/');
			string parent = path.Substring(0, slash);
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
		}

		/// <summary>
		/// New faction templates go where every template is loaded from: the Shared_Static_Permanent group and label. Their
		/// address is prefixed (Faction/Human) because a race faction is named as its race, whose own template already has
		/// the bare name.
		/// </summary>
		private static string RegisterAddressables(IEnumerable<FactionTemplate> built)
		{
			return FactionAddressables.Register(built.Select(AssetDatabase.GetAssetPath));
		}
	}
}
#endif
