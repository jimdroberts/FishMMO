#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Keeps one of the dungeons a random design turned into: a design of its own with the same seed, rooms, kits and
	/// inhabitants, whose scene is built, changed by hand and entered as any other's.
	/// </summary>
	public static class DungeonFromRandom
	{
		/// <summary>Where the designs of a project's own, unshared kinds of dungeon are kept.</summary>
		private const string OwnRoot = "Assets/LOCAL/", OwnFolder = "Assets/LOCAL/Dungeons/Designs";

		/// <summary>What one is called when nobody names it: the random dungeon's name and the end of its seed.</summary>
		public static string NameFor(RandomDungeonDesign from, ulong seed) => $"{DungeonRandomLibrary.Title(from)} {seed % 10000UL}";

		/// <summary>
		/// Makes the design of one dungeon and saves it; its scene is not built yet. Returns why it could not, or null; nothing
		/// is saved then.
		/// </summary>
		/// <param name="dungeon">The dungeon, as the game makes it.</param>
		/// <param name="folder">Where to save it; null for the project's designs, or its own ones when it holds something that is not shared.</param>
		public static string Make(RandomDungeonDesign from, RandomDungeon dungeon, string name, DungeonPageServices services, List<string> notes, out DungeonDesign made, string folder = null)
		{
			made = null;
			RandomDungeonVariant variant = from.Variants[dungeon.Variant];
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.Settings = variant.Settings.Clamped();
			design.Settings.Vistas = 0;
			design.Exterior = DungeonExterior.None;
			design.Seed = unchecked((long)dungeon.Seed);
			design.KeptSeeds.Add(design.Seed);
			design.Description = from.Description;
			string problem = Kits(design, variant) ?? Differs(design, dungeon);
			if (problem != null)
			{
				UnityEngine.Object.DestroyImmediate(design);
				return problem;
			}
			Who(design, from, variant, notes);

			folder ??= IsOwn(from, variant, dungeon.Plan) ? OwnFolder : DungeonDesignLibrary.Folder;
			made = DungeonDesignLibrary.Save(design, string.IsNullOrWhiteSpace(name) ? NameFor(from, dungeon.Seed) : name.Trim(), folder);
			// Not at an entrance: one that leads nowhere may be meant for something else. It can be given one on the page.
			DungeonPlace place = DungeonMaker.FindPlace(BiomeOf(from, design), services, Array.Empty<DungeonPlace>(), out string _);
			if (place != null)
			{
				DungeonPlaces.Assign(made, place);
			}
			EditorUtility.SetDirty(made);
			AssetDatabase.SaveAssetIfDirty(made);
			return null;
		}

		/// <summary>Names the variant's kits in the design's mix, in the order the rooms count them.</summary>
		private static string Kits(DungeonDesign design, RandomDungeonVariant variant)
		{
			var addresses = variant.Kits.ConvertAll(kit => KitRecipe.AddressOf(kit.name));
			DungeonMix mix = design.Settings.Mix;
			if (mix == null || !mix.Any)
			{
				design.Settings.Mix = new DungeonMix { Kits = new List<DungeonMixKit> { new DungeonMixKit { Kit = addresses[0], Forms = new List<SpaceForm>(variant.Kits[0].Forms) } } };
				return null;
			}
			List<string> names = mix.Names();
			for (int i = 0; i < names.Count; i++)
			{
				if (i >= variant.Kits.Count || DungeonKitLibrary.Kit(names[i]) != variant.Kits[i])
				{
					return $"It is built from other kits than its settings name ({names[i]}). Read its land's suite again, or add it to the random dungeon anew.";
				}
			}
			return null;
		}

		/// <summary>Why the design does not turn out as the very same dungeon, or null when it does.</summary>
		private static string Differs(DungeonDesign design, RandomDungeon dungeon)
		{
			DungeonPlan plan = DungeonPlaces.Plan(design);
			// Naming the one kit of a dungeon without a mix is all that may be different.
			DungeonSettings asked = plan.Settings;
			plan.Settings = dungeon.Plan.Settings;
			bool same = DungeonPlanCodec.Hash(DungeonPlanCodec.Write(plan)) == DungeonPlanCodec.Hash(DungeonPlanCodec.Write(dungeon.Plan));
			plan.Settings = asked;
			return same ? null : "Its seed gives other rooms by itself than in the random dungeon, so it cannot be kept.";
		}

		/// <summary>Who lives there: the variant's own, or else the random design's.</summary>
		private static void Who(DungeonDesign design, RandomDungeonDesign from, RandomDungeonVariant variant, List<string> notes)
		{
			List<RandomDungeonCreature> Of(List<RandomDungeonCreature> own, List<RandomDungeonCreature> all) => own != null && own.Count > 0 ? own : all;
			var asRaces = new List<RaceTemplate>();
			void Take(List<RandomDungeonCreature> all, List<GameObject> into)
			{
				foreach (RandomDungeonCreature one in all)
				{
					if (one.Prefab != null && !into.Contains(one.Prefab))
					{
						into.Add(one.Prefab);
					}
					if (one.Race != null && !asRaces.Contains(one.Race))
					{
						asRaces.Add(one.Race);
					}
				}
			}
			Take(Of(variant.Creatures, from.Creatures), design.Enemies);
			Take(Of(variant.Champions, from.Champions), design.StrongEnemies);
			design.Races = (variant.Races.Count > 0 ? variant.Races : from.Races).FindAll(race => race != null);
			foreach (RaceTemplate race in asRaces)
			{
				if (!design.Races.Contains(race))
				{
					design.Races.Add(race);
				}
			}
			var bosses = new List<GameObject>();
			asRaces.Clear();
			Take(Of(variant.Bosses, from.Bosses), bosses);
			design.Boss = bosses.Count > 0 ? bosses[0] : null;
			design.BossRace = variant.BossRace != null ? variant.BossRace : from.BossRace != null ? from.BossRace : asRaces.Count > 0 ? asRaces[0] : null;
			if (bosses.Count > 1)
			{
				notes?.Add($"The random dungeon has {bosses.Count} bosses to pick from; this one has {bosses[0].name}. Choose another under \"Who is inside\".");
			}
		}

		/// <summary>Whether a dungeon has something in it that the project does not share.</summary>
		private static bool IsOwn(RandomDungeonDesign from, RandomDungeonVariant variant, DungeonPlan plan)
		{
			bool Own(UnityEngine.Object asset) => AssetDatabase.GetAssetPath(asset).StartsWith(OwnRoot, StringComparison.Ordinal);
			return Own(from) || variant.Kits.Exists(Own) || plan.Spaces.Exists(space => AreaDesign.OfPreset(space.Preset) is AreaDesign area && AreaDesigns.IsAdded(area.Number));
		}

		/// <summary>The land a dungeon suits: its suite's, or that of any suite which uses its first kit.</summary>
		private static string BiomeOf(RandomDungeonDesign from, DungeonDesign design)
		{
			if (!string.IsNullOrEmpty(from.SuiteBiome))
			{
				return from.SuiteBiome;
			}
			string first = design.Settings.Mix.NameOf(0);
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SuitePreset preset in suite.Presets)
				{
					DungeonMix mix = preset.MakeSettings().Mix;
					if (mix != null && mix.Any && mix.Names().Contains(first))
					{
						return suite.Biome;
					}
				}
			}
			return null;
		}
	}
}
#endif
