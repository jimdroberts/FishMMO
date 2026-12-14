namespace FishMMO.Shared
{
	/// <summary>
	/// Tells a reader when the set of buffs changes, for answers drawn from the set that are read far more often than the set
	/// changes (the mount a character rides, asked by the motor every tick).
	/// </summary>
	public partial class BuffController
	{
		/// <summary>
		/// Raised by every change to the set of buffs: exactly when <see cref="TryGetSetVersion"/>'s count rises (each add and
		/// removal, and each hand-out of <see cref="Buffs"/>). A reader that keeps an answer drawn from the set and drops it
		/// here never has to look at this controller while the set stands still. Never raised for a change to a held buff's
		/// timers.
		/// </summary>
		public event System.Action BuffSetChanged;

		/// <summary>Tells <see cref="BuffSetChanged"/>'s listeners (<see cref="NoteSetChanged"/>).</summary>
		private void TellBuffSetChanged()
		{
			BuffSetChanged?.Invoke();
		}
	}
}
