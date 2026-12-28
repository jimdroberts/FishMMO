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
	/// Where a new dungeon starts: every land on the left with the colours of its kits; on the right which of its ready-made
	/// dungeons it is, how it is laid out, how big and for whom. All of that is chosen already, so one press makes it.
	/// </summary>
	public sealed class DungeonStartView : VisualElement
	{
		private const string LandKey = "FishMMO.Dungeons.Land";
		private const float RowHeight = 58f;

		private readonly DungeonsPage page;
		private readonly TextField search;
		private readonly Label found;
		private readonly ListView list;
		private readonly ScrollView detail;
		private readonly Label placeWords, wishWords;
		private readonly Button placeClear, make, onlyDesign;
		private List<BiomeSuite> lands = new List<BiomeSuite>();
		private BiomeSuite land;
		private DungeonWish wish;
		private DungeonPlace place;
		/// <summary>The dungeon that belongs to the entrance chosen, or null.</summary>
		private DungeonLandChoice belongs;

		public DungeonStartView(DungeonsPage page)
		{
			this.page = page;
			AddToClassList("dungeons-columns");

			VisualElement left = Box(this, "dungeons-lands");
			Text(left, "1  Pick the land it is in", "dungeons-step");
			search = new TextField { tooltip = "A land, a kind of kit or who lives there: \"ice\", \"swamp\", \"skeleton\"." };
			search.textEdition.placeholder = "Search: ice, swamp, skeleton…";
			search.AddToClassList("dungeons-search");
			search.RegisterValueChangedCallback(evt => Find(evt.newValue));
			left.Add(search);
			found = Text(left, string.Empty, "dungeons-small");
			list = Rows(left, RowHeight, MakeRow, BindRow);
			list.selectionChanged += _ =>
			{
				if (list.selectedIndex >= 0 && list.selectedIndex < lands.Count)
				{
					Choose(lands[list.selectedIndex]);
				}
			};

			VisualElement right = Box(this, "dungeons-middle");
			VisualElement bar = Box(right, "dungeons-tabs");
			Button entrance = Press(bar, "Start from an entrance…", "Pick a dungeon entrance in a world scene: its land is chosen for you, and the dungeon is linked to it.", null);
			entrance.clicked += () => page.PickEntranceFor(entrance.worldBound, TakePlace);
			placeWords = Text(bar, string.Empty, "dungeons-small");
			placeClear = Press(bar, "No entrance", "Picks the land by hand again.", () => TakePlace(null));
			Box(bar, "dungeons-tabs__space");
			Press(bar, "One for every open entrance…", "Makes a design for each entrance in the world that leads nowhere yet, by the land it stands in.", page.StartEvery);
			Press(bar, "My own, from nothing", "An empty design: you choose its shape and its kits.", () => page.StartOwn(place));
			detail = Scroll(right, "dungeons-detail");

			VisualElement foot = Box(right, "dungeons-foot");
			wishWords = Text(foot, string.Empty, "dungeons-foot__words");
			onlyDesign = Press(foot, "Only the design", "Makes it without its scene, to look at it and change it first.", () => page.Make(wish, false));
			make = Press(foot, "Make this dungeon", "Makes the design, its scene, its entrance and who lives there, all at once. Everything can be changed afterwards.", () => page.Make(wish, true));
			make.AddToClassList("dungeons-go");

			string last = SessionState.GetString(LandKey, string.Empty);
			land = BiomeSuites.Find(last) ?? BiomeSuites.All[0];
			Want(null);
			Find(string.Empty);
			Refresh();
		}

		/// <summary>The land chosen.</summary>
		public BiomeSuite Land => land;

		/// <summary>What would be made now; null in a land whose ready-made dungeons were all deleted.</summary>
		public DungeonWish Wish => wish;

		/// <summary>The lands listed now.</summary>
		public IReadOnlyList<BiomeSuite> Lands => lands;

		public void Find(string words)
		{
			lands = DungeonKitBook.Find(words);
			found.text = lands.Count == 0 ? "Nothing is called that. Try another word."
				: string.IsNullOrWhiteSpace(words) ? $"{lands.Count} lands" : $"{lands.Count} of {BiomeSuites.All.Count} lands";
			Fill(list, lands, lands.IndexOf(land));
		}

		public void Choose(BiomeSuite chosen)
		{
			land = chosen;
			SessionState.SetString(LandKey, land.Biome);
			Want(null);
			Refresh();
		}

		/// <summary>Takes the entrance a new dungeon will have, and its land with it; null for none.</summary>
		public void TakePlace(DungeonPlace taken)
		{
			place = taken;
			belongs = place != null ? page.Services.Choose(place) : null;
			DungeonKeep.Hold(this, place?.Body, place?.Biome, place?.Design);
			BiomeSuite there = belongs != null ? BiomeSuites.Find(belongs.Biome) : null;
			if (there != null)
			{
				land = there;
				search.SetValueWithoutNotify(string.Empty);
				Find(string.Empty);
				list.ScrollToItem(lands.IndexOf(land));
				Want(belongs.Preset?.Name);
			}
			Refresh();
		}

		/// <summary>Starts from one of the land's ready-made dungeons, the first when there is none of that name; for whom it is to be stays.</summary>
		public void Want(string preset)
		{
			SuitePreset chosen = null;
			foreach (SuitePreset each in page.Services.Presets(land.Biome))
			{
				if (each != null && (chosen == null || each.Name == preset))
				{
					chosen = each;
				}
			}
			RaceTemplate race = wish?.Race;
			wish = chosen != null ? DungeonWish.Of(land.Biome, chosen) : null;
			if (wish != null)
			{
				wish.Race = race;
			}
		}

		/// <summary>Changes something about what would be made.</summary>
		public void Change(Action<DungeonWish> edit)
		{
			edit(wish);
			Refresh();
		}

		private static VisualElement MakeRow()
		{
			var row = new VisualElement();
			row.AddToClassList("dungeons-land");
			row.AddToClassList("dungeons-land--tall");
			row.Add(new DungeonKitPicture());
			VisualElement words = Box(row, "dungeons-land__words");
			Text(words, string.Empty, "dungeons-item__name");
			Text(words, string.Empty, "dungeons-item__place");
			return row;
		}

		private void BindRow(VisualElement row, int index)
		{
			BiomeSuite one = lands[index];
			row.Q<DungeonKitPicture>().Show(one.Recipes[0]);
			row.Q<Label>(className: "dungeons-item__name").text = DungeonKitBook.Spaced(one.Biome);
			var kits = new List<string>();
			foreach (KitRecipe recipe in one.Recipes)
			{
				kits.Add(recipe.Title);
			}
			row.Q<Label>(className: "dungeons-item__place").text = string.Join(", ", kits);
			row.tooltip = one.About;
		}

		/// <summary>Shows the land chosen again.</summary>
		internal void Refresh()
		{
			placeWords.text = place != null ? $"{place.Name}, {place.HostScene}. {belongs?.Why ?? "Nothing says what land it is in: pick one."}" : string.Empty;
			Show(placeClear, place != null);
			// The view stays where it was: a choice far down must not throw it back to the top.
			Vector2 at = detail.scrollOffset;
			detail.Clear();
			Text(detail, DungeonKitBook.Spaced(land.Biome), "dungeons-detail__title");
			Text(detail, land.About, "dungeons-detail__about");
			if (wish == null)
			{
				Text(detail, "All of this land's ready-made dungeons were deleted. Start with \"My own, from nothing\".", "dungeons-small");
			}
			else
			{
				Text(detail, "2  Pick what it is", "dungeons-step");
				VisualElement cards = Box(detail, "dungeons-readies");
				foreach (SuitePreset each in page.Services.Presets(land.Biome))
				{
					if (each != null)
					{
						PresetCard(cards, each);
					}
				}
				Text(detail, "3  How it is laid out", "dungeons-step");
				VisualElement tiles = Box(detail, "dungeons-styles");
				foreach (DungeonStyle each in DungeonStyles.All)
				{
					StyleTile(tiles, each);
				}
				HowBig();
			}
			Kits();
			schedule.Execute(() => detail.scrollOffset = at);

			DungeonKeep.Hold(detail, wish?.Race);
			make.SetEnabled(wish != null);
			onlyDesign.SetEnabled(wish != null);
			wishWords.text = string.Empty;
			if (wish != null)
			{
				wish.Place = place;
				wishWords.text = DungeonMaker.Words(wish) + (place != null ? $" Its entrance: {place.Name}, {place.HostScene}." : " It takes an open entrance in that land, or else a place of its own.");
			}
		}

		private void PresetCard(VisualElement parent, SuitePreset preset)
		{
			var card = new Button(() =>
			{
				Want(preset.Name);
				Refresh();
			});
			card.AddToClassList("dungeons-ready");
			card.EnableInClassList("dungeons-ready--on", wish.Preset.Name == preset.Name);
			parent.Add(card);
			Text(card, preset.Name, "dungeons-preset__name");
			if (belongs != null && belongs.Biome == land.Biome && belongs.Preset?.Name == preset.Name)
			{
				Text(card, "This is the one that belongs to your entrance.", "dungeons-small");
			}
			Text(card, preset.About, "dungeons-preset__about");
			Text(card, DungeonKitBook.Shape(preset.Settings, preset.Size) + DungeonKitBook.Living(preset), "dungeons-small");
			Box(card, "dungeons-tabs__space");
			(List<Color> colours, int[] parts, List<string> names) = Mix(preset.Settings.Mix);
			Bar(card, colours, parts);
			VisualElement legend = Box(card, "dungeons-row");
			legend.style.flexWrap = Wrap.Wrap;
			for (int i = 0; i < parts.Length; i++)
			{
				if (parts[i] > 0)
				{
					Chip(legend, colours[i]);
					Text(legend, $"{names[i]} {parts[i]}%", "dungeons-small");
				}
			}
			// The card is what is pressed, whatever of it is under the pointer.
			card.Query().ForEach(part => part.pickingMode = part == card ? PickingMode.Position : PickingMode.Ignore);
		}

		private void StyleTile(VisualElement parent, DungeonStyle style)
		{
			string usual = style == wish.Preset.Settings.Style ? "\n\nThis is how it is laid out unless you choose another." : string.Empty;
			var tile = new Button(() => Change(w => w.Style = style)) { tooltip = DungeonStyles.About(style) + usual };
			tile.AddToClassList("dungeons-style");
			tile.EnableInClassList("dungeons-style--on", wish.Style == style);
			parent.Add(tile);
			var picture = new RoomPicture();
			picture.Show(DungeonStyles.Plan(style));
			tile.Add(picture);
			Text(tile, DungeonStyles.Name(style), "dungeons-card__name").pickingMode = PickingMode.Ignore;
			Text(tile, DungeonStyles.Words(style), "dungeons-card__words").pickingMode = PickingMode.Ignore;
		}

		private void HowBig()
		{
			VisualElement row = Box(detail, "dungeons-choices");
			VisualElement big = Box(row, "dungeons-choices__one");
			Text(big, "4  How big", "dungeons-step");
			VisualElement sizes = Box(big, "dungeons-uses");
			foreach (DungeonSize each in new[] { DungeonSize.Small, DungeonSize.Normal, DungeonSize.Large })
			{
				DungeonSize size = each;
				DungeonSettings s = new DungeonWish { Biome = wish.Biome, Preset = wish.Preset, Style = wish.Style, Size = size }.Settings();
				Button press = Press(sizes, $"{DungeonKitBook.SizeWords(size)}, {s.MainRooms + s.SideRooms} rooms", null, () => Change(w => w.Size = size));
				press.AddToClassList("dungeons-tab");
				press.EnableInClassList("dungeons-tab--on", wish.Size == size);
			}
			VisualElement whom = Box(row, "dungeons-choices__one");
			Text(whom, "5  Who it is for", "dungeons-step");
			VisualElement people = Box(whom, "dungeons-uses");
			Button pick = Press(people, wish.Race != null ? DungeonWho.Of(wish.Race).Words : "Those who belong there", "The race that lives there. The whole dungeon is built large enough for it.", null);
			pick.AddToClassList("dungeons-tab");
			pick.EnableInClassList("dungeons-tab--on", wish.Race != null);
			pick.clicked += () => DungeonPicker.Show(pick.worldBound, "Who it is for",
				DungeonsPage.RaceEntries(page.Services.Races(), "Those who belong there", race => Change(w => w.Race = race)));
		}

		private void Kits()
		{
			Text(detail, "What it is built from", "dungeons-step");
			VisualElement kits = Box(detail, "dungeons-kits");
			foreach (KitRecipe recipe in land.Recipes)
			{
				string address = recipe.Address;
				var card = new Button(() => page.OpenKit(address)) { tooltip = recipe.About + "\n\nPress to see its pieces." };
				card.AddToClassList("dungeons-kit");
				kits.Add(card);
				var picture = new DungeonKitPicture();
				picture.Show(recipe);
				card.Add(picture);
				Text(card, recipe.Title, "dungeons-card__name").pickingMode = PickingMode.Ignore;
				Text(card, DungeonKitBook.FormWords(recipe.Form), "dungeons-card__words").pickingMode = PickingMode.Ignore;
			}
		}

		private static (List<Color>, int[], List<string>) Mix(DungeonMix mix)
		{
			var colours = new List<Color>();
			var names = new List<string>();
			for (int i = 0; i < (mix?.Kits?.Count ?? 0); i++)
			{
				colours.Add(DungeonMapColours.Kit(mix.KitOf(i)));
				names.Add(DungeonKitBook.Name(mix.NameOf(i)));
			}
			return (colours, DungeonMixRules.Percent(mix), names);
		}
	}
}
#endif
