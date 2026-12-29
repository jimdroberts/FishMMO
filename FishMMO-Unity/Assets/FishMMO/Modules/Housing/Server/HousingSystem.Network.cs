using System.Collections.Generic;
using Nucleus.Connections;
using FishMMO.Server.Core;
using Nucleus.Transports;
using FishMMO.Database.Data;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The wire: turning what a client asks for into the server-side housing operations.
	/// </summary>
	/// <remarks>
	/// Every handler here does the same three things before anything else — find the character
	/// behind the connection, check they are in a state to act, and resolve the plot they named to a
	/// foundation this server actually has loaded. None of those may be taken on trust: a connection
	/// can name any plot ID it likes, including one on a scene server on the other side of the
	/// cluster.
	///
	/// <para>Plots are named by database identity rather than by network object, because a
	/// foundation is a scene object and scene object identifiers are handed out fresh on every load.
	/// One would name a different foundation after a restart — see <see cref="PlotIdentity"/>.</para>
	/// </remarks>
	public partial class HousingSystem
	{
		/// <summary>Ingress-guard operation codes for the housing broadcasts. Unique within this guard.</summary>
		private enum HousingOperation : byte
		{
			BeginBuilding = 1,
			EndBuilding = 2,
			FinishBuilding = 3,
			PlaceStructure = 4,
			RemoveStructure = 5,
			GrantAccess = 6,
			RevokeAccess = 7,
			VaultRequest = 8,
			VaultRetrieve = 9,
			VaultForfeit = 10,
			PlotInfo = 11,
			Claim = 12,
			Release = 13,
			AccessList = 14,
			PrepayRent = 15,
			PlotsForSale = 16,
			ReopenBuilding = 17,
			GateReturn = 18,
		}

		[Header("Request Protection")]
		[Tooltip("Minimum milliseconds between housing requests of one kind from one connection.")]
		[SerializeField] private int housingDebounceMilliseconds = 250;

		[Tooltip("Minimum milliseconds between ANY two housing requests from one connection.")]
		[SerializeField] private int housingGlobalRateMilliseconds = 50;

		/// <summary>
		/// Per-connection, per-operation debounce for the housing broadcasts.
		/// </summary>
		/// <remarks>
		/// These handlers had no rate limit at all: every message paid a linear plot scan on the
		/// main thread and most enqueued database work, so one client could fill the shared
		/// async worker — starving character saves and session releases for everyone — by
		/// holding a key down. The handlers are synchronous (their database work is enqueued,
		/// not awaited), so the in-flight marker is released immediately and only the debounce
		/// stamp does the work; a refused request does not extend the window.
		/// </remarks>
		private readonly IngressGuard housingIngressGuard = new IngressGuard();

		private bool TryDebounceHousingRequest(Connection conn, HousingOperation operation)
		{
			if (conn == null)
			{
				return false;
			}
			if (!housingIngressGuard.TryBegin(conn.Key(), (byte)operation, housingDebounceMilliseconds, out long guardKey, housingGlobalRateMilliseconds))
			{
				return false;
			}
			housingIngressGuard.End(guardKey);
			return true;
		}

		/// <summary>
		/// Limits the "too fast" answers themselves: one per kind of request in this many milliseconds.
		/// </summary>
		private const int TooFastAnswerMilliseconds = 1000;

		/// <summary>
		/// Per-connection, per-operation limit on the answers to refused requests, so that a client flooding the server is
		/// not sent a message for every one it sends.
		/// </summary>
		private readonly IngressGuard housingRefusalGuard = new IngressGuard();

		/// <summary>
		/// What every housing request goes through first: the rate limit, and finding a character that can act.
		/// </summary>
		/// <remarks>
		/// Both refusals are answered. A window that hears nothing cannot tell a refused request from a lost one, and leaves
		/// its button greyed out for good.
		/// </remarks>
		/// <param name="conn">Who asks.</param>
		/// <param name="operation">What for, for the rate limit.</param>
		/// <param name="plotID">The plot the request names, for the answer; zero for the vault.</param>
		/// <param name="player">The character behind the connection.</param>
		/// <param name="request">Which request this is, for the answer.</param>
		/// <param name="mustAct">False for the one thing a dead or travelling character may still do: let go.</param>
		/// <returns>False when the request was refused, and answered.</returns>
		private bool TryBeginHousingRequest(Connection conn, HousingOperation operation, long plotID, out IPlayerCharacter player, HousingRequest request = HousingRequest.Other, bool mustAct = true)
		{
			player = null;
			if (conn == null)
			{
				return false;
			}
			if (!TryDebounceHousingRequest(conn, operation))
			{
				if (housingRefusalGuard.TryBegin(conn.Key(), (byte)operation, TooFastAnswerMilliseconds, out long guardKey))
				{
					housingRefusalGuard.End(guardKey);
					SendHousingResult(conn, plotID, HousingResult.TooFast, request);
				}
				return false;
			}
			if (!(mustAct ? TryGetActingPlayer(conn, out player) : TryGetPlayer(conn, out player)))
			{
				SendHousingResult(conn, plotID, HousingResult.CannotAct, request);
				return false;
			}
			return true;
		}

		/// <summary>
		/// Registers the client-facing housing broadcasts.
		/// </summary>
		private void RegisterHousingBroadcasts()
		{
			if (Server?.NetworkWrapper == null)
			{
				return;
			}

			Server.NetworkWrapper.RegisterBroadcast<HousingBeginBuildingBroadcast>(OnServerHousingBeginBuilding);
			Server.NetworkWrapper.RegisterBroadcast<HousingEndBuildingBroadcast>(OnServerHousingEndBuilding);
			Server.NetworkWrapper.RegisterBroadcast<HousingFinishBuildingBroadcast>(OnServerHousingFinishBuilding);
			Server.NetworkWrapper.RegisterBroadcast<HousingReopenBuildingBroadcast>(OnServerHousingReopenBuilding);
			Server.NetworkWrapper.RegisterBroadcast<HousingPlaceStructureBroadcast>(OnServerHousingPlaceStructure);
			Server.NetworkWrapper.RegisterBroadcast<HousingRemoveStructureBroadcast>(OnServerHousingRemoveStructure);
			Server.NetworkWrapper.RegisterBroadcast<HousingGrantAccessBroadcast>(OnServerHousingGrantAccess);
			Server.NetworkWrapper.RegisterBroadcast<HousingRevokeAccessBroadcast>(OnServerHousingRevokeAccess);
			Server.NetworkWrapper.RegisterBroadcast<HousingVaultRequestBroadcast>(OnServerHousingVaultRequest);
			Server.NetworkWrapper.RegisterBroadcast<HousingVaultRetrieveBroadcast>(OnServerHousingVaultRetrieve);
			Server.NetworkWrapper.RegisterBroadcast<HousingVaultForfeitBroadcast>(OnServerHousingVaultForfeit);
			RegisterPanelBroadcasts();
			Server.NetworkWrapper.RegisterBroadcast<HousingAccessListRequestBroadcast>(OnServerHousingAccessListRequest);
			RegisterPlotMarkerBroadcasts();
		}

		/// <summary>
		/// Releases the client-facing housing broadcasts.
		/// </summary>
		/// <remarks>
		/// Unconditional, like the foundation unsubscribe. A handler left registered on a torn-down
		/// scene server goes on answering requests against state that is no longer being maintained.
		/// </remarks>
		private void UnregisterHousingBroadcasts()
		{
			if (Server?.NetworkWrapper == null)
			{
				return;
			}

			Server.NetworkWrapper.UnregisterBroadcast<HousingBeginBuildingBroadcast>(OnServerHousingBeginBuilding);
			Server.NetworkWrapper.UnregisterBroadcast<HousingEndBuildingBroadcast>(OnServerHousingEndBuilding);
			Server.NetworkWrapper.UnregisterBroadcast<HousingFinishBuildingBroadcast>(OnServerHousingFinishBuilding);
			Server.NetworkWrapper.UnregisterBroadcast<HousingReopenBuildingBroadcast>(OnServerHousingReopenBuilding);
			Server.NetworkWrapper.UnregisterBroadcast<HousingPlaceStructureBroadcast>(OnServerHousingPlaceStructure);
			Server.NetworkWrapper.UnregisterBroadcast<HousingRemoveStructureBroadcast>(OnServerHousingRemoveStructure);
			Server.NetworkWrapper.UnregisterBroadcast<HousingGrantAccessBroadcast>(OnServerHousingGrantAccess);
			Server.NetworkWrapper.UnregisterBroadcast<HousingRevokeAccessBroadcast>(OnServerHousingRevokeAccess);
			Server.NetworkWrapper.UnregisterBroadcast<HousingVaultRequestBroadcast>(OnServerHousingVaultRequest);
			Server.NetworkWrapper.UnregisterBroadcast<HousingVaultRetrieveBroadcast>(OnServerHousingVaultRetrieve);
			Server.NetworkWrapper.UnregisterBroadcast<HousingVaultForfeitBroadcast>(OnServerHousingVaultForfeit);
			UnregisterPanelBroadcasts();
			Server.NetworkWrapper.UnregisterBroadcast<HousingAccessListRequestBroadcast>(OnServerHousingAccessListRequest);
			UnregisterPlotMarkerBroadcasts();
		}

		/// <summary>
		/// Finds the character behind a connection, whatever it is doing.
		/// </summary>
		private static bool TryGetPlayer(Connection conn, out IPlayerCharacter player)
		{
			player = conn != null && conn.FirstObject() != null ? conn.FirstObject().GetComponent<IPlayerCharacter>() : null;
			return player != null;
		}

		/// <summary>
		/// Finds the character behind a connection, if it is in a state to act.
		/// </summary>
		/// <remarks>
		/// <c>CanAct</c> is what keeps housing requests from arriving from a corpse, a character
		/// mid-teleport, or one that is being handed to another scene server — the same gate every
		/// other player-initiated system uses.
		/// </remarks>
		private static bool TryGetActingPlayer(Connection conn, out IPlayerCharacter player)
		{
			if (!TryGetPlayer(conn, out player) || !CharacterStateValidation.CanAct(player))
			{
				player = null;
				return false;
			}

			return true;
		}

		/// <summary>
		/// Finds the housing part (<see cref="HousingController"/>) of the character behind a connection, whatever it is
		/// doing: the answer to a request it made is written there.
		/// </summary>
		private static bool TryGetHousingController(Connection conn, out HousingController housingController)
		{
			housingController = null;
			return TryGetPlayer(conn, out IPlayerCharacter player) && player.TryGet(out housingController);
		}

		/// <summary>
		/// Finds the copy of a plot that the requesting character is actually standing in.
		/// </summary>
		/// <param name="player">The requesting character.</param>
		/// <param name="plotID">The plot they named.</param>
		/// <param name="foundation">The foundation in their own scene, when there is one.</param>
		/// <remarks>
		/// Their scene, not any scene. Channels are several loaded copies of one plot and this server
		/// may hold more than one of them; acting on whichever turned up first would let a player in
		/// channel one open a build session that locks the plot for everybody in channel two while
		/// they are nowhere near it.
		///
		/// <para>This is also the check that stops a client naming a plot at random. A plot ID that
		/// resolves to nothing in the sender's own scene is one they cannot see, and every request
		/// here is about a foundation the player is supposed to be standing at.</para>
		/// </remarks>
		private static bool TryResolveRequestedPlot(IPlayerCharacter player, long plotID, out PlotFoundation foundation)
		{
			foundation = null;

			if (player == null || plotID <= 0)
			{
				return false;
			}

			Transform transform = player.Transform;
			if (transform == null)
			{
				return false;
			}

			foreach (PlotFoundation candidate in PlotFoundation.Registry.ForScene(transform.gameObject.scene.handle))
			{
				if (candidate != null && candidate.PlotID == plotID)
				{
					foundation = candidate;
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Tells one client how a request went.
		/// </summary>
		private void SendHousingResult(Connection conn, long plotID, HousingResult result, HousingRequest request = HousingRequest.Other)
		{
			if (conn == null || !conn.IsUsable || Server?.NetworkWrapper == null)
			{
				return;
			}

			Server.NetworkWrapper.Broadcast(conn, new HousingResultBroadcast
			{
				PlotID = plotID,
				Result = result,
				Request = request,
			}, Channel.Reliable);
		}

		/// <summary>
		/// Tells one client how a request went, from the worker.
		/// </summary>
		/// <remarks>
		/// For the answers that only exist once the database has replied. A request that fails there
		/// is answered like any other refusal; a client that hears nothing sends it again, and for a
		/// request that did half its work locally the second copy is the one that goes wrong.
		/// </remarks>
		private void SendHousingResultOnMainThread(Connection conn, long plotID, HousingResult result, HousingRequest request = HousingRequest.Other)
		{
			if (!TryEnqueueHousingMainThread(() => SendHousingResult(conn, plotID, result, request)))
			{
				Log.Warning("HousingSystem", $"Could not send the {result} answer for plot {plotID}.");
			}
		}

		/// <summary>
		/// Tells one client how a request went, unless <paramref name="conn"/> no longer has the Id
		/// <paramref name="connId"/> it had when the request arrived: connections are pooled, and a changed Id means
		/// the object now belongs to another client.
		/// </summary>
		private void SendHousingResult(Connection conn, uint connId, long plotID, HousingResult result, HousingRequest request = HousingRequest.Other)
		{
			if (conn == null || !conn.IsUsable || conn.Key() != connId)
			{
				return;
			}

			SendHousingResult(conn, plotID, result, request);
		}

		/// <summary>
		/// Tells one client how a request went, from the worker, unless <paramref name="conn"/> has since passed to
		/// another client; see <see cref="SendHousingResult(Connection, uint, long, HousingResult, HousingRequest)"/>.
		/// </summary>
		private void SendHousingResultOnMainThread(Connection conn, uint connId, long plotID, HousingResult result, HousingRequest request = HousingRequest.Other)
		{
			if (!TryEnqueueHousingMainThread(() => SendHousingResult(conn, connId, plotID, result, request)))
			{
				Log.Warning("HousingSystem", $"Could not send the {result} answer for plot {plotID}.");
			}
		}

		/// <summary>
		/// Opens a build session.
		/// </summary>
		private void OnServerHousingBeginBuilding(Connection conn, HousingBeginBuildingBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.BeginBuilding, msg.PlotID, out IPlayerCharacter player, HousingRequest.BeginBuilding))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled, HousingRequest.BeginBuilding);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot, HousingRequest.BeginBuilding);
				return;
			}

			SendHousingResult(conn, msg.PlotID, BeginBuilding(player, foundation), HousingRequest.BeginBuilding);
		}

		/// <summary>
		/// Closes a build session.
		/// </summary>
		private void OnServerHousingEndBuilding(Connection conn, HousingEndBuildingBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.EndBuilding, msg.PlotID, out IPlayerCharacter player, HousingRequest.EndBuilding, mustAct: false))
			{
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot, HousingRequest.EndBuilding);
				return;
			}

			/* A session that has already closed, on its own or because the owner took over, is as ended as one closed now: the
			 * window that asks is shutting, and has nothing to retry. */
			TryEndBuilding(player, foundation);
			SendHousingResult(conn, msg.PlotID, HousingResult.Success, HousingRequest.EndBuilding);
		}

		/// <summary>
		/// Declares a house finished.
		/// </summary>
		private void OnServerHousingFinishBuilding(Connection conn, HousingFinishBuildingBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.FinishBuilding, msg.PlotID, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot);
				return;
			}

			if (foundation.State != PlotState.Building)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.WrongState);
				return;
			}

			// Accepted requests are answered once the database has replied; see TryFinishBuilding.
			if (!TryFinishBuilding(conn, player, foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.NotTheOwner);
			}
		}

		/// <summary>
		/// Turns a finished house back into a building site.
		/// </summary>
		private void OnServerHousingReopenBuilding(Connection conn, HousingReopenBuildingBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.ReopenBuilding, msg.PlotID, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot);
				return;
			}

			if (foundation.State != PlotState.Occupied)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.WrongState);
				return;
			}

			// Accepted requests are answered once the database has replied; see TryReopenBuilding.
			if (!TryReopenBuilding(conn, player, foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.NotTheOwner);
			}
		}

		/// <summary>
		/// Places a structure.
		/// </summary>
		private void OnServerHousingPlaceStructure(Connection conn, HousingPlaceStructureBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.PlaceStructure, msg.PlotID, out IPlayerCharacter player, HousingRequest.PlaceStructure))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled, HousingRequest.PlaceStructure);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot, HousingRequest.PlaceStructure);
				return;
			}

			PlaceStructure(conn, player, foundation, msg);
		}

		/// <summary>
		/// Removes a structure.
		/// </summary>
		private void OnServerHousingRemoveStructure(Connection conn, HousingRemoveStructureBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.RemoveStructure, msg.PlotID, out IPlayerCharacter player, HousingRequest.RemoveStructure))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled, HousingRequest.RemoveStructure);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot, HousingRequest.RemoveStructure);
				return;
			}

			RemoveStructure(conn, player, foundation, msg.StructureID);
		}

		/// <summary>
		/// Grants somebody access.
		/// </summary>
		private void OnServerHousingGrantAccess(Connection conn, HousingGrantAccessBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.GrantAccess, msg.PlotID, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot);
				return;
			}

			/* Masked here, at the edge, before it reaches anything that reads it. The number came off
			 * the wire and may carry bits this build has no name for. */
			PlotPermission requested = PlotAccess.Sanitize(msg.Permissions);

			// Named rather than numbered: resolved off the main thread, then granted as if numbered.
			if (msg.CharacterID <= 0)
			{
				GrantAccessByName(conn, player, msg.PlotID, msg.CharacterName, requested);
				return;
			}

			// Accepted grants are answered, with the updated list, once the database has replied.
			if (!TryGrantAccess(conn, player, foundation, msg.CharacterID, requested))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.NotPermitted);
			}
		}

		/// <summary>
		/// Takes somebody's access away.
		/// </summary>
		private void OnServerHousingRevokeAccess(Connection conn, HousingRevokeAccessBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.RevokeAccess, msg.PlotID, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot);
				return;
			}

			/* An accepted revocation evicts at once and is answered once the database has replied;
			 * see TryRevokeAccess. */
			if (!TryRevokeAccess(conn, player, foundation, msg.CharacterID))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.NotPermitted);
			}
		}

		/// <summary>
		/// Sends a plot's guest list to somebody entitled to see it: writes it to their <see cref="HousingController"/>.
		/// </summary>
		/// <remarks>
		/// Entitlement is re-checked here rather than assumed from the caller. This is the one place
		/// housing sends a list of names, and the list belongs to the owner: anyone who cannot invite
		/// has no business reading who else has been invited.
		/// </remarks>
		private void SendAccessList(Connection conn, PlotFoundation foundation)
		{
			if (conn == null || !conn.IsUsable || foundation == null)
			{
				return;
			}

			if (!TryGetActingPlayer(conn, out IPlayerCharacter player))
			{
				return;
			}

			if (!foundation.PermissionsFor(player.ID, GuildIDOf(player)).HasFlag(PlotPermission.InviteFriends))
			{
				return;
			}

			IReadOnlyDictionary<long, PlotPermission> grants = foundation.AccessGrants;
			HousingAccessEntry[] entries = new HousingAccessEntry[grants.Count];

			int i = 0;
			var ids = new List<long>(grants.Count);
			foreach (KeyValuePair<long, PlotPermission> grant in grants)
			{
				entries[i++] = new HousingAccessEntry
				{
					CharacterID = grant.Key,
					Name = string.Empty,
					Permissions = (int)grant.Value,
				};
				ids.Add(grant.Key);
			}

			long plotID = foundation.PlotID;

			// Connections are pooled: a changed Id means this object now belongs to another client.
			uint connId = conn.Key();
			if (ids.Count == 0 || !TryEnqueueAsyncWork(() => SendAccessListWithNamesAsync(conn, connId, plotID, entries, ids), player.ID))
			{
				// Nobody to name, or the worker is full: the list goes out as it is rather than not at all.
				if (player.GameObject.TryGetComponent(out HousingController housingController))
				{
					housingController.SetAccessList(plotID, entries);
				}
			}
		}

		/// <summary>
		/// Names the guests (the window shows names, not IDs), then writes the list on the main thread.
		/// </summary>
		private async System.Threading.Tasks.Task SendAccessListWithNamesAsync(Connection conn, uint connId, long plotID, HousingAccessEntry[] entries, List<long> ids)
		{
			try
			{
				if (TryGetDbService(out FishMMO.Database.Npgsql.Services.Interfaces.ICharacterService characters))
				{
					FishMMO.Database.DatabaseResult<IReadOnlyList<CharacterNameData>> names = await characters.FetchNamesAsync(ids);
					if (names.IsSuccess && names.Data != null)
					{
						var byID = new Dictionary<long, string>(names.Data.Count);
						foreach (CharacterNameData name in names.Data)
						{
							byID[name.CharacterID] = name.Name;
						}
						for (int i = 0; i < entries.Length; i++)
						{
							if (byID.TryGetValue(entries[i].CharacterID, out string name))
							{
								entries[i].Name = name ?? string.Empty;
							}
						}
					}
				}
			}
			catch (System.Exception ex)
			{
				Log.Warning("HousingSystem", $"Plot {plotID}'s guest list was sent without names: {ex.Message}");
			}

			if (!TryEnqueueHousingMainThread(() =>
			{
				if (conn != null && conn.IsUsable && conn.Key() == connId && TryGetHousingController(conn, out HousingController housingController))
				{
					housingController.SetAccessList(plotID, entries);
				}
			}))
			{
				Log.Warning("HousingSystem", $"Could not send plot {plotID}'s guest list.");
			}
		}

		/// <summary>
		/// The guest list window asks for a plot's list.
		/// </summary>
		private void OnServerHousingAccessListRequest(Connection conn, HousingAccessListRequestBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.AccessList, msg.PlotID, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.Disabled);
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot);
				return;
			}
			if (!foundation.PermissionsFor(player.ID, GuildIDOf(player)).HasFlag(PlotPermission.InviteFriends))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.NotPermitted);
				return;
			}
			SendAccessList(conn, foundation);
		}

		/// <summary>
		/// Sends the sender their house vault.
		/// </summary>
		private void OnServerHousingVaultRequest(Connection conn, HousingVaultRequestBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.VaultRequest, 0, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, 0, HousingResult.Disabled);
				return;
			}

			uint connId = conn.Key();
			FetchVault(player,
				(entries, fees) =>
				{
					if (conn.IsUsable && conn.Key() == connId)
					{
						SendVault(conn, entries, fees);
					}
				},
				() => SendHousingResult(conn, connId, 0, HousingResult.Failed));
		}

		/// <summary>
		/// Sends one character's vault contents, with today's fees: writes them to their <see cref="HousingController"/>.
		/// </summary>
		private void SendVault(Connection conn, List<PlotVaultData> entries, List<long> fees)
		{
			if (conn == null || !conn.IsUsable || entries == null || fees == null || !TryGetHousingController(conn, out HousingController housingController))
			{
				return;
			}

			int count = Mathf.Min(entries.Count, fees.Count);
			HousingVaultEntry[] wire = new HousingVaultEntry[count];

			for (int i = 0; i < count; ++i)
			{
				wire[i] = new HousingVaultEntry
				{
					VaultID = entries[i].ID,
					TemplateID = entries[i].TemplateID,
					Amount = entries[i].Amount,
					Fee = fees[i],
				};
			}

			housingController.SetVault(wire);
		}

		/// <summary>
		/// Buys one stack back out of the vault.
		/// </summary>
		private void OnServerHousingVaultRetrieve(Connection conn, HousingVaultRetrieveBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.VaultRetrieve, 0, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, 0, HousingResult.Disabled);
				return;
			}

			RetrieveFromVault(conn, player, msg.VaultID);
		}

		/// <summary>
		/// Gives one stack up permanently.
		/// </summary>
		private void OnServerHousingVaultForfeit(Connection conn, HousingVaultForfeitBroadcast msg, Channel channel)
		{
			if (!TryBeginHousingRequest(conn, HousingOperation.VaultForfeit, 0, out IPlayerCharacter player))
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				SendHousingResult(conn, 0, HousingResult.Disabled);
				return;
			}

			ForfeitFromVault(conn, player, msg.VaultID);
		}
	}
}
