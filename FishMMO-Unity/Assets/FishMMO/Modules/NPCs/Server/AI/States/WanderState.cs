using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Wandering behaviour. The NPC drifts to random points around its home, pausing at idle now
	/// and then.
	/// </summary>
	/// <remarks>
	/// For a pet, <see cref="AIController.Home"/> is its owner, so the same state produces
	/// "mill about near the player" without any pet-specific code.
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="WanderStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Wander State", menuName = "FishMMO/Character/NPC/AI/Wander State", order = 0)]
	public class WanderState : BaseAIState
	{
		/// <summary>
		/// If true, the NPC picks a new destination on every update instead of walking to the
		/// current one.
		/// </summary>
		public bool AlwaysPickNewDestination;

		/// <summary>
		/// The radius within which the NPC will wander from its home position.
		/// </summary>
		public float WanderRadius = 15f;

		/// <summary>
		/// If greater than the base update rate, the update rate is randomized between the two.
		/// </summary>
		[Tooltip("If max update rate is greater than the update rate it will return a random range between the two.")]
		public float MaxUpdateRate;

		/// <summary>
		/// Chance (0-1) of standing idle instead of picking another destination on arrival.
		/// </summary>
		[Range(0f, 1f)]
		[Tooltip("Chance to pause at idle on arrival instead of wandering on.")]
		public float IdleChance = 0.5f;

		/// <summary>
		/// Returns the update rate for this state, randomized when <see cref="MaxUpdateRate"/>
		/// exceeds the base rate.
		/// </summary>
		/// <param name="controller">The AI controller running this state.</param>
		/// <returns>Update rate in seconds.</returns>
		public override float GetUpdateRate(AIController controller)
		{
			// Randomize update rate between base and max value for more natural wandering,
			// using the NPC's own seeded RNG so behaviour stays reproducible.
			return RandomizeRate(controller, base.GetUpdateRate(), MaxUpdateRate);
		}

		/// <summary>
		/// Sets off toward a first destination.
		/// </summary>
		/// <remarks>
		/// Entering used to do nothing at all, leaving the NPC pathless until UpdateState happened
		/// to notice — and the check it used to notice with could not distinguish "no path" from
		/// "arrived".
		/// </remarks>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public override void Enter(AIController controller)
		{
			WanderStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when the state is exited.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public override void Exit(AIController controller)
		{
			WanderStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Walks to the current destination, then decides whether to idle or wander on.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		/// <param name="deltaTime">Seconds since the previous AI tick.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			WanderStateLogic.Update(controller, this, deltaTime);
		}

	}
}
