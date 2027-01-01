#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Dungeons that are made as they are entered: the designs on the left, one of the dungeons the chosen design can turn into
	/// in the middle, and what it can be, how often it changes and who lives there on the right.
	/// </summary>
	public sealed class DungeonRandomView : VisualElement
	{
		private const string SelectedKey = "FishMMO.Dungeons.Random";
		private const float RowHeight = 44f;
		private const int SeedsToTry = 100;

		private readonly DungeonsPage page;
		private readonly ListView list;
		private readonly ScrollView controls;
		private readonly DungeonMapView map;
		private readonly DungeonBuildingView solid;
		private readonly Button mapTab, solidTab, kitsTab, buildButton;
		private readonly List<Button> needsOne = new List<Button>();
		private readonly Label line, sub;
		private TextField seedField, keepName;
		/// <summary>The designs' files, in the order of the list: the designs themselves may be unloaded when a scene is opened.</summary>
		private List<string> listed = new List<string>();
		private RandomDungeonDesign shown;
		private string shownPath;
		private RandomDungeon dungeon;
		private ulong fresh = 1;
		/// <summary>The seed somebody typed in, of a run they were in; null for one that this page picks.</summary>
		private ulong? wanted;
		private bool inside, solidStale = true;
		/// <summary>Who finds no room in each variant, and the design it was worked out for.</summary>
		private List<string>[] cramped = Array.Empty<List<string>>();
		private string crampedFor;
		/// <summary>The variants whose people are being looked at, by name.</summary>
		private readonly HashSet<string> open = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The design shown, or null; one that was unloaded is loaded again.</summary>
		private RandomDungeonDesign design
		{
			get => shown = shown != null || string.IsNullOrEmpty(shownPath) ? shown : AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(shownPath);
			set
			{
				shown = value;
				shownPath = value != null ? AssetDatabase.GetAssetPath(value) : null;
				DungeonKeep.Hold(this, value);
			}
		}

		/// <summary>The design shown, for tests.</summary>
		internal RandomDungeonDesign Design => design;
		internal RandomDungeon Dungeon => dungeon;

		public DungeonRandomView(DungeonsPage page)
		{
			this.page = page;
			AddToClassList("dungeons-columns");

			VisualElement left = Box(this, "dungeons-left");
			Button land = Press(left, "New from a land…", "A random dungeon that turns into any of a land's ready-made ones.", null);
			land.AddToClassList("dungeons-new");
			land.AddToClassList("dungeons-go");
			land.clicked += () => DungeonPicker.Show(land.worldBound, "Lands", LandEntries());
			Button own = Press(left, "New, by hand", "An empty one: you choose which dungeons it can turn into.", () => New(null));
			own.AddToClassList("dungeons-new");
			Button doors = Press(left, "For a world scene's entrances…", "Gives every dungeon entrance of a world scene a random dungeon that suits the land it stands in and begins as its door looks. Entrances that lead somewhere made by hand are left alone.", null);
			doors.AddToClassList("dungeons-new");
			doors.clicked += () => DungeonPicker.Show(doors.worldBound, "World scenes", SceneEntries());
			list = Rows(left, RowHeight, () =>
			{
				var row = new VisualElement();
				row.AddToClassList("dungeons-item");
				Text(row, string.Empty, "dungeons-item__name");
				Text(row, string.Empty, "dungeons-item__place");
				return row;
			}, (row, index) =>
			{
				RandomDungeonDesign one = At(index);
				row.Q<Label>(className: "dungeons-item__name").text = one != null ? DungeonRandomLibrary.Title(one) : "Missing";
				row.Q<Label>(className: "dungeons-item__place").text = one == null ? string.Empty
					: !string.IsNullOrEmpty(one.HostScene) ? "Behind an entrance in " + one.HostScene
					: string.IsNullOrEmpty(one.SuiteBiome) ? $"By hand, {one.Variants.Count} {DungeonFacts.Plural(one.Variants.Count, "dungeon")}" : "Any of " + DungeonKitBook.Spaced(one.SuiteBiome);
			});
			list.selectionChanged += _ =>
			{
				if (list.selectedIndex >= 0 && list.selectedIndex < listed.Count)
				{
					Select(At(list.selectedIndex));
				}
			};

			VisualElement middle = Box(this, "dungeons-middle");
			VisualElement bar = Box(middle, "dungeons-tabs");
			mapTab = Tab(bar, "Map", "The floors, drawn flat.", () => Look(false));
			solidTab = Tab(bar, "3D", "Built from the real pieces. Drag to turn it.", () => Look(true));
			kitsTab = Tab(bar, "Kits in colour", "Colours each room by the kit it is built from.", () =>
			{
				map.ByKit = !map.ByKit;
				kitsTab.EnableInClassList("dungeons-tab--on", map.ByKit);
			});
			Box(bar, "dungeons-tabs__space");
			needsOne.Add(Press(bar, "Another one", "Shows another of the dungeons it can turn into.", Another));
			needsOne.Add(Press(bar, $"Try {SeedsToTry} seeds", "Makes a hundred of its dungeons and says whether every one can be finished.", TrySeeds));
			needsOne.Add(Press(bar, "Weigh it", "Stands it up for a moment and says how much memory it takes, on a player's machine and on the server. Takes some seconds.", Weigh));
			needsOne.Add(Press(bar, "Look in the Scene view", "Stands it in the open scene. It is never saved.", ShowInScene));
			needsOne.Add(Press(bar, "Film it", "Flies through this one, and makes a film of it if you like.", () =>
			{
				RandomDungeon one = dungeon;
				List<DungeonKit> kits = design.Variants[one.Variant].Kits;
				page.Film(DungeonRandomLibrary.Title(design), () => new DungeonPreview(one.Plan, kits, one.Build));
			}));
			Button keep = Press(bar, "Make this a scene", "Keeps the dungeon shown: it gets a design and a scene of its own, to be changed as you like and played as it is.", Keep);
			keep.AddToClassList("dungeons-go");
			needsOne.Add(keep);
			buildButton = Press(bar, "Build its scene", "Makes the small scene its runs happen in, and everything entrances and the server need.", Build);
			buildButton.AddToClassList("dungeons-go");
			needsOne.Add(buildButton);
			map = new DungeonMapView();
			middle.Add(map);
			solid = new DungeonBuildingView();
			middle.Add(solid);
			Hide(solid);
			VisualElement result = Box(middle, "dungeons-result");
			line = Text(result, string.Empty, "dungeons-result__line");
			sub = Text(result, string.Empty, "dungeons-small");
			controls = Scroll(this, "dungeons-right");

			RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += OnUndo);
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed -= OnUndo;
				Save();
			});
			Refresh();
		}

		private static Button Tab(VisualElement parent, string words, string tip, Action pressed)
		{
			Button tab = Press(parent, words, tip, pressed);
			tab.AddToClassList("dungeons-tab");
			return tab;
		}

		/// <summary>Reads the designs again.</summary>
		public void Refresh()
		{
			List<RandomDungeonDesign> all = DungeonRandomLibrary.All();
			if (design == null)
			{
				var last = AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(AssetDatabase.GUIDToAssetPath(SessionState.GetString(SelectedKey, string.Empty)));
				design = last != null ? last : all.Count > 0 ? all[0] : null;
			}
			listed = all.ConvertAll(AssetDatabase.GetAssetPath);
			Fill(list, listed, all.IndexOf(design));
			RefreshControls();
			Plan();
		}

		private RandomDungeonDesign At(int index) => index >= 0 && index < listed.Count ? AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(listed[index]) : null;

		public void Select(RandomDungeonDesign chosen)
		{
			Save();
			wanted = design == chosen ? wanted : null;
			design = chosen;
			SessionState.SetString(SelectedKey, design != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(design)) : string.Empty);
			Refresh();
		}

		private void OnUndo()
		{
			RefreshControls();
			Plan();
		}

		private List<DungeonPicker.Entry> LandEntries()
		{
			var entries = new List<DungeonPicker.Entry>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				string biome = suite.Biome;
				entries.Add(new DungeonPicker.Entry(null, DungeonKitBook.Spaced(biome), () => New(biome)));
			}
			return entries;
		}

		private List<DungeonPicker.Entry> SceneEntries()
		{
			var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
			foreach (DungeonPlace place in DungeonPlaces.Entrances())
			{
				if (!string.IsNullOrEmpty(place.HostScene))
				{
					counts.TryGetValue(place.HostScene, out int count);
					counts[place.HostScene] = count + 1;
				}
			}
			var entries = new List<DungeonPicker.Entry>();
			foreach (KeyValuePair<string, int> each in counts)
			{
				string scene = each.Key;
				entries.Add(new DungeonPicker.Entry(null, $"{scene}, {each.Value} {DungeonFacts.Plural(each.Value, "entrance")}", () => OpenAll(scene)));
			}
			return entries;
		}

		/// <summary>Every entrance of a world scene gets its dungeon.</summary>
		private void OpenAll(string scene)
		{
			if (!page.Services.Ask("Dungeons for " + scene, $"Every dungeon entrance of {scene} that has no dungeon made by hand gets a random one, with its scene. One it already has is built again. Each takes between a few seconds and a minute and a half.", "Make them"))
			{
				return;
			}
			Save();
			if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				return;
			}
			var report = new List<string>();
			bool fine;
			try
			{
				fine = RandomDungeonEntrances.Open(new[] { scene }, 0, report, (name, share) => !EditorUtility.DisplayCancelableProgressBar("Dungeons for " + scene, name, share));
				EditorUtility.DisplayProgressBar("Dungeons for " + scene, "Telling the servers…", 0.95f);
				FishMMO.Shared.WorldDesign.NetworkedSceneFinish.FinishCut(report);
				if (!WorldSceneDetailsCacheBuilder.Rebuild())
				{
					fine = false;
					report.Add("The world scene details could not be read again. The servers do not know these dungeons until they are.");
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			Refresh();
			page.Say(fine ? "dungeons-notice--good" : "dungeons-notice--bad", fine ? $"Every dungeon entrance of {scene} leads to a dungeon." : $"Not every dungeon entrance of {scene} leads to a dungeon.", DungeonKitBook.Plain(report));
		}

		private void New(string biome)
		{
			var notes = new List<string>();
			Select(DungeonRandomLibrary.Create(biome, notes));
			if (notes.Count > 0)
			{
				page.Say("dungeons-notice--bad", "It is made, and not everything could be filled in:", DungeonKitBook.Plain(notes));
			}
		}

		/// <summary>Changes the design as one step that can be undone.</summary>
		private void Change(string what, Action<RandomDungeonDesign> edit, bool plan = true, bool rebuild = true)
		{
			if (design == null)
			{
				return;
			}
			Undo.RecordObject(design, what);
			edit(design);
			EditorUtility.SetDirty(design);
			if (rebuild)
			{
				RefreshControls();
			}
			if (plan)
			{
				Plan();
			}
			list.RefreshItems();
		}

		internal void Save()
		{
			if (design != null)
			{
				AssetDatabase.SaveAssetIfDirty(design);
			}
		}

		// ── One of its dungeons ───────────────────────────────────────

		/// <summary>The seed shown: what the design's rule gives now.</summary>
		public static ulong SeedShown(RandomDungeonDesign design, DateTime utcNow, ulong fresh) => RandomDungeonSeed.Pick(design.Changes, design.Own, utcNow, fresh);

		private void Plan()
		{
			dungeon = null;
			solidStale = true;
			string problem = null;
			if (design == null)
			{
				problem = "Press \"New from a land…\" to make one.";
			}
			else
			{
				List<string> wrong = RandomDungeonCheck.Problems(design);
				try
				{
					dungeon = wrong.Count == 0 ? RandomDungeonCheck.Plan(design, wanted ?? SeedShown(design, DateTime.UtcNow, fresh)) : null;
					problem = dungeon == null ? design.Variants.Count == 0 ? "It has no dungeons to turn into yet. Add some on the right." : string.Join("\n", wrong) : null;
				}
				catch (InvalidOperationException e)
				{
					problem = "No dungeon came of this one. Press \"Another one\". " + e.Message;
				}
			}
			foreach (Button button in needsOne)
			{
				button.SetEnabled(dungeon != null);
			}
			ShowSeed();
			Show(kitsTab, !inside);
			if (dungeon == null)
			{
				map.ShowNothing(problem);
				solid.ShowNothing(problem);
				line.text = string.Empty;
				sub.text = string.Empty;
				return;
			}
			var facts = new DungeonFacts(dungeon.Plan);
			map.Show(new DungeonMapModel(dungeon.Plan), facts.Tour, false);
			map.ShowWhole();
			List<string> faults = RandomDungeonCheck.Wrong(dungeon);
			line.text = faults.Count == 0 ? "Checked: it can be finished, from the entrance to the boss and back" : string.Join(" ", faults);
			line.EnableInClassList("dungeons-result__line--good", faults.Count == 0);
			line.EnableInClassList("dungeons-result__line--bad", faults.Count > 0);
			var words = new List<string> { "This one is: " + design.Variants[dungeon.Variant].Name };
			foreach ((string number, string name) in facts.Numbers())
			{
				words.Add($"{number} {name}");
			}
			sub.text = string.Join(", ", words);
			if (inside)
			{
				StandSolid();
			}
		}

		private void Look(bool threeD)
		{
			inside = threeD;
			mapTab.EnableInClassList("dungeons-tab--on", !inside);
			solidTab.EnableInClassList("dungeons-tab--on", inside);
			Show(map, !inside);
			Show(solid, inside);
			Show(kitsTab, !inside);
			if (inside)
			{
				StandSolid();
			}
		}

		private void StandSolid()
		{
			if (dungeon != null && solidStale)
			{
				solidStale = false;
				solid.Show(new DungeonPreview(dungeon.Plan, design.Variants[dungeon.Variant].Kits, dungeon.Build), false);
			}
		}

		private void Another()
		{
			wanted = null;
			fresh = (ulong)DungeonDesignLibrary.RandomSeed((long)fresh);
			if (design.Changes == RandomDungeonSeedRule.EveryRun)
			{
				Plan();
				return;
			}
			// The same all day, or for good: only another number of its own changes it.
			Change("Another random dungeon", d => d.Seed = fresh);
		}

		private void ShowInScene()
		{
			new DungeonPreview(dungeon.Plan, design.Variants[dungeon.Variant].Kits, dungeon.Build).ShowInScene();
			page.Say(null, "It stands in the open scene until you take it away, and is never saved with it.", null, "Take it away", page.TakeAway);
		}

		private void Weigh()
		{
			DungeonMemory memory;
			try
			{
				EditorUtility.DisplayProgressBar("Memory", "Standing it up…", 0.4f);
				memory = DungeonMemory.Of(design, dungeon);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			bool good = memory.Fits;
			var notes = new List<string>(memory.Lines());
			if (!good)
			{
				notes.Add($"It should be no more than {DungeonMemory.MostOfPlayer:0} MB for a player and {DungeonMemory.MostOfServer:0} MB for the server: fewer great areas, fewer kits or a smaller grid bring it down.");
			}
			page.Say(good ? "dungeons-notice--good" : "dungeons-notice--bad", memory.Words, notes);
		}

		private void TrySeeds()
		{
			RandomDungeonReport report;
			try
			{
				report = RandomDungeonCheck.Seeds(design, SeedsToTry, fresh, done => !EditorUtility.DisplayCancelableProgressBar("Random dungeons", "Making one after another…", done));
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			var notes = new List<string>(DungeonKitBook.Plain(report.Problems));
			for (int i = 0; i < design.Variants.Count && report.ByVariant.Length == design.Variants.Count; i++)
			{
				notes.Add($"{design.Variants[i].Name}: {report.ByVariant[i]} of {report.Seeds}");
			}
			page.Say(report.Ok ? "dungeons-notice--good" : "dungeons-notice--bad", report.Ok
				? $"All {report.Seeds} can be finished. Making one takes {report.MedianMilliseconds:0} ms, {report.WorstMilliseconds:0} ms at worst."
				: $"{report.Failed} of {report.Seeds} cannot be finished.", notes);
		}

		private void Build()
		{
			Save();
			string path = AssetDatabase.GetAssetPath(design), name = DungeonRandomLibrary.Title(design);
			RandomDungeonBuildResult result;
			try
			{
				EditorUtility.DisplayProgressBar("Building " + name, "Making its scene…", 0.4f);
				result = RandomDungeonBuilder.Build(design);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			// The scenes that were opened may have unloaded it.
			design = AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(path);
			if (result.Success && design != null)
			{
				DungeonRandomLibrary.Remember(design);
			}
			Refresh();
			if (result.Success)
			{
				page.Say("dungeons-notice--good", $"{name} is ready. Let an entrance lead to \"{design.SceneName}\", or find it in the dungeon finder.", DungeonKitBook.Plain(result.Notes));
			}
			else
			{
				page.Say("dungeons-notice--bad", "It was not built: " + DungeonKitBook.Plain(result.Problem), DungeonKitBook.Plain(result.Notes));
			}
		}

		// ── What it is ────────────────────────────────────────────────

		private void RefreshControls()
		{
			mapTab.EnableInClassList("dungeons-tab--on", !inside);
			solidTab.EnableInClassList("dungeons-tab--on", inside);
			controls.Clear();
			if (design == null)
			{
				Text(controls, "A random dungeon is made anew when players enter it. You choose what it can be; the server picks one, and everybody in the group sees the same.", "dungeons-help");
				return;
			}
			if (DungeonRandomLibrary.IsStale(design))
			{
				Text(controls, "Who lives here, or its size, was changed after its scene was built. Press \"Build its scene\" again before anybody plays it.", "dungeons-small").AddToClassList("dungeons-small--warn");
			}
			LookForRoom();
			NameControls(Section(controls, "1 Name"));
			KeepControls(Section(controls, "2 The one shown"));
			ChangeControls(Section(controls, "3 How often it changes"));
			VariantControls(Section(controls, "4 What it can turn into"));
			VisualElement who = Section(controls, "5 Who lives there");
			Text(who, "Used by every dungeon above that has nobody of its own. After you change who lives here, or for what size a dungeon is made, build its scene again: the server only knows what was built.", "dungeons-small");
			RaceList(who, d => d.Races, "No one chosen: whoever the kits are the home of.");
			BossRace(who, d => d.BossRace, (d, race) => d.BossRace = race, "The same as the others.");
			Text(who, "Single creatures. With none, the game's usual ones of these races.", "dungeons-small");
			WhoList(who, "Enemies", d => d.Creatures);
			WhoList(who, "Strong enemies", d => d.Champions);
			WhoList(who, "Bosses", d => d.Bosses);
			Press(controls, "Delete this design…", null, Delete).AddToClassList("dungeons-delete");
		}

		private void NameControls(VisualElement section)
		{
			var name = new TextField("Name") { isDelayed = true, value = design.DisplayName, tooltip = "What players see. Until it is built, its scene takes this name too." };
			name.RegisterValueChangedCallback(evt => Change("Name random dungeon", d =>
			{
				d.DisplayName = evt.newValue.Trim();
				if (!File.Exists(ScenePath(d)) && d.DisplayName.Length > 0)
				{
					d.SceneName = DungeonDesignLibrary.FileName(d.DisplayName);
				}
			}));
			section.Add(name);
			var about = new TextField { multiline = true, isDelayed = true, value = design.Description, tooltip = "Shown to players at the entrance." };
			about.style.whiteSpace = WhiteSpace.Normal;
			about.style.minHeight = 40f;
			about.RegisterValueChangedCallback(evt => Change("Describe random dungeon", d => d.Description = evt.newValue, false));
			section.Add(about);
			string scene = ScenePath(design);
			if (File.Exists(scene))
			{
				Press(section, "Open its scene", null, () =>
				{
					if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
					{
						EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
					}
				});
			}
		}

		// ── Keeping one ───────────────────────────────────────────────

		private void KeepControls(VisualElement section)
		{
			seedField = new TextField("Its seed") { isDelayed = true, tooltip = "Type or paste the seed of a run you liked to see that dungeon. In the game, \"/gm dungeon\" tells a game master the seed of the one they are in; the server's log has it too." };
			seedField.RegisterValueChangedCallback(evt =>
			{
				if (!Want(evt.newValue))
				{
					page.Say("dungeons-notice--bad", "A seed is a whole number, such as 48151623.", null);
					ShowSeed();
				}
			});
			section.Add(seedField);
			keepName = new TextField("Name") { value = string.Empty, tooltip = "What it is called as a dungeon of its own. Left empty it takes this one's name and the end of the seed." };
			section.Add(keepName);
			Button keep = Press(section, "Make this a scene", "Keeps the dungeon shown: it gets a design and a scene of its own.", Keep);
			keep.AddToClassList("dungeons-go");
			Text(section, "It stays as it is now, whatever becomes of this random dungeon. You find it under \"My dungeons\".", "dungeons-small");
			ShowSeed();
		}

		/// <summary>Shows the dungeon of a seed somebody typed in. Returns whether it is one.</summary>
		public bool Want(string typed)
		{
			if (!ulong.TryParse((typed ?? string.Empty).Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out ulong seed))
			{
				return false;
			}
			wanted = seed;
			Plan();
			return true;
		}

		private void ShowSeed() => seedField?.SetValueWithoutNotify(dungeon != null ? dungeon.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);

		private void Keep()
		{
			if (dungeon == null)
			{
				return;
			}
			Save();
			page.Keep(design, dungeon, keepName?.value);
		}

		private static string ScenePath(RandomDungeonDesign design)
			=> FishMMO.Shared.WorldDesign.SceneWorldSystems.ScenePath(design.SceneName) ?? string.Empty;

		private void ChangeControls(VisualElement section)
		{
			var rules = new List<RandomDungeonSeedRule> { RandomDungeonSeedRule.EveryRun, RandomDungeonSeedRule.Daily, RandomDungeonSeedRule.Fixed };
			var rule = new PopupField<RandomDungeonSeedRule>("A new one", rules, design.Changes, DungeonRandomLibrary.RuleWords, DungeonRandomLibrary.RuleWords);
			rule.RegisterValueChangedCallback(evt => Change("How often it changes", d => d.Changes = evt.newValue));
			section.Add(rule);
			Text(section, DungeonRandomLibrary.RuleAbout(design.Changes), "dungeons-small");
		}

		private void VariantControls(VisualElement section)
		{
			bool suite = !string.IsNullOrEmpty(design.SuiteBiome), hosted = suite && !string.IsNullOrEmpty(design.HostScene);
			if (suite)
			{
				Text(section, hosted ? HostWords(design)
					: $"Any of the ready-made dungeons of {DungeonKitBook.Spaced(design.SuiteBiome)}. They are read again each time its scene is built.", "dungeons-small");
				VisualElement row = Box(section, "dungeons-row");
				Press(row, "Read them again", "Takes over what was changed in the land's suite.", () =>
				{
					var notes = new List<string>();
					string problem = null;
					Change("Read the suite again", d => problem = RandomDungeonSuites.Fill(d, notes));
					if (problem != null || notes.Count > 0)
					{
						page.Say(problem != null ? "dungeons-notice--bad" : null, problem ?? "Read again.", DungeonKitBook.Plain(notes));
					}
				});
				Press(row, "Choose them by hand", "Keeps these and lets you add and remove; the land's suite is not followed any more.", () => Change("Choose by hand", d => d.SuiteBiome = d.HostScene = d.HostSite = string.Empty));
			}
			VisualElement doors = Box(section, "dungeons-row");
			Button entrance = Press(doors, hosted ? "Another entrance…" : "Make it for one entrance…", "It becomes the one dungeon that suits the entrance's land, and always starts in the kit the entrance wears.", null);
			entrance.clicked += () => page.PickEntranceFor(entrance.worldBound, MakeFor);
			if (hosted)
			{
				Press(doors, "Any of the land's", "Lets go of the entrance: it can turn into every ready-made dungeon of the land again.", () => Told("Let go of the entrance", "It is any of the land's dungeons again.", DungeonRandomLibrary.LetGo));
			}
			float whole = 0f;
			foreach (RandomDungeonVariant variant in design.Variants)
			{
				whole += variant != null ? Mathf.Max(0f, variant.Weight) : 0f;
			}
			for (int i = 0; i < design.Variants.Count; i++)
			{
				if (design.Variants[i] != null)
				{
					Variant(section, i, whole, suite);
				}
			}
			if (suite)
			{
				return;
			}
			VisualElement add = Box(section, "dungeons-row");
			Button preset = Press(add, "Add a ready-made one…", null, null);
			preset.clicked += () => DungeonPicker.Show(preset.worldBound, "Ready-made dungeons", PresetEntries());
			Button mine = Press(add, "Add one of mine…", "Its shape, its kits and who lives there, from a dungeon under \"My dungeons\".", null);
			mine.clicked += () => DungeonPicker.Show(mine.worldBound, "My dungeons", MyEntries());
		}

		private void Variant(VisualElement section, int index, float whole, bool suite)
		{
			RandomDungeonVariant variant = design.Variants[index];
			VisualElement box = Box(section, "dungeons-line");
			VisualElement head = Box(box, "dungeons-row");
			Label name = Text(head, variant.Name, "dungeons-line__name");
			name.AddToClassList("dungeons-grow");
			Text(head, whole > 0f ? $"{Mathf.RoundToInt(Mathf.Max(0f, variant.Weight) / whole * 100f)}%" : "never", "dungeons-small");
			Press(head, "See", "Shows a dungeon of this kind.", () =>
			{
				// The first number after the one shown that turns into it.
				for (ulong i = 1; i < 4000 && design.Changes == RandomDungeonSeedRule.EveryRun; i++)
				{
					if (design.VariantOf(SeedShown(design, DateTime.UtcNow, fresh + i)) == index)
					{
						fresh += i;
						wanted = null;
						Plan();
						return;
					}
				}
			}).SetEnabled(design.Changes == RandomDungeonSeedRule.EveryRun && variant.Weight > 0f);
			if (!suite)
			{
				Press(head, "Remove", null, () => Change("Remove " + variant.Name, d => d.Variants.RemoveAt(index)));
			}
			var often = new Slider("How often", 0f, Mathf.Max(3f, variant.Weight)) { value = variant.Weight, showInputField = true };
			often.RegisterValueChangedCallback(evt => Change("How often " + variant.Name, d => d.Variants[index].Weight = Mathf.Round(evt.newValue * 20f) / 20f, false, false));
			// Pulled to its end, the hundredths beside every name are worked out again and the dungeon shown may be another.
			often.RegisterCallback<PointerCaptureOutEvent>(_ => schedule.Execute(OnUndo));
			box.Add(often);
			var kits = new List<string>();
			foreach (DungeonKit kit in variant.Kits)
			{
				kits.Add(kit != null ? DungeonKitBook.Name(KitRecipe.AddressOf(kit.name)) : "a kit that is gone");
			}
			Text(box, "Built from " + (kits.Count > 0 ? string.Join(", ", kits) : "nothing yet"), "dungeons-small");
			Text(box, DungeonSizes.ForWhom(variant.Settings), "dungeons-small");
			if (index < cramped.Length && cramped[index].Count > 0)
			{
				foreach (string sentence in cramped[index])
				{
					Text(box, sentence, "dungeons-small").AddToClassList("dungeons-small--warn");
				}
				Press(box, "Make it fit", "Makes this dungeon large enough for everybody who lives in it, and its last room for the boss.", () => MakeItFit(index)).AddToClassList("dungeons-go");
			}
			var who = new Foldout { text = WhoWords(design, variant), value = open.Contains(variant.Name) };
			who.RegisterValueChangedCallback(evt =>
			{
				if (evt.newValue)
				{
					open.Add(variant.Name);
				}
				else
				{
					open.Remove(variant.Name);
				}
			});
			RaceList(who, d => d.Variants[index].Races, "No one of its own: the design's, below.");
			BossRace(who, d => d.Variants[index].BossRace, (d, race) => d.Variants[index].BossRace = race, "The design's own.");
			WhoList(who, "Enemies", d => d.Variants[index].Creatures);
			WhoList(who, "Strong enemies", d => d.Variants[index].Champions);
			WhoList(who, "Bosses", d => d.Variants[index].Bosses);
			box.Add(who);
		}

		/// <summary>"Who lives in it: Goblin, Orc. The boss: Ogre"; what is the design's own says so.</summary>
		public static string WhoWords(RandomDungeonDesign design, RandomDungeonVariant variant)
		{
			var names = new List<string>();
			variant.Races.ForEach(race => names.Add(race != null ? race.name : "Missing"));
			foreach (List<RandomDungeonCreature> list in new[] { variant.Creatures, variant.Champions })
			{
				list.ForEach(one => names.Add(one.Prefab != null ? one.Prefab.name : "Missing"));
			}
			string boss = variant.BossRace != null ? variant.BossRace.name : variant.Bosses.Count > 0 && variant.Bosses[0].Prefab != null ? variant.Bosses[0].Prefab.name : null;
			return "Who lives in it: " + (names.Count > 0 ? string.Join(", ", names) : "the design's own") + (boss != null ? ". The boss: " + boss : string.Empty);
		}

		private static string HostWords(RandomDungeonDesign design)
			=> $"The dungeon behind an entrance in {design.HostScene}: the one of {DungeonKitBook.Spaced(design.SuiteBiome)} that belongs there, always starting in the kit the entrance wears. It is read again each time its scene is built.";

		/// <summary>Makes it the dungeon behind an entrance.</summary>
		public void MakeFor(DungeonPlace place)
			=> Told("Make it for an entrance", $"It belongs to the entrance \"{place.Name}\" in {place.HostScene} now. Build its scene, then let that entrance lead to \"{design.SceneName}\".", (d, notes) => DungeonRandomLibrary.ForEntrance(d, place, notes));

		/// <summary>Changes the design and says how it went.</summary>
		private void Told(string what, string done, Func<RandomDungeonDesign, List<string>, string> edit)
		{
			var notes = new List<string>();
			string problem = null;
			Change(what, d => problem = edit(d, notes));
			page.Say(problem != null ? "dungeons-notice--bad" : null, DungeonKitBook.Plain(problem ?? done), DungeonKitBook.Plain(notes));
		}

		/// <summary>Works out who finds no room, when the design is not the one it was worked out for.</summary>
		private void LookForRoom()
		{
			string now = EditorJsonUtility.ToJson(design);
			if (now != crampedFor)
			{
				cramped = DungeonRandomLibrary.Cramped(design);
				crampedFor = now;
			}
		}

		/// <summary>Makes a variant large enough for everybody who lives in it, and says so when that makes it too large.</summary>
		public void MakeItFit(int index)
		{
			string problem = null, name = design.Variants[index].Name;
			Change("Make " + name + " fit", d => problem = DungeonRandomLibrary.Fit(d, d.Variants[index]));
			List<string> still = index < cramped.Length ? cramped[index] : new List<string>();
			page.Say(problem != null || still.Count > 0 ? "dungeons-notice--bad" : "dungeons-notice--good", problem != null ? $"{name} is larger now, and still cannot be built: {DungeonKitBook.Plain(problem)}"
				: still.Count > 0 ? $"{name} is as large as a dungeon gets now. Choose somebody smaller in place of these:"
				: $"{name} has room for everybody now. Build its scene again: the server only knows what was built.", still);
		}

		private List<DungeonPicker.Entry> PresetEntries()
		{
			var entries = new List<DungeonPicker.Entry>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				foreach (SuitePreset each in page.Services.Presets(suite.Biome))
				{
					SuitePreset preset = each;
					if (preset != null)
					{
						entries.Add(new DungeonPicker.Entry(DungeonKitBook.Spaced(suite.Biome), preset.Name, () => Add((d, notes) => DungeonRandomLibrary.Add(d, preset, notes))));
					}
				}
			}
			return entries;
		}

		private List<DungeonPicker.Entry> MyEntries()
		{
			var entries = new List<DungeonPicker.Entry>();
			foreach (DungeonDesign each in DungeonDesignLibrary.All())
			{
				DungeonDesign one = each;
				bool kits = one.Settings.Mix != null && one.Settings.Mix.Any;
				entries.Add(new DungeonPicker.Entry(null, DungeonDesignLibrary.Title(one) + (kits ? string.Empty : ", has no kits yet"), kits ? () => Add((d, _) => DungeonRandomLibrary.Add(d, one)) : (Action)null));
			}
			return entries;
		}

		private void Add(Func<RandomDungeonDesign, List<string>, string> add)
		{
			var notes = new List<string>();
			string problem = null;
			Change("Add a dungeon", d => problem = add(d, notes));
			if (problem != null || notes.Count > 0)
			{
				page.Say(problem != null ? "dungeons-notice--bad" : null, problem ?? "Added.", DungeonKitBook.Plain(notes));
			}
		}

		private void RaceList(VisualElement section, Func<RandomDungeonDesign, List<RaceTemplate>> read, string none)
		{
			VisualElement head = Box(section, "dungeons-row");
			Text(head, "Who lives here", "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button add = Press(head, "Add a race", null, null);
			add.clicked += () => PickRace(add.worldBound, "Who lives here", null, race => Change("Add " + race.name, d =>
			{
				if (!read(d).Contains(race))
				{
					read(d).Add(race);
				}
			}, false));
			if (page.Services.Races().Count == 0)
			{
				Text(section, DungeonWho.NoRaces, "dungeons-small").AddToClassList("dungeons-small--warn");
			}
			List<RaceTemplate> all = read(design);
			for (int i = 0; i < all.Count; i++)
			{
				int at = i;
				VisualElement row = Box(section, "dungeons-who");
				Text(row, all[i] != null ? DungeonWho.Of(all[i]).Words : "Missing", null);
				Press(row, "Remove", null, () => Change("Remove a race", d => read(d).RemoveAt(at), false));
			}
			if (all.Count == 0)
			{
				Text(section, none, "dungeons-small");
			}
		}

		private void BossRace(VisualElement section, Func<RandomDungeonDesign, RaceTemplate> read, Action<RandomDungeonDesign, RaceTemplate> write, string none)
		{
			VisualElement head = Box(section, "dungeons-row");
			Text(head, "The boss is one of", "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button boss = Press(head, "Choose", null, null);
			boss.clicked += () => PickRace(boss.worldBound, "The boss", none.TrimEnd('.'), race => Change("The boss's race", d => write(d, race), false));
			RaceTemplate now = read(design);
			Text(section, now != null ? DungeonWho.Of(now).Words : none, "dungeons-small");
		}

		private void PickRace(Rect under, string title, string none, Action<RaceTemplate> take)
			=> DungeonPicker.Show(under, title, DungeonsPage.RaceEntries(page.Services.Races(), none, take));

		private void WhoList(VisualElement section, string what, Func<RandomDungeonDesign, List<RandomDungeonCreature>> read)
		{
			VisualElement head = Box(section, "dungeons-row");
			Text(head, what, "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button add = Press(head, "Add", null, null);
			add.clicked += () => page.PickWho(add.worldBound, what, chosen => Change("Add " + chosen.name, d =>
			{
				if (!read(d).Exists(c => c.Prefab == chosen))
				{
					read(d).Add(new RandomDungeonCreature { Prefab = chosen });
				}
			}, false));
			List<RandomDungeonCreature> all = read(design);
			for (int i = 0; i < all.Count; i++)
			{
				int at = i;
				DungeonsPage.WhoRow(section, all[i].Prefab, () => Change("Remove " + what, d => read(d).RemoveAt(at), false));
			}
		}

		private void Delete()
		{
			string name = DungeonRandomLibrary.Title(design);
			if (!EditorUtility.DisplayDialog("Delete " + name + "?", "The design is deleted and cannot be brought back. Its built scene stays in the project.", "Delete", "Keep"))
			{
				return;
			}
			AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(design));
			design = null;
			Refresh();
		}
	}
}
#endif
