#if UNITY_EDITOR || DEVELOPMENT_BUILD
#define DEVELOPMENT
#endif
using FishNet.CodeGenerating;
using FishNet.Connection;
using FishNet.Documenting;
using FishNet.Managing;
using FishNet.Managing.Logging;
using FishNet.Managing.Predicting;
using FishNet.Managing.Server;
using FishNet.Managing.Timing;
using FishNet.Object.Prediction;
using FishNet.Object.Prediction.Delegating;
using FishNet.Serializing;
using FishNet.Serializing.Helping;
using FishNet.Transporting;
using FishNet.Utility;
using GameKit.Dependencies.Utilities;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FishNet.Managing.Observing;
using GameKit.Dependencies.Utilities.Types;
using Unity.Profiling;
using UnityEngine;

[assembly: InternalsVisibleTo(UtilityConstants.CODEGEN_ASSEMBLY_NAME)]

namespace FishNet.Object
{
    #region Types.
    internal static class ReplicateTickFinder
    {
        public enum DataPlacementResult
        {
            /// <summary>
            /// Something went wrong; this should never be returned.
            /// </summary>
            Error,
            /// <summary>
            /// Tick was found on an index.
            /// </summary>
            Exact,
            /// <summary>
            /// Tick was not found because it is lower than any of the replicates.
            /// This is also used when there are no datas.
            /// </summary>
            InsertBeginning,
            /// <summary>
            /// Tick was not found but can be inserted in the middle of the collection.
            /// </summary>
            InsertMiddle,
            /// <summary>
            /// Tick was not found because it is larger than any of the replicates.
            /// </summary>
            InsertEnd
        }

        /// <summary>
        /// Gets the index in replicates where the tick matches.
        /// </summary>
        public static int GetReplicateHistoryIndex<T>(uint tick, RingBuffer<ReplicateDataContainer<T>> replicatesHistory, out DataPlacementResult findResult) where T : IReplicateData, new()
        {
            int replicatesCount = replicatesHistory.Count;
            if (replicatesCount == 0)
            {
                findResult = DataPlacementResult.InsertBeginning;
                return 0;
            }

            uint firstTick = replicatesHistory[0].Data.GetTick();

            // Try to find by skipping ahead the difference between tick and start.
            int diff = (int)(tick - firstTick);
            /* If the difference is larger than replicatesCount
             * then that means the replicates collection is missing
             * entries. EG if replicates values were 4, 7, 10 and tick were
             * 10 the difference would be 6. While replicates does contain the value
             * there is no way it could be found by pulling index 'diff' since that
             * would be out of bounds. This should never happen under normal conditions, return
             * missing if it does. */
            // Do not need to check less than 0 since we know if here tick is larger than first entry.
            if (diff >= replicatesCount)
            {
                // Try to return value using brute force.
                int index = FindIndexBruteForce(out findResult);
                return index;
            }

            if (diff < 0)
            {
                findResult = DataPlacementResult.InsertBeginning;
                return 0;
            }

            /* If replicatesHistory contained the ticks
             * of 1 2 3 4 5, and the tick is 3, then the difference
             * would be 2 (because 3 - 1 = 2). As we can see index
             * 2 of replicatesHistory does indeed return the proper tick. */
            // Expected diff to be result but was not.
            if (replicatesHistory[diff].Data.GetTick() != tick)
            {
                // Try to return value using brute force.
                int index = FindIndexBruteForce(out findResult);
                return index;
            }

            // Exact was found, this is the most ideal situation.
            findResult = DataPlacementResult.Exact;
            return diff;

            // Tries to find the index by brute forcing the collection.
            int FindIndexBruteForce(out DataPlacementResult result)
            {
                /* Some quick exits to save perf. */
                // If tick is lower than first then it must be inserted at the beginning.
                if (tick < firstTick)
                {
                    result = DataPlacementResult.InsertBeginning;
                    return 0;
                }

                // If tick is larger the last then it must be inserted at the end.
                if (tick > replicatesHistory[replicatesCount - 1].Data.GetTick())
                {
                    result = DataPlacementResult.InsertEnd;
                    return replicatesCount;
                }

                // Brute check.
                for (int i = 0; i < replicatesCount; i++)
                {
                    uint lTick = replicatesHistory[i].Data.GetTick();
                    // Exact match found.
                    if (lTick == tick)
                    {
                        result = DataPlacementResult.Exact;
                        return i;
                    }
                    /* The checked data is greater than
                     * what was being searched. This means
                     * to insert right before it. */

                    if (lTick > tick)
                    {
                        result = DataPlacementResult.InsertMiddle;
                        return i;
                    }
                }

                // Should be impossible to get here.
                result = DataPlacementResult.Error;
                return -1;
            }
        }
    }
    #endregion

    public abstract partial class NetworkBehaviour : MonoBehaviour
    {
        #region Public.
        /// <summary>
        /// True if this NetworkBehaviour is reconciling.
        /// If this NetworkBehaviour does not implement prediction methods this value will always be false.
        /// Value will be false if there is no data to reconcile to, even if the PredictionManager IsReconciling.
        /// Data may be missing if it were intentionally not sent, or due to packet loss.
        /// </summary>
        public bool IsBehaviourReconciling { get; internal set; }
        #endregion

        #region Internal.
        /// <summary>
        /// True if this NetworkBehaviour implements prediction methods.
        /// </summary>
        [APIExclude]
        internal bool UsesPrediction;
        /// <summary>
        /// True if the last read reconcile was remote, false if it was read from a LocalReconcile.
        /// </summary>
        internal bool IsReconcileRemote;
        #endregion

        #region Private.
        /// <summary>
        /// Registered Replicate methods.
        /// </summary>
        private Dictionary<uint, ReplicateRpcDelegate> _replicateRpcDelegates;
        /// <summary>
        /// Registered Reconcile methods.
        /// </summary>
        private Dictionary<uint, ReconcileRpcDelegate> _reconcileRpcDelegates;
        /// <summary>
        /// Number of replicate resends which may occur.
        /// </summary>
        private int _remainingReplicateResends;
        /// <summary>
        /// Number of reconcile resends which may occur.
        /// </summary>
        private int _remainingReconcileResends;
        /// <summary>
        /// Last replicate tick read from remote. This can be the server reading a client or the other way around.
        /// </summary>
        private uint _lastReplicateReadRemoteTick = TimeManager.UNSET_TICK;
        /// <summary>
        /// Tick when replicates should begun to run. This is set and used when inputs are just received and need to queue to create a buffer.
        /// </summary>
        private uint _replicateCurrentStartTick = TimeManager.UNSET_TICK;
        /// <summary>
        /// Last tick to replicate which was not replayed.
        /// </summary>
        private uint _lastOrderedReplicatedTick = TimeManager.UNSET_TICK;
        /// <summary>
        /// Last tick read for a replicate.
        /// </summary>
        private uint _lastReadReplicateTick = TimeManager.UNSET_TICK;
        #region FISHMMO EDIT: batched replicates and held idle input.
        /// <summary>Owner: a send was due on a tick its side does not flush on, so it is written with the next flush.</summary>
        private bool _replicateSendPending;
        /// <summary>Owner: the tick its replicate was last written (keepalive of a held input).</summary>
        private uint _lastReplicateWriteTick = TimeManager.UNSET_TICK;
        /// <summary>Server: repeating the owner's last input because the owner stopped sending a repeat (ReplicateIdle).</summary>
        private bool _replicateHolding;
        /// <summary>Server: the tick number the last held input was run on.</summary>
        private uint _lastHeldReplicateTick = TimeManager.UNSET_TICK;
        /// <summary>Server: the tick of the last real or held input run.</summary>
        private uint _lastCreatedRunTick = TimeManager.UNSET_TICK;
        /// <summary>Server: default data has run since <see cref = "_lastCreatedRunTick"/> (the stream broke).</summary>
        private bool _defaultRunSinceCreated;
        /// <summary>Owner: keepalives written since its input last changed; the first few follow closely (see the send rule).</summary>
        private byte _keepalivesSinceChange;
        /// <summary>Server: bounds the tick the owner stamps on its replicates (ReplicateTickGuard).</summary>
        private ReplicateTickGuard _replicateTickGuard;
        /// <summary>Server: replicates refused in a row by the guard; the first of a run is logged.</summary>
        private int _replicateTickGuardStreak;
        /// <summary>Client: the server tick of the last reconcile read (see Reconcile_Reader_Remote).</summary>
        private uint _lastReadReconcileServerTick = TimeManager.UNSET_TICK;
        #endregion
        /// <summary>
        /// Last tick read for a reconcile. This is only set on the client.
        /// </summary>
        private uint _lastReadReconcileRemoteTick = TimeManager.UNSET_TICK;
        /// <summary>
        /// Last tick this object reconciled on.
        /// </summary>
        private uint _lastReconcileTick = TimeManager.UNSET_TICK;
        /// <summary>
        /// Values from when the transform had changed last.
        /// </summary>
        /// <remarks>This is only used by prediction.</remarks>
        private TransformProperties _lastCheckedTransformProperties;
        /// <summary>
        /// FISHMMO EDIT: the server's ReconcileDeltaWriter for this behaviour's reconciles: what it wrote, and what the owner
        /// acknowledged holding. An object because the reconcile type is not known to NetworkBehaviour. Used by delta prediction.
        /// </summary>
        private object _reconcileDeltaWriter;
        /// <summary>
        /// FISHMMO EDIT: a client's ReconcileDeltaReader for this behaviour's reconciles: what it decoded, which deltas are
        /// applied to and which it acknowledges. Used by delta prediction.
        /// </summary>
        private object _reconcileDeltaReader;
        /// <summary>
        /// FISHMMO EDIT: false for the server to ignore owners' acknowledgements and write deltas against its last full
        /// reconcile with a full reconcile every second, as before acknowledgements. The wire is the same either way.
        /// </summary>
        public static bool UseReconcileAcknowledgements = true;
        /// <summary>
        /// Tick the last full reconcile was written on. Used by delta prediction.
        /// </summary>
        private uint _lastFullReconcileWriteTick = TimeManager.UNSET_TICK;
        #endregion

        #region Const.
        /// <summary>
        /// Most ticks between full reconciles while the reader does not acknowledge reconciles (state forwarding, or an owner
        /// not sending replicates). Used by delta prediction.
        /// </summary>
        private const uint MAXIMUM_FULL_RECONCILE_INTERVAL = 60;
        #endregion

        /// <summary>
        /// Called when the object is destroyed.
        /// </summary>
        internal void OnDestroy_Prediction()
        {
            CollectionCaches<uint, ReplicateRpcDelegate>.StoreAndDefault(ref _replicateRpcDelegates);
            CollectionCaches<uint, ReconcileRpcDelegate>.StoreAndDefault(ref _reconcileRpcDelegates);
        }

        /// <summary>
        /// Registers a RPC method.
        /// Internal use.
        /// </summary>
        /// <param name = "hash"></param>
        /// <param name = "del"></param>
        [MakePublic]
        internal void RegisterReplicateRpc(uint hash, ReplicateRpcDelegate del)
        {
            UsesPrediction = true;

            if (_replicateRpcDelegates == null)
                _replicateRpcDelegates = CollectionCaches<uint, ReplicateRpcDelegate>.RetrieveDictionary();
            _replicateRpcDelegates[hash] = del;
        }

        /// <summary>
        /// Registers a RPC method.
        /// Internal use.
        /// </summary>
        /// <param name = "hash"></param>
        /// <param name = "del"></param>
        [MakePublic]
        internal void RegisterReconcileRpc(uint hash, ReconcileRpcDelegate del)
        {
            if (_reconcileRpcDelegates == null)
                _reconcileRpcDelegates = CollectionCaches<uint, ReconcileRpcDelegate>.RetrieveDictionary();
            _reconcileRpcDelegates[hash] = del;
        }

        /// <summary>
        /// Called when a replicate is received.
        /// </summary>
        internal void OnReplicateRpc(int readerPositionAfterDebug, uint? hash, PooledReader reader, NetworkConnection sendingClient, Channel channel)
        {
            if (hash == null)
                hash = ReadRpcHash(reader);

            reader.NetworkManager = _networkObjectCache.NetworkManager;

            if (_replicateRpcDelegates.TryGetValueIL2CPP(hash.Value, out ReplicateRpcDelegate del))
                del.Invoke(reader, sendingClient, channel);
            else
                _networkObjectCache.NetworkManager.LogWarning($"Replicate not found for hash {hash.Value} on {gameObject.name}, behaviour {GetType().Name}. Remainder of packet may become corrupt.");

            #if !UNITY_SERVER
            if (_networkTrafficStatistics != null)
            {
                bool sendingClientIsValid = sendingClient != null && sendingClient.IsValid;
                _networkTrafficStatistics.AddInboundPacketIdData(PacketId.Replicate, GetRpcName(PacketId.Replicate, hash.Value), reader.Position - readerPositionAfterDebug + Managing.Transporting.TransportManager.PACKETID_LENGTH, gameObject, asServer: sendingClientIsValid);
            }
            #endif
        }

        /// <summary>
        /// Called when a reconcile is received.
        /// </summary>
        internal void OnReconcileRpc(int readerPositionAfterDebug, uint? hash, PooledReader reader, Channel channel)
        {
            if (hash == null)
                hash = ReadRpcHash(reader);

            reader.NetworkManager = _networkObjectCache.NetworkManager;

            if (_reconcileRpcDelegates.TryGetValueIL2CPP(hash.Value, out ReconcileRpcDelegate del))
                del.Invoke(reader, channel);
            else
                _networkObjectCache.NetworkManager.LogWarning($"Reconcile not found for hash {hash.Value}. Remainder of packet may become corrupt.");

            #if !UNITY_SERVER
            if (_networkTrafficStatistics != null)
                _networkTrafficStatistics.AddInboundPacketIdData(PacketId.Reconcile, GetRpcName(PacketId.Reconcile, hash.Value), reader.Position - readerPositionAfterDebug + Managing.Transporting.TransportManager.PACKETID_LENGTH, gameObject, asServer: false);
            #endif
        }

        /// <summary>
        /// Resets cached ticks used by prediction, such as last read and replicate tick.
        /// This is generally used when the ticks will be different then what was previously used; eg: when ownership changes.
        /// </summary>
        private void ResetState_Prediction(bool asServer)
        {
            if (!asServer)
            {
                _lastReadReconcileRemoteTick = TimeManager.UNSET_TICK;
                _lastReadReconcileServerTick = TimeManager.UNSET_TICK;
                _lastReconcileTick = TimeManager.UNSET_TICK;
            }

            _lastOrderedReplicatedTick = TimeManager.UNSET_TICK;
            _lastReplicateReadRemoteTick = TimeManager.UNSET_TICK;
            _lastReadReplicateTick = TimeManager.UNSET_TICK;
            // FISHMMO EDIT: batched replicates and held idle input.
            _replicateSendPending = false;
            _lastReplicateWriteTick = TimeManager.UNSET_TICK;
            _replicateHolding = false;
            _lastHeldReplicateTick = TimeManager.UNSET_TICK;
            _lastCreatedRunTick = TimeManager.UNSET_TICK;
            _defaultRunSinceCreated = false;
            _keepalivesSinceChange = 0;
            /* A new owner (or none): its stream starts now, and its counter can have run no further than real time from here
             * (ReplicateTickGuard rule 1). */
            if (asServer && _networkObjectCache != null && _networkObjectCache.TimeManager != null)
                _replicateTickGuard.Begin(_networkObjectCache.TimeManager.LocalTick);
            else
                _replicateTickGuard.Reset();
            _replicateTickGuardStreak = 0;

            ClearReplicateCache();
        }

        /// <summary>
        /// Clears cached replicates for server and client. This can be useful to call on server and client after teleporting.
        /// </summary>
        public virtual void ClearReplicateCache() { }

        /// <summary>
        /// Clears cached replicates and histories.
        /// </summary>
        [MakePublic]
        internal void ClearReplicateCache_Internal<T, T2>(BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory, RingBuffer<LocalReconcile<T2>> reconcilesHistory, ref T lastReadReplicate, ref T2 lastReadReconcile) where T : IReplicateData, new() where T2 : IReconcileData, new()
        {
            while (replicatesQueue.Count > 0)
            {
                ReplicateDataContainer<T> dataContainer = replicatesQueue.Dequeue();
                dataContainer.Dispose();
            }

            if (lastReadReplicate != null)
                lastReadReplicate.Dispose();
            lastReadReplicate = default;

            if (lastReadReconcile != null)
                lastReadReconcile.Dispose();
            lastReadReconcile = default;

            for (int i = 0; i < replicatesHistory.Count; i++)
            {
                ReplicateDataContainer<T> dataContainer = replicatesHistory[i];
                dataContainer.Dispose();
            }
            replicatesHistory.Clear();

            ClearReconcileHistory(reconcilesHistory, uint.MaxValue);

            // Delta reconciles cannot continue from reconciles written or read before the cache was cleared.
            _reconcileDeltaWriter = null;
            _reconcileDeltaReader = null;
            _lastFullReconcileWriteTick = TimeManager.UNSET_TICK;
        }

        /// <summary>
        /// FISHMMO EDIT: server: has the next reconciles written although no input ran. The count of reconciles still to
        /// write is only renewed by input (and by a moved transform), so on ticks without input it runs out, and a state the
        /// owner must learn of that changed on such a tick (a cast cancelled for input that never came) was not sent until
        /// the owner's next input arrived.
        /// </summary>
        public void RequestReconcileSends()
        {
            if (IsServerStarted)
                _remainingReconcileResends = PredictionManager.RedundancyCount;
        }

        /// <summary>
        /// Sends a RPC to target.
        /// Internal use.
        /// </summary>
        [MakePublic]
        private void Server_SendReconcileRpc<T>(uint hash, ref T lastReconcileData, T reconcileData, Channel channel) where T : IReconcileData
        {
            if (!IsSpawned)
                return;

            // If channel is reliable set remaining resends to 1.
            if (channel == Channel.Reliable)
                _remainingReconcileResends = 1;

            if (_remainingReconcileResends == 0)
                return;
            _remainingReconcileResends--;

            // No owner and no state forwarding, nothing to do.
            bool stateForwarding = _networkObjectCache.EnableStateForwarding;
            if (!Owner.IsValid && !stateForwarding)
                return;

            /* Set the channel for Rpcs to reliable to that the length
             * is written. The data does not actually send reliable, unless
             * the channel is of course that to start. */
            /* This is a temporary solution to resolve an issue which was
             * causing parsing problems due to states sending unreliable and reliable
             * headers being written, or sending reliably and unreliable headers being written.
             * Using an extra byte to write length is more preferred than always forcing reliable
             * until properly resolved. */
            PooledWriter methodWriter = WriterPool.Retrieve();
            /* Tick does not need to be written because it will always
             * be the localTick of the server. For the clients, this will
             * be the LastRemoteTick of the packet.
             *
             * The exception is for the owner, which we send the last replicate
             * tick so the owner knows which to roll back to. */
            #if FISHNET_DELTA_PREDICTION
            // FISHMMO EDIT: held to be encoded on a worker and sent with the others before the states go out.
            if (!stateForwarding && ReconcileEncodeBatch.StartEvery > 0 && Writer.HasDeltaSerializers<T>())
            {
                Reconcile_HoldDelta(hash, methodWriter, in reconcileData);
                return;
            }
            Reconcile_WriteDelta(methodWriter, ref lastReconcileData, reconcileData);
            #else
            methodWriter.WriteReconcile<T>(reconcileData);
            lastReconcileData = reconcileData;
            #endif

            Server_SendWrittenReconcile(hash, methodWriter, Owner, stateForwarding);
            methodWriter.Store();
        }

        /// <summary>
        /// FISHMMO EDIT: sends a reconcile encoded by <see cref="ReconcileEncodeBatch"/>. False when the object stopped, its
        /// reconcile history was cleared or its owner left since it was made: nobody is left to read it.
        /// </summary>
        internal bool Server_SendHeldReconcile(uint hash, IHeldReconcile held, PooledWriter methodWriter, NetworkConnection owner, uint tick)
        {
            if (!ReferenceEquals(_reconcileDeltaWriter, held) || !IsSpawned || !owner.IsValid)
                return false;
            if (held.LastWasFull)
                _lastFullReconcileWriteTick = tick;
            Server_SendWrittenReconcile(hash, methodWriter, owner, stateForwarding: false);
            return true;
        }

        /// <summary>FISHMMO EDIT: puts a written reconcile in the state of whoever reads it. Split from Server_SendReconcileRpc.</summary>
        private void Server_SendWrittenReconcile(uint hash, PooledWriter methodWriter, NetworkConnection owner, bool stateForwarding)
        {
            // See Server_SendReconcileRpc: reliable so that the length is written.
            const Channel rpcChannel = Channel.Reliable;

            PooledWriter writer;
            // FISHMMO EDIT: the link is looked up once and kept (TryGetReconcileRpcLink).
            #if DEVELOPMENT
            if (!NetworkManager.DebugManager.DisableReconcileRpcLinks && TryGetReconcileRpcLink(hash, out RpcLinkType link))
                #else
            if (TryGetReconcileRpcLink(hash, out RpcLinkType link))
                #endif
                writer = CreateLinkedRpc(link, methodWriter, rpcChannel);
            else
                writer = CreateRpc(hash, methodWriter, PacketId.Reconcile, rpcChannel);

            #if !UNITY_SERVER
            int observersWrittenTo = 0;
            #endif

            // If state forwarding is not enabled then only send to owner.
            if (!stateForwarding)
            {
                owner.WriteState(writer);
            }
            // State forwarding, send to all.
            else
            {
                {
                    #if !UNITY_SERVER
                    observersWrittenTo = Observers.Count;
                    #endif

                    //Send to everyone unconditionally when not using LOD.
                    foreach (NetworkConnection nc in Observers)
                        nc.WriteState(writer);
                }
            }

            #if !UNITY_SERVER
            if (_networkTrafficStatistics != null)
            {
                int writtenBytes = stateForwarding ? writer.Length * observersWrittenTo : writer.Length;
                _networkTrafficStatistics.AddOutboundPacketIdData(PacketId.Reconcile, GetRpcName(PacketId.Reconcile, hash), writtenBytes + Managing.Transporting.TransportManager.PACKETID_LENGTH, gameObject, asServer: true);
            }
            #endif

            writer.Store();
        }

        /// <summary>
        /// FISHMMO EDIT: hands a reconcile for the owner alone to <see cref="ReconcileEncodeBatch"/>, with what
        /// <see cref="Reconcile_WriteDelta"/> would give the writer.
        /// </summary>
        private void Reconcile_HoldDelta<T>(uint hash, PooledWriter methodWriter, in T reconcileData) where T : IReconcileData
        {
            if (_reconcileDeltaWriter is not ReconcileDeltaWriter<T> deltaWriter)
            {
                deltaWriter = new ReconcileDeltaWriter<T>();
                _reconcileDeltaWriter = deltaWriter;
            }
            // A second reconcile in one tick is a delta against what came before it: that one is finished first.
            if (deltaWriter.IsHeld)
                ReconcileEncodeBatch.Complete();

            TimeManager timeManager = _networkObjectCache.TimeManager;
            uint tick = timeManager.LocalTick;
            uint fullInterval = Math.Min((uint)timeManager.TickRate, MAXIMUM_FULL_RECONCILE_INTERVAL);
            uint refreshInterval = (uint)timeManager.TickRate * 10u;
            deltaWriter.Hold(methodWriter, in reconcileData, tick, UseReconcileAcknowledgements, fullInterval, refreshInterval, _networkObjectCache.NetworkManager);
            ReconcileEncodeBatch.Add(this, deltaWriter, methodWriter, Owner, hash, tick);
        }

        /// <summary>
        /// Writes a reconcile using delta prediction.
        /// </summary>
        /// <param name = "lastReconcileData">Last full reconcile written, as readers decoded it. Deltas are written against this value.</param>
        private void Reconcile_WriteDelta<T>(PooledWriter methodWriter, ref T lastReconcileData, T reconcileData) where T : IReconcileData
        {
            /* FISHMMO EDIT: (feat/acknowledged-delta-reconciles) deltas are written against a reconcile the owner has
             * acknowledged holding, so no periodic full reconcile is needed and a lost packet only makes the next delta
             * larger. Without acknowledgements (state forwarding, where several clients read one message, or an owner not
             * sending replicates) they are written against the last full reconcile, with a new full reconcile every second;
             * see ReconcileDeltas. */
            if (_reconcileDeltaWriter is not ReconcileDeltaWriter<T> deltaWriter)
            {
                deltaWriter = new ReconcileDeltaWriter<T>();
                _reconcileDeltaWriter = deltaWriter;
            }

            TimeManager timeManager = _networkObjectCache.TimeManager;
            bool stateForwarding = _networkObjectCache.EnableStateForwarding;
            uint fullInterval = Math.Min((uint)timeManager.TickRate, MAXIMUM_FULL_RECONCILE_INTERVAL);
            /* A newly added observer holds nothing, so with state forwarding it is sent a full reconcile. Without it only the
             * owner reads reconciles, and it acknowledges what it holds. */
            bool forceFull = stateForwarding && _networkObjectCache.ObserverAddedTick >= _lastFullReconcileWriteTick;
            // A full reconcile at least every ten seconds even while acknowledged, so a reader whose state went wrong recovers.
            uint refreshInterval = (uint)timeManager.TickRate * 10u;
            deltaWriter.Write(methodWriter, reconcileData, timeManager.LocalTick, useAcknowledgements: UseReconcileAcknowledgements && !stateForwarding, fullInterval, refreshInterval, forceFull, _networkObjectCache.NetworkManager);
            if (deltaWriter.LastWasFull)
                _lastFullReconcileWriteTick = timeManager.LocalTick;

            // What readers decoded: the serializer may be lossy.
            lastReconcileData = deltaWriter.LastWritten;
        }

        /// <summary>
        /// Returns if there is a chance the transform may change after the tick.
        /// </summary>
        /// <returns></returns>
        private bool HasServerRigidbodyTransformChanged(bool updateLastValues)
        {
            if (!IsServerStarted)
                return false;

            if (TimeManager.PhysicsMode == PhysicsMode.Disabled)
                return false;

            /* Use distance when checking if changed because rigidbodies can twitch
             * or move a minimal amount. These small moves are not worth
             * resending over because they often fix themselves each frame. */

            const float v3Distance = 0.000004f;
            const float angleDistance = 0.2f;

            bool anyChanged = false;
            anyChanged |= (transform.position - _lastCheckedTransformProperties.Position).sqrMagnitude > v3Distance;
            if (!anyChanged)
                anyChanged |= transform.rotation.Angle(_lastCheckedTransformProperties.Rotation, precise: true) > angleDistance;
            if (!anyChanged)
                anyChanged |= (transform.localScale - _lastCheckedTransformProperties.Scale).sqrMagnitude > v3Distance;

            // If transform changed update last values.
            if (updateLastValues && anyChanged)
                _lastCheckedTransformProperties.Update(transform);

            return anyChanged;
        }

        /// <summary>
        /// Performs a replicate for current tick.
        /// </summary>
        [MakePublic]
        internal void Replicate_Current<T>(ReplicateUserLogicDelegate<T> del, uint methodHash, BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory, ReplicateDataContainer<T> dataContainer) where T : IReplicateData, new()
        {
            /* Do not run if currently reconciling.
             * This change allows devs to call inherited replicates
             * from replays to only run the method logic without
             * prompting for network action. */
            if (_networkObjectCache.PredictionManager.IsReconciling)
                return;

            if (_networkObjectCache.IsController)
                Replicate_Authoritative(del, methodHash, replicatesHistory, dataContainer);
            else
                Replicate_NonAuthoritative(del, replicatesQueue, replicatesHistory);
        }

        /// <summary>
        /// Returns if a replicates data changed and updates resends as well data tick.
        /// </summary>
        /// <param name = "enqueueData">True to enqueue data for replaying.</param>
        /// <returns>True if data has changed..</returns>
        private void Replicate_Authoritative<T>(ReplicateUserLogicDelegate<T> del, uint methodHash, RingBuffer<ReplicateDataContainer<T>> replicatesHistory, ReplicateDataContainer<T> dataContainer) where T : IReplicateData, new()
        {
            bool ownerlessAndServer = !Owner.IsValid && IsServerStarted;
            if (!IsOwner && !ownerlessAndServer)
                return;

            Func<T, bool> isDefaultDel = PublicPropertyComparer<T>.IsDefault;
            if (isDefaultDel == null)
            {
                NetworkManager.LogError($"{nameof(PublicPropertyComparer<T>)} not found for type {typeof(T).FullName}");
                return;
            }

            PredictionManager pm = NetworkManager.PredictionManager;
            uint dataTick = TimeManager.LocalTick;

            /* The following code is to remove replicates from replicatesHistory
             * which exceed the buffer allowance. Replicates are kept for up to
             * x seconds to clients can re-run them during a reconcile. The reconcile
             * method removes old histories but given the server does not reconcile,
             * it will never perform that operation.
             * The server would not actually need to keep replicates history except
             * when it is also client(clientHost). This is because the clientHost must
             * send redundancies to other clients still, therefor that redundancyCount
             * must be the allowance when clientHost. */
            if (IsHostStarted)
            {
                int replicatesHistoryCount = replicatesHistory.Count;
                int maxCount = pm.RedundancyCount;
                // Number to remove which is over max count.
                int removeCount = replicatesHistoryCount - maxCount;
                // If there are any to remove.
                if (removeCount > 0)
                {
                    // Dispose first.
                    for (int i = 0; i < removeCount; i++)
                        replicatesHistory[i].Dispose();

                    // Then remove range.
                    replicatesHistory.RemoveRange(true, removeCount);
                }
            }

            dataContainer.SetDataTick(dataTick);
            AddReplicatesHistory(replicatesHistory, dataContainer);

            // Check to reset resends.
            bool isDefault = isDefaultDel.Invoke(dataContainer.Data);
            /* FISHMMO EDIT: held idle input. A repeat of the previous input that the server may hold (ReplicateIdle) does not
             * restart the resends, so the owner stops sending it once they run out, like default data; the server repeats it
             * meanwhile. A keepalive resend every ReplicateIdle.KeepaliveTicks covers a server that lost the last ones. */
            bool isRepeat = !isDefault && replicatesHistory.Count >= 2 && ReplicateIdle<T>.IsRepeat(replicatesHistory[replicatesHistory.Count - 2].Data, dataContainer.Data) &&
                ReplicateIdle<T>.MayHoldNow(this);
            bool resetResends = (!isDefault && !isRepeat) || HasServerRigidbodyTransformChanged(updateLastValues: true);
            /* The keepalive. The first few after the input last changed follow closely (2, 4, 8, 16 ticks apart, then every
             * KeepaliveTicks): the input before the owner went quiet travels in only RedundancyCount packets, and if a burst
             * of loss takes them all the server has nothing to hold and runs default data until it hears again. That was a
             * full KeepaliveTicks, a second of a frozen body and a cancelled cast; it is now a few ticks. */
            if (resetResends)
                _keepalivesSinceChange = 0;
            if (isRepeat && !resetResends && _remainingReplicateResends <= 0 && !_replicateSendPending &&
                (_lastReplicateWriteTick == TimeManager.UNSET_TICK || dataTick - _lastReplicateWriteTick >= ReplicateIdle.KeepaliveInterval(_keepalivesSinceChange)))
            {
                _remainingReplicateResends = 1;
                if (_keepalivesSinceChange < byte.MaxValue)
                    _keepalivesSinceChange++;
            }

            byte redundancyCount = PredictionManager.RedundancyCount;

            // Standard delta serialize option.
            // +1 to redundancy so lastFirstRead is pushed out to the last actual input when server reads.
            if (resetResends)
            {
                _remainingReplicateResends = redundancyCount;
                _remainingReconcileResends = redundancyCount;
            }

            bool sendData = _remainingReplicateResends > 0;
            if (sendData)
            {
                _remainingReplicateResends--;
                _replicateSendPending = true;
            }
            /* FISHMMO EDIT: batched replicates. A client that flushes every N ticks used to write one replicate per tick, each
             * carrying the last RedundancyCount inputs, so one packet held N messages repeating each other's inputs. It now
             * writes once, on the tick the packet leaves, carrying RedundancyCount + N - 1 inputs: the ticks since the last
             * flush plus the same redundancy, so every input still travels in as many packets as before. */
            if (_replicateSendPending)
            {
                /* If not server then send to server.
                 * If server then send to clients. */
                bool toServer = !IsServerStarted;
                byte interval = toServer ? NetworkManager.TransportManager.GetSendInterval(asServer: false) : (byte)1;
                if (interval <= 1 || NetworkManager.TransportManager.ShouldFlushOutgoing(asServer: false, TimeManager.LocalTick))
                {
                    int pastInputs = redundancyCount + Math.Max(0, interval - 1);
                    Replicate_SendAuthoritative(toServer, methodHash, pastInputs, replicatesHistory, dataTick, dataContainer.Channel, GetDeltaSerializeOption());
                    _replicateSendPending = false;
                    _lastReplicateWriteTick = dataTick;
                }
            }

            SetReplicateTick(dataTick, createdReplicate: true);

            // Owner always replicates with new data.
            del.Invoke(dataContainer.Data, ReplicateState.Ticked | ReplicateState.Created, dataContainer.Channel);
        }

        /// <summary>
        /// Gets the next replicate in perform when server or non-owning client.
        /// </summary>
        /// </summary>
        private void Replicate_NonAuthoritative<T>(ReplicateUserLogicDelegate<T> del, BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            PredictionManager predictionManager = PredictionManager;

            bool isServerStarted = _networkObjectCache.IsServerStarted;
            bool isServerWithoutOwner = isServerStarted && !Owner.IsValid;

            /* Both owner and server when no owner should run
             * authoritative replicate. */
            if (isServerWithoutOwner)
                return;
            /* If not state forwarding and not server then exit method.
             * The server still needs to run inputs even if not authoritative. */
            if (!isServerStarted && !_networkObjectCache.EnableStateForwarding)
                return;

            TimeManager tm = _networkObjectCache.TimeManager;
            uint localTick = tm.LocalTick;

            /* If not appended order and not server then
             * run default input and exit. With inserted order client only runs
             * during replays. Server never replays, so it still runs
             * as current even with inserted order. */
            if (!isServerStarted && !predictionManager.IsAppendedStateOrder)
            {
                ReplicateDefaultData();
                return;
            }

            // FISHMMO EDIT: held idle input. While holding, the held input and real input are lined up by tick number.
            if (_replicateHolding && isServerStarted)
            {
                if (ReplicateHeld())
                    return;
            }
            /* FISHMMO EDIT: held idle input. Input arrived, but not for the next tick: the owner skipped the ticks between
             * because they repeated a holdable input. Hold through them so the arrival runs on its own number.
             *
             * FISHMMO EDIT: the gap is asked before the holdable test. Neither changes anything, so the answer is the same, and
             * almost every input arrives for the very next tick: the gap is two numbers, the other test asks the game. */
            if (isServerStarted && !_replicateHolding && replicatesQueue.Count > 0 &&
                (int)(replicatesQueue.Peek().Data.GetTick() - (_lastCreatedRunTick + 1)) > 0 && LastRunIsHoldable())
            {
                if (TryStartHolding(requireRepeat: false))
                    return;
            }

            int count = replicatesQueue.Count;
            /* If count is 0 then data must be set default
             * and as predicted. */
            if (count == 0)
            {
                if (HasServerRigidbodyTransformChanged(updateLastValues: true))
                    _remainingReconcileResends = predictionManager.RedundancyCount;

                /* FISHMMO EDIT: held idle input. The owner stopped sending a repeat of its last input: run it again instead.
                 *
                 * Only when the last TWO inputs run were repeats of each other. An empty queue alone does not say the owner
                 * stopped: its input may only be late. An owner that stops sends its repeats first (the resends of the
                 * input that began them), so two in a row is the evidence; an owner whose input keeps changing while it
                 * stands (a turning camera) never produces them, and its empty queue is late input. Holding then ran the
                 * missing ticks as real input and, when the late ones arrived, ran those numbers a second time: a cast
                 * counted down twice, a falling body stepped twice, and state updates were stamped with ticks the owner's
                 * input had not reached. Default data runs instead, and the game waits the tick out. */
                if (!(isServerStarted && TryStartHolding(requireRepeat: true)))
                    ReplicateDefaultData();
            }
            //Not predicted, is user created.
            else
            {
                //Check to unset start tick, which essentially voids it resulting in inputs being run immediately.
                if (localTick >= _replicateCurrentStartTick)
                {
                    //_replicateCurrentStartTick = TimeManager.UNSET_TICK;
                    _replicateCurrentStartTick = TimeManager.UNSET_TICK;
                    ReplicateDataContainer<T> queueEntry;
                    bool queueEntryValid = false;

                    if (!predictionManager.IsAppendedStateOrder)
                    {
                        while (replicatesQueue.TryDequeue(out queueEntry))
                        {
                            if (queueEntry.Data.GetTick() > _lastReconcileTick)
                            {
                                queueEntryValid = true;
                                break;
                            }
                        }
                    }
                    else
                    {
                        queueEntryValid = replicatesQueue.TryDequeue(out queueEntry);
                    }

                    if (queueEntryValid)
                    {
                        _remainingReconcileResends = predictionManager.RedundancyCount;

                        ReplicateData(queueEntry, ReplicateState.Ticked | ReplicateState.Created);

                        //Update count since old entries were dropped and one replicate run.
                        count = replicatesQueue.Count;

                        bool consumeExcess = !predictionManager.DropExcessiveReplicates || IsClientOnlyStarted;
                        int leaveInBuffer = _networkObjectCache.PredictionManager.StateInterpolation;
                        /* FISHMMO EDIT: the server drains a queue left deeper than the buffer by more than an input. With
                         * DropExcessiveReplicates it never ran a second input in a tick, so the inputs a stalled client sent
                         * in a burst stayed queued for as long as the client kept moving: every input ran that much later,
                         * and lag compensation then had to reach back further than the position history holds (the victim
                         * was checked where it stood several ticks too late). One extra input a tick, down to the buffer plus
                         * one. The owner's counter cannot run ahead of real time by more than ReplicateTickGuard allows, so
                         * this lets a client catch up, not move faster. */
                        if (!consumeExcess && isServerStarted && count > leaveInBuffer + 1)
                        {
                            consumeExcess = true;
                            leaveInBuffer += 1;
                        }

                        //Only consume if the queue count is over leaveInBuffer.
                        if (consumeExcess && count > leaveInBuffer)
                        {
                            const byte maximumAllowedConsumes = 1;
                            int maximumPossibleConsumes = count - leaveInBuffer;
                            int consumeAmount = Mathf.Min(maximumAllowedConsumes, maximumPossibleConsumes);

                            for (int i = 0; i < consumeAmount; i++)
                                ReplicateData(replicatesQueue.Dequeue(), ReplicateState.Ticked | ReplicateState.Created);
                        }
                    }
                    else
                    {
                        ReplicateDefaultData();
                    }
                }
                else
                {
                    ReplicateDefaultData();
                }
            }

            /* FISHMMO EDIT: held idle input. True when the last input run (real or held) may be held: holding starts and this
             * tick runs it. */
            bool LastRunIsHoldable()
            {
                if (!ReplicateIdle<T>.Enabled || replicatesHistory.Count == 0 || !ReplicateIdle<T>.MayHoldNow(this))
                    return false;
                ReplicateDataContainer<T> last = replicatesHistory[replicatesHistory.Count - 1];
                return last.IsCreated && ReplicateIdle<T>.CanHold(last.Data);
            }

            /* requireRepeat: the input before the last must be a created one the last repeats (see the empty queue above).
             * Not asked for a GAP in what arrived: the ticks skipped can never arrive afterwards (the reader refuses a tick
             * at or below the last one read), so filling them cannot run a number twice. */
            bool TryStartHolding(bool requireRepeat)
            {
                if (!ReplicateIdle<T>.Enabled || replicatesHistory.Count == 0 || !ReplicateIdle<T>.MayHoldNow(this))
                    return false;
                ReplicateDataContainer<T> last = replicatesHistory[replicatesHistory.Count - 1];
                if (!last.IsCreated || !ReplicateIdle<T>.CanHold(last.Data))
                    return false;
                if (requireRepeat)
                {
                    if (replicatesHistory.Count < 2)
                        return false;
                    ReplicateDataContainer<T> previous = replicatesHistory[replicatesHistory.Count - 2];
                    if (!previous.IsCreated || !ReplicateIdle<T>.IsRepeat(previous.Data, last.Data))
                        return false;
                }
                _replicateHolding = true;
                _lastHeldReplicateTick = last.Data.GetTick();
                return ReplicateHeld();
            }

            /* FISHMMO EDIT: held idle input. One holding tick (ReplicateHoldPlanner): drops queued repeats of the held input,
             * runs a real input that is due or late (holding ends), or runs the held input again on the next tick number.
             * False when there is nothing to hold any more. */
            bool ReplicateHeld()
            {
                if (replicatesHistory.Count == 0 || !ReplicateIdle<T>.MayHoldNow(this))
                {
                    _replicateHolding = false;
                    return false;
                }
                T held = replicatesHistory[replicatesHistory.Count - 1].Data;
                uint maximumWait = (uint)predictionManager.StateInterpolation + NetworkManager.TransportManager.GetSendInterval(asServer: false);
                while (true)
                {
                    bool hasHead = replicatesQueue.TryPeek(out ReplicateDataContainer<T> head);
                    uint headTick = hasHead ? head.Data.GetTick() : 0;
                    bool headIsRepeat = hasHead && ReplicateIdle<T>.IsRepeat(held, head.Data);
                    ReplicateHoldAction action = ReplicateHoldPlanner.Next(hasHead, headTick, headIsRepeat, _lastHeldReplicateTick + 1, maximumWait, out uint runTick);
                    if (action == ReplicateHoldAction.DropHead)
                    {
                        replicatesQueue.Dequeue().Dispose();
                        continue;
                    }
                    _remainingReconcileResends = predictionManager.RedundancyCount;
                    if (action == ReplicateHoldAction.RunHead)
                    {
                        _replicateHolding = false;
                        _replicateCurrentStartTick = TimeManager.UNSET_TICK;
                        /* A late head runs on a number at or below one already run as held. The connection's replicate tick
                         * only ever moves forward (EstimatedTick discards the rest), so it would stay on the last held number
                         * and the owner's state updates would claim inputs the server has not run. It is put on the head's
                         * own tick: from here the real stream numbers the ticks again. */
                        if (Owner.IsValid && (int)(headTick - (_lastHeldReplicateTick + 1)) < 0)
                            Owner.ReplicateTick.Update(tm, headTick, EstimatedTick.OldTickOption.SetRemoteTick);
                        ReplicateData(replicatesQueue.Dequeue(), ReplicateState.Ticked | ReplicateState.Created);
                        return true;
                    }
                    _lastHeldReplicateTick = runTick;
                    ReplicateData(new ReplicateDataContainer<T>(held, Channel.Unreliable, runTick, isCreated: true), ReplicateState.Ticked | ReplicateState.Created);
                    return true;
                }
            }

            //Performs a replicate using default data.
            void ReplicateDefaultData()
            {
                /* If it has been awhile since this properly has updated then
                 * use the connections estimated tick with interpolation. */
                uint estimatedTick;
                if (IsServerStarted)
                    estimatedTick = Owner.ReplicateTick.IsUnset ? Owner.PacketTick.Value() + predictionManager.StateInterpolation : Owner.ReplicateTick.Value();
                else
                    estimatedTick = tm.LastPacketTick.Value() - predictionManager.StateInterpolation;
                //estimatedTick = tm.LocalTick; // + predictionManager.StateInterpolation;// tm.LastPacketTick.Value() + predictionManager.StateInterpolation;

                ReplicateDataContainer<T> dataContainer = ReplicateDataContainer<T>.GetDefault(estimatedTick);
                ReplicateData(dataContainer, ReplicateState.Ticked);
            }

            void ReplicateData(ReplicateDataContainer<T> data, ReplicateState state)
            {
                // if (!isServerStarted)
                //     data.Data.SetTick(tm.LocalTick);

                uint tick = data.Data.GetTick();

                /* FISHMMO EDIT: note when what was run for the owner was input, for the tick of its state updates
                 * (PredictionManager.SendStateUpdate). */
                if (isServerStarted && state.ContainsCreated() && Owner.IsValid)
                {
                    Func<T, bool> isDefaultDel = PublicPropertyComparer<T>.IsDefault;
                    if (isDefaultDel != null && !isDefaultDel.Invoke(data.Data))
                        Owner.LastInputReplicateLocalTick = tm.LocalTick;
                }

                SetReplicateTick(tick, state.ContainsCreated());
                // FISHMMO EDIT: held idle input. Where the run stream stands, for lining arriving input up with it.
                if (state.ContainsCreated())
                {
                    _lastCreatedRunTick = tick;
                    _defaultRunSinceCreated = false;
                }
                else
                {
                    _defaultRunSinceCreated = true;
                }

                //Server always adds.
                if (IsServerStarted)
                    AddReplicatesHistory(replicatesHistory, data);
                //If client insert value into history.
                else
                    InsertIntoReplicateHistory(data, replicatesHistory);

                del.Invoke(data.Data, state, data.Channel);
            }
        }

        /// <summary>
        /// Called internally when an input from localTick should be replayed.
        /// </summary>
        internal virtual void Replicate_Replay_Start(uint replayTick) { }

        /// <summary>
        /// Replays inputs from replicates.
        /// </summary>
        /// <remarks>The server calls this from codegen but it never completes as IsBehaviourReconciling will always be false on server.</remarks>
        [MakePublic]
        internal void Replicate_Replay<T>(uint replayTick, ReplicateUserLogicDelegate<T> del, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            //Reconcile data was not received so cannot replay.
            if (!IsBehaviourReconciling)
                return;

            if (_networkObjectCache.IsController)
                Replicate_Replay_Authoritative(replayTick, del, replicatesHistory);
            else
                Replicate_Replay_NonAuthoritative(replayTick, del, replicatesHistory);
        }

        /// <summary>
        /// Replays an input for authoritative entity.
        /// </summary>
        private void Replicate_Replay_Authoritative<T>(uint replayTick, ReplicateUserLogicDelegate<T> del, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            ReplicateTickFinder.DataPlacementResult findResult;
            int replicateIndex = ReplicateTickFinder.GetReplicateHistoryIndex(replayTick, replicatesHistory, out findResult);

            ReplicateDataContainer<T> dataContainer;
            ReplicateState state;
            //If found then the replicate has been received by the server.
            if (findResult == ReplicateTickFinder.DataPlacementResult.Exact)
            {
                dataContainer = replicatesHistory[replicateIndex];
                state = ReplicateState.Replayed | ReplicateState.Ticked | ReplicateState.Created;

                //SetReplicateTick(data.GetTick(), true);
                del.Invoke(dataContainer.Data, state, dataContainer.Channel);
            }
        }

        /// <summary>
        /// Replays an input for non authoritative entity.
        /// </summary>
        [MakePublic]
        private void Replicate_Replay_NonAuthoritative<T>(uint replayTick, ReplicateUserLogicDelegate<T> del, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            ReplicateDataContainer<T> dataContainer;
            ReplicateState state;
            bool isAppendedOrder = _networkObjectCache.PredictionManager.IsAppendedStateOrder;
            //If the first replay.
            if (isAppendedOrder || replayTick == _networkObjectCache.PredictionManager.ServerStateTick + 1)
            {
                ReplicateTickFinder.DataPlacementResult findResult;
                int replicateIndex = ReplicateTickFinder.GetReplicateHistoryIndex(replayTick, replicatesHistory, out findResult);
                //If not found then something went wrong.
                if (findResult == ReplicateTickFinder.DataPlacementResult.Exact)
                {
                    dataContainer = replicatesHistory[replicateIndex];

                    state = ReplicateState.Replayed;

                    bool isCreated = dataContainer.IsCreated;
                    //Set if created.
                    if (isCreated)
                        state |= ReplicateState.Created;
                    /* Ticked will be true if value had ticked outside of reconcile,
                     * or if data is created. It's possible for data to be created
                     * and not yet ticked if state order is inserted rather than append. */
                    if (replayTick <= _lastOrderedReplicatedTick || isCreated)
                        state |= ReplicateState.Ticked;
                }
                else
                {
                    SetDataToDefault();
                }
            }
            //Not the first replay tick.
            else
            {
                SetDataToDefault();
            }

            void SetDataToDefault()
            {
                dataContainer = ReplicateDataContainer<T>.GetDefault(replayTick);
                state = ReplicateState.Replayed;
            }

            del.Invoke(dataContainer.Data, state, dataContainer.Channel);
        }

        /// <summary>
        /// This is overriden by codegen to call EmptyReplicatesQueueIntoHistory().
        /// This should only be called when client only.
        /// </summary>
        [MakePublic]
        internal virtual void EmptyReplicatesQueueIntoHistory_Start() { }

        /// <summary>
        /// Replicates which are enqueued will be removed from the queue and put into replicatesHistory.
        /// This should only be called when client only.
        /// </summary>
        [MakePublic]
        internal void EmptyReplicatesQueueIntoHistory<T>(BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            while (replicatesQueue.TryDequeue(out ReplicateDataContainer<T> data))
                InsertIntoReplicateHistory(data, replicatesHistory);
        }

        /// <summary>
        /// Returns the DeltaSerializeOption to use for the next reconcile written.
        /// </summary>
        /// <returns></returns>
        private DeltaSerializerOption GetDeltaSerializeOption()
        {
            uint localTick = _networkObjectCache.TimeManager.LocalTick;
            ushort tickRate = _networkObjectCache.TimeManager.TickRate;
            /* Send full when none has been written, and then every second so a reader
             * which lost one recovers. Also at most MAXIMUM_FULL_RECONCILE_INTERVAL apart
             * so readers can tell full reconciles apart; see Reconcile_ReadDelta. */
            uint fullInterval = Math.Min((uint)tickRate, MAXIMUM_FULL_RECONCILE_INTERVAL);
            if (_lastFullReconcileWriteTick == TimeManager.UNSET_TICK || localTick - _lastFullReconcileWriteTick >= fullInterval)
                return DeltaSerializerOption.FullSerialize;
            /* New observers so send a full serialize next reconcile.
             * This could go out to only the newly added observers, but it
             * would generate a lot more complexity to save presumably
             * a small amount of occasional bandwidth.
             *
             * Compared against the last full write rather than the current tick so
             * an observer added on a tick nothing was written still receives one. */
            if (_networkObjectCache.ObserverAddedTick >= _lastFullReconcileWriteTick)
                return DeltaSerializerOption.FullSerialize;
            //Otherwise return rootSerialize, the default for sending the child most data.
            return DeltaSerializerOption.RootSerialize;
        }

        /// <summary>
        /// Sends a Replicate to server or clients.
        /// </summary>
        private void Replicate_SendAuthoritative<T>(bool toServer, uint hash, int pastInputs, RingBuffer<ReplicateDataContainer<T>> replicatesHistory, uint queuedTick, Channel channel, DeltaSerializerOption deltaOption) where T : IReplicateData, new()
        {
            /* Do not use IsSpawnedWithWarning because the server
             * will still call this a tick or two as clientHost when
             * an owner disconnects. This comes from calling Replicate(default)
             * for the server-side processing in NetworkBehaviours. */
            if (!IsSpawned)
                return;

            int historyCount = replicatesHistory.Count;
            //Nothing to send; should never be possible.
            if (historyCount <= 0)
                return;

            //Number of past inputs to send.
            if (historyCount < pastInputs)
                pastInputs = historyCount;
            /* Where to start writing from. When passed
             * into the writer values from this offset
             * and forward will be written.
             * Always write up to past inputs. */
            int offset = historyCount - pastInputs;

            //Write history to methodWriter.
            PooledWriter methodWriter = WriterPool.Retrieve(WriterPool.LENGTH_BRACKET);
            /* If going to clients from the server then
             * write the queueTick. */
            if (!toServer)
                methodWriter.WriteTickUnpacked(queuedTick);
            #if FISHNET_DELTA_PREDICTION
            /* FISHMMO EDIT: (feat/acknowledged-delta-reconciles) the owner acknowledges the newest reconcile it decoded, so
             * the server can write deltas against it; 0 when there is none. */
            if (toServer)
                methodWriter.WriteUInt8Unpacked((_reconcileDeltaReader as IReconcileAcknowledgementSource)?.GetAcknowledgement(_networkObjectCache.TimeManager.LastPacketTick.LastRemoteTick) ?? (byte)0);
            methodWriter.WriteDeltaReplicate(replicatesHistory, offset);
            #else
            methodWriter.WriteReplicate<T>(replicatesHistory, offset);
            #endif

            channel = _transportManagerCache.GetReliableChannelIfOverMTU(methodWriter.Length + MAXIMUM_RPC_HEADER_SIZE, channel);

            PooledWriter writer = CreateRpc(hash, methodWriter, PacketId.Replicate, channel);

            #if !UNITY_SERVER
            int written = 0;
            #endif
            /* toServer will never be true if clientHost.
             * When clientHost and here replicates will
             * always just send to clients, while
             * excluding clientHost. */
            if (toServer)
            {
                #if !UNITY_SERVER
                written = writer.Length;
                #endif
                NetworkManager.TransportManager.SendToServer((byte)channel, writer.GetArraySegment());
            }
            else
            {
                /* If going to clients from server, then only send
                 * if state forwarding is enabled. */
                if (_networkObjectCache.EnableStateForwarding)
                {
                    //Exclude owner and if clientHost, also localClient.
                    _networkConnectionCache.Clear();
                    _networkConnectionCache.Add(Owner);
                    if (IsClientStarted)
                        _networkConnectionCache.Add(ClientManager.Connection);

                    #if !UNITY_SERVER
                    written = writer.Length * (Observers.Count - _networkConnectionCache.Count);
                    #endif
                    NetworkManager.TransportManager.SendToClients((byte)channel, writer.GetArraySegment(), Observers, _networkConnectionCache);
                }
            }

            #if !UNITY_SERVER
            if (written != 0 && _networkTrafficStatistics != null)
                _networkTrafficStatistics.AddOutboundPacketIdData(PacketId.Replicate, GetRpcName(PacketId.Replicate, hash), written, gameObject, asServer: true);
            #endif

            /* If sending as reliable there is no reason
             * to perform resends, so clear remaining resends. */
            if (channel == Channel.Reliable)
                _remainingReplicateResends = 0;

            methodWriter.StoreLength();
            writer.StoreLength();
        }

        /// <summary>
        /// Reads a replicate the client.
        /// </summary>
        [MakePublic]
        internal void Replicate_Reader<T>(uint hash, PooledReader reader, NetworkConnection sender, ref ReplicateDataContainer<T> lastReadReplicate, BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory, Channel channel) where T : IReplicateData, new()
        {
            /* This will never be received on owner, except in the condition
             * the server is the owner and also a client. In such condition
             * the method is exited after data is parsed. */
            PredictionManager pm = _networkObjectCache.PredictionManager;
            TimeManager tm = _networkObjectCache.TimeManager;
            bool fromServer = reader.Source == Reader.DataSource.Server;

            uint tick;
            /* If coming from the server then read the tick. Server sends tick
             * if authority or if relaying from another client. The tick which
             * arrives will be the tick the replicate will run on the server. */
            if (fromServer)
                tick = reader.ReadTickUnpacked();
            /* When coming from a client it will always be owner.
             * Client sends out replicates soon as they are run.
             * It's safe to use the LastRemoteTick from the client
             * in addition to QueuedInputs. */
            else
                tick = tm.LastPacketTick.LastRemoteTick;

            #if FISHNET_DELTA_PREDICTION
            // FISHMMO EDIT: (feat/acknowledged-delta-reconciles) the owner's reconcile acknowledgement, used below.
            byte reconcileAcknowledgement = fromServer ? (byte)0 : reader.ReadUInt8Unpacked();
            List<ReplicateDataContainer<T>> readReplicates = reader.ReadDeltaReplicate<T>(tick);
            #else
            List<ReplicateDataContainer<T>> readReplicates = reader.ReadReplicate<T>(tick);
            #endif


            /* This does not need to log to statistics -- network traffic
             * will be read when the state executes. */

            //Update first read if able.
            if (readReplicates.Count > 0)
            {
                lastReadReplicate.Dispose();
                lastReadReplicate = readReplicates[^1];
            }

            //If received on clientHost simply ignore after parsing data.
            if (fromServer && IsHostStarted)
            {
                CollectionCaches<ReplicateDataContainer<T>>.Store(readReplicates); // FISHMMO EDIT: early exits return the pooled list too; dropping it made the next read allocate one.
                return;
            }

            /* Replicate rpc readers relay to this method and
             * do not have an owner check in the generated code.
             * Only server needs to check for owners. Clients
             * should accept the servers data regardless.
             *
             * If coming from a client and that client is not owner then exit. */
            if (!fromServer && !OwnerMatches(sender))
            {
                CollectionCaches<ReplicateDataContainer<T>>.Store(readReplicates); // FISHMMO EDIT: early exits return the pooled list too; dropping it made the next read allocate one.
                return;
            }
            //Early exit if old data.
            if (TimeManager.LastPacketTick.LastRemoteTick < _lastReplicateReadRemoteTick)
            {
                CollectionCaches<ReplicateDataContainer<T>>.Store(readReplicates); // FISHMMO EDIT: early exits return the pooled list too; dropping it made the next read allocate one.
                return;
            }
            _lastReplicateReadRemoteTick = TimeManager.LastPacketTick.LastRemoteTick;

            #if FISHNET_DELTA_PREDICTION
            // FISHMMO EDIT: from the owner, and not older than the last replicates read.
            if (!fromServer && (reconcileAcknowledgement & ReconcileDeltas.AcknowledgementFlag) != 0)
                (_reconcileDeltaWriter as IReconcileAcknowledgementTarget)?.Acknowledge((byte)(reconcileAcknowledgement & ~ReconcileDeltas.AcknowledgementFlag));
            #endif

            //If from a client that is not clientHost do some safety checks.
            if (!fromServer && !Owner.IsLocalClient)
            {
                // FISHMMO EDIT: batched replicates. A client flushing every N ticks writes RedundancyCount + N - 1 inputs.
                if (readReplicates.Count > pm.RedundancyCount + Math.Max(0, NetworkManager.TransportManager.GetSendInterval(asServer: false) - 1))
                {
                    sender.Kick(reader, KickReason.ExploitAttempt, LoggingType.Common, $"Connection {sender.ToString()} sent too many past replicates. Connection will be kicked immediately.");
                    CollectionCaches<ReplicateDataContainer<T>>.Store(readReplicates); // FISHMMO EDIT: early exits return the pooled list too; dropping it made the next read allocate one.
                    return;
                }
            }

            Replicate_EnqueueReceivedReplicate(readReplicates, replicatesQueue, replicatesHistory);
            Replicate_SendNonAuthoritative(hash, replicatesQueue, channel);

            CollectionCaches<ReplicateDataContainer<T>>.Store(readReplicates);
        }

        /// <summary>
        /// Sends data from a reader which only contains the replicate packet.
        /// </summary>
        [MakePublic]
        internal void Replicate_SendNonAuthoritative<T>(uint hash, BasicQueue<ReplicateDataContainer<T>> replicatesQueue, Channel channel) where T : IReplicateData, new()
        {
            if (!IsServerStarted)
                return;
            if (!_networkObjectCache.EnableStateForwarding)
                return;

            int queueCount = replicatesQueue.Count;
            //None to send.
            if (queueCount == 0)
                return;

            //If the only observer is the owner then there is no need to write.
            int observersCount = Observers.Count;
            //Quick exit for no observers other than owner.
            if (observersCount == 0 || (Owner.IsValid && observersCount == 1))
                return;

            PooledWriter methodWriter = WriterPool.Retrieve(WriterPool.LENGTH_BRACKET);

            uint localTick = _networkObjectCache.TimeManager.LocalTick;
            /* Write when the last entry will run.
             *
             * Typically, the last entry will run on localTick + (queueCount - 1).
             * 1 is subtracted from queueCount because in most cases the first entry
             * is going to run same tick.
             * An exception is when the replicateStartTick is set, then there is going
             * to be a delayed based on start tick difference. */
            uint runTickOflastEntry = localTick + ((uint)queueCount - 1);
            //If start tick is set then add on the delay.
            if (_replicateCurrentStartTick != TimeManager.UNSET_TICK)
                runTickOflastEntry += _replicateCurrentStartTick - TimeManager.LocalTick;
            //Write the run tick now.
            methodWriter.WriteTickUnpacked(runTickOflastEntry);
            //Write the replicates.
            int redundancyCount = (int)Mathf.Min(_networkObjectCache.PredictionManager.RedundancyCount, queueCount);
            #if FISHNET_DELTA_PREDICTION
            methodWriter.WriteDeltaReplicate(replicatesQueue, redundancyCount);
            #else
            methodWriter.WriteReplicate<T>(replicatesQueue, redundancyCount);
            #endif
            PooledWriter writer = CreateRpc(hash, methodWriter, PacketId.Replicate, channel);

            //Exclude owner and if clientHost, also localClient.
            _networkConnectionCache.Clear();
            if (Owner.IsValid)
                _networkConnectionCache.Add(Owner);
            if (IsClientStarted && !Owner.IsLocalClient)
                _networkConnectionCache.Add(ClientManager.Connection);

            #if !UNITY_SERVER
            if (_networkTrafficStatistics != null)
            {
                int written = writer.Length * (Observers.Count - _networkConnectionCache.Count);
                _networkTrafficStatistics.AddOutboundPacketIdData(PacketId.Replicate, GetRpcName(PacketId.Replicate, hash), written, gameObject, asServer: true);
            }
            #endif

            NetworkManager.TransportManager.SendToClients((byte)channel, writer.GetArraySegment(), Observers, _networkConnectionCache);

            methodWriter.StoreLength();
            writer.StoreLength();
        }

        /// <summary>
        /// Handles a received replicate packet.
        /// </summary>
        /// <summary>
        /// FISHMMO EDIT: a server load-test harness's way to drive an owned object without a client: an injector that queues
        /// inputs on this object's generated replicate queue for <typeparamref name="T"/> as if they had just been read from
        /// its owner. Null when this object has no replicate of that type, or it has not been initialized yet: the queues
        /// are made when the object is first spawned, so make the injector after the spawn.
        /// </summary>
        public ReplicateInjector<T> CreateReplicateInjector<T>() where T : IReplicateData, new()
        {
            System.Reflection.FieldInfo queueField = null, historyField = null;
            Type queueType = typeof(BasicQueue<ReplicateDataContainer<T>>);
            Type historyType = typeof(RingBuffer<ReplicateDataContainer<T>>);
            for (Type type = GetType(); type != null && type != typeof(NetworkBehaviour); type = type.BaseType)
            {
                foreach (System.Reflection.FieldInfo field in type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    if (queueField == null && field.FieldType == queueType)
                        queueField = field;
                    else if (historyField == null && field.FieldType == historyType)
                        historyField = field;
                }
            }
            if (queueField == null || historyField == null)
                return null;
            BasicQueue<ReplicateDataContainer<T>> queue = (BasicQueue<ReplicateDataContainer<T>>)queueField.GetValue(this);
            RingBuffer<ReplicateDataContainer<T>> history = (RingBuffer<ReplicateDataContainer<T>>)historyField.GetValue(this);
            if (queue == null || history == null)
                return null;
            return new ReplicateInjector<T>(this, queue, history);
        }

        /// <summary>FISHMMO EDIT: the injector's way in: every check a read replicate passes (order, tick guard, queue cap).</summary>
        internal void HarnessEnqueueReplicate<T>(List<ReplicateDataContainer<T>> datas, BasicQueue<ReplicateDataContainer<T>> queue, RingBuffer<ReplicateDataContainer<T>> history) where T : IReplicateData, new()
        {
            if (!IsServerStarted || datas == null || queue == null || history == null)
                return;
            Replicate_EnqueueReceivedReplicate(datas, queue, history);
        }

        private void Replicate_EnqueueReceivedReplicate<T>(List<ReplicateDataContainer<T>> readDatas, BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            int startQueueCount = replicatesQueue.Count;
            /* Owner never gets this for their own object so
             * this can be processed under the assumption data is only
             * handled on unowned objects. */
            PredictionManager pm = PredictionManager;

            bool isServer = _networkObjectCache.IsServerStarted;
            bool isAppendedOrder = pm.IsAppendedStateOrder;

            //Maximum number of replicates allowed to be queued at once.
            int maximumReplicates = IsServerStarted ? pm.GetMaximumServerReplicates() : pm.MaximumPastReplicates;

            for (int i = 0; i < readDatas.Count; i++)
            {
                ReplicateDataContainer<T> dataContainer = readDatas[i];
                dataContainer.IsCreated = true;
                uint tick = dataContainer.Data.GetTick();

                //Skip if old data.
                if (tick <= _lastReadReplicateTick)
                {
                    dataContainer.Dispose();
                    continue;
                }
                /* FISHMMO EDIT: the tick is the owner's own counter and games time cooldowns and effects on it. Refuse one
                 * the owner's clock could not have reached (ReplicateTickGuard). Before _lastReadReplicateTick is moved: a
                 * forged tick must not make the honest ones after it look old. */
                if (isServer && Owner.IsValid)
                {
                    TimeManager guardClock = _networkObjectCache.TimeManager;
                    // The tick real time has reached, not the one about to run: after a stall they differ by its length.
                    uint guardTick = guardClock.IncomingReadTick;
                    if (!_replicateTickGuard.Accept(tick, guardTick, (uint)(guardClock.TickRate * ReplicateTickGuard.WindowSeconds), ReplicateTickGuard.CreepIntervalTicks,
                            (uint)(guardClock.TickRate * ReplicateTickGuard.SettleSeconds), (uint)(guardClock.TickRate * ReplicateTickGuard.CatchUpSeconds)))
                    {
                        ReplicateTickGuard.Refused++;
                        /* Said once per run, so a refused owner is visible in the server log rather than only stuck. Through Unity's
                         * log, not NetworkManager's: a headless server logs FishNet's errors only, and a lockout said nothing. */
                        if (_replicateTickGuardStreak++ == 0)
                            UnityEngine.Debug.LogWarning($"Replicate tick guard refused input {tick} from {Owner} on {gameObject.name}: offset {(long)tick - guardTick}, reference {_replicateTickGuard.Offset}, caught up {_replicateTickGuard.CaughtUp}, window {(uint)(guardClock.TickRate * ReplicateTickGuard.WindowSeconds)} ticks, server tick {guardClock.LocalTick}, real-time tick {guardTick}.");
                        dataContainer.Dispose();
                        continue;
                    }
                    if (_replicateTickGuardStreak > 0)
                    {
                        UnityEngine.Debug.LogWarning($"Replicate tick guard accepted input {tick} from {Owner} on {gameObject.name} again after refusing {_replicateTickGuardStreak}: offset {(long)tick - guardTick}, reference {_replicateTickGuard.Offset}, caught up {_replicateTickGuard.CaughtUp}.");
                        _replicateTickGuardStreak = 0;
                    }
                }

                _lastReadReplicateTick = tick;

                //Cannot queue anymore, discard oldest.
                if (replicatesQueue.Count > maximumReplicates)
                {
                    ReplicateDataContainer<T> disposableDataContainer = replicatesQueue.Dequeue();
                    disposableDataContainer.Dispose();
                }

                /* Check if replicate is already in history.
                 * This can occur when the replicate method has a predicted
                 * state for the tick, but a user created replicate comes
                 * through afterward.
                 *
                 * Only perform this check if not the server, since server
                 * does not reconcile it will never use replicatesHistory.
                 *
                 * When clients are also using ReplicateStateOrder.Future the replicates
                 * do not need to be put into the past, as they're always added onto
                 * the end of the queue.
                 *
                 * The server also does not predict replicates in the same way
                 * a client does. When an owner sends a replicate to the server
                 * the server only uses the owner tick to check if it's an old replicate.
                 * But when running the replicate, the server applies it's local tick and
                 * sends that to spectators. */
                //Add automatically if server or future order.
                if (isServer || isAppendedOrder)
                    replicatesQueue.Enqueue(dataContainer);
                //Run checks to replace data if not server.
                else
                    InsertIntoReplicateHistory(dataContainer, replicatesHistory);
            }

            /* If entries are being added after nothing then
             * start the queued inputs delay. Only the server needs
             * to do this since clients implement the queue delay
             * by holding reconcile x ticks rather than not running received
             * x ticks. */
            /* FISHMMO EDIT: held idle input. Not while holding: the held ticks already keep the numbering continuous, and the
             * hold lines the arriving input up with it (ReplicateHoldPlanner). */
            /* FISHMMO EDIT: the delay is what is still MISSING from the buffer. It waited StateInterpolation ticks however
             * many inputs arrived together, so a burst after a stall (which already holds the buffer, or more) sat through the
             * same default ticks as a single input and left the queue that much deeper, for good: nothing drains it while
             * excess replicates are not consumed. One input waits StateInterpolation ticks as before; StateInterpolation + 1
             * or more run at once. */
            if ((isServer || isAppendedOrder) && startQueueCount == 0 && replicatesQueue.Count > 0 && !_replicateHolding && !ContinuesRunStream(replicatesQueue, replicatesHistory))
            {
                _replicateCurrentStartTick = _networkObjectCache.TimeManager.LocalTick + ReplicateIdle.StartDelay(pm.StateInterpolation, replicatesQueue.Count);
            }
            /* FISHMMO EDIT: and while the delay is still waiting, input that arrives in the next reads counts too: a burst split
             * over two reads (one input, then five) waited the whole delay with the buffer already full, and started with
             * the surplus queued for good. The earlier start wins. */
            else if ((isServer || isAppendedOrder) && startQueueCount > 0 && _replicateCurrentStartTick != TimeManager.UNSET_TICK &&
                     _replicateCurrentStartTick > _networkObjectCache.TimeManager.LocalTick)
            {
                uint earlier = _networkObjectCache.TimeManager.LocalTick + ReplicateIdle.StartDelay(pm.StateInterpolation, replicatesQueue.Count);
                if (earlier < _replicateCurrentStartTick)
                    _replicateCurrentStartTick = earlier;
            }
        }

        /// <summary>
        /// FISHMMO EDIT: held idle input. True when input arriving into an empty queue continues the run stream, so the start
        /// delay (which rebuilds the buffer after the stream broke) would only insert default ticks: it is the very next tick
        /// with nothing defaulted since, or the last input run may be held (the gap is lined up by holding).
        /// </summary>
        private bool ContinuesRunStream<T>(BasicQueue<ReplicateDataContainer<T>> replicatesQueue, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            if (!ReplicateIdle<T>.Enabled || !IsServerStarted || replicatesQueue.Count == 0 || _lastCreatedRunTick == TimeManager.UNSET_TICK)
                return false;
            if (!_defaultRunSinceCreated && replicatesQueue.Peek().Data.GetTick() == _lastCreatedRunTick + 1)
                return true;
            /* Not once default data has run since: the stream broke (input was late and nothing was held), and the delay
             * is what rebuilds the buffer, exactly as for a stream that never held anything. */
            if (_defaultRunSinceCreated || replicatesHistory.Count == 0 || !ReplicateIdle<T>.MayHoldNow(this))
                return false;
            ReplicateDataContainer<T> last = replicatesHistory[replicatesHistory.Count - 1];
            return last.IsCreated && ReplicateIdle<T>.CanHold(last.Data);
        }

        /// <summary>
        /// Inserts data into the replicatesHistory collection.
        /// This should only be called when client only.
        /// </summary>
        private void InsertIntoReplicateHistory<T>(ReplicateDataContainer<T> dataContainer, RingBuffer<ReplicateDataContainer<T>> replicatesHistory) where T : IReplicateData, new()
        {
            /* See if replicate tick is in history. Keep in mind
             * this is the localTick from the server, not the localTick of
             * the client which is having their replicate relayed. */
            ReplicateTickFinder.DataPlacementResult findResult;
            int index = ReplicateTickFinder.GetReplicateHistoryIndex(dataContainer.Data.GetTick(), replicatesHistory, out findResult);

            /* Exact entry found. This is the most likely
             * scenario. Client would have already run the tick
             * in the future, and it's now being replaced with
             * the proper data. */
            if (findResult == ReplicateTickFinder.DataPlacementResult.Exact)
            {
                ReplicateDataContainer<T> prevEntry = replicatesHistory[index];
                prevEntry.Dispose();
                replicatesHistory[index] = dataContainer;
            }
            else if (findResult == ReplicateTickFinder.DataPlacementResult.InsertMiddle)
            {
                InsertReplicatesHistory(replicatesHistory, dataContainer, index);
            }
            else if (findResult == ReplicateTickFinder.DataPlacementResult.InsertEnd)
            {
                AddReplicatesHistory(replicatesHistory, dataContainer);
            }

            /* Insert beginning should not happen unless the data is REALLY old.
             * This would mean the network was in an unplayable state. Discard the
             * data. */
            if (findResult == ReplicateTickFinder.DataPlacementResult.InsertBeginning)
                InsertReplicatesHistory(replicatesHistory, dataContainer, 0);
        }

        /// <summary>
        /// Adds to replicate history disposing of old entries if needed.
        /// </summary>
        private void AddReplicatesHistory<T>(RingBuffer<ReplicateDataContainer<T>> replicatesHistory, ReplicateDataContainer<T> value) where T : IReplicateData, new()
        {
            ReplicateDataContainer<T> prev = replicatesHistory.Add(value);
            if (prev.Data != null)
                prev.Dispose();
        }

        /// <summary>
        /// Inserts to replicate history disposing of old entries if needed.
        /// </summary>
        private void InsertReplicatesHistory<T>(RingBuffer<ReplicateDataContainer<T>> replicatesHistory, ReplicateDataContainer<T> value, int index) where T : IReplicateData, new()
        {
            ReplicateDataContainer<T> prev = replicatesHistory.Insert(index, value);
            if (prev.Data != null)
                prev.Dispose();
        }

        /// <summary>
        /// Override this method to create your reconcile data, and call your reconcile method.
        /// </summary>
        public virtual void CreateReconcile() { }

        /// <summary>
        /// Sends a reconcile to clients.
        /// </summary>
        [MakePublic]
        internal void Reconcile_Server<T>(uint methodHash, ref T lastReconcileData, T data, Channel channel) where T : IReconcileData
        {
            //Tick does not need to be set for reconciles since they come in as state updates, which have the tick included globally.
            if (IsServerInitialized)
                Server_SendReconcileRpc(methodHash, ref lastReconcileData, data, channel);
        }

        /// <summary>
        /// This is called when the NetworkBehaviour should perform a reconcile.
        /// Codegen overrides this calling Reconcile_Client with the needed data.
        /// </summary>
        [MakePublic]
        internal virtual void Reconcile_Client_Start() { }

        /// <summary>
        /// Adds a reconcile to local reconcile history.
        /// </summary>
        [MakePublic]
        internal void Reconcile_Client_AddToLocalHistory<T>(RingBuffer<LocalReconcile<T>> reconcilesHistory, T data) where T : IReconcileData
        {
            //Server does not need to store these locally.
            if (_networkObjectCache.IsServerStarted || !_networkObjectCache.PredictionManager.CreateLocalStates)
                return;
            if (!IsOwner && !_networkObjectCache.EnableStateForwarding)
                return;

            /* This is called by the local client when creating
             * a local reconcile state. These states should always
             * be in order, so we will add data to the end
             * of the collection. */

            /* These datas are used to fill missing reconciles
             * be it the packet dropped, server doesnt need to send,
             * or if the player is throttling reconciles. */

            uint tick; // =  _networkObjectCache.PredictionManager.GetCreateReconcileTick();//_networkObjectCache.IsOwner);

            tick = _networkObjectCache.TimeManager.LocalTick;

            //Tick couldn't be retrieved.
            if (tick == TimeManager.UNSET_TICK)
                return;

            data.SetTick(tick);

            //Build LocalReconcile.
            LocalReconcile<T> lr = new();
            lr.Initialize(tick, data);

            reconcilesHistory.Add(lr);
        }

        /// <summary>
        /// Called by codegen with data provided by user, such as from overriding CreateReconcile.
        /// </summary>
        [MakePublic]
        internal void Reconcile_Current<T>(uint hash, ref T lastReconcileData, RingBuffer<LocalReconcile<T>> reconcilesHistory, T data, Channel channel) where T : IReconcileData, new()
        {
            if (_networkObjectCache.PredictionManager.IsReconciling)
                return;

            if (_networkObjectCache.IsServerInitialized)
                Reconcile_Server(hash, ref lastReconcileData, data, channel);
            else
                Reconcile_Client_AddToLocalHistory(reconcilesHistory, data);
        }

        /// <summary>
        /// Runs a reconcile. Prefers server data if available, otherwise uses local history data.
        /// </summary>
        [MakePublic]
        internal void Reconcile_Client<T, T2>(ReconcileUserLogicDelegate<T> reconcileDel, RingBuffer<ReplicateDataContainer<T2>> replicatesHistory, RingBuffer<LocalReconcile<T>> reconcilesHistory, T data) where T : IReconcileData where T2 : IReplicateData, new()
        {
            const long unsetHistoryIndex = -1;
            long historyIndex = unsetHistoryIndex;

            /* There should always be entries, except when the object
             * first spawns.
             *
             * Find the history index associated with the reconcile tick. */
            if (reconcilesHistory.Count > 0)
            {
                uint tickToFind = PredictionManager.ClientStateTick;

                //If reconcile data received then use that tick, otherwise get estimated tick for this reconcile.
                uint reconcileTick = tickToFind; // isBehaviourReconciling ? data.GetTick() : _networkObjectCache.PredictionManager.GetReconcileStateTick(_networkObjectCache.IsOwner);

                uint firstHistoryTick = reconcilesHistory[0].Tick;
                historyIndex = (long)reconcileTick - (long)firstHistoryTick;

                /* If difference is negative then
                 * the first history is beyond the tick being reconciled.
                 * EG: if history index 0 is 100 and reconcile tick is 90 then
                 * (90 - 100) = -10.
                 * This should only happen when first connecting and data hasn't been made yet. */
                if (!IsHistoryIndexValid((int)historyIndex))
                {
                    historyIndex = unsetHistoryIndex;
                    ClearReconcileHistory(reconcilesHistory, reconcileTick);
                }
                //Valid history index.
                else
                {
                    uint lrTick = reconcilesHistory[(int)historyIndex].Tick;
                    if (lrTick != reconcileTick)
                        historyIndex = unsetHistoryIndex;

                    //If index is set and behaviour is not reconciling then apply data.
                    if (!IsBehaviourReconciling && historyIndex != unsetHistoryIndex)
                    {
                        LocalReconcile<T> localReconcile = reconcilesHistory[(int)historyIndex];
                        //Before disposing get the writer and call reconcile reader so it's parsed.
                        PooledWriter reconcileWritten = localReconcile.Writer;
                        /* Although this is actually from the local client the datasource is being set to server since server
                         * is what typically sends reconciles. */
                        PooledReader reader = ReaderPool.Retrieve(reconcileWritten.GetArraySegment(), _networkObjectCache.NetworkManager, Reader.DataSource.Server);
                        data = Reconcile_Reader_Local<T>(localReconcile.Tick, reader);
                        ReaderPool.Store(reader);
                    }
                }
            }

            //Returns if a history index can be within history collection.
            bool IsHistoryIndexValid(int index) => index >= 0 && index < reconcilesHistory.Count;

            //Dispose of old reconcile histories.
            if (historyIndex != unsetHistoryIndex)
            {
                int index = (int)historyIndex;
                //If here everything is good, remove up to used index.
                for (int i = 0; i < index; i++)
                    reconcilesHistory[i].Dispose();

                reconcilesHistory.RemoveRange(true, (int)historyIndex);
            }

            //If this behaviour does not have data still then exit method.
            if (!IsBehaviourReconciling)
                return;

            uint dataTick = data.GetTick();
            _lastReconcileTick = dataTick;

            if (replicatesHistory.Count > 0)
            {
                /* Remove replicates up to reconcile. Since the reconcile
                 * is the state after a replicate for it's tick we no longer
                 * need any replicates prior. */
                //Find the closest entry which can be removed.
                int removeCount = 0;
                //A few quick tests.
                if (replicatesHistory.Count > 0)
                {
                    /* If the last entry in history is less or equal
                     * to datatick then all histories need to be removed
                     * as reconcile is beyond them. */
                    if (replicatesHistory[^1].Data.GetTick() <= dataTick)
                    {
                        removeCount = replicatesHistory.Count;
                    }
                    //Somewhere in between. Find what to remove up to.
                    else
                    {
                        for (int i = 0; i < replicatesHistory.Count; i++)
                        {
                            uint entryTick = replicatesHistory[i].Data.GetTick();
                            /* Soon as an entry beyond dataTick is
                             * found remove up to that entry. */
                            if (entryTick > dataTick)
                            {
                                removeCount = i;
                                break;
                            }
                        }
                    }
                }

                for (int i = 0; i < removeCount; i++)
                    replicatesHistory[i].Dispose();
                replicatesHistory.RemoveRange(true, removeCount);
            }

            //Set on the networkObject that a reconcile can now occur.
            _networkObjectCache.IsObjectReconciling = true;

            //Call reconcile user logic.
            reconcileDel?.Invoke(data, Channel.Reliable);
        }

        internal void Reconcile_Client_End()
        {
            IsBehaviourReconciling = false;
        }

        /// <summary>
        /// Disposes and clears LocalReconciles.
        /// </summary>
        /// <param name="stopTick">Tick when encountered removals will stop.</param>
        private void ClearReconcileHistory<T>(RingBuffer<LocalReconcile<T>> reconcilesHistory, uint stopTick) where T : IReconcileData
        {
            int removalCount = 0;
            foreach (LocalReconcile<T> localReconcile in reconcilesHistory)
            {
                if (localReconcile.Tick >= stopTick)
                    break;

                removalCount++;
                localReconcile.Dispose();
            }

            if (removalCount > 0)
                reconcilesHistory.RemoveRange(fromStart: true, removalCount);
        }

        /// <summary>
        /// Reads a reconcile from the server.
        /// </summary>
        public void Reconcile_Reader_Remote<T>(PooledReader reader, ref T lastReconcileData) where T : IReconcileData
        {
            uint tick = IsOwner ? PredictionManager.ClientStateTick : PredictionManager.ServerStateTick;
            #if FISHNET_DELTA_PREDICTION
            if (!Reconcile_ReadDelta(reader, out T newData))
                return;
            #else
            T newData = reader.ReadReconcile<T>();
            #endif
            /* Do not process if an old state.
             *
             * FISHMMO EDIT: unless it is a NEWER state from the server for an earlier tick of this client. That happens when
             * the server ran held input for ticks whose real input then arrived late: it runs the real input on its own
             * number, so its state is stamped below the held numbers already sent. Refused as old, the owner kept the state
             * built on the held ticks (pulled back a tick per held tick, and snapped forward when its stamps caught up). The
             * server tick says which is newer. */
            uint serverStateTick = PredictionManager.ServerStateTick;
            bool newerFromServer = IsOwner && serverStateTick != TimeManager.UNSET_TICK && _lastReadReconcileServerTick != TimeManager.UNSET_TICK &&
                                   serverStateTick > _lastReadReconcileServerTick;
            if (tick < _lastReadReconcileRemoteTick && !newerFromServer)
                return;
            if (IsOwner && serverStateTick != TimeManager.UNSET_TICK)
                _lastReadReconcileServerTick = serverStateTick;

            lastReconcileData = newData;
            lastReconcileData.SetTick(tick);

            /* This does not need to log to statistics -- network traffic
             * will be read when the state executes. */

            IsBehaviourReconciling = true;
            IsReconcileRemote = true;

            _networkObjectCache.IsObjectReconciling = true;
            _lastReadReconcileRemoteTick = tick;
        }

        /// <summary>
        /// Reads a reconcile written by Reconcile_WriteDelta.
        /// </summary>
        /// <returns>False if the reconcile is a delta against a full reconcile this reader does not hold, in which case it must not be used.</returns>
        private bool Reconcile_ReadDelta<T>(PooledReader reader, out T newData) where T : IReconcileData
        {
            /* FISHMMO EDIT: (feat/acknowledged-delta-reconciles) every reconcile decoded is kept by its id, as a baseline for
             * later deltas, and the newest is acknowledged on the replicates this client sends; see ReconcileDeltas. A delta
             * against a reconcile this reader does not hold is discarded as if it had been lost. */
            if (_reconcileDeltaReader is not ReconcileDeltaReader<T> deltaReader)
            {
                deltaReader = new ReconcileDeltaReader<T>();
                _reconcileDeltaReader = deltaReader;
            }
            return deltaReader.Read(reader, PredictionManager.ServerStateTick, out newData);
        }

        /// <summary>
        /// Reads a local reconcile from the client.
        /// </summary>
        public T Reconcile_Reader_Local<T>(uint tick, PooledReader reader) where T : IReconcileData
        {
            reader.NetworkManager = _networkObjectCache.NetworkManager;
            T newData = reader.ReadReconcile<T>();
            newData.SetTick(tick);

            IsBehaviourReconciling = true;
            IsReconcileRemote = false;

            return newData;
        }

        /// <summary>
        /// Sets the last tick this NetworkBehaviour replicated with.
        /// </summary>
        /// <param name = "setUnordered">True to set unordered value, false to set ordered.</param>
        private void SetReplicateTick(uint value, bool createdReplicate)
        {
            _lastOrderedReplicatedTick = value;
            _networkObjectCache.SetReplicateTick(value, createdReplicate);
        }
    }

    /// <summary>
    /// FISHMMO EDIT: queues inputs on one object's replicate queue on the server, as if read from its owner, for a server
    /// load-test harness (<see cref="NetworkBehaviour.CreateReplicateInjector{T}"/>). One input per call, on the given tick.
    /// </summary>
    public sealed class ReplicateInjector<T> where T : IReplicateData, new()
    {
        private readonly NetworkBehaviour _behaviour;
        private readonly BasicQueue<ReplicateDataContainer<T>> _queue;
        private readonly RingBuffer<ReplicateDataContainer<T>> _history;
        private readonly List<ReplicateDataContainer<T>> _datas = new(1);

        internal ReplicateInjector(NetworkBehaviour behaviour, BasicQueue<ReplicateDataContainer<T>> queue, RingBuffer<ReplicateDataContainer<T>> history)
        {
            _behaviour = behaviour;
            _queue = queue;
            _history = history;
        }

        /// <summary>The object it drives.</summary>
        public NetworkBehaviour Behaviour => _behaviour;

        /// <summary>Queues <paramref name="data"/> as the owner's input for <paramref name="tick"/> (the owner's tick).</summary>
        public void Enqueue(T data, uint tick)
        {
            data.SetTick(tick);
            _datas.Clear();
            _datas.Add(new ReplicateDataContainer<T>(data, Channel.Unreliable, tick));
            _behaviour.HarnessEnqueueReplicate(_datas, _queue, _history);
            _datas.Clear();
        }
    }
}
