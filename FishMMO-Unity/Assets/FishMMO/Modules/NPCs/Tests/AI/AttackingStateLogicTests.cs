using System.Collections.Generic;
using System.Reflection;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The attacking family as data (<see cref="AttackingStateLogic"/> and its flavours): each flavour's pure decisions over
	/// plain values, and the logic driven on real brains through the façade, from combat entry on a hit to the end of the
	/// fight, the exit rules, the rogue's flank, the town guard's rescue and the townsperson's flight.
	/// </summary>
	/// <remarks>
	/// The brains are edit-mode orcs prepared by a host, as <see cref="AIStateRowTests"/> makes them. An edit-mode body has
	/// none of the behaviours its Awake would register, so each is given a living damage controller
	/// (<see cref="LivingBody"/>); it has no ability controller, so an attack proper (the cast) is covered by the pure
	/// decisions and <see cref="AICombatDecisionTests"/>, not here. There is no NavMesh: every path request fails, which the
	/// flavours already handle.
	/// </remarks>
	[TestFixture]
	public class AttackingStateLogicTests
	{
		private const string ORC = "Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc.prefab";

		private readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

		[TearDown]
		public void DestroyCreated()
		{
			foreach (UnityEngine.Object o in created)
			{
				if (o != null)
				{
					UnityEngine.Object.DestroyImmediate(o);
				}
			}
			created.Clear();
			AggressionDispatcher.Clear();
			AIAbilityClassifier.ClearCache();
			AICombatSlots.Clear();
			GameMasterInvisibility.Clear();
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private T Asset<T>() where T : ScriptableObject
		{
			T asset = ScriptableObject.CreateInstance<T>();
			created.Add(asset);
			return asset;
		}

		// --- The base flavour, pure --------------------------------------------------------------------------------------

		[Test]
		public void TheExit_KeepsTheTarget_OnlyForACombatSubStateOrAHandOver()
		{
			Assert.IsTrue(AttackingStateLogic.KeepsTargetOnExit(true, true, false), "orbit, flank, kite: the fight goes on");
			Assert.IsTrue(AttackingStateLogic.KeepsTargetOnExit(true, false, true), "a boss phase's own attacking state takes over");
			Assert.IsFalse(AttackingStateLogic.KeepsTargetOnExit(true, false, false), "anything else is a disengage");
			Assert.IsFalse(AttackingStateLogic.KeepsTargetOnExit(false, false, false));
		}

		[Test]
		public void ThePlan_SetsEngagement_KiteSpending_AndSpeed()
		{
			Assert.IsTrue(AttackingStateLogic.CountsAsEngaged(AICombatIntent.Attack));
			Assert.IsTrue(AttackingStateLogic.CountsAsEngaged(AICombatIntent.HoldPosition), "holding is engaged, for the range hysteresis");
			Assert.IsFalse(AttackingStateLogic.CountsAsEngaged(AICombatIntent.CloseDistance));
			Assert.IsFalse(AttackingStateLogic.CountsAsEngaged(AICombatIntent.BackAway));

			Assert.IsTrue(AttackingStateLogic.IsKiting(AICombatIntent.BackAway));
			Assert.IsTrue(AttackingStateLogic.IsKiting(AICombatIntent.EmergencyRetreat));
			Assert.IsFalse(AttackingStateLogic.IsKiting(AICombatIntent.Flee), "a flee hands over to the retreat state; it spends no kite budget");
			Assert.IsFalse(AttackingStateLogic.IsKiting(AICombatIntent.Attack));

			Assert.AreEqual(6f, AttackingStateLogic.MoveSpeed(6f, false, 0.5f), "a run unless kiting");
			Assert.AreEqual(3f, AttackingStateLogic.MoveSpeed(6f, true, 0.5f), 1e-5f, "slowed while kiting, so a chaser gains ground");
			Assert.AreEqual(0.6f, AttackingStateLogic.MoveSpeed(6f, true, 0f), 1e-5f, "never below a tenth");
			Assert.AreEqual(6f, AttackingStateLogic.MoveSpeed(6f, true, 3f), 1e-5f, "never above a run");
		}

		[Test]
		public void TheEngagementDistances_ComeFromTheTuning_OrTheAgentsFootprint()
		{
			Assert.AreEqual(1f, AttackingStateLogic.MeleeReach(0.3f), 1e-5f, "never under a metre");
			Assert.AreEqual(1.6f, AttackingStateLogic.MeleeReach(0.8f), 1e-5f, "the agent's diameter");
			Assert.AreEqual(float.MaxValue, AttackingStateLogic.PreferredRange(0f), "melee: any reach");
			Assert.AreEqual(15f, AttackingStateLogic.PreferredRange(15f));

			// Variety only within the multiple of the engagement distance: no strafing while still closing.
			Assert.IsTrue(AttackingStateLogic.VarietyInReach(1.4f, 0f, 1f, 1.5f), "melee: the reach is the engagement distance");
			Assert.IsFalse(AttackingStateLogic.VarietyInReach(1.6f, 0f, 1f, 1.5f));
			Assert.IsTrue(AttackingStateLogic.VarietyInReach(20f, 15f, 1f, 1.5f), "ranged: the preferred distance is");
			Assert.IsFalse(AttackingStateLogic.VarietyInReach(23f, 15f, 1f, 1.5f));

			Assert.IsTrue(AttackingStateLogic.AimLockAllows(0f, 0f), "no minimum: always");
			Assert.IsFalse(AttackingStateLogic.AimLockAllows(0.5f, 0.4f), "a bead not yet drawn withholds the cast");
			Assert.IsTrue(AttackingStateLogic.AimLockAllows(0.5f, 0.5f));

			Assert.IsTrue(AttackingStateLogic.PetLeashHolds(100f * 100f, 0f), "no owner leash, no limit");
			Assert.IsTrue(AttackingStateLogic.PetLeashHolds(29f * 29f, 30f));
			Assert.IsFalse(AttackingStateLogic.PetLeashHolds(31f * 31f, 30f), "past the leash the pet breaks off");
		}

		[Test]
		public void TheReevaluationClock_FiresOncePerRate_AndNeverAtZero()
		{
			float timer = 1f;
			Assert.IsFalse(AttackingStateLogic.ReevaluationDue(ref timer, 0.5f, 0f), "rate 0: never");
			Assert.AreEqual(1f, timer, "and the clock is left alone");

			Assert.IsFalse(AttackingStateLogic.ReevaluationDue(ref timer, 0.5f, 3f));
			Assert.AreEqual(0.5f, timer, 1e-5f);
			Assert.IsTrue(AttackingStateLogic.ReevaluationDue(ref timer, 0.6f, 3f), "the clock ran out");
			Assert.AreEqual(3f, timer, "re-armed to the rate");
		}

		[Test]
		public void AnUnreachableTarget_IsWalkedRound_ThenGivenUp_ButWaitingAtTheShoreIsNotBeingStuck()
		{
			float unreachable = 2f;
			float shore = 0f;
			Assert.AreEqual(ChaseObstructionStep.Clear,
				AttackingStateLogic.StepObstruction(false, false, 0.5f, 6f, 20f, ref unreachable, ref shore));
			Assert.AreEqual(0f, unreachable, "a clear way resets the timer");

			Assert.AreEqual(ChaseObstructionStep.Recover,
				AttackingStateLogic.StepObstruction(true, false, 5f, 6f, 20f, ref unreachable, ref shore));
			Assert.AreEqual(5f, unreachable, 1e-5f);
			Assert.AreEqual(ChaseObstructionStep.GiveUp,
				AttackingStateLogic.StepObstruction(true, false, 1f, 6f, 20f, ref unreachable, ref shore), "out of patience: let it go");

			unreachable = 4f;
			Assert.AreEqual(ChaseObstructionStep.HoldShore,
				AttackingStateLogic.StepObstruction(true, true, 15f, 6f, 20f, ref unreachable, ref shore), "waiting on the shore");
			Assert.AreEqual(0f, unreachable, "waiting at the water's edge is not being stuck");
			Assert.AreEqual(15f, shore, 1e-5f);
			Assert.AreEqual(ChaseObstructionStep.GiveUp,
				AttackingStateLogic.StepObstruction(true, true, 5f, 6f, 20f, ref unreachable, ref shore), "the shore patience ends it");
		}

		[Test]
		public void OnlyTheTownsperson_NeverSweeps()
		{
			for (int v = 0; v <= (int)AIAttackVariant.WildlifeFlee; v++)
			{
				AIAttackVariant variant = (AIAttackVariant)v;
				Assert.AreEqual(variant != AIAttackVariant.TownsfolkFlee, AttackingStateLogic.SweepsForEnemies(variant), variant.ToString());
			}
		}

		// --- The rogue ---------------------------------------------------------------------------------------------------

		[Test]
		public void TheRogue_IsFlankingInsideTheRearArc_Measured_Flat()
		{
			Vector3 forward = Vector3.forward;
			Assert.IsTrue(RogueAttackLogic.InRearArc(new Vector3(0f, 0f, -2f), forward, 75f), "directly behind");
			Assert.IsFalse(RogueAttackLogic.InRearArc(new Vector3(0f, 0f, 2f), forward, 75f), "in front");
			Assert.IsFalse(RogueAttackLogic.InRearArc(new Vector3(2f, 0f, 0f), forward, 75f), "beside, outside a 75 degree arc");
			Assert.IsTrue(RogueAttackLogic.InRearArc(new Vector3(2f, 0f, 0f), forward, 90f), "beside, inside the whole rear hemisphere");
			Assert.IsTrue(RogueAttackLogic.InRearArc(new Vector3(0f, 3f, -2f), forward, 75f), "height does not count");
			Assert.IsTrue(RogueAttackLogic.InRearArc(Vector3.zero, forward, 75f), "on top of the target counts as flanked");
			Assert.IsTrue(RogueAttackLogic.InRearArc(new Vector3(0f, 0f, 2f), Vector3.up, 75f), "a target with no flat facing has no front");

			Vector3 behind = RogueAttackLogic.FlankPoint(new Vector3(10f, 0f, 10f), forward, 1f, 1.5f);
			Assert.AreEqual(new Vector3(10f, 0f, 7.5f), behind, "reach plus standoff behind the target");
		}

		[Test]
		public void TheRoguesFlankBudget_RunsDown_AndRefillsOnlyWhenItGotBehind()
		{
			Assert.AreEqual(2.5f, RogueAttackLogic.NextFlankBudget(3f, 0.5f, false, 3f), 1e-5f, "counted down while any is left");
			Assert.AreEqual(2.5f, RogueAttackLogic.NextFlankBudget(3f, 0.5f, true, 3f), 1e-5f, "flanking or not");
			Assert.AreEqual(3f, RogueAttackLogic.NextFlankBudget(0f, 0.5f, true, 3f), "spent, and behind: a fresh budget for the next turn");
			Assert.AreEqual(-0.1f, RogueAttackLogic.NextFlankBudget(-0.1f, 0.5f, false, 3f), 1e-5f, "spent, and in front: it fights where it is");
		}

		// --- The defender and the town guard -----------------------------------------------------------------------------

		[Test]
		public void TheDefender_HoldsTheLineInFrontOfWhoItProtects()
		{
			Assert.IsTrue(DefenderAttackLogic.TryBlockPoint(Vector3.zero, new Vector3(10f, 4f, 0f), 2.5f, out Vector3 point));
			Assert.AreEqual(new Vector3(2.5f, 0f, 0f), point, "standoff in front of the protected, on the flat line to the enemy");
			Assert.IsFalse(DefenderAttackLogic.TryBlockPoint(Vector3.zero, new Vector3(0.05f, 2f, 0f), 2.5f, out _),
				"the two on top of each other: no line to stand on");

			Assert.IsTrue(DefenderAttackLogic.HoldsTheLine(1.4f * 1.4f, 1.5f), "close enough: stand and swing");
			Assert.IsFalse(DefenderAttackLogic.HoldsTheLine(1.6f * 1.6f, 1.5f));

			Assert.IsTrue(DefenderAttackLogic.BodyBlocksFor(AICombatIntent.CloseDistance));
			Assert.IsTrue(DefenderAttackLogic.BodyBlocksFor(AICombatIntent.HoldPosition));
			Assert.IsFalse(DefenderAttackLogic.BodyBlocksFor(AICombatIntent.Attack), "in reach it fights");
			Assert.IsFalse(DefenderAttackLogic.BodyBlocksFor(AICombatIntent.Flee));
		}

		[Test]
		public void TheDefender_AlwaysLeadsWithItsTaunt_TheGuardOnlyToTurnACreatureOffSomeoneElse()
		{
			Assert.IsTrue(DefenderAttackLogic.LeadsWithTaunt(null, AIAttackVariant.Defender), "a tank holding a pull always leads with it");
			Assert.IsTrue(DefenderAttackLogic.GuardLeadsWithTaunt(true, true), "a creature chasing somebody else");
			Assert.IsFalse(DefenderAttackLogic.GuardLeadsWithTaunt(true, false), "a creature already on the guard");
			Assert.IsFalse(DefenderAttackLogic.GuardLeadsWithTaunt(false, false), "a player: a taunt does nothing to one");
		}

		[Test]
		public void TauntsAndHeals_AreReadFromTheAbility_OrForcedByTheAssetsList()
		{
			Ability taunt = new Ability(TemplateWithHitActions(new ApplyTauntAction()));
			Ability heal = new Ability(TemplateWithHitActions(new ApplyHealAction()));
			AbilityTemplate damageTemplate = TemplateWithHitActions(new ApplyDamageAction());
			Ability damage = new Ability(damageTemplate);
			var forced = new List<int> { damage.Template.ID };

			Assert.IsTrue(DefenderAttackLogic.IsTaunt(taunt, null), "a threat action is a taunt, listed or not");
			Assert.IsFalse(DefenderAttackLogic.IsTaunt(damage, null));
			Assert.IsTrue(DefenderAttackLogic.IsTaunt(damage, forced), "the asset's list forces one");
			Assert.IsFalse(DefenderAttackLogic.IsTaunt(null, forced));

			Assert.IsTrue(HealerAttackLogic.IsHealAbility(heal, null));
			Assert.IsFalse(HealerAttackLogic.IsHealAbility(damage, null));
			Assert.IsTrue(HealerAttackLogic.IsHealAbility(damage, forced), "the asset's list forces one");

			heal.Template.AbilitySpawnTarget = AbilitySpawnTarget.Target;
			Assert.IsTrue(HealerAttackLogic.IsDamageAbility(damage, null), "the damage rotation");
			Assert.IsFalse(HealerAttackLogic.IsDamageAbility(heal, null), "a healer never attacks with a heal");
			Assert.IsFalse(HealerAttackLogic.IsDamageAbility(damage, forced), "nor with one its asset calls a heal");

			Assert.IsTrue(DefenderAttackLogic.ContainsId(forced, damage.Template.ID));
			Assert.IsFalse(DefenderAttackLogic.ContainsId(null, 1));
		}

		[Test]
		public void TheAbilityFilters_AllocateNothing()
		{
			Ability taunt = new Ability(TemplateWithHitActions(new ApplyTauntAction()));
			Ability heal = new Ability(TemplateWithHitActions(new ApplyHealAction()));
			var forced = new List<int> { 12345 };
			// Warm the classifier's cache: its first read of an ability is a build, not a pick.
			DefenderAttackLogic.IsTaunt(taunt, forced);
			HealerAttackLogic.IsDamageAbility(heal, forced);
			AttackingStateLogic.IsEnemyAbility(taunt);

			AllocationAssert.Nothing(() =>
			{
				for (int i = 0; i < 64; i++)
				{
					DefenderAttackLogic.IsTaunt(taunt, forced);
					HealerAttackLogic.IsHealAbility(heal, forced);
					HealerAttackLogic.IsDamageAbility(heal, forced);
					AttackingStateLogic.IsEnemyAbility(taunt);
				}
			}, "the attacking family's ability filters");
		}

		// --- The healer ----------------------------------------------------------------------------------------------------

		[Test]
		public void TheHealer_PanicsFirst_AndPicksTheMostHurtAlly_TiesByIdentity()
		{
			Assert.IsTrue(HealerAttackLogic.Panics(AICombatIntent.Flee));
			Assert.IsTrue(HealerAttackLogic.Panics(AICombatIntent.EmergencyRetreat), "pinned in melee it escapes before any heal");
			Assert.IsFalse(HealerAttackLogic.Panics(AICombatIntent.BackAway));

			Assert.IsTrue(HealerAttackLogic.BetterHealCandidate(0.3f, 50, 0.75f, int.MaxValue), "below the threshold beats nobody");
			Assert.IsFalse(HealerAttackLogic.BetterHealCandidate(0.8f, 1, 0.75f, int.MaxValue), "above the threshold is nobody's heal");
			Assert.IsTrue(HealerAttackLogic.BetterHealCandidate(0.3f, 9, 0.4f, 1), "more hurt wins");
			Assert.IsTrue(HealerAttackLogic.BetterHealCandidate(0.4f, 1, 0.4f, 9), "as hurt: the lower identity");
			Assert.AreEqual(int.MaxValue, HealerAttackLogic.IdentityKey(null), "an absent candidate never wins a tie");

			Assert.IsTrue(HealerAttackLogic.CachedStillNeedsHealing(0.5f, 0.75f, 10f, 20f));
			Assert.IsFalse(HealerAttackLogic.CachedStillNeedsHealing(0.75f, 0.75f, 10f, 20f), "healed to the threshold: rescan");
		}

		// --- The townsperson -----------------------------------------------------------------------------------------------

		[Test]
		public void TheTownsperson_RunsToTheGuard_OrALegAway_AndCalmsWhenTheTroubleHasPassed()
		{
			Vector3 self = Vector3.zero;
			Vector3 attacker = new Vector3(-5f, 0f, 0f);
			Assert.AreEqual(TownFleeGoal.Guard, TownWatchRules.ChooseFleeGoal(self, attacker, true, new Vector3(20f, 0f, 0f), true,
				Vector3.zero, 4f, 14f, out Vector3 goal), "a guard near enough: to the guard");
			Assert.AreEqual(new Vector3(20f, 0f, 0f), goal);
			Assert.AreEqual(TownFleeGoal.Away, TownWatchRules.ChooseFleeGoal(self, attacker, false, Vector3.zero, false,
				Vector3.zero, 4f, 14f, out goal), "no ward: straight away");

			Assert.IsTrue(TownsfolkFleeLogic.FinishesLegFirst(TownFleeGoal.Away, AIMovementProgress.Moving), "a leg away is finished first");
			Assert.IsTrue(TownsfolkFleeLogic.FinishesLegFirst(TownFleeGoal.Away, AIMovementProgress.Computing));
			Assert.IsFalse(TownsfolkFleeLogic.FinishesLegFirst(TownFleeGoal.Away, AIMovementProgress.Arrived), "then the next leg");
			Assert.IsFalse(TownsfolkFleeLogic.FinishesLegFirst(TownFleeGoal.Guard, AIMovementProgress.Moving), "a moving guard is re-aimed every update");
			Assert.IsTrue(TownsfolkFleeLogic.ThrottlesRepath(TownFleeGoal.Guard));
			Assert.IsFalse(TownsfolkFleeLogic.ThrottlesRepath(TownFleeGoal.Away));

			Assert.IsFalse(TownWatchRules.CivilianCalms(false, float.PositiveInfinity, 35f, 1f, 4f, 30f), "runs at least the minimum");
			Assert.IsTrue(TownWatchRules.CivilianCalms(true, 40f * 40f, 35f, 5f, 4f, 30f), "far enough, long enough: calm");
		}

		// --- On real brains ------------------------------------------------------------------------------------------------

		[Test]
		public void ABrainHit_FightsItsAttacker_AndLetsGoWhenTheTargetIsGoneOrDead()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareLivingOrc(host, out _);
			AIController attacker = PrepareLivingOrc(host, out LivingBody attackerBody);
			Assume.That(brain.AttackingState, Is.InstanceOf<BaseAttackingState>(), "the orc's archetype fights");

			brain.OnThreatReceived(attacker.Character);
			Assert.AreSame(brain.AttackingState, brain.CurrentState, "a hit starts a fight at once");
			Assert.AreEqual(AIStateRegistry.ResolveKind(brain.AttackingState), brain.CurrentStateKind);
			Assert.AreSame(attacker.Character.Transform, brain.Target, "against whoever hit it");

			// The target walks off the board (despawned, pooled): nobody else in sight, so the fight ends.
			brain.AggressionState.Controller.RecordDamage(9001L, 10);
			attacker.Character.GameObject.SetActive(false);
			UpdateOnce(brain, 0.25f);
			Assert.AreNotEqual(AIStateKind.Attacking, brain.CurrentStateKind, "no target, nobody in sight: the fight is over");
			Assert.IsNull(brain.Target, "and the target is dropped on the way out");
			Assert.IsFalse(brain.AggressionState.HasAggression, "the fight's grudges go with it");

			// Back in, and the target dies.
			attacker.Character.GameObject.SetActive(true);
			brain.Target = attacker.Character.Transform;
			brain.ChangeState(brain.AttackingState);
			Assert.AreSame(brain.AttackingState, brain.CurrentState);
			attackerBody.Alive = false;
			UpdateOnce(brain, 0.25f);
			Assert.AreNotEqual(AIStateKind.Attacking, brain.CurrentStateKind, "a dead target ends the fight");
			Assert.IsNull(brain.Target);
		}

		[Test]
		public void AHiddenGameMaster_IsNobodysTarget_AndIsDroppedAtOnceByAnNpcFightingThem()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareLivingOrc(host, out _);
			ICharacter master = PrepareLivingOrc(host, out _).Character;
			Assert.IsNotNull(master.NetworkObject, "precondition: hidden characters are known by their network object");

			brain.OnThreatReceived(master);
			Assert.AreSame(brain.AttackingState, brain.CurrentState, "precondition: seen, they are fought");
			brain.AggressionState.Controller.RecordDamage(master.ID, 10);

			GameMasterInvisibility.SetHidden(master.NetworkObject, true);
			brain.Character.EnableFlags(CharacterFlags.SeesInvisible);
			UpdateOnce(brain, 0.05f);
			Assert.AreNotEqual(AIStateKind.Attacking, brain.CurrentStateKind, "hidden mid-fight: dropped on the next update, seeing invisible or not");
			Assert.IsNull(brain.Target);

			Assert.IsFalse(AITargetSelection.IsValidTarget(master), "no sweep, pack alert or picker may take them");
			Assert.IsFalse(brain.ForceTarget(master), "nor a taunt");
			brain.OnThreatReceived(master);
			Assert.IsNull(brain.Target, "nor a hit");

			GameMasterInvisibility.SetHidden(master.NetworkObject, false);
			Assert.IsTrue(AITargetSelection.IsValidTarget(master), "shown again, they are a target like anyone");
		}

		[Test]
		public void ATargetThatTurnsInvisible_IsGivenUpAfterAMoment_UnlessTheNpcSeesInvisible()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareLivingOrc(host, out _);
			AIController sharpEyed = PrepareLivingOrc(host, out _);
			sharpEyed.Character.EnableFlags(CharacterFlags.SeesInvisible);
			ICharacter rogue = PrepareLivingOrc(host, out _).Character;
			brain.OnThreatReceived(rogue);
			sharpEyed.OnThreatReceived(rogue);

			rogue.EnableFlags(CharacterFlags.IsInvisible);
			Assert.IsTrue(AIConcealment.IsInvisibleTo(brain.Character, rogue));
			Assert.IsFalse(AIConcealment.IsInvisibleTo(sharpEyed.Character, rogue));

			Assert.IsFalse(brain.LosesConcealedTarget(rogue, TownWatchRules.InvisibleGiveUpSeconds * 0.5f), "not at once");
			UpdateOnce(brain, TownWatchRules.InvisibleGiveUpSeconds);
			Assert.AreNotEqual(AIStateKind.Attacking, brain.CurrentStateKind, "lost from sight: the fight is over");
			Assert.IsNull(brain.Target);
			Assert.IsFalse(sharpEyed.LosesConcealedTarget(rogue, 60f), "one that sees invisible keeps its target");
		}

		[Test]
		public void TheInvisibleCount_StartsAgain_WheneverTheTargetIsSeen()
		{
			float unseen = 0f;
			Assert.IsFalse(AIConcealment.GivesUp(ref unseen, true, TownWatchRules.InvisibleGiveUpSeconds * 0.9f));
			Assert.IsFalse(AIConcealment.GivesUp(ref unseen, false, 60f), "seen: however long");
			Assert.AreEqual(0f, unseen);
			Assert.IsFalse(AIConcealment.GivesUp(ref unseen, true, TownWatchRules.InvisibleGiveUpSeconds * 0.9f), "counted afresh");
			Assert.IsTrue(AIConcealment.GivesUp(ref unseen, true, TownWatchRules.InvisibleGiveUpSeconds * 0.2f));
		}

		[Test]
		public void EnteringAFight_PicksFromTheCandidates_ASubStateKeepsTheTarget_ADisengageDropsItAndItsSlot()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareLivingOrc(host, out _);
			AIController enemy = PrepareLivingOrc(host, out _);
			Assume.That(brain.AttackingState, Is.InstanceOf<BaseAttackingState>());
			// Edit-mode orcs are never given character ids, and the combat ring ignores an attacker with id 0.
			brain.Character.ID = 7001L;
			enemy.Character.ID = 7002L;

			brain.ChangeState(brain.AttackingState, new List<ICharacter> { enemy.Character });
			Assert.AreSame(enemy.Character.Transform, brain.Target, "the pick, through the dispatch, takes the only living candidate");

			const long ringTarget = 424242L;
			AICombatSlots.Claim(ringTarget, brain.Character.ID, 2f, 0.5f, out _, out _, out _);
			Assert.AreEqual(1, AICombatSlots.GetAttackerCount(ringTarget));

			RetreatState kite = Asset<RetreatState>();
			kite.KeepsCombatTarget = true;
			brain.ChangeState(kite);
			Assert.AreSame(enemy.Character.Transform, brain.Target, "a combat sub-state is not a disengage: the target stays");
			Assert.AreEqual(1, AICombatSlots.GetAttackerCount(ringTarget), "and so does its place in the ring");

			brain.ChangeState(brain.AttackingState);
			brain.TransitionToIdleState();
			Assert.IsNull(brain.Target, "a disengage drops the target");
			Assert.IsNull(brain.LookTarget);
			Assert.AreEqual(0, AICombatSlots.GetAttackerCount(ringTarget), "and frees its place, so the pack closes up");
		}

		[Test]
		public void TheRogue_ArmsItsFlankOnEntry_AndKnowsWhenItIsBehind()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController rogue = PrepareLivingOrc(host, out _);
			AIController mark = PrepareLivingOrc(host, out _);
			RogueAttackingState settings = Asset<RogueAttackingState>();
			settings.MaxFlankSeconds = 3f;
			settings.FlankArcDegrees = 75f;

			mark.Character.Transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			rogue.Character.Transform.position = new Vector3(0f, 0f, 2f);
			rogue.Target = mark.Character.Transform;
			rogue.ChangeState(settings);
			Assert.AreEqual(AIStateKind.Attacking, rogue.CurrentStateKind);
			Assert.AreEqual(3f, rogue.FlankTimer, "a fresh flank budget on entry");

			Assert.IsFalse(RogueAttackLogic.IsFlanking(rogue, settings), "in front of its mark");
			rogue.FlankTimer = 0f;
			RogueAttackLogic.StepFlankBudget(rogue, settings, 0.25f);
			Assert.AreEqual(0f, rogue.FlankTimer, "spent, and in front: no new budget");

			rogue.Character.Transform.position = new Vector3(0f, 0f, -2f);
			Assert.IsTrue(settings.IsFlanking(rogue), "behind it (through the asset as well)");
			RogueAttackLogic.StepFlankBudget(rogue, settings, 0.25f);
			Assert.AreEqual(3f, rogue.FlankTimer, "behind: a fresh budget for the next time the mark turns");
		}

		[Test]
		public void TheTownGuard_TauntsACreatureOffItsVictim_AndStandsInFrontOfTheVictim()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController guard = PrepareLivingOrc(host, out _);
			AIController creature = PrepareLivingOrc(host, out _);
			AIController victim = PrepareLivingOrc(host, out _);

			guard.Target = creature.Character.Transform;
			creature.Target = victim.Character.Transform;
			Assert.IsTrue(DefenderAttackLogic.LeadsWithTaunt(guard, AIAttackVariant.TownGuard), "the creature is after somebody else");
			Assert.AreSame(victim.Character.Transform, DefenderAttackLogic.ResolveProtectedTransform(guard, AIAttackVariant.TownGuard),
				"the guard plants itself in front of the victim");

			creature.Target = guard.Character.Transform;
			Assert.IsFalse(DefenderAttackLogic.LeadsWithTaunt(guard, AIAttackVariant.TownGuard), "the creature is already on the guard");
			Assert.IsTrue(DefenderAttackLogic.LeadsWithTaunt(guard, AIAttackVariant.Defender), "a plain defender leads with it regardless");
			if (guard.Group == null)
			{
				Assert.IsNull(DefenderAttackLogic.ResolveProtectedTransform(guard, AIAttackVariant.TownGuard),
					"nobody to protect: it fights");
			}
		}

		[Test]
		public void TheTownsperson_TurnsAndRuns_NeverSweeps_AndCalmsDownWhenTheTroubleHasPassed()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController townsperson = PrepareLivingOrc(host, out _);
			AIController thug = PrepareLivingOrc(host, out _);
			TownsfolkFleeState flee = Asset<TownsfolkFleeState>();
			flee.SafeMetres = 35f;
			flee.MinFleeSeconds = 4f;
			flee.MaxFleeSeconds = 30f;

			var candidates = new List<ICharacter>();
			Assert.IsFalse(flee.SweepForEnemies(townsperson, candidates), "a townsperson never goes looking for trouble");
			Assert.AreEqual(0, candidates.Count);

			townsperson.Character.Transform.position = Vector3.zero;
			thug.Character.Transform.position = new Vector3(3f, 0f, 0f);
			townsperson.AggressionState.Controller.RecordDamage(9001L, 10);
			townsperson.ChangeState(flee, new List<ICharacter> { thug.Character });
			Assert.AreEqual(AIStateKind.Attacking, townsperson.CurrentStateKind);
			Assert.AreSame(thug.Character.Transform, townsperson.Target, "it runs from the nearest threat");
			Assert.IsNull(townsperson.LookTarget, "turning to run, not backpedalling");

			UpdateOnce(townsperson, 1f);
			Assert.AreSame(flee, townsperson.CurrentState, "the thug is close and it has barely started: it keeps running");

			thug.Character.Transform.position = new Vector3(200f, 0f, 0f);
			UpdateOnce(townsperson, 5f);
			Assert.AreNotEqual(AIStateKind.Attacking, townsperson.CurrentStateKind, "far enough, long enough: it calms down");
			Assert.IsNull(townsperson.Target);
			Assert.IsFalse(townsperson.AggressionState.HasAggression, "and forgets the trouble");
		}

		[Test]
		public void TheHealersScanClock_RunsOnEveryUpdate_ThroughTheDispatchOrTheAsset()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController healer = PrepareLivingOrc(host, out _);
			HealerAttackingState settings = Asset<HealerAttackingState>();

			healer.AllyScanTimer = 1f;
			AIStateDispatch.Update(healer, settings, AIStateKind.Attacking, (byte)AIAttackVariant.Healer, 0.25f);
			Assert.AreEqual(0.75f, healer.AllyScanTimer, 1e-5f, "the clock is the state's own elapsed time");
			healer.AllyScanTimer = 1f;
			settings.UpdateState(healer, 0.25f);
			Assert.AreEqual(0.75f, healer.AllyScanTimer, 1e-5f, "the asset forwards to the same logic, by its own variant");
		}

		[Test]
		public void ABrain_IsEngaged_FromTheMomentItSetsOff_UntilItTurnsBack()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareLivingOrc(host, out LivingBody body);
			AIController enemy = PrepareLivingOrc(host, out _);
			Assert.IsFalse(body.IsEngaged, "calm at first");

			brain.ChangeState(brain.AttackingState, new List<ICharacter> { enemy.Character });
			Assert.IsTrue(body.IsEngaged, "before any blow is struck");

			brain.ChangeState(brain.InitialState);
			Assert.IsFalse(body.IsEngaged, "and calm again once the fight is off");
		}

		// --- Helpers -------------------------------------------------------------------------------------------------------

		/// <summary>One update of the brain's current state, by its kind and variant, as the host's state phase runs it.</summary>
		private static void UpdateOnce(AIController brain, float deltaTime)
		{
			AIStateDispatch.Update(brain, brain.CurrentState, brain.CurrentStateKind, brain.CurrentState.StateVariant, deltaTime);
		}

		private static AIBrainHost NewHost()
		{
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogueYaml.CataloguePath));
			Assert.IsNotNull(catalogue, $"no brain catalogue at {BrainCatalogueYaml.CataloguePath}");
			catalogue.Invalidate();
			return new AIBrainHost(null, catalogue);
		}

		/// <summary>An edit-mode orc prepared by the host, given the living body its Awake would have registered.</summary>
		private AIController PrepareLivingOrc(AIBrainHost host, out LivingBody body)
		{
			GameObject instance = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(ORC)));
			created.Add(instance);
			NPC npc = instance.GetComponent<NPC>();
			BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.GameObject), flags).SetValue(npc, instance);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.Transform), flags).SetValue(npc, instance.transform);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.NetworkObject), flags).SetValue(npc, instance.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>());
			body = new LivingBody { OwningCharacter = npc };
			npc.RegisterCharacterBehaviour(body);
			AIController brain = host.Prepare(npc, Vector3.zero);
			Assert.IsNotNull(brain);
			if (!npc.TryGet(out ICharacterDamageController damage) || !ReferenceEquals(damage, body))
			{
				Assert.Ignore("the orc's body already has a damage controller registered in edit mode");
			}
			return brain;
		}

		private AbilityTemplate TemplateWithHitActions(params BaseAction[] actions)
		{
			AbilityOnHitEvent hitEvent = Asset<AbilityOnHitEvent>();
			hitEvent.OnConditionsMetActions = new List<BaseAction>(actions);
			AbilityTemplate template = Asset<AbilityTemplate>();
			template.OnHitEvents = new List<AbilityOnHitEvent> { hitEvent };
			return template;
		}

		/// <summary>A damage controller that only says whether the body lives: what the attacking logic asks of one.</summary>
		private sealed class LivingBody : ICharacterDamageController
		{
			public bool Alive = true;
			public ICharacter OwningCharacter;

			public int Damage(ICharacter attacker, int amount, DamageAttributeTemplate damageAttribute, bool ignoreAchievements = false, bool periodic = false) => 0;
			public int Heal(ICharacter healer, int amount, bool ignoreAchievements = false, bool periodic = false) => 0;
			public bool Immortal { get; set; }
			public bool IsAlive => Alive;
			public CharacterResourceAttribute ResourceInstance => null;
			public List<Trigger> OnDamageTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnDamagedTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnHealTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnHealedTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnKillTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnKilledTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnResurrectTriggers { get; } = new List<Trigger>();
			public List<Trigger> OnResurrectedTriggers { get; } = new List<Trigger>();
			public void Kill(ICharacter killer) { Alive = false; }
			public void CompleteHeal() { }
			public void Revive(ICharacter resurrector, int amount) { Alive = true; }
			public bool IsInCombat => false;
			public bool IsEngaged { get; set; }
			public uint LastCombatTick => 0u;
			public uint CombatDurationTicks => 0u;
			public void EnterCombat() { }
			public void RecordCombatContribution(ICharacter contributor, CombatContributionKind kind) { }
			public void PropagateCombatContribution(ICharacter supporter) { }
			public bool TryConsumeContributors(out List<long> contributors) { contributors = null; return false; }
			public bool HasCombatContributor(long characterID) => false;
			public void ClearCombatContributions() { }
			public ICharacter Character => OwningCharacter;
			public bool Initialized => true;
			public void InitializeOnce(ICharacter character) { }
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }
		}
	}
}
