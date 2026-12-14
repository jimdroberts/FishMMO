using System;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The measured load of a scene-server process: the share of the tick budget its main thread uses, smoothed, and
	/// whether its ticks are falling behind.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why measured load.</b> The placement caps count scenes and characters, and the same count can be cheap (idle
	/// players) or the whole core (players fighting). A process past what its main thread can run does not slow down
	/// gracefully: each tick starts later than the last, frames run several ticks to catch up, which makes them longer
	/// still, until the health monitor kills it and every player in it drops. Only the time the ticks take can see that
	/// coming.
	/// </para>
	/// <para>
	/// <b>What is measured.</b> Each window is fed the main-thread wall time spent in the network tick's phases
	/// (<c>TickPhaseClock</c>: the same total the minute "Tick phases" line reports as "main thread N% of a core") and the
	/// ticks that ran. Busy time over the window's length is the share of the budget used: at a steady tick rate the ticks
	/// due in a second fill exactly one second of budget, so 0.8 means the ticks take 80% of the time they are given. It is
	/// smoothed exponentially over <see cref="SceneServerPlacementPolicy.LoadSmoothingSeconds"/>, so one long frame (a
	/// collection, a stall swapping memory back in) moves it a little and a sustained load moves it all the way.
	/// </para>
	/// <para>
	/// <b>Falling behind.</b> Ticks that ran fewer than the window's length at the tick rate asks for are ticks still owed
	/// or dropped. A single short window can do that on a one-off stall, so the process counts as behind only once its
	/// windows have been short of ticks for <see cref="BehindSustainSeconds"/> in a row: that is the spiral, which does not
	/// recover on its own.
	/// </para>
	/// <para>
	/// Pure, main thread or not: no engine, clock or network calls. The scene server takes the readings and feeds them in,
	/// the same split as <see cref="SceneServerPlacementPolicy"/>, so the whole measure is unit tested with made-up windows.
	/// </para>
	/// </remarks>
	public sealed class SceneServerLoadMeter
	{
		/// <summary>The share of a window's due ticks that may be missing before the window counts as short: a tick or two of
		/// rounding at the window's edges is not falling behind.</summary>
		public const double BehindDeficit = 0.05;

		/// <summary>Seconds of short windows in a row before the process counts as behind: two pulses at the default 5 s.</summary>
		public const double BehindSustainSeconds = 8.0;

		private bool started;
		private double behindFor;

		/// <summary>The smoothed share of the tick budget the main thread uses (0 = idle, 1 = all of it).</summary>
		public double Load { get; private set; }

		/// <summary>The last window's own share, unsmoothed: for the log.</summary>
		public double LastWindowLoad { get; private set; }

		/// <summary>The share of the last window's due ticks that did not run (0 when every tick ran).</summary>
		public double LastDeficit { get; private set; }

		/// <summary>Whether the ticks have been falling behind for <see cref="BehindSustainSeconds"/> or more.</summary>
		public bool Behind { get; private set; }

		/// <summary>Windows fed so far.</summary>
		public long Windows { get; private set; }

		/// <summary>Forgets everything measured (server start or stop).</summary>
		public void Reset()
		{
			started = false;
			behindFor = 0.0;
			Load = 0.0;
			LastWindowLoad = 0.0;
			LastDeficit = 0.0;
			Behind = false;
			Windows = 0;
		}

		/// <summary>
		/// Feeds one measured window.
		/// </summary>
		/// <param name="seconds">The window's length, by a monotonic clock.</param>
		/// <param name="busyMilliseconds">Main-thread wall time spent in the tick's phases during it.</param>
		/// <param name="ticksRun">Network ticks that ran during it.</param>
		/// <param name="tickRate">Ticks per second the server is set to run.</param>
		/// <param name="smoothingSeconds">The smoothing time constant (<see cref="SceneServerPlacementPolicy.LoadSmoothingSeconds"/>).</param>
		/// <remarks>
		/// A window of no length, or a negative or non-finite reading, is ignored rather than allowed to poison the average:
		/// a brake that read garbage as overload would refuse work on a healthy server. The first window sets the load
		/// outright, so a process does not spend its first minute reading lighter than it is.
		/// </remarks>
		public void AddWindow(double seconds, double busyMilliseconds, long ticksRun, double tickRate, double smoothingSeconds)
		{
			if (!(seconds > 0.0) || double.IsInfinity(seconds) || !(busyMilliseconds >= 0.0) || double.IsInfinity(busyMilliseconds))
			{
				return;
			}

			double share = busyMilliseconds / (seconds * 1000.0);
			LastWindowLoad = share;
			if (!started)
			{
				Load = share;
				started = true;
			}
			else
			{
				double tau = smoothingSeconds > 0.0 ? smoothingSeconds : 1.0;
				double alpha = 1.0 - Math.Exp(-seconds / tau);
				Load += (share - Load) * alpha;
			}

			double due = tickRate > 0.0 ? seconds * tickRate : 0.0;
			double deficit = due > 0.0 ? Math.Max(0.0, (due - Math.Max(0L, ticksRun)) / due) : 0.0;
			LastDeficit = deficit;
			behindFor = deficit >= BehindDeficit ? behindFor + seconds : 0.0;
			Behind = behindFor >= BehindSustainSeconds;
			Windows++;
		}
	}
}
