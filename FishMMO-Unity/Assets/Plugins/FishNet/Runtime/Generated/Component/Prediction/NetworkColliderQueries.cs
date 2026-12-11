using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace FishNet.Component.Prediction
{
    /// <summary>
    /// FISHMMO EDIT: the box overlaps of one walk of <see cref="NetworkColliderPostPhysicsList"/>, asked of physics together on
    /// the job workers. Each finds what <c>PhysicsScene.OverlapBox</c> finds for the same box.
    /// </summary>
    internal sealed class NetworkColliderQueries : IDisposable
    {
        /// <summary>Most hits read for one box. A box that fills it is asked again by its collider, which makes room for them all.</summary>
        public int MaximumHits { get; private set; } = 64;
        private const int HitsLimit = 1024;

        private NativeArray<OverlapBoxCommand> _commands;
        private NativeArray<ColliderHit> _hits;
        private int _count;

        /// <summary>Compares entity ids by value; a dictionary without a comparer looks one up behind a memory barrier every time.</summary>
        private sealed class EntityIdComparer : IEqualityComparer<EntityId>
        {
            public bool Equals(EntityId a, EntityId b) => a == b;
            public int GetHashCode(EntityId id) => id.GetHashCode();
        }

        /// <summary>The collider each entity id met so far belongs to: reading it from a hit is an engine call. Ids are never used again.</summary>
        private static readonly Dictionary<EntityId, Collider> _colliders = new(new EntityIdComparer());
        private const int CollidersLimit = 16384;

        public void Begin()
        {
            _count = 0;
            MaximumHits = Math.Max(MaximumHits, _wanted);
        }

        /// <summary>Adds a box; returns its number.</summary>
        public int Add(PhysicsScene scene, Vector3 center, Vector3 halfExtents, Quaternion rotation, int layerMask)
        {
            if (!_commands.IsCreated || _count == _commands.Length)
            {
                NativeArray<OverlapBoxCommand> grown = new(_commands.IsCreated ? _commands.Length * 2 : 32, Allocator.Persistent);
                if (_commands.IsCreated)
                {
                    NativeArray<OverlapBoxCommand>.Copy(_commands, grown, _count);
                    _commands.Dispose();
                }
                _commands = grown;
            }
            QueryParameters parameters = new(layerMask, hitMultipleFaces: false, QueryTriggerInteraction.UseGlobal, hitBackfaces: false);
            _commands[_count] = new(scene, center, halfExtents, rotation, parameters);
            return _count++;
        }

        /// <summary>Asks every box added since <see cref="Begin"/>.</summary>
        public void Run()
        {
            if (_count == 0)
                return;
            int needed = _count * MaximumHits;
            if (!_hits.IsCreated || _hits.Length < needed)
            {
                if (_hits.IsCreated)
                    _hits.Dispose();
                _hits = new(Math.Max(needed, 32 * MaximumHits), Allocator.Persistent);
            }
            OverlapBoxCommand.ScheduleBatch(_commands.GetSubArray(0, _count), _hits.GetSubArray(0, needed), 1, MaximumHits).Complete();
        }

        /// <summary>
        /// The colliders box <paramref name="query"/> found, written to <paramref name="buffer"/>; -1 when there may be more than
        /// were read, or more than fit it.
        /// </summary>
        public int Read(int query, Collider[] buffer)
        {
            int start = query * MaximumHits;
            int count = 0;
            for (; count < MaximumHits; count++)
            {
                ColliderHit hit = _hits[start + count];
                EntityId id = hit.entityId;
                if (id == EntityId.None)
                    break;
                if (count == buffer.Length)
                    return -1;
                if (!_colliders.TryGetValue(id, out Collider collider))
                {
                    collider = hit.collider;
                    if (_colliders.Count >= CollidersLimit)
                        _colliders.Clear();
                    _colliders[id] = collider;
                }
                buffer[count] = collider;
            }
            return count < MaximumHits ? count : -1;
        }

        /// <summary>
        /// The ids of the colliders box <paramref name="query"/> found, in the order found, copied to <paramref name="into"/> (grown
        /// to fit); -1 when the box may hold more than were read (as <see cref="Read"/> answers then). Reads no collider.
        /// </summary>
        public int CopyIds(int query, ref EntityId[] into)
        {
            int start = query * MaximumHits;
            int count = 0;
            for (; count < MaximumHits; count++)
            {
                EntityId id = _hits[start + count].entityId;
                if (id == EntityId.None)
                    break;
                if (into == null || count == into.Length)
                    Array.Resize(ref into, Math.Max(16, count * 2));
                into[count] = id;
            }
            return count < MaximumHits ? count : -1;
        }

        /// <summary>
        /// True when box <paramref name="query"/> found exactly the colliders of <paramref name="ids"/>, in that order, and
        /// nothing more (<see cref="CopyIds"/> would copy the same). Reads no collider.
        /// </summary>
        public bool SameIds(int query, EntityId[] ids, int count)
        {
            if (ids == null || count < 0 || count >= MaximumHits)
                return false;
            int start = query * MaximumHits;
            for (int i = 0; i < count; i++)
            {
                if (_hits[start + i].entityId != ids[i])
                    return false;
            }
            return _hits[start + count].entityId == EntityId.None;
        }

        /// <summary>A box held more than were read: more are read from the next walk on.</summary>
        public void ReadMore() => _wanted = Math.Min(HitsLimit, MaximumHits * 2);
        private int _wanted;

        public void Dispose()
        {
            if (_commands.IsCreated)
                _commands.Dispose();
            if (_hits.IsCreated)
                _hits.Dispose();
            _count = 0;
        }
    }
}
