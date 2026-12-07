using System;
using FishNet.Connection;
using FishNet.Serializing;
using Unity.Jobs;
using UnityEngine;

namespace FishNet.Object.Prediction
{
    /// <summary>
    /// FISHMMO EDIT: the server's reconciles for one tick, encoded on the job workers while the main thread goes on with the
    /// tick, and sent in the order they were made once every object has ticked.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Encoding is the larger part of sending a reconcile: the delta against what the owner acknowledged, and the decode of
    /// what was written, which later deltas are made from. Each touches only its own object's
    /// <see cref="ReconcileDeltaWriter{T}"/> and writer, and the value, whose arrays the game never changes once made
    /// (see <see cref="StartEvery"/>).
    /// </para>
    /// <para>
    /// Everything that decides whether and what to send stays on the main thread, where the reconcile is made. The bytes are
    /// the same as if each were written there. Only reconciles for the owner alone are held (no state forwarding).
    /// </para>
    /// </remarks>
    public static class ReconcileEncodeBatch
    {
        /// <summary>
        /// Above 0, reconciles are held and given to the workers this many at a time; 0 writes each where it is made. For a
        /// server whose reconcile data holds no array that is changed after it is handed over, and whose delta serializer
        /// uses nothing shared between objects.
        /// </summary>
        public static int StartEvery;

        /// <summary>Reconciles per job batch handed to a worker.</summary>
        public static int JobBatchSize = 4;

        /// <summary>Reconciles encoded on the workers, those dropped because their object stopped meanwhile, and those that threw.</summary>
        public static long Encoded { get; private set; }
        /// <inheritdoc cref="Encoded"/>
        public static long Dropped { get; private set; }
        /// <inheritdoc cref="Encoded"/>
        public static long Faults { get; private set; }

        /// <summary>One held reconcile. A class, kept and used again, so the list can grow while workers read it.</summary>
        private sealed class Entry
        {
            public NetworkBehaviour Behaviour;
            public IHeldReconcile Held;
            public PooledWriter Writer;
            public NetworkConnection Owner;
            public uint Hash;
            public uint Tick;
            public Exception Fault;
        }

        private static Entry[] _entries = new Entry[64];
        private static int _count;
        /// <summary>Entries before this one have been given to the workers.</summary>
        private static int _started;
        private static JobHandle[] _handles = new JobHandle[16];
        private static int _handleCount;
        private static bool _completing;

        /// <summary>Reconciles held now.</summary>
        internal static int Count => _count;

        /// <summary>Takes a reconcile its writer holds (main thread).</summary>
        internal static void Add(NetworkBehaviour behaviour, IHeldReconcile held, PooledWriter writer, NetworkConnection owner, uint hash, uint tick)
        {
            if (_count == _entries.Length)
                Array.Resize(ref _entries, _entries.Length * 2);
            Entry entry = _entries[_count] ??= new();
            entry.Behaviour = behaviour;
            entry.Held = held;
            entry.Writer = writer;
            entry.Owner = owner;
            entry.Hash = hash;
            entry.Tick = tick;
            entry.Fault = null;
            _count++;
            if (_count - _started >= StartEvery)
                Start();
        }

        private static void Start()
        {
            if (_handleCount == _handles.Length)
                Array.Resize(ref _handles, _handles.Length * 2);
            _handles[_handleCount++] = new EncodeJob { First = _started }.Schedule(_count - _started, Math.Max(1, JobBatchSize));
            JobHandle.ScheduleBatchedJobs();
            _started = _count;
        }

        /// <summary>
        /// Waits for every held reconcile and writes each to its owner's state, in the order they were made (main thread).
        /// Called before the states are sent, and by anything about to change what a worker reads.
        /// </summary>
        internal static void Complete()
        {
            if (_count == 0 || _completing)
                return;
            _completing = true;
            try
            {
                if (_started < _count)
                    Start();
                for (int i = 0; i < _handleCount; i++)
                {
                    _handles[i].Complete();
                    _handles[i] = default;
                }
                for (int i = 0; i < _count; i++)
                    Send(_entries[i]);
            }
            finally
            {
                _handleCount = 0;
                _started = 0;
                _count = 0;
                _completing = false;
            }
        }

        private static void Send(Entry entry)
        {
            entry.Held.ReleaseHeld();
            try
            {
                if (entry.Fault != null)
                {
                    // What it keeps of earlier writes may be half changed: the next one is written in full.
                    Faults++;
                    entry.Held.Reset();
                    Debug.LogException(entry.Fault);
                }
                else if (entry.Behaviour.Server_SendHeldReconcile(entry.Hash, entry.Held, entry.Writer, entry.Owner, entry.Tick))
                {
                    Encoded++;
                }
                else
                {
                    Dropped++;
                }
            }
            catch (Exception ex)
            {
                Faults++;
                Debug.LogException(ex);
            }
            entry.Writer.Store();
            entry.Behaviour = null;
            entry.Held = null;
            entry.Writer = null;
            entry.Owner = null;
            entry.Fault = null;
        }

        /// <summary>Encodes one held reconcile (a managed job: it reads the batch's list, which only grows while it runs).</summary>
        private struct EncodeJob : IJobParallelFor
        {
            /// <summary>Where this job's reconciles begin among the batch's.</summary>
            public int First;

            public void Execute(int index)
            {
                Entry entry = _entries[First + index];
                try
                {
                    entry.Held.EncodeHeld();
                }
                catch (Exception ex)
                {
                    entry.Fault = ex;
                }
            }
        }

        /// <summary>Forgets a batch left by an earlier play session when the domain is not reloaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBatch()
        {
            for (int i = 0; i < _handleCount; i++)
                _handles[i].Complete();
            _handleCount = 0;
            _started = 0;
            _count = 0;
            _completing = false;
            StartEvery = 0;
        }
    }
}
