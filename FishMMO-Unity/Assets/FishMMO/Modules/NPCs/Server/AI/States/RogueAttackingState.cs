using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Rogue archetype. Melee, but refuses to trade blows face-to-face: it circles into the
	/// target's rear arc before opening, and drifts back around whenever the target turns on it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is the third archetype that needs code: "behind the target" is a function of the
	/// target's <em>facing</em>, which no amount of distance tuning can express.
	/// </para>
	/// <para>
	/// It degrades gracefully — a rogue that cannot reach the rear arc (cornered target, bad
	/// navmesh) still attacks from wherever it is rather than standing there circling forever.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="RogueAttackLogic"/>, run by <see cref="AttackingStateLogic"/> for this asset's
	/// <see cref="BaseAIState.StateVariant"/> (states as data, see the AI README). Nothing per NPC is kept on this asset.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Rogue Attacking State", menuName = "FishMMO/Character/NPC/AI/Rogue Attacking State", order = 6)]
	public class RogueAttackingState : BaseAttackingState
	{
		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.Rogue;

		/// <summary>
		/// Half-angle (degrees) of the arc behind the target that counts as "flanked".
		/// 90 means the whole rear hemisphere qualifies.
		/// </summary>
		[Header("Rogue Behavior")]
		[Range(15f, 180f)]
		[Tooltip("Half-angle of the rear arc that counts as flanked.")]
		public float FlankArcDegrees = 75f;

		/// <summary>
		/// How long (seconds) the rogue will keep manoeuvring for a flank before giving up and
		/// attacking from wherever it stands. Prevents an infinite circling stalemate.
		/// </summary>
		[Tooltip("Seconds spent trying to flank before attacking from the current position.")]
		public float MaxFlankSeconds = 3.0f;

		/// <summary>
		/// Distance behind the target the rogue aims for when repositioning.
		/// </summary>
		[Tooltip("Distance behind the target to aim for when repositioning.")]
		public float FlankStandoffDistance = 1.5f;

		/// <summary>
		/// Seeds rogue-appropriate defaults when the asset is first created or reset.
		/// </summary>
		private void Reset()
		{
			PreferredDistance = 0f;
			MinComfortDistance = 0f;
			AttackCooldown = 1.0f;
			AttackCooldownJitter = 0.3f;
			TargetReevaluationRate = 2.0f;
		}

		/// <summary>True when the rogue is inside its target's rear arc (<see cref="RogueAttackLogic.IsFlanking"/>).</summary>
		/// <param name="controller">The AI controller.</param>
		/// <returns>True if flanked.</returns>
		public bool IsFlanking(AIController controller)
		{
			return RogueAttackLogic.IsFlanking(controller, this);
		}
	}
}
