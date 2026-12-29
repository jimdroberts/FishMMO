using System.Collections.Generic;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Tells whether something read from the database is older than what this server has since done to the same plot.
	/// </summary>
	/// <remarks>
	/// A read runs on the worker while the main thread goes on. One that left before a house was built and lands after it
	/// says the plot is bare, and applying it would take the house down again until the next poll. So a read notes
	/// <see cref="Now"/> before it leaves, and is asked about each plot when it lands. Main thread only.
	/// </remarks>
	public sealed class PlotChangeClock
	{
		private readonly Dictionary<long, long> lastChange = new Dictionary<long, long>();

		/// <summary>The moment a read is taken at. It moves with every change, and with nothing else.</summary>
		public long Now { get; private set; }

		/// <summary>Records that this server has changed a plot.</summary>
		public void Mark(long plotID)
		{
			lastChange[plotID] = ++Now;
		}

		/// <summary>True when a plot has changed here since a read was taken.</summary>
		public bool HasChangedSince(long plotID, long readAt)
		{
			return lastChange.TryGetValue(plotID, out long changedAt) && changedAt > readAt;
		}

		/// <summary>Forgets every plot. The moments go on, so a read still out is not taken for a newer one.</summary>
		public void Clear()
		{
			lastChange.Clear();
		}
	}
}
