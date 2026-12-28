#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The random dungeon designs in the project: making one from a land or by hand, and adding to what it can turn into.</summary>
	public static class DungeonRandomLibrary
	{
		public const string NewName = "New random dungeon";

		public static List<RandomDungeonDesign> All()
		{
			List<RandomDungeonDesign> designs = RandomDungeonBuilder.Designs();
			designs.RemoveAll(d => d == null);
			designs.Sort((a, b) => EditorUtility.NaturalCompare(Title(a), Title(b)));
			return designs;
		}

		public static string Title(RandomDungeonDesign design)
			=> !string.IsNullOrWhiteSpace(design.DisplayName) ? design.DisplayName : !string.IsNullOrWhiteSpace(design.SceneName) ? design.SceneName : design.name;

		/// <summary>A new design: any of a biome's ready-made dungeons, or with null an empty one to fill by hand.</summary>
		public static RandomDungeonDesign Create(string biome, List<string> notes, string folder = RandomDungeonBuilder.DesignsFolder)
		{
			WorldEditorAssets.EnsureFolder(folder);
			var design = ScriptableObject.CreateInstance<RandomDungeonDesign>();
			string wanted = biome != null ? $"{DungeonKitBook.Spaced(biome)} Depths" : NewName;
			string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{DungeonDesignLibrary.FileName(wanted)}.asset");
			design.name = design.SceneName = design.DisplayName = System.IO.Path.GetFileNameWithoutExtension(path);
			design.Seed = (ulong)DungeonDesignLibrary.RandomSeed();
			design.Variants = new List<RandomDungeonVariant>();
			if (biome != null)
			{
				design.SuiteBiome = biome;
				design.Description = BiomeSuites.Find(biome)?.About;
			}
			AssetDatabase.CreateAsset(design, path);
			if (biome != null)
			{
				string problem = RandomDungeonSuites.Fill(design, notes);
				if (problem != null)
				{
					notes?.Add(problem);
				}
			}
			AssetDatabase.SaveAssetIfDirty(design);
			return design;
		}

		/// <summary>Adds a ready-made dungeon to what a design can turn into. Returns why it could not, or null.</summary>
		public static string Add(RandomDungeonDesign design, SuitePreset preset, List<string> notes)
		{
			var made = new RandomDungeonVariant { Name = Free(design, preset.Name), Settings = DungeonRoomSets.Give(preset.MakeSettings()) };
			string missing = RandomDungeonSuites.Kits(made);
			if (missing != null)
			{
				return $"{preset.Name} cannot be added: {DungeonKitBook.Plain(missing)}";
			}
			RandomDungeonSuites.Populate(made, preset.Races, preset.Boss, notes);
			design.Variants.Add(made);
			return null;
		}

		/// <summary>Adds the shape, the kits, the races and the creatures of one of the authored dungeons.</summary>
		public static string Add(RandomDungeonDesign design, DungeonDesign from)
		{
			RandomDungeonVariant made = Like(from);
			made.Name = Free(design, made.Name);
			string missing = RandomDungeonSuites.Kits(made);
			if (missing != null)
			{
				return $"{DungeonDesignLibrary.Title(from)} cannot be added: {DungeonKitBook.Plain(missing)}";
			}
			design.Variants.Add(made);
			return null;
		}

		/// <summary>An authored dungeon as one a random design can turn into, before its kits are found.</summary>
		internal static RandomDungeonVariant Like(DungeonDesign from) => new RandomDungeonVariant
		{
			Name = DungeonDesignLibrary.Title(from),
			Settings = from.Settings.Clone(),
			Creatures = Creatures(from.Enemies),
			Champions = Creatures(from.StrongEnemies),
			Bosses = Creatures(new List<GameObject> { from.Boss }),
			Races = from.Races.FindAll(race => race != null),
			BossRace = from.BossRace,
		};

		private static List<RandomDungeonCreature> Creatures(List<GameObject> prefabs)
		{
			var made = new List<RandomDungeonCreature>();
			foreach (GameObject prefab in prefabs)
			{
				if (prefab != null)
				{
					made.Add(new RandomDungeonCreature { Prefab = prefab });
				}
			}
			return made;
		}

		// ── The dungeon of one entrance ───────────────────────────────

		/// <summary>Makes a design the dungeon behind an entrance. Returns why it could not, or null; the design is as it was then.</summary>
		public static string ForEntrance(RandomDungeonDesign design, DungeonPlace place, List<string> notes)
			=> RandomDungeonSuites.ForEntrance(design, place.Biome != null ? place.Biome.name : null, place.HostScene, place.SiteId, notes);

		/// <summary>Lets go of the entrance: the design is any of its land's dungeons again.</summary>
		public static string LetGo(RandomDungeonDesign design, List<string> notes)
		{
			string scene = design.HostScene, site = design.HostSite;
			design.HostScene = design.HostSite = string.Empty;
			string problem = RandomDungeonSuites.Fill(design, notes);
			if (problem != null)
			{
				design.HostScene = scene;
				design.HostSite = site;
			}
			return problem;
		}

		// ── Whether they fit ──────────────────────────────────────────

		/// <summary>Dungeons of a variant looked at for a room, when its size alone does not say that there is one.</summary>
		private const int Looks = 6;

		/// <summary>
		/// Who of those who live in each variant does not fit there, a sentence each; an empty list for a variant that is large
		/// enough for all. A boss only needs its own room. A quick look for while somebody is choosing: a build looks at many more dungeons.
		/// </summary>
		public static List<string>[] Cramped(RandomDungeonDesign design)
		{
			RandomDungeonDesign looked = Settled(design);
			try
			{
				var cramped = new List<string>[looked.Variants.Count];
				for (int i = 0; i < cramped.Length; i++)
				{
					cramped[i] = looked.Variants[i]?.Settings != null ? Cramped(looked.Variants[i], looked.Own) : new List<string>();
				}
				return cramped;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(looked);
			}
		}

		/// <summary>The same for one variant whose <see cref="RandomDungeonVariant.Dwellers"/> are known.</summary>
		public static List<string> Cramped(RandomDungeonVariant variant, ulong seed)
		{
			var left = new List<(DungeonGuest who, RoomRole where)>();
			// Those too large for the doors who found a room that holds one all the same.
			var held = new HashSet<(DungeonGuest who, RoomRole where)>();
			void Ask(List<RandomDungeonCreature> all, RoomRole where)
			{
				foreach (RandomDungeonCreature one in all)
				{
					var guest = new DungeonGuest(one.Race != null ? one.Race.name : one.Prefab != null ? one.Prefab.name : "Somebody", one.Height, one.Width);
					bool isFor = where == RoomRole.Boss ? DungeonSizes.IsForBoss(variant.Settings, guest) : DungeonSizes.IsFor(variant.Settings, guest);
					if (!isFor && !left.Exists(other => other.where == where && other.who.Name == guest.Name && other.who.Height >= guest.Height))
					{
						left.Add((guest, where));
					}
				}
			}
			Ask(variant.Dwellers.Creatures, RoomRole.Normal);
			Ask(variant.Dwellers.Champions, RoomRole.MiniBoss);
			Ask(variant.Dwellers.Bosses, RoomRole.Boss);
			var asked = new List<RoomRole>();
			for (int i = 0; i < Looks && left.Count > held.Count; i++)
			{
				DungeonPlan plan;
				try
				{
					DungeonSettings settings = variant.Settings.Clamped();
					// Nobody made any land for it to look out over.
					settings.Vistas = 0;
					plan = DungeonGenerator.Generate(settings, i == 0 ? seed : DungeonRandom.Mix(seed, (ulong)i));
				}
				catch (InvalidOperationException)
				{
					continue;
				}
				float scale = DungeonScale.Of(plan.Settings);
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (!space.IsRoom)
					{
						continue;
					}
					if (!asked.Contains(space.Role))
					{
						asked.Add(space.Role);
					}
					foreach ((DungeonGuest who, RoomRole where) one in left)
					{
						// A pack may stand in a champion's room too.
						if ((one.where == space.Role || one.where == RoomRole.Normal && space.Role == RoomRole.MiniBoss)
							&& !held.Contains(one) && DungeonBodies.Fits(plan, space, one.who.Height, one.who.Width, scale, out _))
						{
							held.Add(one);
						}
					}
				}
			}
			// A boss stays in its room anyway. Anybody else is meant to come after a player.
			left.RemoveAll(one => one.where == RoomRole.Boss && held.Contains(one));
			var words = new List<string>();
			foreach ((DungeonGuest who, RoomRole where) in left)
			{
				if (held.Contains((who, where)))
				{
					words.Add($"{who.Words}: does not fit through the doors, and only its highest rooms can hold one.");
				}
				// Nobody needs a room this dungeon never has.
				else if (asked.Contains(where))
				{
					words.Add($"{who.Words}: does not fit {(where == RoomRole.Boss ? "the boss's room" : where == RoomRole.MiniBoss ? "the room of a strong enemy" : "any room")}.");
				}
			}
			return words;
		}

		/// <summary>
		/// Makes a variant large enough for everybody who lives in it, and looks at it as a build does. Returns what is wrong with
		/// it now, or null: a dungeon for giants may be too large for its place.
		/// </summary>
		public static string Fit(RandomDungeonDesign design, RandomDungeonVariant variant)
		{
			RandomDungeonWho.Fit(design, variant);
			RandomDungeonDesign looked = Settled(design);
			try
			{
				int at = design.Variants.IndexOf(variant);
				looked.Variants = new List<RandomDungeonVariant> { looked.Variants[at] };
				looked.Variants[0].Weight = 1f;
				return RandomDungeonCheck.Refusal(looked);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(looked);
			}
		}

		/// <summary>A copy that knows who lives in it, so that looking changes nothing. The caller destroys it.</summary>
		private static RandomDungeonDesign Settled(RandomDungeonDesign design)
		{
			RandomDungeonDesign looked = UnityEngine.Object.Instantiate(design);
			looked.hideFlags = HideFlags.DontSave;
			RandomDungeonWho.Settle(looked, false);
			return looked;
		}

		// ── Whether it has to be built again ──────────────────────────

		/// <summary>Whether who lives there or its size is not what it was when its scene was built. False when nobody knows.</summary>
		public static bool IsStale(RandomDungeonDesign design)
		{
			AssetImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(design));
			return importer != null && !string.IsNullOrEmpty(importer.userData) && importer.userData != Mark(design);
		}

		/// <summary>Notes that its scene is built for those who live there now.</summary>
		public static void Remember(RandomDungeonDesign design)
		{
			string path = AssetDatabase.GetAssetPath(design);
			AssetImporter importer = AssetImporter.GetAtPath(path);
			if (importer != null)
			{
				importer.userData = Mark(design);
				EditorUtility.SetDirty(importer);
				AssetDatabase.WriteImportSettingsIfDirty(path);
			}
		}

		/// <summary>A mark of what a build works out: who lives in every variant, and the size it is made for. Another shape or seed leaves it as it is.</summary>
		public static string Mark(RandomDungeonDesign design)
		{
			var all = new StringBuilder();
			void Who(List<RaceTemplate> races, RaceTemplate boss, params List<RandomDungeonCreature>[] creatures)
			{
				races.ForEach(race => One(all, race));
				all.Append('>');
				One(all, boss);
				foreach (List<RandomDungeonCreature> list in creatures)
				{
					all.Append('[');
					foreach (RandomDungeonCreature creature in list)
					{
						One(all, creature?.Prefab);
						One(all, creature?.Race);
						all.Append(creature != null ? Thousandths(creature.Weight) : 0);
					}
					all.Append(']');
				}
			}
			all.Append(design.SceneName).Append('|').Append(design.SuiteBiome).Append('|').Append(design.HostScene).Append('|').Append(design.HostSite);
			Who(design.Races, design.BossRace, design.Creatures, design.Champions, design.Bosses);
			foreach (RandomDungeonVariant variant in design.Variants)
			{
				if (variant?.Settings != null)
				{
					all.Append('\n').Append(variant.Name).Append('|').Append(Thousandths(variant.Settings.Fits)).Append('|').Append(Thousandths(variant.Settings.FitsWide)).Append('|').Append(Thousandths(variant.Settings.BossFits));
					Who(variant.Races, variant.BossRace, variant.Creatures, variant.Champions, variant.Bosses);
				}
			}
			return "random-dungeon-" + Hash128.Compute(all.ToString());
		}

		private static int Thousandths(float value) => Mathf.RoundToInt(value * 1000f);

		private static void One(StringBuilder all, UnityEngine.Object o)
		{
			all.Append('|');
			if (o != null)
			{
				all.Append(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long _) ? guid : o.name);
			}
		}

		private static string Free(RandomDungeonDesign design, string name)
		{
			string free = name;
			for (int i = 2; design.Variants.Exists(v => v != null && v.Name == free); i++)
			{
				free = $"{name} {i}";
			}
			return free;
		}

		public static string RuleWords(RandomDungeonSeedRule rule)
			=> rule == RandomDungeonSeedRule.Daily ? "Every day" : rule == RandomDungeonSeedRule.Fixed ? "Never" : "Every time it is entered";

		public static string RuleAbout(RandomDungeonSeedRule rule)
			=> rule == RandomDungeonSeedRule.Daily ? "Everybody gets the same dungeon on one day, and another the next (at midnight UTC)."
			: rule == RandomDungeonSeedRule.Fixed ? "Always the same dungeon, for everybody. Press \"Another one\" to pick a different one."
			: "Each group finds a dungeon nobody has seen.";
	}
}
#endif
