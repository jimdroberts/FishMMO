using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The reputation window, mounted on a real <see cref="UIDocument"/>: the ledger's tabs, sort, search and counts, the
	/// details card, the affinity cloud's turn toward the focus, and the window's lifecycle.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The window is driven through its character-free seams (<c>Bind</c> with a stand-in for the standings, then
	/// <c>ApplyFaction</c> for a live change), so no networked <c>IPlayerCharacter</c> is needed. The ledger is asserted on
	/// its model (the filtered list the ListView shows) rather than on rows: a ListView binds rows only once laid out, which
	/// an edit-mode test does not get. A row's own content is asserted by building and binding one directly.
	/// </para>
	/// <para>
	/// Every faction made here carries the <see cref="Prefix"/>, and searches for it isolate the test's factions from
	/// whatever else the template cache holds.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class FactionPanelTests
	{
		private const string PanelSettingsPath = "Assets/UI Toolkit/PanelSettings.asset";
		private const string UxmlPath = "Assets/FishMMO/Modules/Factions/Client/UIFactions.uxml";
		private const string UssPath = "Assets/FishMMO/Modules/Factions/Client/UIFactions.uss";
		private const string Prefix = "FactionPanel_";

		private readonly List<Object> temporaries = new List<Object>();

		private GameObject host;
		private UITKFactions panel;
		private UIDocument document;
		private PanelSettings sharedSettings;
		private FakeStandings standings;

		[SetUp]
		public void SetUp()
		{
			PanelSettings settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(ProjectFiles.Path(PanelSettingsPath));
			VisualTreeAsset uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ProjectFiles.Path(UxmlPath));
			LogAssert.IsNotNull(settings, $"panel settings must exist at {PanelSettingsPath}");
			LogAssert.IsNotNull(uxml, $"the faction UXML must exist at {UxmlPath}");

			sharedSettings = Object.Instantiate(settings);

			host = new GameObject("UIFactions");
			document = host.AddComponent<UIDocument>();
			document.panelSettings = sharedSettings;
			document.visualTreeAsset = uxml;

			// A start-hidden panel: the document is off until something shows it.
			document.enabled = false;

			panel = host.AddComponent<UITKFactions>();
			panel.Document = document;
			panel.StartOpen = false;
			panel.IsAlwaysOpen = false;
			panel.CloseOnQuitToMenu = true;
			panel.ReleasesCursor = false;
			panel.CloseOnEscape = true;

			MethodInfo awake = typeof(UITKControl).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(awake, "UITKControl must still declare Awake");
			awake.Invoke(panel, null);

			panel.Show();
			LogAssert.IsTrue(panel.Visible, "the panel must be up before anything is asserted about its tree");

			standings = new FakeStandings();
		}

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}

			for (int i = 0; i < temporaries.Count; ++i)
			{
				if (temporaries[i] is ScriptableObject so && so is ICachedObject cached)
				{
					cached.RemoveFromCache();
				}
				if (temporaries[i] != null)
				{
					Object.DestroyImmediate(temporaries[i]);
				}
			}
			temporaries.Clear();

			if (sharedSettings != null)
			{
				Object.DestroyImmediate(sharedSettings);
			}
		}

		// ── Fixtures ─────────────────────────────────────────────────────────────

		private VisualElement Live => document.rootVisualElement;

		private static object Invoke(object target, string method, params object[] args)
		{
			MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(info, $"{target.GetType().Name} must still declare {method}");
			return info.Invoke(target, args);
		}

		private T Field<T>(string name) where T : class
		{
			FieldInfo info = typeof(UITKFactions).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(info, $"UITKFactions must still declare {name}");
			return info.GetValue(panel) as T;
		}

		private FactionTemplate NewFaction(string name, FactionKind kind = FactionKind.Race, Vector3Int affinity = default,
			FactionKinTemplate kin = null)
		{
			FactionTemplate template = ScriptableObject.CreateInstance<FactionTemplate>();
			template.name = Prefix + name;
			template.Description = $"What {name} is.";
			template.Kind = kind;
			template.Affinity = affinity;
			template.Kin = kin;
			template.AddToCache(template.name);
			temporaries.Add(template);
			return template;
		}

		private FactionKinTemplate NewKin(string name)
		{
			FactionKinTemplate kin = ScriptableObject.CreateInstance<FactionKinTemplate>();
			kin.name = Prefix + name;
			temporaries.Add(kin);
			return kin;
		}

		/// <summary>Shows the stand-in's standings, as setting a character does.</summary>
		private void Bind()
		{
			Invoke(panel, "Bind", standings);
		}

		/// <summary>An earned standing changes, and the window hears about it as the live event would tell it.</summary>
		private void Change(FactionTemplate faction, int value)
		{
			standings.SetFaction(faction.ID, value);
			Invoke(panel, "ApplyFaction", standings.Earned[faction.ID]);
		}

		private void Search(string text)
		{
			Invoke(panel, "SetSearch", text);
		}

		private void Tab(int tab)
		{
			Invoke(panel, "SelectTab", tab);
		}

		/// <summary>The names the ledger lists on a tab (searching for the test prefix), in order.</summary>
		private List<string> Listed(int tab)
		{
			Search(Prefix);
			Tab(tab);
			List<string> names = new List<string>();
			List<FactionTemplate> filtered = Field<List<FactionTemplate>>("filtered");
			LogAssert.IsNotNull(filtered, "the ledger's rows must still be a list of factions");
			foreach (FactionTemplate faction in filtered)
			{
				names.Add(faction.name.Substring(Prefix.Length));
			}
			return names;
		}

		private Button TabButton(string suffix)
		{
			Button button = Live.Q<Button>($"faction-tab-{suffix}");
			LogAssert.IsNotNull(button, $"the {suffix} tab must exist");
			return button;
		}

		private FactionCloudView Cloud => Live.Q<FactionCloudView>();

		// ── The tree ─────────────────────────────────────────────────────────────

		[Test]
		public void TheWindowDeclaresItsLedgerSearchCloudAndCard()
		{
			LogAssert.IsNotNull(Live.Q<ListView>("faction-ledger"), "the ledger is a ListView: several hundred factions are virtualized");
			LogAssert.IsNotNull(Live.Q<TextField>("faction-search"), "the search field must exist");
			foreach (string suffix in new[] { "ally", "neutral", "enemy", "nonrace" })
			{
				TabButton(suffix);
			}
			LogAssert.IsNotNull(Cloud, "the cloud must have been added to its frame");
			LogAssert.AreSame(Live.Q("faction-cloud-frame"), Cloud.parent, "inside the frame the UXML declares for it");
			foreach (string part in new[] { "name", "kin", "standing", "basis", "desc" })
			{
				LogAssert.IsNotNull(Live.Q<Label>($"faction-details-{part}"), $"the card's {part} line must exist");
			}
			LogAssert.IsNotNull(Live.Q<Toggle>("faction-aggression"), "the aggression toggle stays");

			ListView ledger = Live.Q<ListView>("faction-ledger");
			LogAssert.AreEqual(UITKFactions.RowHeight, ledger.fixedItemHeight, "rows have the fixed height the list virtualizes on");
			LogAssert.AreEqual(CollectionVirtualizationMethod.FixedHeight, ledger.virtualizationMethod, "at a fixed height");
		}

		[Test]
		public void ReopeningKeepsTheSameCloudAndDoesNotStackASecond()
		{
			FactionCloudView cloud = Cloud;
			panel.Hide();
			panel.Show();
			LogAssert.AreSame(cloud, Cloud, "reopening keeps the cloud");
			LogAssert.AreEqual(1, Live.Query<FactionCloudView>().ToList().Count, "and never adds a second");

			// OnStarting run again on the same tree (the render probes do) must not add one either.
			panel.OnStarting();
			LogAssert.AreEqual(1, Live.Query<FactionCloudView>().ToList().Count, "a re-run of OnStarting reuses the cloud");
		}

		// ── The tabs ─────────────────────────────────────────────────────────────

		[Test]
		public void RaceFactionsAreListedUnderTheTabForTheirStanding()
		{
			FactionTemplate own = NewFaction("Own");
			standings.Own = own;
			FactionTemplate ally = NewFaction("Ally");
			FactionTemplate neutral = NewFaction("Neutral");
			FactionTemplate enemy = NewFaction("Enemy");
			standings.SetFaction(ally.ID, 5000);
			standings.SetFaction(neutral.ID, 0);
			standings.SetFaction(enemy.ID, -5000);
			Bind();

			CollectionAssert.AreEqual(new[] { "Ally" }, Listed(UITKFactions.TabAllied), "above the neutral band is allied");
			CollectionAssert.AreEqual(new[] { "Neutral" }, Listed(UITKFactions.TabNeutral), "inside it neutral");
			CollectionAssert.AreEqual(new[] { "Enemy" }, Listed(UITKFactions.TabHostile), "below it hostile");
			CollectionAssert.IsEmpty(Listed(UITKFactions.TabNonRace), "and no race faction is listed as non-race");
		}

		[Test]
		public void TheBandEdgesAreNeutral()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate top = NewFaction("Top");
			FactionTemplate bottom = NewFaction("Bottom");
			standings.SetFaction(top.ID, FactionTemplate.NeutralBand);
			standings.SetFaction(bottom.ID, -FactionTemplate.NeutralBand);
			Bind();

			CollectionAssert.AreEquivalent(new[] { "Top", "Bottom" }, Listed(UITKFactions.TabNeutral),
				"the neutral band is inclusive at both ends, as the controller's own rule");
		}

		[Test]
		public void TheCharactersOwnFactionIsOnNoTab()
		{
			FactionTemplate own = NewFaction("Own");
			standings.Own = own;
			Bind();

			for (int tab = 0; tab < UITKFactions.TabCount; ++tab)
			{
				CollectionAssert.DoesNotContain(Listed(tab), "Own", $"tab {tab} must not list the character's own faction");
			}
		}

		[Test]
		public void NonRaceFactionsAreListedTogetherWhateverTheirStanding()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate liked = NewFaction("Liked", FactionKind.NonRace);
			FactionTemplate hated = NewFaction("Hated", FactionKind.NonRace);
			standings.SetFaction(liked.ID, 6000);
			standings.SetFaction(hated.ID, -6000);
			Bind();

			CollectionAssert.AreEqual(new[] { "Hated", "Liked" }, Listed(UITKFactions.TabNonRace),
				"both on the non-race tab, worst first");
			CollectionAssert.IsEmpty(Listed(UITKFactions.TabAllied), "and neither among the race factions");
			CollectionAssert.IsEmpty(Listed(UITKFactions.TabHostile), "on either side");
		}

		[Test]
		public void AlliedAndNeutralListTheBestFirstHostileTheWorstFirst()
		{
			standings.Own = NewFaction("Own");
			int[] allied = { 3000, 9000, 6000 };
			int[] hostile = { -3000, -9000, -6000 };
			for (int i = 0; i < 3; ++i)
			{
				standings.SetFaction(NewFaction($"A{allied[i]}").ID, allied[i]);
				standings.SetFaction(NewFaction($"H{-hostile[i]}").ID, hostile[i]);
			}
			standings.SetFaction(NewFaction("N100").ID, 100);
			standings.SetFaction(NewFaction("N2000").ID, 2000);
			Bind();

			CollectionAssert.AreEqual(new[] { "A9000", "A6000", "A3000" }, Listed(UITKFactions.TabAllied), "allies best first");
			CollectionAssert.AreEqual(new[] { "N2000", "N100" }, Listed(UITKFactions.TabNeutral), "neutrals best first");
			CollectionAssert.AreEqual(new[] { "H9000", "H6000", "H3000" }, Listed(UITKFactions.TabHostile), "enemies worst first");
		}

		[Test]
		public void TheTabCaptionsCountWhatTheSearchLeaves()
		{
			standings.Own = NewFaction("Own");
			standings.SetFaction(NewFaction("Ally1").ID, 5000);
			standings.SetFaction(NewFaction("Ally2").ID, 5000);
			standings.SetFaction(NewFaction("Foe").ID, -5000);
			standings.SetFaction(NewFaction("Banner", FactionKind.NonRace).ID, 0);
			Bind();
			Search(Prefix);

			StringAssert.EndsWith("· 2", TabButton("ally").text, "two allies");
			StringAssert.EndsWith("· 0", TabButton("neutral").text, "no neutral");
			StringAssert.EndsWith("· 1", TabButton("enemy").text, "one enemy");
			StringAssert.EndsWith("· 1", TabButton("nonrace").text, "one banner");

			Search(Prefix + "Ally1");
			StringAssert.EndsWith("· 1", TabButton("ally").text, "a narrower search, a smaller count");
			StringAssert.EndsWith("· 0", TabButton("enemy").text, "on every tab");
		}

		[Test]
		public void TheActiveTabIsMarked()
		{
			Bind();
			Tab(UITKFactions.TabHostile);
			LogAssert.IsTrue(TabButton("enemy").ClassListContains("fish-tab--active"), "the hostile tab is on show");
			LogAssert.IsFalse(TabButton("ally").ClassListContains("fish-tab--active"), "and only that one");
		}

		// ── The search ───────────────────────────────────────────────────────────

		[Test]
		public void SearchMatchesFactionOrKinNamesIgnoringCase()
		{
			standings.Own = NewFaction("Own");
			FactionKinTemplate marsh = NewKin("MarshFolk");
			FactionTemplate bog = NewFaction("Bog", kin: marsh);
			FactionTemplate hill = NewFaction("Hill");
			standings.SetFaction(bog.ID, 5000);
			standings.SetFaction(hill.ID, 5000);
			Bind();
			Tab(UITKFactions.TabAllied);

			Search("marshfolk");
			List<FactionTemplate> filtered = Field<List<FactionTemplate>>("filtered");
			CollectionAssert.AreEqual(new[] { bog }, filtered, "a kin's name finds its factions, case ignored");

			Search(Prefix.ToUpperInvariant() + "HILL");
			CollectionAssert.AreEqual(new[] { hill }, filtered, "and a faction's own name finds it");

			Search("  " + Prefix + "hill  ");
			CollectionAssert.AreEqual(new[] { hill }, filtered, "the search is trimmed");
		}

		[Test]
		public void TheSearchDimsTheCloudPointsItLeavesOut()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate kept = NewFaction("Kept");
			FactionTemplate dropped = NewFaction("Dropped");
			Bind();
			Search(Prefix + "Kept");

			FactionCloudView cloud = Cloud;
			for (int i = 0; i < cloud.Count; ++i)
			{
				if (ReferenceEquals(cloud.FactionAt(i), kept))
				{
					LogAssert.IsFalse(cloud.IsDimmedAt(i), "a match is drawn in full");
				}
				else if (ReferenceEquals(cloud.FactionAt(i), dropped))
				{
					LogAssert.IsTrue(cloud.IsDimmedAt(i), "the rest are dimmed");
				}
			}
		}

		// ── Live changes ─────────────────────────────────────────────────────────

		[Test]
		public void AChangeInsideItsTabKeepsTheOrderTheMoveAcrossATabRebuilds()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate first = NewFaction("First");
			FactionTemplate second = NewFaction("Second");
			standings.SetFaction(first.ID, 9000);
			standings.SetFaction(second.ID, 5000);
			Bind();
			CollectionAssert.AreEqual(new[] { "First", "Second" }, Listed(UITKFactions.TabAllied), "best first");

			// A reputation tick inside the band: the row is rebound, not re-sorted under the reader.
			Change(first, 3000);
			List<FactionTemplate> filtered = Field<List<FactionTemplate>>("filtered");
			CollectionAssert.AreEqual(new[] { first, second }, filtered, "an in-tab change does not reorder the ledger");
			LogAssert.AreEqual(3000, (int)Invoke(panel, "StandingOf", first), "but the window holds the new standing");

			// Across the band: the faction moves tab.
			Change(first, -3000);
			CollectionAssert.AreEqual(new[] { second }, filtered, "it leaves the allied tab");
			CollectionAssert.AreEqual(new[] { "First" }, Listed(UITKFactions.TabHostile), "for the hostile one");
		}

		[Test]
		public void AChangeRecoloursTheFactionsCloudPoint()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate faction = NewFaction("Turncoat");
			standings.SetFaction(faction.ID, 5000);
			Bind();

			FactionCloudView cloud = Cloud;
			int index = -1;
			for (int i = 0; i < cloud.Count; ++i)
			{
				if (ReferenceEquals(cloud.FactionAt(i), faction))
				{
					index = i;
				}
			}
			Assert.GreaterOrEqual(index, 0, "every faction is a point in the cloud");
			LogAssert.AreEqual(ColorVision.Friendly, cloud.ColorAt(index), "an ally in the friendly colour");

			Change(faction, -5000);
			LogAssert.AreEqual(ColorVision.Hostile, cloud.ColorAt(index), "an enemy in the hostile one");
		}

		[Test]
		public void TheHandlerIgnoresStandingsThatAreNotTheShownCharacters()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate faction = NewFaction("Watched");
			standings.SetFaction(faction.ID, 5000);
			Bind();

			// No character is set on the panel, so no character's update is its own: nothing may change.
			panel.FactionController_OnUpdateFaction(null, new Faction(faction.ID, -9000));
			LogAssert.AreEqual(5000, (int)Invoke(panel, "StandingOf", faction),
				"a stranger's standing must never be written into this window");
		}

		// ── Rows ─────────────────────────────────────────────────────────────────

		[Test]
		public void ARowShowsNameKinBarAndStandingInTheStandingColour()
		{
			standings.Own = NewFaction("Own");
			FactionKinTemplate kin = NewKin("Kinfolk");
			FactionTemplate faction = NewFaction("Rowed", kin: kin);
			standings.SetFaction(faction.ID, 6850);
			Bind();
			Search(Prefix + "Rowed");
			Tab(UITKFactions.TabAllied);

			VisualElement row = (VisualElement)Invoke(panel, "MakeRow");
			Invoke(panel, "BindRow", row, 0);

			LogAssert.AreEqual(Prefix + "Rowed", row.Q<Label>(className: "faction-row__name").text, "the name");
			LogAssert.AreEqual(Prefix + "Kinfolk", row.Q<Label>(className: "faction-row__kin").text, "the kin under it");
			Label value = row.Q<Label>(className: "faction-row__value");
			LogAssert.AreEqual("+6,850", value.text, "the standing itself, signed");
			LogAssert.AreEqual(ColorVision.Friendly, value.style.color.value, "in the ally colour");

			VisualElement fill = row.Q(className: "faction-row__fill");
			Length width = fill.style.width.value;
			LogAssert.AreEqual(LengthUnit.Percent, width.unit, "the bar is sized as a share of its track");
			Assert.AreEqual(68.5f, width.value, 0.01f, "filled to the standing's share of the scale");
			LogAssert.AreEqual(ColorVision.Friendly, fill.style.backgroundColor.value, "in the same colour");
		}

		[Test]
		public void ANegativeStandingFillsTheBarByItsSize()
		{
			Assert.AreEqual(92f, UITKFactions.BarPercent(-9200), 0.01f, "a bar shows how far from neutral, either way");
			LogAssert.AreEqual(100f, UITKFactions.BarPercent(-20000), "clamped to the scale");
			LogAssert.AreEqual(0f, UITKFactions.BarPercent(0), "and empty at zero");
		}

		[Test]
		public void StandingsPrintAsTheirRealSignedValue()
		{
			LogAssert.AreEqual("+6,850", UITKFactions.SignedStanding(6850), "positive gets a plus");
			LogAssert.AreEqual("-9,200", UITKFactions.SignedStanding(-9200), "negative a minus");
			LogAssert.AreEqual("0", UITKFactions.SignedStanding(0), "nothing has no sign");
			LogAssert.AreEqual("+99", UITKFactions.SignedStanding(99), "a small standing is not rounded away");
			LogAssert.AreEqual("+10,000", UITKFactions.SignedStanding(FactionTemplate.Maximum), "the top of the scale");
			LogAssert.AreEqual("-10,000", UITKFactions.SignedStanding(FactionTemplate.Minimum), "and the bottom");
			LogAssert.AreEqual("+10,000", UITKFactions.SignedStanding(25000), "clamped to it");
		}

		[Test]
		public void StandingWordsFollowTheirThresholds()
		{
			LogAssert.AreEqual("Exalted", UITKFactions.StandingWord(8000), "8000 and up");
			LogAssert.AreEqual("Allied", UITKFactions.StandingWord(7999), "above the band");
			LogAssert.AreEqual("Allied", UITKFactions.StandingWord(2501), "just above it");
			LogAssert.AreEqual("Friendly", UITKFactions.StandingWord(2500), "the band's top edge is friendly, not allied");
			LogAssert.AreEqual("Friendly", UITKFactions.StandingWord(1200), "from 1200");
			LogAssert.AreEqual("Neutral", UITKFactions.StandingWord(1199), "below that neutral");
			LogAssert.AreEqual("Neutral", UITKFactions.StandingWord(-1199), "either way");
			LogAssert.AreEqual("Unfriendly", UITKFactions.StandingWord(-1200), "down to -1200");
			LogAssert.AreEqual("Unfriendly", UITKFactions.StandingWord(-2500), "the band's bottom edge");
			LogAssert.AreEqual("Hostile", UITKFactions.StandingWord(-2501), "below the band");
			LogAssert.AreEqual("Hated", UITKFactions.StandingWord(-8000), "-8000 and down");
		}

		// ── The card ─────────────────────────────────────────────────────────────

		[Test]
		public void TheCardExplainsAnEarnedADerivedAndANonRaceStanding()
		{
			FactionTemplate own = NewFaction("Own", affinity: new Vector3Int(0, 0, 0));
			standings.Own = own;
			FactionTemplate derived = NewFaction("Derived", affinity: new Vector3Int(30, 20, 28));
			FactionTemplate earned = NewFaction("Earned", affinity: new Vector3Int(10, 0, 0));
			FactionTemplate banner = NewFaction("Banner", FactionKind.NonRace);
			standings.SetFaction(earned.ID, 4000);
			Bind();

			string derivedText = (string)Invoke(panel, "Basis", derived);
			int affinity = UITKFactions.AffinityPoints(own, derived);
			Assert.Less(affinity, FactionTemplate.Maximum, "factions apart in affinity lose points for the distance");
			StringAssert.StartsWith($"From your race: affinity {UITKFactions.SignedStanding(affinity)}", derivedText,
				"a derived standing names what affinity gives it, in standing points");
			StringAssert.DoesNotContain("lore", derivedText, "a part that gives nothing is left out");

			int baseline = FactionRelations.BaselineStanding(own, earned);
			LogAssert.AreEqual($"Earned: your deeds moved this from {UITKFactions.SignedStanding(baseline)}.",
				(string)Invoke(panel, "Basis", earned), "an earned standing says where it started");

			StringAssert.StartsWith(UITKFactions.NonRaceBasis, (string)Invoke(panel, "Basis", banner),
				"a non-race faction says what fighting for it means");
		}

		/// <summary>Over the real roster: the parts the card names add up to the standing, or it says why they do not.</summary>
		[Test]
		public void TheCardsPartsAddUpToTheStandingForEveryRealPair()
		{
			List<FactionTemplate> real = new List<FactionTemplate>();
			foreach (string guid in AssetDatabase.FindAssets("t:FactionTemplate"))
			{
				FactionTemplate faction = AssetDatabase.LoadAssetAtPath<FactionTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (faction != null && faction.Kind == FactionKind.Race)
				{
					real.Add(faction);
				}
			}
			Assert.Greater(real.Count, 10, "the roster must be there to check");

			// One faction against all the others is every rule; a few of them is every kin worth checking.
			for (int a = 0; a < real.Count; a += 20)
			{
				for (int b = 0; b < real.Count; ++b)
				{
					if (a == b)
					{
						continue;
					}
					int sum = UITKFactions.AffinityPoints(real[a], real[b]) + UITKFactions.LoreBond(real[a], real[b]) +
						UITKFactions.Temperament(real[a], real[b]);
					int standing = FactionRelations.BaselineStanding(real[a], real[b]);
					string text = UITKFactions.DerivedBasis(real[a], real[b]);
					string pair = $"{real[a].name} and {real[b].name}: sum {sum}, standing {standing}, \"{text}\"";
					if (sum == standing)
					{
						Assert.IsFalse(text.Contains("counts for less") || text.Contains("stays neutral"), pair);
						continue;
					}
					StringAssert.Contains(UITKFactions.SignedStanding(standing), text, pair);
					if (text.Contains("stays neutral"))
					{
						Assert.LessOrEqual(Mathf.Abs(standing), FactionTemplate.NeutralBand, pair);
					}
					else
					{
						StringAssert.Contains("counts for less", text, pair);
						Assert.Greater(Mathf.Abs(sum), FactionRelations.Knee, pair);
					}
				}
			}
		}

		[Test]
		public void TheCardFollowsTheHoverOverTheSelection()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate chosen = NewFaction("Chosen");
			FactionTemplate pointed = NewFaction("Pointed");
			standings.SetFaction(chosen.ID, 9000);
			standings.SetFaction(pointed.ID, -9000);
			Bind();

			Label name = Live.Q<Label>("faction-details-name");
			Label standing = Live.Q<Label>("faction-details-standing");

			Invoke(panel, "Select", chosen);
			LogAssert.AreSame(chosen, panel.Selected, "a selection is held");
			LogAssert.AreEqual(Prefix + "Chosen", name.text, "and described");
			LogAssert.AreEqual("Exalted  +9,000", standing.text, "word and number");
			LogAssert.AreSame(chosen, Cloud.FocusedFaction, "and the cloud turns to it");

			Invoke(panel, "Preview", pointed);
			LogAssert.AreSame(pointed, panel.FocusedFaction, "a hover previews over the selection");
			LogAssert.AreEqual(Prefix + "Pointed", name.text, "on the card");
			LogAssert.AreEqual(ColorVision.Hostile, standing.style.color.value, "in its standing's colour");
			LogAssert.AreSame(pointed, Cloud.FocusedFaction, "and in the cloud");

			Invoke(panel, "Preview", new object[] { null });
			LogAssert.AreSame(chosen, panel.FocusedFaction, "leaving the row returns to the selection");
			LogAssert.AreEqual(Prefix + "Chosen", name.text, "card included");
		}

		// ── The cloud ────────────────────────────────────────────────────────────

		[Test]
		public void TheFacingLaysTheLineToTheFocusAcrossTheScreenNearlyAtFullLength()
		{
			float e = FactionCloudView.TowardViewerDegrees * Mathf.Deg2Rad;
			Vector3 wanted = new Vector3(Mathf.Cos(e), 0f, Mathf.Sin(e));
			Vector3[] directions =
			{
				new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 0f), new Vector3(0f, 0f, 1f), new Vector3(0.3f, 0.8f, -0.5f),
				new Vector3(-0.2f, -0.9f, 0.1f), new Vector3(0f, 1f, 0f), new Vector3(0f, -1f, 0f), new Vector3(0.5f, 0.5f, 0.5f),
			};
			Vector3 from = new Vector3(0.2f, -0.1f, 0.4f);
			foreach (Vector3 d in directions)
			{
				LogAssert.IsTrue(FactionCloudView.TryFaceToward(from, from + d, out Quaternion facing), $"{d} has a facing");
				Vector3 seen = facing * d.normalized;
				Assert.Less((seen - wanted).magnitude, 1e-3f, $"{d} must land to the right, tipped toward the viewer: got {seen}");
				// To the right and in the screen plane all but the tip: drawn at nearly its true length.
				Assert.Greater(new Vector2(seen.x, seen.y).magnitude, 0.95f, $"{d} must be drawn at nearly full length");
			}

			// Kept upright where the line allows: affinity "up" stays on the upper side of the screen.
			LogAssert.IsTrue(FactionCloudView.TryFaceToward(Vector3.zero, new Vector3(1f, 0.2f, 0.3f), out Quaternion upright), "a facing");
			Assert.Greater((upright * Vector3.up).y, 0.5f, "Civilised stays toward the top for a mostly level line");

			LogAssert.IsFalse(FactionCloudView.TryFaceToward(from, from, out _), "a faction on top of the star has no line to show");
		}

		[Test]
		public void TheCloudEasesToTheFocusAndADragHoldsItUntilTheFocusChanges()
		{
			FactionCloudView cloud = new FactionCloudView();
			FactionTemplate own = NewFaction("Own", affinity: new Vector3Int(10, 10, 10));
			FactionTemplate far = NewFaction("Far", affinity: new Vector3Int(-60, 40, -20));
			FactionTemplate other = NewFaction("Other", affinity: new Vector3Int(50, -30, 0));
			cloud.SetData(new List<FactionTemplate> { own, far, other }, own);

			cloud.SetFocus(far, true);
			LogAssert.IsTrue(cloud.TryGetTarget(out Quaternion target), "a focus away from the star gives a target");
			for (int i = 0; i < 120; ++i)
			{
				cloud.Step(1f / 60f);
			}
			Assert.Less(Quaternion.Angle(cloud.Rotation, target), 0.5f, "the view eases all the way round to it");

			// A hand on the cloud: the drag's flag drops the easing until the focus changes.
			FieldInfo auto = typeof(FactionCloudView).GetField("autoRotate", BindingFlags.Instance | BindingFlags.NonPublic);
			LogAssert.IsNotNull(auto, "the cloud must still keep its auto-rotation flag");
			auto.SetValue(cloud, false);
			Quaternion held = cloud.Rotation;
			cloud.SetFocus(far, true);
			cloud.Step(1f / 60f);
			LogAssert.AreEqual(held, cloud.Rotation, "re-focusing the same faction does not release a drag's hold");

			cloud.SetFocus(other, true);
			LogAssert.IsTrue(cloud.AutoRotating, "a new focus releases it");
			cloud.Step(1f / 60f);
			LogAssert.AreNotEqual(held, cloud.Rotation, "and the view turns again");
		}

		[Test]
		public void WithNothingInFocusTheCloudDrifts()
		{
			FactionCloudView cloud = new FactionCloudView();
			FactionTemplate own = NewFaction("Own");
			cloud.SetData(new List<FactionTemplate> { own, NewFaction("Some", affinity: new Vector3Int(40, 0, 0)) }, own);
			cloud.SetFocus(null, false);
			Quaternion before = cloud.Rotation;
			cloud.Step(0.5f);
			Assert.Greater(Quaternion.Angle(before, cloud.Rotation), 0.1f, "an idle cloud turns slowly");
		}

		[Test]
		public void TheCloudTurnsOnlyWhileTheWindowIsOpen()
		{
			standings.Own = NewFaction("Own");
			Bind();
			IVisualElementScheduledItem animation = Field<IVisualElementScheduledItem>("animation");
			LogAssert.IsNotNull(animation, "an open window animates its cloud");
			LogAssert.IsTrue(animation.isActive, "while it is open");

			panel.Hide();
			LogAssert.IsFalse(animation.isActive, "and stops when it closes");

			panel.Show();
			LogAssert.IsTrue(Field<IVisualElementScheduledItem>("animation").isActive, "and starts again on the next opening");
		}

		[Test]
		public void TheZoomButtonsDriveTheCloud()
		{
			foreach (string name in new[] { "faction-cloud-zoom-in", "faction-cloud-zoom-out", "faction-cloud-fit" })
			{
				LogAssert.IsNotNull(Live.Q<Button>(name), $"the {name} button must exist");
			}
			standings.Own = NewFaction("Own");
			Bind();
			Invoke(panel, "ZoomCloudIn");
			Assert.AreEqual(FactionCloudView.ButtonZoomStep, Cloud.Zoom, 1e-4f, "one press zooms in a step");
			Invoke(panel, "ZoomCloudOut");
			Assert.AreEqual(1f, Cloud.Zoom, 1e-4f, "and one press back out");
		}

		// ── Header and clearing ──────────────────────────────────────────────────

		[Test]
		public void TheHeaderCountsEveryListedFactionButTheCharactersOwn()
		{
			FactionTemplate own = NewFaction("Own");
			standings.Own = own;
			NewFaction("One");
			NewFaction("Two", FactionKind.NonRace);
			Bind();

			int expected = 0;
			foreach (FactionTemplate faction in FactionRelations.All)
			{
				if (faction != null && !ReferenceEquals(faction, own))
				{
					++expected;
				}
			}
			LogAssert.AreEqual(expected.ToString(), Live.Q<Label>("faction-count").text, "every faction but the character's own");
			LogAssert.AreEqual($"{expected} factions", Live.Q<Label>("faction-subtitle").text, "and the subtitle agrees");

			// The search narrows the ledger, not the count of what is there to find.
			Search(Prefix + "One");
			LogAssert.AreEqual(expected.ToString(), Live.Q<Label>("faction-count").text, "a search does not change the count");
		}

		[Test]
		public void AnEmptyTabSaysSo()
		{
			standings.Own = NewFaction("Own");
			Bind();
			Search(Prefix + "NothingIsCalledThis");
			Label empty = Live.Q<Label>("faction-empty");
			LogAssert.AreEqual(DisplayStyle.Flex, empty.style.display.value, "the placeholder covers an empty ledger");
			LogAssert.AreEqual("No factions match your search.", empty.text, "and says why");
		}

		[Test]
		public void ClearingEmptiesTheWindowAndForgetsTheSelection()
		{
			standings.Own = NewFaction("Own");
			FactionTemplate faction = NewFaction("Cleared");
			standings.SetFaction(faction.ID, 5000);
			Bind();
			Search(Prefix);
			Invoke(panel, "Select", faction);

			panel.ClearAll();

			CollectionAssert.IsEmpty(Field<List<FactionTemplate>>("filtered"), "no rows");
			LogAssert.IsNull(panel.Selected, "no selection");
			LogAssert.AreEqual("0", Live.Q<Label>("faction-count").text, "a zero count");
			LogAssert.AreEqual(string.Empty, Live.Q<TextField>("faction-search").value, "the search is reset");
			LogAssert.AreEqual(0, Cloud.Count, "and the cloud is empty");
			LogAssert.AreEqual(DisplayStyle.Flex, Live.Q<Label>("faction-empty").style.display.value, "the placeholder is up");

			// Twice, as OnDestroying does: once directly and again through the character teardown.
			panel.ClearAll();
			LogAssert.AreEqual("0", Live.Q<Label>("faction-count").text, "a second clear is harmless");

			// And the window can be filled again.
			Bind();
			CollectionAssert.AreEqual(new[] { "Cleared" }, Listed(UITKFactions.TabAllied), "rebinding fills it again");
		}

		// ── Stylesheet and markup ────────────────────────────────────────────────

		private static string ReadProjectFile(string relative)
		{
			return ProjectFiles.ReadAllText(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), relative));
		}

		/// <summary>No <c>cursor:</c> keyword: a runtime panel cannot resolve it and logs a warning every frame it is under the pointer.</summary>
		[Test]
		public void TheStylesheetObeysTheNoCursorRule()
		{
			Assert.IsFalse(ReadProjectFile(UssPath).Contains("cursor:"),
				"UIFactions.uss must not declare a cursor — a runtime panel logs a warning every frame for one");
		}

		/// <summary>
		/// Hover is written in this sheet: <c>.faction-row</c> sets its own background and the theme loads first, so a hover
		/// rule borrowed from the theme is out-ordered and the row never lights up.
		/// </summary>
		[Test]
		public void TheRowHoverRuleIsDeclaredInThisSheet()
		{
			string uss = ReadProjectFile(UssPath);
			Assert.GreaterOrEqual(uss.IndexOf(".faction-row:hover", System.StringComparison.Ordinal), 0,
				"the faction row must declare its own hover state");
			Assert.GreaterOrEqual(uss.IndexOf("transition: background-color", System.StringComparison.Ordinal), 0,
				"and the row must transition, or the hover snaps rather than fades");
		}

		/// <summary>A module UXML must reach the theme by an absolute path: a relative one breaks when the module moves.</summary>
		[Test]
		public void TheMarkupReachesTheThemeByAnAbsolutePath()
		{
			StringAssert.Contains("<Style src=\"/Assets/FishMMO/Client/GUI/FishMMO-Theme.uss\" />", ReadProjectFile(UxmlPath),
				"the theme is referenced from /Assets/");
		}

		[Test]
		public void TheWindowIsLargeButNeverLargerThanTheScreen()
		{
			string uss = ReadProjectFile(UssPath);
			int start = uss.IndexOf(".faction-panel {", System.StringComparison.Ordinal);
			Assert.GreaterOrEqual(start, 0, "the panel rule must exist");
			string rule = uss.Substring(start, uss.IndexOf('}', start) - start);
			StringAssert.Contains("width: 1000px", rule, "wide enough for the ledger beside the cloud");
			StringAssert.Contains("max-width: 92%", rule, "but capped by the screen");
			StringAssert.Contains("max-height: 92%", rule, "both ways");
		}

		// ── Stand-in ─────────────────────────────────────────────────────────────

		/// <summary>Standings as the real controller keeps them: earned rows over the own faction's derived relations.</summary>
		private sealed class FakeStandings : IFactionStandings
		{
			public readonly Dictionary<int, Faction> Earned = new Dictionary<int, Faction>();
			public FactionTemplate Own;

			public ICharacter Character => null;
			public bool Initialized => true;
			public void InitializeOnce(ICharacter character) { }
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }

			public bool IsAggressive => false;
			public RaceTemplate RaceTemplate => null;
			public List<Trigger> OnFactionChangeTriggers { get; } = new List<Trigger>();
			public void CopyFrom(IFactionController factionController) { }

			public void SetFaction(int templateID, int value, bool skipEvent = false)
			{
				Faction faction = new Faction(templateID, value);
				if (faction.Template != null)
				{
					Earned[templateID] = faction;
				}
			}

			public void AdjustFaction(IFactionController defender, float alliedPercent, float hostilePercent) { }
			public FactionAllianceLevel GetAllianceLevel(IFactionController other) => FactionAllianceLevel.Neutral;
			public Color GetAllianceLevelColor(IFactionController other) => Color.white;

			public Dictionary<int, Faction> Factions => Earned;
			public FactionTemplate OwnFaction => Own;
			public FactionTemplate BaselineFaction => Own;
			public bool HasOwnStandings => true;

			public int GetStanding(FactionTemplate faction)
			{
				if (faction == null)
				{
					return 0;
				}
				return Earned.TryGetValue(faction.ID, out Faction row) ? row.Value : FactionRelations.BaselineStanding(Own, faction);
			}

			public void Add(FactionTemplate template, int amount = 1)
			{
				if (template != null)
				{
					SetFaction(template.ID, GetStanding(template) + amount);
				}
			}
		}
	}
}
