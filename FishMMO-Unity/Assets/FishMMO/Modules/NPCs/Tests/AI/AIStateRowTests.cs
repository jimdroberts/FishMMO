using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// States as data on real brains: a brain's state is applied at once and its row follows to the table of its kind at
	/// the host's flush; its per-NPC data lives in the row and survives tier and state moves; a brain without a row keeps
	/// the same data itself; and brains driven through Idle, Wander and ReturnHome end where the ported logic says.
	/// </summary>
	/// <remarks>
	/// Edit-mode orcs prepared by a host with no network manager, as <see cref="AIBrainHostTierTests"/> does, on a bare Core
	/// world attached by hand. There is no NavMesh: every path request fails, which is itself a path through the ported
	/// states (a wander with nowhere to go idles; a return home that cannot path warps home and completes).
	/// </remarks>
	[TestFixture]
	public class AIStateRowTests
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
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		private static AIBrainHost NewHost()
		{
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogueYaml.CataloguePath));
			Assert.IsNotNull(catalogue, $"no brain catalogue at {BrainCatalogueYaml.CataloguePath}");
			catalogue.Invalidate();
			return new AIBrainHost(null, catalogue);
		}

		private AIController PrepareOrc(AIBrainHost host)
		{
			GameObject instance = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(ORC)));
			created.Add(instance);
			NPC npc = instance.GetComponent<NPC>();
			BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.GameObject), flags).SetValue(npc, instance);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.Transform), flags).SetValue(npc, instance.transform);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.NetworkObject), flags).SetValue(npc, instance.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>());
			AIController brain = host.Prepare(npc, Vector3.zero);
			Assert.IsNotNull(brain);
			Assert.IsNotNull(brain.IdleState, "the orc's archetype idles");
			Assert.IsNotNull(brain.ReturnHomeState, "the orc's archetype leashes");
			return brain;
		}

		private static AIBrainHost AttachedHost(out FishMMO.Core.World world)
		{
			AIBrainHost host = NewHost();
			world = new FishMMO.Core.World();
			Assert.IsTrue(host.AttachScheduler(world, new ViewerFeed(8), null, 16));
			return host;
		}

		/// <summary>The kind of the table the brain's row is in.</summary>
		private static AIStateKind TableKind(AIBrainHost host, AIController brain)
		{
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out _), "the brain has a row");
			return (AIStateKind)host.Lod.Tables.KindOf(table);
		}

		[Test]
		public void ATransition_IsAppliedAtOnce_AndTheRowFollowsAtTheFlush()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost(out _);
			AIController brain = PrepareOrc(host);
			host.FlushPendingRows();
			host.FlushStateMoves();
			AIStateKind start = brain.CurrentStateKind;
			Assert.AreEqual(start, TableKind(host, brain), "a new row starts in the table of its state");

			brain.ChangeState(brain.ReturnHomeState);
			Assert.AreSame(brain.ReturnHomeState, brain.CurrentState, "the transition is applied at once");
			Assert.AreEqual(AIStateKind.ReturnHome, brain.CurrentStateKind, "and its data says so at once");
			Assert.AreEqual(start, TableKind(host, brain), "the row has not moved: it owes the move");

			host.FlushStateMoves();
			Assert.AreEqual(AIStateKind.ReturnHome, TableKind(host, brain), "the flush moves it to its kind's table");

			// Changed and changed back before a flush: nothing to move.
			int moves = host.StateMovesMade;
			brain.TransitionToIdleState();
			brain.ChangeState(brain.ReturnHomeState);
			host.FlushStateMoves();
			Assert.AreEqual(moves, host.StateMovesMade, "a row back at its own kind stays where it is");
			Assert.AreEqual(AIStateKind.ReturnHome, TableKind(host, brain));
		}

		[Test]
		public void ThePerNpcData_LivesInTheRow_AndMovesWithIt()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost(out FishMMO.Core.World world);
			AIController brain = PrepareOrc(host);
			host.FlushPendingRows();

			brain.SubStateTimer = 3.5f;
			brain.OrbitAngle = 1.25f;
			brain.Retreat.ConsecutiveRetreats = 2;
			brain.WasAttackingLastTick = true;
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out int row));
			Assert.AreEqual(3.5f, table.Cell<BrainTimers>(row).SubState, "the façade writes the row");
			Assert.AreEqual(2, table.Cell<BrainBudgets>(row).Retreat.ConsecutiveRetreats);

			brain.ChangeState(brain.ReturnHomeState);
			host.FlushStateMoves();
			Assert.AreEqual(3.5f, brain.SubStateTimer, "a state move keeps the row's data");
			Assert.AreEqual(1.25f, brain.OrbitAngle);
			Assert.AreEqual(2, brain.Retreat.ConsecutiveRetreats);
			Assert.IsTrue(brain.WasAttackingLastTick);
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out table, out row));
			Assert.AreEqual(AIStateKind.ReturnHome, table.Cell<BrainState>(row).Kind);
			Assert.AreSame(brain.ReturnHomeState, AIStateRegistry.AssetAt(table.Cell<BrainState>(row).Settings), "the settings index names the asset");
			Assert.Greater(host.Lod.Tables.Pool.InUse, 0, "the row's block came from the brain pool");
		}

		[Test]
		public void ABrainWithoutARow_KeepsTheSameData_AndCarriesItIntoItsRow()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareOrc(host);
			Assert.AreEqual(1, host.LegacyCount, "no Core world: no row");
			brain.ChangeState(brain.ReturnHomeState);
			brain.SubStateTimer = 7f;
			brain.Home = new Vector3(4f, 0f, 9f);
			Assert.AreEqual(AIStateKind.ReturnHome, brain.CurrentStateKind);

			Assert.IsTrue(host.AttachScheduler(new FishMMO.Core.World(), new ViewerFeed(8), null, 8));
			Assert.AreEqual(0, host.LegacyCount);
			Assert.AreEqual(7f, brain.SubStateTimer, "the detached data went into the row");
			Assert.AreEqual(new Vector3(4f, 0f, 9f), brain.Home);
			Assert.AreEqual(AIStateKind.ReturnHome, TableKind(host, brain), "the row is made in the table of its state");

			host.RetireBrain(brain);
			Assert.AreEqual(-1, brain.BrainIndex);
			Assert.AreEqual(AIStateKind.None, brain.CurrentStateKind, "the pool reset clears the state");
			Assert.IsNull(brain.CurrentState);
		}

		[Test]
		public void ATierChange_KeepsTheState_AndAStateChange_KeepsTheTier()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost(out FishMMO.Core.World world);
			AIController brain = PrepareOrc(host);
			host.FlushPendingRows();
			brain.ChangeState(brain.ReturnHomeState);
			host.FlushStateMoves();

			// Nobody in the scene: Dormant, still returning home.
			host.Lod.Feed.Known = true;
			AiLodSystem.RunPass(host.Lod, world.Tables);
			world.Tables.Playback();
			host.ApplyTierChanges();
			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out _));
			Assert.AreEqual((int)BrainTier.Dormant, host.Lod.TierOf(table));
			Assert.AreEqual(brain.CurrentStateKind, (AIStateKind)host.Lod.Tables.KindOf(table), "the row is in its state's table in the new tier");

			brain.TransitionToIdleState();
			host.FlushStateMoves();
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out table, out _));
			Assert.AreEqual((int)BrainTier.Dormant, host.Lod.TierOf(table), "a state change keeps the tier");
			Assert.AreEqual(AIStateKind.Idle, (AIStateKind)host.Lod.Tables.KindOf(table));
		}

		[Test]
		public void BrainsDrivenThroughIdleWanderAndReturnHome_EndWhereThePortedLogicSays()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = AttachedHost(out _);
			var brains = new[] { PrepareOrc(host), PrepareOrc(host), PrepareOrc(host) };
			host.FlushPendingRows();

			foreach (AIController brain in brains)
			{
				brain.TransitionToIdleState();
				Assert.AreEqual(AIStateKind.Idle, brain.CurrentStateKind);

				// A wander with no NavMesh under it finds nowhere to go, nor home: it idles (WanderStateLogic.PickDestination).
				if (brain.WanderState != null)
				{
					brain.ChangeState(brain.WanderState);
					Assert.AreEqual(AIStateKind.Idle, brain.CurrentStateKind, "nowhere to wander: idle");
				}

				// A return home that cannot path warps home and completes: the evade ends, and a calm state is picked.
				brain.ChangeState(brain.ReturnHomeState);
				Assert.AreEqual(AIStateKind.ReturnHome, brain.CurrentStateKind);
				brain.AggressionState.Controller.RecordDamage(4242L, 5);
				AIStateDispatch.Update(brain, brain.CurrentState, brain.CurrentStateKind, 0, 1f);
				Assert.IsFalse(brain.AggressionState.HasAggression, "completing the return empties the table");
				Assert.AreNotEqual(AIStateKind.None, brain.CurrentStateKind);
			}

			host.FlushStateMoves();
			foreach (AIController brain in brains)
			{
				Assert.AreEqual(brain.CurrentStateKind, TableKind(host, brain), "every row ends in the table of its state");
			}
		}

		[Test]
		public void RandomMovementPicks_ComeFromTheNpcsOwnStream()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainHost host = NewHost();
			AIController brain = PrepareOrc(host);
			if (brain.NpcRNG == null)
			{
				Assert.Ignore("the orc has no seeded stream in edit mode");
			}

			brain.NpcRNG.CaptureState(out uint s0, out uint s1, out uint s2, out uint s3);
			var replay = new DeterministicRNG(s0, s1, s2, s3);
			var pool = new List<BaseAIState>();
			AIStateTransitions.FillMovementPool(pool, brain.WanderState, brain.PatrolState, brain.ReturnHomeState, brain.IdleState);
			BaseAIState expected = AIRandom.Pick(replay, pool);

			brain.TransitionToIdleState();
			brain.NpcRNG.RestoreState(s0, s1, s2, s3);
			brain.TransitionToRandomMovementState();
			BaseAIState picked = brain.CurrentState;
			// A pick whose Enter falls back to idle (a wander or a patrol with no NavMesh under it) still drew the same index.
			bool fellBack = (ReferenceEquals(expected, brain.WanderState) || ReferenceEquals(expected, brain.PatrolState)) &&
				ReferenceEquals(picked, brain.IdleState);
			Assert.IsTrue(ReferenceEquals(picked, expected) || fellBack,
				$"the pick replays from the NPC's seed: expected {expected?.name}, got {picked?.name}");
		}
	}
}
