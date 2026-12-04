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
			}
			if (!TryParse(value, JobsUtility.JobWorkerMaximumCount, out int count))
			{
				return $"Job workers: {JobsUtility.JobWorkerCount} (default).";
			}
			JobsUtility.JobWorkerCount = count;
			return $"Job workers: {JobsUtility.JobWorkerCount} (set; default {Default}, maximum {JobsUtility.JobWorkerMaximumCount}).";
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
