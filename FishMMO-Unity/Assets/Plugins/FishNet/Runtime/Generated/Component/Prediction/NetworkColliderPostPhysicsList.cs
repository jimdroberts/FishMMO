using System;
using System.Collections.Generic;
using FishNet.Managing.Timing;
using UnityEngine;

namespace FishNet.Component.Prediction
{
    /// <summary>
    /// FISHMMO EDIT: the NetworkColliders of one TimeManager, run from a single OnPostPhysicsSimulation subscription.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each collider used to subscribe on its own. Every despawn's unsubscribe then built a delegate and copied the whole
    /// invocation list (Delegate.Remove), an allocation that grew with the number of colliders in the world.
    /// Joining and leaving this list allocate nothing once it has grown.
    /// </para>
    /// <para>
    /// Order is kept: members run in the order they joined, which is the order their subscriptions ran in, and they were
    /// the event's only subscribers. A member leaving outside a walk is removed in place; one leaving during the walk
    /// leaves an empty slot and is not called again that walk (an event's invocation would still have called it, on an
    /// object already stopping), and the list is compacted, in order, when the walk ends. A member joining during the
    /// walk is first called on the next walk, as a handler subscribed during an event's invocation would be.
    /// </para>
    /// </remarks>
    public sealed class NetworkColliderPostPhysicsList
    {
        /// <summary>Something run by a <see cref="NetworkColliderPostPhysicsList"/>: a NetworkCollider.</summary>
        public interface IMember
        {
            /// <summary>Runs the member's post-physics work.</summary>
            void InvokePostPhysicsSimulation(float delta);
        }

        /// <summary>Lists by the TimeManager they are subscribed to.</summary>
        private static readonly Dictionary<TimeManager, NetworkColliderPostPhysicsList> _byTimeManager = new();

        private static readonly Predicate<IMember> _isEmpty = member => member is null;

        private readonly List<IMember> _members = new();
        private int _walkDepth;
        private bool _removedDuringWalk;
        private TimeManager _timeManager;
        /// <summary>The subscribed handler, kept so unsubscribing does not allocate.</summary>
        private Action<float> _onPostPhysics;

        /// <summary>Members on the list, including slots emptied during a walk.</summary>
        internal int Count => _members.Count;

        /// <summary>
        /// Adds a collider to the list for a TimeManager, creating and subscribing the list if there is none.
        /// </summary>
        /// <returns>The list the collider is on, or null if there is no TimeManager.</returns>
        internal static NetworkColliderPostPhysicsList Join(TimeManager timeManager, IMember member)
        {
            if (timeManager == null || member == null)
                return null;

            if (!_byTimeManager.TryGetValue(timeManager, out NetworkColliderPostPhysicsList list))
            {
                list = new();
                list._timeManager = timeManager;
                list._onPostPhysics = list.Walk;
                _byTimeManager[timeManager] = list;
                timeManager.OnPostPhysicsSimulation += list._onPostPhysics;
            }

            list.Add(member);
            return list;
        }

        /// <summary>Adds a member at the end; adding one already on the list does nothing.</summary>
        internal void Add(IMember member)
        {
            if (member != null && !_members.Contains(member))
                _members.Add(member);
        }

        /// <summary>Removes a collider; leaving a list it is not on does nothing.</summary>
        internal void Leave(IMember member)
        {
            int index = _members.IndexOf(member);
            if (index < 0)
                return;

            if (_walkDepth > 0)
            {
                _members[index] = null;
                _removedDuringWalk = true;
            }
            else
            {
                _members.RemoveAt(index);
            }
        }

        private void Walk(float delta)
        {
            _walkDepth++;
            try
            {
                int count = _members.Count;
                for (int i = 0; i < count; i++)
                {
                    IMember member = _members[i];
                    if (member is not null)
                        member.InvokePostPhysicsSimulation(delta);
                }
            }
            finally
            {
                _walkDepth--;
                if (_walkDepth == 0 && _removedDuringWalk)
                {
                    _removedDuringWalk = false;
                    _members.RemoveAll(_isEmpty);
                }
            }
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
    }
}
