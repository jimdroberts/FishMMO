using System;
using System.Collections.Generic;
using FishMMO.Shared;

namespace FishMMO.Bot
{
	/// <summary>A starting location a race may begin at.</summary>
	public struct BotSpawnOption
	{
		/// <summary>The world scene.</summary>
		public string SceneName;

		/// <summary>The spawner in it.</summary>
		public string SpawnerName;
	}

	/// <summary>A playable race and where it may start.</summary>
	public sealed class BotRaceOption
	{
		/// <summary>The race template's ID.</summary>
		public int RaceTemplateID;

		/// <summary>The race's name.</summary>
		public string Name;

		/// <summary>Where it may start.</summary>
		public List<BotSpawnOption> Spawns = new List<BotSpawnOption>();
	}

	/// <summary>The character a bot creates.</summary>
	public struct BotCharacterChoice
	{
		/// <summary>The race template's ID.</summary>
		public int RaceTemplateID;

		/// <summary>The race's name, for the log.</summary>
		public string RaceName;

		/// <summary>Male or Female, by the seed.</summary>
		public CharacterGender Gender;

		/// <summary>The model index (always the gender's first).</summary>
		public int ModelIndex;

		/// <summary>Its body and face, by the seed.</summary>
		public CharacterFeatures Features;

		/// <summary>The starting location.</summary>
		public BotSpawnOption Spawn;
	}

	/// <summary>
	/// Chooses the race and starting location a bot's character is created with, the way the character-create screen
	/// offers them: a playable race, then a location that race may start at. Named choices win; otherwise the seed
	/// chooses, over options sorted first, so the same seed makes the same character whatever order the templates
	/// loaded in.
	/// </summary>
	public static class BotCharacterPlan
	{
		/// <summary>Chooses. False with <paramref name="error"/> when nothing fits.</summary>
		/// <param name="races">The playable races and their starts (not modified).</param>
		/// <param name="preferredRace">A race name to use, or null.</param>
		/// <param name="preferredSpawner">A spawner name to use, or null.</param>
		/// <param name="seed">The bot's seed.</param>
		/// <param name="choice">The choice when true.</param>
		/// <param name="error">Why not, when false.</param>
		public static bool TryChoose(IReadOnlyList<BotRaceOption> races, string preferredRace, string preferredSpawner, int seed,
			out BotCharacterChoice choice, out string error)
		{
			choice = default;
			error = null;
			var usable = new List<BotRaceOption>();
			if (races != null)
			{
				for (int i = 0; i < races.Count; ++i)
				{
					if (races[i] != null && races[i].Spawns != null && races[i].Spawns.Count > 0)
					{
						usable.Add(races[i]);
					}
				}
			}
			if (usable.Count == 0)
			{
				error = "No playable race has a starting location (templates or world scene details not loaded?).";
				return false;
			}
			usable.Sort((a, b) => a.RaceTemplateID.CompareTo(b.RaceTemplateID));

			BotRaceOption race = null;
			if (!string.IsNullOrEmpty(preferredRace))
			{
				race = usable.Find(r => string.Equals(r.Name, preferredRace, StringComparison.OrdinalIgnoreCase));
				if (race == null)
				{
					error = $"Race '{preferredRace}' is not playable here or has no starting location.";
					return false;
				}
			}

			var random = new BotRandom(seed);
			race ??= usable[random.Next(usable.Count)];

			var spawns = new List<BotSpawnOption>(race.Spawns);
			spawns.Sort((a, b) =>
			{
				int bySpawner = string.CompareOrdinal(a.SpawnerName, b.SpawnerName);
				return bySpawner != 0 ? bySpawner : string.CompareOrdinal(a.SceneName, b.SceneName);
			});

			BotSpawnOption spawn = default;
			bool found = false;
			if (!string.IsNullOrEmpty(preferredSpawner))
			{
				for (int i = 0; i < spawns.Count; ++i)
				{
					if (string.Equals(spawns[i].SpawnerName, preferredSpawner, StringComparison.OrdinalIgnoreCase))
					{
						spawn = spawns[i];
						found = true;
						break;
					}
				}
				if (!found)
				{
					error = $"Race '{race.Name}' may not start at '{preferredSpawner}'.";
					return false;
				}
			}
			else
			{
				spawn = spawns[random.Next(spawns.Count)];
			}

			choice = new BotCharacterChoice
			{
				RaceTemplateID = race.RaceTemplateID,
				RaceName = race.Name,
				// Drawn last, so adding it changed no seed's race or start.
				Gender = random.Next(2) == 0 ? CharacterGender.Male : CharacterGender.Female,
				ModelIndex = 0,
				Features = CharacterFeatures.Random(() => random.NextFloat()),
				Spawn = spawn,
			};
			return true;
		}
	}
}
