using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit reputation window: a ledger of every faction on the left and the affinity cloud on the right.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The ledger.</b> Every faction there is (one per race and the non-race banners, several hundred), so the list is a
	/// virtualized <see cref="ListView"/>: four tabs (allied, neutral and hostile race factions by the character's standing,
	/// and the non-race factions whatever it is), a search over faction and kin names, and a row per faction with its kin,
	/// a standing bar and the signed standing. Allied and neutral list the best first, hostile and non-race the
	/// worst first: the end of each tab a player most often looks for.
	/// </para>
	/// <para>
	/// <b>The cloud.</b> <see cref="FactionCloudView"/>: each faction at its place in affinity space, centred on the
	/// character's own. Selecting or hovering a row turns the cloud until the line from you to that faction lies across the
	/// screen; the card under it says where the standing stands and why.
	/// </para>
	/// <para>
	/// <b>Standings.</b> Read from the character's <see cref="IFactionStandings"/>: a standing with any faction is the
	/// earned one if there is a row, else derived from the baseline faction's relation, so every faction has a standing
	/// whether or not the character has ever met it. Live changes arrive through the static
	/// <see cref="IFactionStandings.OnUpdateFaction"/>, filtered to the character this panel is showing.
	/// </para>
	/// </remarks>
	public class UITKFactions : UITKCharacterControl
	{
		/// <summary>Name of the header close button element.</summary>
		private const string CLOSE_BTN_NAME = "close-button";

		/// <summary>Name of the ledger ListView.</summary>
		private const string LEDGER_NAME = "faction-ledger";

		/// <summary>Name of the search field.</summary>
		private const string SEARCH_NAME = "faction-search";

		/// <summary>Name of the element the cloud is added to.</summary>
		private const string CLOUD_FRAME_NAME = "faction-cloud-frame";

		/// <summary>USS class applied to each ledger row.</summary>
		private const string ROW_CLASS = "faction-row";

		/// <summary>USS classes of a row's parts.</summary>
		private const string ROW_TEXT_CLASS = "faction-row__text";
		private const string ROW_NAME_CLASS = "faction-row__name";
		private const string ROW_KIN_CLASS = "faction-row__kin";
		private const string ROW_BAR_CLASS = "faction-row__bar";
		private const string ROW_FILL_CLASS = "faction-row__fill";
		private const string ROW_VALUE_CLASS = "faction-row__value";

		/// <summary>USS class marking the tab on show.</summary>
		private const string TAB_ACTIVE_CLASS = "fish-tab--active";

		/// <summary>Height of a ledger row: the ListView virtualizes at a fixed height.</summary>
		public const float RowHeight = 44f;

		/// <summary>The tabs, in display order.</summary>
		public const int TabAllied = 0;
		public const int TabNeutral = 1;
		public const int TabHostile = 2;
		public const int TabNonRace = 3;
		public const int TabCount = 4;

		/// <summary>Element names of the tab buttons, indexed by tab.</summary>
		private static readonly string[] TabElementNames = { "faction-tab-ally", "faction-tab-neutral", "faction-tab-enemy", "faction-tab-nonrace" };

		/// <summary>Tab captions, indexed by tab; the live count is appended.</summary>
		private static readonly string[] TabTitles = { "Allied", "Neutral", "Hostile", "Non-race" };

		/// <summary>What the basis line says of a non-race faction.</summary>
		public const string NonRaceBasis =
			"Non-race faction: its members fight for it over their race; killing one lowers this and raises its enemies.";

		/// <summary>Standings already printed, by value: rows are rebound constantly as the ledger scrolls.</summary>
		private static readonly Dictionary<int, string> standingText = new Dictionary<int, string>(FishMMO.Core.KeyComparers.Int);

		/// <summary>The visual elements of one ledger row, kept on the row's <c>userData</c>.</summary>
		private sealed class RowView
		{
			public Label Name;
			public Label Kin;
			public VisualElement Fill;
			public Label Value;
			/// <summary>The faction the row is bound to now (rows are reused as the list scrolls).</summary>
			public FactionTemplate Template;
		}

		// ── Model ───────────────────────────────────────────────────────────────

		/// <summary>The standings shown, or null with no character.</summary>
		private IFactionStandings source;

		/// <summary>The character's own faction (left out of the ledger) and baseline faction (the cloud's star).</summary>
		private FactionTemplate ownFaction;
		private FactionTemplate baselineFaction;

		/// <summary>The roster snapshot the universe was copied from; a different one means factions loaded or unloaded.</summary>
		private IReadOnlyList<FactionTemplate> universeSource;

		/// <summary>Every faction, in <see cref="FactionRelations.All"/> order; the cloud's indices are these.</summary>
		private readonly List<FactionTemplate> universe = new List<FactionTemplate>();

		/// <summary>Template ID to index in <see cref="universe"/>.</summary>
		private readonly Dictionary<int, int> indexOf = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);

		/// <summary>Per universe index: the standing, and the names the search and the sort read (read once, not per compare).</summary>
		private int[] standingAt = Array.Empty<int>();
		private string[] nameAt = Array.Empty<string>();
		private string[] kinNameAt = Array.Empty<string>();

		/// <summary>The ledger's rows: the active tab's factions that match the search, sorted.</summary>
		private readonly List<FactionTemplate> filtered = new List<FactionTemplate>();

		/// <summary>Per tab, how many factions match the search.</summary>
		private readonly int[] tabCounts = new int[TabCount];

		/// <summary>How many factions the ledger lists across every tab, search aside.</summary>
		private int listedCount;

		private int activeTab = TabAllied;
		private string search = string.Empty;

		/// <summary>The selected faction, and the one under the pointer in the ledger (which previews over the selection).</summary>
		private FactionTemplate selected;
		private FactionTemplate hovered;

		private readonly List<int> selectionScratch = new List<int>(1);
		private Comparison<FactionTemplate> bestFirst;
		private Comparison<FactionTemplate> worstFirst;

		// ── View ────────────────────────────────────────────────────────────────

		private ListView ledger;
		private TextField searchField;
		private readonly Button[] tabButtons = new Button[TabCount];
		private readonly Action[] tabHandlers = new Action[TabCount];
		private FactionCloudView cloud;
		private IVisualElementScheduledItem animation;

		private Label countLabel;
		private Label subtitleLabel;
		private Label emptyLabel;

		private Label detailsName;
		private Label detailsKin;
		private Label detailsStanding;
		private Label detailsBasis;
		private Label detailsDescription;

		/// <summary>The aggression toggle and the line under it.</summary>
		private Toggle aggressionToggle;
		private Label aggressionHint;

		/// <summary>How long a click shows the requested state before the synced one takes over again.</summary>
		/// <remarks>The server answers by changing the synced state; a refusal is silence, so the request must expire.</remarks>
		private const float AggressionRequestSeconds = 3f;

		/// <summary>The state the player last asked for, shown until the synced state matches or the request expires.</summary>
		private bool aggressionRequested;
		private float aggressionRequestExpires = float.NegativeInfinity;

		/// <summary>What the toggle and line last showed, so a tick that changes nothing writes nothing.</summary>
		private int aggressionShownKey = int.MinValue;

		/// <summary>The selected faction, or null.</summary>
		public FactionTemplate Selected => selected;

		/// <summary>What the cloud and the card show: the hovered faction, else the selected one.</summary>
		public FactionTemplate FocusedFaction => hovered != null ? hovered : selected;

		/// <summary>
		/// Resolves the window's elements, builds the ledger and the cloud, and subscribes to client lifecycle events.
		/// </summary>
		public override void OnStarting()
		{
			VisualElement root = Root;
			if (root == null)
			{
				return;
			}

			Button closeButton = root.Q<Button>(CLOSE_BTN_NAME);
			if (closeButton != null)
			{
				closeButton.clicked -= Hide;
				closeButton.clicked += Hide;
			}

			countLabel = root.Q<Label>("faction-count");
			subtitleLabel = root.Q<Label>("faction-subtitle");
			emptyLabel = root.Q<Label>("faction-empty");

			detailsName = root.Q<Label>("faction-details-name");
			detailsKin = root.Q<Label>("faction-details-kin");
			detailsStanding = root.Q<Label>("faction-details-standing");
			detailsBasis = root.Q<Label>("faction-details-basis");
			detailsDescription = root.Q<Label>("faction-details-desc");
			if (detailsDescription != null)
			{
				// Authored text, but a stray angle bracket should render rather than be parsed as markup.
				detailsDescription.enableRichText = false;
			}

			for (int i = 0; i < TabCount; ++i)
			{
				Button tab = root.Q<Button>(TabElementNames[i]);
				tabButtons[i] = tab;
				if (tab != null)
				{
					// One handler per tab for the panel's life, so a re-run of OnStarting on the same tree removes before it adds.
					if (tabHandlers[i] == null)
					{
						int captured = i;
						tabHandlers[i] = () => SelectTab(captured);
					}
					tab.clicked -= tabHandlers[i];
					tab.clicked += tabHandlers[i];
				}
			}

			searchField = root.Q<TextField>(SEARCH_NAME);
			searchField?.RegisterValueChangedCallback(OnSearchChanged);

			ledger = root.Q<ListView>(LEDGER_NAME);
			if (ledger != null)
			{
				ledger.fixedItemHeight = RowHeight;
				ledger.virtualizationMethod = CollectionVirtualizationMethod.FixedHeight;
				ledger.selectionType = SelectionType.Single;
				ledger.makeItem = MakeRow;
				ledger.bindItem = BindRow;
				ledger.itemsSource = filtered;
				ledger.selectedIndicesChanged -= OnLedgerSelectionChanged;
				ledger.selectedIndicesChanged += OnLedgerSelectionChanged;
				ledger.Q<ScrollView>()?.AddToClassList("fish-scroll");
				ledger.RegisterCallback<PointerLeaveEvent>(OnLedgerPointerLeave);
			}
			else
			{
				Log.Error("UITKFactions", $"ListView '{LEDGER_NAME}' is missing from the UXML; the ledger will not be rendered.");
			}

			VisualElement frame = root.Q(CLOUD_FRAME_NAME);
			if (frame != null)
			{
				FactionCloudView existing = frame.Q<FactionCloudView>();
				if (!ReferenceEquals(existing, cloud))
				{
					// A new tree: the old cloud's animation went with it.
					animation = null;
				}
				cloud = existing;
				if (cloud == null)
				{
					cloud = new FactionCloudView();
					frame.Insert(0, cloud);
					animation = null;
				}
				cloud.Picked = OnCloudPicked;
				BindCloudTool("faction-cloud-zoom-in", ZoomCloudIn);
				BindCloudTool("faction-cloud-zoom-out", ZoomCloudOut);
				BindCloudTool("faction-cloud-fit", FitCloud);
			}
			else
			{
				cloud = null;
				animation = null;
			}

			/* Unsubscribe first. OnStarting is re-run by ReinitializeIfTreeReplaced every time the visual tree is rebuilt,
			 * and these are static events: a bare += would stack one more subscription per rebuild. */
			IPlayerCharacter.OnStopLocalClient -= PlayerCharacter_OnStopLocalClient;
			IPlayerCharacter.OnStopLocalClient += PlayerCharacter_OnStopLocalClient;
			ColorVision.OnModeChanged -= OnColorVisionChanged;
			ColorVision.OnModeChanged += OnColorVisionChanged;

			aggressionToggle = root.Q<Toggle>("faction-aggression");
			aggressionHint = root.Q<Label>("faction-aggression-hint");
			aggressionToggle?.RegisterValueChangedCallback(OnAggressionToggled);
			aggressionShownKey = int.MinValue;
			ShowAggression();

			// A character set before the tree existed has a model and nothing on screen yet.
			if (source != null)
			{
				RebuildAll();
			}
			else
			{
				ShowEmptyState();
			}

			if (Visible)
			{
				StartAnimation();
			}
		}

		// ── Aggression ──────────────────────────────────────────────────────────

		/// <summary>
		/// The player flipped the toggle: the server is asked, and the toggle keeps showing the request (its line says it is
		/// waiting) until the synced state matches or <see cref="AggressionRequestSeconds"/> pass, when the synced state is
		/// shown again: a refusal is undone visibly rather than left claiming something untrue.
		/// </summary>
		private void OnAggressionToggled(ChangeEvent<bool> evt)
		{
			// The click has already moved the toggle itself: whatever follows rewrites it, even to the state last shown.
			aggressionShownKey = int.MinValue;
			FactionController controller = OwnController();
			if (controller == null)
			{
				ShowAggression();
				return;
			}
			if (!evt.newValue && controller.AggressionEnabled && controller.AggressionLockRemaining > 0f)
			{
				// Locked on: not asked, the line says why and for how long.
				aggressionRequestExpires = float.NegativeInfinity;
				ShowAggression();
				return;
			}
			aggressionRequested = evt.newValue;
			aggressionRequestExpires = Time.unscaledTime + AggressionRequestSeconds;
			Client.Broadcast(new FactionAggressionBroadcast() { Enabled = evt.newValue }, FishNet.Transporting.Channel.Reliable);
			ShowAggression();
		}

		private FactionController OwnController()
		{
			return Character != null && Character.TryGet(out IFactionController faction) ? faction as FactionController : null;
		}

		/// <summary>
		/// The toggle and its line follow the synced state every frame the panel is shown, so neither can lag the other or the
		/// server, and the lock countdown counts down.
		/// </summary>
		protected override void OnTick()
		{
			if (Visible)
			{
				ShowAggression();
			}
		}

		/// <summary>
		/// Writes the toggle and the line under it, always together, from one state: the pending request while it lasts,
		/// else the synced toggle (and its lock, while turning it off is refused).
		/// </summary>
		private void ShowAggression()
		{
			FactionController controller = OwnController();
			bool synced = controller != null && controller.AggressionEnabled;
			bool pending = controller != null && aggressionRequested != synced && Time.unscaledTime < aggressionRequestExpires;
			bool on = pending ? aggressionRequested : synced;
			int lockSeconds = !pending && synced ? Mathf.CeilToInt(controller.AggressionLockRemaining) : 0;

			int key = (controller != null ? 1 : 0) | (on ? 2 : 0) | (pending ? 4 : 0) | (lockSeconds << 3);
			if (key == aggressionShownKey)
			{
				return;
			}
			aggressionShownKey = key;

			aggressionToggle?.SetValueWithoutNotify(on);
			aggressionToggle?.SetEnabled(controller != null);
			if (aggressionHint != null)
			{
				aggressionHint.text = pending
					? (on ? "Turning on..." : "Turning off...")
					: lockSeconds > 0
						? $"On, locked for {lockSeconds / 60}:{lockSeconds % 60:00}: you fought recently."
						: on
							? "On: you can harm neutrals, and anyone outside your party and guild can harm you."
							: "Off: you can only harm enemies.";
			}
		}

		// ── Lifecycle ───────────────────────────────────────────────────────────

		/// <summary>Unsubscribes from events and clears the window when the control is destroyed.</summary>
		public override void OnDestroying()
		{
			IPlayerCharacter.OnStopLocalClient -= PlayerCharacter_OnStopLocalClient;
			ColorVision.OnModeChanged -= OnColorVisionChanged;
			UnsubscribeFactions();
			StopAnimation();

			ClearAll();
			base.OnDestroying();
		}

		/// <summary>
		/// Drops the faction subscription and everything built for the previous character or tree.
		/// </summary>
		/// <remarks>
		/// The Pre half is what makes re-initialisation idempotent: <c>OnAfterStarting</c> runs <c>OnPreSetCharacter</c> then
		/// <c>OnPostSetCharacter</c> on every tree rebuild, so the unsubscribe has to live here, not only in
		/// <see cref="OnPreUnsetCharacter"/>, which that path never calls.
		/// </remarks>
		public override void OnPreSetCharacter()
		{
			UnsubscribeFactions();
			ClearAll();
		}

		/// <summary>Subscribes to standing changes and rebuilds the window from the character's standings.</summary>
		public override void OnPostSetCharacter()
		{
			base.OnPostSetCharacter();

			if (Character == null || !Character.TryGet(out IFactionStandings standings))
			{
				return;
			}

			IFactionStandings.OnUpdateFaction += FactionController_OnUpdateFaction;
			IFactionStandings.OnStandingsReloaded += FactionController_OnStandingsReloaded;
			IFactionStandings.OnStandingsShifted += FactionController_OnStandingsShifted;
			IFactionStandings.OnStandingsReported += FactionController_OnStandingsReported;
			aggressionRequestExpires = float.NegativeInfinity;
			ShowAggression();

			/* Rebuilt from the controller, the model, rather than from whatever this panel was told while it was closed:
			 * every standing the window shows is read from it. */
			Bind(standings);
		}

		/// <summary>Unsubscribes from standing changes and clears the window before the character is unset.</summary>
		public override void OnPreUnsetCharacter()
		{
			UnsubscribeFactions();
			ClearAll();
		}

		/// <summary>
		/// Removes the faction handler from the static event. Not guarded by the character still being resolvable: the event
		/// is static, and skipping the unsubscribe whenever the character had already gone leaked the handler.
		/// </summary>
		private void UnsubscribeFactions()
		{
			IFactionStandings.OnUpdateFaction -= FactionController_OnUpdateFaction;
			IFactionStandings.OnStandingsReloaded -= FactionController_OnStandingsReloaded;
			IFactionStandings.OnStandingsShifted -= FactionController_OnStandingsShifted;
			IFactionStandings.OnStandingsReported -= FactionController_OnStandingsReported;
		}

		/// <summary>Clears the window when quitting to login.</summary>
		public override void OnQuitToLogin()
		{
			ClearAll();
		}

		/// <summary>Clears the window when the local client stops.</summary>
		private void PlayerCharacter_OnStopLocalClient(IPlayerCharacter character)
		{
			ClearAll();
		}

		/// <summary>Re-reads the standings and starts the cloud turning when the window opens.</summary>
		/// <remarks>
		/// Re-read because the spawn payload installs standings without raising the update event (a restore, not a change),
		/// so a character set on the window before its payload was read would otherwise show derived standings only.
		/// </remarks>
		protected override void OnAfterShow()
		{
			if (source != null)
			{
				RebuildAll();
			}
			StartAnimation();
		}

		/// <summary>Stops the cloud when the window closes: nothing animates behind a hidden panel.</summary>
		public override void Hide(bool overrideIsAlwaysOpen)
		{
			base.Hide(overrideIsAlwaysOpen);
			if (!Visible)
			{
				StopAnimation();
				// The pointer cannot leave a row of a window that is gone; a preview left behind would greet the next opening.
				if (hovered != null)
				{
					Preview(null);
				}
			}
		}

		/// <summary>Wires one of the cloud's buttons; a re-run on the same tree does not stack a second handler.</summary>
		private void BindCloudTool(string name, Action handler)
		{
			Button button = Root?.Q<Button>(name);
			if (button != null)
			{
				button.clicked -= handler;
				button.clicked += handler;
			}
		}

		private void ZoomCloudIn() => cloud?.ZoomBy(FactionCloudView.ButtonZoomStep);

		private void ZoomCloudOut() => cloud?.ZoomBy(1f / FactionCloudView.ButtonZoomStep);

		private void FitCloud() => cloud?.Fit();

		private void StartAnimation()
		{
			if (cloud == null)
			{
				return;
			}
			if (animation == null)
			{
				animation = cloud.schedule.Execute(Animate).Every(16);
			}
			else
			{
				animation.Resume();
			}
		}

		private void StopAnimation()
		{
			animation?.Pause();
		}

		private void Animate(TimerState state)
		{
			if (!Visible || cloud == null)
			{
				StopAnimation();
				return;
			}
			// Clamped: the first frame after a pause reports the whole pause.
			cloud.Step(Math.Min(state.deltaTime, 100L) / 1000f);
		}

		// ── Standings in ────────────────────────────────────────────────────────

		/// <summary>
		/// Updates the window for a standing that changed.
		/// </summary>
		/// <param name="character">The character whose standing changed.</param>
		/// <param name="faction">The standing.</param>
		public void FactionController_OnUpdateFaction(ICharacter character, Faction faction)
		{
			/* This is a STATIC event: it fires for every character whose standing changes, including every remote player
			 * whose controller reads its spawn payload as they come into range. Without this test a stranger walking past
			 * overwrote the local player's standings with theirs, and disclosed their numbers through your own window. */
			if (character == null || !ReferenceEquals(character, Character))
			{
				return;
			}

			ApplyFaction(faction);
		}

		/// <summary>Re-reads every standing when the shown character's whole set was replaced (its spawn payload arrived).</summary>
		/// <param name="character">The character whose standings were reloaded; others are ignored, as above.</param>
		public void FactionController_OnStandingsReloaded(ICharacter character)
		{
			if (character == null || !ReferenceEquals(character, Character) || source == null)
			{
				return;
			}
			RebuildAll();
		}

		/// <summary>
		/// Re-reads the standings after a fight moved the character's name with whole groups. The map keeps its place; a
		/// closed window does nothing, since it re-reads them when it opens.
		/// </summary>
		public void FactionController_OnStandingsShifted(ICharacter character)
		{
			if (character == null || !ReferenceEquals(character, Character) || !Visible)
			{
				return;
			}
			RefreshStandings();
		}

		/// <summary>Tells the player how a fight, a dungeon or a quest moved their standings, whether or not the window is open.</summary>
		public void FactionController_OnStandingsReported(ICharacter character, StandingsReport report)
		{
			if (character != null && ReferenceEquals(character, Character))
			{
				StandingsNotice.Show(report);
			}
		}

		/// <summary>Re-reads every standing of the roster already shown.</summary>
		private void RefreshStandings()
		{
			if (source == null || !ReferenceEquals(FactionRelations.All, universeSource))
			{
				RebuildAll();
				return;
			}
			for (int i = 0; i < universe.Count; ++i)
			{
				standingAt[i] = source.GetStanding(universe[i]);
				cloud?.SetColorAt(i, StandingColor(standingAt[i]));
			}
			RebuildLedger();
		}

		/// <summary>Shows a character's standings (null clears the window).</summary>
		/// <remarks>Character-free, so a test can drive the window with a stand-in for the standings.</remarks>
		private void Bind(IFactionStandings standings)
		{
			source = standings;
			if (source == null)
			{
				ClearAll();
				return;
			}
			RebuildAll();
		}

		/// <summary>
		/// One standing changed: its row, its tab counts and its cloud point follow. A standing that stays in its tab only
		/// rebinds its row (re-sorting on every tick would shuffle rows the player is reading); one that crosses into
		/// another tab rebuilds the ledger.
		/// </summary>
		/// <remarks>
		/// Split out from the handler and taking no character: the identity test there answers "whose standing is this",
		/// a question about the event, not about rendering.
		/// </remarks>
		private void ApplyFaction(Faction faction)
		{
			if (faction == null || faction.Template == null || source == null)
			{
				return;
			}

			// Factions loaded or unloaded since the last build: the roster itself changed, so everything is rebuilt.
			if (!ReferenceEquals(FactionRelations.All, universeSource))
			{
				RebuildAll();
				return;
			}

			FactionTemplate template = faction.Template;
			if (!indexOf.TryGetValue(template.ID, out int index))
			{
				return;
			}

			int before = standingAt[index];
			// Not the row: the number with the faction's group is part of the standing.
			int after = source.GetStanding(template);
			standingAt[index] = after;
			cloud?.SetColorAt(index, StandingColor(after));

			if (TabFor(template, before) != TabFor(template, after))
			{
				RebuildLedger();
			}
			else
			{
				int row = filtered.IndexOf(template);
				if (row >= 0)
				{
					ledger?.RefreshItem(row);
				}
			}

			if (ReferenceEquals(template, FocusedFaction))
			{
				RefreshDetails();
			}
		}

		/// <summary>Reads every faction's standing from the source and rebuilds the ledger, the cloud and the card.</summary>
		private void RebuildAll()
		{
			universeSource = FactionRelations.All;
			universe.Clear();
			indexOf.Clear();
			ownFaction = source?.OwnFaction;
			baselineFaction = source?.BaselineFaction;

			if (source != null && universeSource != null)
			{
				for (int i = 0; i < universeSource.Count; ++i)
				{
					FactionTemplate faction = universeSource[i];
					if (faction == null || indexOf.ContainsKey(faction.ID))
					{
						continue;
					}
					indexOf[faction.ID] = universe.Count;
					universe.Add(faction);
				}
			}

			int count = universe.Count;
			if (standingAt.Length < count)
			{
				standingAt = new int[count];
				nameAt = new string[count];
				kinNameAt = new string[count];
			}
			for (int i = 0; i < count; ++i)
			{
				FactionTemplate faction = universe[i];
				standingAt[i] = source.GetStanding(faction);
				nameAt[i] = faction.Name ?? string.Empty;
				kinNameAt[i] = faction.Kin != null ? faction.Kin.Name : string.Empty;
			}

			if (selected != null && !indexOf.ContainsKey(selected.ID))
			{
				selected = null;
			}
			if (hovered != null && !indexOf.ContainsKey(hovered.ID))
			{
				hovered = null;
			}

			if (cloud != null)
			{
				cloud.SetData(universe, baselineFaction);
				for (int i = 0; i < count; ++i)
				{
					cloud.SetColorAt(i, StandingColor(standingAt[i]));
				}
				cloud.SetFocus(FocusedFaction, hovered == null);
			}

			RebuildLedger();
		}

		// ── The ledger ──────────────────────────────────────────────────────────

		/// <summary>
		/// The tab a faction is listed under at a standing: the race tabs by alliance level, the non-race tab whatever it
		/// is, and none (-1) for the character's own faction.
		/// </summary>
		private int TabFor(FactionTemplate faction, int standing)
		{
			if (faction == null || ReferenceEquals(faction, ownFaction))
			{
				return -1;
			}
			if (faction.Kind == FactionKind.NonRace)
			{
				return TabNonRace;
			}
			switch (FactionController.GetAllianceLevelForStanding(standing))
			{
				case FactionAllianceLevel.Ally: return TabAllied;
				case FactionAllianceLevel.Enemy: return TabHostile;
				default: return TabNeutral;
			}
		}

		/// <summary>Whether a faction's name or its kin's contains the search (case ignored).</summary>
		private bool Matches(int index)
		{
			if (search.Length == 0)
			{
				return true;
			}
			return nameAt[index].IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
				kinNameAt[index].IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>The standing the window holds for a faction (the source's, for one outside the roster).</summary>
		private int StandingOf(FactionTemplate faction)
		{
			if (faction != null && indexOf.TryGetValue(faction.ID, out int index))
			{
				return standingAt[index];
			}
			return source != null && faction != null ? source.GetStanding(faction) : 0;
		}

		private string NameOf(FactionTemplate faction)
		{
			return faction != null && indexOf.TryGetValue(faction.ID, out int index) ? nameAt[index] : string.Empty;
		}

		/// <summary>
		/// Refills the ledger from the model: the active tab's matching factions, sorted; the tab counts; the header; the
		/// list's selection; and which cloud points the search dims.
		/// </summary>
		private void RebuildLedger()
		{
			filtered.Clear();
			Array.Clear(tabCounts, 0, tabCounts.Length);
			listedCount = 0;

			for (int i = 0; i < universe.Count; ++i)
			{
				FactionTemplate faction = universe[i];
				int tab = TabFor(faction, standingAt[i]);
				bool match = Matches(i);
				cloud?.SetDimmedAt(i, !match);
				if (tab < 0)
				{
					continue;
				}
				++listedCount;
				if (!match)
				{
					continue;
				}
				++tabCounts[tab];
				if (tab == activeTab)
				{
					filtered.Add(faction);
				}
			}

			if (bestFirst == null)
			{
				bestFirst = CompareBestFirst;
				worstFirst = CompareWorstFirst;
			}
			filtered.Sort(activeTab == TabAllied || activeTab == TabNeutral ? bestFirst : worstFirst);

			// Rows are rebound to other factions: a preview of the one that was under the pointer no longer applies.
			if (hovered != null)
			{
				hovered = null;
				RefreshFocus();
			}

			if (ledger != null)
			{
				ledger.itemsSource = filtered;
				ledger.Rebuild();
				SyncLedgerSelection(false);
			}

			RefreshTabs();
			RefreshChrome();
			RefreshDetails();
		}

		private int CompareBestFirst(FactionTemplate a, FactionTemplate b)
		{
			int byStanding = StandingOf(b).CompareTo(StandingOf(a));
			return byStanding != 0 ? byStanding : string.Compare(NameOf(a), NameOf(b), StringComparison.OrdinalIgnoreCase);
		}

		private int CompareWorstFirst(FactionTemplate a, FactionTemplate b)
		{
			int byStanding = StandingOf(a).CompareTo(StandingOf(b));
			return byStanding != 0 ? byStanding : string.Compare(NameOf(a), NameOf(b), StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Points the list's own selection at <see cref="selected"/> (or at nothing), without raising its event.</summary>
		private void SyncLedgerSelection(bool scrollTo)
		{
			if (ledger == null)
			{
				return;
			}
			int row = selected != null ? filtered.IndexOf(selected) : -1;
			selectionScratch.Clear();
			if (row >= 0)
			{
				selectionScratch.Add(row);
			}
			ledger.SetSelectionWithoutNotify(selectionScratch);
			// Only once laid out: a list with no size has nowhere to scroll to yet.
			if (scrollTo && row >= 0 && !float.IsNaN(ledger.layout.height) && ledger.layout.height > 0f)
			{
				ledger.ScrollToItem(row);
			}
		}

		private void RefreshTabs()
		{
			for (int i = 0; i < TabCount; ++i)
			{
				Button tab = tabButtons[i];
				if (tab == null)
				{
					continue;
				}
				tab.text = $"{TabTitles[i]} · {tabCounts[i]}";
				tab.EnableInClassList(TAB_ACTIVE_CLASS, i == activeTab);
			}
		}

		/// <summary>The header badge and subtitle count every faction the ledger lists; the placeholder covers an empty tab.</summary>
		private void RefreshChrome()
		{
			if (countLabel != null)
			{
				countLabel.text = listedCount.ToString();
				countLabel.EnableInClassList("fish-badge--accent", listedCount > 0);
			}
			if (subtitleLabel != null)
			{
				subtitleLabel.text = listedCount == 1 ? "1 faction" : $"{listedCount} factions";
			}
			if (emptyLabel != null)
			{
				emptyLabel.text = source == null
					? "No factions encountered yet."
					: search.Length > 0
						? "No factions match your search."
						: $"No {TabTitles[activeTab].ToLowerInvariant()} factions.";
				emptyLabel.style.display = filtered.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
			}
		}

		private void ShowEmptyState()
		{
			RefreshTabs();
			RefreshChrome();
			RefreshDetails();
		}

		/// <summary>Shows a tab.</summary>
		private void SelectTab(int tab)
		{
			if (tab < 0 || tab >= TabCount)
			{
				return;
			}
			activeTab = tab;
			RebuildLedger();
		}

		/// <summary>Filters the ledger by faction or kin name (case ignored; blank shows all).</summary>
		private void SetSearch(string text)
		{
			search = text != null ? text.Trim() : string.Empty;
			RebuildLedger();
		}

		private void OnSearchChanged(ChangeEvent<string> evt)
		{
			SetSearch(evt.newValue);
		}

		/// <summary>Builds one reusable ledger row: name over kin on the left, the standing bar, the number on the right.</summary>
		private VisualElement MakeRow()
		{
			VisualElement row = new VisualElement();
			row.AddToClassList(ROW_CLASS);

			VisualElement text = new VisualElement();
			text.AddToClassList(ROW_TEXT_CLASS);
			Label name = new Label();
			name.AddToClassList(ROW_NAME_CLASS);
			name.enableRichText = false;
			Label kin = new Label();
			kin.AddToClassList(ROW_KIN_CLASS);
			kin.enableRichText = false;
			text.Add(name);
			text.Add(kin);
			row.Add(text);

			VisualElement bar = new VisualElement();
			bar.AddToClassList(ROW_BAR_CLASS);
			VisualElement fill = new VisualElement();
			fill.AddToClassList(ROW_FILL_CLASS);
			bar.Add(fill);
			row.Add(bar);

			Label value = new Label();
			value.AddToClassList(ROW_VALUE_CLASS);
			row.Add(value);

			row.userData = new RowView { Name = name, Kin = kin, Fill = fill, Value = value };
			row.RegisterCallback<PointerEnterEvent>(OnRowPointerEnter);
			row.RegisterCallback<PointerLeaveEvent>(OnRowPointerLeave);
			return row;
		}

		/// <summary>Binds a reused row to the faction at <paramref name="index"/> of the ledger.</summary>
		private void BindRow(VisualElement element, int index)
		{
			if (!(element?.userData is RowView view) || index < 0 || index >= filtered.Count)
			{
				return;
			}
			FactionTemplate faction = filtered[index];
			view.Template = faction;
			view.Name.text = NameOf(faction);
			view.Kin.text = faction.Kin != null
				? faction.Kin.Name
				: faction.Kind == FactionKind.NonRace ? "Non-race" : string.Empty;

			int standing = StandingOf(faction);
			Color color = StandingColor(standing);
			view.Fill.style.width = Length.Percent(BarPercent(standing));
			view.Fill.style.backgroundColor = color;
			view.Value.text = SignedStanding(standing);
			view.Value.style.color = color;
		}

		private void OnLedgerSelectionChanged(IEnumerable<int> indices)
		{
			int index = ledger != null ? ledger.selectedIndex : -1;
			if (index < 0 || index >= filtered.Count)
			{
				// A cleared list selection keeps the card on the last faction chosen.
				return;
			}
			selected = filtered[index];
			RefreshFocus();
		}

		private void OnRowPointerEnter(PointerEnterEvent evt)
		{
			if (evt.currentTarget is VisualElement element && element.userData is RowView view && view.Template != null)
			{
				Preview(view.Template);
			}
		}

		private void OnRowPointerLeave(PointerLeaveEvent evt)
		{
			if (evt.currentTarget is VisualElement element && element.userData is RowView view &&
				ReferenceEquals(view.Template, hovered))
			{
				Preview(null);
			}
		}

		private void OnLedgerPointerLeave(PointerLeaveEvent evt)
		{
			if (hovered != null)
			{
				Preview(null);
			}
		}

		/// <summary>
		/// A click on the cloud: selects the faction, switching the ledger to its tab (and dropping a search that hides it)
		/// so the row is there to read. The character's own faction has no row; it is shown on the card only.
		/// </summary>
		private void OnCloudPicked(FactionTemplate faction)
		{
			if (faction == null)
			{
				return;
			}
			int tab = TabFor(faction, StandingOf(faction));
			if (tab >= 0)
			{
				bool rebuild = false;
				if (indexOf.TryGetValue(faction.ID, out int index) && !Matches(index))
				{
					search = string.Empty;
					searchField?.SetValueWithoutNotify(string.Empty);
					rebuild = true;
				}
				if (tab != activeTab)
				{
					activeTab = tab;
					rebuild = true;
				}
				selected = faction;
				if (rebuild)
				{
					RebuildLedger();
				}
				SyncLedgerSelection(true);
			}
			else
			{
				selected = faction;
				SyncLedgerSelection(false);
			}
			RefreshFocus();
		}

		/// <summary>Selects a faction (null for none), as a click on its row does.</summary>
		private void Select(FactionTemplate faction)
		{
			selected = faction;
			SyncLedgerSelection(true);
			RefreshFocus();
		}

		/// <summary>Previews a faction (null to stop), as the pointer over its row does.</summary>
		private void Preview(FactionTemplate faction)
		{
			hovered = faction;
			RefreshFocus();
		}

		/// <summary>The focus moved: the cloud turns toward it and the card describes it.</summary>
		private void RefreshFocus()
		{
			FactionTemplate focus = FocusedFaction;
			cloud?.SetFocus(focus, focus != null && hovered == null);
			RefreshDetails();
		}

		private void OnColorVisionChanged()
		{
			if (cloud != null)
			{
				for (int i = 0; i < universe.Count; ++i)
				{
					cloud.SetColorAt(i, StandingColor(standingAt[i]));
				}
			}
			ledger?.RefreshItems();
			RefreshDetails();
		}

		// ── The card ────────────────────────────────────────────────────────────

		/// <summary>Writes the details card for the focus: name, kin, standing word and number, and where it comes from.</summary>
		private void RefreshDetails()
		{
			FactionTemplate focus = FocusedFaction;
			if (focus == null)
			{
				SetText(detailsName, source == null ? string.Empty : "Select a faction");
				SetText(detailsKin, string.Empty);
				SetText(detailsStanding, string.Empty);
				SetText(detailsBasis, source == null
					? string.Empty
					: "Hover or select a faction to see where it stands with you, and why.");
				SetText(detailsDescription, string.Empty);
				return;
			}

			int standing = StandingOf(focus);
			Color color = StandingColor(standing);

			SetText(detailsName, focus.Name);
			if (detailsKin != null)
			{
				detailsKin.text = focus.Kin != null
					? (focus.Kind == FactionKind.NonRace ? $"{focus.Kin.Name} · non-race" : focus.Kin.Name)
					: focus.Kind == FactionKind.NonRace ? "Non-race" : string.Empty;
				if (focus.Kin != null)
				{
					Color kinColor = focus.Kin.Color;
					kinColor.a = 1f;
					detailsKin.style.color = kinColor;
				}
				else
				{
					detailsKin.style.color = StyleKeyword.Null;
				}
			}
			if (detailsStanding != null)
			{
				detailsStanding.text = $"{StandingWord(standing)}  {SignedStanding(standing)}";
				detailsStanding.style.color = color;
			}
			SetText(detailsBasis, Basis(focus));
			SetText(detailsDescription, focus.Description ?? string.Empty);
		}

		private static void SetText(Label label, string text)
		{
			if (label != null)
			{
				label.text = text;
			}
		}

		/// <summary>Where the focus's standing comes from: the character's own faction, earned, or derived from the race.</summary>
		private string Basis(FactionTemplate faction)
		{
			if (ReferenceEquals(faction, ownFaction) || ReferenceEquals(faction, baselineFaction))
			{
				return "Your own people: every other standing starts from where they stand.";
			}

			int byGroup = 0;
			if (source?.GroupStandings != null && faction.Kin != null && source.GroupStandings.TryGetValue(faction.Kin.ID, out FactionGroupStanding group))
			{
				byGroup = group.Value;
			}
			bool earned = byGroup != 0 || (source?.Factions != null && source.Factions.ContainsKey(faction.ID));
			int baseline = FactionRelations.BaselineStanding(baselineFaction, faction);
			string earnedText = $"Earned: your deeds moved this from {SignedStanding(baseline)}.";
			if (byGroup != 0)
			{
				earnedText += $" Your battles count {SignedNumber(byGroup)} with all of {faction.Kin.Name}.";
			}

			if (faction.Kind == FactionKind.NonRace)
			{
				return earned ? $"{NonRaceBasis} {earnedText}" : NonRaceBasis;
			}
			if (earned)
			{
				return earnedText;
			}
			if (baselineFaction == null)
			{
				return "Neutral: you have no race faction for this to follow from.";
			}
			return DerivedBasis(baselineFaction, faction);
		}

		/// <summary>
		/// What a derived standing is made of, in standing points: affinity, then lore bonds and temperament where they count,
		/// then what eased the sum when the standing is not simply that sum.
		/// </summary>
		public static string DerivedBasis(FactionTemplate own, FactionTemplate faction)
		{
			int affinity = AffinityPoints(own, faction);
			int lore = LoreBond(own, faction);
			int temperament = Temperament(own, faction);
			int standing = FactionRelations.BaselineStanding(own, faction);
			string text = $"From your race: affinity {SignedNumber(affinity)}";
			if (lore != 0)
			{
				text += $", lore {SignedNumber(lore)}";
			}
			if (temperament != 0)
			{
				text += $", temperament {SignedNumber(temperament)}";
			}
			int sum = affinity + lore + temperament;
			if (standing == sum)
			{
				return text + ".";
			}
			return FactionRelations.Soften(sum) == standing
				? $"{text}. Beyond {FactionRelations.Knee.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} the rest counts for less: {SignedNumber(standing)}."
				: $"{text}. One of you keeps apart from others, so it stays neutral: {SignedNumber(standing)}.";
		}

		// ── Shared rules ────────────────────────────────────────────────────────

		/// <summary>
		/// What two factions' closeness in affinity space is worth, in standing points, as
		/// <see cref="FactionRelations.Compute"/> counts it: the maximum side by side, less with distance.
		/// </summary>
		public static int AffinityPoints(FactionTemplate a, FactionTemplate b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			long dx = a.Affinity.x - b.Affinity.x;
			long dy = a.Affinity.y - b.Affinity.y;
			long dz = a.Affinity.z - b.Affinity.z;
			long distance = FactionRelations.ISqrt((dx * dx + dy * dy + dz * dz) * 10000L);
			return (int)(FactionTemplate.Maximum - distance * FactionRelations.FalloffPerUnit / 100);
		}

		/// <summary>
		/// The lore bonds counted in two factions' relation, in standing units: their kin groups' bond (only between
		/// different kin, as <see cref="FactionRelations.Compute"/> counts it) plus the bond between the two factions.
		/// </summary>
		public static int LoreBond(FactionTemplate a, FactionTemplate b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			bool sameKin = a.Kin != null && ReferenceEquals(a.Kin, b.Kin);
			return (sameKin ? 0 : FactionRelations.KinBond(a.Kin, b.Kin)) + FactionRelations.FactionBond(a, b);
		}

		/// <summary>How warm or hostile two factions and their kin are to outsiders by nature; nothing between the same kin.</summary>
		public static int Temperament(FactionTemplate a, FactionTemplate b)
		{
			if (a == null || b == null || (a.Kin != null && ReferenceEquals(a.Kin, b.Kin)))
			{
				return 0;
			}
			return a.Disposition + b.Disposition + (a.Kin != null ? a.Kin.Disposition : 0) + (b.Kin != null ? b.Kin.Disposition : 0);
		}

		/// <summary>The word for a standing: Exalted, Allied, Friendly, Neutral, Unfriendly, Hostile or Hated.</summary>
		public static string StandingWord(int standing)
		{
			if (standing >= 8000)
			{
				return "Exalted";
			}
			if (standing > FactionTemplate.NeutralBand)
			{
				return "Allied";
			}
			if (standing >= 1200)
			{
				return "Friendly";
			}
			if (standing <= -8000)
			{
				return "Hated";
			}
			if (standing < -FactionTemplate.NeutralBand)
			{
				return "Hostile";
			}
			if (standing <= -1200)
			{
				return "Unfriendly";
			}
			return "Neutral";
		}

		/// <summary>A standing as the window prints it: the whole number, signed ("+6,850", "-9,200", "0").</summary>
		public static string SignedStanding(int standing)
		{
			standing = Mathf.Clamp(standing, FactionTemplate.Minimum, FactionTemplate.Maximum);
			if (!standingText.TryGetValue(standing, out string text))
			{
				text = SignedNumber(standing);
				standingText[standing] = text;
			}
			return text;
		}

		/// <summary>Invariant, so the number reads the same on every machine, whatever the locale's separators.</summary>
		private static string SignedNumber(int value)
		{
			return value.ToString("+#,0;-#,0;0", System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>A standing bar's fill, in percent: how far the standing is from neutral, either way.</summary>
		public static float BarPercent(int standing)
		{
			return Mathf.Clamp01(Mathf.Abs((float)standing) / FactionTemplate.Maximum) * 100f;
		}

		/// <summary>The colour of a standing's alliance level, as the player's colour-vision setting draws it.</summary>
		public static Color StandingColor(int standing)
		{
			switch (FactionController.GetAllianceLevelForStanding(standing))
			{
				// The player's colour vision decides these (ColorVision): red against green is unreadable to many.
				case FactionAllianceLevel.Ally: return ColorVision.Friendly;
				case FactionAllianceLevel.Enemy: return ColorVision.Hostile;
				default: return ColorVision.Neutral;
			}
		}

		// ── Clearing ────────────────────────────────────────────────────────────

		/// <summary>
		/// Empties the window: no standings, no rows, no points, no selection, the search and tab back to their defaults.
		/// </summary>
		/// <remarks>
		/// Reached from quit-to-login and the local client stopping, neither of which rebuilds afterwards, and safe to call
		/// twice and with a torn-down tree: <see cref="OnDestroying"/> reaches it directly and again through the base class's
		/// character teardown.
		/// </remarks>
		public void ClearAll()
		{
			source = null;
			ownFaction = null;
			baselineFaction = null;
			universeSource = null;
			universe.Clear();
			indexOf.Clear();
			filtered.Clear();
			Array.Clear(tabCounts, 0, tabCounts.Length);
			listedCount = 0;
			selected = null;
			hovered = null;
			activeTab = TabAllied;
			search = string.Empty;
			searchField?.SetValueWithoutNotify(string.Empty);

			cloud?.ClearData();
			if (ledger != null)
			{
				ledger.itemsSource = filtered;
				ledger.Rebuild();
				selectionScratch.Clear();
				ledger.SetSelectionWithoutNotify(selectionScratch);
			}
			ShowEmptyState();
		}
	}
}
