using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.PlayerStepModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The player-state stage's bookkeeping as a module: gives every player its <see cref="PlayerStep"/>, which the
	/// prediction controller fills when the player's tick is held for the motor batch and the stage's systems read
	/// (<see cref="CoreStages.PlayerState"/>).
	/// </summary>
	public sealed class PlayerStepModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "player-step";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			builder.Archetype(Archetypes.Player).Add(new PlayerStep());
		}
	}
}
