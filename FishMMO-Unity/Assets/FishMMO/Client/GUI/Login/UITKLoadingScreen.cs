using Nucleus.Integrations.Unity.Scenes;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit implementation of the loading screen. Displays a transition image and a
	/// progress bar driven by addressable load progress and network scene load events.
	/// </summary>
	public class UITKLoadingScreen : UITKControl
	{
		/// <summary>Draw order tier for this panel. See <see cref="UITKPanelLayer"/>.</summary>
		protected override UITKPanelLayer Layer => UITKPanelLayer.System;

		/// <summary>
		/// The name of the loading image VisualElement in the UI.
		/// </summary>
		private const string LOADING_IMAGE_NAME = "loading-image";
		/// <summary>
		/// The name of the loading progress fill VisualElement in the UI.
		/// </summary>
		private const string LOADING_PROGRESS_FILL_NAME = "loading-progress-fill";
		/// <summary>Name of the percentage label drawn on the progress bar.</summary>
		private const string LOADING_PROGRESS_TEXT_NAME = "loading-progress-text";
		/// <summary>Name of the hint line under the progress bar.</summary>
		private const string LOADING_HINT_NAME = "loading-hint";
		/// <summary>
		/// The name of the optional status Label in the UI.
		/// </summary>
		private const string LOADING_STATUS_NAME = "loading-status";
		/// <summary>Name of the container holding the escape hatch.</summary>
		private const string LOADING_ACTIONS_NAME = "loading-actions";
		/// <summary>Name of the label explaining why the escape hatch appeared.</summary>
		private const string LOADING_STUCK_NAME = "loading-stuck";
		/// <summary>Name of the "Return to Login" button.</summary>
		private const string LOADING_RETURN_BUTTON_NAME = "loading-return-btn";

		/// <summary>
		/// How long the overlay may go without advancing (<see cref="NoteAdvance"/>) before the escape hatch is offered.
		/// </summary>
		/// <remarks>
		/// <b>A stall, not a duration.</b> The clock used to run from the moment the overlay came up, so a slow load that was
		/// working (biomes downloading on the web, grass being built behind the overlay) was told it was "taking longer than it
		/// should" while the bar was visibly moving. It now restarts whenever the bar rises within a stage or a new stage
		/// begins, so only a transition that has stopped moving offers the way out.
		/// <para>
		/// Longer than any honest pause. A world entry is three round trips and an
		/// Addressable preload; a scene load on a cold disk is seconds. A reconnect backoff can
		/// legitimately run for minutes, but that case raises <see cref="UITKReconnectDisplay"/>
		/// on top of this panel with a Cancel button of its own, so the player is not stuck
		/// there — this is the backstop for when nothing else is on screen.
		/// </para>
		/// <para>
		/// Deliberately generous rather than tight: offering a way out is harmless, but offering
		/// it during a slow-but-working load invites the player to abandon a login that was about
		/// to succeed.
		/// </para>
		/// </remarks>
		private const float EscapeHatchDelaySeconds = 45.0f;

		/// <summary>Unscaled time the overlay last advanced: came up, began a new stage, or rose within one.</summary>
		private float lastAdvanceUnscaled = -1.0f;
		/// <summary>The highest progress the bar has shown in the current stage (reset when a new stage begins).</summary>
		private float stageBestProgress;
		/// <summary>Hints shown during this showing: a stage counts as new once, so a hint flipping back and forth is not progress.</summary>
		private readonly System.Collections.Generic.HashSet<string> stagesSeen = new System.Collections.Generic.HashSet<string>();
		/// <summary>The rise in progress that counts as an advance (half a percent): a bar re-reporting one value is not moving.</summary>
		private const float AdvanceStep = 0.005f;

		/// <summary>
		/// The bar's share for the Addressable batches and the FishNet scene load: what they report fills 0 to this. The
		/// scene's own content follows them on the same bar, so a stage never starts again from 0 (the bar ran to 100% for the
		/// scene and then fell back to 0 for its biomes).
		/// </summary>
		private const float SceneStageEnd = 0.6f;
		/// <summary>Where the content loads (terrain, biomes, rivers) end on the bar; preparing grass, scatter and props fills the rest.</summary>
		private const float ContentLoadsEnd = 0.9f;
		/// <summary>The bar as shown in this showing: it only rises (reset when the overlay comes up).</summary>
		private float displayedProgress;

		/// <summary>
		/// Restarts the escape hatch's stall clock, and takes back an offer already made: loading has moved again.
		/// </summary>
		/// <remarks>
		/// The offer used to stay until the overlay hid, so a load that paused (a long frame, a big bundle on a slow line)
		/// and then carried on kept telling the player it had "stopped making progress" all the way to the world. Players
		/// read that as a hang and pressed Return to Login on loads that were about to succeed.
		/// </remarks>
		private void NoteAdvance()
		{
			this.lastAdvanceUnscaled = Time.unscaledTime;
			if (this.escapeHatchOffered)
			{
				this.escapeHatchOffered = false;
				ApplyEscapeHatch();
			}
		}

		/// <summary>Bytes of the scene download in flight when the stall clock last counted them; -1 when none.</summary>
		private long lastDownloadedBytes = -1;
		/// <summary>Bytes arriving that count as an advance: a scene's percentage can sit still while its one big bundle downloads.</summary>
		private const long DownloadAdvanceBytes = 256 * 1024;

		/// <summary>Counts bytes arriving for the scene download in flight as progress for the stall clock.</summary>
		private void TickDownloadProgress()
		{
			if (!SceneDownloadProgress.TryGetBytes(out long downloaded, out _))
			{
				this.lastDownloadedBytes = -1;
				return;
			}
			if (this.lastDownloadedBytes < 0 || downloaded < this.lastDownloadedBytes)
			{
				this.lastDownloadedBytes = downloaded;
				return;
			}
			if (downloaded - this.lastDownloadedBytes >= DownloadAdvanceBytes)
			{
				this.lastDownloadedBytes = downloaded;
				NoteAdvance();
			}
		}

		/// <summary>
		/// Longest world entry waits on <see cref="SceneContentLoads"/> once the character exists, before letting the
		/// player in with whatever has arrived. A slow web download of the terrain arrays is honest and is the case this
		/// wait exists for; a load whose owner never ends it must not hold the overlay for ever.
		/// </summary>
		private const float SceneContentTimeoutSeconds = 120.0f;

		/// <summary>
		/// Frames the content stage must be idle (nothing loading, nothing being prepared) before the overlay lets go. A load
		/// that ends hands on to work that starts on a later frame (a biome registers; the grass takes its terrains again on the
		/// next render), and a scene's loaders register from Start and sceneLoaded, so a single idle frame is not the end.
		/// </summary>
		private const int ContentSettleFrames = 8;

		/// <summary>
		/// Cache containing details for world scenes, including transition images.
		/// </summary>
		public WorldSceneDetailsCache Details;

		/// <summary>
		/// The default sprite to use for the loading screen.
		/// </summary>
		public Sprite DefaultLoadingScreenSprite;

		private VisualElement loadingImage;
		private VisualElement loadingProgressFill;
		/// <summary>Percentage label drawn on the progress bar.</summary>
		private Label loadingProgressText;
		/// <summary>Hint line under the progress bar.</summary>
		private Label loadingHint;
		/// <summary>
		/// Optional status line, used to explain a wait the player cannot otherwise see a
		/// reason for. Null when the document does not define one.
		/// </summary>
		private Label loadingStatus;
		/// <summary>Container holding the escape hatch; collapsed until it is offered.</summary>
		private VisualElement loadingActions;
		/// <summary>Explains why the escape hatch has appeared.</summary>
		private Label loadingStuck;
		/// <summary>The "Return to Login" button.</summary>
		private Button loadingReturnButton;
		/// <summary>
		/// The currently displayed loading screen sprite, or null if none is set.
		/// </summary>
		private Sprite currentSprite;

		/// <summary>
		/// Unscaled time at which the overlay last became visible, or -1 when it is not up.
		/// </summary>
		private float overlayShownAtUnscaled = -1.0f;

		/// <summary>
		/// True once the escape hatch has been offered for the current showing.
		/// </summary>
		/// <remarks>
		/// Latched rather than recomputed. Taking the button away again because a stalled load
		/// briefly ticked forward would be worse than leaving it: the player has already been told
		/// the transition is in trouble, and a control that appears and vanishes is not one anybody
		/// trusts enough to press.
		/// </remarks>
		private bool escapeHatchOffered;

		/// <summary>
		/// Resolves cached elements, subscribes to addressable progress updates, and seeds
		/// visibility from the processor's live state.
		/// </summary>
		/// <remarks>
		/// The seed matters whenever this control lives in a scene the processor is itself
		/// loading: every <see cref="AddressableLoadProcessor.OnProgressUpdate"/> raised
		/// before this Awake is lost, so the earliest tick it can observe arrives only once
		/// some later chained item finishes — leaving boot uncovered. Reading
		/// <see cref="AddressableLoadProcessor.IsLoading"/> starts it from the truth instead.
		/// Note this only holds when <c>StartOpen</c> is true, since
		/// <see cref="UITKControl.Awake"/> hides the control after this method returns
		/// otherwise.
		/// </remarks>
		public override void OnStarting()
		{
			base.OnStarting();

			if (Root != null)
			{
				loadingImage = Root.Q<VisualElement>(LOADING_IMAGE_NAME);
				loadingProgressFill = Root.Q<VisualElement>(LOADING_PROGRESS_FILL_NAME);
				loadingProgressText = Root.Q<Label>(LOADING_PROGRESS_TEXT_NAME);
				loadingHint = Root.Q<Label>(LOADING_HINT_NAME);
				loadingStatus = Root.Q<Label>(LOADING_STATUS_NAME);
				loadingActions = Root.Q<VisualElement>(LOADING_ACTIONS_NAME);
				loadingStuck = Root.Q<Label>(LOADING_STUCK_NAME);
				loadingReturnButton = Root.Q<Button>(LOADING_RETURN_BUTTON_NAME);

				/* Assigned, not accumulated: OnStarting runs again on every tree rebuild and the
				 * button is a new element each time. A rebuild that reused one would otherwise
				 * stack a second handler and quit to login twice on a single click. */
				if (loadingReturnButton != null)
				{
					loadingReturnButton.clicked += OnClick_ReturnToLogin;
				}
			}

			SetStatus(null);
			ApplyEscapeHatch();

			/* Unsubscribe first. OnStarting runs again on every visual tree rebuild — see the
			 * button wiring above, which is written as an assignment for the same reason — and
			 * this is a STATIC event, so unlike the elements it does not get thrown away with the
			 * tree. A bare += therefore added one more handler per rebuild — per hide/show, when hiding rebuilt the tree — and this overlay is
			 * hidden and re-shown on every scene transition and every reconnect. OnDestroying
			 * removes exactly one, so the rest outlive the panel: each surviving copy re-runs
			 * RefreshVisibility and SetProgress on every progress tick for the rest of the
			 * session. The handler is a method group rather than a lambda so the -= matches. */
			AddressableLoadProcessor.OnProgressUpdate -= OnProgressUpdate;
			AddressableLoadProcessor.OnProgressUpdate += OnProgressUpdate;

			SetLoadingImage(DefaultLoadingScreenSprite);

			addressableLoadActive = AddressableLoadProcessor.IsLoading;
			RefreshVisibility(forceRefresh: true);
		}

		/// <summary>
		/// Unsubscribes from addressable progress updates when the control is destroyed.
		/// </summary>
		public override void OnDestroying()
		{
			base.OnDestroying();

			AddressableLoadProcessor.OnProgressUpdate -= OnProgressUpdate;
			// Builders must not keep their covered budget once nothing covers the world.
			SceneContentLoads.Covered = false;
		}

		/// <summary>
		/// Subscribes to scene and reconnect events when the client is injected.
		/// </summary>
		public override void OnClientSet()
		{
			Client.NetworkManager.SceneManager.SceneRequestReceived += OnSceneStartLoad;
			Client.NetworkManager.SceneManager.SceneLoadProgressed += OnSceneProgressUpdate;
			Client.NetworkManager.SceneManager.SceneLoaded += OnSceneEndLoad;
			Client.NetworkManager.SceneManager.SceneRequestReceived += OnSceneStartUnload;
			Client.NetworkManager.SceneManager.SceneUnloaded += OnSceneEndUnload;

			Client.OnReconnectPending += Client_OnReconnectPending;
			Client.OnReconnectAttempt += Client_OnReconnectAttempt;
			Client.OnReconnectFailed += Client_OnReconnectFailed;
			Client.OnEnterGameWorld += Client_OnEnterGameWorld;
		}

		/// <summary>
		/// Unsubscribes from scene and reconnect events when the client is cleared.
		/// </summary>
		public override void OnClientUnset()
		{
			Client.NetworkManager.SceneManager.SceneRequestReceived -= OnSceneStartLoad;
			Client.NetworkManager.SceneManager.SceneLoadProgressed -= OnSceneProgressUpdate;
			Client.NetworkManager.SceneManager.SceneLoaded -= OnSceneEndLoad;
			Client.NetworkManager.SceneManager.SceneRequestReceived -= OnSceneStartUnload;
			Client.NetworkManager.SceneManager.SceneUnloaded -= OnSceneEndUnload;

			Client.OnReconnectPending -= Client_OnReconnectPending;
			Client.OnReconnectAttempt -= Client_OnReconnectAttempt;
			Client.OnReconnectFailed -= Client_OnReconnectFailed;
			Client.OnEnterGameWorld -= Client_OnEnterGameWorld;
		}

		/// <summary>
		/// True while an Addressable batch is driving the overlay.
		/// </summary>
		private bool addressableLoadActive;
		/// <summary>
		/// True while a FishNet scene load/unload or a reconnect attempt is driving the overlay.
		/// </summary>
		private bool sceneTransitionActive;
		/// <summary>
		/// True from the moment a reconnect is armed until the overlay is dismissed.
		/// </summary>
		/// <remarks>
		/// A scene-to-scene transfer is a deliberate disconnect: the scene server unloads the
		/// client's scene and drops it, and the client returns through the world server. The
		/// unload finishes first, so <see cref="OnSceneEndUnload"/> cleared the only active
		/// driver and the overlay came down over an emptied world — the player then watched
		/// nothing at all until the retry fired and raised it again.
		/// <para>
		/// Arming is the earliest honest signal that the transition is still running, so it gets
		/// its own driver rather than being folded into <see cref="sceneTransitionActive"/>,
		/// which the unload events own and will clear. Cleared only by <see cref="Hide"/> —
		/// reached on reconnect failure, and on world entry via
		/// <c>Client.DismissLoadingScreen</c> once the player character actually exists.
		/// </para>
		/// </remarks>
		private bool reconnectPendingActive;

		/// <summary>
		/// True from the moment the scene server accepts this client until the player character
		/// actually exists in the world.
		/// </summary>
		/// <remarks>
		/// World entry is three separate waits with gaps between them, and the other drivers
		/// only cover the waits. The FishNet scene load ends before the server has been told
		/// the client is in it, and the Addressable world preload ends before the server has
		/// spawned the character — so on each of those boundaries every driver was momentarily
		/// clear and the overlay came down over a half-built world with no player in it, for a
		/// full network round trip each time. The second gap is the worse of the two: the
		/// progress bar reaches 100%, the screen vanishes, and the player looks at an empty
		/// scene until the spawn lands.
		/// <para>
		/// <c>OnEnterGameWorld</c> is raised on SceneLoginSuccess, which precedes the scene
		/// load request, so this driver spans the whole entry. It is cleared only by
		/// <see cref="Hide"/> — reached from <c>Client.DismissLoadingScreen</c> once the local
		/// character starts, from the quit-to-login teardown, and on reconnect failure. Every
		/// way world entry can fail ends at one of those, and the servers bound the wait with
		/// their own scene-handshake and residency watchdogs.
		/// </para>
		/// </remarks>
		private bool worldEntryActive;

		/// <summary>
		/// True from the moment the local character exists until the scene's own content loads
		/// (<see cref="SceneContentLoads"/>: terrain arrays, biome art, river flow) have finished.
		/// </summary>
		/// <remarks>
		/// Those loads start from the scene's components once it is live, outside the FishNet scene load and the
		/// Addressable preload, so neither driver above sees them and the overlay came down while the ground was still
		/// arriving from the cache or the web server. This driver only ever keeps a showing overlay up (it is set
		/// only while visible, by <see cref="FinishWorldEntry"/>), so a load started later in play never raises it.
		/// </remarks>
		private bool sceneContentHold;
		/// <summary>Unscaled time <see cref="sceneContentHold"/> was set.</summary>
		private float sceneContentHoldSince;
		/// <summary>Consecutive frames of the hold with nothing loading or being prepared (<see cref="ContentSettleFrames"/>).</summary>
		private int contentIdleFrames;
		/// <summary>
		/// True once the content stage of this showing has settled and let go: the next refresh with no driver hides rather
		/// than holding again. Cleared whenever a driver runs (a new stage of the transition) and on <see cref="Hide(bool)"/>.
		/// </summary>
		private bool contentSettled;

		/// <summary>
		/// Shows the overlay while any driver is active and hides it only once every driver
		/// has finished.
		/// </summary>
		/// <remarks>
		/// The two drivers are independent and overlap constantly — entering the world runs
		/// an Addressable preload and a FishNet scene load at the same time. Letting either
		/// one call Hide() directly meant whichever finished first pulled the overlay out
		/// from under the other, exposing a half-built scene.
		/// </remarks>
		/// <param name="forceRefresh">
		/// Applies the target state even when <see cref="Visible"/> already matches it. Needed
		/// once at startup so the panel's child elements are synced to the seeded state rather
		/// than left at their authored defaults.
		/// </param>
		private void RefreshVisibility(bool forceRefresh = false)
		{
			bool driving = addressableLoadActive || sceneTransitionActive || reconnectPendingActive || worldEntryActive;
			if (driving)
			{
				contentSettled = false;
			}
			else if (Visible && Document != null && !sceneContentHold && !contentSettled)
			{
				/* Every driver is done, but what they loaded may still be fetching its own content (a world scene's terrain,
				 * biomes and rivers) and building from it (grass, scatter, prop pools). The login screen's world comes up from
				 * the boot preload and the overlay went down over it while all of that was still arriving, so the login panel
				 * stuttered under the player's hands. Hold until it has settled; only ever keeps a showing overlay up. */
				BeginContentHold();
			}
			bool shouldShow = driving || sceneContentHold;

			if (shouldShow && (forceRefresh || !Visible))
			{
				Show();
			}
			else if (!shouldShow && (forceRefresh || Visible))
			{
				Hide();
			}
		}

		/// <summary>
		/// Updates the loading progress bar and tracks whether an Addressable load is running.
		/// </summary>
		/// <remarks>
		/// <see cref="AddressableLoadProcessor.OnProgressUpdate"/> is a global aggregate: it
		/// reports on every load in flight, not just the one this screen cares about. That
		/// is exactly what an overall loading bar wants, but it means completion here says
		/// "the queue is empty", not "the transition is done" — hence the driver flags.
		/// </remarks>
		/// <param name="progress">The current loading progress (0-1).</param>
		public void OnProgressUpdate(float progress)
		{
			/* Incidental background asset loading. Once the player is in the world this
			 * must not touch the overlay at all — not to show it, and not to hide it:
			 * an unrelated Addressable load finishing would otherwise pull the loading
			 * screen out from under a genuine scene transition that is still running. */
			if (Client.LoadingSuppressed) return;

			addressableLoadActive = progress < 1.0f;
			RefreshVisibility();

			SetProgress(progress);
		}

		/// <summary>
		/// Shows the loading screen and resets the progress bar.
		/// </summary>
		public override void Show()
		{
			/* No LoadingSuppressed check here. Scene transitions and reconnects call this
			 * directly and must always be able to show the overlay; only the incidental
			 * Addressable path in OnProgressUpdate is suppressed. */
			// Read before base.Show(), which sets Visible.
			bool wasVisible = Visible;

			base.Show();

			/* Start the escape-hatch clock on the transition into visibility, not on every call.
			 * The drivers call Show() repeatedly — every Addressable progress tick can reach it —
			 * and restarting the clock each time meant the deadline could never be reached by an
			 * overlay that was busily reporting progress on a transfer that was going nowhere. */
			if (!wasVisible)
			{
				this.overlayShownAtUnscaled = Time.unscaledTime;
				this.escapeHatchOffered = false;
				this.stageBestProgress = 0.0f;
				this.stagesSeen.Clear();
				this.displayedProgress = 0.0f;
				NoteAdvance();
				ClearHints();
			}

			SetProgress(0.0f);
			ApplyEscapeHatch();
			if (loadingImage != null)
			{
				loadingImage.style.display = currentSprite != null ? DisplayStyle.Flex : DisplayStyle.None;
			}
		}

		/// <summary>
		/// Re-applies the escape hatch after the visual tree was rebuilt.
		/// </summary>
		/// <remarks>
		/// The overlay can be re-shown while the hatch is already offered — a reconnect attempt
		/// lands on an overlay that has been up for a minute — and the rebuilt tree carries the
		/// UXML's collapsed default, so without this the only control on the screen would silently
		/// disappear at the worst possible moment.
		/// </remarks>
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();
			ApplyEscapeHatch();
		}

		/// <inheritdoc/>
		protected override void OnAfterShow()
		{
			base.OnAfterShow();
			ApplyEscapeHatch();
		}

		/// <summary>
		/// Offers the escape hatch once the overlay has outlasted any honest transition, and
		/// keeps the deferred login notices moving.
		/// </summary>
		/// <remarks>
		/// This is the invariant this panel is responsible for: the loading overlay covers every
		/// other panel in the client, including the modals, so for as long as it is up it <b>is</b>
		/// the UI. Four independent drivers raise it and two of them —
		/// <see cref="worldEntryActive"/> and <see cref="reconnectPendingActive"/> — are cleared
		/// only by <see cref="Hide(bool)"/>, so anything that leaves one set holds the screen with
		/// nothing on it to press. Rather than enumerate the ways that can happen, the overlay
		/// gives itself a deadline and then offers a way out.
		/// </remarks>
		protected override void OnTick()
		{
			base.OnTick();

			// Login-flow notices are refused while another dialog is up; see LoginNotice.
			LoginNotice.Pump();

			TickSceneContentHold();
			ReportSceneContent();
			if (Visible)
			{
				TickDownloadProgress();
				RefreshHint();
			}

			/* Client null means boot: the overlay is covering the initial Addressable load, there
			 * is no session to quit and no login panel to return to yet. Offering the button there
			 * would be offering nothing. */
			if (!Visible || Client == null || this.escapeHatchOffered || this.overlayShownAtUnscaled < 0.0f)
			{
				return;
			}

			if (Time.unscaledTime - this.lastAdvanceUnscaled < EscapeHatchDelaySeconds)
			{
				return;
			}

			this.escapeHatchOffered = true;
			ApplyEscapeHatch();
		}

		/// <summary>
		/// Shows or collapses the escape hatch to match <see cref="escapeHatchOffered"/>.
		/// </summary>
		/// <remarks>
		/// Idempotent, and tolerates elements that are still null: it runs from
		/// <see cref="OnStarting"/>, <see cref="Show"/>, <see cref="OnAfterShow"/>,
		/// <see cref="OnAfterStarting"/> and <see cref="OnTick"/>, and on the very first show the
		/// visual tree does not exist yet.
		/// </remarks>
		private void ApplyEscapeHatch()
		{
			if (!this.authoredReleasesCursorCaptured)
			{
				this.authoredReleasesCursorCaptured = true;
				this.authoredReleasesCursor = ReleasesCursor;
			}

			if (loadingActions != null)
			{
				loadingActions.style.display = this.escapeHatchOffered ? DisplayStyle.Flex : DisplayStyle.None;
			}

			if (loadingStuck != null)
			{
				loadingStuck.text = this.escapeHatchOffered
					? "Loading has stopped making progress."
					: string.Empty;
			}

			/* A button nobody can click is not an escape hatch. The overlay is normally shown over
			 * gameplay with the cursor locked, and the panel is authored ReleasesCursor: 0 because
			 * declaring it statically would release the cursor on every routine scene load.
			 *
			 * Setting MouseMode alone was not enough, and produced exactly the dead end the hatch
			 * exists to prevent: PlayerInputController.HandleAutoDismiss runs every frame and
			 * takes the cursor straight back whenever no VISIBLE panel claims it through
			 * ReleasesCursor. This overlay did not claim it, so the cursor was released here and
			 * recaptured on the very next frame, leaving a Return to Login button on screen that
			 * could never be clicked. Claiming the cursor for exactly as long as the hatch is
			 * offered resolves both halves; it is handed back in Hide(), which clears the flag
			 * along with the offer. UITKChat claims the cursor the same way while its input has
			 * focus. */
			bool wantsCursor = this.authoredReleasesCursor || this.escapeHatchOffered;
			if (ReleasesCursor != wantsCursor)
			{
				ReleasesCursor = wantsCursor;
			}

			if (this.escapeHatchOffered)
			{
				PlayerInputController.MouseMode = true;
			}
		}

		/// <summary>
		/// The <see cref="UITKControl.ReleasesCursor"/> value the scene authored, before the
		/// escape hatch started borrowing it.
		/// </summary>
		/// <remarks>
		/// Captured rather than assumed false, so a scene that deliberately gives this overlay the
		/// cursor keeps it once the hatch is withdrawn. Read on the first
		/// <see cref="ApplyEscapeHatch"/>, which runs from <see cref="OnStarting"/> before
		/// anything here has written to the flag.
		/// </remarks>
		private bool authoredReleasesCursor;

		/// <summary>True once <see cref="authoredReleasesCursor"/> holds the authored value.</summary>
		private bool authoredReleasesCursorCaptured;

		/// <summary>
		/// Abandons whatever the overlay was waiting for and returns the player to the login screen.
		/// </summary>
		/// <remarks>
		/// <c>QuitToLogin</c> rather than a bare <see cref="Hide(bool)"/>. Hiding alone would
		/// reveal whichever panel happened to be underneath — which, on every path that reaches
		/// this button, is none: the login panel has hidden itself, character select hides on
		/// Stopped, and the world is either half-built or gone. The teardown is what puts a panel
		/// back and it is the route every login panel already implements.
		/// </remarks>
		public void OnClick_ReturnToLogin()
		{
			// Clear the drivers first so the teardown's own RefreshVisibility cannot raise the
			// overlay straight back up over the login screen. See OnQuitToLogin.
			Hide();

			if (Client != null)
			{
				Client.QuitToLogin();
			}
		}

		/// <summary>
		/// World entry is over (the local character exists): clears the entry drivers, but keeps the overlay up while
		/// the world scene is still loading or its own content is, so the player arrives in a finished world. Hides at
		/// once when neither is running or the overlay is not showing.
		/// </summary>
		/// <remarks>
		/// The character can spawn before the client has finished activating the world scene (its content is large,
		/// and on the web it may still be downloading). The scene's content loads only start once it has, so the
		/// running FishNet load (<see cref="sceneTransitionActive"/>, cleared by <see cref="OnSceneEndLoad"/>) is kept
		/// rather than cleared here, and the hold lasts until it ends and the content it started has arrived.
		/// </remarks>
		public void FinishWorldEntry()
		{
			if (!Visible || Document == null)
			{
				Hide();
				return;
			}
			addressableLoadActive = false;
			reconnectPendingActive = false;
			worldEntryActive = false;
			// Kept up by the running scene load as well (sceneTransitionActive), which the hold's deadline may clear.
			BeginContentHold();
			TickSceneContentHold();
		}

		/// <summary>Starts the content stage: the overlay stays up until the scene content has loaded and been prepared.</summary>
		private void BeginContentHold()
		{
			if (sceneContentHold)
			{
				return;
			}
			sceneContentHold = true;
			sceneContentHoldSince = Time.unscaledTime;
			contentIdleFrames = 0;
			SceneContentLoads.Covered = true;
		}

		/// <summary>
		/// While <see cref="sceneContentHold"/> is set: lets go once the world scene has loaded and its content has all
		/// arrived and been prepared (<see cref="SceneContentLoads.Busy"/>) for <see cref="ContentSettleFrames"/> frames in a
		/// row, or <see cref="SceneContentTimeoutSeconds"/> has passed.
		/// </summary>
		private void TickSceneContentHold()
		{
			if (!sceneContentHold)
			{
				return;
			}
			bool waiting = sceneTransitionActive || SceneContentLoads.Busy;
			contentIdleFrames = waiting ? 0 : contentIdleFrames + 1;
			if (waiting && Time.unscaledTime - sceneContentHoldSince >= SceneContentTimeoutSeconds)
			{
				Debug.LogWarning($"[Loading] Let the overlay go after {SceneContentTimeoutSeconds:0} s with {(sceneTransitionActive ? "the scene still loading" : "scene content still loading")}: {SceneContentLoads.Describe()}.");
				sceneTransitionActive = false;
			}
			else if (waiting || contentIdleFrames < ContentSettleFrames)
			{
				return;
			}
			sceneContentHold = false;
			contentSettled = true;
			SceneContentLoads.Covered = false;
			RefreshVisibility();
		}

		/// <summary>
		/// Puts the content stage's progress on the bar while the overlay is up and scene content is loading or being
		/// prepared. The scene load and the Addressable batch report their own progress while they run; once they reach the
		/// end, the content they started (terrain, biomes and what is built from them) is the rest of the wait, and the bar
		/// sat on 100% through it.
		/// </summary>
		private void ReportSceneContent()
		{
			if (!Visible || addressableLoadActive || sceneLoadReporting ||
				!SceneContentLoads.TryDescribe(out string hint, out float progress))
			{
				contentHint = null;
				return;
			}
			// The stage first: a new stage resets the stage's best progress, which the bar is then measured against. Kept
			// when the text is unchanged so the hint line sees the same reference and is not recomposed.
			if (!string.Equals(hint, contentHint, System.StringComparison.Ordinal))
			{
				contentHint = hint;
			}
			NoteStage(hint);
			if (SceneContentLoads.Pending > 0)
			{
				SetProgress(progress, SceneStageEnd, ContentLoadsEnd);
			}
			else
			{
				// Preparing: a probe with no progress holds the bar at the start of the preparing share.
				SetProgress(Mathf.Max(0.0f, progress), ContentLoadsEnd, 1.0f);
			}
		}

		/// <summary>True between a FishNet scene load's start and end: its own percentage owns the bar.</summary>
		private bool sceneLoadReporting;

		/// <summary>
		/// Hides the loading screen and clears the driver flags.
		/// </summary>
		/// <remarks>
		/// Clearing here keeps the flags honest when something outside this class hides the
		/// overlay (<c>Client.DismissLoadingScreen</c> does, on local character start).
		/// Stale flags would otherwise let the next refresh pop the overlay back up over
		/// live gameplay.
		/// <para>
		/// <b>This must override <c>Hide(bool)</c>, not <c>Hide()</c>.</b> <c>Hide()</c> is
		/// <c>Hide(IsAlwaysOpen)</c>, and the quit-to-login teardown calls <c>Hide(false)</c>
		/// directly — so with the clearing on the parameterless overload the teardown took the
		/// panel down without clearing a single driver, and <see cref="OnQuitToLogin"/> then
		/// re-ran <see cref="RefreshVisibility"/>, saw <see cref="worldEntryActive"/> still set
		/// from the session that had just ended, and put the overlay straight back up. The result
		/// was a full-screen loading overlay covering the login screen with no driver left that
		/// could ever take it down and, before the escape hatch below, no button on it: quitting
		/// to login from the world was itself a route to the unrecoverable empty screen.
		/// </para>
		/// </remarks>
		/// <param name="overrideIsAlwaysOpen">When true, the call is a no-op.</param>
		public override void Hide(bool overrideIsAlwaysOpen)
		{
			if (overrideIsAlwaysOpen || Document == null)
			{
				// Refused; the overlay is still up, so its drivers still describe the truth.
				base.Hide(overrideIsAlwaysOpen);
				return;
			}

			addressableLoadActive = false;
			sceneTransitionActive = false;
			reconnectPendingActive = false;
			worldEntryActive = false;
			sceneContentHold = false;
			contentSettled = false;
			sceneLoadReporting = false;
			SceneContentLoads.Covered = false;
			ClearHints();

			// The status line explains one specific wait; it must not survive into the next
			// one, which is usually an ordinary scene load with nothing to explain.
			SetStatus(null);

			// The next showing gets its own deadline and its own decision about the hatch.
			this.overlayShownAtUnscaled = -1.0f;
			this.escapeHatchOffered = false;
			ApplyEscapeHatch();

			/* The image persists with the tree. A scene transition sets its own after Show; a load
			 * that does not would otherwise open on the last transition's picture. */
			SetLoadingImage(DefaultLoadingScreenSprite);

			base.Hide(overrideIsAlwaysOpen);
		}

		/// <summary>
		/// Writes the status line, hiding it entirely when there is nothing to say.
		/// </summary>
		/// <remarks>
		/// Optional by design: the label is looked up by name and older documents that predate
		/// it simply resolve to null. A missing label costs the explanation, not the overlay.
		/// </remarks>
		/// <param name="text">Message to display, or null/empty to hide the line.</param>
		private void SetStatus(string text)
		{
			if (loadingStatus == null)
			{
				return;
			}

			bool hasText = !string.IsNullOrEmpty(text);
			loadingStatus.text = hasText ? text : string.Empty;
			loadingStatus.style.display = hasText ? DisplayStyle.Flex : DisplayStyle.None;
		}

		/// <summary>
		/// Re-asserts the overlay's own state after the quit-to-login teardown.
		/// </summary>
		/// <remarks>
		/// The base handler forces visibility straight from <c>CloseOnQuitToMenu</c>, and it does
		/// so through a path that bypasses this control's <see cref="Show"/>/<see cref="Hide"/>
		/// overrides — so the driver flags are left exactly as they were while the panel is
		/// switched underneath them. Either half of that mismatch is a visible fault: flags left
		/// set behind a hidden panel pop the overlay back up on the next progress tick, and a
		/// panel forced visible with no driver set has nothing that will ever take it down.
		/// Re-running the normal decision leaves the two in agreement whichever way the flag is
		/// configured.
		/// </remarks>
		public override void OnQuitToLogin()
		{
			base.OnQuitToLogin();

			RefreshVisibility(forceRefresh: true);
		}

		/// <summary>
		/// Holds the overlay up for the whole of world entry.
		/// </summary>
		/// <remarks>See <see cref="worldEntryActive"/>.</remarks>
		public void Client_OnEnterGameWorld()
		{
			SetLoadingImage(DefaultLoadingScreenSprite);
			worldEntryActive = true;
			RefreshVisibility();
		}

		/// <summary>
		/// Raises the overlay as soon as a reconnect is armed, before its delay elapses.
		/// </summary>
		/// <remarks>See <see cref="reconnectPendingActive"/>.</remarks>
		public void Client_OnReconnectPending()
		{
			SetLoadingImage(DefaultLoadingScreenSprite);
			reconnectPendingActive = true;
			RefreshVisibility();

			/* Say what the overlay is waiting for. A lost connection holds this screen for the
			 * whole backoff — up to several minutes across ten attempts — with a static image
			 * and a progress bar that never moves, which is indistinguishable from a hang.
			 *
			 * A scene handoff arrives here too, because that is how a zone change, a channel
			 * switch and a cross-scene respawn are implemented, and it is not an outage — it
			 * retries within a quarter of a second. Labelling a routine teleport "connection
			 * lost" would be worse than saying nothing, so those stay silent and keep the plain
			 * loading overlay.
			 *
			 * The text is set after RefreshVisibility because Show() is what resets the panel. */
			SetStatus(IsSceneHandoff() ? null : "Connection lost. Reconnecting...");
		}

		/// <summary>
		/// Whether the reconnect currently running is a deliberate scene handoff rather than a
		/// dropped connection.
		/// </summary>
		/// <remarks>See <see cref="ClientConnectionManager.IsSceneHandoffReconnect"/>.</remarks>
		private bool IsSceneHandoff() => Client?.Connection?.IsSceneHandoffReconnect ?? false;

		/// <summary>
		/// Resets the loading image and shows the screen on a reconnect attempt.
		/// </summary>
		/// <param name="attempts">The current attempt number.</param>
		/// <param name="maxAttempts">The maximum number of allowed attempts.</param>
		public void Client_OnReconnectAttempt(int attempts, int maxAttempts)
		{
			SetLoadingImage(DefaultLoadingScreenSprite);
			reconnectPendingActive = true;
			sceneTransitionActive = true;
			RefreshVisibility();

			// A scene handoff succeeds on its first attempt; anything past that is a genuine
			// failure and worth naming even when the drop that started it was deliberate.
			if (IsSceneHandoff() && attempts <= 1)
			{
				SetStatus(null);
				return;
			}

			SetStatus($"Reconnecting... (attempt {attempts} of {maxAttempts})");
		}

		/// <summary>
		/// Hides the loading screen on reconnect failure.
		/// </summary>
		public void Client_OnReconnectFailed()
		{
			Hide();
		}

		/// <summary>
		/// Sets the current loading image sprite as the background of the image element.
		/// </summary>
		/// <param name="sprite">The sprite to display, or null to clear.</param>
		private void SetLoadingImage(Sprite sprite)
		{
			currentSprite = sprite;
			if (loadingImage != null)
			{
				loadingImage.style.backgroundImage = sprite != null ? new StyleBackground(sprite) : new StyleBackground();
				loadingImage.style.display = sprite != null ? DisplayStyle.Flex : DisplayStyle.None;
			}
		}

		/// <summary>"Entering ..." for the FishNet scene load in flight; null when none is.</summary>
		private string sceneLoadHint;
		/// <summary>The content stage's line (<see cref="SceneContentLoads.TryDescribe"/>); null when it is not reporting.</summary>
		private string contentHint;
		/// <summary>"Loading ..." for the Addressable item in flight; rebuilt only when the item changes.</summary>
		private string addressableHint;
		/// <summary>The raw item name <see cref="addressableHint"/> was built from.</summary>
		private string addressableHintItem;

		/// <summary>The inputs <see cref="RefreshHint"/> last composed the line from; the line is rebuilt only when one changes.</summary>
		private string shownSceneHint, shownAddressableHint, shownContentHint;
		/// <summary>Download readings (tenths of a MB) the line was last composed with; -1 when none was shown.</summary>
		private long shownSceneTenths = -1, shownSceneTotalTenths = -1, shownItemTenths = -1, shownItemTotalTenths = -1;

		/// <summary>
		/// Player-facing names for the Addressable labels and scenes the client loads behind this overlay. Anything not
		/// listed is shown with its identifier spaced out (<see cref="Readable"/>).
		/// </summary>
		private static readonly System.Collections.Generic.Dictionary<string, string> FriendlyNames =
			new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
		{
			{ "Client_Static_Permanent", "client assets" },
			{ Constants.SharedStaticLabel, "game data" },
			{ "ClientPostboot", "game systems" },
			{ "ClientLauncher", "launcher" },
			{ "LoginBackdrop", "login world" },
			{ "ClientLoginGUI", "login screen" },
			{ "ClientWorldGUI", "interface" },
		};

		/// <summary>
		/// Counts a new stage of the transition: another scene, the next biome, the next Addressable item. A stage counts once
		/// per showing, so a line flipping back and forth is not progress.
		/// </summary>
		private void NoteStage(string stage)
		{
			if (!string.IsNullOrWhiteSpace(stage) && this.stagesSeen.Add(stage))
			{
				// Progress, and its bar starts again.
				this.stageBestProgress = 0.0f;
				NoteAdvance();
			}
		}

		/// <summary>Clears every source of the hint line (the overlay is coming up fresh or going away).</summary>
		private void ClearHints()
		{
			sceneLoadHint = null;
			contentHint = null;
			addressableHint = null;
			addressableHintItem = null;
			shownSceneHint = shownAddressableHint = shownContentHint = null;
			shownSceneTenths = shownSceneTotalTenths = shownItemTenths = shownItemTotalTenths = -1;
			SetHintText(null);
		}

		/// <summary>
		/// Writes the line under the bar: one row per load running at once (the FishNet scene load, the Addressable item in
		/// flight, and the scene's own content once those are done), each with its download where it has one.
		/// </summary>
		/// <remarks>
		/// World entry runs an Addressable batch and a FishNet scene load together, so a single "currently loading" would
		/// name one and hide the other; each gets its own row instead. Composed only when an input changes (downloads are
		/// compared in tenths of a MB), so a steady load costs no string work per frame.
		/// </remarks>
		private void RefreshHint()
		{
			string scene = sceneLoadReporting ? sceneLoadHint : null;
			long sceneTenths = -1, sceneTotalTenths = -1;
			if (scene != null && AddressableSceneProcessor.TryGetDownload(out long sceneDownloaded, out long sceneTotal) &&
				sceneTotal > 0 && sceneDownloaded < sceneTotal)
			{
				sceneTenths = ToTenthsOfMegabyte(sceneDownloaded);
				sceneTotalTenths = ToTenthsOfMegabyte(sceneTotal);
			}

			string item = null;
			long itemTenths = -1, itemTotalTenths = -1;
			if (addressableLoadActive &&
				AddressableLoadProcessor.TryGetCurrentItem(out string itemName, out _, out UnityEngine.ResourceManagement.AsyncOperations.DownloadStatus download))
			{
				if (!string.Equals(itemName, addressableHintItem, System.StringComparison.Ordinal))
				{
					addressableHintItem = itemName;
					addressableHint = $"Loading {FriendlyName(itemName)}";
					NoteStage(addressableHint);
				}
				item = addressableHint;
				if (download.TotalBytes > 0 && !download.IsDone && download.DownloadedBytes < download.TotalBytes)
				{
					itemTenths = ToTenthsOfMegabyte(download.DownloadedBytes);
					itemTotalTenths = ToTenthsOfMegabyte(download.TotalBytes);
				}
			}

			if (ReferenceEquals(scene, shownSceneHint) && ReferenceEquals(item, shownAddressableHint) &&
				ReferenceEquals(contentHint, shownContentHint) &&
				sceneTenths == shownSceneTenths && sceneTotalTenths == shownSceneTotalTenths &&
				itemTenths == shownItemTenths && itemTotalTenths == shownItemTotalTenths)
			{
				return;
			}
			shownSceneHint = scene;
			shownAddressableHint = item;
			shownContentHint = contentHint;
			shownSceneTenths = sceneTenths;
			shownSceneTotalTenths = sceneTotalTenths;
			shownItemTenths = itemTenths;
			shownItemTotalTenths = itemTotalTenths;

			var line = new System.Text.StringBuilder(96);
			AppendRow(line, scene, sceneTenths, sceneTotalTenths);
			AppendRow(line, item, itemTenths, itemTotalTenths);
			AppendRow(line, contentHint, -1, -1);
			SetHintText(line.Length > 0 ? line.ToString() : null);
		}

		/// <summary>Appends one row of the hint, with "(12.3 of 80.0 MB)" when a download is running.</summary>
		private static void AppendRow(System.Text.StringBuilder line, string row, long tenths, long totalTenths)
		{
			if (string.IsNullOrWhiteSpace(row))
			{
				return;
			}
			if (line.Length > 0)
			{
				line.Append('\n');
			}
			line.Append(row);
			if (totalTenths > 0)
			{
				line.Append(" (").Append((tenths / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
					.Append(" of ").Append((totalTenths / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
					.Append(" MB)");
			}
		}

		/// <summary>Bytes as whole tenths of a MB (1 MB = 1,048,576 bytes).</summary>
		private static long ToTenthsOfMegabyte(long bytes) => bytes * 10 / (1024 * 1024);

		/// <summary>The player-facing name of an Addressable label or scene (<see cref="FriendlyNames"/>).</summary>
		private static string FriendlyName(string identifier)
		{
			if (string.IsNullOrEmpty(identifier))
			{
				return "game files";
			}
			return FriendlyNames.TryGetValue(identifier, out string friendly) ? friendly : Readable(identifier);
		}

		/// <summary>An identifier spaced out for display: "Some_Label" and "SomeScene" become "Some Label" and "Some Scene".</summary>
		private static string Readable(string identifier)
		{
			var text = new System.Text.StringBuilder(identifier.Length + 8);
			for (int i = 0; i < identifier.Length; ++i)
			{
				char c = identifier[i];
				if (c == '_' || c == '-')
				{
					text.Append(' ');
					continue;
				}
				// A capital after a lower-case letter starts a word ("LoginBackdrop"); runs of capitals ("GUI") stay together.
				if (i > 0 && char.IsUpper(c) && char.IsLower(identifier[i - 1]))
				{
					text.Append(' ');
				}
				text.Append(c);
			}
			return text.ToString();
		}

		/// <summary>
		/// Writes the hint label, hiding it when there is nothing to say.
		/// </summary>
		/// <param name="text">The hint, or null to hide the line.</param>
		/// <remarks>
		/// Collapsed rather than left blank so the block above it stays vertically centred on
		/// itself — an empty label still occupies a line and shifts everything off-centre.
		/// </remarks>
		private void SetHintText(string text)
		{
			if (loadingHint == null)
			{
				return;
			}
			loadingHint.text = text ?? string.Empty;
			loadingHint.style.display = string.IsNullOrWhiteSpace(text) ? DisplayStyle.None : DisplayStyle.Flex;
		}

		/// <summary>
		/// Sets the progress bar fill width to the supplied normalised progress.
		/// </summary>
		/// <param name="progress">The progress in the range 0-1.</param>
		private void SetProgress(float progress) => SetProgress(progress, 0.0f, SceneStageEnd);

		/// <summary>
		/// Puts a stage's progress on the bar within its share (<paramref name="from"/> to <paramref name="to"/>). The bar only
		/// rises in a showing: a reading below what is shown (a wave widening as loads join, one stage handing over to the
		/// next) holds it where it is. The escape hatch's stall clock reads the stage's own progress, so a stage climbing
		/// beneath a held bar still counts as moving.
		/// </summary>
		private void SetProgress(float progress, float from, float to)
		{
			float clamped = Mathf.Clamp01(progress);
			if (clamped >= this.stageBestProgress + AdvanceStep)
			{
				this.stageBestProgress = clamped;
				NoteAdvance();
			}

			float shown = Mathf.Max(this.displayedProgress, Mathf.Lerp(from, to, clamped));
			this.displayedProgress = shown;

			if (loadingProgressFill != null)
			{
				loadingProgressFill.style.width = Length.Percent(shown * 100.0f);
			}

			if (loadingProgressText != null)
			{
				/* Rounded down, not to nearest. Showing "100%" while the bar is still moving is
				 * the one reading a loading screen must never give — a player who sees it and
				 * then waits assumes the client has hung. */
				loadingProgressText.text = $"{Mathf.FloorToInt(shown * 100.0f)}%";
			}
		}

		#region Scene Events
		/// <summary>
		/// Updates the loading image based on scene details when a scene starts loading.
		/// </summary>
		/// <param name="sceneHandle">The scene instance's network handle.</param>
		/// <param name="sceneId">The scene's manifest id.</param>
		/// <param name="isLoadRequested">True for a load; a release is <see cref="OnSceneStartUnload"/>'s.</param>
		private void OnSceneStartLoad(uint sceneHandle, ushort sceneId, bool isLoadRequested)
		{
			if (!isLoadRequested)
			{
				return;
			}

			sceneTransitionActive = true;
			sceneLoadReporting = true;
			RefreshVisibility();

			// The scene's name, as the world scene details key it: the file name of its asset in the manifest.
			NetworkSceneManifest manifest = NetworkSceneManifest.Load();
			if (manifest == null ||
				!manifest.TryGetSceneEntry(sceneId, out NetworkSceneManifest.SceneEntry sceneEntry) ||
				string.IsNullOrEmpty(sceneEntry.ScenePath))
			{
				return;
			}
			string sceneName = System.IO.Path.GetFileNameWithoutExtension(sceneEntry.ScenePath);

			/* Naming the destination turns an anonymous wait into a legible one. The player
			 * already knows they clicked something; the useful fact is where they are going,
			 * and it costs nothing since the scene id is in hand. */
			sceneLoadHint = string.IsNullOrWhiteSpace(sceneName) ? null : $"Entering {sceneName}";
			NoteStage(sceneLoadHint);
			RefreshHint();

			// Details is an Inspector reference and the overlay must survive it being unset:
			// an NRE here escapes into the scene manager's event invocation, which skips
			// the remaining SceneRequestReceived subscribers mid-transition.
			if (Details != null &&
				Details.Scenes != null &&
				Details.Scenes.TryGetValue(sceneName, out WorldSceneDetails details) &&
				details.SceneTransitionImage != null)
			{
				SetLoadingImage(details.SceneTransitionImage);
			}
		}

		/// <summary>
		/// Updates the loading progress bar on scene load progress.
		/// </summary>
		/// <param name="sceneHandle">The scene instance's network handle.</param>
		/// <param name="sceneId">The scene's manifest id.</param>
		/// <param name="progress">The load's progress, download included, from 0 to 1. It is also what moves the stall clock.</param>
		private void OnSceneProgressUpdate(uint sceneHandle, ushort sceneId, float progress)
		{
			SetProgress(progress);
		}

		/// <summary>
		/// Hides the loading screen when a scene finishes loading.
		/// </summary>
		/// <param name="sceneHandle">The scene instance's network handle.</param>
		/// <param name="sceneId">The scene's manifest id.</param>
		private void OnSceneEndLoad(uint sceneHandle, ushort sceneId)
		{
			sceneTransitionActive = false;
			sceneLoadReporting = false;
			sceneLoadHint = null;
			RefreshVisibility();
		}

		/// <summary>
		/// Resets the loading image and shows the screen when a scene starts unloading.
		/// </summary>
		/// <param name="sceneHandle">The scene instance's network handle.</param>
		/// <param name="sceneId">The scene's manifest id.</param>
		/// <param name="isLoadRequested">False for a release; a load is <see cref="OnSceneStartLoad"/>'s.</param>
		private void OnSceneStartUnload(uint sceneHandle, ushort sceneId, bool isLoadRequested)
		{
			if (isLoadRequested)
			{
				return;
			}

			SetLoadingImage(DefaultLoadingScreenSprite);
			sceneTransitionActive = true;
			RefreshVisibility();
		}

		/// <summary>
		/// Handles scene unload completion.
		/// </summary>
		/// <param name="sceneHandle">The released scene instance's network handle.</param>
		/// <param name="sceneId">The scene's manifest id.</param>
		private void OnSceneEndUnload(uint sceneHandle, ushort sceneId)
		{
			sceneTransitionActive = false;
			RefreshVisibility();
		}
		#endregion
	}
}
