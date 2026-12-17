using FishNet.Connection;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Owned land as a travel destination: the Gate spell's "your home", the Recall to Home spell, and the way back from a
	/// plot's deed post.
	/// </summary>
	/// <remarks>
	/// <para>Which plot is a character's home comes from the Housing module (<see cref="CharacterHomes"/>); where that plot stands
	/// comes from the baked scene details (<see cref="WorldSceneDetails.Plots"/>), because its scene is usually not loaded on the
	/// server the spell is cast on. Travellers land in front of the deed post, outside the plot, so a house that is locked or
	/// being built on does not put them straight back out.</para>
	/// <para>A deed post stands in for the Gate Stone: a gate's return ticket names it by a number made from its plot key
	/// (<see cref="GateRules.PlotStoneIndex"/>), and everything after that is the Gate Stone's own path. The post's interaction
	/// opens the plot window, so the way back is a button there rather than the interaction itself.</para>
	/// </remarks>
	public partial class GateSystem
	{
		/// <summary>A home a gate can lead to: its plot's deed post as a Gate Stone.</summary>
		private sealed class Home
		{
			public string SceneName;
			public int StoneIndex;
			public SceneWaypointDetails Stone;
		}

		/// <summary>The plot as a destination, or null when this build's scene details do not know it.</summary>
		private Home ResolveHome(in CharacterHome where)
		{
			if (!TryGetScenePlots(where.SceneName, out ScenePlotDictionary plots) ||
				string.IsNullOrEmpty(where.PlotKey) || !plots.TryGetValue(where.PlotKey, out ScenePlotDetails plot) || plot == null)
			{
				Log.Warning("GateSystem", $"Plot '{where.PlotKey}' in '{where.SceneName}' is owned but not in the world scene details cache, " +
					"so no travel spell can reach it. Rebuild the cache.");
				return null;
			}
			SceneWaypointDetails stone = GateStoneDirectory.HomeDetails(plot.Position);
			stone.HasArrival = true;
			stone.ArrivalPosition = plot.ArrivalPosition;
			stone.ArrivalYaw = plot.ArrivalYaw;
			return new Home()
			{
				SceneName = where.SceneName,
				StoneIndex = GateRules.PlotStoneIndex(plot.Key),
				Stone = stone,
			};
		}

		private bool TryGetScenePlots(string sceneName, out ScenePlotDictionary plots)
		{
			plots = null;
			if (!string.IsNullOrEmpty(sceneName) &&
				Server.BehaviourRegistry.TryGet(out ISceneServerSystem<NetworkConnection> sceneServer) &&
				sceneServer.WorldSceneDetailsCache?.Scenes != null &&
				sceneServer.WorldSceneDetailsCache.Scenes.TryGetValue(sceneName, out WorldSceneDetails scene))
			{
				plots = scene?.Plots;
			}
			return plots != null;
		}

		/// <summary>Where the deed post a return ticket names stands.</summary>
		private bool TryGetPlotPose(string sceneName, int stoneIndex, out Vector3 position, out float yaw)
		{
			position = default;
			yaw = 0.0f;
			if (!TryGetScenePlots(sceneName, out ScenePlotDictionary plots))
			{
				return false;
			}
			foreach (ScenePlotDetails plot in plots.Values)
			{
				if (plot != null && GateRules.PlotStoneIndex(plot.Key) == stoneIndex)
				{
					position = plot.Position;
					yaw = plot.Yaw;
					return true;
				}
			}
			return false;
		}

		/// <inheritdoc />
		public void RecallHome(IPlayerCharacter caster)
		{
			if (caster?.Owner == null)
			{
				return;
			}
			CharacterHomes.Find(caster, (lookup, where) =>
			{
				if (characterSystem == null)
				{
					return;
				}
				if (lookup == HomeLookup.Failed)
				{
					Toast(caster, RecallToHomeAction.UnreachableText);
					return;
				}
				// Asked again: the caster may have died, or been drawn into an arena, while its home was looked up.
				TravelSpellRefusal refusal = RecallToHomeAction.Decide(caster, lookup == HomeLookup.Found);
				if (refusal != TravelSpellRefusal.None)
				{
					Toast(caster, TravelSpellRules.Describe(refusal, RecallToHomeAction.NoHomeText));
					return;
				}
				Home home = ResolveHome(where);
				if (home == null)
				{
					Toast(caster, RecallToHomeAction.UnreachableText);
					return;
				}
				// Channel 0: a home is the same plot in every channel, so a caster already in its scene stays in its own.
				var destination = new TransferDestination(home.SceneName, 0L, home.Stone.ArrivalPosition,
					Quaternion.Euler(0.0f, home.Stone.ArrivalYaw, 0.0f));
				if (CharacterTransfer.Transfer(caster, destination, out TransferRefusal transferRefusal) == TransferOutcome.Refused)
				{
					Log.Debug("GateSystem", $"Character {caster.ID} was not recalled home to {home.SceneName}: {transferRefusal}.");
					Toast(caster, TravelSpellRules.Describe(TravelSpellRefusal.TransferFailed, null));
				}
			});
		}

		/// <summary>Seconds <paramref name="player"/> may still go back through the gate that brought it to a plot; 0 for none.</summary>
		private float GateReturnSeconds(IPlayerCharacter player, string sceneName, string plotKey)
		{
			return player != null && TryGetReturn(player.ID, sceneName, GateRules.PlotStoneIndex(plotKey), out TravelTicket home)
				? home.RemainingSeconds(NowUnixMs)
				: 0.0f;
		}

		/// <summary>Takes <paramref name="player"/> back through the gate that brought it to a plot.</summary>
		private bool ReturnFromPlot(IPlayerCharacter player, string sceneName, string plotKey)
		{
			return player != null && ReturnThrough(player, sceneName, GateRules.PlotStoneIndex(plotKey), "The gate flickers, but does not carry you.");
		}
	}
}
