namespace FishMMO.Shared
{
	/// <summary>
	/// Wakes a server-stepped NPC that sleeps out of the tick (<see cref="ServerStepSchedule"/>), so its next step runs at once.
	/// </summary>
	public interface IServerStepWaker
	{
		/// <summary>The NPC steps again from now on. Does nothing while it is awake.</summary>
		void WakeServerStep();
	}

	/// <summary>
	/// A predicted controller that can say when an NPC's server step next has work for it, so an NPC with nothing due
	/// sleeps out of the tick until then (<see cref="ServerStepSchedule"/>) instead of being stepped every tick.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Server only, NPCs only: the server steps an NPC itself (<see cref="CharacterPredictionController"/>), so these calls
	/// come from that step and nowhere else. A player's predicted replicate never asks them and never skips a tick.
	/// </para>
	/// <para>
	/// <b>The contract.</b> Between now and the tick it reports, stepping this controller would change nothing anyone can
	/// see, provided nothing from outside touches the character: anything that does (damage, a heal, a buff landing)
	/// wakes the NPC through the <see cref="IServerStepWaker"/> it was bound to. A controller that cannot promise that for
	/// some state answers 0 while that state lasts, and the NPC stays awake.
	/// </para>
	/// <para>
	/// A predicted controller on an NPC that does not implement this keeps the NPC awake (it may need every tick).
	/// </para>
	/// </remarks>
	public interface IServerStepTimed
	{
		/// <summary>
		/// Ticks from <paramref name="tick"/> until this controller next needs a step: 0 for this very tick (busy), or
		/// <see cref="ServerStepDue.Never"/> when nothing is scheduled. Must not allocate.
		/// </summary>
		/// <param name="tick">The server tick the NPC just stepped (or skipped) on.</param>
		/// <returns>The delay in ticks.</returns>
		uint TicksUntilServerStepDue(uint tick);

		/// <summary>
		/// Called before the controllers run on a step that follows one or more ticks on which they did not (the NPC slept
		/// or skipped), so a schedule that advances on every tick can move past the ticks it slept through.
		/// </summary>
		/// <param name="tick">The tick about to be stepped.</param>
		void OnServerStepResumed(uint tick);

		/// <summary>
		/// Gives the controller the NPC's waker while it steps from a <see cref="ServerStepSchedule"/>, and null when it
		/// leaves. A bound controller wakes the NPC whenever something outside its step changes its state.
		/// </summary>
		/// <param name="waker">The waker, or null.</param>
		void BindServerStep(IServerStepWaker waker);
	}

	/// <summary>Delays for <see cref="IServerStepTimed.TicksUntilServerStepDue"/>.</summary>
	public static class ServerStepDue
	{
		/// <summary>Nothing scheduled: only a wake or the periodic look steps the NPC again.</summary>
		public const uint Never = uint.MaxValue;

		/// <summary>Due this very tick: the NPC keeps stepping.</summary>
		public const uint Now = 0u;

		/// <summary>The delay from <paramref name="tick"/> to <paramref name="dueTick"/>; 0 when it is due or past (wrap-safe).</summary>
		/// <param name="tick">The tick now.</param>
		/// <param name="dueTick">The tick something is due on.</param>
		/// <returns>The delay in ticks.</returns>
		public static uint Until(uint tick, uint dueTick)
		{
			int delta = (int)(dueTick - tick);
			return delta <= 0 ? 0u : (uint)delta;
		}

		/// <summary>The sooner of two delays.</summary>
		/// <param name="a">A delay.</param>
		/// <param name="b">Another.</param>
		/// <returns>The smaller.</returns>
		public static uint Min(uint a, uint b) => a < b ? a : b;
	}
}
