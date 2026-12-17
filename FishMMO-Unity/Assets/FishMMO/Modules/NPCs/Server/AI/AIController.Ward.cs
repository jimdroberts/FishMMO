using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The town watch, as one NPC takes part in it: which settlement (ward) it belongs to and its duty there — a
	/// townsperson the watch protects, a posted guard, or a perimeter patrol.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Handed over by the spawner at spawn (<see cref="AIBrainHost.Prepare"/>, from <c>SpawnerDefinition.Ward</c>) and
	/// dropped when the NPC leaves the world. Everything here is event-driven or on a one-second clock: a brain that is
	/// not in a ward pays a null check.
	/// </para>
	/// <para>
	/// What a ward member does: when harmed it raises its ward's alarm (<see cref="NoteWardHarm"/>). What a guard does on
	/// top: answers alarms (<see cref="AnswerAlarm"/>), notices the wanted and the chased in its sweep
	/// (<see cref="WardNotices"/>), leashes from the town rather than its post while fighting (<see cref="ResolveWardLeash"/>),
	/// and gives up a chase it can no longer see (<see cref="TickWardPursuit"/>). A patrol rides its loop
	/// (<see cref="TryWardCalmMovement"/>).
	/// </para>
	/// </remarks>
	public partial class AIController
	{
		/// <summary>This NPC's duty in its ward; <see cref="NPCWardDuty.None"/> outside any ward.</summary>
		public NPCWardDuty WardDuty { get; private set; }

		/// <summary>The ward this NPC belongs to, or null.</summary>
		public TownWard Ward { get; private set; }

		/// <summary>True for a guard or patrol of a ward.</summary>
		public bool IsWardGuard => Ward != null && TownWatchRules.IsGuardDuty(WardDuty);

		/// <summary>True once a fleeing townsperson has reached a guard: it stays there rather than following the guard into the fight.</summary>
		internal bool FleeSheltered;

		/// <summary>Seconds until the next pursuit check; in the brain's row (<see cref="BrainTimers.WardPursuit"/>).</summary>
		private ref float WardPursuitTimer => ref Timers.WardPursuit;

		/// <summary>Seconds the target has been out of sight; in the brain's row (<see cref="BrainTimers.WardLostSight"/>).</summary>
		private ref float WardLostSightTimer => ref Timers.WardLostSight;

		/// <summary>
		/// Whether this NPC, fighting <paramref name="target"/>, can no longer go on: the target is a hidden game master, or
		/// has been invisible to it long enough (<see cref="AIConcealment.GivesUp"/>). A ward's guard keeps its own count for
		/// the invisible (<see cref="TickWardPursuit"/>), on the same clock.
		/// </summary>
		internal bool LosesConcealedTarget(ICharacter target, float deltaTime)
		{
			if (AIConcealment.IsHiddenGameMaster(target))
			{
				return true;
			}
			return !IsWardGuard && AIConcealment.GivesUp(ref WardLostSightTimer, AIConcealment.IsInvisibleTo(Character, target), deltaTime);
		}

		/// <summary>Puts this NPC on its ward's books for this life, or takes it off when it has none.</summary>
		/// <param name="watch">The host's watch.</param>
		/// <param name="settings">The spawner's ward, or null.</param>
		internal void JoinWard(TownWatch watch, NPCWardSettings settings)
		{
			LeaveWard();
			if (watch == null || settings == null || !settings.Enabled || settings.Duty == NPCWardDuty.None || Character == null)
			{
				return;
			}
			WardDuty = settings.Duty;
			Ward = watch.Join(this, Character.GameObject.scene.handle.GetRawData(), settings);
		}

		/// <summary>Takes this NPC off its ward's books (despawn, pool, destroy).</summary>
		internal void LeaveWard()
		{
			if (Ward != null)
			{
				Ward.Watch.Leave(this, Ward);
			}
			Ward = null;
			WardDuty = NPCWardDuty.None;
			WardPursuitTimer = 0f;
			WardLostSightTimer = 0f;
			FleeSheltered = false;
		}

		/// <summary>
		/// This ward member was harmed by <paramref name="attacker"/>: an offence raises the alarm. Called by the aggression
		/// dispatcher on every hit the NPC takes, so the no-ward case returns on the first read.
		/// </summary>
		/// <param name="attacker">The character that dealt the harm.</param>
		internal void NoteWardHarm(ICharacter attacker)
		{
			TownWard ward = Ward;
			if (ward == null || attacker == null)
			{
				return;
			}
			// A pet answers as its owner: the watch is after the player who set it on the town.
			ICharacter offender = HarmRule.Principal(attacker);
			if (offender == null || ReferenceEquals(offender, Character))
			{
				return;
			}
			bool isPlayer = offender is IPlayerCharacter;
			if (!TownWatchRules.IsOffence(isPlayer, !isPlayer && IsMemberOf(offender, ward)))
			{
				return;
			}
			ward.RaiseAlarm(offender, offence: true);
		}

		/// <summary>
		/// The watch's additions to a guard's enemy sweep, asked for a character its faction check did not flag: a character
		/// its ward wants (while the alarm has room for another guard), or a creature in town chasing a player or a
		/// townsperson (a rescue — the guard's taunt then pulls it off its victim).
		/// </summary>
		/// <param name="candidate">The character the sweep found.</param>
		/// <param name="candidateBrain">Its brain, when the sweep already resolved it; looked up otherwise.</param>
		/// <returns>True when the guard should engage it.</returns>
		internal bool WardNotices(ICharacter candidate, AIController candidateBrain)
		{
			TownWard ward = Ward;
			if (ward == null || candidate == null || !IsWardGuard)
			{
				return false;
			}
			long id = candidate.ID;
			if (ward.IsWanted(id))
			{
				return ward.MayJoin(id);
			}
			if (candidate is IPlayerCharacter || (candidate is NPC npc && npc.CompanionOwner != null))
			{
				return false;
			}
			if (candidateBrain == null)
			{
				candidateBrain = BrainOf(candidate);
			}
			if (candidateBrain == null || ReferenceEquals(candidateBrain.Ward, ward))
			{
				return false;
			}
			ICharacter victim = candidateBrain.TargetCharacter;
			if (victim == null || candidate.Transform == null)
			{
				return false;
			}
			bool chaserTargetsGuard = ReferenceEquals(victim, Character);
			bool inside = TownWatchRules.WithinWard(ward.Centre, ward.Radius, candidate.Transform.position, TownWatchRules.InvaderMargin);
			// The cheap facts first; the harm rule and the faction lookups only for a real chase in town.
			if (chaserTargetsGuard || !inside)
			{
				return false;
			}
			bool victimIsPlayerOrMember = victim is IPlayerCharacter || IsMemberOf(victim, ward);
			if (!victimIsPlayerOrMember)
			{
				return false;
			}
			return TownWatchRules.IsRescue(inside, HarmRule.MayHarm(Character, candidate, out _), chaserTargetsGuard,
				victimIsPlayerOrMember, ward.IsWanted(victim.ID), IsEnemyOfMe(victim));
		}

		/// <summary>
		/// A guard just entered its attacking state: report what it engaged (an alarm calls more guards), and for a patrol,
		/// remember where it left its loop so it returns there.
		/// </summary>
		/// <param name="previous">The state it came from.</param>
		private void OnWardCombatEntered(BaseAIState previous)
		{
			if (!IsWardGuard)
			{
				return;
			}
			WardLostSightTimer = 0f;
			WardPursuitTimer = TownWatchRules.PursuitCheckInterval;

			if (WardDuty == NPCWardDuty.Patrol && previous != null && ReferenceEquals(previous, PatrolState) && Character != null)
			{
				Home = Character.Transform.position;
			}

			ICharacter target = TargetCharacter;
			if (target == null || target.Transform == null)
			{
				return;
			}
			TownWard ward = Ward;
			bool isPlayer = target is IPlayerCharacter;
			bool isCompanion = target is NPC npc && npc.CompanionOwner != null;
			bool wanted = ward.IsWanted(target.ID);
			bool member = !isPlayer && !wanted && IsMemberOf(target, ward);
			bool inside = TownWatchRules.WithinWard(ward.Centre, ward.Radius, target.Transform.position, TownWatchRules.InvaderMargin);
			if (TownWatchRules.AlarmOnEngage(wanted, isPlayer, isCompanion, member, inside, isPlayer && !wanted && IsEnemyOfMe(target)))
			{
				ward.RaiseAlarm(target, offence: false);
			}
		}

		/// <summary>Whether this guard is fighting <paramref name="characterId"/>.</summary>
		internal bool IsEngagedWith(long characterId)
		{
			if (!IsInCombatState)
			{
				return false;
			}
			ICharacter target = TargetCharacter;
			return target != null && target.ID == characterId;
		}

		/// <summary>
		/// Whether this guard is free to answer an alarm against <paramref name="offender"/>: awake near players (a Far or
		/// Dormant brain does not fight), not already fighting, not on a fight-ending walk home, able to fight, and allowed by
		/// the harm rule to hurt the offender.
		/// </summary>
		internal bool MayAnswerAlarm(ICharacter offender)
		{
			if (!MayAnswerPackAlert(AttackingState != null, IsRunning, IsInCombatState, IsEvading, IsImmortal,
					Character != null && Character.TryGet(out ICharacterDamageController damage) && damage.IsAlive,
					AITargetSelection.IsValidTarget(offender)))
			{
				return false;
			}
			if (currentLodTier != AILodTier.Active && currentLodTier != AILodTier.Nearby)
			{
				return false;
			}
			return HarmRule.MayHarm(Character, offender, out _);
		}

		/// <summary>Answers an alarm: goes for <paramref name="offender"/> at once.</summary>
		/// <returns>True when the guard entered its attacking state.</returns>
		internal bool AnswerAlarm(ICharacter offender)
		{
			if (!MayAnswerAlarm(offender))
			{
				return false;
			}
			Target = offender.Transform;
			LookTarget = offender.Transform;
			ChangeState(AttackingState);
			return true;
		}

		/// <summary>
		/// Gives up the fight and goes back to its post (a patrol: to where it left its loop): the target is out of sight,
		/// or no longer one the watch may hurt.
		/// </summary>
		internal void StandDown()
		{
			WardLostSightTimer = 0f;
			AggressionState?.Clear();
			Target = null;
			LookTarget = null;
			if (ReturnHomeState != null)
			{
				ChangeState(ReturnHomeState);
			}
			else
			{
				TransitionToRandomMovementState();
			}
		}

		/// <summary>
		/// Once a second while a guard fights: can it still see its target? A target out of range or line of sight for
		/// <see cref="TownWatchRules.LostSightGiveUpSeconds"/>, or invisible to it for
		/// <see cref="TownWatchRules.InvisibleGiveUpSeconds"/>, is given up (<see cref="StandDown"/>), well before the leash
		/// or the threat timeout would have ended the chase.
		/// </summary>
		/// <param name="deltaTime">Seconds since the previous AI tick.</param>
		private void TickWardPursuit(float deltaTime)
		{
			if (Ward == null || !IsWardGuard)
			{
				return;
			}
			if (!IsInCombatState)
			{
				WardLostSightTimer = 0f;
				return;
			}
			WardPursuitTimer -= deltaTime;
			if (WardPursuitTimer > 0f)
			{
				return;
			}
			float elapsed = TownWatchRules.PursuitCheckInterval - WardPursuitTimer;
			WardPursuitTimer = TownWatchRules.PursuitCheckInterval;

			ICharacter target = TargetCharacter;
			if (target == null || target.Transform == null || Character == null)
			{
				return;
			}
			bool hidden = AIConcealment.IsInvisibleTo(Character, target);
			bool seen = false;
			if (!hidden)
			{
				float sqr = (target.Transform.position - Character.Transform.position).sqrMagnitude;
				seen = TownWatchRules.GuardSees(false, false, sqr, TownWatchRules.PursuitSightRange, true) &&
					(AttackingState == null || AttackingState.HasLineOfSight(this, target));
			}
			WardLostSightTimer = TownWatchRules.AdvanceUnseen(WardLostSightTimer, seen, elapsed);
			if (TownWatchRules.PursuitGivesUp(WardLostSightTimer, hidden))
			{
				StandDown();
			}
		}

		/// <summary>The state a ward NPC starts its life in, or null for the archetype's: a patrol starts on its loop.</summary>
		private BaseAIState WardInitialState()
		{
			return TownWatchRules.PrefersPatrol(WardDuty, Waypoints != null ? Waypoints.Length : 0, PatrolState != null) && !IsCharmed && cachedPet == null
				? PatrolState
				: null;
		}

		/// <summary>
		/// A ward NPC going calm: a patrol walks back to where it left its loop if it is far from it, then mounts and rides
		/// the loop (a follower of a patrol still out remounts and rides to its slot); an NPC with a mount gets back on it.
		/// Returns true when it chose the next state itself.
		/// </summary>
		private bool TryWardCalmMovement()
		{
			if (WardInitialState() != null)
			{
				Vector3 at = Character != null ? Character.Transform.position : Home;
				/* A follower whose patrol is still out rejoins it where it is now (PatrolFormation): only a patrol riding alone
				 * or leading goes back to where it left the loop. */
				if (ReturnHomeState != null && !ReferenceEquals(CurrentState, ReturnHomeState) && !FollowsInFormation &&
					TownWatchRules.PatrolReturnsFirst((Home - at).sqrMagnitude))
				{
					// On foot back to the loop: it remounts when it is there (this is asked again on arrival).
					ChangeState(ReturnHomeState);
					return true;
				}
				RemountIfRider();
				ChangeState(PatrolState);
				return true;
			}
			RemountIfRider();
			return false;
		}

		/// <summary>Gets back on its mount, if it has one and is not on it.</summary>
		private void RemountIfRider()
		{
			if (RideMount != null && !IsMounted)
			{
				MountUp();
			}
		}

		/// <summary>The leash a ward guard answers to (<see cref="TownWatchRules.ResolveLeash"/>).</summary>
		private void ResolveWardLeash(ref Vector3 anchor, ref float minLeash, ref float maxLeash)
		{
			TownWard ward = Ward;
			if (ward == null)
			{
				return;
			}
			TownWatchRules.ResolveLeash(WardDuty, IsInCombatState, true, ward.Centre, ward.Radius, ref anchor, ref minLeash, ref maxLeash);
		}

		/// <summary>Whether <paramref name="other"/> is an enemy of this NPC by faction standing.</summary>
		private bool IsEnemyOfMe(ICharacter other)
		{
			return Character != null &&
				other.TryGet(out IFactionController theirs) &&
				Character.TryGet(out IFactionController ours) &&
				theirs.GetAllianceLevel(ours) == FactionAllianceLevel.Enemy;
		}

		/// <summary>Whether <paramref name="character"/> is an NPC of <paramref name="ward"/>.</summary>
		private static bool IsMemberOf(ICharacter character, TownWard ward)
		{
			AIController brain = BrainOf(character);
			return brain != null && ReferenceEquals(brain.Ward, ward);
		}

		/// <summary>The brain driving <paramref name="character"/>, or null for a player or an NPC with none.</summary>
		private static AIController BrainOf(ICharacter character)
		{
			return character is NPC && character.TryGet(out IAIController ai) ? ai as AIController : null;
		}
	}
}
