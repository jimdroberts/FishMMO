#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static FishMMO.Shared.Dungeons.DungeonUi;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The land a dungeon belongs to with its entrance, for whom it is made, and which races live there.</summary>
	public sealed partial class DungeonsPage
	{
		/// <summary>What belongs behind the design's entrance, or null.</summary>
		private DungeonLandChoice belongs;
		private DungeonPace pace;

		// ── The land at its entrance ──

		private void LandControls(VisualElement section)
		{
			Label words = Text(section, string.Empty, "dungeons-small");
			VisualElement landRow = Box(section, "dungeons-row");
			Button take = Press(landRow, string.Empty, "Builds it from the land's kits, in the shape of the dungeon that belongs to this entrance.", TakeBelonging);
			VisualElement faceRow = Box(section, "dungeons-row");
			Label face = Text(faceRow, string.Empty, "dungeons-small");
			face.AddToClassList("dungeons-grow");
			Press(faceRow, "Another entrance", "Another kind of entrance to the same dungeon. The dungeon stays as it is.", AnotherEntrance);
			refreshers.Add(() =>
			{
				string biome = belongs?.Biome, other = biome != null ? DungeonLands.Other(design.Settings, biome) : null;
				bool kits = design.Settings.Mix != null && design.Settings.Mix.Any, open = belongs?.Preset != null && (other != null || !kits);
				words.text = other ?? (kits ? belongs?.Why : null) ?? string.Empty;
				words.EnableInClassList("dungeons-small--warn", other != null);
				Show(words, words.text.Length > 0);
				Show(landRow, open);
				take.text = open ? $"Take \"{belongs.Preset.Name}\"" : string.Empty;
				IReadOnlyList<(string type, string name)> faces = Faces();
				Show(faceRow, faces.Count > 0);
				if (faces.Count > 0)
				{
					face.text = "Entrance: " + FaceName(faces);
				}
			});
		}

		private void TakeBelonging()
		{
			var notes = new List<string>();
			SuitePreset preset = belongs.Preset;
			bool settle = !DungeonWho.AnyChosen(design);
			Change("Take " + preset.Name, d =>
			{
				DungeonDesignLibrary.Take(d, preset, true);
				d.Seed = belongs.Seed != 0 ? (long)belongs.Seed : d.Seed;
				if (settle)
				{
					services.Settle(d, preset, notes);
				}
			}, true);
			if (notes.Count > 0)
			{
				Say(null, $"It is \"{preset.Name}\" now.", DungeonKitBook.Plain(notes));
			}
		}

		/// <summary>The kit the dungeon starts in, or null.</summary>
		private string StartKit()
		{
			List<string> names = plan?.Settings?.Mix?.Names();
			int kit = names != null && plan.StartSpace >= 0 ? plan.Spaces[plan.StartSpace].Kit : -1;
			return kit >= 0 && kit < names.Count ? names[kit] : null;
		}

		/// <summary>The kinds of entrance that suit the kit the dungeon starts in; none without a kit.</summary>
		private IReadOnlyList<(string type, string name)> Faces()
		{
			string kit = StartKit();
			return kit == null || services.Tools.Faces == null ? Array.Empty<(string, string)>() : services.Tools.Faces(kit);
		}

		private int FaceAt(IReadOnlyList<(string type, string name)> faces)
		{
			string now = design.EntranceFace;
			if (string.IsNullOrEmpty(now))
			{
				ulong seed = design.EntranceSeed != 0 ? design.EntranceSeed : belongs?.Seed ?? 0;
				now = seed != 0 ? services.Tools.Face?.Invoke(StartKit(), seed) : null;
			}
			for (int i = 0; i < faces.Count; i++)
			{
				if (faces[i].type == now)
				{
					return i;
				}
			}
			return -1;
		}

		private string FaceName(IReadOnlyList<(string type, string name)> faces)
		{
			int at = FaceAt(faces);
			return at >= 0 ? faces[at].name : "picked with its place";
		}

		/// <summary>The next kind of entrance that suits; the dungeon behind it is not touched.</summary>
		private void AnotherEntrance()
		{
			IReadOnlyList<(string type, string name)> faces = Faces();
			if (faces.Count == 0)
			{
				return;
			}
			string next = faces[(FaceAt(faces) + 1) % faces.Count].type;
			Change("Another entrance", d =>
			{
				d.EntranceFace = next;
				d.EntranceSeed = (ulong)DungeonDesignLibrary.RandomSeed((long)d.EntranceSeed);
			});
			SolidChanged();
		}

		// ── 4 Made for ──

		private void SizeControls(VisualElement section)
		{
			Text(section, "Who has to be able to walk everywhere", "dungeons-section__sub");
			Button who = Press(section, string.Empty, "Pick a race: the whole dungeon is built large enough for it.", null);
			who.AddToClassList("dungeons-pick");
			who.clicked += () => PickRace(who.worldBound, "Made for", "Everybody of the usual size", race => Change("Made for " + Name(race), d => DungeonSizes.Fit(d.Settings, DungeonWho.Of(race)), true));
			SliderOf(section, "Height", "Metres. Drag it if you know the size.", DungeonScale.TallestFit, s => s.Fits, (s, v) =>
			{
				s.Fits = v;
				s.FitsWide = 0f;
			});
			Text(section, "The boss", "dungeons-section__sub");
			Button boss = Press(section, string.Empty, "A boss may be larger than the doors: then only its own room is made large enough, and it stays there.", null);
			boss.AddToClassList("dungeons-pick");
			boss.clicked += () => PickRace(boss.worldBound, "The boss", "The same as the others", race => Change("Room for " + Name(race), d => DungeonSizes.FitBoss(d.Settings, DungeonWho.Of(race)), true));
			SliderOf(section, "Height", "Metres. As low as it goes: the same as the others.", DungeonScale.TallestBoss, s => s.BossFits, (s, v) => s.BossFits = v);

			VisualElement row = Box(section, "dungeons-row");
			Button lives = Press(row, "From who lives here", "Takes the biggest of those chosen under \"6 Who is inside\", and the boss.", FromWhoLives);
			Button shorten = Press(row, "Shorten the walk", "Shorter corridors first, then fewer rooms, then fewer floors.", ShortenWalk);
			Label words = Text(section, string.Empty, "dungeons-small");
			VisualElement problems = Box(section, null);

			refreshers.Add(() =>
			{
				DungeonSettings s = design.Settings;
				List<DungeonGuest> living = services.Living(design);
				DungeonGuest leader = services.Boss(design);
				who.text = s.Fits <= 0f ? $"Everybody up to {DungeonSizes.Metres(DungeonSizes.Usual)} m (the usual size)" : SizeWords(s.Fits, s.FitsWide, living);
				boss.text = s.BossFits <= 0f ? "The same as the others" : SizeWords(s.BossFits, 0f, new List<DungeonGuest> { leader });
				lives.SetEnabled(living.Count > 0 || leader.Known);
				bool isLong = DungeonSizes.IsLong(pace);
				Show(shorten, isLong);
				words.text = DungeonSizes.Words(s, pace) + (isLong ? " That is a long way." : string.Empty);
				problems.Clear();
				if (plan != null)
				{
					foreach ((string line, bool wrong) in DungeonSizes.Problems(plan, living, leader))
					{
						Text(problems, line, "dungeons-small").EnableInClassList("dungeons-small--warn", wrong);
					}
				}
			});
		}

		private static string Name(RaceTemplate race) => race != null ? race.name : "the usual size";

		private static string SizeWords(float height, float wide, List<DungeonGuest> living)
		{
			DungeonGuest guest = living.Find(one => one.Known && Mathf.Abs(one.Height - height) < 0.11f);
			// Its own height, not the size it was rounded up to: that is what stands beside its name everywhere else.
			return guest.Known ? guest.Words : "Up to " + DungeonSizes.Metres(height) + " m" + (wide > 0f ? $" and {DungeonSizes.Metres(wide)} m wide" : string.Empty);
		}

		/// <summary>A size in metres; at its lowest it is the usual one, which the settings keep as 0.</summary>
		private void SliderOf(VisualElement parent, string label, string tip, float most, Func<DungeonSettings, float> read, Action<DungeonSettings, float> write)
		{
			float usual = DungeonSizes.Usual;
			float Shown() => Mathf.Max(usual, read(design.Settings));
			var slider = new Slider(label, usual, most) { showInputField = true, tooltip = tip };
			slider.RegisterValueChangedCallback(evt =>
			{
				float value = Mathf.Clamp(Mathf.Round(evt.newValue * 10f) / 10f, usual, most);
				if (!Mathf.Approximately(value, Shown()))
				{
					Change("Size", d => write(d.Settings, value <= usual ? 0f : value), true);
				}
				slider.SetValueWithoutNotify(value);
			});
			parent.Add(slider);
			refreshers.Add(() => slider.SetValueWithoutNotify(Shown()));
		}

		/// <summary>Every race with its height, the tallest first; null for the first entry.</summary>
		private void PickRace(Rect under, string title, string none, Action<RaceTemplate> take)
			=> DungeonPicker.Show(under, title, RaceEntries(services.Races(), none, take));

		public static List<DungeonPicker.Entry> RaceEntries(List<RaceTemplate> races, string none, Action<RaceTemplate> take)
		{
			var entries = new List<DungeonPicker.Entry>();
			if (none != null)
			{
				entries.Add(new DungeonPicker.Entry(null, none, () => take(null)));
			}
			if (races.Count == 0)
			{
				entries.Add(new DungeonPicker.Entry(null, "No races could be read from the project", null));
			}
			foreach (RaceTemplate each in races)
			{
				RaceTemplate race = each;
				entries.Add(new DungeonPicker.Entry(null, DungeonWho.Of(race).Words, () => take(race)));
			}
			return entries;
		}

		/// <summary>Makes the dungeon for those who were chosen to live in it.</summary>
		public void FromWhoLives()
			=> Change("Made for who lives here", d => DungeonSizes.FitAll(d.Settings, services.Living(d), services.Boss(d)), true);

		private void ShortenWalk()
		{
			DungeonPace now = pace, then = default;
			try
			{
				Change("Shorten the walk", d => d.Settings = DungeonPace.Adjust(d.Settings, DungeonSizes.GoodWalk, unchecked((ulong)d.Seed), out then), true);
			}
			catch (InvalidOperationException)
			{
				Say("dungeons-notice--bad", "No shorter dungeon was found. Ask for fewer rooms under \"2 Shape\".", null);
				return;
			}
			Refresh();
			Say(null, $"The way to the boss was {DungeonFacts.MinutesWords(now.Minutes)} of running and is {DungeonFacts.MinutesWords(pace.Minutes)} now."
				+ (then.Minutes > DungeonSizes.LongWalk ? " It cannot get much shorter at this size." : string.Empty), null);
		}

		// ── 6 Who is inside: races ──

		private void RaceControls(VisualElement section)
		{
			VisualElement head = Box(section, "dungeons-row");
			Text(head, "Who lives here", "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button add = Press(head, "Add a race", null, null);
			add.clicked += () => PickRace(add.worldBound, "Who lives here", null, race => Change("Add " + race.name, d =>
			{
				if (!d.Races.Contains(race))
				{
					d.Races.Add(race);
				}
			}));
			VisualElement rows = Box(section, null);
			VisualElement bossHead = Box(section, "dungeons-row");
			Text(bossHead, "The boss is one of", "dungeons-section__sub").AddToClassList("dungeons-grow");
			Button boss = Press(bossHead, "Choose", null, null);
			boss.clicked += () => PickRace(boss.worldBound, "The boss", "The same as the others", race => Change("The boss's race", d => d.BossRace = race));
			Label bossWords = Text(section, string.Empty, "dungeons-small");
			Label none = Text(section, DungeonWho.NoRaces, "dungeons-small");
			none.AddToClassList("dungeons-small--warn");
			refreshers.Add(() =>
			{
				Show(none, services.Races().Count == 0);
				rows.Clear();
				for (int i = 0; i < design.Races.Count; i++)
				{
					int at = i;
					VisualElement row = Box(rows, "dungeons-who");
					Text(row, design.Races[i] != null ? DungeonWho.Of(design.Races[i]).Words : "Missing", null);
					Press(row, "Remove", null, () => Change("Remove a race", d => d.Races.RemoveAt(at)));
				}
				if (design.Races.Count == 0)
				{
					List<RaceTemplate> suiting = DungeonWho.Suiting(design.Settings);
					Text(rows, suiting.Count == 0 ? "No one chosen: whoever suits the look."
						: "No one chosen, so whoever its kits are the home of: " + string.Join(", ", suiting.ConvertAll(race => race.name)) + ".", "dungeons-small");
				}
				bossWords.text = design.BossRace != null ? DungeonWho.Of(design.BossRace).Words : "The same as the others.";
			});
		}
	}
}
#endif
