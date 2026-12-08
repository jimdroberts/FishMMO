using System.Collections.Generic;

namespace FishNet.Managing.Server
{
    /// <summary>
    /// FISHMMO EDIT: the ObjectIds free to use, oldest first, each at most once. Whether an Id is free is a flag lookup: a plain
    /// queue had to be searched whole, up to 65,534 Ids, for every object despawned, which froze the server when a scene unloaded
    /// or many players left at once.
    /// </summary>
    public sealed class AvailableObjectIds
    {
        private readonly Queue<int> _ids = new();
        private readonly bool[] _free = new bool[ushort.MaxValue + 1];

        /// <summary>Ids free to use.</summary>
        public int Count => _ids.Count;

        /// <summary>Adds an Id to the end; false when it is already free.</summary>
        public bool TryEnqueue(int id)
        {
            bool flagged = (uint)id < (uint)_free.Length;
            if (flagged ? _free[id] : _ids.Contains(id))
                return false;
            if (flagged)
                _free[id] = true;
            _ids.Enqueue(id);
            return true;
        }

        /// <summary>Takes the Id free the longest; false when none is.</summary>
        public bool TryDequeue(out int id)
        {
            if (!_ids.TryDequeue(out id))
                return false;
            if ((uint)id < (uint)_free.Length)
                _free[id] = false;
            return true;
        }

        public void Clear()
        {
            _ids.Clear();
            System.Array.Clear(_free, 0, _free.Length);
        }
    }
}
