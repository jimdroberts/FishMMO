using FishNet.Component.Observing;
using FishNet.Managing;
using UnityEngine;

namespace FishNet.Connection
{
    /// <summary>
    /// A container for a connected client used to perform actions on and gather information for the declared client.
    /// </summary>
    public partial class NetworkConnection
    {
        #region Internal.
        /// <summary>
        /// Current GridEntry this connection is in.
        /// </summary>
        internal GridEntry HashGridEntry = HashGrid.EmptyGridEntry;
        #endregion

        #region FISHMMO EDIT: NetworkTransform frame fan-out (NetworkTransformFrames).
        /// <summary>
        /// The objects this connection observes, each with this connection's frame state for it. Kept by
        /// NetworkObject.AddObserver, RemoveObserver and ClearObservers, so a connection's frame can be built from its own
        /// side: on a job worker, one connection per item, without walking every object's observers on the main thread.
        /// </summary>
        internal readonly System.Collections.Generic.Dictionary<FishNet.Object.NetworkObject, FishNet.Component.Transforming.NetworkTransformFrames.ObservedState> FrameObserved =
            new(FishNet.Component.Transforming.NetworkTransformFrames.ObjectReferenceComparer.Instance);
        /// <summary>
        /// The same states as <see cref="FrameObserved"/>, each holding its object and its index here: what the fan-out walks.
        /// Walking the dictionary built a key/value pair of two references per object, and under the incremental GC every
        /// reference written is a write barrier, contended across the job workers; a list read into locals writes none.
        /// </summary>
        internal readonly System.Collections.Generic.List<FishNet.Component.Transforming.NetworkTransformFrames.ObservedState> FrameObservedList = new();
        /// <summary>This tick's frame updates for this connection.</summary>
        internal readonly System.Collections.Generic.List<FishNet.Component.Transforming.NetworkTransformFrames.Entry> FrameEntries = new();
        /// <summary>The numbers this connection knows the objects it observes by; null until the first, and once reset.</summary>
        internal FishNet.Component.Transforming.NetworkTransformFrames.ConnectionSlots FrameSlots;
        /// <summary>The flush this connection was last listed for frames in (NetworkTransformFrames).</summary>
        internal uint FrameListedFlush;
        /// <summary>The flush whose fan-out sorted this connection's entries (NetworkTransformFrames).</summary>
        internal uint FrameSortedFlush;
        #endregion

        #region FISHMMO EDIT: dense observer slot.
        /// <summary>
        /// The game's table this connection holds an observer slot in (one table per scene instance), or null. Written only
        /// by the game's slot tables: state kept per observer lives in flat arrays indexed by <see cref="ObserverSlot"/>,
        /// where a dictionary keyed by client id cost a lookup per (object, observer) pair.
        /// </summary>
        public object ObserverSlotTable;
        /// <summary>This connection's dense index in <see cref="ObserverSlotTable"/>, or -1.</summary>
        public int ObserverSlot = -1;
        /// <summary>
        /// Unique to this holding of the slot: per-slot state stamped with another value was written for an earlier holder
        /// (or for this connection before it changed tables), and reads as empty.
        /// </summary>
        public uint ObserverSlotStamp;
        /// <summary>Called with a connection that holds a slot when it is reset for re-use, so the game frees the slot.</summary>
        public static System.Action<NetworkConnection> ObserverSlotReleased;
        /// <summary>
        /// The game's per-viewer lookups for this connection, cached so a check of one (object, viewer) pair does not look the
        /// viewer up again; the game validates it on read. Dropped when the connection is reset for re-use.
        /// </summary>
        public object ObserverViewerCache;
        #endregion

        #region Private.
        /// <summary>
        /// HashGrid for the NetworkManager on this connection.
        /// </summary>
        private HashGrid _hashGrid;
        /// <summary>
        /// Last unscaled time the HashGrid position was updated with this connections Objects.
        /// </summary>
        private float _nextHashGridUpdateTime;
        /// <summary>
        /// Current GridPosition this connection is in.
        /// </summary>
        private Vector2Int _hashGridPosition = HashGrid.UnsetGridPosition;
        #endregion

        /// <summary>
        /// Called when the FirstObject changes for this connection.
        /// </summary>
        private void Observers_FirstObjectChanged()
        {
            UpdateHashGridPositions(true);
        }

        /// <summary>
        /// Initializes this for use.
        /// </summary>
        private void Observers_Initialize(NetworkManager nm)
        {
            nm.TryGetInstance(out _hashGrid);
        }

        /// <summary>
        /// Updates the HashGridPosition value for FirstObject.
        /// </summary>
        internal void UpdateHashGridPositions(bool force)
        {
            if (_hashGrid is null || _hashGrid == null) // FISHMMO EDIT: a plain null first (no grid in use), per pair.
                return;

            float unscaledTime = FishNet.Managing.Server.ServerObjects.PassTime; // FISHMMO EDIT: read once for the timed pass, per pair.
            // Not enough time has passed to update.
            if (!force && unscaledTime < _nextHashGridUpdateTime)
                return;

            const float updateInterval = 1f;
            _nextHashGridUpdateTime = unscaledTime + updateInterval;

            if (FirstObject == null)
            {
                HashGridEntry = HashGrid.EmptyGridEntry;
                _hashGridPosition = HashGrid.UnsetGridPosition;
            }
            else
            {
                Vector2Int newPosition = _hashGrid.GetHashGridPosition(FirstObject);
                if (newPosition != _hashGridPosition)
                {
                    _hashGridPosition = newPosition;
                    HashGridEntry = _hashGrid.GetGridEntry(newPosition);
                }
            }
        }

        /// <summary>
        /// Resets values.
        /// </summary>
        private void Observers_Reset()
        {
            FishNet.Component.Transforming.NetworkTransformFrames.ForgetConnection(this); // FISHMMO EDIT: frame fan-out.
            // FISHMMO EDIT: dense observer slot. Freed before the connection is re-used for another client.
            if (ObserverSlotTable != null)
                ObserverSlotReleased?.Invoke(this);
            ObserverSlotTable = null;
            ObserverSlot = -1;
            ObserverSlotStamp = 0;
            ObserverViewerCache = null;
            _hashGrid = null;
            _hashGridPosition = HashGrid.UnsetGridPosition;
            _nextHashGridUpdateTime = 0f;
        }
    }
}