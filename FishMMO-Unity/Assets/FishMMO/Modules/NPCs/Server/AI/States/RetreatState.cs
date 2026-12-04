using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Moves the NPC away from its target until a safe distance is reached, then disengages.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Used both as the flee state for a <see cref="NPCCombatStyle.Pathetic"/> or
	/// <see cref="NPCCombatStyle.Cautious"/> personality and as a caster's emergency-retreat
	/// hand-off. Enable <see cref="BaseAIState.KeepsCombatTarget"/> on assets of this type: the
	/// retreat direction is computed <em>from</em> the target, so clearing it on the way in would
	/// leave the NPC with no idea which way to run.
	/// </para>
	/// <para>
	/// Fleeing is the movement most likely to run out of room — the NPC is by definition being
	/// pushed toward whatever is behind it — so every step of it is bounded. A cornered NPC that
	/// cannot retreat gives up and re-engages rather than standing against a wall being hit while
	/// a "retreating" state reports success.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic is <see cref="RetreatStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Retreat State", menuName = "FishMMO/Character/NPC/AI/Retreat State", order = 0)]
	public class RetreatState : BaseAIState
	{
		/// <summary>
		/// How far the NPC moves away from its target on each retreat leg.
		/// </summary>
		public float RetreatDistance = 10.0f;

		/// <summary>
		/// Distance from the target at which the NPC stops retreating.
		/// </summary>
		public float SafeDistance = 20.0f;

		/// <summary>
		/// Seconds the NPC will keep trying to retreat before accepting that it cannot.
		/// </summary>
		[Tooltip("Seconds spent retreating before giving up. 0 = retreat until safe.")]
		public float MaxRetreatSeconds = 8.0f;

		[Header("Turning Back")]
		/// <summary>
		/// Seconds to retreat before turning back to fight is considered at all.
		/// </summary>
		/// <remarks>
		/// Without a floor the re-engagement roll can fire on the first tick of a retreat, so an NPC
		/// whose roll succeeds immediately never actually leaves — it turns on the spot, which reads
		/// as a stutter rather than as a decision.
		/// </remarks>
		[Tooltip("Seconds to retreat before turning back is considered. 0 allows turning back immediately.")]
		public float MinRetreatSeconds = 1.5f;

		/// <summary>
		/// Base chance, per check, that the NPC turns around and fights instead of continuing to run.
		/// </summary>
		[Tooltip("Base chance per check of turning back to fight. 0 = never turns back on chance alone.")]
		[Range(0f, 1f)]
		public float ReengageChance = 0.15f;

		/// <summary>
		/// Added to <see cref="ReengageChance"/> for each retreat taken this fight, counting the one in
		/// progress.
		/// </summary>
		/// <remarks>
		/// This ramp is what guarantees a long chase ends in a fight. A flat chance can lose the same
		/// roll a hundred times; a chance that climbs with every retreat the NPC has already made
		/// against the same opponent converges on certainty, so an NPC being chased across the zone
		/// will always eventually stop and turn.
		/// </remarks>
		[Tooltip("Added to the re-engagement chance per retreat taken this fight, the one in progress included. This is what guarantees a long chase ends in a fight.")]
		[Range(0f, 1f)]
		public float ReengageChanceRamp = 0.2f;

		/// <summary>
		/// Seconds between re-engagement checks.
		/// </summary>
		[Tooltip("Seconds between re-engagement checks while retreating.")]
		public float ReengageCheckInterval = 1.0f;

		/// <summary>
		/// Seconds during which fleeing is refused after the NPC turns back to fight.
		/// </summary>
		/// <remarks>
		/// Without this the attacking state re-plans on the very next tick, finds the same health
		/// threshold still violated, and hands straight back to this state — the NPC turns to fight
		/// and flees again before either is visible.
		/// </remarks>
		[Tooltip("Seconds during which fleeing is refused after turning back to fight.")]
		public float ReengageCooldownSeconds = 6.0f;

		[Header("Cumulative Limit")]
		/// <summary>
		/// Total seconds this NPC may spend retreating within a single fight. 0 disables the cap.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Separate from <see cref="MaxRetreatSeconds"/>, which bounds one leg. This bounds the sum
		/// across every leg of one fight, and is the backstop for a pursuer that keeps re-triggering
		/// the flee threshold: the NPC gets its budget, and then it fights.
		/// </para>
		/// <para>
		/// <b>0 preserves the old behaviour exactly.</b> Combined with
		/// <see cref="ReengageChance"/> and <see cref="ReengageChanceRamp"/> at 0, an archetype that
		/// wants to keep fleeing forever — a pet ordered to run, say — can, without a code change.
		/// </para>
		/// </remarks>
		[Tooltip("Total seconds of retreating allowed per fight. 0 = unlimited, which is the old behaviour.")]
		public float MaxCumulativeRetreatSeconds = 12.0f;

		/// <summary>
		/// Seconds the NPC must stand and fight once the cumulative cap is spent.
		/// </summary>
		[Tooltip("Seconds of hold once the cumulative cap is spent.")]
		public float RetreatRecoverySeconds = 8.0f;

		/// <summary>
		/// Picks the first retreat destination.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public override void Enter(AIController controller)
		{
			RetreatStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when the state is exited.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public override void Exit(AIController controller)
		{
			RetreatStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Keeps backing away until safe, cornered, or out of patience.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		/// <param name="deltaTime">Seconds since the previous AI tick.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			RetreatStateLogic.Update(controller, this, deltaTime);
		}

	}
}
