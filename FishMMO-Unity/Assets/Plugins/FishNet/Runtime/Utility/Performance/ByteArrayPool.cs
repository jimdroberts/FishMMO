using System;
using System.Collections.Generic;

namespace FishNet.Utility.Performance
{
    /// <summary>
    /// Retrieves and stores byte arrays using a pooling system.
    /// </summary>
    public static class ByteArrayPool
    {
        /// <summary>
        /// Stored byte arrays.
        /// </summary>
        private static Queue<byte[]> _byteArrays = new();
        /// <summary>
        /// Lock for _byteArrays. Transports may retrieve and store arrays from socket threads while the main thread also uses the pool.
        /// </summary>
        private static readonly object _lock = new();
        /// <summary>
        /// FISHMMO EDIT: smallest array handed out. One MTU, so every packet-sized request is served by any pooled array.
        /// </summary>
        private const int MINIMUM_POOLED_LENGTH = 1024;
        /// <summary>
        /// FISHMMO EDIT: arrays kept for reuse (was 300). A scene server queues a packet per connection per bundle each
        /// send, which passed 300 at about a hundred players, and every array over the cap was dropped and made again
        /// the next tick. At the minimum length this keeps up to about 2 MB.
        /// </summary>
        private const int MAXIMUM_POOLED_ARRAYS = 2048;

        /// <summary>
        /// Returns a byte array which will be of at lesat minimum length. The returned array must manually be stored.
        /// </summary>
        public static byte[] Retrieve(int minimumLength)
        {
            byte[] result = null;

            lock (_lock)
            {
                if (_byteArrays.Count > 0)
                    result = _byteArrays.Dequeue();
            }

            //FISHMMO EDIT: allocate exactly minimumLength rather than double it.
            //FISHMMO EDIT: but never below MINIMUM_POOLED_LENGTH — exact small arrays were resized (a new array) every time a larger packet drew them from this FIFO.
            int allocateLength = Math.Max(minimumLength, MINIMUM_POOLED_LENGTH);
            if (result == null)
                result = new byte[allocateLength];
            else if (result.Length < minimumLength)
                Array.Resize(ref result, allocateLength);

            return result;
        }

        /// <summary>
        /// Stores a byte array for re-use.
        /// </summary>
        public static void Store(byte[] buffer)
        {
            lock (_lock)
            {
                /* Holy cow that's a lot of buffered
                 * buffers. This wouldn't happen under normal
                 * circumstances but if the user is stress
                 * testing connections in one executable perhaps. */
                if (_byteArrays.Count > MAXIMUM_POOLED_ARRAYS)
                    return;
                _byteArrays.Enqueue(buffer);
            }
        }
    }
}