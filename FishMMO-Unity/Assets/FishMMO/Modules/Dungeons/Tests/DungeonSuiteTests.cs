using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>Every biome has its own dungeons, their kits are sound, and every one of them can be walked.</summary>
	public class DungeonSuiteTests
	{
		private const string Biomes = "Assets/FishMMO/Modules/WorldSimulation/Templates/Biomes", Art = "Assets/Prefabs/Shared/Biomes/Generated/";
		private const int Seeds = 50;
		/// <summary>One with great areas takes as long to lay out as a few dozen others.</summary>
		private const int GreatSeeds = 3;
		/// <summary>Of how many of a preset's dungeons it is looked at who fits in them and how they are furnished.</summary>
		private const int Looked = 3;

		public static IEnumerable<string> BiomeNames()
		{
			// Those that are biomes: the folder also holds their climates.
			return Directory.GetFiles(Biomes, "*.asset").Where(path => File.ReadAllText(path).Contains("\n  structurePalette:"))
				.Select(Path.GetFileNameWithoutExtension).OrderBy(name => name, StringComparer.Ordinal);
		}

		private static string FileOf(string look) => look.StartsWith("Assets/", StringComparison.Ordinal) ? look : Art + "Materials/" + look + ".mat";

		private static string GuidOf(string path) => Regex.Match(File.ReadAllText(path + ".meta"), "guid: ([0-9a-f]+)").Groups[1].Value;

		private static KitRecipe Kit(string address) => BiomeSuites.Recipes().Single(kit => kit.Address == address);

		// ── Complete ──────────────────────────────────────────────────

		[Test]
		public void EveryBiome_HasASuite_AndNoSuiteIsForAnother()
		{
			List<string> biomes = BiomeNames().ToList();
			Assert.Greater(biomes.Count, 50, "the biomes were not found");
			CollectionAssert.AreEqual(biomes, BiomeSuites.All.Select(suite => suite.Biome).ToList());
		}

		[Test]
		public void EverySuite_HasABuiltACaveAndAnOpenKit_AndThreeDungeons()
		{
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SpaceForm form in new[] { SpaceForm.Built, SpaceForm.Cave, SpaceForm.Open })
				{
					Assert.IsTrue(suite.Recipes.Any(kit => kit.Form == form), $"{suite.Biome} has no kit for {form}");
				}
				Assert.GreaterOrEqual(suite.Presets.Count, 3, suite.Biome);
				foreach (KitRecipe kit in suite.Recipes)
				{
					Assert.IsTrue(suite.Presets.Any(preset => preset.Settings.Mix.Kits.Any(k => k.Kit == kit.Address)), $"{kit.Id} is in no dungeon of {suite.Biome}");
				}
				Assert.IsTrue(suite.Kits().Any(kit => kit.Where == MixPlace.Anywhere && kit.Form != SpaceForm.Open && kit.Weight > 0f),
					$"{suite.Biome} has no kit a dungeon can be built of from end to end");
			}
		}

		[Test]
		public void TheAirOfAKit_IsAnotherInEveryDungeon_AndTheSameForEveryoneInOne()
		{
			foreach (DungeonAir kit in BiomeSuites.Recipes().Select(recipe => recipe.Air).Append(DungeonAir.Still))
			{
				DungeonMotes[] before = kit.Motes?.ToArray();
				var mists = new HashSet<float>();
				for (ulong seed = 1; seed <= 40; seed++)
				{
					DungeonAir one = kit.Varied(seed, 1), again = kit.Varied(seed, 1);
					Assert.AreEqual(JsonUtility.ToJson(one), JsonUtility.ToJson(again), "the same seed gave another air");
					Assert.AreNotEqual(JsonUtility.ToJson(one), JsonUtility.ToJson(kit.Varied(seed + 1000, 1)), "two dungeons have the same air");
					// What a kit has none of stays away, and what it has stays.
					Assert.AreEqual(kit.HazeMetres > 0f, one.HazeMetres > 0f);
					Assert.AreEqual(kit.MistAmount > 0f, one.MistAmount > 0f);
					Assert.AreEqual(kit.Drips > 0f, one.Drips > 0f);
					Assert.AreEqual(kit.Motes?.Length ?? 0, one.Motes?.Length ?? 0);
					Assert.AreEqual(kit.Flames, one.Flames);
					// Never darker than the kit, and never so murky that one cannot see across a room.
					Assert.GreaterOrEqual(one.Ambient.r, kit.Ambient.r - 1e-5f);
					Assert.That(one.MistAmount, Is.InRange(0f, 1f));
					Assert.IsTrue(kit.HazeMetres <= 0f || one.HazeMetres >= Mathf.Min(kit.HazeMetres, 10f) - 1e-3f, $"{one.HazeMetres} m of sight from {kit.HazeMetres} m");
					mists.Add(one.MistAmount);
				}
				Assert.IsTrue(kit.MistAmount <= 0f || mists.Count > 20, "the mist hardly changes");
				CollectionAssert.AreEqual(before, kit.Motes, "the kit's own air was changed");
			}
		}

		[Test]
		public void EveryDungeon_SaysHowItIsLaidOut_AndABiomesAreNotAllAlike()
		{
			// What a land's dungeons are like before anything else, whatever others it has besides.
			var usual = new Dictionary<DungeonStyle, string>
			{
				[DungeonStyle.Undercroft] = "Forest,Woodland,Grassland,Hills,Farmland,Tundra,Snow,Taiga,Steppe,Scrubland,Scree,Savanna",
				[DungeonStyle.Monument] = "Desert,Jungle Temple,Swamp Temple,Volcanic Temple,Wetlands,Glacier",
				[DungeonStyle.Shaft] = "Badlands,High Desert,Plains,Crater,Alpine,Seamount,Sulphuric Cloud Deck,Mountain Slope",
				[DungeonStyle.Cavern] = "Cave,Karst,Swamp Cave,Ice Cave,Coral Reef,Salt Flat,Permanent Ice,Jungle,Nitrogen Ice Field,Tholin Plain,Methane Lake,Alpine Meadow",
				[DungeonStyle.Rift] = "Lava Tube,Volcanic Cave,Volcanic,Rille,Cryovolcanic Plain,Ice Geyser Field,Tidal Fracture,Geyser Basin,Valley,River",
				[DungeonStyle.Drowned] = "Ocean,Deep Ocean,Abyss,Underwater Canyon,Subsurface Ocean Vent,Coastal Water,Lake,Swamp,Ice Shelf,Mangrove",
				[DungeonStyle.Fortress] = "Castle,Fortress,Rocky Terrain,Rocky Coast,Beach",
				[DungeonStyle.Court] = "Marble Palace,Ice Palace,Forest Ruins,Jungle Ruins,Swamp Ruins,Ice Ruin,Bamboo Forest,Oasis",
				[DungeonStyle.Works] = "Wasteland,Sulphur Flats,Peat Bog,Estuary,Molten Surface",
				[DungeonStyle.Vault] = "Abyssal Plain,Regolith Plain,Radiation Plain,Dust Sea,Impact Basin,Ice Sheet,Runaway Greenhouse Plain",
			};
			int named = 0;
			foreach (KeyValuePair<DungeonStyle, string> each in usual)
			{
				foreach (string biome in each.Value.Split(','))
				{
					BiomeSuite suite = BiomeSuites.Find(biome) ?? BiomeSuites.All.First(one => DungeonKitBook.Spaced(one.Biome) == biome);
					Assert.IsTrue(suite.Presets.Any(preset => preset.Settings.Style == each.Key), $"none of {biome} is laid out as {each.Key}");
					named++;
				}
			}
			Assert.AreEqual(BiomeSuites.All.Count, named);
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				Assert.IsTrue(suite.Presets.All(preset => preset.Settings.Style != DungeonStyle.Any), suite.Biome);
				Assert.Greater(suite.Presets.Select(preset => preset.Settings.Style).Distinct().Count(), 1, suite.Biome);
			}
		}

		[Test]
		public void Names_AreNeverUsedTwice()
		{
			void Once(IEnumerable<string> names)
			{
				CollectionAssert.IsEmpty(names.GroupBy(name => name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList());
			}
			Once(BiomeSuites.Recipes().Select(kit => kit.Id));
			Once(BiomeSuites.Recipes().Select(kit => kit.Name));
			Once(BiomeSuites.All.SelectMany(suite => suite.Presets).Select(preset => preset.Name));
		}

		// ── Sound kits ────────────────────────────────────────────────

		[Test]
		public void EveryKit_CanBeBuilt_FromArtThatIsThere()
		{
			var problems = new List<string>();
			foreach (KitRecipe kit in BiomeSuites.Recipes())
			{
				problems.AddRange(kit.Problems());
				problems.AddRange(kit.Surfaces.Where(s => !File.Exists(FileOf(s.Look))).Select(s => $"{kit.Id}: there is no {s.Look}"));
				// Glass would leave a hole in the wall: a room is solid.
				problems.AddRange(kit.Surfaces.Where(s => File.Exists(FileOf(s.Look)) && File.ReadAllText(FileOf(s.Look)).Contains("_Surface: 1")).Select(s => $"{kit.Id}: one can see through {s.Look}"));
				if (kit.Air.Motes == null || kit.Air.Motes.Length > DungeonAir.MaxMotes)
				{
					problems.Add($"{kit.Id} has more in its air than is drawn");
				}
				if (string.IsNullOrEmpty(kit.About) || kit.Uses.Count == 0 || kit.Races.Count == 0 || kit.Dressing.Count == 0)
				{
					problems.Add($"{kit.Id} says too little about itself");
				}
			}
			CollectionAssert.IsEmpty(problems.Distinct().ToList());
		}

		[Test]
		public void EverySurface_OfEveryRecipe_IsMadeOfArtThatIsThere()
		{
			// The kits of no land and the old themes too: a color nobody made is found here and not when the kit is.
			var missing = new List<string>();
			int looked = 0;
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				foreach (KitSurface surface in recipe.Surfaces)
				{
					looked++;
					string file = FileOf(surface.Look ?? string.Empty);
					if (!File.Exists(file))
					{
						missing.Add($"{recipe.Id}, {surface.Surface}: there is no {file}");
					}
				}
			}
			Assert.Greater(looked, BiomeSuites.All.Count * 3 * 5, "the recipes were read");
			CollectionAssert.IsEmpty(missing);
		}

		[Test]
		public void EverySuite_StandsOnItsOwnBiomesGround()
		{
			var strangers = new List<string>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				string template = File.ReadAllText($"{Biomes}/{suite.Biome}.asset");
				foreach (KitRecipe kit in suite.Recipes.Where(kit => kit.Form != SpaceForm.Built))
				{
					string floor = kit.Surfaces.Single(s => s.Surface == DungeonSurface.Floor).Look;
					// A courtyard is paved; anything else lies on what the land outside lies on.
					if (floor.StartsWith("Assets/", StringComparison.Ordinal) && !template.Contains(GuidOf(floor)))
					{
						strangers.Add($"{kit.Id}: {Path.GetFileNameWithoutExtension(floor)}");
					}
				}
			}
			CollectionAssert.IsEmpty(strangers);
		}

		[Test]
		public void LooksOfASet_KeepTheirLayers_WhicheverKitIsMade()
		{
			// A biome's kits share one set of textures: making its masonry alone must not turn its caves into brick.
			List<string> all = DungeonKitBuilder.InOrder(KitRecipes.All).Select(recipe => recipe.Id).ToList();
			foreach (KitRecipe one in KitRecipes.All)
			{
				Assert.That(DungeonKitBuilder.InOrder(new[] { one }).Select(recipe => recipe.Id), Is.EqualTo(all), one.Title);
			}
		}

		[Test]
		public void KitsOfOneBiome_ShareTheirTextures_AndLookDifferentFromEveryOther()
		{
			var looks = new Dictionary<string, string>();
			foreach (KitRecipe kit in BiomeSuites.Recipes())
			{
				Assert.IsTrue(kit.Id.StartsWith(kit.Textures + " - ", StringComparison.Ordinal), kit.Id);
				string look = kit.Form + string.Join("|", kit.Surfaces.OrderBy(s => s.Surface).Select(s => $"{s.Surface}{s.Look}{s.Tint}")) + kit.Walls;
				Assert.IsFalse(looks.TryGetValue(look, out string other), $"{kit.Id} looks exactly like {other}");
				looks[look] = kit.Id;
			}
		}

		[Test]
		public void Inhabitants_AreRacesOfTheGame()
		{
			var races = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string path in Directory.GetFiles("Assets/FishMMO", "*.asset", SearchOption.AllDirectories).Where(path => path.Contains("Race")))
			{
				races.Add(Path.GetFileNameWithoutExtension(path));
			}
			IEnumerable<string> named = BiomeSuites.Recipes().SelectMany(kit => kit.Races)
				.Concat(BiomeSuites.All.SelectMany(suite => suite.Presets).SelectMany(preset => preset.Races.Append(preset.Boss)));
			CollectionAssert.IsEmpty(named.Distinct().Where(name => name == null || !races.Contains(name)).ToList());
			CollectionAssert.IsEmpty(BiomeSuites.All.SelectMany(suite => suite.Presets).Where(preset => preset.Races.Count == 0).Select(preset => preset.Name).ToList(), "nobody lives there");
			CollectionAssert.IsEmpty(BiomeSuites.Recipes().Where(kit => kit.Races.Count == 0).Select(kit => kit.Name).ToList(), "the home of nobody");
		}

		// ── Mixes and layouts ─────────────────────────────────────────

		[Test]
		public void EveryMix_AsksForWhatCanBeHad()
		{
			var problems = new List<string>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SuitePreset preset in suite.Presets)
				{
					DungeonMix mix = preset.Settings.Mix;
					string name = $"{suite.Biome}, {preset.Name}: ";
					foreach (DungeonMixKit kit in mix.Kits)
					{
						if (!BiomeSuites.Recipes().Any(recipe => recipe.Address == kit.Kit && kit.Forms.SequenceEqual(new[] { recipe.Form })))
						{
							problems.Add(name + $"{kit.Kit} is not of the suite, or builds something else");
						}
					}
					foreach (IGrouping<MixPlace, DungeonMixKit> place in mix.Kits.GroupBy(kit => kit.Where))
					{
						if (place.Key != MixPlace.Anywhere && place.Count() > 1)
						{
							problems.Add(name + $"several kits want the {place.Key}");
						}
					}
					if (mix.Kits.Sum(kit => Mathf.RoundToInt(kit.Share * 100f)) != 100)
					{
						problems.Add(name + "the shares do not make a whole");
					}
					if (!mix.Kits.Any(kit => kit.Forms[0] != SpaceForm.Open && kit.Where != MixPlace.Secret))
					{
						problems.Add(name + "nothing in it has a roof");
					}
					if (mix.Kits.Any(kit => kit.Where == MixPlace.Secret) && preset.Settings.SecretRooms == 0)
					{
						problems.Add(name + "a hidden kit and no hidden rooms");
					}
					if (mix.Changes < mix.Kits.Count(kit => kit.Where != MixPlace.Secret) - 1)
					{
						problems.Add(name + "too few changes to show every kit");
					}
					if (!string.Equals(DungeonSuiteWriter.Layout(preset.Settings), DungeonSuiteWriter.Layout(preset.Settings.Clamped()), StringComparison.Ordinal))
					{
						problems.Add(name + "more than a layout can have");
					}
				}
			}
			CollectionAssert.IsEmpty(problems);
		}

		[Test]
		public void NoTwoDungeons_HaveTheSameLayout()
		{
			var layouts = new Dictionary<string, string>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SuitePreset preset in suite.Presets)
				{
					string layout = DungeonSuiteWriter.Layout(preset.Settings);
					Assert.IsFalse(layouts.TryGetValue(layout, out string other), $"{preset.Name} is laid out as {other} is");
					layouts[layout] = preset.Name;
				}
				// Within a biome they are different kinds of place, not one with a slider moved.
				for (int a = 0; a < suite.Presets.Count; a++)
				{
					for (int b = 0; b < a; b++)
					{
						string[] one = DungeonSuiteWriter.Layout(suite.Presets[a].Settings).Split('·'), two = DungeonSuiteWriter.Layout(suite.Presets[b].Settings).Split('·');
						Assert.GreaterOrEqual(one.Where((value, i) => value != two[i]).Count(), 7, $"{suite.Presets[a].Name} and {suite.Presets[b].Name} are nearly one dungeon");
					}
				}
			}
		}

		[Test]
		public void EveryDungeon_CanBeWalkedFromTheEntranceToTheBossAndBack([ValueSource(nameof(BiomeNames))] string biome)
		{
			var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
			foreach (SuitePreset preset in BiomeSuites.Find(biome).Presets)
			{
				int elsewhere = 0, seeds = preset.Settings.Areas > 0 ? GreatSeeds : Seeds;
				Parallel.For(1, seeds + 1, new ParallelOptions { MaxDegreeOfParallelism = Side }, seed =>
				{
					Seen seen = Look(preset, (ulong)seed);
					if (seen.Misplaced)
					{
						System.Threading.Interlocked.Increment(ref elsewhere);
					}
					if (seen.Problem != null)
					{
						problems.Add($"{preset.Name}, seed {seed}: {seen.Problem}");
					}
				});
				// Where a kit lies is a wish; one that is mostly not met is a mix that asks for the wrong thing.
				if (elsewhere * 5 > seeds && seeds == Seeds)
				{
					problems.Add($"{preset.Name}: in {elsewhere} of {seeds} a kit lies somewhere else than it was asked to");
				}
			}
			CollectionAssert.IsEmpty(problems.OrderBy(p => p, StringComparer.Ordinal).ToList());
		}

		/// <summary>What the tests want to know of one dungeon, without the dungeon.</summary>
		private sealed class Seen
		{
			/// <summary>What is wrong with it, or null, and whether a kit lies somewhere else than the mix asked.</summary>
			public string Problem;
			public bool Misplaced;
			/// <summary>Who of those that live there does not fit in it, and how many there are of each piece of its furniture.</summary>
			public readonly List<string> TooSmall = new List<string>();
			public readonly Dictionary<string, float> Furniture = new Dictionary<string, float>();
		}

		// Laying one out is most of the work, and more than one test asks for the same.
		private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, ulong), Seen> seenBefore = new System.Collections.Concurrent.ConcurrentDictionary<(string, ulong), Seen>();

		[OneTimeTearDown]
		public void Forget()
		{
			seenBefore.Clear();
			guests.Clear();
		}

		private static Seen Look(SuitePreset preset, ulong seed)
		{
			if (seenBefore.TryGetValue((preset.Name, seed), out Seen seen))
			{
				return seen;
			}
			seen = new Seen();
			DungeonSettings settings = preset.MakeSettings();
			DungeonPlan plan = null;
			try
			{
				plan = DungeonGenerator.Generate(settings, seed);
			}
			catch (InvalidOperationException e)
			{
				seen.Problem = e.Message;
			}
			if (plan != null)
			{
				seen.Problem = Problem(settings, plan, out seen.Misplaced);
			}
			if (plan != null && seed <= Looked)
			{
				List<DungeonGuest> living = preset.Races.Select(Guest).ToList();
				DungeonGuest boss = string.IsNullOrEmpty(preset.Boss) ? living[0] : Guest(preset.Boss);
				seen.TooSmall.AddRange(DungeonSizes.Problems(plan, living, boss).Where(one => one.wrong).Select(one => one.words));
				// The lights are left out: every room has them.
				foreach (DungeonProp prop in DungeonPlacer.Place(plan, new SuitePieces(preset)).Props.Where(prop => prop.Piece != "WallTorch" && prop.Piece != "Brazier"))
				{
					seen.Furniture.TryGetValue(prop.Piece, out float count);
					seen.Furniture[prop.Piece] = count + 1f;
				}
			}
			seenBefore[(preset.Name, seed)] = seen;
			return seen;
		}

		/// <summary>Looks at the first few dungeons of every preset there is, several at a time.</summary>
		private static List<(SuitePreset preset, ulong seed, Seen seen)> LookAtAll()
		{
			List<(SuitePreset preset, ulong seed)> all = BiomeSuites.All.SelectMany(suite => suite.Presets).SelectMany(preset => Enumerable.Range(1, Looked).Select(seed => (preset, (ulong)seed))).ToList();
			var looked = new (SuitePreset, ulong, Seen)[all.Count];
			Parallel.For(0, all.Count, new ParallelOptions { MaxDegreeOfParallelism = Side }, i => looked[i] = (all[i].preset, all[i].seed, Look(all[i].preset, all[i].seed)));
			return looked.ToList();
		}

		/// <summary>How many dungeons are laid out side by side.</summary>
		private const int Side = 8;

		/// <summary>What is wrong with a dungeon, or null.</summary>
		/// <param name="misplaced">Whether a kit lies somewhere else than the mix asked.</param>
		private static string Problem(DungeonSettings settings, DungeonPlan plan, out bool misplaced)
		{
			misplaced = false;
			DungeonReport report = DungeonValidator.Check(plan);
			if (!report.Ok)
			{
				return report.Errors[0];
			}
			misplaced = plan.Notes.Any(note => note.Contains("did not come to lie"));
			// A kit that found no room at all is a dungeon other than the one that was promised.
			return plan.Notes.FirstOrDefault(note => settings.Mix.Names().Any(kit => note.StartsWith("There was no room for " + kit, StringComparison.Ordinal)) || note.StartsWith("There was no open ground", StringComparison.Ordinal)
				|| note.StartsWith("None of the kits", StringComparison.Ordinal) || note.Contains("only for hidden rooms"));
		}

		// ── Who lives there, and what it is like ──────────────────────

		private const string Races = "Assets/FishMMO/Templates/Entity/Races";

		private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DungeonGuest> guests = new System.Collections.Concurrent.ConcurrentDictionary<string, DungeonGuest>();

		/// <summary>The tallest of a race, from its file.</summary>
		private static DungeonGuest Guest(string race) => guests.GetOrAdd(race, ReadGuest);

		private static DungeonGuest ReadGuest(string race)
		{
			string path = Directory.GetFiles(Races, "*.asset", SearchOption.AllDirectories).Single(p => string.Equals(Path.GetFileNameWithoutExtension(p), race, StringComparison.OrdinalIgnoreCase));
			string text = File.ReadAllText(path);
			float Read(string pattern, float usual)
			{
				Match match = Regex.Match(text, pattern);
				return match.Success ? float.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : usual;
			}
			return DungeonSizes.Of(Path.GetFileNameWithoutExtension(path), Regex.Match(text, @"\n  Category: (.*)").Groups[1].Value.Trim(),
				Read(@"\n  BodyHeight: ([0-9.]+)", 1.8f), Read(@"\n  HeightRange: \{x: [0-9.]+, y: ([0-9.]+)", 1.08f));
		}

		[Test, Timeout(1200000)]
		public void EveryInhabitant_CanWalkEverywhere_AndEveryBossFitsItsRoom()
		{
			var problems = new List<string>();
			foreach (SuitePreset preset in BiomeSuites.All.SelectMany(suite => suite.Presets))
			{
				float scale = DungeonScale.Of(preset.Settings);
				List<DungeonGuest> living = preset.Races.Select(Guest).ToList();
				foreach (DungeonGuest guest in living.Where(guest => DungeonScale.For(guest.Height, guest.Width) > scale))
				{
					problems.Add($"{preset.Name}: {guest.Words} does not go through doors {scale} times the usual size");
				}
			}
			foreach ((SuitePreset preset, ulong seed, Seen seen) in LookAtAll())
			{
				problems.AddRange(seen.TooSmall.Select(words => $"{preset.Name}, seed {seed}: {words}"));
			}
			CollectionAssert.IsEmpty(problems);
		}

		[Test]
		public void HomesOfGiants_AreBuiltLarge_AndCanStillBeWalkedInAnEvening()
		{
			List<SuitePreset> large = BiomeSuites.All.SelectMany(suite => suite.Presets).Where(preset => DungeonScale.Of(preset.Settings) >= 1.5f).ToList();
			Assert.GreaterOrEqual(large.Count, 6);
			CollectionAssert.IsEmpty(large.Select(preset => (preset.Name, minutes: DungeonPace.Estimate(preset.Settings).Minutes)).Where(one => one.minutes > 9f).ToList());
			foreach (SuitePreset preset in BiomeSuites.All.SelectMany(suite => suite.Presets))
			{
				Assert.IsFalse(preset.Settings.Fits > 0f && preset.Races.All(race => DungeonScale.For(Guest(race).Height, Guest(race).Width) <= 1f), $"{preset.Name} is large for nobody");
			}
		}

		[Test]
		public void SwampsBogsAndJungles_AreOvergrownAndDamp()
		{
			string[] growths = { "Moss", "Roots", "Mushrooms" };
			var problems = new List<string>();
			List<BiomeSuite> wet = BiomeSuites.All.Where(suite => new[] { "Swamp", "Bog", "Jungle", "Mangrove" }.Any(word => suite.Biome.Contains(word))).ToList();
			Assert.GreaterOrEqual(wet.Count, 8);
			foreach (BiomeSuite suite in wet)
			{
				foreach (SuitePreset preset in suite.Presets)
				{
					foreach (KitRecipe kit in suite.Recipes.Where(recipe => preset.Settings.Mix.Kits.Any(line => line.Kit == recipe.Address)))
					{
						if (!kit.Dressing.Any(growths.Contains))
						{
							problems.Add($"{preset.Name}: nothing grows in {kit.Name}");
						}
						if (kit.Air.Drips < 0.1f && kit.Air.MistAmount < 0.2f)
						{
							problems.Add($"{preset.Name}: {kit.Name} is dry");
						}
					}
				}
			}
			CollectionAssert.IsEmpty(problems);
		}

		[Test]
		public void WhatRoomsWereFor_IsSomethingTheyCanBeFurnishedAs_AndDiffersWithinABiome()
		{
			var rooms = new HashSet<string>(DungeonDressing.RoomNames);
			CollectionAssert.IsEmpty(BiomeSuites.Recipes().SelectMany(kit => kit.Uses).Concat(BiomeSuites.All.SelectMany(suite => suite.Presets).SelectMany(preset => preset.Uses))
				.Distinct().Where(use => !rooms.Contains(use)).ToList());
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				Assert.Greater(suite.Presets.Select(preset => string.Join(",", preset.MakeSettings().Uses.Distinct().OrderBy(use => use))).Distinct().Count(), 1, $"{suite.Biome}: its dungeons are all furnished alike");
			}
		}

		/// <summary>The suites' kits as the placer sees them, with a plain piece in every slot.</summary>
		private sealed class SuitePieces : IDungeonPieceSet
		{
			private readonly PlainPieces plain = new PlainPieces();
			private readonly List<KitRecipe> kits;

			public SuitePieces(SuitePreset preset)
				=> kits = preset.Settings.Mix.Names().Select(name => BiomeSuites.Recipes().Single(kit => kit.Address == name)).ToList();

			public int Variants(int kit, DungeonRole role) => plain.Variants(kit, role);
			public float Weight(int kit, DungeonRole role, int variant) => plain.Weight(kit, role, variant);
			public bool Flat(int kit, DungeonRole role, int variant) => plain.Flat(kit, role, variant);
			public SpaceForm Form(int kit) => kits[kit].Form;
			public DungeonDressing.Measure? Furnishing(int kit, string piece) => plain.Furnishing(kit, piece);
			public int FurnishingVariant(int kit, string piece, int variant) => plain.FurnishingVariant(kit, piece, variant);
			public IReadOnlyList<string> Uses(int kit) => kits[kit].Uses;
			public Color Fire(int kit) => plain.Fire(kit);
		}

		/// <summary>How much of a preset's furniture is each piece, over a few dungeons.</summary>
		private static Dictionary<string, float> Furniture(SuitePreset preset)
		{
			var pieces = new Dictionary<string, float>();
			for (ulong seed = 1; seed <= Looked; seed++)
			{
				foreach (KeyValuePair<string, float> piece in Look(preset, seed).Furniture)
				{
					pieces[piece.Key] = pieces.GetValueOrDefault(piece.Key) + piece.Value;
				}
			}
			float all = pieces.Values.Sum();
			return pieces.ToDictionary(piece => piece.Key, piece => piece.Value / all);
		}

		[Test, Timeout(1200000)]
		public void TwoDungeonsOfOneBiome_AreFurnishedDifferently()
		{
			var alike = new List<string>();
			LookAtAll();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				List<Dictionary<string, float>> furniture = suite.Presets.Select(Furniture).ToList();
				float furthest = 0f;
				for (int a = 0; a < furniture.Count; a++)
				{
					for (int b = 0; b < a; b++)
					{
						// Half the sum of the differences: 0 for the same, 1 when they share no piece.
						furthest = Mathf.Max(furthest, furniture[a].Keys.Union(furniture[b].Keys)
							.Sum(piece => Mathf.Abs(furniture[a].GetValueOrDefault(piece) - furniture[b].GetValueOrDefault(piece))) * 0.5f);
					}
				}
				if (furthest < 0.2f)
				{
					alike.Add($"{suite.Biome}: {furthest:0.00}");
				}
			}
			CollectionAssert.IsEmpty(alike);
		}

		// ── The asset ─────────────────────────────────────────────────

		[Test]
		public void WrittenTwice_ASuiteIsNotTouched()
		{
			var asset = ScriptableObject.CreateInstance<DungeonSuite>();
			BiomeSuite suite = BiomeSuites.Find("Forest");
			Assert.IsTrue(DungeonSuiteWriter.Write(suite, asset));
			Assert.AreEqual(suite.Recipes.Count, asset.Kits.Count);
			Assert.AreEqual(suite.Presets.Count, asset.Presets.Count);
			Assert.AreEqual("Dungeons/Suite/Forest", asset.Address);
			Assert.IsFalse(DungeonSuiteWriter.Write(suite, asset));
			UnityEngine.Object.DestroyImmediate(asset);
		}

		[Test]
		public void WhatSomebodyChanged_StaysWhenTheSuitesAreWrittenAgain()
		{
			var asset = ScriptableObject.CreateInstance<DungeonSuite>();
			BiomeSuite suite = BiomeSuites.Find("Forest");
			DungeonSuiteWriter.Write(suite, asset);

			string edited = asset.Presets[0].Name, deleted = asset.Presets[1].Name;
			asset.Presets[0].Settings.Holes = 8;
			asset.Presets[0].Settings.Mix.Kits[0].Share = 0.9f;
			asset.Presets.RemoveAt(1);
			asset.Presets.Add(new SuitePreset { Name = "By hand" });
			asset.Kits[1].Weight = 9f;
			asset.About = "Mine.";

			var kept = new List<string>();
			DungeonSuiteWriter.Write(suite, asset, kept);
			DungeonSuiteWriter.Write(suite, asset);
			Assert.AreEqual(8, asset.Preset(edited).Settings.Holes);
			Assert.AreEqual(0.9f, asset.Preset(edited).Settings.Mix.Kits[0].Share);
			Assert.IsNull(asset.Preset(deleted), "a deleted dungeon came back");
			Assert.IsNotNull(asset.Preset("By hand"));
			Assert.AreEqual(9f, asset.Kits[1].Weight);
			Assert.AreEqual("Mine.", asset.About);
			Assert.AreEqual(4, kept.Count, string.Join("; ", kept));

			// And none of it reached the lists.
			Assert.AreNotEqual(8, suite.Presets[0].Settings.Holes);
			Assert.AreNotEqual(0.9f, suite.Presets[0].Settings.Mix.Kits[0].Share);
			UnityEngine.Object.DestroyImmediate(asset);
		}

		[Test]
		public void ASeed_AlwaysPicksTheSameDungeon_AndEveryDungeonIsPicked()
		{
			var asset = ScriptableObject.CreateInstance<DungeonSuite>();
			DungeonSuiteWriter.Write(BiomeSuites.Find("Forest"), asset);
			string[] picked = Enumerable.Range(0, 60).Select(seed => asset.PresetFor((ulong)seed).Name).ToArray();
			CollectionAssert.AreEqual(picked, Enumerable.Range(0, 60).Select(seed => asset.PresetFor((ulong)seed).Name).ToArray());
			Assert.AreEqual(asset.Presets.Count, picked.Distinct().Count());
			asset.Presets.ForEach(preset => preset.Weight = 0f);
			Assert.IsNull(asset.PresetFor(1));
			UnityEngine.Object.DestroyImmediate(asset);
		}

		// ── As a biome's own mix ──────────────────────────────────────

		[Test]
		public void PlacesInABiomesList_AndInAMix_AreTheSame()
		{
			CollectionAssert.AreEqual(Enum.GetNames(typeof(MixPlace)), Enum.GetNames(typeof(BiomeKitPlace)));
			foreach (MixPlace place in Enum.GetValues(typeof(MixPlace)))
			{
				Assert.AreEqual((byte)place, (byte)Enum.Parse<BiomeKitPlace>(place.ToString()));
			}
		}

		[Test]
		public void ABiomeWithoutKitsOfItsOwn_MixesItsSuites()
		{
			Func<string, IReadOnlyList<BiomeDungeonKit>> before = BiomeBuildings.SuiteKits;
			var biome = ScriptableObject.CreateInstance<BiomeTemplate>();
			biome.name = "Ice Sheet";
			try
			{
				BiomeBuildings.SuiteKits = name => DungeonSuiteBuilder.BiomeKits(BiomeSuites.Find(name).Kits());
				for (long seed = 0; seed < 40; seed++)
				{
					foreach (BiomeDungeonKit kit in BiomeBuildings.DungeonMixFor(biome, seed).Kits)
					{
						Assert.AreEqual("Ice Sheet", Kit(kit.Kit).Textures);
					}
				}
				biome.DungeonKits.Add(new BiomeDungeonKit("By hand", 1f));
				Assert.AreEqual("By hand", BiomeBuildings.DungeonMixFor(biome, 1).Kits.Single().Kit, "kits given by hand come before the suite's");
			}
			finally
			{
				BiomeBuildings.SuiteKits = before;
				UnityEngine.Object.DestroyImmediate(biome);
			}
		}
	}
}
