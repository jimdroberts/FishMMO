using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.TutorialModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The Tutorial module: a short playable prologue for each playable race, in one scene everybody shares and nobody meets
	/// anybody in. It teaches moving, equipping, fighting, abilities and their parts, trading and the windows, and ends at the
	/// starting location picked at creation. See the module's README.
	/// </summary>
	public sealed class TutorialModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "tutorial";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			if (builder.Side == SimulationSide.Server)
			{
				builder.Archetype(Archetypes.Player).Add(() => new TutorialProgress());
			}
		}
	}
}
