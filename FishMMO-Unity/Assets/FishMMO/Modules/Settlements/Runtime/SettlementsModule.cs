using System.Collections.Generic;
using FishMMO.Core;

[assembly: GameModule(typeof(FishMMO.Shared.SettlementsModule))]

namespace FishMMO.Shared
{
	/// <summary>
	/// The Settlements module: which race holds each settlement of the world (villages, towns, cities, ports...), a town
	/// occupied by another race or sacked, the service a player gets there by their standing with its holders, and the
	/// names the map, the region toast and the waypoints show for a town that changed hands, and the raids by which towns
	/// change hands (hostile camps grow strong and march on the nearest enemy town). The settlements themselves
	/// (the scenes' <see cref="ScenePointOfInterest"/> sites and what is built on them) stay in the world; this module
	/// answers who holds them. See the module's README.
	/// </summary>
	public sealed class SettlementsModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "settlements";

		private static readonly string[] dependencies = { FishMMO.Shared.NameGeneration.NamingModule.ModuleId, FactionsModule.ModuleId };

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override IReadOnlyList<string> Dependencies => dependencies;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
		}
	}
}
