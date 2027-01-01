using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Transports;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Server.Core;
using FishMMO.Server.Core.LoginServer;
using FishMMO.Shared;
using FishMMO.Auth.Core;
using FishMMO.Shared.Core;
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Server.Implementation.LoginServer
{
	/// <summary>
	/// Manages character creation for player accounts, validates character data, and initializes starting equipment and abilities.
	/// All Unity object access (templates, prefabs) occurs on the main thread. Only database operations run asynchronously.
	/// Broadcast replies are marshalled back to the main thread via a thread-safe queue drained in OnLateUpdate.
	/// </summary>
	[CreateAssetMenu(fileName = "CharacterCreateSystem", menuName = "FishMMO/Server/LoginServer/Character Create System", order = 1)]
	[RequiresDataContainer(typeof(CharacterCreateSystemMainThreadQueueData))]
	[RequiresDataContainer(typeof(CharacterCreateSystemRuntimeData))]
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public class CharacterCreateSystem : ServerBehaviour, ICharacterCreateSystem
	{
		/// <summary>
		/// Maximum number of queued main-thread response actions processed per frame.
		/// This time-slices response dispatch to avoid frame spikes during heavy login waves.
		/// </summary>
		[Header("Main Thread Dispatch")]
		[Tooltip("Max character-create responses drained from main-thread queue per frame")]
		[SerializeField] private int maxMainThreadResponsesPerFrame = 100;

		/// <summary>
		/// Maximum allowed length for scene and spawner name fields from client messages.
		/// </summary>
		[Tooltip("Max allowed length for scene and spawner name fields")]
		[SerializeField] private int maxSceneFieldLength = 256;

		/// <summary>
		/// Maximum number of characters allowed per account.
		/// </summary>
		[SerializeField]
		[Tooltip("Maximum number of characters allowed per account.")]
		private int maxCharacters = 8;

		/// <summary>
		/// Cooldown in milliseconds between character-create requests per connection.
		/// Prevents sequential spam even after the in-flight guard releases.
		/// </summary>
		[Tooltip("Cooldown in milliseconds between create requests per connection")]
		[SerializeField] private int createRequestCooldownMilliseconds = 2000;

		/// <summary>
		/// Gets the maximum number of characters allowed per account.
		/// </summary>
		public int MaxCharacters => maxCharacters;
		/// <summary>
		/// Cached world scene details used for validating spawn positions and initial character creation.
		/// </summary>
		[SerializeField] private WorldSceneDetailsCache worldSceneDetailsCache;
		/// <summary>
		/// List of ability template IDs to grant to new characters on creation.
		/// </summary>
		[SerializeField, TemplateReference("AbilityTemplate")] private List<int> startingAbilityIDs = new List<int>();
		/// <summary>
		/// List of item template IDs to add to new characters' inventory on creation.
		/// </summary>
		[SerializeField, TemplateReference(typeof(BaseItemTemplate))] private List<int> startingInventoryItemIDs = new List<int>();
		/// <summary>
		/// List of equipment template IDs to equip on new characters at creation.
		/// </summary>
		[SerializeField, TemplateReference(typeof(EquippableItemTemplate))] private List<int> startingEquipmentIDs = new List<int>();
		/// <summary>
		/// The currency attribute a new character starts with <see cref="startingCurrencyAmount"/> of. The same template the
		/// merchant, trade and /admin gold systems use.
		/// </summary>
		[SerializeField]
		[Tooltip("The currency attribute new characters are given Starting Currency Amount of. Use the same template the trade and merchant systems use. None gives nothing.")]
		private CharacterAttributeTemplate startingCurrencyTemplate;
		/// <summary>
		/// How much of <see cref="startingCurrencyTemplate"/> a new character starts with.
		/// </summary>
		/// <remarks>
		/// Written as the character's currency row at creation, NOT as the template's InitialValue: every sheet (NPCs and
		/// pets included) starts at InitialValue, and so does an existing character that has never saved a currency row.
		/// </remarks>
		[SerializeField]
		[Tooltip("Currency a new character starts with. Zero gives nothing.")]
		[Min(0)]
		private int startingCurrencyAmount = 1000;

		/// <summary>
		/// Read-only access to the cached world scene details.
		/// </summary>
		public WorldSceneDetailsCache WorldSceneDetailsCache => worldSceneDetailsCache;
		/// <summary>
		/// Read-only view of the starting ability template IDs for new characters.
		/// </summary>
		public IReadOnlyList<int> StartingAbilityIDs => startingAbilityIDs;
		/// <summary>
		/// Read-only view of the starting inventory item template IDs for new characters.
		/// </summary>
		public IReadOnlyList<int> StartingInventoryItemIDs => startingInventoryItemIDs;
		/// <summary>
		/// Read-only view of the starting equipment template IDs for new characters.
		/// </summary>
		public IReadOnlyList<int> StartingEquipmentIDs => startingEquipmentIDs;

		/// <summary>
		/// Initializes the character creation system, registering broadcast handlers for character creation requests.
		/// </summary>
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				Log.Error("CharacterCreateSystem", "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			// Verify required data containers
			if (!Server.DataContainerRegistry.TryGet<ICharacterCreateSystemMainThreadQueueData>(out _))
			{
				Log.Error("CharacterCreateSystem", "Failed to initialize: ICharacterCreateSystemMainThreadQueueData not found");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}

			if (!Server.DataContainerRegistry.TryGet<CharacterCreateSystemRuntimeData>(out _))
			{
				Log.Error("CharacterCreateSystem", "Failed to initialize: CharacterCreateSystemRuntimeData not found");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}

			// Network broadcasts
			Server.NetworkWrapper.RegisterBroadcast<CharacterCreateBroadcast>(OnServerCharacterCreateBroadcastReceived);
			SubscribeToConnectionEvents();

			maxCharacters = Mathf.Max(1, maxCharacters);
			maxMainThreadResponsesPerFrame = Mathf.Max(1, maxMainThreadResponsesPerFrame);

			Log.Debug("CharacterCreateSystem", "Initialized");
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <summary>
		/// Cleans up the character creation system, unregistering broadcast handlers for character creation requests.
		/// Drains remaining main-thread responses so clients get their final messages.
		/// </summary>
		public override void OnDeinitialize()
		{
			if (Server == null)
			{
				Log.Error("CharacterCreateSystem", "OnDeinitialize: Server is null");
				return;
			}

			// Drain remaining responses so clients get their final messages.
			DrainMainThreadQueue(drainAll: true);
			if (Server.DataContainerRegistry.TryGet<CharacterCreateSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightRequests.Clear();
			}

			// Network broadcasts
			Server.NetworkWrapper.UnregisterBroadcast<CharacterCreateBroadcast>(OnServerCharacterCreateBroadcastReceived);
			UnsubscribeFromConnectionEvents();
		}

		/// <summary>
		/// Handles broadcast to create a new character. Performs Unity API validation
		/// (RaceTemplate.Get, GetComponent, PersistentPool.TryGetPrefab) on the main thread, then dispatches
		/// DTO construction and database operations to an async worker. All immutable template data
		/// (WorldSceneDetailsCache, StartingAbilities, StartingInventoryItems, StartingEquipment)
		/// is safely read from the worker thread. Responses are marshalled back via the main-thread queue.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="msg">CharacterCreateBroadcast message.</param>
		/// <param name="channel">Network channel used for the broadcast.</param>
		private void OnServerCharacterCreateBroadcastReceived(Connection conn, CharacterCreateBroadcast msg, Channel channel)
		{
			if (!conn.IsUsable)
			{
				return;
			}

			// Connections are pooled: a changed Id means this object now belongs to another client.
			uint connId = conn.Id;

			// --- Main-thread-only validation ---

			// Validate character name
			// Null guard: msg.CharacterName could be null if the client sends a
			// malformed broadcast.  Authentication.IsAllowedCharacterName would throw
			// NRE on null input, so we short-circuit here.
			if (msg.CharacterName == null || !Authentication.IsAllowedCharacterName(msg.CharacterName))
			{
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.InvalidCharacterName,
				}, Channel.Reliable);
				return;
			}

			// Validate string field lengths to prevent oversized allocations.
			if (string.IsNullOrWhiteSpace(msg.SceneName) || msg.SceneName.Length > maxSceneFieldLength ||
				string.IsNullOrWhiteSpace(msg.SpawnerName) || msg.SpawnerName.Length > maxSceneFieldLength)
			{
				conn.Kick();
				return;
			}

			// Validate account
			if (!Server.AccountManager.GetAccountNameByConnection(conn, out string accountName))
			{
				conn.Kick();
				return;
			}

			// Validate services are available
			var registry = Server.Database?.ServiceRegistry;
			if (registry == null ||
				!registry.TryGet<ICharacterService>(out var characterService) ||
				!registry.TryGet<ICharacterAbilityService>(out var abilityService) ||
				!registry.TryGet<ICharacterItemService>(out var itemService) ||
				!registry.TryGet<ICharacterAttributeService>(out var attributeService) ||
				!registry.TryGet<IUnitOfWorkService>(out var unitOfWorkService))
			{
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.Error,
				}, Channel.Reliable);
				return;
			}

			// --- Unity API calls that require the main thread ---

			// Validate race template via Unity ScriptableObject lookup
			RaceTemplate raceTemplate = RaceTemplate.Get<RaceTemplate>(msg.RaceTemplateID);
			if (raceTemplate == null ||
				raceTemplate.Prefab == null ||
				!raceTemplate.IsSelectableModel(msg.Gender, msg.ModelIndex) ||
				!msg.Features.IsValid)
			{
				conn.Kick();
				return;
			}

			// Validate spawnable prefab via Unity API. The marker is read from the prefab itself: a character fills in its
			// NetworkObject in Awake, which a prefab asset never runs.
			IPlayerCharacter characterPrefab = raceTemplate.Prefab.GetComponent<IPlayerCharacter>();
			NetworkSystemObject characterPrefabObject = raceTemplate.Prefab.GetComponent<NetworkSystemObject>();
			if (characterPrefab == null ||
				characterPrefabObject == null ||
				!PersistentPool.TryGetPrefab(characterPrefabObject.PrefabBundleId, characterPrefabObject.PrefabId, out _))
			{
				conn.Kick();
				return;
			}

			// --- Extract all template data on the main thread ---
			// ScriptableObject property accessors can trigger Unity's GetName()
			// main-thread assertion in certain Unity versions.  Extract everything
			// into plain C# objects now so the async worker never touches Unity types.
			var preparedAttributes = BuildStartingAttributeEntries(raceTemplate);
			// Modules' shares of the new character (starting factions, ...), prepared here on the main thread.
			var contributions = new List<KeyValuePair<CharacterCreationContributor, object>>();
			foreach (CharacterCreationContributor contributor in CharacterCreationContributors.All)
			{
				object prepared = contributor.Prepare(raceTemplate, in msg);
				if (prepared != null)
				{
					contributions.Add(new KeyValuePair<CharacterCreationContributor, object>(contributor, prepared));
				}
			}
			var preparedAbilities  = new List<PreparedAbilityEntry>();
			BuildStartingAbilityEntries(startingAbilityIDs, preparedAbilities);
			BuildStartingAbilityEntries(raceTemplate.StartingAbilities, preparedAbilities);
			var preparedInventory  = new List<PreparedInventoryEntry>();
			BuildStartingInventoryEntries(startingInventoryItemIDs, preparedInventory);
			BuildStartingInventoryEntries(raceTemplate.StartingInventoryItems, preparedInventory);
			var preparedEquipment  = new List<PreparedEquipmentEntry>();
			// The race's own first: what every race starts with fills only the slots it leaves empty.
			BuildStartingEquipmentEntries(raceTemplate.StartingEquipment, preparedEquipment);
			BuildStartingEquipmentEntries(startingEquipmentIDs, preparedEquipment);

			// Extract string data from Unity ScriptableObjects on the main thread
			// so the async worker never touches Unity types.
			string raceTemplateName = raceTemplate.Name;

			// --- Extract spawn position data on the main thread ---
			// worldSceneDetailsCache is a ScriptableObject; access it here rather
			// than in the async worker to avoid Unity main-thread assertions.
			if (worldSceneDetailsCache == null ||
				worldSceneDetailsCache.Scenes == null ||
				worldSceneDetailsCache.Scenes.Count < 1)
			{
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.InvalidSpawn,
				}, Channel.Reliable);
				return;
			}

			if (!worldSceneDetailsCache.Scenes.TryGetValue(msg.SceneName, out WorldSceneDetails sceneDetails))
			{
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.InvalidSpawn,
				}, Channel.Reliable);
				return;
			}

			if (!sceneDetails.InitialSpawnPositions.TryGetValue(msg.SpawnerName, out CharacterInitialSpawnPositionDetails spawnDetails))
			{
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.InvalidSpawn,
				}, Channel.Reliable);
				return;
			}

			// Validate allowed race against spawn position (main thread).
			bool raceAllowed = false;
			foreach (RaceTemplate t in spawnDetails.AllowedRaces)
			{
				if (string.Equals(t.Name, raceTemplateName, StringComparison.Ordinal))
				{
					raceAllowed = true;
					break;
				}
			}
			if (!raceAllowed)
			{
				conn.Kick();
				return;
			}

			// Extract plain C# data from the ScriptableObject for the async worker.
			var preparedSpawn = new PreparedSpawnDetails(
				spawnDetails.SceneName,
				spawnDetails.Position.x, spawnDetails.Position.y, spawnDetails.Position.z,
				spawnDetails.Rotation.x, spawnDetails.Rotation.y, spawnDetails.Rotation.z, spawnDetails.Rotation.w
			);
			// Where it enters first: there, unless a module sends new characters somewhere else before it.
			var preparedFirst = preparedSpawn;
			foreach (CharacterCreationContributor contributor in CharacterCreationContributors.All)
			{
				if (contributor.TryChooseFirstPlace(raceTemplate, in msg, worldSceneDetailsCache, out CharacterFirstPlace first) &&
					worldSceneDetailsCache.Scenes.ContainsKey(first.SceneName))
				{
					preparedFirst = new PreparedSpawnDetails(
						first.SceneName,
						first.Position.x, first.Position.y, first.Position.z,
						first.Rotation.x, first.Rotation.y, first.Rotation.z, first.Rotation.w);
					break;
				}
			}

			// --- Dispatch DTO construction + DB work to async ---
			if (!TryBeginCreateRequest(conn))
			{
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.Error,
				}, Channel.Reliable);
				return;
			}

			if (!TryEnqueueAsyncWork(() => ProcessCharacterCreateAsync(
				conn, connId, msg, accountName,
				raceTemplateName,
				preparedSpawn, preparedFirst,
				preparedAttributes, contributions, preparedAbilities,
				preparedInventory, preparedEquipment,
				characterService, registry, abilityService,
				itemService, attributeService,
				unitOfWorkService), conn.Id))
			{
				EndCreateRequest(connId);
				Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
				{
					Result = CharacterCreateResult.Error,
				}, Channel.Reliable);
			}
		}

		/// <summary>
		/// Processes character creation on a background thread. Validates immutable spawn/race data,
		/// builds all DTOs, performs database operations within a Unit of Work for atomicity,
		/// and marshals responses to the main thread.
		/// All template data (Attributes, Factions, Abilities, Inventory, Equipment) is
		/// pre-extracted into plain C# objects on the main thread before dispatch.
		/// <paramref name="raceTemplateName"/> is the string name from the ScriptableObject,
		/// extracted on the main thread — Unity objects are never accessed from this worker.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request was queued.</param>
		/// <param name="msg">Original CharacterCreateBroadcast to echo back on success.</param>
		/// <param name="accountName">Validated account name.</param>
		/// <param name="raceTemplate">Validated race template (immutable, main-thread lookup already done).</param>
		/// <param name="preparedSpawn">The starting location picked: the character's bind point.</param>
		/// <param name="preparedFirst">Where it enters the world first; the same place unless a module says otherwise.</param>
		/// <param name="characterService">Resolved character service.</param>
		/// <param name="services">The database services, for the modules' contributions.</param>
		/// <param name="abilityService">Resolved ability service.</param>
		/// <param name="itemService">Resolved item service, covering every container.</param>
		/// <param name="attributeService">Resolved attribute service.</param>
		/// <param name="unitOfWorkService">Resolved unit of work service for transactional consistency.</param>
		private async Task ProcessCharacterCreateAsync(
			Connection conn,
			uint connId,
			CharacterCreateBroadcast msg,
			string accountName,
			string raceTemplateName,
			PreparedSpawnDetails preparedSpawn,
			PreparedSpawnDetails preparedFirst,
			List<PreparedAttributeEntry> preparedAttributes,
			List<KeyValuePair<CharacterCreationContributor, object>> contributions,
			List<PreparedAbilityEntry> preparedAbilities,
			List<PreparedInventoryEntry> preparedInventory,
			List<PreparedEquipmentEntry> preparedEquipment,
			ICharacterService characterService,
			IDatabaseServiceRegistry services,
			ICharacterAbilityService abilityService,
			ICharacterItemService itemService,
			ICharacterAttributeService attributeService,
			IUnitOfWorkService unitOfWorkService)
		{
			try
			{
				// --- Spawn position data was pre-extracted on the main thread ---
				// All ScriptableObject access (worldSceneDetailsCache, RaceTemplate lookups)
				// was completed before dispatch. Use the prepared plain-C# data.

				// --- Check character count limit ---

				DatabaseResult<int> countResult = await characterService.CountAsync(accountName);
				if (!countResult.IsSuccess)
				{
					/* Still a refusal — a count that could not be read cannot vouch for the cap —
					 * but not "too many characters", which sent the player off to delete one for
					 * what was a database fault. */
					await Log.Error("CharacterCreateSystem", $"Failed to count characters for account '{accountName}': [{countResult.ErrorCode}] {countResult.ErrorMessage}");
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
							{
								Result = CharacterCreateResult.Error,
							}, Channel.Reliable);
						}
					});
					return;
				}
				if (countResult.Data >= MaxCharacters)
				{
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
							{
								Result = CharacterCreateResult.TooMany,
							}, Channel.Reliable);
						}
					});
					return;
				}

				// --- The account's access level, read now ---
				/* A new character takes its account's access level: a staff account's characters are
				 * staff characters. Read from the account row at creation rather than from the login
				 * session's copy, so an account demoted since it logged in does not create a character
				 * at the level it no longer has. A read that fails refuses the create, as a failed count
				 * does, rather than silently creating at Player. */
				if (services == null || !services.TryGet<IAccountService>(out IAccountService accountService))
				{
					await Log.Error("CharacterCreateSystem", $"IAccountService unavailable; cannot read the access level of account '{accountName}'.");
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
							{
								Result = CharacterCreateResult.Error,
							}, Channel.Reliable);
						}
					});
					return;
				}
				var accountResult = await accountService.FetchForLoginAsync(accountName);
				if (!accountResult.IsSuccess)
				{
					await Log.Error("CharacterCreateSystem", $"Failed to read account '{accountName}' for its access level: [{accountResult.ErrorCode}] {accountResult.ErrorMessage}");
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
							{
								Result = CharacterCreateResult.Error,
							}, Channel.Reliable);
						}
					});
					return;
				}
				byte accountAccessLevel = accountResult.Data.AccessLevel;
				if (!Enum.IsDefined(typeof(AccessLevel), accountAccessLevel) || (AccessLevel)accountAccessLevel == AccessLevel.Banned)
				{
					// A banned account cannot log in, and an unknown level is not one to hand a character.
					accountAccessLevel = (byte)AccessLevel.Player;
				}

				// --- Build all DTOs (immutable template data, safe off main thread) ---

				var characterData = new CharacterData(
					id: 0,
					name: msg.CharacterName,
					nameLowercase: msg.CharacterName?.ToLowerInvariant(),
					account: accountName,
					selected: false,
					worldServerID: 0,
					sceneName: preparedFirst.SceneName,
					sceneHandle: 0,
					bindScene: msg.SceneName,
					bindX: preparedSpawn.PosX,
					bindY: preparedSpawn.PosY,
					bindZ: preparedSpawn.PosZ,
					instanceID: 0,
					instanceX: 0f,
					instanceY: 0f,
					instanceZ: 0f,
					instanceRotX: 0f,
					instanceRotY: 0f,
					instanceRotZ: 0f,
					instanceRotW: 0f,
					raceID: msg.RaceTemplateID,
					modelIndex: msg.ModelIndex,
					gender: (byte)msg.Gender,
					x: preparedFirst.PosX,
					y: preparedFirst.PosY,
					z: preparedFirst.PosZ,
					rotX: preparedFirst.RotX,
					rotY: preparedFirst.RotY,
					rotZ: preparedFirst.RotZ,
					rotW: preparedFirst.RotW,
					accessLevel: accountAccessLevel,
					online: false,
					flags: 0,
					version: 0,
					timeCreated: DateTime.UtcNow,
					lastSaved: DateTime.UtcNow,
					featuresLow: msg.Features.Low,
					featuresHigh: msg.Features.High
				);

				// Precomputed payloads were extracted on the main thread before dispatch.

				// --- Begin Unit of Work for atomic character creation ---

				DatabaseResult<IUnitOfWork> uowResult = await unitOfWorkService.BeginAsync();
				if (!uowResult.IsSuccess)
				{
					await Log.Error("CharacterCreateSystem", $"Failed to begin unit of work: [{uowResult.ErrorCode}] {uowResult.ErrorMessage}");
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
							{
								Result = CharacterCreateResult.Error,
							}, Channel.Reliable);
						}
					});
					return;
				}

				await using (IUnitOfWork uow = uowResult.Data)
				{
					// Create the character row — returns the new ID directly
					DatabaseResult<long> createResult = await characterService.CreateCharacterAsync(characterData);
					if (!createResult.IsSuccess || createResult.Data <= 0)
					{
						CharacterCreateResult clientResult = createResult.ErrorCode switch
						{
							DatabaseErrorCodes.AlreadyExists => CharacterCreateResult.CharacterNameTaken,
							DatabaseErrorCodes.ValidationError => CharacterCreateResult.InvalidCharacterName,
							_ => CharacterCreateResult.Error,
						};
						if (clientResult == CharacterCreateResult.Error)
						{
							// The name answers are the player's to fix; anything else is a fault
							// the operator has to see, including a success that minted no ID.
							await Log.Error("CharacterCreateSystem", $"Failed to create character '{msg.CharacterName}' for account '{accountName}': [{createResult.ErrorCode}] {createResult.ErrorMessage} (ID={createResult.Data})");
						}
						TryEnqueueMainThread(() =>
						{
							if (conn != null && conn.IsUsable && conn.Id == connId)
							{
								Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
								{
									Result = clientResult,
								}, Channel.Reliable);
							}
						});
						return;
					}

					long characterID = createResult.Data;

					// Build sub-entity DTOs with the real character ID from precomputed payloads.
					Dictionary<int, CharacterAttributeData> initialAttributes = BuildStartingAttributes(characterID, preparedAttributes);
					List<CharacterAbilityData> abilities = BuildStartingAbilities(characterID, preparedAbilities);
					List<CharacterItemData> inventoryItems = BuildStartingItems(characterID, preparedInventory);
					List<CharacterItemData> equipment = BuildStartingEquipment(characterID, preparedEquipment);

					// --- Persist all sub-entities within the same transaction ---

					foreach (KeyValuePair<CharacterCreationContributor, object> contribution in contributions)
					{
						/* Must land in full, like every row below: these are being created for the first time. */
						if (!await contribution.Key.PersistAsync(services, characterID, contribution.Value))
						{
							await Log.Warning("CharacterCreateSystem", $"Starting {contribution.Key.Name} did not land for character {characterID}; the creation is refused.");
							TryEnqueueMainThread(() =>
							{
								if (conn != null && conn.IsUsable && conn.Id == connId)
								{
									Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
									{
										Result = CharacterCreateResult.Error,
									}, Channel.Reliable);
								}
							});
							return;
						}
					}
					if (abilities.Count > 0)
					{
						/* Must land in full. These rows are being created for the first time, so
						 * nothing newer can exist to supersede them — a short write means rows
						 * were dropped, and a character handed to the player missing part of its
						 * starting abilities is worse than a failed creation they can retry. */
						if (!await BulkWriteReporting.RequireCompleteAsync(
								"CharacterCreateSystem", "Starting abilities", await abilityService.PersistAsync(abilities), $"character {characterID}"))
						{
							TryEnqueueMainThread(() =>
							{
								if (conn != null && conn.IsUsable && conn.Id == connId)
								{
									Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
									{
										Result = CharacterCreateResult.Error,
									}, Channel.Reliable);
								}
							});
							return;
						}
					}
					if (inventoryItems.Count > 0)
					{
						/* Must land in full. These rows are being created for the first time, so
						 * nothing newer can exist to supersede them — a short write means rows
						 * were dropped, and a character handed to the player missing part of its
						 * starting inventory is worse than a failed creation they can retry. */
						if (!await BulkWriteReporting.RequireCompleteAsync(
								"CharacterCreateSystem", "Starting inventory", await itemService.PersistAsync(inventoryItems), $"character {characterID}"))
						{
							TryEnqueueMainThread(() =>
							{
								if (conn != null && conn.IsUsable && conn.Id == connId)
								{
									Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
									{
										Result = CharacterCreateResult.Error,
									}, Channel.Reliable);
								}
							});
							return;
						}
					}
					if (equipment.Count > 0)
					{
						/* Must land in full. These rows are being created for the first time, so
						 * nothing newer can exist to supersede them — a short write means rows
						 * were dropped, and a character handed to the player missing part of its
						 * starting equipment is worse than a failed creation they can retry. */
						if (!await BulkWriteReporting.RequireCompleteAsync(
								"CharacterCreateSystem", "Starting equipment", await itemService.PersistAsync(equipment), $"character {characterID}"))
						{
							TryEnqueueMainThread(() =>
							{
								if (conn != null && conn.IsUsable && conn.Id == connId)
								{
									Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
									{
										Result = CharacterCreateResult.Error,
									}, Channel.Reliable);
								}
							});
							return;
						}
					}
					if (initialAttributes.Count > 0)
					{
						/* Must land in full. These rows are being created for the first time, so
						 * nothing newer can exist to supersede them — a short write means rows
						 * were dropped, and a character handed to the player missing part of its
						 * starting attributes is worse than a failed creation they can retry. */
						if (!await BulkWriteReporting.RequireCompleteAsync(
								"CharacterCreateSystem", "Starting attributes", await attributeService.PersistAsync(initialAttributes.Values), $"character {characterID}"))
						{
							TryEnqueueMainThread(() =>
							{
								if (conn != null && conn.IsUsable && conn.Id == connId)
								{
									Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
									{
										Result = CharacterCreateResult.Error,
									}, Channel.Reliable);
								}
							});
							return;
						}
					}

					// All writes succeeded — commit the transaction
					DatabaseResult commitResult = await uow.CommitAsync();
					if (!commitResult.IsSuccess)
					{
						await Log.Error("CharacterCreateSystem", $"Failed to commit unit of work: [{commitResult.ErrorCode}] {commitResult.ErrorMessage}");
						TryEnqueueMainThread(() =>
						{
							if (conn != null && conn.IsUsable && conn.Id == connId)
							{
								Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
								{
									Result = CharacterCreateResult.Error,
								}, Channel.Reliable);
							}
						});
						return;
					}
				}

				// Marshal success response back to main thread
				TryEnqueueMainThread(() =>
				{
					if (conn != null && conn.IsUsable && conn.Id == connId)
					{
						Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
						{
							Result = CharacterCreateResult.Success,
						}, Channel.Reliable);

						Server.NetworkWrapper.Broadcast(conn, msg, Channel.Reliable);
					}
				});
			}
			catch (Exception ex)
			{
				await Log.Error("CharacterCreateSystem", $"ProcessCharacterCreateAsync failed: {ex}");
				TryEnqueueMainThread(() =>
				{
					if (conn != null && conn.IsUsable && conn.Id == connId)
					{
						Server.NetworkWrapper.Broadcast(conn, new CharacterCreateResultBroadcast()
						{
							Result = CharacterCreateResult.Error,
						}, Channel.Reliable);
					}
				});
			}
			finally
			{
				EndCreateRequest(connId);
			}
		}

		/// <summary>
		/// Builds CPU-only prepared attribute entries from immutable templates.
		/// </summary>
		private List<PreparedAttributeEntry> BuildStartingAttributeEntries(RaceTemplate raceTemplate)
		{
			var attributes = new List<PreparedAttributeEntry>();
			if (raceTemplate?.InitialAttributes?.Attributes != null)
			{
				foreach (CharacterAttributeTemplate template in raceTemplate.InitialAttributes.Attributes)
				{
					attributes.Add(new PreparedAttributeEntry(template.ID, template.InitialValue, template.IsResourceAttribute));
				}
			}

			/* After the race's entries: rows are keyed by template, so this one wins over a race that also lists the
			 * currency attribute at its InitialValue. */
			if (startingCurrencyTemplate != null && startingCurrencyAmount > 0)
			{
				attributes.Add(new PreparedAttributeEntry(startingCurrencyTemplate.ID, startingCurrencyAmount, startingCurrencyTemplate.IsResourceAttribute));
			}

			return attributes;
		}

		/// <summary>
		/// Builds CPU-only prepared ability entries from immutable templates.
		/// </summary>
		/// <summary>True when this ability has already been prepared for the character.</summary>
		/// <remarks>
		/// Starting abilities come from two places — the global list on this system, and the race
		/// template — and nothing stops an ability appearing in both. Knowing an ability is a fact,
		/// not a quantity, so the same ability twice is one ability, not two.
		///
		/// Without this the batch carries two rows with the same key. The service filters the
		/// collision, the write reports 1/2 applied, and because these are newly created rows
		/// nothing can legitimately supersede them — so the incomplete write is treated as failure
		/// and the whole character creation rolls back. The player is told creation failed; the
		/// server log names the ability count and not the duplicate.
		///
		/// Deliberately NOT applied to starting inventory: two of the same potion is a legitimate
		/// request, and those rows are keyed by slot rather than by template.
		/// </remarks>
		private static bool AlreadyPrepared(List<PreparedAbilityEntry> abilities, int templateID)
		{
			for (int i = 0; i < abilities.Count; ++i)
			{
				if (abilities[i].TemplateID == templateID)
				{
					return true;
				}
			}

			return false;
		}

		private void BuildStartingAbilityEntries(List<CachedScriptableObject> startingAbilities, List<PreparedAbilityEntry> abilities)
		{
			if (startingAbilities == null)
			{
				return;
			}

			// The race's starting abilities are the Abilities module's templates, read through IAbilityTemplateInfo.
			foreach (CachedScriptableObject entry in startingAbilities)
			{
				if (!(entry is IAbilityTemplateInfo startingAbility) || AlreadyPrepared(abilities, startingAbility.ID))
				{
					continue;
				}

				abilities.Add(new PreparedAbilityEntry(startingAbility.ID, startingAbility.GetAllAbilityEventIDs()));
			}
		}

		/// <summary>
		/// Builds CPU-only prepared ability entries from template IDs.
		/// </summary>
		private void BuildStartingAbilityEntries(List<int> templateIDs, List<PreparedAbilityEntry> abilities)
		{
			if (templateIDs == null)
			{
				return;
			}

			foreach (int id in templateIDs)
			{
				if (CachedScriptableObject.TryGetByID(id, out CachedScriptableObject entry) &&
					entry is IAbilityTemplateInfo startingAbility && !AlreadyPrepared(abilities, startingAbility.ID))
				{
					abilities.Add(new PreparedAbilityEntry(startingAbility.ID, startingAbility.GetAllAbilityEventIDs()));
				}
			}
		}

		/// <summary>
		/// Builds CPU-only prepared inventory entries from immutable templates.
		/// </summary>
		private void BuildStartingInventoryEntries(List<BaseItemTemplate> startingItems, List<PreparedInventoryEntry> items)
		{
			if (startingItems == null)
			{
				return;
			}

			int slotOffset = items.Count;
			for (int i = 0; i < startingItems.Count; ++i)
			{
				BaseItemTemplate itemTemplate = startingItems[i];
				items.Add(new PreparedInventoryEntry(itemTemplate.ID, slotOffset + i));
			}
		}

		/// <summary>
		/// Builds CPU-only prepared inventory entries from template IDs.
		/// </summary>
		private void BuildStartingInventoryEntries(List<int> templateIDs, List<PreparedInventoryEntry> items)
		{
			if (templateIDs == null)
			{
				return;
			}

			int slotOffset = items.Count;
			for (int i = 0; i < templateIDs.Count; ++i)
			{
				BaseItemTemplate itemTemplate = BaseItemTemplate.Get<BaseItemTemplate>(templateIDs[i]);
				if (itemTemplate != null)
				{
					items.Add(new PreparedInventoryEntry(itemTemplate.ID, slotOffset + i));
				}
			}
		}

		/// <summary>
		/// Builds CPU-only prepared equipment entries from immutable templates.
		/// Item seed generation occurs before opening the DB transaction.
		/// </summary>
		private void BuildStartingEquipmentEntries(List<EquippableItemTemplate> startingEquipment, List<PreparedEquipmentEntry> equipment)
		{
			if (startingEquipment == null)
			{
				return;
			}

			for (int i = 0; i < startingEquipment.Count; ++i)
			{
				EquippableItemTemplate itemTemplate = startingEquipment[i];
				if (itemTemplate == null || IsSlotTaken(equipment, itemTemplate.Slot))
				{
					continue;
				}

				ItemGenerator itemGenerator = new ItemGenerator();
				itemGenerator.Generate(1, itemTemplate);

				equipment.Add(new PreparedEquipmentEntry(itemTemplate.ID, (int)itemTemplate.Slot, itemGenerator.Seed));
			}
		}

		/// <summary>Whether one of the prepared items is already worn in <paramref name="slot"/>.</summary>
		private static bool IsSlotTaken(List<PreparedEquipmentEntry> equipment, ItemSlot slot)
		{
			for (int i = 0; i < equipment.Count; ++i)
			{
				if (equipment[i].Slot == (int)slot)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Builds CPU-only prepared equipment entries from template IDs.
		/// Item seed generation occurs before opening the DB transaction.
		/// </summary>
		private void BuildStartingEquipmentEntries(List<int> templateIDs, List<PreparedEquipmentEntry> equipment)
		{
			if (templateIDs == null)
			{
				return;
			}

			for (int i = 0; i < templateIDs.Count; ++i)
			{
				EquippableItemTemplate itemTemplate = EquippableItemTemplate.Get<EquippableItemTemplate>(templateIDs[i]);
				if (itemTemplate != null && !IsSlotTaken(equipment, itemTemplate.Slot))
				{
					ItemGenerator itemGenerator = new ItemGenerator();
					itemGenerator.Generate(1, itemTemplate);

					equipment.Add(new PreparedEquipmentEntry(itemTemplate.ID, (int)itemTemplate.Slot, itemGenerator.Seed));
				}
			}
		}

		/// <summary>
		/// Builds starting attribute DTOs using prepared template data and a concrete character ID.
		/// </summary>
		private Dictionary<int, CharacterAttributeData> BuildStartingAttributes(long characterID, List<PreparedAttributeEntry> preparedAttributes)
		{
			Dictionary<int, CharacterAttributeData> attributes = new Dictionary<int, CharacterAttributeData>(preparedAttributes?.Count ?? 0);
			if (preparedAttributes == null)
			{
				return attributes;
			}

			for (int i = 0; i < preparedAttributes.Count; ++i)
			{
				PreparedAttributeEntry prepared = preparedAttributes[i];
				attributes[prepared.TemplateID] = new CharacterAttributeData(
					id: 0,
					version: 1,
					characterID: characterID,
					templateID: prepared.TemplateID,
					value: prepared.Value,
					currentValue: prepared.IsResourceAttribute ? prepared.Value : 0.0f
				);
			}

			return attributes;
		}

		/// <summary>
		/// Builds starting ability data for a newly created character from prepared entries.
		/// </summary>
		/// <param name="characterID">ID of the character to add abilities to.</param>
		/// <param name="preparedAbilities">Prepared ability entries.</param>
		private List<CharacterAbilityData> BuildStartingAbilities(long characterID, List<PreparedAbilityEntry> preparedAbilities)
		{
			var abilities = new List<CharacterAbilityData>(preparedAbilities?.Count ?? 0);
			if (preparedAbilities == null)
			{
				return abilities;
			}

			for (int i = 0; i < preparedAbilities.Count; ++i)
			{
				PreparedAbilityEntry startingAbility = preparedAbilities[i];
				abilities.Add(new CharacterAbilityData(
					id: 0,
					version: 1,
					characterID: characterID,
					templateID: startingAbility.TemplateID,
					abilityEvents: startingAbility.AbilityEvents,
					cooldown: 0f
				));
			}

			return abilities;
		}

		/// <summary>
		/// Builds starting inventory item data for a newly created character from prepared entries.
		/// </summary>
		/// <param name="characterID">ID of the character to add items to.</param>
		/// <param name="preparedItems">Prepared inventory entries.</param>
		private List<CharacterItemData> BuildStartingItems(long characterID, List<PreparedInventoryEntry> preparedItems)
		{
			var items = new List<CharacterItemData>(preparedItems?.Count ?? 0);
			if (preparedItems == null)
			{
				return items;
			}

			for (int i = 0; i < preparedItems.Count; ++i)
			{
				PreparedInventoryEntry itemTemplate = preparedItems[i];
				items.Add(new CharacterItemData(
					// The database issues the identity; these rows are the character's first write.
					id: 0,
					version: 1,
					characterID: characterID,
					container: ItemContainerType.Inventory,
					templateID: itemTemplate.TemplateID,
					slot: itemTemplate.Slot,
					seed: 0,
					amount: 1,
					dye: ItemDye.None
				));
			}

			return items;
		}

		/// <summary>
		/// Builds starting equipment data for a newly created character from prepared entries.
		/// Equipment attribute bonuses are not baked into base attribute values;
		/// they are applied at runtime via Equip() on character load.
		/// </summary>
		/// <param name="characterID">ID of the character to add equipment to.</param>
		/// <param name="preparedEquipment">Prepared equipment entries.</param>
		private List<CharacterItemData> BuildStartingEquipment(long characterID, List<PreparedEquipmentEntry> preparedEquipment)
		{
			var equipment = new List<CharacterItemData>(preparedEquipment?.Count ?? 0);
			if (preparedEquipment == null)
			{
				return equipment;
			}

			for (int i = 0; i < preparedEquipment.Count; ++i)
			{
				PreparedEquipmentEntry itemTemplate = preparedEquipment[i];
				equipment.Add(new CharacterItemData(
					id: 0,
					version: 1,
					characterID: characterID,
					container: ItemContainerType.Equipment,
					templateID: itemTemplate.TemplateID,
					slot: itemTemplate.Slot,
					seed: itemTemplate.Seed,
					// 1, like the starting inventory rows: Item.Initialize skips the stack component
					// for amount 0, so a stackable starting item would have loaded unstacked.
					amount: 1,
					dye: ItemDye.None
				));
			}

			return equipment;
		}

		/// <summary>
		/// Drains the main-thread response queue each frame.
		/// All network operations from async workers are marshalled through this queue
		/// to ensure they execute on the main Unity thread.
		/// </summary>
		/// <param name="deltaTime">Time elapsed since last frame.</param>
		protected override void OnUpdate(float deltaTime)
		{
			DrainMainThreadQueue(drainAll: false);
		}

		/// <summary>
		/// Drains the main-thread queue via the base class generic helper.
		/// </summary>
		private void DrainMainThreadQueue(bool drainAll)
		{
			DrainMainThreadQueue<ICharacterCreateSystemMainThreadQueueData>(maxMainThreadResponsesPerFrame, drainAll);
		}

		/// <summary>
		/// Thread-safe enqueue of an action to be executed on the main Unity thread
		/// via the base class generic helper.
		/// </summary>
		/// <param name="action">The action to execute on the main thread.</param>
		private bool TryEnqueueMainThread(Action action)
		{
			return TryEnqueueMainThread<ICharacterCreateSystemMainThreadQueueData>(action);
		}

		/// <summary>
		/// Attempts to mark a create request as in-flight for the connection.
		/// </summary>
		/// <param name="conn">Requesting connection.</param>
		/// <returns><c>true</c> if the in-flight slot was acquired; otherwise <c>false</c>.</returns>
		private bool TryBeginCreateRequest(Connection conn)
		{
			if (conn == null)
			{
				return false;
			}

			if (!Server.DataContainerRegistry.TryGet<CharacterCreateSystemRuntimeData>(out var runtimeData))
			{
				return false;
			}

			// Debounce — reject if cooldown hasn't elapsed since the last completed request.
			double now = MonotonicClock.NowSeconds;
			if (runtimeData.NextAllowedCreateSecondsByClientId.TryGetValue(conn.Id, out double nextAllowed) && now < nextAllowed)
			{
				return false;
			}

			return runtimeData.InFlightRequests.TryAdd(conn.Id, 0);
		}

		/// <summary>
		/// Releases the in-flight create request slot for a connection.
		/// </summary>
		/// <param name="connId">Id of the connection to release, as it was when the request began.</param>
		private void EndCreateRequest(uint connId)
		{
			if (Server.DataContainerRegistry.TryGet<CharacterCreateSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightRequests.TryRemove(connId, out _);
				runtimeData.NextAllowedCreateSecondsByClientId[connId] = MonotonicClock.NowSeconds + createRequestCooldownMilliseconds / 1000.0;
			}
		}

		/// <summary>
		/// Releases per-connection in-flight create state when a client disconnects.
		/// </summary>
		protected override void OnRemoteConnectionStopped(Connection conn)
		{
			if (Server.DataContainerRegistry.TryGet<CharacterCreateSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightRequests.TryRemove(conn.Id, out _);
				runtimeData.NextAllowedCreateSecondsByClientId.TryRemove(conn.Id, out _);
			}
		}

		/// <summary>
		/// Prepared immutable attribute payload row for deferred persistence.
		/// </summary>
		private readonly struct PreparedAttributeEntry
		{
			/// <summary>The character attribute template ID.</summary>
			public readonly int TemplateID;
			/// <summary>The initial value for this attribute.</summary>
			public readonly int Value;
			/// <summary>Whether this attribute is a resource attribute (e.g. health, mana).</summary>
			public readonly bool IsResourceAttribute;

			/// <summary>
			/// Initializes a new attribute entry with the given settings.
			/// </summary>
			/// <param name="templateID">The character attribute template ID.</param>
			/// <param name="value">The initial value for this attribute.</param>
			/// <param name="isResourceAttribute">Whether this attribute is a resource attribute.</param>
			public PreparedAttributeEntry(int templateID, int value, bool isResourceAttribute)
			{
				TemplateID = templateID;
				Value = value;
				IsResourceAttribute = isResourceAttribute;
			}
		}

		/// <summary>
		/// Prepared immutable ability payload row for deferred persistence.
		/// </summary>
		private readonly struct PreparedAbilityEntry
		{
			/// <summary>The ability template ID.</summary>
			public readonly int TemplateID;
			/// <summary>The list of ability event IDs for this ability.</summary>
			public readonly List<int> AbilityEvents;

			/// <summary>
			/// Initializes a new ability entry with the given template and events.
			/// </summary>
			/// <param name="templateID">The ability template ID.</param>
			/// <param name="abilityEvents">The list of ability event IDs.</param>
			public PreparedAbilityEntry(int templateID, List<int> abilityEvents)
			{
				TemplateID = templateID;
				AbilityEvents = abilityEvents;
			}
		}

		/// <summary>
		/// Prepared immutable inventory payload row for deferred persistence.
		/// </summary>
		private readonly struct PreparedInventoryEntry
		{
			/// <summary>The item template ID.</summary>
			public readonly int TemplateID;
			/// <summary>The inventory slot index for this item.</summary>
			public readonly int Slot;

			/// <summary>
			/// Initializes a new inventory entry with the given template and slot.
			/// </summary>
			/// <param name="templateID">The item template ID.</param>
			/// <param name="slot">The inventory slot index.</param>
			public PreparedInventoryEntry(int templateID, int slot)
			{
				TemplateID = templateID;
				Slot = slot;
			}
		}

		/// <summary>
		/// Prepared immutable spawn position data extracted on the main thread
		/// so the async worker never touches Unity ScriptableObject types.
		/// </summary>
		private readonly struct PreparedSpawnDetails
		{
			/// <summary>The scene name to place the character in.</summary>
			public readonly string SceneName;
			/// <summary>Spawn position X.</summary>
			public readonly float PosX;
			/// <summary>Spawn position Y.</summary>
			public readonly float PosY;
			/// <summary>Spawn position Z.</summary>
			public readonly float PosZ;
			/// <summary>Spawn rotation X.</summary>
			public readonly float RotX;
			/// <summary>Spawn rotation Y.</summary>
			public readonly float RotY;
			/// <summary>Spawn rotation Z.</summary>
			public readonly float RotZ;
			/// <summary>Spawn rotation W.</summary>
			public readonly float RotW;

			/// <summary>
			/// Initializes a new spawn details entry with position and rotation data.
			/// </summary>
			public PreparedSpawnDetails(string sceneName, float posX, float posY, float posZ,
				float rotX, float rotY, float rotZ, float rotW)
			{
				SceneName = sceneName;
				PosX = posX; PosY = posY; PosZ = posZ;
				RotX = rotX; RotY = rotY; RotZ = rotZ; RotW = rotW;
			}
		}

		/// <summary>
		/// Prepared immutable equipment payload row for deferred persistence.
		/// </summary>
		private readonly struct PreparedEquipmentEntry
		{
			/// <summary>The equipment item template ID.</summary>
			public readonly int TemplateID;
			/// <summary>The equipment slot this item occupies.</summary>
			public readonly int Slot;
			/// <summary>The random seed used for item generation.</summary>
			public readonly int Seed;

			/// <summary>
			/// Initializes a new equipment entry with the given template, slot, and seed.
			/// </summary>
			/// <param name="templateID">The equipment item template ID.</param>
			/// <param name="slot">The equipment slot index.</param>
			/// <param name="seed">The random seed for item generation.</param>
			public PreparedEquipmentEntry(int templateID, int slot, int seed)
			{
				TemplateID = templateID;
				Slot = slot;
				Seed = seed;
			}
		}
	}
}