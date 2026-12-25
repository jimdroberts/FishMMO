using Unity.Jobs.LowLevel.Unsafe;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// How many Unity job worker threads a scene server runs (SceneServer.cfg JobWorkerCount; unset keeps Unity's default
	/// of one per core less one).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The tick timer's CPU column showed the main thread mostly waiting on its own jobs: with 20 bot clients the physics
	/// transform sync took 6.6 ms of wall time a tick for 0.64 ms of CPU, because each job hand-off woke worker threads and
	/// the main thread then queued for a core behind every other thread on the machine. Several scene server processes
	/// on one machine each start a worker per core, so they compete the same way.
	/// </para>
	/// <para>
	/// With fewer workers a job's share runs on the main thread when it waits (with 0, every job runs there), which turns
	/// waits back into work. The right number is measured, not assumed: the minute "Tick phases" line shows wall against
	/// CPU for each setting.
	/// </para>
	/// </remarks>
	public static class ServerJobWorkers
	{
		/// <summary>The count Unity started with, before any setting applied.</summary>
		public static int Default { get; private set; } = -1;

		/// <summary>
		/// Applies the SceneServer.cfg value: a whole number from 0 up to the platform maximum (clamped), or nothing to keep
		/// the default. Returns a line for the log.
		/// </summary>
		public static string Configure(string value)
		{
			if (Default < 0)
			{
				Default = JobsUtility.JobWorkerCount;
				full = Default;
			}
			if (!TryParse(value, JobsUtility.JobWorkerMaximumCount, out int count))
			{
				return $"Job workers: {JobsUtility.JobWorkerCount} (default).";
			}
			JobsUtility.JobWorkerCount = count;
			full = count;
			return $"Job workers: {JobsUtility.JobWorkerCount} (set; default {Default}, maximum {JobsUtility.JobWorkerMaximumCount}).";
		}

		/// <summary>
		/// The load (the main thread's share of the tick budget) under which one worker is enough, and the one from which a
		/// quiet server takes all of them back.
		/// </summary>
		public const double QuietLoad = 0.10, WakeLoad = 0.15;

		/// <summary>The workers in use when the server is not quiet: the setting's, or Unity's own count.</summary>
		private static int full = -1;

		/// <summary>True while only one worker runs because there is little to do.</summary>
		public static bool Quiet { get; private set; }

		/// <summary>Whether a server that was <paramref name="quiet"/> is so at <paramref name="load"/>; never with a scene on its way.</summary>
		internal static bool NextQuiet(bool quiet, double load, bool scenesOpening) =>
			!scenesOpening && (quiet ? load < WakeLoad : load < QuietLoad);

		/// <summary>
		/// One worker while quiet, all of them otherwise. Main thread.
		/// </summary>
		/// <remarks>
		/// With a handful of players each job is a few microseconds of work, and waking threads for it cost more than the work:
		/// with 30 real players on two servers, five workers took 2.9% of a core and one took 1.1%, and the main threads were no
		/// busier. One rather than none: with none, what a scene builds in the background would run on the main thread.
		/// </remarks>
		public static void SetQuiet(bool quiet)
		{
			if (full < 0 || quiet == Quiet || (quiet && full <= 1))
			{
				return;
			}
			Quiet = quiet;
			FishMMO.Shared.UnityJobRunner.AlwaysInline = quiet;
			JobsUtility.JobWorkerCount = quiet ? 1 : full;
		}

		/// <summary>The setting's count, clamped to 0..<paramref name="maximum"/>; false when unset or not a number.</summary>
		internal static bool TryParse(string value, int maximum, out int count)
		{
			count = 0;
			if (string.IsNullOrWhiteSpace(value) || !int.TryParse(value.Trim(), out int parsed))
			{
				return false;
			}
			count = parsed < 0 ? 0 : parsed > maximum ? maximum : parsed;
			return true;
		}
	}
}
