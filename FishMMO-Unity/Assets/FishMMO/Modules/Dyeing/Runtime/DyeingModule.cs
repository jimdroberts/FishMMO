using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.DyeingModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The Dyeing module: the dye merchant, who dyes a piece of equipment any colour for a price and gives it its own colours
	/// back for nothing. The dye itself belongs to the item (<see cref="ItemDye"/>, <see cref="Item.Dye"/>) and stays in the
	/// core with how it is saved, sent and drawn. See the module's README.
	/// </summary>
	public sealed class DyeingModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "dyeing";

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
		}
	}
}
