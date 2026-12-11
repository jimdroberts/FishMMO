#if UNITY_EDITOR || DEVELOPMENT_BUILD
#define DEVELOPMENT
#endif
using FishNet.Connection;
using FishNet.Managing.Object;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishNet.Observing;
using FishNet.Serializing;
using FishNet.Transporting;
using GameKit.Dependencies.Utilities;
using System.Collections.Generic;
using FishNet.Component.Observing;
using FishNet.Utility.Extension;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_6000_5_OR_NEWER
using SceneHandle = System.UInt64;
#else
using SceneHandle = System.Int32;
#endif

namespace FishNet.Managing.Server
{
    public partial class ServerObjects : ManagedObjects
    {
        #region Private.
        /// <summary>
        /// Cache filled with objects which observers are being updated.
        /// This is primarily used to invoke events after all observers are updated, rather than as each is updated.
        /// </summary>
        private List<NetworkObject> _observerChangedObjectsCache = new(100);
        /// <summary>
        /// NetworkObservers which require regularly iteration.
        /// </summary>
        private List<NetworkObject> _timedNetworkObservers = new();
        /// <summary>
        /// Index in TimedNetworkObservers to start on next cycle.
        /// </summary>
        private int _nextTimedObserversIndex;
        /// <summary>
        /// Used to write spawns for everyone. This writer will exclude owner only information.
        /// </summary>
        private PooledWriter _writer = new();
        /// <summary>
        /// Indexes within TimedNetworkObservers which are unset.
        /// </summary>
        private Queue<int> _emptiedTimedIndexes = new();
        #endregion

        #region FISHMMO EDIT: scene-scoped timed observer pass.
        /// <summary>
        /// Server-side connections per scene, kept as a mirror of each connection's Scenes by NetworkConnection.AddToScene,
        /// RemoveFromScene and ResetState. The timed observer pass reads it to test an object with a SceneCondition only
        /// against connections in the object's scene.
        /// </summary>
        internal readonly SceneConnectionIndex<SceneHandle, NetworkConnection> ObserverSceneConnections = new();
        /// <summary>
        /// This tick's timed objects that are tested against every authenticated connection.
        /// </summary>
        private readonly List<NetworkObject> _timedAllConnectionObjects = new();
        /// <summary>
        /// This tick's timed objects that are tested against their scene's connections, grouped by scene.
        /// FISHMMO EDIT: each scene's objects this pass, by the scene's index in _timedSceneHandles. A server hosts a handful
        /// of scenes, so finding one is a short scan (usually the last scene found again) rather than a hash per object.
        /// </summary>
        private readonly List<List<NetworkObject>> _timedSceneObjects = new();
        /// <summary>
        /// Scenes in _timedSceneObjects, in the order they were first met this tick.
        /// </summary>
        private readonly List<SceneHandle> _timedSceneHandles = new();
        /// <summary>
        /// Emptied lists for _timedSceneObjects.
        /// </summary>
        private readonly Stack<List<NetworkObject>> _timedSceneObjectListPool = new();
        /// <summary>
        /// Snapshot of one scene's authenticated connections, taken before any rebuild can change scene membership.
        /// </summary>
        private readonly List<NetworkConnection> _timedSceneConnections = new();
        /// <summary>
        /// Connections outside an object's scene that still need checking: observers, and an owner that is not yet one.
        /// </summary>
        private readonly List<NetworkConnection> _timedOutOfSceneConnections = new();
        #endregion

        /// <summary>
        /// Called when MonoBehaviours call Update.
        /// </summary>
        private void Observers_OnUpdate()
        {
            // FISHMMO EDIT: timed pass from the tick. Skipped while the tick runs the slice (this tick's, or the last one's
            // for an Update that comes after it); resumes by itself two ticks after the tick stops running it.
            if (_timedPassTick != uint.MaxValue && NetworkManager.TimeManager.LocalTick - _timedPassTick <= 1u)
                return;
            UpdateTimedObservers();
        }

        #region FISHMMO EDIT: timed pass from the tick.
        /// <summary>The local tick the timed slice was last run from <see cref="RunTimedObserversInTick"/>, or MaxValue.</summary>
        private uint _timedPassTick = uint.MaxValue;

        /// <summary>
        /// Runs this tick's slice of the timed observer pass now, instead of in Update: the game calls it while the job
        /// workers step its characters' movement, so the main thread does the pass instead of waiting. Once per local tick;
        /// Update then skips the slice it would have run.
        /// </summary>
        public void RunTimedObserversInTick()
        {
            uint tick = NetworkManager.TimeManager.LocalTick;
            if (tick == _timedPassTick)
                return;
            _timedPassTick = tick;
            UpdateTimedObservers();
        }
        #endregion

        /// <summary>
        /// Progressively updates NetworkObservers with timed conditions.
        /// </summary>
        private void UpdateTimedObservers()
        {
            if (!NetworkManager.IsServerStarted)
                return;
            // No point in updating if the timemanager isn't going to tick this frame.
            if (!NetworkManager.TimeManager.FrameTicked)
                return;
            int networkObserversCount = _timedNetworkObservers.Count;
            if (networkObserversCount == 0)
                return;

            /* Try to iterate all timed observers every half a second.
             * This value will increase as there's more observers or timed conditions. */
            float timeMultiplier = 1f + (NetworkManager.ServerManager.Clients.Count * 0.005f + _timedNetworkObservers.Count * 0.0005f);
            // Check cap this way for readability.
            float completionTime = Mathf.Min(0.5f * timeMultiplier, NetworkManager.ObserverManager.MaximumTimedObserversDuration);
            uint completionTicks = NetworkManager.TimeManager.TimeToTicks(completionTime, TickRounding.RoundUp);
            /* Iterations will be the number of objects
             * to iterate to be have completed all objects by
             * the end of completionTicks. */
            int iterations = Mathf.CeilToInt((float)networkObserversCount / completionTicks);
            if (iterations > _timedNetworkObservers.Count)
                iterations = _timedNetworkObservers.Count;

            // Build nob cache.
            List<NetworkObject> nobCache = CollectionCaches<NetworkObject>.RetrieveList();
            for (int i = 0; i < iterations; i++)
            {
                if (_nextTimedObserversIndex >= _timedNetworkObservers.Count)
                    _nextTimedObserversIndex = 0;

                NetworkObject nob = _timedNetworkObservers[_nextTimedObserversIndex++];
                if (nob != null)
                    nobCache.Add(nob);
            }

            /* FISHMMO EDIT: scene-scoped timed observer pass. Each object is tested only against the connections
             * that can observe it: its scene's connections when it has a SceneCondition, every authenticated
             * connection otherwise. */
            /* FISHMMO EDIT: the frame's time, read once for the whole pass: every pair asks whether its object and its
             * connection are due a new grid position, and each asked the engine. One frame, so one answer. */
            TimedPassTime = UnityEngine.Time.unscaledTime;
            // FISHMMO EDIT: positions read once a pass (see TimedPassStamp).
            if (CacheTimedPassReads)
            {
                if (++_timedPassCounter == 0u)
                    _timedPassCounter = 1u;
                TimedPassStamp = _timedPassCounter;
            }
            try
            {
                RebuildTimedObservers(nobCache);
            }
            finally
            {
                TimedPassTime = float.NaN;
                TimedPassStamp = 0u;
            }

            CollectionCaches<NetworkObject>.Store(nobCache);
        }

        #region FISHMMO EDIT: scene-scoped timed observer pass.
        /// <summary>
        /// Time.unscaledTime while the timed observer pass runs, otherwise not a number. Main thread only.
        /// </summary>
        internal static float TimedPassTime = float.NaN;

        /// <summary>
        /// Time.unscaledTime, without asking the engine during the timed observer pass.
        /// </summary>
        internal static float PassTime => float.IsNaN(TimedPassTime) ? UnityEngine.Time.unscaledTime : TimedPassTime;

        /// <summary>
        /// FISHMMO EDIT: true for the timed observer pass to let its conditions read what cannot change during a pass once
        /// (an object's position, the viewer's position, the tick), keyed by <see cref="TimedPassStamp"/>. Off, every pair
        /// reads them again, as before. Server only.
        /// </summary>
        /// <remarks>
        /// Nothing moves a networked object while the timed pass runs: it runs on the main thread between the motors'
        /// preparation and their results (while the workers step them), and what it calls back into (spawn and despawn
        /// writes, OnSpawnServer, the observer hooks) sends and records, but places nothing. A pair of the pass and the next
        /// pair of the same pass therefore read the same positions; one read serves both.
        /// </remarks>
        public static bool CacheTimedPassReads = false;

        /// <summary>
        /// FISHMMO EDIT: a number for the timed observer pass now running, different for every pass (never 0); 0 when none
        /// runs or <see cref="CacheTimedPassReads"/> is off. A condition keeps what it read under it. Main thread only.
        /// </summary>
        public static uint TimedPassStamp { get; private set; }

        private static uint _timedPassCounter;

        /// <summary>
        /// Runs the timed rebuild for this tick's slice of timed objects.
        /// </summary>
        /// <remarks>
        /// <para>
        /// An object whose observer has an enabled SceneCondition is tested against the connections listed under its scene
        /// in ObserverSceneConnections, which mirrors every connection's Scenes, the set SceneCondition reads. For any other
        /// connection the timed rebuild could only ever leave the object unseen or take it away (SceneCondition fails for
        /// it), so the only out-of-scene connections worth a test are the object's current observers and its owner, and those
        /// are checked one by one with a full rebuild (CheckOutOfSceneConnections).
        /// </para>
        /// <para>
        /// Objects without one (no SceneCondition, a disabled one, a subclass of it, or an invalid scene) are tested against
        /// every authenticated connection, exactly as before.
        /// </para>
        /// </remarks>
        private void RebuildTimedObservers(List<NetworkObject> nobs)
        {
            int nobsCount = nobs.Count;
            int lastSceneIndex = -1; // FISHMMO EDIT: see _timedSceneObjects.
            for (int i = 0; i < nobsCount; i++)
            {
                NetworkObject nob = nobs[i];
                if (!TryGetTimedObserverScene(nob, out SceneHandle sceneHandle))
                {
                    _timedAllConnectionObjects.Add(nob);
                    continue;
                }

                // FISHMMO EDIT: by index (see _timedSceneObjects); consecutive objects mostly share a scene.
                if (lastSceneIndex < 0 || _timedSceneHandles[lastSceneIndex] != sceneHandle)
                {
                    lastSceneIndex = -1;
                    for (int h = 0; h < _timedSceneHandles.Count; h++)
                    {
                        if (_timedSceneHandles[h] == sceneHandle)
                        {
                            lastSceneIndex = h;
                            break;
                        }
                    }
                    if (lastSceneIndex < 0)
                    {
                        lastSceneIndex = _timedSceneHandles.Count;
                        _timedSceneHandles.Add(sceneHandle);
                        _timedSceneObjects.Add(_timedSceneObjectListPool.Count > 0 ? _timedSceneObjectListPool.Pop() : new());
                    }
                }

                _timedSceneObjects[lastSceneIndex].Add(nob);
            }

            if (_timedAllConnectionObjects.Count > 0)
            {
                List<NetworkConnection> connCache = RetrieveAuthenticatedConnections();
                RebuildObservers(_timedAllConnectionObjects, connCache, true);
                CollectionCaches<NetworkConnection>.Store(connCache);
                _timedAllConnectionObjects.Clear();
            }

            int scenesCount = _timedSceneHandles.Count;
            for (int i = 0; i < scenesCount; i++)
            {
                SceneHandle sceneHandle = _timedSceneHandles[i];
                List<NetworkObject> sceneNobs = _timedSceneObjects[i]; // FISHMMO EDIT: by index.

                /* Snapshot the scene's connections: spawn callbacks run inside the rebuild and may change
                 * scene membership, which reorders the live list. */
                _timedSceneConnections.Clear();
                IReadOnlyList<NetworkConnection> sceneConnections = ObserverSceneConnections.GetConnections(sceneHandle);
                int sceneConnectionsCount = sceneConnections.Count;
                for (int z = 0; z < sceneConnectionsCount; z++)
                {
                    NetworkConnection conn = sceneConnections[z];
                    if (conn.IsAuthenticated)
                        _timedSceneConnections.Add(conn);
                }

                // A scene nobody is in costs nothing here.
                if (_timedSceneConnections.Count > 0)
                    RebuildObservers(sceneNobs, _timedSceneConnections, true);
                _timedSceneConnections.Clear();

                int sceneNobsCount = sceneNobs.Count;
                for (int z = 0; z < sceneNobsCount; z++)
                    CheckOutOfSceneConnections(sceneNobs[z], sceneHandle);

                sceneNobs.Clear();
                _timedSceneObjectListPool.Push(sceneNobs);
            }

            _timedSceneObjects.Clear();
            _timedSceneHandles.Clear();
        }

        /// <summary>
        /// Outputs the scene an object's timed rebuild can be limited to.
        /// </summary>
        /// <returns>True if the object has its own enabled SceneCondition and is in a valid scene.</returns>
        private static bool TryGetTimedObserverScene(NetworkObject nob, out SceneHandle sceneHandle)
        {
            sceneHandle = default;

            NetworkObserver observer = nob.NetworkObserver;
            if (observer == null)
                return false;
            SceneCondition sceneCondition = observer.TimedPassSceneCondition;
            if (sceneCondition == null || !sceneCondition.GetIsEnabled())
                return false;

            Scene scene = nob.SceneThisTick; // FISHMMO EDIT: read once a tick (NetworkObject.SceneThisTick), not two engine calls per pass.
            if (!scene.IsValid())
                return false;

            sceneHandle = scene.GetRawHandle();
            return true;
        }

        /// <summary>
        /// Gives a full rebuild to each connection outside the object's scene that the scene pass did not test but whose
        /// state could still change: a current observer (left the scene, or the object moved scenes, without a rebuild
        /// reaching this pair; SceneCondition now fails for it, so it is removed), and the owner while it is not yet an
        /// observer (the owner always passes, so it is added).
        /// </summary>
        private void CheckOutOfSceneConnections(NetworkObject nob, SceneHandle sceneHandle)
        {
            // Spawn callbacks of the scene pass may have despawned it.
            if (nob == null || !nob.IsSpawned)
                return;

            NetworkConnection owner = nob.Owner;
            bool ownerOutOfScene = owner.IsValid() && owner.IsAuthenticated && !nob.Observers.Contains(owner) && !ObserverSceneConnections.Contains(sceneHandle, owner);
            if (nob.Observers.Count == 0 && !ownerOutOfScene)
                return;
            /* FISHMMO EDIT: every observer was in the scene when last looked at, none has been added since, and nobody has
             * entered or left any scene: they still are. */
            uint membership = ObserverSceneConnections.Version;
            if (!ownerOutOfScene && nob.ObserversInSceneVersion == membership && nob.ObserversInScene == sceneHandle)
                return;

            bool allChecked = true;
            _timedOutOfSceneConnections.Clear();
            foreach (NetworkConnection conn in nob.Observers)
            {
                // The owner always sees its object.
                if (ReferenceEquals(conn, owner))
                    continue;
                if (!conn.IsAuthenticated)
                {
                    allChecked = false; // FISHMMO EDIT: looked at again next pass.
                    continue;
                }
                if (!ObserverSceneConnections.Contains(sceneHandle, conn))
                    _timedOutOfSceneConnections.Add(conn);
            }

            if (ownerOutOfScene)
                _timedOutOfSceneConnections.Add(owner);

            /* Rebuilt after the walk: a rebuild changes Observers. A full rebuild re-runs the normal conditions,
             * so SceneCondition is evaluated rather than assumed from an earlier pass. */
            int count = _timedOutOfSceneConnections.Count;
            if (count == 0 && allChecked)
            {
                nob.ObserversInSceneVersion = membership;
                nob.ObserversInScene = sceneHandle;
            }
            for (int i = 0; i < count; i++)
            {
                if (!nob.IsSpawned)
                    break;
                RebuildObservers(nob, _timedOutOfSceneConnections[i], timedOnly: false);
            }

            _timedOutOfSceneConnections.Clear();
        }
        #endregion

        /// <summary>
        /// Indicates that a networkObserver component should be updated regularly. This is done automatically.
        /// </summary>
        /// <param name = "networkObject">NetworkObject to be updated.</param>
        public void AddTimedNetworkObserver(NetworkObject networkObject)
        {
            if (_emptiedTimedIndexes.TryDequeue(out int index))
                _timedNetworkObservers[index] = networkObject;
            else
                _timedNetworkObservers.Add(networkObject);
        }

        /// <summary>
        /// Indicates that a networkObserver component no longer needs to be updated regularly. This is done automatically.
        /// </summary>
        /// <param name = "networkObject">NetworkObject to be updated.</param>
        public void RemoveTimedNetworkObserver(NetworkObject networkObject)
        {
            int index = _timedNetworkObservers.IndexOf(networkObject);
            if (index == -1)
                return;

            _emptiedTimedIndexes.Enqueue(index);
            _timedNetworkObservers[index] = null;

            // If there's a decent amount missing then rebuild the collection.
            if (_emptiedTimedIndexes.Count > 20)
            {
                List<NetworkObject> newLst = CollectionCaches<NetworkObject>.RetrieveList();
                foreach (NetworkObject nob in _timedNetworkObservers)
                {
                    if (nob == null)
                        continue;

                    newLst.Add(nob);
                }

                CollectionCaches<NetworkObject>.Store(_timedNetworkObservers);
                _timedNetworkObservers = newLst;
                _emptiedTimedIndexes.Clear();
            }
        }

        /// <summary>
        /// Gets all NetworkConnections which are authenticated.
        /// </summary>
        /// <returns></returns>
        private List<NetworkConnection> RetrieveAuthenticatedConnections()
        {
            List<NetworkConnection> cache = CollectionCaches<NetworkConnection>.RetrieveList();
            foreach (NetworkConnection item in NetworkManager.ServerManager.Clients.Values)
            {
                if (item.IsAuthenticated)
                    cache.Add(item);
            }

            return cache;
        }

        /// <summary>
        /// Gets all spawned objects with root objects first.
        /// </summary>
        /// <returns></returns>
        private List<NetworkObject> RetrieveOrderedSpawnedObjects()
        {
            List<NetworkObject> spawnedCache = GetSpawnedNetworkObjects();

            List<NetworkObject> sortedCache = SortRootAndNestedByInitializeOrder(spawnedCache);

            CollectionCaches<NetworkObject>.Store(spawnedCache);

            return sortedCache;
        }

        /// <summary>
        /// Returns spawned NetworkObjects as a list.
        /// Collection returned is a new cache and should be disposed of properly.
        /// </summary>
        /// <returns></returns>
        private List<NetworkObject> GetSpawnedNetworkObjects()
        {
            List<NetworkObject> cache = Spawned.ValuesToList(useCache: true);

            return cache;
        }

        /// <summary>
        /// Sorts a collection of NetworkObjects root and nested by initialize order.
        /// Collection returned is a new cache and should be disposed of properly.
        /// </summary>
        internal List<NetworkObject> SortRootAndNestedByInitializeOrder(List<NetworkObject> nobs)
        {
            List<NetworkObject> sortedRootCache = CollectionCaches<NetworkObject>.RetrieveList();

            // First order root objects.
            foreach (NetworkObject item in nobs)
            {
                if (item.IsNested)
                    continue;

                sortedRootCache.AddOrdered(item);
            }

            /* After all root are ordered check
             * their nested. Order nested in segments
             * of each root then insert after the root.
             * This must be performed after all roots are ordered. */

            // This holds the results of all values.
            List<NetworkObject> sortedRootAndNestedCache = CollectionCaches<NetworkObject>.RetrieveList();

            // Cache for sorting nested.
            List<NetworkObject> sortedNestedCache = CollectionCaches<NetworkObject>.RetrieveList();

            foreach (NetworkObject item in sortedRootCache)
            {
                /* Remove recursive and only check Initialized and Runtime. Once iterated
                 * check each added entry again using Initialized and Recursive. */
                List<NetworkObject> nested = item.GetNetworkObjects(GetNetworkObjectOption.AllNestedRecursive);

                foreach (NetworkObject nestedItem in nested)
                {
                    /* If entry has a runtime nested that differs from initialized nested
                     * then it k*/
                    if (sortedNestedCache.Contains(nestedItem))
                        Debug.LogError($"Nested cache already contains item [{nestedItem.name}]. Source [{item.name}]. Please report this error.");
                    else
                        sortedNestedCache.AddOrdered(nestedItem);
                }

                CollectionCaches<NetworkObject>.Store(nested);

                /* Once all nested are sorted then can be added to the
                 * sorted root and nested cache. */
                sortedRootAndNestedCache.Add(item);
                sortedRootAndNestedCache.AddRange(sortedNestedCache);

                // Reset cache.
                sortedNestedCache.Clear();
            }

            // Store temp caches.
            CollectionCaches<NetworkObject>.Store(sortedRootCache);
            CollectionCaches<NetworkObject>.Store(sortedNestedCache);

            return sortedRootAndNestedCache;
        }

        /// <summary>
        /// Removes a connection from observers without synchronizing changes.
        /// </summary>
        /// <param name = "connection"></param>
        private void RemoveFromObserversWithoutSynchronization(NetworkConnection connection)
        {
            List<NetworkObject> observerChangedObjectsCache = _observerChangedObjectsCache;
            foreach (NetworkObject nob in Spawned.Values)
            {
                if (nob.RemoveObserver(connection))
                    observerChangedObjectsCache.Add(nob);
            }

            // Invoke despawn callbacks on nobs.
            for (int i = 0; i < observerChangedObjectsCache.Count; i++)
                observerChangedObjectsCache[i].InvokeOnServerDespawn(connection);
            observerChangedObjectsCache.Clear();
        }

        /// <summary>
        /// Rebuilds observers on all NetworkObjects for all connections.
        /// </summary>
        public void RebuildObservers(bool timedOnly = false)
        {
            List<NetworkObject> nobCache = RetrieveOrderedSpawnedObjects();
            List<NetworkConnection> connCache = RetrieveAuthenticatedConnections();

            RebuildObservers(nobCache, connCache, timedOnly);

            CollectionCaches<NetworkObject>.Store(nobCache);
            CollectionCaches<NetworkConnection>.Store(connCache);
        }

        /// <summary>
        /// Rebuilds observers for all connections for a NetworkObject.
        /// </summary>
        public void RebuildObservers(NetworkObject nob, bool timedOnly = false)
        {
            List<NetworkObject> nobCache = CollectionCaches<NetworkObject>.RetrieveList(nob);
            List<NetworkConnection> connCache = RetrieveAuthenticatedConnections();

            RebuildObservers(nobCache, connCache, timedOnly);

            CollectionCaches<NetworkObject>.Store(nobCache);
            CollectionCaches<NetworkConnection>.Store(connCache);
        }

        /// <summary>
        /// Rebuilds observers on all NetworkObjects for a connection.
        /// </summary>
        public void RebuildObservers(NetworkConnection connection, bool timedOnly = false)
        {
            List<NetworkObject> nobCache = RetrieveOrderedSpawnedObjects();
            List<NetworkConnection> connCache = CollectionCaches<NetworkConnection>.RetrieveList(connection);

            RebuildObservers(nobCache, connCache, timedOnly);

            CollectionCaches<NetworkObject>.Store(nobCache);
            CollectionCaches<NetworkConnection>.Store(connCache);
        }

        /// <summary>
        /// Rebuilds observers on NetworkObjects.
        /// </summary>
        public void RebuildObservers(IList<NetworkObject> nobs, bool timedOnly = false)
        {
            List<NetworkConnection> conns = RetrieveAuthenticatedConnections();

            RebuildObservers(nobs, conns, timedOnly);

            CollectionCaches<NetworkConnection>.Store(conns);
        }

        /// <summary>
        /// Rebuilds observers on all objects for connections.
        /// </summary>
        public void RebuildObservers(IList<NetworkConnection> connections, bool timedOnly = false)
        {
            List<NetworkObject> nobCache = RetrieveOrderedSpawnedObjects();

            RebuildObservers(nobCache, connections, timedOnly);

            CollectionCaches<NetworkObject>.Store(nobCache);
        }

        /// <summary>
        /// Rebuilds observers on NetworkObjects for connections.
        /// </summary>
        public void RebuildObservers(IList<NetworkObject> nobs, NetworkConnection conn, bool timedOnly = false)
        {
            List<NetworkConnection> connCache = CollectionCaches<NetworkConnection>.RetrieveList(conn);

            RebuildObservers(nobs, connCache, timedOnly);

            CollectionCaches<NetworkConnection>.Store(connCache);
        }

        /// <summary>
        /// Rebuilds observers for connections on NetworkObject.
        /// </summary>
        public void RebuildObservers(NetworkObject networkObject, IList<NetworkConnection> connections, bool timedOnly = false)
        {
            List<NetworkObject> nobCache = CollectionCaches<NetworkObject>.RetrieveList(networkObject);

            RebuildObservers(nobCache, connections, timedOnly);

            CollectionCaches<NetworkObject>.Store(nobCache);
        }

        /// <summary>
        /// Rebuilds observers on NetworkObjects for connections.
        /// </summary>
        public void RebuildObservers(IList<NetworkObject> nobs, IList<NetworkConnection> conns, bool timedOnly = false)
        {
            List<NetworkObject> nobCache = CollectionCaches<NetworkObject>.RetrieveList();
            NetworkConnection nc;

            int connsCount = conns.Count;
            for (int i = 0; i < connsCount; i++)
            {
                nobCache.Clear();

                nc = conns[i];
                int nobsCount = nobs.Count;
                for (int z = 0; z < nobsCount; z++)
                    RebuildObservers(nobs[z], nc, nobCache, timedOnly);

                // Send if change.
                if (_writer.Length > 0)
                {
                    NetworkManager.TransportManager.SendToClient((byte)Channel.Reliable, _writer.GetArraySegment(), nc);


                    #if DEVELOPMENT && !UNITY_SERVER
                    if (NetworkTrafficStatistics != null)
                        NetworkTrafficStatistics.AddOutboundPacketIdData(PacketId.BulkSpawnOrDespawn, string.Empty, _writer.Length, gameObject: null, asServer: true);
                    #endif

                    _writer.Clear();

                    foreach (NetworkObject n in nobCache)
                        n.OnSpawnServer(nc);
                }
            }

            CollectionCaches<NetworkObject>.Store(nobCache);
        }

        /// <summary>
        /// Rebuilds observers for a connection on NetworkObject.
        /// </summary>
        public void RebuildObservers(NetworkObject nob, NetworkConnection conn, bool timedOnly = false)
        {
            if (ApplicationState.IsQuitting())
                return;
            _writer.Clear();

            #if DEVELOPMENT && !UNITY_SERVER
            PacketId trafficPacketId;
            #endif
            conn.UpdateHashGridPositions(!timedOnly);
            // If observer state changed then write changes.
            ObserverStateChange osc = nob.RebuildObservers(conn, timedOnly);
            if (osc == ObserverStateChange.Added)
            {
                WriteSpawn(nob, _writer, conn);
                #if DEVELOPMENT && !UNITY_SERVER
                trafficPacketId = PacketId.ObjectSpawn;
                #endif
            }
            else if (osc == ObserverStateChange.Removed)
            {
                nob.InvokeOnServerDespawn(conn);
                WriteDespawn(nob, nob.GetDefaultDespawnType(), _writer);
                #if DEVELOPMENT && !UNITY_SERVER
                trafficPacketId = PacketId.ObjectDespawn;
                #endif
            }
            else
            {
                return;
            }

            #if DEVELOPMENT && !UNITY_SERVER
            if (NetworkTrafficStatistics != null)
                NetworkTrafficStatistics.AddOutboundPacketIdData(trafficPacketId, string.Empty, _writer.Length, gameObject: null, asServer: true);
            #endif

            NetworkManager.TransportManager.SendToClient((byte)Channel.Reliable, _writer.GetArraySegment(), conn);

            /* If spawning then also invoke server
             * start events, such as buffer last
             * and onspawnserver. */
            if (osc == ObserverStateChange.Added)
                nob.OnSpawnServer(conn);

            _writer.Clear();

            /* If there is change then also rebuild recursive networkObjects. */
            foreach (NetworkBehaviour item in nob.RuntimeChildNetworkBehaviours)
                RebuildObservers(item.NetworkObject, conn, timedOnly);
        }

        /// <summary>
        /// Rebuilds observers for a connection on NetworkObject.
        /// </summary>
        internal void RebuildObservers(NetworkObject nob, NetworkConnection conn, List<NetworkObject> addedNobs, bool timedOnly = false)
        {
            if (ApplicationState.IsQuitting())
                return;

            /* When not using a timed rebuild such as this connections must have
             * hashgrid data rebuilt immediately. */
            conn.UpdateHashGridPositions(!timedOnly);

            // If observer state changed then write changes.
            ObserverStateChange osc = nob.RebuildObservers(conn, timedOnly);

            if (osc == ObserverStateChange.Added)
            {
                WriteSpawn(nob, _writer, conn);
                addedNobs.Add(nob);
            }
            else if (osc == ObserverStateChange.Removed)
            {
                nob.InvokeOnServerDespawn(conn);
                WriteDespawn(nob, nob.GetDefaultDespawnType(), _writer);
            }
            else
            {
                return;
            }

            /* If there is change then also rebuild on any runtime children.
             * This is to ensure runtime children have visibility updated
             * in relation to parent.
             *
             * This has to be done recursively to support children with
             * nested NetworkObjects.
             *
             * If here there is change. */
            foreach (NetworkBehaviour item in nob.RuntimeChildNetworkBehaviours)
                RebuildObservers(item.NetworkObject, conn, addedNobs, timedOnly);

            List<NetworkObject> nestedNetworkObjects = nob.GetNetworkObjects(GetNetworkObjectOption.AllNested);
            if (nestedNetworkObjects != null)
            {
                foreach (NetworkObject nestedNetworkObject in nestedNetworkObjects)
                    RebuildObservers(nestedNetworkObject, conn, addedNobs, timedOnly);

                CollectionCaches<NetworkObject>.Store(nestedNetworkObjects);
            }
        }
    }
}