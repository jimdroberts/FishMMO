using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishNet.Connection;
using FishNet.Transporting;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// A character's plot as its home: which one it is, for the spells that travel there, and the way back through a gate that
	/// leads to one.
	/// </summary>
	/// <remarks>
	/// The travel spells live in another module and reach this one through <see cref="CharacterHomes"/>. The answer comes from the
	/// database rather than from loaded foundations: a home's scene is usually on another server than the one the spell is cast
	/// on.
	/// </remarks>
	public partial class HousingSystem
	{
		private void InstallHomes()
		{
			CharacterHomes.Finder = FindHome;
			Server.NetworkWrapper.RegisterBroadcast<HousingGateReturnBroadcast>(OnServerHousingGateReturn, true);
		}

		private void UninstallHomes()
		{
			if (CharacterHomes.Finder == (Action<IPlayerCharacter, Action<HomeLookup, CharacterHome>>)FindHome)
			{
				CharacterHomes.Finder = null;
			}
			Server?.NetworkWrapper?.UnregisterBroadcast<HousingGateReturnBroadcast>(OnServerHousingGateReturn);
		}

		private void FindHome(IPlayerCharacter player, Action<HomeLookup, CharacterHome> onFound)
		{
			if (player == null || onFound == null)
			{
				return;
			}
			if (!IsHousingEnabled)
			{
				onFound(HomeLookup.None, default);
				return;
			}
			long characterID = player.ID;
			long worldID = player.WorldServerID;
			if (!TryEnqueueAsyncWork(() => FindHomeAsync(player, characterID, worldID, onFound), characterID))
			{
				onFound(HomeLookup.Failed, default);
			}
		}

		private async Task FindHomeAsync(IPlayerCharacter player, long characterID, long worldID, Action<HomeLookup, CharacterHome> onFound)
		{
			HomeLookup lookup = HomeLookup.Failed;
			CharacterHome home = default;
			try
			{
				if (TryGetDbService(out IPlotService plotService))
				{
					DatabaseResult<List<PlotData>> owned = await plotService.FetchByOwnerCharacterAsync(characterID);
					if (owned.IsSuccess && owned.Data != null)
					{
						lookup = TryPickHome(owned.Data, worldID, out home) ? HomeLookup.Found : HomeLookup.None;
					}
					else
					{
						Log.Warning("HousingSystem", $"Could not read CharID={characterID}'s plots: [{owned.ErrorCode}] {owned.ErrorMessage}");
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warning("HousingSystem", $"Could not look up CharID={characterID}'s home: {ex.Message}");
			}

			if (!TryEnqueueHousingMainThread(() =>
			{
				// The character may have left, and its pooled object may be somebody else by now.
				if (player != null && player.IsSpawned && player.ID == characterID)
				{
					onFound(lookup, home);
				}
			}))
			{
				Log.Warning("HousingSystem", $"Could not answer where CharID={characterID}'s home is.");
			}
		}

		/// <summary>
		/// The plot a character calls home: land it holds on its own world. One house each, so the first is the only one; were there
		/// ever more, the lowest plot ID is chosen so that every server agrees.
		/// </summary>
		internal static bool TryPickHome(IReadOnlyList<PlotData> owned, long worldServerID, out CharacterHome home)
		{
			home = default;
			long chosen = 0;
			for (int i = 0; i < owned.Count; ++i)
			{
				PlotData plot = owned[i];
				if (plot.WorldServerID != worldServerID || !PlotStateExtensions.FromStored(plot.State).IsHeld() ||
					(chosen != 0 && plot.ID >= chosen))
				{
					continue;
				}
				chosen = plot.ID;
				home = new CharacterHome(plot.SceneName, PlotIdentity.Normalize(plot.PlotKey));
			}
			return chosen != 0;
		}

		/// <summary>Seconds this player may still go back through the gate that brought it to this plot; 0 for none.</summary>
		private static float GateReturnSecondsFor(IPlayerCharacter player, PlotFoundation foundation)
		{
			return CharacterHomes.GateReturnSeconds != null
				? CharacterHomes.GateReturnSeconds(player, foundation.gameObject.scene.name, foundation.PlotKey)
				: 0f;
		}

		/// <summary>A traveller at a deed post goes back through the gate that brought it here.</summary>
		private void OnServerHousingGateReturn(NetworkConnection conn, HousingGateReturnBroadcast msg, Channel channel)
		{
			if (!TryDebounceHousingRequest(conn, HousingOperation.GateReturn) ||
				!TryGetActingPlayer(conn, out IPlayerCharacter player))
			{
				return;
			}
			if (!TryResolveRequestedPlot(player, msg.PlotID, out PlotFoundation foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.UnknownPlot);
				return;
			}
			if (!IsNearPost(player, foundation))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.TooFar);
				return;
			}
			if (CharacterHomes.GateReturn == null ||
				!CharacterHomes.GateReturn(player, foundation.gameObject.scene.name, foundation.PlotKey))
			{
				SendHousingResult(conn, msg.PlotID, HousingResult.GateClosed);
			}
		}
	}
}
