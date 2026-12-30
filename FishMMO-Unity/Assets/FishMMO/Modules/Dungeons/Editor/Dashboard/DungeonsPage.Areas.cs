#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The two ways a dungeon is laid out, which great areas it has, and the versions of it somebody liked.</summary>
	public sealed partial class DungeonsPage
	{
		private const int MostKept = 24;

		private static readonly List<bool> layouts = new List<bool> { false, true };

		/// <summary>How wide a cavern may be asked for, in metres; 0 for none.</summary>
		private static readonly List<int> caverns = new List<int> { 0, 200, 300, 400, 600, 800, DungeonSettings.MostCavern };

		private void AreaControls(VisualElement section)
		{
			Choice(section, "Layout", "Rooms and corridors: one room after another. Great areas: a few huge chambers with ledges, bridges and ways down, and the rooms built off them.",
				layouts, vast => vast ? "Great areas" : "Rooms and corridors", d => d.Settings.Areas > 0, (d, vast) => Vast(d.Settings, vast), true);
			VisualElement own = Box(section, null);
			Choice(own, "Size", "Great areas of the usual size, or one cavern in their place, up to a kilometre across, with a country of its own in it. The largest take a server some seconds more to open.",
				caverns, metres => metres == 0 ? "Usual, 125 to 180 m" : $"One cavern, {metres:N0} m", d => caverns.FindLast(metres => metres <= d.Settings.Cavern), (d, metres) => d.Settings.Cavern = metres, true);
			Whole(own, "Great areas", "How many of its rooms are great areas. The others lie round them.", 1, DungeonSettings.MostAreas, s => Mathf.Max(1, s.Areas), (s, v) => s.Areas = v);
			Part(own, "Moving parts", "Ferries, platforms that rise, stones that sink and bridges that fall and are drawn up again. 0 none, 1 as many as there is room for. There is always another way.", 0f, 1f, d => d.Settings.Moving, (d, v) => d.Settings.Moving = v, true);
			VisualElement row = Box(own, "dungeons-row");
			Button pick = Press(row, string.Empty, "Which kinds of great area it may have. Pick one again to take it out.", null);
			pick.AddToClassList("dungeons-pick");
			pick.AddToClassList("dungeons-grow");
			pick.clicked += () => DungeonPicker.Show(pick.worldBound, "Great areas", AreaEntries(design, ToggleArea));
			Press(row, "New version", "The same kind of area laid anew: other ledges, bridges, height and size.", Another);
			VisualElement deeper = Box(own, "dungeons-row");
			Button ends = Press(deeper, string.Empty, "The land it goes down into: its last rooms, its last great area and the boss's are built from that land's pieces.", null);
			ends.AddToClassList("dungeons-pick");
			ends.AddToClassList("dungeons-grow");
			ends.clicked += () => DungeonPicker.Show(ends.worldBound, "Ends in", EndEntries(land => Change("Choose where it ends", d => DungeonLands.EndIn(d.Settings, land), true)));
			Label about = Text(own, string.Empty, "dungeons-small");
			refreshers.Add(() =>
			{
				own.style.display = design.Settings.Areas > 0 ? DisplayStyle.Flex : DisplayStyle.None;
				pick.text = AreaWords(design.Settings);
				string end = DungeonLands.End(design.Settings);
				ends.text = end == null ? "Ends in its own land" : "Ends in: " + DungeonKitBook.Spaced(end);
				about.text = AreaAbout(design.Settings);
			});
		}

		/// <summary>Lays a dungeon round great areas, or not.</summary>
		public static void Vast(DungeonSettings settings, bool vast)
		{
			settings.Areas = vast ? Mathf.Max(1, settings.Areas) : 0;
			if (vast)
			{
				// They are drawn rooms, and want the height.
				settings.Presets = settings.Presets > 0f ? settings.Presets : 0.5f;
				settings.Floors = Mathf.Max(settings.Floors, DungeonSettings.AreaFloors);
			}
		}

		/// <summary>Takes a kind of area into a dungeon, or out of it when it has it.</summary>
		public static void Toggle(DungeonSettings settings, int number)
		{
			settings.AreaKinds = settings.AreaKinds ?? new List<int>();
			if (!settings.AreaKinds.Remove(number))
			{
				settings.AreaKinds.Add(number);
				settings.AreaKinds.Sort();
			}
		}

		private void ToggleArea(int number) => Change("Pick a great area", d =>
		{
			if (number == 0)
			{
				d.Settings.AreaKinds = new List<int>();
				return;
			}
			if (number == Labyrinths)
			{
				d.Settings.AreaKinds = AreaDesigns.All.Where(each => each.Walk == AreaWalk.Labyrinth).Select(each => each.Number).OrderBy(each => each).ToList();
				return;
			}
			if (number == Buildings)
			{
				d.Settings.AreaKinds = AreaDesigns.All.Where(each => each.Monument != MonumentKind.None).Select(each => each.Number).OrderBy(each => each).ToList();
				return;
			}
			Toggle(d.Settings, number);
		}, true);

		/// <summary>How much of the way leads through chambers of its own, and which kinds those are.</summary>
		private void LinkControls(VisualElement section)
		{
			Part(section, "Linking chambers", "How many of the crossings are whole chambers laid for this dungeon alone: a causeway over still water, a hall of piers, a stair down a well.", 0f, 1f, d => d.Settings.Links, (d, v) => d.Settings.Links = v, true);
			Button pick = Press(section, string.Empty, "Which kinds of linking chamber it may have. Pick one again to take it out.", null);
			pick.AddToClassList("dungeons-pick");
			pick.clicked += () => DungeonPicker.Show(pick.worldBound, "Linking chambers", LinkEntries(design.Settings, number => Change("Pick a linking chamber", d => ToggleLink(d.Settings, number), true)));
			refreshers.Add(() =>
			{
				pick.text = LinkWords(design.Settings);
				pick.style.display = design.Settings.Links > 0f && design.Settings.Passages > 0f ? DisplayStyle.Flex : DisplayStyle.None;
			});
		}

		/// <summary>Takes a kind of linking chamber into a dungeon, or out of it when it has it; 0 for any.</summary>
		public static void ToggleLink(DungeonSettings settings, int number)
		{
			settings.LinkKinds = settings.LinkKinds ?? new List<int>();
			if (number == 0)
			{
				settings.LinkKinds.Clear();
			}
			else if (!settings.LinkKinds.Remove(number))
			{
				settings.LinkKinds.Add(number);
				settings.LinkKinds.Sort();
			}
		}

		/// <summary>The kinds of linking chamber as the list shows them.</summary>
		public static List<DungeonPicker.Entry> LinkEntries(DungeonSettings settings, Action<int> pick)
		{
			var entries = new List<DungeonPicker.Entry> { new DungeonPicker.Entry(null, "Any there are", () => pick(0)) };
			foreach (LinkKind kind in Enum.GetValues(typeof(LinkKind)))
			{
				int number = (int)kind;
				string name = LinkChambers.NameOf(kind);
				entries.Add(new DungeonPicker.Entry("Kinds", settings.LinkKinds != null && settings.LinkKinds.Contains(number) ? name + " (in it)" : name, () => pick(number)));
			}
			return entries;
		}

		public static string LinkWords(DungeonSettings settings)
		{
			List<string> names = (settings.LinkKinds ?? new List<int>()).Where(number => Enum.IsDefined(typeof(LinkKind), (byte)number)).Select(number => LinkChambers.NameOf((LinkKind)number)).ToList();
			return names.Count == 0 ? "Any kind of linking chamber" : names.Count <= 2 ? string.Join(", ", names) : $"{names[0]}, {names[1]} and {names.Count - 2} more";
		}

		/// <summary>Stands for every labyrinth there is, where a list asks for one kind of area.</summary>
		public const int Labyrinths = -1;

		/// <summary>Stands for every area with a building in it.</summary>
		public const int Buildings = -2;

		/// <summary>The lands a dungeon can end in.</summary>
		public static List<DungeonPicker.Entry> EndEntries(Action<string> pick)
		{
			var entries = new List<DungeonPicker.Entry> { new DungeonPicker.Entry(null, "Its own land", () => pick(null)) };
			foreach (BiomeSuite each in BiomeSuites.All.OrderBy(one => one.Biome, StringComparer.OrdinalIgnoreCase))
			{
				string land = each.Biome;
				entries.Add(new DungeonPicker.Entry("Lands", DungeonKitBook.Spaced(land), () => pick(land)));
			}
			return entries;
		}

		/// <summary>The kinds of area as the list shows them: those of the dungeon's own lands first.</summary>
		public static List<DungeonPicker.Entry> AreaEntries(DungeonDesign design, Action<int> pick)
		{
			var entries = new List<DungeonPicker.Entry> { new DungeonPicker.Entry(null, "Any that suits its land", () => pick(0)), new DungeonPicker.Entry(null, "Labyrinths only", () => pick(Labyrinths)), new DungeonPicker.Entry(null, "Great buildings only", () => pick(Buildings)) };
			List<string> kits = design.Settings.Mix?.Kits?.Select(kit => kit.Kit).ToList() ?? new List<string>();
			List<int> has = design.Settings.AreaKinds ?? new List<int>();
			foreach (AreaDesign each in AreaDesigns.All.OrderBy(one => one.Name, StringComparer.OrdinalIgnoreCase))
			{
				int number = each.Number;
				string group = kits.Any(each.Suits) ? "Suit its land" : "Others";
				entries.Add(new DungeonPicker.Entry(group, has.Contains(number) ? each.Name + " (in it)" : each.Name, () => pick(number)));
			}
			// The list keeps the order its groups first come in.
			return entries.OrderBy(entry => entry.Group == null ? 0 : entry.Group == "Others" ? 2 : 1).ToList();
		}

		public static string AreaWords(DungeonSettings settings)
		{
			List<string> names = Known(settings).Select(design => design.Name).ToList();
			return names.Count == 0 ? "Any that suits its land" : names.Count <= 3 ? string.Join(", ", names) : $"{names[0]}, {names[1]} and {names.Count - 2} more";
		}

		public static string AreaAbout(DungeonSettings settings)
		{
			List<AreaDesign> known = Known(settings);
			return known.Count == 1 ? known[0].About : known.Count == 0 ? "Each seed takes others of those that suit the land it is built from." : "Each seed takes some of these.";
		}

		private static List<AreaDesign> Known(DungeonSettings settings) => (settings.AreaKinds ?? new List<int>()).Select(AreaDesigns.Get).Where(design => design != null).ToList();

		// The versions somebody liked.
		private void SeedControls(VisualElement section)
		{
			VisualElement row = Box(section, "dungeons-row");
			Press(row, "New version", "Another dungeon with the same settings.", Another);
			Button keep = Press(row, "Keep this one", "Remembers this seed, so that you can come back to it.", () => Change("Keep a seed", d => Keep(d, d.Seed)));
			VisualElement kept = Box(section, null);
			refreshers.Add(() =>
			{
				keep.SetEnabled(!design.KeptSeeds.Contains(design.Seed) && design.KeptSeeds.Count < MostKept);
				kept.Clear();
				foreach (long each in design.KeptSeeds)
				{
					long seed = each;
					VisualElement line = Box(kept, "dungeons-row");
					Button show = Press(line, seed == design.Seed ? $"{Digits(seed)} (shown)" : Digits(seed), "Shows this version.", () => Change("Show a kept seed", d => d.Seed = seed, true));
					show.AddToClassList("dungeons-grow");
					show.SetEnabled(seed != design.Seed);
					Press(line, "Forget", "Takes it off this list. The dungeon stays as it is.", () => Change("Forget a seed", d => d.KeptSeeds.Remove(seed)));
				}
			});
		}

		private static string Digits(long seed) => seed.ToString(CultureInfo.InvariantCulture);

		/// <summary>Remembers a seed; once, and no more than there is room for.</summary>
		public static void Keep(DungeonDesign design, long seed)
		{
			if (!design.KeptSeeds.Contains(seed) && design.KeptSeeds.Count < MostKept)
			{
				design.KeptSeeds.Add(seed);
			}
		}
	}
}
#endif
