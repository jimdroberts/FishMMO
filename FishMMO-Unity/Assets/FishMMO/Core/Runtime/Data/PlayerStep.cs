namespace FishMMO.Core
{
	/// <summary>
	/// A player's step this server tick, as the player-state stage sees it: which of the player's replicate ticks the
	/// tick steps, how, and whether the stage steps the player's state at all.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Written on the main thread by the player's prediction controller when its tick is held for the motor batch, before
	/// the stage runs; read by the stage's systems on the workers. A system steps an entity only when
	/// <see cref="PlayerStepRules.IsBatched"/> says this tick is that entity's batched step: the server's own tick, a live
	/// step (never a replay), with no local player on this peer to announce changes to.
	/// </para>
	/// <para>
	/// Every other step (a client's prediction, a replay, an NPC, a host's own player, a server tick that was not batched)
	/// keeps the per-character path through the controllers, which run the same Core rules.
	/// </para>
	/// </remarks>
	public struct PlayerStep
	{
		/// <summary>The server tick the step was recorded on (the tick the stage runs on).</summary>
		public uint ServerTick;

		/// <summary>The player's replicate tick the step simulates: the tick every rule compares against.</summary>
		public uint Tick;

		/// <summary>The replicate state's flags, as the engine numbers them.</summary>
		public int State;

		/// <summary>1 when the stage steps this player's state on <see cref="ServerTick"/>.</summary>
		public byte Batched;

		/// <summary>1 when the step carried the player's input (the replicate was created, not run on default data).</summary>
		public byte Created;

		/// <summary>
		/// The replicate tick of the player's newest batched step, kept after the step ends (<see cref="Tick"/> is the current
		/// step's): what a controller that slept through batched steps (<c>PlayerStateWake</c>) brings its bookkeeping up to.
		/// </summary>
		public uint LastBatchedTick;

		/// <summary>1 once the player has had a batched step (<see cref="LastBatchedTick"/> is set).</summary>
		public byte HasBatchedTick;
	}

	/// <summary>Reading a <see cref="PlayerStep"/>. Pure.</summary>
	public static class PlayerStepRules
	{
		/// <summary>
		/// The stage number of the player-state stage (<see cref="GameSystem.Stage"/>): on the server, after every batched
		/// player's controllers ordered below <see cref="ResumeOrder"/> have run for the tick, before any at or above it.
		/// Engine-free module systems use this; the engine side names it <c>CoreStages.PlayerState</c>.
		/// </summary>
		public const int Stage = 40;

		/// <summary>
		/// The first controller order that runs after the stage (the attributes, 95): the stage sits where equipment (93)
		/// has changed the attributes and regeneration has not yet read them.
		/// </summary>
		public const int ResumeOrder = 95;

		/// <summary>True when <paramref name="step"/> is a batched step the player-state stage runs on <paramref name="serverTick"/>.</summary>
		public static bool IsBatched(in PlayerStep step, uint serverTick) =>
			step.Batched != 0 && step.ServerTick == serverTick;
	}
}
