using System;

namespace FishMMO.Shared
{
	/// <summary>
	/// Which kind of tick a part is simulating (<see cref="IPredictableController.OnReplicate"/>): the flags FishNet's prediction
	/// passed, kept so the parts' tests read as they did. <see cref="CharacterPredictionController"/> makes them from the Nucleus
	/// step's <c>SimulationContext</c>.
	/// </summary>
	[Flags]
	public enum ReplicateState : byte
	{
		/// <summary>No tick.</summary>
		Invalid = 0,
		/// <summary>A tick run as time moved on: a live tick, or the server's step of a client's tick.</summary>
		Ticked = 1 << 0,
		/// <summary>A tick run again by a reconcile's replay.</summary>
		Replayed = 1 << 1,
		/// <summary>The tick's input exists: it was written by the controlling client, not left at default for a lost tick.</summary>
		Created = 1 << 2,
	}

	/// <summary>Tests of <see cref="ReplicateState"/>, under FishNet's names.</summary>
	public static class ReplicateStateExtensions
	{
		/// <summary>True for any tick.</summary>
		public static bool IsValid(this ReplicateState value) => value != ReplicateState.Invalid;

		/// <summary>True for a tick run as time moved on.</summary>
		public static bool ContainsTicked(this ReplicateState value) => value.FastContains(ReplicateState.Ticked);

		/// <summary>True when the tick's input exists.</summary>
		public static bool ContainsCreated(this ReplicateState value) => value.FastContains(ReplicateState.Created);

		/// <summary>True for a replayed tick.</summary>
		public static bool ContainsReplayed(this ReplicateState value) => value.FastContains(ReplicateState.Replayed);

		/// <summary>True for a live tick with input.</summary>
		public static bool IsTickedCreated(this ReplicateState value) => value == (ReplicateState.Ticked | ReplicateState.Created);

		/// <summary>True for a server tick whose input never arrived.</summary>
		public static bool IsTickedNonCreated(this ReplicateState value) => value == ReplicateState.Ticked;

		/// <summary>True for a replayed tick with input.</summary>
		public static bool IsReplayedCreated(this ReplicateState value) => value == (ReplicateState.Replayed | ReplicateState.Created);

		/// <summary>
		/// True for a replayed tick with no input: FishNet's observer-forwarded tick beyond the newest input. Never
		/// produced; kept so the parts' tests compile unchanged.
		/// </summary>
		public static bool IsFuture(this ReplicateState value) => value == ReplicateState.Replayed;

		/// <summary>True when every flag of <paramref name="part"/> is set in <paramref name="whole"/>.</summary>
		public static bool FastContains(this ReplicateState whole, ReplicateState part) => (whole & part) == part;
	}
}
