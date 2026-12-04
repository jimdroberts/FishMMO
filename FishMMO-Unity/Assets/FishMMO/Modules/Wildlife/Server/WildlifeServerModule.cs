using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer.AI;

[assembly: GameModule(typeof(FishMMO.Server.WildlifeServerModule))]

namespace FishMMO.Server
{
	/// <summary>
	/// The Wildlife module's server half: registers prey's flight (<see cref="AIAttackVariant.WildlifeFlee"/>) with the
	/// brain's state dispatch (states as data, see the NPCs AI README), so the brain host runs it by kind and variant with
	/// no virtual call.
	/// </summary>
	/// <remarks>
	/// The NPCs module never names the Wildlife module: the variant is only a number to it, and its logic arrives here,
	/// through <see cref="AIStateDispatch.Register"/>, when the server world installs its modules. A brain that runs before
	/// (or without) the install still behaves the same: the asset's own overrides forward to the same static logic.
	/// </remarks>
	public sealed class WildlifeServerModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "wildlife.server";

		private static readonly string[] dependencies = { FishMMO.Shared.WildlifeModule.ModuleId, NpcsServerModule.ModuleId };

		/// <inheritdoc />
		public override string Id => ModuleId;

		/// <inheritdoc />
		public override IReadOnlyList<string> Dependencies => dependencies;

		/// <inheritdoc />
		public override void Install(ModuleBuilder builder)
		{
			if ((builder.Side & SimulationSide.Server) != 0)
			{
				RegisterStates();
			}
		}

		/// <summary>Registers <see cref="WildlifeFleeStateLogic"/> for its variant. Idempotent: registering again replaces.</summary>
		/// <returns>False when the dispatch refused it (it then runs through its asset's overrides).</returns>
		public static bool RegisterStates()
		{
			bool registered = AIStateDispatch.Register(AIStateKind.Attacking, WildlifeFleeStateLogic.Hooks, (int)AIAttackVariant.WildlifeFlee);
			if (!registered)
			{
				FishMMO.Logging.Log.Warning("WildlifeServerModule", "The wildlife flee state could not be registered with the AI state dispatch; it runs through its asset.");
			}
			return registered;
		}
	}
}
