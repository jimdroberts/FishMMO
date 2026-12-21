namespace FishMMO.Shared
{
	/// <summary>
	/// The <see cref="IPredictableController.Order"/> of each of the character's parts: the order
	/// <see cref="CharacterPredictionController"/> calls them in on every tick, lowest first.
	/// </summary>
	/// <remarks>
	/// The order is the controller's, so it holds for a part that sits on a system of its own. The motor runs first so that
	/// every later part reads where it stands; a part
	/// ordered below <c>FishMMO.Core.PlayerStepRules.ResumeOrder</c> finishes before the player-state stage.
	/// </remarks>
	public static class PredictionOrder
	{
		/// <summary><see cref="KCCPlayer"/>.</summary>
		public const int Motor = 80;

		/// <summary>The weather exposure controller.</summary>
		public const int WeatherExposure = 83;

		/// <summary>The buff volume controller.</summary>
		public const int BuffVolume = 84;

		/// <summary>The buff controller.</summary>
		public const int Buffs = 85;

		/// <summary>The cooldown controller.</summary>
		public const int Cooldowns = 90;

		/// <summary>The equipment controller.</summary>
		public const int Equipment = 93;

		/// <summary>The character attribute controller.</summary>
		public const int Attributes = 95;

		/// <summary>The ability controller.</summary>
		public const int Abilities = 100;
	}
}
