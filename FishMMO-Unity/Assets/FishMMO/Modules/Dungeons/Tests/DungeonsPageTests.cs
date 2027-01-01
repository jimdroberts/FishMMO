using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Dungeons;

namespace FishMMO.UnitTests
{
	/// <summary>The dashboard's Dungeons page: names, build state, the list of entrances, and what a change on the page does.</summary>
	public class DungeonsPageTests
	{
		private DungeonDesign design;
		private WorldBody body;
		private DungeonPageServices services;
		/// <summary>What the land of any entrance gives; null for nothing.</summary>
		private DungeonLandChoice land;
		private readonly List<Object> made = new List<Object>();

		[SetUp]
		public void SetUp()
		{
			body = ScriptableObject.CreateInstance<WorldBody>();
			body.name = body.DisplayName = "Testworld";
			design = ScriptableObject.CreateInstance<DungeonDesign>();
			design.name = design.SceneName = design.DisplayName = DungeonDesignLibrary.NewName;
			services = new DungeonPageServices
			{
				Entrances = () => new List<DungeonPlace>(),
				PlaceOf = d => null,
				Free = (b, la, lo, h) => new DungeonPlace { Body = b, Latitude = la, Longitude = lo, HeadingDegrees = h },
				SuggestName = p => "The Frozen Test",
				NameProblem = d => string.IsNullOrWhiteSpace(d.SceneName) ? "A scene needs a name." : null,
				Bodies = () => new List<WorldBody> { body },
				Themes = () => new List<string> { "Crypt" },
				ThemeWords = (d, p) => string.Empty,
				Build = (d, p) => new DungeonBuildOutcome { Problem = "not in a test" },
				ShowOnAtlas = s => { },
				Choose = p => land,
				Refusal = (d, p) => null,
				Races = () => new List<RaceTemplate>(),
				Living = d => new List<DungeonGuest>(),
				Boss = d => default,
				Settle = (d, preset, notes) => { },
			};
			land = null;
		}

		[TearDown]
		public void TearDown()
		{
			AssetDatabase.DeleteAsset(Folder);
			Undo.ClearUndo(design);
			Object.DestroyImmediate(design);
			Object.DestroyImmediate(body);
			made.ForEach(Object.DestroyImmediate);
			made.Clear();
		}

		private T Make<T>(string name) where T : ScriptableObject
		{
			var one = ScriptableObject.CreateInstance<T>();
			one.name = name;
			made.Add(one);
			return one;
		}

		private GameObject Thing(string name)
		{
			var one = new GameObject(name);
			made.Add(one);
			return one;
		}

		private static DungeonLandChoice LandOf(string biome, int preset, ulong seed) => new DungeonLandChoice
		{
			Biome = biome, Preset = BiomeSuites.Find(biome).Presets[preset].Clone(), Seed = seed, Why = DungeonLands.Why(biome, true),
		};

		/// <summary>Files a test makes, deleted after it.</summary>
		private const string Folder = "Assets/DungeonsPageTests";

		/// <summary>Opens a new empty scene in place of the one that is open, which unloads whatever nothing uses.</summary>
		private void AnotherScene()
		{
			// What the tests themselves made has no file to be read from again.
			foreach (Object one in made.Append(design).Append(body))
			{
				one.hideFlags = HideFlags.DontSave;
			}
			EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		}

		private DungeonsPage Page()
		{
			var page = new DungeonsPage(services);
			page.Select(design);
			return page;
		}

		[Test]
		public void ThePage_IsInTheDashboardsWorldBuildingGroup()
		{
			Assert.IsTrue(DashboardFullPages.TryGet(DungeonsPage.PageName, out DashboardFullPages.Page page));
			Assert.AreEqual("World Building", page.Group);
			Assert.IsTrue(DashboardCategoryProviders.All.Any(p => p.GetType().Name == "WorldBuildingDashboardCategories"), "something lists the group");
		}

		[Test]
		public void TheStyleSheet_IsWhereThePageLooks()
		{
			Assert.Greater(Page().styleSheets.count, 0);
		}

		[Test]
		public void TheBuildState_ComesFromTheSceneAndTheMark()
		{
			Assert.AreEqual(DungeonBuildState.NotBuilt, DungeonBuildStates.Of("", false, "a", "a"));
			Assert.AreEqual(DungeonBuildState.SceneGone, DungeonBuildStates.Of("x.unity", false, "a", "a"));
			Assert.AreEqual(DungeonBuildState.Built, DungeonBuildStates.Of("x.unity", true, "a", "a"));
			Assert.AreEqual(DungeonBuildState.Changed, DungeonBuildStates.Of("x.unity", true, "a", "b"));
			Assert.AreEqual(DungeonBuildState.Built, DungeonBuildStates.Of("x.unity", true, "", "b"), "a scene without a mark is not called out of date");
		}

		[Test]
		public void TheMark_ChangesWithWhatIsBuilt_AndNotWithWhatTheBuilderWrites()
		{
			string mark = DungeonBuildStates.Mark(design);
			design.ScenePath = "Assets/somewhere.unity";
			Assert.AreEqual(mark, DungeonBuildStates.Mark(design));
			design.Settings.SideRooms++;
			string other = DungeonBuildStates.Mark(design);
			Assert.AreNotEqual(mark, other);
			design.Settings.SideRooms--;
			Assert.AreEqual(mark, DungeonBuildStates.Mark(design));
			design.Seed++;
			Assert.AreNotEqual(mark, DungeonBuildStates.Mark(design));
		}

		[Test]
		public void Naming_NamesTheSceneTooUntilThereIsOne()
		{
			Assert.IsTrue(DungeonDesignLibrary.IsUnnamed(design));
			DungeonDesignLibrary.Name(design, "  Krimaw: the Deep/Hole ");
			Assert.AreEqual("Krimaw: the Deep/Hole", design.DisplayName);
			Assert.AreEqual("Krimaw the Deep Hole", design.SceneName);
			Assert.IsFalse(DungeonDesignLibrary.IsUnnamed(design));
		}

		[Test]
		public void SeedsAreRead_AndOtherTextIsNot()
		{
			Assert.IsTrue(DungeonsPage.TryReadSeed(" 1234 \n", out long seed));
			Assert.AreEqual(1234L, seed);
			Assert.IsFalse(DungeonsPage.TryReadSeed("twelve", out _));
			Assert.IsFalse(DungeonsPage.TryReadSeed(null, out _));
			Assert.AreNotEqual(5L, DungeonDesignLibrary.RandomSeed(5L));
		}

		[Test]
		public void EntrancesAnotherDesignHas_CannotBePicked()
		{
			var other = ScriptableObject.CreateInstance<DungeonDesign>();
			other.DisplayName = "Old Hold";
			try
			{
				var places = new List<DungeonPlace>
				{
					new DungeonPlace { HostScene = "A", Name = "Open door" },
					new DungeonPlace { HostScene = "A", Name = "Taken door", Design = other },
					new DungeonPlace { HostScene = "B", Name = "Mine", Design = design },
				};
				DungeonPlace taken = null;
				List<DungeonPicker.Entry> entries = DungeonsPage.PlaceEntries(places, design, p => taken = p, () => { });
				Assert.AreEqual(4, entries.Count, "three entrances and the free place");
				Assert.AreEqual("A", entries[0].Group);
				entries[0].Pick();
				Assert.AreSame(places[0], taken);
				Assert.IsNull(entries[1].Pick);
				StringAssert.Contains("Old Hold", entries[1].Name);
				Assert.IsNotNull(entries[2].Pick);
				Assert.IsNull(entries[3].Group);
			}
			finally
			{
				Object.DestroyImmediate(other);
			}
		}

		[Test]
		public void FromNewToReady_TakesOnlyAPlace()
		{
			DungeonsPage page = Page();
			Assert.AreEqual("Pick an entrance to build it", page.WhyNot());
			page.TakePlace(new DungeonPlace { HostScene = "Somewhere", SiteId = "5", Name = "Door", Body = body, Latitude = 10, Longitude = 20 });
			page.Refresh();
			Assert.AreEqual("Somewhere", design.HostScene);
			Assert.AreEqual("The Frozen Test", design.DisplayName, "a dungeon with no name yet is named after its place");
			Assert.IsNull(page.WhyNot());
			page.TakePlace(new DungeonPlace { HostScene = "Elsewhere", SiteId = "6", Name = "Gate", Body = body });
			Assert.AreEqual("The Frozen Test", design.DisplayName, "one that has a name keeps it");
		}

		private sealed class OneDungeonMore : DungeonAddOn
		{
			public override IReadOnlyList<(string name, string words)> Dungeons { get; } = new[] { ("The Test Deep", "Only here") };

			public override DungeonSettings SettingsOf(string name, DungeonMix mix) => name != "The Test Deep" ? null : new DungeonSettings
			{
				MainRooms = 6, Mix = mix, OwnRooms = new List<string> { "room Only Here\nrole Normal\nstyle Any\nform Any\nlevel 0\n....\n....\n....\n...." },
			};
		}

		[Test]
		public void ADungeonOfTheGamesOwn_HasACard_AndIsTakenWithItsRooms()
		{
			DungeonAddOn before = DungeonAddOn.Current;
			try
			{
				DungeonAddOn.Current = new OneDungeonMore();
				DungeonsPage page = Page();
				Button card = page.Query<Button>(className: "dungeons-card").ToList().Last();
				Assert.AreEqual("The Test Deep", card.Q<Label>(className: "dungeons-card__name").text);
				page.Refresh();
				Assert.IsFalse(card.ClassListContains("dungeons-card--on"));
				page.TakeOwn("The Test Deep");
				page.Refresh();
				Assert.AreEqual(1, design.Settings.OwnRooms.Count);
				Assert.IsTrue(card.ClassListContains("dungeons-card--on"), "the page shows which it is");
				page.TakePreset(DungeonPresets.Raid);
				Assert.AreEqual(DungeonPresets.Raid.Make().MainRooms, design.Settings.MainRooms);
			}
			finally
			{
				DungeonAddOn.Current = before;
			}
		}

		[Test]
		public void APresetCard_ChangesTheDesign_AndUndoBringsItBack()
		{
			DungeonsPage page = Page();
			int before = design.Settings.MainRooms;
			Assert.AreEqual(DungeonPresets.All.Count + (DungeonAddOn.Current?.Dungeons.Count ?? 0), page.Query<Button>(className: "dungeons-card").ToList().Count);
			page.TakePreset(DungeonPresets.Raid);
			page.Refresh();
			Assert.AreSame(DungeonPresets.Raid, DungeonPresets.Of(design.Settings));
			Assert.AreEqual(4, page.Facts.Locks);
			Undo.PerformUndo();
			Assert.AreEqual(before, design.Settings.MainRooms);
		}

		[Test]
		public void EveryTheme_CanBeChosen_AndHasALine()
		{
			var real = new DungeonPageServices();
			List<string> themes = real.Themes();
			Assert.Greater(themes.Count, 0);
			foreach (string theme in themes)
			{
				design.Theme = theme;
				StringAssert.StartsWith(theme + ". ", real.ThemeWords(design, null));
			}
			design.Theme = string.Empty;
			Assert.IsNotEmpty(real.ThemeWords(design, null), "one is found for a design that names none");
		}

		[Test]
		public void WithNoDesign_ThePageSaysWhatToDo()
		{
			var page = new DungeonsPage(services);
			page.Select(null);
			Assert.AreEqual("Make a dungeon first", page.WhyNot());
			Assert.IsTrue(page.Query<Label>().ToList().Any(l => l.text.Contains("New dungeon")));
		}

		// ── When another scene is opened ──────────────────────────────

		[Test]
		public void AnotherScene_LeavesTheDungeon_AndWhatWasNotSaved()
		{
			var real = new DungeonPageServices();
			services.Choose = real.Choose;
			services.Living = real.Living;
			services.Boss = real.Boss;
			DungeonDesign mine = DungeonDesignLibrary.Create(BiomeSuites.Find("Swamp").Presets[0], Folder);
			DungeonDesign other = DungeonDesignLibrary.Create(Folder);
			AssetDatabase.SaveAssets();
			string path = AssetDatabase.GetAssetPath(mine);
			var page = new DungeonsPage(services);
			page.Select(mine);
			page.TakePlace(new DungeonPlace { HostScene = "Somewhere", SiteId = "5", Name = "Door", Body = real.Bodies()[0], Biome = AssetDatabase.LoadAssetAtPath<BiomeTemplate>(FileOf<BiomeTemplate>("Swamp")) });
			page.Save();
			page.TakePreset(DungeonPresets.Labyrinth);
			List<string> kits = mine.Settings.Mix.Names();
			int rooms = mine.Settings.MainRooms, side = mine.Settings.SideRooms;

			AnotherScene();
			Assert.IsTrue(other == null, "one that nobody holds is unloaded: without that this shows nothing");

			Assert.IsTrue(page.Design != null);
			Assert.AreEqual(path, AssetDatabase.GetAssetPath(page.Design), "the same one is chosen");
			Assert.AreEqual((rooms, side), (page.Design.Settings.MainRooms, page.Design.Settings.SideRooms), "what was changed and not saved is still changed");
			CollectionAssert.AreEqual(kits, page.Design.Settings.Mix.Names());
			page.FindAgain();
			page.Refresh();
			Assert.IsTrue(page.Facts.Ok, "it plans");
			Assert.IsNull(page.WhyNot(), "it knows its entrance");
			Assert.IsTrue(page.Query<Label>().ToList().Any(l => l.text.Contains(real.Bodies()[0].ResolvedName + ", ")), "and the planet it is on");
			Assert.Greater(page.styleSheets.count, 0);
			Assert.IsTrue(page.styleSheets[0] != null, "it keeps its looks");

			page.Save();
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
			StringAssert.Contains($"MainRooms: {rooms}", System.IO.File.ReadAllText(path));
			AnotherScene();
			Assert.AreEqual(rooms, page.Design.Settings.MainRooms);
		}

		[Test]
		public void AnotherScene_LeavesTheKits_ThePreview_AndTheKitGallery()
		{
			DungeonMix mix = BiomeSuites.Find("Swamp").Presets[0].MakeSettings().Mix;
			if (DungeonKitLibrary.Of(mix, DungeonKitLibrary.Kit, out string problem) == null)
			{
				Assert.Ignore(problem);
			}
			DungeonDesign mine = DungeonDesignLibrary.Create(BiomeSuites.Find("Swamp").Presets[0], Folder);
			var page = new DungeonsPage(services);
			page.Select(mine);
			page.OpenKit(mix.NameOf(0));
			page.ShowPart(DungeonsPart.Mine);
			int before = Pieces(page);
			AnotherScene();
			page.FindAgain();
			Assert.AreEqual(before, Pieces(page), "the same dungeon, of the same pieces");
			page.ShowPart(DungeonsPart.Kits);
			AnotherScene();
			page.FindAgain();
			var gallery = page.Q<DungeonKitView>();
			Assert.IsTrue(gallery.Query<Label>().ToList().Any(l => l.text == DungeonKitBook.Name(mix.NameOf(0))), "the same kit is open");
			Assert.Greater(gallery.Query<ListView>().ToList()[1].itemsSource.Count, 10, "and its pieces are listed");
		}

		[Test]
		public void ThreeD_StandsTheRoomsInItsOwnScene()
		{
			DungeonMix mix = BiomeSuites.Find("Swamp").Presets[0].MakeSettings().Mix;
			if (DungeonKitLibrary.Of(mix, DungeonKitLibrary.Kit, out string missing) == null)
			{
				Assert.Ignore(missing);
			}
			DungeonsPage page = Page();
			page.Select(DungeonDesignLibrary.Create(BiomeSuites.Find("Swamp").Presets[0], Folder));
			using DungeonPreview preview = page.Preview(out string problem);
			Assert.IsNotNull(preview, problem);
			Scene stage = EditorSceneManager.NewPreviewScene();
			try
			{
				GameObject stood = preview.Stand(Vector3.zero, one => SceneManager.MoveGameObjectToScene(one, stage));
				Assert.AreEqual(stage, stood.scene);
				Transform look = stood.transform.Find("Look");
				Assert.IsNotNull(look, "nothing of it is seen");
				Assert.GreaterOrEqual(look.GetComponentsInChildren<MeshRenderer>().Count(drawn => drawn.enabled), preview.Plan.Spaces.Count / 2);
			}
			finally
			{
				EditorSceneManager.ClosePreviewScene(stage);
			}
		}

		/// <summary>Stands the page's dungeon up and counts what is drawn of it.</summary>
		private static int Pieces(DungeonsPage page)
		{
			using DungeonPreview preview = page.Preview(out string problem);
			Assert.IsNotNull(preview, problem);
			CollectionAssert.IsEmpty(preview.Faults);
			GameObject stood = preview.Stand(Vector3.zero);
			foreach (MeshRenderer drawn in stood.GetComponentsInChildren<MeshRenderer>())
			{
				Assert.IsTrue(drawn.sharedMaterials.All(worn => worn != null) && drawn.GetComponent<MeshFilter>().sharedMesh != null, drawn.name);
			}
			return preview.Build.Pieces.Count;
		}

		[Test]
		public void AnotherScene_LeavesTheRandomDungeon_AndWhatWasNotSaved()
		{
			RandomDungeonDesign random = DungeonRandomLibrary.Create(null, new List<string>(), Folder);
			random.Variants.Add(new RandomDungeonVariant { Name = "The Pit", Settings = new DungeonSettings { MainRooms = 6, SideRooms = 2 } });
			string path = AssetDatabase.GetAssetPath(random);
			var view = new DungeonRandomView(Page());
			view.Select(random);
			random.Variants[0].Settings.MainRooms = 9;
			EditorUtility.SetDirty(random);
			AnotherScene();
			Assert.IsTrue(view.Design != null);
			view.Refresh();
			Assert.AreEqual(path, AssetDatabase.GetAssetPath(view.Design), "the same one is chosen");
			Assert.AreEqual(9, view.Design.Variants[0].Settings.MainRooms);
			Assert.IsTrue(Words(view).Contains("The Pit"));
			view.Save();
			StringAssert.Contains("MainRooms: 9", System.IO.File.ReadAllText(path));
		}

		private static string FileOf<T>(string name) where T : Object
			=> AssetDatabase.FindAssets($"{name} t:{typeof(T).Name}").Select(AssetDatabase.GUIDToAssetPath).First(path => System.IO.Path.GetFileNameWithoutExtension(path) == name);

		// ── The land of its entrance ──────────────────────────────────

		[Test]
		public void AGreatArea_IsPicked_AndTakenOutAgain_AndGoodSeedsAreKept()
		{
			var design = ScriptableObject.CreateInstance<DungeonDesign>();
			try
			{
				design.Settings.Floors = 2;
				design.Settings.Presets = 0f;
				DungeonsPage.Vast(design.Settings, true);
				Assert.AreEqual(1, design.Settings.Areas);
				Assert.GreaterOrEqual(design.Settings.Floors, DungeonSettings.AreaFloors);
				Assert.AreEqual("Any that suits its land", DungeonsPage.AreaWords(design.Settings));
				List<DungeonPicker.Entry> entries = DungeonsPage.AreaEntries(design, number => { if (number == 0) design.Settings.AreaKinds.Clear(); else DungeonsPage.Toggle(design.Settings, number); });
				CollectionAssert.AreEqual(new[] { "Any that suits its land", "Labyrinths only", "Great buildings only" }, entries.Where(entry => entry.Group == null).Select(entry => entry.Name));
				Assert.AreEqual(AreaDesigns.All.Count + 3, entries.Count);
				entries.First(entry => entry.Name == "Ghast Abyss").Pick();
				Assert.AreEqual("Ghast Abyss", DungeonsPage.AreaWords(design.Settings));
				Assert.IsTrue(DungeonsPage.AreaEntries(design, null).Any(entry => entry.Name == "Ghast Abyss (in it)"));
				entries.First(entry => entry.Name == "Ghast Abyss").Pick();
				Assert.IsEmpty(design.Settings.AreaKinds);
				DungeonsPage.Keep(design, 7);
				DungeonsPage.Keep(design, 7);
				CollectionAssert.AreEqual(new long[] { 7 }, design.KeptSeeds);
				DungeonsPage.Vast(design.Settings, false);
				Assert.AreEqual(0, design.Settings.Areas);
			}
			finally
			{
				Object.DestroyImmediate(design);
			}
		}

		[Test]
		public void AnEntrance_GivesTheDungeonOfItsLand_AndTheNextEntranceAnother()
		{
			DungeonsPage page = Page();
			land = LandOf("Swamp", 0, 77);
			page.TakePlace(new DungeonPlace { HostScene = "Somewhere", SiteId = "5", Name = "Door", Body = body });
			Assert.AreEqual(77L, design.Seed, "the door in the world was drawn for this very dungeon");
			CollectionAssert.Contains(DungeonLands.Of(design.Settings), "Swamp");
			Assert.IsTrue(page.Query<Label>().ToList().Any(l => l.text.Contains("because the entrance stands in the Swamp")));

			SuitePreset before = land.Preset;
			land = LandOf("Desert", 0, 78);
			Assert.IsTrue(DungeonDesignLibrary.TakeLand(design, land, before), "one nobody changed follows its entrance");
			CollectionAssert.Contains(DungeonLands.Of(design.Settings), "Desert");
			Assert.AreEqual(78L, design.Seed);
		}

		[Test]
		public void WhatSomebodyChose_StaysAtAnyEntrance()
		{
			land = LandOf("Swamp", 0, 77);
			DungeonDesignLibrary.Take(design, land.Preset, true);
			design.Settings.SideRooms++;
			long seed = design.Seed;
			Assert.IsFalse(DungeonDesignLibrary.TakeLand(design, LandOf("Desert", 0, 78), land.Preset));
			Assert.AreEqual(seed, design.Seed);
			StringAssert.Contains("Swamp", DungeonLands.Other(design.Settings, "Desert"));
		}

		[Test]
		public void TheShapeAndSizeSomebodyGaveIt_StayWhenItTakesTheLandsKits()
		{
			design.Settings = DungeonPresets.Classic.Make();
			design.Settings.MainRooms = 17;
			design.Settings.Fits = 5f;
			Assert.IsTrue(DungeonDesignLibrary.TakeLand(design, LandOf("Swamp", 0, 77), null));
			Assert.AreEqual(17, design.Settings.MainRooms);
			Assert.AreEqual(5f, design.Settings.Fits);
			Assert.IsTrue(design.Settings.Mix.Any);
		}

		[Test]
		public void TheRealChoice_IsTheOneTheWorldsDoorWasDrawnFor()
		{
			var biome = Make<BiomeTemplate>("Swamp");
			var place = new DungeonPlace { HostScene = "Somewhere", SiteId = "5", Name = "Door", Biome = biome };
			DungeonLandChoice choice = new DungeonPageServices().Choose(place);
			DungeonEntrancePick.Choice door = DungeonEntrancePick.For("Swamp", "Somewhere", "5");
			Assert.AreEqual(door.Preset.Name, choice.Preset.Name);
			Assert.AreEqual(door.Seed, choice.Seed);
			Assert.AreEqual("Swamp", choice.Biome);
			StringAssert.StartsWith("Swamp, because the entrance stands in the Swamp.", choice.Why);
		}

		// ── For whom ──────────────────────────────────────────────────

		[Test]
		public void ResizedDungeons_StillShowTheirPreset()
		{
			DungeonsPage page = Page();
			page.TakePreset(DungeonPresets.Classic);
			design.Settings.Fits = 5f;
			page.Refresh();
			Assert.AreSame(DungeonPresets.Classic, DungeonPresets.Of(design.Settings));
			Assert.AreEqual(1, page.Query<Label>(className: "dungeons-card__words").ToList().Count(l => l.text == "Resized"));
			page.TakePreset(DungeonPresets.Raid);
			Assert.AreEqual(5f, design.Settings.Fits, "another shape is for the same people");
		}

		[Test]
		public void TheRaces_AreListedWithTheirHeight_TheTallestFirst()
		{
			List<RaceTemplate> races = DungeonWho.Races();
			Assert.Greater(races.Count, 100);
			for (int i = 1; i < races.Count; i++)
			{
				Assert.LessOrEqual(DungeonWho.Of(races[i]).Height, DungeonWho.Of(races[i - 1]).Height);
			}
			RaceTemplate taken = null;
			List<DungeonPicker.Entry> entries = DungeonsPage.RaceEntries(races, "Everybody", race => taken = race);
			Assert.AreEqual(races.Count + 1, entries.Count);
			entries[1].Pick();
			Assert.AreSame(races[0], taken);
			StringAssert.EndsWith(" m", entries[1].Name);
			entries[0].Pick();
			Assert.IsNull(taken);
		}

		[Test]
		public void WhenNoRaceCanBeRead_ThePageSaysSo()
		{
			List<DungeonPicker.Entry> entries = DungeonsPage.RaceEntries(new List<RaceTemplate>(), null, race => { });
			Assert.AreEqual(1, entries.Count);
			StringAssert.StartsWith("No races could be read", entries[0].Name);
			Assert.IsNull(entries[0].Pick, "it cannot be chosen");
			DungeonsPage page = Page();
			Label said = page.Query<Label>().ToList().Single(l => l.text == DungeonWho.NoRaces);
			Assert.AreEqual(DisplayStyle.Flex, said.style.display.value);
			services.Races = () => new List<RaceTemplate> { Make<RaceTemplate>("Human") };
			page.Refresh();
			Assert.AreEqual(DisplayStyle.None, said.style.display.value);
		}

		[Test]
		public void MakingItForWhoLivesThere_LeavesNobodyOut()
		{
			var giant = new DungeonGuest("Hill Giant", 5.9f);
			services.Living = d => new List<DungeonGuest> { new DungeonGuest("Human", 1.9f), giant };
			DungeonsPage page = Page();
			Assert.IsTrue(page.Query<Label>().ToList().Any(l => l.text.StartsWith("Hill Giant, 5.9 m")), "the page says who does not fit");
			page.FromWhoLives();
			page.Refresh();
			Assert.GreaterOrEqual(design.Settings.Fits, giant.Height);
			Assert.IsFalse(page.Query<Label>().ToList().Any(l => l.text.StartsWith("Hill Giant, 5.9 m:")));
		}

		// ── Random dungeons ───────────────────────────────────────────

		private RandomDungeonDesign Random(params string[] variants)
		{
			var random = Make<RandomDungeonDesign>("A Random Test");
			random.SceneName = random.DisplayName = random.name;
			random.Variants = variants.Select(name => new RandomDungeonVariant { Name = name, Settings = new DungeonSettings { MainRooms = 6, SideRooms = 2 } }).ToList();
			return random;
		}

		private RaceTemplate Race(string name, float height)
		{
			var race = Make<RaceTemplate>(name);
			race.BodyHeight = height;
			race.HeightRange = Vector2.one;
			return race;
		}

		private static List<string> Words(VisualElement of) => of.Query<Label>().ToList().Select(l => l.text).ToList();

		[Test]
		public void AnAuthoredDungeon_BringsItsPeopleIntoARandomOne()
		{
			design.Races = new List<RaceTemplate> { Race("Ettin", 5f), null, Race("Imp", 0.9f) };
			design.BossRace = Race("Old Ettin", 7f);
			design.Enemies = new List<GameObject> { Thing("A Hound") };
			design.Settings.Fits = 5f;
			RandomDungeonVariant variant = DungeonRandomLibrary.Like(design);
			CollectionAssert.AreEqual(new[] { design.Races[0], design.Races[2] }, variant.Races);
			Assert.AreSame(design.BossRace, variant.BossRace);
			Assert.AreSame(design.Enemies[0], variant.Creatures.Single().Prefab);
			Assert.AreEqual(5f, variant.Settings.Fits);
			variant.Races.Clear();
			variant.Settings.Fits = 0f;
			Assert.AreEqual((3, 5f), (design.Races.Count, design.Settings.Fits), "the authored one keeps its own");
		}

		[Test]
		public void WhoLivesInARandomDungeon_IsShown_ForItAndForEachOfItsDungeons()
		{
			RandomDungeonDesign random = Random("The Pit", "The Tower");
			random.Races.Add(Race("Imp", 0.9f));
			random.BossRace = Race("Archimp", 1.4f);
			random.Variants[0].Races.Add(Race("Moth", 1.1f));
			random.Variants[0].BossRace = Race("Queen Moth", 1.6f);
			services.Races = () => new List<RaceTemplate>(random.Races);
			var view = new DungeonRandomView(Page());
			view.Select(random);
			List<string> words = Words(view);
			foreach (string who in new[] { "Imp, 0.9 m", "Archimp, 1.4 m", "Moth, 1.1 m", "Queen Moth, 1.6 m" })
			{
				Assert.AreEqual(1, words.Count(w => w == who), who);
			}
			Assert.AreEqual("Who lives in it: Moth. The boss: Queen Moth", DungeonRandomView.WhoWords(random, random.Variants[0]));
			Assert.AreEqual("Who lives in it: the design's own", DungeonRandomView.WhoWords(random, random.Variants[1]));
			Assert.IsFalse(words.Contains(DungeonWho.NoRaces));
			Assert.IsTrue(words.Any(w => w.Contains("build its scene again")), "it says when a scene has to be built again");
			services.Races = () => new List<RaceTemplate>();
			view.Refresh();
			CollectionAssert.Contains(Words(view), DungeonWho.NoRaces);
		}

		[Test]
		public void SomebodyWhoFitsNowhere_IsNamed_AndOneIsNotWhoHasARoom()
		{
			var variant = new RandomDungeonVariant { Settings = new DungeonSettings { MainRooms = 6, SideRooms = 2 } };
			variant.Dwellers.Creatures.Add(new RandomDungeonCreature { Race = Race("Person", 1.8f), Height = 1.8f });
			variant.Dwellers.Creatures.Add(new RandomDungeonCreature { Race = Race("Unknown", 0f) });
			variant.Dwellers.Bosses.Add(new RandomDungeonCreature { Race = Race("Colossus", 40f), Height = 40f });
			CollectionAssert.AreEqual(new[] { "Colossus, 40 m: does not fit the boss's room." }, DungeonRandomLibrary.Cramped(variant, 3));
			variant.Dwellers.Creatures.Add(new RandomDungeonCreature { Race = Race("Colossus", 40f), Height = 40f });
			Assert.AreEqual(2, DungeonRandomLibrary.Cramped(variant, 3).Count);
			variant.Dwellers.Bosses.Clear();
			variant.Dwellers.Creatures.RemoveAt(2);
			CollectionAssert.IsEmpty(DungeonRandomLibrary.Cramped(variant, 3));
		}

		[Test]
		public void SomebodyTooLargeForTheDoors_IsNamed_ThoughAHighRoomHoldsThem()
		{
			var variant = new RandomDungeonVariant { Settings = new DungeonSettings { MainRooms = 6, SideRooms = 2 } };
			var giant = new RandomDungeonCreature { Race = Race("Hill Giant", 5f), Height = 5f };
			variant.Dwellers.Creatures.Add(giant);
			string said = DungeonRandomLibrary.Cramped(variant, 3).Single();
			StringAssert.StartsWith("Hill Giant, 5 m: does not fit ", said);
			variant.Settings.Fits = 5f;
			CollectionAssert.IsEmpty(DungeonRandomLibrary.Cramped(variant, 3));
		}

		[Test]
		public void MakeItFit_LeavesNobodyOut()
		{
			List<RaceTemplate> giants = DungeonWho.Races().FindAll(race => DungeonWho.Of(race).Height > 3.5f && DungeonWho.Of(race).Height < 6f);
			Assert.IsNotEmpty(giants, "the project has giants");
			RandomDungeonDesign random = Random("The Low Halls");
			RaceTemplate giant = giants.Find(race =>
			{
				random.Races = new List<RaceTemplate> { race };
				return DungeonRandomLibrary.Cramped(random)[0].Count > 0;
			});
			Assert.IsNotNull(giant, "one of them is a creature of the game and finds no room");
			DungeonsPage page = Page();
			var view = new DungeonRandomView(page);
			view.Select(random);
			Assert.IsTrue(Words(view).Any(w => w.Contains("does not fit")));
			Assert.IsTrue(view.Query<Button>().ToList().Any(b => b.text == "Make it fit"));
			view.MakeItFit(0);
			Assert.Greater(Mathf.Max(random.Variants[0].Settings.Fits, random.Variants[0].Settings.BossFits), 3f);
			CollectionAssert.IsEmpty(DungeonRandomLibrary.Cramped(random)[0]);
			Assert.IsFalse(Words(view).Any(w => w.Contains("does not fit")));
			Assert.IsFalse(view.Query<Button>().ToList().Any(b => b.text == "Make it fit"), "it is not offered where everybody fits");
		}

		[Test]
		public void ThoseWhoLiveThere_AndTheSizeForThem_StayWhenTheSuiteIsReadAgain()
		{
			var before = new RandomDungeonVariant();
			before.Settings.Fits = 5f;
			before.Settings.FitsWide = 6f;
			before.Settings.BossFits = 12f;
			before.Races.Add(Race("Ettin", 5f));
			before.BossRace = Race("Wyrm", 12f);
			var read = new RandomDungeonVariant();
			read.Settings.MainRooms = 13;
			RandomDungeonSuites.Keep(before, read);
			Assert.AreEqual((5f, 6f, 12f, 13), (read.Settings.Fits, read.Settings.FitsWide, read.Settings.BossFits, read.Settings.MainRooms));
			Assert.AreSame(before.Races[0], read.Races.Single());
			Assert.AreSame(before.BossRace, read.BossRace);
		}

		[Test]
		public void MadeForAnEntrance_ItSaysWhichOne_AndNothingIsLostWhenItCannotBe()
		{
			RandomDungeonDesign random = Random("The Pit", "The Tower");
			var view = new DungeonRandomView(Page());
			view.Select(random);
			Assert.IsTrue(view.Query<Button>().ToList().Any(b => b.text == "Make it for one entrance…"));
			var biome = Make<BiomeTemplate>("Swamp");
			string problem = DungeonRandomLibrary.ForEntrance(random, new DungeonPlace { HostScene = "Somewhere", SiteId = "5", Name = "Door", Body = body, Biome = biome }, new List<string>());
			if (problem != null)
			{
				// The kits are made on each machine: without them it stays what it was.
				Assert.AreEqual((2, true), (random.Variants.Count, string.IsNullOrEmpty(random.HostScene)), problem);
				random.HostScene = "Somewhere";
				random.HostSite = "5";
				random.SuiteBiome = "Swamp";
			}
			Assert.AreEqual(("Somewhere", "5", "Swamp"), (random.HostScene, random.HostSite, random.SuiteBiome));
			view.Refresh();
			Assert.IsTrue(Words(view).Any(w => w.StartsWith("The dungeon behind an entrance in Somewhere: the one of Swamp")));
			Assert.IsTrue(view.Query<Button>().ToList().Any(b => b.text == "Any of the land's"));
			random.SuiteBiome = "No such land";
			Assert.IsNotNull(DungeonRandomLibrary.LetGo(random, new List<string>()));
			Assert.AreEqual(("Somewhere", "5"), (random.HostScene, random.HostSite), "it could not, so it is as it was");
		}

		[Test]
		public void OnlyWhoLivesThereAndTheSize_AskForANewScene()
		{
			RandomDungeonDesign random = Random("The Pit");
			string mark = DungeonRandomLibrary.Mark(random);
			random.Seed++;
			random.Variants[0].Settings.SideRooms++;
			random.Variants[0].Weight = 2f;
			Assert.AreEqual(mark, DungeonRandomLibrary.Mark(random), "a design is read as it is when it is played");
			random.Variants[0].Settings.BossFits = 9f;
			string sized = DungeonRandomLibrary.Mark(random);
			Assert.AreNotEqual(mark, sized);
			random.Variants[0].Races.Add(Race("Moth", 1.1f));
			string lived = DungeonRandomLibrary.Mark(random);
			Assert.AreNotEqual(sized, lived);
			random.Races.Add(Race("Imp", 0.9f));
			Assert.AreNotEqual(lived, DungeonRandomLibrary.Mark(random));
		}

		// ── What rooms were for ───────────────────────────────────────

		[Test]
		public void AUse_IsTakenAwayHoweverOftenItWasNamed()
		{
			var settings = new DungeonSettings();
			DungeonsPage.ToggleUse(settings, "Crypt");
			CollectionAssert.AreEqual(new[] { "Crypt" }, settings.Uses);
			settings.Uses.Add("Crypt");
			DungeonsPage.ToggleUse(settings, "Crypt");
			CollectionAssert.IsEmpty(settings.Uses);
		}

		// ── The kit gallery ───────────────────────────────────────────

		[Test]
		public void TheGallery_ListsYourOwnFirst_ThenTheLands_ThenThoseForAny()
		{
			string mine = KitRecipe.AddressOf("My Crypt"), shapes = KitRecipe.AddressOf("Base Cave");
			List<string> all = DungeonKitView.Find(null, new[] { shapes, mine });
			Assert.AreEqual(KitRecipes.All.Count + 2, all.Count);
			Assert.AreEqual((mine, shapes), (all[0], all[all.Count - 1]));
			Assert.IsNotNull(DungeonKitBook.BiomeOf(all[1]));
			string any = KitRecipe.AddressOf("Lava Cave");
			Assert.IsNull(DungeonKitBook.BiomeOf(any), "the words it is found by are no land");
			Assert.AreEqual(("Any land, cave", "Your own", "The shapes the others share"), (DungeonKitBook.LandWords(any), DungeonKitBook.LandWords(mine), DungeonKitBook.LandWords(shapes)));
			CollectionAssert.Contains(DungeonKitView.Find("volcan cave", new string[0]), any);
		}

		[Test]
		public void YourOwnPrefab_StandsBesideTheOthers_AndCanBeTakenOutAgain()
		{
			var kit = Make<DungeonKit>("Kit");
			GameObject first = Thing("First"), mine = Thing("Mine");
			kit.Slots.Add(new DungeonKitSlot { Role = DungeonRole.Wall, Pieces = new List<DungeonKitPiece> { new DungeonKitPiece { Prefab = first, Weight = 0.5f } } });
			int at = DungeonKitSlots.Put(kit, DungeonRole.Wall, mine);
			Assert.AreEqual(1, at);
			Assert.AreSame(mine, kit.Prefab((int)DungeonRole.Wall, at));
			Assert.AreEqual(0.5f, kit.Weight(DungeonRole.Wall, at), "as often as the others");
			DungeonKitSlots.Only(kit, DungeonRole.Wall, at);
			Assert.AreEqual(0f, kit.Weight(DungeonRole.Wall, 0));
			DungeonKitSlots.Remove(kit, DungeonRole.Wall, at);
			Assert.AreEqual(1, kit.Variants((int)DungeonRole.Wall));
		}

		[Test]
		public void AKitMadeFromAnother_GoesBackToItsPieces_WhenYoursIsTakenOut()
		{
			var under = Make<DungeonKit>("Under");
			GameObject first = Thing("First"), mine = Thing("Mine");
			under.Slots.Add(new DungeonKitSlot { Role = DungeonRole.Wall, Pieces = new List<DungeonKitPiece> { new DungeonKitPiece { Prefab = first } } });
			var kit = Make<DungeonKit>("Kit");
			kit.Base = under;
			int at = DungeonKitSlots.Put(kit, DungeonRole.Wall, mine);
			Assert.AreEqual(2, kit.Variants((int)DungeonRole.Wall), "the pieces it had stay");
			Assert.AreEqual(1, under.Variants((int)DungeonRole.Wall), "the other kit is not touched");
			DungeonKitSlots.Remove(kit, DungeonRole.Wall, at);
			Assert.IsEmpty(kit.Slots);
			Assert.AreSame(first, kit.Prefab((int)DungeonRole.Wall, 0));
		}

		[Test]
		public void EveryPieceOfAKit_HasARowWithANameAndALine()
		{
			List<DungeonKitSlots.Row> rows = DungeonKitSlots.Rows(Make<DungeonKit>("Kit"));
			foreach (DungeonKitSlots.Row row in rows)
			{
				Assert.IsNotEmpty(row.Name);
				Assert.IsNotEmpty(row.About, row.Name);
			}
			foreach (DungeonRole role in System.Enum.GetValues(typeof(DungeonRole)))
			{
				if (role != DungeonRole.Count && role != DungeonRole.Furnishing)
				{
					Assert.AreEqual(1, rows.Count(row => row.Role == role), role.ToString());
				}
			}
			Assert.Less(DungeonKitSlots.Rows(Make<DungeonKit>("Other"), "door").Count, rows.Count);
		}

		[Test]
		public void EveryPartOfThePage_CanBeShown()
		{
			DungeonsPage page = Page();
			foreach (DungeonsPart part in System.Enum.GetValues(typeof(DungeonsPart)))
			{
				page.ShowPart(part);
				Assert.AreEqual(part, page.PartShown);
			}
			page.ShowPart(DungeonsPart.Mine);
		}

		// ── A new dungeon in one press ────────────────────────────────

		private DungeonPlace Door(string name) => new DungeonPlace { HostScene = "Somewhere", SiteId = name, Name = name, Body = body };

		[Test]
		public void OnePress_MakesTheDesign_AtTheFirstOpenEntranceOfItsLand_AndBuildsIt()
		{
			DungeonPlace other = Door("Wrong land"), taken = Door("Taken"), open = Door("Free");
			taken.LeadsTo = "Elsewhere";
			services.Entrances = () => new List<DungeonPlace> { other, taken, open };
			services.Choose = p => p == other ? LandOf("Desert", 0, 0) : LandOf("Swamp", 1, 77);
			services.Presets = land => BiomeSuites.Find(land).Presets;
			DungeonDesign built = null;
			services.Build = (d, p) =>
			{
				built = d;
				return new DungeonBuildOutcome { Success = true };
			};
			DungeonsPage page = Page();
			page.ShowPart(DungeonsPart.Start);
			var start = page.Q<DungeonStartView>();
			start.Choose(BiomeSuites.Find("Swamp"));
			SuitePreset preset = BiomeSuites.Find("Swamp").Presets[0];
			Assert.AreEqual((preset.Name, preset.Settings.Style, preset.Size), (start.Wish.Preset.Name, start.Wish.Style, start.Wish.Size), "all of it is chosen already");
			start.Change(wish => wish.Style = DungeonStyle.Vault);
			page.Make(start.Wish, true, Folder);
			Assert.IsNotNull(built);
			Assert.AreSame(built, page.Design);
			Assert.AreEqual(("Somewhere", "Free", DungeonStyle.Vault), (built.HostScene, built.HostSite, built.Settings.Style));
			Assert.AreEqual("The Frozen Test", built.DisplayName);
			Assert.AreEqual(DungeonsPart.Mine, page.PartShown);
			Assert.IsTrue(page.Query<Label>().ToList().Any(l => l.text.Contains("is made and built") && l.text.Contains("Free in Somewhere")));
		}

		[Test]
		public void WithNoEntranceInItsLand_ItGetsAPlaceOnAPlanet()
		{
			BiomeTemplate swamp = Make<BiomeTemplate>("Swamp"), desert = Make<BiomeTemplate>("Desert");
			services.Free = (b, la, lo, h) => new DungeonPlace { Body = b, Latitude = la, Longitude = lo, Biome = la > 20 ? swamp : desert };
			DungeonPlace found = DungeonMaker.FindPlace("Swamp", services, services.Entrances(), out string why);
			Assert.AreEqual((swamp, true), (found.Biome, found.IsFree));
			StringAssert.Contains("Testworld", why);
			Assert.IsNotNull(DungeonMaker.FindPlace("Forest", services, services.Entrances(), out why), "a land that is nowhere still gets its dungeon");
			StringAssert.Contains("No planet has that land", why);
		}

		[Test]
		public void MadeForARace_ItHoldsThem_AndNobodyElseLivesThere()
		{
			RaceTemplate giant = Race("Giant", 6f);
			DungeonWish wish = DungeonWish.Of("Swamp", BiomeSuites.Find("Swamp").Presets[0]);
			wish.Race = giant;
			wish.Size = DungeonSize.Small;
			DungeonDesign one = DungeonMaker.Make(wish, services, new List<string>(), Folder);
			CollectionAssert.AreEqual(new[] { giant }, one.Races);
			Assert.IsTrue(DungeonSizes.IsFor(one.Settings, DungeonWho.Of(giant)));
			Assert.AreEqual(wish.Settings().MainRooms, one.Settings.MainRooms);
		}

		// ── Rooms ─────────────────────────────────────────────────────

		[Test]
		public void ARoom_IsLeftOutOfADungeon_AndUndoBringsItBack()
		{
			services.ProjectRooms = () => new List<string>();
			DungeonsPage page = Page();
			page.ShowPart(DungeonsPart.Rooms);
			var rooms = page.Q<DungeonRoomView>();
			Assert.AreEqual(RoomLibrary.Shared.All.Count, rooms.Shown.Count);
			rooms.Choose(rooms.Shown[2]);
			string name = rooms.Chosen.Name;
			rooms.SetTimes(0f);
			Assert.AreEqual(0f, RoomBook.Times(design.Settings, name));
			Assert.AreEqual((name, 0f), (rooms.Chosen.Name, rooms.Chosen.Times));
			Undo.PerformUndo();
			Assert.AreEqual(1f, RoomBook.Times(design.Settings, name));
			rooms.Filter(RoomRole.Boss, null);
			Assert.IsTrue(rooms.Shown.Count > 0 && rooms.Shown.All(room => room.Draft.Roles.Contains(RoomRole.Boss)));
		}

		[Test]
		public void ARoomOnesOwn_IsDrawn_UndoneStepByStep_AndSaved()
		{
			var project = new List<string>();
			services.ProjectRooms = () => project;
			services.SaveRoom = text => RoomBook.Give(project, text);
			services.RemoveRoom = name => RoomBook.Take(project, name);
			services.Ask = (title, words, yes) => true;
			DungeonsPage page = Page();
			page.ShowPart(DungeonsPart.Rooms);
			var rooms = page.Q<DungeonRoomView>();
			rooms.Draw(RoomDraft.Plain(), null);
			RoomDesigner table = rooms.Designer;
			table.Change("Name", room => room.Name = "Test hall");
			table.Take(RoomTool.Water);
			table.Canvas.Press(3, 3);
			table.Canvas.Press(4, 3);
			Assert.AreEqual(('~', '~'), (table.Room[0, 3, 3], table.Room[0, 4, 3]));
			Undo.PerformUndo();
			table.Undone();
			Assert.AreEqual(('~', '.'), (table.Room[0, 3, 3], table.Room[0, 4, 3]));
			table.Save(false);
			Assert.AreEqual(0, project.Count);
			Assert.IsNotNull(RoomBook.Own(design.Settings, "Test hall"));
			Assert.AreEqual((RoomSource.Dungeon, "Test hall"), (rooms.Chosen.Source, rooms.Chosen.Name));
			// The same again under another name, for every dungeon.
			rooms.Draw(rooms.Chosen.Draft, rooms.Chosen);
			rooms.Designer.Change("Name", room => room.Name = "Better hall");
			rooms.Designer.Save(true);
			Assert.AreEqual("Better hall", RoomBook.NameOf(project.Single()));
			Assert.IsNull(RoomBook.Own(design.Settings, "Test hall"));
			Assert.IsNotNull(RoomBook.Own(design.Settings, "Better hall"));
		}

		// ── Changed by hand ───────────────────────────────────────────

		[Test]
		public void WhatABuildWouldLose_IsNotLost_WithoutAsking()
		{
			int built = 0, asked = 0;
			bool answer = false;
			string loses = "Its rooms are not laid out as when you changed it by hand.";
			services.Build = (d, p) =>
			{
				built++;
				return new DungeonBuildOutcome { Problem = "not in a test" };
			};
			services.Ask = (title, words, yes) =>
			{
				asked++;
				Assert.AreEqual(loses, words);
				return answer;
			};
			services.Tools = new DungeonKitTools { IsByHand = d => true, Loses = d => loses };
			DungeonsPage page = Page();
			page.TakePlace(new DungeonPlace { HostScene = "Somewhere", SiteId = "5", Name = "Door", Body = body });
			page.Refresh();
			page.Build();
			Assert.AreEqual((1, 0), (asked, built));
			answer = true;
			page.Build();
			Assert.AreEqual((2, 1), (asked, built));
			loses = null;
			page.Build();
			Assert.AreEqual((2, 2), (asked, built), "one that keeps all its changes is built without a question");
		}

		[Test]
		public void PiecesNotMadeOnThisMachine_AreSaidOverEveryPart()
		{
			var missing = new List<string> { "Swamp - Built", "Swamp - Cave" };
			services.Tools = new DungeonKitTools { Missing = () => missing };
			DungeonsPage page = Page();
			Label said = page.Query<Label>().ToList().Single(l => l.text == DungeonPageServices.MissingWords(2));
			Assert.AreEqual(DisplayStyle.Flex, said.parent.style.display.value);
			missing.Clear();
			page.LookForPieces();
			Assert.AreEqual(DisplayStyle.None, said.parent.style.display.value);
		}
	}
}
