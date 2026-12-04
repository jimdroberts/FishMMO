using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Prey's "attacking" state: it never attacks, it runs. Slotted as a prey archetype's AttackingState, so everything that
	/// sends an NPC into a fight sends prey into flight instead: being hit (OnThreatReceived), a herd-mate's alarm (the
	/// spawner's pack, NPCGroup.AlertGroup) and its own search noticing a threat (WildlifeRules.Notices).
	/// </summary>
	/// <remarks>
	/// It never turns to fight and never gives up because it is cornered or tired: while any threat is within the species'
	/// safe distance it keeps running, away from all of them at once (<see cref="WildlifeRules.FleeHeading"/>), trying
	/// other directions when the way is blocked. Only when nothing threatening is in range does it calm down, and it settles
	/// where it is (its home moves there) rather than walking back into what it ran from.
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="WildlifeFleeStateLogic"/> (states as data, see the AI README), which the
	/// Wildlife module registers for this variant; the overrides here forward to it. Nothing per NPC is kept on this asset,
	/// which every prey of its kind shares: the threat positions a flight weighs are per-call scratch in the logic.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New Wildlife Flee State", menuName = "FishMMO/Character/NPC/AI/Wildlife Flee State", order = 0)]
	public class WildlifeFleeState : BaseAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.WildlifeFlee;

		/// <summary>The attacking family's entry, then off at a run (<see cref="WildlifeFleeStateLogic.Enter"/>).</summary>
		public override void Enter(AIController controller)
		{
			WildlifeFleeStateLogic.Enter(controller, this);
		}

		/// <summary>The attacking family's exit (<see cref="WildlifeFleeStateLogic.Exit"/>).</summary>
		public override void Exit(AIController controller)
		{
			WildlifeFleeStateLogic.Exit(controller, this);
		}

		/// <summary>The nearest threat is the one to watch (<see cref="WildlifeFleeStateLogic.PickTarget"/>).</summary>
		public override void PickTarget(AIController controller, List<ICharacter> targets)
		{
			WildlifeFleeStateLogic.PickTarget(controller, this, targets);
		}

		/// <summary>Keeps running from every threat in range, or calms down (<see cref="WildlifeFleeStateLogic.Update"/>).</summary>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			WildlifeFleeStateLogic.Update(controller, this, deltaTime);
		}
	}
}
