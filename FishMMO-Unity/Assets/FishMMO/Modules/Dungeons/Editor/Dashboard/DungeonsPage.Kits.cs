#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a dungeon is built from: its kits, how much of each and where; the building itself; and editing it by hand.</summary>
	public sealed partial class DungeonsPage
	{
		/// <summary>One kit's line. Kept while the number of kits stays, so that a slider being pulled is not taken away.</summary>
		private sealed class MixLine
		{
			public VisualElement Root, Forms, Chip;
			public Button Name;
			public Label Amount;
			public Slider Share;
			public PopupField<MixPlace> Where;
			public string FormsOf;
		}

		private readonly List<MixLine> mixLines = new List<MixLine>();
		private VisualElement mixRows;

		// ── 3 Kits ──

		private void KitControls(VisualElement section)
		{
			Label none = Text(section, "One look throughout, by the land at its entrance. Add a kit to choose for yourself; with several, the dungeon goes from one to the next.", "dungeons-small");
			mixRows = Box(section, null);
			VisualElement row = Box(section, "dungeons-row");
			Button add = Press(row, "Add a kit…", "Halls, caves or open air, from any land.", null);
			add.clicked += () => PickKit(add.worldBound, (address, forms) =>
			{
				string problem = null;
				ChangeMix("Add a kit", s => problem = DungeonMixRules.Add(s, address, forms));
				if (problem != null)
				{
					Say("dungeons-notice--bad", problem, null);
				}
			});
			Button take = Press(row, "Take a land's…", "The kits of one of a land's ready-made dungeons. The shape stays as it is.", null);
			take.clicked += () => DungeonPicker.Show(take.worldBound, "Ready-made dungeons", PresetEntries());
			SliderInt changes = Whole(section, "Changes", "How often the way to the boss goes from one kit to another.", 0, DungeonMix.MostChanges, s => s.Mix?.Changes ?? 0,
				(s, v) => (s.Mix ??= new DungeonMix()).Changes = v);
			Label problems = Text(section, string.Empty, "dungeons-small");
			problems.AddToClassList("dungeons-small--warn");
			UseControls(section);
			VisualElement old = Box(section, null);
			ThemeControls(old);

			refreshers.Add(() =>
			{
				DungeonMix mix = design.Settings.Mix;
				bool any = mix != null && mix.Any;
				Show(none, !any);
				Show(old, !any);
				Show(changes, any && mix.Kits.Count > 1);
				RefreshMix(mix);
				List<string> wrong = DungeonMixRules.Problems(design.Settings);
				problems.text = string.Join("\n", wrong);
				Show(problems, wrong.Count > 0);
			});
		}

		private void ChangeMix(string what, Action<DungeonSettings> edit) => Change(what, d => edit(d.Settings), true);

		private void RefreshMix(DungeonMix mix)
		{
			int count = mix?.Kits?.Count ?? 0;
			while (mixLines.Count > count)
			{
				mixLines[mixLines.Count - 1].Root.RemoveFromHierarchy();
				mixLines.RemoveAt(mixLines.Count - 1);
			}
			while (mixLines.Count < count)
			{
				mixLines.Add(MakeLine(mixLines.Count));
			}
			if (count == 0)
			{
				return;
			}
			int[] asked = DungeonMixRules.Percent(mix);
			int[] laid = plan != null ? DungeonMixRules.Laid(plan, mix.Names().Count) : Array.Empty<int>();
			int all = 0;
			foreach (int cells in laid)
			{
				all += cells;
			}
			for (int i = 0; i < count; i++)
			{
				DungeonMixKit kit = mix.Kits[i] ?? new DungeonMixKit { Share = 0f };
				MixLine line = mixLines[i];
				int number = mix.KitOf(i);
				string address = mix.NameOf(i), land = DungeonKitBook.BiomeOf(address);
				line.Chip.style.backgroundColor = DungeonMapColours.Kit(number);
				line.Name.text = DungeonKitBook.Name(address);
				line.Name.tooltip = (land != null ? DungeonKitBook.Spaced(land) + ". " : string.Empty) + "Press to take another kit in its place.";
				line.Amount.text = kit.Share <= 0f ? "left out" : all > 0 ? $"{asked[i]}%, here {Mathf.RoundToInt(100f * laid[number] / all)}%" : $"{asked[i]}%";
				line.Share.SetValueWithoutNotify(kit.Share);
				line.Where.SetValueWithoutNotify(kit.Where);
				RefreshForms(line, i, kit, address);
			}
		}

		private MixLine MakeLine(int at)
		{
			var line = new MixLine { Root = Box(mixRows, "dungeons-line") };
			VisualElement head = Box(line.Root, "dungeons-row");
			line.Chip = Chip(head, Color.gray, "Its colour on the map.");
			line.Name = Press(head, string.Empty, null, null);
			line.Name.AddToClassList("dungeons-line__kit");
			line.Name.AddToClassList("dungeons-grow");
			line.Name.clicked += () => PickKit(line.Name.worldBound, (address, forms) => ChangeMix("Exchange a kit", s =>
			{
				s.Mix.Kits[at].Kit = address;
				s.Mix.Kits[at].Forms = new List<SpaceForm>(forms);
			}));
			Press(head, "Pieces", "Opens it in the kit gallery.", () => OpenKit(design.Settings.Mix.NameOf(at)));
			Press(head, "Remove", null, () => ChangeMix("Remove a kit", s => DungeonMixRules.Remove(s.Mix, at)));
			line.Amount = Text(line.Root, string.Empty, "dungeons-small");
			line.Share = new Slider("How much", 0f, 1f) { tooltip = "Next to the other kits. 0 leaves it out." };
			line.Share.RegisterValueChangedCallback(evt =>
			{
				float value = Mathf.Round(evt.newValue * 20f) / 20f;
				if (!Mathf.Approximately(value, design.Settings.Mix.Kits[at].Share))
				{
					ChangeMix("How much of a kit", s => s.Mix.Kits[at].Share = value);
				}
			});
			line.Root.Add(line.Share);
			line.Where = new PopupField<MixPlace>("Where", new List<MixPlace>(DungeonMixRules.Places), 0, DungeonMixRules.PlaceWords, DungeonMixRules.PlaceWords);
			line.Where.RegisterValueChangedCallback(evt => ChangeMix("Where a kit is", s => s.Mix.Kits[at].Where = evt.newValue));
			line.Root.Add(line.Where);
			line.Forms = Box(line.Root, "dungeons-row");
			return line;
		}

		/// <summary>What kinds of space a kit is used for, where it can build more than one.</summary>
		private void RefreshForms(MixLine line, int at, DungeonMixKit kit, string address)
		{
			List<SpaceForm> can = FormsOf(address);
			string now = address + "/" + string.Join(",", can) + "/" + string.Join(",", kit.Forms ?? new List<SpaceForm>());
			if (line.FormsOf == now)
			{
				return;
			}
			line.FormsOf = now;
			line.Forms.Clear();
			Show(line.Forms, can.Count > 1);
			foreach (SpaceForm each in can)
			{
				SpaceForm form = each;
				var toggle = new Toggle { text = DungeonKitBook.FormWords(form), value = kit.Forms != null && kit.Forms.Contains(form) };
				toggle.RegisterValueChangedCallback(evt =>
				{
					// The last one cannot be taken away: drawn again, it shows that.
					line.FormsOf = null;
					ChangeMix("What a kit builds", s => DungeonMixRules.SetForm(s.Mix.Kits[at], form, evt.newValue));
				});
				line.Forms.Add(toggle);
			}
		}

		/// <summary>The kinds of space a kit can build: as its asset says, before there is one as its recipe does.</summary>
		private List<SpaceForm> FormsOf(string address)
		{
			DungeonKit kit = services.Kit(address);
			return kit != null && kit.Forms.Count > 0 ? kit.Forms : new List<SpaceForm> { DungeonKitBook.Recipe(address)?.Form ?? SpaceForm.Built };
		}

		private void PickKit(Rect under, Action<string, List<SpaceForm>> take)
		{
			var entries = new List<DungeonPicker.Entry>();
			BiomeSuite here = LandOf(place);
			foreach (KitRecipe each in here != null ? here.Recipes : new List<KitRecipe>())
			{
				string address = each.Address;
				entries.Add(new DungeonPicker.Entry(null, $"{each.Title} (the land here)", () => take(address, FormsOf(address))));
			}
			foreach (string each in DungeonKitView.Find(null, DungeonKitLibrary.Made()))
			{
				if (DungeonKitBook.IsBase(each))
				{
					continue;
				}
				string address = each, land = DungeonKitBook.BiomeOf(address);
				KitRecipe recipe = DungeonKitBook.Recipe(address);
				string kind = recipe != null ? $" ({DungeonKitBook.FormWords(recipe.Form).ToLowerInvariant()})" : string.Empty;
				entries.Add(new DungeonPicker.Entry(land != null ? DungeonKitBook.Spaced(land) : recipe != null ? "For any land" : "My own", DungeonKitBook.Name(address) + kind, () => take(address, FormsOf(address))));
			}
			DungeonPicker.Show(under, "Kits", entries);
		}

		private List<DungeonPicker.Entry> PresetEntries()
		{
			var entries = new List<DungeonPicker.Entry>();
			BiomeSuite here = LandOf(place);
			if (here != null)
			{
				AddPresets(entries, here, null, " (the land here)");
			}
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				AddPresets(entries, suite, DungeonKitBook.Spaced(suite.Biome), string.Empty);
			}
			return entries;
		}

		private void AddPresets(List<DungeonPicker.Entry> entries, BiomeSuite suite, string group, string after)
		{
			foreach (SuitePreset each in services.Presets(suite.Biome))
			{
				SuitePreset preset = each;
				if (preset != null)
				{
					entries.Add(new DungeonPicker.Entry(group, preset.Name + after, () => Change("Kits of " + preset.Name, d => DungeonDesignLibrary.Take(d, preset, false), true)));
				}
			}
		}

		// ── What its rooms were for ──

		private void UseControls(VisualElement section)
		{
			var fold = new Foldout { text = "What its rooms were for", value = false };
			section.Add(fold);
			Label words = Text(fold, string.Empty, "dungeons-small");
			VisualElement chips = Box(fold, "dungeons-uses");
			foreach (string each in DungeonDressing.RoomNames)
			{
				string use = each;
				Button chip = Press(chips, DungeonKitBook.Spaced(use), null, () => Change("What its rooms were for", d => ToggleUse(d.Settings, use), true));
				chip.AddToClassList("dungeons-tab");
				refreshers.Add(() => chip.EnableInClassList("dungeons-tab--on", design.Settings.Uses != null && design.Settings.Uses.Contains(use)));
			}
			refreshers.Add(() =>
			{
				bool any = design.Settings.Uses != null && design.Settings.Uses.Count > 0;
				words.text = any ? "Its built rooms are furnished as these. Caves and open air keep what their kits say." : "None chosen: each kit says what its rooms were. Press some to choose for the built ones.";
			});
		}

		/// <summary>Adds a use for the rooms, or takes it away however often it is named.</summary>
		public static void ToggleUse(DungeonSettings settings, string use)
		{
			settings.Uses ??= new List<string>();
			if (settings.Uses.RemoveAll(u => u == use) == 0)
			{
				settings.Uses.Add(use);
			}
		}

		// ── The building ──

		private DungeonBuildingView solid;
		private Button mapTab, solidTab, kitsTab;
		private Label solidWords;
		private bool threeD, solidStale = true, solidAsked;

		private void SolidTabs(VisualElement parent)
		{
			mapTab = Press(parent, "Map", "The floors, drawn flat.", () => Look(false));
			mapTab.AddToClassList("dungeons-tab");
			solidTab = Press(parent, "3D", "The dungeon itself, built from the real pieces. Drag to turn it, the wheel comes nearer.", () => Look(true));
			solidTab.AddToClassList("dungeons-tab");
			kitsTab = Press(parent, "Kits in colour", "Colours each room by the kit it is built from, instead of by what it is for.", () =>
			{
				map.ByKit = !map.ByKit;
				RefreshTabs();
				RefreshLegend();
			});
			kitsTab.AddToClassList("dungeons-tab");
		}

		/// <summary>Shows the building instead of the map, or the map again.</summary>
		public void Look(bool building)
		{
			threeD = building;
			map.StopWalk();
			Show(map, !threeD);
			Show(solid, threeD);
			RefreshTabs();
			ShowLegend(legendOn, false);
			AskSolid();
		}

		/// <summary>Notes that the dungeon changed: the building is put together again when it is in sight.</summary>
		private void SolidChanged()
		{
			solidStale = true;
			solidWords.text = string.Empty;
			AskSolid();
		}

		private void AskSolid()
		{
			if (!threeD || !solidStale || solidAsked)
			{
				return;
			}
			solidAsked = true;
			// Not with every step of a slider: laying the pieces takes longer than drawing the map.
			schedule.Execute(StandSolid).ExecuteLater(solid.Any ? 250 : 20);
		}

		private void StandSolid()
		{
			solidAsked = false;
			if (!threeD || !solidStale)
			{
				return;
			}
			solidStale = false;
			DungeonPreview preview = Preview(out string problem);
			if (preview == null)
			{
				solid.ShowNothing(problem);
				return;
			}
			solid.Show(preview, true);
			solid.Cut(map.Whole ? int.MaxValue : map.Level);
			solidWords.text = preview.Words + ". " + preview.Figures;
			solidWords.EnableInClassList("dungeons-small--warn", preview.Faults.Count > 0);
		}

		/// <summary>The dungeon put together from its kits, or null and why not.</summary>
		internal DungeonPreview Preview(out string problem)
		{
			if (plan == null)
			{
				problem = planProblem ?? "There is no dungeon to show.";
				return null;
			}
			List<DungeonKit> kits = DungeonKitLibrary.Of(design.Settings.Mix, services.Kit, out problem);
			if (kits == null)
			{
				return null;
			}
			try
			{
				return new DungeonPreview(plan, kits)
				{
					Living = DungeonSizes.Biggest(services.Living(design)),
					Boss = services.Boss(design),
					// Standing it up would make a kit that is missing, which takes too long for a look.
					Entrance = services.Tools.Missing == null || services.Tools.Missing().Count == 0 ? services.Tools.StandEntrance?.Invoke(design) : null,
				};
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				problem = "It could not be put together: " + e.Message;
				return null;
			}
		}

		private void ShowInScene()
		{
			DungeonPreview preview = Preview(out string problem);
			if (preview == null)
			{
				Say("dungeons-notice--bad", problem, null);
				return;
			}
			preview.ShowInScene();
			Say(null, "It stands in the open scene until you take it away, and is never saved with it.", null, "Take it away", TakeAway);
		}

		/// <summary>Takes the dungeon that stands in the open scene away again.</summary>
		internal void TakeAway()
		{
			DungeonPreview.ClearScene();
			Hide(notice);
		}

		/// <summary>A kit was changed in the gallery: what is shown of it is out of date.</summary>
		internal void KitChanged() => solidStale = true;

		// ── 7 By hand ──

		private void HandControls(VisualElement section)
		{
			Label words = Text(section, string.Empty, "dungeons-small");
			VisualElement row = Box(section, "dungeons-row");
			Button unpack = Press(row, "Unpack", "Stands every piece in the dungeon's scene as a prefab of its own.", () =>
				Hand(services.Tools.Unpack, "Unpacked. Open the scene, move and exchange what you like, then come back and press \"Pack\"."));
			Button pack = Press(row, "Pack", "Reads the pieces back, checks that the dungeon can still be finished, and makes it small again.", () =>
				Hand(services.Tools.Pack, "Packed. Your changes are in the dungeon."));
			Button forget = Press(row, "Forget my changes", "The next build makes the dungeon as the generator lays it.", () =>
			{
				if (services.Ask("Forget what you changed?", "The next build makes this dungeon as the generator lays it, without any piece, door, trap or spawner you changed. What you laid under " +
					$"\"{DungeonLand.YoursName}\" stays.", "Forget it"))
				{
					services.Tools.Forget(design);
					RefreshAll();
					Say("dungeons-notice--good", "Forgotten. Press \"Build again\" to have it as the generator lays it.", null);
				}
			});
			refreshers.Add(() =>
			{
				DungeonBuildState now = DungeonBuildStates.Of(design);
				bool byHand = design != null && services.Tools.IsByHand != null && services.Tools.IsByHand(design);
				forget.SetEnabled(services.Tools.Forget != null && byHand);
				bool scene = now == DungeonBuildState.Built || now == DungeonBuildState.Changed, there = services.Tools.Unpack != null && services.Tools.Pack != null, open = Unpacked;
				unpack.SetEnabled(there && scene && !open);
				pack.SetEnabled(there && scene && open);
				words.text = !there ? "Editing the pieces by hand is not part of this project yet."
					: !scene ? "Build its scene first. Then you can take it apart into its prefabs, change them by hand and put it together again."
					: open ? "It stands in its scene as separate prefabs. Move, exchange or remove them there, then press Pack."
					: byHand ? $"You changed it by hand{(design.Hand.Words != null ? $": {design.Hand.Words}" : string.Empty)}. Building it again keeps that."
					: "Take it apart into its prefabs to change single pieces by hand. Doors, traps, creatures and other things can be changed in the scene at any time. Building it again keeps what you changed.";
			});
		}

		private bool Unpacked => design != null && services.Tools.IsUnpacked != null && services.Tools.IsUnpacked(design);

		private void Hand(Func<DungeonDesign, List<string>, string> tool, string done)
		{
			Save();
			var notes = new List<string>();
			string problem;
			try
			{
				EditorUtility.DisplayProgressBar("Dungeons", "Working on the pieces…", 0.5f);
				problem = tool(design, notes);
			}
			catch (Exception e)
			{
				Debug.LogException(e);
				problem = e.Message;
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}
			RefreshAll();
			Say(problem == null ? "dungeons-notice--good" : "dungeons-notice--bad", problem ?? done, DungeonKitBook.Plain(notes));
		}
	}
}
#endif
