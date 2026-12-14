using System;
using System.Collections.Generic;
using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>What a raid notice should tell the player, once per raid and phase (<see cref="RaidStateCache.Apply"/>).</summary>
	public enum RaidAnnouncement : byte
	{
		/// <summary>Nothing new.</summary>
		None = 0,

		/// <summary>The party set out: "Raiders from X march on Y!"</summary>
		Marching = 1,

		/// <summary>The hold began: "Y is under attack!"</summary>
		UnderAttack = 2,

		/// <summary>The raid ended (<see cref="RaidNoticeText.Ended"/>).</summary>
		Ended = 3,
	}

	/// <summary>
	/// The raids the client has been told of, per scene name and town: the latest notice of each active raid
	/// (<see cref="RaidNoticeBroadcast"/>), and which announcements it has had. A raid leaves on its Ended notice, and
	/// every raid of a scene leaves when the client leaves that scene or the world.
	/// </summary>
	/// <remarks>Main thread only.</remarks>
	public static class RaidStateCache
	{
		private struct Entry
		{
			public RaidNoticeBroadcast Notice;
			public bool MarchAnnounced;
			public bool HoldAnnounced;
		}

		private static readonly Dictionary<string, Dictionary<int, Entry>> raids =
			new Dictionary<string, Dictionary<int, Entry>>(StringComparer.Ordinal);

		/// <summary>Raised after a town's raid started, changed or ended (scene name, site id).</summary>
		public static event Action<string, int> OnChanged;

		/// <summary>
		/// Takes a notice in: stores it while the raid is on, forgets the raid when it ended, and says what is new to tell
		/// (each of marching and under attack once per raid; ended every time an end arrives).
		/// </summary>
		public static RaidAnnouncement Apply(RaidNoticeBroadcast notice)
		{
			if (string.IsNullOrEmpty(notice.SceneName))
			{
				return RaidAnnouncement.None;
			}
			RaidPhase phase = (RaidPhase)notice.Phase;
			if (phase == RaidPhase.Ended)
			{
				Remove(notice.SceneName, notice.TargetSiteId);
				return RaidAnnouncement.Ended;
			}

			if (!raids.TryGetValue(notice.SceneName, out Dictionary<int, Entry> scene))
			{
				scene = new Dictionary<int, Entry>();
				raids[notice.SceneName] = scene;
			}
			scene.TryGetValue(notice.TargetSiteId, out Entry entry);
			entry.Notice = notice;
			RaidAnnouncement announcement = RaidAnnouncement.None;
			if (phase == RaidPhase.Holding && !entry.HoldAnnounced)
			{
				// Joining mid-raid at the hold: the march is past, so only the attack is told.
				entry.HoldAnnounced = true;
				entry.MarchAnnounced = true;
				announcement = RaidAnnouncement.UnderAttack;
			}
			else if (phase == RaidPhase.Marching && !entry.MarchAnnounced)
			{
				entry.MarchAnnounced = true;
				announcement = RaidAnnouncement.Marching;
			}
			scene[notice.TargetSiteId] = entry;
			OnChanged?.Invoke(notice.SceneName, notice.TargetSiteId);
			return announcement;
		}

		/// <summary>Whether a town of a scene is being raided.</summary>
		public static bool IsUnderAttack(string sceneName, int siteId)
			=> !string.IsNullOrEmpty(sceneName) && raids.TryGetValue(sceneName, out Dictionary<int, Entry> scene) && scene.ContainsKey(siteId);

		/// <summary>Whether any town of a scene is being raided; the cheap check before looking further.</summary>
		public static bool HasAny(string sceneName)
			=> !string.IsNullOrEmpty(sceneName) && raids.TryGetValue(sceneName, out Dictionary<int, Entry> scene) && scene.Count > 0;

		/// <summary>The latest notice of a town's raid.</summary>
		public static bool TryGet(string sceneName, int siteId, out RaidNoticeBroadcast notice)
		{
			notice = default;
			if (string.IsNullOrEmpty(sceneName) || !raids.TryGetValue(sceneName, out Dictionary<int, Entry> scene) ||
				!scene.TryGetValue(siteId, out Entry entry))
			{
				return false;
			}
			notice = entry.Notice;
			return true;
		}

		/// <summary>Appends the latest notice of every raid in a scene to <paramref name="into"/>.</summary>
		public static void CopyTo(string sceneName, List<RaidNoticeBroadcast> into)
		{
			if (into == null || string.IsNullOrEmpty(sceneName) || !raids.TryGetValue(sceneName, out Dictionary<int, Entry> scene))
			{
				return;
			}
			foreach (Entry entry in scene.Values)
			{
				into.Add(entry.Notice);
			}
		}

		/// <summary>Forgets every raid of a scene, raising <see cref="OnChanged"/> for each.</summary>
		public static void Clear(string sceneName)
		{
			if (string.IsNullOrEmpty(sceneName) || !raids.TryGetValue(sceneName, out Dictionary<int, Entry> scene))
			{
				return;
			}
			raids.Remove(sceneName);
			foreach (int siteId in scene.Keys)
			{
				OnChanged?.Invoke(sceneName, siteId);
			}
		}

		/// <summary>Forgets every raid, raising <see cref="OnChanged"/> for each.</summary>
		public static void ClearAll()
		{
			if (raids.Count == 0)
			{
				return;
			}
			var scenes = new List<string>(raids.Keys);
			foreach (string sceneName in scenes)
			{
				Clear(sceneName);
			}
		}

		/// <summary>Forgets everything, raising nothing; for tests and start-up.</summary>
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void ResetAll()
		{
			raids.Clear();
		}

		private static void Remove(string sceneName, int siteId)
		{
			if (!raids.TryGetValue(sceneName, out Dictionary<int, Entry> scene) || !scene.Remove(siteId))
			{
				return;
			}
			if (scene.Count == 0)
			{
				raids.Remove(sceneName);
			}
			OnChanged?.Invoke(sceneName, siteId);
		}
	}
}
