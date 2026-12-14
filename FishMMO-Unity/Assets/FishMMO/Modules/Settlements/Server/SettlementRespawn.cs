using System;
using System.Collections.Generic;
using System.Globalization;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// A respawn point a site was cut with (<c>"&lt;original site name&gt; Respawn [&lt;hex id&gt;]"</c>), in the player's
	/// current scene. Matched to its site by the id alone, never the name: a town's name changes when it is occupied.
	/// </summary>
	public readonly struct SettlementRespawnPoint
	{
		/// <summary>The site the point belongs to (<see cref="SettlementSite.SiteId"/>).</summary>
		public readonly int SiteId;
		/// <summary>The point's name, as baked.</summary>
		public readonly string Name;
		/// <summary>Where it stands.</summary>
		public readonly Vector3 Position;
		/// <summary>Facing on arrival.</summary>
		public readonly Quaternion Rotation;

		/// <summary>A point of site <paramref name="siteId"/>.</summary>
		public SettlementRespawnPoint(int siteId, string name, Vector3 position, Quaternion rotation)
		{
			SiteId = siteId;
			Name = name;
			Position = position;
			Rotation = rotation;
		}
	}

	/// <summary>A starting location (<c>CharacterInitialSpawnPosition</c>) and the races that may start there, by name.</summary>
	public readonly struct SettlementStartPoint
	{
		/// <summary>The scene it is in.</summary>
		public readonly string SceneName;
		/// <summary>Its spawner name.</summary>
		public readonly string Name;
		/// <summary>Where it stands.</summary>
		public readonly Vector3 Position;
		/// <summary>Facing on arrival.</summary>
		public readonly Quaternion Rotation;
		/// <summary>The races allowed to start here (<c>RaceTemplate.Name</c>); null or empty allows none.</summary>
		public readonly IReadOnlyList<string> AllowedRaceNames;

		/// <summary>A starting location.</summary>
		public SettlementStartPoint(string sceneName, string name, Vector3 position, Quaternion rotation, IReadOnlyList<string> allowedRaceNames)
		{
			SceneName = sceneName;
			Name = name;
			Position = position;
			Rotation = rotation;
			AllowedRaceNames = allowedRaceNames;
		}
	}

	/// <summary>Why a bind-point respawn went where it did.</summary>
	public enum SettlementRespawnReason : byte
	{
		/// <summary>Kept: the bind point's scene is not loaded on this server, so its towns cannot be judged here.</summary>
		BindSceneNotHere = 0,
		/// <summary>Kept: the bind point is not in a settlement.</summary>
		BindPointNotInTown = 1,
		/// <summary>Kept: the bind point's town is sacked; nobody is there to refuse the player.</summary>
		BindTownSacked = 2,
		/// <summary>Kept: the bind point's town serves the player (surcharged or in full).</summary>
		BindTownAccepts = 3,
		/// <summary>Moved: the bind point's town refuses the player; the nearest town in the current scene that accepts them.</summary>
		NearestAcceptingTown = 4,
		/// <summary>Moved: the bind point's town refuses the player and no town in the current scene accepts them; their race's starting location.</summary>
		RaceStartingLocation = 5,
		/// <summary>Kept: the bind point's town refuses the player, but there is nowhere else (no accepting town, no starting location for the race).</summary>
		NowhereElse = 6,
	}

	/// <summary>Where <see cref="SettlementRespawn.Choose"/> sends a respawn, and why.</summary>
	public struct SettlementRespawnChoice
	{
		/// <summary>Why.</summary>
		public SettlementRespawnReason Reason;
		/// <summary>The scene to respawn in (null when the bind point is kept).</summary>
		public string SceneName;
		/// <summary>Where (unset when the bind point is kept).</summary>
		public Vector3 Position;
		/// <summary>Facing on arrival.</summary>
		public Quaternion Rotation;
		/// <summary>The bind point's town when it refused the player, else null.</summary>
		public SettlementSite RefusingSite;
		/// <summary>The town chosen instead (<see cref="SettlementRespawnReason.NearestAcceptingTown"/>), else null.</summary>
		public SettlementSite ChosenSite;
		/// <summary>The starting location chosen (<see cref="SettlementRespawnReason.RaceStartingLocation"/>), else null.</summary>
		public string StartName;

		/// <summary>True when the respawn goes somewhere other than the bind point.</summary>
		public bool Redirected => Reason == SettlementRespawnReason.NearestAcceptingTown || Reason == SettlementRespawnReason.RaceStartingLocation;
	}

	/// <summary>Everything <see cref="SettlementRespawn.Choose"/> reads: plain data, so the choice is a pure function.</summary>
	public sealed class SettlementRespawnQuery
	{
		/// <summary>The player's bind scene.</summary>
		public string BindSceneName;
		/// <summary>The player's bind position in it.</summary>
		public Vector3 BindPosition;
		/// <summary>The bind scene's settlements, or null when the bind scene is not loaded on this server.</summary>
		public IReadOnlyList<SettlementSite> BindSceneSites;

		/// <summary>The scene the player is in now.</summary>
		public string CurrentSceneName;
		/// <summary>Where the player is (where they died).</summary>
		public Vector3 PlayerPosition;
		/// <summary>The current scene's settlements (null or empty: none).</summary>
		public IReadOnlyList<SettlementSite> CurrentSceneSites;

		/// <summary>A site's effective condition, by scene name (<see cref="SettlementStates.ConditionOf"/>).</summary>
		public Func<string, SettlementSite, SettlementCondition> ConditionOf;
		/// <summary>How a site's holder serves this player, by scene name.</summary>
		public Func<string, SettlementSite, SettlementAccessLevel> AccessOf;

		/// <summary>The current scene's site respawn points.</summary>
		public IReadOnlyList<SettlementRespawnPoint> RespawnPoints;
		/// <summary>Every scene's starting locations.</summary>
		public IReadOnlyList<SettlementStartPoint> StartPoints;
		/// <summary>The player's race (<c>RaceTemplate.Name</c>).</summary>
		public string PlayerRaceName;
	}

	/// <summary>
	/// The respawn rule for towns that change hands: a player whose bind point lies in a town that now refuses them
	/// respawns at the nearest town in the scene they are in that accepts them, else at their race's starting location.
	/// The bind point is not changed: a later death is judged again, so the town taking them back again restores it.
	/// </summary>
	/// <remarks>
	/// <para>A sacked town refuses nobody (nobody is there) and is never chosen as somewhere to go. A bind point in a scene
	/// this server does not hold is kept: its towns can only be judged where the scene is loaded, and the scene server
	/// that holds it judges nothing at an arrival. Containment is the registry's (<see cref="SettlementRegistry.TryFindContaining(IReadOnlyList{SettlementSite}, Vector3, out SettlementSite)"/>:
	/// the footprint across the ground, nearest anchor first).</para>
	/// <para>The pure choice is here; <c>SettlementRespawn.Redirect.cs</c> reads the live registry, states, standings and
	/// scene details into a <see cref="SettlementRespawnQuery"/> and installs the result into the core's
	/// <c>BindPointRespawn</c> seam.</para>
	/// </remarks>
	public static partial class SettlementRespawn
	{
		/// <summary>The marker between a site's name and its id in a baked respawn point's name.</summary>
		public const string RespawnPointMarker = " Respawn [";

		/// <summary>Chooses where a bind-point respawn goes. Pure.</summary>
		public static SettlementRespawnChoice Choose(SettlementRespawnQuery query)
		{
			SettlementRespawnChoice choice = new SettlementRespawnChoice { Rotation = Quaternion.identity };
			if (query == null || query.BindSceneSites == null)
			{
				choice.Reason = SettlementRespawnReason.BindSceneNotHere;
				return choice;
			}

			if (!SettlementRegistry.TryFindContaining(query.BindSceneSites, query.BindPosition, out SettlementSite bindSite))
			{
				choice.Reason = SettlementRespawnReason.BindPointNotInTown;
				return choice;
			}

			if (ConditionOf(query, query.BindSceneName, bindSite) == SettlementCondition.Sacked)
			{
				choice.Reason = SettlementRespawnReason.BindTownSacked;
				return choice;
			}

			if (AccessOf(query, query.BindSceneName, bindSite) != SettlementAccessLevel.Refused)
			{
				choice.Reason = SettlementRespawnReason.BindTownAccepts;
				return choice;
			}

			choice.RefusingSite = bindSite;

			if (TryChooseAcceptingTown(query, bindSite, out SettlementSite town, out SettlementRespawnPoint point))
			{
				choice.Reason = SettlementRespawnReason.NearestAcceptingTown;
				choice.SceneName = query.CurrentSceneName;
				choice.Position = point.Position;
				choice.Rotation = point.Rotation;
				choice.ChosenSite = town;
				return choice;
			}

			if (TryChooseStart(query, out SettlementStartPoint start))
			{
				choice.Reason = SettlementRespawnReason.RaceStartingLocation;
				choice.SceneName = start.SceneName;
				choice.Position = start.Position;
				choice.Rotation = start.Rotation;
				choice.StartName = start.Name;
				return choice;
			}

			choice.Reason = SettlementRespawnReason.NowhereElse;
			return choice;
		}

		/// <summary>
		/// Reads the site id out of a baked respawn point's name, <c>"&lt;site&gt; Respawn [&lt;8 hex digits&gt;]"</c>
		/// (<c>PointOfInterestFeatureKit.UniqueName</c>: the record id as an unsigned hex number).
		/// </summary>
		public static bool TryParseRespawnSiteId(string name, out int siteId)
		{
			siteId = 0;
			if (string.IsNullOrEmpty(name) || name[name.Length - 1] != ']')
			{
				return false;
			}
			int marker = name.LastIndexOf(RespawnPointMarker, StringComparison.Ordinal);
			if (marker < 0)
			{
				return false;
			}
			int start = marker + RespawnPointMarker.Length;
			int length = name.Length - 1 - start;
			if (length < 1 || length > 8 ||
				!uint.TryParse(name.Substring(start, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint id))
			{
				return false;
			}
			siteId = unchecked((int)id);
			return true;
		}

		/// <summary>
		/// The line a redirected player is sent: <paramref name="refusingTown"/> is the bind point's town,
		/// <paramref name="chosenTown"/> the town chosen instead (when there is one). Null when the respawn was not moved.
		/// </summary>
		public static string MessageFor(SettlementRespawnReason reason, string refusingTown, string chosenTown)
		{
			string refusing = string.IsNullOrWhiteSpace(refusingTown) ? "Your bound town" : refusingTown.Trim();
			switch (reason)
			{
				case SettlementRespawnReason.NearestAcceptingTown:
					return string.IsNullOrWhiteSpace(chosenTown)
						? $"{refusing} will not take you back. You wake in the nearest town that will."
						: $"{refusing} will not take you back. You wake in {chosenTown.Trim()}.";
				case SettlementRespawnReason.RaceStartingLocation:
					return $"{refusing} will not take you back, and no town near will take you in. You wake where your people begin.";
				default:
					return null;
			}
		}

		/// <summary>The nearest accepting, unsacked town in the current scene with a respawn point, other than the refusing one.</summary>
		private static bool TryChooseAcceptingTown(SettlementRespawnQuery query, SettlementSite refusing, out SettlementSite town, out SettlementRespawnPoint point)
		{
			town = null;
			point = default;
			IReadOnlyList<SettlementSite> sites = query.CurrentSceneSites;
			IReadOnlyList<SettlementRespawnPoint> points = query.RespawnPoints;
			if (sites == null || points == null || points.Count == 0)
			{
				return false;
			}

			bool sameSceneAsBind = string.Equals(query.CurrentSceneName, query.BindSceneName, StringComparison.Ordinal);
			float best = float.MaxValue;
			for (int i = 0; i < sites.Count; ++i)
			{
				SettlementSite site = sites[i];
				if (site == null ||
					(sameSceneAsBind && site.SiteId == refusing.SiteId) ||
					ConditionOf(query, query.CurrentSceneName, site) == SettlementCondition.Sacked ||
					AccessOf(query, query.CurrentSceneName, site) == SettlementAccessLevel.Refused)
				{
					continue;
				}

				for (int p = 0; p < points.Count; ++p)
				{
					SettlementRespawnPoint candidate = points[p];
					if (candidate.SiteId != site.SiteId)
					{
						continue;
					}
					float distanceSqr = (candidate.Position - query.PlayerPosition).sqrMagnitude;
					if (distanceSqr < best || (distanceSqr == best && town != null && site.SiteId < town.SiteId))
					{
						best = distanceSqr;
						town = site;
						point = candidate;
					}
				}
			}
			return town != null;
		}

		/// <summary>
		/// The race's starting location: the nearest in the current scene, else the first by scene name then spawner name
		/// (ordinal), so every server picks the same one.
		/// </summary>
		private static bool TryChooseStart(SettlementRespawnQuery query, out SettlementStartPoint start)
		{
			start = default;
			IReadOnlyList<SettlementStartPoint> starts = query.StartPoints;
			if (starts == null || string.IsNullOrEmpty(query.PlayerRaceName))
			{
				return false;
			}

			bool found = false;
			bool foundHere = false;
			float best = float.MaxValue;
			for (int i = 0; i < starts.Count; ++i)
			{
				SettlementStartPoint candidate = starts[i];
				if (string.IsNullOrEmpty(candidate.SceneName) || !Allows(candidate, query.PlayerRaceName))
				{
					continue;
				}

				bool here = string.Equals(candidate.SceneName, query.CurrentSceneName, StringComparison.Ordinal);
				if (here)
				{
					float distanceSqr = (candidate.Position - query.PlayerPosition).sqrMagnitude;
					if (!foundHere || distanceSqr < best ||
						(distanceSqr == best && string.CompareOrdinal(candidate.Name, start.Name) < 0))
					{
						best = distanceSqr;
						start = candidate;
						found = foundHere = true;
					}
					continue;
				}

				if (foundHere)
				{
					continue;
				}
				if (!found || CompareStarts(candidate, start) < 0)
				{
					start = candidate;
					found = true;
				}
			}
			return found;
		}

		/// <summary>Whether a starting location allows the race.</summary>
		private static bool Allows(SettlementStartPoint start, string raceName)
		{
			IReadOnlyList<string> races = start.AllowedRaceNames;
			if (races == null)
			{
				return false;
			}
			for (int i = 0; i < races.Count; ++i)
			{
				if (string.Equals(races[i], raceName, StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Scene name, then spawner name, ordinal.</summary>
		private static int CompareStarts(SettlementStartPoint a, SettlementStartPoint b)
		{
			int scene = string.CompareOrdinal(a.SceneName, b.SceneName);
			return scene != 0 ? scene : string.CompareOrdinal(a.Name, b.Name);
		}

		private static SettlementCondition ConditionOf(SettlementRespawnQuery query, string sceneName, SettlementSite site)
		{
			return query.ConditionOf != null ? query.ConditionOf(sceneName, site) : SettlementCondition.Held;
		}

		private static SettlementAccessLevel AccessOf(SettlementRespawnQuery query, string sceneName, SettlementSite site)
		{
			return query.AccessOf != null ? query.AccessOf(sceneName, site) : SettlementAccessLevel.Full;
		}
	}
}
