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
	/// The rooms dungeons are laid out with, each drawn with all its levels: on the left the list, on the right the one chosen,
	/// what the dungeon that is open does with it, and drawing one's own from it.
	/// </summary>
	public sealed class DungeonRoomView : VisualElement
	{
		private const float RowHeight = 104f;
		private const string ChosenKey = "FishMMO.Dungeons.Room";

		private readonly DungeonsPage page;
		private readonly VisualElement library, designerHost;
		private readonly TextField search;
		private readonly PopupField<int> forWhat, style;
		private readonly Label found;
		private readonly Button goOn;
		private readonly ListView list;
		private readonly VisualElement head, facts;
		private readonly RoomPicture picture;
		private readonly DungeonBuildingView solid;
		private readonly Button mapTab, solidTab;
		private RoomDesigner designer;
		private List<RoomEntry> all = new List<RoomEntry>(), shown = new List<RoomEntry>();
		private RoomEntry chosen;
		private bool threeD;

		public DungeonRoomView(DungeonsPage page)
		{
			this.page = page;
			AddToClassList("dungeons-host");
			library = Box(this, "dungeons-columns");
			designerHost = Box(this, "dungeons-columns");
			Hide(designerHost);

			// ── The list ──
			VisualElement left = Box(library, "dungeons-rooms");
			VisualElement first = Box(left, "dungeons-row");
			Button draw = Press(first, "Draw a new room", "An empty map with tools to draw on it.", () => Draw(RoomDraft.Plain(), null));
			draw.AddToClassList("dungeons-new");
			draw.AddToClassList("dungeons-go");
			draw.AddToClassList("dungeons-grow");
			goOn = Press(first, "Go on drawing", "The room you were drawing and did not save.", () => ShowDesigner(true));
			goOn.AddToClassList("dungeons-new");
			search = new TextField { tooltip = "A word from a room's name or from what it is like: \"bridge\", \"well\", \"throne\"." };
			search.textEdition.placeholder = "Search: bridge, well, throne…";
			search.AddToClassList("dungeons-search");
			search.RegisterValueChangedCallback(_ => Find());
			left.Add(search);
			VisualElement filters = Box(left, "dungeons-row");
			forWhat = Filter(filters, Enum.GetValues(typeof(RoomRole)).Length, at => at == 0 ? "For anything" : RoomBook.RoleWords((RoomRole)(at - 1)));
			style = Filter(filters, Enum.GetValues(typeof(DungeonStyle)).Length, at => at == 0 ? "Laid out any way" : DungeonStyles.Name((DungeonStyle)(at - 1)));
			found = Text(left, string.Empty, "dungeons-small");
			list = Rows(left, RowHeight, MakeRow, BindRow);
			list.selectionChanged += _ =>
			{
				if (list.selectedIndex >= 0 && list.selectedIndex < shown.Count)
				{
					Choose(shown[list.selectedIndex]);
				}
			};

			// ── The one chosen ──
			VisualElement right = Box(library, "dungeons-middle");
			VisualElement tabs = Box(right, "dungeons-tabs");
			mapTab = Press(tabs, "Map", "Its levels, drawn flat, the lowest first.", () => Look(false));
			mapTab.AddToClassList("dungeons-tab");
			solidTab = Press(tabs, "3D", "The room itself, built from the real pieces. Drag to turn it, the wheel comes nearer.", () => Look(true));
			solidTab.AddToClassList("dungeons-tab");
			Box(tabs, "dungeons-tabs__space");
			Text(tabs, "Dark and cool is low, light and warm is high. Arrows go up.", "dungeons-small");
			head = Box(right, "dungeons-head");
			picture = new RoomPicture();
			picture.AddToClassList("dungeons-room__big");
			right.Add(picture);
			solid = new DungeonBuildingView();
			right.Add(solid);
			facts = Box(right, "dungeons-result");
			Look(false);

			RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += Undone);
			RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= Undone);
			chosen = new RoomEntry { Name = SessionState.GetString(ChosenKey, string.Empty) };
		}

		/// <summary>The rooms listed now, the one chosen, and the table one draws on; the last is null until something was drawn.</summary>
		public IReadOnlyList<RoomEntry> Shown => shown;
		public RoomEntry Chosen => chosen;
		public RoomDesigner Designer => designer;

		private PopupField<int> Filter(VisualElement parent, int count, Func<int, string> words)
		{
			var choices = new List<int>();
			for (int i = 0; i <= count; i++)
			{
				choices.Add(i);
			}
			var field = new PopupField<int>(choices, 0, words, words);
			field.AddToClassList("dungeons-grow");
			field.RegisterValueChangedCallback(_ => Find());
			parent.Add(field);
			return field;
		}

		private void Undone()
		{
			// A room given to a dungeon or left out of it may have been taken back.
			if (designerHost.style.display == DisplayStyle.None)
			{
				Refresh();
			}
		}

		/// <summary>Reads the rooms again: the game's, the project's and those of the dungeon that is open.</summary>
		public void Refresh()
		{
			all = RoomBook.List(page.Design != null ? page.Design.Settings : null, page.Services.ProjectRooms());
			Show(goOn, RoomDesigner.HasDrawing);
			Find();
		}

		/// <summary>Lists the rooms for a use and a way of laying out.</summary>
		public void Filter(RoomRole? role, DungeonStyle? styled)
		{
			forWhat.SetValueWithoutNotify(role != null ? (int)role.Value + 1 : 0);
			style.SetValueWithoutNotify(styled != null ? (int)styled.Value + 1 : 0);
			Find();
		}

		private void Find()
		{
			shown = RoomBook.Find(all, forWhat.value > 0 ? (RoomRole)(forWhat.value - 1) : (RoomRole?)null, style.value > 0 ? (DungeonStyle)(style.value - 1) : (DungeonStyle?)null, search.value);
			found.text = shown.Count == 0 ? "No room is like that. Ask for less, or draw one." : shown.Count == all.Count ? $"{all.Count} rooms" : $"{shown.Count} of {all.Count} rooms";
			int at = shown.FindIndex(one => one.Name == chosen?.Name);
			Fill(list, shown, at);
			RoomEntry now = all.Find(one => one.Name == chosen?.Name) ?? (shown.Count > 0 ? shown[0] : null);
			if (now != null)
			{
				Choose(now);
			}
			else
			{
				chosen = null;
				Detail();
			}
		}

		public void Choose(RoomEntry room)
		{
			chosen = room;
			SessionState.SetString(ChosenKey, room.Name);
			Detail();
		}

		// ── The list ──────────────────────────────────────────────────

		private static VisualElement MakeRow()
		{
			var row = new VisualElement();
			row.AddToClassList("dungeons-room");
			row.Add(new RoomPicture());
			VisualElement words = Box(row, "dungeons-land__words");
			Text(words, string.Empty, "dungeons-item__name");
			Text(words, string.Empty, "dungeons-item__place");
			Text(words, string.Empty, "dungeons-room__badge");
			return row;
		}

		private void BindRow(VisualElement row, int index)
		{
			RoomEntry one = shown[index];
			row.Q<RoomPicture>().Show(one.Draft);
			row.Q<Label>(className: "dungeons-item__name").text = one.Name;
			row.Q<Label>(className: "dungeons-item__place").text = RoomBook.For(one.Draft);
			Label badge = row.Q<Label>(className: "dungeons-room__badge");
			string use = page.Design != null ? RoomBook.TimesWords(one) : string.Empty;
			badge.text = one.Problem != null ? "It cannot be used yet" : string.Join(". ", new List<string> { one.Source != RoomSource.Game ? RoomBook.SourceWords(one.Source) : string.Empty, use }.FindAll(part => part.Length > 0));
			badge.EnableInClassList("dungeons-small--warn", one.Problem != null);
			row.EnableInClassList("dungeons-room--out", one.Times <= 0f || !one.Known);
			row.tooltip = one.Draft.About;
		}

		// ── The one chosen ────────────────────────────────────────────

		/// <summary>Shows the room built instead of its map, or the map again.</summary>
		public void Look(bool built)
		{
			threeD = built;
			mapTab.EnableInClassList("dungeons-tab--on", !built);
			solidTab.EnableInClassList("dungeons-tab--on", built);
			Show(picture, !built);
			Show(solid, built);
			if (built)
			{
				Stand();
			}
		}

		private void Stand()
		{
			if (chosen?.Text == null)
			{
				return;
			}
			if (!RoomPreset.TryParse(chosen.Text, out RoomPreset preset, out string problem))
			{
				solid.ShowNothing(problem);
				return;
			}
			DungeonPreview preview = Preview(preset, page.Design != null ? page.Design.Settings.Mix : null, page.Services.Kit, out problem);
			if (preview == null)
			{
				solid.ShowNothing(problem);
				return;
			}
			solid.Show(preview, false);
		}

		/// <summary>The first way a room can be made that a kit builds, or null when it builds none.</summary>
		private static SpaceForm? FormFor(RoomPreset preset, DungeonKit kit)
		{
			foreach (SpaceForm form in preset.Forms)
			{
				if (kit != null && kit.Forms.Contains(form))
				{
					return form;
				}
			}
			return null;
		}

		/// <summary>
		/// Puts a room together from one of a dungeon's kits, or from another that builds such rooms when it has none for it.
		/// </summary>
		/// <param name="mix">The dungeon's kits, or null.</param>
		/// <param name="problem">Why it cannot be shown, or null.</param>
		private static DungeonPreview Preview(RoomPreset preset, DungeonMix mix, Func<string, DungeonKit> kits, out string problem)
		{
			var addresses = new List<string>(mix != null ? mix.Names() : new List<string>());
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				if (preset.Suits(recipe.Form) && !addresses.Contains(recipe.Address))
				{
					addresses.Add(recipe.Address);
				}
			}
			foreach (string address in addresses)
			{
				DungeonKit kit = kits(address);
				SpaceForm? form = FormFor(preset, kit);
				if (form == null)
				{
					continue;
				}
				try
				{
					problem = null;
					return new DungeonPreview(RoomSolid.Plan(preset, form.Value, address), new List<DungeonKit> { kit });
				}
				catch (Exception e)
				{
					Debug.LogException(e);
					problem = "It could not be put together: " + e.Message;
					return null;
				}
			}
			problem = "There is no kit here that builds such a room. Make the kits under \"Set up\" first.";
			return null;
		}
		private void Detail()
		{
			head.Clear();
			facts.Clear();
			picture.Show(chosen?.Draft);
			if (chosen?.Draft == null)
			{
				return;
			}
			if (threeD)
			{
				Stand();
			}
			Text(head, chosen.Name, "dungeons-detail__title");
			Text(head, RoomBook.For(chosen.Draft) + ". " + RoomBook.Size(chosen.Draft) + ". " + RoomBook.SourceWords(chosen.Source) + ".", "dungeons-small");
			Text(head, chosen.Draft.About, "dungeons-detail__about");
			if (chosen.Problem != null)
			{
				Text(head, RoomBook.Sentence(chosen.Problem, chosen.Name), "dungeons-small").AddToClassList("dungeons-small--warn");
			}
			else if (RoomPreset.TryParse(chosen.Text, out RoomPreset preset, out _))
			{
				Text(facts, string.Join(" ", RoomBook.Figures(DungeonShapeMetrics.Of(preset), preset)), "dungeons-small");
			}

			DungeonDesign design = page.Design;
			if (design != null)
			{
				string use = RoomBook.TimesWords(chosen);
				Text(facts, $"\"{DungeonDesignLibrary.Title(design)}\": {(use.Length > 0 ? use.ToLowerInvariant() : "used as usual")}.", "dungeons-result__line");
			}
			VisualElement buttons = Box(facts, "dungeons-uses");
			if (design != null)
			{
				if (!chosen.Known)
				{
					Press(buttons, "Use it in this dungeon", "The dungeon was made before this room was drawn.", () => page.ChangeRooms("Use a room", s => RoomBook.Give(s, chosen.Text)));
				}
				else
				{
					if (chosen.Times > 0f)
					{
						Press(buttons, "Leave this one out", "This dungeon is laid out without it.", () => SetTimes(0f));
					}
					if (chosen.Times <= 1f)
					{
						Press(buttons, "Use this one more", $"It comes {RoomBook.More:0} times as often in this dungeon.", () => SetTimes(RoomBook.More));
					}
					if (chosen.Times != 1f)
					{
						Press(buttons, "As usual", null, () => SetTimes(1f));
					}
				}
			}
			Button mine = Press(buttons, "Make my own from this", "Puts a copy of it on the drawing table.", MakeMine);
			mine.AddToClassList("dungeons-go");
			if (chosen.Source != RoomSource.Game)
			{
				Press(buttons, "Change it", "Puts it on the drawing table.", () => Draw(chosen.Draft, chosen));
				Press(buttons, "Delete it", chosen.Source == RoomSource.Project ? "New dungeons no longer get it. Those that have it keep it, the open one apart." : "Takes it out of this dungeon.", Delete).AddToClassList("dungeons-delete");
			}
		}

		/// <summary>How often the dungeon that is open uses the room chosen; 0 leaves it out, 1 is as usual.</summary>
		public void SetTimes(float times) => page.ChangeRooms(times <= 0f ? "Leave a room out" : "Use a room more", s => RoomBook.SetTimes(s, chosen.Name, times));

		private void Delete()
		{
			RoomEntry gone = chosen;
			if (!page.Services.Ask("Delete a room?", $"\"{gone.Name}\" is gone then" + (gone.Source == RoomSource.Project ? " for every new dungeon." : "."), "Delete"))
			{
				return;
			}
			if (gone.Source == RoomSource.Project)
			{
				page.Services.RemoveRoom(gone.Name);
			}
			page.ChangeRooms("Delete a room", s => RoomBook.Take(s.OwnRooms, gone.Name));
			Refresh();
		}

		// ── Drawing ───────────────────────────────────────────────────

		private void MakeMine()
		{
			RoomDraft copy = RoomDraft.Read(chosen.Text);
			copy.Name = RoomBook.Free("My " + chosen.Name, all.ConvertAll(room => room.Name));
			Draw(copy, null);
		}

		/// <summary>Puts a room on the drawing table, or an empty map.</summary>
		public void Draw(RoomDraft room, RoomEntry changing)
		{
			if (RoomDesigner.HasDrawing && !page.Services.Ask("Draw another room?", "The room you were drawing is not saved and would be lost.", "Draw another"))
			{
				return;
			}
			if (changing == null)
			{
				room.Name = RoomBook.Free(room.Name, all.ConvertAll(one => one.Name));
			}
			ShowDesigner(true);
			designer.Open(room, changing);
		}

		private void ShowDesigner(bool on)
		{
			Show(library, !on);
			Show(designerHost, on);
			if (!on)
			{
				designer?.Close();
				designer = null;
				designerHost.Clear();
				Refresh();
				return;
			}
			if (designer == null)
			{
				designerHost.Add(designer = new RoomDesigner(page, () =>
				{
					string drawn = designer.Room.Name;
					ShowDesigner(false);
					RoomEntry saved = all.Find(room => room.Name == drawn);
					if (saved != null)
					{
						Choose(saved);
						int at = shown.IndexOf(saved);
						if (at >= 0)
						{
							list.SetSelectionWithoutNotify(new[] { at });
							list.ScrollToItem(at);
						}
					}
				}));
			}
		}
	}
}
#endif
