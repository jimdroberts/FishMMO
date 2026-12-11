using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Client;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Observing;
using FishNet.Serializing;
using FishNet.Transporting;
using GameKit.Dependencies.Utilities;

namespace FishNet.Component.Transforming
{
    /// <summary>
    /// FISHMMO EDIT: (upstream PR feat/networktransform-update-frames) the server's unreliable NetworkTransform updates
    /// for one tick, sent to each observer as one PacketId.TransformFrame message instead of one ObserversRpc each.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An update sent as an RPC costs a 2 byte RPC link (or a packet id, object id, component index and RPC hash) and a
    /// payload length before its data, which is often only 4 or 5 bytes. In a frame, updates are sorted by object id and
    /// each is preceded only by the id's distance from the previous update's, with one bit saying the update is for the
    /// object's first NetworkTransform (nearly always: the component index is written only otherwise). No length is
    /// written: the client's NetworkTransform reads exactly its own update. The frame starts with its total length, so a client that cannot read an update (its
    /// object is not spawned there yet) skips the rest of that frame only.
    /// </para>
    /// <para>
    /// FISHMMO EDIT: (frame slots) object ids are shuffled across the whole id range, so the distance between two sorted
    /// ids is usually thousands and its header took about 2 bytes. Each observer instead gets a small number per object it
    /// sees (a slot, the lowest free one), sent once in the first NetworkTransform's spawn payload. A frame lists its
    /// slotted updates first, sorted by slot, each preceded only by the slot's distance from the previous one: about one
    /// byte. A slot freed when the object leaves the observer's view is not reused for <see cref="SlotQuarantineSeconds"/>,
    /// so an update still in flight for the old object finds no transform and is skipped, never applied to the new one.
    /// Updates without a slot (other NetworkTransforms on the object, or slots off) follow, encoded by object id as before.
    /// </para>
    /// <para>
    /// Who receives an update is decided exactly as for the RPC: the object's observers, minus the owner when it would
    /// discard the update, minus observers the object's ObserverSendFilter declines this tick. Frames are written every
    /// tick, after OnPostTick, so each one carries its own tick even when the transport sends several ticks together.
    /// Reliable updates (settles, teleports) are still sent as RPCs.
    /// </para>
    /// </remarks>
    public static class NetworkTransformFrames
    {
        internal struct Entry // FISHMMO EDIT: internal (each connection holds its own list, NetworkConnection.FrameEntries).
        {
            public int ObjectId;
            public byte ComponentIndex;
            public int Offset;
            public int Length;
            /// <summary>The observer's slot for the object, or -1 when the update is encoded by object id.</summary>
            public int Slot;
        }

        /// <summary>Component index standing for "the object's first NetworkTransform", which is written as a header bit.</summary>
        internal const byte FirstTransform = byte.MaxValue;

        /// <summary>Most a single frame message may hold, so a frame never needs splitting (which would make it reliable).</summary>
        private const int MaximumFrameBytes = 900;

        /// <summary>Largest update put in a frame. Larger ones (a nested transform's full state) are sent as RPCs.</summary>
        internal const int MaximumUpdateBytes = 128;

        /// <summary>This tick's update payloads, each stored once however many observers receive it.</summary>
        private static byte[] _payloads = new byte[4096];
        private static int _payloadLength;

        /// <summary>
        /// FISHMMO EDIT: connections with entries this flush. Each keeps its own list (NetworkConnection.FrameEntries); a
        /// connection is listed once per flush (NetworkConnection.FrameListedFlush).
        /// </summary>
        private static readonly List<NetworkConnection> _connections = new();
        private static readonly Comparison<Entry> _byObjectThenComponent = (a, b) =>
        {
            // Slotted updates first, by slot; then the rest by object and component.
            bool aSlotted = a.Slot >= 0, bSlotted = b.Slot >= 0;
            if (aSlotted != bSlotted)
                return aSlotted ? -1 : 1;
            if (aSlotted)
                return a.Slot.CompareTo(b.Slot);
            int c = a.ObjectId.CompareTo(b.ObjectId);
            return c != 0 ? c : a.ComponentIndex.CompareTo(b.ComponentIndex);
        };

        #region FISHMMO EDIT: frame slots.
        /// <summary>True for the server to give each observer slots for the objects it sees (see the type remarks).</summary>
        public static bool UseSlots = true;

        /// <summary>How long a freed slot is kept from reuse, so no update still in flight for its old object finds a new one.</summary>
        public const double SlotQuarantineSeconds = 5d;

        /// <summary>
        /// One observer's slots, on the server. Held by the connection itself (NetworkConnection.FrameSlots) and let go of when
        /// the connection is reset.
        /// </summary>
        /// <remarks>
        /// They were in a dictionary keyed by connection, which never let a closed one go: a connection hashes by its client
        /// id, and closing sets that to -1, so removing it looked in the wrong place. Every connection ever closed stayed, with
        /// its lists.
        /// </remarks>
        internal sealed class ConnectionSlots
        {
            /// <summary>The <see cref="_slotsGeneration"/> these were made in; of an older one they count for nothing.</summary>
            public int Generation;
            public readonly Dictionary<int, int> SlotByObject = new(IntKeyEqualityComparer.Instance); // FISHMMO EDIT: comparer
            /// <summary>
            /// FISHMMO EDIT: free slots as a binary min-heap. A SortedSet allocated a node on every Add and walked the tree
            /// to find Min, once per spawn written to each observer; the heap allocates nothing once it has grown.
            /// </summary>
            public readonly List<int> Free = new();

            public void AddFree(int slot)
            {
                int i = Free.Count;
                Free.Add(slot);
                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (Free[parent] <= slot)
                        break;
                    Free[i] = Free[parent];
                    i = parent;
                }
                Free[i] = slot;
            }

            public int TakeLowestFree()
            {
                int lowest = Free[0];
                int last = Free[Free.Count - 1];
                Free.RemoveAt(Free.Count - 1);
                int count = Free.Count;
                if (count > 0)
                {
                    int i = 0;
                    while (true)
                    {
                        int child = (i << 1) + 1;
                        if (child >= count)
                            break;
                        if (child + 1 < count && Free[child + 1] < Free[child])
                            child++;
                        if (Free[child] >= last)
                            break;
                        Free[i] = Free[child];
                        i = child;
                    }
                    Free[i] = last;
                }
                return lowest;
            }
            public readonly Queue<(int Slot, long ReleaseAt)> Quarantine = new();
            public int Next;
        }

        /// <summary>Rises when every slot is dropped (<see cref="ClearSlots"/>).</summary>
        private static int _slotsGeneration;

        /// <summary>The connection's slots, or null when it has been given none.</summary>
        private static ConnectionSlots SlotsOf(NetworkConnection connection)
        {
            ConnectionSlots slots = connection.FrameSlots;
            return slots != null && slots.Generation == _slotsGeneration ? slots : null;
        }

        /// <summary>The client's transform for each slot it was given.</summary>
        private static readonly Dictionary<int, NetworkTransform> _clientSlots = new(IntKeyEqualityComparer.Instance); // FISHMMO EDIT: comparer

        /// <summary>
        /// The slot <paramref name="connection"/> knows <paramref name="objectId"/> by, assigning the lowest free one; -1 when
        /// slots are off. Called while writing the object's spawn for that connection.
        /// </summary>
        internal static int AssignSlot(NetworkConnection connection, int objectId)
        {
            if (!UseSlots || connection == null || !connection.IsValid)
                return -1;
            WaitForFanOut();
            ConnectionSlots slots = SlotsOf(connection);
            if (slots == null)
            {
                slots = new ConnectionSlots { Generation = _slotsGeneration };
                connection.FrameSlots = slots;
            }
            if (slots.SlotByObject.TryGetValue(objectId, out int existing))
                return existing;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            while (slots.Quarantine.Count > 0 && slots.Quarantine.Peek().ReleaseAt <= now)
                slots.AddFree(slots.Quarantine.Dequeue().Slot);
            int slot;
            if (slots.Free.Count > 0)
            {
                slot = slots.TakeLowestFree();
            }
            else
            {
                slot = slots.Next++;
            }
            slots.SlotByObject[objectId] = slot;
            return slot;
        }

        /// <summary>Frees <paramref name="objectId"/>'s slot for <paramref name="connection"/>, for reuse after the quarantine.</summary>
        internal static void ReleaseSlot(NetworkConnection connection, int objectId)
        {
            WaitForFanOut();
            ConnectionSlots slots = connection is null ? null : SlotsOf(connection);
            if (slots == null)
                return;
            if (!slots.SlotByObject.Remove(objectId, out int slot))
                return;
            long releaseAt = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(SlotQuarantineSeconds * System.Diagnostics.Stopwatch.Frequency);
            slots.Quarantine.Enqueue((slot, releaseAt));
        }

        /// <summary>Frees every slot the object holds, for each connection in <paramref name="connections"/>.</summary>
        internal static void ReleaseSlots(HashSet<NetworkConnection> connections, int objectId) // FISHMMO EDIT: HashSet, not IEnumerable — the interface boxed the observer set's enumerator on every despawn.
        {
            foreach (NetworkConnection connection in connections)
                ReleaseSlot(connection, objectId);
        }

        private static bool TryGetSlot(NetworkConnection connection, int objectId, out int slot)
        {
            slot = -1;
            ConnectionSlots slots = SlotsOf(connection);
            return slots != null && slots.SlotByObject.TryGetValue(objectId, out slot);
        }

        /// <summary>On a client: <paramref name="networkTransform"/> is known by <paramref name="slot"/> from now on.</summary>
        internal static void BindClientSlot(int slot, NetworkTransform networkTransform) => _clientSlots[slot] = networkTransform;

        /// <summary>On a client: <paramref name="slot"/> no longer names <paramref name="networkTransform"/> (unless rebound since).</summary>
        internal static void UnbindClientSlot(int slot, NetworkTransform networkTransform)
        {
            if (_clientSlots.TryGetValue(slot, out NetworkTransform bound) && bound == networkTransform)
                _clientSlots.Remove(slot);
        }

        /// <summary>Drops every slot, both sides. For a server or client that stops.</summary>
        internal static void ClearSlots()
        {
            WaitForFanOut();
            _slotsGeneration++;
            _clientSlots.Clear();
        }
        #endregion

        /// <summary>Stores one update's payload for this tick. Returns where it was stored.</summary>
        internal static int AddPayload(ArraySegment<byte> payload)
        {
            int needed = _payloadLength + payload.Count;
            if (needed > _payloads.Length)
                Array.Resize(ref _payloads, Math.Max(needed, _payloads.Length * 2));
            int offset = _payloadLength;
            Buffer.BlockCopy(payload.Array, payload.Offset, _payloads, offset, payload.Count);
            _payloadLength = needed;
            return offset;
        }

        #region FISHMMO EDIT: diagnostics, not proposed upstream.
        /// <summary>Updates queued (each counted once however many observers receive it), and how many changed only the rotation.</summary>
        public static long UpdatesWritten, RotationOnlyUpdates;
        /// <summary>Per-observer copies queued, their payload bytes, and the frame bytes written for them (headers included).</summary>
        public static long UpdatesQueued, PayloadBytesQueued, FrameBytesWritten, FramesWritten;

        /// <summary>Counts one update before it is queued for its observers. Its first byte is the update's flags.</summary>
        internal static void CountUpdate(ArraySegment<byte> payload)
        {
            UpdatesWritten++;
            // Rotation (64) set, no position flag (the low six bits), no extended flags (128).
            if (payload.Count > 0 && (payload.Array[payload.Offset] & 0x40) != 0 && (payload.Array[payload.Offset] & 0xBF) == 0)
                RotationOnlyUpdates++;
        }
        #endregion

        /// <summary>Queues a stored payload for <paramref name="connection"/>'s frame this tick.</summary>
        internal static void Append(NetworkConnection connection, int objectId, byte componentIndex, int offset, int length)
        {
            WaitForFanOut();
            // Added behind a list a fan-out may have sorted already.
            connection.FrameSortedFlush = 0;
            UpdatesQueued++;
            PayloadBytesQueued += length;
            // FISHMMO EDIT: the connection's own list, no lookup.
            if (connection.FrameListedFlush != _flush)
            {
                connection.FrameListedFlush = _flush;
                connection.FrameEntries.Clear();
                _connections.Add(connection);
            }
            int slot = -1;
            if (componentIndex == FirstTransform)
                TryGetSlot(connection, objectId, out slot);
            connection.FrameEntries.Add(new() { ObjectId = objectId, ComponentIndex = componentIndex, Offset = offset, Length = length, Slot = slot });
        }

        /// <summary>Writes and sends every connection's frame for this tick. Called once per tick, after OnPostTick.</summary>
        internal static void Flush(TransportManager transportManager)
        {
            FishNet.Managing.Timing.TickPhaseClock.Stamp framesStart = FishNet.Managing.Timing.TickPhaseClock.Now(); // FISHMMO EDIT
            try
            {
                FlushFrames(transportManager);
            }
            finally
            {
                FishNet.Managing.Timing.TickPhaseClock.AddSpot(FishNet.Managing.Timing.TickPhaseClock.Spot.Frames, framesStart);
            }
        }

        private static void FlushFrames(TransportManager transportManager)
        {
            // FISHMMO EDIT: the queued updates go to their observers first, on job workers (FanOut); usually begun already.
            WaitForFanOut();
            if (_pendingCount > _fanFrom)
                FanOut(transportManager.OwningNetworkManager.ServerManager.Clients);
            if (_connections.Count == 0)
            {
                EndFlush();
                return;
            }

            // FISHMMO EDIT: the frames encoded on the job workers first (EncodeOnWorkers); only the sends are left here.
            int encoded = EncodeOnWorkers ? EncodeFrames() : 0;
            PooledWriter body = WriterPool.Retrieve();
            PooledWriter message = WriterPool.Retrieve();
            int encoder = 0;
            for (int c = 0; c < _connections.Count; c++)
            {
                NetworkConnection connection = _connections[c];
                List<Entry> entries = connection.FrameEntries;
                if (encoder < encoded && ReferenceEquals(_encoders[encoder].Connection, connection))
                {
                    // Listed by EncodeFrames in this order, when active with entries; asked again here, where it was asked before.
                    FrameEncoder encoding = _encoders[encoder++];
                    if (connection.IsActive)
                        SendEncoded(encoding, body, message, transportManager);
                    else
                        encoding.Connection = null;
                }
                else if (connection.IsActive && entries.Count > 0)
                {
                    WriteFrames(entries, body, message, transportManager, connection, null, sorted: connection.FrameSortedFlush == _flush);
                }
                entries.Clear();
            }
            body.Store();
            message.Store();
            EndFlush();
        }

        /// <summary>
        /// One connection's entries as frame messages: slotted updates by slot, then the rest by object, split before a frame
        /// would pass MaximumFrameBytes. Each message is sent to <paramref name="connection"/>, or added to <paramref name="testSink"/>.
        /// </summary>
        /// <remarks>
        /// A frame's body is the count of its slotted updates, then each slotted update as its slot's distance from the
        /// previous slot and its payload, then each other update as before: the object id's distance from the previous one
        /// with the first-transform bit, the component index unless that bit is set, and its payload.
        /// </remarks>
        private static void WriteFrames(List<Entry> entries, PooledWriter body, PooledWriter message, TransportManager transportManager, NetworkConnection connection, List<byte[]> testSink, bool sorted = false)
            => WriteFrames(entries, body, message, transportManager, connection, testSink, null, sorted);

        /// <param name = "encoder">FISHMMO EDIT: when set, each frame is appended to it instead of sent (EncodeOnWorkers).</param>
        private static void WriteFrames(List<Entry> entries, PooledWriter body, PooledWriter message, TransportManager transportManager, NetworkConnection connection, List<byte[]> testSink, FrameEncoder encoder, bool sorted)
        {
            if (!sorted) // FISHMMO EDIT: the fan-out sorts each connection's entries on its worker.
                entries.Sort(_byObjectThenComponent);
            body.Clear();
            int previousId = 0;
            int previousSlot = 0;
            int slotted = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                // The header is at most 6 bytes (a 5 byte distance and a component index); the slotted count at most 5.
                if (body.Length > 0 && body.Length + e.Length + 6 + 5 > MaximumFrameBytes)
                {
                    Send(body, slotted, message, transportManager, connection, testSink, encoder);
                    body.Clear();
                    previousId = 0;
                    previousSlot = 0;
                    slotted = 0;
                }
                if (e.Slot >= 0)
                {
                    body.WriteUnsignedPackedWhole((ulong)(uint)(e.Slot - previousSlot));
                    previousSlot = e.Slot;
                    slotted++;
                }
                else
                {
                    bool first = e.ComponentIndex == FirstTransform;
                    body.WriteUnsignedPackedWhole(((ulong)(uint)(e.ObjectId - previousId) << 1) | (first ? 1UL : 0UL));
                    if (!first)
                        body.WriteUInt8Unpacked(e.ComponentIndex);
                    previousId = e.ObjectId;
                }
                body.WriteUInt8Array(_payloads, e.Offset, e.Length);
            }
            if (body.Length > 0)
                Send(body, slotted, message, transportManager, connection, testSink, encoder);
        }

        private static void Send(PooledWriter body, int slotted, PooledWriter message, TransportManager transportManager, NetworkConnection connection, List<byte[]> testSink, FrameEncoder encoder)
        {
            // FISHMMO EDIT: encoded on a job worker: the message is written straight into the connection's run of frames,
            // and counted there; the main thread sends it (SendEncoded).
            if (encoder != null)
            {
                encoder.Append(body, slotted);
                return;
            }
            message.Clear();
            WriteMessage(message, body, slotted);
            FramesWritten++;
            FrameBytesWritten += message.Length;
            if (testSink != null)
                testSink.Add(message.GetArraySegment().ToArray());
            else
                transportManager.SendToClient((byte)Channel.Unreliable, message.GetArraySegment(), connection);
        }

        /// <summary>Bytes WriteUnsignedPackedWhole takes for <paramref name="value"/>: seven bits a byte.</summary>
        /// <summary>FISHMMO EDIT: one frame message, its header then the body: shared by the send and the encoder, so both write the same bytes.</summary>
        private static void WriteMessage(Writer message, PooledWriter body, int slotted)
        {
            message.WritePacketIdUnpacked(PacketId.TransformFrame);
            int countLength = PackedLength((ulong)slotted);
            message.WriteInt32(body.Length + countLength);
            message.WriteUnsignedPackedWhole((ulong)slotted);
            message.WriteArraySegment(body.GetArraySegment());
        }

        private static int PackedLength(ulong value)
        {
            int length = 1;
            while (value >= 0x80)
            {
                value >>= 7;
                length++;
            }
            return length;
        }

        /// <summary>For tests: the frame messages these updates would be sent as (each starts with its PacketId).</summary>
        internal static List<byte[]> EncodeForTests(IList<(int ObjectId, byte ComponentIndex, byte[] Payload)> updates)
        {
            var slotted = new List<(int, byte, int, byte[])>(updates.Count);
            foreach ((int objectId, byte componentIndex, byte[] payload) in updates)
                slotted.Add((objectId, componentIndex, -1, payload));
            return EncodeForTests(slotted);
        }

        /// <summary>For tests: as above, with each update's slot (-1 for none).</summary>
        internal static List<byte[]> EncodeForTests(IList<(int ObjectId, byte ComponentIndex, int Slot, byte[] Payload)> updates)
        {
            List<Entry> entries = new();
            int start = _payloadLength;
            foreach ((int objectId, byte componentIndex, int slot, byte[] payload) in updates)
                entries.Add(new() { ObjectId = objectId, ComponentIndex = componentIndex, Offset = AddPayload(new(payload)), Length = payload.Length, Slot = slot });
            List<byte[]> sink = new();
            PooledWriter body = WriterPool.Retrieve();
            PooledWriter message = WriterPool.Retrieve();
            WriteFrames(entries, body, message, null, null, sink);
            body.Store();
            message.Store();
            _payloadLength = start;
            return sink;
        }

        #region FISHMMO EDIT: fan-out on job workers.
        /// <summary>
        /// True for the server to hand each queued update to its observers at the flush, one connection per job item on
        /// Unity's job workers (below <see cref="FanOutMinimumConnections"/> on the main thread, the same code). Off: each
        /// transform walks its observers on the main thread as it sends, as before.
        /// </summary>
        /// <remarks>
        /// A transform's send walked every observer, asked the send filter and appended to that observer's list: in a crowd
        /// of 200 that is 40,000 pairs a tick per scene, all on the main thread. Now a send only queues its payload, and each
        /// connection walks the objects it observes (NetworkConnection.FrameObserved), keeps the ones with an update, asks
        /// the filter (<see cref="IFramedObserverSendFilter"/>, read only), looks its slot up and sorts its own list. Nothing
        /// two connections share is written. Who receives what is unchanged; the first send to a new observer is tracked
        /// per connection here (<see cref="ObservedState.Served"/>), where the filter tracked it per object before.
        /// </remarks>
        public static bool FanOutOnWorkers = true;
        /// <summary>Fewest connections with observed objects for the fan-out to use the job workers.</summary>
        public static int FanOutMinimumConnections = 8;
        /// <summary>Connections fanned out per job batch.</summary>
        public static int FanOutBatchSize = 4;
        /// <summary>Fan-outs run on the job workers, on the main thread, and connections whose fan-out threw (sent nothing that tick).</summary>
        public static long FanOutsOnWorkers, FanOutsOnMain, FanOutFaults;

        /// <summary>One connection's frame state for an object it observes.</summary>
        internal sealed class ObservedState
        {
            /// <summary>True once an update of this object has been offered to this connection's send filter since it began observing.</summary>
            public bool Served;
            /// <summary>The observed object (null while pooled).</summary>
            public NetworkObject Object;
            /// <summary>Where this state is in its connection's NetworkConnection.FrameObservedList.</summary>
            public int Index;
        }

        /// <summary>Compares objects by reference: the object map is keyed by object, and Unity's equality is a native call.</summary>
        internal sealed class ObjectReferenceComparer : IEqualityComparer<NetworkObject>
        {
            public static readonly ObjectReferenceComparer Instance = new();
            public bool Equals(NetworkObject x, NetworkObject y) => ReferenceEquals(x, y);
            public int GetHashCode(NetworkObject obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }

        /// <summary>A queued update: who sent it, how it is filtered and where its payload is.</summary>
        private struct Pending
        {
            public NetworkObject Object;
            public IFramedObserverSendFilter Filter;
            public NetworkConnection SkipOwner;
            public int ObjectId;
            public byte ComponentIndex;
            public int Offset;
            public int Length;
            public uint Tick;
            /// <summary>The object's update queued before this one this flush, or -1.</summary>
            public int Next;
        }

        private static Pending[] _pending = new Pending[256];
        private static int _pendingCount;
        /// <summary>The flush being filled; stamps listed connections and objects with queued updates. Never 0.</summary>
        private static uint _flush = 1;
        private static readonly Stack<ObservedState> _statePool = new();

        /// <summary>Called when <paramref name="connection"/> starts observing <paramref name="nob"/>.</summary>
        internal static void NoteObserverAdded(NetworkConnection connection, NetworkObject nob)
        {
            if (connection == null || nob == null)
                return;
            WaitForFanOut();
            // Observed again without having stopped: a fresh start for the send filter, in the same place.
            if (connection.FrameObserved.TryGetValue(nob, out ObservedState old))
            {
                old.Served = false;
                return;
            }
            ObservedState state = _statePool.Count > 0 ? _statePool.Pop() : new ObservedState();
            state.Served = false;
            state.Object = nob;
            state.Index = connection.FrameObservedList.Count;
            connection.FrameObservedList.Add(state);
            connection.FrameObserved[nob] = state;
        }

        /// <summary>Called when <paramref name="connection"/> stops observing <paramref name="nob"/>.</summary>
        internal static void NoteObserverRemoved(NetworkConnection connection, NetworkObject nob)
        {
            if (connection == null || nob == null)
                return;
            WaitForFanOut();
            if (!connection.FrameObserved.Remove(nob, out ObservedState state))
                return;
            List<ObservedState> list = connection.FrameObservedList;
            int last = list.Count - 1;
            if (state.Index != last)
            {
                ObservedState moved = list[last];
                list[state.Index] = moved;
                moved.Index = state.Index;
            }
            list.RemoveAt(last);
            state.Object = null;
            _statePool.Push(state);
        }

        /// <summary>Called when a connection is reset: it observes nothing.</summary>
        internal static void ForgetConnection(NetworkConnection connection)
        {
            WaitForFanOut();
            List<ObservedState> list = connection.FrameObservedList;
            for (int i = 0; i < list.Count; i++)
            {
                list[i].Object = null;
                _statePool.Push(list[i]);
            }
            list.Clear();
            connection.FrameObserved.Clear();
            connection.FrameEntries.Clear();
            connection.FrameListedFlush = 0;
            connection.FrameSlots = null;
        }

        /// <summary>
        /// Queues an unreliable update of <paramref name="nob"/> for the fan-out: stored once, decided per observer at the
        /// flush. <paramref name="filter"/> null sends it to every observer but <paramref name="skipOwner"/>.
        /// </summary>
        internal static void Queue(NetworkObject nob, IFramedObserverSendFilter filter, NetworkConnection skipOwner, byte componentIndex, ArraySegment<byte> payload, uint tick)
        {
            WaitForFanOut();
            int offset = AddPayload(payload);
            if (_pendingCount == _pending.Length)
                Array.Resize(ref _pending, _pending.Length * 2);
            int index = _pendingCount++;
            _pending[index] = new Pending
            {
                Object = nob,
                Filter = filter,
                SkipOwner = skipOwner,
                ObjectId = nob.ObjectId,
                ComponentIndex = componentIndex,
                Offset = offset,
                Length = payload.Count,
                Tick = tick,
                Next = nob.FramePendingFlush == _flush ? nob.FramePendingFirst : -1,
            };
            nob.FramePendingFlush = _flush;
            nob.FramePendingFirst = index;
        }

        /// <summary>The connections being fanned out, for the job (a managed job reads statics, as MotorStepBatch does).</summary>
        private static NetworkConnection[] _fanConnections = new NetworkConnection[64];
        private static int _fanCount;
        private static long[] _fanQueued = new long[64];
        private static long[] _fanBytes = new long[64];

        private struct FanOutJob : Unity.Jobs.IJobParallelFor
        {
            public void Execute(int index) => FanOutAt(index);
        }

        /// <summary>The fan-out begun ahead of the flush, while <see cref="_fanRunning"/>.</summary>
        private static Unity.Jobs.JobHandle _fanHandle;
        private static bool _fanRunning;
        /// <summary>Queued updates before this one have been handed out already this flush.</summary>
        private static int _fanFrom;
        /// <summary>Fan-outs begun ahead of their flush.</summary>
        public static long FanOutsBegunEarly;

        /// <summary>
        /// Begins this tick's fan-out on the workers, so it runs while the main thread writes the prediction states. Called once
        /// every transform has queued its update for the tick, after OnPostTick. Whatever would change what the workers read
        /// (an update queued, an observer added or removed, a slot given or freed) waits for them first; an update queued
        /// after this is handed out at the flush.
        /// </summary>
        internal static void BeginFanOut(Dictionary<int, NetworkConnection> clients)
        {
            if (_fanRunning || !FanOutOnWorkers || _pendingCount <= _fanFrom)
                return;
            ListForFanOut(clients);
            // Too few for the workers: left to the flush.
            if (_fanCount < FanOutMinimumConnections)
                return;
            _fanHandle = Unity.Jobs.IJobParallelForExtensions.Schedule(new FanOutJob(), _fanCount, Math.Max(1, FanOutBatchSize));
            Unity.Jobs.JobHandle.ScheduleBatchedJobs();
            _fanRunning = true;
            FanOutsBegunEarly++;
        }

        /// <summary>Waits for the fan-out begun ahead of the flush, if it is still running. Cheap when it is not.</summary>
        internal static void WaitForFanOut()
        {
            if (!_fanRunning)
                return;
            _fanRunning = false;
            _fanHandle.Complete();
            _fanHandle = default;
            FanOutsOnWorkers++;
            NoteFanOut();
        }

        /// <summary>Hands every queued update to each connection that observes its object; see <see cref="FanOutOnWorkers"/>.</summary>
        private static void FanOut(Dictionary<int, NetworkConnection> clients)
        {
            ListForFanOut(clients);
            RunFanOut(FanOutOnWorkers && _fanCount >= FanOutMinimumConnections);
        }

        /// <summary>Lists the connections that observe anything, for the fan-out and for the flush.</summary>
        private static void ListForFanOut(Dictionary<int, NetworkConnection> clients)
        {
            _fanCount = 0;
            foreach (NetworkConnection connection in clients.Values)
            {
                if (connection is null || connection.FrameObservedList.Count == 0) // FISHMMO EDIT: the list holds the same objects
                    continue;
                if (_fanCount == _fanConnections.Length)
                {
                    Array.Resize(ref _fanConnections, _fanCount * 2);
                    Array.Resize(ref _fanQueued, _fanCount * 2);
                    Array.Resize(ref _fanBytes, _fanCount * 2);
                }
                // Listed now, on the main thread: the workers only fill lists.
                if (connection.FrameListedFlush != _flush)
                {
                    connection.FrameListedFlush = _flush;
                    connection.FrameEntries.Clear();
                    _connections.Add(connection);
                }
                _fanConnections[_fanCount++] = connection;
            }
        }

        private static void RunFanOut(bool onWorkers)
        {
            if (onWorkers)
            {
                Unity.Jobs.IJobParallelForExtensions.Schedule(new FanOutJob(), _fanCount, Math.Max(1, FanOutBatchSize)).Complete();
                FanOutsOnWorkers++;
            }
            else
            {
                for (int i = 0; i < _fanCount; i++)
                    FanOutAt(i);
                FanOutsOnMain++;
            }
            NoteFanOut();
        }

        /// <summary>A finished fan-out: its counts, and the updates it covered.</summary>
        private static void NoteFanOut()
        {
            _fanFrom = _pendingCount;
            for (int i = 0; i < _fanCount; i++)
            {
                UpdatesQueued += _fanQueued[i];
                PayloadBytesQueued += _fanBytes[i];
                _fanConnections[i] = null;
            }
        }

        /// <summary>One connection's share of the fan-out. Reads only what nothing writes until the flush is over.</summary>
        private static void FanOutAt(int index)
        {
            NetworkConnection connection = _fanConnections[index];
            List<Entry> entries = connection.FrameEntries;
            long queued = 0, bytes = 0;
            try
            {
                uint flush = _flush;
                int from = _fanFrom;
                Pending[] pending = _pending;
                ConnectionSlots slots = SlotsOf(connection);
                // By index into locals: no reference is written per object (see NetworkConnection.FrameObservedList).
                List<ObservedState> observedList = connection.FrameObservedList;
                for (int o = 0; o < observedList.Count; o++)
                {
                    ObservedState state = observedList[o];
                    NetworkObject nob = state.Object;
                    if (nob.FramePendingFlush != flush)
                        continue;
                    // Newest first: the ones before "from" went out with the fan-out begun ahead of the flush.
                    for (int i = nob.FramePendingFirst; i >= from; i = pending[i].Next)
                    {
                        ref Pending update = ref pending[i];
                        if (update.SkipOwner != null && update.SkipOwner.Equals(connection))
                            continue;
                        if (update.Filter != null)
                        {
                            bool isOwner = connection == nob.Owner;
                            bool firstSend = !isOwner && !state.Served;
                            if (!isOwner)
                                state.Served = true;
                            if (!update.Filter.ShouldSendFramed(nob, connection, firstSend, update.Tick))
                                continue;
                        }
                        int slot = -1;
                        if (update.ComponentIndex == FirstTransform && slots != null && !slots.SlotByObject.TryGetValue(update.ObjectId, out slot))
                            slot = -1;
                        entries.Add(new() { ObjectId = update.ObjectId, ComponentIndex = update.ComponentIndex, Offset = update.Offset, Length = update.Length, Slot = slot });
                        queued++;
                        bytes += update.Length;
                    }
                }
                entries.Sort(_byObjectThenComponent);
                connection.FrameSortedFlush = flush;
            }
            catch (Exception)
            {
                // This connection gets no frame this tick: a skipped unreliable update, as if lost. Counted, and the others go on.
                entries.Clear();
                queued = 0;
                bytes = 0;
                System.Threading.Interlocked.Increment(ref FanOutFaults);
            }
            _fanQueued[index] = queued;
            _fanBytes[index] = bytes;
        }

        /// <summary>Ends a flush: nothing queued, nothing listed, and the next flush's stamp.</summary>
        private static void EndFlush()
        {
            for (int i = 0; i < _pendingCount; i++)
                _pending[i] = default;
            _pendingCount = 0;
            _fanFrom = 0;
            _connections.Clear();
            _payloadLength = 0;
            if (++_flush == 0)
                _flush = 1;
        }

        #region FISHMMO EDIT: frames encoded on job workers.
        /// <summary>
        /// True for the flush to encode every connection's frames on the job workers, one connection per job index, leaving
        /// the main thread only the sends (in the same order, with the same bytes). Off, the main thread encodes each
        /// connection's frames just before sending them, as before. Server only.
        /// </summary>
        /// <remarks>
        /// Encoding is plain byte work over each connection's own sorted entries and this tick's shared payloads, which
        /// nothing writes while the flush runs: the fan-outs are finished, and the main thread waits for the job. Each job
        /// index writes into its own <see cref="FrameEncoder"/>, made once and kept, so nothing is allocated per tick once
        /// the buffers have grown. Counters are summed on the main thread.
        /// </remarks>
        public static bool EncodeOnWorkers = false;

        /// <summary>Fewest connections with frames for the encoding to go to the workers; fewer are encoded here as before.</summary>
        public static int EncodeMinimumConnections = 8;

        /// <summary>Connections handed to a worker at a time.</summary>
        public static int EncodeBatchSize = 4;

        /// <summary>Flushes whose frames were encoded on the workers, and connections whose encoding threw (sent the old way).</summary>
        public static long EncodesOnWorkers, EncodeFaults;

        /// <summary>
        /// One connection's frames for this flush, encoded on a worker: every frame message back to back in
        /// <see cref="Output"/>, each ending at the matching place in <see cref="Ends"/>.
        /// </summary>
        internal sealed class FrameEncoder
        {
            /// <summary>The connection encoded; set on the main thread before the job.</summary>
            public NetworkConnection Connection;
            /// <summary>True when the fan-out has already sorted the connection's entries this flush.</summary>
            public bool Sorted;
            /// <summary>True when encoding threw: the connection is written the old way instead.</summary>
            public bool Failed;
            public readonly PooledWriter Body = new();
            public readonly PooledWriter Output = new();
            public int[] Ends = new int[4];
            public int Frames;

            /// <summary>Appends one frame message for <paramref name="body"/> (the same bytes Send writes).</summary>
            public void Append(PooledWriter body, int slotted)
            {
                WriteMessage(Output, body, slotted);
                if (Frames == Ends.Length)
                    Array.Resize(ref Ends, Ends.Length * 2);
                Ends[Frames++] = Output.Length;
            }

            /// <summary>Encodes the connection's entries (job worker).</summary>
            public void Encode()
            {
                Output.Clear();
                Frames = 0;
                Failed = false;
                try
                {
                    WriteFrames(Connection.FrameEntries, Body, null, null, Connection, null, this, Sorted);
                }
                catch (Exception)
                {
                    Failed = true;
                    Output.Clear();
                    Frames = 0;
                }
            }
        }

        /// <summary>Encoders by job index, made as needed and kept.</summary>
        private static FrameEncoder[] _encoders = new FrameEncoder[64];

        private struct EncodeJob : Unity.Jobs.IJobParallelFor
        {
            public void Execute(int index) => _encoders[index].Encode();
        }

        /// <summary>
        /// Lists the connections that get frames this flush (active, with entries), in <see cref="_connections"/> order, and
        /// encodes them on the workers. Returns how many were listed, or 0 when there are too few and the flush encodes them
        /// itself. Main thread.
        /// </summary>
        private static int EncodeFrames()
        {
            if (Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount <= 0)
                return 0;
            int count = 0;
            for (int c = 0; c < _connections.Count; c++)
            {
                NetworkConnection connection = _connections[c];
                if (connection.IsActive && connection.FrameEntries.Count > 0)
                    count++;
            }
            if (count == 0 || count < EncodeMinimumConnections)
                return 0;
            if (_encoders.Length < count)
                Array.Resize(ref _encoders, Math.Max(count, _encoders.Length * 2));
            int index = 0;
            for (int c = 0; c < _connections.Count; c++)
            {
                NetworkConnection connection = _connections[c];
                if (!connection.IsActive || connection.FrameEntries.Count == 0)
                    continue;
                FrameEncoder encoder = _encoders[index] ??= new FrameEncoder();
                encoder.Connection = connection;
                encoder.Sorted = connection.FrameSortedFlush == _flush;
                index++;
            }
            Unity.Jobs.IJobParallelForExtensions.Schedule(new EncodeJob(), count, Math.Max(1, EncodeBatchSize)).Complete();
            EncodesOnWorkers++;
            return count;
        }

        /// <summary>Sends one connection's encoded frames in order, counting them; one whose encoding threw is written here instead.</summary>
        private static void SendEncoded(FrameEncoder encoder, PooledWriter body, PooledWriter message, TransportManager transportManager)
        {
            NetworkConnection connection = encoder.Connection;
            encoder.Connection = null;
            if (encoder.Failed)
            {
                EncodeFaults++;
                WriteFrames(connection.FrameEntries, body, message, transportManager, connection, null, sorted: false);
                return;
            }
            byte[] output = encoder.Output.GetBuffer();
            int start = 0;
            for (int f = 0; f < encoder.Frames; f++)
            {
                int end = encoder.Ends[f];
                FramesWritten++;
                FrameBytesWritten += end - start;
                transportManager.SendToClient((byte)Channel.Unreliable, new ArraySegment<byte>(output, start, end - start), connection);
                start = end;
            }
        }

        /// <summary>
        /// Encodes the given connections' entries as the workers would and returns each connection's frame messages, then
        /// empties the entries: for tests, against <see cref="EncodeForTests(IList{ValueTuple{int, byte, int, byte[]}})"/>.
        /// </summary>
        internal static List<List<byte[]>> EncodeOnWorkersForTests(IList<NetworkConnection> connections, bool onWorkers)
        {
            WaitForFanOut();
            if (_encoders.Length < connections.Count)
                Array.Resize(ref _encoders, Math.Max(connections.Count, _encoders.Length * 2));
            for (int i = 0; i < connections.Count; i++)
            {
                FrameEncoder encoder = _encoders[i] ??= new FrameEncoder();
                encoder.Connection = connections[i];
                encoder.Sorted = false;
            }
            if (onWorkers)
            {
                Unity.Jobs.IJobParallelForExtensions.Schedule(new EncodeJob(), connections.Count, 1).Complete();
            }
            else
            {
                for (int i = 0; i < connections.Count; i++)
                    _encoders[i].Encode();
            }
            var result = new List<List<byte[]>>();
            for (int i = 0; i < connections.Count; i++)
            {
                FrameEncoder encoder = _encoders[i];
                var frames = new List<byte[]>();
                byte[] output = encoder.Output.GetBuffer();
                int start = 0;
                for (int f = 0; f < encoder.Frames; f++)
                {
                    int end = encoder.Ends[f];
                    byte[] frame = new byte[end - start];
                    Buffer.BlockCopy(output, start, frame, 0, frame.Length);
                    frames.Add(frame);
                    start = end;
                }
                result.Add(frames);
                encoder.Connection = null;
                connections[i].FrameEntries.Clear();
            }
            return result;
        }

        /// <summary>Puts updates in a connection's entries as a fan-out would, for <see cref="EncodeOnWorkersForTests"/>.</summary>
        internal static void AddEntryForTests(NetworkConnection connection, int objectId, byte componentIndex, int slot, byte[] payload)
        {
            connection.FrameEntries.Add(new() { ObjectId = objectId, ComponentIndex = componentIndex, Offset = AddPayload(new(payload)), Length = payload.Length, Slot = slot });
        }

        /// <summary>Forgets this tick's payloads after a test that queued some directly.</summary>
        internal static void ClearPayloadsForTests() => _payloadLength = 0;
        #endregion

        /// <summary>
        /// For tests: fans the queued updates out to <paramref name="connections"/> (on the job workers or the main thread)
        /// and returns each connection's entries as (object id, component index, slot, payload), in frame order. Ends the flush.
        /// What <see cref="BeginFanOut"/> handed out already is kept, as the flush keeps it.
        /// </summary>
        internal static List<List<(int ObjectId, byte ComponentIndex, int Slot, byte[] Payload)>> FanOutForTests(IList<NetworkConnection> connections, bool onWorkers)
        {
            WaitForFanOut();
            _fanCount = 0;
            foreach (NetworkConnection connection in connections)
            {
                if (_fanCount == _fanConnections.Length)
                {
                    Array.Resize(ref _fanConnections, _fanCount * 2);
                    Array.Resize(ref _fanQueued, _fanCount * 2);
                    Array.Resize(ref _fanBytes, _fanCount * 2);
                }
                if (connection.FrameListedFlush != _flush)
                {
                    connection.FrameListedFlush = _flush;
                    connection.FrameEntries.Clear();
                    _connections.Add(connection);
                }
                _fanConnections[_fanCount++] = connection;
            }
            if (_pendingCount > _fanFrom)
                RunFanOut(onWorkers);
            var result = new List<List<(int, byte, int, byte[])>>();
            foreach (NetworkConnection connection in connections)
            {
                var list = new List<(int, byte, int, byte[])>();
                foreach (Entry e in connection.FrameEntries)
                {
                    byte[] payload = new byte[e.Length];
                    Buffer.BlockCopy(_payloads, e.Offset, payload, 0, e.Length);
                    list.Add((e.ObjectId, e.ComponentIndex, e.Slot, payload));
                }
                connection.FrameEntries.Clear();
                result.Add(list);
            }
            EndFlush();
            return result;
        }
        #endregion

        /// <summary>The first NetworkTransform among the object's NetworkBehaviours, or null.</summary>
        internal static NetworkTransform FirstTransformOf(NetworkObject nob)
        {
            for (int i = 0; i < nob.NetworkBehaviours.Count; i++)
            {
                if (nob.NetworkBehaviours[i] is NetworkTransform networkTransform)
                    return networkTransform;
            }
            return null;
        }

        /// <summary>Drops anything queued; for a server that stops between a post tick and the flush.</summary>
        internal static void Clear()
        {
            WaitForFanOut();
            for (int c = 0; c < _connections.Count; c++)
                _connections[c].FrameEntries.Clear();
            EndFlush();
        }

        /// <summary>Reads a frame on a client: each update is handed to its NetworkTransform, which reads exactly its own bytes.</summary>
        internal static void Parse(PooledReader reader, ClientObjects objects) => Parse(reader, objects, null, null);

        /// <summary>For tests: <see cref="Parse(PooledReader, ClientObjects, Func{int, byte, ArraySegment{byte}, int}, Func{int, int})"/> without slots.</summary>
        internal static void Parse(PooledReader reader, ClientObjects objects, Func<int, byte, ArraySegment<byte>, int> testRead) => Parse(reader, objects, testRead, null);

        /// <summary>
        /// <see cref="Parse(PooledReader, ClientObjects)"/>, or with <paramref name="testRead"/> standing in for the
        /// NetworkTransforms: given an object id, component index and the rest of the frame, it returns how many bytes
        /// that update took, or 0 when the object is unknown. <paramref name="testSlotObject"/> names the object id a slot
        /// stands for in a test (or -1 when unknown).
        /// </summary>
        internal static void Parse(PooledReader reader, ClientObjects objects, Func<int, byte, ArraySegment<byte>, int> testRead, Func<int, int> testSlotObject)
        {
            int length = reader.ReadInt32();
            if (length < 0 || length > reader.Remaining)
            {
                reader.Skip(reader.Remaining);
                return;
            }
            int end = reader.Position + length;
            int slotted = length > 0 ? (int)reader.ReadUnsignedPackedWhole() : 0;
            int slot = 0;
            int objectId = 0;
            for (int index = 0; reader.Position < end; index++)
            {
                byte componentIndex;
                bool bySlot = index < slotted;
                if (bySlot)
                {
                    slot += (int)(uint)reader.ReadUnsignedPackedWhole();
                    componentIndex = FirstTransform;
                }
                else
                {
                    ulong header = reader.ReadUnsignedPackedWhole();
                    objectId += (int)(uint)(header >> 1);
                    componentIndex = (header & 1UL) != 0UL ? FirstTransform : reader.ReadUInt8Unpacked();
                }
                if (reader.Position >= end)
                    break;

                ArraySegment<byte> rest = new(reader.GetBuffer(), reader.Position, end - reader.Position);
                int read;
                if (testRead != null)
                {
                    int id = bySlot ? (testSlotObject != null ? testSlotObject(slot) : -1) : objectId;
                    read = id < 0 ? 0 : testRead(id, componentIndex, rest);
                }
                else
                {
                    NetworkTransform networkTransform = null;
                    if (bySlot)
                    {
                        _clientSlots.TryGetValue(slot, out networkTransform);
                    }
                    else if (objects.Spawned.TryGetValueIL2CPP(objectId, out NetworkObject nob) && nob != null)
                    {
                        if (componentIndex == FirstTransform)
                            networkTransform = FirstTransformOf(nob);
                        else if (componentIndex < nob.NetworkBehaviours.Count)
                            networkTransform = nob.NetworkBehaviours[componentIndex] as NetworkTransform;
                    }
                    // Not spawned here yet (its spawn is still in flight), or its slot freed: the rest of this frame cannot be read.
                    read = networkTransform == null ? 0 : networkTransform.ReadFramedObserversUpdate(rest);
                }
                if (read <= 0 || read > end - reader.Position)
                    break;
                reader.Skip(read);
            }
            if (reader.Position < end)
                reader.Skip(end - reader.Position);
        }
    }
}
