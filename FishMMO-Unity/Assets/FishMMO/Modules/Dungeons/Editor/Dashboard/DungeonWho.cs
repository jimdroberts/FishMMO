#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Who can live in a dungeon, and how big they are: as big as the game makes them.</summary>
	[InitializeOnLoad]
	public static class DungeonWho
	{
		/// <summary>Said wherever races are chosen while none can be read, so that an empty list is not taken for the truth.</summary>
		public const string NoRaces = "No races could be read from the project. Look for errors in the Console, or press Assets > Refresh.";

		private static List<RaceTemplate> races;

		static DungeonWho() => EditorApplication.projectChanged += () => races = null;

		/// <summary>Every race, the tallest first.</summary>
		public static List<RaceTemplate> Races()
		{
			// An empty list is looked for again: it was read before the project was ready.
			if (races == null || races.Count == 0 || races.Exists(race => race == null))
			{
				races = WorldEditorAssets.FindAll<RaceTemplate>();
				races.Sort((a, b) =>
				{
					int byHeight = Of(b).Height.CompareTo(Of(a).Height);
					return byHeight != 0 ? byHeight : string.CompareOrdinal(a.name, b.name);
				});
			}
			return races;
		}

		/// <summary>The race of a naming key, or null.</summary>
		public static RaceTemplate Race(string key)
		{
			string Plain(string name) => (name ?? string.Empty).Replace(" ", string.Empty);
			return string.IsNullOrWhiteSpace(key) ? null : Races().Find(race => string.Equals(Plain(race.NamingKey), Plain(key), StringComparison.OrdinalIgnoreCase)
				|| string.Equals(Plain(race.name), Plain(key), StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>The tallest of a race.</summary>
		public static DungeonGuest Of(RaceTemplate race) => race == null ? default : DungeonSizes.Of(race.name, race.Category, race.BodyHeight, race.HeightRange.y);

		/// <summary>
		/// A creature as it is when it is spawned: those with the people's shared body are made as tall as their race, any other
		/// keeps the size of its prefab.
		/// </summary>
		public static DungeonGuest Of(GameObject prefab, RaceTemplate race = null)
		{
			if (prefab == null)
			{
				return default;
			}
			race = race != null ? race : NPCPrefabFactory.RecipeFrom(prefab)?.Race;
			bool shared = prefab.TryGetComponent(out CharacterPositionHistory history) && history.HitboxModelKey == HitboxTrackLibrary.MaleBody
				&& !(prefab.TryGetComponent(out NPC npc) && npc.Wildlife != null);
			if (shared && race != null)
			{
				DungeonGuest guest = Of(race);
				return new DungeonGuest(prefab.name, guest.Height, guest.Width);
			}
			if (prefab.TryGetComponent(out CapsuleCollider capsule))
			{
				Vector3 scale = prefab.transform.localScale;
				return new DungeonGuest(prefab.name, capsule.height * scale.y, capsule.radius * 2f * Mathf.Max(scale.x, scale.z));
			}
			return Of(race);
		}

		/// <summary>
		/// Those who live in a dungeon nobody was chosen for: whoever its kits are the home of, the kit there is most of first.
		/// Those too large for its doors are left out while there are others.
		/// </summary>
		public static List<RaceTemplate> Suiting(DungeonSettings settings)
		{
			var races = new List<RaceTemplate>();
			DungeonMix mix = settings?.Mix;
			var lines = new List<int>();
			for (int i = 0; i < (mix?.Kits?.Count ?? 0); i++)
			{
				if (mix.Kits[i] != null && mix.Kits[i].Share > 0f)
				{
					lines.Add(i);
				}
			}
			lines.Sort((a, b) => mix.Kits[a].Share != mix.Kits[b].Share ? mix.Kits[b].Share.CompareTo(mix.Kits[a].Share) : a.CompareTo(b));
			foreach (int line in lines)
			{
				string address = mix.NameOf(line);
				foreach (string key in KitRecipes.Find(address)?.Races ?? DungeonKitLibrary.Kit(address)?.Races ?? new List<string>())
				{
					RaceTemplate race = Race(key);
					if (race != null && !races.Contains(race))
					{
						races.Add(race);
					}
				}
			}
			float scale = settings != null ? DungeonScale.Of(settings) : 1f;
			List<RaceTemplate> fit = races.FindAll(race => DungeonScale.For(Of(race).Height, Of(race).Width) <= scale);
			return fit.Count > 0 ? fit : races;
		}

		/// <summary>Everybody who may live in a design's dungeon, the boss apart; those its kits are the home of when nobody was chosen.</summary>
		public static List<DungeonGuest> Living(DungeonDesign design)
		{
			var living = new List<DungeonGuest>();
			if (!AnyChosen(design))
			{
				foreach (RaceTemplate race in Suiting(design.Settings))
				{
					living.Add(Of(race));
				}
				return living;
			}
			var prefabs = new List<GameObject>(design.Enemies);
			prefabs.AddRange(design.StrongEnemies);
			prefabs.RemoveAll(prefab => prefab == null);
			foreach (RaceTemplate race in design.Races)
			{
				if (race != null)
				{
					living.Add(Of(race));
				}
			}
			// Creatures come as the design's races when it has any; only what keeps its own size is measured by itself.
			foreach (GameObject prefab in prefabs)
			{
				DungeonGuest guest = Of(prefab, design.Races.Find(race => race != null));
				if (living.Count == 0 || !living.Exists(other => Mathf.Approximately(other.Height, guest.Height)))
				{
					living.Add(guest);
				}
			}
			return living;
		}

		/// <summary>The boss of a design; not known when nobody was chosen.</summary>
		public static DungeonGuest Boss(DungeonDesign design)
		{
			RaceTemplate race = design.BossRace != null ? design.BossRace : design.Races.Find(one => one != null);
			if (!AnyChosen(design))
			{
				List<RaceTemplate> suiting = Suiting(design.Settings);
				race = suiting.Count > 0 ? suiting[0] : null;
			}
			return design.Boss != null ? Of(design.Boss, design.BossRace) : Of(race);
		}

		/// <summary>Moves those a ready-made dungeon is meant for into a design. What the project does not have goes in the notes.</summary>
		public static void Settle(DungeonDesign design, SuitePreset preset, List<string> notes)
		{
			design.Enemies = new List<GameObject>();
			design.StrongEnemies = new List<GameObject>();
			design.Boss = null;
			design.Races = new List<RaceTemplate>();
			design.BossRace = null;
			if (Races().Count == 0)
			{
				notes?.Add(NoRaces + " So nobody lives here yet.");
				return;
			}
			foreach (string key in preset.Races)
			{
				RaceTemplate race = Race(key);
				if (race == null)
				{
					notes?.Add($"There is no race \"{key}\" in the project.");
				}
				else if (!design.Races.Contains(race))
				{
					design.Races.Add(race);
				}
			}
			design.BossRace = Race(preset.Boss);
			if (design.BossRace == null && !string.IsNullOrWhiteSpace(preset.Boss))
			{
				notes?.Add($"There is no race \"{preset.Boss}\" in the project for the boss.");
			}
		}

		/// <summary>Whether somebody chose who lives in a design's dungeon.</summary>
		public static bool AnyChosen(DungeonDesign design)
			=> design.Races.Count > 0 || design.Enemies.Count > 0 || design.StrongEnemies.Count > 0 || design.Boss != null || design.BossRace != null;
	}
}
#endif
