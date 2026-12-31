using System.Collections.Generic;
using FishMMO.Auth.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Messages;
using Nucleus.Transports;
using UnityEngine;
using GameClient = FishMMO.Client.Client;

namespace FishMMO.Bot
{
	/// <summary>
	/// Plays one bot: signs in through the client exactly as the login screens do (login server list and token, SRP,
	/// character list, create once, select, world server), lets the client hand it to the scene server, then feeds the
	/// character's input from <see cref="BotBrain"/> through the hook a player's input controller uses.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The sign-in half is the login screens' broadcasts without the screens: UITKLogin, UITKCharacterSelect,
	/// UITKCharacterCreate and UITKServerSelect. Everything past the world server (scene routing, hop tokens, scene
	/// loads, token renewal, reconnects) is the client's own code, unchanged. When the client gives up and quits to
	/// login (kicked, reconnect failed, token rejected) the bot waits and signs in again, backing off.
	/// </para>
	/// <para>
	/// No allocation per frame or per tick on the in-world path: actions are flags set in the input pass and carried out
	/// in the next Update, the NPC scan walks the scene object dictionary once a second, and everything the bot sends is
	/// a broadcast the player's own panels send.
	/// </para>
	/// </remarks>
	public sealed partial class BotDriver : MonoBehaviour
	{
		private enum Stage : byte
		{
			WaitingForClient,
			WaitingToSignIn,
			FetchingLoginServers,
			SigningIn,
			ListingCharacters,
			CreatingCharacter,
			SelectingCharacter,
			ChoosingWorld,
			EnteringWorld,
			InWorld,
			Stopped,
		}

		/// <summary>Seconds a sign-in step may take before the bot starts over.</summary>
		private const float StepTimeoutSeconds = 90f;
		/// <summary>Seconds world entry may take (a world queue can hold a bot for minutes).</summary>
		private const float WorldEntryTimeoutSeconds = 900f;
		/// <summary>First back-off after a failure; doubles to <see cref="MaxBackoffSeconds"/>.</summary>
		private const float FirstBackoffSeconds = 5f;
		private const float MaxBackoffSeconds = 120f;
		/// <summary>Wrong-credential answers in a row before the bot gives up (the account or the switch is wrong).</summary>
		private const int MaxCredentialFailures = 3;
		/// <summary>Seconds between status lines in the log.</summary>
		private const float StatusIntervalSeconds = 60f;

		private BotOptions options;
		private GameClient client;
		private Stage stage = Stage.WaitingForClient;
		private float stageSince;
		private float nextActionAt;
		private float nextClientLookAt;
		private int failuresInARow;
		private int credentialFailures;
		private bool handlersRegistered;
		private bool restarting;
		private WorldSceneDetailsCache sceneDetails;
		private BotRandom random;

		// Counters for the status line.
		private int signIns;
		private int restarts;
		private float firstInWorldAt = -1f;
		private float nextStatusAt;

		/// <summary>Starts the bot with <paramref name="botOptions"/>. Called once by <see cref="BotBootstrap"/>.</summary>
		public void Begin(BotOptions botOptions)
		{
			options = botOptions;
			random = new BotRandom(options.Seed ^ 0x5BD1E995);
			produceInput = ProduceInput;
			EnterStage(Stage.WaitingForClient);
		}

		private void Awake()
		{
			// Before any addressable loads: the world scene details (starting locations) arrive with the shared label.
			AddressableLoadProcessor.OnAddressableLoaded += OnAddressableLoaded;
			IPlayerCharacter.OnStartLocalClient += OnLocalCharacterStart;
			IPlayerCharacter.OnStopLocalClient += OnLocalCharacterStop;
			IHotkeyController.OnSetHotkey += OnHotkeyStateSet;
			Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
			Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
		}

		private void OnDestroy()
		{
			AddressableLoadProcessor.OnAddressableLoaded -= OnAddressableLoaded;
			IPlayerCharacter.OnStartLocalClient -= OnLocalCharacterStart;
			IPlayerCharacter.OnStopLocalClient -= OnLocalCharacterStop;
			IHotkeyController.OnSetHotkey -= OnHotkeyStateSet;
			UnregisterHandlers();
		}

		private void OnAddressableLoaded(Object loaded)
		{
			if (loaded is WorldSceneDetailsCache details)
			{
				sceneDetails = details;
			}
		}

		private void Update()
		{
			float now = Time.realtimeSinceStartup;
			if (Application.targetFrameRate != options.FrameRate)
			{
				// The client's display settings apply a saved frame rate at boot; the bot's own wins.
				Application.targetFrameRate = options.FrameRate;
			}

			switch (stage)
			{
				case Stage.WaitingForClient:
					if (now >= nextClientLookAt)
					{
						nextClientLookAt = now + 0.5f;
						TryAttachClient();
					}
					break;
				case Stage.WaitingToSignIn:
					if (now >= nextActionAt)
					{
						BeginSignIn();
					}
					break;
				case Stage.ListingCharacters:
				case Stage.SelectingCharacter:
					if (nextActionAt > 0f && now >= nextActionAt)
					{
						nextActionAt = 0f;
						if (stage == Stage.ListingCharacters)
						{
							RequestCharacterList();
						}
						else
						{
							SelectCharacter();
						}
					}
					break;
				case Stage.CreatingCharacter:
					if (nextActionAt > 0f && now >= nextActionAt)
					{
						nextActionAt = 0f;
						CreateCharacter();
					}
					break;
				case Stage.Stopped:
					return;
			}

			CheckStepTimeout(now);
			UpdateWorld(now);

			if (now >= nextStatusAt)
			{
				nextStatusAt = now + StatusIntervalSeconds;
				if (stage != Stage.WaitingForClient)
				{
					Say($"status: {stage} for {now - stageSince:0} s; sign-ins {signIns}, restarts {restarts}; {DescribeWorld(now)}");
				}
			}
		}

		private void TryAttachClient()
		{
			if (client == null)
			{
				client = Object.FindAnyObjectByType<GameClient>();
			}
			// Connection exists once Client.Initialize has run (the end of the post-boot scene's bootstrap).
			if (client == null || client.Connection == null || GameClient.NetworkManager == null || client.LoginAuthenticator == null)
			{
				return;
			}

			// The world GUI scene is the HUD: not loaded by a bot.
			client.WorldPreloadScenes.Clear();

			if (options.World == BotWorldMode.Empty)
			{
				// World scenes load empty, with a flat ground (BotSceneProcessor replaces the client's scene loader).
				UnityCoreManager unityCoreManager = Object.FindAnyObjectByType<UnityCoreManager>();
				if (BotSceneProcessor.Install(unityCoreManager) == null)
				{
					Say("could not install the empty world loader; loading the real world scenes.");
				}
			}

			RegisterHandlers();
			Say("client ready.");
			ScheduleSignIn(random.Range(0f, 1f));
		}

		private void RegisterHandlers()
		{
			if (handlersRegistered)
			{
				return;
			}
			handlersRegistered = true;
			client.LoginAuthenticator.OnClientAuthenticationResult += OnAuthResult;
			client.OnQuitToLogin += OnQuitToLogin;
			MessageManager messageManager = GameClient.NetworkManager.MessageManager;
			messageManager.RegisterMessageHandler<CharacterListBroadcast>(OnCharacterList);
			messageManager.RegisterMessageHandler<CharacterListResultBroadcast>(OnCharacterListResult);
			messageManager.RegisterMessageHandler<CharacterCreateBroadcast>(OnCharacterCreated);
			messageManager.RegisterMessageHandler<CharacterCreateResultBroadcast>(OnCharacterCreateResult);
			messageManager.RegisterMessageHandler<CharacterSelectResultBroadcast>(OnCharacterSelectResult);
			messageManager.RegisterMessageHandler<ServerListBroadcast>(OnServerList);
			messageManager.RegisterMessageHandler<HotkeySetBroadcast>(OnHotkeySet);
			messageManager.RegisterMessageHandler<HotkeySetMultipleBroadcast>(OnHotkeySetMultiple);
		}

		private void UnregisterHandlers()
		{
			if (!handlersRegistered)
			{
				return;
			}
			handlersRegistered = false;
			if (client != null)
			{
				if (client.LoginAuthenticator != null)
				{
					client.LoginAuthenticator.OnClientAuthenticationResult -= OnAuthResult;
				}
				client.OnQuitToLogin -= OnQuitToLogin;
			}
			if (GameClient.NetworkManager == null)
			{
				return;
			}
			MessageManager messageManager = GameClient.NetworkManager.MessageManager;
			messageManager.UnregisterMessageHandler<CharacterListBroadcast>(OnCharacterList);
			messageManager.UnregisterMessageHandler<CharacterListResultBroadcast>(OnCharacterListResult);
			messageManager.UnregisterMessageHandler<CharacterCreateBroadcast>(OnCharacterCreated);
			messageManager.UnregisterMessageHandler<CharacterCreateResultBroadcast>(OnCharacterCreateResult);
			messageManager.UnregisterMessageHandler<CharacterSelectResultBroadcast>(OnCharacterSelectResult);
			messageManager.UnregisterMessageHandler<ServerListBroadcast>(OnServerList);
			messageManager.UnregisterMessageHandler<HotkeySetBroadcast>(OnHotkeySet);
			messageManager.UnregisterMessageHandler<HotkeySetMultipleBroadcast>(OnHotkeySetMultiple);
		}

		// ── Sign-in ─────────────────────────────────────────────────────

		private void ScheduleSignIn(float delaySeconds)
		{
			EnterStage(Stage.WaitingToSignIn);
			nextActionAt = Time.realtimeSinceStartup + delaySeconds;
		}

		/// <summary>The next back-off: doubling from <see cref="FirstBackoffSeconds"/>, capped, with a seeded jitter.</summary>
		private float NextBackoff()
		{
			float backoff = FirstBackoffSeconds * (1 << Mathf.Min(failuresInARow, 5));
			failuresInARow++;
			return Mathf.Min(backoff, MaxBackoffSeconds) + random.Range(0f, 3f);
		}

		private void BeginSignIn()
		{
			if (!client.IsConnectionReady(LocalConnectionState.Disconnected))
			{
				// Still tearing down the last connection.
				nextActionAt = Time.realtimeSinceStartup + 1f;
				return;
			}
			EnterStage(Stage.FetchingLoginServers);
			// The login server list and this connection's token, from the API host, as the login screen gets them.
			StartCoroutine(client.GetLoginServerList(OnLoginServersFailed, OnLoginServers));
		}

		private void OnLoginServersFailed(string error)
		{
			if (stage != Stage.FetchingLoginServers)
			{
				return;
			}
			float backoff = NextBackoff();
			Say($"no login server list ({error}); trying again in {backoff:0} s.");
			ScheduleSignIn(backoff);
		}

		private void OnLoginServers(List<ushort> ports, string token)
		{
			if (stage != Stage.FetchingLoginServers)
			{
				return;
			}
			if (!string.IsNullOrEmpty(token))
			{
				client.LoginAuthenticator.ConnectionToken = token;
			}
			ushort port = options.LoginPort;
			if (port == 0)
			{
				if (ports == null || ports.Count == 0)
				{
					OnLoginServersFailed("the list was empty");
					return;
				}
				port = ports[random.Next(ports.Count)];
			}
			if (!client.LoginAuthenticator.SetLoginCredentials(options.Account, options.Password))
			{
				Stop(2, $"the authenticator refused the credentials for {options.Account} (name or password format).");
				return;
			}
			EnterStage(Stage.SigningIn);
			Say($"signing in to {Client.ClientHostOverrides.GameHost}:{port}.");
			client.ConnectToServer(port);
		}

		private void OnAuthResult(ClientAuthenticationResult result)
		{
			switch (result)
			{
				case ClientAuthenticationResult.LoginSuccess:
					signIns++;
					credentialFailures = 0;
					ResetHotbar();
					EnterStage(Stage.ListingCharacters);
					// The login screen waits a second before asking for the list; so does the bot.
					nextActionAt = Time.realtimeSinceStartup + 1f;
					break;
				case ClientAuthenticationResult.WorldLoginSuccess:
				case ClientAuthenticationResult.SceneLoginSuccess:
					if (stage != Stage.InWorld)
					{
						EnterStage(Stage.EnteringWorld);
					}
					break;
				case ClientAuthenticationResult.InvalidUsernameOrPassword:
					credentialFailures++;
					if (credentialFailures >= MaxCredentialFailures)
					{
						Stop(3, $"{options.Account} was refused {credentialFailures} times as a wrong account or password. " +
							"Is it seeded with this password, and is AllowBotAccounts=true on the login server?");
						return;
					}
					Retry($"refused as a wrong account or password ({credentialFailures} of {MaxCredentialFailures})");
					break;
				case ClientAuthenticationResult.Banned:
				case ClientAuthenticationResult.AccountUnverified:
				case ClientAuthenticationResult.PhoneUnverified:
				case ClientAuthenticationResult.BetaAccessRequired:
				case ClientAuthenticationResult.TwoFactorRequired:
				case ClientAuthenticationResult.VersionMismatch:
				case ClientAuthenticationResult.AccountDetailsInvalid:
					Stop(3, $"sign-in refused: {result}. A bot cannot answer this; check the account and the login server's settings.");
					break;
				case ClientAuthenticationResult.AlreadyOnline:
				case ClientAuthenticationResult.ServerFull:
				case ClientAuthenticationResult.ServerBusy:
				case ClientAuthenticationResult.ServerLocked:
				case ClientAuthenticationResult.NoCharacterSelected:
				case ClientAuthenticationResult.TwoFactorLocked:
					Retry($"sign-in answered {result}");
					break;
			}
		}

		private void RequestCharacterList()
		{
			if (!client.IsConnectionReady())
			{
				Retry("the login connection closed before the character list");
				return;
			}
			GameClient.Broadcast(new CharacterRequestListBroadcast(), Channel.Reliable);
		}

		private void OnCharacterList(in MessageContext context, CharacterListBroadcast msg)
		{
			if (stage != Stage.ListingCharacters)
			{
				return;
			}
			if (msg.Characters != null)
			{
				for (int i = 0; i < msg.Characters.Count; ++i)
				{
					CharacterDetails details = msg.Characters[i];
					if (details != null && string.Equals(details.CharacterName, options.CharacterName, System.StringComparison.OrdinalIgnoreCase))
					{
						SelectCharacter();
						return;
					}
				}
			}
			EnterStage(Stage.CreatingCharacter);
			CreateCharacter();
		}

		private void OnCharacterListResult(in MessageContext context, CharacterListResultBroadcast msg)
		{
			if (stage == Stage.ListingCharacters)
			{
				// Busy or failed: ask again shortly, as the character-select screen does.
				Say($"character list answered {msg.Result}; asking again.");
				nextActionAt = Time.realtimeSinceStartup + 3f + random.Range(0f, 2f);
			}
		}

		private void CreateCharacter()
		{
			if (!TryBuildRaceOptions(out List<BotRaceOption> races))
			{
				// Templates or the world scene details are still loading; the screen would say the same.
				if (Time.realtimeSinceStartup - stageSince > 30f)
				{
					Stop(4, "no playable race or starting location after 30 s: the templates or the world scene details never loaded.");
					return;
				}
				nextActionAt = Time.realtimeSinceStartup + 2f;
				return;
			}
			if (!BotCharacterPlan.TryChoose(races, options.Race, options.Spawner, options.Seed, out BotCharacterChoice choice, out string error))
			{
				Stop(4, error);
				return;
			}
			Say($"creating '{options.CharacterName}': {choice.RaceName} at {choice.Spawn.SpawnerName} ({choice.Spawn.SceneName}).");
			GameClient.Broadcast(new CharacterCreateBroadcast()
			{
				CharacterName = options.CharacterName,
				RaceTemplateID = choice.RaceTemplateID,
				Gender = choice.Gender,
				ModelIndex = choice.ModelIndex,
				Features = choice.Features,
				SceneName = choice.Spawn.SceneName,
				SpawnerName = choice.Spawn.SpawnerName,
				SkipTutorial = !options.Tutorial,
			}, Channel.Reliable);
		}

		/// <summary>
		/// The races the character-create screen would offer (playable, with a registered player prefab) and the
		/// starting locations each may use. False while the templates or the world scene details are not loaded.
		/// </summary>
		private bool TryBuildRaceOptions(out List<BotRaceOption> races)
		{
			races = new List<BotRaceOption>();
			if (sceneDetails == null || sceneDetails.Scenes == null || GameClient.NetworkManager == null)
			{
				return false;
			}
			Dictionary<int, RaceTemplate> templates = RaceTemplate.GetCache<RaceTemplate>();
			if (templates == null)
			{
				return false;
			}
			foreach (KeyValuePair<int, RaceTemplate> pair in templates)
			{
				RaceTemplate template = pair.Value;
				if (template == null || !template.Playable || template.Prefab == null)
				{
					continue;
				}
				IPlayerCharacter character = template.Prefab.GetComponent<IPlayerCharacter>();
				// The prefab's own marker: a character sets its NetworkObject in Awake, which a prefab never runs.
				NetworkSystemObject networkObject = template.Prefab.GetComponent<NetworkSystemObject>();
				if (character == null || networkObject == null ||
					!PersistentPool.TryGetPrefab(networkObject.PrefabBundleId, networkObject.PrefabId, out _))
				{
					continue;
				}
				var option = new BotRaceOption { RaceTemplateID = pair.Key, Name = template.Name };
				foreach (WorldSceneDetails details in sceneDetails.Scenes.Values)
				{
					if (details?.InitialSpawnPositions == null)
					{
						continue;
					}
					foreach (CharacterInitialSpawnPositionDetails spawn in details.InitialSpawnPositions.Values)
					{
						if (spawn?.AllowedRaces == null)
						{
							continue;
						}
						for (int i = 0; i < spawn.AllowedRaces.Count; ++i)
						{
							if (spawn.AllowedRaces[i] != null && spawn.AllowedRaces[i].Name == template.Name)
							{
								option.Spawns.Add(new BotSpawnOption { SceneName = spawn.SceneName, SpawnerName = spawn.SpawnerName });
								break;
							}
						}
					}
				}
				races.Add(option);
			}
			return races.Count > 0;
		}

		private void OnCharacterCreated(in MessageContext context, CharacterCreateBroadcast msg)
		{
			// The server echoes the request when the character exists.
			if (stage == Stage.CreatingCharacter &&
				string.Equals(msg.CharacterName, options.CharacterName, System.StringComparison.OrdinalIgnoreCase))
			{
				Say($"created '{msg.CharacterName}'.");
				SelectCharacter();
			}
		}

		private void OnCharacterCreateResult(in MessageContext context, CharacterCreateResultBroadcast msg)
		{
			if (stage != Stage.CreatingCharacter || msg.Result == CharacterCreateResult.Success)
			{
				return;
			}
			if (msg.Result == CharacterCreateResult.CharacterNameTaken || msg.Result == CharacterCreateResult.InvalidCharacterName ||
				msg.Result == CharacterCreateResult.TooMany)
			{
				Stop(4, $"cannot create '{options.CharacterName}': {msg.Result}.");
				return;
			}
			Say($"character creation answered {msg.Result}; trying again.");
			nextActionAt = Time.realtimeSinceStartup + 5f + random.Range(0f, 3f);
		}

		private void SelectCharacter()
		{
			if (!client.IsConnectionReady())
			{
				Retry("the login connection closed before the character was selected");
				return;
			}
			EnterStage(Stage.SelectingCharacter);
			GameClient.Broadcast(new CharacterSelectBroadcast() { CharacterName = options.CharacterName }, Channel.Reliable);
		}

		private void OnCharacterSelectResult(in MessageContext context, CharacterSelectResultBroadcast msg)
		{
			if (stage != Stage.SelectingCharacter)
			{
				return;
			}
			if (msg.Result == CharacterSelectResult.Success)
			{
				EnterStage(Stage.ChoosingWorld);
				return;
			}
			// In the world elsewhere or still saving from the last session: ask again in a while.
			Say($"character select answered {msg.Result}; asking again.");
			nextActionAt = Time.realtimeSinceStartup + 10f + random.Range(0f, 5f);
		}

		private void OnServerList(in MessageContext context, ServerListBroadcast msg)
		{
			if (stage != Stage.ChoosingWorld && stage != Stage.SelectingCharacter)
			{
				return;
			}
			if (msg.Servers == null || msg.Servers.Count == 0)
			{
				Retry("no world servers are listed");
				return;
			}
			int open = 0;
			for (int i = 0; i < msg.Servers.Count; ++i)
			{
				if (msg.Servers[i] != null && !msg.Servers[i].Locked)
				{
					open++;
				}
			}
			if (open == 0)
			{
				Retry("every world server is locked");
				return;
			}
			int pick = random.Next(open);
			for (int i = 0; i < msg.Servers.Count; ++i)
			{
				WorldServerDetails server = msg.Servers[i];
				if (server == null || server.Locked)
				{
					continue;
				}
				if (pick-- == 0)
				{
					EnterStage(Stage.EnteringWorld);
					Say($"entering world server '{server.Name}' ({server.Port}).");
					// The hop asks the login server for a token first, as the world list's connect button does.
					client.RequestHopTokenThenConnect(server.Port, true);
					return;
				}
			}
		}

		// ── Failure handling ────────────────────────────────────────────

		/// <summary>Drops the connection and signs in again after a back-off.</summary>
		private void Retry(string reason)
		{
			float backoff = NextBackoff();
			Say($"{reason}; signing in again in {backoff:0} s.");
			restarts++;
			restarting = true;
			try
			{
				client.QuitToLogin();
			}
			finally
			{
				restarting = false;
			}
			ScheduleSignIn(backoff);
		}

		private void OnQuitToLogin()
		{
			UnbindCharacter();
			if (restarting || stage == Stage.Stopped)
			{
				return;
			}
			// The client gave up on its own (kicked, reconnect failed, token refused).
			float backoff = NextBackoff();
			restarts++;
			Say($"the client returned to login from {stage}; signing in again in {backoff:0} s.");
			ScheduleSignIn(backoff);
		}

		private void CheckStepTimeout(float now)
		{
			float limit;
			switch (stage)
			{
				case Stage.FetchingLoginServers:
				case Stage.SigningIn:
				case Stage.ListingCharacters:
				case Stage.CreatingCharacter:
				case Stage.SelectingCharacter:
					limit = StepTimeoutSeconds;
					break;
				case Stage.ChoosingWorld:
				case Stage.EnteringWorld:
					limit = WorldEntryTimeoutSeconds;
					break;
				default:
					return;
			}
			if (now - stageSince > limit)
			{
				Retry($"stuck in {stage} for {limit:0} s");
			}
		}

		/// <summary>Stops the bot for good and quits the process with <paramref name="exitCode"/>.</summary>
		private void Stop(int exitCode, string reason)
		{
			Debug.LogError($"[Bot] FATAL {options.Account}: {reason}");
			EnterStage(Stage.Stopped);
			UnbindCharacter();
			Application.Quit(exitCode);
		}

		private void EnterStage(Stage next)
		{
			stage = next;
			stageSince = Time.realtimeSinceStartup;
			nextActionAt = 0f;
		}

		private void Say(string text)
		{
			Debug.Log($"[Bot] {options?.Account}: {text}");
		}
	}
}
