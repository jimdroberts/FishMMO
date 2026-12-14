using System;
using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The live half of the respawn rule: reads the settlement registry and states, the player's standings and the world's
	/// scene details into a <see cref="SettlementRespawnQuery"/>, and installs the result as the core's
	/// <see cref="BindPointRespawn.Redirector"/>.
	/// </summary>
	public static partial class SettlementRespawn
	{
		/// <summary>Installs <see cref="Redirect"/> at start-up, the way other modules install their process-wide seams.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void InstallSeam()
		{
			BindPointRespawn.Redirector = Redirect;
		}

		/// <summary>
		/// The <see cref="BindPointRespawnRedirector"/>: where a revived player goes instead of its bind point, with the line
		/// that tells them why. False keeps the bind point.
		/// </summary>
		public static bool Redirect(IPlayerCharacter player, WorldSceneDetailsCache scenes, out RespawnRedirect redirect)
		{
			redirect = default;
			if (player == null || player.GameObject == null || string.IsNullOrEmpty(player.BindScene))
			{
				return false;
			}

			SettlementRespawnQuery query = BuildQuery(player, scenes);
			SettlementRespawnChoice choice = Choose(query);
			if (!choice.Redirected)
			{
				if (choice.Reason == SettlementRespawnReason.NowhereElse)
				{
					Log.Warning("SettlementRespawn", $"{player.CharacterName}'s bind point is in a town that refuses them, and there is no accepting town in '{query.CurrentSceneName}' and no starting location for '{query.PlayerRaceName}'; keeping the bind point.");
				}
				return false;
			}

			string refusingTown = SettlementStates.NameOf(query.BindSceneName, choice.RefusingSite);
			string chosenTown = choice.ChosenSite != null ? SettlementStates.NameOf(query.CurrentSceneName, choice.ChosenSite) : null;

			redirect = new RespawnRedirect
			{
				SceneName = choice.SceneName,
				Position = choice.Position,
				Rotation = choice.Rotation,
				Message = MessageFor(choice.Reason, refusingTown, chosenTown),
			};
			Log.Debug("SettlementRespawn", $"{player.CharacterName}: bind town '{refusingTown}' refuses them; respawning by {choice.Reason} at '{chosenTown ?? choice.StartName}' in '{choice.SceneName}'.");
			return true;
		}

		/// <summary>Reads everything the choice needs from the live server.</summary>
		private static SettlementRespawnQuery BuildQuery(IPlayerCharacter player, WorldSceneDetailsCache scenes)
		{
			Scene current = player.GameObject.scene;
			string currentName = player.CurrentSceneName();
			string bindName = player.BindScene;

			IReadOnlyList<SettlementSite> currentSites = current.IsValid() ? SettlementRegistry.Sites(SettlementRegistry.HandleOf(current)) : null;
			IReadOnlyList<SettlementSite> bindSites;
			if (string.Equals(bindName, currentName, StringComparison.Ordinal))
			{
				bindSites = currentSites;
			}
			else
			{
				// Judged only where the scene is registered here: any copy will do, as every copy has the same sites.
				bindSites = SettlementRegistry.TryGetSites(bindName, out IReadOnlyList<SettlementSite> sites) ? sites : null;
			}

			IFactionController standings = player.TryGet(out IFactionController mine) ? mine : null;

			return new SettlementRespawnQuery
			{
				BindSceneName = bindName,
				BindPosition = player.BindPosition,
				BindSceneSites = bindSites,
				CurrentSceneName = currentName,
				PlayerPosition = player.Transform != null ? player.Transform.position : Vector3.zero,
				CurrentSceneSites = currentSites,
				ConditionOf = SettlementStates.ConditionOf,
				AccessOf = (sceneName, site) => AccessFor(standings, sceneName, site),
				RespawnPoints = RespawnPointsOf(scenes, currentName),
				StartPoints = StartPointsOf(scenes),
				PlayerRaceName = player.RaceTemplate != null ? player.RaceTemplate.Name : player.RaceName,
			};
		}

		/// <summary>
		/// How a site's holder serves the player: by the player's standing with the holder race's own faction, the one its
		/// people fight for (<see cref="IFactionController.StandingTowardRace"/>). A sacked site accepts nobody; a site held
		/// by no race (cut for none, or the race is not loaded), or a player without a faction controller, is served in
		/// full, as at the gate.
		/// </summary>
		private static SettlementAccessLevel AccessFor(IFactionController player, string sceneName, SettlementSite site)
		{
			if (SettlementStates.ConditionOf(sceneName, site) == SettlementCondition.Sacked)
			{
				return SettlementAccessLevel.Refused;
			}
			RaceTemplate holder = SettlementStates.HolderRace(sceneName, site);
			if (holder == null || player == null)
			{
				return SettlementAccessLevel.Full;
			}
			return SettlementAccess.ForStanding(player.StandingTowardRace(holder));
		}

		/// <summary>The site respawn points baked into a scene's details.</summary>
		private static List<SettlementRespawnPoint> RespawnPointsOf(WorldSceneDetailsCache scenes, string sceneName)
		{
			List<SettlementRespawnPoint> points = new List<SettlementRespawnPoint>();
			if (scenes?.Scenes == null || string.IsNullOrEmpty(sceneName) ||
				!scenes.Scenes.TryGetValue(sceneName, out WorldSceneDetails details) ||
				details?.RespawnPositions == null)
			{
				return points;
			}
			foreach (KeyValuePair<string, CharacterRespawnPositionDetails> pair in details.RespawnPositions)
			{
				if (pair.Value != null && TryParseRespawnSiteId(pair.Key, out int siteId))
				{
					points.Add(new SettlementRespawnPoint(siteId, pair.Key, pair.Value.Position, pair.Value.Rotation));
				}
			}
			return points;
		}

		/// <summary>Every scene's starting locations, with their races by name.</summary>
		private static List<SettlementStartPoint> StartPointsOf(WorldSceneDetailsCache scenes)
		{
			List<SettlementStartPoint> starts = new List<SettlementStartPoint>();
			if (scenes?.Scenes == null)
			{
				return starts;
			}
			foreach (KeyValuePair<string, WorldSceneDetails> scene in scenes.Scenes)
			{
				if (scene.Value?.InitialSpawnPositions == null)
				{
					continue;
				}
				foreach (KeyValuePair<string, CharacterInitialSpawnPositionDetails> pair in scene.Value.InitialSpawnPositions)
				{
					CharacterInitialSpawnPositionDetails start = pair.Value;
					if (start == null || start.AllowedRaces == null)
					{
						continue;
					}
					List<string> races = new List<string>(start.AllowedRaces.Count);
					for (int i = 0; i < start.AllowedRaces.Count; ++i)
					{
						if (start.AllowedRaces[i] != null)
						{
							races.Add(start.AllowedRaces[i].Name);
						}
					}
					string sceneName = string.IsNullOrEmpty(start.SceneName) ? scene.Key : start.SceneName;
					starts.Add(new SettlementStartPoint(sceneName, start.SpawnerName ?? pair.Key, start.Position, start.Rotation, races));
				}
			}
			return starts;
		}
	}
}
