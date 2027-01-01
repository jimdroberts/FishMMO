#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared.Biomes;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The parts of the Dungeons page.</summary>
	public enum DungeonsPart
	{
		/// <summary>The dungeons there are, one of them open.</summary>
		Mine,
		/// <summary>Making a new one: the lands and their ready-made dungeons.</summary>
		Start,
		Kits,
		/// <summary>The rooms dungeons are made of, and drawing one's own.</summary>
		Rooms,
		Random,
		/// <summary>A camera's way through a dungeon, and films of it.</summary>
		Films,
		Setup,
	}

	/// <summary>Going from one part of the page to another, and starting a new dungeon.</summary>
	public sealed partial class DungeonsPage
	{
		private const string PartKey = "FishMMO.Dungeons.Part";

		private static readonly (DungeonsPart part, string words, string tip)[] Parts =
		{
			(DungeonsPart.Mine, "My dungeons", "The dungeons you have made: change them, look at them, build them."),
			(DungeonsPart.Start, "New dungeon", "Pick a land and press one button, or choose how it is laid out, how big and for whom."),
			(DungeonsPart.Kits, "Kits", "The pieces dungeons are built from. Put your own prefabs in."),
			(DungeonsPart.Rooms, "Rooms", "The rooms dungeons are laid out with: leave some out, use some more, draw your own."),
			(DungeonsPart.Random, "Random dungeons", "Dungeons that are made anew as players enter them."),
			(DungeonsPart.Films, "Films", "Flies through a dungeon by itself, and makes a film of it to share."),
			(DungeonsPart.Setup, "Set up", "Makes the kits, the lands' dungeons and everything else that has to be there first."),
		};

		private readonly Dictionary<DungeonsPart, Button> partTabs = new Dictionary<DungeonsPart, Button>();
		private VisualElement partHost, piecesBar;
		private Label piecesWords;
		private DungeonsPart part;
		private DungeonStartView start;
		private DungeonKitView kitView;
		private DungeonRoomView rooms;
		private DungeonRandomView random;
		private DungeonFilmView films;
		private DungeonSetupView setupView;

		/// <summary>What the page asks of the rest of the module.</summary>
		public DungeonPageServices Services => services;

		/// <summary>The part shown.</summary>
		public DungeonsPart PartShown => part;

		private void BuildParts()
		{
			VisualElement strip = Box(this, "dungeons-parts");
			foreach ((DungeonsPart part, string words, string tip) each in Parts)
			{
				DungeonsPart one = each.part;
				Button tab = Press(strip, each.words, each.tip, () => ShowPart(one));
				tab.AddToClassList("dungeons-part");
				partTabs.Add(one, tab);
			}
			piecesBar = Box(this, "dungeons-notice");
			piecesBar.AddToClassList("dungeons-notice--bad");
			piecesWords = Text(piecesBar, string.Empty, "dungeons-notice__words");
			Press(piecesBar, "Make them", "Makes the kits' prefabs. This is done once on each machine and takes a while.", () =>
			{
				ShowPart(DungeonsPart.Setup);
				setupView.MakeKits();
			});
			LookForPieces();
		}

		/// <summary>Says so, over every part, while the pieces of kits are not made on this machine: nothing can be built or shown without them.</summary>
		internal void LookForPieces()
		{
			int missing = services.Tools.Missing?.Invoke().Count ?? 0;
			piecesWords.text = DungeonPageServices.MissingWords(missing);
			Show(piecesBar, missing > 0);
		}

		/// <summary>Shows one part of the page. Each is made the first time it is shown.</summary>
		public void ShowPart(DungeonsPart shownPart)
		{
			StopCheck();
			Hide(notice);
			map.StopWalk();
			part = shownPart;
			SessionState.SetInt(PartKey, (int)part);
			foreach (KeyValuePair<DungeonsPart, Button> tab in partTabs)
			{
				tab.Value.EnableInClassList("dungeons-part--on", tab.Key == part);
			}
			bool mine = part == DungeonsPart.Mine;
			Show(bar, mine);
			Show(columns, mine);
			Show(partHost, !mine);
			// What is not in sight lets go of its pictures and buildings.
			partHost.Clear();
			switch (part)
			{
				case DungeonsPart.Mine:
					Generate(true);
					RefreshAll();
					RefreshList();
					break;
				case DungeonsPart.Start:
					partHost.Add(start ??= new DungeonStartView(this));
					break;
				case DungeonsPart.Kits:
					partHost.Add(kitView ??= new DungeonKitView(this));
					kitView.Refresh();
					break;
				case DungeonsPart.Rooms:
					partHost.Add(rooms ??= new DungeonRoomView(this));
					rooms.Refresh();
					break;
				case DungeonsPart.Random:
					partHost.Add(random ??= new DungeonRandomView(this));
					random.Refresh();
					break;
				case DungeonsPart.Films:
					partHost.Add(films ??= new DungeonFilmView(this));
					films.Refresh();
					break;
				case DungeonsPart.Setup:
					partHost.Add(setupView ??= new DungeonSetupView(this));
					setupView.Refresh();
					break;
			}
		}

		/// <summary>Goes to the films, with a dungeon that is not the one open on the page.</summary>
		public void Film(string title, Func<DungeonPreview> make)
		{
			films ??= new DungeonFilmView(this);
			films.Take(title, make);
			ShowPart(DungeonsPart.Films);
		}

		/// <summary>The land of a place, or null where nothing says or it has no dungeons of its own.</summary>
		public static BiomeSuite LandOf(DungeonPlace place)
		{
			BiomeTemplate biome = place?.Biome;
			return biome != null ? BiomeSuites.Find(biome.name) : null;
		}

		/// <summary>
		/// Makes a new dungeon and opens it: its design, and with <paramref name="build"/> its scene, its entrance and who lives
		/// there. Where no entrance was picked one is looked for.
		/// </summary>
		public void Make(DungeonWish wish, bool build, string folder = DungeonDesignLibrary.Folder)
		{
			string where = wish.Place != null ? $"Its entrance is {wish.Place.Name} in {wish.Place.HostScene}." : null;
			var notes = new List<string>();
			DungeonDesign made;
			try
			{
				if (wish.Place == null)
				{
					EditorUtility.DisplayProgressBar("New dungeon", "Looking for a place for it…", 0.1f);
					wish.Place = DungeonMaker.FindPlace(wish.Biome, services, services.Entrances(), out where);
				}
				EditorUtility.DisplayProgressBar("New dungeon", "Laying it out…", 0.3f);
				made = DungeonMaker.Make(wish, services, notes, folder);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			notes = DungeonKitBook.Plain(notes);
			// The next one is another dungeon, at another entrance.
			start?.TakePlace(null);
			OpenNew(made, null);
			string whyNot = WhyNot();
			if (build && whyNot == null)
			{
				Build(where, notes);
				return;
			}
			Say(build ? "dungeons-notice--bad" : "dungeons-notice--good", $"{DungeonDesignLibrary.Title(made)} is made. {where} " + (whyNot != null ? whyNot + "." : "Change what you like, then press \"Build scene\"."), notes);
		}

		/// <summary>
		/// Keeps one of the dungeons a random design turned into: makes a design of it, opens that, and with
		/// <paramref name="build"/> builds its scene.
		/// </summary>
		public void Keep(RandomDungeonDesign from, RandomDungeon dungeon, string name, bool build = true, string folder = null)
		{
			var notes = new List<string>();
			DungeonDesign made;
			string problem;
			try
			{
				EditorUtility.DisplayProgressBar("Make this a scene", "Looking for a place for it…", 0.1f);
				problem = DungeonFromRandom.Make(from, dungeon, name, services, notes, out made, folder);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			notes = DungeonKitBook.Plain(notes);
			if (problem != null)
			{
				Say("dungeons-notice--bad", "It was not made: " + DungeonKitBook.Plain(problem), notes);
				return;
			}
			OpenNew(made, null);
			const string After = "Nothing leads to it yet: pick an entrance for it here when it is to be played.";
			string whyNot = WhyNot();
			if (build && whyNot == null)
			{
				Build($"It is seed {dungeon.Seed} of {DungeonRandomLibrary.Title(from)}, and stays as it is now. {After}", notes);
				return;
			}
			Say(whyNot != null ? "dungeons-notice--bad" : "dungeons-notice--good", $"{DungeonDesignLibrary.Title(made)} is made. " + (whyNot != null ? whyNot + "." : "Change what you like, then press \"Build scene\". " + After), notes);
		}

		/// <summary>Makes an empty dungeon and opens it.</summary>
		public void StartOwn(DungeonPlace at)
		{
			OpenNew(DungeonDesignLibrary.Create(), at);
			Say(null, "An empty design. Give it a shape under \"2 Shape\" and something to be built from under \"3 Kits\".", null);
		}

		private void OpenNew(DungeonDesign made, DungeonPlace at)
		{
			EditorUtility.SetDirty(made);
			Select(made);
			ShowPart(DungeonsPart.Mine);
			if (at != null)
			{
				TakePlace(at);
				Refresh();
			}
			Save();
		}

		/// <summary>Changes which rooms the dungeon that is open is laid out with, as one step that can be undone.</summary>
		public void ChangeRooms(string what, Action<DungeonSettings> edit)
		{
			Change(what, d => edit(d.Settings), true);
			Refresh();
			if (part == DungeonsPart.Rooms)
			{
				rooms.Refresh();
			}
		}

		/// <summary>Opens the kit gallery at a kit.</summary>
		public void OpenKit(string address)
		{
			ShowPart(DungeonsPart.Kits);
			kitView.Open(address);
		}

		/// <summary>Lets somebody pick one of the entrances in the world.</summary>
		public void PickEntranceFor(Rect under, Action<DungeonPlace> take)
		{
			List<DungeonPlace> places = ReadEntrances();
			DungeonPicker.Show(under, places.Count > 0 ? "Entrances in the world" : "No scene has an entrance yet", PlaceEntries(places, null, take, null));
		}

		/// <summary>Makes a design for every entrance nothing is behind yet: each the dungeon of its own land.</summary>
		public void StartEvery()
		{
			List<DungeonPlace> open = ReadEntrances().FindAll(one => one.IsOpen);
			if (open.Count == 0)
			{
				Say(null, "Every entrance in the world leads somewhere already.", null);
				return;
			}
			if (!EditorUtility.DisplayDialog("A dungeon for every open entrance", $"{open.Count} {DungeonFacts.Plural(open.Count, "entrance")} in the world {(open.Count == 1 ? "leads" : "lead")} nowhere yet. "
				+ "Each gets a design that suits its land. Their scenes are not built: look at them first, then build each.", $"Make {open.Count}", "Cancel"))
			{
				return;
			}
			var notes = new List<string>();
			DungeonDesign last = null;
			int made = 0;
			try
			{
				for (int i = 0; i < open.Count; i++)
				{
					if (EditorUtility.DisplayCancelableProgressBar("Dungeons", $"{open[i].Name}, {open[i].HostScene}", (float)i / open.Count))
					{
						break;
					}
					DungeonDesign one = DungeonDesignLibrary.ForEntrance(open[i], services, notes);
					if (one != null)
					{
						made++;
						last = one;
					}
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			if (last != null)
			{
				Select(last);
				ShowPart(DungeonsPart.Mine);
			}
			Say(made > 0 ? "dungeons-notice--good" : "dungeons-notice--bad", $"{made} of {open.Count} made.", DungeonKitBook.Plain(notes));
		}

		private List<DungeonPlace> ReadEntrances()
		{
			try
			{
				EditorUtility.DisplayProgressBar("Dungeons", "Looking for entrances in the world scenes…", 0.5f);
				return services.Entrances();
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
		}
	}
}
#endif
