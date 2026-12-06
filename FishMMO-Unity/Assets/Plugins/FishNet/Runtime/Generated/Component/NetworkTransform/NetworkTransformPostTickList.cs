using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using UnityEngine;

namespace FishNet.Component.Transforming
{
    /// <summary>
    /// FISHMMO EDIT: the observed NetworkTransforms of one TimeManager, run from a single OnPostTick subscription.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each NetworkTransform used to hold its own OnPostTick subscription. On a server-only peer a transform on its
    /// object's root does nothing while the object has no observers (see NetworkTransform._skipPostTickWhileUnobserved),
    /// yet a server with thousands of such objects still made one delegate call per object per tick, and every spawn
    /// or despawn copied the whole invocation list. Such a transform is on this list only while its object has
    /// observers instead: joining or leaving costs nothing per other member, and an unobserved object costs nothing per
    /// tick.
    /// </para>
    /// <para>
    /// Removal is constant time: a member stores its slot and the last member is moved into it. A member removed while
    /// the list is being walked leaves an empty slot (it is not called again that walk) and the list is compacted, in
    /// order, when the walk ends. A member added while the list is being walked is first called on the next walk, as a
    /// delegate subscribed during an event's invocation would be.
    /// </para>
    /// <para>
    /// Members run in the order they joined, except that a removal outside a walk moves the last member into the freed
    /// slot. Order does not matter to a NetworkTransform's post tick: each one moves and sends only its own transform,
    /// unreliable updates are sorted by object when the tick's frames are written, and a client applies each object's
    /// reliable updates to that object alone.
    /// </para>
    /// </remarks>
    public sealed class NetworkTransformPostTickList
    {
        /// <summary>
        /// Something run by a <see cref="NetworkTransformPostTickList"/>.
        /// </summary>
        public interface IMember
        {
            /// <summary>The member's index in the list it is on, or -1. Written only by the list.</summary>
            int PostTickListSlot { get; set; }

            /// <summary>Runs the member's post tick work.</summary>
            void InvokeListPostTick();
        }

        /// <summary>
        /// True when a transform uses a shared list rather than its own subscription: a server-only peer, a transform
        /// on its object's root, not client authoritative. Every other transform keeps its own subscription.
        /// </summary>
        /// <param name = "serverStarted">True if the server is started on this peer.</param>
        /// <param name = "clientStarted">True if a client is started on this peer.</param>
        /// <param name = "onObjectRoot">True if the transform is on its NetworkObject's own GameObject.</param>
        /// <param name = "clientAuthoritative">True if the transform is client authoritative.</param>
        public static bool AppliesTo(bool serverStarted, bool clientStarted, bool onObjectRoot, bool clientAuthoritative)
        {
            return serverStarted && !clientStarted && onObjectRoot && !clientAuthoritative;
        }

        /// <summary>
        /// True when a transform that uses a shared list should be on it: while its object has observers.
        /// </summary>
        public static bool ShouldBeMember(int observerCount) => observerCount > 0;

        /// <summary>Lists by the TimeManager they are subscribed to.</summary>
        private static readonly Dictionary<TimeManager, NetworkTransformPostTickList> _byTimeManager = new();

        /// <summary>Members, by slot. Below _slotCount a null entry is a member removed during the walk.</summary>
        private IMember[] _members = new IMember[16];
        /// <summary>Slots in use, including those emptied during a walk.</summary>
        private int _slotCount;
        /// <summary>Members on the list.</summary>
        private int _count;
        /// <summary>Walks in progress.</summary>
        private int _walkDepth;
        /// <summary>True if a member was removed during the walk, so its slot must be compacted afterwards.</summary>
        private bool _removedDuringWalk;
        /// <summary>The TimeManager this list is subscribed to, or null.</summary>
        private TimeManager _timeManager;
        /// <summary>The subscribed handler, kept so unsubscribing does not allocate.</summary>
        private Action _onPostTick;

        /// <summary>Members on the list.</summary>
        public int Count => _count;

        /// <summary>True while the list is subscribed to a TimeManager.</summary>
        public bool IsSubscribed => _timeManager is not null;

        /// <summary>
        /// Adds a member to the list for a TimeManager, creating and subscribing the list if there is none.
        /// </summary>
        /// <returns>The list the member is on, or null if there is no TimeManager.</returns>
        internal static NetworkTransformPostTickList Join(TimeManager timeManager, IMember member)
        {
            if (timeManager == null || member == null)
                return null;

            if (!_byTimeManager.TryGetValue(timeManager, out NetworkTransformPostTickList list))
            {
                list = new();
                list._timeManager = timeManager;
                list._onPostTick = list.Invoke;
                _byTimeManager[timeManager] = list;
                timeManager.OnPostTick += list._onPostTick;
            }

            list.Add(member);
            return list;
        }

        /// <summary>
        /// Forgets every list when the domain is not reloaded between play sessions. Lists of a TimeManager from an
        /// earlier session are not reused.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            _byTimeManager.Clear();
        }

        /// <summary>True if the member is on this list.</summary>
        public bool Contains(IMember member)
        {
            if (member == null)
                return false;

            int slot = member.PostTickListSlot;
            return slot >= 0 && slot < _slotCount && ReferenceEquals(_members[slot], member);
        }

        /// <summary>
        /// Adds a member at the end of the list.
        /// </summary>
        /// <returns>False if it was already on the list.</returns>
        public bool Add(IMember member)
        {
            if (member == null || Contains(member))
                return false;

            if (_slotCount == _members.Length)
                Array.Resize(ref _members, _members.Length * 2);

            _members[_slotCount] = member;
            member.PostTickListSlot = _slotCount;
            _slotCount++;
            _count++;
            return true;
        }

        /// <summary>
        /// Removes a member in constant time.
        /// </summary>
        /// <returns>False if it was not on the list.</returns>
        public bool Remove(IMember member)
        {
            if (!Contains(member))
                return false;

            int slot = member.PostTickListSlot;
            member.PostTickListSlot = -1;
            _count--;

            // During a walk slots must not move: the walk would skip the moved member or call it twice.
            if (_walkDepth > 0)
            {
                _members[slot] = null;
                _removedDuringWalk = true;
                return true;
            }

            int last = _slotCount - 1;
            if (slot != last)
            {
                IMember moved = _members[last];
                _members[slot] = moved;
                moved.PostTickListSlot = slot;
            }

            _members[last] = null;
            _slotCount = last;

            if (_count == 0)
                Unsubscribe();
            return true;
        }

        /// <summary>
        /// Runs every member's post tick, in slot order. Members added during the walk wait for the next one.
        /// </summary>
        public void Invoke()
        {
            int end = _slotCount;
            _walkDepth++;
            FishNet.Managing.Timing.TickPhaseClock.Stamp start = FishNet.Managing.Timing.TickPhaseClock.Now(); // FISHMMO EDIT
            try
            {
                for (int i = 0; i < end; i++)
                {
                    // Read each time: an Add during the walk may replace the array (keeping every slot).
                    IMember member = _members[i];
                    if (member != null)
                        member.InvokeListPostTick();
                }
            }
            finally
            {
                FishNet.Managing.Timing.TickPhaseClock.AddSpot(FishNet.Managing.Timing.TickPhaseClock.Spot.TransformSend, start); // FISHMMO EDIT
                _walkDepth--;
                if (_walkDepth == 0 && _removedDuringWalk)
                    Compact();
            }
        }

        /// <summary>
        /// Closes the slots emptied during a walk, keeping the order of the remaining members.
        /// </summary>
        private void Compact()
        {
            _removedDuringWalk = false;

            int write = 0;
            for (int read = 0; read < _slotCount; read++)
            {
                IMember member = _members[read];
                if (member == null)
                    continue;

                if (write != read)
                {
                    _members[write] = member;
                    member.PostTickListSlot = write;
                }

                write++;
            }

            for (int i = write; i < _slotCount; i++)
                _members[i] = null;
            _slotCount = write;

            if (_count == 0)
                Unsubscribe();
        }

        /// <summary>
        /// Called when the list has emptied: it leaves its TimeManager and the registry, so a stopped or destroyed
        /// TimeManager is not kept alive. The next member to join makes a new list.
        /// </summary>
        private void Unsubscribe()
        {
            TimeManager timeManager = _timeManager;
            if (timeManager is null)
                return;

            _timeManager = null;
            // Managed event and dictionary: both work even when the TimeManager's GameObject has been destroyed.
            timeManager.OnPostTick -= _onPostTick;
            if (_byTimeManager.TryGetValue(timeManager, out NetworkTransformPostTickList current) && ReferenceEquals(current, this))
                _byTimeManager.Remove(timeManager);
        }
    }
}
