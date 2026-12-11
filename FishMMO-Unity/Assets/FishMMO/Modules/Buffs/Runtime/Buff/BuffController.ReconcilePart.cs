namespace FishMMO.Shared
{
	/// <summary>
	/// The reconcile's buff list is kept by the character between changes (<see cref="IKeptReconcilePart"/>): every change
	/// that can make <see cref="CreateReconcileSnapshot"/> answer another array is noted.
	/// </summary>
	/// <remarks>
	/// The snapshot is rebuilt only when it is marked dirty (<see cref="MarkSnapshotDirty"/>) or the set of buffs changes
	/// (an empty set answers no list; every add and removal goes through <see cref="NoteSetChanged"/>, as does handing the
	/// set out): both note the change.
	/// </remarks>
	public partial class BuffController : IKeptReconcilePart
	{
		/// <summary>Noted on every change to the reconcile's buff list.</summary>
		private ReconcilePartMark reconcilePart;

		/// <inheritdoc/>
		public void BindReconcilePart(IReconcilePartSink sink, int part)
		{
			reconcilePart.Bind(sink, part);
		}

		/// <summary>The snapshot no longer matches the buffs: built again on the next reconcile.</summary>
		private void MarkSnapshotDirty()
		{
			snapshotDirty = true;
			reconcilePart.Note();
		}
	}
}
