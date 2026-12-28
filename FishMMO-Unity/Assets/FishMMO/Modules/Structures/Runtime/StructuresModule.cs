using FishMMO.Core;
using FishMMO.Shared.Core;

[assembly: GameModule(typeof(FishMMO.Shared.Structures.StructuresModule))]

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The Structures module: houses, shops, towers and barns planned from a seed and built from a kit of prefabs. The
	/// planning runs anywhere; the kit, the baking and the page they are made on are editor work. See the module's README.
	/// </summary>
	public sealed class StructuresModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "structures";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
		}
	}
}
