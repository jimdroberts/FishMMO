using System;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Logging;

namespace FishMMO.Client
{
	/// <summary>
	/// The client's single owner of <see cref="Configuration.GlobalSettings"/>: it creates the
	/// store, names every key exactly once, clamps everything read out of it, and owns the one
	/// debounced write that puts it back on disk.
	/// </summary>
	/// <remarks>
	/// <para><b>Why one owner.</b> The store used to be created lazily by whichever of two
	/// unrelated places asked for it first — <c>LauncherSettings.EnsureLoaded</c> in the launcher
	/// scene, and <c>UITKOptions.EnsureConfigurationLoaded</c> the first time the player opened
	/// the settings panel. In a client started past the launcher, neither ran, so
	/// <c>Configuration.GlobalSettings</c> stayed null through the whole of boot: keybinding
	/// overrides were skipped without a word (<c>PlayerInputController.LoadBindingOverrides</c>
	/// returns early on a null store), panel positions were never restored, and the theme loaded
	/// from nothing. Every one of those failures looked like a setting that had not been saved
	/// rather than one that had never been read.</para>
	///
	/// <para><b>Why the keys live here.</b> A configuration key is a string shared between the
	/// control that writes it and the code that applies it, and the two are usually in different
	/// files. Naming them in one place is what makes it impossible for a panel to write
	/// <c>"Brightness"</c> while the applier reads <c>"brightness"</c> — and lets a setting be
	/// applied at boot by code that has never heard of the options panel.</para>
	///
	/// <para><b>Why every read clamps.</b> Configuration.cfg is a plain text file: a player can
	/// edit it, a crash can truncate it mid-write, and a build from a different machine can leave
	/// values this one cannot honour. Values reach <c>RenderSettings.ambientLight</c>,
	/// <c>Screen.fullScreenMode</c> and <c>AudioListener.volume</c>, none of which validate what
	/// they are given. Clamping on the way in is the only place it can be done once.</para>
	///
	/// <para><b>Why writes are debounced.</b> <see cref="Configuration.Save"/> serialises and
	/// rewrites the entire file. A slider bound straight to it rewrites the file once per frame
	/// for as long as it is held. Everything here coalesces onto a short quiet period and is
	/// flushed on panel close, on quit, and on demand.</para>
	///
	/// <para><b>And why there is exactly one of them.</b> <see cref="UITKPanelPositions"/> used to
	/// keep a second pending flag and a second deadline over the same file. Both wrote the whole of
	/// it, so a player who dragged a window and changed a setting in the same breath got two full
	/// serialisations of identical content — and each timer could fire inside the other's quiet
	/// period, which is the case a debounce exists to prevent. The two intervals also disagreed, a
	/// second against three quarters of one, so which of two simultaneous changes reached the disk
	/// first depended on which subsystem had last been touched. Panel positions now request and
	/// flush through here like every other setting.</para>
	/// </remarks>
	public static class ClientSettings
	{
		// ── Display ─────────────────────────────────────────────────

		/// <summary>Configuration key for the VSync setting.</summary>
		public const string VSyncKey = "VSync";
		/// <summary>Configuration key for the render frame rate cap, in frames per second.</summary>
		public const string FrameRateKey = "Frame Rate Limit";
		/// <summary>Configuration key for the brightness setting.</summary>
		public const string BrightnessKey = "Brightness";

		/// <summary>
		/// How far the mouse turns the view (ClientCameraSettings.MouseDegreesPerCount). Only observable while the
		/// cursor is locked, which is the state the mouse drives the camera in.
		/// </summary>
		/// <remarks>A key of its own because the number changed meaning; see <see cref="LegacyLookSensitivityKey"/>.</remarks>
		public const string LookSensitivityKey = "Mouse Sensitivity";

		/// <summary>
		/// The old sensitivity: degrees turned per mouse count outright. Read once, to carry a saved value over
		/// (ClientCameraSettings.LoadSaved), then removed.
		/// </summary>
		public const string LegacyLookSensitivityKey = "Look Sensitivity";

		/// <summary>Where the view is taken from. Stored as the value of KCCCameraStyle (ClientCameraSettings.Style).</summary>
		public const string CameraStyleKey = "Camera Style";

		/// <summary>The camera's vertical field of view, degrees (ClientCameraSettings.FieldOfView).</summary>
		public const string CameraFieldOfViewKey = "Camera.FieldOfView";

		/// <summary>Farthest the wheel takes the third-person view, metres (ClientCameraSettings.MaxZoom).</summary>
		public const string CameraMaxZoomKey = "Camera.MaxZoom";

		/// <summary>Metres one notch of the wheel moves the view (ClientCameraSettings.ZoomStep).</summary>
		public const string CameraZoomStepKey = "Camera.ZoomStep";

		/// <summary>Whether sideways look input is reversed.</summary>
		public const string CameraInvertXKey = "Camera.InvertX";

		/// <summary>Whether vertical look input is reversed.</summary>
		public const string CameraInvertYKey = "Camera.InvertY";

		/// <summary>Which shoulder the over-the-shoulder view looks past: 0 right, 1 left.</summary>
		public const string ShoulderSideKey = "Camera.Shoulder.Side";

		/// <summary>How far to the side of the character the over-the-shoulder view sits, metres.</summary>
		public const string ShoulderOffsetKey = "Camera.Shoulder.Offset";

		/// <summary>How far above the follow point the over-the-shoulder view sits, metres.</summary>
		public const string ShoulderHeightKey = "Camera.Shoulder.Height";

		/// <summary>Farthest the wheel takes the over-the-shoulder view, metres.</summary>
		public const string ShoulderMaxZoomKey = "Camera.Shoulder.MaxZoom";

		/// <summary>Texture filtering. Stored as the ordinal of ClientDisplaySettings.AnisotropicOption.</summary>
		public const string AnisotropicFilteringKey = "Anisotropic Filtering";
		/// <summary>Edge smoothing mode. Stored as the ordinal of ClientCameraSettings.AntialiasingOption.</summary>
		public const string AntialiasingKey = "Antialiasing";
		/// <summary>Multisampling of the 3D view. Stored as the ordinal of ClientDisplaySettings.MsaaOption.</summary>
		public const string MsaaKey = "MSAA";
		/// <summary>Configuration key for the resolution width setting.</summary>
		public const string ResolutionWidthKey = "Resolution Width";
		/// <summary>Configuration key for the resolution height setting.</summary>
		public const string ResolutionHeightKey = "Resolution Height";
		/// <summary>Configuration key for the display refresh rate, in hertz.</summary>
		public const string RefreshRateKey = "Refresh Rate";
		/// <summary>Configuration key for the fullscreen mode, stored as the <see cref="FullScreenMode"/> value.</summary>
		public const string FullscreenKey = "Fullscreen";
		/// <summary>Configuration key for the quality level, stored as its name rather than its index.</summary>
		/// <remarks>
		/// The name and not the index: <c>QualitySettings</c> levels can be reordered or inserted
		/// between builds, and an index saved against the old order silently selects a different
		/// level. A name that no longer exists is simply ignored.
		/// </remarks>
		public const string QualityLevelKey = "Quality Level";

		// ── Audio ───────────────────────────────────────────────────

		/// <summary>Configuration key prefix for the per-channel audio volumes.</summary>
		/// <remarks>The full key is this prefix followed by the <see cref="AudioChannel"/> name.</remarks>
		public const string AudioVolumePrefix = "Audio.Volume.";
		/// <summary>Configuration key for muting the client while its window is not focused.</summary>
		public const string AudioMuteUnfocusedKey = "Audio.MuteWhenUnfocused";

		// ── Gameplay ────────────────────────────────────────────────

		/// <summary>Configuration key for showing floating damage numbers.</summary>
		public const string ShowDamageKey = "ShowDamage";
		/// <summary>Configuration key for showing floating healing numbers.</summary>
		public const string ShowHealsKey = "ShowHeals";
		/// <summary>Configuration key for showing achievement completion popups.</summary>
		/// <remarks>
		/// The key is <c>ShowAchievementCompletion</c> and not <c>ShowAchievements</c>, which is
		/// what the options panel used to write. Nothing read that name: the only consumer,
		/// the combat display (now <see cref="ClientMilestoneDisplay"/> and the Combat module's combat text), has always read <c>ShowAchievementCompletion</c>, so
		/// the toggle wrote one key and the popups read another and the setting did nothing at all.
		/// Naming it once, here, is what stops that recurring.
		/// </remarks>
		public const string ShowAchievementsKey = "ShowAchievementCompletion";
		/// <summary>Configuration key for suppressing party invitations.</summary>
		public const string IgnorePartyInvitesKey = "IgnorePartyInvites";
		/// <summary>Configuration key for suppressing guild invitations.</summary>
		public const string IgnoreGuildInvitesKey = "IgnoreGuildInvites";
		/// <summary>Configuration key for outlining the interactable object the player is aiming at (<see cref="TargetOutline"/>).</summary>
		public const string HighlightInteractablesKey = "HighlightInteractables";

		/// <summary>Where the options panel shows a gameplay toggle.</summary>
		public enum ToggleSection
		{
			/// <summary>The Gameplay tab's GENERAL rows.</summary>
			Gameplay,
			/// <summary>The UI tab's COMBAT TEXT rows: the floating numbers and popups.</summary>
			CombatText,
		}

		/// <summary>
		/// Every gameplay toggle: its configuration key, the label the options panel shows, and
		/// the value a fresh install gets.
		/// </summary>
		/// <remarks>
		/// The default belongs here rather than at each call site, because the panel and the code
		/// that acts on a setting have to agree about it. They did not:
		/// The combat display treated a missing key as <c>false</c> while the panel
		/// showed the same missing key as a ticked box, so a fresh install displayed no damage
		/// numbers while its own settings screen said it did — and ticking the box off and on again
		/// was the only way to make the display match the UI.
		/// </remarks>
		public static readonly (string Key, string Label, bool Default, ToggleSection Section)[] GameplayToggles =
		{
			(ShowDamageKey,             "Show Damage Numbers",     true,  ToggleSection.CombatText),
			(ShowHealsKey,              "Show Healing Numbers",    true,  ToggleSection.CombatText),
			(ShowAchievementsKey,       "Show Achievement Popups", true,  ToggleSection.CombatText),
			(HighlightInteractablesKey, "Highlight Interactables", true,  ToggleSection.Gameplay),
			(IgnorePartyInvitesKey,     "Ignore Party Invites",    false, ToggleSection.Gameplay),
			(IgnoreGuildInvitesKey,     "Ignore Guild Invites",    false, ToggleSection.Gameplay),
		};

		/// <summary>
		/// Raised when any gameplay toggle changes.
		/// </summary>
		/// <remarks>
		/// Consumers cache these values — they are read on the client's hottest path, once per
		/// damage event per character in view — and a cache with nothing to invalidate it is a
		/// setting that appears not to work until the client is restarted.
		/// </remarks>
		public static event Action OnGameplayChanged;

		/// <summary>Reads a gameplay toggle, using the default declared in <see cref="GameplayToggles"/>.</summary>
		/// <param name="key">One of the keys in <see cref="GameplayToggles"/>.</param>
		public static bool GetGameplayToggle(string key)
		{
			for (int i = 0; i < GameplayToggles.Length; ++i)
			{
				if (string.Equals(GameplayToggles[i].Key, key, StringComparison.OrdinalIgnoreCase))
				{
					return GetBool(key, GameplayToggles[i].Default);
				}
			}

			/* An unknown key is a programming error, not a player one — every gameplay toggle is
			 * declared in the table above. False is the conservative reading: it suppresses a
			 * display rather than enabling behaviour nobody asked for. */
			Log.Warning("ClientSettings", $"'{key}' is not a declared gameplay toggle; treating it as off.");
			return false;
		}

		/// <summary>Writes a gameplay toggle, schedules a save, and notifies consumers.</summary>
		public static void SetGameplayToggle(string key, bool value)
		{
			Set(key, value);

			try
			{
				OnGameplayChanged?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Error("ClientSettings", "A gameplay-settings subscriber threw.", ex);
			}
		}

		// ── Crosshair ───────────────────────────────────────────────

		/// <summary>Configuration key for whether the crosshair is drawn at all.</summary>
		/// <remarks>
		/// Separate from the mouse-mode rule the crosshair already follows: mouse mode hides it
		/// while the cursor is free, and this hides it always. A player who aims from the model
		/// rather than from a mark wants the second, and turning it off must not be expressible
		/// only as "leave mouse mode on".
		/// </remarks>
		public const string CrosshairEnabledKey = "Crosshair.Enabled";

		/// <summary>Configuration key for the crosshair shape, stored as the ordinal of <see cref="CrosshairStyle"/>.</summary>
		public const string CrosshairStyleKey = "Crosshair.Style";

		/// <summary>Configuration key for the crosshair's edge length, in panel points.</summary>
		public const string CrosshairSizeKey = "Crosshair.Size";

		/// <summary>Configuration key for the crosshair's opacity, 0 to 1.</summary>
		public const string CrosshairOpacityKey = "Crosshair.Opacity";

		// ── Network statistics ──────────────────────────────────────

		/// <summary>Configuration key for whether the network statistics overlay is drawn.</summary>
		public const string NetworkStatsEnabledKey = "NetworkStats.Enabled";

		/// <summary>Configuration key for whether the overlay draws its traffic graph.</summary>
		public const string NetworkStatsGraphKey = "NetworkStats.ShowGraph";

		// ── World labels ────────────────────────────────────────────

		/// <summary>Configuration key for the world label size multiplier.</summary>
		public const string WorldLabelScaleKey = "WorldLabels.Scale";

		/// <summary>Configuration key for how far world labels are drawn, in metres.</summary>
		public const string WorldLabelDistanceKey = "WorldLabels.Distance";

		/// <summary>Grass and small-detail draw distance, metres (<see cref="ClientGrassSettings"/>).</summary>
		public const string GrassDistanceKey = "Grass.Distance";

		/// <summary>Whether the volumetric clouds are drawn (<see cref="ClientCloudSettings"/>).</summary>
		public const string CloudsEnabledKey = "Clouds.Enabled";

		/// <summary>How far the clouds are softened, screen pixels (<see cref="ClientCloudSettings.Blur"/>).</summary>
		public const string CloudBlurKey = "Clouds.Blur";

		// ── Accessibility (ClientColorVisionSettings) ───────────────

		/// <summary>The player's colour vision, as the ordinal of <see cref="ColorVisionMode"/>.</summary>
		public const string ColorVisionModeKey = "Accessibility.ColorVision";
		/// <summary>Whether the full-screen colour correction runs when a colour vision is chosen.</summary>
		public const string ColorFilterKey = "Accessibility.ColorFilter";
		/// <summary>The colour correction's strength, 0 to 1.</summary>
		public const string ColorFilterStrengthKey = "Accessibility.ColorFilterStrength";

		// ── Sky, weather and ambient life (ClientVisualSettings) ────

		/// <summary>The clouds' march level, as the ordinal of <see cref="VisualLevel"/>.</summary>
		public const string CloudQualityKey = "Clouds.Quality";
		/// <summary>Whether the clouds shade the ground.</summary>
		public const string CloudShadowsKey = "Clouds.Shadows";
		/// <summary>Whether the sun's shafts through the cloud are drawn.</summary>
		public const string GodRaysKey = "Sky.GodRays";
		/// <summary>The weather's particles, curtains and vortices level, as the ordinal of <see cref="VisualLevel"/>.</summary>
		public const string WeatherEffectsKey = "Weather.Effects";
		/// <summary>Whether the froxel fog volume runs.</summary>
		public const string VolumetricFogKey = "Weather.VolumetricFog";
		/// <summary>Whether the heat shimmer is drawn.</summary>
		public const string HeatHazeKey = "Weather.HeatHaze";
		/// <summary>Whether lightning lights the scene.</summary>
		public const string LightningFlashesKey = "Weather.LightningFlashes";
		/// <summary>Whether leaves fall under the trees.</summary>
		public const string FallingLeavesKey = "Weather.FallingLeaves";
		/// <summary>Whether the land's ambient life is drawn.</summary>
		public const string WildlifeKey = "Life.Wildlife";
		/// <summary>How much of the ambient-life budget is drawn, as the ordinal of <see cref="VisualLevel"/>.</summary>
		public const string WildlifeDensityKey = "Life.WildlifeAmount";
		/// <summary>Whether the sea's life is drawn.</summary>
		public const string SeaLifeKey = "Life.SeaLife";
		/// <summary>Whether the sea's floating weed, wood and ice are drawn.</summary>
		public const string FloatingDebrisKey = "Life.FloatingDebris";

		/// <summary>What the player's character carries to see by, as its number (<see cref="ClientCarriedLightSettings"/>).</summary>
		public const string CarriedLightModeKey = "CarriedLight.Mode";

		/// <summary>Configuration key for world label opacity, 0 to 1.</summary>
		public const string WorldLabelOpacityKey = "WorldLabels.Opacity";

		/// <summary>Configuration key for how many world labels may be drawn at once.</summary>
		public const string WorldLabelMaxVisibleKey = "WorldLabels.MaxVisible";

		/// <summary>Configuration key for hiding world labels behind scene geometry.</summary>
		public const string WorldLabelOccludeKey = "WorldLabels.Occlude";

		/// <summary>
		/// Configuration key for how close an NPC must be, in metres, for its nameplate to show
		/// without being targeted. Zero means nameplates show only on the current target.
		/// </summary>
		public const string WorldLabelNpcNameRangeKey = "WorldLabels.NpcNameRange";

		/// <summary>
		/// Configuration key for how close another player must be, in metres, for their nameplate
		/// to show without being targeted. Zero means nameplates show only on the current target.
		/// </summary>
		public const string WorldLabelPlayerNameRangeKey = "WorldLabels.PlayerNameRange";

		/// <summary>Configuration key for keeping the player's own nameplate up at all times.</summary>
		public const string WorldLabelShowOwnNameKey = "WorldLabels.ShowOwnName";

		// ── Nameplates ──────────────────────────────────────────────

		/*
		 * Under their own prefix rather than the world labels'. The two are drawn by different
		 * layers with separate budgets, and a player who wants damage numbers loud and nameplates
		 * faint — or the reverse — is asking for something the shared keys could not express. The
		 * three keys above that decide WHICH nameplates are up keep their old WorldLabels prefix,
		 * because renaming them would silently reset the choice of every existing install.
		 */

		/// <summary>Configuration key for overall nameplate opacity, 0 to 1.</summary>
		public const string NameplateOpacityKey = "Nameplates.Opacity";

		/// <summary>Configuration key for the nameplate size multiplier.</summary>
		public const string NameplateScaleKey = "Nameplates.Scale";

		/// <summary>
		/// Configuration key for how strongly a nameplate's background is painted, 0 to 1, as a
		/// multiplier on the style's own opacity. Zero leaves the text over the world.
		/// </summary>
		public const string NameplateBackgroundOpacityKey = "Nameplates.BackgroundOpacity";

		/// <summary>Configuration key for how many nameplates may be drawn at once.</summary>
		public const string NameplateMaxVisibleKey = "Nameplates.MaxVisible";

		/// <summary>Configuration key for showing the guild row on a nameplate.</summary>
		public const string NameplateShowGuildKey = "Nameplates.ShowGuild";

		/// <summary>Configuration key for showing the title row — "&lt;Banker&gt;" — on a nameplate.</summary>
		public const string NameplateShowTitlesKey = "Nameplates.ShowTitles";

		/// <summary>Configuration key for drawing the optional icon a nameplate's style or owner gives it.</summary>
		public const string NameplateShowIconsKey = "Nameplates.ShowIcons";

		// ── Interface ───────────────────────────────────────────────

		/// <summary>Configuration key for the interface scale multiplier.</summary>
		public const string UIScaleKey = "UI.Scale";

		/// <summary>Configuration key for the keybinding override blob written by the input system.</summary>
		public const string InputBindingOverridesKey = "InputBindingOverrides";

		// ── Hotbar ──────────────────────────────────────────────────

		/// <summary>Configuration key for how a game with several hotkey bars shows them.</summary>
		public const string HotbarLayoutKey = "UI.Hotbar.Layout";

		/// <summary>Configuration key for the bar a paged hotbar shows when no modifier is held.</summary>
		public const string HotbarPageKey = "UI.Hotbar.Page";

		// ── Chat ────────────────────────────────────────────────────

		/// <summary>Configuration key for the chat log's message font size, in points.</summary>
		/// <remarks>
		/// Under a prefix of its own rather than folded into the interface scale, because the two
		/// answer different complaints. The interface scale multiplies the panel asset's reference
		/// resolution: it resizes every panel and every word in every one of them, and it stops at
		/// 1.5x. A player who can read the rest of the HUD and not the chat log has no remedy in
		/// it — and 1.5x of a 12px line is 18px whether or not that is the size they needed.
		/// </remarks>
		public const string ChatFontSizeKey = "Chat.FontSize";

		/// <summary>Configuration key for whether every chat line starts with the time it arrived.</summary>
		public const string ChatShowTimestampsKey = "Chat.ShowTimestamps";

		/// <summary>Configuration key for the chat timestamp format, a <c>ClientChatSettings.TimestampFormat</c> index.</summary>
		public const string ChatTimestampFormatKey = "Chat.TimestampFormat";

		/// <summary>Configuration key for whether a chat line names its channel, e.g. <c>[Tell]</c>.</summary>
		public const string ChatShowChannelTagsKey = "Chat.ShowChannelTags";

		/// <summary>Configuration key for whether consecutive lines from one sender share one name.</summary>
		public const string ChatGroupMessagesKey = "Chat.GroupMessages";

		// ── Map ─────────────────────────────────────────────────────

		/// <summary>Configuration key for the minimap's zoom, as the view's half-extent in metres.</summary>
		public const string MinimapZoomKey = "Map.MinimapZoom";

		/// <summary>Configuration key for whether the minimap turns with the character.</summary>
		public const string MinimapRotatesKey = "Map.MinimapRotates";

		/// <summary>Configuration key for how many times a second the minimap is re-rendered.</summary>
		/// <remarks>
		/// Exposed to the player because it is a real, adjustable cost: the minimap is an extra
		/// overhead render of the world, and a machine that is struggling gets a meaningful frame
		/// back by dropping it to fifteen. Thirty is the default because below that the map visibly
		/// stutters as the character moves, and above it nothing looks better.
		/// </remarks>
		public const string MinimapFrameRateKey = "Map.MinimapFrameRate";

		/// <summary>Configuration key for whether the maps show numeric coordinates.</summary>
		public const string MapShowCoordinatesKey = "Map.ShowCoordinates";

		/// <summary>Slowest minimap refresh the player may choose, in frames per second.</summary>
		public const int MinimapFrameRateMinimum = 5;

		/// <summary>Fastest minimap refresh the player may choose, in frames per second.</summary>
		/// <remarks>
		/// Capped rather than left open. Beyond sixty the setting buys nothing — the UI cannot
		/// present frames faster than it draws them — and it turns a performance control into a
		/// way to spend the frame budget on a two-hundred-pixel square.
		/// </remarks>
		public const int MinimapFrameRateMaximum = 60;

		/// <summary>Default minimap refresh, in frames per second.</summary>
		public const int MinimapFrameRateDefault = 30;

		/// <summary>How many times a second the minimap is re-rendered, clamped into range.</summary>
		public static int MinimapFrameRate =>
			Mathf.Clamp(GetInt(MinimapFrameRateKey, MinimapFrameRateDefault),
						MinimapFrameRateMinimum, MinimapFrameRateMaximum);

		/// <summary>Whether the minimap turns with the character rather than staying north-up.</summary>
		public static bool MinimapRotates => GetBool(MinimapRotatesKey, false);

		/// <summary>Whether the maps show numeric coordinates, subject to the Cartography tier.</summary>
		public static bool MapShowCoordinates => GetBool(MapShowCoordinatesKey, true);

		/// <summary>Configuration key for whether the world map labels NPCs with their names.</summary>
		public const string WorldMapNpcNamesKey = "Map.WorldMapNpcNames";

		/// <summary>Configuration key for whether the world map labels NPCs with their titles, such as &lt;Banker&gt;.</summary>
		public const string WorldMapNpcTitlesKey = "Map.WorldMapNpcTitles";

		/// <summary>Configuration key for whether the minimap labels NPCs with their names.</summary>
		public const string MinimapNpcNamesKey = "Map.MinimapNpcNames";

		/// <summary>Configuration key for whether the minimap labels NPCs with their titles, such as &lt;Banker&gt;.</summary>
		public const string MinimapNpcTitlesKey = "Map.MinimapNpcTitles";

		/// <summary>Whether the world map labels NPCs with their names.</summary>
		public static bool WorldMapNpcNames => GetBool(WorldMapNpcNamesKey, true);

		/// <summary>Whether the world map labels NPCs with their titles.</summary>
		public static bool WorldMapNpcTitles => GetBool(WorldMapNpcTitlesKey, true);

		/// <summary>Whether the minimap labels NPCs with their names.</summary>
		public static bool MinimapNpcNames => GetBool(MinimapNpcNamesKey, true);

		/// <summary>Whether the minimap labels NPCs with their titles.</summary>
		public static bool MinimapNpcTitles => GetBool(MinimapNpcTitlesKey, true);

		// ── Bounds ──────────────────────────────────────────────────

		/// <summary>Smallest interface scale offered, as a multiplier of the authored size.</summary>
		/// <remarks>
		/// 50%: the panel is 1200 reference units wide whatever the screen, so on a wide browser window the interface grows
		/// with it, and 75% was still too large for some web resolutions.
		/// </remarks>
		public const float MinimumUIScale = 0.5f;

		/// <summary>Interface scale a fresh install uses.</summary>
		/// <remarks>
		/// 100%: the interface is laid out for a 1280x960 (4:3) screen and fitted to the window (PanelSettings: reference
		/// 1280x960, Expand), so at 100% it is exactly that size on a 4:3 screen and a wider window only adds room at the
		/// sides. The old 75% made up for matching the panel's WIDTH, which grew everything with a wide browser window.
		/// </remarks>
		public const float DefaultUIScale = 1.0f;
		/// <summary>Largest interface scale offered, as a multiplier of the authored size.</summary>
		public const float MaximumUIScale = 1.5f;

		/// <summary>Seconds of quiet before a pending configuration write is flushed to disk.</summary>
		private const float SaveDebounceSeconds = 0.75f;

		/// <summary>True when the configuration store has been created and loaded.</summary>
		public static bool IsLoaded => Configuration.GlobalSettings != null;

		/// <summary>True while a write is owed to disk.</summary>
		private static bool savePending;

		/// <summary>Unscaled time at which the owed write is due.</summary>
		private static float saveDeadline;

		/// <summary>
		/// Creates and loads <see cref="Configuration.GlobalSettings"/> if nothing has yet.
		/// </summary>
		/// <returns>True when a usable store exists afterwards.</returns>
		/// <remarks>
		/// Safe to call from anywhere, at any point, any number of times — which is the point.
		/// Callers that merely need the store to exist should call this rather than constructing
		/// one, because a second <see cref="Configuration"/> pointed at the same file is how two
		/// halves of the client end up disagreeing about what the player chose.
		/// <para>
		/// A file that is present but unreadable is deliberately <b>not</b> overwritten. Only a
		/// genuinely absent file gets defaults written back; a load that failed for any other
		/// reason — a locked file, a permissions problem — leaves whatever is on disk alone, so a
		/// transient error cannot destroy a player's settings.
		/// </para>
		/// </remarks>
		public static bool EnsureLoaded()
		{
			if (Configuration.GlobalSettings != null)
			{
				return true;
			}

			try
			{
				string workingDirectory = Constants.GetWorkingDirectory();
				Configuration configuration = new Configuration(workingDirectory);

				bool loaded = configuration.Load(Configuration.DEFAULT_FILENAME);
				Configuration.SetGlobalSettings(configuration);

				if (!loaded)
				{
					string path = System.IO.Path.Combine(workingDirectory, Configuration.FULL_NAME);
					bool exists = false;
					try
					{
						exists = System.IO.File.Exists(path);
					}
					catch
					{
						/* Probing the path is itself best-effort. If even File.Exists throws we
						 * treat the file as present, which is the conservative reading: it means
						 * "do not write defaults over it". */
						exists = true;
					}

					if (exists)
					{
						Log.Warning("ClientSettings",
							$"'{Configuration.FULL_NAME}' exists but could not be read; running with defaults " +
							"and leaving the file untouched.");
					}
					else
					{
						configuration.Set("APIHost", Constants.Configuration.APIHost);

						/* Written now, not debounced. The debounce is pumped from a UI panel's
						 * per-frame hook, and this runs before any panel exists — a first launch
						 * that got no further than the launcher would have left the file unwritten. */
						RequestSave();
						Flush();
					}
				}

				/* The snap grid may already have been read — and cached — from a store that did
				 * not exist. Panels can be dragged before anything asked for configuration. */
				UITKPanelPositions.InvalidateSnapGrid();
				return true;
			}
			catch (Exception ex)
			{
				/* A settings file that cannot be loaded must never stop the client from starting.
				 * Every accessor below falls back to its default when the store is missing. */
				Log.Error("ClientSettings", "Could not load the client configuration; defaults are in effect.", ex);
				return false;
			}
		}

		/// <summary>
		/// Marks the configuration as owing a write, to be flushed once the player settles.
		/// </summary>
		/// <remarks>
		/// Each call pushes the deadline out, so a slider held for a minute writes once, when it is
		/// released, rather than sixty times a second. The pump that watches that deadline is
		/// created here rather than assumed to exist — see <see cref="ClientSettingsPump"/> — so
		/// owing a write is what guarantees something is running to discharge it.
		/// </remarks>
		public static void RequestSave()
		{
			savePending = true;
			saveDeadline = Time.unscaledTime + SaveDebounceSeconds;

			ClientSettingsPump.Install();
		}

		/// <summary>
		/// Flushes an owed write once its quiet period has elapsed.
		/// </summary>
		/// <remarks>
		/// Driven once per frame by <see cref="ClientSettingsPump"/>. The early-out is a single
		/// bool read.
		/// </remarks>
		public static void Pump()
		{
			if (!savePending || Time.unscaledTime < saveDeadline)
			{
				return;
			}
			Flush();
		}

		/// <summary>
		/// Writes the configuration to disk immediately, if anything is owed.
		/// </summary>
		/// <remarks>
		/// <para>Not in the editor: <see cref="Constants.GetWorkingDirectory"/> resolves to the
		/// repository root there rather than to an install directory, so a play-mode session would
		/// rewrite the developer's checked-out configuration. The in-memory values still apply, so
		/// settings behave normally while playing in the editor; only the cross-session part is
		/// skipped.</para>
		/// <para><b>WebGL does write.</b> It used to be excluded alongside the editor, which meant a
		/// browser client applied every setting correctly and persisted none of them.
		/// <see cref="Constants.GetWorkingDirectory"/> already resolves to
		/// <c>Application.persistentDataPath</c> there, which is a real writable filesystem — it is
		/// just backed by IndexedDB rather than by a disk, and reaches IndexedDB only when the mount
		/// is synced. <see cref="WebGLPersistentData.Sync"/> is what does that, and is an empty
		/// method everywhere else.</para>
		/// </remarks>
		public static void Flush()
		{
			if (!savePending)
			{
				return;
			}
			savePending = false;

			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return;
			}

#if !UNITY_EDITOR
			try
			{
				configuration.Save();

				/* After the write, not instead of it: on WebGL the save above only reached an
				 * in-memory filesystem. Everywhere else this is a no-op. */
				WebGLPersistentData.Sync();
			}
			catch (Exception ex)
			{
				Log.Warning("ClientSettings", $"Saving the client configuration failed: {ex.Message}");
			}
#endif
		}

		// ── Typed access ────────────────────────────────────────────

		/// <summary>Reads a boolean setting, or its fallback when the store is unavailable.</summary>
		public static bool GetBool(string key, bool fallback)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return fallback;
			}
			configuration.TryGetBool(key, out bool value, fallback);
			return value;
		}

		/// <summary>Reads an integer setting, or its fallback when the store is unavailable.</summary>
		public static int GetInt(string key, int fallback)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return fallback;
			}
			configuration.TryGetInt(key, out int value, fallback);
			return value;
		}

		/// <summary>
		/// Reads a float setting, clamped into range and with non-finite values rejected.
		/// </summary>
		/// <remarks>
		/// NaN is checked separately because it compares false against every bound —
		/// <c>Mathf.Clamp</c> passes it straight through, and a NaN reaching a slider or a colour
		/// channel corrupts everything downstream of it.
		/// </remarks>
		public static float GetFloat(string key, float fallback, float minimum, float maximum)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return Mathf.Clamp(fallback, minimum, maximum);
			}

			configuration.TryGetFloat(key, out float value, fallback);
			if (float.IsNaN(value) || float.IsInfinity(value))
			{
				value = fallback;
			}
			return Mathf.Clamp(value, minimum, maximum);
		}

		/// <summary>Whether a setting is stored at all, as opposed to falling back to its default.</summary>
		public static bool Exists(string key)
		{
			Configuration configuration = Configuration.GlobalSettings;
			return configuration != null && configuration.Exists(key);
		}

		/// <summary>Reads a string setting, or its fallback when the store is unavailable.</summary>
		public static string GetString(string key, string fallback)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return fallback;
			}
			configuration.TryGetString(key, out string value, fallback);
			return value ?? fallback;
		}

		/// <summary>Writes a setting and schedules a debounced save.</summary>
		/// <remarks>
		/// Floats are safe through this generic path: <see cref="Configuration.Set{T}"/> formats
		/// every value with the invariant culture and gives <c>float</c> and <c>double</c> the
		/// round-trip format specifically. That is load-bearing rather than tidy — the readers
		/// above all parse invariantly, so a value formatted with the machine's own locale came
		/// back as a different number on any comma-decimal system.
		/// </remarks>
		public static void Set<T>(string key, T value)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return;
			}
			configuration.Set(key, value);
			RequestSave();
		}

		/// <summary>Writes a string setting and schedules a debounced save.</summary>
		public static void SetString(string key, string value)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return;
			}
			configuration.Set(key, value ?? string.Empty);
			RequestSave();
		}

		/// <summary>
		/// Deletes a setting and schedules a debounced save.
		/// </summary>
		/// <param name="key">The setting to remove.</param>
		/// <returns>True when the setting existed and was removed.</returns>
		/// <remarks>
		/// A save is scheduled only when something actually changed. Panel positions are cleared one
		/// key at a time across every registered panel, and requesting a write for each of the forty
		/// that had nothing stored is forty pointless requests — each of which pushes the debounce
		/// deadline further out and so delays the write that is actually owed.
		/// </remarks>
		public static bool Remove(string key)
		{
			Configuration configuration = Configuration.GlobalSettings;
			if (configuration == null)
			{
				return false;
			}

			if (!configuration.Remove(key))
			{
				return false;
			}

			RequestSave();
			return true;
		}

		// ── Interface scale ─────────────────────────────────────────

		/// <summary>The interface scale multiplier the player has chosen.</summary>
		public static float UIScale
		{
			get => GetFloat(UIScaleKey, DefaultUIScale, MinimumUIScale, MaximumUIScale);
			set
			{
				float clamped = Mathf.Clamp(value, MinimumUIScale, MaximumUIScale);
				Set(UIScaleKey, clamped);
				UITKPanelScale.Apply(clamped);
			}
		}

		/// <summary>
		/// Applies every setting that has a global effect, from the client's boot phase.
		/// </summary>
		/// <remarks>
		/// This is what makes a saved setting take effect without the player opening the options
		/// panel. Before it existed, the panel's own <c>OnStarting</c> was the only code that
		/// applied VSync, brightness or the frame-rate cap — and that panel ships closed, so its
		/// <c>OnStarting</c> did not run until the player opened it. A player who had capped their
		/// frame rate got the bootstrap default every session until they visited the menu.
		/// <para>
		/// Each step is isolated. Boot must complete even if one setting cannot be applied on this
		/// hardware; a client that fails to start because of a display mode is unrecoverable
		/// without hand-editing the file it failed on.
		/// </para>
		/// </remarks>
		public static void ApplyAll()
		{
			if (!EnsureLoaded())
			{
				return;
			}

			Apply("display", ClientDisplaySettings.ApplySaved);
			Apply("camera", ClientCameraSettings.ApplySaved);
			Apply("audio", ClientAudioSettings.ApplySaved);
			Apply("interface", () => UITKPanelScale.Apply(GetFloat(UIScaleKey, DefaultUIScale, MinimumUIScale, MaximumUIScale)));

			/* The theme is otherwise built by whichever panel registers first, which is correct in
			 * a build and wrong in the editor with domain reload disabled: UITKThemeManager.Current
			 * survives from the previous play session, so the first Register finds it already
			 * populated and never re-reads the file. Loading it here makes the theme part of boot
			 * like every other setting, and costs one parse of a store that is already in memory —
			 * there are no registered panels to repaint at this point. */
			Apply("theme", UITKThemeManager.Reload);
			// After the theme: it repaints every panel with the colour vision's classes and tooltip colours.
			Apply("colour vision", ClientColorVisionSettings.ApplySaved);
		}

		/// <summary>Runs one apply step, reporting rather than propagating a failure.</summary>
		private static void Apply(string label, Action step)
		{
			try
			{
				step();
			}
			catch (Exception ex)
			{
				Log.Error("ClientSettings", $"Applying {label} settings failed; that group keeps its defaults.", ex);
			}
		}
	}
}
