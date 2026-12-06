using FishMMO.Core;
using FishMMO.Shared;

[assembly: GameModule(typeof(FishMMO.Shared.BuffsModule))]
// The controllers are parts every such character gets as it wakes; no prefab authors them.
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.BuffController), typeof(FishMMO.Shared.Core.ICharacter))]
[assembly: FishMMO.Shared.CharacterPart(typeof(FishMMO.Shared.BuffVolumeController), typeof(FishMMO.Shared.Core.IPlayerCharacter))]

namespace FishMMO.Shared
{
	/// <summary>The Buffs module. See the module's README.</summary>
	public sealed class BuffsModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "buffs";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			/* Every player and NPC keeps the proof of when its buffs are next due, and its buffs' timers as rows, on its entity
			 * (the rows hold an array, so each entity gets its own set). The buffs themselves stay managed, with the
			 * controller, which writes the rows and fires every effect on the main thread in the character's own order. */
			builder.Archetype(Archetypes.Player).Add(default(FishMMO.Buffs.BuffDue));
			builder.Archetype(Archetypes.Npc).Add(default(FishMMO.Buffs.BuffDue));
			builder.Archetype(Archetypes.Player).Add(() => FishMMO.Buffs.BuffTimerSet.Create());
			builder.Archetype(Archetypes.Npc).Add(() => FishMMO.Buffs.BuffTimerSet.Create());
			// The proof of every batched player's timers after a step that changed them, on the workers (the player-state stage).
			builder.AddSystem(SimulationSide.Server, () => new FishMMO.Buffs.BuffDueSystem());
		}
	}
}
