using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A pet's out-of-combat state: heel near its owner, hold position on a Stay order, and enter
	/// combat when the pet's <see cref="PetStance"/> says it should.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Following is driven off <see cref="AIController.Home"/>, which for a pet resolves to its
	/// owner's live position. It is deliberately not driven off <see cref="AIController.Target"/> —
	/// that means "the thing I am fighting" everywhere else in the AI, and the two meanings cannot
	/// share one field. They used to, and the result was a pet that stopped following its owner
	/// permanently the moment a fight ended, because ending a fight clears the target.
	/// </para>
	/// <para>
	/// <b>Not getting stuck</b> is the other half of this state's job. A pet chases a player who
	/// runs through doorways, off ledges and around props, so it meets every NavMesh failure mode
	/// there is. Three layers handle it: a follow band so the pet is not repathing every tick, a
	/// stuck detector that walks it out of geometry, and a distance leash that teleports it when
	/// the owner has simply gone somewhere the pet cannot walk.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="PetIdleStateLogic"/>, static functions over the brain's own data (states
	/// as data, see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host runs it by kind
	/// through the hooks the Pets module registers. Nothing per pet is kept on this asset, which every pet using it shares.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Pet Idle State", menuName = "FishMMO/Character/NPC/AI/Pet Idle State", order = 0)]
	public class PetIdleState : BaseAIState
	{
		/// <summary>The Pets module's idle-and-follow state: its own kind, registered by the module (<see cref="PetsServerModule"/>).</summary>
		public override AIStateKind StateKind => AIStateKind.PetIdle;

		/// <summary>
		/// How far the pet is allowed to drift from its owner before it moves back.
		/// </summary>
		[Header("Following")]
		[Tooltip("Distance from the owner at which the pet starts catching up.")]
		public float FollowDistance = 3.0f;

		/// <summary>
		/// How far inside <see cref="FollowDistance"/> the pet closes before it stops again.
		/// </summary>
		/// <remarks>
		/// Without a band, a pet sitting exactly at the follow distance flickers between "close
		/// enough, stop" and "too far, move" on alternating ticks, which reads as a stutter and
		/// repaths constantly.
		/// </remarks>
		[Tooltip("Extra distance the pet closes past the follow distance before stopping.")]
		public float FollowHysteresis = 1.0f;

		/// <summary>
		/// If the pet ends up further than this from its owner, it teleports rather than walking.
		/// </summary>
		/// <remarks>
		/// Covers what pathing cannot: the owner mounting and riding away, a teleport, a zone
		/// transition, or a pet left on the wrong side of a chasm.
		/// </remarks>
		[Tooltip("Distance from the owner beyond which the pet teleports instead of walking. 0 disables.")]
		public float TeleportDistance = 40.0f;

		/// <summary>
		/// Seconds the pet may be wedged before it teleports to its owner.
		/// </summary>
		/// <remarks>
		/// The distance leash alone is not enough: a pet jammed behind a crate five metres from its
		/// owner is stuck indefinitely without ever exceeding <see cref="TeleportDistance"/>. This
		/// is the escape hatch for that case, and it only fires after the generic recovery has
		/// already tried to walk the pet out.
		/// </remarks>
		[Tooltip("Seconds wedged on geometry before the pet teleports to its owner. 0 disables.")]
		public float StuckTeleportSeconds = 4.0f;

		/// <summary>
		/// How often (seconds) an aggressive pet sweeps for something to attack.
		/// </summary>
		[Header("Engagement")]
		[Tooltip("Seconds between hostile sweeps while in the Aggressive stance.")]
		public float AggressiveSweepRate = 1.0f;

		/// <summary>Prepares the pet to heel (<see cref="PetIdleStateLogic.Enter"/>).</summary>
		/// <param name="controller">The AI controller.</param>
		public override void Enter(AIController controller)
		{
			PetIdleStateLogic.Enter(controller, this);
		}

		/// <summary>Leaves the pet idle state (<see cref="PetIdleStateLogic.Exit"/>).</summary>
		/// <param name="controller">The AI controller.</param>
		public override void Exit(AIController controller)
		{
			PetIdleStateLogic.Exit(controller, this);
		}

		/// <summary>Heels, holds, supports or engages depending on the pet's orders (<see cref="PetIdleStateLogic.Update"/>).</summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="deltaTime">Seconds since the previous AI tick.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			PetIdleStateLogic.Update(controller, this, deltaTime);
		}
	}
}
