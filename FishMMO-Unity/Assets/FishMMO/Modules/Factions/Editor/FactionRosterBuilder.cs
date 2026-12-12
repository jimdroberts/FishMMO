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
	/// Builds the world's factions: every race in exactly one faction, every faction an alignment, and the faction matrix
	/// from those alignments plus the alliances and enmities set pair by pair here.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A faction per race would be hundreds of factions nobody could balance or read in a standings panel. A race belongs
	/// to a faction instead (<see cref="FactionTemplate.StartingRaces"/>): its NPCs take that faction's side, and a player
	/// of the race starts with that faction's standings. Relations are between the factions, so the matrix stays small.
	/// </para>
	/// <para>
	/// Relations start from alignment (<see cref="FactionTemplate.RelationFor"/>: good and evil are enemies, everything else
	/// neutral). <see cref="Alliances"/> and <see cref="Enmities"/> then set the pairs lore decides. Sanctuary is neutral to
	/// all, always. The result is written into the faction matrix asset and each faction's default allied, neutral and
	/// hostile sets; after a build the matrix inspector can still change any pair (then "Rebuild Factions").
	/// </para>
	/// <para>
	/// Faction IDs are hashes of their asset names, so existing factions are never renamed here: a renamed faction would
	/// orphan every character's stored standing with it. A new race must be added to <see cref="Factions"/> before a build
	/// passes: the build refuses (and saves nothing) when any race is in no faction or in two.
	/// </para>
	/// </remarks>
	public static class FactionRosterBuilder
	{
		/// <summary>Where faction templates live.</summary>
		public const string TemplateFolder = "Assets/FishMMO/Modules/Factions/Templates";

		/// <summary>The faction matrix asset.</summary>
		public const string MatrixPath = TemplateFolder + "/FactionMatrix.asset";

		/// <summary>The faction that is neutral to every other, whatever the tables below say.</summary>
		public const string NeutralToAll = "Sanctuary";

		/// <summary>One faction: its alignment, description (applied only to a faction this build creates) and races.</summary>
		public sealed class FactionSpec
		{
			public readonly string Name;
			public readonly FactionAlignment Alignment;
			public readonly string Description;
			public readonly string[] Races;

			public FactionSpec(string name, FactionAlignment alignment, string description, params string[] races)
			{
				Name = name;
				Alignment = alignment;
				Description = description;
				Races = races;
			}
		}

		/// <summary>Every faction and its races. The first six are the original factions (names unchanged: IDs).</summary>
		public static readonly FactionSpec[] Factions =
		{
			// Good
			new FactionSpec("Kingdom of Men", FactionAlignment.Good, null,
				"Human", "Half-Elf", "Halfling", "Hillfolk", "Moorfolk", "Tidewalker", "Sandstrider", "Frostkin", "Ashenfolk",
				"Skyfolk", "Reedfolk", "Wildblood", "Elementborn"),
			new FactionSpec("Highborn Nations", FactionAlignment.Good, null,
				"Elf", "Wood Elf", "Dryad", "Treefolk", "Unicorn"),
			new FactionSpec("Lords of the Deep", FactionAlignment.Good, null,
				"Dwarf", "Gnome", "Deep Gnome", "Cragborn", "Forgeborn", "Molefolk"),
			new FactionSpec("Celestial Host", FactionAlignment.Good,
				"The bright host of the higher realms and the mortals of its blood: heralds, guardians and judges sworn against the pit and the grave.",
				"Angel", "Celestial", "Seraph", "Dawnborn", "Phoenix"),

			// Neutral
			new FactionSpec("Sanctuary", FactionAlignment.Neutral, null,
				"Animated Armor", "Bronze Golem", "Clay Golem", "Clockwork Soldier", "Crystal Golem", "Gargoyle", "Golem",
				"Ice Golem", "Iron Golem", "Living Statue", "Rune Guardian", "Sand Golem", "Scarecrow", "Stone Golem",
				"Wood Golem", "Duskherald"),
			new FactionSpec("Free Peoples", FactionAlignment.Neutral,
				"The free tribes and towns of the beastfolk and the cave cities: traders, hunters and wanderers who bow to no crown.",
				"Batfolk", "Bearfolk", "Birdfolk", "Boarfolk", "Catfolk", "Centaur", "Elephantfolk", "Foxfolk", "Frogfolk",
				"Poison Frogfolk", "Goatfolk", "Hareling", "Lionfolk", "Lizardfolk", "Mantisfolk", "Owlfolk", "Ravenfolk",
				"Stagfolk", "Wolffolk", "Naga", "Nightkin"),
			new FactionSpec("Sea Kingdoms", FactionAlignment.Neutral,
				"The peoples of reef, river and trench, ruled from coral courts beneath the waves.",
				"Merfolk", "Deepfin", "Fishfolk", "Reefborn", "Otterfolk", "Turtlefolk", "Crabfolk", "Squidfolk", "Eelfolk",
				"Undine", "Nixie"),
			new FactionSpec("Fey Courts", FactionAlignment.Neutral,
				"The Seelie courts of the fey: tricksters and keepers of glade, dew and dusk, sworn foes of the Unseelie.",
				"Fae", "Pixie", "Sprite", "Dewling", "Glimmerling", "Sylph", "Satyr", "Brownie", "Frostsprite", "Mirrorling",
				"Mothkin", "Duskdancer", "Changeling", "Mosskin", "Sporeling", "Thistlekin"),
			new FactionSpec("Giant Kin", FactionAlignment.Neutral,
				"The old giant clans of mountain, sea and storm, who remember the world before kingdoms.",
				"Storm Giant", "Cloud Giant", "Stone Giant", "Mountain Giant", "Elder Giant", "Forest Giant", "Sea Giant",
				"Sand Giant", "Frost Giant", "Bog Giant"),
			new FactionSpec("Dragonflights", FactionAlignment.Neutral,
				"Dragons, drakes and their kobold servants, each flight loyal to its eldest wyrm.",
				"Dragon", "Elder Wyrm", "Drake", "Drakekin", "Ember Drake", "Frost Drake", "Storm Drake", "Sea Drake",
				"Cave Drake", "Wyvern", "Lindworm", "Bog Wyrm", "Kobold"),
			new FactionSpec("Elemental Planes", FactionAlignment.Neutral,
				"Living fire, stone, water and storm that answer to no mortal power.",
				"Air Elemental", "Earth Elemental", "Fire Elemental", "Ice Elemental", "Lava Elemental", "Lightning Elemental",
				"Sand Elemental", "Steam Elemental", "Storm Elemental", "Water Elemental", "Cinderling", "Frostling",
				"Stormling", "Magma Hound", "Salamander"),
			new FactionSpec("Wild Beasts", FactionAlignment.Neutral,
				"The great beasts and hunting horrors of the wilds, loyal to nothing but hunger and territory.",
				"Arachnid", "Basilisk", "Boar", "Carrion Crow", "Cave Bear", "Cave Lion", "Chimera", "Cockatrice", "Dire Boar",
				"Dire Hound", "Dire Wolf", "Frost Wolf", "Giant Bat", "Giant Beetle", "Giant Eagle", "Giant Rat",
				"Giant Serpent", "Giant Spider", "Giant Toad", "Grave Moth", "Great Elk", "Griffin", "Hydra", "Manticore",
				"Marsh Leech", "Rat King", "Rock Tortoise", "Sabre Cat", "Sand Worm", "Scorpion", "Talonbear",
				"Thunder Lizard", "Wasp Swarm",
				"Kraken", "Leviathan", "Sea Serpent", "Giant Eel", "Giant Crab", "Kelp Lurker",
				"Bramble Beast", "Thornbeast", "Vine Horror", "Mire Shambler", "Rootwalker", "Mandrake", "Blightbloom"),

			// Evil
			new FactionSpec("Orc Horde", FactionAlignment.Evil, null,
				"Orc", "Hobgoblin", "Bugbear", "Goblin", "Hill Goblin", "Bog Goblin", "Ogre", "Troll", "Cave Troll",
				"Bog Troll", "Snow Troll", "Sea Troll", "Gnoll", "Hyenafolk", "Sharkfolk", "Fire Giant", "Hill Giant", "Ettin",
				"Cyclops", "Troglodyte"),
			new FactionSpec("Undead Legion", FactionAlignment.Evil, null,
				"Ashen Dead", "Banshee", "Bog Mummy", "Bonecaller", "Bone Golem", "Bone Wyrm", "Death Knight", "Drowned One",
				"Dust Wraith", "Frozen Dead", "Ghast", "Ghost", "Ghost Knight", "Ghoul", "Gravewalker", "Headless Rider",
				"Hollow Priest", "Ice Wraith", "Lantern Ghost", "Lich", "Mummy", "Phantom", "Plague Walker", "Poltergeist",
				"Revenant", "Shade", "Skeleton", "Specter", "Spirit", "Undead", "Vampire", "Wailer", "Wight", "Wraith",
				"Zombie", "Flesh Golem"),
			new FactionSpec("Infernal Pact", FactionAlignment.Evil,
				"The fiends of the pit and the mortals bound to them by blood and contract.",
				"Demon", "Devil", "Imp", "Succubus", "Pitborn", "Wrathspawn", "Hellhound", "Nightmare", "Soulbroker",
				"Hellborn", "Cambion"),
			new FactionSpec("Underdark Dominion", FactionAlignment.Evil,
				"The dark elf and duergar cities of the lightless deep and the spider cult that rules them.",
				"Dark Elf", "Spider Elf", "Duergar", "Spiderkin", "Blindkin"),
			new FactionSpec("Aberrant Deep", FactionAlignment.Evil,
				"Things from beyond the world and below it: slimes, eyes and mind-eaters that hate all thinking life.",
				"Abyssal Dreamer", "Brain Leech", "Carrion Bloat", "Deep Grasper", "Flesh Weaver", "Gazer", "Gloomcrawler",
				"Hivemind", "Jelly", "Mimic", "Mindreaver", "Ooze", "Riftspawn", "Slime", "Slime King", "Spider Queen",
				"Void Spawn", "Wall Crawler", "Deepfolk"),
			new FactionSpec("Unseelie Court", FactionAlignment.Evil,
				"The cruel court of the fey: redcaps, hags and sirens who feed on fear and drowning.",
				"Redcap", "Gremlin", "Boggart", "Wisp", "Briarwitch", "Hag", "Sea Hag", "Siren", "Willow Witch",
				"Doppelganger"),
			new FactionSpec("Chaos Warbands", FactionAlignment.Evil,
				"Chaos-tainted beastmen and cursed hunters who raid the free tribes and the kingdoms of men.",
				"Beastman", "Werewolf", "Ratfolk", "Harpy", "Gorgon", "Serpentfolk", "Minotaur"),
		};

		/// <summary>Pairs that are allies whatever their alignments say.</summary>
		public static readonly (string, string)[] Alliances =
		{
			("Kingdom of Men", "Highborn Nations"),   // the old alliance of men and elves
			("Kingdom of Men", "Lords of the Deep"),  // trade and the long war against the horde
			("Kingdom of Men", "Celestial Host"),
			("Highborn Nations", "Celestial Host"),
			("Lords of the Deep", "Celestial Host"),
			("Highborn Nations", "Fey Courts"),       // elves and the Seelie share the old forests
			("Kingdom of Men", "Free Peoples"),       // the roads and markets the free towns live on
			("Orc Horde", "Chaos Warbands"),          // the warbands march with the horde
			("Underdark Dominion", "Infernal Pact"),  // the spider cult's demon pacts
		};

		/// <summary>Pairs that are enemies whatever their alignments say.</summary>
		public static readonly (string, string)[] Enmities =
		{
			("Fey Courts", "Unseelie Court"),         // Seelie against Unseelie
			("Fey Courts", "Undead Legion"),          // the living green against the grave
			("Free Peoples", "Chaos Warbands"),       // the warbands raid the free tribes first
			("Sea Kingdoms", "Aberrant Deep"),        // the trench horrors rise into the coral courts
			("Sea Kingdoms", "Orc Horde"),            // shark and troll reavers on the coasts
			("Dragonflights", "Giant Kin"),           // the oldest war in the world
			("Dragonflights", "Lords of the Deep"),   // hoards, and the halls dragons took
			("Underdark Dominion", "Aberrant Deep"),  // rivals for the lightless deep
		};

		[MenuItem("FishMMO/Factions/Build Faction Roster")]
		public static void BuildFromMenu()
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

		/// <summary>The relation the tables give two different factions.</summary>
		public static FactionAllianceLevel RelationBetween(FactionSpec a, FactionSpec b)
		{
			if (a.Name == NeutralToAll || b.Name == NeutralToAll)
			{
				return FactionAllianceLevel.Neutral;
			}
			if (Alliances.Any(p => Is(p, a.Name, b.Name)))
			{
				return FactionAllianceLevel.Ally;
			}
			if (Enmities.Any(p => Is(p, a.Name, b.Name)))
			{
				return FactionAllianceLevel.Enemy;
			}
			return FactionTemplate.RelationFor(a.Alignment, b.Alignment);
		}

		private static bool Is((string, string) pair, string a, string b)
		{
			return (pair.Item1 == a && pair.Item2 == b) || (pair.Item1 == b && pair.Item2 == a);
		}

		/// <summary>
		/// Checks the tables against the race assets: every race in exactly one faction, every name real, every pair naming
		/// a faction, no pair both allied and hostile, Sanctuary in no pair. Saves nothing.
		/// </summary>
		public static List<string> Validate(IReadOnlyDictionary<string, RaceTemplate> races)
		{
			var errors = new List<string>();
			var seen = new Dictionary<string, string>(StringComparer.Ordinal);
			var factionNames = new HashSet<string>(StringComparer.Ordinal);
			foreach (FactionSpec spec in Factions)
			{
				if (!factionNames.Add(spec.Name))
				{
					errors.Add($"Faction '{spec.Name}' is listed twice.");
				}
				foreach (string race in spec.Races)
				{
					if (!races.ContainsKey(race))
					{
						errors.Add($"'{spec.Name}' lists '{race}', which is no race asset.");
					}
					if (seen.TryGetValue(race, out string other))
					{
						errors.Add($"'{race}' is in both '{other}' and '{spec.Name}'.");
					}
					else
					{
						seen[race] = spec.Name;
					}
				}
			}
			foreach (string race in races.Keys)
			{
				if (!seen.ContainsKey(race))
				{
					errors.Add($"Race '{race}' is in no faction.");
				}
			}
			foreach ((string, string) pair in Alliances.Concat(Enmities))
			{
				if (!factionNames.Contains(pair.Item1) || !factionNames.Contains(pair.Item2))
				{
					errors.Add($"Relation ({pair.Item1}, {pair.Item2}) names a faction that does not exist.");
				}
				if (pair.Item1 == NeutralToAll || pair.Item2 == NeutralToAll)
				{
					errors.Add($"Relation ({pair.Item1}, {pair.Item2}) names {NeutralToAll}, which is neutral to all.");
				}
			}
			foreach ((string, string) ally in Alliances)
			{
				if (Enmities.Any(p => Is(p, ally.Item1, ally.Item2)))
				{
					errors.Add($"({ally.Item1}, {ally.Item2}) is both an alliance and an enmity.");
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

			FactionMatrixTemplate matrix = AssetDatabase.LoadAssetAtPath<FactionMatrixTemplate>(MatrixPath);
			if (matrix == null)
			{
				errors.Add($"No faction matrix at {MatrixPath}.");
				return errors;
			}

			// Factions not in the tables would drop out of the matrix: refuse rather than orphan them.
			var specNames = new HashSet<string>(Factions.Select(f => f.Name), StringComparer.Ordinal);
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(FactionTemplate)))
			{
				FactionTemplate existing = AssetDatabase.LoadAssetAtPath<FactionTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (existing != null && !specNames.Contains(existing.name))
				{
					errors.Add($"Faction asset '{existing.name}' is not in the tables (add it, or delete the asset).");
				}
			}
			if (errors.Count > 0)
			{
				return errors;
			}

			var templates = new List<FactionTemplate>(Factions.Length);
			var created = new List<FactionTemplate>();
			foreach (FactionSpec spec in Factions)
			{
				string path = $"{TemplateFolder}/{spec.Name}.asset";
				FactionTemplate faction = AssetDatabase.LoadAssetAtPath<FactionTemplate>(path);
				if (faction == null)
				{
					faction = ScriptableObject.CreateInstance<FactionTemplate>();
					faction.Description = spec.Description;
					AssetDatabase.CreateAsset(faction, path);
					created.Add(faction);
				}
				faction.DefaultAllied ??= new FactionTemplate.FactionHashSet();
				faction.DefaultNeutral ??= new FactionTemplate.FactionHashSet();
				faction.DefaultHostile ??= new FactionTemplate.FactionHashSet();
				faction.Alignment = spec.Alignment;
				faction.StartingRaces = spec.Races.Select(r => races[r]).OrderBy(r => r.name, StringComparer.Ordinal).ToList();
				EditorUtility.SetDirty(faction);
				templates.Add(faction);
			}

			string addressableError = RegisterAddressables(created);
			if (addressableError != null)
			{
				errors.Add(addressableError);
				return errors;
			}

			int count = templates.Count;
			matrix.Factions = templates;
			matrix.Matrix = new FactionMatrix(templates);
			for (int y = 0; y < count; ++y)
			{
				for (int x = 0; x < count; ++x)
				{
					matrix.Matrix.AllianceLevels[x + y * count] = x == y
						? FactionAllianceLevel.Ally
						: RelationBetween(Factions[x], Factions[y]);
				}
			}
			matrix.RebuildFactions();
			EditorUtility.SetDirty(matrix);
			AssetDatabase.SaveAssets();
			FactionTemplate.InvalidateStartingRaces();
			Debug.Log($"[FactionRosterBuilder] {count} factions ({created.Count} new), {races.Count} races.");
			return errors;
		}

		/// <summary>New faction templates go where every template is loaded from: the Shared_Static_Permanent group and label.</summary>
		private static string RegisterAddressables(List<FactionTemplate> created)
		{
			if (created.Count == 0)
			{
				return null;
			}
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			if (settings == null)
			{
				return "Addressable Asset Settings not found.";
			}
			AddressableAssetGroup group = settings.FindGroup(Constants.SharedStaticLabel);
			if (group == null)
			{
				return $"Addressables group '{Constants.SharedStaticLabel}' not found.";
			}
			foreach (FactionTemplate faction in created)
			{
				string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(faction));
				AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
				if (entry == null)
				{
					return $"Could not add '{faction.name}' to Addressables.";
				}
				entry.SetAddress(faction.name, false);
				entry.SetLabel(Constants.SharedStaticLabel, true, true, false);
			}
			settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true, true);
			return null;
		}
	}
}
#endif
