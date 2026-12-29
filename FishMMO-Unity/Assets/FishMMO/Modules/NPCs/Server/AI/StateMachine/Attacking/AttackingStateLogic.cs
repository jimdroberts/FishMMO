using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>What the chase-obstruction check decided for this update (<see cref="AttackingStateLogic.StepObstruction"/>).</summary>
	public enum ChaseObstructionStep : byte
	{
		/// <summary>The way is clear: the unreachable timer is reset.</summary>
		Clear = 0,

		/// <summary>Waiting at the water's edge for a target out in it: face it and keep waiting.</summary>
		HoldShore = 1,

		/// <summary>Blocked, still inside the grace period: try to walk round the obstruction.</summary>
		Recover = 2,

		/// <summary>Out of patience: let the target go.</summary>
		GiveUp = 3,
	}

	/// <summary>
	/// <see cref="AIStateKind.Attacking"/> as data: target selection, spacing, ability activation and mid-combat
	/// re-targeting for every attacking flavour, as static functions over the brain and its row. Tuning from the
	/// <see cref="BaseAttackingState"/> asset (and its subclass's extra fields); every per-NPC number lives in the brain's
	/// row (<see cref="BrainTimers"/>, <see cref="BrainBudgets"/>) or on the controller (the target, the cached heal
	/// target), never on the asset, which every NPC using it shares.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One update, variant hooks at fixed points.</b> The update order is the old <c>BaseAttackingState.UpdateState</c>:
	/// pacing timer, pet leash, self-dead check, lost target (re-sweep or the end of the fight), the attack, then the
	/// periodic target re-evaluation. What used to be virtual methods a subclass overrode are now switches on the row's
	/// <see cref="AIAttackVariant"/>, each calling that flavour's static functions: <see cref="RogueAttackLogic"/> (flank
	/// before the attack, the flank budget beside the re-evaluation), <see cref="DefenderAttackLogic"/> (lead with a taunt,
	/// body-block; the town guard's rescue rules), <see cref="HealerAttackLogic"/> (panic, then heal, then fight) and
	/// <see cref="TownsfolkFleeLogic"/> (never fights: runs for the watch). Melee, Ranged and Caster are tuning only.
	/// </para>
	/// <para>
	/// <b>Module variants.</b> A variant beyond <see cref="AIAttackVariant.TownsfolkFlee"/> (the Pets module's attacking
	/// state, the Wildlife module's flee) is not built in: its module registers it with
	/// <see cref="AIStateDispatch.Register"/>, and its hooks may call the functions here (<see cref="EnterCore"/>,
	/// <see cref="ExitCore"/>, <see cref="UpdateCore"/>, <see cref="EndCombat"/>...). Called with such a variant, the
	/// functions here run the base flavour, which is what an unregistered module state's inherited methods did.
	/// </para>
	/// </remarks>
	public static class AttackingStateLogic
	{
		/// <summary>
		/// <see cref="IsEnemyAbility"/> as a delegate, built once. A method group passed per pick allocates a delegate
		/// under C# 9.
		/// </summary>
		public static readonly System.Func<Ability, bool> IsEnemyAbilityFilter = IsEnemyAbility;

		/// <summary>True for a variant whose logic is built in here (Base to TownsfolkFlee).</summary>
		public static bool IsBuiltInVariant(byte variant) => variant <= (byte)AIAttackVariant.TownsfolkFlee;

		// --- Entry points: AIStateDispatch calls these by variant; the asset forwards to them ------------------------

		/// <summary>Enters the attacking state of <paramref name="variant"/>.</summary>
		public static void Enter(AIController controller, BaseAttackingState settings, AIAttackVariant variant)
		{
			switch (variant)
			{
				case AIAttackVariant.TownsfolkFlee:
					if (settings is TownsfolkFleeState flee)
					{
						TownsfolkFleeLogic.Enter(controller, flee);
						return;
					}
					break;

				case AIAttackVariant.Rogue:
					if (settings is RogueAttackingState rogue)
					{
						EnterCore(controller, settings);
						controller.FlankTimer = rogue.MaxFlankSeconds;
						return;
					}
					break;
			}
			EnterCore(controller, settings);
		}

		/// <summary>Exits the attacking state of <paramref name="variant"/>.</summary>
		public static void Exit(AIController controller, BaseAttackingState settings, AIAttackVariant variant)
		{
			if (variant == AIAttackVariant.TownsfolkFlee)
			{
				// Beside a guard is a flight's own resting place, not a fight's.
				controller.FleeSheltered = false;
			}
			ExitCore(controller, settings);
		}

		/// <summary>One update of the attacking state of <paramref name="variant"/>, covering <paramref name="deltaTime"/>.</summary>
		public static void Update(AIController controller, BaseAttackingState settings, AIAttackVariant variant, float deltaTime)
		{
			switch (variant)
			{
				case AIAttackVariant.TownsfolkFlee:
					if (settings is TownsfolkFleeState flee)
					{
						TownsfolkFleeLogic.Update(controller, flee, deltaTime);
						return;
					}
					break;

				case AIAttackVariant.Healer:
					/* The scan clock advances here, on every update, rather than where the scan is asked for: the scan is
					 * asked for only on updates whose attack cooldown has expired, so a clock advanced there would skip the
					 * time between. See HealerAttackLogic.GetInjuredAlly. */
					controller.AllyScanTimer -= deltaTime;
					break;
			}
			UpdateCore(controller, settings, variant, deltaTime);
		}

		/// <summary>Picks the target among <paramref name="targets"/> for the attacking state of <paramref name="variant"/>.</summary>
		public static void PickTarget(AIController controller, BaseAttackingState settings, AIAttackVariant variant, List<ICharacter> targets)
		{
			if (variant == AIAttackVariant.TownsfolkFlee)
			{
				TownsfolkFleeLogic.PickTarget(controller, targets);
				return;
			}
			PickTargetCore(controller, targets);
		}

		/// <summary>
		/// Whether the attacking state of <paramref name="variant"/> goes looking for enemies. A townsperson never does:
		/// it only flees what actually hurts it, never a passing player of the wrong faction.
		/// </summary>
		public static bool SweepsForEnemies(AIAttackVariant variant) => variant != AIAttackVariant.TownsfolkFlee;

		// --- The base flavour ------------------------------------------------------------------------------------------

		/// <summary>The shared entry: run speed, pacing timer cleared, a fresh kite budget.</summary>
		public static void EnterCore(AIController controller, BaseAttackingState settings)
		{
			// Allow the agent to run
			controller.Navigator.Speed = controller.RunSpeed;
			controller.AttackCooldownTimer = 0f;
			controller.Kite.Reset(settings.KiteBudgetSeconds);
		}

		/// <summary>
		/// The shared exit: walk speed and, unless the NPC is stepping into a combat sub-state or handing the fight to a
		/// boss phase's own attacking state, the target dropped, the ring slot freed and any cast interrupted.
		/// </summary>
		public static void ExitCore(AIController controller, BaseAttackingState settings)
		{
			// Return to walk speed
			controller.Navigator.Speed = controller.WalkSpeed;

			/* A transition into a combat sub-state (orbit, flank, kite) is not a disengage. Clearing the target here is what
			 * previously broke every variety roll: the sub-state was handed a null target and bailed straight to idle. Nor
			 * is a boss phase handing the fight to its own attacking state (AIController.HandOverFight): the new state
			 * carries on against the same target, in the same ring slot, with the cast still going. */
			BaseAIState pending = controller.PendingState;
			if (KeepsTargetOnExit(pending != null, pending != null && pending.KeepsCombatTarget, controller.IsHandingOverFight))
			{
				return;
			}

			// Leaving combat frees this attacker's place in the ring so the pack closes up.
			ReleaseCombatSlot(controller);

			controller.Target = null;
			controller.LookTarget = null;
			if (controller.Character.TryGet(out IAbilityKnowledgeController abilityController))
			{
				abilityController.Interrupt(null); // Ensure any cast is stopped
			}
		}

		/// <summary>
		/// Whether leaving the attacking state keeps the target: only for a transition into a state that continues the
		/// fight (<see cref="BaseAIState.KeepsCombatTarget"/>) or a boss phase's hand-over.
		/// </summary>
		public static bool KeepsTargetOnExit(bool hasPendingState, bool pendingKeepsCombatTarget, bool handingOverFight)
		{
			return hasPendingState && (pendingKeepsCombatTarget || handingOverFight);
		}

		/// <summary>
		/// The shared update, in the order it always ran: pacing timer, pet leash, self-dead check, lost or dead target,
		/// the attack, the periodic target re-evaluation.
		/// </summary>
		public static void UpdateCore(AIController controller, BaseAttackingState settings, AIAttackVariant variant, float deltaTime)
		{
			if (controller.AttackCooldownTimer > 0f)
			{
				controller.AttackCooldownTimer -= deltaTime;
			}

			// A pet's leash anchor travels with its owner; check it before anything else.
			if (!UpdatePetLeash(controller, settings))
			{
				return;
			}

			// Check if the AI is dead
			if (!controller.Character.TryGet(out ICharacterDamageController damageController) ||
				!damageController.IsAlive)
			{
				// If AI is dead, stop attacking
				controller.TransitionToIdleState();
				return;
			}

			/* A target it can no longer see (AIConcealment) is dropped, and the grudge with it. Whoever else it is fighting is
			 * found below, so a party does not lose its enemy when one of them vanishes. */
			ICharacter concealed = controller.TargetCharacter;
			if (concealed != null && controller.LosesConcealedTarget(concealed, deltaTime))
			{
				controller.Aggression?.RemoveEntry(concealed.ID);
				ReleaseCombatSlot(controller);
				controller.Target = null;
				controller.LookTarget = null;
				if (controller.Character.TryGet(out IAbilityKnowledgeController abilityController))
				{
					abilityController.Interrupt(null);
				}
			}

			// Check if the target is lost or inactive
			if (controller.Target == null ||
				!controller.Target.gameObject.activeSelf)
			{
				// Re-use the controller's buffer to avoid per-update allocations.
				controller.CombatTargetBuffer.Clear();
				if (controller.AttackingState != null &&
					settings.SweepForEnemies(controller, controller.CombatTargetBuffer))
				{
					controller.ChangeState(controller.AttackingState, controller.CombatTargetBuffer);
					return;
				}

				EndCombat(controller);
				return;
			}

			// Verify the target is still alive
			ICharacter targetCharacter = controller.TargetCharacter;
			if (targetCharacter == null ||
				!targetCharacter.TryGet(out ICharacterDamageController targetDamage) ||
				!targetDamage.IsAlive)
			{
				controller.Target = null;
				controller.LookTarget = null;
				EndCombat(controller);
				return;
			}

			// Try to attack the current target
			TryAttack(controller, settings, variant, targetCharacter);

			// Periodically re-evaluate target using the personality's targeting mode.
			ReevaluateTarget(controller, settings, variant, deltaTime);
		}

		/// <summary>
		/// Keeps a pet's leash anchored to its owner and breaks off the fight if the pet has chased its target too far from
		/// them.
		/// </summary>
		/// <returns>False if the pet disengaged and the caller should stop.</returns>
		public static bool UpdatePetLeash(AIController controller, BaseAttackingState settings)
		{
			IAICompanion pet = controller.Character as IAICompanion;
			if (pet == null || pet.PetOwner == null || pet.PetOwner.Transform == null)
			{
				return true;
			}

			/* AIController.Home already resolves to the owner's live position for a pet, so the inherited leash check tracks
			 * the owner without this state having to write anything. What is left here is the pet-specific range at which it
			 * gives up the chase. */
			Vector3 ownerPosition = pet.PetOwner.Transform.position;
			float sqrDistance = (controller.Character.Transform.position - ownerPosition).sqrMagnitude;
			if (PetLeashHolds(sqrDistance, settings.OwnerLeashRange))
			{
				return true;
			}

			EndCombat(controller);
			return false;
		}

		/// <summary>Whether a pet <paramref name="sqrDistance"/> (squared) from its owner is still inside its leash; 0 or less is no leash.</summary>
		public static bool PetLeashHolds(float sqrDistance, float ownerLeashRange)
		{
			return ownerLeashRange <= 0f || sqrDistance <= ownerLeashRange * ownerLeashRange;
		}

		/// <summary>
		/// Called when the NPC has run out of targets: a wild NPC drifts into a movement state, a pet returns to its
		/// owner's heel. The fight's grudges go with it.
		/// </summary>
		public static void EndCombat(AIController controller)
		{
			ReleaseCombatSlot(controller);

			/* The fight is over, so the grudges go with it. A table left behind was the half of the stuck-NPC defect this
			 * side of the brain owned: the target walked out of the detection radius, the NPC drifted off with its table
			 * still full, and when combat entry was an empty-to-non-empty edge every later hit from range was recorded and
			 * ignored. Entry no longer depends on the table, but a stale one still skews the next fight's target pick, keeps
			 * the NPC out of shelter and holds its retreat streak open. Emptying it also ends that streak: this is the end
			 * of a fight, which is what the streak's reset is keyed to. */
			controller.AggressionState?.Clear();

			if (controller.Character is IAICompanion)
			{
				/* A pet's idle state is its follow state. Sending it to a random movement state would have it wander off
				 * from the owner it belongs to. */
				controller.Target = null;
				controller.LookTarget = null;
				controller.TransitionToIdleState();
				return;
			}

			controller.TransitionToRandomMovementState();
		}

		/// <summary>Gives up this NPC's slot in whatever ring it currently occupies.</summary>
		public static void ReleaseCombatSlot(AIController controller)
		{
			if (controller.Character != null)
			{
				AICombatSlots.Release(controller.Character.ID);
			}
		}

		// --- Targeting -------------------------------------------------------------------------------------------------

		/// <summary>A passive pet stops fighting the moment its ordered target is gone; it does not go looking for the next one.</summary>
		public static bool RefusesNewTarget(AIController controller)
		{
			return controller.Character is IAICompanion pet && pet.Stance == PetStance.Passive;
		}

		/// <summary>
		/// Picks a valid target from <paramref name="targets"/> by the group role, the personality's
		/// <see cref="AITargetingMode"/>, and the aggression table, in that order; with none, the fight ends.
		/// </summary>
		public static void PickTargetCore(AIController controller, List<ICharacter> targets)
		{
			if (RefusesNewTarget(controller))
			{
				EndCombat(controller);
				return;
			}

			ICharacter target = null;

			// Role-based group targeting.
			if (controller.Group != null && controller.GroupRole != NPCGroupRole.None)
			{
				target = PickRoleBasedTarget(controller, targets);
			}

			// Personality-driven targeting.
			if (target == null)
			{
				target = PickByTargetingMode(controller, targets);
			}

			// Fallback: pick the first alive candidate.
			if (target == null)
			{
				target = FirstAlive(targets);
			}

			if (target != null)
			{
				controller.Target = target.Transform;
				controller.LookTarget = target.Transform;
			}
			else
			{
				// No valid target found, transition out of attacking state
				EndCombat(controller);
			}
		}

		/// <summary>
		/// Selects a target by the personality's <see cref="AITargetingMode"/>; the aggression table when no personality is
		/// assigned. Null when the mode produced nothing.
		/// </summary>
		public static ICharacter PickByTargetingMode(AIController controller, List<ICharacter> targets)
		{
			AITargetingMode mode = controller.Personality != null
				? controller.Personality.TargetingMode
				: AITargetingMode.Threat;

			switch (mode)
			{
				case AITargetingMode.Random:
					return AITargetSelection.PickRandom(targets, controller.NpcRNG);

				case AITargetingMode.Weakest:
					return AITargetSelection.PickWeakest(targets);

				case AITargetingMode.Nearest:
					return AITargetSelection.PickNearest(targets, controller.Character.Transform.position);

				default:
					if (controller.Aggression != null && controller.Aggression.HasAggression)
					{
						return controller.Aggression.PickTarget(targets, controller.NpcRNG);
					}
					return null;
			}
		}

		/// <summary>The first living, active candidate, or null.</summary>
		public static ICharacter FirstAlive(List<ICharacter> targets)
		{
			if (targets == null) return null;

			for (int i = 0; i < targets.Count; i++)
			{
				ICharacter candidate = targets[i];
				if (AITargetSelection.IsValidTarget(candidate))
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>
		/// Selects a target by the controller's <see cref="NPCGroupRole"/>: a tank by threat, DPS and Support the pack's
		/// shared focus. Null when the role produces nothing (the caller falls through). The healer role is the healer
		/// flavour's business, not this one's.
		/// </summary>
		public static ICharacter PickRoleBasedTarget(AIController controller, List<ICharacter> targets)
		{
			switch (controller.GroupRole)
			{
				case NPCGroupRole.Tank:
					// Tank: always target the highest-threat entry.
					if (controller.Aggression == null || !controller.Aggression.HasAggression)
						return null;
					return controller.Aggression.PickTarget(targets, controller.NpcRNG);

				case NPCGroupRole.DPS:
				case NPCGroupRole.Support:
					// DPS/Support: follow the group's shared target when available.
					return PickGroupSharedTarget(controller);

				default:
					return null;
			}
		}

		/// <summary>The group's shared target if it is still alive and active.</summary>
		private static ICharacter PickGroupSharedTarget(AIController controller)
		{
			/* The pack's identity-checked focus, not a component lookup on a stored transform: a pooled character's
			 * transform outlives it and is handed to the pool's next occupant, who would have become the whole pack's focus. */
			ICharacter groupTarget = controller.Group != null ? controller.Group.GroupTargetCharacter : null;
			return AITargetSelection.IsValidTarget(groupTarget) ? groupTarget : null;
		}

		/// <summary>The re-evaluation flavour by variant: the rogue spends its flank budget on the same clock first.</summary>
		private static void ReevaluateTarget(AIController controller, BaseAttackingState settings, AIAttackVariant variant, float deltaTime)
		{
			if (variant == AIAttackVariant.Rogue && settings is RogueAttackingState rogue)
			{
				RogueAttackLogic.StepFlankBudget(controller, rogue, deltaTime);
			}
			ReevaluateTargetCore(controller, settings, deltaTime);
		}

		/// <summary>
		/// Periodically reconsiders the current target: a threat-led NPC switches on a decisive aggression lead, a
		/// rampaging one re-rolls onto a random nearby enemy at its personality's retarget chance.
		/// </summary>
		/// <remarks>
		/// Candidates come from a fresh detection sweep. The out-of-combat sweep's buffer is skipped for the whole fight, so
		/// it holds stale colliders from before combat started and could retarget onto something no longer present.
		/// </remarks>
		public static void ReevaluateTargetCore(AIController controller, BaseAttackingState settings, float deltaTime)
		{
			float timer = controller.TargetReevaluationTimer;
			bool due = ReevaluationDue(ref timer, deltaTime, settings.TargetReevaluationRate);
			if (settings.TargetReevaluationRate > 0f)
			{
				controller.TargetReevaluationTimer = timer;
			}
			if (!due)
				return;

			if (controller.Target == null)
				return;

			ICharacter currentTarget = controller.TargetCharacter;
			if (currentTarget == null)
				return;

			// Rampage: unfocused re-targeting that ignores threat entirely.
			float retargetChance = controller.Personality != null
				? controller.Personality.EffectiveRetargetChance
				: 0f;

			if (retargetChance > 0f)
			{
				DeterministicRNG rng = controller.NpcRNG;
				if ((rng ?? DeterministicRNG.Shared).NextFloat() < retargetChance)
				{
					controller.CombatTargetBuffer.Clear();
					if (settings.SweepForEnemies(controller, controller.CombatTargetBuffer))
					{
						ICharacter roll = AITargetSelection.PickRandom(controller.CombatTargetBuffer, rng);
						if (roll != null && roll != currentTarget)
						{
							controller.Target = roll.Transform;
							controller.LookTarget = roll.Transform;
						}
					}
				}
				return;
			}

			// Threat: only switch on a decisive aggression lead.
			if (controller.Aggression == null || !controller.Aggression.HasAggression)
				return;

			controller.CombatTargetBuffer.Clear();
			if (!settings.SweepForEnemies(controller, controller.CombatTargetBuffer))
				return;

			long currentID = currentTarget.ID;
			for (int i = 0; i < controller.CombatTargetBuffer.Count; i++)
			{
				ICharacter candidate = controller.CombatTargetBuffer[i];
				if (candidate == null || candidate.ID == currentID)
					continue;

				if (controller.Aggression.ShouldSwitchTarget(currentID, candidate.ID, settings.AggressionSwitchThreshold))
				{
					controller.Target = candidate.Transform;
					controller.LookTarget = candidate.Transform;
					return;
				}
			}
		}

		/// <summary>
		/// Counts the re-evaluation clock down by <paramref name="deltaTime"/> and says whether a re-evaluation is due,
		/// re-arming it to <paramref name="rate"/> when it is. A rate of 0 or less never re-evaluates and leaves the clock.
		/// </summary>
		public static bool ReevaluationDue(ref float timer, float deltaTime, float rate)
		{
			if (rate <= 0f)
			{
				return false;
			}
			timer -= deltaTime;
			if (timer > 0f)
			{
				return false;
			}
			timer = rate;
			return true;
		}

		// --- The attack ------------------------------------------------------------------------------------------------

		/// <summary>The attack by variant: the rogue flanks first, the healer heals first; everyone else attacks.</summary>
		private static void TryAttack(AIController controller, BaseAttackingState settings, AIAttackVariant variant, ICharacter targetCharacter)
		{
			switch (variant)
			{
				case AIAttackVariant.Rogue:
					if (settings is RogueAttackingState rogue)
					{
						RogueAttackLogic.TryAttack(controller, rogue, targetCharacter);
						return;
					}
					break;

				case AIAttackVariant.Healer:
					if (settings is HealerAttackingState healer)
					{
						HealerAttackLogic.TryAttack(controller, healer, targetCharacter);
						return;
					}
					break;
			}
			TryAttackCore(controller, settings, variant, targetCharacter);
		}

		/// <summary>
		/// The shared attack: hold while a cast is in progress, a pet's support first, the variety roll, the ability pick
		/// (by variant), the aim-lock gate, <see cref="AICombatDecision.Plan"/>, then the plan carried out (by variant).
		/// </summary>
		public static void TryAttackCore(AIController controller, BaseAttackingState settings, AIAttackVariant variant, ICharacter targetCharacter)
		{
			if (!controller.Character.TryGet(out IAbilityKnowledgeController abilityController))
			{
				controller.TransitionToIdleState();
				return;
			}

			if (HandleActivationInProgress(controller, abilityController))
				return;

			// Nothing is being cast: a heal or buff that had the aim on a friend hands it back.
			PetSupport.EndSupportAim(controller);

			// A pet looks after its owner, and then its friends, before it attacks anything.
			if (TrySupportAsPet(controller, settings, abilityController))
				return;

			float distance = Mathf.Sqrt(controller.GetSqrDistanceToTarget());

			// Occasionally step into a positioning sub-state instead of attacking flat-footed.
			if (TryMovementVariety(controller, settings, distance))
				return;

			Ability chosenAbility = controller.AttackCooldownTimer > 0f ? null : PickAbility(controller, settings, variant);

			/* An aim profile that demands a moment's lock withholds the cast until it has one.
			 *
			 * The ability is dropped rather than a new intent invented, so the planner simply sees "nothing to cast" and
			 * routes to spacing: the NPC keeps positioning and closing while its aim settles, which is what an archer
			 * drawing a bead actually looks like. */
			if (chosenAbility != null && !HasAimLock(controller))
			{
				chosenAbility = null;
			}

			AICombatContext context = BuildContext(controller, settings, distance, chosenAbility);
			AICombatPlan plan = AICombatDecision.Plan(context);

			ExecutePlan(controller, settings, variant, abilityController, targetCharacter, plan, context, chosenAbility);
		}

		/// <summary>
		/// A pet's heals and buffs, ahead of its attack: on its owner first, then on itself and its friends
		/// (<see cref="PetSupport"/>). Paced by the same attack timer as the rotation, so supporting does not double the
		/// pet's casting rate.
		/// </summary>
		/// <returns>True when the pet is casting or walking for a friend this update.</returns>
		public static bool TrySupportAsPet(AIController controller, BaseAttackingState settings, IAbilityKnowledgeController abilityController)
		{
			if (controller.OwningPet == null || controller.AttackCooldownTimer > 0f)
			{
				return false;
			}

			switch (PetSupport.Plan(controller, settings.EnemyLayers, true, out PetSupport.Choice choice))
			{
				case PetSupport.Step.Cast:
					PetSupport.BeginCast(controller, choice);
					if (ActivateAbility(controller, settings, abilityController, choice.Ability))
					{
						return true;
					}
					PetSupport.EndSupportAim(controller);
					return false;

				case PetSupport.Step.Moving:
					return true;

				default:
					return false;
			}
		}

		/// <summary>The ability pick by variant: a defender leads with its taunt, a healer keeps heals out of the rotation.</summary>
		private static Ability PickAbility(AIController controller, BaseAttackingState settings, AIAttackVariant variant)
		{
			switch (variant)
			{
				case AIAttackVariant.Defender:
				case AIAttackVariant.TownGuard:
					if (settings is DefenderAttackingState defender)
					{
						return DefenderAttackLogic.PickAbility(controller, defender, variant);
					}
					break;

				case AIAttackVariant.Healer:
					if (settings is HealerAttackingState healer)
					{
						return HealerAttackLogic.PickDamageAbility(controller, healer);
					}
					break;
			}
			return PickAbilityCore(controller, settings);
		}

		/// <summary>The shared pick: the best enemy ability within the preferred distance (any, at 0).</summary>
		public static Ability PickAbilityCore(AIController controller, BaseAttackingState settings)
		{
			return controller.PickBestAbility(
				PreferredRange(settings.PreferredDistance),
				IsEnemyAbilityFilter);
		}

		/// <summary>The range the picker prefers: the preferred distance, or no limit when it is 0.</summary>
		public static float PreferredRange(float preferredDistance) => preferredDistance > 0f ? preferredDistance : float.MaxValue;

		/// <summary>
		/// True when an ability is something to aim at an enemy: anything offensive, a purely supportive one only when the
		/// NPC casts it on itself, and anything the classifier cannot read (so older content keeps working).
		/// </summary>
		/// <remarks>
		/// The classifier reads what an ability does out of its ECA actions, so this needs no list of ability IDs on the
		/// state. Deliberately permissive at the edges: an ability that both damages and buffs stays in; a self-cast shield
		/// stays in. Only an ability that is purely supportive and aimed at someone else is excluded, which is the case that
		/// produced an NPC healing the player it was trying to kill.
		/// </remarks>
		public static bool IsEnemyAbility(Ability ability)
		{
			if (ability == null || ability.Template == null)
			{
				return false;
			}

			AIAbilityIntent intent = AIAbilityClassifier.Classify(ability);

			// Anything with an offensive component belongs in the attack rotation.
			if (intent.IsOffensive())
			{
				return true;
			}

			// Purely supportive: only if the NPC is casting it on itself.
			if (intent.IsSupportive())
			{
				return ability.Template.AbilitySpawnTarget == AbilitySpawnTarget.Self;
			}

			return true;
		}

		/// <summary>
		/// The decision context for this update from the archetype's tuning and the current combat measurements.
		/// </summary>
		public static AICombatContext BuildContext(AIController controller, BaseAttackingState settings, float distance, Ability chosenAbility)
		{
			AICombatContext context = default;
			context.Distance = distance;
			context.EmergencyRetreatThreshold = settings.EmergencyRetreatThreshold;
			context.HasUsableAbility = chosenAbility != null;
			// Reach, not Range: Range is zero for anything that does not travel. See AIAbilityReach.
			context.AbilityRange = chosenAbility != null ? controller.ResolveAbilityReach(chosenAbility) : 0f;
			context.MeleeReach = GetMeleeReach(controller);
			context.KiteExhausted = controller.Kite.Exhausted;
			context.RetreatExhausted = controller.Retreat.Exhausted;

			/* Spacing the NPC can actually fight at. The archetype's numbers are fitted to the longest reach among the
			 * abilities this NPC really knows, so a caster archetype on a melee kit closes in rather than holding a range it
			 * cannot attack from. */
			AICombatDecision.ResolveSpacing(settings.PreferredDistance, settings.MinComfortDistance, controller.MaxOffensiveReach,
				out float effectivePreferred, out float effectiveComfort);
			context.PreferredDistance = effectivePreferred;
			context.MinComfortDistance = effectiveComfort;
			context.HealthPercent = controller.GetHealthPercent();
			context.WasAttacking = controller.WasAttackingLastTick;

			AICombatPersonality personality = controller.Personality;
			context.FleeHealthThreshold = personality != null ? personality.EffectiveRetreatHealthThreshold : 0f;
			context.CanFlee = personality != null && controller.RetreatState != null;

			return context;
		}

		/// <summary>The melee engagement distance: the agent's footprint, never under one metre.</summary>
		public static float GetMeleeReach(AIController controller) => MeleeReach(controller.Navigator.Radius);

		/// <summary>The melee engagement distance for an agent of <paramref name="agentRadius"/>: its diameter, at least 1 m.</summary>
		public static float MeleeReach(float agentRadius) => (agentRadius * 2.0f).Max(1.0f);

		/// <summary>The plan carried out by variant: a defender (and a town guard) holds the line before anything else.</summary>
		private static void ExecutePlan(AIController controller, BaseAttackingState settings, AIAttackVariant variant,
			IAbilityKnowledgeController abilityController, ICharacter targetCharacter, AICombatPlan plan, in AICombatContext context,
			Ability chosenAbility)
		{
			if ((variant == AIAttackVariant.Defender || variant == AIAttackVariant.TownGuard) &&
				settings is DefenderAttackingState defender &&
				DefenderAttackLogic.TryHoldTheLine(controller, defender, variant, plan.Intent))
			{
				return;
			}
			ExecutePlanCore(controller, settings, abilityController, targetCharacter, plan, context, chosenAbility);
		}

		/// <summary>Carries out a decided <see cref="AICombatPlan"/>.</summary>
		public static void ExecutePlanCore(
			AIController controller,
			BaseAttackingState settings,
			IAbilityKnowledgeController abilityController,
			ICharacter targetCharacter,
			AICombatPlan plan,
			in AICombatContext context,
			Ability chosenAbility)
		{
			// Nobody strikes through a shut door: up to it, and there it waits (HandleChaseObstruction).
			if (controller.IsShutOffFrom(targetCharacter))
			{
				chosenAbility = null;
				if (CountsAsEngaged(plan.Intent))
				{
					plan.Intent = AICombatIntent.CloseDistance;
					plan.DesiredDistance = 0f;
				}
			}

			// Remembered for the next update's range hysteresis.
			controller.WasAttackingLastTick = CountsAsEngaged(plan.Intent);

			/* Kiting is budgeted and slower than a chase. The budget is charged AFTER the plan that consumed it, so the
			 * update that spends the last of it still backs away; the next one holds. Speed drops while backing away so a
			 * pursuing player gains ground, and comes back to a run for everything else. */
			bool kiting = IsKiting(plan.Intent);
			controller.Kite.Tick(kiting, controller.StateDeltaTime, settings.KiteBudgetSeconds, settings.KiteRecoverySeconds);
			controller.Navigator.Speed = MoveSpeed(controller.RunSpeed, kiting, settings.KiteSpeedMultiplier);

			switch (plan.Intent)
			{
				case AICombatIntent.Flee:
					abilityController.Interrupt(null);
					controller.ChangeState(controller.RetreatState);
					return;

				case AICombatIntent.EmergencyRetreat:
					abilityController.Interrupt(null);
					if (settings.EmergencyRetreatState != null)
					{
						controller.ChangeState(settings.EmergencyRetreatState);
						return;
					}
					RetreatFromTarget(controller, plan.DesiredDistance);
					return;

				case AICombatIntent.BackAway:
					if (plan.FireWhileMoving && chosenAbility != null)
					{
						ActivateAbility(controller, settings, abilityController, chosenAbility);
					}
					RetreatFromTarget(controller, plan.DesiredDistance);
					return;

				case AICombatIntent.Attack:
					PerformAttack(controller, settings, abilityController, chosenAbility);
					return;

				case AICombatIntent.CloseDistance:
					MoveTowardTarget(controller, settings, plan.DesiredDistance);
					return;

				default:
					controller.Navigator.IsStopped = true;
					return;
			}
		}

		/// <summary>Whether a plan counts as engaged for the next update's range hysteresis: attacking or holding.</summary>
		public static bool CountsAsEngaged(AICombatIntent intent) => intent == AICombatIntent.Attack || intent == AICombatIntent.HoldPosition;

		/// <summary>Whether a plan spends the kite budget: backing away, or an emergency retreat.</summary>
		public static bool IsKiting(AICombatIntent intent) => intent == AICombatIntent.BackAway || intent == AICombatIntent.EmergencyRetreat;

		/// <summary>The agent speed for a plan: a run, slowed by the kite multiplier (clamped to 0.1-1) while kiting.</summary>
		public static float MoveSpeed(float runSpeed, bool kiting, float kiteSpeedMultiplier)
		{
			return kiting ? runSpeed * Mathf.Clamp(kiteSpeedMultiplier, 0.1f, 1f) : runSpeed;
		}

		/// <summary>Rolls for a step into one of the asset's variety states; true when a transition happened.</summary>
		public static bool TryMovementVariety(AIController controller, BaseAttackingState settings, float distance)
		{
			if (settings.MovementVarietyChance <= 0f || settings.VarietyStates == null || settings.VarietyStates.Count < 1)
				return false;

			if (!VarietyInReach(distance, settings.PreferredDistance, GetMeleeReach(controller), settings.VarietyEngagementMultiplier))
				return false;

			DeterministicRNG rng = controller.NpcRNG;
			if ((rng ?? DeterministicRNG.Shared).NextFloat() >= settings.MovementVarietyChance)
				return false;

			// The NPC's own stream, as the chance roll above: the pick must replay from the seed (AIRandom).
			BaseAIState variety = AIRandom.Pick(rng, settings.VarietyStates);
			if (variety == null)
				return false;

			controller.ChangeState(variety);
			return true;
		}

		/// <summary>
		/// Whether the target is close enough for a variety roll: within <paramref name="multiplier"/> times the engagement
		/// distance (the preferred distance, or the melee reach at 0), so an NPC does not strafe while still closing.
		/// </summary>
		public static bool VarietyInReach(float distance, float preferredDistance, float meleeReach, float multiplier)
		{
			float engageDistance = preferredDistance > 0f ? preferredDistance : meleeReach;
			return distance <= engageDistance * multiplier;
		}

		/// <summary>Stops for accuracy and activates the chosen ability.</summary>
		public static void PerformAttack(AIController controller, BaseAttackingState settings, IAbilityKnowledgeController abilityController, Ability ability)
		{
			// Stop moving while attacking for accuracy.
			controller.Navigator.IsStopped = true;

			ActivateAbility(controller, settings, abilityController, ability);
		}

		/// <summary>
		/// Queues an ability and, only if it was queued, rolls the cast's aim and arms the per-NPC attack pacing timer.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The timer lives in the brain's row, not on the shared asset. It is armed only on success: a refused activation
		/// is retried on the next update instead of being waited out as if it had been made.
		/// </para>
		/// <para>
		/// The aim is rolled once, here, the single funnel every AI cast passes through: rolling before the Activate would
		/// spend a draw on a cast that then failed, and rolling per update would advance the NPC's stream thirty times a
		/// second and change every other consumer of it (cooldown jitter, target selection, movement variety).
		/// </para>
		/// </remarks>
		/// <returns>True when the ability was queued.</returns>
		public static bool ActivateAbility(AIController controller, BaseAttackingState settings, IAbilityKnowledgeController abilityController, Ability ability)
		{
			if (ability == null)
				return false;

			// Held for channeled/charged abilities so the activation pipeline keeps the held state; regular ones are not.
			bool held = abilityController.RequiresHeld(ability.ID);
			if (!abilityController.Activate(ability.ID, held))
			{
				return false;
			}

			AIAimProfile aimProfile = controller.Archetype != null ? controller.Archetype.AimProfile : null;
			controller.RollAimForCast(aimProfile, ability.Speed);

			if (settings.AttackCooldown > 0f)
			{
				float jitter = 0f;
				if (settings.AttackCooldownJitter > 0f)
				{
					DeterministicRNG rng = controller.NpcRNG;
					jitter = (rng ?? DeterministicRNG.Shared).Range(0f, settings.AttackCooldownJitter);
				}
				controller.AttackCooldownTimer = settings.AttackCooldown + jitter;
			}
			return true;
		}

		/// <summary>True when the NPC has held its target long enough for its aim profile to allow a cast (always, without one).</summary>
		public static bool HasAimLock(AIController controller)
		{
			AIAimProfile profile = controller.Archetype != null ? controller.Archetype.AimProfile : null;
			return profile == null || AimLockAllows(profile.MinimumLockToFire, controller.AimLock);
		}

		/// <summary>Whether an aim lock of <paramref name="aimLock"/> meets a profile's minimum (0 or less needs none).</summary>
		public static bool AimLockAllows(float minimumLockToFire, float aimLock) => minimumLockToFire <= 0f || aimLock >= minimumLockToFire;

		/// <summary>
		/// True while an activation is in progress or queued: the agent stops, and a charged ability whose charge is
		/// complete is released. The caller skips its attack logic for the update.
		/// </summary>
		public static bool HandleActivationInProgress(AIController controller, IAbilityKnowledgeController abilityController)
		{
			if (!abilityController.IsActivating && !abilityController.AbilityQueued)
				return false;

			controller.Navigator.IsStopped = true;

			if (abilityController.IsActivating && abilityController.RemainingActivationTime <= 0f)
			{
				abilityController.Release();
			}
			return true;
		}

		// --- Movement --------------------------------------------------------------------------------------------------

		/// <summary>Moves toward the target, stopping at <paramref name="stopRange"/>, in a claimed ring slot when shared.</summary>
		public static void MoveTowardTarget(AIController controller, BaseAttackingState settings, float stopRange)
		{
			if (controller.Target == null)
			{
				EndCombat(controller);
				return;
			}

			controller.Resume();

			/* Through water? Scored (AISwimRisk): into it after the target, wait on the shore, or let it go. A swimmer that
			 * has turned back heads for land; one that waits faces the target and keeps whatever reach it has. */
			switch (controller.DecideChase(controller.Target.position))
			{
				case WaterVerdict.GiveUp:
					GiveUpTarget(controller);
					return;
				case WaterVerdict.WaitAtShore:
					controller.LookTarget = controller.Target;
					if (controller.InDeepWater && controller.TryFindShore(out Vector3 shore))
					{
						controller.TryMoveTo(shore);
						return;
					}
					break;
			}

			float sphereRadius = Mathf.Max(stopRange * AICombatDecision.RANGE_APPROACH_FACTOR, 0.1f);
			Vector3 approach = ResolveApproachPosition(controller, settings, sphereRadius);

			controller.TryMoveTo(approach);

			HandleChaseObstruction(controller, settings, stopRange);
		}

		/// <summary>
		/// The point this attacker walks to: the direct line for a lone attacker (or with slots off), an assigned ring slot
		/// once a second attacker shares the target, so they arrive on opposite sides.
		/// </summary>
		public static Vector3 ResolveApproachPosition(AIController controller, BaseAttackingState settings, float stopDistance)
		{
			Vector3 selfPosition = controller.Character.Transform.position;
			Vector3 targetPosition = controller.Target.position;

			if (settings.UseCombatSlots)
			{
				ICharacter target = controller.TargetCharacter;
				if (target != null && controller.Character != null)
				{
					AICombatSlots.Claim(
						target.ID,
						controller.Character.ID,
						stopDistance,
						controller.Navigator.Radius,
						out int slot,
						out int ring,
						out int ringCapacity);

					// A lone attacker gains nothing from a fixed slot and looks better taking the direct line.
					if (AICombatSlots.GetAttackerCount(target.ID) > 1)
					{
						return AICombatSlots.GetSlotPosition(
							targetPosition, slot, ring, ringCapacity, stopDistance, controller.Navigator.Radius);
					}
				}
			}

			// A point on a sphere around the target, so the NPC stops at range rather than walking into its collider.
			return Vector3Extensions.GetNearestPositionOnSphere(selfPosition, targetPosition, stopDistance);
		}

		/// <summary>
		/// Breaks off from a target the NPC cannot reach rather than jogging on the spot forever: walk round first, then
		/// give the target up so a leash or a fresh sweep can take over. Waiting on the shore for a target in the water is
		/// not being stuck.
		/// </summary>
		public static void HandleChaseObstruction(AIController controller, BaseAttackingState settings, float stopRange)
		{
			// Checked before the progress is read: reading it advances the stuck detector.
			if (settings.UnreachableTargetTimeout <= 0f)
			{
				return;
			}

			AIMovementProgress progress = controller.GetMovementProgress(
				controller.StateDeltaTime,
				Mathf.Max(stopRange, AIController.ARRIVAL_TOLERANCE));

			// At a shut door it waits as it does on a shore: the door may open, and there is no way round it is known to have.
			bool atDoor = controller.Navigator.HeldByDoor || controller.IsShutOffFrom(controller.TargetCharacter);
			bool blocked = progress == AIMovementProgress.Stuck || controller.LastPathWasPartial || atDoor;
			float patience = controller.Swim != null ? controller.Swim.ShorePatience : 20f;

			switch (StepObstruction(blocked, atDoor || controller.WaterVerdict == WaterVerdict.WaitAtShore, controller.StateDeltaTime,
				settings.UnreachableTargetTimeout, patience, ref controller.UnreachableTargetTimer, ref controller.ShoreWaitTimer))
			{
				case ChaseObstructionStep.HoldShore:
					controller.LookTarget = controller.Target;
					return;

				case ChaseObstructionStep.Recover:
					// Still within the grace period: try to walk around the obstruction.
					controller.TryRecoverFromStuck(controller.Home);
					return;

				case ChaseObstructionStep.GiveUp:
					GiveUpTarget(controller);
					return;
			}
		}

		/// <summary>
		/// The chase-obstruction rule over plain values: clear resets the unreachable timer; waiting at the shore resets it
		/// and spends the shore patience instead; otherwise the timer runs, recovering until the timeout, then giving up.
		/// </summary>
		/// <param name="blocked">The path is stuck or partial.</param>
		/// <param name="waitingAtShore">The water verdict is to wait at the shore.</param>
		/// <param name="deltaTime">Seconds this update covers.</param>
		/// <param name="timeout">Seconds of being blocked before giving up (above 0).</param>
		/// <param name="shorePatience">Seconds of waiting at the shore before giving up.</param>
		/// <param name="unreachableTimer">The brain's unreachable-target timer.</param>
		/// <param name="shoreWaitTimer">The brain's shore-wait timer.</param>
		public static ChaseObstructionStep StepObstruction(bool blocked, bool waitingAtShore, float deltaTime, float timeout, float shorePatience,
			ref float unreachableTimer, ref float shoreWaitTimer)
		{
			if (!blocked)
			{
				unreachableTimer = 0f;
				return ChaseObstructionStep.Clear;
			}

			/* Waiting at the water's edge for a target out in it is not being stuck: the path is partial because the NPC
			 * chose not to swim (or cannot). It holds the shore, facing the target, for its patience. */
			if (waitingAtShore)
			{
				unreachableTimer = 0f;
				shoreWaitTimer += deltaTime;
				return shoreWaitTimer >= shorePatience ? ChaseObstructionStep.GiveUp : ChaseObstructionStep.HoldShore;
			}

			unreachableTimer += deltaTime;
			return unreachableTimer < timeout ? ChaseObstructionStep.Recover : ChaseObstructionStep.GiveUp;
		}

		/// <summary>
		/// Lets the target go. Dropping its threat as well prevents an immediate re-acquire of the same unreachable enemy on
		/// the very next sweep.
		/// </summary>
		public static void GiveUpTarget(AIController controller)
		{
			controller.UnreachableTargetTimer = 0f;
			controller.ShoreWaitTimer = 0f;
			controller.Aggression?.RemoveEntry(ResolveTargetID(controller));
			controller.Target = null;
			controller.LookTarget = null;
			EndCombat(controller);
		}

		/// <summary>The character ID of the current target, or 0.</summary>
		private static long ResolveTargetID(AIController controller)
		{
			if (controller.Target == null)
			{
				return 0;
			}
			ICharacter target = controller.TargetCharacter;
			return target != null ? target.ID : 0;
		}

		/// <summary>Moves away from the target to <paramref name="safeDistance"/>, sidestepping when straight back is blocked.</summary>
		public static void RetreatFromTarget(AIController controller, float safeDistance)
		{
			if (controller.Target == null) return;

			controller.Resume();

			float distance = Mathf.Max(safeDistance, 1.0f);
			Vector3 position = controller.Character.Transform.position;

			Vector3 away = position - controller.Target.position;
			away.y = 0f;

			// Directly on top of the target: any direction is "away". A stable one, so the NPC does not jitter.
			if (away.sqrMagnitude < 0.0001f)
			{
				away = -controller.Character.Transform.forward;
			}

			away.Normalize();

			if (controller.TryMoveTo(position + away * distance) != AIMovementResult.Failed)
			{
				return;
			}

			/* Backed into a corner: straight back is off the NavMesh. Try sidestepping before giving up, otherwise a kiting
			 * archer pinned against a wall stops retreating and simply stands there being hit. */
			Vector3 right = Vector3.Cross(Vector3.up, away);
			if (controller.TryMoveTo(position + (away + right).normalized * distance) != AIMovementResult.Failed)
			{
				return;
			}
			controller.TryMoveTo(position + (away - right).normalized * distance);
		}
	}
}
