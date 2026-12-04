using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer.AI;

[assembly: GameModule(typeof(FishMMO.Server.PetsServerModule))]

namespace FishMMO.Server
{
	/// <summary>
	/// The Pets module's server half: registers the pets' AI states with the brain's state dispatch (states as data, see the
	/// NPCs AI README), so the brain host runs them by kind with no virtual call.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The NPCs module never names the Pets module: <see cref="AIStateKind.PetIdle"/> and
	/// <see cref="AIAttackVariant.PetAttacking"/> are only numbers to it, and their logic arrives here, through
	/// <see cref="AIStateDispatch.Register"/>, when the server world installs its modules. A brain that runs before (or
	/// without) the install still behaves the same: the dispatch falls back to the asset's own methods, which forward to the
	/// same static logic.
	/// </para>
	/// </remarks>
	public sealed class PetsServerModule : GameModule
	{
		/// <summary>The module's id.</summary>
		public const string ModuleId = "pets.server";

		private static readonly string[] dependencies = { FishMMO.Shared.PetsModule.ModuleId, NpcsServerModule.ModuleId };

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

		/// <summary>
		/// Registers the pets' AI states: <see cref="PetIdleStateLogic"/> for the whole <see cref="AIStateKind.PetIdle"/>
		/// kind, and the <see cref="AIAttackVariant.PetAttacking"/> variant as the attacking family's own logic. Idempotent:
		/// registering again replaces.
		/// </summary>
		/// <returns>False when either could not be registered (it then runs through its asset).</returns>
		public static bool RegisterStates()
		{
			bool idle = AIStateDispatch.Register(AIStateKind.PetIdle, PetIdleStateLogic.Hooks);
			if (!idle)
			{
				FishMMO.Logging.Log.Warning("PetsServerModule", "The pet idle state could not be registered with the AI state dispatch; it runs through its asset.");
			}
			/* A pet's attacking state is tuning only: every pet rule (the owner leash, back to heel) lives in the attacking
			 * family's own logic, which this registers for the variant, so its rows run with no virtual call. */
			bool attacking = AIStateDispatch.Register(AIStateKind.Attacking, PetAttackingState.Hooks, (int)AIAttackVariant.PetAttacking);
			if (!attacking)
			{
				FishMMO.Logging.Log.Warning("PetsServerModule", "The pet attacking state could not be registered with the AI state dispatch; it runs through its asset.");
			}
			return idle && attacking;
		}
	}
}
