using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Combat sub-state that strafes the NPC in a circle around its current target.
	/// </summary>
	/// <remarks>
	/// Enable <see cref="BaseAIState.KeepsCombatTarget"/> on assets of this type — see
	/// <see cref="GetBehindState"/> for why. <see cref="OrbitDuration"/> bounds the manoeuvre so
	/// the NPC returns to attacking instead of circling indefinitely.
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="OrbitStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Orbit State", menuName = "FishMMO/Character/NPC/AI/Orbit State", order = 0)]
	public class OrbitState : BaseAIState
	{
		/// <summary>
		/// Radius of the orbit around the target.
		/// </summary>
		public float OrbitRadius = 10.0f;
		/// <summary>
		/// Speed at which the AI orbits around the target.
		/// </summary>
		public float OrbitSpeed = 2.0f;
		/// <summary>
		/// Speed at which the AI rotates to face the target.
		/// </summary>
		public float RotationSpeed = 5.0f;

		/// <summary>
		/// Seconds to orbit before returning to the attacking state. 0 orbits until something
		/// else interrupts, which for a combat sub-state means never attacking again.
		/// </summary>
		[Tooltip("Seconds to orbit before rejoining the attack. 0 = orbit indefinitely.")]
		public float OrbitDuration = 2.0f;

		/// <summary>
		/// Called when entering the Orbit state. Initializes orbit angle and checks for target.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Enter(AIController controller)
		{
			OrbitStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when exiting the Orbit state. Can be used to stop movement or reset parameters.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Exit(AIController controller)
		{
			OrbitStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Called every frame to update the Orbit state. Handles orbit movement, rotation, and state transitions.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="deltaTime">Frame time.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			OrbitStateLogic.Update(controller, this, deltaTime);
		}
	}
}