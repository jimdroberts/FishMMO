using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Logging;

namespace FishMMO.Client
{
	/// <summary>
	/// The client's settings panel: six tabs — Display, Graphics, Audio, Gameplay, Key Bindings and UI —
	/// each built in code and bound directly to <see cref="Configuration.GlobalSettings"/> through
	/// <see cref="ClientSettings"/>.
	/// </summary>
	/// <remarks>
	/// <para><b>Controls are generated, not authored.</b> Every row that belongs to a list — audio
	/// channels, gameplay toggles, theme colours, key bindings — is built from the table that
	/// defines it rather than laid out in the UXML. A configuration key cannot then be lost by
	/// editing a scene, which is how all five gameplay toggles were lost once already.</para>
	///
	/// <para><b>The panel applies nothing at start-up.</b> It used to be the only code that applied
	/// VSync, brightness and the frame-rate cap — from its own <c>OnStarting</c>, which then did not
	/// run until the panel was first opened, and the panel ships closed. A player who capped their
	/// frame rate got the bootstrap default every session until they visited the menu. Those
	/// settings are now applied by <see cref="ClientSettingsBootstrap"/> during boot, and this
	/// panel only reads them back to position its controls and writes them when the player changes
	/// one.</para>
	///
	/// <para><b>Display settings are staged, not live.</b> Every other setting here can be undone
	/// by the control that set it. A display mode cannot: pick one the monitor will not show and
	/// the player cannot see the panel that would put it back. So the three display dropdowns write
	/// to a pending selection, Apply commits it, and Apply arms a countdown that restores the
	/// previous mode unless the player presses Keep. Nothing is written to the configuration file
	/// until Keep, so a mode that blacked out the screen is not still there after a restart — and
	/// closing the panel while a mode is unconfirmed puts the old one back immediately rather than
	/// leaving the player waiting out a countdown with no prompt on screen.</para>
	///
	/// <para><b>Writes to disk are debounced.</b> <see cref="Configuration.Save"/> serialises and
	/// rewrites the whole file; a slider bound straight to it rewrites the file once per frame for
	/// as long as it is held. Every write here goes through <see cref="ClientSettings"/>, which
	/// coalesces them, and the panel flushes on close.</para>
	/// </remarks>
	public class UITKOptions : UITKControl
	{
		/// <summary>Draw order tier for this panel. See <see cref="UITKPanelLayer"/>.</summary>
		protected override UITKPanelLayer Layer => UITKPanelLayer.Settings;

		/// <summary>The panel's tabs, in the order they appear.</summary>
		private enum OptionsTab
		{
			/// <summary>Resolution, refresh rate, fullscreen, frame rate, VSync, brightness.</summary>
			Display = 0,
			/// <summary>Quality preset, filtering, antialiasing, world detail, sky, weather and ambient life.</summary>
			Graphics = 1,
			/// <summary>Per-channel volumes and audio behaviour.</summary>
			Audio = 2,
			/// <summary>What the game does and accepts, the camera, and the crosshair.</summary>
			Gameplay = 3,
			/// <summary>Every rebindable binding in the Player action map.</summary>
			Controls = 4,
			/// <summary>Window layout, combat text, world labels, nameplates, chat, colours and shareable profiles.</summary>
			Interface = 5,
		}

		// ── Element names ───────────────────────────────────────────

		/// <summary>Names of the tab buttons, indexed by <see cref="OptionsTab"/>.</summary>
		private static readonly string[] TabButtonNames =
		{
			"options-tab-display",
			"options-tab-graphics",
			"options-tab-audio",
			"options-tab-gameplay",
			"options-tab-controls",
			"options-tab-interface",
		};

		/// <summary>Names of the tab pages, indexed by <see cref="OptionsTab"/>.</summary>
		private static readonly string[] TabPageNames =
		{
			"options-page-display",
			"options-page-graphics",
			"options-page-audio",
			"options-page-gameplay",
			"options-page-controls",
			"options-page-interface",
		};

		/// <summary>USS class that removes a tab page from layout.</summary>
		private const string PAGE_HIDDEN_CLASS = "options-page--hidden";
		/// <summary>USS class marking the selected tab.</summary>
		private const string TAB_ACTIVE_CLASS = "fish-tab--active";

		private const string VSYNC_TOGGLE_NAME = "vsync-toggle";
		private const string BRIGHTNESS_SLIDER_NAME = "brightness-slider";
		private const string BRIGHTNESS_VALUE_NAME = "brightness-value";
		private const string LOOK_SENSITIVITY_SLIDER_NAME = "look-sensitivity-slider";
		private const string CAMERA_STYLE_DROPDOWN_NAME = "camera-style-dropdown";
		private const string CAMERA_INVERT_X_NAME = "camera-invert-x-toggle";
		private const string CAMERA_INVERT_Y_NAME = "camera-invert-y-toggle";
		private const string CAMERA_FOV_SLIDER_NAME = "camera-fov-slider";
		private const string CAMERA_FOV_VALUE_NAME = "camera-fov-value";
		private const string CAMERA_MAX_ZOOM_SLIDER_NAME = "camera-max-zoom-slider";
		private const string CAMERA_MAX_ZOOM_VALUE_NAME = "camera-max-zoom-value";
		private const string CAMERA_ZOOM_STEP_SLIDER_NAME = "camera-zoom-step-slider";
		private const string CAMERA_ZOOM_STEP_VALUE_NAME = "camera-zoom-step-value";
		private const string SHOULDER_SIDE_DROPDOWN_NAME = "shoulder-side-dropdown";
		private const string LIGHT_HAND_DROPDOWN_NAME = "light-hand-dropdown";
		private const string SHOULDER_OFFSET_SLIDER_NAME = "shoulder-offset-slider";
		private const string SHOULDER_OFFSET_VALUE_NAME = "shoulder-offset-value";
		private const string SHOULDER_HEIGHT_SLIDER_NAME = "shoulder-height-slider";
		private const string SHOULDER_HEIGHT_VALUE_NAME = "shoulder-height-value";
		private const string SHOULDER_MAX_ZOOM_SLIDER_NAME = "shoulder-max-zoom-slider";
		private const string SHOULDER_MAX_ZOOM_VALUE_NAME = "shoulder-max-zoom-value";
		private const string RESET_CAMERA_NAME = "options-reset-camera-btn";
		private const string RESOLUTION_DROPDOWN_NAME = "resolution-dropdown";
		private const string REFRESHRATE_DROPDOWN_NAME = "refreshrate-dropdown";
		private const string FULLSCREEN_DROPDOWN_NAME = "fullscreen-dropdown";
		private const string QUALITY_DROPDOWN_NAME = "quality-dropdown";
		private const string ANISOTROPIC_DROPDOWN_NAME = "anisotropic-dropdown";
		private const string ANTIALIASING_DROPDOWN_NAME = "antialiasing-dropdown";
		private const string MSAA_DROPDOWN_NAME = "msaa-dropdown";
		private const string GRASS_DISTANCE_SLIDER_NAME = "grass-distance-slider";
		private const string GRASS_DISTANCE_VALUE_NAME = "grass-distance-value";
		private const string CLOUDS_TOGGLE_NAME = "clouds-toggle";
		private const string CLOUD_BLUR_SLIDER_NAME = "cloud-blur-slider";
		private const string CLOUD_BLUR_VALUE_NAME = "cloud-blur-value";
		private const string FRAMERATE_DROPDOWN_NAME = "framerate-dropdown";
		private const string GRAPHICS_HINT_NAME = "options-graphics-hint";
		private const string CLOSE_BUTTON_NAME = "options-close-btn";
		private const string AUDIO_LIST_NAME = "options-audio-list";
		private const string AUDIO_MUTE_TOGGLE_NAME = "audio-mute-unfocused-toggle";
		private const string RESET_AUDIO_NAME = "options-reset-audio-btn";
		private const string GAMEPLAY_LIST_NAME = "options-gameplay-list";
		private const string COMBAT_TEXT_LIST_NAME = "options-combattext-list";
		private const string CROSSHAIR_ENABLED_NAME = "crosshair-enabled-toggle";
		private const string CROSSHAIR_STYLE_NAME = "crosshair-style-dropdown";
		private const string CROSSHAIR_SIZE_SLIDER_NAME = "crosshair-size-slider";
		private const string CROSSHAIR_SIZE_VALUE_NAME = "crosshair-size-value";
		private const string CROSSHAIR_OPACITY_SLIDER_NAME = "crosshair-opacity-slider";
		private const string CROSSHAIR_OPACITY_VALUE_NAME = "crosshair-opacity-value";
		private const string WORLDLABEL_SCALE_SLIDER_NAME = "worldlabel-scale-slider";
		private const string WORLDLABEL_SCALE_VALUE_NAME = "worldlabel-scale-value";
		private const string WORLDLABEL_OPACITY_SLIDER_NAME = "worldlabel-opacity-slider";
		private const string WORLDLABEL_OPACITY_VALUE_NAME = "worldlabel-opacity-value";
		private const string WORLDLABEL_DISTANCE_SLIDER_NAME = "worldlabel-distance-slider";
		private const string WORLDLABEL_DISTANCE_VALUE_NAME = "worldlabel-distance-value";
		private const string WORLDLABEL_MAX_SLIDER_NAME = "worldlabel-max-slider";
		private const string WORLDLABEL_MAX_VALUE_NAME = "worldlabel-max-value";
		private const string WORLDLABEL_OCCLUDE_NAME = "worldlabel-occlude-toggle";
		private const string WORLDLABEL_NPC_RANGE_SLIDER_NAME = "worldlabel-npc-range-slider";
		private const string WORLDLABEL_NPC_RANGE_VALUE_NAME = "worldlabel-npc-range-value";
		private const string WORLDLABEL_PLAYER_RANGE_SLIDER_NAME = "worldlabel-player-range-slider";
		private const string WORLDLABEL_PLAYER_RANGE_VALUE_NAME = "worldlabel-player-range-value";
		private const string WORLDLABEL_SHOW_OWN_NAME = "worldlabel-show-own-toggle";
		private const string NAMEPLATE_SCALE_SLIDER_NAME = "nameplate-scale-slider";
		private const string NAMEPLATE_SCALE_VALUE_NAME = "nameplate-scale-value";
		private const string NAMEPLATE_OPACITY_SLIDER_NAME = "nameplate-opacity-slider";
		private const string NAMEPLATE_OPACITY_VALUE_NAME = "nameplate-opacity-value";
		private const string NAMEPLATE_BACKGROUND_SLIDER_NAME = "nameplate-background-slider";
		private const string NAMEPLATE_BACKGROUND_VALUE_NAME = "nameplate-background-value";
		private const string NAMEPLATE_MAX_SLIDER_NAME = "nameplate-max-slider";
		private const string NAMEPLATE_MAX_VALUE_NAME = "nameplate-max-value";
		private const string NAMEPLATE_SHOW_GUILD_NAME = "nameplate-show-guild-toggle";
		private const string NAMEPLATE_SHOW_TITLES_NAME = "nameplate-show-titles-toggle";
		private const string NAMEPLATE_SHOW_ICONS_NAME = "nameplate-show-icons-toggle";
		private const string COLOR_LIST_NAME = "options-color-list";
		private const string RESET_COLORS_NAME = "options-reset-colors-btn";
		private const string CONTROLS_LIST_NAME = "options-controls-list";
		private const string CONTROLS_STATUS_NAME = "options-controls-status";
		private const string RESET_CONTROLS_NAME = "options-reset-controls-btn";
		private const string SCREEN_APPLY_NAME = "options-screen-apply-btn";
		private const string SCREEN_REVERT_NAME = "options-screen-revert-btn";
		private const string SCREEN_KEEP_NAME = "options-screen-keep-btn";
		private const string SCREEN_STATUS_NAME = "options-screen-status";
		private const string SNAP_SLIDER_NAME = "ui-snap-slider";
		private const string SNAP_VALUE_NAME = "ui-snap-value";
		private const string UI_SCALE_SLIDER_NAME = "ui-scale-slider";
		private const string UI_SCALE_VALUE_NAME = "ui-scale-value";
		private const string CHAT_FONT_SLIDER_NAME = "chat-font-slider";
		private const string COLOR_VISION_DROPDOWN_NAME = "colorvision-dropdown";
		private const string COLOR_FILTER_TOGGLE_NAME = "colorfilter-toggle";
		private const string COLOR_FILTER_STRENGTH_SLIDER_NAME = "colorfilter-strength-slider";
		private const string COLOR_FILTER_STRENGTH_VALUE_NAME = "colorfilter-strength-value";
		private const string CHAT_FONT_VALUE_NAME = "chat-font-value";
		private const string CHAT_TIMESTAMPS_NAME = "chat-timestamps-toggle";
		private const string CHAT_TIMESTAMP_FORMAT_NAME = "chat-timestamp-format-dropdown";
		private const string CHAT_CHANNEL_TAGS_NAME = "chat-channel-tags-toggle";
		private const string CHAT_GROUP_NAME = "chat-group-toggle";
		private const string MAP_WORLD_NPC_NAMES_NAME = "map-world-npc-names-toggle";
		private const string MAP_WORLD_NPC_TITLES_NAME = "map-world-npc-titles-toggle";
		private const string MAP_MINIMAP_NPC_NAMES_NAME = "map-minimap-npc-names-toggle";
		private const string MAP_MINIMAP_NPC_TITLES_NAME = "map-minimap-npc-titles-toggle";
		private const string NETSTATS_ENABLED_NAME = "netstats-enabled-toggle";
		private const string NETSTATS_GRAPH_NAME = "netstats-graph-toggle";
		private const string HOTBAR_SECTION_NAME = "options-hotbar-section";
		private const string HOTBAR_LAYOUT_NAME = "hotbar-layout-dropdown";
		private const string RESET_LAYOUT_NAME = "options-reset-layout-btn";
		private const string PROFILE_DROPDOWN_NAME = "ui-profile-dropdown";
		private const string PROFILE_LOAD_NAME = "ui-profile-load-btn";
		private const string PROFILE_SAVE_NAME = "ui-profile-save-btn";
		private const string PROFILE_DELETE_NAME = "ui-profile-delete-btn";
		private const string PROFILE_STATUS_NAME = "ui-profile-status";
		private const string PROFILE_PATH_NAME = "ui-profile-path";

		// ── Timings ─────────────────────────────────────────────────

		/// <summary>Seconds of quiet before a pending theme reload is applied.</summary>
		/// <remarks>
		/// Much shorter than the configuration write debounce. A theme reload is visible, so it has
		/// to keep up with the colour picker to be usable; it just must not run on every one of the
		/// sixty change callbacks a second a dragged slider produces.
		/// </remarks>
		private const float ThemeDebounceSeconds = 0.12f;

		/// <summary>Seconds before an applied display mode is put back automatically.</summary>
		/// <remarks>
		/// Long enough to read the prompt and reach the mouse, short enough that a player staring
		/// at a black screen is not doing so for long.
		/// </remarks>
		private const float DisplayRevertSeconds = 12.0f;

		/// <summary>Seconds an interactive rebind listens before giving up.</summary>
		/// <remarks>
		/// A backstop, not the primary way out. The Input System suppresses the events it matches,
		/// so a rebind that could neither be completed nor cancelled would eat the player's input
		/// for as long as it listened. Escape or ~ cancels it and a second press on the listening row
		/// cancels it; this covers the case where a device stops reporting entirely.
		/// </remarks>
		private const float RebindTimeoutSeconds = 10.0f;

		/// <summary>Name of the action map whose bindings are editable.</summary>
		private const string PlayerActionMapName = "Player";

		// ── Tables ──────────────────────────────────────────────────

		/// <summary>
		/// Controls that an interactive rebind must never select.
		/// </summary>
		/// <remarks>
		/// <para><b>Escape</b>, <b>~</b> and <b>Backspace</b> are the rebind prompt's own controls,
		/// and none can be bound to anything. Escape or ~ cancels the rebind and leaves the binding
		/// as it was; Backspace clears the binding, leaving the row unbound. All have to be
		/// unbindable for that to be true everywhere — a prompt whose cancel key means something
		/// else on one row out of forty is worse than having no cancel key at all. Escape and ~ are
		/// additionally the client's universal "close this" (<see cref="CancelKey"/>; ~ because a
		/// browser keeps Escape for itself): bound to something else, a player who opens a panel
		/// they cannot otherwise dismiss has no way out.</para>
		///
		/// <para>They stay reachable per row through the row's own reset button, which restores the
		/// binding the game shipped with — that is how an action moved off Escape or ~ gets back.</para>
		///
		/// <para><b>The left mouse button</b> is what operates this panel, and excluding it is not
		/// cosmetic. <c>PerformInteractiveRebinding</c> enables event suppression by default: an
		/// event that matches a candidate is consumed and never reaches the UI. With the left
		/// button eligible, the first click after starting a rebind — the click on the listening
		/// row that is supposed to cancel it, the click on Close, a click on any other row — was
		/// swallowed and bound to the action instead. The advertised "press the row again to
		/// cancel" could therefore never work, and the usual result of trying was an action bound
		/// to the mouse button the player uses to click things. The other mouse buttons stay
		/// bindable, because those are genuinely useful for gameplay.</para>
		///
		/// <para><b>Pointer position, delta and scroll</b> are continuously changing analogue
		/// controls; a rebind listening for "any control that actuated" picks one of them the
		/// instant the mouse moves.</para>
		///
		/// <para><b>The keyboard's synthetic <c>anyKey</c></b> is what made Backspace unusable, and
		/// the reason is worth writing down because nothing about it is visible from this file. The
		/// Input System offers <c>anyKey</c> as a real, bindable control that actuates whenever any
		/// key does; it is a <c>ButtonControl</c>, so it survives the "expected control type"
		/// filter, and excluding <c>backspace</c> does not exclude it. Pressing Backspace during a
		/// rebind therefore left exactly one eligible candidate — <c>anyKey</c> — and two things
		/// followed. The rebind completed and bound the row to "Any Key", which is not a key
		/// anybody wants an action on. And because a candidate was found,
		/// <c>RebindingOperation</c> marked the event handled, which stops the device state from
		/// being updated at all: <see cref="PollRebindKeys"/>'s
		/// <c>backspaceKey.wasPressedThisFrame</c> never became true, so the clear the panel
		/// advertises in two places could not fire. Excluding it costs nothing — an action bound to
		/// "any key" fires on every keystroke — and restores both.</para>
		/// </remarks>
		private static readonly string[] ExcludedRebindControls =
		{
			CancelKey.EscapeControlPath,
			CancelKey.BackquoteControlPath,
			"<Keyboard>/backspace",
			"<Keyboard>/anyKey",

			"<Mouse>/leftButton",
			"<Pointer>/press",

			"<Pointer>/position",
			"<Pointer>/delta",
			"<Mouse>/position",
			"<Mouse>/delta",
			"<Mouse>/scroll",
		};

		/// <summary>
		/// Sets of actions that are allowed to share a control with one another.
		/// </summary>
		/// <remarks>
		/// Escape and ~ each drive two actions at once by design — <c>Cancel</c> interrupts a cast
		/// and <c>CloseLastUI</c> closes the top panel. That is deliberate, not a mistake, and flagging
		/// it as a conflict would mark two rows red in a fresh install and teach the player to
		/// ignore the warning that matters. <c>Menu</c> used to be a third member; it moved to F1
		/// because a browser keeps Escape for itself (releasing the cursor, leaving fullscreen), so
		/// on web the first press never reached the game. Escape still closes the menu, as the top
		/// panel, through <c>CloseLastUI</c>.
		/// <para>
		/// The exemption covers the <b>shipped</b> bindings only — see
		/// <see cref="SharesBindingByDesign"/>. Duplicates the player creates are never allowed,
		/// and that has to hold for these actions as well: the two of them dragged onto the same
		/// key by hand is an ordinary collision, not the designed pair.
		/// </para>
		/// <para>
		/// Membership is by action name because that is what survives a rebind: the control changes,
		/// the relationship between the actions does not.
		/// </para>
		/// </remarks>
		private static readonly string[][] SharedBindingGroups =
		{
			new[] { "Cancel", "CloseLastUI" },
		};

		/// <summary>
		/// Player-facing labels for the actions in the Player map, keyed by action name.
		/// </summary>
		/// <remarks>
		/// The caption on a key-binding row used to be the action's name, which is an identifier
		/// rather than a word: the list read "ToggleMouseMode", "CloseLastUI", "ArenaScoreboard",
		/// "PinTarget". Every row was affected, but it matters most for an action the player cannot
		/// otherwise discover — a row labelled <c>PinTarget</c> gives no clue that it is the key
		/// that drops the pinned target, and reads like an internal name that was never meant to be
		/// shown.
		/// <para>
		/// Keyed by action name because that is the stable half: <see cref="SharedBindingGroups"/>
		/// uses the same key for the same reason. Only the keyboard row and the gamepad row of one
		/// action share a label, and neither depends on which control is bound, so a rebind never
		/// invalidates an entry.
		/// </para>
		/// <para>
		/// An action missing from this table falls back to its own name, so a newly authored action
		/// gets a row that is merely ugly rather than a blank one.
		/// </para>
		/// </remarks>
		private static readonly Dictionary<string, string> ActionDisplayNames =
			new Dictionary<string, string>(System.StringComparer.Ordinal)
		{
			{ "Move", "Move" },
			{ "Look", "Look" },
			{ "Jump", "Jump" },
			{ "Crouch", "Crouch" },
			{ "Sprint", "Sprint" },
			{ "Interact", "Interact" },
			{ "ToggleMouseMode", "Mouse Mode" },
			{ "ToggleFirstPerson", "First Person" },
			{ "SwapShoulder", "Swap Shoulder" },
			{ "Cancel", "Cancel" },
			{ "CloseLastUI", "Close UI" },
			{ "Chat", "Chat" },
			{ "Hotkey1", "Hotbar Key 1" },
			{ "Hotkey2", "Hotbar Key 2" },
			{ "Hotkey3", "Hotbar Key 3" },
			{ "Hotkey4", "Hotbar Key 4" },
			{ "Hotkey5", "Hotbar Key 5" },
			{ "Hotkey6", "Hotbar Key 6" },
			{ "Hotkey7", "Hotbar Key 7" },
			{ "Hotkey8", "Hotbar Key 8" },
			{ "Hotkey9", "Hotbar Key 9" },
			{ "Hotkey0", "Hotbar Key 0" },
			{ "Inventory", "Inventory" },
			{ "Abilities", "Abilities" },
			{ "Equipment", "Equipment" },
			{ "Guild", "Guild" },
			{ "Party", "Party" },
			{ "Friends", "Friends" },
			{ "Achievements", "Achievements" },
			{ "Factions", "Factions" },
			{ "Minimap", "Minimap" },
			{ "WorldMap", "World Map" },
			{ "Lore", "Lore" },
			{ "ArenaScoreboard", "Arena Scoreboard" },
			{ "PinTarget", "Pin Target" },
			{ "CarriedLight", "Light Torch" },
			{ "Pet", "Pet" },
			{ "Options", "Options" },
			{ "Menu", "Menu" },
		};

		/// <summary>
		/// The player-facing label for an action, falling back to its name.
		/// </summary>
		/// <param name="actionName">The action's name in the input asset.</param>
		private static string DisplayNameFor(string actionName)
		{
			if (string.IsNullOrEmpty(actionName))
			{
				return actionName;
			}
			if (ActionDisplayNames.TryGetValue(actionName, out string display))
			{
				return display;
			}

			/* The extra hotkey bars' modifier and page actions are created at run time, as many as
			 * the game has bars, so they cannot be rows in a fixed table; the class that creates
			 * them names them. */
			return ModuleInputActions.TryGetDisplayName(actionName, out display) ? display : actionName;
		}

		/// <summary>
		/// Player-facing labels for the themeable colours, indexed alongside
		/// <see cref="UITKTheme.ColorNames"/>.
		/// </summary>
		/// <remarks>
		/// Each label names the thing the colour actually paints, which is decided by
		/// <see cref="UITKThemeManager"/> and not by the colour's internal name. Three of these
		/// used to be wrong in a way the player could only discover by experiment: "Panel
		/// Background" was <c>Primary</c>, which paints the header and footer bars, while the
		/// panel body is <c>Background</c> — so the two obvious choices each changed the other
		/// one's surface.
		/// </remarks>
		private static readonly string[] ColorLabels =
		{
			"Header & Footer",
			"Slot Surface",
			"Accent & Active Tab",
			"Panel Background",
			"Text",
			"Health Bar",
			"Mana Bar",
			"Stamina Bar",
			"Crosshair",
			"Tooltip Text",
			"Scrollbar Track",
			"Scrollbar Thumb",
		};

		// ── Tab state ───────────────────────────────────────────────

		/// <summary>
		/// The tab shown when the panel is next opened.
		/// </summary>
		/// <remarks>
		/// Static, and deliberately not persisted. It has to outlive the visual tree — hiding the
		/// panel used to disable its UIDocument and clone the tree afresh on the next open, and a
		/// replaced tree still would, so state held on a rebuilt page would not survive — but which tab a player was last
		/// looking at is not a setting, and writing it to Configuration.cfg would put a line in a
		/// shared settings file every time somebody clicked a tab.
		/// </remarks>
		private static OptionsTab activeTab = OptionsTab.Display;

		/// <summary>Tab buttons, indexed by <see cref="OptionsTab"/>.</summary>
		/// <remarks>
		/// Sized from the name table rather than from a literal, so adding a tab is one entry in
		/// each of the two name arrays and nothing else. A literal length silently truncates the
		/// new tab instead.
		/// </remarks>
		private readonly Button[] tabButtons = new Button[TabButtonNames.Length];

		/// <summary>Tab pages, indexed by <see cref="OptionsTab"/>.</summary>
		private readonly VisualElement[] tabPages = new VisualElement[TabPageNames.Length];

		// ── Display controls ────────────────────────────────────────

		private Toggle vsyncToggle;
		private Slider brightnessSlider;
		private Slider lookSensitivitySlider;
		private DropdownField cameraStyleDropdown;
		private Toggle cameraInvertXToggle;
		private Toggle cameraInvertYToggle;
		private Slider cameraFovSlider;
		private Label cameraFovValueLabel;
		private Slider cameraMaxZoomSlider;
		private Label cameraMaxZoomValueLabel;
		private Slider cameraZoomStepSlider;
		private Label cameraZoomStepValueLabel;
		private DropdownField shoulderSideDropdown;
		private Slider shoulderOffsetSlider;
		private Label shoulderOffsetValueLabel;
		private Slider shoulderHeightSlider;
		private Label shoulderHeightValueLabel;
		private Slider shoulderMaxZoomSlider;
		private Label shoulderMaxZoomValueLabel;
		private Label brightnessValueLabel;
		private DropdownField resolutionDropdown;
		private DropdownField refreshRateDropdown;
		private DropdownField fullscreenDropdown;
		private DropdownField qualityDropdown;
		private DropdownField anisotropicDropdown;
		private DropdownField antialiasingDropdown;
		private DropdownField msaaDropdown;
		private Slider grassDistanceSlider;
		private Toggle cloudsToggle;
		private Slider cloudBlurSlider;
		private Label cloudBlurValueLabel;
		private Label grassDistanceValueLabel;
		private DropdownField frameRateDropdown;
		private Label graphicsHint;
		private Button screenApplyButton;
		private Button screenRevertButton;
		private Button screenKeepButton;
		private Label screenStatus;

		// ── Audio controls ──────────────────────────────────────────

		private VisualElement audioList;
		private Toggle muteUnfocusedToggle;

		// ── Other page containers ───────────────────────────────────

		private Button closeButton;
		private VisualElement gameplayList;
		private VisualElement combatTextList;

		// ── Crosshair and world label controls ──────────────────────

		private Toggle crosshairEnabledToggle;
		private DropdownField crosshairStyleDropdown;
		private Slider crosshairSizeSlider;
		private Label crosshairSizeValueLabel;
		private Slider crosshairOpacitySlider;
		private Label crosshairOpacityValueLabel;
		private Slider worldLabelScaleSlider;
		private Label worldLabelScaleValueLabel;
		private Slider worldLabelOpacitySlider;
		private Label worldLabelOpacityValueLabel;
		private Slider worldLabelDistanceSlider;
		private Label worldLabelDistanceValueLabel;
		private Slider worldLabelMaxSlider;
		private Label worldLabelMaxValueLabel;
		private Toggle worldLabelOccludeToggle;
		private Slider worldLabelNpcRangeSlider;
		private Label worldLabelNpcRangeValueLabel;
		private Slider worldLabelPlayerRangeSlider;
		private Label worldLabelPlayerRangeValueLabel;
		private Toggle worldLabelShowOwnToggle;
		private Slider nameplateScaleSlider;
		private Label nameplateScaleValueLabel;
		private Slider nameplateOpacitySlider;
		private Label nameplateOpacityValueLabel;
		private Slider nameplateBackgroundSlider;
		private Label nameplateBackgroundValueLabel;
		private Slider nameplateMaxSlider;
		private Label nameplateMaxValueLabel;
		private Toggle nameplateShowGuildToggle;
		private Toggle nameplateShowTitlesToggle;
		private Toggle nameplateShowIconsToggle;
		private VisualElement colorList;
		private Button resetColorsButton;
		private VisualElement controlsList;
		private Label controlsStatus;
		private Slider snapSlider;
		private Label snapValueLabel;
		private Slider uiScaleSlider;
		private Label uiScaleValueLabel;
		private Slider chatFontSlider;
		private Label chatFontValueLabel;
		private Toggle chatTimestampsToggle;
		private DropdownField chatTimestampFormatDropdown;
		private Toggle chatChannelTagsToggle;
		private Toggle chatGroupToggle;
		private Toggle mapWorldNpcNamesToggle;
		private Toggle mapWorldNpcTitlesToggle;
		private Toggle mapMinimapNpcNamesToggle;
		private Toggle mapMinimapNpcTitlesToggle;
		private DropdownField colorVisionDropdown;
		private Toggle colorFilterToggle;
		private Slider colorFilterStrengthSlider;
		private Label colorFilterStrengthValueLabel;
		private Toggle netStatsEnabledToggle;
		private Toggle netStatsGraphToggle;
		private VisualElement hotbarSection;
		private DropdownField hotbarLayoutDropdown;
		private DropdownField profileDropdown;
		private Label profileStatus;

		/// <summary>Swatch element for each colour row, indexed alongside UITKTheme.ColorNames.</summary>
		private readonly VisualElement[] colorSwatches = new VisualElement[UITKTheme.ColorNames.Length];

		// ── Display staging ─────────────────────────────────────────

		/// <summary>Distinct screen resolutions, smallest first.</summary>
		private List<Vector2Int> resolutionOptions = new List<Vector2Int>();

		/// <summary>Refresh rates available at the currently selected resolution.</summary>
		private List<RefreshRate> refreshRateOptions = new List<RefreshRate>();

		/// <summary>Fullscreen modes offered on this platform, parallel to the dropdown entries.</summary>
		/// <remarks>
		/// The dropdown's index is not the <see cref="FullScreenMode"/> value: the list is built
		/// conditionally per platform, so on a build without exclusive fullscreen the second entry
		/// is <c>MaximizedWindow</c>. The stored key is always the enum value.
		/// </remarks>
		private List<FullScreenMode> fullscreenOptions = new List<FullScreenMode>();

		/// <summary>The frame-rate caps currently offered, ascending.</summary>
		private List<int> frameRateOptions = new List<int>();

		/// <summary>Display mode currently in force, and the one an auto-revert returns to.</summary>
		private Vector2Int committedResolution;
		/// <summary>Refresh rate currently in force.</summary>
		private RefreshRate committedRefreshRate;
		/// <summary>Fullscreen mode currently in force.</summary>
		private FullScreenMode committedFullscreen;

		/// <summary>True while an applied display mode is awaiting confirmation.</summary>
		private bool displayRevertArmed;
		/// <summary>Unscaled time at which an unconfirmed display mode is put back.</summary>
		private float displayRevertDeadline;

		// ── Debounced work ──────────────────────────────────────────

		/// <summary>True when a theme reload is due.</summary>
		private bool themeReloadPending;
		/// <summary>Unscaled time at which a pending theme reload runs.</summary>
		private float themeReloadDeadline;

		// ── Rebinding ───────────────────────────────────────────────

		/*
		 * Change callbacks for the controls whose Initialize* method can run more than once
		 * against the SAME element.
		 *
		 * Most of this panel's controls are safe without this: their Initialize* method runs only
		 * from OnStarting, and OnStarting only ever re-runs against a freshly cloned tree, so each
		 * element is bound exactly once in its life. Four are not — the frame rate dropdown is
		 * rebuilt by Keep, the mute toggle by Reset Audio, and both interface sliders by loading a
		 * UI profile — and RegisterValueChangedCallback appends rather than replaces, so each of
		 * those runs would have added another handler to a live element. The visible result is a
		 * setting that is written twice, then three times, then four; for the interface scale,
		 * where the handler also snaps and writes the value back, it is a feedback loop.
		 *
		 * Detach() is what removes the previous one, and it null-checks. That is not defensive
		 * tidiness: this comment used to claim that "unregistering a callback that was never
		 * registered is a no-op, so the first pass is correct without a null check of its own",
		 * and that is simply false. UnregisterValueChangedCallback(null) throws ArgumentException
		 * — so the FIRST call of InitializeFrameRateLimit, on the first ever open of this panel,
		 * threw out of OnStarting. Everything after it never ran: VSync, audio, gameplay,
		 * interface, colours, profiles, key bindings, and every button binding at the end of
		 * OnStarting, Close included. The panel opened as a half-built window whose controls did
		 * nothing.
		 *
		 * It survived two readings of this file because it is invisible on the page — the claim
		 * reads as true. It was found by rendering the panel with its component actually run.
		 */

		/// <summary>Change handler currently attached to the frame rate dropdown.</summary>
		private EventCallback<ChangeEvent<string>> frameRateChanged;
		/// <summary>Change handler currently attached to the unfocused-mute toggle.</summary>
		private EventCallback<ChangeEvent<bool>> muteUnfocusedChanged;
		/// <summary>Change handler currently attached to the interface scale slider.</summary>
		private EventCallback<ChangeEvent<float>> uiScaleChanged;
		/// <summary>Change handler currently attached to the snap grid slider.</summary>
		private EventCallback<ChangeEvent<float>> snapGridChanged;

		/// <summary>The rebind currently listening for input, or null.</summary>
		private InputActionRebindingExtensions.RebindingOperation activeRebind;
		/// <summary>The button that started the active rebind, so it can be restored.</summary>
		private Button activeRebindButton;

		/// <summary>The action the active rebind is targeting, or null.</summary>
		/// <remarks>
		/// Held alongside the operation because Backspace clears the binding rather than rebinding
		/// it, and the clear happens outside the operation's own callbacks — see
		/// <see cref="ClearActiveBinding"/>. The operation exposes no way to ask which binding it
		/// was started for.
		/// </remarks>
		private InputAction activeRebindAction;

		/// <summary>The binding index the active rebind is targeting.</summary>
		private int activeRebindIndex = -1;

		/// <summary>
		/// Resolves every control, builds every generated list, and binds the callbacks.
		/// </summary>
		public override void OnStarting()
		{
			/* The boot phase normally has this loaded long before the panel exists. Kept as a
			 * fallback for the UI validation scenes, which run a panel with no bootstrap system. */
			ClientSettings.EnsureLoaded();

			if (Root == null)
			{
				return;
			}

			ResolveTabs();

			vsyncToggle = Root.Q<Toggle>(VSYNC_TOGGLE_NAME);
			brightnessSlider = Root.Q<Slider>(BRIGHTNESS_SLIDER_NAME);
			brightnessValueLabel = Root.Q<Label>(BRIGHTNESS_VALUE_NAME);
			lookSensitivitySlider = Root.Q<Slider>(LOOK_SENSITIVITY_SLIDER_NAME);
			cameraStyleDropdown = Root.Q<DropdownField>(CAMERA_STYLE_DROPDOWN_NAME);
			cameraInvertXToggle = Root.Q<Toggle>(CAMERA_INVERT_X_NAME);
			cameraInvertYToggle = Root.Q<Toggle>(CAMERA_INVERT_Y_NAME);
			cameraFovSlider = Root.Q<Slider>(CAMERA_FOV_SLIDER_NAME);
			cameraFovValueLabel = Root.Q<Label>(CAMERA_FOV_VALUE_NAME);
			cameraMaxZoomSlider = Root.Q<Slider>(CAMERA_MAX_ZOOM_SLIDER_NAME);
			cameraMaxZoomValueLabel = Root.Q<Label>(CAMERA_MAX_ZOOM_VALUE_NAME);
			cameraZoomStepSlider = Root.Q<Slider>(CAMERA_ZOOM_STEP_SLIDER_NAME);
			cameraZoomStepValueLabel = Root.Q<Label>(CAMERA_ZOOM_STEP_VALUE_NAME);
			shoulderSideDropdown = Root.Q<DropdownField>(SHOULDER_SIDE_DROPDOWN_NAME);
			shoulderOffsetSlider = Root.Q<Slider>(SHOULDER_OFFSET_SLIDER_NAME);
			shoulderOffsetValueLabel = Root.Q<Label>(SHOULDER_OFFSET_VALUE_NAME);
			shoulderHeightSlider = Root.Q<Slider>(SHOULDER_HEIGHT_SLIDER_NAME);
			shoulderHeightValueLabel = Root.Q<Label>(SHOULDER_HEIGHT_VALUE_NAME);
			shoulderMaxZoomSlider = Root.Q<Slider>(SHOULDER_MAX_ZOOM_SLIDER_NAME);
			shoulderMaxZoomValueLabel = Root.Q<Label>(SHOULDER_MAX_ZOOM_VALUE_NAME);
			resolutionDropdown = Root.Q<DropdownField>(RESOLUTION_DROPDOWN_NAME);
			refreshRateDropdown = Root.Q<DropdownField>(REFRESHRATE_DROPDOWN_NAME);
			fullscreenDropdown = Root.Q<DropdownField>(FULLSCREEN_DROPDOWN_NAME);
			qualityDropdown = Root.Q<DropdownField>(QUALITY_DROPDOWN_NAME);
			anisotropicDropdown = Root.Q<DropdownField>(ANISOTROPIC_DROPDOWN_NAME);
			antialiasingDropdown = Root.Q<DropdownField>(ANTIALIASING_DROPDOWN_NAME);
			msaaDropdown = Root.Q<DropdownField>(MSAA_DROPDOWN_NAME);
			grassDistanceSlider = Root.Q<Slider>(GRASS_DISTANCE_SLIDER_NAME);
			cloudsToggle = Root.Q<Toggle>(CLOUDS_TOGGLE_NAME);
			cloudBlurSlider = Root.Q<Slider>(CLOUD_BLUR_SLIDER_NAME);
			cloudBlurValueLabel = Root.Q<Label>(CLOUD_BLUR_VALUE_NAME);
			grassDistanceValueLabel = Root.Q<Label>(GRASS_DISTANCE_VALUE_NAME);
			frameRateDropdown = Root.Q<DropdownField>(FRAMERATE_DROPDOWN_NAME);
			graphicsHint = Root.Q<Label>(GRAPHICS_HINT_NAME);
			screenApplyButton = Root.Q<Button>(SCREEN_APPLY_NAME);
			screenRevertButton = Root.Q<Button>(SCREEN_REVERT_NAME);
			screenKeepButton = Root.Q<Button>(SCREEN_KEEP_NAME);
			screenStatus = Root.Q<Label>(SCREEN_STATUS_NAME);

			audioList = Root.Q<VisualElement>(AUDIO_LIST_NAME);
			muteUnfocusedToggle = Root.Q<Toggle>(AUDIO_MUTE_TOGGLE_NAME);

			closeButton = Root.Q<Button>(CLOSE_BUTTON_NAME);
			gameplayList = Root.Q<VisualElement>(GAMEPLAY_LIST_NAME);
			combatTextList = Root.Q<VisualElement>(COMBAT_TEXT_LIST_NAME);
			crosshairEnabledToggle = Root.Q<Toggle>(CROSSHAIR_ENABLED_NAME);
			crosshairStyleDropdown = Root.Q<DropdownField>(CROSSHAIR_STYLE_NAME);
			crosshairSizeSlider = Root.Q<Slider>(CROSSHAIR_SIZE_SLIDER_NAME);
			crosshairSizeValueLabel = Root.Q<Label>(CROSSHAIR_SIZE_VALUE_NAME);
			crosshairOpacitySlider = Root.Q<Slider>(CROSSHAIR_OPACITY_SLIDER_NAME);
			crosshairOpacityValueLabel = Root.Q<Label>(CROSSHAIR_OPACITY_VALUE_NAME);
			worldLabelScaleSlider = Root.Q<Slider>(WORLDLABEL_SCALE_SLIDER_NAME);
			worldLabelScaleValueLabel = Root.Q<Label>(WORLDLABEL_SCALE_VALUE_NAME);
			worldLabelOpacitySlider = Root.Q<Slider>(WORLDLABEL_OPACITY_SLIDER_NAME);
			worldLabelOpacityValueLabel = Root.Q<Label>(WORLDLABEL_OPACITY_VALUE_NAME);
			worldLabelDistanceSlider = Root.Q<Slider>(WORLDLABEL_DISTANCE_SLIDER_NAME);
			worldLabelDistanceValueLabel = Root.Q<Label>(WORLDLABEL_DISTANCE_VALUE_NAME);
			worldLabelMaxSlider = Root.Q<Slider>(WORLDLABEL_MAX_SLIDER_NAME);
			worldLabelMaxValueLabel = Root.Q<Label>(WORLDLABEL_MAX_VALUE_NAME);
			worldLabelOccludeToggle = Root.Q<Toggle>(WORLDLABEL_OCCLUDE_NAME);
			worldLabelNpcRangeSlider = Root.Q<Slider>(WORLDLABEL_NPC_RANGE_SLIDER_NAME);
			worldLabelNpcRangeValueLabel = Root.Q<Label>(WORLDLABEL_NPC_RANGE_VALUE_NAME);
			worldLabelPlayerRangeSlider = Root.Q<Slider>(WORLDLABEL_PLAYER_RANGE_SLIDER_NAME);
			worldLabelPlayerRangeValueLabel = Root.Q<Label>(WORLDLABEL_PLAYER_RANGE_VALUE_NAME);
			worldLabelShowOwnToggle = Root.Q<Toggle>(WORLDLABEL_SHOW_OWN_NAME);
			nameplateScaleSlider = Root.Q<Slider>(NAMEPLATE_SCALE_SLIDER_NAME);
			nameplateScaleValueLabel = Root.Q<Label>(NAMEPLATE_SCALE_VALUE_NAME);
			nameplateOpacitySlider = Root.Q<Slider>(NAMEPLATE_OPACITY_SLIDER_NAME);
			nameplateOpacityValueLabel = Root.Q<Label>(NAMEPLATE_OPACITY_VALUE_NAME);
			nameplateBackgroundSlider = Root.Q<Slider>(NAMEPLATE_BACKGROUND_SLIDER_NAME);
			nameplateBackgroundValueLabel = Root.Q<Label>(NAMEPLATE_BACKGROUND_VALUE_NAME);
			nameplateMaxSlider = Root.Q<Slider>(NAMEPLATE_MAX_SLIDER_NAME);
			nameplateMaxValueLabel = Root.Q<Label>(NAMEPLATE_MAX_VALUE_NAME);
			nameplateShowGuildToggle = Root.Q<Toggle>(NAMEPLATE_SHOW_GUILD_NAME);
			nameplateShowTitlesToggle = Root.Q<Toggle>(NAMEPLATE_SHOW_TITLES_NAME);
			nameplateShowIconsToggle = Root.Q<Toggle>(NAMEPLATE_SHOW_ICONS_NAME);
			colorList = Root.Q<VisualElement>(COLOR_LIST_NAME);
			resetColorsButton = Root.Q<Button>(RESET_COLORS_NAME);
			controlsList = Root.Q<VisualElement>(CONTROLS_LIST_NAME);
			controlsStatus = Root.Q<Label>(CONTROLS_STATUS_NAME);
			snapSlider = Root.Q<Slider>(SNAP_SLIDER_NAME);
			snapValueLabel = Root.Q<Label>(SNAP_VALUE_NAME);
			uiScaleSlider = Root.Q<Slider>(UI_SCALE_SLIDER_NAME);
			uiScaleValueLabel = Root.Q<Label>(UI_SCALE_VALUE_NAME);
			chatFontSlider = Root.Q<Slider>(CHAT_FONT_SLIDER_NAME);
			colorVisionDropdown = Root.Q<DropdownField>(COLOR_VISION_DROPDOWN_NAME);
			colorFilterToggle = Root.Q<Toggle>(COLOR_FILTER_TOGGLE_NAME);
			colorFilterStrengthSlider = Root.Q<Slider>(COLOR_FILTER_STRENGTH_SLIDER_NAME);
			colorFilterStrengthValueLabel = Root.Q<Label>(COLOR_FILTER_STRENGTH_VALUE_NAME);
			chatFontValueLabel = Root.Q<Label>(CHAT_FONT_VALUE_NAME);
			chatTimestampsToggle = Root.Q<Toggle>(CHAT_TIMESTAMPS_NAME);
			chatTimestampFormatDropdown = Root.Q<DropdownField>(CHAT_TIMESTAMP_FORMAT_NAME);
			chatChannelTagsToggle = Root.Q<Toggle>(CHAT_CHANNEL_TAGS_NAME);
			chatGroupToggle = Root.Q<Toggle>(CHAT_GROUP_NAME);
			mapWorldNpcNamesToggle = Root.Q<Toggle>(MAP_WORLD_NPC_NAMES_NAME);
			mapWorldNpcTitlesToggle = Root.Q<Toggle>(MAP_WORLD_NPC_TITLES_NAME);
			mapMinimapNpcNamesToggle = Root.Q<Toggle>(MAP_MINIMAP_NPC_NAMES_NAME);
			mapMinimapNpcTitlesToggle = Root.Q<Toggle>(MAP_MINIMAP_NPC_TITLES_NAME);
			netStatsEnabledToggle = Root.Q<Toggle>(NETSTATS_ENABLED_NAME);
			netStatsGraphToggle = Root.Q<Toggle>(NETSTATS_GRAPH_NAME);
			hotbarSection = Root.Q<VisualElement>(HOTBAR_SECTION_NAME);
			hotbarLayoutDropdown = Root.Q<DropdownField>(HOTBAR_LAYOUT_NAME);
			profileDropdown = Root.Q<DropdownField>(PROFILE_DROPDOWN_NAME);
			profileStatus = Root.Q<Label>(PROFILE_STATUS_NAME);

			InitializeDisplaySettings();
			InitializeQualityLevel();
			InitializeAnisotropicFiltering();
			InitializeBrightness();
			InitializeAntialiasing();
			InitializeMsaa();
			InitializeGrassDistance();
			InitializeClouds();
			InitializeCloudBlur();
			InitializeVisualRows();
			InitializeLookSensitivity();
			InitializeCameraStyle();
			InitializeCameraView();
			InitializeFrameRateLimit();
			InitializeVSync();
			InitializeAudioSettings();
			InitializeGameplayToggles();
			InitializeCrosshairSettings();
			InitializeWorldLabelSettings();
			InitializeNameplateSettings();
			InitializeInterfaceSettings();
			InitializeChatSettings();
			InitializeMapLabelSettings();
			InitializeColorVision();
			InitializeNetworkStatsSettings();
			InitializeHotbarSettings();
			InitializeColorSettings();
			InitializeProfileSection();

			/* The binding rows are not built here: OnAfterShow rebuilds them on every open, and the
			 * panel starts with its scene, so rows built now were thrown away unseen. */

			/* Buttons are wired here rather than inside the Initialize* methods above, because
			 * several of those rebuild their rows and are called again — ResetAllBindings calls
			 * InitializeControlsSection, ApplyProfile calls InitializeProfileSection — so a
			 * subscription made inside one would stack another handler onto the same button every
			 * time. The button ELEMENTS are replaced whenever the tree is, which is what makes a
			 * single += per OnStarting correct. */
			Bind(closeButton, Hide);
			Bind(screenApplyButton, OnScreenApply);
			Bind(screenRevertButton, OnScreenRevert);
			Bind(screenKeepButton, OnScreenKeep);
			Bind(Root.Q<Button>(RESET_AUDIO_NAME), ResetAudio);
			Bind(Root.Q<Button>(RESET_CAMERA_NAME), ResetCamera);
			Bind(resetColorsButton, ResetColors);
			Bind(Root.Q<Button>(RESET_CONTROLS_NAME), ResetAllBindings);
			Bind(Root.Q<Button>(RESET_LAYOUT_NAME), ResetPanelPositions);
			Bind(Root.Q<Button>(PROFILE_LOAD_NAME), OnProfileLoad);
			Bind(Root.Q<Button>(PROFILE_SAVE_NAME), OnProfileSave);
			Bind(Root.Q<Button>(PROFILE_DELETE_NAME), OnProfileDelete);

			SelectTab(activeTab);
		}

		/// <summary>Attaches a click handler when the button exists.</summary>
		private static void Bind(Button button, System.Action handler)
		{
			if (button != null)
			{
				button.clicked += handler;
			}
		}

		/// <summary>
		/// Removes a change handler from a control, if one is attached.
		/// </summary>
		/// <typeparam name="T">The control's value type.</typeparam>
		/// <param name="control">The control to detach from. May be null.</param>
		/// <param name="handler">The handler to remove, or null when none has been attached yet.</param>
		/// <remarks>
		/// The null check is the whole point. <c>UnregisterValueChangedCallback(null)</c> throws
		/// <c>ArgumentException</c> rather than doing nothing, so passing an unset handler field —
		/// which is exactly what the first pass over each of these controls does — took the whole
		/// of <see cref="OnStarting"/> with it.
		/// </remarks>
		private static void Detach<T>(INotifyValueChanged<T> control, EventCallback<ChangeEvent<T>> handler)
		{
			if (control != null && handler != null)
			{
				control.UnregisterValueChangedCallback(handler);
			}
		}

		/// <summary>
		/// Re-applies state after the visual tree has been rebuilt.
		/// </summary>
		/// <remarks>
		/// <c>OnStarting</c> runs again only if the document's tree is genuinely replaced, and
		/// rebuilds every page when it does; this only has to put the display prompt back into
		/// whatever state the countdown is in, because that state lives outside the tree.
		/// </remarks>
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			RefreshDisplayPrompt();
		}

		/// <summary>
		/// Brings the panel up to date with anything that changed while it was closed.
		/// </summary>
		/// <remarks>
		/// The bindings and the profile list are both editable from outside this panel — a key
		/// binding can be reset by a corrupt-override recovery, a profile file can be added to the
		/// folder by hand or dropped in by another player — so both are re-read on every open
		/// rather than only when the tree is rebuilt.
		/// </remarks>
		protected override void OnAfterShow()
		{
			/* The display mode is re-read on every open. The panel starts with its scene, and in a
			 * standalone build that is while the launcher's small window is still in force — read only
			 * then, the dropdowns offered the launcher's window and Revert put the game back into it.
			 * An armed revert keeps the mode it will restore. */
			if (!displayRevertArmed)
			{
				InitializeDisplaySettings();
				SetScreenStatus(string.Empty);
			}

			RefreshDisplayPrompt();
			RefreshProfileList();
			SetProfileStatus(string.Empty);
			InitializeControlsSection();
			RefreshSwatches();
		}

		/// <summary>
		/// Flushes anything pending, cancels an in-progress rebind, and settles an unconfirmed
		/// display mode when the panel closes.
		/// </summary>
		/// <remarks>
		/// A rebind left listening after the panel is gone would capture the next key the player
		/// pressed — in the world, with no prompt on screen — and assign it to whichever action the
		/// row belonged to.
		/// <para>
		/// An unconfirmed display mode is reverted rather than left to time out. The Keep button is
		/// the only thing that can confirm it and closing the panel takes that button away, so
		/// waiting out the countdown means sitting in a mode the player cannot confirm and cannot
		/// see the prompt for. Reverting immediately is the same outcome, sooner and visibly.
		/// </para>
		/// </remarks>
		public override void Hide(bool overrideIsAlwaysOpen)
		{
			if (!overrideIsAlwaysOpen)
			{
				CancelActiveRebind();

				if (displayRevertArmed)
				{
					RevertDisplaySettings();
				}

				FlushThemeReload();
				ClientSettings.Flush();
			}
			base.Hide(overrideIsAlwaysOpen);
		}

		/// <summary>
		/// Flushes anything still pending when the panel is destroyed.
		/// </summary>
		public override void OnDestroying()
		{
			ClientCameraSettings.OnStyleChanged -= ShowCameraStyle;
			ClientCameraSettings.OnShoulderChanged -= ShowShoulderSide;
			CancelActiveRebind();
			FlushThemeReload();
			ClientSettings.Flush();
		}

		/// <summary>
		/// True while a rebind is listening, so Escape or ~ cancels it instead of closing this panel.
		/// </summary>
		/// <remarks>
		/// Escape is not suppressed by <c>RebindingOperation</c> — see <see cref="BeginRebind"/> —
		/// so without this the press reaches <c>Player/CloseLastUI</c> and takes the settings
		/// window down with the rebind it was meant to cancel. <see cref="UIManager.CloseNext"/>
		/// consults this before closing anything, and the flag is still set at that point because
		/// the cancel happens in <see cref="PollRebindKeys"/>, which runs in Update — after the
		/// action callbacks that ask the question.
		/// <para>
		/// That ordering is the Input System's <c>ProcessEventsInDynamicUpdate</c>, its default and
		/// what this project uses: events, and so action callbacks, are processed ahead of
		/// <c>MonoBehaviour.Update</c>. Anyone changing <c>InputSettings.updateMode</c> should
		/// re-check this — under a mode that runs actions after Update the rebind would already
		/// have been cancelled by the time the question is asked, and Escape would close the panel
		/// again.
		/// </para>
		/// </remarks>
		public override bool ConsumesEscape => activeRebind != null;

		/// <summary>
		/// Drives the debounced theme reload and the display auto-revert countdown.
		/// </summary>
		protected override void OnTick()
		{
			PollRebindKeys();

			float now = Time.unscaledTime;

			if (themeReloadPending && now >= themeReloadDeadline)
			{
				FlushThemeReload();
			}

			if (displayRevertArmed)
			{
				float remaining = displayRevertDeadline - now;
				if (remaining <= 0.0f)
				{
					/* Nothing was confirmed, so the mode is assumed to be one the player cannot
					 * see. This is the whole reason the countdown exists. */
					RevertDisplaySettings();
					SetScreenStatus("Display settings were restored.");
				}
				else if (screenStatus != null)
				{
					screenStatus.text = $"Keep these settings? Reverting in {Mathf.CeilToInt(remaining)}s";
				}
			}
		}

		// ── Tabs ────────────────────────────────────────────────────

		/// <summary>Resolves the tab buttons and pages and wires the strip.</summary>
		private void ResolveTabs()
		{
			for (int i = 0; i < TabButtonNames.Length; ++i)
			{
				OptionsTab tab = (OptionsTab)i;

				tabButtons[i] = Root.Q<Button>(TabButtonNames[i]);
				tabPages[i] = Root.Q<VisualElement>(TabPageNames[i]);

				if (tabButtons[i] == null)
				{
					Log.Error("UITKOptions", $"Tab button '{TabButtonNames[i]}' is missing from the UXML.");
					continue;
				}
				if (tabPages[i] == null)
				{
					Log.Error("UITKOptions", $"Tab page '{TabPageNames[i]}' is missing from the UXML.");
				}

				// Captured by value; the loop variable would otherwise be shared by every handler.
				OptionsTab captured = tab;
				tabButtons[i].clicked += () => SelectTab(captured);
			}
		}

		/// <summary>
		/// Shows one page and hides the rest.
		/// </summary>
		/// <param name="tab">The tab to select.</param>
		/// <remarks>
		/// A rebind in progress belongs to the page it was started from, and leaving it listening
		/// while the player looks at a different tab means the next key they press is captured with
		/// no prompt anywhere on screen.
		/// </remarks>
		private void SelectTab(OptionsTab tab)
		{
			if (activeTab != tab)
			{
				CancelActiveRebind();
			}

			activeTab = tab;

			for (int i = 0; i < tabPages.Length; ++i)
			{
				bool selected = i == (int)tab;

				if (tabPages[i] != null)
				{
					tabPages[i].EnableInClassList(PAGE_HIDDEN_CLASS, !selected);
				}
				if (tabButtons[i] != null)
				{
					tabButtons[i].EnableInClassList(TAB_ACTIVE_CLASS, selected);
				}
			}
		}

		// ── Theme reload debounce ───────────────────────────────────

		/// <summary>Marks the theme as needing a reload once the player stops adjusting a colour.</summary>
		private void RequestThemeReload()
		{
			themeReloadPending = true;
			themeReloadDeadline = Time.unscaledTime + ThemeDebounceSeconds;
		}

		/// <summary>Applies a pending theme reload.</summary>
		private void FlushThemeReload()
		{
			if (!themeReloadPending)
			{
				return;
			}
			themeReloadPending = false;

			/* Reload rather than poking the one colour: the manager owns which USS classes a colour
			 * maps onto, and re-reading configuration keeps this panel from having to duplicate
			 * that mapping. */
			UITKThemeManager.Reload();
			RefreshSwatches();
		}

		// ── Display ─────────────────────────────────────────────────

		/// <summary>
		/// Populates the three display dropdowns and records the mode currently in force.
		/// </summary>
		/// <remarks>
		/// Nothing here applies a mode. The saved mode is applied during the client's boot phase by
		/// <see cref="ClientDisplaySettings"/>; this only has to describe what is already in effect.
		/// </remarks>
		private void InitializeDisplaySettings()
		{
			resolutionOptions = ClientDisplaySettings.BuildResolutionOptions();
			fullscreenOptions = ClientDisplaySettings.BuildFullscreenOptions();

			committedResolution = ResolveCurrentResolution();
			committedFullscreen = ResolveCurrentFullscreen();

			refreshRateOptions = ClientDisplaySettings.BuildRefreshRateOptions(committedResolution);
			committedRefreshRate = ResolveCurrentRefreshRate();

			if (resolutionDropdown != null)
			{
				resolutionDropdown.choices = BuildResolutionLabels();
				resolutionDropdown.index = IndexOfResolution(committedResolution);
				// Removed before it is added: this runs on every open.
				resolutionDropdown.UnregisterValueChangedCallback(OnResolutionSelectionChanged);
				resolutionDropdown.RegisterValueChangedCallback(OnResolutionSelectionChanged);
			}
			if (refreshRateDropdown != null)
			{
				refreshRateDropdown.choices = BuildRefreshRateLabels();
				refreshRateDropdown.index = IndexOfRefreshRate(committedRefreshRate);
			}
			if (fullscreenDropdown != null)
			{
				List<string> labels = new List<string>(fullscreenOptions.Count);
				for (int i = 0; i < fullscreenOptions.Count; ++i)
				{
					labels.Add(DescribeFullscreen(fullscreenOptions[i]));
				}
				fullscreenDropdown.choices = labels;
				fullscreenDropdown.index = Mathf.Max(0, fullscreenOptions.IndexOf(committedFullscreen));
			}

			RefreshDisplayPrompt();
		}

		/// <summary>A player-facing name for a fullscreen mode.</summary>
		/// <remarks>
		/// The enum's own names leak Unity's vocabulary into the settings menu —
		/// "FullScreenWindow" is not what a player calls borderless fullscreen, and
		/// "MaximizedWindow" is indistinguishable from "Windowed" to anyone who has not read the
		/// documentation.
		/// </remarks>
		private static string DescribeFullscreen(FullScreenMode mode)
		{
			switch (mode)
			{
				case FullScreenMode.ExclusiveFullScreen: return "Fullscreen (Exclusive)";
				case FullScreenMode.FullScreenWindow:    return "Fullscreen (Borderless)";
				case FullScreenMode.MaximizedWindow:     return "Maximised Window";
				case FullScreenMode.Windowed:            return "Windowed";
				default:                                 return mode.ToString();
			}
		}

		/// <summary>
		/// The resolution the dropdown should start on: the one actually in force, or the saved one.
		/// </summary>
		/// <remarks>
		/// The live window size is preferred over the saved value because the saved value may never
		/// have been applied — a mode the display no longer offers is refused at boot, and showing
		/// the refused value would tell the player they are running at a resolution they are not.
		/// </remarks>
		private Vector2Int ResolveCurrentResolution()
		{
			Vector2Int current = new Vector2Int(Screen.width, Screen.height);
			if (resolutionOptions.Contains(current))
			{
				return current;
			}

			Vector2Int saved = new Vector2Int(
				ClientSettings.GetInt(ClientSettings.ResolutionWidthKey, 0),
				ClientSettings.GetInt(ClientSettings.ResolutionHeightKey, 0));
			if (resolutionOptions.Contains(saved))
			{
				return saved;
			}

			// The largest supported mode is a better last resort than the smallest.
			return resolutionOptions[resolutionOptions.Count - 1];
		}

		/// <summary>The refresh rate currently in force, or the fastest the resolution offers.</summary>
		private RefreshRate ResolveCurrentRefreshRate()
		{
			float currentHz = ClientDisplaySettings.ToHz(Screen.currentResolution.refreshRateRatio);
			for (int i = 0; i < refreshRateOptions.Count; ++i)
			{
				if (Mathf.Approximately(ClientDisplaySettings.ToHz(refreshRateOptions[i]), currentHz))
				{
					return refreshRateOptions[i];
				}
			}
			return refreshRateOptions[refreshRateOptions.Count - 1];
		}

		/// <summary>The fullscreen mode currently in force, if this platform offers it.</summary>
		private FullScreenMode ResolveCurrentFullscreen()
		{
			FullScreenMode current = Screen.fullScreenMode;
			return fullscreenOptions.Contains(current) ? current : fullscreenOptions[0];
		}

		/// <summary>Builds the display labels for the resolution dropdown.</summary>
		private List<string> BuildResolutionLabels()
		{
			List<string> labels = new List<string>(resolutionOptions.Count);
			for (int i = 0; i < resolutionOptions.Count; ++i)
			{
				labels.Add($"{resolutionOptions[i].x} x {resolutionOptions[i].y}");
			}
			return labels;
		}

		/// <summary>Builds the display labels for the refresh rate dropdown.</summary>
		private List<string> BuildRefreshRateLabels()
		{
			List<string> labels = new List<string>(refreshRateOptions.Count);
			for (int i = 0; i < refreshRateOptions.Count; ++i)
			{
				labels.Add($"{ClientDisplaySettings.ToHz(refreshRateOptions[i]):F0} Hz");
			}
			return labels;
		}

		/// <summary>Index of a resolution in the dropdown, or 0.</summary>
		private int IndexOfResolution(Vector2Int size)
		{
			int index = resolutionOptions.IndexOf(size);
			return index >= 0 ? index : 0;
		}

		/// <summary>Index of a refresh rate in the dropdown, or the last entry.</summary>
		private int IndexOfRefreshRate(RefreshRate rate)
		{
			for (int i = 0; i < refreshRateOptions.Count; ++i)
			{
				if (Mathf.Approximately(ClientDisplaySettings.ToHz(refreshRateOptions[i]),
					ClientDisplaySettings.ToHz(rate)))
				{
					return i;
				}
			}
			return refreshRateOptions.Count - 1;
		}

		/// <summary>Rebuilds the refresh-rate list when a different resolution is selected.</summary>
		private void OnResolutionSelectionChanged(ChangeEvent<string> evt)
		{
			if (resolutionDropdown == null || refreshRateDropdown == null)
			{
				return;
			}

			int index = Mathf.Clamp(resolutionDropdown.index, 0, resolutionOptions.Count - 1);
			RefreshRate previous = SelectedRefreshRate();

			refreshRateOptions = ClientDisplaySettings.BuildRefreshRateOptions(resolutionOptions[index]);
			refreshRateDropdown.choices = BuildRefreshRateLabels();
			refreshRateDropdown.index = IndexOfRefreshRate(previous);
		}

		/// <summary>The resolution the dropdowns currently describe.</summary>
		private Vector2Int SelectedResolution()
		{
			int index = resolutionDropdown != null
				? Mathf.Clamp(resolutionDropdown.index, 0, resolutionOptions.Count - 1)
				: IndexOfResolution(committedResolution);
			return resolutionOptions[index];
		}

		/// <summary>The refresh rate the dropdowns currently describe.</summary>
		private RefreshRate SelectedRefreshRate()
		{
			int index = refreshRateDropdown != null
				? Mathf.Clamp(refreshRateDropdown.index, 0, refreshRateOptions.Count - 1)
				: 0;
			return refreshRateOptions[index];
		}

		/// <summary>The fullscreen mode the dropdowns currently describe.</summary>
		private FullScreenMode SelectedFullscreen()
		{
			int index = fullscreenDropdown != null
				? Mathf.Clamp(fullscreenDropdown.index, 0, fullscreenOptions.Count - 1)
				: 0;
			return fullscreenOptions[index];
		}

		/// <summary>Applies the staged display selection and arms the auto-revert countdown.</summary>
		private void OnScreenApply()
		{
			if (displayRevertArmed)
			{
				// Already waiting on a confirmation; do not stack a second one.
				return;
			}

			ApplyDisplayMode(SelectedResolution(), SelectedRefreshRate(), SelectedFullscreen());

			displayRevertArmed = true;
			displayRevertDeadline = Time.unscaledTime + DisplayRevertSeconds;
			RefreshDisplayPrompt();
		}

		/// <summary>
		/// Confirms the applied display mode and writes it to the configuration file.
		/// </summary>
		/// <remarks>
		/// This is the only place the display keys are written. A mode the player never confirmed
		/// is never persisted, so a restart cannot put an unusable mode back.
		/// </remarks>
		private void OnScreenKeep()
		{
			if (!displayRevertArmed)
			{
				return;
			}

			displayRevertArmed = false;

			committedResolution = SelectedResolution();
			committedRefreshRate = SelectedRefreshRate();
			committedFullscreen = SelectedFullscreen();

			ClientSettings.Set(ClientSettings.ResolutionWidthKey, committedResolution.x);
			ClientSettings.Set(ClientSettings.ResolutionHeightKey, committedResolution.y);
			ClientSettings.Set(ClientSettings.RefreshRateKey,
				Mathf.RoundToInt(ClientDisplaySettings.ToHz(committedRefreshRate)));
			ClientSettings.Set(ClientSettings.FullscreenKey, (int)committedFullscreen);

			SetScreenStatus("Display settings saved.");
			RefreshDisplayPrompt();

			/* The frame-rate ceiling is the display's fastest mode, so a mode change can make the
			 * player's saved cap unreachable — or newly reachable. Rebuilt here rather than left
			 * until the panel is next opened, when the dropdown would still be offering caps this
			 * display can no longer present. */
			InitializeFrameRateLimit();
		}

		/// <summary>Puts the previous display mode back, from the Revert button.</summary>
		private void OnScreenRevert()
		{
			RevertDisplaySettings();
			SetScreenStatus("Display settings restored.");
		}

		/// <summary>Restores the last committed display mode and resets the dropdowns to match.</summary>
		private void RevertDisplaySettings()
		{
			displayRevertArmed = false;

			ApplyDisplayMode(committedResolution, committedRefreshRate, committedFullscreen);

			if (resolutionDropdown != null)
			{
				resolutionDropdown.SetValueWithoutNotify($"{committedResolution.x} x {committedResolution.y}");
			}

			refreshRateOptions = ClientDisplaySettings.BuildRefreshRateOptions(committedResolution);
			if (refreshRateDropdown != null)
			{
				refreshRateDropdown.choices = BuildRefreshRateLabels();
				refreshRateDropdown.index = IndexOfRefreshRate(committedRefreshRate);
			}
			if (fullscreenDropdown != null)
			{
				fullscreenDropdown.index = Mathf.Max(0, fullscreenOptions.IndexOf(committedFullscreen));
			}

			RefreshDisplayPrompt();
		}

		/// <summary>
		/// Pushes a display mode to the screen.
		/// </summary>
		/// <remarks>
		/// One call sets resolution, mode and refresh rate together. Setting them one at a time
		/// means each call reads back whatever the previous one left, and they undo one another.
		/// <para>
		/// The render cap is deliberately NOT derived from the display refresh rate here. Display
		/// refresh rate and render frame rate are separate settings with separate controls, and
		/// deriving one from the other capped every player at their monitor's rate — so a 144 Hz
		/// owner could never reach the 500 FPS the game supports.
		/// </para>
		/// </remarks>
		private static void ApplyDisplayMode(Vector2Int size, RefreshRate rate, FullScreenMode mode)
		{
#if !UNITY_WEBGL
			Screen.SetResolution(size.x, size.y, mode, rate);
#endif
			/* WebGL is excluded deliberately: the browser drives presentation through
			 * requestAnimationFrame and owns the canvas size. */
		}

		/// <summary>Shows the Apply button or the Keep/Revert prompt, whichever the state calls for.</summary>
		private void RefreshDisplayPrompt()
		{
			if (screenApplyButton != null)
			{
				screenApplyButton.style.display = displayRevertArmed ? DisplayStyle.None : DisplayStyle.Flex;
			}
			if (screenKeepButton != null)
			{
				screenKeepButton.style.display = displayRevertArmed ? DisplayStyle.Flex : DisplayStyle.None;
			}
			if (screenRevertButton != null)
			{
				screenRevertButton.style.display = displayRevertArmed ? DisplayStyle.Flex : DisplayStyle.None;
			}

			if (!displayRevertArmed && screenStatus != null &&
				!string.IsNullOrEmpty(screenStatus.text) &&
				screenStatus.text.StartsWith("Keep", System.StringComparison.Ordinal))
			{
				// The countdown text is the one message that must not outlive the countdown.
				screenStatus.text = string.Empty;
			}
		}

		/// <summary>Writes the display section's status line.</summary>
		private void SetScreenStatus(string text)
		{
			if (screenStatus != null)
			{
				screenStatus.text = text;
			}
		}

		// ── Quality, brightness, frame rate, VSync ──────────────────

		/// <summary>
		/// Fills the texture filtering dropdown and applies the player's choice as they make it.
		/// </summary>
		private void InitializeAnisotropicFiltering()
		{
			if (anisotropicDropdown == null)
			{
				return;
			}

			anisotropicDropdown.choices = new List<string>(AnisotropicLabels);

			int stored = Mathf.Clamp(
				ClientSettings.GetInt(
					ClientSettings.AnisotropicFilteringKey,
					(int)ClientDisplaySettings.DefaultAnisotropicFiltering),
				0,
				AnisotropicLabels.Length - 1);

			// Without notify: assigning value raises the callback, which would write back what was
			// just read. See InitializeBrightness.
			anisotropicDropdown.SetValueWithoutNotify(AnisotropicLabels[stored]);

			anisotropicDropdown.RegisterValueChangedCallback((evt) =>
			{
				int index = anisotropicDropdown.index;
				if (index < 0 || index >= AnisotropicLabels.Length)
				{
					return;
				}

				ClientSettings.Set(ClientSettings.AnisotropicFilteringKey, index);
				ClientDisplaySettings.ApplyAnisotropicFiltering(
					(ClientDisplaySettings.AnisotropicOption)index);
			});
		}

		/// <summary>
		/// Dropdown labels, in the order of <see cref="ClientDisplaySettings.AnisotropicOption"/>.
		/// </summary>
		/// <remarks>
		/// Named for what they do to the picture rather than for the API. "Per Texture" is the
		/// authored intent and an honest description of Unity's Enable mode, which does not force
		/// anything -- calling it "On" would promise more than it delivers.
		/// </remarks>
		private static readonly string[] AnisotropicLabels =
		{
			"Off",
			"Per Texture",
			"Forced",
		};

		/// <summary>
		/// Binds the volumetric clouds switch to <see cref="ClientCloudSettings"/>: a performance control, with the graphics
		/// rows. The cloud feature and the sky read it every frame, so the change shows at once.
		/// </summary>
		private void InitializeClouds()
		{
			if (cloudsToggle == null)
			{
				return;
			}
			cloudsToggle.SetValueWithoutNotify(ClientCloudSettings.Enabled);
			cloudsToggle.RegisterValueChangedCallback((evt) => ClientCloudSettings.SetEnabled(evt.newValue));
		}

		/// <summary>
		/// Binds the cloud softening slider to <see cref="ClientCloudSettings.Blur"/>, in whole screen pixels. Wider smooths
		/// the march's grain and a dark sky's gradients, and softens a fair-weather cloud's finest edges with them. The
		/// cloud composite reads it every frame, so the change shows at once.
		/// </summary>
		private void InitializeCloudBlur()
		{
			if (cloudBlurSlider == null)
			{
				return;
			}

			cloudBlurSlider.lowValue = ClientCloudSettings.MinimumBlur;
			cloudBlurSlider.highValue = ClientCloudSettings.MaximumBlur;

			float blur = ClientCloudSettings.Blur;
			cloudBlurSlider.SetValueWithoutNotify(blur);
			UpdateSofteningLabel(cloudBlurValueLabel, blur);

			cloudBlurSlider.RegisterValueChangedCallback((evt) =>
			{
				float value = Mathf.Round(evt.newValue);
				ClientCloudSettings.SetBlur(value);
				UpdateSofteningLabel(cloudBlurValueLabel, value);
			});
		}

		/// <summary>
		/// Binds the grass distance slider to <see cref="ClientGrassSettings"/>.
		/// </summary>
		/// <remarks>
		/// A performance control, so it sits with the graphics rows rather than the world label
		/// ones. The terrain detail renderer listens to <see cref="ClientGrassSettings.OnChanged"/>
		/// and rebuilds its chunks to the new distance; resident instances grow with its square.
		/// </remarks>
		private void InitializeGrassDistance()
		{
			if (grassDistanceSlider == null)
			{
				return;
			}

			grassDistanceSlider.lowValue = ClientGrassSettings.MinimumDistance;
			grassDistanceSlider.highValue = ClientGrassSettings.MaximumDistance;

			float distance = ClientGrassSettings.Distance;
			grassDistanceSlider.SetValueWithoutNotify(distance);
			UpdateMetreLabel(grassDistanceValueLabel, distance);

			grassDistanceSlider.RegisterValueChangedCallback((evt) =>
			{
				float value = Mathf.Round(evt.newValue);
				ClientGrassSettings.SetDistance(value);
				UpdateMetreLabel(grassDistanceValueLabel, value);
			});
		}

		/// <summary>
		/// Binds the quality dropdown to the levels this build ships with.
		/// </summary>
		/// <remarks>
		/// Stored by name, not by index. Quality levels can be reordered or inserted between builds
		/// and an index saved against the old order silently selects a different level — which
		/// looks like the setting having been forgotten, except the player is now running at a
		/// quality they did not choose.
		/// </remarks>
		private void InitializeQualityLevel()
		{
			if (qualityDropdown == null)
			{
				return;
			}

			string[] names = QualitySettings.names;
			if (names == null || names.Length == 0)
			{
				qualityDropdown.SetEnabled(false);
				return;
			}

			qualityDropdown.choices = new List<string>(names);
			qualityDropdown.index = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, names.Length - 1);

			qualityDropdown.RegisterValueChangedCallback((evt) =>
			{
				int index = qualityDropdown.index;
				if (index < 0 || index >= names.Length)
				{
					return;
				}

				/* applyExpensiveChanges: true, unlike the boot-time apply. The player asked for
				 * this one and is looking at the result, so the texture and render-target reload
				 * is what they are waiting for rather than an unexplained stall during startup.
				 *
				 * Through ClientDisplaySettings rather than QualitySettings directly: it restores
				 * the player's VSync preference over the level's own authored value, and it is
				 * where the editor safeguard lives that stops a play-mode session rewriting the
				 * checked-in QualitySettings asset. */
				ClientDisplaySettings.ApplyQualityLevel(index, true);

				// Re-seed the toggle so it cannot disagree with what was just applied.
				if (vsyncToggle != null)
				{
					vsyncToggle.SetValueWithoutNotify(QualitySettings.vSyncCount > 0);
				}
				// And the MSAA row: with no choice of the player's it is the new level's own.
				if (msaaDropdown != null)
				{
					msaaDropdown.SetValueWithoutNotify(MsaaLabels[(int)ClientDisplaySettings.CurrentMsaa()]);
				}

				ClientSettings.SetString(ClientSettings.QualityLevelKey, names[index]);
				RefreshGraphicsHint();
			});
		}

		/// <summary>
		/// Binds the brightness slider to its saved value.
		/// </summary>
		/// <remarks>
		/// The stored value is clamped on the way in. It is a float in a text file, so it can be
		/// anything at all — and it is fed to <c>RenderSettings.ambientLight</c>, where a large
		/// value blows out the whole scene and a negative one crushes it to black, with the slider
		/// unable to represent either and so unable to put it back.
		/// </remarks>
		private void InitializeBrightness()
		{
			if (brightnessSlider == null)
			{
				Log.Error("UITKOptions", "Brightness slider is missing.");
				return;
			}

			brightnessSlider.lowValue = ClientDisplaySettings.MinimumBrightness;
			brightnessSlider.highValue = ClientDisplaySettings.MaximumBrightness;

			float brightness = ClientSettings.GetFloat(
				ClientSettings.BrightnessKey,
				ClientDisplaySettings.DefaultBrightness,
				ClientDisplaySettings.MinimumBrightness,
				ClientDisplaySettings.MaximumBrightness);

			/* SetValueWithoutNotify, because assigning `value` raises the change callback — and the
			 * callback writes to the configuration and requests a disk write. Seeding a control
			 * from the file it writes back to is how a settings panel rewrites the whole file every
			 * time it is opened. */
			brightnessSlider.SetValueWithoutNotify(brightness);
			UpdatePercentLabel(brightnessValueLabel, brightness);

			brightnessSlider.RegisterValueChangedCallback((evt) =>
			{
				float value = Mathf.Clamp01(evt.newValue);
				ClientSettings.Set(ClientSettings.BrightnessKey, value);
				ClientDisplaySettings.ApplyBrightness(value);
				UpdatePercentLabel(brightnessValueLabel, value);
			});
		}

		/// <summary>
		/// Fills the antialiasing dropdown and applies the player's choice as they make it.
		/// </summary>
		/// <remarks>
		/// The labels carry both the technique and the trade-off -- see AntialiasingLabels.
		/// </remarks>
		private void InitializeAntialiasing()
		{
			if (antialiasingDropdown == null)
			{
				return;
			}

			antialiasingDropdown.choices = new List<string>(AntialiasingLabels);

			int stored = Mathf.Clamp(
				ClientSettings.GetInt(
					ClientSettings.AntialiasingKey,
					(int)ClientCameraSettings.DefaultAntialiasing),
				0,
				AntialiasingLabels.Length - 1);

			// Without notify: assigning index raises the callback, which would write back the value
			// just read. See InitializeBrightness.
			antialiasingDropdown.SetValueWithoutNotify(AntialiasingLabels[stored]);

			antialiasingDropdown.RegisterValueChangedCallback((evt) =>
			{
				int index = antialiasingDropdown.index;
				if (index < 0 || index >= AntialiasingLabels.Length)
				{
					return;
				}

				ClientSettings.Set(ClientSettings.AntialiasingKey, index);
				ClientCameraSettings.ApplyAntialiasing((ClientCameraSettings.AntialiasingOption)index);
			});
		}

		/// <summary>
		/// Fills the MSAA dropdown and applies the player's choice as they make it: a performance control for the 3D view,
		/// separate from the post-process smoothing above (they stack: MSAA for geometry and leaf edges, SMAA over the image).
		/// </summary>
		private void InitializeMsaa()
		{
			if (msaaDropdown == null)
			{
				return;
			}
			// Only what this device can draw (WebGPU: off or 4×), each by its own label.
			ClientDisplaySettings.MsaaOption[] options = ClientDisplaySettings.AvailableMsaa();
			var choices = new List<string>(options.Length);
			foreach (ClientDisplaySettings.MsaaOption option in options)
			{
				choices.Add(MsaaLabels[(int)option]);
			}
			msaaDropdown.choices = choices;
			// The player's choice, or with none the quality level's own. Without notify: see InitializeAntialiasing.
			msaaDropdown.SetValueWithoutNotify(MsaaLabels[(int)ClientDisplaySettings.CurrentMsaa()]);
			msaaDropdown.RegisterValueChangedCallback((evt) =>
			{
				int index = msaaDropdown.index;
				if (index < 0 || index >= options.Length)
				{
					return;
				}
				ClientSettings.Set(ClientSettings.MsaaKey, (int)options[index]);
				ClientDisplaySettings.ApplyMsaa(options[index]);
			});
		}

		/// <summary>Dropdown labels, in the order of <see cref="ClientDisplaySettings.MsaaOption"/>: the cost, then what it buys.</summary>
		private static readonly string[] MsaaLabels =
		{
			"Off (Fastest, hard leaf edges)",
			"2x (Balanced)",
			"4x (Soft leaf and grass edges)",
		};

		/// <summary>
		/// Dropdown labels, in the order of <see cref="ClientCameraSettings.AntialiasingOption"/>.
		/// </summary>
		/// <remarks>
		/// Each names the technique and then what it is for. The acronym alone assumes the player
		/// already knows the field; the plain word alone hides which technique they are choosing,
		/// which matters as soon as they compare notes with anyone or search for what it looks
		/// like. Both, in that order, so the list scans by technique and reads by intent.
		/// </remarks>
		private static readonly string[] AntialiasingLabels =
		{
			"Off",
			"FXAA (Fast)",
			"SMAA (Balanced)",
			"TAA (Temporal)",
		};

		/// <summary>
		/// Binds the camera style dropdown: First Person, Third Person, Over Shoulder.
		/// </summary>
		/// <remarks>
		/// Applied as it is chosen. The first-person key changes the same setting, so the dropdown also follows
		/// <see cref="ClientCameraSettings.OnStyleChanged"/> to show what the key did.
		/// </remarks>
		private void InitializeCameraStyle()
		{
			if (cameraStyleDropdown == null)
			{
				Log.Error("UITKOptions", "Camera style dropdown is missing.");
				return;
			}

			cameraStyleDropdown.choices = new List<string>(ClientCameraSettings.StyleLabels);
			ShowCameraStyle(ClientCameraSettings.LoadSavedStyle());

			cameraStyleDropdown.RegisterValueChangedCallback((evt) =>
			{
				int index = cameraStyleDropdown.index;
				if (index < 0 || index >= ClientCameraSettings.StyleOrder.Length)
				{
					return;
				}
				ClientCameraSettings.SetStyle(ClientCameraSettings.StyleOrder[index]);
			});

			ClientCameraSettings.OnStyleChanged -= ShowCameraStyle;
			ClientCameraSettings.OnStyleChanged += ShowCameraStyle;
		}

		/// <summary>Shows a style in the dropdown without raising its change callback (see InitializeBrightness).</summary>
		private void ShowCameraStyle(KCCCameraStyle style)
		{
			if (cameraStyleDropdown == null)
			{
				return;
			}
			int index = System.Array.IndexOf(ClientCameraSettings.StyleOrder, style);
			if (index >= 0)
			{
				cameraStyleDropdown.SetValueWithoutNotify(ClientCameraSettings.StyleLabels[index]);
			}
		}

		/// <summary>
		/// Binds the view rows: inversion, field of view, zoom limit and step, and the over-the-shoulder group.
		/// </summary>
		/// <remarks>
		/// Each control writes through ClientCameraSettings, which clamps, saves and puts the value on the camera at once,
		/// so a slider dragged with the panel open moves the view behind it. The shoulder dropdown also listens for the
		/// Swap Shoulder key, so the panel shows what the key did.
		/// </remarks>
		private void InitializeCameraView()
		{
			ClientCameraSettings.LoadSavedView();

			if (cameraInvertXToggle != null)
			{
				cameraInvertXToggle.SetValueWithoutNotify(ClientCameraSettings.InvertX);
				cameraInvertXToggle.RegisterValueChangedCallback((evt) => ClientCameraSettings.SetInvertX(evt.newValue));
			}
			if (cameraInvertYToggle != null)
			{
				cameraInvertYToggle.SetValueWithoutNotify(ClientCameraSettings.InvertY);
				cameraInvertYToggle.RegisterValueChangedCallback((evt) => ClientCameraSettings.SetInvertY(evt.newValue));
			}

			BindCameraSlider(cameraFovSlider, cameraFovValueLabel,
				ClientCameraSettings.MinimumFieldOfView, ClientCameraSettings.MaximumFieldOfView,
				() => ClientCameraSettings.FieldOfView, v => Mathf.Round(v), ClientCameraSettings.SetFieldOfView, UpdateDegreeLabel);
			BindCameraSlider(cameraMaxZoomSlider, cameraMaxZoomValueLabel,
				ClientCameraSettings.MinimumMaxZoom, ClientCameraSettings.MaximumMaxZoom,
				() => ClientCameraSettings.MaxZoom, v => Mathf.Round(v * 2f) / 2f, ClientCameraSettings.SetMaxZoom, UpdateFineMetreLabel);
			BindCameraSlider(cameraZoomStepSlider, cameraZoomStepValueLabel,
				ClientCameraSettings.MinimumZoomStep, ClientCameraSettings.MaximumZoomStep,
				() => ClientCameraSettings.ZoomStep, v => Mathf.Round(v * 20f) / 20f, ClientCameraSettings.SetZoomStep, UpdateCentimetreLabel);

			DropdownField lightHand = Root.Q<DropdownField>(LIGHT_HAND_DROPDOWN_NAME);
			if (lightHand != null)
			{
				lightHand.choices = new List<string>(ClientLightSettings.HandLabels);
				lightHand.SetValueWithoutNotify(ClientLightSettings.HandLabels[ClientLightSettings.Hand == LightHand.Right ? 1 : 0]);
				lightHand.RegisterValueChangedCallback((evt) => ClientLightSettings.SetHand(lightHand.index == 1 ? LightHand.Right : LightHand.Left));
			}

			if (shoulderSideDropdown != null)
			{
				shoulderSideDropdown.choices = new List<string>(ClientCameraSettings.ShoulderSideLabels);
				ShowShoulderSide(ClientCameraSettings.ShoulderLeft);
				shoulderSideDropdown.RegisterValueChangedCallback((evt) =>
				{
					int index = shoulderSideDropdown.index;
					if (index < 0 || index >= ClientCameraSettings.ShoulderSideLabels.Length)
					{
						return;
					}
					ClientCameraSettings.SetShoulderLeft(index == 1);
				});
				ClientCameraSettings.OnShoulderChanged -= ShowShoulderSide;
				ClientCameraSettings.OnShoulderChanged += ShowShoulderSide;
			}

			BindCameraSlider(shoulderOffsetSlider, shoulderOffsetValueLabel,
				ClientCameraSettings.MinimumShoulderOffset, ClientCameraSettings.MaximumShoulderOffset,
				() => ClientCameraSettings.ShoulderOffset, v => Mathf.Round(v * 20f) / 20f, ClientCameraSettings.SetShoulderOffset, UpdateCentimetreLabel);
			BindCameraSlider(shoulderHeightSlider, shoulderHeightValueLabel,
				ClientCameraSettings.MinimumShoulderHeight, ClientCameraSettings.MaximumShoulderHeight,
				() => ClientCameraSettings.ShoulderHeight, v => Mathf.Round(v * 20f) / 20f, ClientCameraSettings.SetShoulderHeight, UpdateCentimetreLabel);
			BindCameraSlider(shoulderMaxZoomSlider, shoulderMaxZoomValueLabel,
				ClientCameraSettings.MinimumShoulderMaxZoom, ClientCameraSettings.MaximumShoulderMaxZoom,
				() => ClientCameraSettings.ShoulderMaxZoom, v => Mathf.Round(v * 4f) / 4f, ClientCameraSettings.SetShoulderMaxZoom, UpdateFineMetreLabel);
		}

		/// <summary>
		/// Binds one camera slider: its range, the value in effect, and a change handler that snaps the value to the
		/// slider's step, applies it, and shows it.
		/// </summary>
		private static void BindCameraSlider(Slider slider, Label valueLabel, float low, float high, System.Func<float> current,
			System.Func<float, float> snap, System.Action<float> apply, System.Action<Label, float> show)
		{
			if (slider == null)
			{
				return;
			}
			slider.lowValue = low;
			slider.highValue = high;
			float value = current();
			slider.SetValueWithoutNotify(value);
			show(valueLabel, value);
			slider.RegisterValueChangedCallback((evt) =>
			{
				float snapped = Mathf.Clamp(snap(evt.newValue), low, high);
				apply(snapped);
				show(valueLabel, snapped);
			});
		}

		/// <summary>Shows the shoulder in effect, without raising the dropdown's own change.</summary>
		private void ShowShoulderSide(bool left)
		{
			if (shoulderSideDropdown != null)
			{
				shoulderSideDropdown.SetValueWithoutNotify(ClientCameraSettings.ShoulderSideLabels[left ? 1 : 0]);
			}
		}

		/// <summary>Puts every camera view setting back to its default and shows it.</summary>
		private void ResetCamera()
		{
			ClientCameraSettings.ResetView();
			cameraInvertXToggle?.SetValueWithoutNotify(ClientCameraSettings.InvertX);
			cameraInvertYToggle?.SetValueWithoutNotify(ClientCameraSettings.InvertY);
			ShowShoulderSide(ClientCameraSettings.ShoulderLeft);
			ShowSlider(cameraFovSlider, cameraFovValueLabel, ClientCameraSettings.FieldOfView, UpdateDegreeLabel);
			ShowSlider(cameraMaxZoomSlider, cameraMaxZoomValueLabel, ClientCameraSettings.MaxZoom, UpdateFineMetreLabel);
			ShowSlider(cameraZoomStepSlider, cameraZoomStepValueLabel, ClientCameraSettings.ZoomStep, UpdateCentimetreLabel);
			ShowSlider(shoulderOffsetSlider, shoulderOffsetValueLabel, ClientCameraSettings.ShoulderOffset, UpdateCentimetreLabel);
			ShowSlider(shoulderHeightSlider, shoulderHeightValueLabel, ClientCameraSettings.ShoulderHeight, UpdateCentimetreLabel);
			ShowSlider(shoulderMaxZoomSlider, shoulderMaxZoomValueLabel, ClientCameraSettings.ShoulderMaxZoom, UpdateFineMetreLabel);
		}

		/// <summary>Sets a slider and its value label without raising the slider's change.</summary>
		private static void ShowSlider(Slider slider, Label valueLabel, float value, System.Action<Label, float> show)
		{
			slider?.SetValueWithoutNotify(value);
			show(valueLabel, value);
		}

		/// <summary>Writes whole degrees into a label.</summary>
		private static void UpdateDegreeLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = $"{Mathf.RoundToInt(value)}°";
			}
		}

		/// <summary>Writes metres to one decimal into a label.</summary>
		private static void UpdateFineMetreLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m";
			}
		}

		/// <summary>Writes metres to two decimals into a label: the shoulder offsets and the zoom step are fractions of a metre.</summary>
		private static void UpdateCentimetreLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m";
			}
		}

		/// <summary>
		/// Binds the look sensitivity slider.
		/// </summary>
		/// <remarks>
		/// With its own input box (show-input-field): over 0.05 to 20 a slider cannot be dragged to an exact value
		/// such as 1.25, and a player bringing a sensitivity from another game types it. The stored value is
		/// clamped on the way in, for the same reason brightness is: it is a float in a file the player can edit,
		/// and it scales raw mouse movement. A large one makes the view unusable at exactly the moment they would
		/// need to reach this menu to undo it, and zero makes the camera immovable.
		/// </remarks>
		private void InitializeLookSensitivity()
		{
			if (lookSensitivitySlider == null)
			{
				Log.Error("UITKOptions", "Look sensitivity slider is missing.");
				return;
			}

			lookSensitivitySlider.lowValue = ClientCameraSettings.MinimumLookSensitivity;
			lookSensitivitySlider.highValue = ClientCameraSettings.MaximumLookSensitivity;
			lookSensitivitySlider.showInputField = true;

			// Through LoadSaved, which also carries over a value stored under the old meaning.
			float sensitivity = ClientCameraSettings.LoadSaved();

			// Without notify: assigning `value` raises the callback, which writes back to the file
			// this was just read from. See InitializeBrightness.
			lookSensitivitySlider.SetValueWithoutNotify(sensitivity);

			lookSensitivitySlider.RegisterValueChangedCallback((evt) =>
			{
				// Two decimals, as typed values are: dragging otherwise stores 1.2468 for 1.25.
				float value = Mathf.Clamp(
					Mathf.Round(evt.newValue * 100f) / 100f,
					ClientCameraSettings.MinimumLookSensitivity,
					ClientCameraSettings.MaximumLookSensitivity);

				ClientSettings.Set(ClientSettings.LookSensitivityKey, value);
				ClientCameraSettings.ApplyLookSensitivity(value);
				if (!Mathf.Approximately(value, evt.newValue))
				{
					lookSensitivitySlider.SetValueWithoutNotify(value);
				}
			});
		}

		/// <summary>
		/// Binds the frame rate limit dropdown.
		/// </summary>
		/// <remarks>
		/// Rebuilt from scratch whenever it is called, because the choices depend on the display's
		/// fastest mode and on the live network tick rate — both of which can change while the
		/// client is running.
		/// </remarks>
		private void InitializeFrameRateLimit()
		{
			if (frameRateDropdown == null)
			{
				Log.Error("UITKOptions", "Frame rate dropdown is missing.");
				return;
			}

			frameRateOptions = ClientDisplaySettings.BuildFrameRateChoices();

			List<string> labels = new List<string>(frameRateOptions.Count);
			for (int i = 0; i < frameRateOptions.Count; ++i)
			{
				labels.Add(frameRateOptions[i] + " FPS");
			}

			/* Detached BEFORE the choices and the index are rewritten, and that order is the whole
			 * point. Assigning `index` assigns `value`, which raises a change event — and this
			 * method is called again, on the SAME element, from OnScreenKeep. With the previous
			 * handler still attached, confirming a display mode fired it and wrote the re-resolved
			 * fallback back to the configuration file as though the player had chosen it: a saved
			 * 240 FPS cap became a permanent 60 after one session on a 60 Hz screen, and nothing
			 * on screen suggested the preference had been overwritten. */
			Detach(frameRateDropdown, frameRateChanged);

			frameRateDropdown.choices = labels;

			int saved = ClientDisplaySettings.ResolveSavedFrameRate(frameRateOptions);
			frameRateDropdown.index = Mathf.Max(0, frameRateOptions.IndexOf(saved));

			frameRateChanged = (evt) =>
			{
				int index = frameRateDropdown.index;
				if (index < 0 || index >= frameRateOptions.Count)
				{
					return;
				}

				int selected = frameRateOptions[index];

				/* Through ClientSettings, which schedules the write. Writing straight into the
				 * store left the choice in memory only: it applied for the session and was gone
				 * the next time the client started, which reads exactly like a cap that does not
				 * save. */
				ClientSettings.Set(ClientSettings.FrameRateKey, selected);
				Client.ApplyTargetFrameRate(selected);
				RefreshGraphicsHint();
			};
			frameRateDropdown.RegisterValueChangedCallback(frameRateChanged);

			RefreshGraphicsHint();
		}

		/// <summary>Binds the VSync toggle to its saved value.</summary>
		private void InitializeVSync()
		{
			if (vsyncToggle == null)
			{
				Log.Error("UITKOptions", "VSync toggle is missing.");
				return;
			}

			vsyncToggle.SetValueWithoutNotify(ClientSettings.GetBool(ClientSettings.VSyncKey, false));

			vsyncToggle.RegisterValueChangedCallback((evt) =>
			{
				ClientSettings.Set(ClientSettings.VSyncKey, evt.newValue);
				ClientDisplaySettings.ApplyVSync(evt.newValue);
				RefreshGraphicsHint();
			});
		}

		/// <summary>
		/// Explains the interaction between VSync and the frame-rate cap.
		/// </summary>
		/// <remarks>
		/// <c>Application.targetFrameRate</c> is ignored outright while vSync is on, so the cap
		/// dropdown above is inert in that state. Without saying so, a player who turns VSync on
		/// and then finds their 60 FPS cap doing nothing has no way to discover why.
		/// </remarks>
		private void RefreshGraphicsHint()
		{
			if (graphicsHint == null)
			{
				return;
			}

			graphicsHint.text = QualitySettings.vSyncCount > 0
				? "VSync is on, so the frame rate limit is ignored - the display's refresh rate sets the pace."
				: string.Empty;
		}

		// ── Audio ───────────────────────────────────────────────────

		/// <summary>
		/// Builds one row per playable audio channel and binds each to its configuration key.
		/// </summary>
		/// <remarks>
		/// Generated from <see cref="ClientAudioSettings.PlayableChannels"/> — the channels
		/// something in the client actually plays through — and not from the whole
		/// <see cref="AudioChannel"/> enum. Today that is Master alone; the other five levels
		/// persist and apply correctly but have no consumer, so a slider for them would save its
		/// value and change nothing audible. Listing a channel there is what makes its row appear.
		/// </remarks>
		private void InitializeAudioSettings()
		{
			if (audioList == null)
			{
				Log.Error("UITKOptions", "Audio settings container is missing.");
			}
			else
			{
				audioList.Clear();

				for (int i = 0; i < ClientAudioSettings.PlayableChannels.Length; ++i)
				{
					audioList.Add(BuildAudioRow(ClientAudioSettings.PlayableChannels[i]));
				}
			}

			if (muteUnfocusedToggle != null)
			{
				// Detached before re-seeding, for the reason InitializeInterfaceSettings documents.
				Detach(muteUnfocusedToggle, muteUnfocusedChanged);

				muteUnfocusedToggle.SetValueWithoutNotify(ClientAudioSettings.MuteWhenUnfocused);

				muteUnfocusedChanged = (evt) => ClientAudioSettings.MuteWhenUnfocused = evt.newValue;
				muteUnfocusedToggle.RegisterValueChangedCallback(muteUnfocusedChanged);
			}
		}

		/// <summary>Builds the row for a single audio channel.</summary>
		private VisualElement BuildAudioRow(AudioChannel channel)
		{
			VisualElement row = new VisualElement();
			row.AddToClassList("options-row");

			Label caption = new Label(ClientAudioSettings.LabelFor(channel));
			caption.AddToClassList("fish-label");
			caption.AddToClassList("options-row-label");
			row.Add(caption);

			Slider slider = new Slider { name = $"audio-{channel}", lowValue = 0.0f, highValue = 1.0f };
			slider.AddToClassList("options-row-field");
			slider.SetValueWithoutNotify(ClientAudioSettings.GetVolume(channel));
			row.Add(slider);

			Label value = new Label();
			value.AddToClassList("fish-hint");
			value.AddToClassList("options-audio-value");
			UpdatePercentLabel(value, ClientAudioSettings.GetVolume(channel));
			row.Add(value);

			AudioChannel captured = channel;
			slider.RegisterValueChangedCallback((evt) =>
			{
				ClientAudioSettings.SetVolume(captured, evt.newValue);
				UpdatePercentLabel(value, evt.newValue);
			});

			return row;
		}

		/// <summary>Restores every audio channel to its default and re-seeds the rows.</summary>
		private void ResetAudio()
		{
			ClientAudioSettings.ResetToDefaults();
			InitializeAudioSettings();
		}

		/// <summary>Writes a 0..1 value into a label as a whole-number percentage.</summary>
		private static void UpdatePercentLabel(Label label, float value)
		{
			if (label == null)
			{
				return;
			}
			label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100.0f)}%";
		}

		// ── Gameplay ────────────────────────────────────────────────

		/// <summary>
		/// Builds one row per gameplay toggle, in the list its section names (the Gameplay tab's
		/// GENERAL rows or the UI tab's COMBAT TEXT rows), and binds each to its configuration key.
		/// </summary>
		private void InitializeGameplayToggles()
		{
			if (gameplayList == null || combatTextList == null)
			{
				Log.Error("UITKOptions", "A gameplay settings container is missing.");
				return;
			}

			gameplayList.Clear();
			combatTextList.Clear();

			/* The table lives in ClientSettings, not here. Its defaults have to agree with the
			 * code that acts on each setting, and a copy in the panel is how the display ends up
			 * disagreeing with the box the player is looking at. */
			for (int i = 0; i < ClientSettings.GameplayToggles.Length; ++i)
			{
				(string key, string label, bool _, ClientSettings.ToggleSection section) = ClientSettings.GameplayToggles[i];
				VisualElement list = section == ClientSettings.ToggleSection.CombatText ? combatTextList : gameplayList;

				VisualElement row = new VisualElement();
				row.AddToClassList("options-row");

				Label caption = new Label(label);
				caption.AddToClassList("fish-label");
				caption.AddToClassList("options-row-label");
				row.Add(caption);

				Toggle toggle = new Toggle { name = $"toggle-{key}" };
				toggle.AddToClassList("fish-toggle");
				toggle.AddToClassList("options-row-field");
				toggle.SetValueWithoutNotify(ClientSettings.GetGameplayToggle(key));

				// Captured by value; the loop variable would otherwise be shared by every handler.
				string capturedKey = key;
				toggle.RegisterValueChangedCallback((evt) =>
					ClientSettings.SetGameplayToggle(capturedKey, evt.newValue));

				row.Add(toggle);
				list.Add(row);
			}
		}

		// ── Sky, weather and ambient life ───────────────────────────

		/// <summary>The choices of a level row, indexed by <see cref="VisualLevel"/>.</summary>
		private static readonly List<string> VisualLevelChoices = new List<string> { "Auto", "Low", "Medium", "High" };

		/// <summary>
		/// Builds the Graphics tab's SKY, WEATHER and AMBIENT LIFE rows from
		/// <see cref="ClientVisualSettings.Rows"/>: a toggle per switch, a dropdown per level. Each applies
		/// at once; the systems read the settings every frame.
		/// </summary>
		private void InitializeVisualRows()
		{
			var lists = new Dictionary<string, VisualElement>();
			foreach (ClientVisualSettings.Row entry in ClientVisualSettings.Rows)
			{
				if (!lists.TryGetValue(entry.Section, out VisualElement list))
				{
					list = Root.Q<VisualElement>(entry.Section);
					if (list == null)
					{
						Log.Error("UITKOptions", $"Graphics settings container '{entry.Section}' is missing from the UXML.");
					}
					else
					{
						list.Clear();
					}
					lists[entry.Section] = list;
				}
				if (list == null)
				{
					continue;
				}

				VisualElement row = new VisualElement();
				row.AddToClassList("options-row");
				row.tooltip = entry.Tooltip;

				Label caption = new Label(entry.Label);
				caption.AddToClassList("fish-label");
				caption.AddToClassList("options-row-label");
				row.Add(caption);

				string capturedKey = entry.Key;
				if (entry.IsLevel)
				{
					DropdownField dropdown = new DropdownField { name = $"level-{entry.Key}" };
					dropdown.AddToClassList("fish-dropdown");
					dropdown.AddToClassList("options-row-field");
					dropdown.choices = VisualLevelChoices;
					dropdown.SetValueWithoutNotify(VisualLevelChoices[(int)ClientVisualSettings.GetLevel(entry.Key)]);
					dropdown.RegisterValueChangedCallback((evt) =>
					{
						int index = VisualLevelChoices.IndexOf(evt.newValue);
						if (index >= 0)
						{
							ClientVisualSettings.SetLevel(capturedKey, (VisualLevel)index);
						}
					});
					row.Add(dropdown);
				}
				else
				{
					Toggle toggle = new Toggle { name = $"toggle-{entry.Key}" };
					toggle.AddToClassList("fish-toggle");
					toggle.AddToClassList("options-row-field");
					toggle.SetValueWithoutNotify(ClientVisualSettings.GetBool(entry.Key, entry.DefaultOn));
					toggle.RegisterValueChangedCallback((evt) => ClientVisualSettings.SetBool(capturedKey, evt.newValue));
					row.Add(toggle);
				}
				list.Add(row);
			}
		}

		// ── Crosshair ───────────────────────────────────────────────

		/// <summary>
		/// Binds the four crosshair controls to <see cref="ClientCrosshairSettings"/>.
		/// </summary>
		/// <remarks>
		/// Every write goes through <see cref="ClientCrosshairSettings"/> rather than straight to
		/// <see cref="ClientSettings"/>, because the crosshair panel is a separate document that
		/// only repaints when that class raises its change event. Writing the key here and letting
		/// the crosshair notice on its own would mean a size change that took effect at the next
		/// scene load.
		/// <para>
		/// The crosshair's COLOUR is not here. It is a themed colour, edited in the UI tab's
		/// colour list; a second control for the same value would leave two places to set it and
		/// no rule about which wins.
		/// </para>
		/// </remarks>
		private void InitializeCrosshairSettings()
		{
			if (crosshairEnabledToggle != null)
			{
				// Without notify: assigning `value` raises the callback, which writes back to the
				// file this was just read from. See InitializeBrightness.
				crosshairEnabledToggle.SetValueWithoutNotify(ClientCrosshairSettings.Enabled);
				crosshairEnabledToggle.RegisterValueChangedCallback((evt) =>
					ClientCrosshairSettings.SetEnabled(evt.newValue));
			}

			if (crosshairStyleDropdown != null)
			{
				crosshairStyleDropdown.choices = new List<string>(ClientCrosshairSettings.StyleLabels);
				crosshairStyleDropdown.SetValueWithoutNotify(
					ClientCrosshairSettings.StyleLabels[(int)ClientCrosshairSettings.Style]);

				crosshairStyleDropdown.RegisterValueChangedCallback((evt) =>
				{
					/* The INDEX, not the label. Matching on the displayed string would break the
					 * first time a style is renamed, and the stored value is the ordinal. */
					int index = crosshairStyleDropdown.index;
					if (index < 0 || index >= ClientCrosshairSettings.StyleLabels.Length)
					{
						return;
					}
					ClientCrosshairSettings.SetStyle((ClientCrosshairSettings.CrosshairStyle)index);
				});
			}

			if (crosshairSizeSlider != null)
			{
				crosshairSizeSlider.lowValue = ClientCrosshairSettings.MinimumSize;
				crosshairSizeSlider.highValue = ClientCrosshairSettings.MaximumSize;

				float size = ClientCrosshairSettings.Size;
				crosshairSizeSlider.SetValueWithoutNotify(size);
				UpdatePixelLabel(crosshairSizeValueLabel, size);

				crosshairSizeSlider.RegisterValueChangedCallback((evt) =>
				{
					float value = Mathf.Round(evt.newValue);
					ClientCrosshairSettings.SetSize(value);
					UpdatePixelLabel(crosshairSizeValueLabel, value);
				});
			}

			if (crosshairOpacitySlider != null)
			{
				crosshairOpacitySlider.lowValue = ClientCrosshairSettings.MinimumOpacity;
				crosshairOpacitySlider.highValue = ClientCrosshairSettings.MaximumOpacity;

				float opacity = ClientCrosshairSettings.Opacity;
				crosshairOpacitySlider.SetValueWithoutNotify(opacity);
				UpdatePercentLabel(crosshairOpacityValueLabel, opacity);

				crosshairOpacitySlider.RegisterValueChangedCallback((evt) =>
				{
					ClientCrosshairSettings.SetOpacity(evt.newValue);
					UpdatePercentLabel(crosshairOpacityValueLabel, evt.newValue);
				});
			}
		}

		// ── World labels ────────────────────────────────────────────

		/// <summary>
		/// Binds the world label controls to <see cref="ClientWorldLabelSettings"/>.
		/// </summary>
		/// <remarks>
		/// The last two rows are performance controls rather than taste ones. The world label
		/// layer projects, diffs and depth-sorts once per label per frame — the client's hottest
		/// UI loop — and the draw distance and the on-screen cap are what bound how much of it
		/// runs. They are worth exposing for the same reason the minimap's refresh rate is: a
		/// machine that struggles in a crowded hub gets a real frame back from either.
		/// </remarks>
		private void InitializeWorldLabelSettings()
		{
			if (worldLabelScaleSlider != null)
			{
				worldLabelScaleSlider.lowValue = ClientWorldLabelSettings.MinimumScale;
				worldLabelScaleSlider.highValue = ClientWorldLabelSettings.MaximumScale;

				float scale = ClientWorldLabelSettings.Scale;
				worldLabelScaleSlider.SetValueWithoutNotify(scale);
				UpdateMultiplierLabel(worldLabelScaleValueLabel, scale);

				worldLabelScaleSlider.RegisterValueChangedCallback((evt) =>
				{
					ClientWorldLabelSettings.SetScale(evt.newValue);
					UpdateMultiplierLabel(worldLabelScaleValueLabel, evt.newValue);
				});
			}

			if (worldLabelOpacitySlider != null)
			{
				worldLabelOpacitySlider.lowValue = ClientWorldLabelSettings.MinimumOpacity;
				worldLabelOpacitySlider.highValue = ClientWorldLabelSettings.MaximumOpacity;

				float opacity = ClientWorldLabelSettings.Opacity;
				worldLabelOpacitySlider.SetValueWithoutNotify(opacity);
				UpdatePercentLabel(worldLabelOpacityValueLabel, opacity);

				worldLabelOpacitySlider.RegisterValueChangedCallback((evt) =>
				{
					ClientWorldLabelSettings.SetOpacity(evt.newValue);
					UpdatePercentLabel(worldLabelOpacityValueLabel, evt.newValue);
				});
			}

			if (worldLabelDistanceSlider != null)
			{
				worldLabelDistanceSlider.lowValue = ClientWorldLabelSettings.MinimumDistance;
				worldLabelDistanceSlider.highValue = ClientWorldLabelSettings.MaximumDistance;

				float distance = ClientWorldLabelSettings.Distance;
				worldLabelDistanceSlider.SetValueWithoutNotify(distance);
				UpdateMetreLabel(worldLabelDistanceValueLabel, distance);

				worldLabelDistanceSlider.RegisterValueChangedCallback((evt) =>
				{
					float value = Mathf.Round(evt.newValue);
					ClientWorldLabelSettings.SetDistance(value);
					UpdateMetreLabel(worldLabelDistanceValueLabel, value);
				});
			}

			if (worldLabelMaxSlider != null)
			{
				worldLabelMaxSlider.lowValue = ClientWorldLabelSettings.MinimumMaxVisible;
				worldLabelMaxSlider.highValue = ClientWorldLabelSettings.MaximumMaxVisible;

				int maximum = ClientWorldLabelSettings.MaxVisible;
				worldLabelMaxSlider.SetValueWithoutNotify(maximum);
				UpdateCountLabel(worldLabelMaxValueLabel, maximum);

				worldLabelMaxSlider.RegisterValueChangedCallback((evt) =>
				{
					// A count, so the stored value is an int; the slider itself is continuous.
					int value = Mathf.RoundToInt(evt.newValue);
					ClientWorldLabelSettings.SetMaxVisible(value);
					UpdateCountLabel(worldLabelMaxValueLabel, value);
				});
			}

			if (worldLabelOccludeToggle != null)
			{
				worldLabelOccludeToggle.SetValueWithoutNotify(ClientWorldLabelSettings.Occlude);
				worldLabelOccludeToggle.RegisterValueChangedCallback((evt) =>
					ClientWorldLabelSettings.SetOcclude(evt.newValue));
			}

			/* Nameplate rules. These reach ClientNameplateDisplay through the same OnChanged the
			 * layer listens to; the display applies them to characters rather than to the layer. */
			if (worldLabelNpcRangeSlider != null)
			{
				worldLabelNpcRangeSlider.lowValue = ClientWorldLabelSettings.MinimumNpcNameRange;
				worldLabelNpcRangeSlider.highValue = ClientWorldLabelSettings.MaximumNpcNameRange;

				float range = ClientWorldLabelSettings.NpcNameRange;
				worldLabelNpcRangeSlider.SetValueWithoutNotify(range);
				UpdateRangeLabel(worldLabelNpcRangeValueLabel, range);

				worldLabelNpcRangeSlider.RegisterValueChangedCallback((evt) =>
				{
					float value = Mathf.Round(evt.newValue);
					ClientWorldLabelSettings.SetNpcNameRange(value);
					UpdateRangeLabel(worldLabelNpcRangeValueLabel, value);
				});
			}

			if (worldLabelPlayerRangeSlider != null)
			{
				worldLabelPlayerRangeSlider.lowValue = ClientWorldLabelSettings.MinimumPlayerNameRange;
				worldLabelPlayerRangeSlider.highValue = ClientWorldLabelSettings.MaximumPlayerNameRange;

				float range = ClientWorldLabelSettings.PlayerNameRange;
				worldLabelPlayerRangeSlider.SetValueWithoutNotify(range);
				UpdateRangeLabel(worldLabelPlayerRangeValueLabel, range);

				worldLabelPlayerRangeSlider.RegisterValueChangedCallback((evt) =>
				{
					float value = Mathf.Round(evt.newValue);
					ClientWorldLabelSettings.SetPlayerNameRange(value);
					UpdateRangeLabel(worldLabelPlayerRangeValueLabel, value);
				});
			}

			if (worldLabelShowOwnToggle != null)
			{
				worldLabelShowOwnToggle.SetValueWithoutNotify(ClientWorldLabelSettings.ShowOwnName);
				worldLabelShowOwnToggle.RegisterValueChangedCallback((evt) =>
					ClientWorldLabelSettings.SetShowOwnName(evt.newValue));
			}
		}

		// ── Nameplates ──────────────────────────────────────────────

		/// <summary>
		/// Binds the nameplate appearance controls to <see cref="ClientNameplateSettings"/>.
		/// </summary>
		/// <remarks>
		/// <para>Separate from the world label rows above because the settings are separate: a
		/// nameplate is furniture the player looks past all day and a damage number is feedback
		/// they read for a second, and wanting one faint and the other loud is an ordinary
		/// preference. The draw distance and the hide-behind-geometry toggle stay shared and are
		/// not repeated here — see <see cref="ClientNameplateSettings"/>.</para>
		///
		/// <para>The background slider reaches zero, unlike the opacity one. Zero background is a
		/// real look — names over the world with no plate behind them — and the text stays either
		/// way, so nothing disappears at the end of the travel. Plate opacity stops at a fifth
		/// instead, because an invisible nameplate is what the ranges below are for and a slider
		/// that could reach it would be a second, much less discoverable way to turn nameplates
		/// off.</para>
		/// </remarks>
		private void InitializeNameplateSettings()
		{
			if (nameplateScaleSlider != null)
			{
				nameplateScaleSlider.lowValue = ClientNameplateSettings.MinimumScale;
				nameplateScaleSlider.highValue = ClientNameplateSettings.MaximumScale;

				float scale = ClientNameplateSettings.Scale;
				nameplateScaleSlider.SetValueWithoutNotify(scale);
				UpdateMultiplierLabel(nameplateScaleValueLabel, scale);

				nameplateScaleSlider.RegisterValueChangedCallback((evt) =>
				{
					ClientNameplateSettings.SetScale(evt.newValue);
					UpdateMultiplierLabel(nameplateScaleValueLabel, evt.newValue);
				});
			}

			if (nameplateOpacitySlider != null)
			{
				nameplateOpacitySlider.lowValue = ClientNameplateSettings.MinimumOpacity;
				nameplateOpacitySlider.highValue = ClientNameplateSettings.MaximumOpacity;

				float opacity = ClientNameplateSettings.Opacity;
				nameplateOpacitySlider.SetValueWithoutNotify(opacity);
				UpdatePercentLabel(nameplateOpacityValueLabel, opacity);

				nameplateOpacitySlider.RegisterValueChangedCallback((evt) =>
				{
					ClientNameplateSettings.SetOpacity(evt.newValue);
					UpdatePercentLabel(nameplateOpacityValueLabel, evt.newValue);
				});
			}

			if (nameplateBackgroundSlider != null)
			{
				nameplateBackgroundSlider.lowValue = ClientNameplateSettings.MinimumBackgroundOpacity;
				nameplateBackgroundSlider.highValue = ClientNameplateSettings.MaximumBackgroundOpacity;

				float background = ClientNameplateSettings.BackgroundOpacity;
				nameplateBackgroundSlider.SetValueWithoutNotify(background);
				UpdatePercentLabel(nameplateBackgroundValueLabel, background);

				nameplateBackgroundSlider.RegisterValueChangedCallback((evt) =>
				{
					ClientNameplateSettings.SetBackgroundOpacity(evt.newValue);
					UpdatePercentLabel(nameplateBackgroundValueLabel, evt.newValue);
				});
			}

			if (nameplateMaxSlider != null)
			{
				nameplateMaxSlider.lowValue = ClientNameplateSettings.MinimumMaxVisible;
				nameplateMaxSlider.highValue = ClientNameplateSettings.MaximumMaxVisible;

				int maximum = ClientNameplateSettings.MaxVisible;
				nameplateMaxSlider.SetValueWithoutNotify(maximum);
				UpdateCountLabel(nameplateMaxValueLabel, maximum);

				nameplateMaxSlider.RegisterValueChangedCallback((evt) =>
				{
					// A count, so the stored value is an int; the slider itself is continuous.
					int value = Mathf.RoundToInt(evt.newValue);
					ClientNameplateSettings.SetMaxVisible(value);
					UpdateCountLabel(nameplateMaxValueLabel, value);
				});
			}

			if (nameplateShowGuildToggle != null)
			{
				nameplateShowGuildToggle.SetValueWithoutNotify(ClientNameplateSettings.ShowGuild);
				nameplateShowGuildToggle.RegisterValueChangedCallback((evt) =>
					ClientNameplateSettings.SetShowGuild(evt.newValue));
			}

			if (nameplateShowTitlesToggle != null)
			{
				nameplateShowTitlesToggle.SetValueWithoutNotify(ClientNameplateSettings.ShowTitles);
				nameplateShowTitlesToggle.RegisterValueChangedCallback((evt) =>
					ClientNameplateSettings.SetShowTitles(evt.newValue));
			}

			if (nameplateShowIconsToggle != null)
			{
				nameplateShowIconsToggle.SetValueWithoutNotify(ClientNameplateSettings.ShowIcons);
				nameplateShowIconsToggle.RegisterValueChangedCallback((evt) =>
					ClientNameplateSettings.SetShowIcons(evt.newValue));
			}
		}

		/// <summary>Writes a whole number of metres into a label, or "Off" at zero.</summary>
		/// <remarks>
		/// Zero is a real setting for both nameplate ranges — target only — and "0 m" would read
		/// as a bug in the slider rather than as that choice.
		/// </remarks>
		private static void UpdateRangeLabel(Label label, float value)
		{
			if (label != null)
			{
				int metres = Mathf.RoundToInt(value);
				label.text = metres <= 0 ? "Off" : $"{metres} m";
			}
		}

		/// <summary>Writes a whole number of panel points into a label.</summary>
		private static void UpdatePixelLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = $"{Mathf.RoundToInt(value)} px";
			}
		}

		/// <summary>Writes a whole number of points into a label.</summary>
		private static void UpdatePointLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = $"{Mathf.RoundToInt(value)} pt";
			}
		}

		/// <summary>Writes a whole number of metres into a label.</summary>
		private static void UpdateMetreLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = $"{Mathf.RoundToInt(value)} m";
			}
		}

		/// <summary>Writes a softening width in screen pixels into a label: "Off" at none.</summary>
		private static void UpdateSofteningLabel(Label label, float value)
		{
			if (label != null)
			{
				int pixels = Mathf.RoundToInt(value);
				label.text = pixels <= 0 ? "Off" : $"{pixels} px";
			}
		}

		/// <summary>Writes a plain count into a label.</summary>
		private static void UpdateCountLabel(Label label, int value)
		{
			if (label != null)
			{
				label.text = value.ToString();
			}
		}

		/// <summary>Writes a multiplier into a label.</summary>
		/// <remarks>
		/// A multiplier rather than a percentage: labels are drawn this many times their authored
		/// size, and "100%" would read as a ceiling rather than as the middle of a range that runs
		/// to twice.
		/// </remarks>
		private static void UpdateMultiplierLabel(Label label, float value)
		{
			if (label != null)
			{
				label.text = $"{value:0.00}x";
			}
		}

		// ── Interface ───────────────────────────────────────────────

		/// <summary>
		/// Binds the interface scale and the window snap grid.
		/// </summary>
		/// <remarks>
		/// Both settings describe the panels themselves rather than anything in the world. The
		/// layout reset is the only way back from an arrangement the player cannot fix by dragging
		/// — a panel left in a corner of a monitor they no longer have, most obviously — so it is
		/// deliberately a plain, always-available button rather than something that only appears
		/// when a saved layout exists.
		/// </remarks>
		private void InitializeInterfaceSettings()
		{
			if (uiScaleSlider != null)
			{
				/* Detached first. This method is called again on the same elements after a UI
				 * profile is loaded, and assigning lowValue/highValue re-clamps the slider's
				 * current value — which raises a change event through whatever handler is still
				 * attached. That handler writes the value back and rescales every panel, so
				 * re-seeding the control could act as though the player had dragged it. */
				Detach(uiScaleSlider, uiScaleChanged);

				uiScaleSlider.lowValue = ClientSettings.MinimumUIScale;
				uiScaleSlider.highValue = ClientSettings.MaximumUIScale;

				float scale = ClientSettings.UIScale;
				uiScaleSlider.SetValueWithoutNotify(scale);
				UpdateScaleLabel(scale);

				uiScaleChanged = (evt) =>
				{
					/* Rounded to the nearest 5%. The slider is continuous and the value is shown
					 * as a percentage, so without this the read-out jitters through 103%, 104%,
					 * 103% under the player's hand — and every one of those is a configuration
					 * write and a relayout of every panel on screen. */
					float snapped = Mathf.Round(evt.newValue * 20.0f) / 20.0f;

					ClientSettings.UIScale = snapped;
					UpdateScaleLabel(snapped);

					if (!Mathf.Approximately(snapped, evt.newValue))
					{
						uiScaleSlider.SetValueWithoutNotify(snapped);
					}
				};
				uiScaleSlider.RegisterValueChangedCallback(uiScaleChanged);
			}

			if (snapSlider != null)
			{
				// Detached first, for the reason above.
				Detach(snapSlider, snapGridChanged);

				snapSlider.lowValue = 0.0f;
				snapSlider.highValue = UITKPanelPositions.MaxSnapGridSize;

				snapSlider.SetValueWithoutNotify(UITKPanelPositions.SnapGridSize);
				UpdateSnapValueLabel(UITKPanelPositions.SnapGridSize);

				snapGridChanged = (evt) =>
				{
					/* Whole points. A grid of 6.37 is not an alignment aid, and the value is shown
					 * to the player as a number of points. */
					float snapped = Mathf.Round(evt.newValue);

					UITKPanelPositions.SnapGridSize = snapped;
					UpdateSnapValueLabel(snapped);

					if (!Mathf.Approximately(snapped, evt.newValue))
					{
						// Put the rounded value back under the handle so it cannot drift.
						snapSlider.SetValueWithoutNotify(snapped);
					}
				};
				snapSlider.RegisterValueChangedCallback(snapGridChanged);
			}
		}

		// ── Chat ────────────────────────────────────────────────────

		/// <summary>
		/// Binds the chat font size slider to <see cref="ClientChatSettings"/>.
		/// </summary>
		/// <remarks>
		/// A control of its own rather than a second use of Interface Scale. That slider divides
		/// the panel asset's reference resolution, which resizes every panel and stops at 1.5x —
		/// so it cannot help a player who can read the HUD but not the chat log, and 1.5x of the
		/// old 12px line is 18px whether or not 18 was the size they needed. This one names the
		/// size directly, which also makes it the only control here a player can reason about
		/// without knowing what the default was.
		/// </remarks>
		private void InitializeChatSettings()
		{
			InitializeChatFormatSettings();

			if (chatFontSlider == null)
			{
				return;
			}

			chatFontSlider.lowValue = ClientChatSettings.MinimumFontSize;
			chatFontSlider.highValue = ClientChatSettings.MaximumFontSize;

			float size = ClientChatSettings.FontSize;
			chatFontSlider.SetValueWithoutNotify(size);
			UpdatePointLabel(chatFontValueLabel, size);

			chatFontSlider.RegisterValueChangedCallback((evt) =>
			{
				// A size, so the stored value is a whole point; the slider itself is continuous.
				float value = Mathf.Round(evt.newValue);
				ClientChatSettings.SetFontSize(value);
				UpdatePointLabel(chatFontValueLabel, value);

				/* The handle is moved onto the value that was stored, so a drag that lands on
				 * 14.4 does not leave it sitting between the ticks the read-out is naming. Same
				 * treatment the snap grid's slider gets, and safe inside the callback for the
				 * same reason: SetValueWithoutNotify raises nothing. */
				if (!Mathf.Approximately(value, evt.newValue))
				{
					chatFontSlider.SetValueWithoutNotify(value);
				}
			});
		}

		/// <summary>
		/// Binds the chat line-format rows (timestamps, their format, channel tags, grouping) to
		/// <see cref="ClientChatSettings"/>. The chat panel re-renders its log on each change, so
		/// the lines already on screen take the new format.
		/// </summary>
		/// <remarks>
		/// The format dropdown is greyed while timestamps are off, as the traffic graph row is
		/// while the network overlay is off: it has nothing to format.
		/// </remarks>
		private void InitializeChatFormatSettings()
		{
			if (chatTimestampFormatDropdown != null)
			{
				chatTimestampFormatDropdown.choices = new List<string>(ClientChatSettings.TimestampFormatLabels);
				chatTimestampFormatDropdown.SetValueWithoutNotify(
					ClientChatSettings.TimestampFormatLabels[(int)ClientChatSettings.Format]);
				chatTimestampFormatDropdown.SetEnabled(ClientChatSettings.ShowTimestamps);
				chatTimestampFormatDropdown.RegisterValueChangedCallback((evt) =>
				{
					// The index, not the label, for the reason the crosshair style dropdown gives.
					int index = chatTimestampFormatDropdown.index;
					if (index < 0 || index >= ClientChatSettings.TimestampFormatLabels.Length)
					{
						return;
					}
					ClientChatSettings.SetFormat((ClientChatSettings.TimestampFormat)index);
				});
			}

			if (chatTimestampsToggle != null)
			{
				chatTimestampsToggle.SetValueWithoutNotify(ClientChatSettings.ShowTimestamps);
				chatTimestampsToggle.RegisterValueChangedCallback((evt) =>
				{
					ClientChatSettings.SetShowTimestamps(evt.newValue);
					chatTimestampFormatDropdown?.SetEnabled(evt.newValue);
				});
			}

			if (chatChannelTagsToggle != null)
			{
				chatChannelTagsToggle.SetValueWithoutNotify(ClientChatSettings.ShowChannelTags);
				chatChannelTagsToggle.RegisterValueChangedCallback((evt) =>
					ClientChatSettings.SetShowChannelTags(evt.newValue));
			}

			if (chatGroupToggle != null)
			{
				chatGroupToggle.SetValueWithoutNotify(ClientChatSettings.GroupMessages);
				chatGroupToggle.RegisterValueChangedCallback((evt) =>
					ClientChatSettings.SetGroupMessages(evt.newValue));
			}
		}

		/// <summary>
		/// Binds the MAP rows: whether each map labels NPCs with their names and their titles. The maps read
		/// the settings on every marker collection, so a change shows within a quarter of a second.
		/// </summary>
		private void InitializeMapLabelSettings()
		{
			BindSettingToggle(mapWorldNpcNamesToggle, ClientSettings.WorldMapNpcNamesKey, ClientSettings.WorldMapNpcNames);
			BindSettingToggle(mapWorldNpcTitlesToggle, ClientSettings.WorldMapNpcTitlesKey, ClientSettings.WorldMapNpcTitles);
			BindSettingToggle(mapMinimapNpcNamesToggle, ClientSettings.MinimapNpcNamesKey, ClientSettings.MinimapNpcNames);
			BindSettingToggle(mapMinimapNpcTitlesToggle, ClientSettings.MinimapNpcTitlesKey, ClientSettings.MinimapNpcTitles);
		}

		/// <summary>Shows a boolean setting on a toggle and writes it back when the toggle changes.</summary>
		private static void BindSettingToggle(Toggle toggle, string key, bool value)
		{
			if (toggle == null)
			{
				return;
			}
			toggle.SetValueWithoutNotify(value);
			toggle.RegisterValueChangedCallback((evt) => ClientSettings.Set(key, evt.newValue));
		}

		// ── Colour vision ───────────────────────────────────────────

		/// <summary>The colour vision choices, indexed by <see cref="ColorVisionMode"/>.</summary>
		private static readonly List<string> ColorVisionChoices = new List<string>
		{
			"Normal",
			"Protanopia (red-weak)",
			"Deuteranopia (green-weak)",
			"Tritanopia (blue-weak)",
		};

		/// <summary>
		/// Binds the ACCESSIBILITY rows to <see cref="ClientColorVisionSettings"/>. The colour vision repaints
		/// every panel and the meaningful colours at once; the filter is read by its renderer feature each frame.
		/// The filter rows are greyed while the vision is Normal, when the filter has nothing to correct.
		/// </summary>
		private void InitializeColorVision()
		{
			if (colorVisionDropdown != null)
			{
				colorVisionDropdown.choices = ColorVisionChoices;
				colorVisionDropdown.SetValueWithoutNotify(ColorVisionChoices[(int)ClientColorVisionSettings.Mode]);
				colorVisionDropdown.RegisterValueChangedCallback((evt) =>
				{
					int index = ColorVisionChoices.IndexOf(evt.newValue);
					if (index >= 0)
					{
						ClientColorVisionSettings.SetMode((ColorVisionMode)index);
						UpdateColorFilterRows();
					}
				});
			}

			if (colorFilterToggle != null)
			{
				colorFilterToggle.SetValueWithoutNotify(ClientColorVisionSettings.FilterEnabled);
				colorFilterToggle.RegisterValueChangedCallback((evt) =>
				{
					ClientColorVisionSettings.SetFilterEnabled(evt.newValue);
					UpdateColorFilterRows();
				});
			}

			if (colorFilterStrengthSlider != null)
			{
				float strength = ClientColorVisionSettings.FilterStrength;
				colorFilterStrengthSlider.SetValueWithoutNotify(strength);
				UpdatePercentLabel(colorFilterStrengthValueLabel, strength);
				colorFilterStrengthSlider.RegisterValueChangedCallback((evt) =>
				{
					ClientColorVisionSettings.SetFilterStrength(evt.newValue);
					UpdatePercentLabel(colorFilterStrengthValueLabel, evt.newValue);
				});
			}

			UpdateColorFilterRows();
		}

		/// <summary>Greys the filter rows while they would do nothing.</summary>
		private void UpdateColorFilterRows()
		{
			bool vision = ClientColorVisionSettings.Mode != ColorVisionMode.Normal;
			colorFilterToggle?.SetEnabled(vision);
			colorFilterStrengthSlider?.SetEnabled(vision && ClientColorVisionSettings.FilterEnabled);
		}

		// ── Network statistics ──────────────────────────────────────

		/// <summary>
		/// Binds the two network statistics rows to <see cref="ClientNetworkStatsSettings"/>.
		/// </summary>
		/// <remarks>
		/// Writes go through the settings class, not straight to <see cref="ClientSettings"/>, for
		/// the crosshair's reason: the overlay is a separate document that only reacts to that
		/// class's change event. The graph row is disabled, not hidden, while the overlay is off:
		/// its value is still the player's choice and still what the overlay will draw when it
		/// comes back, and a row that vanished would hide that.
		/// </remarks>
		private void InitializeNetworkStatsSettings()
		{
			if (netStatsEnabledToggle != null)
			{
				// Without notify: assigning `value` raises the callback, which writes back to the
				// file this was just read from. See InitializeBrightness.
				netStatsEnabledToggle.SetValueWithoutNotify(ClientNetworkStatsSettings.Enabled);
				netStatsEnabledToggle.RegisterValueChangedCallback((evt) =>
				{
					ClientNetworkStatsSettings.SetEnabled(evt.newValue);
					netStatsGraphToggle?.SetEnabled(evt.newValue);
				});
			}

			if (netStatsGraphToggle != null)
			{
				netStatsGraphToggle.SetValueWithoutNotify(ClientNetworkStatsSettings.ShowGraph);
				netStatsGraphToggle.SetEnabled(ClientNetworkStatsSettings.Enabled);
				netStatsGraphToggle.RegisterValueChangedCallback((evt) =>
					ClientNetworkStatsSettings.SetShowGraph(evt.newValue));
			}
		}

		// ── Hotbars ─────────────────────────────────────────────────

		/// <summary>
		/// Binds the hotbar layout dropdown to <see cref="ClientHotbarSettings"/>, or hides the
		/// section when the game has a single bar.
		/// </summary>
		/// <remarks>
		/// Hidden rather than disabled for a single-bar game: both layouts of one bar are the same
		/// bar in the same place, and a choice that changes nothing reads as a broken control. The
		/// bar count is a compile-time game setting, so whichever way this goes it goes for the
		/// whole session.
		/// <para>
		/// Written through <see cref="ClientHotbarSettings.SetLayout"/>, which raises the event the
		/// hotkey bar and every panel stacked above it listen to — they are separate documents, and
		/// without it a switch to Paged would leave them lifted over rows that are no longer drawn
		/// until the next scene load.
		/// </para>
		/// </remarks>
		private void InitializeHotbarSettings()
		{
			if (hotbarSection != null)
			{
				hotbarSection.style.display = ClientHotbarSettings.BarCount > 1 ? DisplayStyle.Flex : DisplayStyle.None;
			}

			if (hotbarLayoutDropdown == null)
			{
				return;
			}

			hotbarLayoutDropdown.choices = new List<string>(ClientHotbarSettings.LayoutLabels);
			hotbarLayoutDropdown.SetValueWithoutNotify(
				ClientHotbarSettings.LayoutLabels[(int)ClientHotbarSettings.Layout]);

			hotbarLayoutDropdown.RegisterValueChangedCallback((evt) =>
			{
				// The index, not the label, for the reason the crosshair style dropdown gives.
				int index = hotbarLayoutDropdown.index;
				if (index < 0 || index >= ClientHotbarSettings.LayoutLabels.Length)
				{
					return;
				}
				ClientHotbarSettings.SetLayout((ClientHotbarSettings.HotbarLayout)index);
			});
		}

		/// <summary>Writes the interface scale beside its slider.</summary>
		private void UpdateScaleLabel(float scale)
		{
			if (uiScaleValueLabel == null)
			{
				return;
			}
			uiScaleValueLabel.text = $"{Mathf.RoundToInt(scale * 100.0f)}%";
		}

		/// <summary>
		/// Writes the snap grid's value beside its slider.
		/// </summary>
		/// <param name="size">Grid size in panel points; zero means snapping is off.</param>
		private void UpdateSnapValueLabel(float size)
		{
			if (snapValueLabel == null)
			{
				return;
			}

			snapValueLabel.text = size <= 0.0f ? "Off" : $"{Mathf.RoundToInt(size)} px";
		}

		/// <summary>Returns every panel to the position its stylesheet gives it.</summary>
		private void ResetPanelPositions()
		{
			UIManager.ResetAllPanelPositions();
			SetProfileStatus("Window positions reset.");
		}

		// ── Colours ─────────────────────────────────────────────────

		/// <summary>Builds one row per themeable colour, each opening the shared colour picker.</summary>
		private void InitializeColorSettings()
		{
			if (colorList == null)
			{
				Log.Error("UITKOptions", "Colour settings container is missing.");
				return;
			}

			colorList.Clear();

			for (int i = 0; i < UITKTheme.ColorNames.Length; ++i)
			{
				string name = UITKTheme.ColorNames[i];
				string label = i < ColorLabels.Length ? ColorLabels[i] : name;

				VisualElement row = new VisualElement();
				row.AddToClassList("options-row");

				Label caption = new Label(label);
				caption.AddToClassList("fish-label");
				caption.AddToClassList("options-row-label");
				row.Add(caption);

				VisualElement swatch = new VisualElement { name = $"swatch-{name}" };
				swatch.AddToClassList("options-swatch");
				colorSwatches[i] = swatch;
				row.Add(swatch);

				Button edit = new Button { text = "Change" };
				edit.AddToClassList("fish-button");
				edit.AddToClassList("options-swatch-btn");

				string capturedName = name;
				int capturedIndex = i;
				edit.clicked += () => OpenColorPicker(capturedName, capturedIndex);
				row.Add(edit);

				colorList.Add(row);
			}

			RefreshSwatches();
		}

		/// <summary>
		/// Opens the shared colour picker for one themeable colour.
		/// </summary>
		/// <param name="name">One of <see cref="UITKTheme.ColorNames"/>.</param>
		/// <param name="index">Index of the colour, for updating its swatch.</param>
		/// <remarks>
		/// The picker reports every change as the player drags, which is once a frame. The swatch —
		/// the one piece of feedback that has to be immediate — is updated inline; the file write
		/// and the theme reload are debounced, because each one is a full file rewrite and a walk
		/// of every registered panel's visual tree respectively.
		/// </remarks>
		private void OpenColorPicker(string name, int index)
		{
			if (!UIManager.TryGetTK("UIColorPicker", out UITKColorPicker picker))
			{
				Log.Error("UITKOptions", "Colour picker is unavailable; cannot edit theme colours.");
				return;
			}

			Color start = ResolveCurrent(name);
			picker.Open(start, (chosen) =>
			{
				UITKTheme.Write(Configuration.GlobalSettings, name, chosen);
				ClientSettings.RequestSave();

				if (index >= 0 && index < colorSwatches.Length && colorSwatches[index] != null)
				{
					colorSwatches[index].style.backgroundColor = chosen;
					colorSwatches[index].EnableInClassList("options-swatch--unset", false);
				}

				RequestThemeReload();
			});
		}

		/// <summary>Clears every colour override, returning the UI to the stylesheet defaults.</summary>
		private void ResetColors()
		{
			for (int i = 0; i < UITKTheme.ColorNames.Length; ++i)
			{
				UITKTheme.Clear(Configuration.GlobalSettings, UITKTheme.ColorNames[i]);
			}
			ClientSettings.RequestSave();

			// A one-off action, so there is nothing to coalesce; apply it immediately.
			themeReloadPending = true;
			FlushThemeReload();
		}

		/// <summary>
		/// Reads the colour currently in force for a theme name.
		/// </summary>
		/// <param name="name">One of <see cref="UITKTheme.ColorNames"/>.</param>
		/// <returns>The overridden colour, or white when none is set.</returns>
		private static Color ResolveCurrent(string name)
		{
			UITKTheme theme = UITKThemeManager.Current;
			if (theme == null || !theme.HasOverride(name))
			{
				return Color.white;
			}

			switch (name)
			{
				case "Primary":      return theme.Primary;
				case "Secondary":    return theme.Secondary;
				case "Highlight":    return theme.Highlight;
				case "Background":   return theme.Background;
				case "Text":         return theme.Text;
				case "Health":       return theme.Health;
				case "Mana":         return theme.Mana;
				case "Stamina":      return theme.Stamina;
				case "Crosshair":    return theme.Crosshair;
				case "TooltipLabel": return theme.TooltipLabel;
				case "ScrollTrack":  return theme.ScrollTrack;
				case "ScrollThumb":  return theme.ScrollThumb;
				default:             return Color.white;
			}
		}

		/// <summary>Repaints every colour swatch from the theme currently in force.</summary>
		private void RefreshSwatches()
		{
			UITKTheme theme = UITKThemeManager.Current;
			for (int i = 0; i < colorSwatches.Length && i < UITKTheme.ColorNames.Length; ++i)
			{
				VisualElement swatch = colorSwatches[i];
				if (swatch == null)
				{
					continue;
				}

				bool overridden = theme != null && theme.HasOverride(i);
				if (overridden)
				{
					swatch.style.backgroundColor = ResolveCurrent(UITKTheme.ColorNames[i]);
				}
				else
				{
					// No override: let the stylesheet show the "unset" swatch appearance.
					swatch.style.backgroundColor = StyleKeyword.Null;
				}
				swatch.EnableInClassList("options-swatch--unset", !overridden);
			}
		}

		// ── UI profiles ─────────────────────────────────────────────

		/// <summary>Fills in the profile section's static parts.</summary>
		private void InitializeProfileSection()
		{
			Label path = Root.Q<Label>(PROFILE_PATH_NAME);
			if (path != null)
			{
				path.text = UIProfile.ProfileDirectory;
			}

			RefreshProfileList();
			SetProfileStatus(string.Empty);
		}

		/// <summary>Re-reads the profile folder and repopulates the dropdown.</summary>
		private void RefreshProfileList()
		{
			if (profileDropdown == null)
			{
				return;
			}

			string previous = profileDropdown.value;
			List<string> names = UIProfile.List();

			if (names.Count == 0)
			{
				/* A placeholder rather than an empty dropdown. An empty DropdownField renders as a
				 * blank box with no indication of whether it is loading, broken, or simply has
				 * nothing in it. */
				profileDropdown.choices = new List<string> { "(no saved profiles)" };
				profileDropdown.index = 0;
				profileDropdown.SetEnabled(false);
				return;
			}

			profileDropdown.SetEnabled(true);
			profileDropdown.choices = names;

			int index = previous != null ? names.IndexOf(previous) : -1;
			profileDropdown.index = index >= 0 ? index : 0;
		}

		/// <summary>The profile the dropdown is pointing at, or null when there is none.</summary>
		private string SelectedProfile()
		{
			if (profileDropdown == null || !profileDropdown.enabledSelf)
			{
				return null;
			}

			int index = profileDropdown.index;
			List<string> choices = profileDropdown.choices as List<string>;
			if (choices == null || index < 0 || index >= choices.Count)
			{
				return null;
			}
			return choices[index];
		}

		/// <summary>Applies the selected profile to the running client.</summary>
		private void OnProfileLoad()
		{
			string name = SelectedProfile();
			if (string.IsNullOrEmpty(name))
			{
				SetProfileStatus("There is no saved profile to load.");
				return;
			}

			if (!UIProfile.Load(name, out string error))
			{
				SetProfileStatus(error);
				return;
			}

			/* The panel's own controls describe values the profile has just replaced, so they are
			 * re-seeded from the new state rather than left showing the old one. */
			InitializeInterfaceSettings();
			InitializeColorSettings();

			SetProfileStatus($"Loaded '{name}'.");
		}

		/// <summary>Asks for a name, then writes the current interface to a profile.</summary>
		/// <remarks>
		/// Overwriting an existing profile is allowed but confirmed. The dialog offers no file
		/// browser, so the only way to discover that a name is taken is to be told.
		/// </remarks>
		private void OnProfileSave()
		{
			if (!UIManager.TryGetTK("UIDialogInputBox", out UITKDialogInputBox input))
			{
				SetProfileStatus("The name dialog is unavailable.");
				return;
			}

			input.Open("Name this UI profile:", (name) =>
			{
				if (!UIProfile.IsValidName(name, out string reason))
				{
					SetProfileStatus(reason);
					return;
				}

				if (UIProfile.Exists(name) && UIManager.TryGetTK("UIDialogBox", out UITKDialogBox confirm))
				{
					confirm.Open($"'{name}' already exists. Replace it?", () => WriteProfile(name));
					return;
				}

				WriteProfile(name);
			});
		}

		/// <summary>Writes a profile and reports the outcome.</summary>
		private void WriteProfile(string name)
		{
			if (!UIProfile.Save(name, out string error))
			{
				SetProfileStatus(error);
				return;
			}

			RefreshProfileList();

			if (profileDropdown != null && profileDropdown.enabledSelf)
			{
				List<string> choices = profileDropdown.choices as List<string>;
				int index = choices != null ? choices.IndexOf(name) : -1;
				if (index >= 0)
				{
					profileDropdown.index = index;
				}
			}

			SetProfileStatus($"Saved '{name}'.");
		}

		/// <summary>Deletes the selected profile, after confirmation.</summary>
		private void OnProfileDelete()
		{
			string name = SelectedProfile();
			if (string.IsNullOrEmpty(name))
			{
				SetProfileStatus("There is no saved profile to delete.");
				return;
			}

			/* Confirmed, because it deletes a file and there is no undo. Delete sits beside Load in
			 * the same row, which is exactly the arrangement a mis-aimed click punishes. */
			if (!UIManager.TryGetTK("UIDialogBox", out UITKDialogBox confirm))
			{
				SetProfileStatus("The confirmation dialog is unavailable.");
				return;
			}

			confirm.Open($"Delete the UI profile '{name}'?", () =>
			{
				if (!UIProfile.Delete(name, out string error))
				{
					SetProfileStatus(error);
					return;
				}

				RefreshProfileList();
				SetProfileStatus($"Deleted '{name}'.");
			});
		}

		/// <summary>Writes the profile section's status line.</summary>
		private void SetProfileStatus(string text)
		{
			if (profileStatus != null)
			{
				profileStatus.text = text ?? string.Empty;
			}
		}

		// ── Key bindings ────────────────────────────────────────────

		/// <summary>
		/// Builds one row per rebindable binding in the Player action map.
		/// </summary>
		/// <remarks>
		/// Composite parts get their own row (Move / Up, Move / Down, …) because that is where the
		/// keys a player actually wants to change live. The composite header itself is not a
		/// binding and is skipped.
		/// <para>
		/// The action map exists from the client's boot phase onwards, so this works on the login
		/// screen as well as in the world. The "not available yet" message below is a fallback for
		/// a scene that comes up without the boot phase having run.
		/// </para>
		/// </remarks>
		private void InitializeControlsSection()
		{
			if (controlsList == null)
			{
				Log.Error("UITKOptions", "Controls container is missing.");
				return;
			}

			/* A rebind in progress belongs to a row that is about to be destroyed. Left running, it
			 * would complete against a Button that is no longer in any visual tree — the override
			 * would be applied and saved correctly, but the row the player is looking at would go
			 * on showing the old key until something else redrew it. This method is called on every
			 * open and by Reset All Keys, so the case is routine rather than exotic. */
			CancelActiveRebind();

			controlsList.Clear();
			SetControlsStatus(string.Empty);

			InputActionMap map = ResolvePlayerActionMap();
			if (map == null)
			{
				SetControlsStatus("Key bindings are unavailable - the input system has not started.");
				return;
			}

			foreach (InputAction action in map.actions)
			{
				for (int i = 0; i < action.bindings.Count; ++i)
				{
					InputBinding binding = action.bindings[i];
					if (binding.isComposite)
					{
						// A header, not a binding. Its parts follow and get their own rows.
						continue;
					}
					if (IsNonRebindable(binding))
					{
						continue;
					}

					controlsList.Add(BuildBindingRow(action, i, binding));
				}
			}

			RefreshConflictHighlighting();
		}

		/// <summary>
		/// True for bindings that cannot meaningfully be rebound to a key.
		/// </summary>
		/// <remarks>
		/// Pointer position and delta are continuously changing analogue controls; an interactive
		/// rebind would capture one the instant the mouse moved. They are also not something a
		/// player rebinds.
		/// </remarks>
		private static bool IsNonRebindable(InputBinding binding)
		{
			string path = binding.effectivePath;
			if (string.IsNullOrEmpty(path))
			{
				/* An unbound binding is still worth a row — that is the row you use to bind it, and
				 * resolving a conflict can leave a binding deliberately unbound. */
				return false;
			}
			return path.EndsWith("/position") || path.EndsWith("/delta");
		}

		/// <summary>Resolves the editable action map, or null when input has not been created yet.</summary>
		private static InputActionMap ResolvePlayerActionMap()
		{
			/* Created on demand rather than reported missing. The boot phase normally builds it,
			 * but the panel is reachable from scenes that come up without one and an empty Key
			 * Bindings tab reads as a broken panel. Creating the asset does not enable any map, so
			 * this cannot make the world's input live from the login screen. */
			PlayerInputController.EnsureControlsCreated();

			PlayerControls controls = PlayerInputController.Controls;
			if (controls == null || controls.asset == null)
			{
				return null;
			}
			return controls.asset.FindActionMap(PlayerActionMapName, throwIfNotFound: false);
		}

		/// <summary>Builds the row for a single binding: its name, its key, and a per-binding reset.</summary>
		private VisualElement BuildBindingRow(InputAction action, int bindingIndex, InputBinding binding)
		{
			VisualElement row = new VisualElement();
			row.AddToClassList("options-row");

			Label label = new Label(DescribeBinding(action, binding));
			label.AddToClassList("fish-label");
			label.AddToClassList("options-row-label");
			row.Add(label);

			Button bindButton = new Button { name = $"bind-{action.name}-{bindingIndex}" };
			bindButton.AddToClassList("fish-button");
			bindButton.AddToClassList("options-bind-btn");
			bindButton.text = DisplayStringFor(action, bindingIndex);

			InputAction capturedAction = action;
			int capturedIndex = bindingIndex;
			bindButton.clicked += () => BeginRebind(capturedAction, capturedIndex, bindButton);
			row.Add(bindButton);

			Button resetButton = new Button { text = "Reset" };
			resetButton.AddToClassList("fish-button");
			resetButton.AddToClassList("options-bind-reset");
			resetButton.clicked += () =>
			{
				/* Cancelled first. Resetting a row while ANOTHER row is listening would otherwise
				 * leave that rebind running with its own row still marked as listening. */
				CancelActiveRebind();

				string previousOverride = capturedAction.bindings[capturedIndex].overridePath;
				capturedAction.RemoveBindingOverride(capturedIndex);

				string defaultKey = DisplayStringFor(capturedAction, capturedIndex);

				/* A reset is checked like any other change. The shipped key may be one the player
				 * has since given to something else, and a reset that reintroduced the duplicate
				 * would be a hole in "no duplicates" that is reached by pressing a button labelled
				 * "restore" — the last place a player would look for the cause. Reset All Keys is
				 * the unconditional way back: it restores every row at once, so the state it
				 * produces is the shipped one and cannot collide with itself. */
				if (TryFindConflict(capturedAction, capturedIndex, out string conflictName))
				{
					RejectDuplicate(capturedAction, capturedIndex, previousOverride, defaultKey, conflictName);
					return;
				}

				bindButton.text = defaultKey;
				PersistBindings();
				RefreshConflictHighlighting();
				SetControlsStatus($"{DescribeBinding(capturedAction, capturedAction.bindings[capturedIndex])} restored to {defaultKey}.");
			};
			row.Add(resetButton);

			return row;
		}

		/// <summary>
		/// The player-facing name of a binding.
		/// </summary>
		/// <remarks>
		/// Most actions have two bindings — one keyboard, one gamepad — and both get a row. Without
		/// the device in the caption the two rows are identical, and the player cannot tell which
		/// one they are about to change.
		/// </remarks>
		private static string DescribeBinding(InputAction action, InputBinding binding)
		{
			string name = DisplayNameFor(action.name);
			if (binding.isPartOfComposite && !string.IsNullOrEmpty(binding.name))
			{
				/* A composite part keeps its own name verbatim: Up, Down, Left, Right are already
				 * the words a player expects on a movement row. */
				name = $"{name} / {binding.name}";
			}

			return IsGamepadBinding(binding) ? name + "  (Gamepad)" : name;
		}

		/// <summary>
		/// Whether a binding belongs to a gamepad rather than to the keyboard and mouse.
		/// </summary>
		/// <param name="binding">The binding to classify.</param>
		/// <remarks>
		/// The control scheme group is preferred over the path because it survives the binding
		/// being unbound: a row left with no path — which resolving a conflict can produce — still
		/// knows which device it belongs to, and so still restricts what a rebind may capture. The
		/// path is the fallback for a binding authored without a group.
		/// </remarks>
		private static bool IsGamepadBinding(InputBinding binding)
		{
			string groups = binding.groups;
			if (!string.IsNullOrEmpty(groups))
			{
				return groups.IndexOf("Gamepad", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
					groups.IndexOf("Joystick", System.StringComparison.OrdinalIgnoreCase) >= 0;
			}

			string path = binding.effectivePath;
			return !string.IsNullOrEmpty(path) &&
				(path.StartsWith("<Gamepad>", System.StringComparison.Ordinal) ||
				 path.StartsWith("<Joystick>", System.StringComparison.Ordinal));
		}

		/// <summary>Human-readable name of the key a binding currently resolves to.</summary>
		/// <remarks>
		/// Two sources, tried in order. The display string asks the live device, so a key reads
		/// the way the player's own keyboard layout names it. The layout name is what the Input
		/// System registers for the control path, and is only used when the device's answer has
		/// nothing printable in it — see <see cref="ReadableKeyName"/>.
		/// </remarks>
		private static string DisplayStringFor(InputAction action, int bindingIndex)
		{
			string display = action.GetBindingDisplayString(bindingIndex);
			string layoutName = InputControlPath.ToHumanReadableString(
				action.bindings[bindingIndex].effectivePath,
				InputControlPath.HumanReadableStringOptions.OmitDevice);
			return ReadableKeyName(display, layoutName);
		}

		/// <summary>
		/// Picks the name to print for a key: the device's own name when it can be read, else the
		/// layout's name, else "Unbound".
		/// </summary>
		/// <param name="display">What <c>GetBindingDisplayString</c> returned. May be null.</param>
		/// <param name="layoutName">What the control path's layout calls the key. May be null.</param>
		/// <remarks>
		/// The device's name for a key is whatever the operating system reports for it, and for
		/// keys that do not type a character that is the character they send: Escape came back as
		/// the ESC control character, which the UI font draws as a hollow box, so every row bound
		/// to Escape — Cancel, Close Last UI — showed a square. Space comes back as a space
		/// and printed a blank button. A name with no visible character in it is not a name, so
		/// those fall through to the layout's word for the key.
		/// </remarks>
		private static string ReadableKeyName(string display, string layoutName)
		{
			if (HasPrintableText(display))
			{
				return display;
			}
			if (HasPrintableText(layoutName))
			{
				return layoutName;
			}
			return "Unbound";
		}

		/// <summary>True when at least one character in the text is something a font can draw.</summary>
		private static bool HasPrintableText(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return false;
			}
			for (int i = 0; i < text.Length; ++i)
			{
				char c = text[i];
				if (char.IsWhiteSpace(c) || char.IsControl(c))
				{
					continue;
				}
				switch (char.GetUnicodeCategory(c))
				{
					case System.Globalization.UnicodeCategory.Format:
					case System.Globalization.UnicodeCategory.PrivateUse:
					case System.Globalization.UnicodeCategory.OtherNotAssigned:
						continue;
				}
				return true;
			}
			return false;
		}

		/// <summary>
		/// Starts listening for the key that should drive a binding.
		/// </summary>
		/// <remarks>
		/// <para>The action is disabled for the duration. An enabled action fires its callbacks
		/// while the rebind is capturing, so pressing a key to bind it also performs whatever it is
		/// currently bound to.</para>
		/// <para>Candidates are restricted to the row's own device. Without that, rebinding the
		/// "(Gamepad)" row of an action with a key on the keyboard silently produced a keyboard
		/// binding sitting in the Gamepad control scheme: it worked, the row's caption still said
		/// Gamepad, and the duplicate was invisible to the player and to control-scheme
		/// switching.</para>
		/// </remarks>
		private void BeginRebind(InputAction action, int bindingIndex, Button bindButton)
		{
			if (activeRebind != null)
			{
				/* The listening button has to be read BEFORE cancelling, because cancelling raises
				 * OnCancel, which clears activeRebindButton to null. Comparing afterwards compared
				 * against null, never matched, and so a second press on the listening row cancelled
				 * the rebind and immediately started a new one — the row could not be switched off. */
				bool sameRow = ReferenceEquals(bindButton, activeRebindButton);

				CancelActiveRebind();

				if (sameRow)
				{
					// A second press on the listening row cancels; anywhere else starts a new one.
					return;
				}
			}

			/* The override in force before this attempt, so a rejected rebind can be undone
			 * exactly. Null means "no override, the asset's own binding"; an empty string means
			 * "deliberately unbound", which is a state resolving a conflict can produce — so this
			 * is distinguished with a null check and NOT with IsNullOrEmpty, which would silently
			 * turn an unbound row back into its shipped default. */
			string previousOverride = action.bindings[bindingIndex].overridePath;
			bool gamepadRow = IsGamepadBinding(action.bindings[bindingIndex]);

			bool wasEnabled = action.enabled;
			action.Disable();

			InputActionRebindingExtensions.RebindingOperation operation = null;
			try
			{
				operation = action.PerformInteractiveRebinding(bindingIndex)
					.WithTimeout(RebindTimeoutSeconds)

					/* No cancel control, deliberately — Escape and ~ are polled instead, in
					 * PollRebindKeys. An empty string clears the one PerformInteractiveRebinding
					 * arms by itself for actions whose expected control type is not "Button", so
					 * every row behaves the same way whatever it is bound to.
					 *
					 * The reason is that a cancel control is NOT suppressed. RebindingOperation
					 * only marks an event handled when some control in it became a candidate, and
					 * it breaks out of that loop the moment the cancel control matches — before
					 * anything sets the suppress flag. So Escape would cancel the rebind and then
					 * carry on into the game, where CloseLastUI is bound to it: one press both
					 * cancelled the rebind and closed the settings window the player was still
					 * using, directly contradicting the "Escape cancels" hint on the row.
					 *
					 * Polling puts the cancel in Update, which runs after the action callbacks
					 * have already fired — so the rebind is still live while UIManager decides
					 * what Escape meant, and UITKOptions.ConsumesEscape can claim it. */
					.WithCancelingThrough(string.Empty);

				for (int i = 0; i < ExcludedRebindControls.Length; ++i)
				{
					operation = operation.WithControlsExcluding(ExcludedRebindControls[i]);
				}

				// Repeated calls are OR-ed together: a candidate is accepted if any path matches.
				if (gamepadRow)
				{
					operation = operation
						.WithControlsHavingToMatchPath("<Gamepad>")
						.WithControlsHavingToMatchPath("<Joystick>");
				}
				else
				{
					operation = operation
						.WithControlsHavingToMatchPath("<Keyboard>")
						.WithControlsHavingToMatchPath("<Mouse>");
				}

				operation
					.OnCancel(op => FinishRebind(action, bindingIndex, bindButton, wasEnabled, previousOverride, op, canceled: true))
					.OnComplete(op => FinishRebind(action, bindingIndex, bindButton, wasEnabled, previousOverride, op, canceled: false));

				/* Armed BEFORE Start, so the callbacks above always observe consistent state. They
				 * clear these fields, and setting them afterwards would resurrect a finished
				 * operation as the "active" one if the rebind ever resolved inside Start. */
				activeRebind = operation;
				activeRebindButton = bindButton;
				activeRebindAction = action;
				activeRebindIndex = bindingIndex;

				bindButton.AddToClassList("options-bind-btn--listening");
				bindButton.text = "Press a key...";
				SetControlsStatus(gamepadRow
					? "Listening for a gamepad control.  Esc or ~ cancels  ·  Backspace clears this binding."
					: "Listening for a key.  Esc or ~ cancels  ·  Backspace clears this binding.");

				operation.Start();
			}
			catch (System.Exception ex)
			{
				/* Anything thrown while arming leaves the action disabled and the row marked as
				 * listening for the rest of the session — the action stops responding in the world
				 * and the only visible symptom is a settings row stuck on "Press a key…". Unwind
				 * completely instead. */
				Log.Error("UITKOptions", $"Could not start rebinding '{action.name}'.", ex);

				operation?.Dispose();
				ClearRebindContext();

				bindButton.RemoveFromClassList("options-bind-btn--listening");
				bindButton.text = DisplayStringFor(action, bindingIndex);
				SetControlsStatus("That binding could not be changed.");

				if (wasEnabled)
				{
					action.Enable();
				}
				return;
			}
		}

		/// <summary>
		/// Completes or cancels a rebind, applies conflict handling, and restores the row.
		/// </summary>
		/// <remarks>
		/// The operation is disposed and the action re-enabled up front, before anything that can
		/// take time. Resolving a conflict asks the player a question, and the answer arrives on a
		/// later frame — deferring the teardown behind that would leave the action disabled, and
		/// therefore dead in the world, for as long as the dialog was on screen.
		/// </remarks>
		private void FinishRebind(InputAction action, int bindingIndex, Button bindButton,
			bool wasEnabled, string previousOverride,
			InputActionRebindingExtensions.RebindingOperation operation, bool canceled)
		{
			ClearRebindContext();

			bindButton.RemoveFromClassList("options-bind-btn--listening");
			bindButton.text = DisplayStringFor(action, bindingIndex);

			operation.Dispose();
			if (wasEnabled)
			{
				action.Enable();
			}

			if (canceled)
			{
				SetControlsStatus("Rebinding cancelled.");
				RefreshConflictHighlighting();
				return;
			}

			string chosenKey = DisplayStringFor(action, bindingIndex);

			/* Conflict detection runs after the override is applied, because the effective path is
			 * what has to be compared and that is only known once it is. */
			if (!TryFindConflict(action, bindingIndex, out string conflictName))
			{
				PersistBindings();
				SetControlsStatus($"{DescribeBinding(action, action.bindings[bindingIndex])} is now {chosenKey}.");
				RefreshConflictHighlighting();
				return;
			}

			RejectDuplicate(action, bindingIndex, previousOverride, chosenKey, conflictName);
		}

		/// <summary>
		/// Undoes a change that would have put two bindings on the same control.
		/// </summary>
		/// <remarks>
		/// <para><b>Duplicates are not allowed.</b> Two actions on one key produces a client where
		/// one of them appears to have stopped working, with nothing on screen saying why — and the
		/// player who created it is the least likely person to suspect the settings screen. The
		/// attempt is undone rather than accepted-with-a-warning, so the state the panel shows is
		/// always a state the game can actually run.</para>
		///
		/// <para>The way through is Backspace, and the message says so. Clearing the binding that
		/// holds the key frees it; the rebind then succeeds. That is also how two keys are swapped,
		/// which is otherwise impossible when duplicates are refused.</para>
		///
		/// <para>What is restored is the override that was in force <em>before this attempt</em>,
		/// which is not the same as clearing the override: the row may well have been customised
		/// already, and dropping it back to the key the game shipped with would discard a rebind
		/// the player never asked to undo.</para>
		///
		/// <para>Shared by the two changes that can create a duplicate: finishing a rebind, and
		/// resetting a single row to its shipped key.</para>
		/// </remarks>
		private void RejectDuplicate(InputAction action, int bindingIndex, string previousOverride,
			string chosenKey, string conflictName)
		{
			RestoreOverride(action, bindingIndex, previousOverride);

			string rowName = DescribeBinding(action, action.bindings[bindingIndex]);

			/* Not persisted: nothing changed. Writing here would rewrite the settings file with
			 * identical content on every refused keypress. */
			InitializeControlsSection();
			SetControlsStatus($"{chosenKey} is already used by {conflictName}, so {rowName} was left as it was. " +
				$"Clear {conflictName} with Backspace to free that key.");
		}

		/// <summary>
		/// Puts a binding back to the override it had before a rebind.
		/// </summary>
		/// <param name="action">The action the binding belongs to.</param>
		/// <param name="bindingIndex">The binding within it.</param>
		/// <param name="previousOverride">
		/// The previous <see cref="InputBinding.overridePath"/>: null for "no override", an empty
		/// string for "deliberately unbound", or a control path.
		/// </param>
		/// <remarks>
		/// The null check is deliberate and is not <c>IsNullOrEmpty</c>. Removing the override and
		/// applying an empty one are different outcomes — the first restores the shipped default,
		/// the second restores an unbound row — and collapsing them would quietly rebind a binding
		/// the player had chosen to leave empty.
		/// </remarks>
		private static void RestoreOverride(InputAction action, int bindingIndex, string previousOverride)
		{
			if (previousOverride == null)
			{
				action.RemoveBindingOverride(bindingIndex);
				return;
			}
			action.ApplyBindingOverride(bindingIndex, previousOverride);
		}

		/// <summary>
		/// Watches for the clear key while a rebind is listening.
		/// </summary>
		/// <remarks>
		/// Polled rather than routed through the rebinding operation. Backspace is in
		/// <see cref="ExcludedRebindControls"/> — it has to be, or it would be bound like any other
		/// key — and an excluded control is never offered to the operation's callbacks at all, so
		/// there is nothing there to hook. Polling also makes the clear work identically on a
		/// gamepad row, where the operation only considers gamepad controls and would never see a
		/// keyboard key.
		/// <para>
		/// One <c>wasPressedThisFrame</c> read per frame, and only while something is listening.
		/// </para>
		/// </remarks>
		private void PollRebindKeys()
		{
			if (activeRebind == null)
			{
				return;
			}

			Keyboard keyboard = Keyboard.current;
			if (keyboard == null)
			{
				return;
			}

			/* Cancel first: cancelling and clearing are mutually exclusive, and a player holding
			 * both wants out rather than an unbound row. ~ as well as Escape, which a browser keeps
			 * for itself (CancelKey). */
			if (keyboard.escapeKey.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame)
			{
				CancelActiveRebind();
				return;
			}

			if (keyboard.backspaceKey.wasPressedThisFrame)
			{
				ClearActiveBinding();
			}
		}

		/// <summary>
		/// Unbinds the row that is currently listening, leaving it with no control at all.
		/// </summary>
		/// <remarks>
		/// This is the only way to free a key, and it exists because duplicates are refused: to
		/// give one action the key another already holds, the player clears the holder first and
		/// then binds. Without it, swapping two keys would be impossible.
		/// <para>
		/// An empty override path is the Input System's "deliberately unbound", which is distinct
		/// from having no override — the row keeps showing as Unbound rather than falling back to
		/// the key the game shipped with. The row's own reset button is what restores that.
		/// </para>
		/// </remarks>
		private void ClearActiveBinding()
		{
			InputAction action = activeRebindAction;
			int bindingIndex = activeRebindIndex;

			if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
			{
				return;
			}

			/* Cancelled first, which disposes the operation, re-enables the action and puts the row
			 * back. The override is applied afterwards so it cannot be undone by the teardown. */
			CancelActiveRebind();

			action.ApplyBindingOverride(bindingIndex, string.Empty);
			PersistBindings();

			string rowName = DescribeBinding(action, action.bindings[bindingIndex]);
			InitializeControlsSection();
			SetControlsStatus($"{rowName} is now unbound. Use its reset button to restore the default.");
		}

		/// <summary>Forgets which binding a rebind was targeting.</summary>
		private void ClearRebindContext()
		{
			activeRebind = null;
			activeRebindButton = null;
			activeRebindAction = null;
			activeRebindIndex = -1;
		}

		/// <summary>Cancels an in-progress rebind, if there is one.</summary>
		private void CancelActiveRebind()
		{
			if (activeRebind == null)
			{
				return;
			}

			InputActionRebindingExtensions.RebindingOperation operation = activeRebind;
			activeRebind = null;

			// Cancel raises OnCancel, which does the restoration and the Dispose.
			operation.Cancel();
		}

		/// <summary>
		/// Looks for another binding in the Player map resolving to the same control.
		/// </summary>
		/// <param name="action">The action that was just rebound.</param>
		/// <param name="bindingIndex">The binding within it.</param>
		/// <param name="conflictName">Player-facing name of the colliding binding.</param>
		/// <returns>True when the binding collides with an existing one.</returns>
		/// <remarks>
		/// Scoped to the Player map, which is the map this panel lists and therefore the only one
		/// the player can act on. The UI map overlaps it by design — Enter drives both Chat and
		/// UI/Submit, and neither gets in the other's way because the client gates window and
		/// hotkey input on whether a text field has focus.
		/// </remarks>
		private static bool TryFindConflict(InputAction action, int bindingIndex, out string conflictName)
		{
			conflictName = null;

			InputActionMap map = action.actionMap;
			if (map == null)
			{
				return false;
			}

			InputBinding subject = action.bindings[bindingIndex];

			string path = subject.effectivePath;
			if (string.IsNullOrEmpty(path))
			{
				// An unbound binding collides with nothing, including other unbound bindings.
				return false;
			}

			foreach (InputAction other in map.actions)
			{
				for (int i = 0; i < other.bindings.Count; ++i)
				{
					if (ReferenceEquals(other, action) && i == bindingIndex)
					{
						continue;
					}

					InputBinding binding = other.bindings[i];
					if (binding.isComposite)
					{
						continue;
					}
					if (!string.Equals(binding.effectivePath, path, System.StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					if (SharesBindingByDesign(action.name, subject, other.name, binding))
					{
						continue;
					}

					conflictName = DescribeBinding(other, binding);
					return true;
				}
			}

			return false;
		}

		/// <summary>Whether a binding collides with another one, ignoring which.</summary>
		private static bool HasConflict(InputAction action, int bindingIndex)
		{
			return TryFindConflict(action, bindingIndex, out _);
		}

		/// <summary>
		/// Whether two bindings are allowed to share a control.
		/// </summary>
		/// <param name="first">Name of the first action.</param>
		/// <param name="firstBinding">The first binding.</param>
		/// <param name="second">Name of the second action.</param>
		/// <param name="secondBinding">The second binding.</param>
		/// <returns>
		/// True only when both are bindings the game shipped with, and both actions appear in the
		/// same <see cref="SharedBindingGroups"/> entry.
		/// </returns>
		/// <remarks>
		/// The override check is what keeps "duplicates are not allowed" true. The exemption exists
		/// for one authored arrangement — Escape and ~ driving Cancel and CloseLastUI — and applies
		/// only while those bindings are still the authored ones. The moment a player moves them
		/// onto a key of their own choosing, that is an ordinary collision: the pair depends on
		/// the order the client subscribes to them, which is not something a
		/// settings screen should be silently extending to arbitrary keys.
		/// <para>
		/// <c>overridePath</c> is null when a binding has no override at all, and an empty string
		/// when it has been deliberately unbound — so the null test here is exact and
		/// <c>IsNullOrEmpty</c> would be wrong.
		/// </para>
		/// </remarks>
		private static bool SharesBindingByDesign(string first, InputBinding firstBinding,
			string second, InputBinding secondBinding)
		{
			if (firstBinding.overridePath != null || secondBinding.overridePath != null)
			{
				return false;
			}

			for (int g = 0; g < SharedBindingGroups.Length; ++g)
			{
				string[] group = SharedBindingGroups[g];

				bool hasFirst = false;
				bool hasSecond = false;
				for (int i = 0; i < group.Length; ++i)
				{
					hasFirst |= string.Equals(group[i], first, System.StringComparison.Ordinal);
					hasSecond |= string.Equals(group[i], second, System.StringComparison.Ordinal);
				}

				if (hasFirst && hasSecond)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Marks every binding button that shares its key with another one.
		/// </summary>
		/// <remarks>
		/// A rebind can no longer leave a conflict behind: one that would create a duplicate is
		/// undone. What this catches is state that arrived from somewhere else — a configuration
		/// file written by an older build, or hand-edited — which can already contain a duplicate.
		/// Highlighting them is the only way a player can find out which rows are affected.
		/// </remarks>
		private void RefreshConflictHighlighting()
		{
			if (controlsList == null)
			{
				return;
			}

			InputActionMap map = ResolvePlayerActionMap();
			if (map == null)
			{
				return;
			}

			foreach (InputAction action in map.actions)
			{
				for (int i = 0; i < action.bindings.Count; ++i)
				{
					if (action.bindings[i].isComposite || IsNonRebindable(action.bindings[i]))
					{
						continue;
					}

					Button button = controlsList.Q<Button>($"bind-{action.name}-{i}");
					if (button == null)
					{
						continue;
					}
					button.EnableInClassList("options-bind-btn--conflict", HasConflict(action, i));
				}
			}
		}

		/// <summary>Clears every keybinding override and rebuilds the section.</summary>
		/// <remarks>
		/// Confirmed, because it discards every rebind the player has ever made and there is no
		/// undo. It sits at the bottom of a list of forty rows whose own reset buttons undo exactly
		/// one, which is the arrangement a mis-aimed click punishes hardest.
		/// </remarks>
		private void ResetAllBindings()
		{
			PlayerControls controls = PlayerInputController.Controls;
			if (controls == null || controls.asset == null)
			{
				return;
			}

			/* Cancelled before the question is asked, not inside the answer. A rebind left
			 * listening behind the confirmation would go on capturing keys while the player reads
			 * it — so answering with the keyboard, or simply pressing a key, would be swallowed and
			 * bound to whichever row was still listening. */
			CancelActiveRebind();

			if (!UIManager.TryGetTK("UIDialogBox", out UITKDialogBox dialog))
			{
				/* No way to ask, so do not do it. Discarding every rebind the player has made is
				 * not something to do on the strength of one click and a missing dialog. */
				SetControlsStatus("The confirmation dialog is unavailable; nothing was changed.");
				return;
			}

			dialog.Open("Restore every key binding to its default?\n\nAny keys you have changed will be lost.",
				() =>
				{
					controls.asset.RemoveAllBindingOverrides();
					PersistBindings();
					InitializeControlsSection();
					SetControlsStatus("Key bindings restored to defaults.");
				});
		}

		/// <summary>Writes the current binding overrides into the configuration and schedules a save.</summary>
		private void PersistBindings()
		{
			PlayerInputController.SaveBindingOverrides();
		}

		/// <summary>Writes the Controls section's status line.</summary>
		private void SetControlsStatus(string text)
		{
			if (controlsStatus != null)
			{
				controlsStatus.text = text;
			}
		}
	}
}
