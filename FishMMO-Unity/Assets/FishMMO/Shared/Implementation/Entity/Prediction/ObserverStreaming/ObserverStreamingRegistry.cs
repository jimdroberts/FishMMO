using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing.Timing;
using FishNet.Object;
using Unity.Profiling;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server-side scheduler that applies <see cref="ObserverStreamingPolicy"/> to every
	/// registered character: scales each one's observer range by local density, and for every
	/// viewing client ranks what it can see and rate limits everything beyond the cap.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Characters register from <c>CharacterPredictionController.OnStartServer</c> — players,
	/// monsters, pets, and the service NPCs built on the same prefab stack — because their
	/// NetworkTransform and other per-tick traffic is what an observer's bandwidth is spent on.
	/// Static classified objects (world items, waypoints) have no such hook and are adopted by
	/// <see cref="ObserverBudgetCondition"/> on first evaluation, so that every classification can
	/// be budgeted; they cost a position read per pass and nothing on the wire.
	/// </para>
	/// <para>
	/// Runs one pass every <see cref="ObserverStreamingPolicy.RescheduleIntervalTicks"/> ticks
	/// off <see cref="TimeManager.OnPostTick"/>. A pass is O(entries) for density (uniform grid)
	/// plus, for ranking, each viewer against the objects in the grid cells within reach of it
	/// (the widest admitting range and the AI's declared proximity reach) and every wide-range
	/// object, with entries grouped by Unity scene so characters in different scenes never compare
	/// positions. Before the grid it was every viewer against every object: at 200 players and 700
	/// characters, ~140k pair evaluations per half second.
	/// </para>
	/// <para>
	/// A scene instance with no player in it costs a pass nothing per entry: its entries are stamped "no viewer" once
	/// and left unread until a player is there again (see <see cref="RunPassCore"/>).
	/// </para>
	/// </remarks>
	public static class ObserverStreamingRegistry
	{
		private const string LogTag = "ObserverStreaming";

		private static readonly Dictionary<NetworkObject, ObserverStreamingEntry> entriesByObject = new Dictionary<NetworkObject, ObserverStreamingEntry>(FishMMO.Core.KeyComparers.For<NetworkObject>());

		/// <summary>
		/// The registered entries of one scene instance (one scene handle: stacked copies of a scene are separate groups),
		/// and how many of them are players.
		/// </summary>
		/// <remarks>
		/// Kept between passes, so a pass need not read every entry's scene to know which entries share one, and a scene
		/// with no player in it costs a pass nothing per entry (see <see cref="RunPassCore"/>).
		/// </remarks>
		internal sealed class SceneGroup
		{
			public SceneHandle Handle;
			public readonly List<ObserverStreamingEntry> Entries = new List<ObserverStreamingEntry>();

			/// <summary>Registered player entries in the scene: the only possible viewers. Kept on filing and removal.</summary>
			public int Players;

			/// <summary>
			/// A pass found no player here and stamped every entry "no viewer" (<see cref="ObserverStreamingEntry.MarkNoViewer"/>).
			/// While it holds and no player is filed, entries filed here are stamped on filing and passes skip the scene.
			/// </summary>
			public bool Quiet;

			/// <summary>Index in <see cref="groups"/>.</summary>
			public int Slot;
		}

		private static readonly Dictionary<SceneHandle, SceneGroup> groupsByScene = new Dictionary<SceneHandle, SceneGroup>(FishMMO.Core.KeyComparers.For<SceneHandle>());
		private static readonly List<SceneGroup> groups = new List<SceneGroup>();

		/// <summary>Emptied groups kept for reuse, so a scene's first registration after another scene's last allocates nothing.</summary>
		private static readonly Stack<SceneGroup> spareGroups = new Stack<SceneGroup>();

		private static int registeredCount;
		private static uint passSerial;

		/// <summary>Pass scratch: entries a pass found in a scene other than the one they are filed under, and where they are.</summary>
		private static readonly List<(ObserverStreamingEntry Entry, SceneHandle Scene)> movedEntries = new List<(ObserverStreamingEntry, SceneHandle)>();

		/// <summary>
		/// Test seam: when set, runs in place of the density and ranking work for each scene a pass computes, so a test
		/// without a running server can see which scenes a pass computes and with which entries. Null runs the real work.
		/// </summary>
		internal static System.Action<List<ObserverStreamingEntry>> ComputeSceneOverride;
		private static readonly Dictionary<long, int> cellCounts = new Dictionary<long, int>(FishMMO.Core.KeyComparers.Long);
		/// <summary>Per occupied cell, the crowd in it and its eight neighbours (one density pass).</summary>
		private static readonly Dictionary<long, int> neighbourhoodCounts = new Dictionary<long, int>(FishMMO.Core.KeyComparers.Long);
		private static readonly List<Candidate> candidates = new List<Candidate>();

		/// <summary>Cached once: passing the method group to Sort allocated a delegate per viewer per pass.</summary>
		private static readonly System.Comparison<Candidate> CandidateOrder = CompareCandidates;

		/// <summary>Profiler markers, in a class of their own so the registry's statics stay free of native calls until a pass runs.</summary>
		private static class Markers
		{
			public static readonly ProfilerMarker Pass = new ProfilerMarker("ObserverStreaming.RunPass");
			public static readonly ProfilerMarker Density = new ProfilerMarker("ObserverStreaming.DensityRanges");
			public static readonly ProfilerMarker Rank = new ProfilerMarker("ObserverStreaming.RankForViewers");
			public static readonly ProfilerMarker Grid = new ProfilerMarker("ObserverStreaming.BuildGrid");
			public static readonly ProfilerMarker Query = new ProfilerMarker("ObserverStreaming.QueryGrid");
			public static readonly ProfilerMarker Sort = new ProfilerMarker("ObserverStreaming.SortCandidates");
		}

		/// <summary>Smallest grid cell, metres, so a scene of short-range objects is not cut into slivers.</summary>
		private const float MinimumGridCell = 16f;

		/// <summary>One scene's objects in grid order (by index into <see cref="gridPositions"/>), and the wide-range rest.</summary>
		private static readonly ObserverProximityGrid grid = new ObserverProximityGrid();
		private static readonly List<ObserverStreamingEntry> gridEntries = new List<ObserverStreamingEntry>();
		private static readonly List<Vector3> gridPositions = new List<Vector3>();
		private static readonly List<ObserverStreamingEntry> wideEntries = new List<ObserverStreamingEntry>();
		private static readonly List<int> nearby = new List<int>();
		private static float gridMaxAdmittingRange;
		private static bool gridHasUnrangedObjects;
		private static float proximityReach;

		/// <summary>
		/// The largest squared nearest-player distance any reader compares against, or negative before any reader has
		/// said. Only ever grows, and is never reset, so no reader can be left with a shorter reach than it asked for.
		/// </summary>
		private static float requiredProximitySqr = -1f;

		/// <summary>
		/// Per-bucket rank counter reused across viewers. Keyed by
		/// <see cref="ObserverStreamingEntry.RankBucket"/> so unclassified objects get a bucket of
		/// their own rather than inflating a real classification's ranks.
		/// </summary>
		private static readonly Dictionary<int, int> classRanks = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Per viewer, the visibility rank of each object it could observe: object id to rank,
		/// rank 0 being the most relevant. Rebuilt every pass and read by
		/// <c>ObserverBudgetCondition</c>. Inner dictionaries are reused rather than reallocated.
		/// <para>
		/// The rank is WITHIN THE OBJECT'S CLASSIFICATION, not across all of them: the fortieth
		/// player and the first Titan both rank against their own kind. Ranking globally is what let
		/// a town square full of players evict the banker standing in it.
		/// </para>
		/// </summary>
		private static readonly Dictionary<int, Dictionary<int, int>> ranksByClientId = new Dictionary<int, Dictionary<int, int>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Per viewer, each ranked character's standing on the last pass: its rank within its classification divided by how
		/// many of that classification the viewer is shown. Below 1 is inside the cut, above 1 outside it.
		/// </summary>
		private static readonly Dictionary<int, Dictionary<int, float>> standingsByClientId = new Dictionary<int, Dictionary<int, float>>(FishMMO.Core.KeyComparers.Int);
		private static readonly Dictionary<int, int> admittedByBucket = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// How far from the cut a character must stand for the visibility holds to let go of it: one ranked within the first
		/// (1 - margin) of what the viewer is shown comes back at once, and one ranked past (1 + margin) of it leaves at once.
		/// The holds only damp the characters near the cut, where the flicker is; a 10 s hold everywhere kept a far fighter in
		/// view while a nearer one that had been left out walked closer and stayed hidden. Cfg ObserverHoldStandingMargin.
		/// </summary>
		public static float HoldStandingMargin = 0.25f;

		/// <summary>Viewers that produced a ranking on the most recent pass.</summary>
		private static readonly HashSet<int> rankedClientIds = new HashSet<int>();

		/// <summary>Per viewer, characters pinned into the budget regardless of rank.</summary>
		private static readonly Dictionary<int, HashSet<int>> pinnedByClientId = new Dictionary<int, HashSet<int>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>Per viewer, the objects its byte budget left out on the last pass (ObserverStreamingPolicy.FitByteBudget).</summary>
		private static readonly Dictionary<int, HashSet<int>> byteEvictedByClientId = new Dictionary<int, HashSet<int>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Viewers who, on the last pass, targeted something they could fight or were part of a fight. The adaptive send
		/// interval keeps these at the full flush rate; see <c>NetworkSendSchedule</c>.
		/// </summary>
		private static readonly HashSet<int> nearCombatClientIds = new HashSet<int>();

		/// <summary>
		/// True when the viewer's last pass found it near combat: a target it may harm or a fight it is part of. Refreshed
		/// every pass (<see cref="ObserverStreamingPolicy.RescheduleIntervalTicks"/>).
		/// </summary>
		public static bool IsViewerNearCombat(int clientId) => nearCombatClientIds.Contains(clientId);

		/// <summary>The tick each budgeted character became visible to each viewer (viewer → object → tick).</summary>
		private static readonly Dictionary<int, Dictionary<int, uint>> visibleSinceByClientId = new Dictionary<int, Dictionary<int, uint>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Least time, in ticks, a character the budget let in stays in view before the budget may take it out again: 10 s at
		/// 30 Hz (cfg ObserverMinimumVisibleTicks). A crowd wandering across the budget's edge otherwise spawned and despawned
		/// its members over and over, each time a full spawn (about 430 bytes) to the viewer for a few seconds of view. At 5 s
		/// a 100-character fight still read as fighters popping in and out.
		/// </summary>
		public static uint MinimumVisibleTicks = 300;

		/// <summary>
		/// Least time, in ticks, a character the byte budget took out of view stays out before the budget may let it back in:
		/// 10 s at 30 Hz (cfg ObserverMinimumHiddenTicks). The mirror of <see cref="MinimumVisibleTicks"/>: at the budget's
		/// edge a crowd otherwise left and came back every few seconds, and each return was a full spawn. Never applies to a
		/// pinned character (party, target, a fight) or to one within the viewer's engagement range, which come back at once.
		/// </summary>
		public static uint MinimumHiddenTicks = 300;

		/// <summary>The tick each character was taken out of each viewer's view by the budget (viewer → object → tick).</summary>
		private static readonly Dictionary<int, Dictionary<int, uint>> hiddenSinceByClientId = new Dictionary<int, Dictionary<int, uint>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>Per viewer, the characters within its engagement range on the last pass (never held out).</summary>
		private static readonly Dictionary<int, HashSet<int>> engagedByClientId = new Dictionary<int, HashSet<int>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// Per player, the characters it struck or was struck by, with the tick of the latest blow (viewer → object → tick).
		/// Kept by <see cref="NoteBlow"/>, read by the pin rule for <see cref="ObserverStreamingPolicy.BlowMemoryTicks"/>.
		/// </summary>
		private static readonly Dictionary<int, Dictionary<int, uint>> blowsByClientId = new Dictionary<int, Dictionary<int, uint>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>(viewer connection, struck or striking object) pairs noted since the last tick, admitted on the next post tick.</summary>
		private static readonly List<(NetworkConnection Viewer, NetworkObject Other)> pendingBlowAdmissions = new List<(NetworkConnection, NetworkObject)>();
		private static readonly List<int> expiredBlows = new List<int>();

		/// <summary>Longest scheduling pass since the last <see cref="ResetLongestPass"/>, milliseconds (a diagnostic, never simulation).</summary>
		public static double LongestPassMilliseconds { get; private set; }

		/// <summary>Starts a new measurement of <see cref="LongestPassMilliseconds"/>.</summary>
		public static void ResetLongestPass() => LongestPassMilliseconds = 0d;
		private static readonly List<ObserverStreamingPolicy.BudgetSlot> budgetSlots = new List<ObserverStreamingPolicy.BudgetSlot>();
		private static readonly List<int> budgetCandidateIndices = new List<int>();

		/// <summary>(viewer, observed) pairs the byte budget left out in the last pass.</summary>
		public static int LastPassByteEvicted { get; private set; }

		/// <summary>(viewer, observed) pairs the byte budget slowed in the last pass.</summary>
		public static int LastPassByteSlowed { get; private set; }

		/// <summary>
		/// The budget each ranked object is measured against, by object id. 0 means unlimited.
		/// </summary>
		/// <remarks>
		/// Keyed by object rather than by (viewer, object) because a budget is a property of the
		/// object's CLASSIFICATION, not of who is looking: every viewer measures a Titan against the
		/// Titan budget. Kept beside the ranks rather than looked up through the entry so that
		/// <see cref="IsWithinVisibilityBudget"/> stays a pair of dictionary probes on the hot path.
		/// </remarks>
		private static readonly Dictionary<int, int> budgetsByObjectId = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);
		private static TimeManager timeManager;
		private static uint nextPassTick;

		private struct Candidate
		{
			public ObserverStreamingEntry Entry;
			public float Score;
			public float Distance;
			/// <summary>Never evicted by the visibility budget; sorts ahead of everything else.</summary>
			public bool Pinned;
			/// <summary>Inside the viewer's engagement radius, so a candidate for full-rate updates.</summary>
			public bool Engaged;
			/// <summary>
			/// Actually engaged: fighting the viewer in either direction, or the viewer's current target. Only these are
			/// exempt from the byte budget; mere proximity is not, or a crowd inside the engagement radius (a town square)
			/// is never budgeted at all.
			/// </summary>
			public bool Fighting;
			/// <summary>
			/// A fight the viewer is in or could start now: fighting it in either direction, or its target when the viewer
			/// may harm it (<see cref="HarmRule.MayHarm"/>) or it is in combat. Unlike <see cref="Fighting"/>, a friendly
			/// character merely under the crosshair does not count. Read by <see cref="IsNearCombat"/>.
			/// </summary>
			public bool CombatRelevant;
		}

		/// <summary>Number of objects currently registered — characters and budgeted statics alike.</summary>
		public static int Count => registeredCount;

		/// <summary>Scene instances holding at least one registered object.</summary>
		public static int SceneCount => groups.Count;

		/// <summary>Entries the last pass read and refreshed (position, scene, relevance inputs): those of scenes with a player.</summary>
		public static int LastPassEntriesRefreshed { get; private set; }

		/// <summary>Scenes the last pass skipped because no player was in them.</summary>
		public static int LastPassQuietScenes { get; private set; }

		/// <summary>Entries the last pass stamped "no viewer": those of a scene that had just emptied.</summary>
		public static int LastPassEntriesStamped { get; private set; }

		/// <summary>Viewers ranked in the last pass.</summary>
		public static int LastPassViewers { get; private set; }

		/// <summary>(viewer, observed) pairs rate limited in the last pass.</summary>
		public static int LastPassLimitedPairs { get; private set; }

		/// <summary>Characters whose observer range was changed in the last pass.</summary>
		public static int LastPassRangeChanges { get; private set; }

		/// <summary>Characters pinned into a visibility budget in the last pass.</summary>
		public static int LastPassPinned { get; private set; }

		/// <summary>(viewer, observed) pairs excluded by the visibility budget in the last pass.</summary>
		public static int LastPassBudgetExcluded { get; private set; }

		/// <summary>
		/// Whether a character is inside a viewer's visibility budget.
		/// </summary>
		/// <remarks>
		/// The budget condition's whole implementation. <paramref name="hasRanking"/> distinguishes
		/// "ranked and excluded" from "no pass has run for this viewer yet" — the caller must not
		/// treat the second as a rejection, or everything stays hidden until the first pass lands.
		/// </remarks>
		/// <param name="viewerClientId">Client id of the viewing connection.</param>
		/// <param name="observedObjectId">Object id of the character being tested.</param>
		/// <param name="currentlyVisible">True when the viewer already observes it; widens the budget by the hysteresis.</param>
		/// <param name="hasRanking">False when this viewer has no ranking yet.</param>
		/// <returns>True when the character is inside the budget.</returns>
		public static bool IsWithinVisibilityBudget(int viewerClientId, int observedObjectId, bool currentlyVisible, out bool hasRanking)
		{
			bool within = IsWithinVisibilityBudgetRanked(viewerClientId, observedObjectId, currentlyVisible, out hasRanking);
			if (!hasRanking)
			{
				return within;
			}
			bool visible = HoldForMinimumVisibleTime(viewerClientId, observedObjectId, currentlyVisible, within);
			return HoldForMinimumHiddenTime(viewerClientId, observedObjectId, currentlyVisible, visible);
		}

		/// <summary>
		/// Keeps a character the budget took out of view out for at least <see cref="MinimumHiddenTicks"/>, unless it is pinned,
		/// within the viewer's engagement range, or now well inside the cut (<see cref="HoldStandingMargin"/>). Records the moment
		/// the budget takes a visible character out.
		/// </summary>
		private static bool HoldForMinimumHiddenTime(int viewerClientId, int observedObjectId, bool currentlyVisible, bool visible)
		{
			uint now = timeManager != null ? timeManager.LocalTick : 0u;
			if (currentlyVisible)
			{
				if (!visible)
				{
					if (!hiddenSinceByClientId.TryGetValue(viewerClientId, out Dictionary<int, uint> since))
					{
						hiddenSinceByClientId[viewerClientId] = since = new Dictionary<int, uint>(FishMMO.Core.KeyComparers.Int);
					}
					since[observedObjectId] = now;
				}
				return visible;
			}
			if (!visible || !hiddenSinceByClientId.TryGetValue(viewerClientId, out Dictionary<int, uint> hidden) ||
				!hidden.TryGetValue(observedObjectId, out uint hiddenAt))
			{
				return visible;
			}
			bool exempt = (pinnedByClientId.TryGetValue(viewerClientId, out HashSet<int> pinned) && pinned.Contains(observedObjectId)) ||
				(engagedByClientId.TryGetValue(viewerClientId, out HashSet<int> engaged) && engaged.Contains(observedObjectId)) ||
				// Now well inside what the viewer is shown: more relevant than characters it would be held out behind.
				(TryGetStanding(viewerClientId, observedObjectId, out float standing) && standing < 1f - HoldStandingMargin);
			if (!exempt && now - hiddenAt < MinimumHiddenTicks)
			{
				return false;
			}
			hidden.Remove(observedObjectId);
			return true;
		}

		/// <summary>
		/// Keeps a character the budget let in visible for at least <see cref="MinimumVisibleTicks"/> before the budget may take
		/// it out. Only the budget's own verdict is held: the distance condition still removes anything out of range, and a pin
		/// never reaches a "no" here.
		/// </summary>
		private static bool HoldForMinimumVisibleTime(int viewerClientId, int observedObjectId, bool currentlyVisible, bool within)
		{
			if (!currentlyVisible)
			{
				if (visibleSinceByClientId.TryGetValue(viewerClientId, out Dictionary<int, uint> stale))
				{
					stale.Remove(observedObjectId);
				}
				return within;
			}
			uint now = timeManager != null ? timeManager.LocalTick : 0u;
			if (!visibleSinceByClientId.TryGetValue(viewerClientId, out Dictionary<int, uint> since))
			{
				visibleSinceByClientId[viewerClientId] = since = new Dictionary<int, uint>(FishMMO.Core.KeyComparers.Int);
			}
			if (!since.TryGetValue(observedObjectId, out uint visibleAt))
			{
				since[observedObjectId] = visibleAt = now;
			}
			if (!within && now - visibleAt < MinimumVisibleTicks &&
				// Now well outside what the viewer is shown: it would be holding a place a more relevant character needs.
				!(TryGetStanding(viewerClientId, observedObjectId, out float standing) && standing > 1f + HoldStandingMargin))
			{
				return true;
			}
			return within;
		}

		private static bool IsWithinVisibilityBudgetRanked(int viewerClientId, int observedObjectId, bool currentlyVisible, out bool hasRanking)
		{
			hasRanking = rankedClientIds.Contains(viewerClientId);
			if (!hasRanking)
			{
				return false;
			}

			if (pinnedByClientId.TryGetValue(viewerClientId, out HashSet<int> pinned) &&
				pinned.Contains(observedObjectId))
			{
				return true;
			}

			// Left out by the viewer's byte budget (hysteresis already applied when it was decided).
			if (byteEvictedByClientId.TryGetValue(viewerClientId, out HashSet<int> evicted) &&
				evicted.Contains(observedObjectId))
			{
				return false;
			}

			if (!ranksByClientId.TryGetValue(viewerClientId, out Dictionary<int, int> ranks) ||
				!ranks.TryGetValue(observedObjectId, out int rank))
			{
				/* Ranked viewer, unranked object: out of range on this pass. Not the budget's
				 * business — the distance condition has already decided that, and rejecting here
				 * would be a second vote on the same question. */
				return true;
			}

			/* The budget of the observed object's own classification. An unranked object never
			 * reaches here, and a ranked one always has an entry, so the fallback only covers the
			 * legacy path where nothing declares a classification. */
			if (!budgetsByObjectId.TryGetValue(observedObjectId, out int budget))
			{
				budget = ObserverStreamingPolicy.VisibilityBudget;
			}
			if (budget <= 0)
			{
				return true;
			}
			if (currentlyVisible)
			{
				budget = Mathf.CeilToInt(budget * (1f + ObserverStreamingPolicy.VisibilityBudgetHysteresis));
			}
			return rank < budget;
		}

		/// <summary>
		/// Registers a character. Installs the entry as the object's observer send filter.
		/// </summary>
		public static ObserverStreamingEntry Register(NetworkObject networkObject, ICharacter character)
		{
			if (networkObject == null)
			{
				return null;
			}
			if (entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry existing))
			{
				/* An entry adopted by the budget condition before the character's own registration
				 * ran has no character behind it: it is never a viewer and scores no party, guild
				 * or combat. Spawn order (OnStartServer precedes the first observer rebuild) means
				 * this should not happen today, but pooling or a new spawn path must not be able to
				 * quietly demote a player to scenery. Replace rather than patch — the entry's
				 * cached inputs are rebuilt every pass anyway. */
				if (existing.Character != null || character == null)
				{
					return existing;
				}
				Unfile(existing);
				entriesByObject.Remove(networkObject);
			}

			return Adopt(networkObject, new ObserverStreamingEntry(networkObject, character));
		}

		/// <summary>Files an entry and starts the scheduler if this is the first one.</summary>
		private static ObserverStreamingEntry Adopt(NetworkObject networkObject, ObserverStreamingEntry entry)
		{
			entriesByObject[networkObject] = entry;
			File(entry);
			networkObject.ObserverSendFilter = entry;

			if (timeManager == null && networkObject.TimeManager != null)
			{
				timeManager = networkObject.TimeManager;
				timeManager.OnPostTick += OnPostTick;
				nextPassTick = timeManager.LocalTick;
			}
			return entry;
		}

		/// <summary>
		/// Test seam: files a registered entry again, after a test has changed what it is filed by — its scene, or whether
		/// it is a player (fixtures mark a bare entry as a viewer by reflection). The group's player count is taken on
		/// filing, so without this such an entry would not count as a viewer.
		/// </summary>
		internal static void Refile(ObserverStreamingEntry entry)
		{
			if (entry != null && entry.Group != null)
			{
				Unfile(entry);
				File(entry);
			}
		}

		/// <summary>Test seam: files an entry built without an object (see the entry's test constructor).</summary>
		internal static void AdoptProbe(ObserverStreamingEntry probe)
		{
			if (probe != null && probe.Group == null)
			{
				File(probe);
			}
		}

		/// <summary>
		/// Puts an entry in the group of its <see cref="ObserverStreamingEntry.SceneHandle"/>. An entry filed in a scene a
		/// pass has found empty, and which still has no player, is stamped "no viewer" at once: that is what the pass would
		/// have measured, and no pass will measure it while the scene stays empty.
		/// </summary>
		private static void File(ObserverStreamingEntry entry)
		{
			if (!groupsByScene.TryGetValue(entry.SceneHandle, out SceneGroup group))
			{
				group = spareGroups.Count > 0 ? spareGroups.Pop() : new SceneGroup();
				group.Handle = entry.SceneHandle;
				group.Slot = groups.Count;
				groups.Add(group);
				groupsByScene.Add(group.Handle, group);
			}
			entry.Group = group;
			entry.GroupSlot = group.Entries.Count;
			group.Entries.Add(entry);
			registeredCount++;
			if (entry.IsPlayer)
			{
				group.Players++;
			}
			else if (group.Quiet && group.Players == 0)
			{
				entry.MarkNoViewer();
			}
		}

		/// <summary>Takes an entry out of its group (order within a group means nothing), releasing the group when it empties.</summary>
		private static void Unfile(ObserverStreamingEntry entry)
		{
			SceneGroup group = entry.Group;
			if (group == null)
			{
				return;
			}
			List<ObserverStreamingEntry> list = group.Entries;
			int last = list.Count - 1;
			if (entry.GroupSlot != last)
			{
				ObserverStreamingEntry moved = list[last];
				list[entry.GroupSlot] = moved;
				moved.GroupSlot = entry.GroupSlot;
			}
			list.RemoveAt(last);
			entry.Group = null;
			registeredCount--;
			if (entry.IsPlayer)
			{
				group.Players--;
			}
			if (list.Count > 0)
			{
				return;
			}

			groupsByScene.Remove(group.Handle);
			int lastGroup = groups.Count - 1;
			if (group.Slot != lastGroup)
			{
				SceneGroup movedGroup = groups[lastGroup];
				groups[group.Slot] = movedGroup;
				movedGroup.Slot = group.Slot;
			}
			groups.RemoveAt(lastGroup);
			group.Players = 0;
			group.Quiet = false;
			group.Handle = default;
			spareGroups.Push(group);
		}

		/// <summary>
		/// Registers a classified object that nothing else registered — a dropped item, a waypoint.
		/// </summary>
		/// <remarks>
		/// <para>
		/// These have no <c>CharacterPredictionController</c> to register them from, so the call
		/// comes from <see cref="ObserverBudgetCondition"/> the first time the object is evaluated:
		/// that condition runs on the server for every object carrying the manager's defaults, and
		/// it already holds the <c>NetworkObject</c>. The first evaluation defers (the object is
		/// unranked, which is admitted) and the next scheduling pass ranks it — the same deferral a
		/// freshly connected viewer gets, and the reason neither shows as a pop-in.
		/// </para>
		/// <para>
		/// Only objects that declare a <see cref="ClassifiedDistanceCondition"/> are taken. Anything
		/// else has no budget to be measured against, and registering it would cost a per-pass
		/// position read for a decision that would always be "admit".
		/// </para>
		/// </remarks>
		/// <param name="networkObject">The object to track.</param>
		/// <returns>The entry, or null when the object is not classified.</returns>
		public static ObserverStreamingEntry RegisterObject(NetworkObject networkObject)
		{
			if (networkObject == null || entriesByObject.ContainsKey(networkObject))
			{
				return Get(networkObject);
			}

			/* Probe before building. This runs on every timed evaluation of every object that
			 * carries the manager's default conditions — for every connection — and almost all of
			 * those objects (scene props, ability objects) are unclassified. Constructing an entry
			 * just to discover that would allocate a dictionary and read a transform per
			 * evaluation, forever. */
			if (ObserverStreamingEntry.FindClassifiedCondition(networkObject) == null)
			{
				return null;
			}

			/* If the object is a character after all, register it as one: IsPlayer, party, guild
			 * and combat all come from the ICharacter, and an entry without it ranks as scenery. */
			networkObject.TryGetComponent(out ICharacter character);
			return Adopt(networkObject, new ObserverStreamingEntry(networkObject, character));
		}

		/// <summary>Unregisters a character, restoring its prefab range and removing the send filter.</summary>
		/// <remarks>
		/// A destroyed object is still looked up by reference: a pass over an empty scene never prunes, so an entry whose
		/// object goes away there must leave through this.
		/// </remarks>
		public static void Unregister(NetworkObject networkObject)
		{
			if (ReferenceEquals(networkObject, null) || !entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry entry))
			{
				return;
			}
			Detach(entry);
		}

		/// <summary>
		/// Removes one entry and undoes everything <see cref="Adopt"/> did to its object.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The single teardown, called from every removal path. It was not: the prune in
		/// <see cref="RunPass"/> dropped the entry from both collections and stopped there, so an
		/// object came back out of the pool with its <c>ObserverSendFilter</c> still pointing at a
		/// dead entry whose interval map was frozen at the last pass's values, with the density
		/// scaled range still applied, and with the scheduler still subscribed to
		/// <c>OnPostTick</c> after the last entry went. Latent rather than live only because the two
		/// static classifications ship without a <c>NetworkTransform</c> — nothing consults the
		/// stale filter — but the asymmetry is a trap for the first classified object that moves.
		/// </para>
		/// <para>
		/// A destroyed object gets the collection removals and nothing else: its cloned distance
		/// condition is gone with it, so there is no range to restore and no filter slot to clear.
		/// The dictionary key is still the same reference, so the removal finds it.
		/// </para>
		/// </remarks>
		/// <param name="entry">Entry to detach.</param>
		private static void Detach(ObserverStreamingEntry entry)
		{
			if (entry == null)
			{
				return;
			}

			NetworkObject networkObject = entry.NetworkObject;
			Unfile(entry);
			if (!ReferenceEquals(networkObject, null) &&
				entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry filed) && ReferenceEquals(filed, entry))
			{
				entriesByObject.Remove(networkObject);
			}

			entry.ClearIntervals();
			if (networkObject != null)
			{
				entry.ApplyRange(entry.BaseRange);
				if (ReferenceEquals(networkObject.ObserverSendFilter, entry))
				{
					networkObject.ObserverSendFilter = null;
				}
			}

			if (registeredCount == 0 && timeManager != null)
			{
				timeManager.OnPostTick -= OnPostTick;
				timeManager = null;
			}
		}

		/// <summary>Returns the entry for a registered object, or null.</summary>
		public static ObserverStreamingEntry Get(NetworkObject networkObject)
		{
			return networkObject != null && entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry entry) ? entry : null;
		}

		/// <summary>
		/// Distance from <paramref name="networkObject"/> to the nearest player in its scene, as
		/// measured by the last scheduling pass.
		/// </summary>
		/// <remarks>
		/// The proximity primitive server-side simulation should ask, in place of
		/// <c>NetworkObject.Observers</c>. Observer membership answers "who is this object being
		/// streamed to", which the visibility budget bounds — a monster outside every viewer's budget
		/// has no observers and is still standing in a crowd. This answers "how close is the nearest
		/// player", which is what a leash, a wake-up or an aggro sweep actually wants to know.
		/// <para>
		/// False when the object is not registered, or when no pass has measured it yet. Callers must
		/// not read that as "nobody is near": it is an unanswered question, and the answer arrives
		/// within one <c>RescheduleIntervalTicks</c>.
		/// </para>
		/// </remarks>
		/// <param name="networkObject">The object to measure from.</param>
		/// <param name="distance">Distance to the nearest player, or <c>PositiveInfinity</c> when the scene holds none.</param>
		/// <returns>True when a pass has measured this object.</returns>
		public static bool TryGetNearestViewerDistance(NetworkObject networkObject, out float distance)
		{
			ObserverStreamingEntry entry = Get(networkObject);
			if (entry == null || !entry.HasViewerMeasurement)
			{
				distance = ObserverStreamingEntry.NoViewerDistance;
				return false;
			}
			distance = entry.NearestViewerDistance;
			return true;
		}

		/// <summary>
		/// Declares the farthest nearest-player distance a reader of <see cref="TryGetNearestViewerDistance"/> compares
		/// against (squared, as the AI's LOD bands are authored). Within the largest one declared, the measurement is
		/// exactly the distance to the nearest player; beyond it, it is some distance beyond it (possibly
		/// <see cref="ObserverStreamingEntry.NoViewerDistance"/>), which every such comparison reads the same way.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Each viewer only measures the objects within this reach (and its ranking ranges) instead of every object in
		/// the scene. Until anything declares a reach the measurement is exact at every distance, as it always was.
		/// </para>
		/// <para>
		/// The reach only grows: a reader must declare before the object it reads is first measured (an asset's load is
		/// early enough), and nothing can take reach away from a reader that already declared.
		/// </para>
		/// </remarks>
		/// <param name="sqrDistance">Squared distance, metres². Infinity or NaN keeps every distance exact.</param>
		public static void RequireViewerProximity(float sqrDistance)
		{
			if (float.IsNaN(sqrDistance))
			{
				sqrDistance = float.PositiveInfinity;
			}
			if (sqrDistance > requiredProximitySqr)
			{
				requiredProximitySqr = sqrDistance;
			}
		}

		/// <summary>
		/// How far each viewer measures, metres: the declared reach with a margin (so a distance whose square rounds onto
		/// a declared band edge is still measured), or infinity while nothing has declared one.
		/// </summary>
		internal static float ViewerProximityReach =>
			requiredProximitySqr < 0f ? float.PositiveInfinity : Mathf.Sqrt(requiredProximitySqr) * 1.001f + 1f;

		/// <summary>Reusable rank map for one viewer, cleared rather than reallocated.</summary>
		private static Dictionary<int, int> RanksFor(int clientId)
		{
			if (!ranksByClientId.TryGetValue(clientId, out Dictionary<int, int> ranks))
			{
				ranks = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);
				ranksByClientId[clientId] = ranks;
			}
			ranks.Clear();
			return ranks;
		}

		/// <summary>Reusable pin set for one viewer, cleared rather than reallocated.</summary>
		private static HashSet<int> PinsFor(int clientId)
		{
			if (!pinnedByClientId.TryGetValue(clientId, out HashSet<int> pins))
			{
				pins = new HashSet<int>();
				pinnedByClientId[clientId] = pins;
			}
			pins.Clear();
			return pins;
		}

		/// <summary>Drops every registration. For tests and server shutdown.</summary>
		/// <remarks>
		/// Through <see cref="Detach"/> rather than <see cref="Unregister"/>, which takes the object
		/// and so cannot remove an entry whose object has already been destroyed — exactly the entries
		/// a shutdown is most likely to be holding.
		/// </remarks>
		public static void Clear()
		{
			// The last group first: detaching its last entry releases it, and the group before it is then the last.
			for (int g = groups.Count - 1; g >= 0; --g)
			{
				List<ObserverStreamingEntry> list = groups[g].Entries;
				for (int i = list.Count - 1; i >= 0; --i)
				{
					Detach(list[i]);
				}
			}
			entriesByObject.Clear();
			movedEntries.Clear();
			ranksByClientId.Clear();
			standingsByClientId.Clear();
			rankedClientIds.Clear();
			budgetsByObjectId.Clear();
			pinnedByClientId.Clear();
			byteEvictedByClientId.Clear();
			visibleSinceByClientId.Clear();
			nearCombatClientIds.Clear();
			hiddenSinceByClientId.Clear();
			engagedByClientId.Clear();
			blowsByClientId.Clear();
			pendingBlowAdmissions.Clear();
			BlowClockOverride = null;
			ComputeSceneOverride = null;
		}

		private static void OnPostTick()
		{
			if (timeManager == null)
			{
				return;
			}
			AdmitPendingBlows();
			uint tick = timeManager.LocalTick;
			if ((int)(tick - nextPassTick) < 0)
			{
				return;
			}
			nextPassTick = tick + ObserverStreamingPolicy.RescheduleIntervalTicks;
			RunPass();
		}

		/// <summary>
		/// Records a blow between two characters (server only): each player involved gets the other pinned into its view
		/// at once, without waiting for the next pass, and kept pinned for <see cref="ObserverStreamingPolicy.BlowMemoryTicks"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The pass's own fight pin reads loot credit (<c>IsFoughtBy</c>), which only players earn, so a monster striking a
		/// player who had not yet struck back was not a fight to it: a crowd could keep the monster out of its victim's
		/// view while it hit them. And a pin waited for the next pass, up to half a second, before the attacker appeared.
		/// </para>
		/// <para>
		/// Deferred to this registry's post tick rather than rebuilding observers inside the damage call, which runs in the
		/// middle of an ability's tick work.
		/// </para>
		/// </remarks>
		public static void NoteBlow(NetworkObject attacker, NetworkObject victim)
		{
			if (attacker == null || victim == null || attacker == victim || !HasBlowClock)
			{
				return;
			}
			NoteBlowFor(victim, attacker);
			NoteBlowFor(attacker, victim);
		}

		private static void NoteBlowFor(NetworkObject viewer, NetworkObject other)
		{
			if (!entriesByObject.TryGetValue(viewer, out ObserverStreamingEntry viewerEntry) || !viewerEntry.IsPlayer)
			{
				return;
			}
			NetworkConnection connection = viewer.Owner;
			if (connection == null || !connection.IsValid)
			{
				return;
			}
			if (!blowsByClientId.TryGetValue(connection.ClientId, out Dictionary<int, uint> blows))
			{
				blowsByClientId[connection.ClientId] = blows = new Dictionary<int, uint>(FishMMO.Core.KeyComparers.Int);
			}
			bool known = blows.ContainsKey(other.ObjectId);
			blows[other.ObjectId] = BlowClockTick;
			if (!known || !other.Observers.Contains(connection))
			{
				pendingBlowAdmissions.Add((connection, other));
			}
		}

		/// <summary>
		/// True when <paramref name="viewer"/> should be kept current on the resources (health, mana, stamina) of the
		/// object: its target, anything pinned (party, fights, own pets), anything within reach of its abilities, or
		/// anything it struck or was struck by. False for everyone else, who has no bar for it.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Reach, not just the bars on screen: the viewer's own hits are predicted against its copy of the victim's health
		/// (PredictedCombatEvents), so anything it could strike must be current before the first blow.
		/// </para>
		/// <para>
		/// The target is read live from the viewer's entry rather than from the last pass's pins, so a newly hovered
		/// character's bar is brought current on the next resource scan instead of up to a pass later. True whenever the
		/// viewer has not been ranked yet (no pass since it arrived) or <see cref="ObserverStreamingPolicy.ResourceInterest"/> is off.
		/// </para>
		/// </remarks>
		public static bool WantsLiveResources(NetworkConnection viewer, int objectId)
		{
			if (!ObserverStreamingPolicy.ResourceInterest || viewer == null || !rankedClientIds.Contains(viewer.ClientId))
			{
				return true;
			}
			int clientId = viewer.ClientId;
			NetworkObject viewerObject = viewer.FirstObject;
			if (viewerObject != null && entriesByObject.TryGetValue(viewerObject, out ObserverStreamingEntry viewerEntry) &&
				viewerEntry.CurrentTargetObjectId == objectId)
			{
				return true;
			}
			return (pinnedByClientId.TryGetValue(clientId, out HashSet<int> pinned) && pinned.Contains(objectId)) ||
				(engagedByClientId.TryGetValue(clientId, out HashSet<int> engaged) && engaged.Contains(objectId)) ||
				HasRecentBlow(clientId, objectId);
		}

		/// <summary>True when the viewer struck or was struck by the object within <see cref="ObserverStreamingPolicy.BlowMemoryTicks"/>.</summary>
		public static bool HasRecentBlow(int viewerClientId, int objectId)
		{
			return HasBlowClock &&
				blowsByClientId.TryGetValue(viewerClientId, out Dictionary<int, uint> blows) &&
				blows.TryGetValue(objectId, out uint tick) &&
				BlowClockTick - tick <= ObserverStreamingPolicy.BlowMemoryTicks;
		}

		/// <summary>Stands in for the server's tick in the blow memory, for tests without a NetworkManager. Null uses the server's.</summary>
		public static uint? BlowClockOverride { get; set; }
		private static bool HasBlowClock => BlowClockOverride.HasValue || timeManager != null;
		private static uint BlowClockTick => BlowClockOverride ?? (timeManager != null ? timeManager.LocalTick : 0u);

		/// <summary>Pins each pending (viewer, other) pair and asks FishNet to re-test that pair now.</summary>
		private static void AdmitPendingBlows()
		{
			if (pendingBlowAdmissions.Count == 0)
			{
				return;
			}
			for (int i = 0; i < pendingBlowAdmissions.Count; ++i)
			{
				(NetworkConnection viewer, NetworkObject other) = pendingBlowAdmissions[i];
				if (viewer == null || !viewer.IsActive || other == null || !other.IsSpawned || other.Observers.Contains(viewer))
				{
					continue;
				}
				if (!pinnedByClientId.TryGetValue(viewer.ClientId, out HashSet<int> pins))
				{
					pinnedByClientId[viewer.ClientId] = pins = new HashSet<int>();
				}
				pins.Add(other.ObjectId);
				other.NetworkManager.ServerManager.Objects.RebuildObservers(other, viewer);
			}
			pendingBlowAdmissions.Clear();
		}

		/// <summary>Drops blows older than <see cref="ObserverStreamingPolicy.BlowMemoryTicks"/>, and those of viewers that are gone.</summary>
		private static void PruneBlows()
		{
			if (blowsByClientId.Count == 0 || !HasBlowClock)
			{
				return;
			}
			uint now = BlowClockTick;
			prunedViewers.Clear();
			foreach (KeyValuePair<int, Dictionary<int, uint>> viewer in blowsByClientId)
			{
				expiredBlows.Clear();
				foreach (KeyValuePair<int, uint> blow in viewer.Value)
				{
					if (now - blow.Value > ObserverStreamingPolicy.BlowMemoryTicks)
					{
						expiredBlows.Add(blow.Key);
					}
				}
				for (int i = 0; i < expiredBlows.Count; ++i)
				{
					viewer.Value.Remove(expiredBlows[i]);
				}
				if (viewer.Value.Count == 0)
				{
					prunedViewers.Add(viewer.Key);
				}
			}
			for (int i = 0; i < prunedViewers.Count; ++i)
			{
				blowsByClientId.Remove(prunedViewers[i]);
			}
			prunedViewers.Clear();
		}

		/// <summary>
		/// Runs one scheduling pass over every registered character. Public so a server can
		/// force a pass after a bulk change (a load boundary) and so tests can drive it.
		/// </summary>
		public static void RunPass()
		{
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			FishNet.Managing.Timing.TickPhaseClock.Stamp spotStart = FishNet.Managing.Timing.TickPhaseClock.Now();
			using (Markers.Pass.Auto())
			{
				RunPassCore();
			}
			FishNet.Managing.Timing.TickPhaseClock.AddSpot(FishNet.Managing.Timing.TickPhaseClock.Spot.ObserverPass, spotStart);
			double milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000d / System.Diagnostics.Stopwatch.Frequency;
			if (milliseconds > LongestPassMilliseconds)
			{
				LongestPassMilliseconds = milliseconds;
			}
			PruneVisibleSince();
			PruneBlows();
		}

		/// <summary>Drops the visible-since records of viewers no longer ranked (gone).</summary>
		private static void PruneVisibleSince()
		{
			if (visibleSinceByClientId.Count == 0)
			{
				return;
			}
			prunedViewers.Clear();
			foreach (int clientId in visibleSinceByClientId.Keys)
			{
				if (!rankedClientIds.Contains(clientId))
				{
					prunedViewers.Add(clientId);
				}
			}
			for (int i = 0; i < prunedViewers.Count; ++i)
			{
				visibleSinceByClientId.Remove(prunedViewers[i]);
			}
			PruneHiddenSince();
		}

		private static readonly List<int> expiredHidden = new List<int>();

		/// <summary>Drops hidden-since records of viewers gone, and records old enough to hold nothing any more.</summary>
		private static void PruneHiddenSince()
		{
			uint now = timeManager != null ? timeManager.LocalTick : 0u;
			prunedViewers.Clear();
			foreach (KeyValuePair<int, Dictionary<int, uint>> viewer in hiddenSinceByClientId)
			{
				if (!rankedClientIds.Contains(viewer.Key))
				{
					prunedViewers.Add(viewer.Key);
					continue;
				}
				expiredHidden.Clear();
				foreach (KeyValuePair<int, uint> entry in viewer.Value)
				{
					if (now - entry.Value >= MinimumHiddenTicks)
					{
						expiredHidden.Add(entry.Key);
					}
				}
				for (int i = 0; i < expiredHidden.Count; ++i)
				{
					viewer.Value.Remove(expiredHidden[i]);
				}
			}
			for (int i = 0; i < prunedViewers.Count; ++i)
			{
				hiddenSinceByClientId.Remove(prunedViewers[i]);
				engagedByClientId.Remove(prunedViewers[i]);
			}
		}

		private static readonly List<int> prunedViewers = new List<int>();

		/// <remarks>
		/// <para>
		/// Entries stay grouped by scene between passes (cross-scene distances are meaningless, and no viewer ever ranks
		/// an object of another scene), and each group counts its players. A scene with no player in it has no viewer, so
		/// nothing in it can be ranked and no AI can be near one: its entries are stamped "no viewer" once, when a pass
		/// first finds it empty (dropping any whose object is gone), and from then on the pass reads nothing of them — no spawn state, transform or scene, no
		/// density, no grid — until a player is filed there. A server keeps whole scenes of NPCs loaded with nobody in them.
		/// </para>
		/// <para>
		/// The stamp holds because only a pass over an occupied scene writes the measurement, and an entry filed into a
		/// scene still empty is stamped on filing. The first pass after a player arrives refreshes and computes the whole
		/// scene, exactly as every pass over an occupied scene does.
		/// </para>
		/// <para>
		/// In an occupied scene the scene is still read from every entry, since an object can be moved to another scene
		/// with no event to say so; one that has is re-filed before any scene is computed. In an empty one the scene
		/// read at registration stands: no spawned object is moved between scenes in this project (every scene move
		/// happens before the spawn, and the pool keeps only despawned objects), and despawning unregisters.
		/// </para>
		/// </remarks>
		internal static void RunPassCore()
		{
			LastPassViewers = 0;
			LastPassLimitedPairs = 0;
			LastPassRangeChanges = 0;
			LastPassPinned = 0;
			LastPassBudgetExcluded = 0;
			LastPassByteEvicted = 0;
			LastPassByteSlowed = 0;
			LastPassEntriesRefreshed = 0;
			LastPassQuietScenes = 0;
			LastPassEntriesStamped = 0;
			rankedClientIds.Clear();
			budgetsByObjectId.Clear();
			nearCombatClientIds.Clear();
			passSerial++;

			/* Occupied scenes: prune despawned objects, refresh cached inputs, and notice any object now in another scene.
			 * Last group first, as a group that empties is released by moving the last group into its slot. */
			for (int g = groups.Count - 1; g >= 0; --g)
			{
				if (g < groups.Count && groups[g].Players > 0)
				{
					RefreshGroup(groups[g], true);
				}
			}

			for (int i = 0; i < movedEntries.Count; ++i)
			{
				(ObserverStreamingEntry moved, SceneHandle scene) = movedEntries[i];
				if (moved.Group == null)
				{
					continue;
				}
				Unfile(moved);
				moved.SceneHandle = scene;
				File(moved);
			}
			movedEntries.Clear();

			for (int g = groups.Count - 1; g >= 0; --g)
			{
				if (g >= groups.Count)
				{
					continue;
				}
				SceneGroup group = groups[g];
				if (group.Players > 0)
				{
					// Entries filed here by a move above, or all of them when a player moved in: none was refreshed yet.
					RefreshGroup(group, false);
				}
				if (group.Entries.Count == 0)
				{
					continue;
				}
				if (group.Players == 0)
				{
					if (!group.Quiet)
					{
						StampNoViewer(group);
					}
					if (group.Entries.Count > 0)
					{
						LastPassQuietScenes++;
					}
					continue;
				}
				group.Quiet = false;

				if (ComputeSceneOverride != null)
				{
					ComputeSceneOverride(group.Entries);
				}
				else
				{
					ComputeScene(group.Entries);
				}
			}
		}

		/// <summary>Density ranges, then ranking for every viewer, for one occupied scene.</summary>
		/// <remarks>Kept out of <see cref="RunPassCore"/>, and never inlined, so the profiler markers are reached only here.</remarks>
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		private static void ComputeScene(List<ObserverStreamingEntry> sceneEntries)
		{
			using (Markers.Density.Auto())
			{
				ApplyDensityRanges(sceneEntries);
			}
			using (Markers.Rank.Auto())
			{
				RankForViewers(sceneEntries);
			}
		}

		/// <summary>
		/// Refreshes each entry of an occupied scene not yet refreshed this pass, dropping those whose object is gone.
		/// With <paramref name="checkScene"/>, an entry found in another scene is set aside for re-filing instead.
		/// </summary>
		private static void RefreshGroup(SceneGroup group, bool checkScene)
		{
			List<ObserverStreamingEntry> list = group.Entries;
			// Last first: a removal moves the last entry, already visited, into the removed one's slot.
			for (int i = list.Count - 1; i >= 0; --i)
			{
				ObserverStreamingEntry entry = list[i];
				if (entry.RefreshedOnPass == passSerial)
				{
					continue;
				}
				if (!entry.IsLive)
				{
					Detach(entry);
					continue;
				}
				if (checkScene)
				{
					SceneHandle scene = entry.ReadLiveScene();
					if (scene != group.Handle)
					{
						movedEntries.Add((entry, scene));
						continue;
					}
				}
				entry.RefreshForPass();
				entry.ClearIntervals();
				entry.RefreshedOnPass = passSerial;
				LastPassEntriesRefreshed++;
			}
		}

		/// <summary>
		/// Stamps every entry of a scene with no player "no viewer", and marks the scene to be skipped. Entries whose object
		/// is gone are dropped here, the last time the pass looks at this scene until a player arrives (a managed check:
		/// despawning normally unregisters before this).
		/// </summary>
		private static void StampNoViewer(SceneGroup group)
		{
			List<ObserverStreamingEntry> list = group.Entries;
			// Last first: a removal moves the last entry, already visited, into the removed one's slot.
			for (int i = list.Count - 1; i >= 0; --i)
			{
				ObserverStreamingEntry entry = list[i];
				if (!entry.IsLive)
				{
					Detach(entry);
					continue;
				}
				entry.MarkNoViewer();
				LastPassEntriesStamped++;
			}
			// A group whose every entry was dropped has been released (and may be reused): leave it as released.
			if (list.Count > 0)
			{
				group.Quiet = true;
			}
		}

		/// <summary>
		/// Counts neighbours within <see cref="ObserverStreamingPolicy.DensityRadius"/> with a
		/// uniform grid (3×3 cells of that size is a conservative superset of the radius) and
		/// applies the scaled range to each character.
		/// </summary>
		private static void ApplyDensityRanges(List<ObserverStreamingEntry> sceneEntries)
		{
			float cellSize = Mathf.Max(1f, ObserverStreamingPolicy.DensityRadius);
			cellCounts.Clear();
			neighbourhoodCounts.Clear();
			for (int i = 0; i < sceneEntries.Count; ++i)
			{
				/* Only characters are crowd. Items and waypoints are in this list to be budgeted,
				 * and a field of dropped loot must not read as a dense town and shrink the ranges of
				 * the players standing in it. */
				if (sceneEntries[i].Character == null)
				{
					continue;
				}
				long key = CellKey(sceneEntries[i].Position, cellSize);
				cellCounts.TryGetValue(key, out int count);
				cellCounts[key] = count + 1;
			}

			for (int i = 0; i < sceneEntries.Count; ++i)
			{
				ObserverStreamingEntry entry = sceneEntries[i];
				if (!entry.HasDistanceCondition)
				{
					continue;
				}

				int cx = Mathf.FloorToInt(entry.Position.x / cellSize);
				int cz = Mathf.FloorToInt(entry.Position.z / cellSize);
				/* Everyone in a cell has the same 3x3 sum, and spawners pack NPCs into few cells: summed once
				 * per occupied cell, not nine probes per character. */
				long cellKey = CellKey(cx, cz);
				if (!neighbourhoodCounts.TryGetValue(cellKey, out int neighbourhood))
				{
					neighbourhood = 0;
					for (int dx = -1; dx <= 1; ++dx)
					{
						for (int dz = -1; dz <= 1; ++dz)
						{
							if (cellCounts.TryGetValue(CellKey(cx + dx, cz + dz), out int count))
							{
								neighbourhood += count;
							}
						}
					}
					neighbourhoodCounts.Add(cellKey, neighbourhood);
				}
				int neighbours = neighbourhood - 1; // exclude self

				float range = ObserverStreamingPolicy.ScaledRange(entry.BaseRange, Mathf.Max(0, neighbours));

				/* A fight holds the line the pins promise. The engaged/target pins only answer the
				 * BUDGET condition; this per-object range feeds the DISTANCE condition, which the
				 * pins never see — so an unfloored density shrink could cut an in-combat character's
				 * range to a fraction of ability reach and despawn them from their own attacker's
				 * client mid-fight, the exact eviction the pin comment below claims is closed.
				 * Floored at the engagement ceiling (never above the authored base): crowds still
				 * shrink spectators, but a character in combat stays resolvable to everyone inside
				 * the range abilities can actually reach. */
				if (entry.InCombat)
				{
					range = Mathf.Max(range, Mathf.Min(entry.BaseRange, ObserverStreamingPolicy.EngagementRangeCeiling));
				}

				if (entry.ApplyRange(range))
				{
					LastPassRangeChanges++;
				}
			}
		}

		/// <summary>
		/// For every player in the scene, ranks the characters it observes and rate limits all
		/// but the top <see cref="ObserverStreamingPolicy.FullRateObserverCap"/>.
		/// </summary>
		private static void RankForViewers(List<ObserverStreamingEntry> sceneEntries)
		{
			int rateCap = ObserverStreamingPolicy.FullRateObserverCap;
			int engagedBudget = ObserverStreamingPolicy.EngagedFullRateBudget;
			byte engagedOverflow = ObserverStreamingPolicy.EngagedOverflowInterval;

			/* Objects admitted from farther than WideRangeThreshold (Titans) are read by every viewer, as
			 * before; everything else goes in a grid whose cell is the widest range among them, so a viewer's
			 * query is a few cells. Ranges are fixed for the rest of the pass (ApplyDensityRanges ran first). */
			gridEntries.Clear();
			gridPositions.Clear();
			wideEntries.Clear();
			gridMaxAdmittingRange = 0f;
			gridHasUnrangedObjects = false;
			for (int i = 0; i < sceneEntries.Count; ++i)
			{
				ObserverStreamingEntry entry = sceneEntries[i];
				bool ranged = entry.HasDistanceCondition && entry.AppliedRange > 0f;
				if (ranged && entry.AppliedRange > ObserverStreamingPolicy.WideRangeThreshold)
				{
					wideEntries.Add(entry);
					continue;
				}
				gridEntries.Add(entry);
				gridPositions.Add(entry.Position);
				if (ranged)
				{
					gridMaxAdmittingRange = Mathf.Max(gridMaxAdmittingRange, entry.AppliedRange);
				}
				else
				{
					gridHasUnrangedObjects = true;
				}
			}
			proximityReach = ViewerProximityReach;
			using (Markers.Grid.Auto())
			{
				grid.Build(gridPositions, Mathf.Max(MinimumGridCell, gridMaxAdmittingRange));
			}

			for (int v = 0; v < sceneEntries.Count; ++v)
			{
				ObserverStreamingEntry viewer = sceneEntries[v];
				if (!viewer.IsPlayer)
				{
					continue;
				}
				NetworkObject viewerObject = viewer.NetworkObject;
				NetworkConnection viewerConnection = ReferenceEquals(viewerObject, null) ? null : viewerObject.Owner;
				if (viewerConnection == null || !viewerConnection.IsValid)
				{
					continue;
				}

				LastPassViewers++;
				candidates.Clear();
				float viewerRange = viewer.AppliedRange > 0f ? viewer.AppliedRange : ObserverStreamingPolicy.DensityRadius;
				float engagementRange = ObserverStreamingPolicy.ResolveEngagementRange(viewer.LongestAbilityRange);
				long viewerTargetId = viewer.CurrentTargetObjectId;

				Dictionary<int, int> ranks = RanksFor(viewerConnection.ClientId);
				HashSet<int> pins = PinsFor(viewerConnection.ClientId);
				if (!engagedByClientId.TryGetValue(viewerConnection.ClientId, out HashSet<int> engagedNow))
				{
					engagedByClientId[viewerConnection.ClientId] = engagedNow = new HashSet<int>();
				}
				engagedNow.Clear();

				/* Only the objects that could pass a test below are read: the grid's query reaches the widest
				 * range that admits a grid object and the proximity the AI asks about, and the wide-range objects
				 * (Titans) are all read. Every object left out is beyond all of those, so it would have been
				 * skipped by the range filter and its distance would not have changed a nearest-viewer answer
				 * anyone reads (see RequireViewerProximity). */
				using (Markers.Query.Auto())
				{
					float queryRange = Mathf.Max(gridMaxAdmittingRange, gridHasUnrangedObjects ? viewerRange : 0f);
					grid.Query(viewer.Position, Mathf.Max(queryRange, proximityReach), nearby);
				}
				for (int n = 0; n < nearby.Count; ++n)
				{
					Consider(viewer, gridEntries[nearby[n]], viewerRange, engagementRange, viewerTargetId, pins);
				}
				for (int w = 0; w < wideEntries.Count; ++w)
				{
					Consider(viewer, wideEntries[w], viewerRange, engagementRange, viewerTargetId, pins);
				}

				for (int c = 0; c < candidates.Count; ++c)
				{
					if (candidates[c].Engaged)
					{
						engagedNow.Add(candidates[c].Entry.NetworkObject.ObjectId);
					}
				}
				if (IsNearCombat(viewer.InCombat, candidates))
				{
					nearCombatClientIds.Add(viewerConnection.ClientId);
				}
				RankCandidates(viewerConnection, ranks, rateCap, engagedBudget, engagedOverflow);
				rankedClientIds.Add(viewerConnection.ClientId);
			}
		}

		/// <summary>
		/// A viewer is near combat when it is in combat itself, any candidate is fighting it, or its target is one it may
		/// harm or one already fighting.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Not merely "has a target". The target is whatever character is under the crosshair (TargetController reports
		/// the hovered one), so in a crowd a player walking through town always had one, and the idle send interval never
		/// engaged: the 11-15 simulate run measured 0% of player ticks on it, against 91% the run before.
		/// </para>
		/// <para>
		/// Not "a character in combat within the engagement range" either. A bystander watching someone else's fight sees it
		/// at the idle interval (100 ms batches instead of 67 ms); the moment anyone in it targets, strikes or is struck by
		/// the viewer, the viewer is part of it and back at the full rate. Measured with the old rule: a player standing
		/// at the edge of a 100-character fight was on the idle interval 2% of the time.
		/// </para>
		/// </remarks>
		private static bool IsNearCombat(bool viewerInCombat, List<Candidate> viewerCandidates)
		{
			if (viewerInCombat)
			{
				return true;
			}
			for (int i = 0; i < viewerCandidates.Count; ++i)
			{
				Candidate candidate = viewerCandidates[i];
				if (candidate.CombatRelevant)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// One (viewer, object) pair: notes the viewer's distance on the object and, inside the range that admits it,
		/// adds it as a ranking candidate (pinned where the viewer must never lose it).
		/// </summary>
		private static void Consider(ObserverStreamingEntry viewer, ObserverStreamingEntry observed, float viewerRange, float engagementRange, long viewerTargetId, HashSet<int> pins)
		{
			if (ReferenceEquals(observed, viewer))
			{
				return;
			}

			/* Candidacy by DISTANCE, not by current observer membership.
			 *
			 * Ranking only what the viewer already observes would deadlock the visibility
			 * budget: a character that is not yet an observer would never be ranked, the
			 * budget condition would never admit it, and it could never become an observer.
			 *
			 * Measured against the OBSERVED character's applied range, because that is the
			 * range its DistanceCondition admits this viewer by — density scaling is
			 * per-object, so the viewer's own range can be much smaller. Filtering by the
			 * viewer's range left every (in observed's range, outside viewer's range) pair
			 * unranked, and the budget condition admits ranked-viewer/unranked-object pairs
			 * unconditionally on the premise that "unranked" means "out of range" — so those
			 * characters bypassed both the visibility budget and the full-rate cap. */
			float distance = Vector3.Distance(viewer.Position, observed.Position);

			/* Recorded BEFORE the range filter, and so a true proximity measurement rather
			 * than a restatement of who can see whom. AIController reads it to answer "is any
			 * player near", a question it used to answer from NetworkObject.Observers — a
			 * BANDWIDTH set, emptied by the visibility budget, which made a budget-evicted
			 * monster full-heal, drop its threat table and reset its boss phases with players
			 * standing next to it. */
			observed.NoteViewerDistance(distance);

			float admittingRange = observed.HasDistanceCondition && observed.AppliedRange > 0f
				? observed.AppliedRange
				: viewerRange;
			if (distance > admittingRange)
			{
				return;
			}

			bool sameParty = viewer.PartyID != 0 && viewer.PartyID == observed.PartyID;
			bool sameGuild = viewer.GuildID != 0 && viewer.GuildID == observed.GuildID;

			/* Pins: never evicted, whatever the crowd.
			 *
			 * Party members inside the ability ceiling, because a group that cannot see each
			 * other cannot play together; the character the viewer currently targets,
			 * because losing your target mid-fight is the worst possible moment for a
			 * despawn; and anything the viewer is ACTUALLY FIGHTING, which is the case the
			 * first two miss.
			 *
			 * That third one closes a real hole. An enemy that is neither targeted nor a
			 * party member could be evicted by the budget mid-fight — and a despawned victim
			 * takes its combat reports with it, because CharacterDamageController.
			 * FlushCombatEvents broadcasts to the VICTIM's observers. The player then sees
			 * no damage numbers at all, and their own predicted numbers grey out as
			 * unconfirmed after a second, while every hit is landing. Nothing about that
			 * reads as "the server stopped sending me this creature".
			 *
			 * Both directions, because either one means a fight: the viewer has damaged the
			 * observed character, or the observed character has damaged the viewer. Bounded
			 * by the ability ceiling like the party pin, so a fight that has genuinely moved
			 * out of range stops holding a slot.
			 *
			 * Pins still occupy budget slots, so a player fighting several enemies simply
			 * leaves fewer slots for strangers — which is the right trade. */
			bool engagedWith = (observed.InCombat &&
				distance <= ObserverStreamingPolicy.EngagementRangeCeiling &&
				viewer.Character != null &&
				observed.Character != null &&
				(observed.IsFoughtBy(viewer.Character.ID) ||
				 viewer.IsFoughtBy(observed.Character.ID))) ||
				/* A blow in either direction (NoteBlow), whoever struck it: loot credit above is only earned by players, so
				 * a monster that struck the viewer is a fight only through this. Not gated on InCombat, which a pause in
				 * the fight can drop before the blow memory runs out. */
				(distance <= ObserverStreamingPolicy.EngagementRangeCeiling &&
				 viewer.NetworkObject.Owner != null &&
				 HasRecentBlow(viewer.NetworkObject.Owner.ClientId, observed.NetworkObject.ObjectId));

			/* The target pin is bounded by the engagement ceiling like the other two.
			 * Previously implicit (hover targeting reaches 50 m at most), it has to be
			 * explicit now that the id can be client-reported: a forged or stale id naming
			 * something across the map must not hold a budget slot. */
			bool targeted = viewerTargetId != 0 &&
				observed.NetworkObject.ObjectId == viewerTargetId &&
				distance <= ObserverStreamingPolicy.EngagementRangeCeiling;
			/* The viewer's own pets, inside the ceiling. The owner commands them and reads their health on the pet panel;
			 * evicted by a crowd, a pet was despawned on its owner's client and spawned again as a new object, and the
			 * panel stayed on the old one: frozen at full health while the pinned target frame, reading the new one, showed
			 * it at 65%. */
			bool ownPet = viewer.Character != null &&
				observed.Character is NPC companion &&
				companion.CompanionOwner != null &&
				companion.CompanionOwner.ID == viewer.Character.ID &&
				distance <= ObserverStreamingPolicy.EngagementRangeCeiling;
			bool pinned = (sameParty && distance <= ObserverStreamingPolicy.EngagementRangeCeiling) ||
				targeted ||
				engagedWith ||
				ownPet;
			if (pinned)
			{
				pins.Add(observed.NetworkObject.ObjectId);
				LastPassPinned++;
			}

			candidates.Add(new Candidate
			{
				Entry = observed,
				Score = ObserverStreamingPolicy.Score(observed.InCombat, sameParty, sameGuild, distance, viewerRange),
				Distance = distance,
				Pinned = pinned,
				Engaged = distance <= engagementRange,
				Fighting = engagedWith || targeted,
				CombatRelevant = engagedWith ||
					(targeted && ObserverStreamingPolicy.TargetMeansCombat(observed.InCombat,
						viewer.Character != null && observed.Character != null &&
						// Prey and territorial wildlife may be hunted but never come for anyone: hovering a deer is no fight.
						WildlifeRules.RoleOf(observed.Character) is WildlifeRole wild &&
						(wild == WildlifeRole.None || wild == WildlifeRole.Predator) &&
						HarmRule.MayHarm(viewer.Character, observed.Character, out _))),
			});
		}

		/// <summary>
		/// Sorts one viewer's candidates (a total order, so the result does not depend on the order they were found in),
		/// ranks each within its classification and rate limits all but the most relevant.
		/// </summary>
		private static void RankCandidates(NetworkConnection viewerConnection, Dictionary<int, int> ranks, int rateCap, int engagedBudget, byte engagedOverflow)
		{
			using (Markers.Sort.Auto())
			{
				candidates.Sort(CandidateOrder);
			}

			/* Rank within classification, so each kind is measured against its own budget.
			 * classRanks is reset per viewer; the global index i still drives the FULL-RATE cap
			 * below, because that one is about the total number of streams a client pays for
			 * and does not care what kind they are. */
			classRanks.Clear();
			int engagedSoFar = 0;
			bool byteBudget = ObserverStreamingPolicy.ByteBudget > 0;
			HashSet<int> evicted = EvictedFor(viewerConnection.ClientId);
			evicted.Clear();
			budgetSlots.Clear();
			budgetCandidateIndices.Clear();
			for (int i = 0; i < candidates.Count; ++i)
			{
				Candidate candidate = candidates[i];
				int objectId = candidate.Entry.NetworkObject.ObjectId;

				int bucket = candidate.Entry.RankBucket;
				classRanks.TryGetValue(bucket, out int classRank);
				classRanks[bucket] = classRank + 1;

				int budget = candidate.Entry.VisibilityBudget;
				ranks[objectId] = classRank;
				budgetsByObjectId[objectId] = budget;

				if (budget > 0 && !candidate.Pinned && classRank >= budget)
				{
					LastPassBudgetExcluded++;
				}

				if (byteBudget)
				{
					/* Only what the count budget lets the viewer see competes for its bytes, with the same hysteresis as
					 * IsWithinVisibilityBudget so the two agree about who is visible. Recorded BEFORE the rate rules below
					 * count this candidate against the engaged budget, so DesiredInterval sees the earlier ones only. */
					bool currentlyVisible = candidate.Entry.NetworkObject.Observers.Contains(viewerConnection);
					int countLimit = budget <= 0 ? int.MaxValue
						: currentlyVisible ? Mathf.CeilToInt(budget * (1f + ObserverStreamingPolicy.VisibilityBudgetHysteresis)) : budget;
					if (candidate.Pinned || classRank < countLimit)
					{
						budgetCandidateIndices.Add(i);
						budgetSlots.Add(new ObserverStreamingPolicy.BudgetSlot
						{
							DesiredInterval = DesiredInterval(candidate, i, rateCap, engagedSoFar, engagedBudget, engagedOverflow),
							Pinned = candidate.Pinned,
							/* Fighting, not merely near. Proximity made every character within the engagement radius
							 * exempt, so a simulated crowd of fifty within 25 m cost 8.4 kB/s against a 2 kB/s budget:
							 * nothing was ever slowed or left out. Those the viewer actually fights or targets keep
							 * full rate and their place; the rest of a crowd is budgeted like any other. */
							Engaged = candidate.Fighting,
							Moving = candidate.Entry.MovedSinceLastPass,
							CurrentlyVisible = currentlyVisible,
						});
					}
				}

				/* Rate limiting, in one place, most relevant first.
				 *
				 * An engaged character keeps every tick while the engaged budget lasts, then
				 * falls to the overflow interval rather than to its distance band — it is still
				 * close enough to be shot at, and one tick of compensation error is a different
				 * thing from six. Everything else follows the relevance cap as before. */
				if (candidate.Engaged)
				{
					if (engagedSoFar < engagedBudget)
					{
						engagedSoFar++;
						continue;
					}
					if (engagedOverflow > 1)
					{
						/* Tagged as engaged overflow, not as a relevance cap. The two are
						 * distinguished at the send: an engaged observer is exempt from the
						 * relevance cap but NOT from this, because this interval is the bound on
						 * that very exemption. While both were assigned as the same kind of
						 * interval, GetEffectiveInterval discarded this one on the same
						 * engagement test that had just been used to assign it — so
						 * EngagedFullRateBudget and EngagedOverflowInterval had no runtime effect
						 * whatsoever and the count below was of throttles that never happened. */
						candidate.Entry.SetInterval(viewerConnection, engagedOverflow, ObserverStreamingEntry.IntervalOrigin.EngagedOverflow);
						LastPassLimitedPairs++;
					}
					continue;
				}

				if (i >= rateCap)
				{
					byte interval = ObserverStreamingPolicy.LodInterval(candidate.Distance);
					if (interval > 1)
					{
						candidate.Entry.SetInterval(viewerConnection, interval, ObserverStreamingEntry.IntervalOrigin.RelevanceCap);
						LastPassLimitedPairs++;
					}
				}
			}

			if (byteBudget)
			{
				ApplyByteBudget(viewerConnection, evicted);
			}
			RecordStandings(viewerConnection, ranks, evicted);
		}

		/// <summary>
		/// Each candidate's standing for this viewer (see <see cref="standingsByClientId"/>): counts, per classification, the
		/// candidates the viewer is shown (pinned, or inside the count budget and not left out by the byte budget), and divides
		/// each candidate's rank by that count.
		/// </summary>
		private static void RecordStandings(NetworkConnection viewerConnection, Dictionary<int, int> ranks, HashSet<int> evicted)
		{
			if (!standingsByClientId.TryGetValue(viewerConnection.ClientId, out Dictionary<int, float> standings))
			{
				standingsByClientId[viewerConnection.ClientId] = standings = new Dictionary<int, float>(FishMMO.Core.KeyComparers.Int);
			}
			standings.Clear();
			admittedByBucket.Clear();
			for (int i = 0; i < candidates.Count; ++i)
			{
				Candidate candidate = candidates[i];
				int objectId = candidate.Entry.NetworkObject.ObjectId;
				int budget = candidate.Entry.VisibilityBudget;
				bool shown = candidate.Pinned ||
					(!evicted.Contains(objectId) && (budget <= 0 || (ranks.TryGetValue(objectId, out int rank) && rank < budget)));
				if (shown)
				{
					admittedByBucket.TryGetValue(candidate.Entry.RankBucket, out int count);
					admittedByBucket[candidate.Entry.RankBucket] = count + 1;
				}
			}
			for (int i = 0; i < candidates.Count; ++i)
			{
				Candidate candidate = candidates[i];
				int objectId = candidate.Entry.NetworkObject.ObjectId;
				if (!ranks.TryGetValue(objectId, out int rank))
				{
					continue;
				}
				admittedByBucket.TryGetValue(candidate.Entry.RankBucket, out int admitted);
				standings[objectId] = rank / (float)Mathf.Max(1, admitted);
			}
		}

		/// <summary>The character's standing for the viewer on the last pass, or false when it was not ranked.</summary>
		private static bool TryGetStanding(int viewerClientId, int observedObjectId, out float standing)
		{
			standing = 0f;
			return standingsByClientId.TryGetValue(viewerClientId, out Dictionary<int, float> standings) &&
				standings.TryGetValue(observedObjectId, out standing);
		}

		/// <summary>
		/// The interval the relevance rules give a candidate, before any byte budget: what the loop in
		/// <see cref="RankCandidates"/> assigns, computed without assigning it. Read BEFORE that loop counts the candidate
		/// against the engaged budget, so <paramref name="engagedSoFar"/> is the count of earlier ones.
		/// </summary>
		private static byte DesiredInterval(Candidate candidate, int index, int rateCap, int engagedSoFar, int engagedBudget, byte engagedOverflow)
		{
			if (candidate.Engaged)
			{
				return engagedSoFar < engagedBudget ? (byte)1 : (byte)System.Math.Max(1, (int)engagedOverflow);
			}
			return index >= rateCap ? ObserverStreamingPolicy.LodInterval(candidate.Distance) : (byte)1;
		}

		/// <summary>
		/// Fits one viewer's visible candidates into its byte budget: the ones left out are no longer visible to it, and the
		/// ones slowed get a <see cref="ObserverStreamingEntry.IntervalOrigin.ByteBudget"/> interval. Engaged and pinned
		/// characters are never left out, and engaged ones are never slowed (see ObserverStreamingPolicy.FitByteBudget).
		/// </summary>
		private static void ApplyByteBudget(NetworkConnection viewerConnection, HashSet<int> evicted)
		{
			if (budgetSlots.Count == 0)
			{
				return;
			}
			int tickRate = timeManager != null ? timeManager.TickRate : 30;
			ObserverStreamingPolicy.FitByteBudget(budgetSlots, ObserverStreamingPolicy.ByteBudget, tickRate, ObserverStreamingPolicy.MaxSendInterval);
			for (int s = 0; s < budgetSlots.Count; ++s)
			{
				ObserverStreamingPolicy.BudgetSlot slot = budgetSlots[s];
				ObserverStreamingEntry entry = candidates[budgetCandidateIndices[s]].Entry;
				if (!slot.Admitted)
				{
					evicted.Add(entry.NetworkObject.ObjectId);
					LastPassByteEvicted++;
					continue;
				}
				if (!slot.Engaged && slot.Interval > slot.DesiredInterval && slot.Interval > entry.GetInterval(viewerConnection))
				{
					entry.SetInterval(viewerConnection, slot.Interval, ObserverStreamingEntry.IntervalOrigin.ByteBudget);
					LastPassByteSlowed++;
				}
			}
		}

		private static HashSet<int> EvictedFor(int clientId)
		{
			if (!byteEvictedByClientId.TryGetValue(clientId, out HashSet<int> set))
			{
				byteEvictedByClientId[clientId] = set = new HashSet<int>();
			}
			return set;
		}

		private static int CompareCandidates(Candidate a, Candidate b)
		{
			// Pins occupy the lowest ranks so they can never be pushed out by a crowd.
			if (a.Pinned != b.Pinned)
			{
				return a.Pinned ? -1 : 1;
			}
			int byScore = b.Score.CompareTo(a.Score);
			if (byScore != 0)
			{
				return byScore;
			}
			int byDistance = a.Distance.CompareTo(b.Distance);
			if (byDistance != 0)
			{
				return byDistance;
			}
			// Deterministic tie-break so the same set produces the same cap membership each pass.
			return a.Entry.NetworkObject.ObjectId.CompareTo(b.Entry.NetworkObject.ObjectId);
		}

		private static long CellKey(Vector3 position, float cellSize)
		{
			return CellKey(Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.z / cellSize));
		}

		private static long CellKey(int cx, int cz)
		{
			return ((long)cx << 32) ^ (uint)cz;
		}

		/// <summary>Logs a one-line summary of the last pass. For diagnostics.</summary>
		public static void LogSummary()
		{
			Log.Debug(LogTag,
				$"registered={registeredCount} scenes={groups.Count} quietScenes={LastPassQuietScenes} refreshed={LastPassEntriesRefreshed} viewers={LastPassViewers} limitedPairs={LastPassLimitedPairs} rangeChanges={LastPassRangeChanges}");
		}
	}
}
