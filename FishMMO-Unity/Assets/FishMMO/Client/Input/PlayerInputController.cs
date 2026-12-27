using Nucleus.Managers.NetworkLoop;
using Nucleus.Systems;
using Nucleus.Transports;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Logging;
using KinematicCharacterController;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System;

namespace FishMMO.Client
{
	/// <summary>
	/// Handles player input using the new Unity Input System and converts it to character actions.
	/// Subscribes to input action callbacks and manages UI toggles, movement, camera, and context menus.
	/// </summary>
	public class PlayerInputController : MonoBehaviour, INetworkLoopStepCallback
	{

		/// <summary>
		/// The last orientation method set on the character, so the per-frame input pass only calls
		/// <c>KCCPlayer.SetFacing</c> when the value actually changes. Null until the first set.
		/// </summary>
		private FacingMode? lastSentFacing;

		/// <summary>
		/// The ship the camera last turned with and the yaw its drawn hull showed then, so the next frame turns the camera by
		/// the difference. Default when the character is aboard none.
		/// </summary>
		private FloatingBoats.ShipRef cameraShip;
		private float cameraShipYaw;
		// ── Static mouse-mode & global input state ─────────────────────────

		/// <summary>
		/// True when the mouse mode was explicitly set by a UI element
		/// (prevents auto-dismiss from overriding a deliberate cursor show).
		/// </summary>
		public static bool ForcedMouseMode { get; private set; }

		/// <summary>
		/// Gets or sets the current mouse mode. True = cursor visible/unlocked.
		/// False = cursor hidden/locked to the game window.
		/// </summary>
		public static bool MouseMode
		{
			get => Cursor.visible;
			set
			{
				if (Cursor.visible == value) return;
				Cursor.visible = value;
				Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;

				if (!value && UnityEngine.EventSystems.EventSystem.current != null &&
					!UnityEngine.EventSystems.EventSystem.current.alreadySelecting)
				{
					UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
				}
#if UNITY_EDITOR
				if (!value) ForceClickMouseButtonInCenterOfGameWindow();
#endif
				OnToggleMouseMode?.Invoke(value);
			}
		}

		/// <summary>Invoked when MouseMode changes.</summary>
		public static event Action<bool> OnToggleMouseMode;

		/// <summary>Shared PlayerControls for read-only queries (hotkey bar, chat).</summary>
		public static PlayerControls Controls { get; private set; }

		/// <summary>
		/// Creates the shared <see cref="PlayerControls"/> asset and applies the player's saved
		/// keybinding overrides, without enabling any action map.
		/// </summary>
		/// <remarks>
		/// Split out of <see cref="InitializeControls"/> so the settings panel can list and rebind
		/// keys before the player has entered the world. The asset on its own is inert data: no
		/// action fires until a map is enabled, so creating it early does not make the world's
		/// input live on the login screen.
		/// <para>
		/// Called from the client's boot phase. Before that existed, the asset was created only by
		/// <see cref="Initialize"/> on world entry — so the Key Bindings tab had nothing to show
		/// until then, and a saved override was not read until then either.
		/// </para>
		/// </remarks>
		public static void EnsureControlsCreated()
		{
			if (Controls != null)
			{
				return;
			}

			Controls = new PlayerControls();

			/* Between the two, and nowhere else. A module's run-time actions (the Hotkeys module's extra bars' modifier and page actions) are
			 * created at run time because how many there are is a game setting; an enabled map
			 * refuses new actions, and the saved overrides can only be applied to bindings that
			 * already exist — so after the asset, before the overrides. */
			ModuleInputActions.AddActions(Controls);

			LoadBindingOverrides();
		}

		/// <summary>
		/// Raised whenever the effective key bindings may have changed: overrides loaded, a rebind or
		/// reset saved.
		/// </summary>
		/// <remarks>
		/// The hotkey bar draws each slot's key in its corner from the live bindings, and a rebind
		/// happens in the Options panel, a separate document. Without a notice the bar went on
		/// showing the key a slot used to have.
		/// </remarks>
		public static event Action OnBindingsChanged;

		/// <summary>Notifies binding subscribers, reporting rather than propagating a handler's failure.</summary>
		private static void RaiseBindingsChanged()
		{
			try
			{
				OnBindingsChanged?.Invoke();
			}
			catch (Exception ex)
			{
				Log.Error("PlayerInputController", "A key-binding subscriber threw.", ex);
			}
		}

		/// <summary>Ensures the static Controls instance is created and its maps are enabled.</summary>
		public static void InitializeControls()
		{
			EnsureControlsCreated();

			/* Enabling is idempotent and deliberately NOT skipped when the asset already exists:
			 * the boot phase creates it inert, so on the normal path this is the call that
			 * actually turns input on. An early-out on "already created" is how the player ends
			 * up in the world unable to move. */
			Controls.Enable();
			Controls.Player.Enable();
			Controls.UI.Enable();
		}

		/// <summary>Clears the forced-mouse-mode flag.</summary>
		public static void ResetForcedMouseMode() => ForcedMouseMode = false;

		/// <summary>
		/// Captures the cursor for aim mode and clears any forced release, whatever the current state.
		/// </summary>
		/// <remarks>
		/// For the player saying "back to the game" — leaving chat with Tab or by sending a line —
		/// where toggling would be wrong: the cursor may already be captured, since opening chat
		/// does not free it.
		/// </remarks>
		public static void EnterAimMode()
		{
			ForcedMouseMode = false;
			MouseMode = false;
		}

		/// <summary>Toggles mouse mode. Pass true to force the new state.</summary>
		public static void ToggleMouseMode(bool forceMouseMode = false)
		{
			ForcedMouseMode = forceMouseMode;
			MouseMode = !MouseMode;
		}

		/// <summary>Persists keybinding overrides to global configuration.</summary>
		/// <remarks>
		/// Through <see cref="ClientSettings.SetString"/>, which schedules the debounced write.
		/// Writing straight into the store left the new binding in memory only: it survived until
		/// something else happened to save the file, and was lost outright if nothing did.
		/// </remarks>
		public static void SaveBindingOverrides()
		{
			if (Controls == null)
			{
				return;
			}
			ClientSettings.SetString(ClientSettings.InputBindingOverridesKey, Controls.SaveBindingOverridesAsJson());
			RaiseBindingsChanged();
		}

#if UNITY_EDITOR
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		public static void ForceClickMouseButtonInCenterOfGameWindow()
		{
			var game = UnityEditor.EditorWindow.GetWindow(
				typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));
			if (game == null) return;
			Vector2 center = game.rootVisualElement.contentRect.center;
			game.SendEvent(new Event { button = 0, clickCount = 1,
				type = EventType.MouseDown, mousePosition = center });
		}
#endif

		// ── Instance state ─────────────────────────────────────────────────

		/// <summary>
		/// The player character associated with this input controller.
		/// </summary>
		public IPlayerCharacter Character { get; private set; }

		/// <summary>
		/// Indicates if a jump input has been queued for processing.
		/// </summary>
		private bool jumpQueued = false;
		/// <summary>
		/// Whether the jump key is held now: a swimmer rises while it is (<see cref="KCCMoveFlags.Ascend"/>).
		/// </summary>
		private bool jumpHeld = false;
		/// <summary>
		/// Indicates if crouch input is currently active.
		/// </summary>
		private bool crouchInputActive = false;
		/// <summary>
		/// Indicates if sprint input is currently active.
		/// </summary>
		private bool sprintInputActive = false;

		/// <summary>
		/// Current movement input vector from the Input System.
		/// </summary>
		private Vector2 moveInput;
		/// <summary>
		/// This frame's mouse movement, in counts (the Input System accumulates a delta over the frame).
		/// </summary>
		private Vector2 lookInput;
		/// <summary>
		/// The look stick's position, -1..1 on each axis: a rate, not a movement, so kept apart from the mouse's counts.
		/// </summary>
		private Vector2 stickLookInput;
		/// <summary>
		/// Current mouse scroll input value (y component).
		/// </summary>
		private float mouseScrollInput;

		/// <summary>
		/// Initializes the input controller for the specified player character.
		/// Subscribes to input events and character input handling.
		/// </summary>
		/// <param name="character">The player character to control.</param>
		public void Initialize(IPlayerCharacter character)
		{
			Character = character;

			if (Character == null)
			{
				return;
			}

			if (Character.KCCPlayer != null)
			{
				Character.KCCPlayer.OnHandleCharacterInput += KCCPlayer_OnHandleCharacterInput;
			}

			/* Ensures the shared PlayerControls exists and its maps are enabled. Saved keybinds
			 * are applied by EnsureControlsCreated when the asset is built — normally during the
			 * client's boot phase, long before this runs — so there is no second load here. */
			InitializeControls();

			// Start with cursor visible (login/loading state).
			MouseMode = true;

			/* Applied here, not only at boot. ClientSettings.ApplyAll runs before a world camera
			 * exists, so the camera it wants to write to is not there yet and the apply is a no-op.
			 * Nothing re-applied afterwards, which left the camera on its authored RotationSpeed --
			 * a saved sensitivity was stored and shown correctly in the options panel, but did not
			 * take effect until the player moved the slider, once per launch.
			 *
			 * This is the first point where the local character exists, so the world camera does
			 * too. Cheap and idempotent: it reads one float and writes one field. */
			ClientCameraSettings.ApplySaved();

			// The torch they left lit is lit again.
			ClientLightSettings.Begin(Character);

			SubscribeToInputActions();
		}

		/// <summary>
		/// Deinitializes the input controller, unsubscribing from input events and character input handling.
		/// </summary>
		public void Deinitialize()
		{
			/* Unsubscribing is NOT conditional on Character.
			 *
			 * PlayerControls is static and outlives this component, but the handlers registered
			 * against it are instance methods — so a teardown that skips the unsubscribe leaves
			 * the static action holding a delegate over a component that is destroyed moments
			 * later. Returning early on a null Character, which a despawn or scene transfer can
			 * produce, therefore leaks one dead subscriber per character for the session.
			 *
			 * The failure this produces is easy to misread: movement is polled through
			 * ReadValue and keeps working, while everything routed through a "performed"
			 * callback — interact, jump, crouch, sprint — is the half that suffers. */
			if (Character != null && Character.KCCPlayer != null)
			{
				Character.KCCPlayer.OnHandleCharacterInput -= KCCPlayer_OnHandleCharacterInput;
			}

			ClientLightSettings.End();
			BindCameraToTicks(unbind: true);
			UnsubscribeFromInputActions();
		}

		/// <summary>
		/// Subscribes to all relevant input actions from this character's
		/// PlayerControls instance. Called once from Initialize().
		/// </summary>
		private void SubscribeToInputActions()
		{
			if (Controls == null) return;

			// Player continuous input
			Controls.Player.Move.performed += OnMovePerformed;
			Controls.Player.Move.canceled += OnMoveCanceled;

			Controls.Player.Look.performed += OnLookPerformed;
			Controls.Player.Look.canceled += OnLookCanceled;

			Controls.UI.ScrollWheel.performed += OnScrollWheelPerformed;
			Controls.UI.ScrollWheel.canceled += OnScrollWheelCanceled;

			Controls.Player.Jump.performed += OnJumpPerformed;
			Controls.Player.Jump.canceled += OnJumpCanceled;
			Controls.Player.Crouch.performed += OnCrouchPerformed;
			Controls.Player.Crouch.canceled += OnCrouchCanceled;
			Controls.Player.Sprint.performed += OnSprintPerformed;
			Controls.Player.Sprint.canceled += OnSprintCanceled;

			// Player action callbacks
			Controls.Player.Interact.performed += OnInteractPerformed;
			Controls.Player.PinTarget.performed += OnPinTargetPerformed;
			Controls.Player.CarriedLight.performed += OnCarriedLightPerformed;
			Controls.Player.ToggleFirstPerson.performed += OnToggleFirstPersonPerformed;
			Controls.Player.SwapShoulder.performed += OnSwapShoulderPerformed;
			Controls.Player.ToggleMouseMode.performed += OnToggleMouseModePerformed;
			Controls.Player.Cancel.performed += OnCancelPerformed;
			Controls.Player.CloseLastUI.performed += OnCloseLastUIPerformed;
			Controls.Player.Chat.performed += OnChatPerformed;

			// UI/Menu toggles
			Controls.Player.Inventory.performed += OnInventoryPerformed;
			Controls.Player.Abilities.performed += OnAbilitiesPerformed;
			Controls.Player.Equipment.performed += OnEquipmentPerformed;
			Controls.Player.Guild.performed += OnGuildPerformed;
			Controls.Player.Party.performed += OnPartyPerformed;
			Controls.Player.Friends.performed += OnFriendsPerformed;
			Controls.Player.Achievements.performed += OnAchievementsPerformed;
			Controls.Player.Factions.performed += OnFactionsPerformed;
			Controls.Player.Minimap.performed += OnMinimapPerformed;
			Controls.Player.WorldMap.performed += OnWorldMapPerformed;
			Controls.Player.Lore.performed += OnLorePerformed;
			Controls.Player.ArenaScoreboard.performed += OnArenaScoreboardPerformed;
			Controls.Player.Pet.performed += OnPetPerformed;
			Controls.Player.Options.performed += OnOptionsPerformed;
			Controls.Player.Menu.performed += OnMenuPerformed;
		}

		/// <summary>
		/// Unsubscribes from all input actions to prevent memory leaks and unwanted input processing.
		/// </summary>
		private void UnsubscribeFromInputActions()
		{
			if (Controls == null) return;

			// Player continuous input
			Controls.Player.Move.performed -= OnMovePerformed;
			Controls.Player.Move.canceled -= OnMoveCanceled;

			Controls.Player.Look.performed -= OnLookPerformed;
			Controls.Player.Look.canceled -= OnLookCanceled;

			Controls.UI.ScrollWheel.performed -= OnScrollWheelPerformed;
			Controls.UI.ScrollWheel.canceled -= OnScrollWheelCanceled;

			Controls.Player.Jump.performed -= OnJumpPerformed;
			Controls.Player.Jump.canceled -= OnJumpCanceled;
			Controls.Player.Crouch.performed -= OnCrouchPerformed;
			Controls.Player.Crouch.canceled -= OnCrouchCanceled;
			Controls.Player.Sprint.performed -= OnSprintPerformed;
			Controls.Player.Sprint.canceled -= OnSprintCanceled;

			// Player action callbacks
			Controls.Player.Interact.performed -= OnInteractPerformed;
			Controls.Player.PinTarget.performed -= OnPinTargetPerformed;
			Controls.Player.CarriedLight.performed -= OnCarriedLightPerformed;
			Controls.Player.ToggleFirstPerson.performed -= OnToggleFirstPersonPerformed;
			Controls.Player.SwapShoulder.performed -= OnSwapShoulderPerformed;
			Controls.Player.ToggleMouseMode.performed -= OnToggleMouseModePerformed;
			Controls.Player.Cancel.performed -= OnCancelPerformed;
			Controls.Player.CloseLastUI.performed -= OnCloseLastUIPerformed;
			Controls.Player.Chat.performed -= OnChatPerformed;

			// UI/Menu toggles
			Controls.Player.Inventory.performed -= OnInventoryPerformed;
			Controls.Player.Abilities.performed -= OnAbilitiesPerformed;
			Controls.Player.Equipment.performed -= OnEquipmentPerformed;
			Controls.Player.Guild.performed -= OnGuildPerformed;
			Controls.Player.Party.performed -= OnPartyPerformed;
			Controls.Player.Friends.performed -= OnFriendsPerformed;
			Controls.Player.Achievements.performed -= OnAchievementsPerformed;
			Controls.Player.Factions.performed -= OnFactionsPerformed;
			Controls.Player.Minimap.performed -= OnMinimapPerformed;
			Controls.Player.WorldMap.performed -= OnWorldMapPerformed;
			Controls.Player.Lore.performed -= OnLorePerformed;
			Controls.Player.ArenaScoreboard.performed -= OnArenaScoreboardPerformed;
			Controls.Player.Pet.performed -= OnPetPerformed;
			Controls.Player.Options.performed -= OnOptionsPerformed;
			Controls.Player.Menu.performed -= OnMenuPerformed;
		}

		/// <summary>
		/// Unity event called when the object becomes enabled and active.
		/// Shows key UI elements for the player.
		/// </summary>
		private void OnEnable()
		{
			UIManager.Show("UIHealthBar");
			UIManager.Show("UIManaBar");
			UIManager.Show("UIStaminaBar");
			UIManager.Show("UIHotkeyBar");
			UIManager.Show("UIChat");
			UIManager.Show("UIBuff");
			UIManager.Show("UIDebuff");
			UIManager.Show("UIMinimap");

			/* The crosshair stays in this list even though UITKCrosshair drives its own
			 * visibility from OnToggleMouseMode. When hiding disabled a StartOpen:0 panel's
			 * UIDocument, its visual tree never cloned, OnStarting never ran, and the subscription
			 * that would show it never existed; this first Show() broke that deadlock. OnStarting
			 * now runs at scene load, and this Show() puts the crosshair up before the first
			 * toggle; from then on the panel follows mouse mode (hidden while the cursor is free). */
			UIManager.Show("UICrosshair");
		}

		/// <summary>
		/// Unity event called when the object becomes disabled or inactive.
		/// Hides key UI elements for the player.
		/// </summary>
		private void OnDisable()
		{
			UIManager.Hide("UIHealthBar");
			UIManager.Hide("UIManaBar");
			UIManager.Hide("UIStaminaBar");
			UIManager.Hide("UIHotkeyBar");
			UIManager.Hide("UIChat");
			UIManager.Hide("UIBuff");
			UIManager.Hide("UIDebuff");
			UIManager.Hide("UIMinimap");
			UIManager.Hide("UIMap");
			UIManager.Hide("UICrosshair");
		}

		/// <summary>
		/// Cleans up input subscriptions on the static Controls to prevent
		/// leaks when the GameObject is destroyed without Deinitialize().
		/// </summary>
		private void OnDestroy()
		{
			if (Character != null && Character.KCCPlayer != null)
				Character.KCCPlayer.OnHandleCharacterInput -= KCCPlayer_OnHandleCharacterInput;
			BindCameraToTicks(unbind: true);
			UnsubscribeFromInputActions();
		}

		/// <summary>
		/// Determines if input should be processed for the player character.
		/// Input is only processed if the character is alive, mouse mode is off, and no UI input field has focus.
		/// </summary>
		/// <returns>True if input can be processed; otherwise, false.</returns>
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
		private bool CanUpdateInput()
		{
			if (Character.TryGet(out ICharacterDamageController damageController))
			{
				if (!damageController.IsAlive)
				{
					return false;
				}
			}
			// A spectating game master flying the free camera is not driving their character.
			return !PlayerInputController.MouseMode && !UIManager.InputControlHasFocus() && !ArenaSpectatorCamera.Active;
		}

		/// <summary>
		/// Handles character input for KinematicCharacterController.
		/// Converts input states into KCCInputReplicateData for movement replication.
		/// </summary>
		/// <returns>KCCInputReplicateData containing movement and camera input.</returns>
		public KCCInputReplicateData KCCPlayer_OnHandleCharacterInput()
		{
			int moveFlags = 0;
			moveFlags.EnableBit(KCCMoveFlags.IsActualData);

			if (!CanUpdateInput())
			{
				jumpQueued = false;
				jumpHeld = false;
				crouchInputActive = false;
				sprintInputActive = false;
				moveInput = Vector2.zero;
				lookInput = Vector2.zero;
				stickLookInput = Vector2.zero;

				return new KCCInputReplicateData(0.0f,
												 0.0f,
												 moveFlags,
												 Character.KCCPlayer.CharacterCamera.CameraTransform.position,
												 Character.KCCPlayer.CharacterCamera.CameraTransform.rotation);
			}

			if (jumpQueued)
			{
				moveFlags.EnableBit(KCCMoveFlags.Jump);
				jumpQueued = false;
			}
			if (jumpHeld)
			{
				moveFlags.EnableBit(KCCMoveFlags.Ascend);
			}
			if (crouchInputActive)
			{
				moveFlags.EnableBit(KCCMoveFlags.Crouch);
			}
			if (sprintInputActive)
			{
				moveFlags.EnableBit(KCCMoveFlags.Sprint);
			}

			return new KCCInputReplicateData(moveInput.y,
											 moveInput.x,
											 moveFlags,
											 Character.KCCPlayer.CharacterCamera.CameraTransform.position,
											 Character.KCCPlayer.CharacterCamera.CameraTransform.rotation);
		}

		/// <summary>
		/// Unity event called every frame. Handles right-click context menu and auto-dismiss logic.
		/// </summary>
		private void Update()
		{
			if (Character == null)
			{
				return;
			}

			HandleBrowserCursorRelease();
			HandleRightClickContextMenu();
			HandleAutoDismiss();
		}

		/// <summary>
		/// Frees the cursor when the browser has already freed it (web builds only).
		/// </summary>
		/// <remarks>
		/// A browser releases a pointer lock on Escape, and on a switch of tab or window, and no page
		/// can stop it. Without this the game still believed the cursor was captured. The release is
		/// forced so <see cref="HandleAutoDismiss"/> does not capture it straight back: the player
		/// takes it again with the mouse-mode key or the close key (~ or Escape), as from any other
		/// deliberate release.
		/// </remarks>
		private static void HandleBrowserCursorRelease()
		{
			if (WebGLPointerLockGuard.ConsumeBrowserRelease() && !PlayerInputController.MouseMode)
			{
				PlayerInputController.ToggleMouseMode(true);
			}
		}

		/// <summary>
		/// Unity event called every frame after all Update functions have been called.
		/// Handles camera input for the player character.
		/// </summary>
		private void LateUpdate()
		{
			BindCameraToTicks();
			if (!HasCamera())
			{
				return;
			}
			TurnCameraWithGround();
			if (cameraInputFrame == Time.frameCount)
			{
				// Moved before this frame's tick: the smoother has since put the character where this frame draws it.
				Character.KCCPlayer.CharacterCamera.FollowDrawnAnchor(Time.unscaledDeltaTime);
				return;
			}
			cameraInputFrame = Time.frameCount;
			HandleCameraInput();
		}

		/// <summary>The network loop whose pre-tick (EarlyStateUpdate) moves the camera on frames that tick; null when none is bound.</summary>
		private NetworkLoopManager cameraNetworkLoopManager;

		/// <summary>The frame whose look and zoom input the camera last took, so each frame's is taken once.</summary>
		private int cameraInputFrame = -1;

		/// <summary>True when there is a player camera to move, and it is not watching an arena match.</summary>
		private bool HasCamera() => Character != null && Character.KCCPlayer != null &&
			Character.KCCPlayer.CharacterCamera != null && !ArenaSpectatorCamera.Active;

		/// <summary>
		/// Before a tick: takes this frame's look and zoom input and moves the camera, so the tick's input traces along the
		/// view about to be shown. Once a frame, however many ticks it runs.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Why before the tick.</b> The tick's input is built in its fixed update, and its aim is traced along the camera.
		/// Moved in LateUpdate alone, the camera it traced along would be the previous frame's, without this frame's mouse.
		/// </para>
		/// <para>
		/// <b>Not the pose that is drawn.</b> The character's GraphicalSmoother stands at the tick boundary from this step to
		/// the end of the tick, and slides to this frame's place after it. LateUpdate therefore places the camera again
		/// (<see cref="KCCCamera.FollowDrawnAnchor"/>). Drawn from here, every frame that ticked showed the view up to a frame
		/// of movement behind the character, and the world shook at the tick rate while the player ran.
		/// </para>
		/// </remarks>
		private void OnPreTickMoveCamera()
		{
			if (!HasCamera() || cameraInputFrame == Time.frameCount)
			{
				return;
			}
			cameraInputFrame = Time.frameCount;
			HandleCameraInput();
		}

		/// <inheritdoc/>
		NetworkLoopSteps INetworkLoopStepCallback.GetNetworkLoopSteps() => NetworkLoopSteps.EarlyStateUpdate;

		/// <inheritdoc/>
		void INetworkLoopStepCallback.OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => OnPreTickMoveCamera();

		/// <summary>
		/// Registers the camera on the character's network loop, once it has one; with <paramref name="unbind"/>, lets go.
		/// </summary>
		/// <remarks>
		/// Callbacks of one step run in registration order, and this binds after the character started, so on
		/// EarlyStateUpdate the camera moves after the character's smoother has finished its slide. The tick's input is built
		/// later, in the prediction controller's early fixed update.
		/// </remarks>
		private void BindCameraToTicks(bool unbind = false)
		{
			NetworkLoopManager networkLoopManager = unbind || Character == null || Character.KCCPlayer == null
				? null
				: Character is BaseCharacter character ? character.NetworkLoopManager : null;
			if (ReferenceEquals(networkLoopManager, cameraNetworkLoopManager))
			{
				return;
			}
			if (cameraNetworkLoopManager != null)
			{
				cameraNetworkLoopManager.UnregisterNetworkLoopStepCallbacks(this);
			}
			cameraNetworkLoopManager = networkLoopManager;
			if (cameraNetworkLoopManager != null)
			{
				cameraNetworkLoopManager.RegisterNetworkLoopStepCallbacks(this);
			}
		}

		/// <summary>
		/// Turns the camera's heading with the mover or ship the character stands on, as far as it turned since the last frame.
		/// </summary>
		/// <remarks>
		/// In LateUpdate only, never before a tick: a ship's drawn place is worked out once a frame, from how far the clock is
		/// into the tick, and before the tick that is still the previous frame's. Asked for then, every hull was drawn a second
		/// time where the last frame had it.
		/// </remarks>
		private void TurnCameraWithGround()
		{
			if (Character.Motor != null && Character.KCCPlayer.CharacterCamera.TurnWithMover && Character.Motor.AttachedRigidbody != null)
			{
				PhysicsMover mover = Character.Motor.AttachedRigidbody.GetComponent<PhysicsMover>();
				if (mover != null)
				{
					Character.KCCPlayer.CharacterCamera.Heading = mover.RotationDeltaFromInterpolation * Character.KCCPlayer.CharacterCamera.Heading;
					Character.KCCPlayer.CharacterCamera.Heading = Vector3.ProjectOnPlane(Character.KCCPlayer.CharacterCamera.Heading, Character.Motor.CharacterUp).normalized;
				}
			}

			/* A ship under way turns the camera of a character aboard it, by the yaw its drawn hull turned through since the
			 * last frame, as a PhysicsMover does above. The character faces the camera, and its facing comes from the camera's
			 * rotation in its input every tick: a camera left fixed in the world would hold the rider's facing fixed in the
			 * world through a bend or the swing at anchor, whatever the motor turned. The drawn hull, not the collider: it is
			 * drawn at the character's own lag, so the view keeps its bearing on the deck the player sees. Unconditional, not
			 * behind TurnWithMover: the facing depends on it. */
			FloatingBoats.ShipRef ship = Character.KCCPlayer.ShipAboard;
			if (FloatingBoats.TryGetDrawnYaw(ship, out float shipYaw))
			{
				if (cameraShip.Equals(ship))
				{
					float turn = Mathf.DeltaAngle(cameraShipYaw, shipYaw);
					if (turn != 0f)
					{
						KCCCamera camera = Character.KCCPlayer.CharacterCamera;
						Vector3 up = Character.Motor != null ? Character.Motor.CharacterUp : Vector3.up;
						Vector3 planar = Vector3.ProjectOnPlane(FloatingBoats.Turned(camera.Heading, turn), up);
						if (planar.sqrMagnitude > 1e-8f)
						{
							camera.Heading = planar.normalized;
						}
					}
				}
				cameraShip = ship;
				cameraShipYaw = shipYaw;
			}
			else
			{
				cameraShip = default;
			}
		}

		/// <summary>
		/// Gives the camera this frame's look and zoom input, or none while the player's input goes elsewhere.
		/// </summary>
		private void HandleCameraInput()
		{
			if (CanUpdateInput())
			{
				Character.KCCPlayer.UpdateCamera(Time.unscaledDeltaTime, -mouseScrollInput, LookDegrees());

				/* Only when it actually changes.
				 *
				 * SetFacing applies the method at once and every tick's input carries it to the server,
				 * so setting the value it had just read back off the controller every frame does nothing
				 * the tick does not already do. The orientation method changes
				 * when the player toggles a camera mode, which is not a per-frame event. */
				FacingMode facing = Character.KCCPlayer.CharacterController.Facing;
				if (!lastSentFacing.HasValue ||
					lastSentFacing.Value != facing)
				{
					lastSentFacing = facing;
					Character.KCCPlayer.SetFacing(facing);
				}
			}
			else
			{
				lookInput = Vector2.zero;
				stickLookInput = Vector2.zero;
				mouseScrollInput = 0f;
				Character.KCCPlayer.UpdateCamera(Time.unscaledDeltaTime, 0.0f, Vector3.zero);
			}
		}

		/// <summary>
		/// Automatically dismisses mouse mode when forced mouse mode is inactive and no UI panels remain open.
		/// </summary>
		private void HandleAutoDismiss()
		{
			/* Asks whether any visible panel needs the cursor, rather than whether anything is
			 * Escape-closable. Those are different questions, and conflating them meant a panel
			 * could only keep the cursor by also agreeing to be closed with Escape. */
			if (!PlayerInputController.ForcedMouseMode && !UIManager.AnyCursorReleasingVisible())
			{
				if (PlayerInputController.MouseMode)
				{
					PlayerInputController.ToggleMouseMode();
				}
			}
		}

		/// <summary>
		/// Checks for right-click input while in MouseMode. If the current target is another player character
		/// within range, opens a context menu with interaction options.
		/// </summary>
		private void HandleRightClickContextMenu()
		{
			if (!PlayerInputController.MouseMode)
			{
				return;
			}

			/* A spectating game master flies a free camera and the right button is that camera's
			 * look control — the same reason CanUpdateInput() excludes the spectator. Without
			 * this, holding it to look opened a menu on whoever the camera happened to be
			 * pointed at. */
			if (ArenaSpectatorCamera.Active)
			{
				return;
			}

			Mouse mouse = Mouse.current;
			if (mouse == null || !mouse.rightButton.wasPressedThisFrame)
			{
				return;
			}

			/* Asked AFTER the button edge, so the pick costs nothing on the frames it cannot
			 * matter.
			 *
			 * The right button already means something wherever it lands inside the interface —
			 * split a stack, unequip a socket, take back a trade offer, clear a hotkey, close a
			 * dropdown — and the poll below never asked whether the cursor was over a panel at
			 * all. So a player right-clicking an item in their bag while another player stood
			 * behind the bag got both: the item action, and a context menu raised over the window
			 * at Popup layer. The menu is placed with its top-left at the cursor, so the click
			 * they made next landed on its first entry rather than on the control they were
			 * using. Same predicate UITKDragObject uses to tell a world click from a UI click. */
			if (UIManager.ControlHasFocus())
			{
				return;
			}

			if (!Character.TryGet(out ITargetController targetController))
			{
				return;
			}

			Transform target = targetController.Current.Target;
			if (target == null)
			{
				return;
			}

			/* The target arrives from the hover trace, which normalises a destroyed character to
			 * null on the way in — but a character mid-spawn or mid-despawn can still be there
			 * with no system yet, and asking one whether it is ours throws. */
			IPlayerCharacter targetPlayer = target.GetComponent<IPlayerCharacter>();
			if (targetPlayer == null || targetPlayer.NetworkSystem == null || targetPlayer.NetworkSystem.IsController(ControllerType.Client))
			{
				return;
			}

			long targetCharacterID = targetPlayer.ID;

			if (!UIManager.TryGetTK("UIContextMenu", out UITKContextMenu contextMenu))
			{
				return;
			}

			IPlayerCharacter capturedTarget = targetPlayer;

			var entries = new List<(string label, Action callback)>();
			entries.Add(("Inspect", new Action(() =>
			{
				if (UIManager.TryGetTK("UIInspect", out UITKInspect uiInspect))
				{
					uiInspect.Inspect(capturedTarget);
				}
			})));
			/* Every other action is a CharacterMenuEntries entry (Add Friend, Invite to Party, Trade, Report, ...), in
			 * their order. The name is read now, while the menu is built: by the time an entry is clicked the
			 * character may have despawned and its pooled instance belong to somebody else. */
			CharacterMenuEntries.AppendTo(entries, new CharacterMenuTarget(targetCharacterID, capturedTarget.CharacterName, CharacterMenuSource.World));

			contextMenu.Open(entries);
		}

		// --- Continuous Input Callbacks ---

		private void OnMovePerformed(InputAction.CallbackContext context)
		{
			moveInput = context.ReadValue<Vector2>();
		}

		private void OnMoveCanceled(InputAction.CallbackContext context)
		{
			moveInput = Vector2.zero;
		}

		/// <summary>
		/// One Look action carries both the mouse's delta and the right stick, which mean different things: counts
		/// moved this frame, and a held position. Sorted by the device so each is converted to degrees its own way.
		/// </summary>
		private void OnLookPerformed(InputAction.CallbackContext context)
		{
			if (context.control?.device is Gamepad)
			{
				stickLookInput = context.ReadValue<Vector2>();
			}
			else
			{
				lookInput = context.ReadValue<Vector2>();
			}
		}

		private void OnLookCanceled(InputAction.CallbackContext context)
		{
			if (context.control?.device is Gamepad)
			{
				stickLookInput = Vector2.zero;
			}
			else
			{
				lookInput = Vector2.zero;
			}
		}

		/// <summary>
		/// This frame's look, in degrees: mouse counts at the sensitivity's degrees per count, and the stick at its rate for
		/// the frame's length (ClientCameraSettings).
		/// </summary>
		private Vector3 LookDegrees()
		{
			Vector2 degrees = lookInput * ClientCameraSettings.MouseDegreesPerCount
				+ stickLookInput * (ClientCameraSettings.StickDegreesPerSecondAtFullDeflection * Time.unscaledDeltaTime);
			return new Vector3(degrees.x, degrees.y, 0f);
		}

		private void OnScrollWheelPerformed(InputAction.CallbackContext context)
		{
			mouseScrollInput = context.ReadValue<Vector2>().y;
		}

		private void OnScrollWheelCanceled(InputAction.CallbackContext context)
		{
			mouseScrollInput = 0f;
		}

		private void OnJumpPerformed(InputAction.CallbackContext context)
		{
			jumpQueued = true;
			jumpHeld = true;
		}

		private void OnJumpCanceled(InputAction.CallbackContext context)
		{
			jumpHeld = false;
		}

		private void OnCrouchPerformed(InputAction.CallbackContext context)
		{
			crouchInputActive = true;
		}

		private void OnCrouchCanceled(InputAction.CallbackContext context)
		{
			crouchInputActive = false;
		}

		private void OnSprintPerformed(InputAction.CallbackContext context)
		{
			sprintInputActive = true;
		}

		private void OnSprintCanceled(InputAction.CallbackContext context)
		{
			sprintInputActive = false;
		}

		// --- Action Callbacks ---

		/// <summary>
		/// Callback for when the Interact input action is performed.
		/// Attempts to interact with the current target if possible.
		/// </summary>
		private void OnInteractPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			if (!CanUpdateInput() || UIManager.ControlHasFocus()) return;

			/* Instrumented at every early-out. "Pressing E does nothing" has half a dozen distinct
			 * causes spread over two machines, and this handler used to decline all of its own in
			 * silence — so a live report could not even be split into "the client never sent" vs
			 * "the server refused". Debug level; raise it while chasing an interaction report and
			 * every press says exactly how far it got. */
			if (!Character.TryGet(out ITargetController targetController))
			{
				Log.Debug("Interact", "Refused: character has no target controller.");
				return;
			}

			Transform target = targetController.Current.Target;
			if (target == null)
			{
				Log.Debug("Interact", "Refused: no hover target under the cursor.");
				return;
			}

			IInteractable interactable = InteractableResolver.Resolve(target.gameObject);
			if (interactable == null)
			{
				Log.Debug("Interact", $"Refused: '{target.name}' has no interactable.");
				return;
			}
			/* The client keeps its own copy of the limiter so holding the key does not
			 * spam the server. It is spent here and again server-side against that peer's
			 * own clock; the two never see each other's value. */
			if (!interactable.CanInteract(Character))
			{
				Log.Debug("Interact",
					$"Refused: CanInteract false on '{target.name}' (corpse={InteractableResolver.IsCorpse(target.gameObject)}, inRange={interactable.InRange(Character.Transform)}).");
				return;
			}
			if (!interactable.TryConsumeInteractRateLimit(Character))
			{
				Log.Debug("Interact", $"Refused: rate limited on '{target.name}'.");
				return;
			}
			if (interactable.ID == 0)
			{
				/* Worth its own line: an interactable whose scene-object ID never arrived sends 0,
				 * and the server logs only "Missing SceneObject ID:0" — this names the object and
				 * the real fault (client-side registration). */
				Log.Debug("Interact", $"Sending ID 0 for '{target.name}' - its scene-object ID was never assigned client-side.");
			}

			Log.Debug("Interact", $"Sent interact {interactable.ID} ('{target.name}').");
			Client.Broadcast(new InteractableBroadcast()
			{
				InteractableID = interactable.ID,
			}, Channel.Reliable);
		}

		/// <summary>
		/// Callback for the pin-target key: pins the hovered character (moving a held pin to it), or releases the pin when
		/// the pointer is on the pinned character or on nothing. See <see cref="ITargetController.TogglePinnedTarget"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Purely a HUD action. The pin never steers an ability: acquisition stays a server-side
		/// raycast from the replicated aim, so this key changes what the player is SHOWN, not what
		/// they hit. That is why it carries no rate limit and sends nothing of its own — the
		/// controller folds the pin into the advisory target report it already makes.
		/// </para>
		/// <para>
		/// Gated on typing alone, like every other HUD shortcut here — Inventory, the minimap, the
		/// map, Options. It used to demand <c>CanUpdateInput()</c> as well, which requires the
		/// cursor to be locked and a live character to read the state from, and that was the wrong
		/// question for this key. The hover trace reads <c>Mouse.current.position</c> whatever the
		/// cursor mode is, so with the cursor free the frame tracks what the MOUSE is over — a
		/// player can point at a character, watch the frame frame it, and get nothing at all from
		/// the key. The aliveness half of the old gate was merely redundant rather than wrong: a
		/// dead player holds no pin at all, because their own death releases it on the next trace
		/// tick.
		/// </para>
		/// </remarks>
		private void OnPinTargetPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;

			if (!Character.TryGet(out ITargetController targetController))
			{
				return;
			}

			targetController.TogglePinnedTarget();
		}

		/// <summary>
		/// Callback for the light key: lights the torch the character wears, or puts it away.
		/// </summary>
		/// <remarks>
		/// Gated on typing alone, like the HUD shortcuts: it changes nothing but how the character is seen, so a free cursor is
		/// no reason to refuse it.
		/// </remarks>
		private void OnCarriedLightPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;

			ClientLightSettings.Toggle(text =>
			{
				if (UIManager.TryGetTK("UIToast", out UITKToast toast))
				{
					toast.Show(text, ToastSeverity.Warning);
				}
			});
		}

		/// <summary>
		/// Callback for toggling first-person camera mode: into first person, or back to the camera style in use before.
		/// </summary>
		/// <remarks>
		/// A style change rather than a zoom to zero, so first person is the same view however it was reached (this key or
		/// the Options panel), and the panel shows what the key did (ClientCameraSettings.OnStyleChanged).
		/// </remarks>
		private void OnToggleFirstPersonPerformed(InputAction.CallbackContext context)
		{
			if (!CanUpdateInput()) return;
			ClientCameraSettings.ToggleFirstPerson();
		}

		/// <summary>
		/// Moves the over-the-shoulder view to the other shoulder; saved, so the Options panel shows it.
		/// </summary>
		private void OnSwapShoulderPerformed(InputAction.CallbackContext context)
		{
			if (!CanUpdateInput()) return;
			ClientCameraSettings.SwapShoulder();
		}

		/// <summary>
		/// Callback for cancel input action.
		/// Interrupts the current ability if possible.
		/// </summary>
		private void OnCancelPerformed(InputAction.CallbackContext context)
		{
			if (IsTypedCharacter(context)) return;
			if (Character.TryGet(out IAbilityController abilityController))
			{
				abilityController.Interrupt(Character);
			}
		}

		/// <summary>
		/// Callback for the mouse-mode input action. Releases or recaptures the cursor on demand.
		/// </summary>
		/// <remarks>
		/// Releasing is forced so it survives <see cref="HandleAutoDismiss"/>, which recaptures the
		/// cursor as soon as no panel is open. That is right when a panel released it and wrong when
		/// the player asked for it — unforced, this key would release the cursor and have it taken
		/// straight back. Pressing it again clears the flag and hands control back to the panels.
		/// </remarks>
		/// <param name="context">Input callback context.</param>
		private void OnToggleMouseModePerformed(InputAction.CallbackContext context)
		{
			/* Tab is this key. In the chat input it means "back to the game": leave the field
			 * (the line is kept) and capture the cursor, so the player can stop typing and aim in
			 * one press. Done here rather than in the chat's own key handler because this callback
			 * and UI Toolkit's dispatch run in no fixed order — had chat released the field first,
			 * this would see no field focused and toggle straight back to mouse mode.
			 *
			 * Any other text field keeps Tab inert: toggling there took the cursor back
			 * mid-sentence, the same gap the panel toggles closed with TypingIntoField. */
			if (TypingIntoField)
			{
				ChatWindow.Current?.LeaveInputToAimMode();
				return;
			}
			PlayerInputController.ToggleMouseMode(!PlayerInputController.MouseMode);
		}

		/// <summary>
		/// Callback for closing the last UI element.
		/// If no UI can be closed and mouse mode is active, toggles mouse mode off.
		/// </summary>
		private void OnCloseLastUIPerformed(InputAction.CallbackContext context)
		{
			if (IsTypedCharacter(context)) return;
			if (!UIManager.CloseNext())
			{
				if (PlayerInputController.MouseMode)
				{
					PlayerInputController.ToggleMouseMode();
				}
			}
		}

		/// <summary>
		/// Callback for chat input action (Enter or '/'): opens chat in mouse mode, or with Enter while typing sends the line
		/// (see UITKChat.OnChatKey).
		/// </summary>
		private void OnChatPerformed(InputAction.CallbackContext context)
		{
			bool enter = context.control is UnityEngine.InputSystem.Controls.KeyControl key && key.keyCode == Key.Enter;
			if (ChatWindow.Current != null)
			{
				ChatWindow.Current.OnChatKey(enter);
			}
			else
			{
				// No chat window (the Chat module is not installed): the key opens the core command line.
				CommandLine.OnChatKey(enter);
			}
		}

		/// <summary>
		/// Callback for equipment input action. Toggles the equipment UI.
		/// </summary>
		/// <remarks>
		/// The panel takes its own preview camera from the character it is showing, so nothing is
		/// handed over here. Injection at this point made the preview a property of the hotkey
		/// rather than of the panel: any other route to opening it arrived with no camera at all.
		/// </remarks>
		private void OnEquipmentPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			// By name, like the other window keys: the equipment window is the Items module's (absent: the key does nothing).
			UIManager.ToggleVisibility("UIEquipment");
		}

		// --- UI Toggle Callbacks ---

		/// <summary>
		/// True when a panel toggle bound to a letter key must be ignored because the player is
		/// typing into a text field.
		/// </summary>
		/// <remarks>
		/// Movement already gates on this (see the CanReadInput path) and so does the hotkey bar,
		/// but the window toggles did not — so typing an ordinary sentence into chat opened the
		/// inventory on "i", the guild panel on "g", and so on. The panel that opened then took
		/// focus off the chat field, which is why the rest of the sentence went nowhere: the two
		/// symptoms are one bug.
		/// </remarks>
		private static bool TypingIntoField => UIManager.InputControlHasFocus();

		/// <summary>
		/// True when Cancel or CloseLastUI was fired by the ~ key while the player is typing.
		/// </summary>
		/// <remarks>
		/// Both actions are bound to Escape and ~ (see <see cref="CancelKey"/>). ~ and ` are characters
		/// a chat line or a password may contain, so while a text field has focus the key types and
		/// does nothing else: a cast is not interrupted and no panel closes. Escape keeps working there.
		/// </remarks>
		private static bool IsTypedCharacter(InputAction.CallbackContext context)
		{
			return TypingIntoField &&
				   context.control is UnityEngine.InputSystem.Controls.KeyControl key &&
				   key.keyCode == Key.Backquote;
		}


		private void OnInventoryPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIInventory");
		}

		private void OnAbilitiesPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIAbilities");
		}

		private void OnGuildPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIGuild");
		}

		private void OnPartyPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIParty");
		}

		private void OnFriendsPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIFriendList");
		}

		private void OnAchievementsPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIAchievements");
		}

		private void OnFactionsPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIFactions");
		}

		private void OnMinimapPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIMinimap");
		}

		/// <summary>
		/// Callback for the world map shortcut.
		/// </summary>
		/// <remarks>
		/// A key of its own rather than sharing the minimap's. The two are different things — one
		/// hides a permanent HUD element, the other opens a window — and one key for both would
		/// make the common action (open the map) also perform the rare and confusing one (make the
		/// minimap disappear). The minimap's own MAP button opens the same panel for players who
		/// never learn the key.
		/// <para>
		/// The map holds <b>M</b> and the minimap <b>N</b>, the pair swapped from their earlier
		/// assignment. M is the mnemonic for the map, and the map is the one that opens a window
		/// the player looks for by name; the minimap is the smaller, quieter of the two and takes
		/// the key beside it. Both are defaults, so a player who has ever rebound either keeps
		/// their own key — this changes nothing for them.
		/// </para>
		/// </remarks>
		private void OnWorldMapPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIMap");
		}

		/*
		 * The panels below are opened by the player, so each has a key. The ones that are NOT
		 * here are deliberate.
		 *
		 * A merchant, bank, loot window, NPC dialogue, shrine, gathering node, trade container,
		 * MAILBOX or DUNGEON FINDER is opened by the SERVER, in a reply sent after it has
		 * validated an interaction with something in the world. There is nothing for a key to do
		 * in those cases: pressing it would either open a window the server never populated, or
		 * claim to open a mailbox the character is not standing in front of — and a player who
		 * found the empty window would reasonably report it as broken.
		 *
		 * The scene channel picker and the instance panel are reached from the menu for the
		 * reason the menu documents: they are rare, deliberate acts rather than windows a player
		 * flicks in and out of.
		 */

		private void OnLorePerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UILore");
		}

		/// <summary>
		/// Callback for the arena scoreboard shortcut.
		/// </summary>
		/// <remarks>
		/// A key of its own because it is used in the middle of a fight: the scoreboard is glanced
		/// at and dismissed while playing, so it does not release the cursor and must not need the
		/// menu. Outside a match it opens with a note saying so rather than doing nothing, so the
		/// key never reads as broken.
		/// </remarks>
		private void OnArenaScoreboardPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIArenaScoreboard");
		}

		private void OnPetPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIPetControl");
		}

		/// <summary>
		/// Callback for the settings shortcut.
		/// </summary>
		/// <remarks>
		/// A key of its own as well as the route through the menu. Options is the panel a player
		/// reaches for when something is wrong — the sound is too loud, the frame rate is wrong,
		/// a key does not do what they expect — and making that a two-step trip through a menu
		/// that pauses nothing is a poor trade for one keyboard letter.
		/// </remarks>
		private void OnOptionsPerformed(InputAction.CallbackContext context)
		{
			if (TypingIntoField) return;
			UIManager.ToggleVisibility("UIOptions");
		}

		/// <summary>
		/// Callback for the menu key (F1). Opens or closes the game menu.
		/// </summary>
		/// <remarks>
		/// Not Escape: a browser keeps Escape for itself — it releases the cursor and leaves
		/// fullscreen, and the game usually never sees the press — so on web the menu could not be
		/// reached from it. Escape still closes the menu, as the top panel, through CloseLastUI.
		/// </remarks>
		private void OnMenuPerformed(InputAction.CallbackContext context)
		{
			UIManager.ToggleVisibility("UIMenu");
		}

		/// <summary>Loads keybinding overrides from global config.</summary>
		/// <remarks>
		/// Public so the boot phase can apply saved bindings as soon as the configuration is
		/// loaded, rather than leaving them until world entry.
		/// </remarks>
		public static void LoadBindingOverrides()
		{
			if (FishMMO.Shared.Configuration.GlobalSettings == null || Controls == null) return;
			if (!FishMMO.Shared.Configuration.GlobalSettings.TryGetString(ClientSettings.InputBindingOverridesKey, out string json)
				|| string.IsNullOrEmpty(json))
			{
				return;
			}

			/* The overrides live as one value in a plain-text config file the player can edit and
			 * that a crash can truncate mid-write. LoadBindingOverridesFromJson throws on anything
			 * malformed, and this runs unguarded from Initialize() during world entry — so a
			 * single corrupt character aborted input initialisation entirely, leaving the player
			 * in the world with no controls at all. Worse, the only route to "Reset All Keys" is
			 * the Options panel, which needs working input to reach: the failure was
			 * unrecoverable in-game and could only be fixed by hand-editing the file.
			 *
			 * Dropping the key and continuing costs the player their rebinds once. That is a far
			 * better outcome than a session that cannot be played, and it is self-correcting —
			 * the next rebind writes a clean value back. */
			try
			{
				Controls.LoadBindingOverridesFromJson(json);
			}
			catch (Exception ex)
			{
				Log.Error("PlayerInputController",
					"Saved keybinding overrides could not be parsed and have been discarded; " +
					"the default bindings are in effect.", ex);
				ClientSettings.SetString(ClientSettings.InputBindingOverridesKey, string.Empty);
			}

			RaiseBindingsChanged();
		}
	}
}