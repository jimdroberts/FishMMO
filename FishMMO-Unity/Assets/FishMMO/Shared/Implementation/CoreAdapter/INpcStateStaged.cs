namespace FishMMO.Shared
{
	/// <summary>
	/// A predicted controller whose part of an NPC's server step the NPC-state stage can take over (<see cref="CoreStages.NpcState"/>):
	/// on a staged NPC step, the NPC's prediction controller asks it before calling
	/// <see cref="IPredictableController.OnReplicate"/>, and does not call it when it hands the step over. A Core system
	/// registered for the stage (<see cref="FishMMO.Core.GameSystem.SecondStage"/>) then steps the state, with the same rules.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Separate from <see cref="IPlayerStateStaged"/> on purpose: a controller opts in for NPCs only when a system steps its
	/// state in the NPC-state stage, exactly as its own step would have at that point of the NPC's tick. Asked only on the
	/// server, for an NPC whose step stopped at the stage (its <see cref="FishMMO.Core.NpcStep"/> is marked first); never
	/// for a player, a client, or an NPC step that runs whole.
	/// </para>
	/// <para>
	/// Only a controller ordered below <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/> is asked, and its state is
	/// stepped later in the NPC's tick than its own order (after equipment): it hands over only state nothing in between
	/// reads or writes, in this NPC's step or in another NPC's first half.
	/// </para>
	/// </remarks>
	public interface INpcStateStaged
	{
		/// <summary>
		/// True when the NPC-state stage steps this controller's state for the NPC's step at <paramref name="tick"/>, so its
		/// <see cref="IPredictableController.OnReplicate"/> is not called for it. Main thread.
		/// </summary>
		bool HandOffToNpcStage(uint tick);
	}
}
