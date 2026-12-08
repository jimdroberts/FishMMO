using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIAttackVariant.Defender"/> and <see cref="AIAttackVariant.TownGuard"/>: melee that keeps its taunts going
	/// and plants itself between the enemy and whoever it protects. Tuning from <see cref="DefenderAttackingState"/>
	/// (<see cref="TownGuardAttackingState"/> adds no fields: its rescue is rules, <see cref="TownWatchRules"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Nothing on the asset.</b> The defender used to build a taunt-ID set and a filter delegate lazily on its asset,
	/// shared by every NPC using it and never rebuilt after an edit. The filter is now one static delegate, and the asset's
	/// override list is handed to it for the length of one pick (<see cref="tauntOverride"/>), which each thread
	/// keeps for itself: a pick is one synchronous call, so no two picks overlap; it is restored afterwards all the same.
	/// The list is a handful of IDs at most, scanned rather than hashed.
	/// </para>
	/// <para>
	/// <b>The town guard.</b> Against a creature chasing somebody else it leads with its taunt (Provoke), so the creature
	/// turns on the guard, and stands between the creature and its victim; against anyone else it simply fights. A taunt on
	/// a player is a wasted cast (players have no threat table), which is why the lead is conditional.
	/// </para>
	/// </remarks>
	public static class DefenderAttackLogic
	{
		/// <summary>The override list of the asset whose pick is running on this thread; null between picks.</summary>
		[System.ThreadStatic]
		private static List<int> tauntOverride;

		/// <summary><see cref="IsTauntForPick"/> as a delegate, built once.</summary>
		private static readonly System.Func<Ability, bool> IsTauntFilter = IsTauntForPick;

		/// <summary>Leads with an available taunt when the variant says to, else the shared pick.</summary>
		public static Ability PickAbility(AIController controller, DefenderAttackingState settings, AIAttackVariant variant)
		{
			/* No gate on the override list. A defender whose spellbook contains a taunt leads with it whether or not anyone
			 * listed it on the asset; one whose spellbook contains none gets null here and falls through, at the cost of one
			 * filtered pass over an ability list that is a handful of entries long. */
			if (LeadsWithTaunt(controller, variant))
			{
				List<int> previous = tauntOverride;
				tauntOverride = settings.TauntAbilityTemplateIDs;
				Ability taunt;
				try
				{
					taunt = controller.PickScoredAbility(controller.GetSqrDistanceToTarget(), IsTauntFilter, 0f);
				}
				finally
				{
					tauntOverride = previous;
				}
				if (taunt != null)
				{
					return taunt;
				}
			}

			return AttackingStateLogic.PickAbilityCore(controller, settings);
		}

		/// <summary>
		/// Whether this defender reaches for its taunt first against its current target: always for a tank holding a pull;
		/// a town guard only while its target is a creature fighting somebody else.
		/// </summary>
		public static bool LeadsWithTaunt(AIController controller, AIAttackVariant variant)
		{
			if (variant != AIAttackVariant.TownGuard)
			{
				return true;
			}
			AIController targetBrain = BrainOfTarget(controller, out ICharacter victim);
			return GuardLeadsWithTaunt(targetBrain != null, victim != null && !ReferenceEquals(victim, controller.Character));
		}

		/// <summary>The town guard's lead rule over plain values (<see cref="TownWatchRules.TauntWorthLeading"/>).</summary>
		public static bool GuardLeadsWithTaunt(bool targetHasBrain, bool targetFightsSomeoneElse)
		{
			return TownWatchRules.TauntWorthLeading(targetHasBrain, targetFightsSomeoneElse);
		}

		/// <summary>True when an ability manipulates threat (read from its ECA actions) or is on <paramref name="overrideIds"/>.</summary>
		public static bool IsTaunt(Ability ability, List<int> overrideIds)
		{
			if (ability == null || ability.Template == null)
			{
				return false;
			}

			if (AIAbilityClassifier.HasAny(ability, AIAbilityIntent.Threat))
			{
				return true;
			}

			return ContainsId(overrideIds, ability.Template.ID);
		}

		/// <summary>True when <paramref name="ids"/> holds <paramref name="id"/>; a scan, the lists being a few entries long.</summary>
		public static bool ContainsId(List<int> ids, int id)
		{
			if (ids == null)
			{
				return false;
			}
			for (int i = 0; i < ids.Count; i++)
			{
				if (ids[i] == id)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The filter the pick runs: <see cref="IsTaunt"/> against the running pick's override list.</summary>
		private static bool IsTauntForPick(Ability ability) => IsTaunt(ability, tauntOverride);

		/// <summary>
		/// Holds the line in front of the protected character instead of walking at the enemy, when body-blocking is on, the
		/// plan is to close or hold, and there is somebody to protect. False hands the plan back to the shared logic.
		/// </summary>
		public static bool TryHoldTheLine(AIController controller, DefenderAttackingState settings, AIAttackVariant variant, AICombatIntent intent)
		{
			if (!settings.BodyBlock || !BodyBlocksFor(intent))
			{
				return false;
			}
			Transform protectedTransform = ResolveProtectedTransform(controller, variant);
			return protectedTransform != null && MoveToBlockingPosition(controller, settings, protectedTransform);
		}

		/// <summary>The intents a defender body-blocks instead of: closing the distance and holding position.</summary>
		public static bool BodyBlocksFor(AICombatIntent intent) => intent == AICombatIntent.CloseDistance || intent == AICombatIntent.HoldPosition;

		/// <summary>
		/// Who this defender protects. A town guard: the victim of the creature it fights, while that creature is after
		/// somebody else. Otherwise a pet its owner, a grouped NPC its pack's most wounded member (nobody while the whole
		/// pack is at full health, so it fights instead).
		/// </summary>
		public static Transform ResolveProtectedTransform(AIController controller, AIAttackVariant variant)
		{
			if (variant == AIAttackVariant.TownGuard)
			{
				BrainOfTarget(controller, out ICharacter victim);
				if (victim != null && !ReferenceEquals(victim, controller.Character) && victim.Transform != null)
				{
					return victim.Transform;
				}
			}

			if (controller.Character is IAICompanion pet && pet.PetOwner != null)
			{
				return pet.PetOwner.Transform;
			}

			if (controller.Group != null &&
				controller.Group.LowestHealthMember != null &&
				controller.Group.LowestHealthMember != controller &&
				controller.Group.LowestHealthMember.Character != null)
			{
				return controller.Group.LowestHealthMember.Character.Transform;
			}

			return null;
		}

		/// <summary>The brain of the guard's target, and who that target is after; nulls for a player or a brainless target.</summary>
		private static AIController BrainOfTarget(AIController controller, out ICharacter victim)
		{
			victim = null;
			ICharacter target = controller.TargetCharacter;
			if (!(target is NPC) || !target.TryGet(out IAIController ai) || !(ai is AIController brain))
			{
				return null;
			}
			victim = brain.TargetCharacter;
			return brain;
		}

		/// <summary>
		/// The blocking point: <paramref name="standoff"/> in front of the protected character on the flat line toward the
		/// enemy. False when the two stand on top of each other and there is no line.
		/// </summary>
		public static bool TryBlockPoint(Vector3 protectedPosition, Vector3 enemyPosition, float standoff, out Vector3 point)
		{
			Vector3 toEnemy = enemyPosition - protectedPosition;
			toEnemy.y = 0f;
			if (toEnemy.sqrMagnitude < 0.01f)
			{
				point = protectedPosition;
				return false;
			}
			point = protectedPosition + toEnemy.normalized * standoff;
			return true;
		}

		/// <summary>Whether a defender <paramref name="sqrOffset"/> (squared) from its blocking point already holds the line.</summary>
		public static bool HoldsTheLine(float sqrOffset, float tolerance) => sqrOffset <= tolerance * tolerance;

		/// <summary>Walks to the blocking point (or stands, already on it); true when it took over movement this update.</summary>
		private static bool MoveToBlockingPosition(AIController controller, DefenderAttackingState settings, Transform protectedTransform)
		{
			if (controller.Target == null)
				return false;

			if (!TryBlockPoint(protectedTransform.position, controller.Target.position, settings.BlockStandoffDistance, out Vector3 blockPosition))
				return false;

			// Already holding the line: stand still and keep swinging.
			if (HoldsTheLine((controller.Character.Transform.position - blockPosition).sqrMagnitude, settings.BlockRepositionTolerance))
			{
				controller.Navigator.IsStopped = true;
				return true;
			}

			controller.Resume();

			/* Failing to reach the blocking spot must hand movement back to the normal combat logic, not consume the update. A
			 * defender that cannot interpose should still close on the enemy rather than stand between two points it cannot
			 * occupy. */
			return controller.TryMoveTo(blockPosition) != AIMovementResult.Failed;
		}
	}
}
