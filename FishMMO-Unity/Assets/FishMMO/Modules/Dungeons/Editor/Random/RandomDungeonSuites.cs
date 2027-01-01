#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Gives a random design the presets of a biome's suite: "any of them" is said by naming the biome, and this writes them
	/// into the design as its variants. The game never loads a suite.
	/// </summary>
	public static class RandomDungeonSuites
	{
		/// <summary>The suite of a biome, by the biome's asset name, or null.</summary>
		public static DungeonSuite Of(string biome) => WorldEditorAssets.FindAll<DungeonSuite>().Find(suite => suite.Biome == biome);

		/// <summary>The kit at an address, or null.</summary>
		public static DungeonKit Kit(string address) => DungeonKitLibrary.Kit(address);

		/// <summary>
		/// Writes the presets of the design's biome over its variants. How often each is picked, who lives in it and the size it has
		/// for them are kept for a preset the design had already.
		/// </summary>
		/// <returns>Why it could not, or null.</returns>
		public static string Fill(RandomDungeonDesign design, List<string> notes = null)
		{
			if (!string.IsNullOrEmpty(design.HostScene))
			{
				return ForEntrance(design, design.SuiteBiome, design.HostScene, design.HostSite, notes);
			}
			DungeonSuite suite = Of(design.SuiteBiome);
			if (suite == null)
			{
				return $"The biome '{design.SuiteBiome}' has no dungeon suite.";
			}
			var variants = new List<RandomDungeonVariant>();
			foreach (SuitePreset preset in suite.Presets)
			{
				if (preset == null)
				{
					continue;
				}
				RandomDungeonVariant before = design.Variants.Find(v => v != null && v.Name == preset.Name);
				var made = new RandomDungeonVariant { Name = preset.Name, Weight = before != null ? before.Weight : preset.Weight, Settings = DungeonRoomSets.Give(preset.MakeSettings()) };
				string missing = Kits(made);
				if (missing != null)
				{
					notes?.Add($"{preset.Name} is left out: {missing}");
					continue;
				}
				if (before != null)
				{
					Keep(before, made);
				}
				else
				{
					Populate(made, preset.Races, preset.Boss, notes);
				}
				variants.Add(made);
			}
			if (variants.Count == 0)
			{
				return $"No preset of the suite of '{design.SuiteBiome}' can be built. Build its kits first.";
			}
			design.Variants = variants;
			EditorUtility.SetDirty(design);
			return null;
		}

		/// <summary>Carries over who lives in a dungeon, and the size it was made for them: the preset's own is for the preset's people.</summary>
		internal static void Keep(RandomDungeonVariant before, RandomDungeonVariant made)
		{
			made.Settings.Fits = before.Settings.Fits;
			made.Settings.FitsWide = before.Settings.FitsWide;
			made.Settings.BossFits = before.Settings.BossFits;
			made.Creatures = before.Creatures;
			made.Champions = before.Champions;
			made.Bosses = before.Bosses;
			made.Races = before.Races;
			made.BossRace = before.BossRace;
		}

		/// <summary>
		/// Makes a design the dungeon behind one entrance: the ready-made one of the entrance's biome that belongs to the place,
		/// always starting in the kit the entrance wears, whatever seed a run is played on.
		/// </summary>
		/// <param name="biome">The biome's asset name at the entrance.</param>
		/// <param name="hostScene">The world scene the entrance is in.</param>
		/// <param name="hostSite">The entrance's site there.</param>
		/// <returns>Why it could not, or null.</returns>
		public static string ForEntrance(RandomDungeonDesign design, string biome, string hostScene, string hostSite, List<string> notes = null)
		{
			DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(biome, hostScene, hostSite);
			if (choice == null)
			{
				return "There is no dungeon suite in the project. Write them on the Dungeons page first.";
			}
			string drawn = choice.Preset.Name;
			if (DungeonEntrancePick.Another(choice, Taken(choice.Biome, hostScene, hostSite), hostScene, hostSite))
			{
				notes?.Add($"\"{drawn}\" is behind another entrance already: this one has \"{choice.Preset.Name}\".");
			}
			RandomDungeonVariant made = For(choice);
			string missing = Kits(made);
			if (missing != null)
			{
				return $"{made.Name} cannot be built: {missing}";
			}
			if (!string.IsNullOrEmpty(choice.Note))
			{
				notes?.Add(choice.Note);
			}
			RandomDungeonVariant before = design.HostScene == hostScene && design.HostSite == hostSite ? design.Variants.Find(v => v != null && v.Name == made.Name) : null;
			if (before != null)
			{
				Keep(before, made);
			}
			else
			{
				Populate(made, choice.Preset.Races, choice.Preset.Boss, notes);
			}
			// A description somebody wrote stays; the last ready-made dungeon's own words go with it.
			string last = design.Variants.Count == 1 && design.Variants[0] != null ? design.Variants[0].Name : null;
			if (string.IsNullOrWhiteSpace(design.Description) || last != made.Name && design.Description == Of(design.SuiteBiome)?.Presets.Find(p => p != null && p.Name == last)?.About)
			{
				design.Description = choice.Preset.About;
			}
			design.HostScene = hostScene;
			design.HostSite = hostSite;
			design.SuiteBiome = choice.Biome;
			design.Seed = choice.Seed;
			design.Variants = new List<RandomDungeonVariant> { made };
			EditorUtility.SetDirty(design);
			return null;
		}

		/// <summary>The ready-made dungeons of a biome that stand behind other entrances than this one, by name.</summary>
		private static HashSet<string> Taken(string biome, string hostScene, string hostSite)
		{
			var taken = new HashSet<string>();
			foreach (RandomDungeonDesign other in RandomDungeonBuilder.Designs())
			{
				if (string.IsNullOrEmpty(other.HostScene) || other.SuiteBiome != biome || other.HostScene == hostScene && other.HostSite == hostSite)
				{
					continue;
				}
				foreach (RandomDungeonVariant variant in other.Variants)
				{
					if (variant != null)
					{
						taken.Add(variant.Name);
					}
				}
			}
			return taken;
		}

		/// <summary>The variant an entrance's choice turns into, before its kits are found.</summary>
		internal static RandomDungeonVariant For(DungeonEntrancePick.Choice choice)
		{
			var made = new RandomDungeonVariant { Name = choice.Preset.Name, Weight = 1f, Settings = DungeonRoomSets.Give(choice.Preset.MakeSettings()) };
			StartIn(made.Settings.Mix, choice.StartKit);
			return made;
		}

		/// <summary>Has every dungeon of a mix start in one of its kits. One seed starts there by itself; the others have to be told to.</summary>
		internal static void StartIn(DungeonMix mix, string start)
		{
			foreach (DungeonMixKit kit in mix.Kits)
			{
				if (kit.Kit == start)
				{
					kit.Where = MixPlace.Start;
				}
				else if (kit.Where == MixPlace.Start)
				{
					kit.Where = MixPlace.Anywhere;
				}
			}
		}

		/// <summary>Finds the kits a variant's mix names, in the order the plan counts them. Returns what is missing, or null.</summary>
		public static string Kits(RandomDungeonVariant variant)
		{
			var kits = new List<DungeonKit>();
			foreach (string address in variant.Settings.Mix != null ? variant.Settings.Mix.Names() : new List<string>())
			{
				DungeonKit kit = Kit(address);
				if (kit == null)
				{
					return $"there is no kit '{address}'.";
				}
				kits.Add(kit);
			}
			if (kits.Count == 0)
			{
				return "its mix names no kit.";
			}
			variant.Kits = kits;
			return null;
		}

		/// <summary>Gives a variant the races a ready-made dungeon is meant for, by their naming keys. Who of them stands there is the game's usual choice.</summary>
		public static void Populate(RandomDungeonVariant variant, IEnumerable<string> races, string boss, List<string> notes = null)
		{
			variant.Creatures = new List<RandomDungeonCreature>();
			variant.Champions = new List<RandomDungeonCreature>();
			variant.Bosses = new List<RandomDungeonCreature>();
			variant.Races = new List<RaceTemplate>();
			foreach (string key in races)
			{
				RaceTemplate race = DungeonWho.Race(key);
				if (race == null)
				{
					notes?.Add($"There is no race \"{key}\" in the project for '{variant.Name}'.");
				}
				else if (!variant.Races.Contains(race))
				{
					variant.Races.Add(race);
				}
			}
			variant.BossRace = DungeonWho.Race(boss);
			if (variant.BossRace == null && !string.IsNullOrWhiteSpace(boss))
			{
				notes?.Add($"There is no race \"{boss}\" in the project for the boss of '{variant.Name}'.");
			}
		}
	}
}
#endif
