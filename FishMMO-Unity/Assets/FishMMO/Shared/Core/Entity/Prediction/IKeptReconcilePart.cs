using System.Runtime.CompilerServices;

namespace FishMMO.Shared
{
	/// <summary>
	/// A controller whose part of the reconcile changes only when it says so: the character keeps what it wrote last and
	/// calls its <see cref="IPredictableController.OnCreateReconcile"/> again only after a change was noted
	/// (<see cref="ReconcilePartMark.Note"/>).
	/// </summary>
	/// <remarks>
	/// The promise is about the value <see cref="IPredictableController.OnCreateReconcile"/> would write: after a build, it
	/// writes the same thing (the very same arrays) until the controller notes a change. A controller whose part is read
	/// from state that others change behind its back cannot make it.
	/// </remarks>
	public interface IKeptReconcilePart
	{
		/// <summary>
		/// Server, main thread: from now on, note every change to this controller's part of the reconcile on
		/// <paramref name="sink"/> as <paramref name="part"/> (<see cref="ReconcilePartMark"/>).
		/// </summary>
		void BindReconcilePart(IReconcilePartSink sink, int part);
	}

	/// <summary>Where the changes of <see cref="IKeptReconcilePart"/> controllers are noted: the character that builds the reconcile.</summary>
	public interface IReconcilePartSink
	{
		/// <summary>The controller bound as <paramref name="part"/> may write another value than it last wrote. Any thread.</summary>
		void NoteReconcilePartChanged(int part);
	}

	/// <summary>
	/// What an <see cref="IKeptReconcilePart"/> controller holds of its binding: <see cref="Note"/> wherever its part may
	/// change. Unbound (a client, or before the first reconcile) it does nothing.
	/// </summary>
	public struct ReconcilePartMark
	{
		private IReconcilePartSink sink;
		private int part;

		/// <summary>Binds the mark (<see cref="IKeptReconcilePart.BindReconcilePart"/>).</summary>
		public void Bind(IReconcilePartSink sink, int part)
		{
			this.sink = sink;
			this.part = part;
		}

		/// <summary>Notes that the controller's part of the reconcile may have changed.</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Note()
		{
			IReconcilePartSink bound = sink;
			if (bound != null)
			{
				bound.NoteReconcilePartChanged(part);
			}
		}
	}
}
