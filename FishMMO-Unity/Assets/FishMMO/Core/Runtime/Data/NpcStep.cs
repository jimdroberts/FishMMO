namespace FishMMO.Core
{
	/// <summary>
	/// An NPC's step this server tick, as the NPC-state stage sees it: which tick it steps, and whether the stage steps the
	/// NPC's state at all. The NPC counterpart of <see cref="PlayerStep"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Written on the main thread by the NPC's prediction controller in the first half of a split server step (the
	/// controllers ordered below <see cref="PlayerStepRules.ResumeOrder"/>), read by the stage's systems on the workers,
	/// and cleared in the second half. A system steps an entity only when <see cref="NpcStepRules.IsStaged"/> says this tick
	/// is that NPC's staged step.
	/// </para>
	/// <para>
	/// An NPC's step is never a replay and always carries the server's own input, and its replicate tick is the server's
	/// tick; so a staged NPC step reads to the state rules exactly as a batched player step does
	/// (<see cref="NpcStepRules.AsPlayerStep"/>). An NPC whose step is skipped (quiet, nothing due) or napping is never
	/// marked, so no stage touches it: napping is decided as before.
	/// </para>
	/// </remarks>
	public struct NpcStep
	{
		/// <summary>The server tick the step was recorded on (the tick the stage runs on).</summary>
		public uint ServerTick;

		/// <summary>The tick the NPC's step simulates (the server's own for an NPC).</summary>
		public uint Tick;

		/// <summary>1 when the stage steps this NPC's state on <see cref="ServerTick"/>.</summary>
		public byte Staged;

		/// <summary>1 when the step carried input (always, for an NPC's server step).</summary>
		public byte Created;
	}

	/// <summary>Reading and writing an <see cref="NpcStep"/>. Pure.</summary>
	public static class NpcStepRules
	{
		/// <summary>
		/// The stage number of the NPC-state stage (<see cref="GameSystem.Stage"/>, or a player-state system's
		/// <see cref="GameSystem.SecondStage"/>): on the server, run once per tick by the NPCs' step schedule between the two
		/// halves of every staged NPC step, at the same point of each NPC's controllers as the player-state stage
		/// (<see cref="PlayerStepRules.Stage"/>) sits in a player's. The engine side names it <c>CoreStages.NpcState</c>.
		/// </summary>
		public const int Stage = 41;

		/// <summary>True when <paramref name="step"/> is a staged step the NPC-state stage runs on <paramref name="serverTick"/>.</summary>
		public static bool IsStaged(in NpcStep step, uint serverTick) =>
			step.Staged != 0 && step.ServerTick == serverTick;

		/// <summary>Marks the step the stage steps on <paramref name="serverTick"/>.</summary>
		public static void Mark(ref NpcStep step, uint serverTick, uint tick, bool created)
		{
			step.ServerTick = serverTick;
			step.Tick = tick;
			step.Created = created ? (byte)1 : (byte)0;
			step.Staged = 1;
		}

		/// <summary>Ends the mark once the step is finished, so nothing later reads it as current.</summary>
		public static void Clear(ref NpcStep step)
		{
			step.Staged = 0;
		}

		/// <summary>
		/// The step as the player-state rules read one (<see cref="PlayerStepRules.IsBatched"/> and the rules that take a
		/// <see cref="PlayerStep"/>): batched exactly when this step is staged, on the same server tick and tick.
		/// </summary>
		public static PlayerStep AsPlayerStep(in NpcStep step) => new PlayerStep
		{
			ServerTick = step.ServerTick,
			Tick = step.Tick,
			Batched = step.Staged,
			Created = step.Created,
		};
	}

	/// <summary>
	/// The state stages' shared question, for a system serving both the players' stage and the NPCs'
	/// (<see cref="GameSystem.SecondStage"/>): which tick, if any, the stage being run steps an entity. Pure; safe on a
	/// worker (reads only).
	/// </summary>
	public static class StateStepRules
	{
		/// <summary>
		/// The step <paramref name="entity"/> takes in the stage <paramref name="tick"/> runs, as a <see cref="PlayerStep"/>:
		/// in the NPC-state stage (<see cref="NpcStepRules.Stage"/>) its staged NPC step, in any other its batched player
		/// step. Each stage reads only its own marker, so neither steps the other's entities. False when it has none this tick.
		/// </summary>
		/// <param name="tick">The tick and stage being run (<see cref="TickContext.Stage"/>).</param>
		/// <param name="players">The world's <see cref="PlayerStep"/> store.</param>
		/// <param name="npcs">The world's <see cref="NpcStep"/> store.</param>
		/// <param name="entity">The entity.</param>
		/// <param name="step">The step, batched on the tick, when found.</param>
		/// <returns>True when the stage steps the entity.</returns>
		public static bool TryGetStep(in TickContext tick, ComponentStore<PlayerStep> players, ComponentStore<NpcStep> npcs, Entity entity, out PlayerStep step)
		{
			if (tick.Stage == NpcStepRules.Stage)
			{
				if (npcs != null && npcs.TryGetIndex(entity, out int npc) && NpcStepRules.IsStaged(in npcs.At(npc), tick.Tick))
				{
					step = NpcStepRules.AsPlayerStep(in npcs.At(npc));
					return true;
				}
			}
			else if (players != null && players.TryGetIndex(entity, out int player) && PlayerStepRules.IsBatched(in players.At(player), tick.Tick))
			{
				step = players.At(player);
				return true;
			}
			step = default;
			return false;
		}
	}
}
