using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Two sets of switch values compared within one load test: the run is cut into slices that take turns with each, and the
	/// main thread's processor time is added up for both.
	/// </summary>
	/// <remarks>
	/// Two runs of one build differ by several points of main-thread time (where the players stand, what else the machine
	/// does), which hides most changes. Slices of one run share all of that. The turns go first, second, second, first, so a
	/// load that slowly rises or falls weighs on both alike, and the start of every slice is left out while what the other
	/// values left behind runs off.
	/// </remarks>
	internal sealed class SwitchTrial
	{
		internal const double SliceSeconds = 5.0;
		internal const double SettleSeconds = 1.0;

		private readonly Action<bool> useSecond;
		/// <summary>The main thread's share of a core in each finished slice, in the order they ran.</summary>
		private readonly List<double> shares = new List<double>();
		private double sliceStartedAt, measuredFrom;
		private double processorAtStart;
		private bool started, measuring;

		/// <param name="useSecond">Puts the second values in place (true) or the first (false).</param>
		public SwitchTrial(Action<bool> useSecond) => this.useSecond = useSecond;

		/// <summary>Whether slice <paramref name="index"/> runs with the second values: first, second, second, first, and again.</summary>
		internal static bool IsSecond(int index) => (index & 3) == 1 || (index & 3) == 2;

		/// <summary>Once a frame. <paramref name="processorSeconds"/> tells the main thread's processor time so far; asked only where a slice begins or ends.</summary>
		public void Update(double now, Func<double> processorSeconds)
		{
			if (!started)
			{
				started = true;
				Begin(now);
				return;
			}
			if (!measuring)
			{
				if (now - sliceStartedAt >= SettleSeconds)
				{
					measuring = true;
					measuredFrom = now;
					processorAtStart = processorSeconds();
				}
				return;
			}
			if (now - sliceStartedAt >= SliceSeconds)
			{
				shares.Add(100.0 * (processorSeconds() - processorAtStart) / Math.Max(0.001, now - measuredFrom));
				Begin(now);
			}
		}

		private void Begin(double now)
		{
			sliceStartedAt = now;
			measuring = false;
			useSecond(IsSecond(shares.Count));
		}

		/// <summary>The averages and their difference over whole pairs of slices; false with fewer than two pairs.</summary>
		/// <param name="margin">Twice the standard error of the difference: a difference smaller than this shows nothing.</param>
		internal bool TryResult(out double first, out double second, out double margin, out int pairs)
		{
			first = second = margin = 0.0;
			pairs = shares.Count / 2;
			if (pairs < 2)
			{
				return false;
			}
			double difference = 0.0, squares = 0.0;
			for (int i = 0; i < pairs; i++)
			{
				bool swapped = IsSecond(i * 2);
				double a = shares[i * 2 + (swapped ? 1 : 0)], b = shares[i * 2 + (swapped ? 0 : 1)];
				first += a;
				second += b;
				difference += b - a;
				squares += (b - a) * (b - a);
			}
			first /= pairs;
			second /= pairs;
			double mean = difference / pairs;
			double variance = Math.Max(0.0, squares / pairs - mean * mean) * pairs / (pairs - 1);
			margin = 2.0 * Math.Sqrt(variance / pairs);
			return true;
		}

		/// <summary>The line the run's report carries.</summary>
		public string Describe(string firstName, string secondName)
		{
			if (!TryResult(out double first, out double second, out double margin, out int pairs))
			{
				return $"Switches compared ({firstName} against {secondName}): the run was too short.";
			}
			return string.Format(CultureInfo.InvariantCulture,
				"Switches compared over {0} pairs of {1:0} s slices, main thread: {2} {3:0.00}% of a core, {4} {5:0.00}%; the second {6:+0.00;-0.00} points, give or take {7:0.00}.",
				pairs, SliceSeconds, firstName, first, secondName, second, second - first, margin);
		}

		/// <summary>The main thread's processor time so far, in seconds; false where the system does not tell.</summary>
		public static bool TryReadMainThread(out double seconds)
		{
			seconds = 0.0;
			try
			{
				// The process's own number is its first thread's, the main one. Nanoseconds on a processor come first.
				mainThreadPath ??= $"/proc/self/task/{System.Diagnostics.Process.GetCurrentProcess().Id}/schedstat";
				string text = File.ReadAllText(mainThreadPath);
				int end = text.IndexOf(' ');
				if (end <= 0 || !long.TryParse(text.Substring(0, end), NumberStyles.Integer, CultureInfo.InvariantCulture, out long nanoseconds))
				{
					return false;
				}
				seconds = nanoseconds * 1e-9;
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		private static string mainThreadPath;
	}
}
