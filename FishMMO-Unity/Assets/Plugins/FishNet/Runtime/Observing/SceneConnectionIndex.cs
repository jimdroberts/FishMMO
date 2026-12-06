using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace FishNet.Observing
{
    /// <summary>
    /// FISHMMO EDIT: which connections are in which scene, kept as a list per scene so the timed observer pass can test an
    /// object only against the connections that can satisfy its SceneCondition, instead of against every connection on the
    /// server process.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The server keeps this a mirror of every server-side connection's <c>NetworkConnection.Scenes</c>: an entry is added
    /// and removed exactly where that set gains and loses a scene, and a connection's entries are dropped when it is reset.
    /// SceneCondition reads that set, so a connection is listed under a scene exactly when SceneCondition passes for it on an
    /// object in that scene.
    /// </para>
    /// <para>
    /// Connections are matched by reference, never by their own equality: a FishNet connection compares by ClientId, and the
    /// id is cleared while the connection is reset, which would otherwise strand its entries.
    /// </para>
    /// <para>
    /// Adding and removing are O(1) (a removal swaps the last connection into the freed slot, so a scene's list has no order).
    /// Nothing allocates once the pools have grown to the server's scene and connection counts.
    /// </para>
    /// </remarks>
    /// <typeparam name = "TScene">Scene key, such as the scene's raw handle.</typeparam>
    /// <typeparam name = "TConnection">Connection type.</typeparam>
    public sealed class SceneConnectionIndex<TScene, TConnection> where TScene : struct, IEquatable<TScene> where TConnection : class
    {
        /// <summary>
        /// Matches connections by reference.
        /// </summary>
        private sealed class ReferenceComparer : IEqualityComparer<TConnection>
        {
            public static readonly ReferenceComparer Instance = new();

            public bool Equals(TConnection x, TConnection y) => ReferenceEquals(x, y);

            public int GetHashCode(TConnection obj) => RuntimeHelpers.GetHashCode(obj);
        }

        /// <summary>
        /// Compares scenes as their own equality does. Passed in so the dictionary keeps it (see KeyEqualityComparers).
        /// </summary>
        private sealed class SceneComparer : IEqualityComparer<TScene>
        {
            public static readonly SceneComparer Instance = new();

            public bool Equals(TScene x, TScene y) => x.Equals(y);

            public int GetHashCode(TScene obj) => obj.GetHashCode();
        }

        /// <summary>
        /// Connections in one scene, and where each sits in the list.
        /// </summary>
        private sealed class Bucket
        {
            public readonly List<TConnection> Connections = new();
            public readonly Dictionary<TConnection, int> Positions = new(ReferenceComparer.Instance);
        }

        /// <summary>
        /// Returned for a scene nobody is in.
        /// </summary>
        private static readonly List<TConnection> _empty = new(0);

        /// <summary>
        /// Connections per scene. A scene with no connections has no entry.
        /// </summary>
        private readonly Dictionary<TScene, Bucket> _buckets = new(SceneComparer.Instance);
        /// <summary>
        /// Scenes per connection. A connection in no scene has no entry.
        /// </summary>
        private readonly Dictionary<TConnection, List<TScene>> _scenesByConnection = new(ReferenceComparer.Instance);
        /// <summary>
        /// Emptied buckets, kept for reuse.
        /// </summary>
        private readonly Stack<Bucket> _bucketPool = new();
        /// <summary>
        /// Emptied per-connection scene lists, kept for reuse.
        /// </summary>
        private readonly Stack<List<TScene>> _sceneListPool = new();

        /// <summary>
        /// Moves on whenever a connection is listed under a scene or taken off one. Never 0.
        /// </summary>
        public uint Version { get; private set; } = 1;

        private void NoteChanged()
        {
            if (++Version == 0)
                Version = 1;
        }

        /// <summary>
        /// Number of scenes with at least one connection.
        /// </summary>
        public int SceneCount => _buckets.Count;
        /// <summary>
        /// Number of connections in at least one scene.
        /// </summary>
        public int ConnectionCount => _scenesByConnection.Count;

        /// <summary>
        /// Lists connection under scene.
        /// </summary>
        /// <returns>True if added, false if it was already listed there.</returns>
        public bool Add(TScene scene, TConnection connection)
        {
            if (connection == null)
                return false;

            if (!_buckets.TryGetValue(scene, out Bucket bucket))
            {
                bucket = _bucketPool.Count > 0 ? _bucketPool.Pop() : new();
                _buckets.Add(scene, bucket);
            }
            else if (bucket.Positions.ContainsKey(connection))
            {
                return false;
            }

            bucket.Positions.Add(connection, bucket.Connections.Count);
            bucket.Connections.Add(connection);

            if (!_scenesByConnection.TryGetValue(connection, out List<TScene> scenes))
            {
                scenes = _sceneListPool.Count > 0 ? _sceneListPool.Pop() : new();
                _scenesByConnection.Add(connection, scenes);
            }

            scenes.Add(scene);
            NoteChanged();
            return true;
        }

        /// <summary>
        /// Removes connection from scene.
        /// </summary>
        /// <returns>True if removed, false if it was not listed there.</returns>
        public bool Remove(TScene scene, TConnection connection)
        {
            if (connection == null)
                return false;
            if (!RemoveFromBucket(scene, connection))
                return false;

            if (_scenesByConnection.TryGetValue(connection, out List<TScene> scenes))
            {
                scenes.Remove(scene);
                if (scenes.Count == 0)
                {
                    _scenesByConnection.Remove(connection);
                    _sceneListPool.Push(scenes);
                }
            }

            return true;
        }

        /// <summary>
        /// Removes connection from every scene.
        /// </summary>
        /// <returns>Number of scenes it was removed from.</returns>
        public int RemoveConnection(TConnection connection)
        {
            if (connection == null)
                return 0;
            if (!_scenesByConnection.TryGetValue(connection, out List<TScene> scenes))
                return 0;

            int removed = 0;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (RemoveFromBucket(scenes[i], connection))
                    removed++;
            }

            scenes.Clear();
            _scenesByConnection.Remove(connection);
            _sceneListPool.Push(scenes);
            return removed;
        }

        /// <summary>
        /// Removes every entry.
        /// </summary>
        public void Clear()
        {
            NoteChanged();
            foreach (Bucket bucket in _buckets.Values)
            {
                bucket.Connections.Clear();
                bucket.Positions.Clear();
                _bucketPool.Push(bucket);
            }

            _buckets.Clear();

            foreach (List<TScene> scenes in _scenesByConnection.Values)
            {
                scenes.Clear();
                _sceneListPool.Push(scenes);
            }

            _scenesByConnection.Clear();
        }

        /// <summary>
        /// True if connection is listed under scene.
        /// </summary>
        public bool Contains(TScene scene, TConnection connection)
        {
            if (connection == null)
                return false;

            return _buckets.TryGetValue(scene, out Bucket bucket) && bucket.Positions.ContainsKey(connection);
        }

        /// <summary>
        /// Number of connections in scene.
        /// </summary>
        public int CountIn(TScene scene) => _buckets.TryGetValue(scene, out Bucket bucket) ? bucket.Connections.Count : 0;

        /// <summary>
        /// Connections in scene, in no particular order. The list is live: copy it before running anything that may change
        /// scene membership while it is being walked.
        /// </summary>
        public IReadOnlyList<TConnection> GetConnections(TScene scene) => _buckets.TryGetValue(scene, out Bucket bucket) ? bucket.Connections : _empty;

        /// <summary>
        /// Appends the connections in scene to destination.
        /// </summary>
        /// <returns>Number appended.</returns>
        public int CopyTo(TScene scene, List<TConnection> destination)
        {
            if (!_buckets.TryGetValue(scene, out Bucket bucket))
                return 0;

            List<TConnection> connections = bucket.Connections;
            int count = connections.Count;
            for (int i = 0; i < count; i++)
                destination.Add(connections[i]);

            return count;
        }

        /// <summary>
        /// Removes connection from one scene's bucket only, returning the bucket to the pool once it is empty.
        /// </summary>
        private bool RemoveFromBucket(TScene scene, TConnection connection)
        {
            if (!_buckets.TryGetValue(scene, out Bucket bucket))
                return false;
            if (!bucket.Positions.TryGetValue(connection, out int position))
                return false;

            List<TConnection> connections = bucket.Connections;
            int last = connections.Count - 1;
            if (position != last)
            {
                TConnection moved = connections[last];
                connections[position] = moved;
                bucket.Positions[moved] = position;
            }

            NoteChanged();
            connections.RemoveAt(last);
            bucket.Positions.Remove(connection);

            if (connections.Count == 0)
            {
                _buckets.Remove(scene);
                _bucketPool.Push(bucket);
            }

            return true;
        }
    }
}
