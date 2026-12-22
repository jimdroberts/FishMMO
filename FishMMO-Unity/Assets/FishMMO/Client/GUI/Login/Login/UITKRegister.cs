using Nucleus.Connections;
using Nucleus.Transports;
using UnityEngine;
using UnityEngine.UIElements;
using FishMMO.Shared;
using FishMMO.Auth.Core;
using FishMMO.Logging;
using FishMMO.Client.Security;
using System.Collections.Generic;
using System.IO;

namespace FishMMO.Client
{
	/// <summary>
	/// UI Toolkit implementation of the registration control providing username, email, password,
	/// age confirmation and an optional key field for account creation.
	/// </summary>
	/// <remarks>
	/// <para><b>Field clearing:</b> All input fields are cleared immediately after the register
	/// button is pressed, before the network round-trip begins, to minimise the window during
	/// which sensitive text resides in the managed heap.</para>
	/// </remarks>
	public class UITKRegister : UITKControl
	{
		/// <summary>
		/// Full-screen forms are not windows: there is nowhere to drag them to.
		/// </summary>
		/// <remarks>See <see cref="UITKControl.CanDrag"/>, which defaults every
		/// <see cref="UITKPanelLayer.Window"/> panel to draggable.</remarks>
		protected override bool CanDrag => false;

		/// <summary>
		/// The name of the username TextField in the UI.
		/// </summary>
		private const string USERNAME_NAME = "register-username";
		/// <summary>
		/// The name of the email TextField in the UI.
		/// </summary>
		private const string EMAIL_NAME = "register-email";
		/// <summary>
		/// The name of the password TextField in the UI.
		/// </summary>
		private const string PASSWORD_NAME = "register-password";
		/// <summary>
		/// The name of the age DropdownField in the UI.
		/// </summary>
		private const string AGE_SELECT_NAME = "register-age";
		/// <summary>
		/// The name of the register submit button in the UI.
		/// </summary>
		private const string REGISTER_BUTTON_NAME = "register-submit-btn";
		/// <summary>
		/// The name of the quit button in the UI.
		/// </summary>
		private const string QUIT_BUTTON_NAME = "register-quit-btn";
		/// <summary>
		/// The name of the status Label in the UI.
		/// </summary>
		private const string STATUS_NAME = "register-status";
		/// <summary>Optional phone number field.</summary>
		private const string PHONE_NAME = "register-phone";
		/// <summary>Optional country or region field.</summary>
		private const string COUNTRY_NAME = "register-country";
		/// <summary>Optional real name field.</summary>
		private const string REAL_NAME_NAME = "register-realname";
		/// <summary>Optional postal address field.</summary>
		private const string ADDRESS_NAME = "register-address";
		/// <summary>Optional referring account field.</summary>
		private const string REFERRAL_NAME = "register-referral";
		/// <summary>Beta code field; required only while the server runs a closed test.</summary>
		private const string BETA_CODE_NAME = "register-betacode";
		/// <summary>Verify-by-email toggle.</summary>
		private const string VERIFY_EMAIL_NAME = "register-verify-email";
		/// <summary>Verify-by-SMS toggle.</summary>
		private const string VERIFY_SMS_NAME = "register-verify-sms";
		/// <summary>Verify-by-Discord toggle.</summary>
		private const string VERIFY_DISCORD_NAME = "register-verify-discord";
		/// <summary>Discord username field; needed only to verify by Discord.</summary>
		private const string DISCORD_NAME = "register-discord";
		/// <summary>Where to join the game's Discord server; hidden unless an invite link is set.</summary>
		private const string DISCORD_HINT_NAME = "register-discord-hint";
		/// <summary>Opt-in for an authenticator (two-factor) on the new account; starts off.</summary>
		private const string TWO_FACTOR_NAME = "register-two-factor";
		/// <summary>Digits in a verification code; a complete one submits itself.</summary>
		private const int VerificationCodeLength = 6;

		/// <summary>
		/// Minimum age index required to register (index into the age dropdown options).
		/// Index 0 is treated as "not selected" / under-age.
		/// </summary>
		private const int MinAgeSelectIndex = 1;

		/// <summary>
		/// True when this panel has an active registration/verification flow.
		/// Used to gate auth-result handling and prevent cross-talk with UITKLogin,
		/// which shares the same <see cref="ClientLoginAuthenticator.OnClientAuthenticationResult"/> event.
		/// </summary>
		private bool isAuthFlowActive;

		/// <summary>
		/// True once this attempt's failed connection has been explained with a help link
		/// (<see cref="ConnectionTrouble"/>). Reset when the form locks for a new attempt.
		/// </summary>
		private bool connectionTroubleShown;

		private TextField username;
		private TextField email;
		private TextField password;
		private DropdownField ageSelect;
		private Button registerButton;
		private Button quitToLoginButton;
		private Label statusMessage;
		private TextField phone;
		private TextField country;
		private TextField realName;
		private TextField address;
		private TextField referral;
		private TextField betaCode;
		private Toggle verifyByEmail;
		private Toggle verifyBySms;
		private Toggle verifyByDiscord;
		private TextField discordUsername;
		private Label discordHint;
		private Toggle enableTwoFactor;

		/// <summary>
		/// The invite link to the game's Discord server, shown beside the Discord username field.
		/// </summary>
		/// <remarks>
		/// A player who verifies by Discord must be in that server: the bot can only message members of a
		/// server it shares with them, and only finds a username among its own server's members. Empty hides
		/// the hint. Only an https link is shown or opened.
		/// </remarks>
		[SerializeField]
		[Tooltip("https invite link to the Discord server the FishMMO Discord bot runs in. Empty hides the hint.")]
		private string discordInviteUrl = "";

		/// <summary>
		/// True when the server answered account creation with AccountVerified (no code owed on any
		/// channel) while the two-factor setup was on screen: confirming it then finishes the flow.
		/// </summary>
		private bool verificationCompleteAtCreation;

		/// <summary>True once this attempt's two-factor setup has been received.</summary>
		private bool twoFactorSetupShown;

		/// <summary>True when the player opted in to two-factor on this attempt, so a setup is expected.</summary>
		private bool twoFactorRequested;

		/// <summary>
		/// Temporarily stores the username after account creation for verification code submission.
		/// </summary>
		private string pendingVerifyUsername;

		/// <summary>
		/// Absolute path of the on-disk copy of the 2FA setup payload written during registration.
		/// Tracked so every terminal exit from the flow can scrub the file.
		/// </summary>
		private string savedTwoFactorSetupPath;

		/// <summary>
		/// The password the in-flight registration was submitted with, held only until the 2FA
		/// payload has been encrypted with it.
		/// </summary>
		/// <remarks>
		/// <para>This is a deliberate, bounded extension of the password's lifetime, and it is the
		/// price of encrypting the recovery codes at rest. The alternative — a key bound to this
		/// machine — is worse: it does not survive the reinstall that is the whole reason a player
		/// reaches for recovery codes. See <see cref="TwoFactorRecoveryCrypto"/>.</para>
		/// <para>The window is from the Register click to the arrival of
		/// <c>TwoFactorSetupBroadcast</c>, which is the same window the SRP handshake already holds
		/// the password open for; it is dropped the instant the envelope is written, and again on
		/// every terminal exit from the flow. It is never written to disk and never logged. .NET
		/// strings cannot be zeroed, so releasing the reference early is the whole of the available
		/// mitigation — the same reasoning as <c>UITKLogin.PendingCredentials</c>.</para>
		/// </remarks>
		private string pendingAccountPassword;

		/// <summary>
		/// True once this panel has looked for recovery payloads left behind by an earlier,
		/// interrupted registration. Once per panel lifetime — the offer is a recovery aid, not a
		/// thing to re-ask on every hide/show.
		/// </summary>
		private bool leftoverRecoveryChecked;

		/// <summary>
		/// Resolves and caches visual elements, populates age dropdown, and wires up button callbacks.
		/// </summary>
		public override void OnStarting()
		{
			if (Root == null)
			{
				return;
			}

			username = Root.Q<TextField>(USERNAME_NAME);
			email = Root.Q<TextField>(EMAIL_NAME);
			password = Root.Q<TextField>(PASSWORD_NAME);
			ageSelect = Root.Q<DropdownField>(AGE_SELECT_NAME);
			registerButton = Root.Q<Button>(REGISTER_BUTTON_NAME);
			quitToLoginButton = Root.Q<Button>(QUIT_BUTTON_NAME);
			statusMessage = Root.Q<Label>(STATUS_NAME);
			phone = Root.Q<TextField>(PHONE_NAME);
			country = Root.Q<TextField>(COUNTRY_NAME);
			realName = Root.Q<TextField>(REAL_NAME_NAME);
			address = Root.Q<TextField>(ADDRESS_NAME);
			referral = Root.Q<TextField>(REFERRAL_NAME);
			betaCode = Root.Q<TextField>(BETA_CODE_NAME);
			verifyByEmail = Root.Q<Toggle>(VERIFY_EMAIL_NAME);
			verifyBySms = Root.Q<Toggle>(VERIFY_SMS_NAME);
			verifyByDiscord = Root.Q<Toggle>(VERIFY_DISCORD_NAME);
			discordUsername = Root.Q<TextField>(DISCORD_NAME);
			discordHint = Root.Q<Label>(DISCORD_HINT_NAME);
			enableTwoFactor = Root.Q<Toggle>(TWO_FACTOR_NAME);
			ApplyDiscordInvite();

			if (password != null)
			{
				password.isPasswordField = true;
			}

			ResetVerificationChoice();

			// Populate age dropdown: index 0 = "Select your age", index 1 = "13", ..., index 108 = "120".
			if (ageSelect != null)
			{
				var choices = new System.Collections.Generic.List<string>(109);
				choices.Add("Select your age");
				for (int age = 13; age <= 120; age++)
					choices.Add(age.ToString());
				ageSelect.choices = choices;
				ageSelect.index = 0;
			}

			if (registerButton != null)
			{
				registerButton.clicked += OnClick_Register;
			}
			if (quitToLoginButton != null)
			{
				quitToLoginButton.clicked += OnClick_QuitToLogin;
			}

			// Enter registers, Escape goes back to the sign-in screen. Enter observes the same
			// lock as the Register button it mirrors; see LoginKeys.Attach.
			LoginKeys.Attach(this, Root, OnClick_Register, OnClick_QuitToLogin, () => !replyGuard.IsPending);
			LoginKeys.SetTabOrder(Root, username, email, password, ageSelect, verifyByEmail, verifyBySms, verifyByDiscord, discordUsername,
				phone, country, realName, address, referral, betaCode, enableTwoFactor, registerButton, quitToLoginButton);
		}

		/// <summary>
		/// Subscribes to connection and authentication events when the client is injected.
		/// </summary>
		public override void OnClientSet()
		{
			Client.NetworkManager.TransportManager.ConnectionLocalStateChanged += ClientManager_OnClientConnectionState;
			Client.LoginAuthenticator.OnClientAuthenticationResult += Authenticator_OnClientAuthenticationResult;
			Client.LoginAuthenticator.OnTwoFactorSetupReceived += OnTwoFactorSetupReceived;
		}

		/// <summary>
		/// Unsubscribes from connection and authentication events when the client is cleared.
		/// </summary>
		public override void OnClientUnset()
		{
			Client.NetworkManager.TransportManager.ConnectionLocalStateChanged -= ClientManager_OnClientConnectionState;
			Client.LoginAuthenticator.OnClientAuthenticationResult -= Authenticator_OnClientAuthenticationResult;
			Client.LoginAuthenticator.OnTwoFactorSetupReceived -= OnTwoFactorSetupReceived;
		}

		/// <summary>
		/// Shows and unlocks the registration panel when quitting to login.
		/// </summary>
		public override void OnQuitToLogin()
		{
			base.OnQuitToLogin();

			pendingVerifyUsername = null;
			this.accountCreated = false;
			DeleteSavedTwoFactorSetupFile();
			ClearAllFields();
			SetFormLocked(false);
		}

		/// <summary>
		/// Hides the registration panel and resets the status message.
		/// </summary>
		/// <remarks>
		/// Overrides <c>Hide(bool)</c>, not <c>Hide()</c>. <c>Hide()</c> is non-virtual and only
		/// forwards here, so this is the one place teardown can live where every caller reaches
		/// it — quit-to-login calls the bool form directly.
		/// </remarks>
		public override void Hide(bool overrideIsAlwaysOpen)
		{
			base.Hide(overrideIsAlwaysOpen);

			if (overrideIsAlwaysOpen || Document == null)
			{
				// The base refused the hide; the form is still up, so keep its status line.
				return;
			}

			if (statusMessage != null)
			{
				statusMessage.text = "";
			}

			// The tree persists while hidden; a password must never outlive the form it was typed into.
			password?.SetValueWithoutNotify(string.Empty);
		}

		/// <summary>
		/// Handles client connection state changes. Unlocks the form when disconnected.
		/// </summary>
		/// <param name="change">The connection state change.</param>
		private void ClientManager_OnClientConnectionState(ConnectionStateChange change)
		{
			if (change.NetworkRole != NetworkRole.Client) return;
			if (change.Connection.LocalState == LocalConnectionState.Disconnected)
			{
				/* Explain the drop before unlocking the form.
				 *
				 * Registration is refused before authentication for reasons the server
				 * deliberately keeps off the wire — an unverifiable connection token, an
				 * unsupported protocol version, a tripped handshake rate limit — and every one
				 * of those is a bare transport close. Clearing the status text and handing the
				 * form back is then indistinguishable from the button having done nothing.
				 *
				 * Read before SetFormLocked below, which clears isAuthFlowActive. */
				bool droppedWithoutExplanation = isAuthFlowActive;

				/* Whether the account survives the drop is the difference between "try again"
				 * and "you already have an account". Read before it is cleared below. */
				bool accountWasCreated = this.accountCreated;

				SetStatus(null);
				SetFormLocked(false);
				pendingVerifyUsername = null;
				this.accountCreated = false;
				DeleteSavedTwoFactorSetupFile();

				/* The panel has to come back. Registration hides itself for the whole 2FA and
				 * email-verification stretch, so a drop in that window left nothing at all on
				 * screen — and this is the window in which drops are most likely, because it is
				 * the longest. */
				if (droppedWithoutExplanation)
				{
					Show();

					/* Never opened, or never heard from the server: QUIC blocked or intercepted on the
					 * player's side. Explained with a link to the help page (see ConnectionTrouble). */
					if (!accountWasCreated &&
						(connectionTroubleShown || ConnectionTrouble.TryNotify(out _)))
					{
						connectionTroubleShown = true;
						SetStatus("Could not reach the login server.");
						return;
					}

					ShowValidationError(accountWasCreated
						? "Your account was created, but the connection to the login server was lost before " +
							"verification finished. Sign in with your new account to continue; you will be asked " +
							"for the verification code that was emailed to you."
						: "Connection to login server lost. Please check your network and try again. " +
							"If the problem persists, the login server may be temporarily down.");
				}
			}
		}

		/// <summary>
		/// Handles authentication results from the server and displays appropriate feedback.
		/// </summary>
		/// <param name="result">The result of client authentication.</param>
		private void Authenticator_OnClientAuthenticationResult(ClientAuthenticationResult result)
		{
			/* Any result is the server telling us it is still working this request —
			 * the SRP exchange and the two-factor prompt both report progress before
			 * they finish, and a client can sit in the login queue for minutes. Each
			 * one buys the reply deadline again rather than counting against it. */
			replyGuard.Refresh();

			// Only process auth results when this panel owns the active flow.
			// Without this guard, hidden panels would still react to auth results
			// intended for the other panel (e.g., UITKRegister force-disconnecting
			// on InvalidUsernameOrPassword during UITKLogin's login attempt).
			if (!isAuthFlowActive) return;

			switch (result)
			{
				case ClientAuthenticationResult.AccountCreated:
					OnAccountCreated();
					break;
				case ClientAuthenticationResult.AccountVerified:
					OnAccountVerifiedResult();
					break;
				case ClientAuthenticationResult.PhoneUnverified:
					OnPhoneUnverifiedResult();
					break;
				case ClientAuthenticationResult.InvalidUsernameOrPassword:
					OnRegistrationDialog(this.accountCreated
						? "That verification code was not accepted.\n\nYour account exists: sign in with it to enter a code again. After three incorrect codes a support ticket is opened for your account, and staff will contact you by email."
						: "Invalid Username or Password.");
					break;
				case ClientAuthenticationResult.BetaCodeInvalid:
					OnRegistrationDialog("That beta code is not valid.\n\nThis server is running a closed test, and a valid beta code is needed to create an account.");
					break;
				case ClientAuthenticationResult.AccountDetailsInvalid:
					OnRegistrationDialog("Some of the details were not accepted.\n\nCheck that the phone number starts with its country code (for example +44) and that the Discord username is written as it appears on your profile. " +
						"If you chose to verify by SMS or Discord, fill in the phone number or Discord username it needs: this server has to be able to give you a verification code.");
					break;
				case ClientAuthenticationResult.Banned:
					OnRegistrationDialog("Account creation failed. Please contact the system administrator.");
					break;
				case ClientAuthenticationResult.ServerBusy:
					OnRegistrationDialog("Server is busy. Please try again later.");
					break;
				case ClientAuthenticationResult.ServerFull:
					OnRegistrationDialog("The server is full. Please try again shortly.");
					break;
				case ClientAuthenticationResult.AlreadyOnline:
					OnRegistrationDialog("That account is already online.");
					break;
				case ClientAuthenticationResult.AccountUnverified:
					/* The account exists and is waiting for its code. Registering again cannot
					 * help, but the verification prompt can — it is the same code, and the same
					 * account name is already in pendingVerifyUsername. */
					OpenVerifyCodeDialog();
					break;
				case ClientAuthenticationResult.TokenInvalid:
				case ClientAuthenticationResult.TokenExpired:
				case ClientAuthenticationResult.TokenRevoked:
				case ClientAuthenticationResult.TokenDecryptFailed:
					OnRegistrationDialog("Your connection to the login server has expired. Please try again.");
					break;
				case ClientAuthenticationResult.VersionMismatch:
					OnVersionMismatch();
					break;
				/* The fall-through that used to swallow this whole block is the bug: the eleven
				 * cases above it were listed as "not applicable during registration flow" with a
				 * comment and no `break`, so every one of them fell into OnVersionMismatch and
				 * told the player their client was out of date. A full server, an account that is
				 * already online, an expired connection token and a mid-handshake SRP progress
				 * message all reported "game version mismatch" and advised an update that could
				 * not possibly fix any of them. Each now says what actually happened, and the
				 * genuinely inapplicable ones below say nothing at all. */
				case ClientAuthenticationResult.SrpVerify:
				case ClientAuthenticationResult.SrpProof:
				case ClientAuthenticationResult.LoginSuccess:
				case ClientAuthenticationResult.WorldLoginSuccess:
				case ClientAuthenticationResult.SceneLoginSuccess:
				case ClientAuthenticationResult.NoCharacterSelected:
				case ClientAuthenticationResult.TwoFactorRequired:
				case ClientAuthenticationResult.TwoFactorInvalid:
				case ClientAuthenticationResult.BetaAccessRequired:
				case ClientAuthenticationResult.TwoFactorLocked:
				case ClientAuthenticationResult.TwoFactorExpired:
					break;
			}
		}

		/// <summary>
		/// AccountVerified: after a code, the flow is done; as the answer to account creation itself,
		/// no code is owed on any channel, and the flow finishes once the two-factor setup (if one was
		/// sent) has been confirmed.
		/// </summary>
		private void OnAccountVerifiedResult()
		{
			if (!this.accountCreated && twoFactorSetupShown)
			{
				// The setup dialog is already up — the server sends it before this answer. Let the
				// player finish with it; its Confirm completes the flow. The reply clock stays
				// stopped: from here the client waits on the player, not on the server.
				this.accountCreated = true;
				verificationCompleteAtCreation = true;
				SetStatus("Account created.");
				return;
			}
			if (!this.accountCreated && twoFactorRequested)
			{
				// Asked for, and the answer arrived without it: the setup is not coming. The account
				// is verified and usable; say so, then finish.
				LoginNotice.Show(TwoFactorNotSetUpNotice);
			}
			OnAccountVerified();
		}

		/// <summary>What a player who opted in to two-factor is told when the server could not set it up.</summary>
		private const string TwoFactorNotSetUpNotice =
			"Your account was created, but two-factor authentication could not be set up on it.\n\n" +
			"Your account is fine and signs in with its password. Set up two-factor later from My account on the Control Panel.";

		/// <summary>
		/// PhoneUnverified, from a server one release behind that still asked for codes one channel at a
		/// time. Any one code verifies the account now, so it means what AccountCreated means before the
		/// account exists and what AccountUnverified means after.
		/// </summary>
		private void OnPhoneUnverifiedResult()
		{
			if (!this.accountCreated)
			{
				OnAccountCreated();
				return;
			}
			OpenVerifyCodeDialog();
		}

		/// <summary>
		/// What follows the two-factor setup (or its absence): the flow's end when nothing is owed,
		/// otherwise the prompt for the next code.
		/// </summary>
		private void ContinueAfterTwoFactorSetup()
		{
			if (verificationCompleteAtCreation)
			{
				OnAccountVerified();
				return;
			}
			OpenVerifyCodeDialog();
		}

		/// <summary>
		/// Handles successful account creation, with a verification code owed: on to the code prompt,
		/// after the two-factor setup when the player opted in to one.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The server queues <c>TwoFactorSetupBroadcast</c> before this result on the same reliable
		/// channel (AccountCreationSystem), so by the time this runs the setup has either arrived or is
		/// not coming. Nothing here waits for it.
		/// </para>
		/// <para>
		/// This used to call <c>SetFormLocked(true)</c>, which re-armed the reply deadline the setup
		/// dialog had just stopped. A player still scanning the QR code thirty seconds later was told
		/// the server had not finished setting up two-factor, with a code prompt opened over the
		/// recovery codes. The form is still locked from the Register click; only the clock was new.
		/// </para>
		/// </remarks>
		private void OnAccountCreated()
		{
			/* The account now exists in the database. Everything after this point is recoverable
			 * by verifying it, and registering again would only be refused. */
			this.accountCreated = true;

			if (twoFactorSetupShown)
			{
				// The setup dialog is up; its Confirm opens the code prompt.
				SetStatus("Account created. Save your two-factor details, then press Confirm.");
				return;
			}

			SetStatus("Account created.");

			// Asked for and not sent: say so first, and go on to the code from the notice itself so the
			// two dialogs are never on screen together.
			if (twoFactorRequested &&
				UIManager.TryGetTK("UIDialogBox", out UITKDialogBox dialogBox) &&
				dialogBox.Open(TwoFactorNotSetUpNotice, OpenVerifyCodeDialog, OpenVerifyCodeDialog))
			{
				replyGuard.Clear();
				return;
			}
			if (twoFactorRequested)
			{
				LoginNotice.Show(TwoFactorNotSetUpNotice);
			}

			OpenVerifyCodeDialog();
		}

		/// <summary>
		/// True once the server has confirmed the account exists.
		/// </summary>
		/// <remarks>
		/// Distinguishes "the request failed" from "the request succeeded and a later step went
		/// missing". Only the second is recoverable, and the recovery is different — retrying
		/// registration for an account that already exists just produces a refusal.
		/// </remarks>
		private bool accountCreated;

		/// <summary>
		/// Writes the status line, holding the text across tree rebuilds.
		/// </summary>
		/// <param name="text">The message, or null to clear the line.</param>
		private void SetStatus(string text)
		{
			this.pendingStatus = text;

			if (statusMessage != null)
			{
				statusMessage.text = text ?? string.Empty;
			}
		}

		/// <summary>The status message this panel wants displayed, held across tree rebuilds.</summary>
		private string pendingStatus;

		/// <summary>
		/// Re-applies the status line and the form lock after the visual tree was rebuilt.
		/// </summary>
		/// <remarks>
		/// <see cref="SetFormLocked"/> writes into elements that a tree replacement discards (and
		/// every hide/show did, when hiding disabled the document), so a
		/// panel that came back mid-registration — which is what the drop handler and the reply
		/// timeout both do — offered an enabled Register button over a request that was still
		/// outstanding. Driven off the guard rather than off a second copy of the flag, so the two
		/// cannot disagree.
		/// </remarks>
		protected override void OnAfterStarting()
		{
			base.OnAfterStarting();

			if (statusMessage != null)
			{
				statusMessage.text = this.pendingStatus ?? string.Empty;
			}

			ReleaseControls(!replyGuard.IsPending);
		}

		/// <inheritdoc/>
		protected override void OnAfterShow()
		{
			base.OnAfterShow();

			if (statusMessage != null)
			{
				statusMessage.text = this.pendingStatus ?? string.Empty;
			}

			ReleaseControls(!replyGuard.IsPending);

			LoginKeys.FocusFirst(Root, username);

			OfferLeftoverRecovery();
		}

		/// <summary>
		/// Handles the 2FA setup data received from the server after account creation.
		/// Displays the otpauth URI and recovery codes, then opens the verify code dialog.
		/// </summary>
		/// <param name="otpauthUri">The otpauth provisioning URI.</param>
		/// <param name="recoveryCodes">The generated recovery codes.</param>
		private void OnTwoFactorSetupReceived(string otpauthUri, string[] recoveryCodes)
		{
			if (string.IsNullOrEmpty(pendingVerifyUsername))
			{
				return;
			}

			twoFactorSetupShown = true;

			/* Recovery codes and the otpauth secret are written to disk so the player has a copy
			 * they can act on, and scrubbed on every terminal exit of the flow.
			 *
			 * S2, first pass: the filename used to be $"2fa_setup_{username}.txt" in
			 * persistentDataPath — a world-readable directory on every desktop platform. That
			 * leaked the account name to anything that could list the directory even after the
			 * contents were deleted, and it made the path guessable. The name is now a random
			 * token that says nothing about the account, in its own permission-tightened folder.
			 *
			 * S2, this pass: the *contents* were still plaintext, so the leak survived every one
			 * of those mitigations — a chmod that did not take, a backup agent, a sync client or a
			 * lifted disk all read the codes and the TOTP secret straight out of the file. They
			 * are now encrypted under the account password; TwoFactorRecoveryCrypto documents why
			 * that key and not a machine-bound one, and TwoFactorRecoveryStore documents why the
			 * write is verified before it is published.
			 *
			 * The password is available here because this is still the same registration attempt
			 * the player typed it into — see pendingAccountPassword. If it is somehow not (a
			 * broadcast arriving outside a flow this panel started), the payload is not written at
			 * all rather than written in the clear, and the dialog below says so: the codes are on
			 * screen either way, which is the copy that actually matters.
			 *
			 * Residual risk: a process killed between this write and the scrub leaves the
			 * envelope behind. It is now an encrypted envelope rather than a readable file, and
			 * OfferLeftoverRecovery below is the path that finds it on the next run. */
			string savePath = null;
			string storagePassword = pendingAccountPassword;
			try
			{
				if (string.IsNullOrEmpty(storagePassword))
				{
					Log.Warning("UITKRegister", "No account password is in hand; the 2FA payload was not written to disk.");
				}
				else
				{
					string saveDirectory = TwoFactorRecoveryStore.EnsureDirectory(Application.persistentDataPath);
					string saveContent = $"OTPAuth URI:\n{otpauthUri}\n\nRecovery Codes:\n{string.Join("\n", recoveryCodes)}\n";

					if (TwoFactorRecoveryStore.TrySave(saveDirectory, storagePassword, saveContent, out savePath))
					{
						savedTwoFactorSetupPath = savePath;

						// Debug, not Info, and never the path — the log is shipped with bug reports.
						Log.Debug("UITKRegister", "Two-factor setup data written to the local recovery folder.");

						/* The one moment in the whole client where a *server-confirmed* password is
						 * in hand: account creation just succeeded with it. That is the only safe
						 * moment to re-encrypt a payload left in the clear by an older build,
						 * because encrypting under a merely-typed password would succeed and
						 * produce a file nobody can ever open. */
						MigrateLegacyRecoveryFiles(saveDirectory, storagePassword);
					}
					else
					{
						savePath = null;
						savedTwoFactorSetupPath = null;
					}
				}
			}
			catch (System.Exception ex)
			{
				Log.Warning("UITKRegister", $"Failed to save 2FA setup data: {ex.Message}");
				savePath = null;
				savedTwoFactorSetupPath = null;
			}
			finally
			{
				// The password has done its one job. Drop it before anything else can capture it.
				storagePassword = null;
				pendingAccountPassword = null;
			}

			string codesDisplay = string.Join("\n", recoveryCodes);
			string message = "Two-Factor Authentication Setup\n\n" +
				"Scan the following URI with your authenticator app (e.g. Google Authenticator):\n\n" +
				otpauthUri + "\n\n" +
				"Recovery Codes (save these somewhere safe!):\n\n" +
				codesDisplay + "\n\n" +
				(savePath != null
					? $"An encrypted copy was written to:\n{savePath}\n" +
						"It is protected with your account password and is deleted once registration completes. " +
						"If this client is interrupted before then, it will offer the codes back the next time you " +
						"open this screen.\n\n"
					: "Write these down now - no copy could be saved to this computer.\n\n") +
				"Press Confirm to continue.";

			/* Stop the clock. From here the client is waiting on a person — one who has to open
			 * an authenticator app and scan a URI — not on the server, and a reply deadline that
			 * kept running would tear the session down mid-scan. It is re-armed the moment a code
			 * is actually submitted; see OpenVerifyCodeDialog. */
			replyGuard.Clear();

			if (UIManager.TryGetTK("UIDialogBox", out UITKDialogBox uiDialogBox))
			{
				uiDialogBox.Open(
					message,
					ContinueAfterTwoFactorSetup,
					AbandonFlowAndReturnToLogin);
			}
		}

		/// <summary>
		/// Opens the verification code input dialog. One prompt for every channel: the server tries the code
		/// against every code the account holds, and any one of them verifies it.
		/// </summary>
		private void OpenVerifyCodeDialog()
		{
			// Waiting on the player, not on the server. See OnTwoFactorSetupReceived.
			replyGuard.Clear();

			// Said plainly as a one-time confirmation: players read "verification code" right after registering as two-factor
			// sign-in, which they may just have turned off.
			const string prompt = "Confirm your new account: enter the 6-digit code we just sent you by email or by text message. " +
				"For Discord, join our Discord server and send our bot a direct message saying /verify and your account name: it replies with your code. Any one of them works.\n\n" +
				"This is needed only once. It is not two-factor sign-in.";

			if (UIManager.TryGetTK("UIDialogInputBox", out UITKDialogInputBox uiDialogInputBox))
			{
				uiDialogInputBox.OpenCode(
					prompt,
					VerificationCodeLength,
					(code) =>
					{
						if (!string.IsNullOrWhiteSpace(pendingVerifyUsername) && !string.IsNullOrWhiteSpace(code))
						{
							Client.LoginAuthenticator.SendVerifyCode(pendingVerifyUsername, code.Trim(), VerificationCodeChannel.Email);

							// A request is outstanding again; restart the clock.
							replyGuard.Begin();
						}
					},
					AbandonFlowAndReturnToLogin);
			}
		}

		/// <summary>
		/// Handles successful account verification: disconnects and returns to the login screen.
		/// </summary>
		private void OnAccountVerified()
		{
			pendingVerifyUsername = null;
			this.accountCreated = false;
			DeleteSavedTwoFactorSetupFile();
			Client.ForceDisconnect();
			SetFormLocked(false);

			LoginNotice.Show("Your account has been verified! You may now log in.");
			if (UIManager.TryGetTK("UILogin", out UITKLogin uiLogin))
			{
				Hide();
				uiLogin.Show();
			}
		}

		/// <summary>
		/// Shows a dialog box for registration feedback and disconnects the client.
		/// </summary>
		/// <param name="message">The message to display.</param>
		private void OnVersionMismatch()
			{
				string myVersion = MainBootstrapSystem.GameVersion ?? "unknown";
			LoginNotice.Show($"Game version mismatch.\n\nYour client is version {myVersion}.\nThe server expects a different version.\n\nPlease update your client to match the server.");
			pendingVerifyUsername = null;
			this.accountCreated = false;
			DeleteSavedTwoFactorSetupFile();
			Client.ForceDisconnect();
			SetFormLocked(false);
		}

		/// <summary>
		/// Shows a dialog box for registration feedback and disconnects the client.
		/// </summary>
		/// <param name="message">The message to display.</param>
		private void OnRegistrationDialog(string message)
		{
			LoginNotice.Show(message);
			pendingVerifyUsername = null;
			this.accountCreated = false;
			DeleteSavedTwoFactorSetupFile();
			Client.ForceDisconnect();
			SetFormLocked(false);
		}

		/// <summary>
		/// Drops the in-flight account password and deletes the on-disk copy of the 2FA setup
		/// payload, if any.
		/// </summary>
		private void DeleteSavedTwoFactorSetupFile()
		{
			/* Every terminal exit from the flow already calls this, which makes it the one place
			 * that reliably sees the end of a registration attempt — so the password backstop lives
			 * here too. It is normally already null by now (the storage block drops it the moment
			 * the envelope is written); this covers the attempts that never got that far. */
			pendingAccountPassword = null;

			string path = savedTwoFactorSetupPath;
			savedTwoFactorSetupPath = null;
			if (string.IsNullOrEmpty(path))
			{
				return;
			}
			try
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
			}
			catch (System.Exception ex)
			{
				Log.Warning("UITKRegister", $"Failed to delete 2FA setup file '{path}': {ex.Message}");
			}
		}

		/// <summary>
		/// Re-encrypts any recovery payloads an older build left in the clear.
		/// </summary>
		/// <param name="directory">The recovery directory.</param>
		/// <param name="confirmedPassword">
		/// A password the server has just accepted. Never a merely-typed one — see the remarks on
		/// <see cref="TwoFactorRecoveryStore.TryMigrateLegacy"/>.
		/// </param>
		/// <remarks>
		/// Best effort, and deliberately silent on failure: a plaintext file that will not migrate
		/// is still a file the player can read, which is the outcome that matters most. It is
		/// reported by <see cref="OfferLeftoverRecovery"/> instead, where the player can act on it.
		/// </remarks>
		private void MigrateLegacyRecoveryFiles(string directory, string confirmedPassword)
		{
			List<string> legacy = TwoFactorRecoveryStore.List(directory, legacyPlaintext: true);
			for (int i = 0; i < legacy.Count; ++i)
			{
				// Never the file this attempt just wrote — that one is already an envelope.
				if (string.Equals(legacy[i], savedTwoFactorSetupPath, System.StringComparison.Ordinal))
				{
					continue;
				}
				TwoFactorRecoveryStore.TryMigrateLegacy(directory, legacy[i], confirmedPassword, out _);
			}
		}

		/// <summary>
		/// Looks for recovery payloads left behind by an earlier registration that never finished,
		/// and offers them back to the player.
		/// </summary>
		/// <remarks>
		/// <para>Encrypting the payload closed a leak but removed something real: the player used
		/// to be able to open the file in a text editor after a crash. This is what replaces that,
		/// and it is the reason the key is the account password — the password is the one secret
		/// the player still has on a fresh install, so it is the one that can open the file at the
		/// moment they actually need it.</para>
		/// <para>Runs once per panel lifetime and only outside an active flow, so it can never
		/// interrupt a registration in progress. A plaintext leftover is *reported*, not opened:
		/// nothing here has a confirmed password, and the player can read it themselves — the
		/// warning tells them to, and to delete it afterwards.</para>
		/// </remarks>
		private void OfferLeftoverRecovery()
		{
			if (leftoverRecoveryChecked || isAuthFlowActive || accountCreated || !string.IsNullOrEmpty(pendingVerifyUsername))
			{
				return;
			}
			leftoverRecoveryChecked = true;

			string directory;
			List<string> envelopes;
			List<string> legacy;
			try
			{
				directory = Path.Combine(Application.persistentDataPath, TwoFactorRecoveryStore.DirectoryName);
				if (!Directory.Exists(directory))
				{
					return;
				}
				envelopes = TwoFactorRecoveryStore.List(directory);
				legacy = TwoFactorRecoveryStore.List(directory, legacyPlaintext: true);
			}
			catch (System.Exception ex)
			{
				Log.Warning("UITKRegister", $"Could not inspect the recovery folder: {ex.Message}");
				return;
			}

			if (legacy.Count > 0)
			{
				/* Queued, not Open'd: the shared dialog refuses a second question rather than
				 * replacing the first, and this one has to be seen — it is telling the player
				 * their recovery codes are sitting on the disk unencrypted. */
				LoginNotice.Show(
					$"{legacy.Count} unencrypted two-factor recovery file(s) from an older version of this " +
					$"client are still on this computer, in:\n{directory}\n\n" +
					"Copy the codes somewhere safe and delete those files. Newer files are encrypted with " +
					"your account password.");
			}

			if (envelopes.Count < 1)
			{
				return;
			}

			string newest = envelopes[0];
			if (!UIManager.TryGetTK("UIDialogBox", out UITKDialogBox dialogBox) ||
				!dialogBox.Open(
					"A two-factor recovery file from an interrupted registration was found on this computer.\n\n" +
					"It is encrypted with the account password it was created under. Would you like to unlock and " +
					"view it now?",
					() => PromptForLeftoverRecoveryPassword(newest),
					null))
			{
				// The dialog was busy or absent. The file is untouched and the offer returns on the
				// next run; nothing here is allowed to destroy a payload the player has not seen.
				leftoverRecoveryChecked = false;
			}
		}

		/// <summary>
		/// Asks for the account password and, if it opens the envelope, shows the codes.
		/// </summary>
		/// <param name="path">The envelope to unlock.</param>
		/// <remarks>
		/// Opened through the masked overload of <see cref="UITKDialogInputBox.Open(string, bool,
		/// Action{string}, Action)"/>, so the account password is not rendered in clear text while
		/// it is typed. That overload was added for this call site: the prompt previously used the
		/// plain form and put the password on screen, which is a shoulder-surfing exposure on a
		/// recovery path the player has deliberately opened.
		/// </remarks>
		private void PromptForLeftoverRecoveryPassword(string path)
		{
			if (!UIManager.TryGetTK("UIDialogInputBox", out UITKDialogInputBox inputBox))
			{
				return;
			}

			inputBox.Open(
				"Enter the account password this recovery file was created with.",
				masked: true,
				onAccept: (entered) =>
				{
					if (string.IsNullOrEmpty(entered))
					{
						return;
					}

					TwoFactorRecoveryReadResult result = TwoFactorRecoveryStore.TryRead(path, entered, out string payload);
					entered = null;

					switch (result)
					{
						case TwoFactorRecoveryReadResult.Success:
							/* Shown, then removed. The player is looking at the codes; leaving the
							 * file would re-ask this question on every launch forever, and the
							 * payload has served its only purpose. Nothing is deleted on any other
							 * branch of this switch. */
							LoginNotice.Show("Recovered two-factor setup data:\n\n" + payload);
							TwoFactorRecoveryStore.Delete(path);
							break;

						case TwoFactorRecoveryReadResult.WrongPasswordOrTampered:
							/* Both halves are said out loud on purpose. AES-GCM cannot distinguish
							 * a wrong password from an edited file, and quietly implying the first
							 * would hide the second. The file is kept either way. */
							LoginNotice.Show(
								"That password did not open the recovery file.\n\n" +
								"Either it is not the password the file was created with, or the file has been " +
								"altered. It has been left where it is so you can try again.");
							break;

						case TwoFactorRecoveryReadResult.LegacyPlaintext:
							LoginNotice.Show("That file is an older unencrypted one:\n\n" + payload);
							break;

						case TwoFactorRecoveryReadResult.Empty:
							LoginNotice.Show("The recovery file is no longer there.");
							break;

						default:
							LoginNotice.Show(
								"The recovery file could not be read - it is damaged or was written by a newer " +
								"client. It has been left where it is.");
							break;
					}
				},
				null);
		}

		/// <summary>
		/// Validates all fields, clears sensitive input immediately, then initiates account creation.
		/// </summary>
		public void OnClick_Register()
		{
			/* Refuse re-entry while a registration is already outstanding. The button is disabled
			 * for the whole of that wait, but Enter does not go through the button — see
			 * LoginKeys.Attach — so a second press ran this method again against fields the first
			 * press had already cleared, hit the "invalid username" path, and called
			 * ShowValidationError -> SetFormLocked(false). That unlocks the form, clears
			 * isAuthFlowActive and disarms the watchdog, after which every result belonging to the
			 * registration that was genuinely in flight was dropped by the `if (!isAuthFlowActive)
			 * return` gate at the top of the auth handler. The account was created on the server
			 * and the client never said a word about it. */
			if (replyGuard.IsPending)
			{
				return;
			}

			string usernameText = username != null ? username.value : null;
			string emailText = email != null ? email.value : null;
			string passwordText = password != null ? password.value : null;
			int ageIndex = ageSelect != null ? ageSelect.index : 0;
			// Map dropdown index to actual age: index 0 = not selected, index 1 = age 13, etc.
			int age = ageIndex > 0 ? ageIndex + 12 : 0;

			/* The optional details are checked FIRST, before any field is cleared. They are not
			 * secrets, the check is instantaneous, and a long form wiped because of a missing "+" in a
			 * phone number is a form nobody fills in twice. Only the password is cleared on a refusal —
			 * the one field the clear-on-click rule below exists for. The login server re-validates
			 * with the database's own rules; this is the same rules, early. */
			RegistrationProfile profile = BuildProfile();
			if (!profile.TryValidate(out string profileError))
			{
				if (password != null)
				{
					password.value = "";
				}
				ShowValidationError(profileError);
				return;
			}

			/* No identifiers in the log. This used to print the username and the email address
			 * verbatim on every click, at Info level, into a log that is written to disk, shipped
			 * with bug reports and read by anyone with the machine — and it printed them before
			 * validation, so a mistyped password attempt still deposited the email address. The
			 * account name is recoverable from the server's own logs when it is actually needed. */
			Log.Debug("UITKRegister", "Create Account clicked.");

			ClearAllFields();

			if (!Authentication.IsAllowedUsername(usernameText))
			{
				ShowValidationError(Authentication.InvalidUsernameError);
				return;
			}

			if (!Authentication.IsAllowedPassword(passwordText))
			{
				ShowValidationError(Authentication.InvalidPasswordError);
				return;
			}

			if (!Authentication.IsAllowedEmailUsername(emailText))
			{
				ShowValidationError("A valid email address is required to register.");
				return;
			}

			if (ageIndex < MinAgeSelectIndex)
			{
				ShowValidationError("You must confirm your age to register.");
				return;
			}

			SetFormLocked(true);

			/* Held from here until the 2FA payload has been encrypted with it, and no longer. See
			 * the field's remarks: this is the price of encrypting the recovery codes at rest, and
			 * the window is the same one the SRP handshake already keeps the password open for.
			 * Without the opt-in there is no payload to encrypt, so it is not held at all. */
			bool wantsTwoFactor = profile.EnableTwoFactor;
			pendingAccountPassword = wantsTwoFactor ? passwordText : null;

			StartCoroutine(Client.GetLoginServerList((error) =>
			{
				LoginNotice.Show(error);
				Log.Error("UITKRegister", error);
				SetFormLocked(false);
			},
			(servers, token) =>
			{
				pendingVerifyUsername = usernameText;
				verificationCompleteAtCreation = false;
				twoFactorSetupShown = false;
				twoFactorRequested = wantsTwoFactor;
					if (!string.IsNullOrEmpty(token)) Client.LoginAuthenticator.ConnectionToken = token;
				Connect(usernameText, passwordText, emailText, age, profile);
			}));
		}

		/// <summary>
		/// Abandons whatever this panel had in flight and hands the screen back to sign-in.
		/// </summary>
		/// <remarks>
		/// Back — and the Escape key that mirrors it — used to do nothing but clear the fields and
		/// swap the panels, which is correct only for a player who has not pressed Register yet.
		/// Pressed during a registration it left the connection open, <c>isAuthFlowActive</c> set,
		/// the plaintext account password resident in <c>pendingAccountPassword</c> for the rest
		/// of the session, and the 2FA setup file on disk — and because the flow was still
		/// nominally live, the dialogs it goes on to open (the recovery-code display, the
		/// verification prompt) appeared over the login screen the player had just returned to.
		/// This is the same teardown the dialog cancel callbacks perform.
		/// </remarks>
		public void OnClick_QuitToLogin()
		{
			ClearAllFields();
			AbandonFlowAndReturnToLogin();
		}

		/// <summary>
		/// Ends the registration flow, drops everything it was holding, and shows the login panel.
		/// </summary>
		/// <remarks>
		/// The single exit used by Back, by the recovery-code dialog's cancel and by the
		/// verification prompt's cancel. Those three had three copies of it, which is how Back
		/// came to be missing most of it.
		/// </remarks>
		private void AbandonFlowAndReturnToLogin()
		{
			pendingVerifyUsername = null;
			this.accountCreated = false;

			// Drops the in-flight account password as well as the on-disk envelope.
			DeleteSavedTwoFactorSetupFile();

			if (Client != null)
			{
				Client.ForceDisconnect();
			}

			SetFormLocked(false);
			SetStatus(null);
			Hide();

			if (UIManager.TryGetTK("UILogin", out UITKLogin uiLogin))
			{
				uiLogin.Show();
			}
		}

		/// <summary>
		/// Attempts to connect to the login server with registration credentials.
		/// </summary>
		/// <param name="usernameText">The validated username.</param>
		/// <param name="passwordText">The validated password.</param>
		/// <param name="emailText">The validated email address.</param>
		/// <param name="age">The selected age value.</param>
		/// <param name="profile">The validated optional details and verification choice.</param>
		private void Connect(string usernameText, string passwordText, string emailText, int age, RegistrationProfile profile)
		{
			if (Client.IsConnectionReady(LocalConnectionState.Disconnected) &&
				Client.TryGetRandomLoginServerPort(out ushort serverPort))
			{
				if (statusMessage != null)
				{
					statusMessage.text = "Creating account...";
				}
					Log.Debug("UITKRegister", "Submitting account creation.");
				/* See the matching check in UITKLogin.Connect: credentials the authenticator
				 * refused leave the connection to fail its own pre-validation and disconnect
				 * itself, which this panel can only report as an unexplained drop. */
				if (!Client.LoginAuthenticator.SetLoginCredentials(usernameText, passwordText, true, emailText, age, profile))
				{
					if (statusMessage != null)
					{
						statusMessage.text = "Those account details were rejected. Please check them and try again.";
					}
					Log.Warning("UITKRegister", "Create account failed: the authenticator rejected the credentials.");
					SetFormLocked(false);
					return;
				}

				Client.ConnectToServer(serverPort);
			}
			else
			{
				SetFormLocked(false);
			}
		}

		/// <summary>
		/// Displays a client-side validation error via dialog box.
		/// </summary>
		/// <param name="error">The validation error message.</param>
		private void ShowValidationError(string error)
		{
			LoginNotice.Show(error);
			SetFormLocked(false);
		}

		/// <summary>
		/// Clears all input fields and resets the age dropdown.
		/// </summary>
		private void ClearAllFields()
		{
			if (username != null)
			{
				username.value = "";
			}
			if (email != null)
			{
				email.value = "";
			}
			if (password != null)
			{
				password.value = "";
			}
			if (ageSelect != null)
			{
				ageSelect.index = 0;
			}
			foreach (TextField field in new[] { phone, country, realName, address, referral, betaCode, discordUsername })
			{
				if (field != null)
				{
					field.value = "";
				}
			}
			ResetVerificationChoice();
		}

		/// <summary>
		/// Shows where to join the game's Discord server, when this client has an invite link. See
		/// <see cref="discordInviteUrl"/>.
		/// </summary>
		private void ApplyDiscordInvite()
		{
			if (discordHint == null)
			{
				return;
			}

			string url = InviteLink();
			discordHint.style.display = url != null ? DisplayStyle.Flex : DisplayStyle.None;
			if (url == null)
			{
				return;
			}
			// Plain words, no angle brackets: a UI Toolkit label reads <...> as a rich-text tag.
			discordHint.text = $"To verify by Discord, join our Discord server, then send our bot a direct message saying /verify and your account name: {url}";
			// A method group, so a second OnStarting over the same tree does not open the link twice.
			discordHint.RegisterCallback<ClickEvent>(OnDiscordHintClicked);
		}

		/// <summary>The configured invite link when it is an https link, otherwise null.</summary>
		private string InviteLink()
		{
			string url = discordInviteUrl == null ? null : discordInviteUrl.Trim();
			return !string.IsNullOrEmpty(url) && url.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase) ? url : null;
		}

		private void OnDiscordHintClicked(ClickEvent evt)
		{
			string url = InviteLink();
			if (url != null)
			{
				Application.OpenURL(url);
			}
		}

		/// <summary>Email verification on, SMS and Discord off: the choice every player starts with.</summary>
		private void ResetVerificationChoice()
		{
			// SetValueWithoutNotify: nothing listens today, and a reset must never look like a choice.
			verifyByEmail?.SetValueWithoutNotify(true);
			verifyBySms?.SetValueWithoutNotify(false);
			verifyByDiscord?.SetValueWithoutNotify(false);
			// Two-factor is opt-in: every form starts with it off.
			enableTwoFactor?.SetValueWithoutNotify(false);
		}

		/// <summary>Reads the optional details and the verification choice off the form.</summary>
		private RegistrationProfile BuildProfile()
		{
			RegistrationVerificationChannels channels = RegistrationVerificationChannels.None;
			if (verifyByEmail == null || verifyByEmail.value)
			{
				channels |= RegistrationVerificationChannels.Email;
			}
			if (verifyBySms != null && verifyBySms.value)
			{
				channels |= RegistrationVerificationChannels.Sms;
			}
			if (verifyByDiscord != null && verifyByDiscord.value)
			{
				channels |= RegistrationVerificationChannels.Discord;
			}

			return new RegistrationProfile
			{
				Phone = NullIfBlank(phone),
				Country = NullIfBlank(country),
				RealName = NullIfBlank(realName),
				Address = NullIfBlank(address),
				ReferralAccount = NullIfBlank(referral),
				DiscordUsername = NullIfBlank(discordUsername),
				BetaCode = NullIfBlank(betaCode),
				VerificationChannels = channels,
				EnableTwoFactor = enableTwoFactor != null && enableTwoFactor.value,
			};
		}

		private static string NullIfBlank(TextField field)
		{
			return field == null || string.IsNullOrWhiteSpace(field.value) ? null : field.value.Trim();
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

			if (replyGuard.HasExpired())
			{
				OnReplyTimedOut();
			}
		}

		/// <summary>
		/// Ends a registration the server stopped answering, on a screen the player can see.
		/// </summary>
		/// <remarks>
		/// The timeout used to re-enable the controls and write a sentence into
		/// <c>statusMessage</c>. That label is on this panel, and the panel is hidden for the
		/// whole of the part of the flow that can actually stall — so the one failure this
		/// watchdog exists for produced no visible change whatsoever.
		/// <para>
		/// Once the account exists the clock runs only while a verification code is outstanding, so
		/// the <see cref="accountCreated"/> branch reopens the code prompt rather than failing:
		/// restarting registration would only earn a refusal for an account that already exists. A
		/// missing two-factor setup no longer reaches here at all — the setup is sent before the
		/// result, so <see cref="OnAccountCreated"/> knows on arrival whether it came.
		/// </para>
		/// </remarks>
		private void OnReplyTimedOut()
		{
			ReleaseControls(true);

			/* The password's documented lifetime is "until the 2FA payload has been encrypted with
			 * it". This is the path on which that payload never arrives, so nothing else was ever
			 * going to drop it: the flow continues into email verification and can sit on that
			 * dialog indefinitely, with the plaintext password held in a field the whole time. It
			 * has no remaining use — the envelope it existed to encrypt is not coming. */
			pendingAccountPassword = null;

			/* Cancel any prompt still on screen first. Under the shared dialog contract a Hide()
			 * on an armed dialog resolves it down its cancel path, so this cannot strand a
			 * caller. */
			if (UIManager.TryGetTK("UIDialogInputBox", out UITKDialogInputBox inputBox) && inputBox.Visible)
			{
				inputBox.Hide();
			}

			Show();

			if (this.accountCreated && !string.IsNullOrEmpty(pendingVerifyUsername))
			{
				/* The account exists, so the only request that can be outstanding is a verification
				 * code. This used to say two-factor setup had failed, whatever had actually stalled. */
				SetStatus("The server did not answer in time.");

				string message = "Your account was created, but the server did not answer your verification code in time.\n\n" +
					"Enter the code again, or sign in later with your new account to finish verifying it.";

				if (UIManager.TryGetTK("UIDialogBox", out UITKDialogBox dialogBox) &&
					dialogBox.Open(message, ContinueAfterTwoFactorSetup, ContinueAfterTwoFactorSetup))
				{
					return;
				}

				// Dialog busy or absent — the verification prompt is the important half.
				Log.Warning("UITKRegister", message);
				ContinueAfterTwoFactorSetup();
				return;
			}

			SetStatus("The server did not respond. Please try again.");

			// A session that opened but never heard from the server: see ConnectionTrouble.
			if (!connectionTroubleShown && ConnectionTrouble.TryNotify(out _))
			{
				connectionTroubleShown = true;
			}
		}

		/// <summary>
		/// Sets the locked state of all form controls (enables/disables interactivity).
		/// Also manages the <see cref="isAuthFlowActive"/> flag: locking marks
		/// the start of a registration flow; unlocking marks its termination.
		/// </summary>
		/// <param name="locked">True to lock (disable) controls, false to unlock.</param>
		public void SetFormLocked(bool locked)
		{
			// Locking means a request is outstanding; unlocking means it is not.
			// See PendingReplyGuard for why the wait needs a deadline.
			if (locked) { replyGuard.Begin(); } else { replyGuard.Clear(); }
			if (locked && !isAuthFlowActive) { connectionTroubleShown = false; }

			// Track auth-flow ownership: locking = start of flow, unlocking = end.
			if (locked) isAuthFlowActive = true;
			else isAuthFlowActive = false;

			ReleaseControls(!locked);
		}

		/// <summary>
		/// Enables or disables this panel's controls without touching the auth-flow flag.
		/// </summary>
		/// <remarks>
		/// Split out for the reply timeout. <c>SetFormLocked(false)</c> also clears
		/// <c>isAuthFlowActive</c>, which is what gates this panel's auth-result handler —
		/// so handing the controls back that way would make the panel ignore a reply that
		/// arrives after the deadline, turning a merely slow login into a stuck one. The
		/// timeout is deliberately non-destructive: it re-enables the controls and says so,
		/// and a late reply is still handled normally.
		/// </remarks>
		/// <param name="interactable">True to enable the controls.</param>
		private void ReleaseControls(bool interactable)
		{
			if (registerButton != null)
			{
				registerButton.SetEnabled(interactable);
			}
			if (quitToLoginButton != null)
			{
				quitToLoginButton.SetEnabled(interactable);
			}
			if (username != null)
			{
				username.SetEnabled(interactable);
			}
			if (email != null)
			{
				email.SetEnabled(interactable);
			}
			if (password != null)
			{
				password.SetEnabled(interactable);
			}
			if (ageSelect != null)
			{
				ageSelect.SetEnabled(interactable);
			}
			foreach (VisualElement control in new VisualElement[] { phone, country, realName, address, referral, betaCode, verifyByEmail, verifyBySms, verifyByDiscord, discordUsername, enableTwoFactor })
			{
				control?.SetEnabled(interactable);
			}
		}
	}
}
