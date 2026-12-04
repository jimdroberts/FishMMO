using System.Diagnostics;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// One frame's allowance for a queue of main-thread work (waking or parking objects): a count and a time, whichever runs
	/// out first. The first item always runs, so a queue moves every frame however slow its items are.
	/// </summary>
	/// <remarks>
	/// The time is read before each item, so a frame can overrun by one item. Both parking hosts drain their wake and their
	/// park queues through one of these each: a count alone let sixteen despawns (about a millisecond each) land in one
	/// frame when a crowd walked away from a town together.
	/// </remarks>
	internal struct FrameBudget
	{
		private readonly long started;
		private readonly long allowed;
		private int remaining;
		private bool any;

		/// <param name="maxItems">The most items this frame.</param>
		/// <param name="allowedTicks">The time allowed, in <see cref="Stopwatch"/> ticks (<see cref="TicksFor"/>).</param>
		/// <param name="now">The <see cref="Stopwatch"/> timestamp the frame's work starts at.</param>
		public FrameBudget(int maxItems, long allowedTicks, long now)
		{
			started = now;
			allowed = allowedTicks;
			remaining = maxItems;
			any = false;
		}

		/// <summary><paramref name="milliseconds"/> in <see cref="Stopwatch"/> ticks.</summary>
		public static long TicksFor(float milliseconds) => (long)(milliseconds * Stopwatch.Frequency / 1000.0);

		/// <summary>True when another item may start at <paramref name="now"/>.</summary>
		public bool MayStart(long now) => remaining > 0 && (!any || now - started < allowed);

		/// <summary>Counts one item done. Items that turned out to have nothing to do are not counted.</summary>
		public void Spent()
		{
			remaining--;
			any = true;
		}
	}
}
