using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.Dungeons.DungeonsModule))]

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The Dungeons module: dungeons built from kits, authored in the editor or made when they are entered. An authored one is
	/// an ordinary world scene; for the others the server half of the module makes the dungeon and its creatures.
	/// </summary>
	public sealed class DungeonsModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "dungeons";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
		}
	}
}
