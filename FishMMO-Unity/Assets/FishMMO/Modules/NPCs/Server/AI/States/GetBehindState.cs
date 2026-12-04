using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Combat sub-state that circles the NPC around to the back of its current target.
	/// </summary>
	/// <remarks>
	/// Enable <see cref="BaseAIState.KeepsCombatTarget"/> on assets of this type. Without it the
	/// attacking state clears the combat target on the way out and this state finds nothing to
	/// move behind, which turned every flanking roll into a disengage.
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="GetBehindStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI GetBehind State", menuName = "FishMMO/Character/NPC/AI/GetBehind State", order = 0)]
	public class GetBehindState : BaseAIState
	{
		/// <summary>
		/// Distance behind the target to move.
		/// </summary>
		public float BehindDistance = 5.0f;
		/// <summary>
		/// Speed at which the AI rotates to face the target.
		/// </summary>
		public float RotationSpeed = 5.0f;

		/// <summary>
		/// Seconds to spend getting behind the target before giving up and attacking from here.
		/// </summary>
		[Tooltip("Seconds spent manoeuvring before rejoining the attack. 0 = no limit.")]
		public float MaxManoeuvreSeconds = 3.0f;

		/// <summary>
		/// Called when entering the GetBehind state. Calculates and sets destination behind the target.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Enter(AIController controller)
		{
			GetBehindStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when exiting the GetBehind state. Can be used to stop movement or reset parameters.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Exit(AIController controller)
		{
			GetBehindStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Called every frame to update the GetBehind state. Handles rotation and destination checks.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="deltaTime">Frame time.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			GetBehindStateLogic.Update(controller, this, deltaTime);
		}

	}
}