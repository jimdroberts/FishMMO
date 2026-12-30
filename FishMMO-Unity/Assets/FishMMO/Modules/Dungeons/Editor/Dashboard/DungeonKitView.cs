#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared.Modular;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The kit gallery: every kit on the left, its slots with a picture of each prefab in the middle, and on the right the one
	/// chosen, whether it fits, and what can be done with it. A prefab dropped on a slot goes into the kit.
	/// </summary>
	public sealed partial class DungeonKitView : VisualElement
	{
		private const string KitKey = "FishMMO.Dungeons.Kit";
		private const float KitHeight = 46f, SlotHeight = 112f;
		/// <summary>The number of the empty place at the end of a row.</summary>
		private const int New = -1;

		private readonly DungeonsPage page;
		private readonly DungeonPieceShots shots = new DungeonPieceShots();
		private readonly ListView kitList, slotList;
		private readonly Label found, title, about, empty;
		private readonly TextField slotSearch;
		private readonly Button own, file;
		private readonly ScrollView detail;
		private List<string> kits = new List<string>();
		private List<DungeonKitSlots.Row> rows = new List<DungeonKitSlots.Row>();
		private string search = string.Empty, address;
		private DungeonKitSlots.Row chosen;
		private int variant;
		private List<string> fit;
		private IVisualElementScheduledItem saver;

		public DungeonKitView(DungeonsPage page)
		{
			this.page = page;
			AddToClassList("dungeons-columns");

			VisualElement left = Box(this, "dungeons-lands");
			Text(left, "Kits", "dungeons-step");
			var find = new TextField { tooltip = "A kit, a land, or a kind: built, cave, open air." };
			find.textEdition.placeholder = "Search: glacier, cave, crypt…";
			find.AddToClassList("dungeons-search");
			find.RegisterValueChangedCallback(evt =>
			{
				search = evt.newValue;
				FindKits();
			});
			left.Add(find);
			found = Text(left, string.Empty, "dungeons-small");
			kitList = Rows(left, KitHeight, MakeKitRow, BindKitRow);
			kitList.selectionChanged += _ =>
			{
				if (kitList.selectedIndex >= 0 && kitList.selectedIndex < kits.Count)
				{
					Open(kits[kitList.selectedIndex]);
				}
			};

			VisualElement middle = Box(this, "dungeons-middle");
			VisualElement head = Box(middle, "dungeons-head");
			title = Text(head, string.Empty, "dungeons-preset__name");
			about = Text(head, string.Empty, "dungeons-small");
			VisualElement bar = Box(middle, "dungeons-tabs");
			ShowTabs(bar);
			slotSearch = new TextField();
			slotSearch.textEdition.placeholder = "Find a piece: wall, stairs…";
			slotSearch.style.width = 170f;
			slotSearch.RegisterValueChangedCallback(_ => FillSlots());
			bar.Add(slotSearch);
			Box(bar, "dungeons-tabs__space");
			picker = Press(bar, "Pick in the scene", "Click on a wall or anything else of a dungeon that stands in the open scene, to come to it here.", () => Pick(!picking));
			own = Press(bar, "Make my own from it", "A new kit that starts as this one. What you change in it does not touch this one.", MakeOwn);
			file = Press(bar, "Show the file", null, () => EditorGUIUtility.PingObject(Kit));
			slotList = Rows(middle, SlotHeight, MakeSlotRow, BindSlotRow, SelectionType.None);
			pictures = Scroll(middle, "dungeons-list");
			carved = Scroll(middle, "dungeons-list");
			mine = Scroll(middle, "dungeons-list");
			empty = Text(middle, string.Empty, "dungeons-help");
			detail = Scroll(this, "dungeons-right");

			IVisualElementScheduledItem taker = null;
			RegisterCallback<AttachToPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed += Refresh;
				taker = schedule.Execute(shots.Step).Every(15);
			});
			RegisterCallback<DetachFromPanelEvent>(_ =>
			{
				Undo.undoRedoPerformed -= Refresh;
				taker?.Pause();
				Pick(false);
				shots.Dispose();
				ForgetSwatches();
				if (saver != null)
				{
					SaveNow();
				}
			});

			FindKits();
			string last = SessionState.GetString(KitKey, string.Empty);
			Open(kits.Contains(last) ? last : kits.Count > 0 ? kits[0] : null);
		}

		private DungeonKit Kit => page.Services.Kit(address);

		// ── The kits ──────────────────────────────────────────────────

		/// <summary>Every kit a search finds: those made by hand first, then the lands', those that go with any land, and last the shapes they share.</summary>
		public static List<string> Find(string text, IEnumerable<string> made)
		{
			string[] words = (text ?? string.Empty).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
			List<string> own = new List<string>(), any = new List<string>(), shapes = new List<string>(), all = new List<string>();
			foreach (KitRecipe recipe in KitRecipes.All)
			{
				(DungeonKitBook.BiomeOf(recipe.Address) != null ? all : any).Add(recipe.Address);
			}
			foreach (string one in made)
			{
				if (DungeonKitBook.Recipe(one) == null)
				{
					(DungeonKitBook.IsBase(one) ? shapes : own).Add(one);
				}
			}
			foreach (List<string> list in new[] { own, any, shapes })
			{
				list.Sort(EditorUtility.NaturalCompare);
			}
			all.InsertRange(0, own);
			all.AddRange(any);
			all.AddRange(shapes);
			all.RemoveAll(one => !Array.TrueForAll(words, word => SearchText(one).IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0));
			return all;
		}

		private static string SearchText(string one)
		{
			KitRecipe recipe = DungeonKitBook.Recipe(one);
			return recipe == null ? $"{DungeonKitBook.IdOf(one)} {DungeonKitBook.LandWords(one)} my own"
				: $"{recipe.Title} {recipe.About} {string.Join(" ", recipe.Lands)} {DungeonKitBook.LandWords(one)}";
		}

		private void FindKits()
		{
			kits = Find(search, DungeonKitLibrary.Made());
			found.text = kits.Count == 0 ? "No kit is called that." : $"{kits.Count} {DungeonFacts.Plural(kits.Count, "kit")}";
			Fill(kitList, kits, kits.IndexOf(address));
		}

		private static VisualElement MakeKitRow()
		{
			var row = new VisualElement();
			row.AddToClassList("dungeons-land");
			row.Add(new DungeonKitPicture());
			VisualElement words = Box(row, "dungeons-land__words");
			Text(words, string.Empty, "dungeons-item__name");
			Text(words, string.Empty, "dungeons-item__place");
			return row;
		}

		private void BindKitRow(VisualElement row, int index)
		{
			string one = kits[index];
			row.Q<DungeonKitPicture>().Show(DungeonKitBook.Recipe(one) ?? Like(one));
			row.Q<Label>(className: "dungeons-item__name").text = DungeonKitBook.Name(one) + (DungeonKitLibrary.Made().Contains(one) ? string.Empty : " (not made)");
			row.Q<Label>(className: "dungeons-item__place").text = DungeonKitBook.LandWords(one);
		}

		/// <summary>What to draw a kit no list has by: the one it started from, or bare stone.</summary>
		private KitRecipe Like(string one)
		{
			DungeonKit kit = page.Services.Kit(one);
			KitRecipe from = null;
			for (ModularKit under = kit; under != null && from == null; under = under.Base)
			{
				from = DungeonKitBook.Recipe(KitRecipe.AddressOf(under.name));
			}
			return from ?? new KitRecipe { Form = kit != null && kit.Forms.Count > 0 ? kit.Forms[0] : SpaceForm.Built };
		}

		/// <summary>Shows a kit by its address.</summary>
		public void Open(string kit)
		{
			address = kit;
			chosen = null;
			SessionState.SetString(KitKey, address ?? string.Empty);
			int at = kits.IndexOf(address);
			if (at < 0 && address != null && search.Length > 0)
			{
				search = string.Empty;
				this.Q<TextField>(className: "dungeons-search").SetValueWithoutNotify(string.Empty);
				FindKits();
				at = kits.IndexOf(address);
			}
			kitList.SetSelectionWithoutNotify(at >= 0 ? new[] { at } : Array.Empty<int>());
			if (at >= 0)
			{
				kitList.ScrollToItem(at);
			}
			Refresh();
		}

		/// <summary>Reads the kit again.</summary>
		public void Refresh()
		{
			DungeonKit kit = Kit;
			DungeonKeep.Hold(this, kit);
			KitRecipe recipe = DungeonKitBook.Recipe(address);
			title.text = address != null ? DungeonKitBook.Name(address) : "No kit";
			about.text = recipe?.About ?? (kit != null ? kit.About : string.Empty);
			own.SetEnabled(kit != null);
			file.SetEnabled(kit != null);
			empty.text = "This kit has not been made yet.\n\nOpen \"Set up\" at the top and press \"Make the kits\". Its pieces are shown here then, and you can put your own in.";
			FillSlots();
			RefreshMiddle();
			RefreshDetail();
		}

		private void MakeOwn()
		{
			DungeonKit kit = Kit;
			if (kit == null)
			{
				return;
			}
			string made = DungeonKitLibrary.CreateFrom(kit, "My " + DungeonKitBook.Name(address));
			FindKits();
			Open(made);
			page.Say("dungeons-notice--good", $"\"{DungeonKitBook.Name(made)}\" is made. Drop your prefabs on its slots; everything else is taken from the kit it started from.", null);
		}

		// ── Its slots ─────────────────────────────────────────────────

		private void FillSlots()
		{
			DungeonKit kit = Kit;
			rows = kit != null ? DungeonKitSlots.Rows(kit, slotSearch.value) : new List<DungeonKitSlots.Row>();
			slotList.itemsSource = rows;
			slotList.RefreshItems();
			if (chosen != null)
			{
				DungeonRole role = chosen.Role;
				string piece = chosen.Piece;
				chosen = rows.Find(row => row.Role == role && row.Piece == piece);
				if (chosen != null && variant != New && !chosen.Variants.Contains(variant))
				{
					variant = New;
				}
			}
		}

		private VisualElement MakeSlotRow()
		{
			var row = new VisualElement();
			row.AddToClassList("dungeons-slot");
			VisualElement words = Box(row, "dungeons-slot__words");
			Text(words, string.Empty, "dungeons-slot__group");
			Text(words, string.Empty, "dungeons-item__name");
			Text(words, string.Empty, "dungeons-slot__about");
			var tiles = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden };
			tiles.AddToClassList("dungeons-slot__tiles");
			row.Add(tiles);
			return row;
		}

		private void BindSlotRow(VisualElement element, int index)
		{
			DungeonKitSlots.Row row = rows[index];
			DungeonKit kit = Kit;
			element.Q<Label>(className: "dungeons-slot__group").text = index == 0 || rows[index - 1].Group != row.Group ? row.Group : string.Empty;
			element.Q<Label>(className: "dungeons-item__name").text = row.Name;
			element.Q<Label>(className: "dungeons-slot__about").text = row.About + (row.Owner != null && row.Owner != kit ? $" From {DungeonKitBook.Name(KitRecipe.AddressOf(row.Owner.name))}." : string.Empty);
			var tiles = element.Q<ScrollView>();
			tiles.Clear();
			foreach (int each in row.Variants)
			{
				Tile(tiles, kit, row, each);
			}
			if (!DungeonKitSlots.IsNumbered(row.Role))
			{
				Tile(tiles, kit, row, New);
			}
		}

		private void Tile(VisualElement parent, DungeonKit kit, DungeonKitSlots.Row row, int number)
		{
			GameObject prefab = number == New ? null : PrefabOf(row, number);
			VisualElement tile = Box(parent, "dungeons-tile");
			tile.EnableInClassList("dungeons-tile--on", chosen == row && variant == number);
			DungeonSwapDesk.PieceOf(prefab, out MeshSwap swap);
			bool mine = page.Services.Tools.IsMine(prefab) || swap != null;
			tile.EnableInClassList("dungeons-tile--mine", mine);
			if (prefab != null)
			{
				var image = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
				tile.Add(image);
				shots.Show(image, kit, prefab);
				tile.tooltip = prefab.name + (swap?.Model != null ? $"\nShows your {swap.Model.name}" : mine ? "\nYours" : "\nDrop a model on it to put it in its place");
			}
			else
			{
				Text(tile, number == New ? "Drop your\nprefab here" : "Empty", "dungeons-tile__new").pickingMode = PickingMode.Ignore;
			}
			Text(tile, number == New ? string.Empty : TileWords(kit, row, number, prefab, mine), "dungeons-tile__words").pickingMode = PickingMode.Ignore;
			tile.RegisterCallback<ClickEvent>(_ => Choose(row, number));
			Takes(tile, TakesHere, DungeonSwapDesk.IsModelFile, dropped =>
			{
				if (dropped.Count > 0)
				{
					Given(row, number, dropped[0]);
				}
			});
		}

		private static string TileWords(DungeonKit kit, DungeonKitSlots.Row row, int number, GameObject prefab, bool mine)
		{
			if (DungeonKitSlots.IsNumbered(row.Role))
			{
				return $"Lock {number + 1}" + (mine ? ", yours" : string.Empty);
			}
			string often = row.Role == DungeonRole.Furnishing || prefab == null ? string.Empty : Often(kit, row, number);
			return mine ? often.Length > 0 ? often + ", yours" : "Yours" : often;
		}

		/// <summary>How many of a hundred of a slot's places get a line.</summary>
		private static string Often(DungeonKit kit, DungeonKitSlots.Row row, int number)
		{
			float whole = 0f;
			foreach (int each in row.Variants)
			{
				whole += kit.Weight(row.Role, each);
			}
			float weight = kit.Weight(row.Role, number);
			return weight <= 0f ? "never" : whole > 0f ? $"{Mathf.Max(1, Mathf.RoundToInt(weight / whole * 100f))}%" : string.Empty;
		}

		private static GameObject PrefabOf(DungeonKitSlots.Row row, int number)
		{
			if (row.Owner == null)
			{
				return null;
			}
			if (row.Role == DungeonRole.Furnishing)
			{
				return number < row.Owner.Furnishings.Count ? row.Owner.Furnishings[number].Prefab : null;
			}
			return row.Owner.Prefab((int)row.Role, number);
		}

		private void Choose(DungeonKitSlots.Row row, int number)
		{
			chosen = row;
			variant = number;
			fit = null;
			slotList.RefreshItems();
			RefreshDetail();
		}

		// ── Changing it ───────────────────────────────────────────────

		private void Drop(DungeonKitSlots.Row row, int number, GameObject prefab)
		{
			int at = number;
			Change($"Put {prefab.name} in {row.Name}", kit =>
			{
				if (number != New)
				{
					DungeonKitSlots.Exchange(kit, row.Role, number, prefab);
				}
				else
				{
					at = row.Role == DungeonRole.Furnishing ? DungeonKitSlots.PutFurniture(kit, row.Piece, prefab) : DungeonKitSlots.Put(kit, row.Role, prefab);
				}
			});
			chosen = rows.Find(r => r.Role == row.Role && r.Piece == row.Piece);
			variant = at;
			CheckFit();
			slotList.RefreshItems();
			RefreshDetail();
		}

		private void Change(string what, Action<DungeonKit> edit)
		{
			DungeonKit kit = Kit;
			if (kit == null)
			{
				return;
			}
			Undo.RecordObject(kit, what);
			edit(kit);
			EditorUtility.SetDirty(kit);
			// A slider that is pulled changes it many times a second.
			saver?.Pause();
			saver = schedule.Execute(() =>
			{
				if (kit != null)
				{
					AssetDatabase.SaveAssetIfDirty(kit);
				}
			});
			saver.ExecuteLater(800);
			FillSlots();
			page.KitChanged();
		}

		private void SaveNow()
		{
			DungeonKit kit = Kit;
			if (kit != null)
			{
				AssetDatabase.SaveAssetIfDirty(kit);
			}
		}

		private void CheckFit()
		{
			GameObject prefab = chosen != null && variant != New ? PrefabOf(chosen, variant) : null;
			Func<DungeonKit, DungeonRole, GameObject, List<string>> check = page.Services.Tools.Fit;
			fit = prefab != null && check != null ? check(Kit, chosen.Role, prefab) : null;
		}

		private void RefreshDetail()
		{
			detail.Clear();
			DungeonKit kit = Kit;
			if (kit == null || shows == Shows.Mine)
			{
				return;
			}
			if (shows == Shows.Carved)
			{
				CarvedControls();
				return;
			}
			if (shows == Shows.Textures)
			{
				PictureControls();
				return;
			}
			if (chosen == null)
			{
				Text(detail, "To exchange a mesh, drag your model onto the piece: from the Project window, or straight from a folder. It is turned and sized to fit, and every dungeon shows it.\n\nOn \"Drop your prefab here\" a prefab joins the slot's others instead.\n\nPress a piece to see how often it is used and to change how your model stands.", "dungeons-help");
				return;
			}
			DungeonKitSlots.Row row = chosen;
			int number = variant;
			GameObject prefab = number != New ? PrefabOf(row, number) : null;
			VisualElement section = Section(detail, row.Name);
			Text(section, row.About, "dungeons-small");
			var put = new ObjectField(prefab != null ? "Another prefab" : "Your prefab") { tooltip = "Used as it is, in this kit only: with its own size and whatever blocks players in it.", objectType = typeof(GameObject), allowSceneObjects = false };
			put.RegisterValueChangedCallback(evt =>
			{
				if (evt.newValue is GameObject given)
				{
					Drop(row, number, given);
				}
			});
			if (prefab == null)
			{
				section.Add(put);
				return;
			}
			var picture = new Image { scaleMode = ScaleMode.ScaleToFit };
			picture.AddToClassList("dungeons-big");
			section.Add(picture);
			shots.Show(picture, kit, prefab);
			VisualElement named = Box(section, "dungeons-row");
			Text(named, prefab.name, "dungeons-small").AddToClassList("dungeons-grow");
			Press(named, "Show the file", null, () => EditorGUIUtility.PingObject(prefab));

			MeshControls(row, number, prefab);

			section = Section(detail, "How it is used");
			VisualElement fits = Box(section, "dungeons-fit");
			if (page.Services.Tools.Fit == null)
			{
				Text(fits, "Whether it fits cannot be checked yet: the fit check is not part of this project.", "dungeons-small");
			}
			else if (fit == null)
			{
				Press(fits, "Check whether it fits", "Compares its size, edges and way through with what the slot needs.", () =>
				{
					CheckFit();
					RefreshDetail();
				});
			}
			else
			{
				fits.EnableInClassList("dungeons-fit--good", fit.Count == 0);
				fits.EnableInClassList("dungeons-fit--bad", fit.Count > 0);
				Text(fits, fit.Count == 0 ? "It fits." : "It does not fit yet:", "dungeons-preset__name");
				foreach (string fault in fit)
				{
					Text(fits, "- " + fault, "dungeons-small");
				}
			}

			if (row.Role != DungeonRole.Furnishing && !DungeonKitSlots.IsNumbered(row.Role))
			{
				float now = kit.Weight(row.Role, number);
				var often = new Slider("How often", 0f, Mathf.Max(4f, now)) { value = now, showInputField = true, tooltip = "Next to the slot's other pieces. 0 never uses it." };
				often.RegisterValueChangedCallback(evt =>
				{
					Change("How often " + prefab.name, k => DungeonKitSlots.SetWeight(k, row.Role, number, Mathf.Round(evt.newValue * 20f) / 20f));
				});
				section.Add(often);
				if (row.Variants.Count > 1)
				{
					Press(section, "Use only this one", "Sets the slot's other pieces to never.", () =>
					{
						Change("Use only " + prefab.name, k => DungeonKitSlots.Only(k, row.Role, number));
						RefreshDetail();
					});
				}
				if (IsWall(row.Role))
				{
					var flat = new Toggle("Things go against it") { value = kit.Flat(row.Role, number), tooltip = "Torches hang on it and furniture stands before it. Off for one with a niche or a buttress in its middle." };
					flat.RegisterValueChangedCallback(evt => Change("Things against " + prefab.name, k => DungeonKitSlots.SetFlat(k, row.Role, number, evt.newValue)));
					section.Add(flat);
				}
			}
			section.Add(put);
			DungeonSwapDesk.PieceOf(prefab, out MeshSwap given);
			if (page.Services.Tools.IsMine(prefab) && given == null)
			{
				Press(section, "Remove mine", "Takes your prefab out of the kit. The prefab itself stays in the project.", () =>
				{
					Change("Remove " + prefab.name, k =>
					{
						if (row.Owner == k)
						{
							DungeonKitSlots.Remove(k, row.Role, number);
						}
					});
					chosen = null;
					slotList.RefreshItems();
					RefreshDetail();
				}).SetEnabled(row.Owner == kit);
			}
			Text(section, "Dungeons built with this kit show the change at once. After exchanging walls or stairs, press \"Check\" on the dungeon again.", "dungeons-small");
		}

		private static bool IsWall(DungeonRole role) => role >= DungeonRole.Wall && role <= DungeonRole.WallHigh || role == DungeonRole.OpenWall;
	}
}
#endif
