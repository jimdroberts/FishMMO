using System;
using FishNet.Connection;

namespace FishNet.Observing
{
    /// <summary>
    /// FISHMMO EDIT: what an object's observer sets say about each connection, remembered by the connection's dense observer
    /// slot: whether it observes the object, and whether it has met the object's non-timed conditions.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The timed observer pass asked both sets about every connection in the object's scene, two hash lookups per
    /// (object, connection) pair, for answers that change when an object comes into or goes out of view. The sets stay the
    /// truth; this only remembers what they last answered.
    /// </para>
    /// <para>
    /// Every change to either set for a connection forgets its pair (<see cref="Forget"/>) and every clear forgets them all
    /// (<see cref="Clear"/>), so a remembered answer is always the set's. A record carries the stamp of the slot holding it
    /// was written for (<see cref="NetworkConnection.ObserverSlotStamp"/>): one written for a slot's earlier holder does not
    /// match, and the sets are asked. A connection without a slot is never remembered.
    /// </para>
    /// </remarks>
    public struct ObserverPairMemory
    {
        private const uint ADDED = 1u;
        private const uint NON_TIMED_MET = 2u;
        private const int FLAG_BITS = 2;

        /// <summary>Per slot: the holder's stamp above the two flags; 0 when nothing is remembered.</summary>
        private uint[] _records;

        /// <summary>Outputs what is remembered of a connection. False when the sets must be asked.</summary>
        public readonly bool TryRead(NetworkConnection connection, out bool added, out bool nonTimedMet)
        {
            uint[] records = _records;
            int slot = connection.ObserverSlot;
            if (records != null && (uint)slot < (uint)records.Length)
            {
                uint record = records[slot];
                // A stamp whose kept bits are all 0 is never written (see Remember), so an empty record matches nobody.
                if (record != 0u && record >> FLAG_BITS == Stamp(connection))
                {
                    added = (record & ADDED) != 0u;
                    nonTimedMet = (record & NON_TIMED_MET) != 0u;
                    return true;
                }
            }

            added = false;
            nonTimedMet = false;
            return false;
        }

        /// <summary>Remembers what the sets just answered for a connection.</summary>
        public void Remember(NetworkConnection connection, bool added, bool nonTimedMet)
        {
            int slot = connection.ObserverSlot;
            uint stamp = Stamp(connection);
            if (slot < 0 || stamp == 0u)
                return;

            if (_records == null)
                _records = new uint[Math.Max(16, RoundUp(slot + 1))];
            else if (slot >= _records.Length)
                Array.Resize(ref _records, RoundUp(slot + 1));

            _records[slot] = (stamp << FLAG_BITS) | (added ? ADDED : 0u) | (nonTimedMet ? NON_TIMED_MET : 0u);
        }

        /// <summary>One of the sets changed for a connection.</summary>
        public readonly void Forget(NetworkConnection connection)
        {
            uint[] records = _records;
            if (records == null || connection is null)
                return;
            int slot = connection.ObserverSlot;
            if ((uint)slot < (uint)records.Length)
                records[slot] = 0u;
        }

        /// <summary>One of the sets was cleared.</summary>
        public readonly void Clear()
        {
            if (_records != null)
                Array.Clear(_records, 0, _records.Length);
        }

        /// <summary>The bits of a connection's stamp a record keeps.</summary>
        private static uint Stamp(NetworkConnection connection) => connection.ObserverSlotStamp & (uint.MaxValue >> FLAG_BITS);

        private static int RoundUp(int needed)
        {
            int length = 16;
            while (length < needed)
                length *= 2;
            return length;
        }
    }
}
