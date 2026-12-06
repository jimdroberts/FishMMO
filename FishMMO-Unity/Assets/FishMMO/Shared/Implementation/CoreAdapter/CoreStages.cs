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

		/// <summary>The players' state after their motors (resources, cooldowns, buff timers), before abilities.</summary>
		public const int PlayerState = 40;
	}
}
