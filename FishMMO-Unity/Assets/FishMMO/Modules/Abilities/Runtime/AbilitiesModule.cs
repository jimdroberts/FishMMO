using FishMMO.Core;
using FishMMO.Shared;

[assembly: GameModule(typeof(FishMMO.Shared.AbilitiesModule))]
// The controllers are parts every such character gets as it wakes; no prefab authors them.
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.AbilityController), typeof(FishMMO.Shared.Core.ICharacter))]
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.CooldownController), typeof(FishMMO.Shared.Core.ICharacter))]

namespace FishMMO.Shared
{
	/// <summary>The Abilities module. See the module's README.</summary>
	public sealed class AbilitiesModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "abilities";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			// Every player and NPC keeps its cooldowns on its entity; each its own set (the set holds an array).
			builder.Archetype(Archetypes.Player).Add(() => FishMMO.Abilities.CooldownSet.Create());
			builder.Archetype(Archetypes.Npc).Add(() => FishMMO.Abilities.CooldownSet.Create());
			// And its activation state as the ability controller last published it (plain numbers: one default serves all).
			builder.Archetype(Archetypes.Player).Add(FishMMO.Abilities.AbilityActivation.Idle);
			builder.Archetype(Archetypes.Npc).Add(FishMMO.Abilities.AbilityActivation.Idle);
			// The live server step of every batched player's cooldown expiry, on the workers (the player-state stage).
			builder.AddSystem(SimulationSide.Server, () => new FishMMO.Abilities.CooldownExpirySystem());
		}
	}
}
