using Nucleus.Connections;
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
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Server.Implementation.LoginServer
{
	/// <summary>
	/// Manages character selection, deletion, and listing for player accounts on the login server.
	/// Broadcast replies are marshalled back to the main thread via a thread-safe queue drained in OnLateUpdate.
	/// </summary>
	[CreateAssetMenu(fileName = "CharacterSelectSystem", menuName = "FishMMO/Server/LoginServer/Character Select System", order = 1)]
	[RequiresDataContainer(typeof(CharacterSelectSystemMainThreadQueueData))]
	[RequiresDataContainer(typeof(CharacterSelectSystemRuntimeData))]
	[RequiresDataContainer(typeof(AsyncWorkerData))]
	public class CharacterSelectSystem : ServerBehaviour, ICharacterSelectSystem
	{
		/// <summary>
		/// Maximum number of queued main-thread response actions processed per frame.
		/// This time-slices response dispatch to avoid frame spikes.
		/// </summary>
		[Header("Main Thread Dispatch")]
		[Tooltip("Max character-select responses drained from main-thread queue per frame")]
		[SerializeField] private int maxMainThreadResponsesPerFrame = 100;

		/// <summary>
		/// Minimum interval in milliseconds between successive character-select requests from the same connection.
		/// </summary>
		private const int RequestCooldownMilliseconds = 2000;

		/// <summary>
		/// If true, keeps deleted character data in the database for recovery or auditing.
		/// </summary>
		[SerializeField] private bool keepDeleteData = true;

		/// <summary>
		/// If true, keeps deleted character data in the database for recovery or auditing.
		/// </summary>
		public bool KeepDeleteData => keepDeleteData;

		/// <summary>
		/// Initializes the character select system, registering broadcast handlers for character list, delete, and select requests.
		/// </summary>
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				Log.Error("CharacterSelectSystem", "InitializeOnce: Server is null");
				return ServerComponentInitializationStatus.FailedToFindRequiredDependency;
			}

			// Verify required data containers
			if (!Server.DataContainerRegistry.TryGet<ICharacterSelectSystemMainThreadQueueData>(out _))
			{
				Log.Error("CharacterSelectSystem", "Failed to initialize: ICharacterSelectSystemMainThreadQueueData not found");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}

			if (!Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out _))
			{
				Log.Error("CharacterSelectSystem", "Failed to initialize: CharacterSelectSystemRuntimeData not found");
				return ServerComponentInitializationStatus.FailedToGetDataContainer;
			}

			// Network broadcasts
			Server.NetworkWrapper.RegisterBroadcast<CharacterRequestListBroadcast>(OnServerCharacterRequestListBroadcastReceived);
			Server.NetworkWrapper.RegisterBroadcast<CharacterDeleteBroadcast>(OnServerCharacterDeleteBroadcastReceived);
			Server.NetworkWrapper.RegisterBroadcast<CharacterSelectBroadcast>(OnServerCharacterSelectBroadcastReceived);
			SubscribeToConnectionEvents();

			maxMainThreadResponsesPerFrame = Mathf.Max(1, maxMainThreadResponsesPerFrame);

			Log.Debug("CharacterSelectSystem", "Initialized");
			return ServerComponentInitializationStatus.Initialized;
		}

		/// <summary>
		/// Cleans up the character select system, unregistering broadcast handlers for character list, delete, and select requests.
		/// Drains remaining main-thread responses so clients get their final messages.
		/// </summary>
		public override void OnDeinitialize()
		{
			if (Server == null)
			{
				Log.Error("CharacterSelectSystem", "OnDeinitialize: Server is null");
				return;
			}

			// Drain remaining responses so clients get their final messages.
			DrainMainThreadQueue(drainAll: true);
			if (Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightRequests.Clear();
			}

			// Network broadcasts
			Server.NetworkWrapper.UnregisterBroadcast<CharacterRequestListBroadcast>(OnServerCharacterRequestListBroadcastReceived);
			Server.NetworkWrapper.UnregisterBroadcast<CharacterDeleteBroadcast>(OnServerCharacterDeleteBroadcastReceived);
			Server.NetworkWrapper.UnregisterBroadcast<CharacterSelectBroadcast>(OnServerCharacterSelectBroadcastReceived);
			UnsubscribeFromConnectionEvents();
		}

		/// <summary>
		/// Handles broadcast to request the list of available characters for the account, queries the database and sends the list to the client.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="msg">CharacterRequestListBroadcast message.</param>
		/// <param name="channel">Network channel used for the broadcast.</param>
		private void OnServerCharacterRequestListBroadcastReceived(Connection conn, CharacterRequestListBroadcast msg, Channel channel)
		{
			if (!Server.AccountManager.GetAccountNameByConnection(conn, out string accountName))
				{
					// character is requesting character list before authentication completes, disconnect them...
					try
					{
						conn.Kick(0);
					}
					catch (Exception ex)
					{
						Log.Warning("CharacterSelectSystem", $"conn.Kick threw: {ex.Message}");
					}
				}
			else if (conn.IsUsable)
			{
				// Connections are pooled: a changed Id means this object now belongs to another client.
				uint connId = conn.Id;

				/* Every refusal answers. This used to be a bare `return`, and it is reached by the
				 * two most ordinary refusals there are: the 2000ms per-connection cooldown, and a
				 * request arriving while one is still in flight. The client sends this request one
				 * second after login success, at the exact moment the login panel hides itself, so
				 * a silent refusal left the player looking at an empty scene with no panel, no
				 * button and no error — the client had nothing armed that would ever notice. */
				if (!TryBeginListRequest(conn))
				{
					// Logged because it is otherwise invisible: the client shows "the server is
					// busy" and the server records nothing, so a stuck cooldown or a leaked
					// in-flight slot looks exactly like a client that never asked.
					Log.Debug("CharacterSelectSystem", $"Refused character list for '{accountName}': cooldown or request already in flight.");
					SendCharacterListResult(conn, connId, CharacterListResult.Busy);
					return;
				}

				if (!TryEnqueueAsyncWork(() => ProcessCharacterListRequestAsync(conn, connId, accountName)))
				{
					EndListRequest(connId);
					SendServerBusy(conn);
					SendCharacterListResult(conn, connId, CharacterListResult.Busy);
				}
			}
		}

		/// <summary>
		/// What <paramref name="characterID"/> is seen wearing (an appearance item in place of the equipped one), one entry per occupied equipment slot, for the
		/// character select preview. Null when it could not be read (no item service, or the fetch failed),
		/// which the client tells apart from an empty list: "not sent" rather than "wearing nothing".
		/// </summary>
		/// <remarks>
		/// One fetch per character. An account holds a handful, the list is asked for once per visit to
		/// character select, and a failure costs only the preview's clothes, never the list itself.
		/// </remarks>
		private static async Task<List<EquippedItemEntry>> FetchEquippedItemsAsync(ICharacterItemService itemService, long characterID)
		{
			if (itemService == null)
			{
				return null;
			}
			DatabaseResult<IReadOnlyList<CharacterItemData>> items = await itemService.FetchAsync(characterID);
			if (!items.IsSuccess || items.Data == null)
			{
				await Log.Warning("CharacterSelectSystem", $"Could not read character {characterID}'s equipment for the select preview: [{items.ErrorCode}] {items.ErrorMessage}");
				return null;
			}
			return SeenItems(items.Data);
		}

		/// <summary>One entry per slot a character is seen with something in: its appearance item, or else its equipped one.</summary>
		internal static List<EquippedItemEntry> SeenItems(IReadOnlyList<CharacterItemData> items)
		{
			var seen = new SortedDictionary<int, CharacterItemData>();
			foreach (CharacterItemData item in items)
			{
				if (item.TemplateID == 0)
				{
					continue;
				}
				if (item.Container == ItemContainerType.Appearance)
				{
					seen[item.Slot] = item;
				}
				else if (item.Container == ItemContainerType.Equipment)
				{
					seen.TryAdd(item.Slot, item);
				}
			}
			var entries = new List<EquippedItemEntry>(seen.Count);
			foreach (CharacterItemData item in seen.Values)
			{
				entries.Add(new EquippedItemEntry { Slot = (ItemSlot)item.Slot, TemplateID = item.TemplateID, Dye = item.Dye });
			}
			return entries;
		}

		/// <summary>
		/// Asynchronously fetches the character list from the database and sends it to the client.
		/// </summary>
		/// <param name="conn">Network connection of the requesting client.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request was queued.</param>
		/// <param name="accountName">Account name to fetch characters for.</param>
		private async Task ProcessCharacterListRequestAsync(Connection conn, uint connId, string accountName)
		{
			try
			{
				if (!TryGetDbService(out ICharacterService characterService))
				{
					await Log.Error("CharacterSelectSystem", "CharacterService unavailable for character list request.");
					FailCharacterListRequest(conn, connId);
					return;
				}

				DatabaseResult<IReadOnlyList<CharacterData>> dbResult = await characterService.FetchManyAsync(accountName);

				if (!dbResult.IsSuccess || dbResult.Data == null)
				{
					await Log.Error("CharacterSelectSystem", $"Failed to fetch character list for account '{accountName}': [{dbResult.ErrorCode}] {dbResult.ErrorMessage}");
					FailCharacterListRequest(conn, connId);
					return;
				}

				// Map database DTOs to network broadcast type
				TryGetDbService(out ICharacterItemService itemService);
				var characterList = new List<CharacterDetails>(dbResult.Data.Count);
				foreach (CharacterData data in dbResult.Data)
				{
					characterList.Add(new CharacterDetails()
					{
						CharacterName = data.Name,
						SceneName = data.SceneName,
						RaceTemplateID = data.RaceID,
						Gender = (CharacterGender)data.Gender,
						ModelIndex = data.ModelIndex,
						Features = new CharacterFeatures(data.FeaturesLow, data.FeaturesHigh),
						IsCombatLogged = data.Flags.IsFlagged(CharacterFlags.IsCombatLogged),
						EquippedItems = await FetchEquippedItemsAsync(itemService, data.ID),
					});
				}

				/* The success path used to say nothing at all, which made "the server sent no
				 * characters" and "the client dropped them" indistinguishable from the logs —
				 * and cost a long hunt through the wrong half of the system. */
				await Log.Debug("CharacterSelectSystem", $"Sending {characterList.Count} character(s) to account '{accountName}'.");

				// Marshal response back to main thread - Broadcast is not thread-safe
				TryEnqueueMainThread(() =>
				{
					if (conn != null && conn.IsUsable && conn.Id == connId)
					{
						Server.NetworkWrapper.Broadcast(conn, new CharacterListBroadcast()
						{
							Characters = characterList,
						}, Channel.Reliable);
					}
					else
					{
						Log.Debug("CharacterSelectSystem", $"Dropped character list for '{accountName}': connection is no longer active.");
					}
				});
			}
			catch (Exception ex)
			{
				await Log.Error("CharacterSelectSystem", $"Error processing character list request: {ex}");

				/* The catch-all answers too. Anything thrown between the service lookup and the
				 * enqueued broadcast above — a mapping fault on one row, a cancelled task during
				 * shutdown — used to be logged and swallowed, and the client was left waiting for
				 * a list that no longer had anything producing it. No exception detail goes on the
				 * wire; the result code says only that the list could not be produced. */
				FailCharacterListRequest(conn, connId);
			}
			finally
			{
				EndListRequest(connId);
			}
		}

		/// <summary>
		/// Handles broadcast to delete a character for the account, updates the database and notifies the client.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="msg">CharacterDeleteBroadcast message.</param>
		/// <param name="channel">Network channel used for the broadcast.</param>
		private void OnServerCharacterDeleteBroadcastReceived(Connection conn, CharacterDeleteBroadcast msg, Channel channel)
		{
			if (conn.IsUsable && Server.AccountManager.GetAccountNameByConnection(conn, out string accountName))
			{
				uint connId = conn.Id;

				// Account resolved successfully.
				// Process character select below.
				if (!TryBeginInFlightRequest(conn))
				{
					return;
				}

				if (!Authentication.IsAllowedCharacterName(msg.CharacterName))
				{
					EndInFlightRequest(connId);
					SendDeleteFailure(conn, connId);
					return;
				}

				if (!TryEnqueueAsyncWork(() => ProcessCharacterDeleteAsync(conn, connId, accountName, msg.CharacterName), conn.Id))
				{
					EndInFlightRequest(connId);
					SendDeleteFailure(conn, connId);
					Log.Warning("CharacterSelectSystem", $"Failed to enqueue character delete request for account '{accountName}'.");
				}
			}
		}

		/// <summary>
		/// Asynchronously deletes a character and all its sub-entity data from the database within
		/// a Unit of Work for atomicity, then notifies the client.
		/// </summary>
		/// <param name="conn">Network connection of the requesting client.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request was queued.</param>
		/// <param name="accountName">Account that owns the character.</param>
		/// <param name="characterName">Name of the character to delete.</param>
		private async Task ProcessCharacterDeleteAsync(Connection conn, uint connId, string accountName, string characterName)
		{
			try
			{
				if (!TryGetDbService(out ICharacterService characterService) ||
					!TryGetDbService(out IUnitOfWorkService unitOfWorkService) ||
					!TryGetDbService(out ICharacterAbilityService abilityService) ||
					!TryGetDbService(out ICharacterAchievementService achievementService) ||
					!TryGetDbService(out ICharacterAttributeService attributeService) ||
					!TryGetDbService(out ICharacterBuffService buffService) ||
					!TryGetDbService(out ICharacterFactionService factionService) ||
					!TryGetDbService(out ICharacterFriendService friendService) ||
					!TryGetDbService(out ICharacterHotkeyService hotkeyService) ||
					!TryGetDbService(out ICharacterItemService itemService) ||
					!TryGetDbService(out ICharacterKnownAbilityService knownAbilityService) ||
					!TryGetDbService(out ICharacterPetService petService) ||
					!TryGetDbService(out ICharacterPetAttributeService petAttributeService) ||
					!TryGetDbService(out ICharacterPetBuffService petBuffService) ||
					!TryGetDbService(out ICharacterWaypointService waypointService) ||
					!TryGetDbService(out ICharacterArchetypeService archetypeService))
				{
					await Log.Warning("CharacterSelectSystem", "One or more DB services unavailable for character delete.");
					SendDeleteFailure(conn, connId);
					return;
				}

				// --- Begin Unit of Work for atomic fetch + delete ---

				DatabaseResult<IUnitOfWork> uowResult = await unitOfWorkService.BeginAsync();
				if (!uowResult.IsSuccess)
				{
					await Log.Error("CharacterSelectSystem", $"Failed to begin unit of work for character delete: [{uowResult.ErrorCode}] {uowResult.ErrorMessage}");
					SendDeleteFailure(conn, connId);
					return;
				}

				await using (IUnitOfWork uow = uowResult.Data)
				{
					// Fetch character to get ID and version for the delete call
					DatabaseResult<CharacterData?> fetchResult = await characterService.FetchAsync(characterName);
					if (!fetchResult.IsSuccess || fetchResult.Data == null)
					{
						await Log.Warning("CharacterSelectSystem", $"Failed to fetch character '{characterName}' for deletion: [{fetchResult.ErrorCode}] {fetchResult.ErrorMessage}");
						SendDeleteFailure(conn, connId);
						return;
					}

					CharacterData character = fetchResult.Data.Value;

					// Verify ownership
					if (!string.Equals(character.Account, accountName, StringComparison.OrdinalIgnoreCase))
					{
						await Log.Warning("CharacterSelectSystem", $"Account '{accountName}' attempted to delete character '{characterName}' owned by '{character.Account}'.");
						SendDeleteFailure(conn, connId);
						return;
					}

					long characterId = character.ID;

					if (!KeepDeleteData)
					{
						// Use long.MaxValue to unconditionally pass the version guard on sub-entity deletes.
						// Sub-entity version streams are independent of the character version,
						// so we must guarantee all sub-entity rows are cleaned up regardless of their version.
						long deleteVersion = long.MaxValue;

						// Delete all sub-entity data before deleting the character row.
						// CharacterService.DeleteAsync already hard-deletes guild and party memberships,
						// so those are excluded here.
						// Log but do not abort on sub-entity delete failures — the character row
						// soft-delete is the critical operation; orphaned sub-entity rows are harmless.
						DatabaseResult r;
						r = await abilityService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete abilities for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await achievementService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete achievements for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await attributeService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete attributes for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await buffService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete buffs for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await factionService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete factions for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await friendService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete friends for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await hotkeyService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete hotkeys for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						// One statement for the inventory, the bank and the equipment: they share a
						// table now, so there is nothing left to sequence between them.
						r = await itemService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete items for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await knownAbilityService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete known abilities for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await petService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete pets for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await petAttributeService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete pet attributes for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						r = await petBuffService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete pet buffs for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						// Unversioned: the waypoint pages are a merge-only bitmask with no version stream.
						r = await waypointService.DeleteAsync(characterId);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete waypoints for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						// The travel spells' one marked location (issue #241). Optional: a build without the service keeps the row, which nothing reads.
						if (TryGetDbService(out ICharacterMarkService markService))
						{
							r = await markService.DeleteAsync(characterId);
							if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete the mark for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						}
						// The hired mercenary (the Mercenaries module); its gear went with the items above. Optional, as the mark is.
						if (TryGetDbService(out ICharacterMercenaryService mercenaryService))
						{
							r = await mercenaryService.DeleteAsync(characterId);
							if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete the mercenary for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						}
						// The tutorial's progress (the Tutorial module). Optional, as the mark is.
						if (TryGetDbService(out ICharacterTutorialService tutorialService))
						{
							r = await tutorialService.DeleteAsync(characterId);
							if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete the tutorial progress for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
						}
						r = await archetypeService.DeleteAsync(characterId, deleteVersion);
						if (!r.IsSuccess) await Log.Warning("CharacterSelectSystem", $"Failed to delete archetypes for character {characterId}: [{r.ErrorCode}] {r.ErrorMessage}");
					}

					// Soft-delete the character row (also hard-deletes guild/party memberships)
					DatabaseResult deleteResult = await characterService.DeleteAsync(characterId, character.Version + 1);
					if (!deleteResult.IsSuccess)
					{
						await Log.Error("CharacterSelectSystem", $"Failed to delete character '{characterName}': [{deleteResult.ErrorCode}] {deleteResult.ErrorMessage}");
						SendDeleteFailure(conn, connId);
						return;
					}

					// Commit the transaction — all sub-entity + character deletes are atomic
					DatabaseResult commitResult = await uow.CommitAsync();
					if (!commitResult.IsSuccess)
					{
						await Log.Error("CharacterSelectSystem", $"Failed to commit character delete: [{commitResult.ErrorCode}] {commitResult.ErrorMessage}");
						SendDeleteFailure(conn, connId);
						return;
					}
				}

				// Marshal response back to main thread - Broadcast is not thread-safe
				TryEnqueueMainThread(() =>
				{
					if (conn != null && conn.IsUsable && conn.Id == connId)
					{
						Server.NetworkWrapper.Broadcast(conn, new CharacterDeleteBroadcast()
						{
							CharacterName = characterName,
						}, Channel.Reliable);
					}
				});
			}
			catch (Exception ex)
			{
				await Log.Error("CharacterSelectSystem", $"Error processing character delete: {ex}");
				SendDeleteFailure(conn, connId);
			}
			finally
			{
				EndInFlightRequest(connId);
			}
		}

		/// <summary>
		/// Handles broadcast to select a character for the account, updates the database and sends the world server list to the client.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="msg">CharacterSelectBroadcast message.</param>
		/// <param name="channel">Network channel used for the broadcast.</param>
		private void OnServerCharacterSelectBroadcastReceived(Connection conn, CharacterSelectBroadcast msg, Channel channel)
		{
			if (!Server.AccountManager.GetAccountNameByConnection(conn, out string accountName))
			{
				DisconnectWithNotice(conn, DisconnectNoticeReason.ProtocolViolation, terminal: true);
				return;
			}
			if (conn.IsUsable)
			{
				uint connId = conn.Id;

				/* Answer even a refused request. The client disables its connect button and
				 * arms a reply deadline the moment it sends, and the per-connection cooldown
				 * here is two seconds — comfortably short enough for a player to hit after a
				 * refusal ("that character is still in the world") and pick another one. A
				 * silent return left that click unanswered, so the panel sat locked until the
				 * deadline expired and then told the player the server had not responded. */
				/* Both of these refusals were silent, and both reach the player as the same
				 * "Character selection failed. Please try again." — so from the outside a
				 * cooldown, a rejected name and a full work queue are indistinguishable, and
				 * the server records nothing to tell them apart. */
				if (!TryBeginInFlightRequest(conn))
				{
					Log.Warning("CharacterSelectSystem", $"Refused character select for '{accountName}' ('{msg.CharacterName}'): cooldown or request already in flight.");
					SendSelectFailure(conn, connId);
					return;
				}

				if (!Authentication.IsAllowedCharacterName(msg.CharacterName))
				{
					Log.Warning("CharacterSelectSystem", $"Refused character select for '{accountName}': name '{msg.CharacterName}' failed validation.");
					EndInFlightRequest(connId);
					SendSelectFailure(conn, connId);
					return;
				}

				if (!TryEnqueueAsyncWork(() => ProcessCharacterSelectAsync(conn, connId, accountName, msg.CharacterName), conn.Id))
				{
					EndInFlightRequest(connId);
					SendSelectFailure(conn, connId);
					Log.Warning("CharacterSelectSystem", $"Failed to enqueue character select request for account '{accountName}'.");
				}
			}
		}

		/// <summary>
		/// Asynchronously validates character selection within a Unit of Work for consistency,
		/// updates the database, and sends the world server list.
		/// </summary>
		/// <param name="conn">Network connection of the requesting client.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request was queued.</param>
		/// <param name="accountName">Account that owns the character.</param>
		/// <param name="characterName">Name of the character to select.</param>
		private async Task ProcessCharacterSelectAsync(Connection conn, uint connId, string accountName, string characterName)
		{
			try
			{
				if (!TryGetDbService(out ICharacterService characterService) ||
				!TryGetDbService(out IWorldServerService worldServerService) ||
				!TryGetDbService(out IUnitOfWorkService unitOfWorkService))
				{
					await Log.Warning("CharacterSelectSystem", "DB services unavailable for character select.");
					SendSelectFailure(conn, connId);
					return;
				}

				// --- Begin Unit of Work for atomic fetch + select ---

				DatabaseResult<IUnitOfWork> uowResult = await unitOfWorkService.BeginAsync();
				if (!uowResult.IsSuccess)
				{
					await Log.Error("CharacterSelectSystem", $"Failed to begin unit of work for character select: [{uowResult.ErrorCode}] {uowResult.ErrorMessage}");
					SendSelectFailure(conn, connId);
					return;
				}

				await using (IUnitOfWork uow = uowResult.Data)
				{
					// Verify character exists and belongs to this account
					DatabaseResult<CharacterData?> fetchResult = await characterService.FetchAsync(characterName);
					if (!fetchResult.IsSuccess)
					{
						/* A failed read, not an answer. FetchAsync reports a missing character as
						 * success with no data, so only that case below is the client asking for a
						 * character that is not there. Folding the two together disconnected a player
						 * as a terminal protocol violation — no reconnect — for a database hiccup. */
						await Log.Error("CharacterSelectSystem", $"Failed to fetch character '{characterName}' for selection: [{fetchResult.ErrorCode}] {fetchResult.ErrorMessage}");
						SendSelectFailure(conn, connId);
						return;
					}
					if (fetchResult.Data == null)
					{
						TryEnqueueMainThread(() =>
						{
							if (conn != null && conn.IsUsable && conn.Id == connId)
							{
								DisconnectWithNotice(conn, DisconnectNoticeReason.ProtocolViolation, terminal: true);
							}
						});
						return;
					}

					CharacterData character = fetchResult.Data.Value;
					if (!string.Equals(character.Account, accountName, StringComparison.OrdinalIgnoreCase))
					{
						TryEnqueueMainThread(() =>
						{
							if (conn != null && conn.IsUsable && conn.Id == connId)
							{
								DisconnectWithNotice(conn, DisconnectNoticeReason.ProtocolViolation, terminal: true);
							}
						});
						return;
					}

					/* A staff lock keeps this character out of the world while staff work on it.
					 *
					 * Checked here, at the one door every world entry passes through: a login token
					 * reaches a world server only with a selected character, and selection is this
					 * method. A character already in the world when the lock is placed is kicked by the
					 * panel, and this is what stops it walking straight back in. Fail closed, like the
					 * in-world read below — a lock that a database hiccup waves through is not a lock. */
					DatabaseResult<CharacterLockState> lockResult = await characterService.FetchLockAsync(character.ID);
					if (!lockResult.IsSuccess)
					{
						await Log.Error("CharacterSelectSystem",
							$"FetchLockAsync DB error for character '{characterName}': [{lockResult.ErrorCode}] {lockResult.ErrorMessage}. Refusing selection (fail-closed).");
						SendSelectFailure(conn, connId);
						return;
					}
					if (lockResult.Data.IsLocked(DateTime.UtcNow))
					{
						DateTime lockedUntil = lockResult.Data.LockedUntil.Value;
						string lockedName = character.Name;
						await Log.Info("CharacterSelectSystem",
							$"Account '{accountName}' tried to select '{characterName}', which is locked by staff until {lockedUntil:u}; refusing.");

						TryEnqueueMainThread(() =>
						{
							if (conn != null && conn.IsUsable && conn.Id == connId)
							{
								Server.NetworkWrapper.Broadcast(conn, new CharacterSelectResultBroadcast()
								{
									Result = CharacterSelectResult.CharacterLocked,
									CharacterName = lockedName,
									LockedUntilUtcTicks = lockedUntil.Ticks,
								}, Channel.Reliable);
							}
						});
						return;
					}

					/* Refuse to switch characters while one is still in the world.
					 *
					 * SetSelectedAsync below rewrites `selected` across the whole account, so
					 * without this an account with a character still held by a scene server —
					 * a live session mid-handover, or a combat-logout body running out its
					 * timer — could point `selected` at a different character and walk a second
					 * one into the world. The scene server would then be holding a claim for a
					 * character the account is no longer considered to be playing, and the
					 * lingering body's own save (which always writes selected = true) would
					 * race the new selection, leaving two rows claiming to be selected.
					 *
					 * Re-selecting the SAME character is allowed: that is exactly the path a
					 * player takes to rejoin the body they left behind. */
					DatabaseResult<CharacterData?> inWorldResult = await characterService.FetchInWorldCharacterAsync(accountName);
					if (!inWorldResult.IsSuccess)
					{
						/* Fail closed. This read is the only thing standing between a stale claim
						 * and a second character entering the world, so a failed read has to refuse
						 * the selection rather than fall through it. The player can retry. */
						await Log.Error("CharacterSelectSystem",
							$"FetchInWorldCharacterAsync DB error for account '{accountName}': [{inWorldResult.ErrorCode}] {inWorldResult.ErrorMessage}. Refusing selection (fail-closed).");
						SendSelectFailure(conn, connId);
						return;
					}
					if (inWorldResult.Data.HasValue &&
						inWorldResult.Data.Value.ID != character.ID)
					{
						CharacterData inWorld = inWorldResult.Data.Value;
						await Log.Warning("CharacterSelectSystem",
							$"Account '{accountName}' tried to select '{characterName}' while '{inWorld.Name}' is still in the world; refusing.");

						TryEnqueueMainThread(() =>
						{
							if (conn != null && conn.IsUsable && conn.Id == connId)
							{
								Server.NetworkWrapper.Broadcast(conn, new CharacterSelectResultBroadcast()
								{
									Result = CharacterSelectResult.OtherCharacterInWorld,
									CharacterName = inWorld.Name,
								}, Channel.Reliable);
							}
						});
						return;
					}

					// Set the character as selected
					DatabaseResult setSelectedResult = await characterService.SetSelectedAsync(accountName, character.ID);
					if (!setSelectedResult.IsSuccess)
					{
						await Log.Warning("CharacterSelectSystem", $"SetSelectedAsync failed for account '{accountName}': [{setSelectedResult.ErrorCode}] {setSelectedResult.ErrorMessage}");
						SendSelectFailure(conn, connId);
						return;
					}

					// Defense-in-depth validation: after selection, confirm this account resolves to the expected selected character.
					// SetSelectedAsync must remain account-scoped at the SQL layer (e.g., WHERE id = @id AND account = @account).
					DatabaseResult<CharacterData?> selectedResult = await characterService.FetchByAccountAsync(accountName, selected: true);
					if (!selectedResult.IsSuccess)
					{
						await Log.Error("CharacterSelectSystem", $"Character select verification read failed for account '{accountName}': [{selectedResult.ErrorCode}] {selectedResult.ErrorMessage}");
						SendSelectFailure(conn, connId);
						return;
					}
					if (selectedResult.Data == null ||
						!string.Equals(selectedResult.Data.Value.Name, characterName, StringComparison.OrdinalIgnoreCase))
					{
						await Log.Warning("CharacterSelectSystem", $"Character select ownership verification failed for account '{accountName}' and character '{characterName}'.");
						SendSelectFailure(conn, connId);
						return;
					}

					// Commit the transaction
					DatabaseResult commitResult = await uow.CommitAsync();
					if (!commitResult.IsSuccess)
					{
						await Log.Error("CharacterSelectSystem", $"Failed to commit character select: [{commitResult.ErrorCode}] {commitResult.ErrorMessage}");
						SendSelectFailure(conn, connId);
						return;
					}
				}

				// Fetch active world servers (independent read, outside the UoW)
				DatabaseResult<List<WorldServerData>> worldResult = await worldServerService.FetchActiveAsync();

				if (worldResult.IsSuccess && worldResult.Data != null)
				{
					List<WorldServerDetails> worldServerList = new List<WorldServerDetails>(worldResult.Data.Count);
					for (int i = 0; i < worldResult.Data.Count; i++)
					{
						WorldServerData data = worldResult.Data[i];
						worldServerList.Add(new WorldServerDetails()
						{
							Name = data.Name,
							Port = (ushort)data.Port,
							CharacterCount = data.CharacterCount,
							Locked = data.Locked,
						});
					}

					// Marshal response back to main thread - Broadcast is not thread-safe
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							/* Acknowledge the selection before the list it unlocks.
							 *
							 * The client arms a reply deadline when it sends the selection and
							 * only this message ends it — the server list is handled by a
							 * different panel entirely. Without the acknowledgement a perfectly
							 * successful selection left that deadline running, and half a minute
							 * later the character-select panel put itself back on screen over
							 * the server list (or over world entry) announcing that the server
							 * had not responded. */
							Server.NetworkWrapper.Broadcast(conn, new CharacterSelectResultBroadcast()
							{
								Result = CharacterSelectResult.Success,
								CharacterName = characterName,
							}, Channel.Reliable);

							Server.NetworkWrapper.Broadcast(conn, new ServerListBroadcast()
							{
								Servers = worldServerList,
							}, Channel.Reliable);
						}
					});
				}
				else
				{
					await Log.Warning("CharacterSelectSystem", $"Failed to fetch active world servers after character select: [{worldResult.ErrorCode}] {worldResult.ErrorMessage}");
					SendSelectFailure(conn, connId);
				}
			}
			catch (Exception ex)
			{
				await Log.Error("CharacterSelectSystem", $"Error processing character select: {ex}");

				// Answered like every other refusal of this request, for the reason given in
				// OnServerCharacterSelectBroadcastReceived: an unanswered selection leaves the
				// client's panel locked until its reply deadline runs out.
				SendSelectFailure(conn, connId);
			}
			finally
			{
				EndInFlightRequest(connId);
			}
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
		/// Drains the main-thread queue via the RuntimeDataContainer.
		/// </summary>
		private void DrainMainThreadQueue(bool drainAll)
		{
			DrainMainThreadQueue<ICharacterSelectSystemMainThreadQueueData>(maxMainThreadResponsesPerFrame, drainAll);
		}

		/// <summary>
		/// Thread-safe enqueue of an action to be executed on the main Unity thread
		/// via the RuntimeDataContainer.
		/// </summary>
		/// <param name="action">The action to execute on the main thread.</param>
		private bool TryEnqueueMainThread(Action action)
		{
			return TryEnqueueMainThread<ICharacterSelectSystemMainThreadQueueData>(action);
		}

		/// <summary>
		/// Attempts to acquire a per-connection in-flight request slot and enforces a cooldown between requests.
		/// </summary>
		/// <param name="conn">Requesting connection.</param>
		/// <returns><c>true</c> if the slot was acquired; otherwise <c>false</c>.</returns>
		private bool TryBeginInFlightRequest(Connection conn)
		{
			if (conn == null)
			{
				return false;
			}

			if (!Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out var runtimeData))
			{
				return false;
			}

			// Enforce per-connection cooldown
			double now = MonotonicClock.NowSeconds;
			if (runtimeData.NextAllowedRequestSeconds.TryGetValue(conn.Id, out double nextAllowed) &&
				now < nextAllowed)
			{
				return false;
			}

			return runtimeData.InFlightRequests.TryAdd(conn.Id, 0);
		}

		/// <summary>
		/// Releases the per-connection in-flight request slot and records the cooldown timestamp.
		/// </summary>
		/// <param name="connId">Id of the connection to release, as it was when the request began.</param>
		private void EndInFlightRequest(uint connId)
		{
			if (Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightRequests.TryRemove(connId, out _);
				runtimeData.NextAllowedRequestSeconds[connId] = MonotonicClock.NowSeconds + RequestCooldownMilliseconds / 1000.0;
			}
		}

		/// <summary>
		/// In-flight gate for character LIST requests, held separately from select/delete.
		/// </summary>
		/// <remarks>
		/// See <see cref="CharacterSelectSystemRuntimeData.InFlightListRequests"/> for why these
		/// cannot share one gate: the list is requested automatically on arrival, and the player
		/// clicks Play immediately afterwards, so a shared cooldown made selection fail for the
		/// two seconds when the player is most likely to attempt it.
		/// </remarks>
		/// <param name="conn">Connection making the request.</param>
		/// <returns>True when the request may proceed.</returns>
		private bool TryBeginListRequest(Connection conn)
		{
			if (conn == null)
			{
				return false;
			}

			if (!Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out var runtimeData))
			{
				return false;
			}

			double now = MonotonicClock.NowSeconds;
			if (runtimeData.NextAllowedListRequestSeconds.TryGetValue(conn.Id, out double nextAllowed) &&
				now < nextAllowed)
			{
				return false;
			}

			return runtimeData.InFlightListRequests.TryAdd(conn.Id, 0);
		}

		/// <summary>
		/// Releases the per-connection LIST request slot and records its cooldown timestamp.
		/// </summary>
		/// <param name="connId">Id of the connection to release, as it was when the request began.</param>
		private void EndListRequest(uint connId)
		{
			if (Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightListRequests.TryRemove(connId, out _);
				runtimeData.NextAllowedListRequestSeconds[connId] = MonotonicClock.NowSeconds + RequestCooldownMilliseconds / 1000.0;
			}
		}

		/// <summary>
		/// Releases per-connection in-flight request state when a client disconnects.
		/// </summary>
		protected override void OnRemoteConnectionStopped(Connection conn)
		{
			if (Server.DataContainerRegistry.TryGet<CharacterSelectSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.InFlightRequests.TryRemove(conn.Id, out _);
				runtimeData.NextAllowedRequestSeconds.TryRemove(conn.Id, out _);

				// The list gate is per-connection too, so it leaks the same way if not released.
				runtimeData.InFlightListRequests.TryRemove(conn.Id, out _);
				runtimeData.NextAllowedListRequestSeconds.TryRemove(conn.Id, out _);
			}
		}

		/// <summary>
		/// Tells the client its character selection did not go through, so it can hand the
		/// controls back and say why.
		/// </summary>
		/// <remarks>
		/// This used to send an empty <c>ServerListBroadcast</c> instead. That did unblock the
		/// client, but it unblocked the wrong panel: the server-select screen opened on top of
		/// the character list showing no servers, which reads as "there are no worlds" rather
		/// than "your selection failed", and left the character-select panel's own reply
		/// deadline armed underneath it. Answering on the channel the request was made on keeps
		/// the player on the screen they can act from.
		/// </remarks>
		/// <param name="conn">Network connection to notify.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request arrived.</param>
		private void SendSelectFailure(Connection conn, uint connId)
		{
			TryEnqueueMainThread(() =>
			{
				if (conn != null && conn.IsUsable && conn.Id == connId)
				{
					Server.NetworkWrapper.Broadcast(conn, new CharacterSelectResultBroadcast()
					{
						Result = CharacterSelectResult.Failed,
						CharacterName = string.Empty,
					}, Channel.Reliable);
				}
			});
		}

		/// <summary>
		/// Ends a character-list request that could not be answered, telling the client why.
		/// </summary>
		/// <remarks>
		/// This previously sent an empty <see cref="CharacterListBroadcast"/>. That did stop the
		/// client hanging, but an empty list is indistinguishable from "this account has no
		/// characters" — so a database that was unreachable, or a schema that had drifted from
		/// the entity model, reached the player as their characters having been deleted. The
		/// account with the missing characters is the one place the truth is least visible:
		/// nothing is logged client-side, because from the client's point of view the request
		/// succeeded.
		/// <para>
		/// Reporting a server error prevents the hang just as effectively and says something
		/// true. It is deliberately not terminal — a fetch can fail for reasons that clear on
		/// their own, such as a database restart or a transient connection fault, so the client
		/// is left free to retry.
		/// </para>
		/// </remarks>
		/// <param name="conn">Network connection whose request could not be answered.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request arrived.</param>
		private void FailCharacterListRequest(Connection conn, uint connId)
		{
			SendCharacterListResult(conn, connId, CharacterListResult.Failed);
		}

		/// <summary>
		/// Tells the client its character-list request will not be answered with a list, and why.
		/// </summary>
		/// <remarks>
		/// This replaced a <c>DisconnectWithNotice(conn, ServerError)</c>. Dropping the connection
		/// did end the wait, but it ended it in the worst available state: the disconnect defaults
		/// to <c>terminal: false</c>, and on the client every login panel had already hidden itself
		/// by that point, so a transient database fault took the player to a screen with nothing on
		/// it at all. Answering on the channel the request arrived on leaves the connection up and
		/// the player on a screen with a Retry button.
		/// <para>
		/// Nothing about the underlying failure goes on the wire — no exception text, no error
		/// code from the database. The result enum distinguishes only "busy, try again" from
		/// "could not be produced", which is all the client can usefully act on.
		/// </para>
		/// </remarks>
		/// <param name="conn">Network connection to answer.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request arrived.</param>
		/// <param name="result">Why the list could not be sent.</param>
		private void SendCharacterListResult(Connection conn, uint connId, CharacterListResult result)
		{
			if (!TryEnqueueMainThread(() =>
			{
				if (conn != null && conn.IsUsable && conn.Id == connId)
				{
					Server.NetworkWrapper.Broadcast(conn, new CharacterListResultBroadcast()
					{
						Result = result,
					}, Channel.Reliable);
				}
			}))
			{
				// The main-thread queue is itself at capacity. Nothing further can be sent this
				// frame; the client's own reply deadline is what covers this residual case.
				Log.Warning("CharacterSelectSystem", $"Could not queue a {result} character-list result for client {conn?.Id}.");
			}
		}

		/// <summary>
		/// Sends a delete-failure response to the client (empty character name).
		/// Prevents the client from remaining in an indeterminate state when deletion fails.
		/// </summary>
		/// <param name="conn">Network connection to notify.</param>
		/// <param name="connId">The Id <paramref name="conn"/> had when the request arrived.</param>
		private void SendDeleteFailure(Connection conn, uint connId)
		{
			TryEnqueueMainThread(() =>
			{
				if (conn != null && conn.IsUsable && conn.Id == connId)
				{
					Server.NetworkWrapper.Broadcast(conn, new CharacterDeleteBroadcast()
					{
						CharacterName = string.Empty,
					}, Channel.Reliable);
				}
			});
		}
	}
}