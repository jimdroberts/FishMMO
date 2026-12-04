namespace FishMMO.Core
{
	/// <summary>A piece of a system loop: rows <paramref name="start"/> (inclusive) to <paramref name="end"/> (exclusive).</summary>
	/// <param name="start">The first row.</param>
	/// <param name="end">One past the last row.</param>
	public delegate void RangeJob(int start, int end);

	/// <summary>
	/// Runs a system loop, split into ranges a host may run in parallel.
	/// </summary>
	/// <remarks>
	/// Core never threads anything itself. A system written against this splits its loop into independent ranges; the
	/// host decides how they run: <see cref="InlineJobRunner"/> runs them in order on the calling thread (every host today,
	/// and always the browser client), and an engine adapter may run them across workers. A range must only write its own
	/// rows. Cache the <see cref="RangeJob"/> in the system rather than making a lambda per tick, which would allocate.
	/// </remarks>
	public interface IJobRunner
	{
		/// <summary>Runs <paramref name="job"/> over rows 0 to <paramref name="count"/>, in ranges of about <paramref name="batchSize"/>.</summary>
		/// <param name="count">Rows in the loop.</param>
		/// <param name="batchSize">Rows per range, as a hint.</param>
		/// <param name="job">The loop body for one range.</param>
		void For(int count, int batchSize, RangeJob job);
	}

	/// <summary>Runs every range on the calling thread, as one range.</summary>
	public sealed class InlineJobRunner : IJobRunner
	{
		/// <summary>The shared instance.</summary>
		public static readonly InlineJobRunner Instance = new InlineJobRunner();

		/// <inheritdoc />
		public void For(int count, int batchSize, RangeJob job)
		{
			if (count > 0)
			{
				job(0, count);
			}
		}
	}
}
