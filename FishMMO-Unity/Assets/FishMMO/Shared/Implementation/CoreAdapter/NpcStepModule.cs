using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.NpcStepModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The NPC-state stage's bookkeeping as a module: gives every NPC its <see cref="NpcStep"/>, which the NPC's prediction
	/// controller marks in the first half of a split server step and the stage's systems read
	/// (<see cref="CoreStages.NpcState"/>, run by the NPCs' step schedule).
	/// </summary>
	public sealed class NpcStepModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "npc-step";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			builder.Archetype(Archetypes.Npc).Add(new NpcStep());
		}
	}
}
