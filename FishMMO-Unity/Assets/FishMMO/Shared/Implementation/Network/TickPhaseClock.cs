using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Nucleus.Managers.NetworkLoop;

namespace FishMMO.Shared
{
	/// <summary>
	/// Main-thread time spent in each step of the network loop, and in a few named spots inside them, summed until read.
	/// Off by default; a server turns it on to see where a tick's time goes per connection.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The clock stamps from one loop callback registered on every step (<see cref="Register"/>): a phase runs from its
	/// step's stamp to the next step's, so it holds whatever runs between the two stamps, the work the network loop does
	/// around a step's callbacks included (see each <see cref="Phase"/>). The meter registers the clock as the server
	/// starts, ahead of the game's own step callbacks; a callback on the same step that runs before the clock's stamp
	/// lands in the phase before. In Unity the variable update's phase runs on to the loop's LateUpdate, so every other
	/// script's Update is in it.
	/// </para>
	/// <para>
	/// LateVariableUpdate closes a frame's measured span: its own callbacks and everything after it until the next frame
	/// are not timed. That is every script's LateUpdate, the server's behaviours among them; what they do that matters
	/// is timed as spots outside the phases (<see cref="Spot.MainThreadQueue"/>, <see cref="Spot.SceneOpening"/>).
	/// </para>
	/// <para>
	/// Two clocks per phase. Wall time is what the tick took, waits included. Thread CPU time (Linux only, the thread's own
	/// CLOCK_THREAD_CPUTIME_ID) is what the main thread actually ran: on a busy machine a woken thread can sit in the run
	/// queue for a core, and every such wait lands in the wall time of whichever phase was waiting. With 20 bot clients on
	/// the same 12 cores the main thread ran 12.6% of a core but waited 25.8% in the run queue, so wall time alone tripled
	/// the apparent cost.
	/// </para>
	/// <para>
	/// Main thread only. A stamp costs one wall read and, on Linux, one CPU-clock read; cheap enough to leave on in
	/// production. Phases do not overlap; spots sit inside phases and are reported beside them.
	/// </para>
	/// </remarks>
	public static class TickPhaseClock
	{
		/// <summary>
		/// The phases of the network loop, one per step it stamps, in the order they run. Each runs from its step's stamp to
		/// the next one, so it also holds what the loop does after that step's callbacks and before the next step's.
		/// </summary>
		public enum Phase
		{
			/// <summary>Once per frame: the step's callbacks and the received messages dispatched (incoming data is read before the stamp).</summary>
			EarlyVariableUpdate,
			/// <summary>The tick's first step: the pre-tick callbacks, then the received state applied and the remote calls dispatched.</summary>
			EarlyStateUpdate,
			/// <summary>Callbacks reacting to the state applied this tick.</summary>
			LateStateUpdate,
			/// <summary>Corrections restored and replayed.</summary>
			Reconcile,
			/// <summary>The systems' fixed updates: NPC brains, the batched character steps. Twice on a catch-up frame.</summary>
			EarlyFixedUpdate,
			/// <summary>The physics step and the late fixed updates: colliders, platforms. Twice on a catch-up frame.</summary>
			LateFixedUpdate,
			/// <summary>Once per frame: variable update callbacks and, in Unity, every other script's Update.</summary>
			VariableUpdate,
			/// <summary>The last state writes of the tick, then the changed state serialized (transforms included).</summary>
			EarlySerialize,
			/// <summary>After the state is serialized: lag-compensation recording, the observer streaming pass, then the tick's sends.</summary>
			LateSerialize,
			/// <summary>The tick's last step: its callbacks, then the tick advanced.</summary>
			TickAdvance,
		}

		/// <summary>Named work inside the phases, timed where it runs.</summary>
		/// <remarks>
		/// Only work FishMMO runs itself is a spot. Interest (who observes what) and transform serialization are the network
		/// loop's own work and are counted in the phase they run in.
		/// </remarks>
		public enum Spot
		{
			/// <summary>Inside LateSerialize: lag-compensation recording.</summary>
			LagCompensation,
			/// <summary>Inside the fixed updates: characters' prediction tick (input, movement, reconcile building).</summary>
			CharacterPrediction,
			/// <summary>Inside <see cref="CharacterPrediction"/>: the movement motor's steps (wall time only: per character).</summary>
			Motor,
			/// <summary>Inside LateSerialize: the observer streaming pass (visibility ranking).</summary>
			ObserverPass,
			/// <summary>Inside <see cref="CharacterPrediction"/>: the rest of every character's tick after the batched motors.</summary>
			CharacterFinish,
			/// <summary>Outside the phases: work other threads handed to the main thread.</summary>
			MainThreadQueue,
			/// <summary>Outside the phases: getting a loaded scene ready for its first player.</summary>
			SceneOpening,
		}

		public const int PhaseCount = (int)Phase.TickAdvance + 1;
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

		#region Loop stamps
		/// <summary>The loop whose steps are stamped, or null.</summary>
		private static NetworkLoopManager _networkLoopManager;

		/// <summary>The callback stamping <see cref="_networkLoopManager"/>'s steps.</summary>
		private static readonly PhaseStamps _phaseStamps = new PhaseStamps();

		/// <summary>The phase the last stamp opened, or -1 when none is open (between frames, or while off).</summary>
		private static int _openPhase = -1;
		private static Stamp _openStart;

		/// <summary>True between a tick's last step and the next stamp, which ends the tick.</summary>
		private static bool _tickEnding;

		/// <summary>
		/// Stamps <paramref name="networkLoopManager"/>'s steps from now on. One loop at a time: a second replaces the first.
		/// Measures nothing until <see cref="Enabled"/> is set.
		/// </summary>
		public static void Register(NetworkLoopManager networkLoopManager)
		{
			if (networkLoopManager == null || ReferenceEquals(networkLoopManager, _networkLoopManager))
			{
				return;
			}
			if (_networkLoopManager != null)
			{
				_networkLoopManager.UnregisterNetworkLoopStepCallbacks(_phaseStamps);
			}
			_networkLoopManager = networkLoopManager;
			_openPhase = -1;
			_tickStart = 0;
			_tickEnding = false;
			networkLoopManager.RegisterNetworkLoopStepCallbacks(_phaseStamps);
		}

		/// <summary>Stops stamping <paramref name="networkLoopManager"/>'s steps, when they are the ones stamped.</summary>
		public static void Unregister(NetworkLoopManager networkLoopManager)
		{
			if (networkLoopManager == null || !ReferenceEquals(networkLoopManager, _networkLoopManager))
			{
				return;
			}
			networkLoopManager.UnregisterNetworkLoopStepCallbacks(_phaseStamps);
			_networkLoopManager = null;
			_openPhase = -1;
			_tickStart = 0;
			_tickEnding = false;
		}

		/// <summary>Closes the open phase and opens <paramref name="networkLoopStep"/>'s.</summary>
		private static void StampStep(NetworkLoopSteps networkLoopStep)
		{
			if (!Enabled)
			{
				_openPhase = -1;
				_tickStart = 0;
				_tickEnding = false;
				_frameStart = 0;
				return;
			}
			long now = Stopwatch.GetTimestamp();
			long cpu = ThreadCpuNanoseconds();

			// A frame's first step: whatever was left open (a late step that never ran) spans the gap between frames, which is not loop time.
			if (networkLoopStep == NetworkLoopSteps.EarlyVariableUpdate)
			{
				_openPhase = -1;
			}
			if (_openPhase >= 0)
			{
				_phaseTicks[_openPhase] += now - _openStart.Wall;
				if (cpu != 0 && _openStart.Cpu != 0)
				{
					_phaseCpu[_openPhase] += cpu - _openStart.Cpu;
				}
			}
			if (_tickEnding)
			{
				EndNetworkTick(now);
			}

			switch (networkLoopStep)
			{
				case NetworkLoopSteps.EarlyVariableUpdate:
					CountFrame(now);
					_openPhase = (int)Phase.EarlyVariableUpdate;
					break;
				case NetworkLoopSteps.EarlyStateUpdate:
					_tickStart = now;
					_openPhase = (int)Phase.EarlyStateUpdate;
					break;
				case NetworkLoopSteps.LateStateUpdate:
					_openPhase = (int)Phase.LateStateUpdate;
					break;
				case NetworkLoopSteps.Reconcile:
					_openPhase = (int)Phase.Reconcile;
					break;
				case NetworkLoopSteps.EarlyFixedUpdate:
					_openPhase = (int)Phase.EarlyFixedUpdate;
					break;
				case NetworkLoopSteps.LateFixedUpdate:
					_openPhase = (int)Phase.LateFixedUpdate;
					break;
				case NetworkLoopSteps.VariableUpdate:
					_openPhase = (int)Phase.VariableUpdate;
					break;
				case NetworkLoopSteps.EarlySerialize:
					_openPhase = (int)Phase.EarlySerialize;
					break;
				case NetworkLoopSteps.LateSerialize:
					_openPhase = (int)Phase.LateSerialize;
					break;
				case NetworkLoopSteps.TickAdvance:
					_tickEnding = true;
					_openPhase = (int)Phase.TickAdvance;
					break;
				default:
					// LateVariableUpdate: the frame's measured span ends here.
					_openPhase = -1;
					break;
			}
			_openStart = new Stamp(now, cpu);
		}

		/// <summary>The loop callback: one stamp on every step.</summary>
		private sealed class PhaseStamps : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() =>
				NetworkLoopSteps.EarlyVariableUpdate | NetworkLoopSteps.EarlyStateUpdate | NetworkLoopSteps.LateStateUpdate |
				NetworkLoopSteps.Reconcile | NetworkLoopSteps.EarlyFixedUpdate | NetworkLoopSteps.LateFixedUpdate |
				NetworkLoopSteps.VariableUpdate | NetworkLoopSteps.EarlySerialize | NetworkLoopSteps.LateSerialize |
				NetworkLoopSteps.TickAdvance | NetworkLoopSteps.LateVariableUpdate;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => StampStep(networkLoopStep);
		}
		#endregion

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
						{
							_cpuClock = 1;
						}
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
			{
				return 0;
			}
			return time.Seconds * 1_000_000_000L + time.Nanoseconds;
		}
		#endregion

		/// <summary>The stamp to pass to <see cref="AddSpot"/>; empty while off.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static Stamp Now() => Enabled ? new Stamp(Stopwatch.GetTimestamp(), ThreadCpuNanoseconds()) : default;

		/// <summary>Adds the time since <paramref name="start"/> to <paramref name="spot"/>.</summary>
		public static void AddSpot(Spot spot, Stamp start)
		{
			if (start.Wall == 0)
			{
				return;
			}
			_spotTicks[(int)spot] += Stopwatch.GetTimestamp() - start.Wall;
			if (start.Cpu != 0)
			{
				_spotCpu[(int)spot] += ThreadCpuNanoseconds() - start.Cpu;
			}
		}

		/// <summary>A wall-clock-only start for a spot timed per object (no thread CPU clock: that one is a system call); 0 while off.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static long NowWall() => Enabled ? Stopwatch.GetTimestamp() : 0;

		/// <summary>Adds wall time since <paramref name="startWall"/> (<see cref="NowWall"/>) to <paramref name="spot"/>; its CPU column stays 0.</summary>
		public static void AddSpotWall(Spot spot, long startWall)
		{
			if (startWall == 0)
			{
				return;
			}
			_spotTicks[(int)spot] += Stopwatch.GetTimestamp() - startWall;
		}

		/// <summary>A network tick ended (at the stamp after its TickAdvance): counts it and keeps the longest.</summary>
		private static void EndNetworkTick(long now)
		{
			_tickEnding = false;
			if (_tickStart == 0)
			{
				return;
			}
			long spent = now - _tickStart;
			if (spent > _worstTick)
			{
				_worstTick = spent;
			}
			_networkTicks++;
			_tickStart = 0;
		}

		/// <summary>A frame's first step ran.</summary>
		private static void CountFrame(long now)
		{
			_frames++;
			if (SlowFrameMilliseconds > 0)
			{
				WatchFrame(now, UnityEngine.Time.unscaledDeltaTime * 1000.0);
			}
		}

		/// <summary>
		/// Frames this long or longer are handed to <see cref="OnSlowFrame"/>, in milliseconds; 0 watches none. A frame is timed
		/// from one frame's first step to the next, so everything the main thread did is in it, not only the phases; and as the
		/// engine times it, from the start of one frame to the next, whichever is longer: work before the first step (a
		/// collection's slice) would otherwise split one long frame into two that look short.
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
		/// <param name="now">The frame's first stamp.</param>
		/// <param name="engineMilliseconds">How long the engine says the frame was; 0 goes by the stamps alone.</param>
		public static void WatchFrame(long now, double engineMilliseconds = 0)
		{
			long cpu = ThreadCpuNanoseconds();
			int collections = GC.CollectionCount(0);
			if (_frameStart != 0)
			{
				double took = (now - _frameStart) * 1000.0 / Stopwatch.Frequency;
				// A stall before the first step shows in this frame by the stamps and in the next by the engine: told once.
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
					{
						total += values[i];
					}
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
			double[] result = new double[to.Length];
			for (int i = 0; i < to.Length; i++)
			{
				result[i] = (to[i] - (from != null ? from[i] : 0)) * scale;
			}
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
