namespace FishMMO.Shared
{
	/// <summary>
	/// A predicted controller whose live server step the player-state stage can take over (<c>CoreStages.PlayerState</c>):
	/// on a batched step, the prediction controller asks it before calling <see cref="IPredictableController.OnReplicate"/>,
	/// and does not call it when it hands the step over. The stage's Core systems then step its state for every batched
	/// player together, on the workers, with the same rules the controller runs everywhere else.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Asked only on a dedicated server's live step whose motor was held for the batch (the <c>PlayerStep</c> component is
	/// marked batched first): never on a client, a replay, a host's own player or an NPC.
	/// </para>
	/// <para>
	/// The controller keeps whatever per-tick bookkeeping its other paths read (the last replicate tick, say) in
	/// <see cref="HandOffToStage"/>, which runs on the main thread; it answers false whenever its state is not yet one the
	/// systems can step (before its first replicate, for instance), and the step runs through it as before. A controller
	/// ordered below <c>PlayerStepRules.ResumeOrder</c> has its state stepped later in the tick than its own order (after
	/// equipment); it hands over only state nothing in between reads or writes.
	/// </para>
	/// </remarks>
	public interface IPlayerStateStaged
	{
		/// <summary>
		/// True when the stage steps this controller's state for the replicate tick <paramref name="tick"/>, so its
		/// <see cref="IPredictableController.OnReplicate"/> is not called for it. Main thread.
		/// </summary>
		bool HandOffToStage(uint tick, bool created);

		/// <summary>
		/// The controller's sleep handle on this character (<see cref="PlayerStateWake"/>), given when the prediction controller
		/// finds its controllers (again on each discovery; a pooled character keeps it). A controller that never sleeps ignores it.
		/// </summary>
		void BindWake(PlayerStateWake wake);
	}
}
