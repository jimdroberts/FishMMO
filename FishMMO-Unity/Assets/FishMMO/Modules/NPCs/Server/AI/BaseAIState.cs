using System.Collections.Generic;
using UnityEngine;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using FishMMO.Shared;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Abstract base class for all AI states. Defines common parameters and logic for state transitions, leash checks, enemy detection, and line of sight.
	/// </summary>
	public abstract class BaseAIState : CachedScriptableObject<BaseAIState>, ICachedObject
	{
		[SerializeField]
		private float updateRate = 1.0f;

		/// <summary>
		/// The rate (in seconds) at which the AI will check if it should leash and return home. If 0 or below, leashing is disabled.
		/// </summary>
		[Tooltip("The rate at which the AI will check if it should leash and return home. If 0 or below it will never leash.")]
		public float LeashUpdateRate = 5.0f;

		/// <summary>
		/// Minimum distance at which the AI will forget the current target and return home.
		/// </summary>
		public float MinLeashRange = 50.0f;

		/// <summary>
		/// Maximum distance at which the AI will forget the current target and teleport home.
		/// </summary>
		public float MaxLeashRange = 100.0f;

		/// <summary>
		/// The radius within which the AI will detect enemies.
		/// </summary>
		/// <remarks>Faction enemies are acquired within at most <see cref="MaxFactionAcquireRadius"/> of it.</remarks>
		public float DetectionRadius = 10;

		/// <summary>
		/// The farthest an NPC goes looking for someone only because its faction counts them an enemy, metres, whatever its
		/// <see cref="DetectionRadius"/>.
		/// </summary>
		/// <remarks>
		/// Every NPC fights every side its faction is at war with, so a long reach would empty the roads: a camp would pull
		/// in every passing patrol and traveller, and neighbouring sites of enemy races would draw each other into one endless
		/// brawl. Kept short so a fight starts only when they really meet. Only the acquisition is capped: a target already
		/// engaged is kept to the leash ranges, an attack still provokes (the threat path), and wildlife and the town ward keep
		/// their own reach.
		/// </remarks>
		public const float MaxFactionAcquireRadius = 20.0f;

		/// <summary>
		/// Bodies already accepted by the <see cref="SweepForEnemies"/> pass running on this thread.
		/// </summary>
		/// <remarks>
		/// One per thread and reused: the sweep is fully consumed inside one synchronous call. States
		/// are <c>ScriptableObject</c> assets shared by every NPC that references them, so a
		/// per-instance field here would be shared by every thread.
		/// </remarks>
		private sealed class SweepScratch
		{
			public readonly List<GameObject> Keys = new List<GameObject>(16);
		}

		/// <summary>
		/// The layers considered as enemies for detection.
		/// </summary>
		public LayerMask EnemyLayers;

		/// <summary>
		/// The layers that block line of sight checks.
		/// </summary>
		public LayerMask LineOfSightBlockingLayers;

		[Header("Combat Continuity")]
		/// <summary>
		/// True when this state is a <em>combat sub-state</em>: something the NPC steps into
		/// while still fighting, such as orbiting, flanking or kiting.
		/// </summary>
		/// <remarks>
		/// <see cref="BaseAttackingState.Exit"/> normally clears the combat target and interrupts
		/// the cast, which is correct when the NPC disengages. Transitioning into a positioning
		/// state is not a disengage, and clearing the target on the way in left the sub-state with
		/// nothing to orbit — it immediately bailed to idle. Set this on orbit / flank / strafe /
		/// retreat assets so the target survives the transition.
		/// </remarks>
		[Tooltip("This state continues the current fight (orbit/flank/kite). Keeps the combat target when entered from an attacking state.")]
		public bool KeepsCombatTarget;

		/// <summary>
		/// The kind this state runs as when its type is not one the registry knows exactly (<see cref="AIStateRegistry.ResolveKind"/>):
		/// <see cref="AIStateKind.Custom"/> unless a family says otherwise. The attacking family answers
		/// <see cref="AIStateKind.Attacking"/>, the Pets module's idle state <see cref="AIStateKind.PetIdle"/>. A kind is
		/// data a brain row carries, so a state's own logic can be found without a virtual call once it is ported.
		/// </summary>
		public virtual AIStateKind StateKind => AIStateKind.Custom;

		/// <summary>The flavour within the kind: for <see cref="AIStateKind.Attacking"/>, an <see cref="AIAttackVariant"/>.</summary>
		public virtual byte StateVariant => 0;

		/// <summary>
		/// Returns the update rate for this state (in seconds).
		/// </summary>
		public virtual float GetUpdateRate() { return updateRate; }

		/// <summary>
		/// Returns the update rate for this state, given the NPC that is running it.
		/// </summary>
		/// <remarks>
		/// States that randomise their tick interval need the owning NPC's seeded RNG to stay
		/// deterministic. <see cref="IdleState"/> and <see cref="WanderState"/> previously reached
		/// for <see cref="DeterministicRNG.Shared"/> here, which made their timing depend on how
		/// many other NPCs had drawn from the shared stream first.
		/// </remarks>
		/// <param name="controller">The AI controller running this state.</param>
		/// <returns>Update rate in seconds.</returns>
		public virtual float GetUpdateRate(AIController controller) { return GetUpdateRate(); }

		/// <summary>
		/// Returns a value between <paramref name="minimum"/> and <paramref name="maximum"/> using
		/// the NPC's seeded RNG, or <paramref name="minimum"/> when the range is degenerate.
		/// </summary>
		/// <param name="controller">The AI controller running this state.</param>
		/// <param name="minimum">Lower bound.</param>
		/// <param name="maximum">Upper bound. Values at or below the lower bound return the lower bound.</param>
		/// <returns>The randomised rate.</returns>
		protected static float RandomizeRate(AIController controller, float minimum, float maximum)
		{
			if (maximum <= minimum)
			{
				return minimum;
			}
			DeterministicRNG rng = controller != null ? controller.NpcRNG : null;
			return (rng ?? DeterministicRNG.Shared).Range(minimum, maximum);
		}

		/// <summary>
		/// Called when the state is entered. Implement state-specific logic here.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public abstract void Enter(AIController controller);

		/// <summary>
		/// Called when the state is exited. Implement cleanup logic here.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		public abstract void Exit(AIController controller);

		/// <summary>
		/// Called every frame while in this state. Implement state update logic here.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		/// <param name="deltaTime">Time since last update.</param>
		public abstract void UpdateState(AIController controller, float deltaTime);

		/// <summary>
		/// Returns the NPC to its attacking state when it still has a live target, or to idle
		/// when it does not.
		/// </summary>
		/// <remarks>
		/// Combat sub-states (orbit, flank) used to hard-code a transition to idle when their
		/// manoeuvre completed, which dropped the NPC out of a fight it was still winning.
		/// </remarks>
		/// <param name="controller">The AI controller managing this NPC.</param>
		protected internal static void ReturnToCombatOrIdle(AIController controller)
		{
			if (controller.Target != null && controller.AttackingState != null)
			{
				controller.ChangeState(controller.AttackingState);
				return;
			}
			controller.TransitionToIdleState();
		}

		/// <summary>
		/// Checks if the AI has line of sight to the target. Uses raycasting to determine if any objects block the view.
		/// </summary>
		/// <remarks>
		/// <b>Rayed from the aim origin, at the aim point.</b> This used to ray from
		/// <c>EyeTransform.position</c> — which was the character root, the NPC's ankles — at the
		/// centre of the target's collider, while the aim was solved from the ankles toward a
		/// separately cached point and the projectile actually left the eye. Three different
		/// descriptions of the same line meant an NPC could see a target it could not hit, or hit one
		/// it could not see. Both ends now come from the same resolvers the aim itself uses, so the
		/// seen line and the fired line are the same line by construction.
		/// </remarks>
		/// <param name="controller">The AI controller managing this NPC.</param>
		/// <param name="target">The target character to check line of sight to.</param>
		/// <returns>True if line of sight exists, false otherwise.</returns>
		public virtual bool HasLineOfSight(AIController controller, ICharacter target)
		{
			if (target == null || controller.Character == null)
			{
				return false;
			}

			Vector3 rayOrigin = controller.AimOrigin;

			Vector3 targetPoint = AIAimSolver.ResolveAimPoint(
				target.Transform.position,
				target.Collider,
				AIAimPoint.Center);

			// Whatever its layer and whatever this asset looks for, nobody sees through a shut door.
			if (ShutDoors.Between(controller.PhysicsScene, rayOrigin, targetPoint))
			{
				return false;
			}

			Vector3 direction = (targetPoint - rayOrigin).normalized;
			float distance = Vector3.Distance(rayOrigin, targetPoint);

			RaycastHit hit;
			// Offset the ray origin slightly to avoid self-intersection with the AI's own collider.
			float colliderRadius = 0.1f;

			// Raycast to check if anything blocks line of sight before reaching the target.
			if (controller.PhysicsScene.Raycast(rayOrigin + direction * colliderRadius, direction, out hit, distance - colliderRadius, LineOfSightBlockingLayers, QueryTriggerInteraction.Ignore))
			{
				// If the raycast hit something, check if it was the target itself.
				// If it hit something else before the target, line of sight is blocked.
				return hit.transform == target.Transform || hit.collider == target?.Collider;
			}
			return true;
		}

		/// <summary>
		/// Sweeps for nearby enemies using physics overlap checks and faction logic.
		/// Populates the provided list with detected enemies. Returns true if any enemies are detected with line of sight.
		/// </summary>
		/// <param name="controller">The AI controller managing this NPC.</param>
		/// <param name="detectedEnemies">Reusable list to populate with detected enemy characters. Cleared before use.</param>
		/// <returns>True if any enemies are detected, false otherwise.</returns>
		public virtual bool SweepForEnemies(AIController controller, List<ICharacter> detectedEnemies)
		{
			detectedEnemies.Clear();

			// A captive and a fugitive look for nobody (AIController.Raid).
			if (controller.RaidOrder == RaidOrder.Captive || controller.RaidOrder == RaidOrder.Flee)
			{
				return false;
			}

			/* HasNearbyPlayer, not Observers.Count. The observer set is a bandwidth budget — the
			 * top thirty monsters per viewer — so a monster evicted from every viewer's budget had
			 * no observers and stopped sweeping entirely, which meant it could not aggro the player
			 * standing next to it. HasNearbyPlayer asks the registry how far the nearest player
			 * actually is, and answers true while that question is unanswered. */
			if (controller.Character == null ||
				controller.AttackingState == null ||
				!controller.Character.TryGet(out IFactionController ourFactionController) ||
				!controller.HasNearbyPlayer)
			{
				return false;
			}

			// Only sweep for enemies if alive.
			if (controller.Character.TryGet(out ICharacterDamageController damageController) &&
				!damageController.IsAlive)
			{
				return false;
			}

			/* Re-queried until the buffer stops coming back full. A non-allocating overlap returns
			 * at most buffer.Length results and says nothing about how many it discarded, and the
			 * broadphase chose which ones — so an NPC in a fight bigger than its buffer aggroed an
			 * arbitrary subset of its attackers and simply never noticed the rest, differently on
			 * each run. */
			int overlapCount;
			while (true)
			{
				overlapCount = controller.PhysicsScene.OverlapSphere(
						controller.Character.Transform.position,
						DetectionRadius,
						controller.SweepHits,
						EnemyLayers,
						QueryTriggerInteraction.Ignore);

				if (!TargetOrdering.TryGrowQueryBuffer(ref controller.SweepHits, overlapCount))
				{
					break;
				}
			}

			/* Resolved through TargetOrdering, not with a bare GetComponent on the collider.
			 *
			 * The collider a query returns is frequently not the body anything cares about: a
			 * character is free to hang its hitbox off a child transform, and GetComponent on that
			 * child finds no ICharacter — so such a character was INVISIBLE to every NPC's enemy
			 * sweep, while remaining perfectly able to attack them. The same walk also collapses a
			 * character rigged with several colliders, which would otherwise be added to
			 * detectedEnemies once per collider and weighted that many times by whatever picks a
			 * target from the list. Same resolver the hit-resolving paths use.
			 *
			 * NPCs share the character layer with players, so in a camp most of what the sphere
			 * returns is other NPCs — and always this NPC's own collider. Our own body is rejected
			 * by reference before any lookup, and an NPC the brain host drives is resolved from its
			 * collider map, which is one dictionary read where the resolver pays a rigidbody read
			 * and an interface component lookup. Anything else (a player, an NPC with no brain)
			 * goes through the resolver as before. */
			Collider ownCollider = controller.Character.Collider;
			AIBrainHost host = controller.Host;
			Vector3 ourPosition = controller.Character.Transform.position;
			float factionReach = Mathf.Min(DetectionRadius, MaxFactionAcquireRadius);
			float factionReachSqr = factionReach * factionReach;
			List<GameObject> sweepKeys = CopyScratch<SweepScratch>.Value.Keys;
			sweepKeys.Clear();
			for (int i = 0; i < overlapCount && i < controller.SweepHits.Length; ++i)
			{
				Collider hitCollider = controller.SweepHits[i];
				if (hitCollider == null || ReferenceEquals(hitCollider, ownCollider))
				{
					continue;
				}

				GameObject key;
				ICharacter def;
				AIController otherBrain;
				if (host != null && host.TryGetBrain(hitCollider, out otherBrain))
				{
					def = otherBrain.Character;
					key = def != null ? def.GameObject : null;
				}
				else
				{
					otherBrain = null;
					key = TargetOrdering.ResolveHitKey(hitCollider, out def);
				}

				// Ignore ourselves, and anything that is not a character.
				if (key == null || def == null || def == controller.Character)
				{
					continue;
				}

				// Nor a captive (AIController.Raid): bound and harmless, nobody's target by choice. Its brain is the host's.
				if (otherBrain != null && otherBrain.RaidOrder == RaidOrder.Captive)
				{
					continue;
				}

				/* Nor anyone invisible (CharacterFlags.IsInvisible): an NPC does not go looking for what it cannot see. One
				 * that is struck by an invisible attacker still answers (the threat path, not this sweep), and the attack
				 * ends the invisibility anyway (BaseBuffTemplate.BreaksOnAction). */
				if (AIConcealment.IsInvisibleTo(controller.Character, def))
				{
					continue;
				}

				// One body, one entry, however many colliders it owns.
				if (TargetOrdering.ContainsBody(sweepKeys, key))
				{
					continue;
				}
				sweepKeys.Add(key);

				/* A corpse is not an enemy. A dead player stays spawned until it respawns and a
				 * dead NPC through its whole decay, so without this the sweep kept returning
				 * them: the brain entered the attacking state, every picker refused the corpse,
				 * and it dropped back to idle — once per sweep, for as long as the body lay there. */
				if (!AITargetSelection.IsValidTarget(def))
				{
					continue;
				}

				/* Wildlife searches by its own rules (WildlifeRules.Notices): a predator for anything but its pack, prey for
				 * anything it must flee, a territorial animal for anything that comes too close. Everyone else, by faction
				 * alliance: an ordinary monster does not hunt deer, though it fights back if one hits it. */
				bool noticed = WildlifeRules.Notices(controller.Character, def, out bool wildSearcher);
				if (!wildSearcher)
				{
					// Faction enemies only within MaxFactionAcquireRadius (see there).
					noticed = def.Transform != null &&
						(def.Transform.position - ourPosition).sqrMagnitude <= factionReachSqr &&
						def.TryGet(out IFactionController defenderFactionController) &&
						defenderFactionController.GetAllianceLevel(ourFactionController) == FactionAllianceLevel.Enemy;
				}
				/* A town guard also goes for whom its ward wants, and for a creature in town chasing a player or a
				 * townsperson (AIController.WardNotices). Asked only of a guard, and only for what the faction check passed
				 * over, so every other NPC's sweep is unchanged. */
				if (!noticed && controller.Ward != null)
				{
					noticed = controller.WardNotices(def, otherBrain);
				}
				if (noticed)
				{
					bool lineOfSight = HasLineOfSight(controller, def);

#if UNITY_EDITOR
					Log.Debug("BaseAIState", $"{controller.gameObject.name} Enemy Detected: {def.GameObject.name} | Line of Sight: {lineOfSight}");
#endif

					if (lineOfSight)
					{
						detectedEnemies.Add(def);
					}
				}
			}
			return detectedEnemies.Count > 0;
		}
	}
}