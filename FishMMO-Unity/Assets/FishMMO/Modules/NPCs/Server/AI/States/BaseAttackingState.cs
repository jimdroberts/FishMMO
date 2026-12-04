using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The one attacking state. Handles target selection, spacing, ability activation and
	/// mid-combat re-targeting for every NPC archetype.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Archetypes are data, not subclasses.</b> Melee, archer, caster, defender and rogue
	/// behaviour all fall out of four serialized numbers — <see cref="PreferredDistance"/>,
	/// <see cref="MinComfortDistance"/>, <see cref="EmergencyRetreatThreshold"/> and the
	/// personality attached to the controller — fed into the shared
	/// <see cref="AICombatDecision.Plan"/>. A designer builds a new archetype by creating an
	/// asset, not by writing a class.
	/// </para>
	/// <para>
	/// The specialised subclasses that remain (<see cref="HealerAttackingState"/>,
	/// <see cref="DefenderAttackingState"/>, <see cref="RogueAttackingState"/>) exist only because
	/// they need something the numbers cannot express: healers must scan for injured allies,
	/// defenders must body-block for one, and rogues must open from behind.
	/// </para>
	/// <para>
	/// <b>Tuning only.</b> The logic of the whole family is <see cref="AttackingStateLogic"/> (with
	/// <see cref="RogueAttackLogic"/>, <see cref="DefenderAttackLogic"/>, <see cref="HealerAttackLogic"/> and
	/// <see cref="TownsfolkFleeLogic"/> for the flavours), static functions over the brain's own data, chosen by
	/// <see cref="StateVariant"/> (states as data, see the AI README). Enter, Exit, UpdateState and PickTarget here
	/// forward to it, and the brain host calls it directly by kind and variant. Nothing per NPC is kept on this asset or a
	/// subclass's, which every NPC using it shares.
	/// </para>
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Attacking State", menuName = "FishMMO/Character/NPC/AI/Attacking State", order = 0)]
	public class BaseAttackingState : BaseAIState
	{
		/// <summary>The attacking family, whichever subclass: <see cref="AIStateKind.Attacking"/>, with <see cref="StateVariant"/> saying which.</summary>
		public override AIStateKind StateKind => AIStateKind.Attacking;

		/// <inheritdoc />
		public override byte StateVariant => (byte)AIAttackVariant.Base;

		/// <summary>
		/// Preferred combat distance. The NPC will try to maintain roughly this distance from its target.
		/// A value of 0 means the NPC will close to melee range (agent radius).
		/// </summary>
		[Header("Spacing")]
		[Tooltip("Preferred combat distance. 0 = close to melee range.")]
		public float PreferredDistance = 0f;

		/// <summary>
		/// If the target is closer than this distance the NPC will try to back away.
		/// Only meaningful for ranged/caster archetypes. 0 disables retreat.
		/// </summary>
		[Tooltip("Distance below which the NPC backs away. 0 = never back away.")]
		public float MinComfortDistance = 0f;

		/// <summary>
		/// Fraction (0-1) of <see cref="MinComfortDistance"/> at which backing away escalates
		/// into an interrupt-and-run emergency retreat.
		/// </summary>
		[Range(0f, 1f)]
		[Tooltip("Fraction of MinComfortDistance that triggers an emergency retreat.")]
		public float EmergencyRetreatThreshold = 0.5f;

		/// <summary>
		/// Optional state to hand off to for an emergency retreat. When null the NPC backs away
		/// using the built-in logic without leaving this state.
		/// </summary>
		[Tooltip("Optional state for emergency backing off. Null = back away in place.")]
		public BaseAIState EmergencyRetreatState;

		/// <summary>
		/// Minimum seconds between ability activations. A small deterministic jitter is added so
		/// a pack of identical NPCs does not fire in lockstep.
		/// </summary>
		[Header("Kiting")]
		[Tooltip("Seconds the NPC may spend backing away per window before it must stand and fight. 0 = unlimited.")]
		public float KiteBudgetSeconds = 2.5f;

		[Tooltip("Seconds the NPC holds its ground once the kite budget is spent, before it may back away again.")]
		public float KiteRecoverySeconds = 5.0f;

		[Range(0.1f, 1f)]
		[Tooltip("Run speed multiplier while backing away. Below 1 lets a chasing player close the gap.")]
		public float KiteSpeedMultiplier = 0.8f;

		[Header("Pacing")]
		[Tooltip("Minimum seconds between ability activations. 0 = as fast as cooldowns allow.")]
		public float AttackCooldown = 1.5f;

		/// <summary>
		/// Maximum extra seconds randomly added to <see cref="AttackCooldown"/> per activation.
		/// </summary>
		[Tooltip("Maximum random jitter added to AttackCooldown.")]
		public float AttackCooldownJitter = 0.5f;

		/// <summary>
		/// How often (seconds) the NPC re-evaluates its target mid-combat.
		/// Set to 0 to disable mid-combat re-evaluation.
		/// </summary>
		[Header("Targeting")]
		[Tooltip("Seconds between mid-combat target re-evaluation. 0 = disabled.")]
		public float TargetReevaluationRate = 3.0f;

		/// <summary>
		/// A candidate must exceed the current target's aggression by at least this many points
		/// before the NPC will switch targets mid-combat. Prevents constant flip-flopping.
		/// </summary>
		[Tooltip("Aggression point lead required to switch targets mid-combat.")]
		public float AggressionSwitchThreshold = 50f;

		/// <summary>
		/// Optional positioning states entered occasionally for combat variety.
		/// These must have <see cref="BaseAIState.KeepsCombatTarget"/> enabled.
		/// </summary>
		[Header("Movement Variety")]
		[Tooltip("Optional positioning states (orbit / flank / strafe) entered mid-combat for variety.")]
		public List<BaseAIState> VarietyStates = new List<BaseAIState>();

		/// <summary>
		/// Chance (0-1) per attack cycle to step into one of the <see cref="VarietyStates"/>
		/// instead of attacking from where the NPC stands.
		/// </summary>
		[Range(0f, 1f)]
		[Tooltip("Chance per attack cycle to enter a variety state.")]
		public float MovementVarietyChance = 0f;

		/// <summary>
		/// Only roll for a variety state when the target is within this multiple of the
		/// engagement distance. Stops an NPC from strafing while still closing the gap.
		/// </summary>
		[Tooltip("Only roll for variety when within this multiple of the engagement distance.")]
		public float VarietyEngagementMultiplier = 1.5f;

		/// <summary>
		/// How far a pet may stray from its owner before it breaks off and returns to heel.
		/// Ignored for NPCs that are not pets. 0 disables.
		/// </summary>
		/// <remarks>
		/// Pet-awareness lives here rather than in a <see cref="PetAttackingState"/> subclass on
		/// purpose. A pet only differs from a wild NPC in two ways — its leash anchor follows its
		/// owner, and it returns to that owner instead of wandering — and putting those two rules
		/// in the shared base means a pet healer, defender or rogue gets them for free. A subclass
		/// could not, because it would have to inherit from the archetype instead.
		/// </remarks>
		[Header("Pet")]
		[Tooltip("Pets only: distance from the owner at which the pet breaks off and returns. 0 disables.")]
		public float OwnerLeashRange = 30.0f;

		/// <summary>
		/// When true, attackers spread around their shared target instead of all pathing to the
		/// same point.
		/// </summary>
		/// <remarks>
		/// The NavMeshAgent's own avoidance stops agents overlapping, but it has no say in where
		/// they are trying to go. Five NPCs told to reach one point will shove each other around
		/// it indefinitely no matter how avoidance is tuned, because the conflict is in the
		/// destinations, not the collisions. Slot assignment separates the destinations so
		/// avoidance is only asked to handle incidental crossings.
		/// </remarks>
		[Header("Spacing (multi-attacker)")]
		[Tooltip("Spread attackers into a ring around a shared target instead of converging on one point.")]
		public bool UseCombatSlots = true;

		/// <summary>
		/// Seconds the NPC will keep trying to reach an unreachable target before giving up on it.
		/// 0 disables the check.
		/// </summary>
		[Header("Chase")]
		[Tooltip("Seconds spent unable to reach a target before breaking off. 0 = chase forever.")]
		public float UnreachableTargetTimeout = 6.0f;

		/// <summary>Enters the attacking state: <see cref="AttackingStateLogic.Enter"/> for this asset's variant.</summary>
		/// <param name="controller">The AI controller.</param>
		public override void Enter(AIController controller)
		{
			AttackingStateLogic.Enter(controller, this, (AIAttackVariant)StateVariant);
		}

		/// <summary>Exits the attacking state: <see cref="AttackingStateLogic.Exit"/> for this asset's variant.</summary>
		/// <param name="controller">The AI controller.</param>
		public override void Exit(AIController controller)
		{
			AttackingStateLogic.Exit(controller, this, (AIAttackVariant)StateVariant);
		}

		/// <summary>One update: <see cref="AttackingStateLogic.Update"/> for this asset's variant.</summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="deltaTime">Seconds elapsed since the previous update of this state.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			AttackingStateLogic.Update(controller, this, (AIAttackVariant)StateVariant, deltaTime);
		}

		/// <summary>
		/// Picks the target among <paramref name="targets"/>: <see cref="AttackingStateLogic.PickTarget"/> for this asset's
		/// variant. The brain asks through <see cref="AIStateDispatch.PickTarget"/>, which comes here only for a state
		/// running as <see cref="AIStateKind.Custom"/> or a module variant that registered no pick of its own.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="targets">Candidates.</param>
		public virtual void PickTarget(AIController controller, List<ICharacter> targets)
		{
			AttackingStateLogic.PickTarget(controller, this, (AIAttackVariant)StateVariant, targets);
		}

		/// <summary>
		/// The enemy sweep, unless this asset's variant never goes looking for trouble
		/// (<see cref="AttackingStateLogic.SweepsForEnemies"/>: a townsperson only flees what actually hurts it).
		/// </summary>
		/// <inheritdoc />
		public override bool SweepForEnemies(AIController controller, List<ICharacter> detectedEnemies)
		{
			if (!AttackingStateLogic.SweepsForEnemies((AIAttackVariant)StateVariant))
			{
				detectedEnemies.Clear();
				return false;
			}
			return base.SweepForEnemies(controller, detectedEnemies);
		}

		/// <summary>
		/// The end of the fight (<see cref="AttackingStateLogic.EndCombat"/>), for a module subclass still written against
		/// the asset.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		protected void OnCombatEnded(AIController controller)
		{
			AttackingStateLogic.EndCombat(controller);
		}

		/// <summary>True when an ability is something to aim at an enemy (<see cref="AttackingStateLogic.IsEnemyAbility"/>).</summary>
		/// <param name="ability">The ability to test.</param>
		/// <returns>True if the ability may be used against an enemy.</returns>
		public static bool IsEnemyAbility(Ability ability)
		{
			return AttackingStateLogic.IsEnemyAbility(ability);
		}
	}
}
