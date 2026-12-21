using System;
using System.Collections.Generic;
using FishMMO.Shared.NameGeneration;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Who holds each settlement now: the overrides (<see cref="SettlementState"/>) against the scenes as cut, keyed by
	/// scene NAME and site id, so every stacked copy of a scene reads the same. Filled on the server from the database and
	/// on the client from the scene's <see cref="SettlementSceneState"/>; read on both through the effective values
	/// (<see cref="ConditionOf"/>, <see cref="HolderRace"/>, <see cref="NameOf"/>), which fall back to the site as cut.
	/// </summary>
	/// <remarks>Main thread only.</remarks>
	public static class SettlementStates
	{
		private static readonly Dictionary<string, Dictionary<int, SettlementState>> overrides =
			new Dictionary<string, Dictionary<int, SettlementState>>(StringComparer.Ordinal);

		/// <summary>Raised after a site's override changed (scene name, site id).</summary>
		public static event Action<string, int> OnChanged;

		/// <summary>
		/// Stores an override. Ignored, and nothing raised, unless its <see cref="SettlementState.Revision"/> is newer than
		/// the one held for the site; otherwise stored and <see cref="OnChanged"/> raised. A state that is not sacked is
		/// stored with no faction (<see cref="SettlementState.HolderFactionID"/> 0) whatever it said: only squatters swear
		/// to one.
		/// </summary>
		/// <returns>True when it was stored.</returns>
		public static bool Apply(string sceneName, SettlementState state)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			Dictionary<int, SettlementState> scene = SceneOf(sceneName, true);
			if (scene.TryGetValue(state.SiteId, out SettlementState held) && state.Revision <= held.Revision)
			{
				return false;
			}
			scene[state.SiteId] = Normalised(state);
			OnChanged?.Invoke(sceneName, state.SiteId);
			return true;
		}

		/// <summary>
		/// Makes a scene's overrides exactly <paramref name="states"/>, whatever their revisions: the full set the scene's
		/// object carries (<see cref="SettlementSceneState"/>). A site no longer listed is cleared; <see cref="OnChanged"/> is raised for each site whose
		/// override changed.
		/// </summary>
		public static void ReplaceScene(string sceneName, IReadOnlyList<SettlementState> states)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return;
			}
			Dictionary<int, SettlementState> scene = SceneOf(sceneName, true);
			var listed = new HashSet<int>();
			var changed = new List<int>();
			if (states != null)
			{
				for (int i = 0; i < states.Count; i++)
				{
					SettlementState state = Normalised(states[i]);
					listed.Add(state.SiteId);
					if (!scene.TryGetValue(state.SiteId, out SettlementState held) || !held.SameAs(state))
					{
						scene[state.SiteId] = state;
						changed.Add(state.SiteId);
					}
				}
			}
			if (scene.Count > listed.Count)
			{
				var gone = new List<int>();
				foreach (int siteId in scene.Keys)
				{
					if (!listed.Contains(siteId))
					{
						gone.Add(siteId);
					}
				}
				foreach (int siteId in gone)
				{
					scene.Remove(siteId);
					changed.Add(siteId);
				}
			}
			if (scene.Count == 0)
			{
				overrides.Remove(sceneName);
			}
			foreach (int siteId in changed)
			{
				OnChanged?.Invoke(sceneName, siteId);
			}
		}

		/// <summary>Forgets a site's override: back to held by its original race. Raises <see cref="OnChanged"/> when there was one.</summary>
		public static void Clear(string sceneName, int siteId)
		{
			if (string.IsNullOrEmpty(sceneName) || !overrides.TryGetValue(sceneName, out Dictionary<int, SettlementState> scene))
			{
				return;
			}
			if (!scene.Remove(siteId))
			{
				return;
			}
			if (scene.Count == 0)
			{
				overrides.Remove(sceneName);
			}
			OnChanged?.Invoke(sceneName, siteId);
		}

		/// <summary>A site's override, when it has one.</summary>
		public static bool TryGetOverride(string sceneName, int siteId, out SettlementState state)
		{
			state = default;
			return !string.IsNullOrEmpty(sceneName)
				&& overrides.TryGetValue(sceneName, out Dictionary<int, SettlementState> scene)
				&& scene.TryGetValue(siteId, out state);
		}

		/// <summary>Whether any site of a scene has an override; the cheap check before looking further.</summary>
		public static bool HasOverrides(string sceneName)
			=> !string.IsNullOrEmpty(sceneName) && overrides.TryGetValue(sceneName, out Dictionary<int, SettlementState> scene) && scene.Count > 0;

		/// <summary>Appends a scene's overrides to <paramref name="into"/> (the full set a scene's object carries).</summary>
		public static void CopyTo(string sceneName, List<SettlementState> into)
		{
			if (into == null || string.IsNullOrEmpty(sceneName) || !overrides.TryGetValue(sceneName, out Dictionary<int, SettlementState> scene))
			{
				return;
			}
			into.AddRange(scene.Values);
		}

		/// <summary>The scenes that hold overrides.</summary>
		public static IEnumerable<string> SceneNames => overrides.Keys;

		/// <summary>Forgets every override, raising nothing; for tests and leaving the world.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void ResetAll()
		{
			overrides.Clear();
		}

		// ── Effective values ──────────────────────────────────────────

		/// <summary>Held, occupied or sacked: the override's, else held.</summary>
		public static SettlementCondition ConditionOf(string sceneName, SettlementSite site)
		{
			return site != null && TryGetOverride(sceneName, site.SiteId, out SettlementState state) ? state.Condition : SettlementCondition.Held;
		}

		/// <summary>
		/// The race that holds a site: null when sacked (squatters are not holders: <see cref="SquatterRace"/>); the
		/// override's holder when it names one; else the race it was cut for (null when it was cut for none, or that race
		/// is not loaded).
		/// </summary>
		public static RaceTemplate HolderRace(string sceneName, SettlementSite site)
		{
			if (site == null)
			{
				return null;
			}
			if (TryGetOverride(sceneName, site.SiteId, out SettlementState state))
			{
				if (state.Condition == SettlementCondition.Sacked)
				{
					return null;
				}
				if (state.HolderRaceID != 0)
				{
					return RaceByID(state.HolderRaceID);
				}
			}
			return RaceByKey(site.OriginalRaceKey);
		}

		/// <summary>The holder's <see cref="RaceTemplate"/> ID (<see cref="HolderRace"/>), 0 when none.</summary>
		public static int HolderRaceID(string sceneName, SettlementSite site) => RaceRegistry.IDOf(HolderRace(sceneName, site));

		/// <summary>
		/// The race squatting in a sacked site's ruin (the raiders who sacked it): null unless sacked, and null for a ruin
		/// nobody holds (or whose race is not loaded).
		/// </summary>
		public static RaceTemplate SquatterRace(string sceneName, SettlementSite site)
		{
			return site != null && TryGetOverride(sceneName, site.SiteId, out SettlementState state) &&
				state.Condition == SettlementCondition.Sacked && state.HolderRaceID != 0
				? RaceByID(state.HolderRaceID)
				: null;
		}

		/// <summary>
		/// The faction squatting in a sacked site's ruin: its sworn faction when the override names one
		/// (<see cref="SettlementState.HolderFactionID"/>: brigands, corsairs...), else the squatter race's own faction, else
		/// null (not sacked, or nobody holds the ruin).
		/// </summary>
		public static FactionTemplate SquatterFaction(string sceneName, SettlementSite site)
		{
			if (site == null || !TryGetOverride(sceneName, site.SiteId, out SettlementState state) || state.Condition != SettlementCondition.Sacked)
			{
				return null;
			}
			FactionTemplate sworn = FactionByID(state.HolderFactionID);
			if (sworn != null)
			{
				return sworn;
			}
			return state.HolderRaceID != 0 ? FactionTemplate.InitialFor(RaceByID(state.HolderRaceID)) : null;
		}

		/// <summary>
		/// The faction a site's people fight for now: the holder race's own faction when held or occupied
		/// (<see cref="HolderRace"/>), the squatters' when sacked (<see cref="SquatterFaction"/>); null when there is none.
		/// </summary>
		public static FactionTemplate HolderFaction(string sceneName, SettlementSite site)
		{
			if (site == null)
			{
				return null;
			}
			return ConditionOf(sceneName, site) == SettlementCondition.Sacked
				? SquatterFaction(sceneName, site)
				: FactionTemplate.InitialFor(HolderRace(sceneName, site));
		}

		/// <summary>A faction by its template ID (deterministic, the same on every peer); null for 0 or one not loaded.</summary>
		public static FactionTemplate FactionByID(int factionID)
		{
			if (factionID == 0)
			{
				return null;
			}
			FactionTemplate faction = FactionTemplate.Get<FactionTemplate>(factionID);
			if (faction == null && CachedScriptableObject.TryGetByID(factionID, out CachedScriptableObject any))
			{
				faction = any as FactionTemplate;
			}
			return faction;
		}

		/// <summary>The site's name now: the override's when it carries one, else the name it was cut with.</summary>
		public static string NameOf(string sceneName, SettlementSite site)
		{
			if (site == null)
			{
				return string.Empty;
			}
			return TryGetOverride(sceneName, site.SiteId, out SettlementState state) && !string.IsNullOrWhiteSpace(state.Name)
				? state.Name
				: site.OriginalName;
		}

		/// <summary>A race by its template ID: from the template cache, else the naming registry (where an ID is derived in the editor).</summary>
		public static RaceTemplate RaceByID(int raceID)
		{
			if (raceID == 0)
			{
				return null;
			}
			RaceTemplate race = RaceTemplate.Get<RaceTemplate>(raceID);
			if (race == null)
			{
				RaceRegistry.TryGetByID(raceID, out race);
			}
			return race;
		}

		/// <summary>A race by its naming key ("woodelf", or "Wood Elf"): from the naming registry, else any loaded race of that key.</summary>
		public static RaceTemplate RaceByKey(string raceKey)
		{
			if (string.IsNullOrEmpty(raceKey))
			{
				return null;
			}
			if (RaceRegistry.TryGet(raceKey, out RaceTemplate race))
			{
				return race;
			}
			// A race without naming data is not in the registry; a site's key is already a naming key.
			foreach (RaceTemplate loaded in RaceTemplate.Loaded)
			{
				if (loaded != null && (string.Equals(loaded.NamingKey, raceKey, StringComparison.Ordinal)
					|| string.Equals(loaded.Name, raceKey, StringComparison.OrdinalIgnoreCase)))
				{
					return loaded;
				}
			}
			return null;
		}

		private static Dictionary<int, SettlementState> SceneOf(string sceneName, bool create)
		{
			if (!overrides.TryGetValue(sceneName, out Dictionary<int, SettlementState> scene) && create)
			{
				scene = new Dictionary<int, SettlementState>();
				overrides[sceneName] = scene;
			}
			return scene;
		}

		private static SettlementState Normalised(SettlementState state)
		{
			if (state.Condition != SettlementCondition.Sacked)
			{
				state.HolderFactionID = 0;
			}
			return state;
		}
	}
}
