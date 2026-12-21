using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIAttackVariant.Healer"/>: caster spacing from the enemy, but the damage rotation is interrupted to top up
	/// the most wounded nearby ally. Tuning from <see cref="HealerAttackingState"/>; the scan clock is the brain's
	/// <see cref="BrainTimers.AllyScan"/> (advanced by <see cref="AttackingStateLogic.Update"/>), the cached answer the
	/// controller's <see cref="AIController.CachedHealTarget"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Heals identify themselves.</b> An ability counts as a heal when <see cref="AIAbilityClassifier"/> finds a healing
	/// action in its ECA graph; <see cref="HealerAttackingState.HealAbilityTemplateIDs"/> is only an override for abilities
	/// the classifier reads wrongly. The filters are static delegates built once; the asset's override list is handed to
	/// them for the length of one pick (<see cref="healOverride"/>), as the defender's taunt filter does, so nothing is
	/// built or cached on the shared asset.
	/// </para>
	/// <para>
	/// <b>The ally scan's buffer</b> (<see cref="ScanScratch"/>) is one per thread: a scan fills it and reads it to the end
	/// inside one synchronous call, keeping only a single best candidate, so no two NPCs are ever mid-scan in the same
	/// buffer and nothing of it outlives the call. It is grown, never truncated
	/// (<see cref="TargetOrdering.TryGrowQueryBuffer{T}"/>): a fixed buffer let the broadphase choose which allies a
	/// healer could see at all.
	/// </para>
	/// </remarks>
	public static class HealerAttackLogic
	{
		/// <summary>Random score jitter applied when choosing between heal abilities.</summary>
		public const float HEAL_ABILITY_JITTER = 30f;

		/// <summary>One thread's overlap buffer for the ally scan.</summary>
		private sealed class ScanScratch
		{
			/// <summary>Not readonly: <see cref="TargetOrdering.TryGrowQueryBuffer{T}"/> replaces the array when a query comes back full.</summary>
			public Collider[] Hits = new Collider[TargetOrdering.QueryBufferSize(20)];
		}

		/// <summary>The override list of the asset whose pick is running on this thread; null between picks.</summary>
		[System.ThreadStatic]
		private static List<int> healOverride;

		/// <summary><see cref="IsDamageAbilityForPick"/> as a delegate, built once.</summary>
		private static readonly System.Func<Ability, bool> IsDamageAbilityFilter = IsDamageAbilityForPick;

		/// <summary><see cref="IsHealAbilityForPick"/> as a delegate, built once.</summary>
		private static readonly System.Func<Ability, bool> IsHealAbilityFilter = IsHealAbilityForPick;

		/// <summary>
		/// Panic first, then heal the most wounded ally, then fight as any ranged archetype does.
		/// </summary>
		public static void TryAttack(AIController controller, HealerAttackingState settings, ICharacter targetCharacter)
		{
			if (!controller.Character.TryGet(out IAbilityKnowledgeController abilityController))
			{
				controller.TransitionToIdleState();
				return;
			}

			if (AttackingStateLogic.HandleActivationInProgress(controller, abilityController))
				return;

			// Nothing is being cast: a heal that had the aim on an ally hands it back.
			PetSupport.EndSupportAim(controller);

			float distance = Mathf.Sqrt(controller.GetSqrDistanceToTarget());

			/* Panic first: a healer pinned in melee heals nobody. Checked before the heal scan so it escapes rather than
			 * standing still casting a long heal with a rogue on it. */
			AICombatContext panicContext = AttackingStateLogic.BuildContext(controller, settings, distance, null);
			AICombatPlan panicPlan = AICombatDecision.Plan(panicContext);
			if (Panics(panicPlan.Intent))
			{
				AttackingStateLogic.ExecutePlanCore(controller, settings, abilityController, targetCharacter, panicPlan, panicContext, null);
				return;
			}

			/* Healing priority. Not for a pet: a pet heals its owner before anyone, which is PetSupport's order, and the
			 * shared attack below runs it. This scan would heal whoever was most wounded. */
			if (controller.OwningPet == null && controller.AttackCooldownTimer <= 0f)
			{
				ICharacter injuredAlly = GetInjuredAlly(controller, settings);
				if (injuredAlly != null && TryHeal(controller, settings, abilityController, injuredAlly))
				{
					return;
				}
			}

			// Nobody to heal: behave like any other ranged archetype.
			AttackingStateLogic.TryAttackCore(controller, settings, AIAttackVariant.Healer, targetCharacter);
		}

		/// <summary>The plans a healer escapes on before any heal: fleeing, or an emergency retreat.</summary>
		public static bool Panics(AICombatIntent intent) => intent == AICombatIntent.Flee || intent == AICombatIntent.EmergencyRetreat;

		/// <summary>The healer's damage pick: the shared pick with heals (and anything not for an enemy) left out.</summary>
		public static Ability PickDamageAbility(AIController controller, HealerAttackingState settings)
		{
			List<int> previous = healOverride;
			healOverride = settings.HealAbilityTemplateIDs;
			try
			{
				return controller.PickBestAbility(AttackingStateLogic.PreferredRange(settings.PreferredDistance), IsDamageAbilityFilter);
			}
			finally
			{
				healOverride = previous;
			}
		}

		/// <summary>The best heal off cooldown that reaches the ally, or null.</summary>
		public static Ability PickHealAbility(AIController controller, HealerAttackingState settings, ICharacter ally)
		{
			float sqrDist = (ally.Transform.position - controller.Character.Transform.position).sqrMagnitude;
			List<int> previous = healOverride;
			healOverride = settings.HealAbilityTemplateIDs;
			try
			{
				return controller.PickScoredAbility(sqrDist, IsHealAbilityFilter, HEAL_ABILITY_JITTER);
			}
			finally
			{
				healOverride = previous;
			}
		}

		/// <summary>
		/// True when an ability heals, read from its ECA actions or forced by <paramref name="overrideIds"/>. Healing only,
		/// not revive: the heal rotation runs against the most wounded living ally.
		/// </summary>
		public static bool IsHealAbility(Ability ability, List<int> overrideIds)
		{
			if (ability == null || ability.Template == null)
			{
				return false;
			}

			if (AIAbilityClassifier.HasAny(ability, AIAbilityIntent.Heal))
			{
				return true;
			}

			return DefenderAttackLogic.ContainsId(overrideIds, ability.Template.ID);
		}

		/// <summary>
		/// True when an ability belongs in the damage rotation: something for an enemy (<see cref="AttackingStateLogic.IsEnemyAbility"/>,
		/// which already leaves out buffs and cleanses aimed at others) that is not a heal.
		/// </summary>
		public static bool IsDamageAbility(Ability ability, List<int> overrideIds)
		{
			return AttackingStateLogic.IsEnemyAbility(ability) && !IsHealAbility(ability, overrideIds);
		}

		private static bool IsDamageAbilityForPick(Ability ability) => IsDamageAbility(ability, healOverride);

		private static bool IsHealAbilityForPick(Ability ability) => IsHealAbility(ability, healOverride);

		/// <summary>Heals the ally, walking into reach first; false hands the update back to the damage rotation.</summary>
		private static bool TryHeal(AIController controller, HealerAttackingState settings, IAbilityKnowledgeController abilityController, ICharacter ally)
		{
			Ability healAbility = PickHealAbility(controller, settings, ally);
			if (healAbility == null)
				return false;

			float allyDistance = Vector3.Distance(
				controller.Character.Transform.position,
				ally.Transform.position);

			controller.LookTarget = ally.Transform;

			/* The aim, too. It follows the enemy otherwise, and a heal that launches along the aim flew at the enemy however
			 * far the body had turned. Handed back by EndSupportAim. */
			controller.SupportTarget = ally;

			// Reach, not Range: a heal that does not travel has a Range of zero.
			float healReach = controller.ResolveAbilityReach(healAbility);
			if (allyDistance <= healReach)
			{
				controller.Navigator.IsStopped = true;
				AttackingStateLogic.ActivateAbility(controller, settings, abilityController, healAbility);
				return true;
			}

			// Unreachable ally: fall through to the damage rotation instead of stalling on it.
			return MoveTowardAlly(controller, ally, healReach);
		}

		/// <summary>
		/// The ally most in need of healing, rescanning only when the scan interval has elapsed. "Nobody is injured" is
		/// cached as well, it being the common answer; a cached ally is re-validated on every call (alive, still hurt,
		/// still in range), and one that no longer needs healing prompts a rescan.
		/// </summary>
		/// <remarks>
		/// The clock runs on the state's own elapsed time (advanced on every update by <see cref="AttackingStateLogic.Update"/>),
		/// not the brain-tick delta: inside a state that updates once a second the tick delta held a 0.5 s cache for about 4 s.
		/// </remarks>
		public static ICharacter GetInjuredAlly(AIController controller, HealerAttackingState settings)
		{
			if (controller.AllyScanTimer > 0f)
			{
				ICharacter cached = controller.CachedHealTarget;
				if (cached == null)
				{
					// The last scan found nobody to heal; that answer stands until the next one.
					return null;
				}

				if (AITargetSelection.IsValidTarget(cached) &&
					CachedStillNeedsHealing(AITargetSelection.GetHealthPercent(cached), settings.HealThreshold,
						(cached.Transform.position - controller.Character.Transform.position).sqrMagnitude, settings.AllyScanRadius))
				{
					return cached;
				}
			}

			controller.AllyScanTimer = settings.AllyScanInterval;
			controller.CachedHealTarget = FindMostInjuredAlly(controller, settings);
			return controller.CachedHealTarget;
		}

		/// <summary>Whether a cached heal target still counts: below the threshold and inside the scan radius.</summary>
		public static bool CachedStillNeedsHealing(float healthPercent, float healThreshold, float sqrDistance, float scanRadius)
		{
			return healthPercent < healThreshold && sqrDistance <= scanRadius * scanRadius;
		}

		/// <summary>
		/// Scans for allies and returns the most injured one below the heal threshold (the healer itself included when it
		/// may heal itself), or null.
		/// </summary>
		public static ICharacter FindMostInjuredAlly(AIController controller, HealerAttackingState settings)
		{
			if (!controller.Character.TryGet(out IFactionController ourFaction))
				return null;

			ICharacter bestAlly = null;
			float bestHealthPct = settings.HealThreshold;

			// The healer is a legitimate heal candidate and is not returned by its own sweep.
			if (settings.CanHealSelf)
			{
				float selfPct = controller.GetHealthPercent();
				if (selfPct < bestHealthPct)
				{
					bestHealthPct = selfPct;
					bestAlly = controller.Character;
				}
			}

			/* Re-queried until the buffer stops coming back full, the same loop every other spatial query in the project
			 * uses: a non-allocating overlap returns at most buffer.Length results and says nothing about how many it
			 * discarded, and the broadphase chose which ones. */
			ScanScratch scratch = CopyScratch<ScanScratch>.Value;
			Collider[] allyHits = scratch.Hits;
			int overlapCount;
			while (true)
			{
				overlapCount = controller.PhysicsScene.OverlapSphere(
					controller.Character.Transform.position,
					settings.AllyScanRadius,
					allyHits,
					settings.AllyLayers,
					QueryTriggerInteraction.Ignore);

				if (!TargetOrdering.TryGrowQueryBuffer(ref allyHits, overlapCount))
				{
					break;
				}
			}
			scratch.Hits = allyHits;

			for (int i = 0; i < overlapCount && i < allyHits.Length; i++)
			{
				Collider col = allyHits[i];
				if (col == null) continue;

				/* Resolved through TargetOrdering rather than with a bare component lookup on the collider: an ally whose
				 * hitbox hangs off a child transform resolved to no character at all and could never be healed. No dedupe
				 * pass is needed: this loop keeps a single best candidate, and a body's duplicate colliders all report the
				 * same health. */
				GameObject key = TargetOrdering.ResolveHitKey(col, out ICharacter candidate);
				if (key == null || candidate == controller.Character) continue;

				if (!AITargetSelection.IsValidTarget(candidate)) continue;

				// Check faction alliance: only heal allies.
				if (!candidate.TryGet(out IFactionController candidateFaction)) continue;
				if (candidateFaction.GetAllianceLevel(ourFaction) != FactionAllianceLevel.Ally) continue;

				float healthPct = AITargetSelection.GetHealthPercent(candidate);
				if (BetterHealCandidate(healthPct, IdentityKey(candidate), bestHealthPct, IdentityKey(bestAlly)))
				{
					bestHealthPct = healthPct;
					bestAlly = candidate;
				}
			}

			// Allies' references are not kept past the scan: the buffer is shared by every healer on this thread.
			System.Array.Clear(allyHits, 0, Mathf.Min(overlapCount, allyHits.Length));

			return bestAlly;
		}

		/// <summary>
		/// Whether a candidate at <paramref name="healthPercent"/> beats the best so far: more hurt, or as hurt and with the
		/// lower identity key. Ties broken by network identity, not by whichever collider the broadphase listed first, so
		/// the same fight replayed heals the same ally.
		/// </summary>
		public static bool BetterHealCandidate(float healthPercent, int identityKey, float bestHealthPercent, int bestIdentityKey)
		{
			return healthPercent < bestHealthPercent ||
				(healthPercent == bestHealthPercent && identityKey < bestIdentityKey);
		}

		/// <summary>
		/// A candidate's cross-run stable sort key: its network system's id, or <see cref="int.MaxValue"/> for
		/// anything unspawned or absent so it never wins a tie.
		/// </summary>
		public static int IdentityKey(ICharacter candidate)
		{
			if (candidate == null || !candidate.IsSpawned || candidate.NetworkObject == null || candidate.NetworkObject.FirstSystem == null)
			{
				return int.MaxValue;
			}
			// Nucleus ids are unsigned; one past the signed range still sorts below the absent.
			uint id = candidate.NetworkObject.FirstSystem.Id;
			return id < int.MaxValue ? (int)id : int.MaxValue - 1;
		}

		/// <summary>
		/// Walks toward an ally until <paramref name="stopRange"/>; false when the ally cannot be reached (no path, or only
		/// a partial one), so the healer goes back to its damage rotation rather than stalling on an ally it cannot reach.
		/// </summary>
		private static bool MoveTowardAlly(AIController controller, ICharacter ally, float stopRange)
		{
			if (ally == null)
				return false;

			controller.Resume();

			float sphereRadius = Mathf.Max(stopRange * AICombatDecision.RANGE_APPROACH_FACTOR, 0.1f);

			Vector3 approach = Vector3Extensions.GetNearestPositionOnSphere(
				controller.Character.Transform.position,
				ally.Transform.position,
				sphereRadius);

			return controller.TryMoveTo(approach) != AIMovementResult.Failed && !controller.LastPathWasPartial;
		}
	}
}
