#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Draws a room: tools on the left, the map of one level in the middle with all levels under it, and on the right what the
	/// room is for, whether it can be used, and saving it. What is drawn is checked with every stroke.
	/// </summary>
	public sealed class RoomDesigner : VisualElement
	{
		private const string TextKey = "FishMMO.Dungeons.Drawing", NameKey = "FishMMO.Dungeons.DrawingOf", SourceKey = "FishMMO.Dungeons.DrawingFrom";
		private const string UndoName = "Draw a room";

		private static readonly (string group, RoomTool tool, string name, string tip, string icon)[] Tools =
		{
			("Floor", RoomTool.Floor, "Floor", "A floor to walk on.", "..\n.."),
			("Floor", RoomTool.Raised1, "Raised 1", "A floor a quarter of a level higher: one can jump up to it, or down.", "1.\n11"),
			("Floor", RoomTool.Raised2, "Raised 2", "Half a level higher. It needs steps to get up.", "2.\n22"),
			("Floor", RoomTool.Raised3, "Raised 3", "Three quarters of a level higher.", "3.\n33"),
			("Floor", RoomTool.Air, "Open air", "No floor: one looks down on the level below.", "::\n::"),
			("Floor", RoomTool.Erase, "Take away", "Takes away what stands there, and then the cell. The right mouse button does it with any tool.", ".\n"),
			("Up and down", RoomTool.Stair, "Stair", "Two cells, to the next level. R turns it.", ".>>"),
			("Up and down", RoomTool.Step, "Step", "One cell, up one or two quarters. Several in a row share the climb. R turns it.", ".e1"),
			("Walls", RoomTool.Cut, "Cut corner", "A slanting wall across a cell.", "/.\n.."),
			("Walls", RoomTool.Round2, "Round 2", "A round corner two cells wide. Press the outermost cell.", "oo\noo"),
			("Walls", RoomTool.Round3, "Round 3", "A round corner three cells wide. Press the outermost cell.", "xoo\noo.\no.."),
			("Walls", RoomTool.LowWall, "Low wall", "As high as one's waist, on the nearest side of a cell.", "..\n..\nlow 0,0,s 1,0,s"),
			("Walls", RoomTool.Door, "Door place", "Doors come only where these are. Without any they come anywhere.", "D.\n.."),
			("Walls", RoomTool.Exit, "Way out", "Where the way out after the boss goes.", ".E\n.."),
			("In it", RoomTool.Pier, "Pier", "A thick pier up to the ceiling, on a corner of the grid. It is cover.", "..\n..\npier 1,1"),
			("In it", RoomTool.LowPier, "Low pier", "As high as one's chest.", "..\n..\npier 1,1 low"),
			("In it", RoomTool.Landmark, "Landmark", "Something large the room is known by. R turns it.", ".\nland Altar 0,0 s 1.4"),
			("In it", RoomTool.Water, "Water", "A floor under water, ankle deep.", "~~\n~~"),
			("In it", RoomTool.Rubble, "Rubble", "A floor with a pile of rubble.", "##\n##"),
			("In it", RoomTool.Hole, "Hole", "A broken floor: one drops to the floor below.", "..\n.!"),
			("In it", RoomTool.Ledge, "No railing", "A floor one can step off everywhere: its drops have no railing.", "__\n__"),
			("In it", RoomTool.Mark, "Place for…", "Where the boss, a guard, a chest or a key goes.", ".\nmark boss 0,0"),
		};

		private readonly DungeonsPage page;
		private readonly Action back;
		private readonly RoomCanvas canvas;
		private readonly Dictionary<RoomTool, Button> toolButtons = new Dictionary<RoomTool, Button>();
		private readonly List<Button> sideButtons = new List<Button>();
		private readonly VisualElement sideRow, pieceRow, markRow, levelRow, chips, checks;
		private readonly TextField nameField, aboutField;
		private readonly Label toolWords, checkTitle, strokeWords;
		private readonly Slider weight;
		private readonly Button saveHere, saveAll;
		private readonly List<Action> refreshers = new List<Action>();
		private RoomDrawingState state;
		private RoomDraft room;
		private int level;
		/// <summary>The room this was when it was opened for changing, and where that came from; empty for a new one.</summary>
		private string was = string.Empty;
		private RoomSource from;
		private bool checkAsked;

		public RoomDesigner(DungeonsPage page, Action back)
		{
			this.page = page;
			this.back = back;
			AddToClassList("dungeons-middle");
			state = ScriptableObject.CreateInstance<RoomDrawingState>();
			state.hideFlags = HideFlags.HideAndDontSave;

			VisualElement bar = Box(this, "dungeons-tabs");
			Press(bar, "Back to the rooms", "What is drawn here stays until you draw another.", () => back());
			Press(bar, "Undo", "Ctrl+Z", Undo.PerformUndo);
			Press(bar, "Redo", "Ctrl+Y", Undo.PerformRedo);
			Press(bar, "Turn", "A quarter turn to the right.", () => Change("Turn a room", r => r.TurnRight()));
			Press(bar, "Mirror", "East for west.", () => Change("Mirror a room", r => r.Mirror()));
			Press(bar, "Trim", "Takes off empty columns and rows at the edges.", () => Change("Trim a room", r => r.Trim()));
			Box(bar, "dungeons-tabs__space");
			strokeWords = Text(bar, string.Empty, "dungeons-small");
			strokeWords.AddToClassList("dungeons-small--warn");

			VisualElement columns = Box(this, "dungeons-columns");

			// ── The tools ──
			ScrollView left = Scroll(columns, "dungeons-tools");
			string group = null;
			VisualElement tools = null;
			foreach ((string group, RoomTool tool, string name, string tip, string icon) each in Tools)
			{
				if (each.group != group)
				{
					Text(left, group = each.group, "dungeons-section__sub");
					tools = Box(left, "dungeons-tools__group");
				}
				RoomTool tool = each.tool;
				Button press = Press(tools, string.Empty, each.tip, () => Take(tool));
				press.AddToClassList("dungeons-tool");
				var picture = new RoomPicture();
				picture.Show(RoomDraft.Read("level 0\n" + each.icon));
				press.Add(picture);
				Text(press, each.name, null).pickingMode = PickingMode.Ignore;
				toolButtons.Add(tool, press);
			}
			toolWords = Text(left, string.Empty, "dungeons-small");
			sideRow = Box(left, "dungeons-uses");
			foreach (string side in new[] { "North", "East", "South", "West" })
			{
				int one = sideButtons.Count;
				Button press = Press(sideRow, side, "Which way it goes up, or looks. R turns it.", () => Turn(one));
				press.AddToClassList("dungeons-tab");
				sideButtons.Add(press);
			}
			pieceRow = Box(left, null);
			var pieces = new List<string>(DungeonDressing.LandmarkNames);
			var piece = new PopupField<string>(pieces, Mathf.Max(0, pieces.IndexOf("Altar")), DungeonKitBook.Spaced, DungeonKitBook.Spaced);
			piece.RegisterValueChangedCallback(evt => canvas.Brush.Piece = evt.newValue);
			pieceRow.Add(piece);
			var scale = new Slider("Size", 1f, 2.5f) { value = 1.5f, showInputField = true };
			scale.RegisterValueChangedCallback(evt => canvas.Brush.Scale = Mathf.Round(evt.newValue * 10f) / 10f);
			pieceRow.Add(scale);
			markRow = Box(left, null);
			var marks = new List<RoomMarkKind>((RoomMarkKind[])Enum.GetValues(typeof(RoomMarkKind)));
			var mark = new PopupField<RoomMarkKind>(marks, 0, MarkWords, MarkWords);
			mark.RegisterValueChangedCallback(evt => canvas.Brush.Mark = evt.newValue);
			markRow.Add(mark);

			// ── The map ──
			VisualElement middle = Box(columns, "dungeons-middle");
			canvas = new RoomCanvas { Begins = Begin, Changed = Changed, Refused = why => strokeWords.text = why, LinePressed = AskLine };
			middle.Add(canvas);
			levelRow = Box(middle, "dungeons-levels");

			// ── What it is, and whether it is right ──
			ScrollView right = Scroll(columns, "dungeons-right");
			VisualElement what = Section(right, "What it is");
			nameField = new TextField("Name") { isDelayed = true };
			nameField.RegisterValueChangedCallback(evt => Change("Name a room", r => r.Name = evt.newValue.Trim()));
			what.Add(nameField);
			aboutField = new TextField("What it is like") { isDelayed = true, multiline = true, tooltip = "What it is like to come into it, in a sentence." };
			aboutField.style.whiteSpace = WhiteSpace.Normal;
			aboutField.RegisterValueChangedCallback(evt => Change("Describe a room", r => r.About = evt.newValue));
			what.Add(aboutField);
			chips = Box(what, null);
			Chips("What it is for", (RoomRole[])Enum.GetValues(typeof(RoomRole)), RoomBook.RoleWords, r => r.Roles);
			Chips("Which dungeons it suits", (DungeonStyle[])Enum.GetValues(typeof(DungeonStyle)), DungeonStyles.Name, r => r.Styles);
			Chips("How it can be made", (SpaceForm[])Enum.GetValues(typeof(SpaceForm)), DungeonKitBook.FormWords, r => r.Forms);
			weight = new Slider("How often", 0.1f, 3f) { showInputField = true, tooltip = "Next to other rooms: 1 is usual." };
			weight.RegisterValueChangedCallback(evt =>
			{
				float value = Mathf.Round(evt.newValue * 10f) / 10f;
				if (!Mathf.Approximately(value, room.Weight))
				{
					Change("How often a room is used", r => r.Weight = value);
				}
			});
			what.Add(weight);

			VisualElement check = Section(right, "Can it be used?");
			checkTitle = Text(check, string.Empty, "dungeons-fit");
			checks = Box(check, null);

			VisualElement save = Section(right, "Save it");
			saveHere = Press(save, string.Empty, "Only this dungeon gets it. It is laid out again with it.", () => Save(false));
			saveHere.AddToClassList("dungeons-pick");
			saveAll = Press(save, "For every new dungeon", "It goes into the project's rooms: every dungeon made from now on can use it, and the one that is open now. Dungeons made before stay as they are.", () => Save(true));
			saveAll.AddToClassList("dungeons-pick");
			saveAll.AddToClassList("dungeons-go");

			RegisterCallback<KeyDownEvent>(evt =>
			{
				if (evt.keyCode == KeyCode.R && (evt.target is Button || !(evt.target is TextElement)))
				{
					Turn((canvas.Brush.Side + 1) & 3);
					evt.StopPropagation();
				}
			});
			RegisterCallback<AttachToPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed += Undone;
				AssemblyReloadEvents.beforeAssemblyReload += Close;
			});
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed -= Undone;
				AssemblyReloadEvents.beforeAssemblyReload -= Close;
			});
			Take(RoomTool.Floor);
			Restore();
		}

		public RoomCanvas Canvas => canvas;
		public RoomDraft Room => room;
		public int Level => level;

		/// <summary>Whether something is on the table that was not saved.</summary>
		public static bool HasDrawing => !string.IsNullOrEmpty(SessionState.GetString(TextKey, string.Empty));

		private static string MarkWords(RoomMarkKind kind)
		{
			switch (kind)
			{
				case RoomMarkKind.Boss: return "The boss";
				case RoomMarkKind.Foe: return "Somebody who lives there";
				case RoomMarkKind.Guard: return "A guard at a door or stair";
				case RoomMarkKind.Lookout: return "An archer on a height";
				case RoomMarkKind.Key: return "The key";
				case RoomMarkKind.View: return "A seat with a view";
				default: return "A chest";
			}
		}

		// ── What is on the table ──────────────────────────────────────

		/// <summary>Puts a room on the table.</summary>
		/// <param name="changing">The room it takes the place of when it is saved where it came from; null for a new one.</param>
		public void Open(RoomDraft draft, RoomEntry changing = null)
		{
			was = changing != null ? changing.Name : string.Empty;
			from = changing != null ? changing.Source : RoomSource.Game;
			SessionState.SetString(NameKey, was);
			SessionState.SetInt(SourceKey, (int)from);
			// Kept for later from the first change on: before that there is nothing to lose.
			SessionState.EraseString(TextKey);
			Undo.ClearUndo(state);
			state.Text = draft.Write();
			state.Level = 0;
			Read();
		}

		private void Restore()
		{
			was = SessionState.GetString(NameKey, string.Empty);
			from = (RoomSource)SessionState.GetInt(SourceKey, 0);
			string text = SessionState.GetString(TextKey, string.Empty);
			state.Text = text.Length > 0 ? text : RoomDraft.Plain().Write();
			Read();
		}

		private void Read()
		{
			room = RoomDraft.Read(state.Text);
			level = Mathf.Clamp(state.Level, 0, room.Levels - 1);
			strokeWords.text = string.Empty;
			Refresh();
		}

		/// <summary>Shows what undo or redo made of the room.</summary>
		internal void Undone()
		{
			if (state != null && state.Text != room.Write())
			{
				SessionState.SetString(TextKey, state.Text);
				Read();
			}
		}

		/// <summary>Changes the room as one step that can be undone.</summary>
		public void Change(string what, Action<RoomDraft> edit)
		{
			Begin(what);
			edit(room);
			Changed();
			Refresh();
		}

		private void Begin(string what)
		{
			// Every stroke is a step of its own, however many there are in a moment.
			Undo.IncrementCurrentGroup();
			// Whole, and not by what changes in this frame: a stroke goes on over many.
			Undo.RegisterCompleteObjectUndo(state, UndoName + ": " + what);
			strokeWords.text = string.Empty;
		}

		private void Changed()
		{
			level = Mathf.Clamp(level, 0, room.Levels - 1);
			state.Text = room.Write();
			state.Level = level;
			SessionState.SetString(TextKey, state.Text);
			canvas.Show(room, level);
			if (!checkAsked)
			{
				checkAsked = true;
				// Not for every cell of a stroke.
				schedule.Execute(() =>
				{
					checkAsked = false;
					RefreshLevels();
					Check();
				}).ExecuteLater(120);
			}
		}

		// ── The tools ─────────────────────────────────────────────────

		/// <summary>Takes a tool in hand.</summary>
		public void Take(RoomTool tool)
		{
			canvas.Brush.Tool = tool;
			foreach (KeyValuePair<RoomTool, Button> each in toolButtons)
			{
				each.Value.EnableInClassList("dungeons-tool--on", each.Key == tool);
			}
			toolWords.text = Array.Find(Tools, one => one.tool == tool).tip;
			Show(sideRow, RoomBrush.Turns(tool));
			Show(pieceRow, tool == RoomTool.Landmark);
			Show(markRow, tool == RoomTool.Mark);
			Turn(canvas.Brush.Side);
		}

		private void Turn(int side)
		{
			canvas.Brush.Side = side;
			for (int i = 0; i < sideButtons.Count; i++)
			{
				sideButtons[i].EnableInClassList("dungeons-tab--on", i == side);
			}
			canvas.MarkDirtyRepaint();
		}

		private void AskLine(bool column, int line, Rect under)
		{
			string what = column ? "column" : "row";
			var menu = new GenericMenu();
			int now = room.StretchOf(column, line);
			void Add(string words, bool on, Action pressed) => menu.AddItem(new GUIContent(words), on, () => pressed());
			Add("Laid as it is drawn", now == 0, () => Change("Stretch a room", r => r.SetStretch(column, line, 0)));
			foreach (int most in new[] { 1, 2, 3, 4 })
			{
				int count = most;
				Add($"Up to {count} more like it, to make the room larger", now == count, () => Change("Stretch a room", r => r.SetStretch(column, line, count)));
			}
			menu.AddSeparator(string.Empty);
			Add($"Put another {what} like it beside it", false, () =>
			{
				if ((column ? room.Columns : room.Rows) < RoomPreset.MostCells)
				{
					Change("Add a " + what, r => r.Double(column, line));
				}
			});
			Add($"Take this {what} out", false, () => Change("Take out a " + what, r => r.Remove(column, line)));
			menu.DropDown(under);
		}

		// ── What is shown ─────────────────────────────────────────────

		private void Chips<T>(string words, T[] values, Func<T, string> name, Func<RoomDraft, List<T>> read)
		{
			Text(chips, words, "dungeons-section__sub");
			VisualElement row = Box(chips, "dungeons-uses");
			foreach (T each in values)
			{
				T value = each;
				Button chip = Press(row, name(value), null, () => Change(words, r =>
				{
					if (!read(r).Remove(value))
					{
						read(r).Add(value);
					}
				}));
				chip.AddToClassList("dungeons-tab");
				refreshers.Add(() => chip.EnableInClassList("dungeons-tab--on", read(room).Contains(value)));
			}
		}

		/// <summary>Shows everything anew.</summary>
		public void Refresh()
		{
			nameField.SetValueWithoutNotify(room.Name);
			aboutField.SetValueWithoutNotify(room.About);
			weight.SetValueWithoutNotify(room.Weight);
			foreach (Action refresh in refreshers)
			{
				refresh();
			}
			DungeonDesign design = page.Design;
			saveHere.SetEnabled(design != null);
			saveHere.text = design != null ? $"Only in \"{DungeonDesignLibrary.Title(design)}\"" : "Only in one dungeon (none is open)";
			canvas.Show(room, level);
			RefreshLevels();
			Check();
		}

		private void RefreshLevels()
		{
			levelRow.Clear();
			for (int y = 0; y < room.Levels; y++)
			{
				int one = y;
				Button press = Press(levelRow, string.Empty, y == 0 ? "The lowest level." : null, () => ShowLevel(one));
				press.AddToClassList("dungeons-level");
				press.EnableInClassList("dungeons-level--on", y == level);
				var picture = new RoomPicture();
				picture.Show(room, y);
				press.Add(picture);
				Text(press, "Level " + y, null).pickingMode = PickingMode.Ignore;
			}
			VisualElement row = Box(levelRow, "dungeons-levels__buttons");
			Press(row, "One more level", "A level on top, open air over all of the room.", () => Change("Add a level", r =>
			{
				r.AddLevel();
				level = r.Levels - 1;
			})).SetEnabled(room.Levels < RoomPreset.MostLevels);
			Press(row, $"Take level {level} out", null, () => Change("Take out a level", r => r.RemoveLevel(level))).SetEnabled(room.Levels > 1);
		}

		/// <summary>Goes to a level.</summary>
		public void ShowLevel(int one)
		{
			level = Mathf.Clamp(one, 0, room.Levels - 1);
			state.Level = level;
			canvas.Show(room, level);
			RefreshLevels();
		}

		private void Check()
		{
			checks.Clear();
			canvas.Wrong(0, -9, -9);
			bool good = RoomPreset.TryParse(room.Write(), out RoomPreset preset, out string why);
			var advice = good ? DungeonShapeMetrics.Advise(preset) : new List<RoomAdvice>();
			RoomAdvice unfair = advice.Find(one => one.Unfair);
			bool usable = good && unfair.Text == null;
			checkTitle.text = usable ? "Yes, it can be used." : good ? "Not for a fight like this yet." : "Not yet.";
			checkTitle.EnableInClassList("dungeons-fit--good", usable);
			checkTitle.EnableInClassList("dungeons-fit--bad", !usable);
			saveAll.SetEnabled(good && room.Name.Length > 0);
			saveHere.SetEnabled(good && room.Name.Length > 0 && page.Design != null);
			if (!good)
			{
				Text(checks, RoomBook.Sentence(why, room.Name), "dungeons-small").AddToClassList("dungeons-small--warn");
				if (RoomBook.TryPlace(why, out int atLevel, out int column, out int row))
				{
					canvas.Wrong(atLevel, column, row);
					if (atLevel != level)
					{
						Press(checks, $"Show it on level {atLevel}", null, () => ShowLevel(atLevel));
					}
				}
				return;
			}
			foreach (string line in RoomBook.Figures(DungeonShapeMetrics.Of(preset), preset))
			{
				Text(checks, line, "dungeons-small");
			}
			foreach (RoomAdvice one in advice)
			{
				Text(checks, one.Text, "dungeons-small").EnableInClassList("dungeons-small--warn", one.Rule || one.Unfair);
			}
		}

		// ── Saving ────────────────────────────────────────────────────

		/// <summary>Saves the room into the dungeon that is open, or for every dungeon of the project, and goes back to the rooms.</summary>
		public void Save(bool everywhere)
		{
			room.Trim();
			string text = room.Write();
			if (!RoomPreset.TryParse(text, out _, out string why))
			{
				page.Say("dungeons-notice--bad", RoomBook.Sentence(why, room.Name), null);
				return;
			}
			string name = room.Name;
			// Under another name it is the same room still, when it goes back to where it was.
			bool renamed = was.Length > 0 && !string.Equals(was, name, StringComparison.OrdinalIgnoreCase);
			if (everywhere)
			{
				if (renamed && from == RoomSource.Project)
				{
					page.Services.RemoveRoom(was);
				}
				page.Services.SaveRoom(text);
			}
			if (page.Design != null)
			{
				page.ChangeRooms("Save a room", s =>
				{
					if (renamed && from != RoomSource.Game && (from == RoomSource.Dungeon || everywhere))
					{
						RoomBook.Take(s.OwnRooms, was);
					}
					RoomBook.Give(s, text);
				});
			}
			SessionState.EraseString(TextKey);
			SessionState.EraseString(NameKey);
			back();
			page.Say("dungeons-notice--good", everywhere ? $"\"{name}\" is saved. Every new dungeon can use it{(page.Design != null ? $", and \"{DungeonDesignLibrary.Title(page.Design)}\" can already" : string.Empty)}."
				: $"\"{name}\" is saved in \"{DungeonDesignLibrary.Title(page.Design)}\". Build its scene again to have it there.", null);
		}

		/// <summary>Lets go of what undo keeps. The table is gone after this.</summary>
		public void Close()
		{
			if (state != null)
			{
				Undo.ClearUndo(state);
				UnityEngine.Object.DestroyImmediate(state);
				state = null;
			}
		}
	}
}
#endif
