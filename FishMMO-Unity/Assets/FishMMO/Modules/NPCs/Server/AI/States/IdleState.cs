using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// AI state for idle behavior. Handles update rate, entering, exiting, and transition logic for NPCs.
	/// </summary>
	/// <remarks>
	/// <b>Tuning only.</b> The logic is <see cref="IdleStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// Nothing per NPC is kept on this asset, which every NPC using it shares.
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Idle State", menuName = "FishMMO/Character/NPC/AI/Idle State", order = 0)]
	public class IdleState : BaseAIState
	{
		/// <summary>
		/// If MaxUpdateRate is greater than the base update rate, a random value between the two is used.
		/// </summary>
		[Tooltip("If max update rate is greater than the update rate it will return a random range between the two.")]
		public float MaxUpdateRate;

		/// <summary>
		/// Returns the update rate for the idle state, possibly randomized between base and max.
		/// </summary>
		/// <returns>Update rate in seconds.</returns>
		/// <param name="controller">The AI controller running this state.</param>
		public override float GetUpdateRate(AIController controller)
		{
			return RandomizeRate(controller, base.GetUpdateRate(), MaxUpdateRate);
		}

		/// <summary>
		/// Called when entering the idle state. Stops the AI's movement.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Enter(AIController controller)
		{
			IdleStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when exiting the idle state. Clears look target and resumes movement.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Exit(AIController controller)
		{
			IdleStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Called every frame to update the idle state. Transitions to random movement if look target is lost or too far.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="deltaTime">Frame time.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			IdleStateLogic.Update(controller, this, deltaTime);
		}
	}
}