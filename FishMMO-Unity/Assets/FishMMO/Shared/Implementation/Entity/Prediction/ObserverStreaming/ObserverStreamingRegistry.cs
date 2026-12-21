using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Server;
using Nucleus.Systems;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using FishMMO.Core;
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
	/// motor pose and other per-tick traffic is what an observer's bandwidth is spent on.
	/// Static classified objects (world items, waypoints) have no such hook and are adopted by
	/// their <see cref="ClassifiedDistanceInterestCondition"/> on first evaluation, so that every classification can
	/// be budgeted; they cost a position read per pass and nothing on the wire.
	/// </para>
	/// <para>
	/// What the registry decides reaches Nucleus through interest conditions: the object's
	/// <see cref="ClassifiedDistanceInterestCondition"/> measures the density-scaled range, and the world's
	/// <see cref="ObserverBudgetInterestCondition"/> applies the ranking. The per-observer send intervals it also decides
	/// have nothing to apply them (see <see cref="ObserverStreamingPolicy"/>).
	/// </para>
	/// <para>
	/// Runs one pass every <see cref="ObserverStreamingPolicy.RescheduleIntervalTicks"/> ticks
	/// from a <see cref="NetworkLoopSteps.LateSerialize"/> callback (FishNet's post tick, <see cref="OnPostTick"/>): after the
	/// tick's state was sent, so what a pass decides is evaluated from the next tick. A pass is O(entries) for density (uniform grid)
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
	public static partial class ObserverStreamingRegistry
	{
		private const string LogTag = "ObserverStreaming";

		private static readonly Dictionary<NetworkSystemObject, ObserverStreamingEntry> entriesByObject = new Dictionary<NetworkSystemObject, ObserverStreamingEntry>(FishMMO.Core.KeyComparers.For<NetworkSystemObject>());

		/// <summary>The same entries by the object's first system, for the world budget condition, which is handed a system.</summary>
		private static readonly Dictionary<NetworkSystem, ObserverStreamingEntry> entriesBySystem = new Dictionary<NetworkSystem, ObserverStreamingEntry>();

		/// <summary>
		/// An object's id: its first system's Id, the id FishMMO names a networked object by (FishNet's <c>ObjectId</c>).
		/// 0 for none.
		/// </summary>
		public static int ObjectIdOf(NetworkSystemObject networkObject)
		{
			NetworkSystem networkSystem = networkObject != null ? networkObject.FirstSystem : null;
			return networkSystem != null ? (int)networkSystem.Id : 0;
		}

		/// <summary>The connection controlling an object (FishNet's <c>Owner</c>), or null.</summary>
		public static Connection OwnerOf(NetworkSystemObject networkObject)
		{
			NetworkSystem networkSystem = networkObject != null ? networkObject.FirstSystem : null;
			return networkSystem != null ? networkSystem.ControllerConnection : null;
		}

		/// <summary>A connection's client id, the key the per-viewer state is kept by (FishNet's <c>ClientId</c>).</summary>
		private static int ClientIdOf(Connection connection) => (int)connection.Id;

		/// <summary>A connection that is still a client (FishNet's <c>IsValid</c>).</summary>
		private static bool IsValid(Connection connection) => connection is not null && !connection.IsIdUnset;

		/// <summary>
		/// Whether <paramref name="connection"/> is streamed <paramref name="networkObject"/> now (FishNet's
		/// <c>Observers.Contains</c>), registered or not; see <see cref="ObserverStreamingEntry.IsObservedBy"/>.
		/// </summary>
		internal static bool IsObservedBy(NetworkSystemObject networkObject, Connection connection)
		{
			if (networkObject == null || connection is null)
			{
				return false;
			}
			if (entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry entry))
			{
				return entry.IsObservedBy(connection);
			}
			NetworkSystem networkSystem = networkObject.FirstSystem;
			return networkSystem != null && networkSystem.GetInterestMembership(connection) == InterestMembership.Streamed;
		}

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

			/* What the pass under way ranks this scene's viewers against, built on the pass's first tick (PrepareScene) and
			 * kept while its viewers are ranked over the following ticks: one scene's objects in grid order (by index into
			 * GridPositions), the wide-range rest, and the players to rank. */
			public readonly ObserverProximityGrid Grid = new ObserverProximityGrid();
			public readonly List<ObserverStreamingEntry> GridEntries = new List<ObserverStreamingEntry>();
			public readonly List<Vector3> GridPositions = new List<Vector3>();
			public readonly List<ObserverStreamingEntry> WideEntries = new List<ObserverStreamingEntry>();
			public readonly List<ObserverStreamingEntry> Viewers = new List<ObserverStreamingEntry>();
			public float MaxAdmittingRange;
			public bool HasUnrangedObjects;
			public float ProximityReach;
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

		/* The pass under way. Its first tick refreshes every occupied scene and prepares each for ranking (passGroups);
		 * its viewers are then ranked a share per tick (ObserverStreamingPolicy.SpreadPass), and the tick that ranks the
		 * last one ends the pass (EndPass). Readers keep the last whole pass's shared answers until then. */
		private static bool passOpen;
		private static readonly List<SceneGroup> passGroups = new List<SceneGroup>();
		private static int passGroupIndex;
		private static int passViewerIndex;
		private static int passViewersLeft;
		/// <summary>Viewers ranked by the pass under way; at its end, viewers missing from it lose what the last pass gave them.</summary>
		private static readonly HashSet<int> rankedThisPass = new HashSet<int>();
		/// <summary>Entries the pass under way refreshed: their nearest viewer distances are published when it ends.</summary>
		private static readonly List<ObserverStreamingEntry> measuredThisPass = new List<ObserverStreamingEntry>();
		/// <summary>
		/// Per viewer, the entries holding a send interval for it, so ranking the viewer again clears just its own limits
		/// rather than every viewer's (a spread pass ranks the others on other ticks).
		/// </summary>
		private static readonly Dictionary<int, List<LimitedPair>> limitedByClientId = new Dictionary<int, List<LimitedPair>>(FishMMO.Core.KeyComparers.Int);

		/// <summary>
		/// An entry holding a send interval for a viewer, and the viewer's slot and stamp when it was set: by the time a
		/// viewer's limits are cleared it may have left and its slot gone to someone else.
		/// </summary>
		private struct LimitedPair
		{
			public ObserverStreamingEntry Entry;
			public int Slot;
			public uint Stamp;
		}
		private static readonly List<int> departedViewers = new List<int>();
		/// <summary>The pass under way's counts, published to the LastPass properties when it ends.</summary>
		private static int passViewers, passLimitedPairs, passRangeChanges, passPinned, passBudgetExcluded, passByteEvicted, passByteSlowed,
			passEntriesRefreshed, passQuietScenes, passEntriesStamped;

		/// <summary>
		/// The largest squared nearest-player distance any reader compares against, or negative before any reader has
		/// said. Only ever grows, and is never reset, so no reader can be left with a shorter reach than it asked for.
		/// </summary>
		private static float requiredProximitySqr = -1f;

		/// <summary>
		/// What one viewer keeps about the objects it may observe, in one Core <see cref="CellMap{T}"/> of
		/// <see cref="VisibilityPair"/> keyed by object id: one probe answers every question the budget asks about a pair.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Per pair, the last ranking's part: the RANK, within the object's classification (rank 0 the most relevant; the
		/// fortieth player and the first Titan each rank against their own kind, as ranking globally let a town square full
		/// of players evict the banker standing in it), the budget it is measured against, its STANDING (rank over how many
		/// of the classification the viewer is shown: below 1 inside the cut, above it outside), and whether it is pinned,
		/// left out by the byte budget or within the engagement range. A new ranking moves <see cref="Gen"/> on, so all of
		/// that reads as unset without a visit (<see cref="VisibilityPairRules"/>).
		/// </para>
		/// <para>
		/// And the records that outlive a ranking: when the object came into view and when the budget took it out (the
		/// minimum times), and the last blow between them.
		/// </para>
		/// <para>
		/// These were nine maps keyed by client id (ranks, standings, pins, byte evictions, engaged, visible since, hidden
		/// since, blows, ranked viewers), five to eight hash probes for every pair the observer sweep tested.
		/// </para>
		/// </remarks>
		internal sealed class ViewerPairs
		{
			public readonly CellMap<VisibilityPair> Cells = new CellMap<VisibilityPair>(64);

			/// <summary>The viewer's current ranking: cells written by an older one have no ranking part.</summary>
			public uint Gen = 1u;

			/// <summary>A pass has ranked the viewer and it has not left since.</summary>
			public bool Ranked;

			/// <summary>Blows recorded and not yet aged out (so a pass skips viewers with none).</summary>
			public int Blows;

			/// <summary>Starts a new ranking: the last one's ranks, standings, pins, evictions and engagement no longer count.</summary>
			public void NextRanking()
			{
				if (++Gen == 0u)
				{
					Gen = 1u;
				}
			}
		}

		private static readonly Dictionary<int, ViewerPairs> viewerPairsByClientId = new Dictionary<int, ViewerPairs>(FishMMO.Core.KeyComparers.Int);
		private static readonly Stack<ViewerPairs> spareViewerPairs = new Stack<ViewerPairs>();

		/// <summary>The viewer's pairs, made on first need (main thread).</summary>
		private static ViewerPairs PairsFor(int clientId)
		{
			if (!viewerPairsByClientId.TryGetValue(clientId, out ViewerPairs pairs))
			{
				pairs = spareViewerPairs.Count > 0 ? spareViewerPairs.Pop() : new ViewerPairs();
				viewerPairsByClientId[clientId] = pairs;
				ViewerMapsChanged();
			}
			return pairs;
		}

		/// <summary>The settings the pair decision reads, as configured now.</summary>
		private static VisibilityHoldSettings HoldSettings => new VisibilityHoldSettings
		{
			Hysteresis = ObserverStreamingPolicy.VisibilityBudgetHysteresis,
			MinimumVisibleTicks = MinimumVisibleTicks,
			MinimumHiddenTicks = MinimumHiddenTicks,
			StandingMargin = HoldStandingMargin,
		};

		/// <summary>
		/// How far from the cut a character must stand for the visibility holds to let go of it: one ranked within the first
		/// (1 - margin) of what the viewer is shown comes back at once, and one ranked past (1 + margin) of it leaves at once.
		/// The holds only damp the characters near the cut, where the flicker is; a 10 s hold everywhere kept a far fighter in
		/// view while a nearer one that had been left out walked closer and stayed hidden. Cfg ObserverHoldStandingMargin.
		/// </summary>
		public static float HoldStandingMargin = 0.25f;

		/// <summary>Viewers that produced a ranking on the most recent pass (also <see cref="ViewerPairs.Ranked"/>).</summary>
		private static readonly HashSet<int> rankedClientIds = new HashSet<int>();

		/// <summary>
		/// Viewers who, on the last pass, targeted something they could fight or were part of a fight. The adaptive send
		/// interval keeps these at the full flush rate; see <c>NetworkSendSchedule</c>.
		/// </summary>
		private static readonly HashSet<int> nearCombatClientIds = new HashSet<int>();

		/// <summary>
		/// True when the viewer's last pass found it near combat: a target it may harm or a fight it is part of. Refreshed
		/// every pass (<see cref="ObserverStreamingPolicy.RescheduleIntervalTicks"/>).
		/// </summary>
		public static bool IsViewerNearCombat(uint clientId) => nearCombatClientIds.Contains((int)clientId);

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

		/// <summary>(viewer connection, struck or striking object) pairs noted since the last tick, admitted on the next post tick.</summary>
		private static readonly List<(Connection Viewer, NetworkSystemObject Other)> pendingBlowAdmissions = new List<(Connection, NetworkSystemObject)>();

		/// <summary>Longest scheduling pass since the last <see cref="ResetLongestPass"/>, milliseconds (a diagnostic, never simulation).</summary>
		public static double LongestPassMilliseconds { get; private set; }

		/// <summary>Starts a new measurement of <see cref="LongestPassMilliseconds"/>.</summary>
		public static void ResetLongestPass() => LongestPassMilliseconds = 0d;

		/// <summary>(viewer, observed) pairs the byte budget left out in the last pass.</summary>
		public static int LastPassByteEvicted { get; private set; }

		/// <summary>(viewer, observed) pairs the byte budget slowed in the last pass.</summary>
		public static int LastPassByteSlowed { get; private set; }

		/// <summary>The network loop the passes run on (FishNet's <c>TimeManager</c>), while anything is registered.</summary>
		private static NetworkLoopManager timeManager;

		/// <summary>The server manager whose departing clients <see cref="OnClientDisconnecting"/> forgets, while anything is registered.</summary>
		private static ServerManager serverManager;

		/// <summary>The <see cref="NetworkLoopSteps.LateSerialize"/> callback the passes run from.</summary>
		private static readonly PostTickCallback postTickCallback = new PostTickCallback();

		/// <summary>Cached, so subscribing allocates nothing.</summary>
		private static readonly ServerManager.ClientDisconnectingHandler onClientDisconnecting = OnClientDisconnecting;

		/// <summary>Cached, so an entry's object takes the entry with it when it leaves the network.</summary>
		private static readonly NetworkSystemObject.SystemsUnlinkedHandler onSystemsUnlinked = Unregister;

		/// <summary>Runs <see cref="OnPostTick"/> on the loop's <see cref="NetworkLoopSteps.LateSerialize"/> step: FishNet's post tick.</summary>
		private sealed class PostTickCallback : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.LateSerialize;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => OnPostTick();
		}

		private static uint nextPassTick;

		/// <remarks>
		/// No references: sorting moves every candidate several times, and under the incremental GC each reference moved is a
		/// write barrier (a fifth of a job worker's ranking time went to them). The entry stays in the scratch's
		/// <see cref="RankScratch.Entries"/> at <see cref="EntryIndex"/>; the object id, the sort's last tie-break, rides here.
		/// </remarks>
		private struct Candidate
		{
			/// <summary>Where the observed entry is in <see cref="RankScratch.Entries"/>.</summary>
			public int EntryIndex;
			/// <summary>The observed object's id: the sort's last tie-break.</summary>
			public int ObjectId;
			/// <summary>The pair's slot in the viewer's <see cref="ViewerPairs.Cells"/> (stable for the ranking: room is made first).</summary>
			public int Cell;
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

		/// <summary>
		/// One thread's ranking scratch: a viewer's candidates and the working sets that rank them, so viewers ranked at once
		/// on the job workers (ObserverStreamingPolicy.ParallelRanking) never share a list. One per thread, made on first use.
		/// </summary>
		private sealed class RankScratch
		{
			public readonly List<Candidate> Candidates = new List<Candidate>();
			/// <summary>The candidates' observed entries, by <see cref="Candidate.EntryIndex"/> (filled and cleared with them).</summary>
			public readonly List<ObserverStreamingEntry> Entries = new List<ObserverStreamingEntry>();
			/// <summary>One viewer's grid query result (indices into its scene's <see cref="SceneGroup.GridPositions"/>).</summary>
			public readonly List<int> Nearby = new List<int>();
			/// <summary>
			/// Per-bucket rank counter, cleared per viewer. Keyed by <see cref="ObserverStreamingEntry.RankBucket"/> so
			/// unclassified objects get a bucket of their own rather than inflating a real classification's ranks.
			/// </summary>
			public readonly Dictionary<int, int> ClassRanks = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);
			public readonly Dictionary<int, int> AdmittedByBucket = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);
			public readonly List<ObserverStreamingPolicy.BudgetSlot> BudgetSlots = new List<ObserverStreamingPolicy.BudgetSlot>();
			public readonly List<int> BudgetCandidateIndices = new List<int>();
			/// <summary>Per candidate, the send interval the ranking has given it so far (1 for none).</summary>
			public readonly List<byte> Assigned = new List<byte>();
		}

		[System.ThreadStatic] private static RankScratch threadScratch;

		/// <summary>The calling thread's ranking scratch.</summary>
		private static RankScratch Scratch => threadScratch ??= new RankScratch();

		/// <summary>
		/// One viewer's ranking in a batch: the per-viewer state it fills, and what it decided that is shared with other
		/// viewers (send intervals live on the observed entries; near combat is one set), applied on the main thread after.
		/// </summary>
		private sealed class ViewerRanking
		{
			public SceneGroup Group;
			public ObserverStreamingEntry Viewer;
			public Connection Connection;
			/// <summary>The viewer's pairs, which only this ranking writes while the batch runs.</summary>
			public ViewerPairs Pairs;
			/// <summary>The ranking's number (<see cref="ViewerPairs.Gen"/>).</summary>
			public uint Gen;
			/// <summary>The objects this ranking pinned and found engaged, in the order it found them (resource wants).</summary>
			public readonly List<int> PinnedIds = new List<int>();
			public readonly List<int> EngagedIds = new List<int>();
			/// <summary>The viewer's pins and engaged objects at its last ranking (resource wants); null while not recorded.</summary>
			public HashSet<int> LastWants;
			/// <summary>What this ranking added to the pins and engaged objects, found on the ranking's thread.</summary>
			public readonly List<int> AddedWants = new List<int>();
			public readonly List<(ObserverStreamingEntry Entry, byte Interval, ObserverStreamingEntry.IntervalOrigin Origin)> Limits =
				new List<(ObserverStreamingEntry, byte, ObserverStreamingEntry.IntervalOrigin)>();
			public bool NearCombat;
			/// <summary>
			/// The viewer's target, when whether it means a fight rests on <see cref="HarmRule.MayHarm"/>: that asks every
			/// module's relations, so it is asked on the main thread when the ranking is applied.
			/// </summary>
			public ObserverStreamingEntry HarmTarget;
			public int Pinned, LimitedPairs, BudgetExcluded, ByteEvicted, ByteSlowed;
			public System.Exception Fault;
			/// <summary>
			/// The viewer's limited pairs from its last ranking (looked up on the main thread before the batch), or null; with
			/// <see cref="LimitedIsNew"/>, a list the ranking's thread made, which the main thread files.
			/// </summary>
			public List<LimitedPair> Limited;
			public bool LimitedIsNew;
			/// <summary>True when the ranking's thread already set the intervals (<see cref="ApplyLimitsOnRankingThread"/>).</summary>
			public bool Applied;

			/// <summary>Forgets the last viewer, so the pooled slot holds no references between batches.</summary>
			public void Release()
			{
				Group = null;
				Viewer = null;
				Connection = null;
				Pairs = null;
				Gen = 0u;
				PinnedIds.Clear();
				EngagedIds.Clear();
				LastWants = null;
				AddedWants.Clear();
				Limits.Clear();
				NearCombat = false;
				HarmTarget = null;
				Pinned = LimitedPairs = BudgetExcluded = ByteEvicted = ByteSlowed = 0;
				Fault = null;
				Limited = null;
				LimitedIsNew = false;
				Applied = false;
			}
		}

		/* The tick's batch of viewers to rank: taken in pass order on the main thread (BeginRanking), ranked together, on the
		 * job workers when there are enough (RankBatch), then applied in the same order (ApplyRanking). */
		private static ViewerRanking[] batch = new ViewerRanking[64];
		private static int batchCount;
		private static readonly HashSet<int> batchClientIds = new HashSet<int>();
		/// <summary>The ranking rules for the batch under way, set on the main thread before it runs and read by the workers.</summary>
		private static int batchRateCap, batchEngagedBudget, batchTickRate;
		/// <summary>The tick the batch is ranked on, and the blow clock then (for the workers, which read no TimeManager).</summary>
		private static uint batchNow, batchBlowTick;
		private static bool batchHasBlowClock;
		private static byte batchEngagedOverflow;

		/// <summary>Viewers ranked on the job workers and on the main thread since the process started, and rankings that threw.</summary>
		public static long ParallelRankedViewers, MainRankedViewers, RankFaults;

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
			=> IsWithinVisibilityBudget(LookupFor(viewerClientId), observedObjectId, currentlyVisible, out hasRanking);

		/// <summary>
		/// <see cref="IsWithinVisibilityBudget(int, int, bool, out bool)"/> for a viewer connection, reading its per-viewer
		/// state through the lookup cached for the connection (<see cref="LookupFor(Connection)"/>). Main thread only.
		/// </summary>
		public static bool IsWithinVisibilityBudget(Connection viewer, int observedObjectId, bool currentlyVisible, out bool hasRanking)
			=> IsWithinVisibilityBudget(LookupFor(viewer), observedObjectId, currentlyVisible, out hasRanking);

		private static bool IsWithinVisibilityBudget(ViewerLookup viewer, int observedObjectId, bool currentlyVisible, out bool hasRanking)
		{
			ViewerPairs pairs = viewer.Pairs;
			hasRanking = pairs != null && pairs.Ranked;
			if (!hasRanking)
			{
				return false;
			}
			/* The budget's verdict, then the minimum time in view (a character the budget let in stays for
			 * MinimumVisibleTicks unless now well outside the cut), then the minimum time out of it (one it took out stays out
			 * for MinimumHiddenTicks unless pinned, engaged or now well inside the cut): VisibilityPairRules.Decide. */
			return VisibilityPairRules.Decide(pairs.Cells, pairs.Gen, observedObjectId, currentlyVisible, PairTick(), HoldSettings);
		}

		/// <summary>
		/// The server's tick for a pair's decision, read as it is. Main thread only.
		/// </summary>
		private static uint PairTick() => timeManager != null ? timeManager.Tick : 0u;

		internal static bool IsWithinVisibilityBudgetRanked(int viewerClientId, int observedObjectId, bool currentlyVisible, out bool hasRanking)
			=> IsWithinVisibilityBudgetRanked(LookupFor(viewerClientId), observedObjectId, currentlyVisible, out hasRanking);

		/// <summary>
		/// The budget's verdict before the holds: pinned in, left out by the byte budget, in when unranked (out of range this
		/// pass: the distance condition has decided that, and rejecting here would be a second vote on the same question),
		/// else the rank against its classification's budget, widened by the hysteresis while in view.
		/// </summary>
		private static bool IsWithinVisibilityBudgetRanked(ViewerLookup viewer, int observedObjectId, bool currentlyVisible, out bool hasRanking)
		{
			ViewerPairs pairs = viewer.Pairs;
			hasRanking = pairs != null && pairs.Ranked;
			return hasRanking &&
				VisibilityPairRules.WithinBudget(pairs.Cells, pairs.Gen, observedObjectId, currentlyVisible, ObserverStreamingPolicy.VisibilityBudgetHysteresis);
		}

		/// <summary>
		/// One viewer's per-viewer collections, looked up once and kept: a pair check reads them from here instead of looking
		/// the viewer up in each per-viewer map again. Valid while <see cref="Version"/> matches
		/// <see cref="viewerMapsVersion"/>, which moves whenever any viewer gains or loses a collection in those maps (rare:
		/// the collections themselves are reused, cleared and refilled in place).
		/// </summary>
		internal sealed class ViewerLookup
		{
			public uint Version;
			public int ClientId;
			/// <summary>The viewer's pairs; null while it has none.</summary>
			public ViewerPairs Pairs;
			public bool Ranked => Pairs != null && Pairs.Ranked;
			/// <summary>The viewer's character and its entry, as of <see cref="EntriesVersion"/>.</summary>
			public NetworkSystemObject ViewerObject;
			public ObserverStreamingEntry ViewerEntry;
			public uint EntriesVersion;
		}

		/// <summary>Moves when a viewer's <see cref="ViewerPairs"/> is made or dropped.</summary>
		private static uint viewerMapsVersion = 1u;

		/// <summary>Moves when an entry is filed or removed (<see cref="entriesByObject"/>).</summary>
		internal static uint EntriesVersion { get; private set; } = 1u;

		private static void ViewerMapsChanged()
		{
			if (++viewerMapsVersion == 0u)
			{
				viewerMapsVersion = 1u;
			}
		}

		private static void EntriesChanged()
		{
			if (++EntriesVersion == 0u)
			{
				EntriesVersion = 1u;
			}
		}

		[System.ThreadStatic] private static ViewerLookup scratchLookup;

		/// <summary>A viewer's collections by client id, freshly looked up into the calling thread's scratch.</summary>
		private static ViewerLookup LookupFor(int clientId) => Fill(scratchLookup ??= new ViewerLookup(), clientId);

		/// <summary>The viewer's collections, from the lookup cached for its connection (refreshed when stale). Main thread only.</summary>
		internal static ViewerLookup LookupFor(Connection viewer)
		{
			ObserverSlots.Holder holder = ObserverSlots.HolderOf(viewer);
			if (!(holder.ObserverViewerCache is ViewerLookup lookup))
			{
				holder.ObserverViewerCache = lookup = new ViewerLookup();
			}
			int clientId = ClientIdOf(viewer);
			if (lookup.Version != viewerMapsVersion || lookup.ClientId != clientId)
			{
				Fill(lookup, clientId);
			}
			return lookup;
		}

		private static ViewerLookup Fill(ViewerLookup lookup, int clientId)
		{
			lookup.Version = viewerMapsVersion;
			lookup.ClientId = clientId;
			viewerPairsByClientId.TryGetValue(clientId, out lookup.Pairs);
			return lookup;
		}

		/// <summary>The entry of the viewer's character <paramref name="viewerObject"/>, cached on the lookup.</summary>
		private static ObserverStreamingEntry ViewerEntryOf(ViewerLookup lookup, NetworkSystemObject viewerObject)
		{
			if (lookup.EntriesVersion != EntriesVersion || !ReferenceEquals(lookup.ViewerObject, viewerObject))
			{
				lookup.ViewerObject = viewerObject;
				lookup.EntriesVersion = EntriesVersion;
				entriesByObject.TryGetValue(viewerObject, out lookup.ViewerEntry);
			}
			return lookup.ViewerEntry;
		}

		/// <summary>
		/// Registers a character.
		/// </summary>
		public static ObserverStreamingEntry Register(NetworkSystemObject networkObject, ICharacter character)
		{
			if (networkObject == null || networkObject.FirstSystem == null)
			{
				return null;
			}
			ClassifiedDistanceCondition classified = null;
			if (entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry existing))
			{
				/* An entry adopted by the distance condition before the character's own registration
				 * ran has no character behind it: it is never a viewer and scores no party, guild
				 * or combat. Spawn order (OnStartServer precedes the first interest evaluation) means
				 * this should not happen today, but pooling or a new spawn path must not be able to
				 * quietly demote a player to scenery. Replace rather than patch — the entry's
				 * cached inputs are rebuilt every pass anyway — keeping the classification it was given. */
				if (existing.Character != null || character == null)
				{
					return existing;
				}
				classified = existing.ClassifiedCondition;
				Detach(existing);
			}

			ObserverStreamingEntry entry = new ObserverStreamingEntry(networkObject, character);
			entry.AdoptClassification(classified);
			return Adopt(networkObject, entry);
		}

		/// <summary>Files an entry and starts the scheduler if this is the first one.</summary>
		private static ObserverStreamingEntry Adopt(NetworkSystemObject networkObject, ObserverStreamingEntry entry)
		{
			entriesByObject[networkObject] = entry;
			if (entry.NetworkSystem != null)
			{
				entriesBySystem[entry.NetworkSystem] = entry;
			}
			EntriesChanged();
			File(entry);
			networkObject.SystemsUnlinked += onSystemsUnlinked;

			CoreManager coreManager = entry.NetworkSystem != null ? entry.NetworkSystem.CoreManager : null;
			if (timeManager == null && coreManager != null && coreManager.NetworkLoopManager != null)
			{
				timeManager = coreManager.NetworkLoopManager;
				timeManager.RegisterNetworkLoopStepCallbacks(postTickCallback);
				serverManager = coreManager.ServerManager;
				if (serverManager != null)
				{
					serverManager.ClientDisconnecting += onClientDisconnecting;
				}
				nextPassTick = timeManager.Tick;
				// Registered in the middle of a step, its first turn is the next tick's: nothing is left to it on this one.
				postTickRan = true;
				postTickRanOn = nextPassTick;
			}
			return entry;
		}

		/// <summary>
		/// A client is leaving: forgets its slot and cached lookup before the pooled connection is used again
		/// (FishNet reset a connection's fields itself). Its per-viewer state is dropped by the next pass, which no longer
		/// finds it among the viewers.
		/// </summary>
		private static void OnClientDisconnecting(Connection connection)
		{
			ObserverSlots.Release(connection);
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
		/// Registers a classified object that nothing else registered — a dropped item, a waypoint — or gives a registered
		/// one its classification.
		/// </summary>
		/// <remarks>
		/// <para>
		/// These have no <c>CharacterPredictionController</c> to register them from, so the call
		/// comes from the object's <see cref="ClassifiedDistanceInterestCondition"/> the first time it is evaluated:
		/// it already holds the object and its <see cref="ClassifiedDistanceCondition"/>. The first evaluation defers (the
		/// object is unranked, which is admitted) and the next scheduling pass ranks it — the same deferral a
		/// freshly connected viewer gets, and the reason neither shows as a pop-in.
		/// </para>
		/// <para>
		/// A character registered itself without a classification, so the same call hands it the asset.
		/// </para>
		/// <para>
		/// Only objects that declare a <see cref="ClassifiedDistanceCondition"/> are taken. Anything
		/// else has no budget to be measured against, and registering it would cost a per-pass
		/// position read for a decision that would always be "admit".
		/// </para>
		/// </remarks>
		/// <param name="networkObject">The object to track.</param>
		/// <param name="classified">The object's classified distance condition.</param>
		/// <returns>The entry, or null when the object is not classified.</returns>
		public static ObserverStreamingEntry RegisterObject(NetworkSystemObject networkObject, ClassifiedDistanceCondition classified)
		{
			if (networkObject == null)
			{
				return null;
			}
			if (entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry existing))
			{
				existing.AdoptClassification(classified);
				return existing;
			}
			if (classified == null || networkObject.FirstSystem == null)
			{
				return null;
			}

			/* If the object is a character after all, register it as one: IsPlayer, party, guild
			 * and combat all come from the ICharacter, and an entry without it ranks as scenery. */
			networkObject.TryGetComponent(out ICharacter character);
			ObserverStreamingEntry entry = new ObserverStreamingEntry(networkObject, character);
			entry.AdoptClassification(classified);
			return Adopt(networkObject, entry);
		}

		/// <summary>Unregisters a character or object, restoring its prefab range.</summary>
		/// <remarks>
		/// Called by the character's stop callback and, for every entry, as its object's last system unlinks (despawned,
		/// returned to the pool or destroyed; FishNet's budget condition did this from its <c>Deinitialize</c>). A destroyed
		/// object is still looked up by reference: a pass over an empty scene never prunes, so an entry whose object goes away
		/// there must leave through this.
		/// </remarks>
		public static void Unregister(NetworkSystemObject networkObject)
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
		/// object came back out of the pool with its FishNet send filter still pointing at a
		/// dead entry whose interval map was frozen at the last pass's values, with the density
		/// scaled range still applied, and with the scheduler still subscribed to
		/// the post tick after the last entry went.
		/// </para>
		/// <para>
		/// A destroyed object gets the collection removals and nothing else. The dictionary key is still the same reference,
		/// so the removal finds it.
		/// </para>
		/// </remarks>
		/// <param name="entry">Entry to detach.</param>
		private static void Detach(ObserverStreamingEntry entry)
		{
			if (entry == null)
			{
				return;
			}

			NetworkSystemObject networkObject = entry.NetworkObject;
			Unfile(entry);
			if (!ReferenceEquals(networkObject, null) &&
				entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry filed) && ReferenceEquals(filed, entry))
			{
				entriesByObject.Remove(networkObject);
				EntriesChanged();
			}
			if (entry.NetworkSystem != null &&
				entriesBySystem.TryGetValue(entry.NetworkSystem, out ObserverStreamingEntry bySystem) && ReferenceEquals(bySystem, entry))
			{
				entriesBySystem.Remove(entry.NetworkSystem);
			}

			entry.ClearIntervals();
			if (networkObject != null)
			{
				entry.ApplyRange(entry.BaseRange);
				networkObject.SystemsUnlinked -= onSystemsUnlinked;
			}

			if (registeredCount == 0 && timeManager != null)
			{
				timeManager.UnregisterNetworkLoopStepCallbacks(postTickCallback);
				timeManager = null;
				if (serverManager != null)
				{
					serverManager.ClientDisconnecting -= onClientDisconnecting;
					serverManager = null;
				}
			}
		}

		/// <summary>Returns the entry for a registered object, or null.</summary>
		public static ObserverStreamingEntry Get(NetworkSystemObject networkObject)
		{
			return networkObject != null && entriesByObject.TryGetValue(networkObject, out ObserverStreamingEntry entry) ? entry : null;
		}

		/// <summary>The entry filed under <paramref name="networkSystem"/>, an object's first system, when there is one.</summary>
		public static bool TryGetEntry(NetworkSystem networkSystem, out ObserverStreamingEntry entry)
		{
			if (networkSystem == null)
			{
				entry = null;
				return false;
			}
			return entriesBySystem.TryGetValue(networkSystem, out entry);
		}

		/// <summary>
		/// Distance from <paramref name="networkObject"/> to the nearest player in its scene, as
		/// measured by the last scheduling pass.
		/// </summary>
		/// <remarks>
		/// The proximity primitive server-side simulation should ask, in place of
		/// the object's observers. Observer membership answers "who is this object being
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
		public static bool TryGetNearestViewerDistance(NetworkSystemObject networkObject, out float distance)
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
			entriesBySystem.Clear();
			EntriesChanged();
			ViewerMapsChanged();
			movedEntries.Clear();
			rankedClientIds.Clear();
			ClearResourceWants();
			nearCombatClientIds.Clear();
			ForgetViewerPairs();
			pendingBlowAdmissions.Clear();
			BlowClockOverride = null;
			ComputeSceneOverride = null;
			passOpen = false;
			ForgetPassGroups();
			passGroupIndex = 0;
			passViewerIndex = 0;
			passViewersLeft = 0;
			rankedThisPass.Clear();
			measuredThisPass.Clear();
			limitedByClientId.Clear();
			batchClientIds.Clear();
		}

		/// <summary>The network loop whose post tick (its <see cref="NetworkLoopSteps.LateSerialize"/> step) <see cref="companion"/> belongs to.</summary>
		private static NetworkLoopManager companionTimeManager;
		private static System.Action companion;
		/// <summary>Waits for what the companion left running on the workers.</summary>
		private static System.Action companionFinish;
		/// <summary>The tick <see cref="OnPostTick"/> last ran on, and whether it has run at all.</summary>
		private static uint postTickRanOn;
		private static bool postTickRan;
		/// <summary>What the companion took inside this post tick, taken off the pass's own time.</summary>
		private static long companionWall, companionCpu;

		/// <summary>Post ticks whose companion ran while the workers ranked.</summary>
		public static long CompanionOverlaps;

		/// <summary>
		/// Main-thread work of the same post tick that runs while the job workers rank viewers, instead of before or after them:
		/// the lag-compensation recording pass. It must do its work at most once a tick however often it is called, and
		/// neither read what a ranking writes (pairs, intervals) nor write what one reads (the entries' cached state, observers,
		/// combat state). While it is not called, its own post-tick turn does the work (<see cref="RunsCompanionLater"/>).
		/// </summary>
		/// <remarks>
		/// The post tick is the loop's <see cref="NetworkLoopSteps.LateSerialize"/> step, and the companion's own turn must be
		/// a callback on that same step: callbacks of a step run in registration order, which neither side controls, and
		/// <see cref="RunsCompanionLater"/> is what makes either order do the work once.
		/// </remarks>
		/// <param name="finish">
		/// Waits for jobs the work leaves running that read the physics scenes. Called once the rankings are applied, which is
		/// bookkeeping that touches no collider, and in any case before the registry's post tick returns.
		/// </param>
		internal static void SetCompanion(NetworkLoopManager owner, System.Action work, System.Action finish = null)
		{
			companionTimeManager = owner;
			companion = work;
			companionFinish = finish;
		}

		/// <summary>
		/// True when this tick's <see cref="OnPostTick"/> has yet to run on <paramref name="owner"/> and will rank: the companion,
		/// whose turn came first, leaves its work to be called from there. <see cref="OnPostTick"/> always calls it.
		/// </summary>
		internal static bool RunsCompanionLater(NetworkLoopManager owner)
		{
			if (timeManager is null || !ReferenceEquals(owner, timeManager) || !ReferenceEquals(owner, companionTimeManager) || companion == null)
			{
				return false;
			}
			uint tick = owner.Tick;
			return !(postTickRan && postTickRanOn == tick) && (passOpen || (int)(tick - nextPassTick) >= 0);
		}

		/// <summary>Does the companion's work for this tick, if it is still to do, and notes the time it took.</summary>
		private static void RunCompanion()
		{
			if (companion == null)
			{
				return;
			}
			TickPhaseClock.Stamp start = TickPhaseClock.Now();
			try
			{
				companion();
			}
			catch (System.Exception e)
			{
				Log.Error(LogTag, $"The work run beside the ranking threw: {e}");
			}
			TickPhaseClock.Stamp end = TickPhaseClock.Now();
			if (start.Wall != 0 && end.Wall != 0)
			{
				companionWall += end.Wall - start.Wall;
				companionCpu += end.Cpu - start.Cpu;
			}
		}

		/// <summary>The post tick: the loop's <see cref="NetworkLoopSteps.LateSerialize"/> step, after the tick's state was sent.</summary>
		private static void OnPostTick()
		{
			NetworkLoopManager owner = timeManager;
			companionWall = companionCpu = 0;
			if (owner is not null)
			{
				postTickRan = true;
				postTickRanOn = owner.Tick;
			}
			try
			{
				PostTick();
			}
			finally
			{
				// Left to this turn and not called while ranking (too few viewers, or the registry emptied since).
				if (owner is null || ReferenceEquals(owner, companionTimeManager))
				{
					RunCompanion();
					companionFinish?.Invoke();
				}
			}
		}

		private static void PostTick()
		{
			if (timeManager == null)
			{
				return;
			}
			AdmitPendingBlows();
			uint tick = timeManager.Tick;
			bool due = (int)(tick - nextPassTick) >= 0;
			if (!due && !passOpen)
			{
				return;
			}
			if (due && !ObserverStreamingPolicy.SpreadPass)
			{
				nextPassTick = tick + ObserverStreamingPolicy.RescheduleIntervalTicks;
				RunPass();
				return;
			}

			/* A spread pass: its first tick refreshes and prepares every occupied scene, then every tick ranks an even
			 * share of the viewers left over the ticks left before the next pass is due, and the tick that ranks the last
			 * one ends it. At 350 players in one crowd the whole pass was ~40 ms in one tick every half second. */
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			TickPhaseClock.Stamp spotStart = TickPhaseClock.Now();
			using (Markers.Pass.Auto())
			{
				if (due)
				{
					if (passOpen)
					{
						RankViewers(int.MaxValue);
						EndPass();
						PruneAfterPass();
					}
					nextPassTick = tick + ObserverStreamingPolicy.RescheduleIntervalTicks;
					BeginPass();
				}
				uint ticksLeft = System.Math.Max(1u, nextPassTick - tick);
				int share = (int)((passViewersLeft + ticksLeft - 1) / ticksLeft);
				if (RankViewers(share))
				{
					EndPass();
					PruneAfterPass();
				}
			}
			NoteStepTime(started, spotStart);
		}

		/// <summary>One tick's share of the visibility work: counted in the tick phases and as the longest step.</summary>
		private static void NoteStepTime(long started, TickPhaseClock.Stamp spotStart)
		{
			// The companion's work inside it is its own spot.
			if (spotStart.Wall != 0)
			{
				spotStart = new TickPhaseClock.Stamp(spotStart.Wall + companionWall, spotStart.Cpu != 0 ? spotStart.Cpu + companionCpu : 0);
				started += companionWall;
			}
			TickPhaseClock.AddSpot(TickPhaseClock.Spot.ObserverPass, spotStart);
			double milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000d / System.Diagnostics.Stopwatch.Frequency;
			if (milliseconds > LongestPassMilliseconds)
			{
				LongestPassMilliseconds = milliseconds;
			}
		}

		/// <summary>
		/// The bookkeeping a finished pass leaves to tidy: the minimum-time records of viewers gone, blows past their memory,
		/// and the pairs of a viewer gone with no blow left. (A ranked viewer's records that hold nothing any more are dropped
		/// as it is ranked: <see cref="VisibilityPairRules.Compact"/>.)
		/// </summary>
		private static void PruneAfterPass()
		{
			if (viewerPairsByClientId.Count == 0)
			{
				return;
			}
			bool blowClock = HasBlowClock;
			uint blowNow = BlowClockTick;
			prunedViewers.Clear();
			foreach (KeyValuePair<int, ViewerPairs> viewer in viewerPairsByClientId)
			{
				ViewerPairs pairs = viewer.Value;
				if (blowClock && pairs.Blows > 0)
				{
					pairs.Blows = VisibilityPairRules.ForgetOldBlows(pairs.Cells, blowNow, ObserverStreamingPolicy.BlowMemoryTicks);
				}
				if (!pairs.Ranked)
				{
					if (pairs.Blows == 0)
					{
						prunedViewers.Add(viewer.Key);
					}
					else
					{
						VisibilityPairRules.ForgetHolds(pairs.Cells);
					}
				}
			}
			for (int i = 0; i < prunedViewers.Count; ++i)
			{
				if (viewerPairsByClientId.Remove(prunedViewers[i], out ViewerPairs gone))
				{
					Recycle(gone);
				}
			}
			if (prunedViewers.Count > 0)
			{
				ViewerMapsChanged();
			}
			prunedViewers.Clear();
		}

		/// <summary>Empties a viewer's pairs and keeps them for the next viewer.</summary>
		private static void Recycle(ViewerPairs pairs)
		{
			pairs.Cells.Clear();
			pairs.Ranked = false;
			pairs.Blows = 0;
			pairs.NextRanking();
			spareViewerPairs.Push(pairs);
		}

		/* Test seams: a viewer's ranking written by hand, so the pair rules can be tested without a pass. */

		/// <summary>Starts a new ranking for the viewer and counts it ranked, as a pass would.</summary>
		internal static void SeedRanking(int clientId)
		{
			ViewerPairs pairs = PairsFor(clientId);
			pairs.NextRanking();
			pairs.Ranked = true;
			rankedClientIds.Add(clientId);
		}

		/// <summary>Ranks an object for the viewer under its current ranking, against the default budget.</summary>
		internal static void SeedRank(int clientId, int objectId, int rank)
		{
			ViewerPairs pairs = PairsFor(clientId);
			ref VisibilityPair pair = ref pairs.Cells.At(VisibilityPairRules.ForRanking(pairs.Cells, objectId, pairs.Gen));
			pair.Rank = rank;
			pair.Budget = ObserverStreamingPolicy.VisibilityBudget;
			pair.Flags |= VisibilityPairRules.Ranked;
		}

		/// <summary>Sets or clears one of the ranking's flags (<see cref="VisibilityPairRules.Pinned"/>, ...) on a pair.</summary>
		internal static void SeedFlag(int clientId, int objectId, byte flag, bool set)
		{
			ViewerPairs pairs = PairsFor(clientId);
			ref VisibilityPair pair = ref pairs.Cells.At(VisibilityPairRules.ForRanking(pairs.Cells, objectId, pairs.Gen));
			pair.Flags = set ? (byte)(pair.Flags | flag) : (byte)(pair.Flags & ~flag);
		}

		/// <summary>Gives a pair a standing under the viewer's current ranking.</summary>
		internal static void SeedStanding(int clientId, int objectId, float standing)
		{
			ViewerPairs pairs = PairsFor(clientId);
			ref VisibilityPair pair = ref pairs.Cells.At(VisibilityPairRules.ForRanking(pairs.Cells, objectId, pairs.Gen));
			pair.Standing = standing;
			pair.Flags |= VisibilityPairRules.HasStanding;
		}

		/// <summary>Forgets every viewer's ranking and records, leaving the registered objects alone.</summary>
		internal static void ForgetViewers()
		{
			rankedClientIds.Clear();
			ForgetViewerPairs();
		}

		/// <summary>Forgets every viewer's pairs (<see cref="Clear"/>).</summary>
		private static void ForgetViewerPairs()
		{
			foreach (ViewerPairs pairs in viewerPairsByClientId.Values)
			{
				Recycle(pairs);
			}
			viewerPairsByClientId.Clear();
			ViewerMapsChanged();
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
		public static void NoteBlow(NetworkSystemObject attacker, NetworkSystemObject victim)
		{
			if (attacker == null || victim == null || attacker == victim || !HasBlowClock)
			{
				return;
			}
			NoteBlowFor(victim, attacker);
			NoteBlowFor(attacker, victim);
		}

		private static void NoteBlowFor(NetworkSystemObject viewer, NetworkSystemObject other)
		{
			if (!entriesByObject.TryGetValue(viewer, out ObserverStreamingEntry viewerEntry) || !viewerEntry.IsPlayer)
			{
				return;
			}
			Connection connection = OwnerOf(viewer);
			if (!IsValid(connection))
			{
				return;
			}
			int otherId = ObjectIdOf(other);
			ViewerPairs pairs = PairsFor(ClientIdOf(connection));
			bool known = VisibilityPairRules.NoteBlow(pairs.Cells, otherId, BlowClockTick);
			if (!known)
			{
				pairs.Blows++;
			}
			NoteResourceWant(connection, otherId);
			if (!known || !IsObservedBy(other, connection))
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
		public static bool WantsLiveResources(Connection viewer, int objectId)
		{
			if (!ObserverStreamingPolicy.ResourceInterest || viewer is null)
			{
				return true;
			}
			ViewerLookup lookup = LookupFor(viewer);
			if (!lookup.Ranked)
			{
				return true;
			}
			NetworkSystemObject viewerObject = viewer.FirstObject();
			if (viewerObject != null)
			{
				ObserverStreamingEntry viewerEntry = ViewerEntryOf(lookup, viewerObject);
				if (viewerEntry != null && viewerEntry.CurrentTargetObjectId == objectId)
				{
					return true;
				}
			}
			ViewerPairs pairs = lookup.Pairs;
			int cell = pairs.Cells.IndexOf(objectId);
			if (cell < 0)
			{
				return false;
			}
			ref VisibilityPair pair = ref pairs.Cells.At(cell);
			return VisibilityPairRules.Has(pair, pairs.Gen, VisibilityPairRules.Pinned) ||
				VisibilityPairRules.Has(pair, pairs.Gen, VisibilityPairRules.Engaged) ||
				(HasBlowClock && (pair.Holds & VisibilityPairRules.Blow) != 0 &&
					BlowClockTick - pair.BlowTick <= ObserverStreamingPolicy.BlowMemoryTicks);
		}

		/// <summary>True when the viewer struck or was struck by the object within <see cref="ObserverStreamingPolicy.BlowMemoryTicks"/>.</summary>
		public static bool HasRecentBlow(int viewerClientId, int objectId)
		{
			return HasBlowClock &&
				viewerPairsByClientId.TryGetValue(viewerClientId, out ViewerPairs pairs) &&
				VisibilityPairRules.HasRecentBlow(pairs.Cells, objectId, BlowClockTick, ObserverStreamingPolicy.BlowMemoryTicks);
		}

		/// <summary>
		/// <see cref="HasRecentBlow(int, int)"/> for the viewer a ranking is under way for, read on the ranking's thread
		/// against the blow clock the batch was taken at.
		/// </summary>
		private static bool HasRecentBlow(ViewerPairs pairs, int objectId)
		{
			return batchHasBlowClock &&
				VisibilityPairRules.HasRecentBlow(pairs.Cells, objectId, batchBlowTick, ObserverStreamingPolicy.BlowMemoryTicks);
		}

		/// <summary>Stands in for the server's tick in the blow memory, for tests without a NetworkManager. Null uses the server's.</summary>
		public static uint? BlowClockOverride { get; set; }
		private static bool HasBlowClock => BlowClockOverride.HasValue || timeManager != null;
		private static uint BlowClockTick => BlowClockOverride ?? (timeManager != null ? timeManager.Tick : 0u);

		/// <summary>
		/// Pins each pending (viewer, other) pair and refreshes the other object's interest (FishNet re-tested the one pair at
		/// once).
		/// </summary>
		private static void AdmitPendingBlows()
		{
			if (pendingBlowAdmissions.Count == 0)
			{
				return;
			}
			for (int i = 0; i < pendingBlowAdmissions.Count; ++i)
			{
				(Connection viewer, NetworkSystemObject other) = pendingBlowAdmissions[i];
				NetworkSystem otherSystem = other != null ? other.FirstSystem : null;
				if (viewer is null || !viewer.IsUsable || otherSystem == null || !otherSystem.IsStarted || IsObservedBy(other, viewer))
				{
					continue;
				}
				// Pinned under the viewer's current ranking, until the next one decides afresh.
				ViewerPairs pairs = PairsFor(ClientIdOf(viewer));
				pairs.Cells.At(VisibilityPairRules.ForRanking(pairs.Cells, ObjectIdOf(other), pairs.Gen)).Flags |= VisibilityPairRules.Pinned;
				otherSystem.CoreManager.InterestManager.RefreshInterest(otherSystem);
			}
			pendingBlowAdmissions.Clear();
		}

		/// <summary>
		/// Runs one scheduling pass over every registered character. Public so a server can
		/// force a pass after a bulk change (a load boundary) and so tests can drive it.
		/// </summary>
		public static void RunPass()
		{
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			TickPhaseClock.Stamp spotStart = TickPhaseClock.Now();
			using (Markers.Pass.Auto())
			{
				RunPassCore();
			}
			NoteStepTime(started, spotStart);
			PruneAfterPass();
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
			if (passOpen)
			{
				RankViewers(int.MaxValue);
				EndPass();
			}
			BeginPass();
			RankViewers(int.MaxValue);
			EndPass();
		}

		/// <summary>
		/// One tick of a spread pass, as <see cref="OnPostTick"/> runs it: begins a pass when none is under way, ranks at
		/// most <paramref name="viewers"/> of its viewers, and ends it once the last is ranked. True when this step ended it.
		/// </summary>
		internal static bool StepSpreadPass(int viewers)
		{
			if (!passOpen)
			{
				BeginPass();
			}
			if (!RankViewers(viewers))
			{
				return false;
			}
			EndPass();
			PruneAfterPass();
			return true;
		}

		/// <summary>True while a spread pass has begun and not every viewer is ranked yet.</summary>
		internal static bool PassUnderWay => passOpen;

		/// <summary>
		/// A pass's first part: refreshes every occupied scene, stamps the empty ones, and prepares each occupied one for
		/// ranking (density ranges, its grid, its viewers). The viewers are ranked after (<see cref="RankViewers"/>).
		/// </summary>
		private static void BeginPass()
		{
			passViewers = passLimitedPairs = passRangeChanges = passPinned = passBudgetExcluded = 0;
			passByteEvicted = passByteSlowed = passEntriesRefreshed = passQuietScenes = passEntriesStamped = 0;
			rankedThisPass.Clear();
			measuredThisPass.Clear();
			passGroups.Clear();
			passGroupIndex = 0;
			passViewerIndex = 0;
			passViewersLeft = 0;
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
						passQuietScenes++;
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
					PrepareScene(group);
					passGroups.Add(group);
					passViewersLeft += group.Viewers.Count;
				}
			}
			passOpen = true;
		}

		/// <summary>
		/// Ranks up to <paramref name="most"/> of the pass's viewers not ranked yet, in scene order, as one batch
		/// (<see cref="RankBatch"/>). True when none is left.
		/// </summary>
		private static bool RankViewers(int most)
		{
			bool done = true;
			using (Markers.Rank.Auto())
			{
				while (done && passGroupIndex < passGroups.Count)
				{
					SceneGroup group = passGroups[passGroupIndex];
					List<ObserverStreamingEntry> viewers = group.Viewers;
					while (passViewerIndex < viewers.Count)
					{
						if (most <= 0)
						{
							done = false;
							break;
						}
						ObserverStreamingEntry viewer = viewers[passViewerIndex++];
						passViewersLeft--;
						most--;
						BeginRanking(group, viewer);
					}
					if (done)
					{
						passGroupIndex++;
						passViewerIndex = 0;
					}
				}
				RankBatch();
			}
			return done;
		}

		/// <summary>
		/// Takes one viewer into the batch (main thread): checks it is still there to rank, and readies the per-viewer state
		/// its ranking fills.
		/// </summary>
		private static void BeginRanking(SceneGroup group, ObserverStreamingEntry viewer)
		{
			// Gone, or moved to another scene, since the pass began.
			if (!ReferenceEquals(viewer.Group, group))
			{
				return;
			}
			NetworkSystemObject viewerObject = viewer.NetworkObject;
			Connection viewerConnection = ReferenceEquals(viewerObject, null) ? null : OwnerOf(viewerObject);
			if (!IsValid(viewerConnection))
			{
				return;
			}
			int clientId = ClientIdOf(viewerConnection);
			if (rankedThisPass.Contains(clientId) || !batchClientIds.Add(clientId))
			{
				return;
			}

			passViewers++;
			if (batchCount == batch.Length)
			{
				System.Array.Resize(ref batch, batch.Length * 2);
			}
			ViewerRanking ranking = batch[batchCount] ??= new ViewerRanking();
			batchCount++;
			ranking.Group = group;
			ranking.Viewer = viewer;
			ranking.Connection = viewerConnection;
			ViewerPairs pairs = PairsFor(clientId);
			pairs.NextRanking();
			ranking.Pairs = pairs;
			ranking.Gen = pairs.Gen;
			ranking.LastWants = ResourceWantsLastFor(viewerConnection);
		}

		/// <summary>
		/// Ranks the batch's viewers, on the job workers when there are enough of them (the main thread helps while it waits),
		/// then applies what each decided on the main thread, in the order they were taken: the result does not depend on
		/// which thread ranked whom.
		/// </summary>
		private static void RankBatch()
		{
			if (batchCount == 0)
			{
				return;
			}
			batchRateCap = ObserverStreamingPolicy.FullRateObserverCap;
			batchEngagedBudget = ObserverStreamingPolicy.EngagedFullRateBudget;
			batchEngagedOverflow = ObserverStreamingPolicy.EngagedOverflowInterval;
			batchTickRate = timeManager != null ? (int)timeManager.TickRate : 30;
			batchNow = timeManager != null ? timeManager.Tick : 0u;
			batchHasBlowClock = HasBlowClock;
			batchBlowTick = BlowClockTick;
			batchAppliesLimits = ApplyLimitsOnWorkers;
			if (batchAppliesLimits)
			{
				// Each viewer's list from its last ranking, looked up here: the map is the main thread's.
				for (int i = 0; i < batchCount; ++i)
				{
					ViewerRanking viewer = batch[i];
					limitedByClientId.TryGetValue(ClientIdOf(viewer.Connection), out viewer.Limited);
					viewer.LimitedIsNew = false;
					viewer.Applied = false;
				}
			}

			if (ObserverStreamingPolicy.ParallelRanking &&
				batchCount >= System.Math.Max(1, ObserverStreamingPolicy.ParallelRankingMinimumViewers) &&
				Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount > 0)
			{
				JobHandle ranking = new RankJob().Schedule(batchCount, System.Math.Max(1, ObserverStreamingPolicy.ParallelRankingBatchSize));
				if (companion != null && ReferenceEquals(timeManager, companionTimeManager) && postTickRan && timeManager is not null && postTickRanOn == timeManager.Tick)
				{
					JobHandle.ScheduleBatchedJobs();
					RunCompanion();
					CompanionOverlaps++;
				}
				ranking.Complete();
				ParallelRankedViewers += batchCount;
			}
			else
			{
				for (int i = 0; i < batchCount; ++i)
				{
					RankOne(batch[i]);
				}
				MainRankedViewers += batchCount;
			}

			for (int i = 0; i < batchCount; ++i)
			{
				ApplyRanking(batch[i]);
				batch[i].Release();
			}
			batchCount = 0;
			batchClientIds.Clear();
			// The end of a pass, which may follow, is free to touch anything.
			companionFinish?.Invoke();
		}

		/// <summary>Ranks one viewer of the batch (a managed job: it reads the batch through the registry's statics).</summary>
		private struct RankJob : IJobParallelFor
		{
			public void Execute(int index)
			{
				RankOne(batch[index]);
			}
		}

		/// <summary>Ranks one viewer on whichever thread runs it; a throw is kept for the main thread to report.</summary>
		private static void RankOne(ViewerRanking ranking)
		{
			try
			{
				RankViewer(ranking, Scratch);
				DiffResourceWants(ranking);
				// Records that hold nothing any more, and pairs left with nothing in them, go: this viewer's cells only.
				VisibilityPairRules.Compact(ranking.Pairs.Cells, ranking.Gen, batchNow, MinimumHiddenTicks);
				if (batchAppliesLimits)
				{
					ApplyLimitsOnRankingThread(ranking);
				}
			}
			catch (System.Exception e)
			{
				ranking.Fault = e;
			}
		}

		/// <summary>
		/// Applies one viewer's ranking (main thread): the send intervals it gives replace the ones its last ranking set, then
		/// its near-combat state and its share of the pass's counts.
		/// </summary>
		private static void ApplyRanking(ViewerRanking ranking)
		{
			int clientId = ClientIdOf(ranking.Connection);
			if (ranking.Fault != null)
			{
				// Left unranked: the pass's end drops what the last pass gave it, as for a viewer gone.
				if (RankFaults++ % 1000 == 0)
				{
					Log.Error(LogTag, $"Ranking viewer {clientId} threw ({RankFaults} so far): {ranking.Fault}");
				}
				return;
			}

			if (ranking.Applied)
			{
				// Set already, on the ranking's thread; a list it had to make is filed here, where it was filed before.
				if (ranking.LimitedIsNew)
				{
					limitedByClientId[clientId] = ranking.Limited;
				}
			}
			else
			{
				List<LimitedPair> limited = ClearLimitsOf(clientId);
				List<(ObserverStreamingEntry Entry, byte Interval, ObserverStreamingEntry.IntervalOrigin Origin)> limits = ranking.Limits;
				for (int i = 0, count = limits.Count; i < count; ++i)
				{
					(ObserverStreamingEntry entry, byte interval, ObserverStreamingEntry.IntervalOrigin origin) = limits[i];
					Limit(entry, ranking.Connection, interval, origin, ref limited);
				}
			}

			bool nearCombat = ranking.NearCombat ||
				(ranking.HarmTarget != null &&
				 ObserverStreamingPolicy.TargetMeansCombat(ranking.HarmTarget.InCombat,
					HarmRule.MayHarm(ranking.Viewer.Character, ranking.HarmTarget.Character, out _)));
			if (nearCombat)
			{
				nearCombatClientIds.Add(clientId);
			}
			else
			{
				nearCombatClientIds.Remove(clientId);
			}
			rankedClientIds.Add(clientId);
			ranking.Pairs.Ranked = true;
			rankedThisPass.Add(clientId);
			NoteRankedResourceWants(ranking);

			passPinned += ranking.Pinned;
			passLimitedPairs += ranking.LimitedPairs;
			passBudgetExcluded += ranking.BudgetExcluded;
			passByteEvicted += ranking.ByteEvicted;
			passByteSlowed += ranking.ByteSlowed;
		}

		/// <summary>
		/// True for each viewer's send intervals to be set by the thread that ranked it, on the job workers with the ranking,
		/// instead of one viewer after another on the main thread when the batch is applied. Off, as before. Server only.
		/// </summary>
		/// <remarks>
		/// <para>
		/// A viewer's intervals live in one record per entry, at the viewer's own slot of its scene's slot table: viewers
		/// ranked together write different records, and nothing the ranking reads is among them. So each viewer's clear of its
		/// last intervals and set of its new ones may run on its ranking's thread, beside the others, with the same result as
		/// one after another; only the counts of limited observers are shared, and those are stepped with interlocked
		/// operations.
		/// </para>
		/// <para>
		/// What touches more than the viewer's own records stays on the main thread, in the batch's order, as before: a viewer
		/// with no slot, one whose last intervals were set under another holding of a slot, and an entry not yet indexed by the
		/// viewer's table, outside its scene or too short for its slot (each would give a slot, index an entry anew, or grow it).
		/// The thread checks the whole viewer first and sets nothing unless all of it may be set there.
		/// </para>
		/// </remarks>
		public static bool ApplyLimitsOnWorkers = false;

		/// <summary>Whether the batch under way sets intervals on the ranking threads (<see cref="ApplyLimitsOnWorkers"/> as the batch began).</summary>
		private static bool batchAppliesLimits;

		/// <summary>Viewers whose intervals were set on their ranking's thread, and those left to the main thread.</summary>
		public static long LimitsAppliedWithRanking, LimitsAppliedOnMain;

		/// <summary>
		/// Clears the viewer's last intervals and sets its new ones on the thread that ranked it, when nothing of it reaches
		/// beyond its own records (see <see cref="ApplyLimitsOnWorkers"/>); otherwise leaves all of it to
		/// <see cref="ApplyRanking"/>. The same work, in the same order, as ClearLimitsOf and Limit.
		/// </summary>
		private static void ApplyLimitsOnRankingThread(ViewerRanking ranking)
		{
			// The slot holders are only read here: the main thread gives slots when it applies the batch, after the workers.
			Connection connection = ranking.Connection;
			if (connection is null || !ObserverSlots.TryGetHolder(connection, out ObserverSlots.Holder holder) ||
				!(holder.ObserverSlotTable is ObserverSlots.Table table))
			{
				System.Threading.Interlocked.Increment(ref LimitsAppliedOnMain);
				return;
			}
			int slot = holder.ObserverSlot;
			uint stamp = holder.ObserverSlotStamp;
			List<LimitedPair> limited = ranking.Limited;
			List<(ObserverStreamingEntry Entry, byte Interval, ObserverStreamingEntry.IntervalOrigin Origin)> limits = ranking.Limits;
			bool simple = slot >= 0 && stamp != 0u;
			if (simple && limited != null)
			{
				for (int i = 0, count = limited.Count; i < count; ++i)
				{
					LimitedPair pair = limited[i];
					if (pair.Stamp != stamp || pair.Slot != slot || !pair.Entry.IsIndexedBy(table))
					{
						simple = false;
						break;
					}
				}
			}
			if (simple)
			{
				for (int i = 0, count = limits.Count; i < count; ++i)
				{
					if (!limits[i].Entry.TakesIntervalAt(table, slot))
					{
						simple = false;
						break;
					}
				}
			}
			if (!simple)
			{
				System.Threading.Interlocked.Increment(ref LimitsAppliedOnMain);
				return;
			}

			if (limited != null)
			{
				for (int i = 0, count = limited.Count; i < count; ++i)
				{
					limited[i].Entry.ClearIntervalAt(slot, stamp);
				}
				limited.Clear();
			}
			for (int i = 0, count = limits.Count; i < count; ++i)
			{
				(ObserverStreamingEntry entry, byte interval, ObserverStreamingEntry.IntervalOrigin origin) = limits[i];
				entry.SetIntervalAt(slot, stamp, interval, origin);
				if (interval <= 1 || origin == ObserverStreamingEntry.IntervalOrigin.None)
				{
					continue;
				}
				if (limited == null)
				{
					// The viewer's first limited pair: its list is filed by the main thread (ApplyRanking).
					ranking.Limited = limited = new List<LimitedPair>();
					ranking.LimitedIsNew = true;
				}
				limited.Add(new LimitedPair { Entry = entry, Slot = slot, Stamp = stamp });
			}
			ranking.Applied = true;
			System.Threading.Interlocked.Increment(ref LimitsAppliedWithRanking);
		}

		/// <summary>Records a send interval for the ranking to give (<see cref="ApplyRanking"/> sets it on the entry).</summary>
		private static void LimitLater(ViewerRanking ranking, RankScratch scratch, int index, byte interval, ObserverStreamingEntry.IntervalOrigin origin)
		{
			ranking.Limits.Add((scratch.Entries[scratch.Candidates[index].EntryIndex], interval, origin));
			scratch.Assigned[index] = interval;
		}

		/// <summary>
		/// The pass's last part, once every viewer is ranked: publishes the nearest viewer distances it measured and its
		/// counts, and drops what the last pass gave viewers this one did not rank (gone, or no longer valid).
		/// </summary>
		private static void EndPass()
		{
			for (int i = 0; i < measuredThisPass.Count; ++i)
			{
				measuredThisPass[i].PublishViewerMeasurement();
			}
			measuredThisPass.Clear();

			departedViewers.Clear();
			foreach (int clientId in rankedClientIds)
			{
				if (!rankedThisPass.Contains(clientId))
				{
					departedViewers.Add(clientId);
				}
			}
			for (int i = 0; i < departedViewers.Count; ++i)
			{
				rankedClientIds.Remove(departedViewers[i]);
				if (viewerPairsByClientId.TryGetValue(departedViewers[i], out ViewerPairs departed))
				{
					departed.Ranked = false;
				}
				nearCombatClientIds.Remove(departedViewers[i]);
				NoteViewerUnranked(departedViewers[i]);
			}
			departedViewers.Clear();
			foreach (int clientId in limitedByClientId.Keys)
			{
				if (!rankedThisPass.Contains(clientId))
				{
					departedViewers.Add(clientId);
				}
			}
			for (int i = 0; i < departedViewers.Count; ++i)
			{
				ClearLimitsOf(departedViewers[i]);
				limitedByClientId.Remove(departedViewers[i]);
			}
			departedViewers.Clear();

			LastPassViewers = passViewers;
			LastPassLimitedPairs = passLimitedPairs;
			LastPassRangeChanges = passRangeChanges;
			LastPassPinned = passPinned;
			LastPassBudgetExcluded = passBudgetExcluded;
			LastPassByteEvicted = passByteEvicted;
			LastPassByteSlowed = passByteSlowed;
			LastPassEntriesRefreshed = passEntriesRefreshed;
			LastPassQuietScenes = passQuietScenes;
			LastPassEntriesStamped = passEntriesStamped;

			ForgetPassGroups();
			passGroupIndex = 0;
			passViewerIndex = 0;
			passViewersLeft = 0;
			passOpen = false;
		}

		/// <summary>
		/// Lets go of what a pass prepared its scenes with. A scene nobody is in is not prepared again, and an emptied one waits to
		/// be used for another: either kept the characters of its last pass after they were destroyed.
		/// </summary>
		private static void ForgetPassGroups()
		{
			for (int i = 0; i < passGroups.Count; ++i)
			{
				SceneGroup group = passGroups[i];
				group.GridEntries.Clear();
				group.GridPositions.Clear();
				group.WideEntries.Clear();
				group.Viewers.Clear();
			}
			passGroups.Clear();
		}

		/// <summary>Clears every send interval the viewer's last ranking set, ahead of ranking it again (or when it is gone).</summary>
		/// <returns>The viewer's list, emptied; null when it has none.</returns>
		private static List<LimitedPair> ClearLimitsOf(int clientId)
		{
			if (!limitedByClientId.TryGetValue(clientId, out List<LimitedPair> limited))
			{
				return null;
			}
			for (int i = 0; i < limited.Count; ++i)
			{
				LimitedPair pair = limited[i];
				pair.Entry.ClearInterval(pair.Slot, pair.Stamp);
			}
			limited.Clear();
			return limited;
		}

		/// <summary>Sets one observer's send interval on an entry and remembers it, so the viewer's next ranking clears it.</summary>
		/// <param name="limited">The viewer's list, looked up once for all its pairs; made and filed here when it has none yet.</param>
		private static void Limit(ObserverStreamingEntry entry, Connection viewerConnection, byte interval, ObserverStreamingEntry.IntervalOrigin origin,
			ref List<LimitedPair> limited)
		{
			entry.SetInterval(viewerConnection, interval, origin);
			if (interval <= 1 || origin == ObserverStreamingEntry.IntervalOrigin.None)
			{
				return;
			}
			if (limited == null)
			{
				limitedByClientId[ClientIdOf(viewerConnection)] = limited = new List<LimitedPair>();
			}
			ObserverSlots.Holder holder = ObserverSlots.HolderOf(viewerConnection);
			limited.Add(new LimitedPair { Entry = entry, Slot = holder.ObserverSlot, Stamp = holder.ObserverSlotStamp });
		}

		/// <summary>
		/// Prepares one occupied scene for ranking: density ranges, then its objects in a grid whose cell is the widest range
		/// among them (the wide-range ones aside), and its players, the viewers to rank.
		/// </summary>
		private static void PrepareScene(SceneGroup group)
		{
			List<ObserverStreamingEntry> sceneEntries = group.Entries;
			using (Markers.Density.Auto())
			{
				ApplyDensityRanges(sceneEntries);
			}

			/* Objects admitted from farther than WideRangeThreshold (Titans) are read by every viewer, as
			 * before; everything else goes in a grid whose cell is the widest range among them, so a viewer's
			 * query is a few cells. Ranges are fixed for the rest of the pass (ApplyDensityRanges ran first). */
			group.GridEntries.Clear();
			group.GridPositions.Clear();
			group.WideEntries.Clear();
			group.Viewers.Clear();
			group.MaxAdmittingRange = 0f;
			group.HasUnrangedObjects = false;
			for (int i = 0; i < sceneEntries.Count; ++i)
			{
				ObserverStreamingEntry entry = sceneEntries[i];
				if (entry.IsPlayer)
				{
					group.Viewers.Add(entry);
				}
				bool ranged = entry.HasDistanceCondition && entry.AppliedRange > 0f;
				if (ranged && entry.AppliedRange > ObserverStreamingPolicy.WideRangeThreshold)
				{
					group.WideEntries.Add(entry);
					continue;
				}
				group.GridEntries.Add(entry);
				group.GridPositions.Add(entry.Position);
				if (ranged)
				{
					group.MaxAdmittingRange = Mathf.Max(group.MaxAdmittingRange, entry.AppliedRange);
				}
				else
				{
					group.HasUnrangedObjects = true;
				}
			}
			group.ProximityReach = ViewerProximityReach;
			using (Markers.Grid.Auto())
			{
				group.Grid.Build(group.GridPositions, Mathf.Max(MinimumGridCell, group.MaxAdmittingRange));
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
				measuredThisPass.Add(entry);
				entry.RefreshedOnPass = passSerial;
				passEntriesRefreshed++;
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
				passEntriesStamped++;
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
					passRangeChanges++;
				}
			}
		}

		/// <summary>
		/// Ranks the characters one player observes and rate limits all but the top
		/// <see cref="ObserverStreamingPolicy.FullRateObserverCap"/>, against its scene as the pass prepared it.
		/// </summary>
		/// <remarks>
		/// May run on a job worker, beside other viewers' rankings: it reads plain data nothing writes while the batch runs (the
		/// prepared scene, the entries' cached state, the blow memory, the observer sets), writes only its own viewer's state
		/// and its thread's scratch, and leaves what viewers share (send intervals, near combat) to <see cref="ApplyRanking"/>.
		/// The one shared write, the nearest viewer distance, is an atomic minimum.
		/// </remarks>
		private static void RankViewer(ViewerRanking ranking, RankScratch scratch)
		{
			ObserverStreamingEntry viewer = ranking.Viewer;
			SceneGroup group = ranking.Group;
			List<Candidate> candidates = scratch.Candidates;
			List<ObserverStreamingEntry> entries = scratch.Entries;
			List<int> nearby = scratch.Nearby;
			candidates.Clear();
			entries.Clear();
			float viewerRange = viewer.AppliedRange > 0f ? viewer.AppliedRange : ObserverStreamingPolicy.DensityRadius;
			float engagementRange = ObserverStreamingPolicy.ResolveEngagementRange(viewer.LongestAbilityRange);
			long viewerTargetId = viewer.CurrentTargetObjectId;

			CellMap<VisibilityPair> cells = ranking.Pairs.Cells;

			/* Only the objects that could pass a test below are read: the grid's query reaches the widest
			 * range that admits a grid object and the proximity the AI asks about, and the wide-range objects
			 * (Titans) are all read. Every object left out is beyond all of those, so it would have been
			 * skipped by the range filter and its distance would not have changed a nearest-viewer answer
			 * anyone reads (see RequireViewerProximity). */
			using (Markers.Query.Auto())
			{
				float queryRange = Mathf.Max(group.MaxAdmittingRange, group.HasUnrangedObjects ? viewerRange : 0f);
				group.Grid.Query(viewer.Position, Mathf.Max(queryRange, group.ProximityReach), nearby);
			}
			// Room for a cell per object that may become a candidate, so the slots taken below stay put for the ranking.
			cells.EnsureCapacity(cells.Count + nearby.Count + group.WideEntries.Count);
			for (int n = 0; n < nearby.Count; ++n)
			{
				ObserverStreamingEntry observed = group.GridEntries[nearby[n]];
				// Gone or moved to another scene since the pass began (a spread pass ranks over several ticks).
				if (ReferenceEquals(observed.Group, group))
				{
					Consider(ranking, candidates, entries, viewer, observed, viewerRange, engagementRange, viewerTargetId);
				}
			}
			for (int w = 0; w < group.WideEntries.Count; ++w)
			{
				ObserverStreamingEntry observed = group.WideEntries[w];
				if (ReferenceEquals(observed.Group, group))
				{
					Consider(ranking, candidates, entries, viewer, observed, viewerRange, engagementRange, viewerTargetId);
				}
			}

			for (int c = 0; c < candidates.Count; ++c)
			{
				if (candidates[c].Engaged)
				{
					cells.At(candidates[c].Cell).Flags |= VisibilityPairRules.Engaged;
					ranking.EngagedIds.Add(candidates[c].ObjectId);
				}
			}
			ranking.NearCombat = IsNearCombat(viewer.InCombat, candidates);
			RankCandidates(ranking, scratch);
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
		private static void Consider(ViewerRanking ranking, List<Candidate> candidates, List<ObserverStreamingEntry> entries, ObserverStreamingEntry viewer, ObserverStreamingEntry observed, float viewerRange, float engagementRange, long viewerTargetId)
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
			 * player near", a question it used to answer from the object's observers — a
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

			int objectId = observed.ObjectId;
			int cell = VisibilityPairRules.ForRanking(ranking.Pairs.Cells, objectId, ranking.Gen);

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
				 HasRecentBlow(ranking.Pairs, objectId));

			/* The target pin is bounded by the engagement ceiling like the other two.
			 * Previously implicit (hover targeting reaches 50 m at most), it has to be
			 * explicit now that the id can be client-reported: a forged or stale id naming
			 * something across the map must not hold a budget slot. */
			bool targeted = viewerTargetId != 0 &&
				observed.ObjectId == viewerTargetId &&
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
				ranking.Pairs.Cells.At(cell).Flags |= VisibilityPairRules.Pinned;
				ranking.PinnedIds.Add(objectId);
				ranking.Pinned++;
			}

			bool combatRelevant = engagedWith || (targeted && observed.InCombat);
			if (!combatRelevant && targeted &&
				viewer.Character != null && observed.Character != null &&
				// Prey and territorial wildlife may be hunted but never come for anyone: hovering a deer is no fight.
				WildlifeRules.RoleOf(observed.Character) is WildlifeRole wild &&
				(wild == WildlifeRole.None || wild == WildlifeRole.Predator))
			{
				/* Whether this target means a fight now rests on HarmRule.MayHarm (ObserverStreamingPolicy.TargetMeansCombat),
				 * which asks every module's relations and may read what only the main thread may: asked there, when the
				 * ranking is applied, and only if nothing else has put the viewer near combat. */
				ranking.HarmTarget = observed;
			}

			candidates.Add(new Candidate
			{
				EntryIndex = entries.Count,
				ObjectId = objectId,
				Cell = cell,
				Score = ObserverStreamingPolicy.Score(observed.InCombat, sameParty, sameGuild, distance, viewerRange),
				Distance = distance,
				Pinned = pinned,
				Engaged = distance <= engagementRange,
				Fighting = engagedWith || targeted,
				CombatRelevant = combatRelevant,
			});
			entries.Add(observed);
		}

		/// <summary>
		/// Sorts one viewer's candidates (a total order, so the result does not depend on the order they were found in),
		/// ranks each within its classification and rate limits all but the most relevant.
		/// </summary>
		private static void RankCandidates(ViewerRanking ranking, RankScratch scratch)
		{
			Connection viewerConnection = ranking.Connection;
			CellMap<VisibilityPair> cells = ranking.Pairs.Cells;
			List<Candidate> candidates = scratch.Candidates;
			Dictionary<int, int> classRanks = scratch.ClassRanks;
			List<ObserverStreamingPolicy.BudgetSlot> budgetSlots = scratch.BudgetSlots;
			List<int> budgetCandidateIndices = scratch.BudgetCandidateIndices;
			List<byte> assigned = scratch.Assigned;
			int rateCap = batchRateCap;
			int engagedBudget = batchEngagedBudget;
			byte engagedOverflow = batchEngagedOverflow;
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
			budgetSlots.Clear();
			budgetCandidateIndices.Clear();
			assigned.Clear();
			for (int i = 0; i < candidates.Count; ++i)
			{
				Candidate candidate = candidates[i];
				ObserverStreamingEntry entry = scratch.Entries[candidate.EntryIndex];
				assigned.Add(1);

				int bucket = entry.RankBucket;
				classRanks.TryGetValue(bucket, out int classRank);
				classRanks[bucket] = classRank + 1;

				int budget = entry.VisibilityBudget;
				ref VisibilityPair pair = ref cells.At(candidate.Cell);
				pair.Rank = classRank;
				pair.Budget = budget;
				pair.Flags |= VisibilityPairRules.Ranked;

				if (budget > 0 && !candidate.Pinned && classRank >= budget)
				{
					ranking.BudgetExcluded++;
				}

				if (byteBudget)
				{
					/* Only what the count budget lets the viewer see competes for its bytes, with the same hysteresis as
					 * IsWithinVisibilityBudget so the two agree about who is visible. Recorded BEFORE the rate rules below
					 * count this candidate against the engaged budget, so DesiredInterval sees the earlier ones only. */
					bool currentlyVisible = entry.IsObservedBy(viewerConnection);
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
							Moving = entry.MovedSinceLastPass,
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
						LimitLater(ranking, scratch, i, engagedOverflow, ObserverStreamingEntry.IntervalOrigin.EngagedOverflow);
						ranking.LimitedPairs++;
					}
					continue;
				}

				if (i >= rateCap)
				{
					byte interval = ObserverStreamingPolicy.LodInterval(candidate.Distance);
					if (interval > 1)
					{
						LimitLater(ranking, scratch, i, interval, ObserverStreamingEntry.IntervalOrigin.RelevanceCap);
						ranking.LimitedPairs++;
					}
				}
			}

			if (byteBudget)
			{
				ApplyByteBudget(ranking, scratch);
			}
			RecordStandings(ranking, scratch);
		}

		/// <summary>
		/// Each candidate's standing for this viewer (<see cref="VisibilityPair.Standing"/>): counts, per classification, the
		/// candidates the viewer is shown (pinned, or inside the count budget and not left out by the byte budget), and divides
		/// each candidate's rank by that count.
		/// </summary>
		private static void RecordStandings(ViewerRanking ranking, RankScratch scratch)
		{
			CellMap<VisibilityPair> cells = ranking.Pairs.Cells;
			uint gen = ranking.Gen;
			List<Candidate> candidates = scratch.Candidates;
			Dictionary<int, int> admittedByBucket = scratch.AdmittedByBucket;
			admittedByBucket.Clear();
			for (int i = 0; i < candidates.Count; ++i)
			{
				Candidate candidate = candidates[i];
				ObserverStreamingEntry entry = scratch.Entries[candidate.EntryIndex];
				int budget = entry.VisibilityBudget;
				ref VisibilityPair pair = ref cells.At(candidate.Cell);
				bool shown = candidate.Pinned ||
					(!VisibilityPairRules.Has(pair, gen, VisibilityPairRules.Evicted) &&
					 (budget <= 0 || (VisibilityPairRules.Has(pair, gen, VisibilityPairRules.Ranked) && pair.Rank < budget)));
				if (shown)
				{
					admittedByBucket.TryGetValue(entry.RankBucket, out int count);
					admittedByBucket[entry.RankBucket] = count + 1;
				}
			}
			for (int i = 0; i < candidates.Count; ++i)
			{
				Candidate candidate = candidates[i];
				ref VisibilityPair pair = ref cells.At(candidate.Cell);
				if (!VisibilityPairRules.Has(pair, gen, VisibilityPairRules.Ranked))
				{
					continue;
				}
				admittedByBucket.TryGetValue(scratch.Entries[candidate.EntryIndex].RankBucket, out int admitted);
				pair.Standing = pair.Rank / (float)Mathf.Max(1, admitted);
				pair.Flags |= VisibilityPairRules.HasStanding;
			}
		}

		/// <summary>The character's standing for the viewer on the last pass, or false when it was not ranked.</summary>
		internal static bool TryGetStanding(int viewerClientId, int observedObjectId, out float standing)
		{
			standing = 0f;
			return viewerPairsByClientId.TryGetValue(viewerClientId, out ViewerPairs pairs) &&
				VisibilityPairRules.TryGetStanding(pairs.Cells, pairs.Gen, observedObjectId, out standing);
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
		private static void ApplyByteBudget(ViewerRanking ranking, RankScratch scratch)
		{
			List<ObserverStreamingPolicy.BudgetSlot> budgetSlots = scratch.BudgetSlots;
			if (budgetSlots.Count == 0)
			{
				return;
			}
			ObserverStreamingPolicy.FitByteBudget(budgetSlots, ObserverStreamingPolicy.ByteBudget, batchTickRate, ObserverStreamingPolicy.MaxSendInterval);
			for (int s = 0; s < budgetSlots.Count; ++s)
			{
				ObserverStreamingPolicy.BudgetSlot slot = budgetSlots[s];
				int index = scratch.BudgetCandidateIndices[s];
				ObserverStreamingEntry entry = scratch.Entries[scratch.Candidates[index].EntryIndex];
				if (!slot.Admitted)
				{
					ranking.Pairs.Cells.At(scratch.Candidates[index].Cell).Flags |= VisibilityPairRules.Evicted;
					ranking.ByteEvicted++;
					continue;
				}
				// Slower than the rules above gave it, and than any interval this ranking already gave it.
				if (!slot.Engaged && slot.Interval > slot.DesiredInterval && slot.Interval > scratch.Assigned[index])
				{
					LimitLater(ranking, scratch, index, slot.Interval, ObserverStreamingEntry.IntervalOrigin.ByteBudget);
					ranking.ByteSlowed++;
				}
			}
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
			return a.ObjectId.CompareTo(b.ObjectId);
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
