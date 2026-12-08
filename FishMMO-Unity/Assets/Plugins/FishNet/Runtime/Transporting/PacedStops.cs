using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace FishNet.Transporting
{
    /// <summary>
    /// FISHMMO EDIT: closed connections a transport has yet to tell the server about, told a few milliseconds' worth at a time.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The server walks every spawned object for each connection that stops, then saves and despawns its character. When many
    /// connections close at once (a network outage) that ran in one frame, and every player still connected waited for it.
    /// </para>
    /// <para>
    /// The transport drops what it holds for a connection before adding it here, so nothing is sent to or read from it while it
    /// waits. Main thread only.
    /// </para>
    /// </remarks>
    public sealed class PacedStops
    {
        /// <summary>Milliseconds of stops raised in one pass. At least one is raised, whatever it takes.</summary>
        public const double BudgetMilliseconds = 3d;

        private readonly Queue<RemoteConnectionStateArgs> _waiting = new();
        private readonly Func<double> _milliseconds;

        /// <summary>Connections still to be raised.</summary>
        public int Count => _waiting.Count;

        public PacedStops() : this(null) { }

        /// <param name = "milliseconds">The clock the budget is measured on; null for the real one.</param>
        public PacedStops(Func<double> milliseconds) => _milliseconds = milliseconds ?? RealMilliseconds;

        private static double RealMilliseconds() => Stopwatch.GetTimestamp() * 1000d / Stopwatch.Frequency;

        public void Add(int connectionId, int transportIndex) =>
            _waiting.Enqueue(new(RemoteConnectionState.Stopped, connectionId, transportIndex));

        /// <summary>Raises stops in the order they came until <see cref = "BudgetMilliseconds"/> has passed.</summary>
        public void Raise(Transport transport)
        {
            if (_waiting.Count == 0)
                return;

            double end = _milliseconds() + BudgetMilliseconds;
            do
                RaiseNext(transport);
            while (_waiting.Count > 0 && _milliseconds() < end);
        }

        /// <summary>Raises every stop now, for a transport that is shutting down.</summary>
        public void RaiseAll(Transport transport)
        {
            while (_waiting.Count > 0)
                RaiseNext(transport);
        }

        private void RaiseNext(Transport transport)
        {
            // Off the queue first: a handler that throws must not be handed the same connection again.
            RemoteConnectionStateArgs args = _waiting.Dequeue();
            try
            {
                transport.HandleRemoteConnectionState(args);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
            }
        }
    }
}
