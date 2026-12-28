#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a build of a dungeon's scene came to.</summary>
	public sealed class DungeonBuildOutcome
	{
		public bool Success;
		/// <summary>Why there is no scene, in plain words; null on success.</summary>
		public string Problem;
		public string ScenePath;
		public double Seconds;
		public readonly List<string> Notes = new List<string>();
	}

	/// <summary>
	/// Everything the Dungeons page asks of the rest of the module, in one place: the places on the planet, the themes and the
	/// builder. The page itself only shows and edits; tests put their own answers here.
	/// </summary>
	public sealed class DungeonPageServices
	{
		/// <summary>Every dungeon entrance standing in a world scene.</summary>
		public Func<List<DungeonPlace>> Entrances = DungeonPlaces.Entrances;
		/// <summary>The entrance a design is linked to, or null.</summary>
		public Func<DungeonDesign, DungeonPlace> PlaceOf = DungeonPlaces.Of;
		/// <summary>A point of a globe with no entrance.</summary>
		public Func<WorldBody, double, double, float, DungeonPlace> Free = DungeonPlaces.Free;
		/// <summary>A new name for a place, or null.</summary>
		public Func<DungeonPlace, string> SuggestName = DungeonPlaces.SuggestName;
		/// <summary>Why a design's scene name cannot be used, or null.</summary>
		public Func<DungeonDesign, string> NameProblem = DungeonPlaces.NameProblem;
		/// <summary>The planets and moons there are.</summary>
		public Func<List<WorldBody>> Bodies = AllBodies;
		/// <summary>The themes a dungeon can be built in, by name.</summary>
		public Func<List<string>> Themes = () => DungeonThemes.All;
		/// <summary>What a design is built of at a place (null for none), in a line: its own theme, or the one that suits the land.</summary>
		public Func<DungeonDesign, DungeonPlace, string> ThemeWords = WordsOfTheme;
		/// <summary>Builds the scene; tells what it is doing and how far it is (0 to 1).</summary>
		public Func<DungeonDesign, Action<string, float>, DungeonBuildOutcome> Build = BuildScene;
		/// <summary>Asks before something is lost: a title, what is lost, and what to press for going on. True to go on.</summary>
		public Func<string, string, string, bool> Ask = (title, words, yes) => EditorUtility.DisplayDialog(title, words, yes, "Cancel");
		/// <summary>Shows a scene on the World Atlas.</summary>
		public Action<string> ShowOnAtlas = WorldDesignEditor.OpenWorldAtlas;

		/// <summary>The kit builder, the fit check and editing by hand.</summary>
		public DungeonKitTools Tools = DungeonKitTools.Project();
		/// <summary>The kit at an address, or null while it is not made.</summary>
		public Func<string, DungeonKit> Kit = DungeonKitLibrary.Kit;
		/// <summary>The ready-made dungeons of a biome: its suite's, with whatever was changed by hand.</summary>
		public Func<string, IReadOnlyList<SuitePreset>> Presets = PresetsOf;
		/// <summary>Why a planned dungeon must not be built once its pieces are laid, or null.</summary>
		public Func<DungeonDesign, DungeonPlan, string> Refusal = DungeonAssembler.Refusal;
		/// <summary>Puts who is likely to live in a ready-made dungeon into a design; notes go in the list.</summary>
		public Action<DungeonDesign, SuitePreset, List<string>> Settle = DungeonWho.Settle;
		/// <summary>The dungeon that belongs behind an entrance, or null when nothing says what land it is in.</summary>
		public Func<DungeonPlace, DungeonLandChoice> Choose = Belonging;
		/// <summary>The races there are, the tallest first.</summary>
		public Func<List<RaceTemplate>> Races = DungeonWho.Races;
		/// <summary>Who lives in a design's dungeon, the boss apart, and the boss; as big as the game makes them.</summary>
		public Func<DungeonDesign, List<DungeonGuest>> Living = DungeonWho.Living;
		public Func<DungeonDesign, DungeonGuest> Boss = DungeonWho.Boss;
		/// <summary>The rooms drawn for every dungeon of the project, as text; saving one, and taking one out by its name.</summary>
		public Func<IReadOnlyList<string>> ProjectRooms = DungeonRoomSets.Rooms;
		public Action<string> SaveRoom = DungeonRoomSets.Save;
		public Action<string> RemoveRoom = DungeonRoomSets.Remove;
		/// <summary>What dungeons need before they can be built.</summary>
		public Func<DungeonKitTools, DungeonSetup> Setup = SetupOf;

		private static IReadOnlyList<SuitePreset> PresetsOf(string biome)
		{
			DungeonSuite suite = DungeonSuiteBuilder.Load(biome);
			return suite != null ? suite.Presets : BiomeSuites.Find(biome)?.Presets ?? new List<SuitePreset>();
		}

		private static DungeonLandChoice Belonging(DungeonPlace place)
		{
			string biome = place.Biome != null ? place.Biome.name : null;
			if (biome == null && place.IsFree)
			{
				return null;
			}
			// Another point of the globe, another dungeon, as with another site.
			string site = place.IsFree ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.###},{1:0.###}", place.Latitude, place.Longitude) : place.SiteId;
			DungeonEntrancePick.Choice choice = DungeonEntrancePick.For(biome, place.HostScene, site);
			if (choice == null)
			{
				return null;
			}
			string why = string.IsNullOrEmpty(choice.Note) ? DungeonLands.Why(choice.Biome, !place.IsFree) : choice.Note;
			if (!string.IsNullOrEmpty(choice.Neighbour))
			{
				why += $" The {DungeonKitBook.Spaced(choice.Neighbour)} is next to it, so deeper in there is some of that too.";
			}
			return new DungeonLandChoice { Biome = choice.Biome, Preset = choice.Preset, Seed = choice.Seed, Why = why };
		}

		// ── What has to be there first ────────────────────────────────

		private static DungeonSetup SetupOf(DungeonKitTools tools)
		{
			return new DungeonSetup(new[]
			{
				new DungeonSetupStep
				{
					Name = "Stone, rock and ground",
					About = "The materials the kits are dressed in. They come with the biomes' own art.",
					Look = LookAtArt,
					ByHand = "Press \"Author biome art\" below: it makes what is missing.",
				},
				new DungeonSetupStep
				{
					Name = DungeonSetup.Kits,
					About = "Walls, floors, doors and furniture for every land, as prefabs. Prefabs you put in yourself stay.",
					Button = "Make the kits",
					Look = () => LookAtKits(tools),
					Do = tools.MakeKits == null ? null : (Func<Func<string, float, bool>, List<string>, string>)((progress, notes) =>
					{
						int wrote = tools.MakeKits(KitRecipes.All, progress, notes);
						DungeonKitLibrary.Forget();
						notes.Insert(0, $"{wrote} {DungeonFacts.Plural(wrote, "kit")} made or brought up to date.");
						return null;
					}),
					ByHand = "The kit builder is not part of this project yet.",
				},
				new DungeonSetupStep
				{
					Name = "The lands' ready-made dungeons",
					About = "A suite for every biome: its kits and its ready-made dungeons. What you changed in one stays.",
					Button = "Make the suites",
					Look = LookAtSuites,
					Do = (progress, notes) =>
					{
						progress("writing the suites", 0.2f);
						int wrote = DungeonSuiteBuilder.Build(notes);
						notes.Insert(0, $"{wrote} {DungeonFacts.Plural(wrote, "suite")} made or brought up to date.");
						return null;
					},
				},
				new DungeonSetupStep
				{
					Name = "Parts of random dungeons",
					About = "The working doors, keys, levers and traps, and what the server runs them with.",
					Button = "Make the parts",
					Look = LookAtParts,
					Do = (progress, notes) =>
					{
						progress("making doors, keys and traps", 0.2f);
						RandomDungeonParts.Ensure();
						progress("telling the server", 0.8f);
						RandomDungeonParts.EnsureSystem();
						return null;
					},
				},
				new DungeonSetupStep
				{
					Name = "The biomes' own lists",
					About = "Writes each biome's kits and building styles onto its template, so you can change them there. Without it a biome uses its suite's. "
						+ "This also fills every other empty slot of the biomes' art, and takes a few minutes.",
					Button = "Author biome art",
					Optional = true,
					Look = LookAtBiomes,
					Do = (progress, notes) =>
					{
						progress("this takes a few minutes", 0.1f);
						BiomeArtAuthoring.ApplyFromDashboard();
						notes.Add("What was changed is in the console.");
						return null;
					},
				},
			});
		}

		private static DungeonSetupState Count(int there, int all, string what)
			=> new DungeonSetupState(there >= all, there >= all ? $"All {all} {what} are there." : $"{there} of {all} {what} are there.");

		private static DungeonSetupState LookAtArt()
		{
			var looks = new HashSet<string>(StringComparer.Ordinal);
			foreach (KitRecipe recipe in BiomeSuites.Recipes())
			{
				foreach (KitSurface surface in recipe.Surfaces)
				{
					looks.Add(DungeonLookColours.PathOf(surface.Look));
				}
			}
			int there = 0;
			foreach (string path in looks)
			{
				there += System.IO.File.Exists(path) ? 1 : 0;
			}
			return Count(there, looks.Count, "materials");
		}

		private static DungeonSetupState LookAtKits(DungeonKitTools tools)
		{
			ICollection<string> made = DungeonKitLibrary.Made();
			int there = 0, all = 0;
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				all++;
				there += made.Contains(recipe.Address) ? 1 : 0;
			}
			int bare = tools.Missing?.Invoke().Count ?? 0;
			return there >= all && bare > 0 ? new DungeonSetupState(false, MissingWords(bare)) : Count(there, all, "kits");
		}

		/// <summary>Says that kits came with the project and their pieces did not: those are made on each machine.</summary>
		public static string MissingWords(int kits) => $"The pieces of {kits} {DungeonFacts.Plural(kits, "kit")} are not made on this machine yet.";

		private static DungeonSetupState LookAtSuites()
		{
			int there = 0;
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				there += System.IO.File.Exists(DungeonSuiteBuilder.PathOf(suite.Biome)) ? 1 : 0;
			}
			return Count(there, BiomeSuites.All.Count, "suites");
		}

		private static DungeonSetupState LookAtParts()
		{
			List<string> problems = RandomDungeonParts.Problems(AssetDatabase.LoadAssetAtPath<RandomDungeonFixtures>(RandomDungeonParts.FixturesPath));
			if (problems.Count == 0 && !System.IO.File.Exists(RandomDungeonParts.SystemPath))
			{
				problems.Add("The server does not know of them yet.");
			}
			return new DungeonSetupState(problems.Count == 0, problems.Count == 0 ? "Everything is there." : problems.Count == 1 ? problems[0] : $"{problems[0]} And {problems.Count - 1} more.");
		}

		private static DungeonSetupState LookAtBiomes()
		{
			int there = 0, all = 0;
			foreach (BiomeTemplate biome in WorldEditorAssets.FindAll<BiomeTemplate>())
			{
				all++;
				there += biome.DungeonKits.Count > 0 ? 1 : 0;
			}
			return new DungeonSetupState(there >= all, there >= all ? $"All {all} biomes list their kits." : $"{there} of {all} biomes list their own kits; the others use their suite's.");
		}

		private static List<WorldBody> AllBodies()
		{
			var model = new AtlasModel();
			model.Reload();
			return model.Bodies();
		}

		private static string WordsOfTheme(DungeonDesign design, DungeonPlace place)
		{
			DungeonTheme theme = DungeonThemes.Find(design.Theme) ?? DungeonThemes.For(place?.BiomeName, design.Seed);
			return theme != null ? $"{theme.Name}. {theme.About}" : string.Empty;
		}

		private static DungeonBuildOutcome BuildScene(DungeonDesign design, Action<string, float> progress)
		{
			DungeonBakeResult result = DungeonSceneBaker.Bake(design, progress);
			var outcome = new DungeonBuildOutcome { Success = result.Success, Problem = result.Problem, ScenePath = result.ScenePath, Seconds = result.Seconds };
			outcome.Notes.AddRange(result.Notes);
			return outcome;
		}
	}
}
#endif
