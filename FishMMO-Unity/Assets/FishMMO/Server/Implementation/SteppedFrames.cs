using System;
using System.Diagnostics;
using System.Threading;
using FishMMO.Server.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Frames of exactly one tick each, with a turn of somebody else's between them: how a load test measures a server on the
	/// machine its clients run on.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Clients that run beside the server take its cores, its cache and its place in the queue for both, and a server measured
	/// like that is measured together with them. Stepped, the server takes its tick alone, then the clients take theirs while
	/// it waits, and the time they take counts nowhere. A tick is still 50 ms to everything in the game; it only takes as long
	/// as it takes, so the game runs slower than the clock on the wall, never faster.
	/// </para>
	/// <para>
	/// Only on a server split into lanes, whose frames <see cref="NetworkLaneDriver"/> steps. Main thread only.
	/// </para>
	/// </remarks>
	public static class SteppedFrames
	{
		private static Action between;
		private static double tickSeconds;
		private static double now;
		private static double behind;
		private static long frameStarted;
		private static long heldTicks;
		private static int usualFrameRate;

		/// <summary>Whether frames are stepped.</summary>
		public static bool IsOn => between != null;

		/// <summary>Seconds on a clock that a stepped frame moves on by one tick, and that runs like any other while none is.</summary>
		public static double NowSeconds => IsOn ? now : MonotonicClock.NowSeconds - behind;

		/// <summary>Real seconds spent between frames so far.</summary>
		public static double HeldSeconds => heldTicks / (double)Stopwatch.Frequency;

		/// <summary>Starts a new play session with nothing stepped.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState()
		{
			between = null;
			behind = 0.0;
			heldTicks = 0;
		}

		/// <summary>Steps frames from the next one on.</summary>
		/// <param name="tickRate">The server's ticks a second.</param>
		/// <param name="betweenFrames">What runs between two frames, on the main thread, until it returns.</param>
		public static void Start(uint tickRate, Action betweenFrames)
		{
			if (IsOn || betweenFrames == null)
			{
				return;
			}
			now = NowSeconds;
			tickSeconds = 1.0 / tickRate;
			frameStarted = Stopwatch.GetTimestamp();
			between = betweenFrames;
			// What asks Unity how long a frame was is told a tick too.
			Time.captureDeltaTime = (float)tickSeconds;
			usualFrameRate = Application.targetFrameRate;
			Application.targetFrameRate = -1;
		}

		/// <summary>Gives the frames back to the clock.</summary>
		public static void Stop()
		{
			if (!IsOn)
			{
				return;
			}
			behind = MonotonicClock.NowSeconds - now;
			between = null;
			Time.captureDeltaTime = 0f;
			Application.targetFrameRate = usualFrameRate;
		}

		/// <summary>How much time the coming frame carries, in milliseconds: one tick while stepped.</summary>
		internal static float FrameMilliseconds() => (float)((IsOn ? tickSeconds : Time.unscaledDeltaTime) * 1000.0);

		/// <summary>The lanes are done with the frame: the turn between it and the next, when frames are stepped.</summary>
		internal static void EndFrame()
		{
			if (!IsOn)
			{
				return;
			}
			long held = Stopwatch.GetTimestamp();
			try
			{
				between();
			}
			finally
			{
				double early = tickSeconds - (Stopwatch.GetTimestamp() - frameStarted) / (double)Stopwatch.Frequency;
				if (early >= 0.001)
				{
					Thread.Sleep((int)(early * 1000.0));
				}
				frameStarted = Stopwatch.GetTimestamp();
				heldTicks += frameStarted - held;
				now += tickSeconds;
			}
		}
	}
}
