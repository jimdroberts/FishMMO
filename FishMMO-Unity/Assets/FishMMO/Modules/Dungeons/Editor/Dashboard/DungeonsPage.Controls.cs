#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared.Celestial;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The page's right column: place, shape, kits, for whom it is made, look, who is inside, and editing by hand.</summary>
	public sealed partial class DungeonsPage
	{
		private VisualElement placeSection, controls;
		/// <summary>Puts each control at what the design says, without it counting as a change.</summary>
		private readonly List<Action> refreshers = new List<Action>();

		private static readonly List<DungeonExterior> outsides = new List<DungeonExterior>
		{
			DungeonExterior.Planet, DungeonExterior.Canyon, DungeonExterior.Peaks, DungeonExterior.Valley, DungeonExterior.Custom, DungeonExterior.None,
		};

		private static readonly List<DungeonDirection> directions = new List<DungeonDirection>
		{
			DungeonDirection.Down, DungeonDirection.Up, DungeonDirection.Wander,
		};

		private static readonly List<DungeonStyle> styles = new List<DungeonStyle>(DungeonStyles.All) { DungeonStyle.Any };

		private const string AutoTheme = "Fits the land (automatic)";

		private void BuildControls(VisualElement right)
		{
			controls = Box(right, null);
			PlaceControls(placeSection = Section(controls, "1  Place"));
			ShapeControls(Section(controls, "2  Shape"));
			KitControls(Section(controls, "3  Kits"));
			SizeControls(Section(controls, "4  Made for"));
			LookControls(Section(controls, "5  Outside and ruin"));
			WhoControls(Section(controls, "6  Who is inside"));
			HandControls(Section(controls, "7  By hand"));
			Box(controls, null).style.height = 8f;
		}

		private void RefreshControls()
		{
			controls.style.display = design != null ? DisplayStyle.Flex : DisplayStyle.None;
			if (design == null)
			{
				return;
			}
			foreach (Action refresh in refreshers)
			{
				refresh();
			}
		}

		// ── 1 Place ──

		private void PlaceControls(VisualElement section)
		{
			Button pick = Press(section, string.Empty, "The dungeon entrance in a world scene that leads into this dungeon.", null);
			pick.AddToClassList("dungeons-pick");
			pick.clicked += () => PickEntrance(pick.worldBound);
			Label about = Text(section, string.Empty, "dungeons-small");

			VisualElement free = Box(section, null);
			var body = new Button { tooltip = "The planet or moon it is on." };
			body.AddToClassList("dungeons-pick");
			body.clicked += () => PickBody(body.worldBound);
			free.Add(body);
			DoubleField latitude = Number(free, "North or south", "Degrees from the equator: north above 0, south below.", -90.0, 90.0, d => d.Latitude, (d, v) => d.Latitude = v);
			DoubleField longitude = Number(free, "East or west", "Degrees round the planet: east above 0, west below.", -180.0, 180.0, d => d.Longitude, (d, v) => d.Longitude = v);

			LandControls(section);

			VisualElement nameRow = Box(section, "dungeons-row");
			var name = new TextField("Name") { isDelayed = true, tooltip = "What players see. Until it is built, the scene takes this name too." };
			name.AddToClassList("dungeons-grow");
			name.RegisterValueChangedCallback(evt => Change("Name dungeon", d => DungeonDesignLibrary.Name(d, evt.newValue)));
			nameRow.Add(name);
			Button suggest = Press(nameRow, "Suggest name", "A name in the sounds of the land there. Press again for another.", SuggestName);
			Label nameWarning = Text(section, string.Empty, "dungeons-small");
			nameWarning.AddToClassList("dungeons-small--warn");

			var more = new Foldout { text = "Description", value = false };
			section.Add(more);
			var description = new TextField { multiline = true, isDelayed = true, tooltip = "Shown to players at the entrance." };
			description.style.whiteSpace = WhiteSpace.Normal;
			description.style.minHeight = 48f;
			description.RegisterValueChangedCallback(evt => Change("Describe dungeon", d => d.Description = evt.newValue));
			more.Add(description);

			refreshers.Add(() =>
			{
				bool linked = !string.IsNullOrEmpty(design.HostScene), isFree = !linked && design.Body != null;
				pick.text = linked ? place != null ? $"{place.Name}, {design.HostScene}" : $"An entrance in {design.HostScene}"
					: isFree ? "A free place on the planet" : "Pick an entrance…";
				pick.EnableInClassList("dungeons-go", !linked && !isFree);
				about.text = PlaceAbout(linked, isFree, out bool warn);
				about.EnableInClassList("dungeons-small--warn", warn);
				free.style.display = isFree ? DisplayStyle.Flex : DisplayStyle.None;
				body.text = isFree ? design.Body.ResolvedName : string.Empty;
				latitude.SetValueWithoutNotify(design.Latitude);
				longitude.SetValueWithoutNotify(design.Longitude);
				name.SetValueWithoutNotify(design.DisplayName);
				suggest.SetEnabled(place != null);
				nameWarning.text = nameProblem ?? string.Empty;
				nameWarning.style.display = nameProblem != null ? DisplayStyle.Flex : DisplayStyle.None;
				description.SetValueWithoutNotify(design.Description);
			});
		}

		private string PlaceAbout(bool linked, bool isFree, out bool warn)
		{
			warn = false;
			if (!linked && !isFree)
			{
				return "Start here: which entrance in the world leads into this dungeon?";
			}
			if (placeAsked)
			{
				return "Reading the scene…";
			}
			if (place == null)
			{
				warn = true;
				return "That entrance is no longer in the scene. Pick another.";
			}
			var words = new List<string>();
			if (place.Body != null)
			{
				words.Add($"{place.Body.ResolvedName}, {DungeonDesignLibrary.Degrees(place.Latitude, "N", "S")} {DungeonDesignLibrary.Degrees(place.Longitude, "E", "W")}");
			}
			if (place.BiomeName.Length > 0)
			{
				words.Add(place.BiomeName);
			}
			string about = string.Join(", ", words) + ".";
			if (isFree)
			{
				return about + " Nothing in the world leads to it yet.";
			}
			if (!string.IsNullOrEmpty(place.LeadsTo) && place.LeadsTo != design.SceneName)
			{
				warn = true;
				return about + $" It leads to \"{place.LeadsTo}\" now; building changes that.";
			}
			return about;
		}

		private DoubleField Number(VisualElement parent, string label, string tip, double low, double high, Func<DungeonDesign, double> read, Action<DungeonDesign, double> write)
		{
			var field = new DoubleField(label) { isDelayed = true, tooltip = tip };
			field.RegisterValueChangedCallback(evt =>
			{
				double value = Math.Max(low, Math.Min(high, evt.newValue));
				Change("Move dungeon", d => write(d, value));
				ReadPlace();
			});
			parent.Add(field);
			return field;
		}

		private void PickEntrance(Rect under)
		{
			List<DungeonPlace> places = ReadEntrances();
			DungeonPicker.Show(under, places.Count > 0 ? "Entrances in the world" : "No scene has an entrance yet", PlaceEntries(places, design, TakePlace, TakeFreePlace));
		}

		/// <summary>
		/// The entrances as the list shows them, by scene: one another design has is named but cannot be picked, one that already
		/// leads somewhere says so. A free place comes last, where one may be taken.
		/// </summary>
		public static List<DungeonPicker.Entry> PlaceEntries(List<DungeonPlace> places, DungeonDesign design, Action<DungeonPlace> take, Action takeFree)
		{
			var entries = new List<DungeonPicker.Entry>();
			foreach (DungeonPlace each in places)
			{
				DungeonPlace one = each;
				string name = one.Name;
				if (one.BiomeName.Length > 0)
				{
					name += $" ({one.BiomeName})";
				}
				bool taken = one.Design != null && one.Design != design;
				if (taken)
				{
					name += ", taken by " + DungeonDesignLibrary.Title(one.Design);
				}
				else if (one.Design == null && !string.IsNullOrEmpty(one.LeadsTo))
				{
					name += ", leads to " + one.LeadsTo;
				}
				entries.Add(new DungeonPicker.Entry(one.HostScene, name, taken ? null : (Action)(() => take(one))));
			}
			if (takeFree != null)
			{
				entries.Add(new DungeonPicker.Entry(null, "A free place on the planet…", takeFree));
			}
			return entries;
		}

		/// <summary>
		/// Gives the design its place, a name when it has none yet, and the dungeon of the land there unless somebody chose what
		/// it is built from.
		/// </summary>
		public void TakePlace(DungeonPlace taken)
		{
			if (design == null)
			{
				return;
			}
			string name = DungeonDesignLibrary.IsUnnamed(design) ? services.SuggestName(taken) : null;
			SuitePreset before = place != null ? services.Choose(place)?.Preset : null;
			belongs = services.Choose(taken);
			var notes = new List<string>();
			bool tookLand = false;
			Change("Pick a place", d =>
			{
				DungeonPlaces.Assign(d, taken);
				d.EntranceFace = string.Empty;
				d.EntranceSeed = 0;
				if (!string.IsNullOrEmpty(name))
				{
					DungeonDesignLibrary.Name(d, name);
				}
				// Whoever was chosen by hand stays; those who came with the last land go with it.
				bool settle = !DungeonWho.AnyChosen(d) || before != null && d.Enemies.Count == 0 && d.StrongEnemies.Count == 0 && d.Boss == null;
				tookLand = DungeonDesignLibrary.TakeLand(d, belongs, before);
				if (tookLand && settle)
				{
					services.Settle(d, belongs.Preset, notes);
				}
			});
			if (tookLand)
			{
				AskRefresh(true);
				Say(null, $"It is \"{belongs.Preset.Name}\" now. {belongs.Why} Any other can be taken under \"3 Kits\".", DungeonKitBook.Plain(notes));
			}
			place = taken;
			placeAsked = false;
			Hold();
		}

		private void TakeFreePlace()
		{
			List<WorldBody> bodies = services.Bodies();
			WorldBody body = design.Body != null ? design.Body : FishMMO.Shared.WorldDesign.SceneWorldSystems.HomeWorld() ?? (bodies.Count > 0 ? bodies[0] : null);
			if (body == null)
			{
				Say("dungeons-notice--bad", "There is no planet yet. Make one on the Solar System page first.", null);
				return;
			}
			TakePlace(services.Free(body, design.Latitude, design.Longitude, design.HeadingDegrees));
		}

		private void PickBody(Rect under)
		{
			var entries = new List<DungeonPicker.Entry>();
			foreach (WorldBody each in services.Bodies())
			{
				WorldBody one = each;
				entries.Add(new DungeonPicker.Entry(null, one.ResolvedName, () => TakePlace(services.Free(one, design.Latitude, design.Longitude, design.HeadingDegrees))));
			}
			DungeonPicker.Show(under, "Planets and moons", entries);
		}

		private void SuggestName()
		{
			string name = services.SuggestName(place);
			if (string.IsNullOrEmpty(name))
			{
				Say("dungeons-notice--bad", "The land there has no names to draw from. Type one.", null);
				return;
			}
			Change("Name dungeon", d => DungeonDesignLibrary.Name(d, name));
		}

		// ── 2 Shape ──

		private void ShapeControls(VisualElement section)
		{
			VisualElement cards = Box(section, "dungeons-cards");
			foreach (DungeonPreset each in DungeonPresets.All)
			{
				DungeonPreset preset = each;
				Button card = Press(cards, string.Empty, null, () => TakePreset(preset));
				card.AddToClassList("dungeons-card");
				Text(card, preset.Name, "dungeons-card__name").pickingMode = PickingMode.Ignore;
				Label words = Text(card, preset.Words, "dungeons-card__words");
				words.pickingMode = PickingMode.Ignore;
				refreshers.Add(() =>
				{
					bool on = preset.Matches(design.Settings);
					card.EnableInClassList("dungeons-card--on", on);
					words.text = on && DungeonSizes.IsResized(design.Settings) ? "Resized" : preset.Words;
				});
			}
			foreach ((string name, string words) in DungeonAddOn.Current?.Dungeons ?? Array.Empty<(string, string)>())
			{
				string own = name;
				Button card = Press(cards, string.Empty, "One of this game's own dungeons, with rooms made only for it. Another seed lays them out anew.", () => TakeOwn(own));
				card.AddToClassList("dungeons-card");
				Text(card, own, "dungeons-card__name").pickingMode = PickingMode.Ignore;
				Text(card, words, "dungeons-card__words").pickingMode = PickingMode.Ignore;
				refreshers.Add(() => card.EnableInClassList("dungeons-card--on", IsOwn(own, design.Settings)));
			}

			Choice(section, "Laid out as", "How its rooms are laid out: a tomb's chambers, a tower's landings, a cave's hollows.", styles, DungeonStyles.Name, d => d.Settings.Style, (d, v) => d.Settings.Style = v, true);
			Label style = Text(section, string.Empty, "dungeons-small");
			refreshers.Add(() => style.text = DungeonStyles.About(design.Settings.Style));

			AreaControls(section);

			Whole(section, "Rooms to the boss", "Rooms on the way from the entrance to the boss, both counted.", 4, 24, s => s.MainRooms, (s, v) => s.MainRooms = v);
			Whole(section, "Side rooms", "Rooms off the way: treasure, shrines, dead ends.", 0, 24, s => s.SideRooms, (s, v) => s.SideRooms = v);
			Whole(section, "Floors", "How many floors it spreads over.", 1, DungeonSettings.MostFloors, s => s.Floors, (s, v) => s.Floors = v);
			Choice(section, "The way leads", "Down as a crypt, up as a tower, or both.", directions, DirectionWords,
				d => d.Settings.Direction, (d, v) => d.Settings.Direction = v, true);
			Whole(section, "Locked doors", "Each has its key somewhere before it. A short way has room for fewer.", 0, 4, s => s.LockedDoors, (s, v) => s.LockedDoors = v);
			Part(section, "Flooded", "How much of it stands under water, from its lowest floor up: 0 dry, 0.5 the lower half, 1 to the roof. One swims there, and it has no views outside.", 0f, 1f, d => d.Settings.Flood, (d, v) => d.Settings.Flood = v, true);
			var breath = new Toggle("One can breathe in it") { tooltip = "On: nobody drowns in its water. Off: one has to find air in time." };
			breath.RegisterValueChangedCallback(evt => Change("Breath", d => d.Settings.FloodBreathable = evt.newValue, true));
			section.Add(breath);
			refreshers.Add(() =>
			{
				breath.SetValueWithoutNotify(design.Settings.FloodBreathable);
				breath.style.display = design.Settings.Flood > 0f ? DisplayStyle.Flex : DisplayStyle.None;
			});
			Part(section, "Room size", "0.7 cramped, 1 normal, 1.5 grand.", 0.7f, 1.5f, d => d.Settings.RoomScale, (d, v) => d.Settings.RoomScale = v, true);

			var all = new Foldout { text = "All settings", value = SessionState.GetBool("FishMMO.Dungeons.All", false) };
			all.RegisterValueChangedCallback(evt =>
			{
				if (evt.target == all)
				{
					SessionState.SetBool("FishMMO.Dungeons.All", evt.newValue);
				}
			});
			section.Add(all);
			Part(all, "Drawn rooms", "How many of its rooms come from the room library: 0 none, only plain halls; 1 every one there is a room for.", 0f, 1f, d => d.Settings.Presets, (d, v) => d.Settings.Presets = v, true);
			Part(all, "Crossings", "How often the way to the next room leads over something worth crossing: a bridge, a winding stair, a stepped hall.", 0f, 1f, d => d.Settings.Passages, (d, v) => d.Settings.Passages = v, true);
			LinkControls(all);
			Button library = Press(all, "Choose its rooms…", "Opens the room library: leave rooms out of this dungeon, use some more, or draw your own.", () => ShowPart(DungeonsPart.Rooms));
			library.AddToClassList("dungeons-pick");
			Whole(all, "Hidden rooms", "Rooms behind false walls.", 0, 8, s => s.SecretRooms, (s, v) => s.SecretRooms = v);
			Part(all, "Short ways", "0 as usual, 1 every room as close to the last as it can be: a shorter walk.", 0f, 1f, d => d.Settings.ShortWays, (d, v) => d.Settings.ShortWays = v, true);
			Whole(all, "Loops", "Extra corridors between rooms, so it is not one long line.", 0, 8, s => s.Loops, (s, v) => s.Loops = v);
			Whole(all, "Short ways back", "Doors that open from the far side only and save the walk out.", 0, 4, s => s.Shortcuts, (s, v) => s.Shortcuts = v);
			Whole(all, "Holes", "Broken floors that drop into the room below.", 0, 8, s => s.Holes, (s, v) => s.Holes = v);
			Whole(all, "Lifts", "Pillars that rise from the floor of a high room to its gallery and sink again. There is always another way up.", 0, 8, s => s.Lifts, (s, v) => s.Lifts = v);
			Whole(all, "Strong enemies", "Rooms with a strong enemy, besides the boss.", 0, DungeonSettings.MostMiniBosses, s => s.MiniBosses, (s, v) => s.MiniBosses = v);
			SliderInt views = Whole(all, "Views", "Broken outer walls that look out over the land.", 0, 16, s => s.Vistas, (s, v) => s.Vistas = v);
			refreshers.Add(() => views.SetEnabled(design.Exterior != DungeonExterior.None));
			Part(all, "Traps", "0 none, 1 wherever one can be.", 0f, 1f, d => d.Settings.Traps, (d, v) => d.Settings.Traps = v, true);

			VisualElement row = Box(section, "dungeons-row");
			var seed = new LongField("Seed") { isDelayed = true, tooltip = "The same number and settings always make the same dungeon." };
			seed.AddToClassList("dungeons-grow");
			seed.RegisterValueChangedCallback(evt => Change("Seed", d => d.Seed = evt.newValue, true));
			row.Add(seed);
			Press(row, "Copy", "Copies the seed.", () => EditorGUIUtility.systemCopyBuffer = design.Seed.ToString(CultureInfo.InvariantCulture));
			Press(row, "Paste", "Takes the copied seed.", PasteSeed);
			refreshers.Add(() => seed.SetValueWithoutNotify(design.Seed));
			SeedControls(section);
		}

		/// <summary>Gives the design a preset's numbers.</summary>
		public void TakePreset(DungeonPreset preset) => Change(preset.Name, d => d.Settings = preset.Make(d.Settings), true);

		/// <summary>Gives the design all of one of the game's own dungeons: its rooms with its numbers. Its kits stay the design's.</summary>
		public void TakeOwn(string name)
		{
			DungeonSettings made = DungeonAddOn.Current?.SettingsOf(name, design.Settings.Mix?.Clone());
			if (made == null)
			{
				Say("dungeons-notice--bad", $"There is no {name} any more.", null);
				return;
			}
			Change(name, d => d.Settings = made, true);
		}

		/// <summary>Whether settings hold the rooms of one of the game's own dungeons.</summary>
		private static bool IsOwn(string name, DungeonSettings settings)
		{
			List<string> rooms = DungeonAddOn.Current?.SettingsOf(name, settings.Mix)?.OwnRooms;
			if (rooms == null || rooms.Count == 0 || settings.OwnRooms == null || settings.OwnRooms.Count != rooms.Count)
			{
				return false;
			}
			for (int i = 0; i < rooms.Count; i++)
			{
				if (rooms[i] != settings.OwnRooms[i])
				{
					return false;
				}
			}
			return true;
		}

		private void PasteSeed()
		{
			if (TryReadSeed(EditorGUIUtility.systemCopyBuffer, out long seed))
			{
				Change("Paste seed", d => d.Seed = seed, true);
				return;
			}
			Say("dungeons-notice--bad", "What was copied is not a seed: a seed is a number.", null);
		}

		/// <summary>A seed out of copied text.</summary>
		public static bool TryReadSeed(string text, out long seed)
			=> long.TryParse((text ?? string.Empty).Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed);

		public static string DirectionWords(DungeonDirection direction)
			=> direction == DungeonDirection.Down ? "Down" : direction == DungeonDirection.Up ? "Up" : "Up and down";

		// ── 5 Outside and ruin ──

		/// <summary>The one look of a dungeon that has no kits.</summary>
		private void ThemeControls(VisualElement section)
		{
			var themes = new List<string> { AutoTheme };
			themes.AddRange(services.Themes());
			var theme = new PopupField<string>("Built of", themes, 0) { tooltip = "Its stone, wood and light." };
			theme.RegisterValueChangedCallback(evt => Change("Look", d => d.Theme = evt.newValue == AutoTheme ? string.Empty : evt.newValue));
			section.Add(theme);
			Label themeWords = Text(section, string.Empty, "dungeons-small");
			refreshers.Add(() =>
			{
				themeWords.text = services.ThemeWords(design, place);
				string now = string.IsNullOrEmpty(design.Theme) ? AutoTheme : design.Theme;
				if (!themes.Contains(now))
				{
					themes.Add(now);
				}
				theme.SetValueWithoutNotify(now);
			});
		}

		private void LookControls(VisualElement section)
		{
			Choice(section, "Outside", "What is seen through its broken walls.", outsides, OutsideWords, d => d.Exterior, (d, v) => d.Exterior = v, true);
			VisualElement own = Box(section, null);
			Text(own, "Your own terrains or models, laid round it. What you put under \"Exterior (yours)\" in the built scene is kept too.", "dungeons-small");
			ObjectRows(own, "Outside", d => d.ExteriorPrefabs);
			refreshers.Add(() => own.style.display = design.Exterior == DungeonExterior.Custom ? DisplayStyle.Flex : DisplayStyle.None);
			Part(section, "Ruin", "0 whole, 1 a wreck.", 0f, 1f, d => d.Settings.Ruin, (d, v) => d.Settings.Ruin = v, false);
			Choice(section, "Cave shapes", "How the shapes of caves and open country reach the player. Built rooms are always made of kit pieces.", new List<bool> { false, true },
				saved => saved ? "Saved with it, loads faster" : "Made as it loads, small", d => d.SaveSkins, (d, v) => d.SaveSkins = v, false);
		}

		public static string OutsideWords(DungeonExterior outside)
		{
			switch (outside)
			{
				case DungeonExterior.Planet: return "The land at the entrance";
				case DungeonExterior.Canyon: return "A deep canyon";
				case DungeonExterior.Peaks: return "Mountain peaks";
				case DungeonExterior.Valley: return "A wide valley";
				case DungeonExterior.Custom: return "Only my own";
				default: return "Nothing, no views";
			}
		}

		/// <summary>One object field for each entry and an empty one to add the next with.</summary>
		private void ObjectRows(VisualElement parent, string what, Func<DungeonDesign, List<GameObject>> read)
		{
			VisualElement rows = Box(parent, null);
			refreshers.Add(() =>
			{
				rows.Clear();
				List<GameObject> all = read(design);
				for (int i = 0; i <= all.Count; i++)
				{
					int at = i;
					var field = new ObjectField { objectType = typeof(GameObject), allowSceneObjects = false, value = i < all.Count ? all[i] : null };
					field.RegisterValueChangedCallback(evt => Change(what, d =>
					{
						List<GameObject> objects = read(d);
						var chosen = evt.newValue as GameObject;
						if (at >= objects.Count)
						{
							objects.Add(chosen);
						}
						else if (chosen != null)
						{
							objects[at] = chosen;
						}
						else
						{
							objects.RemoveAt(at);
						}
					}));
					rows.Add(field);
				}
			});
		}

		// ── 6 Who is inside ──

		private void WhoControls(VisualElement section)
		{
			RaceControls(section);
			var fold = new Foldout { text = "Choose single creatures", value = false };
			section.Add(fold);
			section = fold;
			WhoList(section, "Enemies", "No one chosen: the game's usual ones of its races.", d => d.Enemies);
			WhoList(section, "Strong enemies", "No one chosen: the game's usual ones of its races.", d => d.StrongEnemies);
			VisualElement head = Box(section, "dungeons-row");
			Text(head, "Boss", "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button choose = Press(head, "Choose", null, null);
			choose.clicked += () => PickWho(choose.worldBound, "Boss", chosen => Change("Choose the boss", d => d.Boss = chosen));
			VisualElement rows = Box(section, null);
			refreshers.Add(() =>
			{
				rows.Clear();
				if (design.Boss == null)
				{
					Text(rows, "No one chosen: the game's usual one of the boss's race.", "dungeons-small");
					return;
				}
				WhoRow(rows, design.Boss, () => Change("Remove the boss", d => d.Boss = null));
			});
		}

		private void WhoList(VisualElement section, string what, string none, Func<DungeonDesign, List<GameObject>> read)
		{
			VisualElement head = Box(section, "dungeons-row");
			Text(head, what, "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button add = Press(head, "Add", null, null);
			add.clicked += () => PickWho(add.worldBound, what, chosen => Change("Add " + chosen.name, d =>
			{
				if (!read(d).Contains(chosen))
				{
					read(d).Add(chosen);
				}
			}));
			VisualElement rows = Box(section, null);
			refreshers.Add(() =>
			{
				rows.Clear();
				List<GameObject> all = read(design);
				for (int i = 0; i < all.Count; i++)
				{
					int at = i;
					WhoRow(rows, all[i], () => Change("Remove " + what, d => read(d).RemoveAt(at)));
				}
				if (all.Count == 0)
				{
					Text(rows, none, "dungeons-small");
				}
			});
		}

		/// <summary>One creature in a list, with a button that takes it out.</summary>
		internal static void WhoRow(VisualElement parent, GameObject who, Action remove)
		{
			VisualElement row = Box(parent, "dungeons-who");
			Label name = Text(row, who != null ? who.name : "Missing", null);
			name.RegisterCallback<ClickEvent>(_ =>
			{
				if (who != null)
				{
					EditorGUIUtility.PingObject(who);
				}
			});
			Press(row, "Remove", null, remove);
		}

		/// <summary>Lets somebody pick one of the game's creatures.</summary>
		internal void PickWho(Rect under, string what, Action<GameObject> take)
		{
			var entries = new List<DungeonPicker.Entry>();
			foreach (GameObject each in NPCPrefabFactory.FindNPCPrefabs(EditorPrefs.GetBool("FishMMOEnableLocalDirectory", false)))
			{
				GameObject one = each;
				string kind = NPCPrefabFactory.Classify(one);
				if (kind != NPCPrefabFactory.KIND_PET)
				{
					entries.Add(new DungeonPicker.Entry(kind, one.name, () => take(one)));
				}
			}
			DungeonPicker.Show(under, entries.Count > 0 ? what : "There are no NPCs yet", entries);
		}

		// ── Controls ──

		private SliderInt Whole(VisualElement parent, string label, string tip, int low, int high, Func<DungeonSettings, int> read, Action<DungeonSettings, int> write)
		{
			var slider = new SliderInt(label, low, high) { showInputField = true, tooltip = tip };
			slider.RegisterValueChangedCallback(evt => Change(label, d => write(d.Settings, Mathf.Clamp(evt.newValue, low, high)), true));
			parent.Add(slider);
			refreshers.Add(() => slider.SetValueWithoutNotify(read(design.Settings)));
			return slider;
		}

		private void Part(VisualElement parent, string label, string tip, float low, float high, Func<DungeonDesign, float> read, Action<DungeonDesign, float> write, bool layout)
		{
			var slider = new Slider(label, low, high) { showInputField = true, tooltip = tip };
			slider.RegisterValueChangedCallback(evt =>
			{
				// Steps of a twentieth: finer ones make no difference anyone sees.
				float value = Mathf.Clamp(Mathf.Round(evt.newValue * 20f) / 20f, low, high);
				if (!Mathf.Approximately(value, read(design)))
				{
					Change(label, d => write(d, value), layout);
				}
				slider.SetValueWithoutNotify(value);
			});
			parent.Add(slider);
			refreshers.Add(() => slider.SetValueWithoutNotify(read(design)));
		}

		private void Choice<T>(VisualElement parent, string label, string tip, List<T> choices, Func<T, string> words, Func<DungeonDesign, T> read, Action<DungeonDesign, T> write, bool layout)
		{
			var field = new PopupField<T>(label, choices, 0, words, words) { tooltip = tip };
			field.RegisterValueChangedCallback(evt => Change(label, d => write(d, evt.newValue), layout));
			parent.Add(field);
			refreshers.Add(() => field.SetValueWithoutNotify(read(design)));
		}
	}
}
#endif
