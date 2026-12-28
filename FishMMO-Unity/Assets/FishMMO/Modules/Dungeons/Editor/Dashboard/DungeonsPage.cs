#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// FishMMO Dashboard → World Building → Dungeons. My dungeons: the designs on the left, the chosen one in the middle as a map
	/// or in 3D, its settings on the right, and one bar that makes another, checks it and builds its scene. Every change draws
	/// it again at once and can be undone. The other parts start a new one, show the kits, make random dungeons and set up what
	/// all of it needs.
	/// </summary>
	public sealed partial class DungeonsPage : VisualElement
	{
		/// <summary>The page's name in the dashboard, and the group it is in.</summary>
		public const string PageName = "Dungeons", PageGroup = "World Building";

		private const string StylePath = "Assets/FishMMO/Modules/Dungeons/Editor/Dashboard/DungeonsPage.uss";
		private const string SelectedKey = "FishMMO.Dungeons.Selected", LegendKey = "FishMMO.Dungeons.Legend";
		/// <summary>Below this width the columns at the sides are narrower and the legend starts closed.</summary>
		private const float NarrowWidth = 1000f;
		/// <summary>A change is written to disk once nothing has changed for so long, seconds.</summary>
		private const double SaveAfter = 2.0;

		private readonly DungeonPageServices services;
		private StyleSheet sheet;
		private DungeonDesign shown;
		private string shownPath;
		private DungeonPlace place;
		/// <summary>Whether the design's entrance is still to be looked up in its scene.</summary>
		private bool placeAsked;
		private DungeonPlan plan;
		private DungeonFacts facts;
		private string planProblem;
		/// <summary>Why the scene cannot have its name, or null. Kept: finding out reads every scene's name.</summary>
		private string nameProblem;
		private double generateMs;

		private readonly Label title, state;
		private readonly VisualElement bar, stateDot;
		private readonly Button anotherButton, checkButton, openButton, atlasButton, buildButton;
		private readonly VisualElement notice, noticeWords, columns;
		private readonly Label noticeTitle;
		private readonly ScrollView noticeNotes;
		private readonly ProgressBar noticeProgress;
		private readonly Button noticeClose, noticeButton;
		private Action noticePressed;
		private readonly ListView list;
		private readonly Label listHelp;
		/// <summary>The designs' files, in the order of the list. The designs themselves may be unloaded when a scene is opened.</summary>
		private List<string> listed = new List<string>();
		private readonly VisualElement tabs, floorTabs, legend, result, numbers;
		private readonly Button walkButton, legendButton, wayButton;
		private readonly DungeonMapView map;
		private readonly Label walkWords, resultLine, resultNotes;

		private bool planAsked, namesAsked, refreshAsked, findAsked, legendOn;
		private double saveAt;
		private DungeonDeepCheck check;
		private IVisualElementScheduledItem checkTicker, saver;
		private bool narrow;

		/// <summary>
		/// The design shown, or null. Opening a scene unloads assets nothing in a scene refers to, so one that was let go is
		/// loaded again; one whose file is gone is null.
		/// </summary>
		private DungeonDesign design
		{
			get => shown = Alive(shown, shownPath);
			set
			{
				shown = value;
				shownPath = value != null ? AssetDatabase.GetAssetPath(value) : null;
			}
		}

		private static DungeonDesign Alive(DungeonDesign one, string path)
			=> one != null || string.IsNullOrEmpty(path) ? one : AssetDatabase.LoadAssetAtPath<DungeonDesign>(path);

		/// <summary>The map, for render probes and tests.</summary>
		public DungeonMapView Map => map;
		public DungeonDesign Design => design;
		public DungeonFacts Facts => facts;

		[InitializeOnLoadMethod]
		private static void Install() => DashboardFullPages.Register(PageName, PageGroup, 10, () => new DungeonsPage());

		/// <summary>Opens the dashboard on this page with a design chosen.</summary>
		public static void Open(DungeonDesign design)
		{
			if (design != null)
			{
				SessionState.SetString(SelectedKey, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(design)));
				SessionState.SetInt(PartKey, (int)DungeonsPart.Mine);
			}
			FishMMODashboard.OpenFullPage(PageName);
		}

		public DungeonsPage() : this(new DungeonPageServices())
		{
		}

		public DungeonsPage(DungeonPageServices services)
		{
			this.services = services;
			AddToClassList("dungeons-page");
			TakeStyle();

			BuildParts();

			// ── The bar ──
			bar = Box(this, "dungeons-bar");
			var texts = Box(bar, "dungeons-bar__names");
			title = Text(texts, string.Empty, "dungeons-bar__title");
			VisualElement stateRow = Box(texts, "dungeons-row");
			stateDot = Box(stateRow, "dungeons-dot");
			state = Text(stateRow, string.Empty, "dungeons-bar__state");
			anotherButton = Press(bar, "Another one", "A different dungeon with the same settings.", Another);
			checkButton = Press(bar, CheckWords, $"Makes {DungeonDeepCheck.Count} dungeons with these settings and says whether every one can be finished.", ToggleCheck);
			openButton = Press(bar, "Open scene", "Opens the built scene.", OpenScene);
			atlasButton = Press(bar, "Show on atlas", "Shows it on the planet, in the World Atlas.", ShowOnAtlas);
			buildButton = Press(bar, "Build scene", null, Build);
			buildButton.AddToClassList("dungeons-go");

			// ── What just happened ──
			notice = Box(this, "dungeons-notice");
			noticeWords = Box(notice, "dungeons-notice__words");
			noticeTitle = Text(noticeWords, string.Empty, "dungeons-notice__title");
			noticeProgress = new ProgressBar { lowValue = 0f, highValue = 1f };
			noticeWords.Add(noticeProgress);
			noticeNotes = new ScrollView();
			noticeWords.Add(noticeNotes);
			noticeButton = Press(notice, string.Empty, null, () => noticePressed?.Invoke());
			noticeClose = Press(notice, "Close", null, () =>
			{
				StopCheck();
				Hide(notice);
			});
			Hide(notice);

			columns = Box(this, "dungeons-columns");
			partHost = Box(this, "dungeons-host");
			Hide(partHost);

			// ── Left: the designs ──
			VisualElement left = Box(columns, "dungeons-left");
			Button make = Press(left, "New dungeon", "Pick a land and press one button, or choose how it is laid out, how big and for whom.", () => ShowPart(DungeonsPart.Start));
			make.AddToClassList("dungeons-new");
			make.AddToClassList("dungeons-go");
			list = Rows(left, 60f, MakeItem, BindItem);
			list.selectionChanged += _ =>
			{
				if (list.selectedIndex >= 0 && list.selectedIndex < listed.Count && listed[list.selectedIndex] != shownPath)
				{
					Select(At(list.selectedIndex));
				}
			};
			listHelp = Text(left, string.Empty, "dungeons-help");

			// ── Middle: the map, or the building ──
			VisualElement middle = Box(columns, "dungeons-middle");
			tabs = Box(middle, "dungeons-tabs");
			SolidTabs(tabs);
			Box(tabs, "dungeons-tabs__space");
			Press(tabs, "Look in the Scene view", "Stands it in the open scene, built from the real pieces, to walk round in. It is never saved.", ShowInScene);
			legendButton = Press(tabs, "Legend", "What the colours and marks mean.", () => ShowLegend(!legendOn, true));
			VisualElement floors = Box(middle, "dungeons-tabs");
			floorTabs = Box(floors, "dungeons-row");
			floorTabs.style.flexWrap = Wrap.Wrap;
			Box(floors, "dungeons-tabs__space");
			walkButton = Press(floors, "Play the walk", "Draws the way a player goes: to every key, to the boss, and back out.", ToggleWalk);
			Press(floors, "Fit", "Shows the whole map again (F). Drag to move it, the wheel zooms.", () =>
			{
				if (threeD)
				{
					solid.Fit();
				}
				else
				{
					map.Fit();
				}
			});
			wayButton = Press(floors, "The way", "Draws the shortest way in to the boss, by every key, and the way back out.", () =>
			{
				map.ShowWay = !map.ShowWay;
				RefreshTabs();
				RefreshLegend();
			});
			map = new DungeonMapView { ShowWay = true };
			map.FloorChanged += RefreshTabs;
			map.WalkChanged += RefreshWalk;
			middle.Add(map);
			solid = new DungeonBuildingView();
			middle.Add(solid);
			Hide(solid);
			walkWords = Text(map, string.Empty, "dungeons-walk");
			walkWords.pickingMode = PickingMode.Ignore;
			Hide(walkWords);
			legend = Box(middle, "dungeons-legend");
			result = Box(middle, "dungeons-result");
			resultLine = Text(result, string.Empty, "dungeons-result__line");
			numbers = Box(result, "dungeons-numbers");
			resultNotes = Text(result, string.Empty, "dungeons-result__notes");
			solidWords = Text(result, string.Empty, "dungeons-small");

			// ── Right: the controls ──
			var right = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
			right.AddToClassList("dungeons-right");
			columns.Add(right);
			BuildControls(right);

			RegisterCallback<GeometryChangedEvent>(evt =>
			{
				bool now = evt.newRect.width < NarrowWidth;
				if (evt.oldRect.width > 0f && now == narrow)
				{
					return;
				}
				narrow = now;
				EnableInClassList("dungeons-page--narrow", narrow);
				int asked = SessionState.GetInt(LegendKey, -1);
				ShowLegend(asked >= 0 ? asked == 1 : !narrow, false);
			});
			RegisterCallback<AttachToPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed += OnUndo;
				EditorApplication.projectChanged += OnProjectChanged;
				EditorSceneManager.sceneOpened += OnSceneOpened;
				EditorSceneManager.newSceneCreated += OnNewScene;
				saver = schedule.Execute(SaveWhenIdle).Every(500);
			});
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed -= OnUndo;
				EditorApplication.projectChanged -= OnProjectChanged;
				EditorSceneManager.sceneOpened -= OnSceneOpened;
				EditorSceneManager.newSceneCreated -= OnNewScene;
				saver?.Pause();
				StopCheck();
				Save();
			});

			string guid = SessionState.GetString(SelectedKey, string.Empty);
			DungeonDesign chosen = guid.Length > 0 ? AssetDatabase.LoadAssetAtPath<DungeonDesign>(AssetDatabase.GUIDToAssetPath(guid)) : null;
			if (chosen == null)
			{
				List<DungeonDesign> all = DungeonDesignLibrary.All();
				chosen = all.Count > 0 ? all[0] : null;
			}
			ShowPart(chosen == null ? DungeonsPart.Start : (DungeonsPart)SessionState.GetInt(PartKey, (int)DungeonsPart.Mine));
			Select(chosen);
		}

		// ── Choosing and changing a design ──

		/// <summary>Shows a design; null shows what to do when there is none.</summary>
		public void Select(DungeonDesign chosen)
		{
			if (design != null && design != chosen)
			{
				Save();
			}
			StopCheck();
			Hide(notice);
			design = chosen;
			placeAsked = false;
			SessionState.SetString(SelectedKey, design != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(design)) : string.Empty);
			// The first entrance looked up reads its whole scene and every biome, which takes a while: the map is shown first.
			place = null;
			belongs = null;
			placeAsked = design != null && !string.IsNullOrEmpty(design.HostScene);
			if (placeAsked)
			{
				schedule.Execute(() =>
				{
					if (placeAsked)
					{
						ReadPlace();
						RefreshControls();
					}
				}).ExecuteLater(60);
			}
			else
			{
				ReadPlace();
			}
			Hold();
			ReadName();
			Generate(false);
			RefreshAll();
			RefreshList();
		}

		/// <summary>Changes the design as one step that can be undone. <paramref name="layout"/> says the map is drawn again.</summary>
		private void Change(string what, Action<DungeonDesign> edit, bool layout = false)
		{
			if (design == null)
			{
				return;
			}
			Undo.RecordObject(design, what);
			edit(design);
			EditorUtility.SetDirty(design);
			saveAt = EditorApplication.timeSinceStartup + SaveAfter;
			if (layout)
			{
				// What was said about the old numbers is no longer true.
				StopCheck();
				Hide(notice);
			}
			AskRefresh(layout);
		}

		/// <summary>Redraws at the next frame, however many changes come before it; slower for a dungeon that takes long to make.</summary>
		private void AskRefresh(bool layout)
		{
			planAsked |= layout;
			namesAsked |= !layout;
			if (refreshAsked)
			{
				return;
			}
			refreshAsked = true;
			schedule.Execute(Refresh).ExecuteLater(planAsked && generateMs > 60.0 ? 150 : 0);
		}

		/// <summary>Does at once what the last changes asked for.</summary>
		public void Refresh()
		{
			refreshAsked = false;
			if (planAsked)
			{
				planAsked = false;
				Generate(true);
			}
			bool names = namesAsked;
			namesAsked = false;
			if (names)
			{
				ReadName();
			}
			RefreshAll();
			if (names)
			{
				RefreshList();
			}
		}

		private void OnUndo()
		{
			if (design == null)
			{
				return;
			}
			ReadPlace();
			AskRefresh(true);
			AskRefresh(false);
		}

		private void OnProjectChanged()
		{
			if (design == null && !string.IsNullOrEmpty(shownPath))
			{
				// Its file was deleted.
				shownPath = null;
				List<DungeonDesign> all = DungeonDesignLibrary.All();
				Select(all.Count > 0 ? all[0] : null);
				return;
			}
			ReadName();
			RefreshList();
			RefreshBar();
		}

		private void SaveWhenIdle()
		{
			if (saveAt > 0.0 && EditorApplication.timeSinceStartup > saveAt)
			{
				Save();
			}
		}

		internal void Save()
		{
			saveAt = 0.0;
			if (design != null && EditorUtility.IsPersistent(design))
			{
				AssetDatabase.SaveAssetIfDirty(design);
			}
		}

		private void ReadName() => nameProblem = design != null ? services.NameProblem(design) : null;

		private void ReadPlace()
		{
			place = null;
			belongs = null;
			placeAsked = false;
			if (design == null)
			{
				return;
			}
			place = services.PlaceOf(design);
			if (place == null && string.IsNullOrEmpty(design.HostScene) && design.Body != null)
			{
				place = services.Free(design.Body, design.Latitude, design.Longitude, design.HeadingDegrees);
			}
			belongs = place != null ? services.Choose(place) : null;
			Hold();
		}

		// ── When another scene is opened ──

		private void TakeStyle()
		{
			if (sheet == null)
			{
				sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath);
				if (sheet != null)
				{
					styleSheets.Add(sheet);
				}
			}
		}

		/// <summary>Keeps what the page shows loaded, with the changes that are not saved yet, whichever scene is opened.</summary>
		private void Hold() => DungeonKeep.Hold(this, sheet, design, place?.Body, place?.Biome, place?.Design);

		private void OnSceneOpened(UnityEngine.SceneManagement.Scene scene, OpenSceneMode mode) => AskFindAgain();

		private void OnNewScene(UnityEngine.SceneManagement.Scene scene, NewSceneSetup setup, NewSceneMode mode) => AskFindAgain();

		private void AskFindAgain()
		{
			if (findAsked)
			{
				return;
			}
			// A build opens several scenes one after another: once is enough, when it is done.
			findAsked = true;
			schedule.Execute(FindAgain);
		}

		/// <summary>
		/// Looks at everything again after another scene was opened: what was unloaded is loaded, the lists and the building are
		/// made anew, and what was chosen and changed stays.
		/// </summary>
		internal void FindAgain()
		{
			findAsked = false;
			TakeStyle();
			if (DungeonKeep.Lost(this))
			{
				ReadPlace();
			}
			Hold();
			if (noticePressed == TakeAway && !DungeonPreview.InScene)
			{
				Hide(notice);
			}
			solidStale = true;
			switch (part)
			{
				case DungeonsPart.Mine:
					AskSolid();
					RefreshAll();
					RefreshList();
					break;
				case DungeonsPart.Start:
					start.Refresh();
					break;
				case DungeonsPart.Kits:
					kitView.Refresh();
					break;
				case DungeonsPart.Rooms:
					rooms.Refresh();
					break;
				case DungeonsPart.Random:
					random.Refresh();
					break;
				case DungeonsPart.Setup:
					setupView.Refresh();
					break;
			}
		}

		// ── The map ──

		private void Generate(bool keepView)
		{
			plan = null;
			facts = null;
			planProblem = null;
			pace = default;
			if (design == null)
			{
				map.ShowNothing("Press \"New dungeon\" to make one.");
				SolidChanged();
				return;
			}
			double from = EditorApplication.timeSinceStartup;
			try
			{
				plan = DungeonDesignLibrary.PlanOf(design);
				facts = new DungeonFacts(plan);
				pace = DungeonPace.Of(plan);
				map.Show(new DungeonMapModel(plan), facts.Tour, keepView);
			}
			catch (Exception e)
			{
				plan = null;
				facts = null;
				planProblem = "No dungeon was found with these settings. Press \"Another one\", or ask for fewer rooms or more floors.";
				if (!(e is InvalidOperationException))
				{
					Debug.LogException(e);
				}
				map.ShowNothing(planProblem);
			}
			generateMs = (EditorApplication.timeSinceStartup - from) * 1000.0;
			SolidChanged();
		}

		private void Another() => Change("Another dungeon", d => d.Seed = DungeonDesignLibrary.RandomSeed(d.Seed), true);

		private void ToggleWalk()
		{
			if (map.Walking)
			{
				map.StopWalk();
			}
			else
			{
				map.StartWalk();
			}
		}

		private void RefreshWalk()
		{
			walkButton.text = map.Walking ? "Stop" : map.Walked > 0f && map.Tour != null && map.Walked < map.Tour.Metres ? "Walk on" : "Play the walk";
			bool show = map.Tour != null && map.Walked > 0f;
			walkWords.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
			if (show)
			{
				bool done = map.Walked >= map.Tour.Metres;
				walkWords.text = (done ? "Back at the entrance" : map.Tour.WordsAt(map.Walked))
					+ $"\n{DungeonFacts.Metres(map.Walked)} of {DungeonFacts.Metres(map.Tour.Metres)} m";
			}
		}

		private void RefreshTabs()
		{
			floorTabs.Clear();
			if (plan != null)
			{
				Tab("Whole dungeon", "Every floor at once.", map.Whole, () => map.ShowWhole());
				foreach (int y in DungeonFacts.Levels(plan))
				{
					int floor = y;
					Tab(DungeonFacts.FloorName(plan, y), null, !map.Whole && map.Level == y, () => map.ShowFloor(floor));
				}
			}
			mapTab.EnableInClassList("dungeons-tab--on", !threeD);
			solidTab.EnableInClassList("dungeons-tab--on", threeD);
			kitsTab.EnableInClassList("dungeons-tab--on", map.ByKit);
			Show(kitsTab, !threeD && plan?.Settings?.Mix != null && plan.Settings.Mix.Any);
			Show(walkButton, !threeD);
			Show(wayButton, !threeD);
			wayButton.EnableInClassList("dungeons-tab--on", map.ShowWay);
			wayButton.SetEnabled(map.Tour != null);
			Show(legendButton, !threeD);
			walkButton.SetEnabled(map.Tour != null);
			if (threeD)
			{
				solid.Cut(map.Whole ? int.MaxValue : map.Level);
			}
			RefreshWalk();
		}

		private void Tab(string words, string tip, bool on, Action press)
		{
			Button tab = Press(floorTabs, words, tip, press);
			tab.AddToClassList("dungeons-tab");
			tab.EnableInClassList("dungeons-tab--on", on);
		}

		private void ShowLegend(bool show, bool asked)
		{
			legendOn = show;
			Show(legend, show && !threeD);
			legendButton.EnableInClassList("dungeons-tab--on", show);
			if (asked)
			{
				SessionState.SetInt(LegendKey, show ? 1 : 0);
			}
		}

		private void RefreshLegend()
		{
			legend.Clear();
			if (plan == null)
			{
				return;
			}
			if (map.ByKit)
			{
				List<string> kits = plan.Settings?.Mix != null ? plan.Settings.Mix.Names() : new List<string>();
				for (int i = 0; i < kits.Count; i++)
				{
					Color colour = DungeonMapColours.Kit(i);
					LegendMark(DungeonKitBook.Name(kits[i]), p => Fill(p, colour, new Vector2(1, 1), new Vector2(15, 1), new Vector2(15, 13), new Vector2(1, 13)));
				}
			}
			foreach ((RoomRole role, string words) in DungeonMapColours.Legend)
			{
				if (!map.ByKit && plan.Spaces.Exists(s => s.IsRoom && s.Role == role))
				{
					Color colour = DungeonMapColours.Role(role);
					LegendMark(words, p => Fill(p, colour, new Vector2(1, 1), new Vector2(15, 1), new Vector2(15, 13), new Vector2(1, 13)));
				}
			}
			if (facts.Locks > 0)
			{
				LegendMark("Key", p => Round(p, DungeonMapColours.Lock(0)));
				LegendMark("Its lock", p => Fill(p, DungeonMapColours.Lock(0), new Vector2(3, 2), new Vector2(13, 2), new Vector2(13, 12), new Vector2(3, 12)));
			}
			if (facts.OneWays > 0)
			{
				LegendMark("One-way door", p =>
				{
					Stroke(p, Color.white, 2f, new Vector2(1, 7), new Vector2(9, 7));
					Fill(p, Color.white, new Vector2(15, 7), new Vector2(8, 2), new Vector2(8, 12));
				});
			}
			if (facts.Secrets > 0)
			{
				LegendMark("False wall", p =>
				{
					Stroke(p, DungeonMapColours.HiddenDoor, 3f, new Vector2(1, 7), new Vector2(6, 7));
					Stroke(p, DungeonMapColours.HiddenDoor, 3f, new Vector2(10, 7), new Vector2(15, 7));
				});
			}
			if (facts.Stairs > 0)
			{
				LegendMark("Stairs up", p => StairMark(p, Color.white));
				LegendMark("Stairs down", p => StairMark(p, DungeonMapColours.Down));
			}
			if (facts.Holes > 0)
			{
				LegendMark("Hole", p =>
				{
					Round(p, DungeonMapColours.HoleRim);
					p.fillColor = DungeonMapColours.Hole;
					p.BeginPath();
					p.Arc(new Vector2(8, 7), 4f, 0f, 360f);
					p.Fill();
				});
			}
			if (facts.Views > 0)
			{
				LegendMark("View", p => Stroke(p, DungeonMapColours.View, 3f, new Vector2(1, 7), new Vector2(15, 7)));
			}
			if (facts.Traps > 0)
			{
				LegendMark("Trap", p => Fill(p, DungeonMapColours.Trap, new Vector2(8, 1), new Vector2(14, 12), new Vector2(2, 12)));
			}
			LegendOfRooms();
			if (map.ShowWay && facts.Tour != null)
			{
				LegendMark("Way to the boss", p => Stroke(p, DungeonMapColours.WayIn, 3f, new Vector2(1, 7), new Vector2(15, 7)));
				LegendMark("Way back out", p => Stroke(p, DungeonMapColours.WayOut, 3f, new Vector2(1, 7), new Vector2(15, 7)));
			}
		}

		/// <summary>What is inside rooms that are more than a flat floor, as far as this dungeon has it.</summary>
		private void LegendOfRooms()
		{
			bool raised = false, wet = false, ledge = false, low = false, window = false;
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				raised |= s.Rise > 0;
				wet |= s.Wet;
				for (int side = 0; side < 4; side++)
				{
					ledge |= s[side] == EdgeKind.Ledge;
					low |= s[side] == EdgeKind.Low;
					window |= s[side] == EdgeKind.Window;
				}
			}
			if (raised)
			{
				Color floor = DungeonMapColours.Role(RoomRole.Normal);
				LegendMark("The lighter, the higher", p =>
				{
					for (int i = 0; i < 4; i++)
					{
						Fill(p, DungeonMapColours.Raised(floor, i, false), new Vector2(i * 4, 1), new Vector2(i * 4 + 4, 1), new Vector2(i * 4 + 4, 13), new Vector2(i * 4, 13));
					}
				});
			}
			if (wet)
			{
				LegendMark("Water", p => Fill(p, DungeonMapColours.Raised(DungeonMapColours.Role(RoomRole.Normal), 0f, true), new Vector2(1, 1), new Vector2(15, 1), new Vector2(15, 13), new Vector2(1, 13)));
			}
			if (ledge)
			{
				LegendMark("Ledge, one jumps down", p =>
				{
					Stroke(p, DungeonMapColours.Down, 2f, new Vector2(1, 4), new Vector2(15, 4));
					for (int i = 0; i < 3; i++)
					{
						Stroke(p, DungeonMapColours.Down, 2f, new Vector2(3 + i * 5, 4), new Vector2(3 + i * 5, 10));
					}
				});
			}
			if (plan.Piers.Count > 0)
			{
				LegendMark("Pier", p => Round(p, DungeonMapColours.Pier));
			}
			if (low)
			{
				LegendMark("Low wall", p => Stroke(p, DungeonMapColours.Pier, 3f, new Vector2(1, 7), new Vector2(15, 7)));
			}
			if (window)
			{
				LegendMark("Barred window", p =>
				{
					Stroke(p, DungeonMapColours.Wall, 1.5f, new Vector2(1, 7), new Vector2(15, 7));
					for (int i = 0; i < 4; i++)
					{
						Stroke(p, DungeonMapColours.Window, 2f, new Vector2(2 + i * 4, 4), new Vector2(2 + i * 4, 10));
					}
				});
			}
			if (plan.Landmarks.Count > 0)
			{
				LegendMark("Landmark", p => DungeonMapView.Diamond(p, new Vector2(8, 7), 6f));
			}
		}

		private void LegendMark(string words, Action<Painter2D> draw)
		{
			VisualElement entry = Box(legend, "dungeons-legend__entry");
			VisualElement mark = Box(entry, "dungeons-legend__mark");
			mark.generateVisualContent += context => draw(context.painter2D);
			Text(entry, words, null);
		}

		private static void Fill(Painter2D painter, Color colour, params Vector2[] corners)
		{
			painter.fillColor = colour;
			painter.BeginPath();
			painter.MoveTo(corners[0]);
			for (int i = 1; i < corners.Length; i++)
			{
				painter.LineTo(corners[i]);
			}
			painter.ClosePath();
			painter.Fill();
		}

		private static void Stroke(Painter2D painter, Color colour, float width, Vector2 from, Vector2 to)
		{
			painter.strokeColor = colour;
			painter.lineWidth = width;
			painter.BeginPath();
			painter.MoveTo(from);
			painter.LineTo(to);
			painter.Stroke();
		}

		private static void StairMark(Painter2D painter, Color colour)
		{
			for (int i = 0; i < 4; i++)
			{
				Stroke(painter, new Color(1f, 1f, 1f, 0.4f), 1f, new Vector2(2 + i * 4, 2), new Vector2(2 + i * 4, 12));
			}
			Stroke(painter, colour, 2f, new Vector2(1, 7), new Vector2(9, 7));
			Fill(painter, colour, new Vector2(15, 7), new Vector2(9, 3), new Vector2(9, 11));
		}

		private static void Round(Painter2D painter, Color colour)
		{
			painter.fillColor = colour;
			painter.BeginPath();
			painter.Arc(new Vector2(8, 7), 6f, 0f, 360f);
			painter.Fill();
		}

		private void RefreshResult()
		{
			result.style.display = design != null ? DisplayStyle.Flex : DisplayStyle.None;
			bool good = facts != null && facts.Ok;
			resultLine.text = facts != null ? facts.ResultWords : planProblem ?? string.Empty;
			resultLine.EnableInClassList("dungeons-result__line--good", good);
			resultLine.EnableInClassList("dungeons-result__line--bad", !good);
			numbers.Clear();
			if (facts != null)
			{
				foreach ((string number, string name) in facts.Numbers())
				{
					VisualElement entry = Box(numbers, "dungeons-number");
					Text(entry, number, "dungeons-number__value");
					Text(entry, name, "dungeons-number__name");
				}
			}
			bool notes = plan != null && plan.Notes.Count > 0;
			resultNotes.style.display = notes ? DisplayStyle.Flex : DisplayStyle.None;
			resultNotes.text = notes ? "Not quite as asked: " + string.Join(" ", DungeonKitBook.Plain(plan.Notes)) : string.Empty;
		}

		// ── The bar ──

		private void RefreshAll()
		{
			RefreshTabs();
			RefreshLegend();
			RefreshResult();
			RefreshControls();
			RefreshBar();
		}

		/// <summary>Why the scene cannot be built now, or null when it can.</summary>
		public string WhyNot()
		{
			if (design == null)
			{
				return "Make a dungeon first";
			}
			if (facts == null || !facts.Ok)
			{
				return "Press \"Another one\" first";
			}
			if (string.IsNullOrEmpty(design.HostScene) && design.Body == null)
			{
				return "Pick an entrance to build it";
			}
			if (nameProblem != null)
			{
				return "Give it another name first";
			}
			return null;
		}

		private void RefreshBar()
		{
			bool any = design != null;
			title.text = any ? DungeonDesignLibrary.Title(design) : "Dungeons";
			DungeonBuildState now = any ? DungeonBuildStates.Of(design) : DungeonBuildState.NotBuilt;
			string why = WhyNot();
			state.text = !any ? "Design a dungeon and build its scene" : DungeonBuildStates.Words(now) + (why != null ? ". " + why : string.Empty);
			stateDot.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
			Dot(stateDot, now);
			int at = any ? listed.IndexOf(shownPath) : -1;
			if (at >= 0)
			{
				list.RefreshItem(at);
			}
			anotherButton.SetEnabled(any);
			checkButton.SetEnabled(any);
			checkButton.text = check != null ? "Stop checking" : CheckWords;
			bool scene = now == DungeonBuildState.Built || now == DungeonBuildState.Changed;
			openButton.SetEnabled(scene);
			atlasButton.SetEnabled(any && (scene || !string.IsNullOrEmpty(design.HostScene)));
			buildButton.SetEnabled(why == null);
			buildButton.text = scene ? "Build again" : "Build scene";
			buildButton.tooltip = why ?? "Makes the dungeon's scene and links its entrance. Building again replaces only what was made before.";
			placeSection?.EnableInClassList("dungeons-section--next", any && string.IsNullOrEmpty(design.HostScene) && design.Body == null);
		}

		private static void Dot(VisualElement dot, DungeonBuildState now)
		{
			dot.EnableInClassList("dungeons-dot--built", now == DungeonBuildState.Built);
			dot.EnableInClassList("dungeons-dot--changed", now == DungeonBuildState.Changed);
			dot.EnableInClassList("dungeons-dot--gone", now == DungeonBuildState.SceneGone);
		}

		public void Build() => Build(null, null);

		/// <summary>Builds the scene of the dungeon shown.</summary>
		/// <param name="made">What to say of a new one after its name when it is built; null for one that was there.</param>
		private void Build(string made, List<string> notes)
		{
			if (planAsked)
			{
				Refresh();
			}
			if (design == null || WhyNot() != null)
			{
				RefreshBar();
				return;
			}
			if (services.Tools.IsByHand != null && services.Tools.IsByHand(design)
				&& !services.Ask("Build it again?", "You changed this dungeon by hand. Building it again loses that.", "Build again"))
			{
				return;
			}
			StopCheck();
			map.StopWalk();
			DungeonDesignLibrary.MatchFile(design);
			shownPath = AssetDatabase.GetAssetPath(design);
			Save();
			DungeonBuildOutcome outcome;
			string name = DungeonDesignLibrary.Title(design);
			try
			{
				outcome = services.Build(design, (words, done) => EditorUtility.DisplayProgressBar("Building " + name, words, done));
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				outcome = new DungeonBuildOutcome { Problem = e.Message };
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			if (outcome.Success && design != null)
			{
				DungeonBuildStates.Remember(design);
				Save();
				string took = outcome.Seconds >= 1.0 ? $", in {outcome.Seconds:0} seconds" : string.Empty;
				Say("dungeons-notice--good", made != null ? $"{name} is made and built{took}. {made} Look round it with \"Open scene\", or change it here and press \"Build again\"."
					: $"{name} is built{took}. Press \"Open scene\" to look round it.", All(notes, outcome.Notes));
			}
			else
			{
				Say("dungeons-notice--bad", (made != null ? $"{name} is made, but its scene was not built: " : "It was not built: ") + outcome.Problem, All(notes, outcome.Notes));
			}
			ReadPlace();
			ReadName();
			RefreshAll();
			RefreshList();
		}

		private static List<string> All(List<string> before, List<string> after)
		{
			var all = new List<string>(before ?? new List<string>());
			all.AddRange(after);
			return all;
		}

		private void OpenScene()
		{
			if (design != null && !string.IsNullOrEmpty(design.ScenePath) && System.IO.File.Exists(design.ScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				EditorSceneManager.OpenScene(design.ScenePath, OpenSceneMode.Single);
			}
		}

		private void ShowOnAtlas()
		{
			if (design != null)
			{
				Save();
				services.ShowOnAtlas(design.Entry != null ? design.SceneName : design.HostScene);
			}
		}

		// ── The deeper check ──

		private void ToggleCheck()
		{
			if (check != null)
			{
				StopCheck();
				RefreshBar();
				return;
			}
			StartCheck();
		}

		private static string CheckWords => $"Try {DungeonDeepCheck.Count} seeds";

		/// <summary>Starts trying the settings with many seeds, a few each frame.</summary>
		public void StartCheck()
		{
			if (design == null)
			{
				return;
			}
			DungeonSettings settings = design.Settings.Clone();
			if (design.Exterior == DungeonExterior.None)
			{
				settings.Vistas = 0;
			}
			// Once its kits are there the pieces are laid too, and not only the plans walked.
			bool kits = settings.Mix != null && settings.Mix.Any && DungeonKitLibrary.Of(settings.Mix, services.Kit, out _) != null;
			check = new DungeonDeepCheck(settings, design.Seed, DungeonDeepCheck.Count, kits ? one => services.Refusal(design, one) : (Func<DungeonPlan, string>)null);
			checkTicker = schedule.Execute(CheckOn).Every(20);
			Say(null, "Making one after another…", null);
			Show(noticeProgress, true);
			noticeProgress.value = 0f;
			noticeProgress.title = string.Empty;
			Hide(noticeClose);
			RefreshBar();
		}

		private void CheckOn()
		{
			if (check == null)
			{
				return;
			}
			check.Step(16.0);
			if (!check.Finished)
			{
				noticeProgress.value = check.Progress;
				noticeProgress.title = $"{check.Done} of {check.Total}";
				return;
			}
			DungeonDeepCheck finished = check;
			StopCheck();
			Say(finished.Ok ? "dungeons-notice--good" : "dungeons-notice--bad", finished.Words(), finished.Unmet());
			RefreshBar();
		}

		private void StopCheck()
		{
			checkTicker?.Pause();
			checkTicker = null;
			if (check == null)
			{
				return;
			}
			check = null;
			Hide(notice);
		}

		/// <summary>Says what just happened, under the bar, until it is closed.</summary>
		/// <param name="look">"dungeons-notice--good", "dungeons-notice--bad", or null for neither.</param>
		/// <param name="button">What a button beside it says, and what it does; none when null.</param>
		public void Say(string look, string words, IReadOnlyList<string> notes, string button = null, Action pressed = null)
		{
			notice.style.display = DisplayStyle.Flex;
			notice.EnableInClassList("dungeons-notice--good", look == "dungeons-notice--good");
			notice.EnableInClassList("dungeons-notice--bad", look == "dungeons-notice--bad");
			noticeTitle.text = words;
			Hide(noticeProgress);
			noticeButton.text = button ?? string.Empty;
			noticePressed = pressed;
			Show(noticeButton, button != null);
			Show(noticeClose, true);
			noticeNotes.Clear();
			noticeNotes.style.display = notes != null && notes.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
			if (notes != null)
			{
				foreach (string note in notes)
				{
					noticeNotes.Add(new Label("- " + note));
				}
			}
		}

		// ── The list ──

		private void RefreshList()
		{
			listed = new List<string>();
			foreach (DungeonDesign one in DungeonDesignLibrary.All())
			{
				listed.Add(AssetDatabase.GetAssetPath(one));
			}
			DungeonUi.Fill(list, listed, design != null ? listed.IndexOf(shownPath) : -1);
			Show(list, listed.Count > 0);
			listHelp.text = listed.Count == 0
				? "No dungeons yet.\n\n1. Press New dungeon\n2. Pick a land\n3. Press Make this dungeon"
				: "Right-click a dungeon to copy or delete it.";
		}

		private DungeonDesign At(int index) => index >= 0 && index < listed.Count ? AssetDatabase.LoadAssetAtPath<DungeonDesign>(listed[index]) : null;

		private VisualElement MakeItem()
		{
			var item = new VisualElement();
			item.AddToClassList("dungeons-item");
			Text(item, string.Empty, "dungeons-item__name");
			Text(item, string.Empty, "dungeons-item__place");
			VisualElement row = Box(item, "dungeons-item__state");
			Box(row, "dungeons-dot");
			Text(row, string.Empty, "dungeons-item__words");
			item.AddManipulator(new ContextualMenuManipulator(evt =>
			{
				int index = (int)item.userData;
				evt.menu.AppendAction("Make a copy", _ => Select(DungeonDesignLibrary.Copy(At(index))));
				evt.menu.AppendAction("Show the file", _ => EditorGUIUtility.PingObject(At(index)));
				evt.menu.AppendSeparator();
				evt.menu.AppendAction("Delete the design…", _ => Delete(At(index)));
			}));
			return item;
		}

		private void BindItem(VisualElement item, int index)
		{
			item.userData = index;
			DungeonDesign one = At(index);
			string name = one != null ? DungeonDesignLibrary.Title(one) : "Missing";
			Label title = item.Q<Label>(className: "dungeons-item__name");
			title.text = title.tooltip = name;
			item.Q<Label>(className: "dungeons-item__place").text = one != null ? DungeonDesignLibrary.PlaceWords(one) : string.Empty;
			DungeonBuildState now = one != null ? DungeonBuildStates.Of(one) : DungeonBuildState.NotBuilt;
			Dot(item.Q<VisualElement>(className: "dungeons-dot"), now);
			item.Q<Label>(className: "dungeons-item__words").text = DungeonBuildStates.Words(now);
		}

		private void Delete(DungeonDesign one)
		{
			if (one == null)
			{
				return;
			}
			string name = DungeonDesignLibrary.Title(one);
			bool built = DungeonPlaces.Made(one);
			if (!EditorUtility.DisplayDialog("Delete " + name + "?",
				"The design is deleted and cannot be brought back." + (built ? "\n\nIts built scene stays in the project." : string.Empty), "Delete", "Keep"))
			{
				return;
			}
			bool wasShown = one == design;
			AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(one));
			if (wasShown)
			{
				design = null;
				List<DungeonDesign> all = DungeonDesignLibrary.All();
				Select(all.Count > 0 ? all[0] : null);
			}
			else
			{
				RefreshList();
			}
		}
	}
}
#endif
