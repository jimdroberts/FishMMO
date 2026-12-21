using System.Collections.Generic;
using FishMMO.Shared;
using Nucleus.Managers.Messages;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Client
{
	/// <summary>
	/// Raids on the client: takes the server's notices (<see cref="RaidNoticeBroadcast"/>) into <see cref="RaidStateCache"/>,
	/// tells the player (a system line in chat and a toast) as a party marches, as the town comes under attack and as the
	/// raid ends, and marks a raided town on the map and the minimap: a red ring at its centre and its label followed by
	/// "— under attack". Wired by <see cref="SettlementsClient"/>.
	/// </summary>
	/// <remarks>Main thread only.</remarks>
	public static class RaidClient
	{
		/// <summary>The colour of a raided town's ring on the maps.</summary>
		public static readonly Color MarkerTint = new Color(0.92f, 0.16f, 0.12f, 1f);

		/// <summary>The ring's size in UI points at the map's base scale: larger than a town's own marker, so it rings it.</summary>
		public const float MarkerSize = 28f;

		/// <summary>The ring's draw priority: below a landmark's, so the town's own marker draws on top of it.</summary>
		public const int MarkerPriority = 4;

		/// <summary>The ring of each raided town, by scene name and site id.</summary>
		private static readonly Dictionary<(string scene, int site), GameObject> markers = new Dictionary<(string, int), GameObject>();

		/// <summary>Handles a notice: stores it and tells the player what is new.</summary>
		internal static void OnRaidNotice(in MessageContext context, RaidNoticeBroadcast msg)
		{
			RaidAnnouncement announcement = RaidStateCache.Apply(msg);
			string line = LineFor(announcement, msg, out ToastSeverity severity);
			if (!string.IsNullOrEmpty(line))
			{
				Tell(line, severity);
			}
		}

		/// <summary>The line an announcement is told with, and how prominently; null for none.</summary>
		internal static string LineFor(RaidAnnouncement announcement, RaidNoticeBroadcast msg, out ToastSeverity severity)
		{
			severity = ToastSeverity.Warning;
			switch (announcement)
			{
				case RaidAnnouncement.Marching:
					return RaidNoticeText.Marching(msg.RaiderName, msg.TownName);
				case RaidAnnouncement.UnderAttack:
					return RaidNoticeText.UnderAttack(msg.TownName);
				case RaidAnnouncement.Ended:
					RaidOutcome outcome = (RaidOutcome)msg.Outcome;
					severity = outcome == RaidOutcome.Won ? ToastSeverity.Error : ToastSeverity.Success;
					return RaidNoticeText.Ended(outcome, msg.TownName,
						SettlementStates.RaceByID(msg.RaiderRaceID), SettlementStates.FactionByID(msg.RaiderFactionID));
				default:
					return null;
			}
		}

		/// <summary>A system line in chat (when there is a chat window) and a toast.</summary>
		private static void Tell(string line, ToastSeverity severity)
		{
			bool toasted = false;
			if (UIManager.TryGetTK(ChatWindow.ToastPanelName, out UITKToast toast))
			{
				toast.Show(line, severity);
				toasted = true;
			}
			// Without a chat window a system line is shown as a toast itself: not twice.
			if (ChatWindow.Current != null || !toasted)
			{
				ChatWindow.ShowSystem(line);
			}
		}

		/// <summary>
		/// A <see cref="PlaceNameOverrides.Resolver"/>: the Settlements module's names (<see cref="SettlementPlaceNames"/>),
		/// with a raided town's own map label followed by <see cref="RaidNoticeText.UnderAttackSuffix"/>. Only the map label
		/// changes: the name a toast or a waypoint shows stays the town's.
		/// </summary>
		public static bool ResolvePlaceName(string sceneName, Vector3 position, string text, out PlaceNameOverride result)
		{
			bool renamed = SettlementPlaceNames.TryResolve(sceneName, position, text, out result);
			if (string.IsNullOrEmpty(text) || !RaidStateCache.HasAny(sceneName) ||
				!SettlementRegistry.TryFindContaining(sceneName, position, out SettlementSite site) ||
				!RaidStateCache.IsUnderAttack(sceneName, site.SiteId))
			{
				return renamed;
			}
			// The town's own entry only (its name as cut, or as it is now), not a well or a graveyard inside it.
			if (!string.Equals(text, site.OriginalName, System.StringComparison.Ordinal) &&
				!string.Equals(text, SettlementStates.NameOf(sceneName, site), System.StringComparison.Ordinal))
			{
				return renamed;
			}
			if (!renamed)
			{
				result = new PlaceNameOverride { Name = text, MapLabel = text };
			}
			result.MapLabel = RaidNoticeText.UnderAttackLabel(!string.IsNullOrEmpty(result.MapLabel) ? result.MapLabel : result.Name);
			return true;
		}

		/// <summary>Brings a town's ring in line with <see cref="RaidStateCache"/> (a <see cref="RaidStateCache.OnChanged"/> handler).</summary>
		internal static void RefreshMarker(string sceneName, int siteId)
		{
			var key = (sceneName, siteId);
			markers.TryGetValue(key, out GameObject existing);
			bool raided = RaidStateCache.IsUnderAttack(sceneName, siteId);
			if (!raided)
			{
				if (existing != null)
				{
					Object.Destroy(existing);
				}
				markers.Remove(key);
				return;
			}
			if (existing != null)
			{
				SetHoverText(existing, sceneName, siteId);
				return;
			}
			if (!SettlementRegistry.TryGet(sceneName, siteId, out SettlementSite site))
			{
				return;
			}
			var marker = new GameObject("Raid marker " + site.OriginalName);
			Scene scene = SceneManager.GetSceneByName(sceneName);
			if (scene.IsValid() && scene.isLoaded)
			{
				// Goes when the scene does.
				SceneManager.MoveGameObjectToScene(marker, scene);
			}
			marker.transform.position = site.Centre;
			MapMarker map = marker.AddComponent<MapMarker>();
			map.Type = MapMarkerType.Enemy;
			map.Visibility = MapMarkerVisibility.Always;
			map.Tint = MarkerTint;
			map.IconSize = MarkerSize;
			map.Priority = MarkerPriority;
			map.ShowOnMinimap = true;
			map.ShowOnWorldMap = true;
			markers[key] = marker;
			SetHoverText(marker, sceneName, siteId);
		}

		/// <summary>Takes every ring away.</summary>
		internal static void ClearMarkers()
		{
			foreach (GameObject marker in markers.Values)
			{
				if (marker != null)
				{
					Object.Destroy(marker);
				}
			}
			markers.Clear();
		}

		private static void SetHoverText(GameObject marker, string sceneName, int siteId)
		{
			if (marker.TryGetComponent(out MapMarker map) && RaidStateCache.TryGet(sceneName, siteId, out RaidNoticeBroadcast notice))
			{
				string town = SettlementRegistry.TryGet(sceneName, siteId, out SettlementSite site) ? SettlementStates.NameOf(sceneName, site) : notice.TownName;
				map.HoverText = RaidNoticeText.UnderAttack(town);
			}
		}
	}
}
