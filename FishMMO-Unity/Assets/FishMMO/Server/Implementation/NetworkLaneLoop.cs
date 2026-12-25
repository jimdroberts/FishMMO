using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using FishMMO.Logging;
using FishMMO.Shared;
using Nucleus.Managers.Core;
using Nucleus.Managers.NetworkLoop;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// The one network loop every lane of a split server steps on (<see cref="NetworkLanes"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// It stands in for the step provider each CoreManager would have, and takes the same steps at the same times: ticks are
	/// due once their interval has passed, at most two in a frame, and at most a second is ever carried over. Every lane is
	/// therefore on the same tick.
	/// </para>
	/// <para>
	/// A step of <see cref="NetworkLanes.ParallelSteps"/> is taken by every lane at once: the callbacks that change the game
	/// run first, on the main thread, then each lane runs on whichever thread is free, the main one included. Any other step is
	/// taken lane after lane on the main thread, the first lane (which carries the game's schedules) first. While few players
	/// are connected (<see cref="NetworkLanes.SharedFrom"/>) the main thread takes every lane itself and wakes no other.
	/// </para>
	/// </remarks>
	public sealed class NetworkLaneLoop : IDisposable
	{
		/// <summary>The most ticks one frame takes.</summary>
		private const int MaximumTicksPerFrame = 2;

		/// <summary>The most time carried into the next frame, milliseconds.</summary>
		private const double MaximumCarriedMilliseconds = 1000.0;

		/// <summary>What a frame's time may fall short of a whole tick by and still count as one, in ticks.</summary>
		private const double TickRounding = 1e-6;

		/// <summary>What one CoreManager is given as its step provider.</summary>
		private sealed class Provider : INetworkLoopStepProvider
		{
			private readonly NetworkLaneLoop loop;

			public Provider(NetworkLaneLoop loop)
			{
				this.loop = loop;
			}

			public bool IsStarted { get; private set; }
			public bool IsTickFrame => loop.isTickFrame;
			public void Initialize(NetworkLoopManager networkLoopManager) { }
			public void OnTickRateChanged(NetworkLoopManager networkLoopManager) { }
			public void Start() => IsStarted = true;
			public void Stop() => IsStarted = false;
			public void Return() { }
		}

		private readonly List<NetworkLoopManager> loops = new List<NetworkLoopManager>();
		private readonly double interval;
		private readonly Workers workers;
		private double carried;
		private double owed;
		private float frame;
		private bool isTickFrame;
		private bool stopped;

		/// <summary>What the parallel steps took since the loop was made, in <see cref="Stopwatch"/> ticks.</summary>
		public readonly struct Times
		{
			/// <summary>From the start of each step to the end of its last lane: what the main thread spent on it.</summary>
			public readonly long Wall;

			/// <summary>The part of <see cref="Wall"/> in which the main thread had no lane left to take and waited for the others.</summary>
			public readonly long Waited;

			/// <summary>What all threads together worked.</summary>
			public readonly long Work;

			/// <summary>The lane that took longest in each step. A step cannot be shorter, however many threads there are.</summary>
			public readonly long Longest;

			/// <summary>From the start of each step until the last thread it woke took a lane.</summary>
			public readonly long Waking;

			/// <summary>From the end of each step's last lane until the main thread went on.</summary>
			public readonly long Noticing;

			/// <summary>Creates the record.</summary>
			public Times(long wall, long waited, long work, long longest, long waking, long noticing)
			{
				Wall = wall;
				Waited = waited;
				Work = work;
				Longest = longest;
				Waking = waking;
				Noticing = noticing;
			}
		}

		private long wallTicks;

		/// <summary>The times so far. Main thread, between steps.</summary>
		public Times Capture() => new Times(wallTicks, workers.WaitedTicks, workers.WorkTicks, workers.LongestTicks, workers.WakingTicks, workers.NoticingTicks);

		/// <summary>One line on what the lanes took over <paramref name="ticks"/> ticks, the waiting told apart from the work.</summary>
		public string Describe(Times from, Times to, long ticks)
		{
			double per(long a, long b) => ticks > 0 ? (b - a) * 1000.0 / Stopwatch.Frequency / ticks : 0.0;
			double wall = per(from.Wall, to.Wall), work = per(from.Work, to.Work);
			return $"Network lanes: {loops.Count} on the main thread and {WorkerCount} more, ms per tick: {wall:0.00} of the main thread's time, " +
				$"{per(from.Waited, to.Waited):0.00} of it waiting for other lanes to finish; {work:0.00} of work done in it ({(wall > 0 ? work / wall : 0):0.0} times as much as one thread), " +
				$"the slowest lane {per(from.Longest, to.Longest):0.00}; {per(from.Waking, to.Waking):0.00} until the last thread woken had begun, " +
				$"{per(from.Noticing, to.Noticing):0.00} from the last lane's end until the main thread went on";
		}

		/// <summary>How many threads besides the main one take lanes.</summary>
		public int WorkerCount => workers.Count;

		/// <param name="tickRate">Ticks a second, the same for every lane.</param>
		/// <param name="workerCount">Threads besides the main one.</param>
		public NetworkLaneLoop(uint tickRate, int workerCount)
		{
			interval = 1000.0 / tickRate;
			workers = new Workers(workerCount);
		}

		/// <summary>Takes over the stepping of a CoreManager. Lanes are added in their order.</summary>
		public void Add(CoreManager coreManager)
		{
			coreManager.NetworkLoopManager.SetNetworkLoopStepProvider(new Provider(this));
			loops.Add(coreManager.NetworkLoopManager);
		}

		/// <summary>The part of a frame before the game's own updates.</summary>
		public void Early(float milliseconds)
		{
			if (stopped)
			{
				return;
			}
			carried += milliseconds;
			owed += milliseconds;
			frame = milliseconds;
			int ticks = Math.Min((int)(carried / interval + TickRounding), MaximumTicksPerFrame);
			isTickFrame = ticks > 0;

			Step(NetworkLoopSteps.EarlyVariableUpdate, Delta(false));
			for (int tick = 1; tick < ticks; tick++)
			{
				TickBody();
				owed = 0;
				TickTail();
			}
			if (ticks > 0)
			{
				TickBody();
				owed = 0;
				carried = Math.Min(Math.Max(carried - ticks * interval, 0.0), MaximumCarriedMilliseconds);
			}
			float subtick = (float)Math.Min(1.0, carried / interval);
			for (int i = 0; i < loops.Count; i++)
			{
				loops[i].SetSubtickPercentage(subtick);
			}
			Step(NetworkLoopSteps.VariableUpdate, Delta(false));
		}

		/// <summary>The part of a frame after the game's own updates.</summary>
		public void Late(float milliseconds)
		{
			if (stopped)
			{
				return;
			}
			frame = milliseconds;
			Step(NetworkLoopSteps.EarlySerialize, Delta(true));
			Step(NetworkLoopSteps.LateSerialize, Delta(true));
			if (isTickFrame)
			{
				Step(NetworkLoopSteps.TickAdvance, Delta(true));
			}
			Step(NetworkLoopSteps.LateVariableUpdate, Delta(false));
		}

		private void TickBody()
		{
			StepDelta delta = Delta(true);
			Step(NetworkLoopSteps.EarlyStateUpdate, delta);
			Step(NetworkLoopSteps.LateStateUpdate, delta);
			Step(NetworkLoopSteps.Reconcile, delta);
			Step(NetworkLoopSteps.EarlyFixedUpdate, delta);
			Step(NetworkLoopSteps.LateFixedUpdate, delta);
			Pass(NetworkLanes.AfterFixedSteps);
		}

		private void TickTail()
		{
			StepDelta delta = Delta(true);
			Step(NetworkLoopSteps.EarlySerialize, delta);
			Step(NetworkLoopSteps.LateSerialize, delta);
			Step(NetworkLoopSteps.TickAdvance, delta);
		}

		private StepDelta Delta(bool fixedStep) => new StepDelta((long)frame, fixedStep ? (long)interval : 0L, (long)owed);

		private void Step(NetworkLoopSteps step, StepDelta delta)
		{
			if ((NetworkLanes.ParallelSteps & step) == 0)
			{
				if (step == NetworkLoopSteps.EarlyVariableUpdate && NetworkLanes.CanReceiveShared && NetworkLanes.IsReadingShared)
				{
					Receive(step, delta);
					return;
				}
				if ((step == NetworkLoopSteps.EarlyFixedUpdate || step == NetworkLoopSteps.LateFixedUpdate) && NetworkLanes.IsReadingShared)
				{
					// The first lane carries the game's own turns, which come before any other lane's. The others only read their
					// players' input in the early step, and record their frames in the late one (CharacterPredictionController); what
					// follows from either is done on this thread, lane after lane.
					StepLane(loops[0], 0, step, delta);
					Parallel(step, delta, null, 1);
					return;
				}
				for (int i = 0; i < loops.Count; i++)
				{
					StepLane(loops[i], i, step, delta);
				}
				NetworkLanes.SetCurrentLane(0);
				return;
			}

			NetworkLanes.SetCurrentLane(0);
			NetworkLanes.RunBeforeParallel(step, delta, isTickFrame);
			Parallel(step, delta, null);
		}

		/// <summary>
		/// What the clients sent, read at once: the first lane on this thread, then what runs no code of the game for every other
		/// lane, then on this thread again the lanes that kept something (<see cref="NetworkLanes.ReceivesStateOnly"/>).
		/// </summary>
		private void Receive(NetworkLoopSteps step, StepDelta delta)
		{
			StepLane(loops[0], 0, step, delta);
			Parallel(step, delta, null, 1);
			for (int i = 1; i < loops.Count; i++)
			{
				if (left[i] != Left.Nothing)
				{
					// No time passes for a lane that has had this frame's already.
					StepLane(loops[i], i, step, left[i] == Left.Everything ? delta : default);
				}
			}
			NetworkLanes.SetCurrentLane(0);
		}

		/// <summary>What a lane left for the main thread in <see cref="Receive"/>.</summary>
		private enum Left : byte
		{
			/// <summary>It is read.</summary>
			Nothing,
			/// <summary>What may run code of the game.</summary>
			Rest,
			/// <summary>It was not read at all: somebody on it joins or leaves (<see cref="NetworkLanes.IsLaneSettled"/>).</summary>
			Everything,
		}

		private readonly Left[] left = new Left[NetworkLanes.MaximumLanes];

		/// <summary>One lane's state read beside the others'.</summary>
		private void ReceiveLane(int lane, NetworkLoopSteps step, StepDelta delta)
		{
			left[lane] = Left.Everything;
			if (!NetworkLanes.IsLaneSettled(lane))
			{
				return;
			}
			NetworkLanes.StartReceivingState();
			try
			{
				StepLane(loops[lane], lane, step, delta);
			}
			finally
			{
				left[lane] = NetworkLanes.StopReceivingState() ? Left.Rest : Left.Nothing;
			}
		}

		/// <summary>Work of every lane between two steps (<see cref="ILanePass"/>), when there is any.</summary>
		private void Pass(ILanePass pass)
		{
			if (pass == null || !pass.HasWork)
			{
				return;
			}
			Parallel(NetworkLoopSteps.None, default, pass);
			try
			{
				pass.Finish();
			}
			catch (Exception exception)
			{
				Log.Error("NetworkLaneLoop", $"{pass.GetType().Name} failed to finish: {exception}");
			}
		}

		private void Parallel(NetworkLoopSteps step, StepDelta delta, ILanePass pass, int first = 0)
		{
			long started = Stopwatch.GetTimestamp();
			NetworkLanes.BeginParallel();
			try
			{
				workers.Run(this, step, delta, pass, first);
			}
			finally
			{
				NetworkLanes.SetCurrentLane(0);
				wallTicks += Stopwatch.GetTimestamp() - started;
				NetworkLanes.EndParallel();
			}
		}

		/// <summary>One lane's turn. A lane that throws does not take the others' turns with it.</summary>
		private static void StepLane(NetworkLoopManager loop, int lane, NetworkLoopSteps step, StepDelta delta)
		{
			NetworkLanes.SetCurrentLane(lane);
			if (step == NetworkLoopSteps.LateSerialize)
			{
				NetworkLanes.BeginLaneWriting(lane);
			}
			try
			{
				loop.InvokeNetworkLoopStep(step, delta);
			}
			catch (Exception exception)
			{
				Log.Error("NetworkLaneLoop", $"Lane {lane} failed in {step}: {exception}");
			}
		}

		/// <summary>Stops stepping and ends the threads.</summary>
		public void Dispose()
		{
			if (stopped)
			{
				return;
			}
			stopped = true;
			workers.Stop();
		}

		/// <summary>Threads that take one lane each until none is left; the caller takes lanes too.</summary>
		private sealed class Workers
		{
			/// <summary>
			/// How many times the caller looks for the last lane to finish before it waits to be woken: some microseconds. Looking
			/// longer would slow the lane that shares its core.
			/// </summary>
			private const int LooksBeforeWait = 32;

			private readonly Thread[] threads;
			/* The system's own events, one for each thread. A SemaphoreSlim wakes all its waiters through one lock, one after
			 * another, and a ManualResetEventSlim sleeps for whole milliseconds between its looks. */
			private readonly AutoResetEvent[] go;
			private readonly AutoResetEvent done = new AutoResetEvent(false);
			private NetworkLaneLoop owner;
			private List<NetworkLoopManager> loops;
			private NetworkLoopSteps step;
			private StepDelta delta;
			private ILanePass pass;
			private int next;
			private int left;
			private long workTicks;
			private long longest;
			private long lastBegun;
			private long lastEnded;
			private volatile bool stopping;

			public int Count => threads.Length;

			public long WorkTicks => Interlocked.Read(ref workTicks);

			/// <summary>See <see cref="Times.Waited"/>.</summary>
			public long WaitedTicks { get; private set; }

			/// <summary>See <see cref="Times.Longest"/>.</summary>
			public long LongestTicks { get; private set; }

			/// <summary>See <see cref="Times.Waking"/>.</summary>
			public long WakingTicks { get; private set; }

			/// <summary>See <see cref="Times.Noticing"/>.</summary>
			public long NoticingTicks { get; private set; }

			public Workers(int count)
			{
				threads = new Thread[Math.Max(0, count)];
				go = new AutoResetEvent[threads.Length];
				for (int i = 0; i < threads.Length; i++)
				{
					AutoResetEvent mine = go[i] = new AutoResetEvent(false);
					threads[i] = new Thread(() => Work(mine)) { IsBackground = true, Name = "Network lane " + (i + 1) };
					threads[i].Start();
				}
			}

			private void Work(AutoResetEvent mine)
			{
				while (true)
				{
					mine.WaitOne();
					if (stopping)
					{
						return;
					}
					Take(true);
				}
			}

			/// <summary>Raises <paramref name="most"/> to <paramref name="value"/> unless it is there already.</summary>
			private static void Raise(ref long most, long value)
			{
				long seen = Interlocked.Read(ref most);
				while (value > seen)
				{
					long before = Interlocked.CompareExchange(ref most, value, seen);
					if (before == seen)
					{
						return;
					}
					seen = before;
				}
			}

			/// <param name="wasWoken">The thread was woken for the step; false for the caller.</param>
			private void Take(bool wasWoken)
			{
				while (true)
				{
					int lane = Interlocked.Increment(ref next) - 1;
					if (lane >= loops.Count)
					{
						return;
					}
					long started = Stopwatch.GetTimestamp();
					if (wasWoken)
					{
						wasWoken = false;
						Raise(ref lastBegun, started);
					}
					if (pass == null && step == NetworkLoopSteps.EarlyVariableUpdate)
					{
						owner.ReceiveLane(lane, step, delta);
					}
					else if (pass == null)
					{
						StepLane(loops[lane], lane, step, delta);
					}
					else
					{
						PassLane(pass, lane);
					}
					long ended = Stopwatch.GetTimestamp();
					Interlocked.Add(ref workTicks, ended - started);
					Raise(ref longest, ended - started);
					Raise(ref lastEnded, ended);
					if (Interlocked.Decrement(ref left) == 0)
					{
						done.Set();
					}
				}
			}

			/// <summary>One lane's part of a pass. A lane that throws does not take the others' parts with it.</summary>
			private static void PassLane(ILanePass pass, int lane)
			{
				NetworkLanes.SetCurrentLane(lane);
				try
				{
					pass.RunLane(lane);
				}
				catch (Exception exception)
				{
					Log.Error("NetworkLaneLoop", $"Lane {lane} failed in {pass.GetType().Name}: {exception}");
				}
			}

			/// <param name="pass">What each lane does instead of a step, or null.</param>
			/// <param name="first">The first lane that takes part.</param>
			public void Run(NetworkLaneLoop owner, NetworkLoopSteps step, StepDelta delta, ILanePass pass, int first)
			{
				if (owner.loops.Count <= first)
				{
					return;
				}
				this.owner = owner;
				loops = owner.loops;
				this.step = step;
				this.delta = delta;
				this.pass = pass;
				left = loops.Count - first;
				longest = 0;
				long called = Stopwatch.GetTimestamp();
				lastBegun = called;
				lastEnded = called;
				// Last: a thread still leaving the step before may take a lane of this one from here on.
				Volatile.Write(ref next, first);
				// The caller takes a lane too, unless it has work of its own first: no lane waits for that.
				bool isBusy = pass == null && step == NetworkLoopSteps.LateSerialize && NetworkLanes.HasWorkBeside;
				// With few players a lane's part is shorter than waking a thread for it: the caller takes them all.
				int wanted = NetworkLanes.IsReadingShared ? Math.Min(threads.Length, loops.Count - first - (isBusy ? 0 : 1)) : 0;
				for (int i = 0; i < wanted; i++)
				{
					go[i].Set();
				}
				if (isBusy)
				{
					NetworkLanes.SetCurrentLane(0);
					NetworkLanes.RunBeside();
				}
				Take(false);
				long started = Stopwatch.GetTimestamp();
				WaitForLanes();
				long now = Stopwatch.GetTimestamp();
				WaitedTicks += now - started;
				LongestTicks += Interlocked.Read(ref longest);
				WakingTicks += Interlocked.Read(ref lastBegun) - called;
				NoticingTicks += now - Math.Max(started, Interlocked.Read(ref lastEnded));
			}

			/// <summary>Returns once no lane is left at work.</summary>
			private void WaitForLanes()
			{
				for (int i = 0; i < LooksBeforeWait; i++)
				{
					if (Volatile.Read(ref left) <= 0)
					{
						return;
					}
					Thread.Yield();
				}
				while (Volatile.Read(ref left) > 0)
				{
					// Still set from a step whose end was seen without waiting: then this returns at once, and the next one waits.
					done.WaitOne();
				}
			}

			public void Stop()
			{
				stopping = true;
				foreach (AutoResetEvent mine in go)
				{
					mine.Set();
				}
			}
		}
	}

	/// <summary>Steps a <see cref="NetworkLaneLoop"/> from Unity's frame, first in it, as the provider it replaces did.</summary>
	[DefaultExecutionOrder(-10000)]
	public sealed class NetworkLaneDriver : MonoBehaviour
	{
		/// <summary>The loop to step.</summary>
		public NetworkLaneLoop Loop { get; set; }

		private void Update() => Loop?.Early(SteppedFrames.FrameMilliseconds());

		private void LateUpdate()
		{
			Loop?.Late(SteppedFrames.FrameMilliseconds());
			SteppedFrames.EndFrame();
		}

		private void OnDestroy()
		{
			Loop?.Dispose();
			Loop = null;
		}
	}
}
