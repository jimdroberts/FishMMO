#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Works out who can stand in a random design's rooms: its creatures, each as every one of its races, with the size the game
	/// gives them. The same choice an authored dungeon's spawners are filled from, written into the design because a server has
	/// neither the table nor the races to look through.
	/// </summary>
	public static class RandomDungeonWho
	{
		/// <summary>Writes <see cref="RandomDungeonVariant.Dwellers"/> of every variant.</summary>
		/// <param name="copy">Makes the prefabs that are copied for a race. Without it the design is good for checks only.</param>
		public static void Settle(RandomDungeonDesign design, bool copy, List<string> notes = null)
		{
			PointOfInterestNpcTable table = PointOfInterestNpcTable.LoadOrDefaults();
			foreach (RandomDungeonVariant variant in design.Variants)
			{
				if (variant == null)
				{
					continue;
				}
				List<RaceTemplate> races = Races(design, variant);
				RaceTemplate last = variant.BossRace != null ? variant.BossRace : design.BossRace;
				variant.Dwellers = new RandomDungeonDwellers
				{
					Creatures = Of(Own(variant.Creatures, design.Creatures), races, null, PointOfInterestNpcRole.MonsterPack, table, copy, notes),
					Champions = Of(Own(variant.Champions, design.Champions), races, null, PointOfInterestNpcRole.Elite, table, copy, notes),
					Bosses = Of(Own(variant.Bosses, design.Bosses), races, last, PointOfInterestNpcRole.Boss, table, copy, notes),
				};
			}
			if (copy)
			{
				EditorUtility.SetDirty(design);
			}
		}

		/// <summary>Makes a variant large enough for everybody who can stand in it, the boss in a room of its own size.</summary>
		public static void Fit(RandomDungeonDesign design, RandomDungeonVariant variant)
		{
			RandomDungeonDesign looked = Object.Instantiate(design);
			try
			{
				Settle(looked, false);
				RandomDungeonDwellers who = looked.Variants[design.Variants.IndexOf(variant)].Dwellers;
				List<DungeonGuest> living = who.Creatures.ConvertAll(Guest);
				living.AddRange(who.Champions.ConvertAll(Guest));
				DungeonSizes.FitAll(variant.Settings, living, DungeonSizes.Biggest(who.Bosses.ConvertAll(Guest)));
			}
			finally
			{
				Object.DestroyImmediate(looked);
			}
		}

		private static DungeonGuest Guest(RandomDungeonCreature one) => new DungeonGuest(one.Race != null ? one.Race.name : one.Prefab.name, one.Height, one.Width);

		private static List<RandomDungeonCreature> Own(List<RandomDungeonCreature> variant, List<RandomDungeonCreature> design)
		{
			List<RandomDungeonCreature> own = variant != null && variant.Count > 0 ? variant : design;
			return own.FindAll(one => one != null && one.Prefab != null && one.Weight > 0f);
		}

		/// <summary>The races of a variant: its own, else the design's, else the first one its kits were made for that the project has.</summary>
		private static List<RaceTemplate> Races(RandomDungeonDesign design, RandomDungeonVariant variant)
		{
			List<RaceTemplate> races = (variant.Races.Exists(race => race != null) ? variant.Races : design.Races).FindAll(race => race != null);
			for (int i = 0; races.Count == 0 && i < (variant.Kits?.Count ?? 0); i++)
			{
				foreach (string key in variant.Kits[i] != null ? variant.Kits[i].Races : new List<string>())
				{
					RaceTemplate race = DungeonWho.Race(key);
					if (race != null)
					{
						races.Add(race);
						break;
					}
				}
			}
			return races;
		}

		private static List<RandomDungeonCreature> Of(List<RandomDungeonCreature> chosen, List<RaceTemplate> races, RaceTemplate last, PointOfInterestNpcRole role, PointOfInterestNpcTable table, bool copy, List<string> notes)
		{
			var found = new List<RandomDungeonCreature>();
			// Asked as an authored design of the same choices would be, one creature at a time: each has its own weight and may have its own race.
			var asked = ScriptableObject.CreateInstance<DungeonDesign>();
			try
			{
				void Ask(RandomDungeonCreature creature)
				{
					if (creature != null && !creature.Prefab.TryGetComponent(out Nucleus.Integrations.Unity.Systems.NetworkSystemObject _))
					{
						notes?.Add($"{creature.Prefab.name} is not a creature the server can spawn, so it is left out.");
						return;
					}
					asked.Races = creature != null && creature.Race != null ? new List<RaceTemplate> { creature.Race } : races;
					asked.BossRace = creature != null && creature.Race != null ? creature.Race : last;
					asked.Enemies = asked.StrongEnemies = creature != null ? new List<GameObject> { creature.Prefab } : new List<GameObject>();
					asked.Boss = creature?.Prefab;
					foreach (DungeonDweller one in DungeonDwellers.Of(asked, role, table, notes))
					{
						found.Add(new RandomDungeonCreature
						{
							Prefab = copy && one.Copied ? PointOfInterestNpcTable.CloneForRace(one.Prefab, one.Race, notes) : one.Prefab,
							Weight = one.Weight * (creature != null ? creature.Weight : 1f),
							// A beast keeps its body whatever side a person puts it on.
							Race = one.Race != null ? one.Race : creature?.Race,
							Height = one.Body.Height,
							Width = one.Body.Known ? one.Body.Width : 0f,
						});
					}
				}
				if (chosen.Count == 0 && (races.Count > 0 || role == PointOfInterestNpcRole.Boss && last != null))
				{
					Ask(null);
				}
				chosen.ForEach(Ask);
			}
			finally
			{
				Object.DestroyImmediate(asked);
			}
			return found;
		}
	}
}
#endif
