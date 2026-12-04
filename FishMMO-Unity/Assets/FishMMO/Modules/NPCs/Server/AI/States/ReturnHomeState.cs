using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// AI State for returning the NPC to its home position. Handles healing and movement speed adjustments.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Two uses.</b> The leash sends a fighting NPC home through this state, and it is also one of
	/// the calm movement states <see cref="AIController.TransitionToRandomMovementState"/> drifts
	/// between. Only the first is an evade: while a leash that ended a fight has the NPC walking
	/// home it takes no damage, threat, taunt, debuff or knockback
	/// (<see cref="AIController.IsEvading"/>, <see cref="CharacterEvade"/>). The evade is
	/// held by the controller, not by this shared asset, and ends by construction the moment this
	/// state stops being the NPC's current state — there is nothing here to switch off.
	/// </para>
	/// <para>
	/// <b>The heal belongs to the leash, too.</b> <see cref="CompleteHealOnReturn"/> is authored
	/// here but applied by <see cref="AIController"/>'s leash check, which is the only thing that
	/// knows a leash — not a calm pick — sent the NPC home. It used to be applied by
	/// <see cref="Enter"/>, and since this state is also in the calm movement pool, a damaged NPC
	/// that simply drifted home between fights was topped up to full on the way.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="ReturnHomeStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI ReturnHome State", menuName = "FishMMO/Character/NPC/AI/ReturnHome State", order = 0)]
	public class ReturnHomeState : BaseAIState
	{
		/// <summary>
		/// If true, the NPC is fully healed when a LEASH sends it home through this state. A calm
		/// stroll home picked from the movement pool never heals. Applied by
		/// <see cref="AIController"/> (see the class remarks).
		/// </summary>
		[Tooltip("Fully heal the NPC when a leash sends it home. A calm stroll home never heals.")]
		public bool CompleteHealOnReturn = true;

		/// <summary>
		/// How close to home counts as home. Also the fallback scatter radius when home itself
		/// cannot be sampled onto the NavMesh.
		/// </summary>
		[Tooltip("Distance from home that counts as arriving.")]
		public float HomeArrivalRadius = 2.0f;

		/// <summary>
		/// Called when the state is entered. Sets the NPC's destination to home and increases speed.
		/// Does not heal: see the class remarks.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public override void Enter(AIController controller)
		{
			ReturnHomeStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when the state is exited. Resets movement speed.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public override void Exit(AIController controller)
		{
			ReturnHomeStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Called every frame while in this state. Checks if the NPC has reached its home destination and transitions to random movement.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		/// <param name="deltaTime">Time since last update.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			ReturnHomeStateLogic.Update(controller, this, deltaTime);
		}
	}
}