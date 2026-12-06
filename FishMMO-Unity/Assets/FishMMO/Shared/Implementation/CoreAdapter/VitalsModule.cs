using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.VitalsModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// Characters' vitals as a module: gives every player and NPC its <see cref="CharacterVitals"/> (the resources'
	/// regeneration state the attribute controller steps), and on the server steps every batched player's vitals in the
	/// player-state stage (<see cref="VitalsStageSystem"/>, <see cref="CoreStages.PlayerState"/>).
	/// </summary>
	public sealed class VitalsModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "vitals";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			// Plain numbers, nothing shared between entities: one default value serves every entity.
			builder.Archetype(Archetypes.Player).Add(new CharacterVitals());
			builder.Archetype(Archetypes.Npc).Add(new CharacterVitals());
			// The ticks between regeneration beats of every batched player, on the workers.
			builder.AddSystem(SimulationSide.Server, () => new VitalsStageSystem());
		}
	}
}
