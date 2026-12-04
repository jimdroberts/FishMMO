using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Pet combat preset. A plain melee-tuned attacking state with pet-appropriate defaults.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Behaviourless by design. Everything that makes a pet's combat different from a wild NPC's —
	/// leashing to a moving owner and returning to heel instead of wandering off — lives in
	/// <see cref="BaseAttackingState"/> and applies to <em>any</em> attacking state a pet is
	/// given. That matters: it means a pet healer can use
	/// <see cref="HealerAttackingState"/> and a pet tank can use
	/// <see cref="DefenderAttackingState"/> and both still behave like pets, which would be
	/// impossible if the pet rules lived in a subclass they would have to inherit from instead.
	/// </para>
	/// <para>
	/// Use this asset type for a straightforward melee pet; use the archetype states directly for
	/// anything else.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Pet Attacking State", menuName = "FishMMO/Character/NPC/AI/Pet Attacking State", order = 7)]
	public class PetAttackingState : BaseAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.PetAttacking;

		/// <summary>
		/// The variant's logic as the Pets module registers it (<see cref="PetsServerModule"/>): the attacking family's own
		/// (<see cref="AttackingStateLogic"/>), which runs its base flavour for a module variant, because a pet's attacking
		/// state is tuning only. Made once, so a dispatch allocates nothing.
		/// </summary>
		public static readonly AIStateHooks Hooks = new AIStateHooks
		{
			Enter = (controller, settings) => AttackingStateLogic.Enter(controller, (BaseAttackingState)settings, AIAttackVariant.PetAttacking),
			Exit = (controller, settings) => AttackingStateLogic.Exit(controller, (BaseAttackingState)settings, AIAttackVariant.PetAttacking),
			Update = (controller, settings, deltaTime) => AttackingStateLogic.Update(controller, (BaseAttackingState)settings, AIAttackVariant.PetAttacking, deltaTime),
			PickTarget = (controller, settings, targets) => AttackingStateLogic.PickTarget(controller, (BaseAttackingState)settings, AIAttackVariant.PetAttacking, targets),
		};

		/// <summary>
		/// Seeds pet-appropriate defaults when the asset is first created or reset.
		/// </summary>
		private void Reset()
		{
			PreferredDistance = 0f;
			MinComfortDistance = 0f;
			AttackCooldown = 1.2f;
			TargetReevaluationRate = 2.0f;
			OwnerLeashRange = 30.0f;

			// A pet is not on a spawn-point leash; the owner leash above is what bounds it.
			LeashUpdateRate = 0f;
		}
	}
}
