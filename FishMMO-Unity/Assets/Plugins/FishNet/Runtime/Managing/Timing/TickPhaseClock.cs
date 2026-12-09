using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace FishNet.Managing.Timing
{
    /// <summary>
    /// FISHMMO EDIT: main-thread time spent in each phase of the network tick, and in a few named spots inside them, summed
    /// until read. Off by default; a server turns it on to see where a tick's time goes per connection.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two clocks per phase. Wall time is what the tick took, waits included. Thread CPU time (Linux only, the thread's own
    /// CLOCK_THREAD_CPUTIME_ID) is what the main thread actually ran: on a busy machine a woken thread can sit in the run
    /// queue for a core, and every such wait lands in the wall time of whichever phase was waiting. With 20 bot clients on
    /// the same 12 cores the main thread ran 12.6% of a core but waited 25.8% in the run queue, so wall time alone tripled
    /// the apparent cost.
    /// </para>
    /// <para>
    /// Main thread only. A measured phase costs two wall reads and, on Linux, two CPU-clock reads; cheap enough to leave
    /// on in production. Phases do not overlap; spots sit inside phases and are reported beside them.
    /// </para>
    /// </remarks>
    public static class TickPhaseClock
    {
        /// <summary>The phases of <see cref="TimeManager"/>'s update, in the order they run.</summary>
        public enum Phase
        {
            /// <summary>TimeManager.OnUpdate subscribers (timed observer rebuilds among them), once per frame.</summary>
            Update,
            /// <summary>OnPreTick subscribers.</summary>
            PreTick,
            /// <summary>Reading and dispatching incoming data, once per frame.</summary>
            Read,
            /// <summary>PredictionManager.ReconcileToStates.</summary>
            Reconcile,
            /// <summary>OnTick subscribers: player input and prediction, NPC brains.</summary>
            Tick,
            /// <summary>OnPrePhysicsSimulation subscribers.</summary>
            PrePhysics,
            /// <summary>The physics step.</summary>
            Physics,
            /// <summary>OnPostPhysicsSimulation subscribers (colliders).</summary>
            PostPhysics,
            /// <summary>OnPostTick subscribers: lag-compensation recording, transforms.</summary>
            PostTick,
            /// <summary>PredictionManager.SendStateUpdate: reconciles written.</summary>
            SendStates,
            /// <summary>Movement frames flushed and outgoing data sent.</summary>
            Send,
            /// <summary>TimeManager.OnLateUpdate subscribers, once per frame.</summary>
            LateUpdate,
        }

        /// <summary>Named work inside the phases, timed where it runs.</summary>
        public enum Spot
        {
            /// <summary>Observer rebuilds (timed and on spawn).</summary>
            Observers,
            /// <summary>Movement frames written for observers.</summary>
            Frames,
            /// <summary>Lag-compensation recording.</summary>
            LagCompensation,
            /// <summary>Characters' prediction tick (input, movement, reconcile building).</summary>
            CharacterPrediction,
            /// <summary>Inside <see cref="CharacterPrediction"/>: the movement motor's steps (wall time only: per character).</summary>
            Motor,
            /// <summary>Inside the post tick: the observer streaming pass (visibility ranking).</summary>
            ObserverPass,
            /// <summary>Inside the post tick: the shared NetworkTransform list (each transform's change check and its sends to observers).</summary>
            TransformSend,
            /// <summary>Inside the post tick: distance LOD re-banding of observers.</summary>
            TransformLod,
            /// <summary>Inside <see cref="CharacterPrediction"/>: the rest of every character's tick after the batched motors.</summary>
            CharacterFinish,
            /// <summary>Outside the phases: work other threads handed to the main thread.</summary>
            MainThreadQueue,
            /// <summary>Outside the phases: getting a loaded scene ready for its first player.</summary>
            SceneOpening,
        }

        public const int PhaseCount = (int)Phase.LateUpdate + 1;
        public const int SpotCount = (int)Spot.SceneOpening + 1;

        /// <summary>True to measure. Off by default.</summary>
        public static bool Enabled;

        /// <summary>When a measured phase or spot began.</summary>
        public readonly struct Stamp
        {
            /// <summary><see cref="Stopwatch"/> timestamp, or 0 while the clock is off.</summary>
            public readonly long Wall;
            /// <summary>The thread's CPU time in nanoseconds, or 0 where it cannot be read.</summary>
            public readonly long Cpu;

            public Stamp(long wall, long cpu)
            {
                Wall = wall;
                Cpu = cpu;
            }
        }

        private static readonly long[] _phaseTicks = new long[PhaseCount];
        private static readonly long[] _phaseCpu = new long[PhaseCount];
        private static readonly long[] _spotTicks = new long[SpotCount];
        private static readonly long[] _spotCpu = new long[SpotCount];
        private static long _networkTicks;
        private static long _frames;
        private static long _tickStart;
        private static long _worstTick;

        #region Thread CPU clock (Linux)
        [StructLayout(LayoutKind.Sequential)]
        private struct Timespec
        {
            public long Seconds;
            public long Nanoseconds;
        }

        private const int ClockThreadCpuTimeId = 3;

        [DllImport("libc.so.6", EntryPoint = "clock_gettime")]
        private static extern int ClockGetTime(int clockId, out Timespec time);

        /// <summary>0 not tried yet, 1 readable, 2 not available here.</summary>
        private static int _cpuClock;

        /// <summary>True when thread CPU time can be read on this platform (tried once).</summary>
        public static bool CpuClockAvailable
        {
            get
            {
                if (_cpuClock == 0)
                {
                    _cpuClock = 2;
                    try
                    {
                        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && ClockGetTime(ClockThreadCpuTimeId, out _) == 0)
                            _cpuClock = 1;
                    }
                    catch (Exception)
                    {
                        _cpuClock = 2;
                    }
                }
                return _cpuClock == 1;
            }
        }

        /// <summary>The calling thread's CPU time in nanoseconds, or 0 where it cannot be read.</summary>
        public static long ThreadCpuNanoseconds()
        {
            if (!CpuClockAvailable || ClockGetTime(ClockThreadCpuTimeId, out Timespec time) != 0)
                return 0;
            return time.Seconds * 1_000_000_000L + time.Nanoseconds;
        }
        #endregion

        /// <summary>The stamp to pass to <see cref="AddPhase"/> or <see cref="AddSpot"/>; empty while off.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Stamp Now() => Enabled ? new Stamp(Stopwatch.GetTimestamp(), ThreadCpuNanoseconds()) : default;

        /// <summary>Adds the time since <paramref name="start"/> to <paramref name="phase"/>.</summary>
        public static void AddPhase(Phase phase, Stamp start)
        {
            if (start.Wall == 0)
                return;
            _phaseTicks[(int)phase] += Stopwatch.GetTimestamp() - start.Wall;
            if (start.Cpu != 0)
                _phaseCpu[(int)phase] += ThreadCpuNanoseconds() - start.Cpu;
        }

        /// <summary>Adds the time since <paramref name="start"/> to <paramref name="spot"/>.</summary>
        public static void AddSpot(Spot spot, Stamp start)
        {
            if (start.Wall == 0)
                return;
            _spotTicks[(int)spot] += Stopwatch.GetTimestamp() - start.Wall;
            if (start.Cpu != 0)
                _spotCpu[(int)spot] += ThreadCpuNanoseconds() - start.Cpu;
        }

        /// <summary>A wall-clock-only start for a spot timed per object (no thread CPU clock: that one is a system call); 0 while off.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long NowWall() => Enabled ? Stopwatch.GetTimestamp() : 0;

        /// <summary>Adds wall time since <paramref name="startWall"/> (<see cref="NowWall"/>) to <paramref name="spot"/>; its CPU column stays 0.</summary>
        public static void AddSpotWall(Spot spot, long startWall)
        {
            if (startWall == 0)
                return;
            _spotTicks[(int)spot] += Stopwatch.GetTimestamp() - startWall;
        }

        /// <summary>A network tick begins (before its pre-tick).</summary>
        internal static void BeginNetworkTick() => _tickStart = Enabled ? Stopwatch.GetTimestamp() : 0;

        /// <summary>A network tick ended (after its send): counts it and keeps the longest.</summary>
        internal static void EndNetworkTick()
        {
            if (_tickStart == 0)
                return;
            long spent = Stopwatch.GetTimestamp() - _tickStart;
            if (spent > _worstTick)
                _worstTick = spent;
            _networkTicks++;
            _tickStart = 0;
        }

        /// <summary>A frame's update ran.</summary>
        internal static void CountFrame()
        {
            if (!Enabled)
            {
                _frameStart = 0;
                return;
            }
            _frames++;
            if (SlowFrameMilliseconds > 0)
                WatchFrame(Stopwatch.GetTimestamp(), UnityEngine.Time.unscaledDeltaTime * 1000.0);
        }

        /// <summary>
        /// Frames this long or longer are handed to <see cref="OnSlowFrame"/>, in milliseconds; 0 watches none. A frame is timed
        /// from one update to the next, so everything the main thread did is in it, not only the phases; and as the engine times it,
        /// from the start of one frame to the next, whichever is longer: work before the update (a collection's slice) would
        /// otherwise split one long frame into two that look short.
        /// </summary>
        public static double SlowFrameMilliseconds;

        /// <summary>A slow frame ended. Raised on the main thread at the start of the next.</summary>
        public static event Action<SlowFrame> OnSlowFrame;

        /// <summary>One slow frame and what was measured inside it.</summary>
        public readonly struct SlowFrame
        {
            public readonly double Milliseconds;
            /// <summary>What the main thread ran in it, or -1 without the CPU clock: far less than the frame's length means it waited.</summary>
            public readonly double CpuMilliseconds;
            public readonly Window Window;
            /// <summary>Garbage collections that finished in it.</summary>
            public readonly int Collections;

            public SlowFrame(double milliseconds, double cpuMilliseconds, Window window, int collections)
            {
                Milliseconds = milliseconds;
                CpuMilliseconds = cpuMilliseconds;
                Window = window;
                Collections = collections;
            }
        }

        private static long _frameStart, _frameStartCpu, _frameStartTicks;
        private static int _frameStartCollections;
        private static bool _lastWasSlow;
        private static readonly long[] _frameStartPhases = new long[PhaseCount];
        private static readonly long[] _frameStartPhasesCpu = new long[PhaseCount];
        private static readonly long[] _frameStartSpots = new long[SpotCount];
        private static readonly long[] _frameStartSpotsCpu = new long[SpotCount];

        /// <summary>Ends the frame under watch and begins the next. Allocates only for a slow frame.</summary>
        /// <param name="now">The update's time stamp.</param>
        /// <param name="engineMilliseconds">How long the engine says the frame was; 0 goes by the stamps alone.</param>
        public static void WatchFrame(long now, double engineMilliseconds = 0)
        {
            long cpu = ThreadCpuNanoseconds();
            int collections = GC.CollectionCount(0);
            if (_frameStart != 0)
            {
                double took = (now - _frameStart) * 1000.0 / Stopwatch.Frequency;
                // A stall before the update shows in this frame by the stamps and in the next by the engine: told once.
                bool slow = took >= SlowFrameMilliseconds || (engineMilliseconds >= SlowFrameMilliseconds && !_lastWasSlow);
                _lastWasSlow = slow;
                took = Math.Max(took, engineMilliseconds);
                if (slow && OnSlowFrame != null)
                {
                    Snapshot from = new Snapshot(_frameStartPhases, _frameStartPhasesCpu, _frameStartSpots, _frameStartSpotsCpu, _frameStartTicks, _frames - 1);
                    Window window = Between(from, new Snapshot(_phaseTicks, _phaseCpu, _spotTicks, _spotCpu, _networkTicks, _frames));
                    double ran = cpu != 0 && _frameStartCpu != 0 ? (cpu - _frameStartCpu) / 1_000_000.0 : -1;
                    OnSlowFrame(new SlowFrame(took, ran, window, collections - _frameStartCollections));
                }
            }
            _frameStart = now;
            _frameStartCpu = cpu;
            _frameStartTicks = _networkTicks;
            _frameStartCollections = collections;
            Array.Copy(_phaseTicks, _frameStartPhases, PhaseCount);
            Array.Copy(_phaseCpu, _frameStartPhasesCpu, PhaseCount);
            Array.Copy(_spotTicks, _frameStartSpots, SpotCount);
            Array.Copy(_spotCpu, _frameStartSpotsCpu, SpotCount);
        }

        /// <summary>Running totals since the process started; two of them make a <see cref="Window"/>.</summary>
        public readonly struct Snapshot
        {
            internal readonly long[] Phases;
            internal readonly long[] PhasesCpu;
            internal readonly long[] Spots;
            internal readonly long[] SpotsCpu;
            internal readonly long NetworkTicks;
            internal readonly long Frames;

            internal Snapshot(long[] phases, long[] phasesCpu, long[] spots, long[] spotsCpu, long networkTicks, long frames)
            {
                Phases = phases;
                PhasesCpu = phasesCpu;
                Spots = spots;
                SpotsCpu = spotsCpu;
                NetworkTicks = networkTicks;
                Frames = frames;
            }

            /// <summary>True once taken (a default snapshot holds nothing).</summary>
            public bool IsTaken => Phases != null;
        }

        /// <summary>What was measured between two snapshots.</summary>
        public readonly struct Window
        {
            public readonly double[] PhaseMilliseconds;
            public readonly double[] SpotMilliseconds;
            /// <summary>Thread CPU time per phase, or null where the CPU clock is not available.</summary>
            public readonly double[] PhaseCpuMilliseconds;
            /// <summary>Thread CPU time per spot, or null where the CPU clock is not available.</summary>
            public readonly double[] SpotCpuMilliseconds;
            public readonly long NetworkTicks;
            public readonly long Frames;

            public Window(double[] phases, double[] spots, long networkTicks, long frames, double[] phasesCpu = null, double[] spotsCpu = null)
            {
                PhaseMilliseconds = phases;
                SpotMilliseconds = spots;
                PhaseCpuMilliseconds = phasesCpu;
                SpotCpuMilliseconds = spotsCpu;
                NetworkTicks = networkTicks;
                Frames = frames;
            }

            /// <summary>All phase wall time (spots sit inside phases and are not added again).</summary>
            public double TotalMilliseconds => Sum(PhaseMilliseconds);

            /// <summary>All phase CPU time, or 0 without the CPU clock.</summary>
            public double TotalCpuMilliseconds => Sum(PhaseCpuMilliseconds);

            private static double Sum(double[] values)
            {
                double total = 0;
                if (values != null)
                {
                    for (int i = 0; i < values.Length; i++)
                        total += values[i];
                }
                return total;
            }
        }

        /// <summary>The running totals now. Allocates four small arrays: call it per report, not per tick.</summary>
        public static Snapshot Capture()
        {
            return new Snapshot((long[])_phaseTicks.Clone(), (long[])_phaseCpu.Clone(), (long[])_spotTicks.Clone(), (long[])_spotCpu.Clone(), _networkTicks, _frames);
        }

        /// <summary>What was measured from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static Window Between(Snapshot from, Snapshot to)
        {
            double wallToMs = 1000.0 / Stopwatch.Frequency;
            const double cpuToMs = 1.0 / 1_000_000.0;
            double[] phases = Difference(from.IsTaken ? from.Phases : null, to.Phases, wallToMs);
            double[] spots = Difference(from.IsTaken ? from.Spots : null, to.Spots, wallToMs);
            double[] phasesCpu = CpuClockAvailable ? Difference(from.IsTaken ? from.PhasesCpu : null, to.PhasesCpu, cpuToMs) : null;
            double[] spotsCpu = CpuClockAvailable ? Difference(from.IsTaken ? from.SpotsCpu : null, to.SpotsCpu, cpuToMs) : null;
            return new Window(phases, spots, to.NetworkTicks - from.NetworkTicks, to.Frames - from.Frames, phasesCpu, spotsCpu);
        }

        private static double[] Difference(long[] from, long[] to, double scale)
        {
            var result = new double[to.Length];
            for (int i = 0; i < to.Length; i++)
                result[i] = (to[i] - (from != null ? from[i] : 0)) * scale;
            return result;
        }

        /// <summary>The longest single tick since the last call, in milliseconds, and starts over. One reader only (the minute report).</summary>
        public static double TakeWorstTickMilliseconds()
        {
            double worst = _worstTick * 1000.0 / Stopwatch.Frequency;
            _worstTick = 0;
            return worst;
        }
    }
}
