namespace FishMMO.Shared.Core
{
	/// <summary>
	/// A behaviour on a network object placed in a world scene that agrees to the object being parked: deactivated on the
	/// server while no player is near, and activated again before one can reach it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The scene server parks a scene-placed object only when every behaviour in its hierarchy implements this (the
	/// object's <c>NetworkSystemObject</c> marker and <c>NetworkInterestObject</c> aside). An object is therefore kept in the
	/// world unless everything on it has said parking is safe, so a new kind of object is never parked by accident: it has to
	/// opt in here.
	/// </para>
	/// <para>
	/// Implementing this is a promise about two things. Nothing reads it from far away by reference (a fast-travel
	/// destination, a list of plots for sale), since a parked object is inactive on the server. And it keeps no per-tick work
	/// that must go on while nobody is near, since a parked object runs none: its behaviours are disabled, their loop steps
	/// dropped.
	/// </para>
	/// <para>
	/// Parking deactivates the object on the server where it stands and leaves its systems started and streamed, so its
	/// fields and its component members are kept, and every client in the scene keeps showing it as it stood. The state a
	/// late arrival needs is also captured into the parked row (<see cref="TryCaptureParkedState"/>) and checked against the
	/// object as it wakes (<see cref="RestoreParkedState"/>): what a player sees on arrival is what the row says, whatever
	/// touched the inactive object in between.
	/// </para>
	/// </remarks>
	public interface IParkableSceneBehaviour
	{
		/// <summary>
		/// True when the object may leave the world now: at rest, with nothing under way that must finish where someone
		/// could see it (a door mid-swing, a pose not yet made solid).
		/// </summary>
		bool CanPark { get; }

		/// <summary>Writes the state a player arriving later must see, when this behaviour carries any.</summary>
		/// <param name="state">The state, when the method returns true.</param>
		/// <returns>True when this behaviour carries state; false leaves the parked row without any from it.</returns>
		bool TryCaptureParkedState(out ParkedSceneState state);

		/// <summary>
		/// Makes the object match <paramref name="state"/> as it wakes, before it is activated again.
		/// </summary>
		/// <param name="state">What <see cref="TryCaptureParkedState"/> wrote when the object parked.</param>
		/// <returns>True when the object differed and was changed to match; false when it already matched.</returns>
		bool RestoreParkedState(in ParkedSceneState state);
	}
}
