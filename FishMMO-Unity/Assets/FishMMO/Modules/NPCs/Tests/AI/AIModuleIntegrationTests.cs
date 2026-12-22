using System.Collections.Generic;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The integrations that reach a brain from outside its own think, on states as data: boss phase overrides, behaviour
	/// tree nodes, the town watch's clocks, and the entry points pets, mercenaries, staff simulation and the corpse system
	/// use. Each one is driven on a real brain and checked against the brain's row, which is what the host's systems read.
	/// </summary>
	/// <remarks>
	/// Edit-mode orcs prepared by a host with no network manager, on a bare Core world attached by hand, as
	/// <see cref="AIStateRowTests"/> does. There is no NavMesh, which no step here needs.
	/// </remarks>
	[TestFixture]
	public class AIModuleIntegrationTests
	{
		private const string ORC = "Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc.prefab";

		private readonly List<Object> created = new List<Object>();

		[TearDown]
		public void DestroyCreated()
		{
			foreach (Object o in created)
			{
				if (o != null)
				{
					Object.DestroyImmediate(o);
				}
			}
			created.Clear();
			AggressionDispatcher.Clear();
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private static AIBrainHost AttachedHost()
		{
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogueYaml.CataloguePath));
			Assert.IsNotNull(catalogue, $"no brain catalogue at {BrainCatalogueYaml.CataloguePath}");
			catalogue.Invalidate();
			AIBrainHost host = new AIBrainHost(null, catalogue);
			Assert.IsTrue(host.AttachScheduler(new FishMMO.Core.World(), new ViewerFeed(8), null, 16));
			return host;
		}

		private AIController PrepareOrc(AIBrainHost host)
		{
			GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(ORC)));
			created.Add(instance);
			NPC npc = instance.GetComponent<NPC>();
			BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.GameObject), flags).SetValue(npc, instance);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.Transform), flags).SetValue(npc, instance.transform);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.NetworkObject), flags).SetValue(npc, instance.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>());
			AIController brain = host.Prepare(npc, Vector3.zero);
			Assert.IsNotNull(brain);
			Assert.IsNotNull(brain.IdleState, "the orc's archetype idles");
			Assert.IsNotNull(brain.AttackingState, "the orc's archetype fights");
			host.FlushPendingRows();
			return brain;
		}

		private T Asset<T>() where T : ScriptableObject
		{
			T asset = ScriptableObject.CreateInstance<T>();
			created.Add(asset);
			return asset;
		}

		/// <summary>The brain's row state, read from its table (what the host's systems read).</summary>
		private static BrainState RowState(AIBrainHost host, AIController brain)
		{
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out int row), "the brain has a row");
			return table.Cell<BrainState>(row);
		}

		[Test]
		public void ABossPhaseOverride_HandsTheFightOver_AndTheRowNamesTheOverride()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController boss = PrepareOrc(host);
			BaseAIState archetypeAttacking = boss.AttackingState;
			boss.ChangeState(archetypeAttacking);
			Assert.AreEqual(AIStateKind.Attacking, boss.CurrentStateKind);

			CasterAttackingState phaseTwo = Asset<CasterAttackingState>();
			boss.SetPhaseOverrides(phaseTwo, null, null);

			Assert.AreSame(phaseTwo, boss.AttackingState, "the override sits in front of the archetype's slot");
			Assert.AreSame(phaseTwo, boss.CurrentState, "a boss in its fight is handed over at once");
			BrainState state = RowState(host, boss);
			Assert.AreEqual(AIStateKind.Attacking, state.Kind, "an override attacking state resolves to the attacking kind");
			Assert.AreEqual((byte)AIAttackVariant.Caster, state.Variant, "and to its own variant, through the registry");
			Assert.AreSame(phaseTwo, AIStateRegistry.AssetAt(state.Settings), "the row's settings index names the override asset");

			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(boss.BrainIndex, out Table table, out _));
			Assert.AreEqual(AIStateKind.Attacking, (AIStateKind)host.Lod.Tables.KindOf(table), "a hand-over keeps the row in the attacking tables");

			boss.ClearPhaseOverrides();
			Assert.AreSame(archetypeAttacking, boss.AttackingState, "the archetype's slot shows through again");
		}

		[Test]
		public void ABehaviourTreeTransition_IsAppliedAtOnce_AndTheRowFollowsAtTheFlush()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController brain = PrepareOrc(host);
			brain.TransitionToIdleState();
			host.FlushStateMoves();

			AIStateTransitionNode node = Asset<AIStateTransitionNode>();
			node.TargetState = brain.ReturnHomeState;
			AIBehaviorTree tree = Asset<AIBehaviorTree>();
			tree.Root = node;

			Assert.AreEqual(AINodeResult.Success, tree.Evaluate(brain));
			Assert.AreSame(brain.ReturnHomeState, brain.CurrentState, "the node's ChangeState is applied at once");
			Assert.AreEqual(AIStateKind.ReturnHome, RowState(host, brain).Kind);
			Assert.AreEqual(1, RowState(host, brain).MovePending, "the row owes its move");

			int moves = host.StateMovesMade;
			Assert.AreEqual(AINodeResult.Success, tree.Evaluate(brain), "already there: still a success");
			host.FlushStateMoves();
			Assert.AreEqual(moves + 1, host.StateMovesMade, "one move for the transition, none for the repeat");
		}

		[Test]
		public void TheTownWatchClocks_LiveInTheRow_AndLeavingTheWardClearsThem()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController guard = PrepareOrc(host);
			guard.Timers.WardPursuit = 0.75f;
			guard.Timers.WardLostSight = 2.5f;

			guard.ChangeState(guard.ReturnHomeState);
			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(guard.BrainIndex, out Table table, out int row));
			Assert.AreEqual(2.5f, table.Cell<BrainTimers>(row).WardLostSight, "a state move carries the watch's clocks");
			Assert.AreEqual(0.75f, table.Cell<BrainTimers>(row).WardPursuit);

			guard.LeaveWard();
			Assert.AreEqual(0f, guard.Timers.WardLostSight, "off the ward's books: the chase is forgotten");
			Assert.AreEqual(0f, guard.Timers.WardPursuit);
			Assert.IsNull(guard.Ward);
		}

		[Test]
		public void AGuardEngaging_ArmsItsPursuitClockInTheRow_AndStandingDownSendsItHome()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController guard = PrepareOrc(host);
			AIController intruder = PrepareOrc(host);
			guard.JoinWard(host.Watch, new NPCWardSettings { Enabled = true, WardId = 7, WardName = "Test Ward", Centre = Vector3.zero, Radius = 60f, Duty = NPCWardDuty.Guard });
			Assert.IsTrue(guard.IsWardGuard, "on its ward's books as a guard");
			guard.Timers.WardLostSight = 4f;

			// What TownWard.AnswerAlarm does once a guard may answer.
			guard.Target = intruder.Character.Transform;
			guard.ChangeState(guard.AttackingState);
			Assert.AreEqual(AIStateKind.Attacking, guard.CurrentStateKind);
			Assert.IsTrue(host.TryGetRow(guard.BrainIndex, out Table table, out int row));
			Assert.AreEqual(TownWatchRules.PursuitCheckInterval, table.Cell<BrainTimers>(row).WardPursuit, "entering the fight arms the pursuit check in the row");
			Assert.AreEqual(0f, table.Cell<BrainTimers>(row).WardLostSight, "and starts the chase in sight");

			guard.StandDown();
			Assert.AreEqual(AIStateKind.ReturnHome, guard.CurrentStateKind, "a guard that gives up goes back to its post");
			Assert.IsNull(guard.Target);
			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(guard.BrainIndex, out table, out _));
			Assert.AreEqual(AIStateKind.ReturnHome, (AIStateKind)host.Lod.Tables.KindOf(table));

			guard.LeaveWard();
			Assert.IsFalse(guard.IsWardGuard);
		}

		[Test]
		public void AnAttackOrderAndARecall_ThroughTheCompanionInterface_LeaveTheRowConsistent()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController brain = PrepareOrc(host);
			AIController enemy = PrepareOrc(host);
			IAIController ai = brain;

			// What PetSystem.CommandPetAttack and MercenarySystem.CommandAttack do.
			ai.Target = enemy.Character.Transform;
			ai.ChangeState(ai.AttackingState);
			ai.Target = enemy.Character.Transform;

			Assert.IsTrue(ai.CurrentState != null && ai.CurrentState == ai.AttackingState, "the 'already fighting' check both systems read");
			Assert.AreEqual(AIStateKind.Attacking, brain.CurrentStateKind);
			Assert.AreSame(enemy.Character.Transform, ai.Target);
			Assert.AreEqual(1, brain.Targeting.HasTarget, "the row's targeting mirror follows the setter");

			// What their recalls do.
			ai.Target = null;
			ai.ChangeState(ai.IdleState);
			Assert.AreEqual(AIStateKind.Idle, brain.CurrentStateKind);
			Assert.IsNull(ai.Target);
			Assert.AreEqual(0, brain.Targeting.HasTarget);
			Assert.AreEqual(0L, brain.Targeting.TargetId);

			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out _));
			Assert.AreEqual(AIStateKind.Idle, (AIStateKind)host.Lod.Tables.KindOf(table));
		}

		[Test]
		public void FacingAnInteractor_IdlesAndWatches_ThroughTheRow()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController brain = PrepareOrc(host);
			AIController player = PrepareOrc(host);
			brain.ChangeState(brain.ReturnHomeState);

			INPCBrain npcBrain = brain;
			npcBrain.FaceInteractor(player.Character.Transform);

			Assert.AreEqual(AIStateKind.Idle, brain.CurrentStateKind, "an interaction stops the NPC in its idle state");
			Assert.AreSame(player.Character.Transform, brain.LookTarget, "watching whoever spoke to it");
			Assert.AreEqual(1, brain.Targeting.HasLookTarget, "the row's mirror says so too");
		}

		[Test]
		public void AThreat_SendsTheBrainIntoItsFight_AsStaffSimulationDrivesIt()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController brain = PrepareOrc(host);
			AIController enemy = PrepareOrc(host);
			if (!enemy.Character.TryGet(out ICharacterDamageController damage) || !damage.IsAlive ||
				!brain.Character.TryGet(out ICharacterDamageController own) || !own.IsAlive)
			{
				Assert.Ignore("the edit-mode orcs have no living damage controller to fight with");
			}
			brain.TransitionToIdleState();

			// What the staff simulation does to set a simulated fighter on its enemy.
			brain.OnThreatReceived(enemy.Character);

			Assert.AreEqual(AIStateKind.Attacking, brain.CurrentStateKind, "a threat sends a calm brain into its attacking state at once");
			Assert.AreSame(enemy.Character.Transform, brain.Target);
			Assert.AreEqual(1, brain.Targeting.HasTarget);
			Assert.AreEqual(AIStateKind.Attacking, RowState(host, brain).Kind);
		}

		[Test]
		public void ACharm_HoldsTheBrainAtHeel_AndItsEndLetsItDriftOff()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController brain = PrepareOrc(host);
			AIController master = PrepareOrc(host);
			bool alive = brain.Character.TryGet(out ICharacterDamageController damage) && damage.IsAlive;
			if (!AIController.MayCharm(brain.Character, master.Character, alive))
			{
				Assert.Ignore("the edit-mode orc is not charmable here");
			}
			brain.ChangeState(brain.ReturnHomeState);

			Assert.IsTrue(brain.BeginCharm(master.Character));
			Assert.IsTrue(brain.IsCharmed);
			Assert.AreEqual(AIStateKind.Idle, brain.CurrentStateKind, "a charmed NPC idles at its charmer's heel");
			brain.TransitionToRandomMovementState();
			Assert.AreEqual(AIStateKind.Idle, brain.CurrentStateKind, "and does not wander off");

			brain.EndCharm(master.Character);
			Assert.IsFalse(brain.IsCharmed);
			Assert.AreNotEqual(AIStateKind.None, brain.CurrentStateKind);
			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out _));
			Assert.AreEqual(brain.CurrentStateKind, (AIStateKind)host.Lod.Tables.KindOf(table), "the row follows wherever the charm left it");
		}

		[Test]
		public void ACorpse_StopsTheBrain_AndARespawnResumesIt()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost();
			AIController brain = PrepareOrc(host);
			INPCBrain npcBrain = brain;
			Assert.IsTrue(brain.IsRunning);

			Assert.IsTrue(npcBrain.SuspendForCorpse(), "it was running");
			Assert.IsFalse(brain.IsRunning, "a corpse thinks nothing");
			Assert.IsFalse(brain.AggressionState != null && brain.AggressionState.HasAggression, "and holds no grudges");

			npcBrain.ResumeAfterCorpse();
			Assert.IsTrue(brain.IsRunning);
		}
	}
}
