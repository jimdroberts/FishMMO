namespace FishMMO.Shared
{
	/// <summary>
	/// The stage numbers this game's Core systems run at (<see cref="FishMMO.Core.GameSystem.Stage"/>): points inside the
	/// network tick that a phase cannot reach, each run by the code that owns that point (<see cref="CoreWorldHost.RunStage"/>).
	/// </summary>
	public static class CoreStages
	{
		/// <summary>The observer visibility pass: who each viewer is sent, at what rate (after the tick's movement).</summary>
		public const int Visibility = 10;

		/// <summary>The lag-compensation recording pass: hit poses for the tick just stepped.</summary>
		public const int HitPoses = 20;

		/// <summary>The players' held motor steps, between the first and the last part of their tick.</summary>
		public const int PlayerMotors = 30;

		/// <summary>
		/// The players' state after their motors (resources, cooldowns, buff timers), between the controllers ordered below
		/// <see cref="FishMMO.Core.PlayerStepRules.ResumeOrder"/> and the rest (<see cref="FishMMO.Core.PlayerStep"/>).
		/// </summary>
		public const int PlayerState = FishMMO.Core.PlayerStepRules.Stage;

		/// <summary>
		/// The NPCs' state, run by the NPCs' step schedule between the two halves of every staged NPC step: the same point
		/// of an NPC's controllers as <see cref="PlayerState"/> is of a player's (<see cref="FishMMO.Core.NpcStep"/>). A
		/// player-state system serves NPCs too by naming it as its <see cref="FishMMO.Core.GameSystem.SecondStage"/>.
		/// </summary>
		public const int NpcState = FishMMO.Core.NpcStepRules.Stage;
	}
}
