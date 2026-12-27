using Nucleus.Connections;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Auth.Core;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit implementation of the character selection control. Shows the account's
	/// characters, allows selecting/connecting/deleting and entering character creation.
	/// </summary>
	/// <remarks>
	/// The characters stand in the login backdrop (<see cref="CharacterSelectPreview"/>), in the open middle of this
	/// screen: a click on one selects it, as does a click on the name over its head, and the left and right arrows step
	/// along the row. The buttons are a bar along the bottom. With no backdrop to stand in, the names fall back to a plain
	/// list in the middle of the screen.
	/// </remarks>
	public class UITKCharacterSelect : UITKControl
	{
		/// <summary>
		/// Full-screen forms are not windows: there is nowhere to drag them to.
		/// </summary>
		/// <remarks>See <see cref="UITKControl.CanDrag"/>, which defaults every
		/// <see cref="UITKPanelLayer.Window"/> panel to draggable.</remarks>
		protected override bool CanDrag => false;

		/// <summary>
		/// The name of the connect button in the UI.
		/// </summary>
		private const string CONNECT_BUTTON_NAME = "character-connect-btn";
		/// <summary>
		/// The name of the delete button in the UI.
		/// </summary>
		private const string DELETE_BUTTON_NAME = "character-delete-btn";
		/// <summary>
		/// The name of the create button in the UI.
		/// </summary>
		private const string CREATE_BUTTON_NAME = "character-create-btn";
		/// <summary>
		/// The name of the quit-to-login button in the UI.
		/// </summary>
		private const string QUIT_LOGIN_BUTTON_NAME = "character-quit-login-btn";
		/// <summary>
		/// The name of the quit button in the UI.
		/// </summary>
		private const string QUIT_BUTTON_NAME = "character-quit-btn";
		/// <summary>
		/// The name of the character list container in the UI.
		/// </summary>
		private const string CHARACTER_LIST_NAME = "character-list";
		/// <summary>
		/// The name of the refresh button in the UI.
		/// </summary>
		private const string REFRESH_BUTTON_NAME = "character-refresh-btn";
		/// <summary>
		/// The name of the open area the characters are seen and clicked through.
		/// </summary>
		private const string STAGE_NAME = "character-stage";
		/// <summary>
		/// The USS class the name list carries when there is no stand to put the names over: a plain column.
		/// </summary>
		private const string CHARACTER_LIST_COLUMN_CLASS = "character-list--column";
		/// <summary>
		/// The USS class of the character the pointer is over.
		/// </summary>
		private const string CHARACTER_ROW_HOVER_CLASS = "character-row--hover";
		/// <summary>
		/// How far over the top of its head a character's name sits, in metres.
		/// </summary>
		private const float NAME_HEIGHT = 0.12f;
		/// <summary>
		/// The name of the status Label in the UI.
		/// </summary>
		private const string STATUS_NAME = "character-status";

		/// <summary>
		/// The USS class applied to each character row.
		/// </summary>
		private const string CHARACTER_ROW_CLASS = "character-row";
		/// <summary>
		/// The USS class applied to the selected character row.
		/// </summary>
		private const string CHARACTER_ROW_SELECTED_CLASS = "character-row--selected";
		/// <summary>
		/// The USS class applied to the character name label within a row.
		/// </summary>
		private const string CHARACTER_ROW_NAME_CLASS = "character-row__name";
		/// <summary>
		/// The USS class applied to the character scene label within a row.
		/// </summary>
		private const string CHARACTER_ROW_SCENE_CLASS = "character-row__scene";

		/// <summary>
		/// View model for a single character row.
		/// </summary>
		private class CharacterRow
		{
			/// <summary>
			/// The root VisualElement for this character row.
			/// </summary>
			public VisualElement Root;
			/// <summary>
			/// The Label displaying the character name.
			/// </summary>
			public Label Name;
			/// <summary>
			/// The Label displaying the scene name.
			/// </summary>
			public Label Scene;
			/// <summary>
			/// The character details associated with this row.
			/// </summary>
			public CharacterDetails Details;
		}

		/// <summary>
		/// Called when a Character List is received and ready to use.
		/// </summary>
		public Action OnCharacterListStart;

		/// <summary>
		/// Called after OnCharacterListStart finishes.
		/// </summary>
		public Action OnCharacterListEnd;

		/// <summary>
		/// Reference to the Cinematic Camera attached to this UI control.
		/// </summary>
		public CinematicCamera CinematicCamera;

		private VisualElement characterListContainer;
		private VisualElement stage;
		/// <summary>Each row's character's part of the screen, in panel space, in row order. Empty for one that is not in view.</summary>
		private readonly List<Rect> characterRects = new List<Rect>();
		/// <summary>The row whose character is under the pointer, or -1.</summary>
		private int hoveredRow = -1;
		/// <summary>The fly-in has brought the camera to the characters, so it is kept framed on them.</summary>
		private bool arrived;
		private Button connectButton;
		private Button deleteButton;
		/// <summary>Re-requests the character list; disabled while a request is outstanding.</summary>
		private Button refreshButton;
		/// <summary>Explains a list that did not arrive. Collapsed when there is nothing to say.</summary>
		private Label statusLabel;

		/// <summary>
		/// The list of all character row view models currently displayed.
		/// </summary>
		private readonly List<CharacterRow> characterList = new List<CharacterRow>();
		/// <summary>
		/// The currently selected character row, or null if none is selected.
		/// </summary>
		private CharacterRow selectedCharacter;

		/// <summary>
		/// Told whenever the character shown as selected changes: its details, or null when none is (the list was
		/// emptied). The login backdrop's preview stands that character's model at its spot.
		/// </summary>
		public static event Action<CharacterDetails> OnSelectedCharacterChanged;

		/// <summary>
		/// Told whenever the account's characters change: all of them, in the order they are shown, or none. The login
		/// backdrop stands their models. Always raised before the selection that goes with it.
		/// </summary>
		public static event Action<IReadOnlyList<CharacterDetails>> OnCharactersChanged;

		/// <summary>
		/// The account's characters as the server last described them.
		/// </summary>
		/// <remarks>
		/// The rows used to be the only record of what the server had sent, and rows do not
		/// survive this panel. It is authored <c>StartOpen: 0</c>, so when hiding disabled the
		/// document it had no visual tree at all on the first login when the list arrived, and
		/// <see cref="CreateCharacterRow"/> dropped every character on the floor — the player
		/// reached an empty character screen with a Create button and no explanation. On later
		/// arrivals the handler hid the panel first, which then disabled the UIDocument and
		/// discarded the tree, built the rows into that discarded tree, and then showed the panel
		/// again — re-cloning the UXML and its empty list.
		/// <para>
		/// Holding the characters here makes the rows a rendering of state rather than the state
		/// itself, so <see cref="RebuildCharacterRows"/> can run from
		/// <see cref="OnAfterShow"/>/<see cref="OnAfterStarting"/> against whatever tree is
		/// actually on screen. See <see cref="UITKControl.OnAfterShow"/>.
		/// </para>
		/// </remarks>
		private readonly List<CharacterDetails> characters = new List<CharacterDetails>();

		/// <summary>
		/// Name of the character the player had highlighted, so the highlight survives a rebuild.
		/// </summary>
		private string selectedCharacterName;

		/// <summary>
		/// Resolves and caches visual elements and wires up button callbacks.
		/// </summary>
		public override void OnStarting()
		{
			if (Root == null)
			{
				return;
			}

			characterListContainer = Root.Q<VisualElement>(CHARACTER_LIST_NAME);
			connectButton = Root.Q<Button>(CONNECT_BUTTON_NAME);
			deleteButton = Root.Q<Button>(DELETE_BUTTON_NAME);
			refreshButton = Root.Q<Button>(REFRESH_BUTTON_NAME);
			statusLabel = Root.Q<Label>(STATUS_NAME);
			stage = Root.Q<VisualElement>(STAGE_NAME);
			hoveredRow = -1;

			if (stage != null)
			{
				stage.RegisterCallback<PointerDownEvent>(OnStagePointerDown);
				stage.RegisterCallback<PointerMoveEvent>(OnStagePointerMove);
				stage.RegisterCallback<PointerLeaveEvent>(OnStagePointerLeave);
			}
			// On the way down: a focused button takes the arrows to move the focus.
			Root.RegisterCallback<KeyDownEvent>(OnArrowKey, TrickleDown.TrickleDown);
			Root.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);

			if (refreshButton != null)
			{
				refreshButton.clicked += OnClick_Refresh;
			}

			if (connectButton != null)
			{
				connectButton.clicked += OnClick_SelectCharacter;
			}
			if (deleteButton != null)
			{
				deleteButton.clicked += OnClick_DeleteCharacter;
			}

			Button createButton = Root.Q<Button>(CREATE_BUTTON_NAME);
			if (createButton != null)
			{
				createButton.clicked += OnClick_CreateCharacter;
			}

			Button quitToLoginButton = Root.Q<Button>(QUIT_LOGIN_BUTTON_NAME);
			if (quitToLoginButton != null)
			{
				quitToLoginButton.clicked += OnClick_QuitToLogin;
			}

			Button quitButton = Root.Q<Button>(QUIT_BUTTON_NAME);
			if (quitButton != null)
			{
				quitButton.clicked += OnClick_Quit;
			}

			// Enter plays the highlighted character, Escape goes back to the login screen.
			// Enter observes the same lock as the Connect button it mirrors; see LoginKeys.Attach.
			LoginKeys.Attach(this, Root, OnClick_SelectCharacter, OnClick_QuitToLogin, () => !replyGuard.IsPending);
			LoginKeys.SetTabOrder(Root, connectButton, createButton, deleteButton, refreshButton, quitToLoginButton, quitButton);
		}

		/// <summary>
		/// Subscribes to connection, authentication, and character broadcast events when the client is injected.
		/// </summary>
		public override void OnClientSet()
		{
			Client.NetworkManager.TransportManager.ConnectionLocalStateChanged += ClientManager_OnClientConnectionState;
			Client.NetworkManager.MessageManager.RegisterMessageHandler<CharacterListBroadcast>(OnClientCharacterListBroadcastReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<CharacterListResultBroadcast>(OnClientCharacterListResultBroadcastReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<CharacterCreateBroadcast>(OnClientCharacterCreateBroadcastReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<CharacterDeleteBroadcast>(OnClientCharacterDeleteBroadcastReceived);
			Client.NetworkManager.MessageManager.RegisterMessageHandler<CharacterSelectResultBroadcast>(OnClientCharacterSelectResultBroadcastReceived);

			Client.LoginAuthenticator.OnClientAuthenticationResult += Authenticator_OnClientAuthenticationResult;
		}

		/// <summary>
		/// Unsubscribes from connection, authentication, and character broadcast events when the client is cleared.
		/// </summary>
		public override void OnClientUnset()
		{
			Client.NetworkManager.TransportManager.ConnectionLocalStateChanged -= ClientManager_OnClientConnectionState;
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<CharacterListBroadcast>(OnClientCharacterListBroadcastReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<CharacterListResultBroadcast>(OnClientCharacterListResultBroadcastReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<CharacterCreateBroadcast>(OnClientCharacterCreateBroadcastReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<CharacterDeleteBroadcast>(OnClientCharacterDeleteBroadcastReceived);
			Client.NetworkManager.MessageManager.UnregisterMessageHandler<CharacterSelectResultBroadcast>(OnClientCharacterSelectResultBroadcastReceived);

			if (Client.LoginAuthenticator != null)
			{
				Client.LoginAuthenticator.OnClientAuthenticationResult -= Authenticator_OnClientAuthenticationResult;
			}
		}

		/// <summary>
		/// Cleans up the character list when the control is destroyed.
		/// </summary>
		public override void OnDestroying()
		{
			DestroyCharacterList();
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
				Hide();
			}
		}

		/// <summary>
		/// Handles authentication results and updates the UI accordingly.
		/// </summary>
		/// <param name="result">The result of client authentication.</param>
		private void Authenticator_OnClientAuthenticationResult(ClientAuthenticationResult result)
		{
			// Only react while this panel is shown. ClientLoginAuthenticator raises this
			// event to every subscriber, so without the guard a result meant for another
			// panel (e.g. a wrong password on the login screen) reaches the Client.QuitToLogin()
			// below, which force-disconnects and resets state before the owning panel's
			// handler runs — its error dialog never appears. Mirrors UICharacterSelect.
			if (!Visible) return;

			switch (result)
			{
				case ClientAuthenticationResult.InvalidUsernameOrPassword:
				case ClientAuthenticationResult.AlreadyOnline:
				case ClientAuthenticationResult.Banned:
				case ClientAuthenticationResult.ServerFull:
				case ClientAuthenticationResult.ServerBusy:
				case ClientAuthenticationResult.NoCharacterSelected:
				case ClientAuthenticationResult.TokenInvalid:
				case ClientAuthenticationResult.TokenExpired:
				case ClientAuthenticationResult.TokenRevoked:
				case ClientAuthenticationResult.TokenDecryptFailed:
					Client.QuitToLogin();
					break;
				case ClientAuthenticationResult.LoginSuccess:
					break;
				case ClientAuthenticationResult.WorldLoginSuccess:
					Hide();
					break;
				case ClientAuthenticationResult.SceneLoginSuccess:
					Hide();
					break;
				// Not applicable during character select flow.
				case ClientAuthenticationResult.AccountCreated:
				case ClientAuthenticationResult.SrpVerify:
				case ClientAuthenticationResult.SrpProof:
				case ClientAuthenticationResult.AccountUnverified:
				case ClientAuthenticationResult.AccountVerified:
				case ClientAuthenticationResult.TwoFactorRequired:
				case ClientAuthenticationResult.TwoFactorInvalid:
				case ClientAuthenticationResult.PhoneUnverified:
				case ClientAuthenticationResult.BetaAccessRequired:
				case ClientAuthenticationResult.TwoFactorLocked:
				case ClientAuthenticationResult.TwoFactorExpired:
				case ClientAuthenticationResult.BetaCodeInvalid:
				case ClientAuthenticationResult.AccountDetailsInvalid:
					break;
			}
			SetConnectButtonLocked(false);
		}

		/// <summary>
		/// Forgets the account's characters and removes every row.
		/// </summary>
		public void DestroyCharacterList()
		{
			ClearCharacterRows();
			characters.Clear();
			selectedCharacterName = null;
			OnCharactersChanged?.Invoke(characters);
			OnSelectedCharacterChanged?.Invoke(null);
		}

		/// <summary>
		/// Removes the row elements without forgetting the characters they describe.
		/// </summary>
		/// <remarks>
		/// Separate from <see cref="DestroyCharacterList"/> because a tree rebuild throws the rows
		/// away and must not throw the account's characters away with them.
		/// </remarks>
		private void ClearCharacterRows()
		{
			for (int i = 0; i < characterList.Count; ++i)
			{
				characterList[i].Root.RemoveFromHierarchy();
			}
			characterList.Clear();
			selectedCharacter = null;
			characterRects.Clear();
			hoveredRow = -1;
		}

		/// <summary>
		/// Renders <see cref="characters"/> into whatever visual tree is currently on screen.
		/// </summary>
		/// <remarks>
		/// Idempotent, and a no-op while there is no tree to build into — the panel is shown
		/// later and this runs again from <see cref="OnAfterStarting"/>.
		/// </remarks>
		private void RebuildCharacterRows()
		{
			if (characterListContainer == null)
			{
				return;
			}

			ClearCharacterRows();

			for (int i = 0; i < characters.Count; ++i)
			{
				CreateCharacterRow(characters[i]);
			}

			RestoreSelection();
			PlaceCharacterRows();
		}

		/// <summary>
		/// Re-highlights the row the player had chosen, if it is still in the list.
		/// </summary>
		private void RestoreSelection()
		{
			if (!string.IsNullOrEmpty(selectedCharacterName))
			{
				for (int i = 0; i < characterList.Count; ++i)
				{
					if (characterList[i].Details != null &&
						characterList[i].Details.CharacterName == selectedCharacterName)
					{
						OnCharacterSelected(characterList[i]);
						return;
					}
				}
			}

			/* Nothing chosen yet, or the character it named is gone (deleted, or absent from a fresher list): the first
			 * character, so someone is always outlined and Enter goes straight in, as on most character screens. */
			OnCharacterSelected(characterList.Count > 0 ? characterList[0] : null);
		}

		/// <summary>
		/// Handles an incoming character list broadcast and populates the character rows.
		/// </summary>
		/// <param name="msg">The broadcast message containing character details.</param>
		/// <param name="context">Where the message came from and which channel carried it.</param>
		private void OnClientCharacterListBroadcastReceived(in MessageContext context, CharacterListBroadcast msg)
		{
			// The wait is over; see RequestCharacterList.
			characterListGuard.Clear();
			SetRefreshLocked(false);

			/* State first, rows second, and no Hide() in between. This handler used to hide the
			 * panel, build the rows, and let the post-processing coroutine show it again — which
			 * built every row into a visual tree that Hide() had already discarded, so the player
			 * was shown a freshly cloned, empty list. See the remarks on `characters`. */
			ClearCharacterRows();
			characters.Clear();

			if (msg.Characters != null)
			{
				for (int i = 0; i < msg.Characters.Count; ++i)
				{
					characters.Add(msg.Characters[i]);
				}
			}

			SetEmptyStatus();
			OnCharactersChanged?.Invoke(characters);
			RebuildCharacterRows();

			OnCharacterListReady();
		}

		/// <summary>
		/// Invokes the start event and begins the post-processing coroutine when the list is ready.
		/// </summary>
		private void OnCharacterListReady()
		{
			OnCharacterListStart?.Invoke();

			StopProcessCharacterList();

			// A refresh: the camera is already here, and there is nothing to fly over again.
			if (arrived && Visible)
			{
				OnCharacterListEnd?.Invoke();
				return;
			}
			processCharacterListRoutine = Client.StartCoroutine(OnProcessCharacterList());
		}

		/// <summary>
		/// Handle for the in-flight <see cref="OnProcessCharacterList"/> coroutine.
		/// </summary>
		/// <remarks>
		/// <c>StopCoroutine(OnProcessCharacterList())</c> builds a brand new enumerator and asks
		/// Unity to stop that one, which never matches the running instance — so the coroutine
		/// carried on and called <see cref="UITKControl.Show"/> on this panel after the player
		/// had already quit to login, putting it back on top of the login screen. Keeping the
		/// handle is what makes stopping it actually work.
		/// </remarks>
		private Coroutine processCharacterListRoutine;

		/// <summary>Stops the character-list post-processing coroutine if one is running.</summary>
		private void StopProcessCharacterList()
		{
			if (processCharacterListRoutine == null)
			{
				return;
			}
			if (Client != null)
			{
				Client.StopCoroutine(processCharacterListRoutine);
			}
			processCharacterListRoutine = null;
		}

		/// <summary>
		/// Coroutine for post-character-list processing, resets the camera and shows the panel.
		/// </summary>
		/// <returns>IEnumerator for coroutine.</returns>
		private IEnumerator OnProcessCharacterList()
		{
			// The backdrop's own fly-in when this screen's slot is empty: the camera path belongs to the world it flies over.
			CinematicCamera cinematic = CinematicCamera != null ? CinematicCamera : LoginBackdrop.Current?.Cinematic;
			if (cinematic != null)
			{
				yield return cinematic.MoveToNextWaypoint(() =>
				{
				}, true);
			}

			processCharacterListRoutine = null;
			arrived = true;

			OnCharacterListEnd?.Invoke();

			/* Only if this screen is still the one the player is on. A list can arrive at any
			 * time — the refresh button, a second push from the server, a reply that overtook a
			 * quit — and showing unconditionally put the character list on top of the character
			 * the player was in the middle of creating. The rows are already built, so the list
			 * is correct whenever this panel does come back. */
			if (!AnotherPanelOwnsTheScreen())
			{
				Show();
			}
		}

		/// <summary>
		/// Whether a panel downstream of this one currently owns the screen.
		/// </summary>
		/// <remarks>
		/// Both of these are reached <i>from</i> this screen and replace it: character creation is
		/// a form the player is filling in, and the world list is the next step after a selection
		/// that has already succeeded. Neither should be covered by a list arriving behind it.
		/// </remarks>
		private bool AnotherPanelOwnsTheScreen()
		{
			return (UIManager.TryGetTK("UICharacterCreate", out UITKControl characterCreate) && characterCreate.Visible) ||
				(UIManager.TryGetTK("UIServerSelect", out UITKControl serverSelect) && serverSelect.Visible);
		}

		/// <summary>
		/// The list's entry for a character just made, the same as the server lists it from then on: with the looks its player
		/// chose, wearing what its race starts in.
		/// </summary>
		internal static CharacterDetails Created(in CharacterCreateBroadcast msg) => new CharacterDetails
		{
			CharacterName = msg.CharacterName,
			SceneName = msg.SceneName,
			RaceTemplateID = msg.RaceTemplateID,
			Gender = msg.Gender,
			ModelIndex = msg.ModelIndex,
			Features = msg.Features,
			EquippedItems = RaceTemplate.Get<RaceTemplate>(msg.RaceTemplateID)?.StartingOutfit(),
		};

		/// <summary>
		/// Handles a character creation broadcast and adds a new character row.
		/// </summary>
		/// <param name="msg">The broadcast message for character creation.</param>
		/// <param name="context">Where the message came from and which channel carried it.</param>
		private void OnClientCharacterCreateBroadcastReceived(in MessageContext context, CharacterCreateBroadcast msg)
		{
			CharacterDetails details = Created(msg);

			/* Into the model, not straight into the tree. This broadcast arrives while the
			 * character-create panel is the one on screen, so the row would be built into a tree
			 * this panel discards on its way back — and then rebuilt from a model that had never
			 * heard of the new character. */
			characters.Add(details);
			// The one just made is the one the player came back for.
			selectedCharacterName = details.CharacterName;
			SetEmptyStatus();
			OnCharactersChanged?.Invoke(characters);
			RebuildCharacterRows();
		}

		/// <summary>
		/// Handles a refused character selection so the player is told why rather than being
		/// left on a screen that appears to have ignored the click.
		/// </summary>
		/// <param name="msg">The refusal message.</param>
		/// <param name="context">Where the message came from and which channel carried it.</param>
		private void OnClientCharacterSelectResultBroadcastReceived(in MessageContext context, CharacterSelectResultBroadcast msg)
		{
			if (msg.Result == CharacterSelectResult.Success)
			{
				// The selection stands and the server list takes over from here, so the wait
				// this panel was holding is finished. Leaving it armed would fire the reply
				// timeout later and put this panel back on top of the server-select screen.
				replyGuard.Clear();
				return;
			}

			// The connect button was locked when the request went out; a refusal never reaches
			// the world-server-list path that would normally unlock it.
			SetConnectButtonLocked(false);

			/* Put the panel back. OnClick_SelectCharacter hides it optimistically, and only the
			 * success path (ServerListBroadcast -> UITKServerSelect.Show) puts anything else on
			 * screen. A refusal therefore left the player looking at an empty scene with no way
			 * back once the dialog below was dismissed. */
			Show();

			string message;
			switch (msg.Result)
			{
				case CharacterSelectResult.OtherCharacterInWorld:
					message = $"'{msg.CharacterName}' is still in the world. Select that character to rejoin it, or wait for it to leave combat.";
					break;
				case CharacterSelectResult.CharacterLocked:
					// Local time: the player reads this against their own clock.
					string until = msg.LockedUntilUtcTicks > 0
						? new DateTime(msg.LockedUntilUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("g")
						: "further notice";
					message = $"'{msg.CharacterName}' has been locked by staff until {until}. Your other characters are unaffected. Use /tickets or the Control Panel if you need help.";
					break;
				default:
					message = "Character selection failed. Please try again.";
					break;
			}

			if (UIManager.TryGetTK("UIDialogBox", out UITKDialogBox dialogBox))
			{
				dialogBox.Open(message);
			}
			else
			{
				FishMMO.Logging.Log.Warning("UITKCharacterSelect", message);
			}
		}

		/// <summary>
		/// Handles a character deletion broadcast and removes the matching character row.
		/// </summary>
		/// <param name="msg">The broadcast message for character deletion.</param>
		/// <param name="context">Where the message came from and which channel carried it.</param>
		private void OnClientCharacterDeleteBroadcastReceived(in MessageContext context, CharacterDeleteBroadcast msg)
		{
			SetDeleteButtonLocked(false);

			/* An empty name is how the server reports a delete that failed — see
			 * CharacterSelectSystem.SendDeleteFailure. It matches no row, so the loop below simply
			 * found nothing and the panel said nothing at all: the character stayed in the list,
			 * the button came back, and the player was left to guess whether the click had
			 * registered. */
			if (string.IsNullOrEmpty(msg.CharacterName))
			{
				LoginNotice.Show("The character could not be deleted. Please try again.");
				return;
			}

			// Remove the character from our characters list.
			for (int i = characters.Count - 1; i >= 0; --i)
			{
				if (characters[i] != null &&
					characters[i].CharacterName == msg.CharacterName)
				{
					characters.RemoveAt(i);
				}
			}

			if (selectedCharacterName == msg.CharacterName)
			{
				selectedCharacterName = null;
			}

			SetEmptyStatus();
			OnCharactersChanged?.Invoke(characters);
			RebuildCharacterRows();
		}

		/// <summary>
		/// Builds a character row element for the supplied character details.
		/// </summary>
		/// <param name="details">The character details.</param>
		private void CreateCharacterRow(CharacterDetails details)
		{
			if (characterListContainer == null)
			{
				return;
			}

			CharacterRow row = new CharacterRow()
			{
				Details = details,
			};

			VisualElement rowRoot = new VisualElement();
			rowRoot.AddToClassList(CHARACTER_ROW_CLASS);

			Label name = new Label(details.CharacterName);
			name.AddToClassList(CHARACTER_ROW_NAME_CLASS);

			// A character whose body is still in the world reads as an ordinary row otherwise,
			// so the player would select it with no idea they are resuming a session that kept
			// running — and possibly ended — without them.
			Label scene = new Label(details.IsCombatLogged
				? $"{details.SceneName} - still in world (combat logout), select to rejoin"
				: details.SceneName);
			scene.AddToClassList(CHARACTER_ROW_SCENE_CLASS);

			rowRoot.Add(name);
			rowRoot.Add(scene);
			rowRoot.RegisterCallback<PointerDownEvent>((evt) =>
			{
				OnCharacterSelected(row);
				// Its own click: the stage behind it would pick whoever stands there instead.
				evt.StopPropagation();
			});

			row.Root = rowRoot;
			row.Name = name;
			row.Scene = scene;

			characterListContainer.Add(rowRoot);
			characterList.Add(row);
		}

		/// <summary>
		/// Handles character selection and updates the highlighted row.
		/// </summary>
		/// <param name="row">The selected character row.</param>
		private void OnCharacterSelected(CharacterRow row)
		{
			if (selectedCharacter != null)
			{
				selectedCharacter.Root.RemoveFromClassList(CHARACTER_ROW_SELECTED_CLASS);
			}

			selectedCharacter = row;
			if (selectedCharacter != null)
			{
				selectedCharacter.Root.AddToClassList(CHARACTER_ROW_SELECTED_CLASS);
			}

			// By name, because the row object does not survive a tree rebuild. See RestoreSelection.
			selectedCharacterName = selectedCharacter?.Details?.CharacterName;
			OnSelectedCharacterChanged?.Invoke(selectedCharacter?.Details);
		}

		/// <summary>
		/// Puts each character's name over its head and notes which part of the screen it fills, from where the camera
		/// sees it now. With no stand to put them over, the names are a plain list.
		/// </summary>
		private void PlaceCharacterRows()
		{
			if (characterListContainer == null || characterListContainer.panel == null)
			{
				return;
			}

			CharacterSelectPreview stand = CharacterSelectPreview.Current;
			Camera camera = Camera.main;
			bool standing = stand != null && camera != null;
			characterListContainer.EnableInClassList(CHARACTER_LIST_COLUMN_CLASS, !standing);
			characterRects.Clear();
			Vector2 panelSize = characterListContainer.panel.visualTree.layout.size;

			for (int i = 0; i < characterList.Count; ++i)
			{
				CharacterRow row = characterList[i];
				Rect rect = Rect.zero;
				if (!standing)
				{
					row.Root.style.left = StyleKeyword.Null;
					row.Root.style.top = StyleKeyword.Null;
					row.Root.style.visibility = StyleKeyword.Null;
				}
				else if (stand.TryGetFigure(row.Details, out Vector3 feet, out Vector3 head) &&
					camera.WorldToViewportPoint(feet).z > camera.nearClipPlane)
				{
					rect = CharacterSelectLayout.ScreenRect(
						CharacterSelectLayout.PanelPoint(camera.WorldToViewportPoint(feet), panelSize),
						CharacterSelectLayout.PanelPoint(camera.WorldToViewportPoint(head), panelSize));
					Vector2 name = characterListContainer.WorldToLocal(
						CharacterSelectLayout.PanelPoint(camera.WorldToViewportPoint(head + Vector3.up * NAME_HEIGHT), panelSize));
					row.Root.style.left = name.x;
					row.Root.style.top = name.y;
					// The screen's own: a tag that says it is visible stays on screen when this one is hidden.
					row.Root.style.visibility = StyleKeyword.Null;
				}
				else
				{
					row.Root.style.visibility = Visibility.Hidden;
				}
				characterRects.Add(rect);
			}
		}

		/// <summary>A click in the open area: whoever stands under it is selected.</summary>
		private void OnStagePointerDown(PointerDownEvent evt)
		{
			if (evt.button != 0)
			{
				return;
			}
			int index = CharacterSelectLayout.Pick(characterRects, evt.position);
			if (index >= 0 && index < characterList.Count)
			{
				OnCharacterSelected(characterList[index]);
			}
		}

		/// <summary>Lights the name of whoever is under the pointer.</summary>
		private void OnStagePointerMove(PointerMoveEvent evt)
		{
			SetHoveredRow(CharacterSelectLayout.Pick(characterRects, evt.position));
		}

		/// <summary>The pointer has left the open area.</summary>
		private void OnStagePointerLeave(PointerLeaveEvent evt)
		{
			SetHoveredRow(-1);
		}

		private void SetHoveredRow(int index)
		{
			if (index == hoveredRow)
			{
				return;
			}
			if (hoveredRow >= 0 && hoveredRow < characterList.Count)
			{
				characterList[hoveredRow].Root.RemoveFromClassList(CHARACTER_ROW_HOVER_CLASS);
			}
			hoveredRow = index;
			if (hoveredRow >= 0 && hoveredRow < characterList.Count)
			{
				characterList[hoveredRow].Root.AddToClassList(CHARACTER_ROW_HOVER_CLASS);
			}
		}

		/// <summary>The left and right arrows step the selection along the row.</summary>
		private void OnArrowKey(KeyDownEvent evt)
		{
			int step = evt.keyCode == KeyCode.LeftArrow ? -1 : evt.keyCode == KeyCode.RightArrow ? 1 : 0;
			if (step == 0)
			{
				return;
			}
			evt.StopPropagation();
			SelectNeighbour(step);
		}

		/// <summary>The same key press, told again as a move of the focus: left and right belong to the characters here.</summary>
		private void OnNavigationMove(NavigationMoveEvent evt)
		{
			if (evt.direction == NavigationMoveEvent.Direction.Left || evt.direction == NavigationMoveEvent.Direction.Right)
			{
				evt.StopPropagation();
				Root?.focusController?.IgnoreEvent(evt);
			}
		}

		/// <summary>Selects the character <paramref name="step"/> along the row from the selected one, round the ends.</summary>
		private void SelectNeighbour(int step)
		{
			if (characterList.Count == 0)
			{
				return;
			}
			int at = selectedCharacter != null ? characterList.IndexOf(selectedCharacter) : -1;
			int next = at < 0 ? 0 : (at + step + characterList.Count) % characterList.Count;
			OnCharacterSelected(characterList[next]);
		}

		/// <summary>
		/// Initiates character selection and connection.
		/// </summary>
		public void OnClick_SelectCharacter()
		{
			if (Client.IsConnectionReady() &&
				selectedCharacter != null &&
				selectedCharacter.Details != null)
			{
				Hide();

				// Tell the login server about our character selection.
				Client.Broadcast(new CharacterSelectBroadcast()
				{
					CharacterName = selectedCharacter.Details.CharacterName,
				}, Channel.Reliable);
				SetConnectButtonLocked(true);
			}
		}

		/// <summary>
		/// Prompts for confirmation and deletes the selected character if confirmed.
		/// </summary>
		public void OnClick_DeleteCharacter()
		{
			if (Client.IsConnectionReady() &&
				selectedCharacter != null &&
				selectedCharacter.Details != null)
			{
				/* Captured now, read later. The confirmation callback used to reach back into
				 * `selectedCharacter`, which is a live reference to a row — and rows are rebuilt
				 * whenever a list arrives or the visual tree is replaced. A refresh, a fresh push
				 * from the server or a hide/show between opening the dialog and pressing Confirm
				 * therefore either nulled it (a NullReferenceException inside the callback, with
				 * the delete button left locked) or pointed it at whichever character now occupies
				 * that slot — deleting the wrong one, irrecoverably, on a Yes the player gave for
				 * a different question. */
				string characterName = selectedCharacter.Details.CharacterName;

				if (UIManager.TryGetTK("UIDialogBox", out UITKDialogBox tooltip))
				{
					SetDeleteButtonLocked(true);

					// Naming the character is also what makes the confirmation answerable.
					tooltip.Open($"Are you sure you would like to delete '{characterName}'?", () =>
					{
						// Delete character.
						Client.Broadcast(new CharacterDeleteBroadcast()
						{
							CharacterName = characterName,
						}, Channel.Reliable);
						SetDeleteButtonLocked(false);
					}, () =>
					{
						SetDeleteButtonLocked(false);
					});
				}
			}
		}

		/// <summary>
		/// Shows the character creation panel.
		/// </summary>
		public void OnClick_CreateCharacter()
		{
			if (UIManager.TryGetTK("UICharacterCreate", out UITKCharacterCreate createCharacter))
			{
				Hide();
				createCharacter.Show();
			}
		}

		/// <summary>
		/// Stops the character list coroutine and unlocks buttons when quitting to login.
		/// </summary>
		public override void OnQuitToLogin()
		{
			base.OnQuitToLogin();

			StopProcessCharacterList();
			arrived = false;
			// Back up into the sky, in case the backdrop stays loaded.
			LoginBackdrop.Current?.ApplyView();

			SetDeleteButtonLocked(false);
			SetConnectButtonLocked(false);

			/* The list belongs to the account that just logged out. Leaving the rows behind meant
			 * the next account to sign in saw the previous one's characters until its own list
			 * arrived — and saw them again, indefinitely, if it never did. */
			DestroyCharacterList();
			characterListGuard.Clear();
			SetRefreshLocked(false);
			SetStatus(null);
		}

		/// <summary>
		/// Puts this panel back on screen for a player backing out of a screen downstream of it.
		/// </summary>
		/// <remarks>
		/// The selection that took the player away from here is over the moment they come back,
		/// so the wait it armed has to be cleared with them. <see cref="OnClick_SelectCharacter"/>
		/// locks Connect and arms <see cref="replyGuard"/>, and the reply that normally clears it
		/// is a broadcast like any other: if it is lost, the panel the player has just returned to
		/// comes back with a dead Connect button and then announces, half a minute later, that the
		/// server did not respond to a request the player has already abandoned.
		/// <para>
		/// Only the panel state is reset. The character list itself is kept — it still describes
		/// the same account — so the rows are on screen the moment this returns rather than after
		/// another round trip. See <see cref="OnQuitToLogin"/> for the case where the list must go.
		/// </para>
		/// </remarks>
		public void ReturnFromDownstreamPanel()
		{
			SetConnectButtonLocked(false);
			SetDeleteButtonLocked(false);

			Show();
		}

		/// <summary>
		/// Stops the character list coroutine and returns to the login screen.
		/// </summary>
		public void OnClick_QuitToLogin()
		{
			StopProcessCharacterList();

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

		/// <summary>
		/// Guards the character-list request, which is the one request in this flow that nothing
		/// was watching.
		/// </summary>
		/// <remarks>
		/// Kept separate from <see cref="replyGuard"/> because the two waits overlap in neither
		/// direction and have different exits: the connect guard puts this panel back, and this
		/// one has to be able to ask again. The request itself is sent a second after login
		/// success from <see cref="UITKLogin"/>, at the exact moment that panel hides itself, so
		/// there is no screen at all behind an unanswered one.
		/// </remarks>
		private readonly PendingReplyGuard characterListGuard = new PendingReplyGuard();

		/// <summary>
		/// Asks the server for this account's character list, arming a deadline for the reply.
		/// </summary>
		/// <remarks>
		/// The request used to be broadcast bare from <c>UITKLogin.OnProcessLoginSuccess</c> with
		/// nothing armed on either side. The server has three refusal paths that answer nothing at
		/// all — a 2000ms per-connection cooldown, another request in flight, and the async
		/// handler's catch-all — and the client is at its most exposed at that moment: the login
		/// panel has just hidden itself and this panel only shows when a list arrives. That is the
		/// screen with no panel on it and no way out but Alt+F4.
		/// <para>
		/// The server now answers every request (see <c>CharacterListResultBroadcast</c>). This
		/// deadline covers what a reply cannot: a request that never reached the server, and a
		/// server that stops existing between receiving it and answering it.
		/// </para>
		/// </remarks>
		public void RequestCharacterList()
		{
			if (Client == null)
			{
				return;
			}

			characterListGuard.Begin();
			SetRefreshLocked(true);
			SetStatus("Loading characters...");

			Client.Broadcast(new CharacterRequestListBroadcast(), Channel.Reliable);
		}

		/// <summary>
		/// Handles a character-list request the server declined to answer with a list.
		/// </summary>
		/// <param name="msg">The refusal.</param>
		/// <param name="context">Where the message came from and which channel carried it.</param>
		private void OnClientCharacterListResultBroadcastReceived(in MessageContext context, CharacterListResultBroadcast msg)
		{
			characterListGuard.Clear();
			SetRefreshLocked(false);

			/* Show, unless something downstream of this screen is already up. This message is
			 * otherwise the only thing standing between the player and an empty screen: whatever
			 * hid the panel — login success, or this panel's own handler for a previous list —
			 * has already run. The status line below is held as state, so it is still there when
			 * the player comes back. */
			if (!AnotherPanelOwnsTheScreen())
			{
				Show();
			}

			SetStatus(msg.Result == CharacterListResult.Busy
				? "The server is busy. Press Refresh to try again."
				: "Your characters could not be loaded. This is a server-side problem, not a problem with your account. Press Refresh to try again.");
		}

		/// <inheritdoc/>
		protected override void OnTick()
		{
			base.OnTick();

			// Login-flow notices are refused while another dialog is up; see LoginNotice.
			LoginNotice.Pump();

			if (Visible)
			{
				Camera camera = Camera.main;
				if (arrived && camera != null && CharacterSelectPreview.Current != null)
				{
					CharacterSelectPreview.Current.Frame(camera, Time.deltaTime);
				}
				PlaceCharacterRows();
			}

			if (replyGuard.HasExpired())
			{
				SetConnectButtonLocked(false);
				SetDeleteButtonLocked(false);
				Show();
				LoginNotice.Show("The server did not respond. Please try again.");
			}

			if (characterListGuard.HasExpired())
			{
				SetRefreshLocked(false);
				Show();
				SetStatus("The server did not answer the character list request. Press Refresh to try again.");
			}
		}

		/// <summary>
		/// Re-requests the character list.
		/// </summary>
		/// <remarks>
		/// There was no way to ask twice. The request was sent exactly once per session, from the
		/// login panel, and any refusal or loss of it was final for that session.
		/// <para>
		/// The characters stand until the new list arrives, which leaves whoever has not changed standing: emptying the
		/// screen first took them away and brought the same ones back.
		/// </para>
		/// </remarks>
		public void OnClick_Refresh()
		{
			RequestCharacterList();
		}

		/// <summary>
		/// Writes the status line, collapsing it when there is nothing to say.
		/// </summary>
		/// <param name="text">Message to display, or null/empty to hide the line.</param>
		private void SetStatus(string text)
		{
			/* Held as state as well as written to the tree. When hiding disabled the UIDocument, a
			 * message written before a Show() was discarded with the re-cloned UXML — and every
			 * caller here is "explain why, then show the panel". See UITKControl.OnAfterShow. */
			this.pendingStatus = text;

			if (statusLabel == null)
			{
				return;
			}

			bool hasText = !string.IsNullOrEmpty(text);
			statusLabel.text = hasText ? text : string.Empty;
			statusLabel.style.display = hasText ? DisplayStyle.Flex : DisplayStyle.None;
		}

		/// <summary>
		/// The status line for a list that did arrive: clear, or what to do on an account with no characters, whose screen
		/// would otherwise be a view of an empty field.
		/// </summary>
		private void SetEmptyStatus()
		{
			SetStatus(characters.Count == 0 ? "This account has no characters yet. Press Create to make one." : null);
		}

		/// <summary>
		/// Sets the locked state of the refresh button.
		/// </summary>
		/// <param name="locked">True to lock (disable) the button, false to unlock.</param>
		private void SetRefreshLocked(bool locked)
		{
			if (refreshButton != null)
			{
				refreshButton.SetEnabled(!locked);
			}
		}

		/// <summary>
		/// Re-applies the status line and the refresh lock after the visual tree was rebuilt.
		/// </summary>
		/// <remarks>
		/// The elements are new after a tree rebuild (after every hide/show, when hiding disabled the
		/// document), so a message written before the rebuild is
		/// gone. This panel is shown precisely <i>because</i> something went wrong, so losing the
		/// sentence explaining it would leave an empty list with no explanation.
		/// </remarks>
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();

			ReapplyPanelState();
		}

		/// <inheritdoc/>
		protected override void OnAfterShow()
		{
			base.OnAfterShow();

			// Back from character creation, whose own figure stands where the account's characters do.
			if (CharacterSelectPreview.Current != null && CharacterSelectPreview.Current.HasStandIn)
			{
				OnCharactersChanged?.Invoke(characters);
			}

			ReapplyPanelState();
		}

		/// <summary>
		/// Writes everything this panel holds as state into the tree that is on screen now.
		/// </summary>
		/// <remarks>
		/// The rows, the status line and the two button locks are all written into elements that
		/// a tree replacement discards. The locks matter as much as the rows: Connect came back
		/// enabled after a rebuild while the reply guard was still pending, so a second click sent
		/// a second selection for a request that was already in flight.
		/// </remarks>
		private void ReapplyPanelState()
		{
			RebuildCharacterRows();

			SetStatus(this.pendingStatus);
			SetRefreshLocked(characterListGuard.IsPending);

			if (connectButton != null)
			{
				connectButton.SetEnabled(!replyGuard.IsPending);
			}
		}

		/// <summary>The status message this panel wants displayed, held across tree rebuilds.</summary>
		private string pendingStatus;

		/// <summary>
		/// Sets the locked state of the connect button.
		/// </summary>
		/// <param name="locked">True to lock (disable) the button, false to unlock.</param>
		private void SetConnectButtonLocked(bool locked)
		{
			// Locking means a request is outstanding; unlocking means it is not.
			// See PendingReplyGuard for why the wait needs a deadline.
			if (locked) { replyGuard.Begin(); } else { replyGuard.Clear(); }

			if (connectButton != null)
			{
				connectButton.SetEnabled(!locked);
			}
		}

		/// <summary>
		/// Sets the locked state of the delete button.
		/// </summary>
		/// <param name="locked">True to lock (disable) the button, false to unlock.</param>
		private void SetDeleteButtonLocked(bool locked)
		{
			if (deleteButton != null)
			{
				deleteButton.SetEnabled(!locked);
			}
		}
	}
}
