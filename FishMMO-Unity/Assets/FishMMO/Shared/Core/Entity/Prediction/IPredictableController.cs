namespace FishMMO.Shared
{
	/// <summary>
	/// Interface for controllers that participate in the unified character prediction pipeline.
	/// Implemented by subsystems (e.g., movement, abilities) that contribute to replicate/reconcile
	/// through <see cref="CharacterPredictionController"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A part never steps itself for prediction: the character's
	/// <see cref="CharacterPredictionController"/> calls every part, in <see cref="Order"/>, from its own fixed updates on
	/// the character's main system, on every tick that system is simulated (a live tick, a replayed one, the server's step of
	/// a client's tick).
	/// </para>
	/// <para>
	/// A part's input is its fields of <see cref="CharacterReplicateData"/>, and its validated state its fields of
	/// <see cref="CharacterReconcileData"/>: the controller keeps both in Nucleus members (Predict and Validate), so Nucleus
	/// sends the input, compares the result with the server's and restores it. State that is not a field of the reconcile
	/// (an array) lives in members of a component the part declares itself.
	/// </para>
	/// </remarks>
	public interface IPredictableController
	{
		/// <summary>
		/// Execution order for this controller during the prediction tick (<see cref="PredictionOrder"/>).
		/// Lower values run first. Movement should run before abilities so that
		/// camera/position state is fresh for ability aiming.
		/// </summary>
		int Order { get; }

		/// <summary>
		/// Populates this controller's portion of the unified input data (owner only).
		/// Called once per live tick before <see cref="OnReplicate"/>; never on a replayed tick, which reads the input it wrote.
		/// </summary>
		void PopulateInput(ref CharacterReplicateData input);

		/// <summary>
		/// Executes this controller's simulation for the current tick: live, replayed, or the server's step of the client's tick.
		/// </summary>
		/// <param name="input">The tick's input; default on a server tick whose input never arrived.</param>
		/// <param name="state"><see cref="ReplicateState.Ticked"/> | <see cref="ReplicateState.Created"/> on a live tick with input,
		/// <see cref="ReplicateState.Ticked"/> alone on a server tick whose input never arrived, <see cref="ReplicateState.Replayed"/> |
		/// <see cref="ReplicateState.Created"/> on a replayed tick.</param>
		void OnReplicate(ref CharacterReplicateData input, ReplicateState state);

		/// <summary>
		/// Writes this controller's state into the tick's reconcile data, once the tick has simulated, on every peer that
		/// simulated it: the server's values are what the client's are compared with.
		/// </summary>
		/// <remarks>Fill the data and nothing else (it runs on the predicting client too, and again on every replayed tick):
		/// once-a-tick server work belongs in <see cref="OnServerTick"/>, which also runs for characters that build no reconcile
		/// (NPCs).</remarks>
		void OnCreateReconcile(ref CharacterReconcileData reconcileData);

		/// <summary>
		/// Once-a-tick server work after this character's step: pushing its state to observers (resources, attributes,
		/// buffs). Called on the server for every character it simulates, players and NPCs alike, after
		/// <see cref="OnCreateReconcile"/> where there is one.
		/// </summary>
		void OnServerTick();

		/// <summary>
		/// False when <see cref="OnServerTick"/> does nothing, so it is never called: asked once, when the character's
		/// controllers are found. An empty hook called for every character on every tick was a cost of its own.
		/// </summary>
		bool RunsServerTick => true;

		/// <summary>
		/// Restores this controller's state from the server's authoritative reconcile data: called on the predicting client
		/// when Nucleus has restored the character to the server's values of <see cref="CharacterReconcileData.GetTick"/>,
		/// before the ticks after it are replayed.
		/// </summary>
		void OnReconcile(CharacterReconcileData rd);
	}
}
