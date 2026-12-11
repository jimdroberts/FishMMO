using FishNet.Managing;
using FishNet.Managing.Logging;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Serializing;
using FishNet.Transporting;
using FishNet.Utility.Performance;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishNet.Connection
{
    /// <summary>
    /// A byte buffer that automatically resizes.
    /// </summary>
    internal class ByteBuffer
    {
        /// <summary>
        /// How many more bytes may fit into the buffer.
        /// </summary>
        internal int Remaining => Size - Length;
        /// <summary>
        /// Buffer data.
        /// </summary>
        internal byte[] Data { get; private set; }
        /// <summary>
        /// How many bytes currently into Data. This will include the reserve.
        /// </summary>
        internal int Length { get; private set; }
        /// <summary>
        /// Size of the buffer. Data.Length may exceed this value as it uses a pooled array.
        /// </summary>
        internal int Size { get; private set; }
        /// <summary>
        /// True if data has been written.
        /// </summary>
        internal bool HasData { get; private set; }
        /// <summary>
        /// FISHMMO EDIT: the tick the data written last belongs to (the header's, or the latest tick marker's). A segment
        /// for another tick is preceded by a tick marker so the receiver reads it against its own tick.
        /// </summary>
        internal uint Tick { get; private set; }
        /// <summary>FISHMMO EDIT: bytes a tick marker takes: PacketId (2) + tick (4).</summary>
        internal const int TICK_MARKER_LENGTH = 6;
        /// <summary>
        /// Bytes to reserve when resetting.
        /// </summary>
        private int _reserve;
        /// <summary>
        /// FISHMMO EDIT: the data as the intermediate layer sends it, worked out ahead of the send on a worker, and its length;
        /// 0 when there is none (TransportManager.PrepareOutgoing). Anything written to the buffer discards it.
        /// </summary>
        private byte[] _prepared;
        private int _preparedLength;

        /// <summary>FISHMMO EDIT: has the layer work out what will be sent for the data as it stands. May run on a worker.</summary>
        internal void Prepare(IntermediateLayer layer)
        {
            byte[] prepared = _prepared;
            int length = layer.PrepareOutgoing(new(Data, 0, Length), ref prepared);
            _prepared = prepared;
            _preparedLength = length;
        }

        /// <summary>FISHMMO EDIT: what the layer worked out for this data, once; false when it did not.</summary>
        internal bool TakePrepared(out ArraySegment<byte> segment)
        {
            if (_preparedLength <= 0)
            {
                segment = default;
                return false;
            }
            segment = new(_prepared, 0, _preparedLength);
            _preparedLength = 0;
            return true;
        }

        internal ByteBuffer(int size, int reserve = 0)
        {
            Data = ByteArrayPool.Retrieve(size);
            Size = size;
            _reserve = reserve;
            Reset();
        }

        public void Dispose()
        {
            if (Data != null)
                ByteArrayPool.Store(Data);
            Data = null;
            Reset();
        }

        /// <summary>
        /// Resets instance without clearing Data.
        /// </summary>
        internal void Reset()
        {
            Length = _reserve;
            HasData = false;
            _preparedLength = 0; // FISHMMO EDIT
        }

        /// <summary>
        /// Copies segments without error checking, including tick for the first time data is added.
        /// </summary>
        /// <param name = "markTicks">FISHMMO EDIT: true to write a tick marker before data from a later tick than the buffer holds.</param>
        /// <param name = "segment"></param>
        internal void CopySegment(uint tick, bool markTicks, ArraySegment<byte> segment)
        {
            /* If data has not been written to buffer yet
             * then write tick to the start. */
            if (!HasData)
            {
                int pos = 0;
                Writer.WriteUInt32Unpacked(Data, tick, ref pos);
                Tick = tick;
            }
            // FISHMMO EDIT: a segment of a later tick is preceded by a tick marker (PacketId.TickMarker).
            else if (markTicks && tick != Tick)
            {
                ushort marker = (ushort)PacketId.TickMarker;
                Data[Length] = (byte)marker;
                Data[Length + 1] = (byte)(marker >> 8);
                int pos = Length + 2;
                Writer.WriteUInt32Unpacked(Data, tick, ref pos);
                Length += TICK_MARKER_LENGTH;
                Tick = tick;
            }

            Buffer.BlockCopy(segment.Array, segment.Offset, Data, Length, segment.Count);
            Length += segment.Count;
            HasData = true;
            _preparedLength = 0; // FISHMMO EDIT
        }

        /// <summary>
        /// Copies segments without error checking.
        /// </summary>
        /// <param name = "segment"></param>
        internal void CopySegment(ArraySegment<byte> segment)
        {
            Buffer.BlockCopy(segment.Array, segment.Offset, Data, Length, segment.Count);
            Length += segment.Count;
            HasData = true;
            _preparedLength = 0; // FISHMMO EDIT
        }
    }

    internal class PacketBundle
    {
        /// <summary>
        /// True if data has been written.
        /// </summary>
        internal bool HasData => _first.HasData || (!_isSendLastBundle && _sendLastBundle.HasData);
        /// <summary>
        /// All buffers written. Collection is not cleared when reset but rather the index in which to write is.
        /// </summary>
        private List<ByteBuffer> _buffers = new();
        /// <summary>
        /// Buffer which is being written to.
        /// </summary>
        private int _bufferIndex;
        /// <summary>
        /// FISHMMO EDIT: the first buffer, and the one at _bufferIndex, held beside the list: every message to every client
        /// starts with them, and going through the list for them was most of what writing one cost.
        /// </summary>
        private ByteBuffer _first, _writing;
        /// <summary>
        /// Maximum size packet the transport can handle.
        /// </summary>
        private int _maximumTransportUnit;
        /// <summary>
        /// Number of buffers written to. Will return 0 if nothing has been written.
        /// </summary>
        public int WrittenBuffers => !HasData ? 0 : _bufferIndex + 1;
        /// <summary>
        /// Number of bytes to reserve at the beginning of each buffer.
        /// </summary>
        private int _reserve;
        /// <summary>
        /// NetworkManager this is for.
        /// </summary>
        private NetworkManager _networkManager;
        /// <summary>
        /// Packet bundle to use for last enqueued data.
        /// </summary>
        private PacketBundle _sendLastBundle;
        /// <summary>
        /// True if being used as an sendLast bundle.
        /// </summary>
        private bool _isSendLastBundle;
        /// <summary>
        /// FISHMMO EDIT: true if this bundle holds data sent by the server, false if sent by the client.
        /// </summary>
        private bool _asServer;

        internal PacketBundle(NetworkManager manager, int mtu, bool asServer, int reserve = 0, DataOrderType orderType = DataOrderType.Default)
        {
            _isSendLastBundle = orderType == DataOrderType.Last;
            // If this is not the send last packetBundle then make a new one.
            if (!_isSendLastBundle)
                _sendLastBundle = new(manager, mtu, asServer, reserve, DataOrderType.Last);

            _networkManager = manager;
            _asServer = asServer;
            _maximumTransportUnit = mtu;
            /* Allow bytes for the tick.
             * Modify reserve after making sendLast bundle
             * so that the wrong reserve is not passed into
             * the sendLast bundle. */
            reserve += TransportManager.UNPACKED_TICK_LENGTH;
            _reserve = reserve;
            // Add buffer requires the right reserve so call after setting.
            _first = AddBuffer();

            Reset(false);
        }

        public void Dispose()
        {
            for (int i = 0; i < _buffers.Count; i++)
                _buffers[i].Dispose();

            _sendLastBundle?.Dispose();
        }

        /// <summary>
        /// Adds a buffer using current settings.
        /// </summary>
        private ByteBuffer AddBuffer()
        {
            ByteBuffer ba = new(_maximumTransportUnit, _reserve);
            _buffers.Add(ba);
            return ba;
        }

        /// <summary>
        /// Resets using current settings.
        /// </summary>
        internal void Reset(bool resetSendLast)
        {
            _bufferIndex = 0;
            _writing = _first;

            for (int i = 0; i < _buffers.Count; i++)
                _buffers[i].Reset();

            if (resetSendLast)
                _sendLastBundle.Reset(false);
        }

        /// <summary>
        /// Writes a segment to this packet bundle using the current WriteIndex.
        /// </summary>
        /// <param name = "forceNewBuffer">True to force data into a new buffer.</param>
        /// <returns>FISHMMO EDIT: false when the segment could not be written (it is dropped, and logged).</returns>
        internal bool Write(ArraySegment<byte> segment, bool forceNewBuffer = false, DataOrderType orderType = DataOrderType.Default)
        {
            /* If not the send last bundle and to send data last
             * then send using the send last bundle. */
            if (!_isSendLastBundle && orderType == DataOrderType.Last)
            {
                return _sendLastBundle.Write(segment, forceNewBuffer, orderType);
            }

            // Nothing to be written.
            if (segment.Count == 0)
                return true;

            /* If the segment count is larger than the mtu then
             * something went wrong. Nothing should call this method
             * directly except the TransportManager, which will automatically
             * split packets that exceed MTU into reliable ordered. */
            if (segment.Count > _maximumTransportUnit - _reserve)
            {
                _networkManager.LogError($"Segment is length of {segment.Count} while the maximum is {_maximumTransportUnit - _reserve}. Packet was not split properly and will not be sent.");
                return false;
            }

            /* A buffer is added during initialization, so one
             * will always be present. */
            ByteBuffer ba = _writing;
            uint tick = _networkManager.TimeManager.LocalTick;
            /* FISHMMO EDIT: buffers only span several ticks when outgoing data is flushed less often than every tick. Only
             * then is the tick marked, so a send interval of 1 writes exactly what FishNet does. */
            bool markTicks = _networkManager.TransportManager.GetSendInterval(_asServer) > 1 ||
                             (_asServer && _networkManager.TransportManager.ConnectionSendIntervalsUsed);

            //True if nothing has been written to the buffer.
            bool isBufferEmpty = ba.Length == _reserve;

            /* If nothing has been written yet there
             * is no reason to force a new buffer. */
            if (isBufferEmpty)
            {
                forceNewBuffer = false;
            }
            else
            {
                if (!forceNewBuffer)
                {
                    // FISHMMO EDIT: room for a tick marker too when this segment belongs to a later tick than the buffer's.
                    int markerLength = markTicks && ba.Tick != tick ? ByteBuffer.TICK_MARKER_LENGTH : 0;
                    bool canBufferHoldSegmentCount = segment.Count + markerLength <= ba.Remaining;

                    if (!canBufferHoldSegmentCount)
                        forceNewBuffer = true;
                }
            }

            if (forceNewBuffer)
            {
                _bufferIndex++;

                // If need to make a new buffer then do so.
                if (_buffers.Count <= _bufferIndex)
                {
                    ba = AddBuffer();
                }
                else
                {
                    ba = _buffers[_bufferIndex];
                    ba.Reset();
                }
                _writing = ba;
            }

            /* FISHMMO EDIT: the exact fit, checked before the copy. An empty buffer was never checked: it holds MTU bytes less
             * its reserve (tick header, transport header), so a segment between that and the MTU overflowed it and
             * BlockCopy threw out of TimeManager.OnUpdate, which then never reached the tick (a whole scene server froze).
             * The segment is dropped and the caller told, rather than the server stopping. */
            int needed = segment.Count + (ba.HasData && markTicks && ba.Tick != tick ? ByteBuffer.TICK_MARKER_LENGTH : 0);
            if (needed > ba.Remaining)
            {
                _networkManager.LogError($"Segment of {segment.Count} bytes does not fit a buffer of {ba.Size} with {ba.Remaining} free (reserve {_reserve}, MTU {_maximumTransportUnit}); it is dropped.");
                return false;
            }
            ba.CopySegment(tick, markTicks, segment);
            return true;
        }

        /// <summary>
        /// Returns the packetBundle for send last.
        /// </summary>
        /// <returns></returns>
        internal PacketBundle GetSendLastBundle() => _sendLastBundle;

        /// <summary>FISHMMO EDIT: has the layer work out every written buffer ahead of the send, the send-last ones too. May run on a worker.</summary>
        internal void Prepare(IntermediateLayer layer)
        {
            int written = WrittenBuffers;
            for (int i = 0; i < written && i < _buffers.Count; i++)
            {
                if (_buffers[i].HasData)
                    _buffers[i].Prepare(layer);
            }
            _sendLastBundle?.Prepare(layer);
        }

        /// <summary>
        /// Gets a buffer for the specified index. Returns true and outputs the buffer if it was successfully found.
        /// </summary>
        /// <param name = "index">Index of the buffer to retrieve.</param>
        /// <param name = "bb">Buffer retrieved from the list. Null if the specified buffer was not found.</param>
        internal bool GetBuffer(int index, out ByteBuffer bb)
        {
            bb = null;

            if (index >= _buffers.Count || index < 0)
            {
                _networkManager.LogError($"Index of {index} is out of bounds. There are {_buffers.Count} available.");
                return false;
            }
            if (index > _bufferIndex)
            {
                _networkManager.LogError($"Index of {index} exceeds the number of written buffers. There are {WrittenBuffers} written buffers.");
                return false;
            }

            bb = _buffers[index];
            return bb.HasData;
        }

        /// <summary>
        /// Returns a PacketBundle for a channel. ResetPackets must be called afterwards.
        /// </summary>
        /// <param name = "channel"></param>
        /// <returns>True if PacketBundle is valid on the index and contains data.</returns>
        internal static bool GetPacketBundle(int channel, List<PacketBundle> bundles, out PacketBundle mtuBuffer)
        {
            // Out of bounds.
            if (channel >= bundles.Count)
            {
                mtuBuffer = null;
                return false;
            }

            mtuBuffer = bundles[channel];
            return mtuBuffer.HasData;
        }
    }
}