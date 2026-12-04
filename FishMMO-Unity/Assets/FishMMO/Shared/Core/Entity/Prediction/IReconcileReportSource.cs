namespace FishMMO.Shared
{
	/// <summary>
	/// A controller whose reconcile can carry a one-shot report (an activation the server denied, a predicted spawn it
	/// did not make) and keeps that report's bookkeeping on every server tick.
	/// </summary>
	/// <remarks>
	/// The server only sends a reconcile on the ticks it flushes (the send interval) or when a one-shot report rides it.
	/// The character asks this first, so on the other ticks the reconcile is not built at all; only the report's
	/// bookkeeping runs, as it did when every tick built one.
	/// </remarks>
	public interface IReconcileReportSource
	{
		/// <summary>
		/// Server: advances this tick's report bookkeeping once and returns the flags the reconcile would carry (the
		/// Denied and NoSpawn bits among them). A second call in the same tick returns the same flags without advancing.
		/// </summary>
		int AdvanceReconcileReports();
	}
}
