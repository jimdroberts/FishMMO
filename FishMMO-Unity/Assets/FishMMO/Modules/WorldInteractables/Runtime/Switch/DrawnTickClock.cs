using System;

namespace FishMMO.Shared
{
	/// <summary>
	/// The shared server tick as something is drawn at it, frame by frame: it moves on by each frame's own time and is drawn
	/// gently towards the shared tick.
	/// </summary>
	/// <remarks>
	/// A client's estimate of the server's tick takes a whole tick's step whenever packets start to arrive a little earlier or
	/// later. A door swinging on the estimate itself would show each of them as a jerk.
	/// </remarks>
	public struct DrawnTickClock
	{
		/// <summary>How much faster or slower than time itself it runs to catch up or wait.</summary>
		private const double CatchUp = 0.25;

		/// <summary>Further off than this many ticks it goes straight there: a first estimate, a stall, another server.</summary>
		private const double MaximumError = 4.0;

		/// <summary>False until it has been given a tick.</summary>
		public bool IsRunning { get; private set; }

		/// <summary>The tick to draw at.</summary>
		public double Tick { get; private set; }

		/// <summary>One frame.</summary>
		/// <param name="shared">The shared tick this frame (<see cref="NetworkLoopManagerExtensions.TryGetDrawnServerTick"/>).</param>
		/// <param name="ticksPassed">The frame's length in ticks.</param>
		public void Advance(double shared, double ticksPassed)
		{
			double next = Tick + ticksPassed;
			double error = shared - next;
			if (!IsRunning || Math.Abs(error) > MaximumError)
			{
				IsRunning = true;
				Tick = shared;
				return;
			}
			double most = ticksPassed * CatchUp;
			Tick = next + Math.Min(Math.Max(error, -most), most);
		}
	}
}
