using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Auth.Core;
using FishMMO.Logging;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit implementation of the character creation control. Provides race/gender/model/location
	/// selection and a name field, then broadcasts the creation request to the server.
	/// </summary>
	/// <remarks>
	/// The character being made stands in the login backdrop (<see cref="CharacterSelectPreview"/>) beside the panel, in
	/// what it will start in, and changes with every choice. Dragging over it turns it round.
	/// </remarks>
	public class UITKCharacterCreate : UITKControl
	{
		/// <summary>
		/// Full-screen forms are not windows: there is nowhere to drag them to.
		/// </summary>
		/// <remarks>See <see cref="UITKControl.CanDrag"/>, which defaults every
		/// <see cref="UITKPanelLayer.Window"/> panel to draggable.</remarks>
		protected override bool CanDrag => false;

		/// <summary>
		/// The name of the create-submit button in the UI.
		/// </summary>
		private const string CREATE_BUTTON_NAME = "create-submit-btn";
		/// <summary>
		/// The name of the quit-to-login button in the UI.
		/// </summary>
		private const string QUIT_LOGIN_BUTTON_NAME = "create-quit-login-btn";
		/// <summary>
		/// The name of the quit button in the UI.
		/// </summary>
		private const string QUIT_BUTTON_NAME = "create-quit-btn";
		/// <summary>
		/// The name of the character name TextField in the UI.
		/// </summary>
		private const string NAME_FIELD_NAME = "create-name";
		/// <summary>
		/// The name of the race DropdownField in the UI.
		/// </summary>
		private const string RACE_DROPDOWN_NAME = "create-race";
		/// <summary>
		/// The name of the gender DropdownField in the UI.
		/// </summary>
		private const string GENDER_DROPDOWN_NAME = "create-gender";
		/// <summary>
		/// The name of the model DropdownField in the UI.
		/// </summary>
		private const string MODEL_DROPDOWN_NAME = "create-model";
		/// <summary>
		/// The name of the location DropdownField in the UI.
		/// </summary>
		private const string LOCATION_DROPDOWN_NAME = "create-location";
		/// <summary>
		/// The name of the box that sends the new character straight to its starting location.
		/// </summary>
		private const string SKIP_TUTORIAL_NAME = "create-skip-tutorial";
		/// <summary>
		/// The name of the result Label in the UI.
		/// </summary>
		private const string RESULT_NAME = "create-result";
		/// <summary>
		/// The name of the open part of the screen, where the character stands.
		/// </summary>
		private const string STAGE_NAME = "create-stage";
		/// <summary>
		/// The name of the panel beside it.
		/// </summary>
		private const string PANEL_NAME = "create-panel";
		/// <summary>
		/// The name of the model dropdown's caption.
		/// </summary>
		private const string MODEL_LABEL_NAME = "create-model-label";
		/// <summary>
		/// The name of the element that holds the switches for what the character wears, and of its caption.
		/// </summary>
		private const string PIECES_NAME = "create-pieces", PIECES_LABEL_NAME = "create-pieces-label";
		/// <summary>
		/// The classes of one of those switches.
		/// </summary>
		private const string TOGGLE_CLASS = "fish-toggle", PIECE_CLASS = "create-piece";

		/// <summary>
		/// The names of the tabs and of the page each shows, in the same order.
		/// </summary>
		private static readonly string[] TabNames = { "create-tab-character", "create-tab-body", "create-tab-face" },
			PageNames = { "create-page-character", "create-page-body", "create-page-face" };
		/// <summary>
		/// The names of the buttons under the body's and the face's sliders, and of the element that holds them.
		/// </summary>
		private const string RANDOM_BUTTON_NAME = "create-random-btn", RESET_BUTTON_NAME = "create-reset-btn", LOOKS_BUTTONS_NAME = "create-looks-buttons";
		/// <summary>
		/// The classes of the tab shown, of a page not shown, and of a feature's slider.
		/// </summary>
		private const string TAB_ACTIVE_CLASS = "fish-tab--active", PAGE_HIDDEN_CLASS = "create-page--hidden", FEATURE_CLASS = "create-feature";

		/// <summary>The page of each tab.</summary>
		private const int CharacterPage = 0, BodyPage = 1, FacePage = 2;

		/// <summary>The features on the body's page, and on the face's, with what a player reads beside each.</summary>
		private static readonly (CharacterFeature Feature, string Label)[] BodyFeatures =
		{
			(CharacterFeature.Height, "Height"),
			(CharacterFeature.Weight, "Weight"),
			(CharacterFeature.Muscle, "Muscle"),
			(CharacterFeature.Skin, "Skin color"),
		}, FaceFeatures =
		{
			(CharacterFeature.FaceLength, "Face length"),
			(CharacterFeature.Brow, "Brow"),
			(CharacterFeature.Cheekbones, "Cheekbones"),
			(CharacterFeature.Cheeks, "Cheeks"),
			(CharacterFeature.NoseLength, "Nose length"),
			(CharacterFeature.NoseWidth, "Nose width"),
			(CharacterFeature.NoseBridge, "Nose bridge"),
			(CharacterFeature.Lips, "Lips"),
			(CharacterFeature.Jaw, "Jaw"),
			(CharacterFeature.Chin, "Chin"),
			(CharacterFeature.Ears, "Ears"),
		};

		/// <summary>How far the character turns for each point the pointer is dragged across it, degrees.</summary>
		private const float TurnPerPoint = 0.5f;

		/// <summary>The most of the screen's width taken to be covered by the panel, so a narrow window still shows somebody.</summary>
		private const float MostCovered = 0.6f;

		/// <summary>
		/// The name of the character being created.
		/// </summary>
		public string CharacterName = "";

		/// <summary>
		/// The selected race index.
		/// </summary>
		public int RaceIndex = -1;

		/// <summary>
		/// The genders offered, in the dropdown's order.
		/// </summary>
		private static readonly CharacterGender[] Genders = { CharacterGender.Male, CharacterGender.Female };

		/// <summary>
		/// The selected gender.
		/// </summary>
		public CharacterGender Gender = CharacterGender.Male;

		/// <summary>
		/// The selected model index, within the selected race's models for the selected gender.
		/// </summary>
		public int ModelIndex = -1;

		/// <summary>
		/// The body and face chosen. Kept when the race or gender changes.
		/// </summary>
		public CharacterFeatures Features;

		/// <summary>
		/// List of available race names for the dropdown.
		/// </summary>
		public List<string> InitialRaceNames = new List<string>();

		/// <summary>
		/// List of available model names for the dropdown.
		/// </summary>
		public List<string> InitialModelNames = new List<string>();

		/// <summary>
		/// List of available spawn location names for the dropdown.
		/// </summary>
		public List<string> InitialSpawnLocationNames = new List<string>();

		/// <summary>
		/// Cache containing details for world scenes and spawn positions.
		/// </summary>
		public WorldSceneDetailsCache WorldSceneDetailsCache = null;

		/// <summary>
		/// The selected spawn position index.
		/// </summary>
		public int SelectedSpawnPosition = -1;

		/// <summary>
		/// Maps race names to their template IDs.
		/// </summary>
		private Dictionary<string, int> raceNameMap = new Dictionary<string, int>();

		/// <summary>
		/// Maps race names to allowed spawn positions.
		/// </summary>
		private Dictionary<string, HashSet<string>> raceSpawnPositionMap = new Dictionary<string, HashSet<string>>();

		private TextField nameField;
		private DropdownField raceDropdown;
		private DropdownField genderDropdown;
		private DropdownField modelDropdown;
		private DropdownField locationDropdown;
		private Toggle skipTutorialToggle;
		private Button createButton;
		private Label resultLabel;
		private VisualElement stage;
		private VisualElement formPanel;
		private Label modelLabel;
		private VisualElement piecesPanel;
		private Label piecesLabel;
		private bool turning;
		private readonly Button[] tabs = new Button[TabNames.Length];
		private readonly VisualElement[] pages = new VisualElement[PageNames.Length];
		private VisualElement looksButtons;
		private readonly Dictionary<CharacterFeature, SliderInt> featureSliders = new Dictionary<CharacterFeature, SliderInt>();
		private int page = CharacterPage;
		private readonly System.Random random = new System.Random();

		/// <summary>The slots whose switch is there now, in their order.</summary>
		private readonly List<ItemSlot> pieceSlots = new List<ItemSlot>();
		/// <summary>The slots switched off. Only what is shown: the character starts with everything its race does.</summary>
		private readonly HashSet<ItemSlot> hiddenPieces = new HashSet<ItemSlot>();

		/// <summary>
		/// Resolves and caches visual elements and wires up callbacks.
		/// </summary>
		public override void OnStarting()
		{
			if (Root == null)
			{
				return;
			}

			nameField = Root.Q<TextField>(NAME_FIELD_NAME);
			raceDropdown = Root.Q<DropdownField>(RACE_DROPDOWN_NAME);
			genderDropdown = Root.Q<DropdownField>(GENDER_DROPDOWN_NAME);
			modelDropdown = Root.Q<DropdownField>(MODEL_DROPDOWN_NAME);
			locationDropdown = Root.Q<DropdownField>(LOCATION_DROPDOWN_NAME);
			skipTutorialToggle = Root.Q<Toggle>(SKIP_TUTORIAL_NAME);
			createButton = Root.Q<Button>(CREATE_BUTTON_NAME);
			resultLabel = Root.Q<Label>(RESULT_NAME);
			stage = Root.Q<VisualElement>(STAGE_NAME);
			formPanel = Root.Q<VisualElement>(PANEL_NAME);
			modelLabel = Root.Q<Label>(MODEL_LABEL_NAME);
			piecesPanel = Root.Q<VisualElement>(PIECES_NAME);
			piecesLabel = Root.Q<Label>(PIECES_LABEL_NAME);
			pieceSlots.Clear();
			BuildLooks();

			if (stage != null)
			{
				stage.RegisterCallback<PointerDownEvent>(OnStagePointerDown);
				stage.RegisterCallback<PointerMoveEvent>(OnStagePointerMove);
				stage.RegisterCallback<PointerUpEvent>(OnStagePointerUp);
				stage.RegisterCallback<PointerCaptureOutEvent>(evt => turning = false);
			}

			if (nameField != null)
			{
				nameField.RegisterValueChangedCallback((evt) =>
				{
					CharacterName = evt.newValue;
					// What was said was about the name as it was; a request on its way still says so.
					if (!replyGuard.IsPending)
					{
						SetResult(null);
					}
				});
			}
			if (raceDropdown != null)
			{
				raceDropdown.RegisterValueChangedCallback((evt) => OnRaceDropdownValueChanged());
			}
			if (genderDropdown != null)
			{
				genderDropdown.RegisterValueChangedCallback((evt) => OnGenderDropdownValueChanged());
			}
			if (modelDropdown != null)
			{
				modelDropdown.RegisterValueChangedCallback((evt) => OnModelDropdownValueChanged());
			}
			if (locationDropdown != null)
			{
				locationDropdown.RegisterValueChangedCallback((evt) => OnSpawnLocationDropdownValueChanged());
			}
			if (createButton != null)
			{
				createButton.clicked += OnClick_CreateCharacter;
			}

			/* Back, not quit-to-login. This button is labelled "Back" and sits beside a separate
			 * "Quit" — and Escape on this same screen has always gone to the character list, with
			 * a comment below saying that is what Back means here. The two disagreed: the button
			 * called Client.QuitToLogin(), which tears the whole session down, so a player who
			 * changed their mind about creating a character was logged out and landed back on the
			 * sign-in screen. They now share one handler, so they cannot drift apart again.
			 *
			 * This is the one place the UI Toolkit panels deliberately do NOT reproduce the UGUI
			 * behaviour: the old CharacterCreate "Back" button was wired to OnClick_QuitToLogin in
			 * the scene. Point this at OnClick_QuitToLogin to restore that exactly. */
			Button quitToLoginButton = Root.Q<Button>(QUIT_LOGIN_BUTTON_NAME);
			if (quitToLoginButton != null)
			{
				quitToLoginButton.clicked += OnClick_Back;
			}

			Button quitButton = Root.Q<Button>(QUIT_BUTTON_NAME);
			if (quitButton != null)
			{
				quitButton.clicked += OnClick_Quit;
			}

			// Enter creates, Escape goes back to the character list rather than to login — Back
			// on this screen means "I changed my mind about creating", not "log me out". Escape
			// and the Back button share OnClick_Back for exactly that reason.
			// Enter observes the same lock as the Create button it mirrors; see LoginKeys.Attach.
			LoginKeys.Attach(this, Root, OnClick_CreateCharacter, OnClick_Back, () => !replyGuard.IsPending);
			LoginKeys.SetTabOrder(Root, nameField, raceDropdown, genderDropdown, modelDropdown, locationDropdown, skipTutorialToggle, createButton, quitToLoginButton, quitButton);
		}

		/// <summary>Wires the tabs and makes the body's and the face's sliders.</summary>
		private void BuildLooks()
		{
			for (int i = 0; i < TabNames.Length; i++)
			{
				int at = i;
				pages[i] = Root.Q<VisualElement>(PageNames[i]);
				tabs[i] = Root.Q<Button>(TabNames[i]);
				if (tabs[i] != null)
				{
					tabs[i].clicked += () => ShowPage(at);
				}
			}
			looksButtons = Root.Q<VisualElement>(LOOKS_BUTTONS_NAME);
			featureSliders.Clear();
			AddSliders(pages[BodyPage], BodyFeatures);
			AddSliders(pages[FacePage], FaceFeatures);
			Button randomize = Root.Q<Button>(RANDOM_BUTTON_NAME);
			if (randomize != null)
			{
				randomize.clicked += () => SetPageFeatures(CharacterFeatures.Random(random.NextDouble));
			}
			Button reset = Root.Q<Button>(RESET_BUTTON_NAME);
			if (reset != null)
			{
				reset.clicked += () => SetPageFeatures(default);
			}
			ShowPage(page);
		}

		private void AddSliders(VisualElement holder, (CharacterFeature Feature, string Label)[] features)
		{
			if (holder == null)
			{
				return;
			}
			holder.Clear();
			foreach ((CharacterFeature feature, string label) in features)
			{
				var slider = new SliderInt(label, CharacterFeatures.Least(feature), CharacterFeatures.Most) { name = $"create-feature-{feature}" };
				slider.AddToClassList("fish-slider");
				slider.AddToClassList(FEATURE_CLASS);
				slider.SetValueWithoutNotify(Features[feature]);
				slider.RegisterValueChangedCallback(evt =>
				{
					Features[feature] = evt.newValue;
					UpdateModel();
				});
				holder.Add(slider);
				featureSliders[feature] = slider;
			}
		}

		/// <summary>Shows one tab's page. The face's brings the camera to the face, with the head bare.</summary>
		private void ShowPage(int shown)
		{
			page = shown;
			for (int i = 0; i < pages.Length; i++)
			{
				pages[i]?.EnableInClassList(PAGE_HIDDEN_CLASS, i != shown);
				tabs[i]?.EnableInClassList(TAB_ACTIVE_CLASS, i == shown);
			}
			looksButtons?.EnableInClassList(PAGE_HIDDEN_CLASS, shown == CharacterPage);
			HidePieces();
		}

		/// <summary>Takes the features on the page shown from <paramref name="from"/>, and leaves the other page's.</summary>
		private void SetPageFeatures(CharacterFeatures from)
		{
			foreach ((CharacterFeature feature, string _) in page == FacePage ? FaceFeatures : BodyFeatures)
			{
				Features[feature] = from[feature];
				if (featureSliders.TryGetValue(feature, out SliderInt slider))
				{
					slider.SetValueWithoutNotify(Features[feature]);
				}
			}
			UpdateModel();
		}

		/// <summary>
		/// Returns to the character list without tearing the session down. Bound to both the Back
		/// button and Escape.
		/// </summary>
		/// <remarks>
		/// Unlocking is not cosmetic here. Leaving while a creation was in flight left the reply
		/// guard armed, and the guard's expiry calls <see cref="UITKControl.Show"/> on this panel —
		/// so half a minute after the player had moved on, the character-create form reappeared
		/// over the character list, the world list, or the game itself.
		/// </remarks>
		public void OnClick_Back()
		{
			SetCreateButtonLocked(false);

			if (UIManager.TryGetTK("UICharacterSelect", out UITKCharacterSelect characterSelect))
			{
				Hide();
				characterSelect.Show();
				return;
			}

			// No character list panel; the login screen is the only other place to be.
			OnClick_QuitToLogin();
		}

		/// <summary>
		/// Subscribes to events and populates the dropdowns when the client is injected.
		/// </summary>
		public override void OnClientSet()
		{
			Client.NetworkManager.TransportManager.ConnectionLocalStateChanged += ClientManager_OnClientConnectionState;
			Client.NetworkManager.MessageManager.RegisterMessageHandler<CharacterCreateResultBroadcast>(OnClientCharacterCreateResultBroadcastReceived);

			PopulateDropdowns();
		}

		/// <summary>
		/// Re-populates the dropdowns after the visual tree was rebuilt.
		/// </summary>
		/// <remarks>
		/// This is half of the fix for a character-create screen that was inert on the first
		/// login. The scene sets <c>StartOpen: 0</c>, and when hiding disabled the document
		/// <c>TryStart</c> deferred <see cref="OnStarting"/> to the visual-tree retry coroutine.
		/// <c>UIManager.SetClient</c> then runs <see cref="OnClientSet"/> — which is where the
		/// population lived — while <c>raceDropdown</c>, <c>modelDropdown</c> and
		/// <c>locationDropdown</c> were all still null, and every access was guarded by a null
		/// check, so the whole thing silently did nothing. The player got three empty dropdowns and
		/// a Create button that could never satisfy its own preconditions.
		/// <para>
		/// Both hooks run it. This one runs once the tree exists (scene load, for this start-hidden
		/// panel) and again on a genuine tree replacement, but not on an ordinary show;
		/// <see cref="OnAfterShow"/> covers every open. Population is idempotent and selection is
		/// preserved by name, so running it from both costs a rebuild of three small lists.
		/// </para>
		/// <para>
		/// Reordering the one call in <c>UIManager.SetClient</c> would also have made the symptom
		/// go away, and would have left the panel just as dependent on the order two unrelated
		/// systems happen to initialise in — which is what produced the bug's nastiest property:
		/// quitting to login does <c>SetClient(null)</c> then <c>SetClient(client)</c>, by which
		/// time the tree exists, so it healed itself on the second login and presented as
		/// intermittent.
		/// </para>
		/// </remarks>
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			PopulateDropdowns();

			// The rebuilt tree carries the UXML's empty placeholder; put the message back.
			if (resultLabel != null)
			{
				resultLabel.text = this.pendingResult ?? string.Empty;
			}

			ReapplyCreateLock();
		}

		/// <inheritdoc cref="OnAfterStarting"/>
		protected override void OnAfterShow()
		{
			base.OnAfterShow();
			PopulateDropdowns();

			SetResult(null);
			ReapplyCreateLock();
			LoginKeys.FocusFirst(Root, nameField);
		}

		/// <summary>
		/// Puts the Create button back into the state the outstanding request implies.
		/// </summary>
		/// <remarks>
		/// <see cref="SetCreateButtonLocked"/> writes into a button that a tree replacement discards
		/// (every hide/show did, when hiding disabled the document), so the panel could come back offering Create while the creation it had
		/// already sent was still unanswered — and a second click creates a second character.
		/// Driven off the guard so the button cannot disagree with the wait it represents.
		/// </remarks>
		private void ReapplyCreateLock()
		{
			if (createButton != null)
			{
				createButton.SetEnabled(!replyGuard.IsPending);
			}
		}

		/// <summary>
		/// Builds the race/model/location caches and writes them into the dropdowns.
		/// </summary>
		/// <remarks>
		/// Idempotent and order-independent: safe to call before the client exists, before the
		/// visual tree exists, and any number of times afterwards.
		/// </remarks>
		private void PopulateDropdowns()
		{
			BuildTemplateCaches();
			ApplyRaceAndModelChoices();
			UpdateStartLocationDropdown();
		}

		/// <summary>
		/// True once <see cref="BuildTemplateCaches"/> has produced a usable set of races.
		/// </summary>
		private bool templateCachesBuilt;

		/// <summary>
		/// Reads the race templates into the name/model/spawn caches.
		/// </summary>
		/// <remarks>
		/// Needs the client, because a race is only offerable if its prefab is actually in
		/// the registered network prefabs (<c>PersistentPool.TryGetPrefab</c>): a race whose prefab the server will not spawn
		/// is a character the player can create and then never log in to.
		/// </remarks>
		private void BuildTemplateCaches()
		{
			if (this.templateCachesBuilt ||
				Client == null ||
				Client.NetworkManager == null ||
				WorldSceneDetailsCache == null ||
				WorldSceneDetailsCache.Scenes == null)
			{
				return;
			}

			raceNameMap.Clear();
			raceSpawnPositionMap.Clear();
			InitialRaceNames?.Clear();
			InitialModelNames?.Clear();

			Dictionary<int, RaceTemplate> raceTemplates = RaceTemplate.GetCache<RaceTemplate>();
			foreach (KeyValuePair<int, RaceTemplate> pair in raceTemplates)
			{
				// Naming-only races carry phonology for the name generator and nothing a player could pick.
				if (!pair.Value.Playable || pair.Value.Prefab == null)
				{
					continue;
				}
				IPlayerCharacter character = pair.Value.Prefab.GetComponent<IPlayerCharacter>();
				if (character == null)
				{
					continue;
				}
				// The prefab's own marker: a character sets its NetworkObject in Awake, which a prefab never runs.
				NetworkSystemObject networkObject = pair.Value.Prefab.GetComponent<NetworkSystemObject>();
				if (networkObject == null || !PersistentPool.TryGetPrefab(networkObject.PrefabBundleId, networkObject.PrefabId, out _))
				{
					continue;
				}

				string raceName = pair.Value.Name;
				if (raceNameMap.ContainsKey(raceName))
				{
					// Two templates claiming one name; the first wins rather than throwing.
					Log.Warning("UITKCharacterCreate", $"Duplicate race name '{raceName}'; ignoring the later template.");
					continue;
				}

				raceNameMap.Add(raceName, pair.Key);
				InitialRaceNames?.Add(raceName);

				foreach (CharacterGender gender in Genders)
				{
					if (pair.Value.GetSelectableModelCount(gender) < 1)
					{
						Log.Warning("UITKCharacterCreate", $"No {gender} model or placeholder exists for {pair.Value.name}");
					}
				}

				// Spawn positions this race is allowed to start at.
				if (!raceSpawnPositionMap.TryGetValue(raceName, out HashSet<string> spawners))
				{
					raceSpawnPositionMap.Add(raceName, spawners = new HashSet<string>());
				}

				foreach (WorldSceneDetails details in WorldSceneDetailsCache.Scenes.Values)
				{
					foreach (CharacterInitialSpawnPositionDetails initialSpawnPosition in details.InitialSpawnPositions.Values)
					{
						foreach (RaceTemplate raceTemplate in initialSpawnPosition.AllowedRaces)
						{
							if (raceName == raceTemplate.Name)
							{
								spawners.Add(initialSpawnPosition.SpawnerName);
							}
						}
					}
				}
			}

			// Only latch once there is something to offer, so a call that arrived before the
			// template cache was loaded does not permanently poison the panel.
			this.templateCachesBuilt = raceNameMap.Count > 0;
		}

		/// <summary>
		/// Writes the race and model choices into their dropdowns, preserving the current
		/// selection by name rather than by index.
		/// </summary>
		private void ApplyRaceAndModelChoices()
		{
			if (raceDropdown == null || raceNameMap.Count < 1)
			{
				return;
			}

			// Remember what was selected before the rebuild; indices are meaningless across one.
			string selectedRace = raceDropdown.index >= 0 && raceDropdown.index < raceDropdown.choices.Count
				? raceDropdown.choices[raceDropdown.index]
				: null;

			List<string> raceNames = new List<string>(raceNameMap.Keys);
			raceDropdown.choices = raceNames;

			int raceIndex = selectedRace != null ? raceNames.IndexOf(selectedRace) : -1;
			if (raceIndex < 0)
			{
				raceIndex = raceNames.Count > 0 ? 0 : -1;
			}
			raceDropdown.index = raceIndex;
			RaceIndex = raceIndex;

			ApplyGenderChoices();
			ApplyModelChoices();
		}

		/// <summary>
		/// Writes the genders into their dropdown, keeping the one selected.
		/// </summary>
		private void ApplyGenderChoices()
		{
			if (genderDropdown == null)
			{
				return;
			}
			var names = new List<string>(Genders.Length);
			foreach (CharacterGender gender in Genders)
			{
				names.Add(gender.ToString());
			}
			genderDropdown.choices = names;
			// Without notifying: the caller applies the model choices itself.
			genderDropdown.SetValueWithoutNotify(Gender.ToString());
		}

		/// <summary>
		/// The models the selected race offers the selected gender, one row each, so a row's position is the index the server is sent.
		/// </summary>
		/// <remarks>
		/// Numbered rather than named after the assets: an asset's name is not written for players, and is only known once
		/// the model has been loaded.
		/// </remarks>
		private List<string> SelectableModelNames()
		{
			var names = new List<string>();
			string raceName = SelectedRaceName();
			if (raceName == null || !raceNameMap.TryGetValue(raceName, out int raceTemplateID))
			{
				return names;
			}
			RaceTemplate raceTemplate = RaceTemplate.Get<RaceTemplate>(raceTemplateID);
			int count = raceTemplate == null ? 0 : raceTemplate.GetSelectableModelCount(Gender);
			for (int i = 0; i < count; ++i)
			{
				names.Add(count == 1 ? "Default" : $"Model {i + 1}");
			}
			return names;
		}

		/// <summary>
		/// Writes the models of the currently selected race and gender into the model dropdown.
		/// </summary>
		private void ApplyModelChoices()
		{
			if (modelDropdown == null)
			{
				return;
			}

			List<string> models = SelectableModelNames();

			string selectedModel = modelDropdown.index >= 0 && modelDropdown.index < modelDropdown.choices.Count
				? modelDropdown.choices[modelDropdown.index]
				: null;

			modelDropdown.choices = new List<string>(models);
			InitialModelNames?.Clear();
			if (InitialModelNames != null)
			{
				InitialModelNames.AddRange(models);
			}

			int modelIndex = selectedModel != null ? models.IndexOf(selectedModel) : -1;
			if (modelIndex < 0)
			{
				modelIndex = models.Count > 0 ? 0 : -1;
			}
			modelDropdown.index = modelIndex;
			ModelIndex = modelIndex;

			// Nothing to choose between: the row says nothing.
			DisplayStyle display = models.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
			modelDropdown.style.display = display;
			if (modelLabel != null)
			{
				modelLabel.style.display = display;
			}

			UpdateModel();
		}

		/// <summary>
		/// The race name currently selected in the dropdown, or null when there is none.
		/// </summary>
		private string SelectedRaceName()
		{
			if (raceDropdown == null ||
				raceDropdown.index < 0 ||
				raceDropdown.index >= raceDropdown.choices.Count)
			{
				return null;
			}
			return raceDropdown.choices[raceDropdown.index];
		}

		/// <summary>
		/// Unsubscribes from events when the client is cleared.
		/// </summary>
		public override void OnClientUnset()
		{
			Client.NetworkManager.TransportManager.ConnectionLocalStateChanged -= ClientManager_OnClientConnectionState;
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<CharacterCreateResultBroadcast>(OnClientCharacterCreateResultBroadcastReceived);
		}

		/// <summary>
		/// Handles client connection state changes. Hides the panel when disconnected.
		/// </summary>
		/// <param name="change">The connection state change.</param>
		private void ClientManager_OnClientConnectionState(ConnectionStateChange change)
		{
			if (change.NetworkRole != NetworkRole.Client) return;
			if (change.Connection.LocalState == LocalConnectionState.Disconnected)
			{
				/* Disarm before hiding. The connection is gone, so the create request this guard
				 * was waiting on can never be answered — and an armed guard that expires calls
				 * Show() on this panel, putting a dead character-create form back on top of the
				 * login screen the teardown had just restored. */
				SetCreateButtonLocked(false);

				Hide();
			}
		}

		/// <summary>
		/// Handles the character creation result broadcast, updates the UI and shows the select panel on success.
		/// </summary>
		/// <param name="context">Where the message came from and which channel carried it.</param>
		/// <param name="msg">The broadcast message for character creation result.</param>
		private void OnClientCharacterCreateResultBroadcastReceived(in MessageContext context, CharacterCreateResultBroadcast msg)
		{
			SetCreateButtonLocked(false);
			if (msg.Result == CharacterCreateResult.Success)
			{
				// The form persists while hidden; the name just taken must not be offered next time.
				ClearName();
				Hide();
				if (UIManager.TryGetTK("UICharacterSelect", out UITKCharacterSelect characterSelect))
				{
					characterSelect.Show();
				}
			}
			else
			{
				SetResult(DescribeCreateResult(msg.Result));
			}
		}

		/// <summary>
		/// Updates the race index and resets the model index when the race selection changes.
		/// </summary>
		public void OnRaceDropdownValueChanged()
		{
			RaceIndex = raceDropdown != null ? raceDropdown.index : -1;

			/* The model list belongs to the race. It used to be a single flat list built by
			 * appending every race's models in turn, so choosing the second race left the first
			 * race's models on screen and the index this panel sent to the server addressed a
			 * model the chosen race does not have. */
			ApplyModelChoices();

			UpdateStartLocationDropdown();
		}

		/// <summary>
		/// Updates the gender, and offers that gender's models, when the gender selection changes.
		/// </summary>
		public void OnGenderDropdownValueChanged()
		{
			int index = genderDropdown != null ? genderDropdown.index : -1;
			if (index < 0 || index >= Genders.Length)
			{
				return;
			}
			Gender = Genders[index];
			ApplyModelChoices();
		}

		/// <summary>
		/// Updates the model index when the model selection changes.
		/// </summary>
		public void OnModelDropdownValueChanged()
		{
			ModelIndex = modelDropdown != null ? modelDropdown.index : 0;

			UpdateModel();
		}

		/// <summary>
		/// Stands the character as chosen so far beside the panel, dressed as it will start.
		/// </summary>
		private void UpdateModel()
		{
			CharacterSelectPreview preview = CharacterSelectPreview.Current;
			string raceName = SelectedRaceName();
			if (!Visible || preview == null || raceName == null || ModelIndex < 0 || !raceNameMap.TryGetValue(raceName, out int raceTemplateID))
			{
				return;
			}
			RaceTemplate race = RaceTemplate.Get<RaceTemplate>(raceTemplateID);
			if (race == null)
			{
				return;
			}
			List<EquippedItemEntry> outfit = race.StartingOutfit();
			BuildPieceToggles(outfit);
			if (featureSliders.TryGetValue(CharacterFeature.Skin, out SliderInt skin))
			{
				skin.style.display = race.HasSkinTones ? DisplayStyle.Flex : DisplayStyle.None;
			}
			preview.ShowStandIn(new CharacterDetails
			{
				CharacterName = "New character",
				RaceTemplateID = raceTemplateID,
				Gender = Gender,
				ModelIndex = ModelIndex,
				Features = Features,
				EquippedItems = outfit,
			}, outlined: false);
			HidePieces();
		}

		/// <summary>
		/// A switch for each slot <paramref name="outfit"/> fills. One switched off stays off when another race or gender
		/// is chosen, so the same part of each can be compared. None for a light: it is put away until it is lit.
		/// </summary>
		private void BuildPieceToggles(List<EquippedItemEntry> outfit)
		{
			if (piecesPanel == null)
			{
				return;
			}
			var slots = new List<ItemSlot>();
			foreach (EquippedItemEntry entry in outfit)
			{
				if (entry.Slot != ItemSlot.LightSource && !slots.Contains(entry.Slot))
				{
					slots.Add(entry.Slot);
				}
			}
			slots.Sort();
			bool same = slots.Count == pieceSlots.Count;
			for (int i = 0; same && i < slots.Count; i++)
			{
				same = slots[i] == pieceSlots[i];
			}
			if (same)
			{
				return;
			}
			pieceSlots.Clear();
			pieceSlots.AddRange(slots);
			piecesPanel.Clear();
			foreach (ItemSlot slot in slots)
			{
				var toggle = new Toggle { name = $"create-piece-{slot}", text = PieceName(slot), value = !hiddenPieces.Contains(slot) };
				toggle.AddToClassList(TOGGLE_CLASS);
				toggle.AddToClassList(PIECE_CLASS);
				toggle.RegisterValueChangedCallback(evt => ShowPiece(slot, evt.newValue));
				piecesPanel.Add(toggle);
			}
			if (piecesLabel != null)
			{
				piecesLabel.style.display = slots.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
			}
		}

		private void ShowPiece(ItemSlot slot, bool shown)
		{
			if (shown)
			{
				hiddenPieces.Remove(slot);
			}
			else
			{
				hiddenPieces.Add(slot);
			}
			HidePieces();
		}

		/// <summary>Leaves out the pieces switched off, and on the face's page whatever is on the head.</summary>
		private void HidePieces()
		{
			CharacterSelectPreview preview = CharacterSelectPreview.Current;
			if (!Visible || preview == null || !preview.HasStandIn)
			{
				return;
			}
			preview.CloseUp = page == FacePage;
			var hidden = new HashSet<ItemSlot>(hiddenPieces);
			if (preview.CloseUp)
			{
				hidden.Add(ItemSlot.Head);
			}
			preview.HidePieces(hidden);
		}

		/// <summary>What a slot is called on its switch.</summary>
		private static string PieceName(ItemSlot slot)
		{
			switch (slot)
			{
				case ItemSlot.Primary:
					return "Weapon";
				case ItemSlot.Secondary:
					return "Off hand";
				default:
					return slot.ToString();
			}
		}

		/// <summary>Keeps the character beside the panel and the camera on it.</summary>
		private void FrameModel()
		{
			CharacterSelectPreview preview = CharacterSelectPreview.Current;
			Camera camera = Camera.main;
			if (preview == null || camera == null)
			{
				return;
			}
			// The account's list can arrive while this screen is up, and stands its characters here.
			if (!preview.HasStandIn)
			{
				UpdateModel();
			}
			if (formPanel != null && Root != null && Root.worldBound.width > 1f)
			{
				float covered = (Root.worldBound.xMax - formPanel.worldBound.xMin) / Root.worldBound.width;
				preview.CoveredRight = float.IsNaN(covered) ? 0f : Mathf.Clamp(covered, 0f, MostCovered);
			}
			preview.Frame(camera, Time.deltaTime);
		}

		private void OnStagePointerDown(PointerDownEvent evt)
		{
			turning = true;
			stage.CapturePointer(evt.pointerId);
		}

		private void OnStagePointerMove(PointerMoveEvent evt)
		{
			if (turning && CharacterSelectPreview.Current != null)
			{
				// It faces the viewer: its near side follows the pointer.
				CharacterSelectPreview.Current.Turn(-evt.deltaPosition.x * TurnPerPoint);
			}
		}

		private void OnStagePointerUp(PointerUpEvent evt)
		{
			turning = false;
			stage.ReleasePointer(evt.pointerId);
		}

		/// <summary>
		/// Updates the start location dropdown based on the selected race.
		/// </summary>
		private void UpdateStartLocationDropdown()
		{
			if (locationDropdown == null || InitialSpawnLocationNames == null)
			{
				return;
			}

			string raceName = SelectedRaceName();
			if (raceName == null)
			{
				return;
			}

			// Remember the selection by name; the index means nothing across a rebuild.
			string selectedSpawner = locationDropdown.index >= 0 && locationDropdown.index < InitialSpawnLocationNames.Count
				? InitialSpawnLocationNames[locationDropdown.index]
				: null;

			InitialSpawnLocationNames.Clear();

			// Find all spawn locations that allow the currently selected race.
			if (raceSpawnPositionMap.TryGetValue(raceName, out HashSet<string> spawners))
			{
				foreach (string spawner in spawners)
				{
					InitialSpawnLocationNames.Add(spawner);
				}
			}

			locationDropdown.choices = PlaceNames(InitialSpawnLocationNames);

			int spawnIndex = selectedSpawner != null ? InitialSpawnLocationNames.IndexOf(selectedSpawner) : -1;
			if (spawnIndex < 0)
			{
				spawnIndex = InitialSpawnLocationNames.Count > 0 ? 0 : -1;
			}
			SelectedSpawnPosition = spawnIndex;
			locationDropdown.index = spawnIndex;
			skipTutorialToggle?.EnableInClassList(PAGE_HIDDEN_CLASS,
				OffersTutorial == null || !raceNameMap.TryGetValue(raceName, out int race) || !OffersTutorial(race));
		}

		/// <summary>
		/// Whether a race (by template ID) has a tutorial to skip, answered by the module that brings tutorials. Without one
		/// the box is not shown.
		/// </summary>
		public static System.Func<int, bool> OffersTutorial;

		/// <summary>What a cut names a site's respawn point: the site's name, this, and the site's number.</summary>
		private static readonly System.Text.RegularExpressions.Regex RespawnPointSuffix =
			new System.Text.RegularExpressions.Regex(@"( Respawn)?( \[[0-9a-fA-F]+\])?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

		/// <summary>
		/// The spawners' names as a player reads them, in the same order: the place alone ("Ungate" for
		/// "Ungate Respawn [7c14b111]"), numbered where two places share a name. The server is still sent the spawner's own.
		/// </summary>
		public static List<string> PlaceNames(IReadOnlyList<string> spawners)
		{
			var names = new List<string>(spawners.Count);
			foreach (string spawner in spawners)
			{
				string place = RespawnPointSuffix.Replace(spawner, string.Empty, 1).Trim();
				if (place.Length == 0)
				{
					place = spawner;
				}
				string name = place;
				for (int n = 2; names.Contains(name); n++)
				{
					name = $"{place} ({n})";
				}
				names.Add(name);
			}
			return names;
		}

		/// <summary>
		/// Updates the selected spawn position when the location selection changes.
		/// </summary>
		public void OnSpawnLocationDropdownValueChanged()
		{
			SelectedSpawnPosition = locationDropdown != null ? locationDropdown.index : -1;
		}

		/// <summary>
		/// Validates input and broadcasts the character creation request.
		/// </summary>
		public void OnClick_CreateCharacter()
		{
			/* Every precondition reports. This method used to be one big `if` with no `else` and
			 * a `foreach` that could fall off the end, so eight distinct reasons for refusing —
			 * a disconnected client, an unusable name, a race with no models, a race with no
			 * spawn point, an unloaded scene cache — all presented identically as a button that
			 * did nothing at all when clicked. */
			if (Client == null || !Client.IsConnectionReady())
			{
				SetResult("Not connected to the login server.");
				return;
			}

			if (!Authentication.IsAllowedCharacterName(CharacterName))
			{
				/* The rule quoted here was wrong in both directions — the maximum is 24, not 32,
				 * and single interior spaces are allowed, so a player typing "Aragorn of Arnor"
				 * was told letters only while a 30-character name was refused by a screen that had
				 * just said 32 was fine. Authentication owns the constraint and builds the
				 * sentence from the same constants the validator uses, so the two cannot drift
				 * apart again. */
				SetResult(string.IsNullOrWhiteSpace(CharacterName)
					? "Please enter a character name."
					: Authentication.InvalidCharacterNameError);
				return;
			}

			if (WorldSceneDetailsCache == null || WorldSceneDetailsCache.Scenes == null)
			{
				SetResult("The world data is still loading. Please try again in a moment.");
				return;
			}

			string raceName = SelectedRaceName();
			if (raceName == null || RaceIndex < 0)
			{
				SetResult("Please choose a race.");
				return;
			}

			if (ModelIndex < 0)
			{
				SetResult("Please choose a model.");
				return;
			}

			if (SelectedSpawnPosition < 0 ||
				InitialSpawnLocationNames == null ||
				SelectedSpawnPosition >= InitialSpawnLocationNames.Count)
			{
				SetResult("Please choose a starting location.");
				return;
			}

			if (!raceNameMap.TryGetValue(raceName, out int raceTemplateID))
			{
				SetResult("That race is not available on this server.");
				return;
			}

			string spawnerName = InitialSpawnLocationNames[SelectedSpawnPosition];

			foreach (WorldSceneDetails details in WorldSceneDetailsCache.Scenes.Values)
			{
				if (!details.InitialSpawnPositions.TryGetValue(spawnerName, out CharacterInitialSpawnPositionDetails spawnPosition))
				{
					continue;
				}

				SetResult("Creating character...");

				// Create character.
				Client.Broadcast(new CharacterCreateBroadcast()
				{
					CharacterName = CharacterName,
					RaceTemplateID = raceTemplateID,
					Gender = Gender,
					ModelIndex = ModelIndex,
					Features = Features,
					SceneName = spawnPosition.SceneName,
					SpawnerName = spawnPosition.SpawnerName,
					SkipTutorial = skipTutorialToggle != null && skipTutorialToggle.value,
				}, Channel.Reliable);
				SetCreateButtonLocked(true);
				return;
			}

			// The spawner is in this panel's own list but in none of the loaded scenes, which
			// means the scene cache and the spawn map disagree. Nothing the player can do.
			SetResult($"{locationDropdown?.value ?? "That starting location"} is not available. Please choose another.");
			Log.Warning("UITKCharacterCreate", $"Spawner '{spawnerName}' was offered but exists in no loaded WorldSceneDetails.");
		}

		/// <summary>
		/// Writes the result line, holding the text across tree rebuilds.
		/// </summary>
		/// <remarks>
		/// Held as state as well as written, because a replaced tree (every show, when hiding
		/// disabled the document) would lose it and this label is the only feedback the screen has.
		/// See <see cref="UITKControl.OnAfterShow"/>.
		/// </remarks>
		/// <param name="text">The message, or null to clear the line.</param>
		private void SetResult(string text)
		{
			this.pendingResult = text;

			if (resultLabel != null)
			{
				resultLabel.text = text ?? string.Empty;
			}
		}

		/// <summary>The result message this panel wants displayed, held across tree rebuilds.</summary>
		private string pendingResult;

		/// <summary>
		/// Turns a server refusal into a sentence.
		/// </summary>
		/// <remarks>
		/// The label used to show <c>msg.Result.ToString()</c>, i.e. the raw enum member name —
		/// "CharacterNameTaken", "InvalidSpawn" — which tells a player what happened only if they
		/// happen to have read the source.
		/// </remarks>
		/// <param name="result">The server's refusal.</param>
		/// <returns>A message for the result line.</returns>
		private static string DescribeCreateResult(CharacterCreateResult result)
		{
			switch (result)
			{
				case CharacterCreateResult.TooMany:
					return "You already have the maximum number of characters on this account.";
				case CharacterCreateResult.InvalidCharacterName:
					// The shared rule, for the same reason as in OnClick_CreateCharacter.
					return Authentication.InvalidCharacterNameError;
				case CharacterCreateResult.CharacterNameTaken:
					return "That name is already taken. Please choose another.";
				case CharacterCreateResult.InvalidSpawn:
					return "That starting location is not available. Please choose another.";
				case CharacterCreateResult.Error:
					return "The server could not create the character. Please try again.";
				case CharacterCreateResult.Success:
				default:
					return string.Empty;
			}
		}

		/// <summary>
		/// Unlocks the create button and clears the name when quitting to login.
		/// </summary>
		/// <remarks>
		/// The name field persists with the tree, and the next login may be another account.
		/// </remarks>
		public override void OnQuitToLogin()
		{
			base.OnQuitToLogin();

			SetCreateButtonLocked(false);
			ClearName();
		}

		/// <summary>
		/// Empties the name field and the name it feeds.
		/// </summary>
		private void ClearName()
		{
			CharacterName = string.Empty;
			nameField?.SetValueWithoutNotify(string.Empty);
		}

		/// <summary>
		/// Returns to the login screen.
		/// </summary>
		public void OnClick_QuitToLogin()
		{
			// We should go back to login.
			Client.QuitToLogin();
		}

		/// <summary>
		/// Quits the client application.
		/// </summary>
		public void OnClick_Quit()
		{
			Client.Quit();
		}


		/// <summary>
		/// Guards the control this panel disables while a server reply is outstanding.
		/// </summary>
		/// <remarks>See <see cref="PendingReplyGuard"/>.</remarks>
		private readonly PendingReplyGuard replyGuard = new PendingReplyGuard();

		/// <inheritdoc/>
		protected override void OnTick()
		{
			base.OnTick();

			// Login-flow notices are refused while another dialog is up; see LoginNotice.
			LoginNotice.Pump();

			if (Visible)
			{
				FrameModel();
			}

			if (replyGuard.HasExpired())
			{
				SetCreateButtonLocked(false);

				/* Show as well as say. This panel hides itself on Stopped, and the create result
				 * is the only thing that ever brings it back — so a timeout that only wrote a
				 * label wrote it into a panel that may not be on screen. */
				Show();
				SetResult("The server did not respond. Please try again.");
			}
		}

		/// <summary>
		/// Sets the locked state of the create button.
		/// </summary>
		/// <param name="locked">True to lock (disable) the button, false to unlock.</param>
		private void SetCreateButtonLocked(bool locked)
		{
			// Locking means a request is outstanding; unlocking means it is not.
			// See PendingReplyGuard for why the wait needs a deadline.
			if (locked) { replyGuard.Begin(); } else { replyGuard.Clear(); }

			if (createButton != null)
			{
				createButton.SetEnabled(!locked);
			}
		}
	}
}
