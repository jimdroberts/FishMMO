using System.Collections.Generic;
using FishMMO.Core;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// States as data, by its pure rules: the think pipeline's phases per tier, the transition rules, kinds and the
	/// registry, the NPC's own random picks, and each ported movement state's decisions over plain values.
	/// </summary>
	[TestFixture]
	public class AIStatesAsDataTests
	{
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
		}

		private T Asset<T>() where T : ScriptableObject
		{
			T asset = ScriptableObject.CreateInstance<T>();
			created.Add(asset);
			return asset;
		}

		/// <summary>A tuning-only subclass a designer might make: its overrides must still run, so it is not "Idle".</summary>
		private sealed class SubclassedIdle : IdleState
		{
		}

		// --- The pipeline --------------------------------------------------------------------------

		[Test]
		public void ThePhases_RunInTheOrderTheActivePipelineRanThem()
		{
			CollectionAssert.AreEqual(new[]
			{
				AIThinkPhase.Separation, AIThinkPhase.Sweep, AIThinkPhase.Leash, AIThinkPhase.WardPursuit, AIThinkPhase.Shelter,
				AIThinkPhase.BehaviourTree, AIThinkPhase.Boss, AIThinkPhase.StateUpdate, AIThinkPhase.Aggression,
			}, AIThinkPipeline.Order);
		}

		[Test]
		public void EachTier_RunsThePhasesItsPipelineRan()
		{
			foreach (AIThinkPhase phase in AIThinkPipeline.Order)
			{
				Assert.IsTrue(AIThinkPipeline.Runs(phase, BrainTier.Active), $"Active runs {phase}");
				bool nearby = phase != AIThinkPhase.Sweep && phase != AIThinkPhase.BehaviourTree && phase != AIThinkPhase.Boss;
				Assert.AreEqual(nearby, AIThinkPipeline.Runs(phase, BrainTier.Nearby), $"Nearby and {phase}: no sweep (threat events), no tree, no boss");
				bool far = phase == AIThinkPhase.Leash || phase == AIThinkPhase.StateUpdate;
				Assert.AreEqual(far, AIThinkPipeline.Runs(phase, BrainTier.Far), $"Far and {phase}: the leash and the state only");
				Assert.IsFalse(AIThinkPipeline.Runs(phase, BrainTier.Dormant), "Dormant runs nothing");
			}
		}

		[Test]
		public void TheStateUpdate_VisitsEveryKindButNone_Once()
		{
			var seen = new HashSet<AIStateKind>(AIThinkPipeline.StateOrder);
			Assert.AreEqual(AIThinkPipeline.StateOrder.Length, seen.Count, "each kind once");
			for (int k = 1; k < BrainStateTags.Count; k++)
			{
				Assert.IsTrue(seen.Contains((AIStateKind)k), $"{(AIStateKind)k} is updated");
			}
			Assert.IsFalse(seen.Contains(AIStateKind.None), "a brain with no state has nothing to update");
		}

		// --- Transitions and kinds -----------------------------------------------------------------

		[Test]
		public void ReEnteringTheRunningState_IsChurn_ExceptForAttacking()
		{
			Assert.IsTrue(AIStateTransitions.IsChurn(sameState: true, attacking: false));
			Assert.IsFalse(AIStateTransitions.IsChurn(sameState: true, attacking: true), "re-entering an attacking state re-targets");
			Assert.IsFalse(AIStateTransitions.IsChurn(sameState: false, attacking: false));
		}

		[Test]
		public void ARowOwesAMove_OnlyWhenItsTableIsNotItsKind()
		{
			Assert.IsTrue(AIStateTransitions.NeedsMove(AIStateKind.Idle, AIStateKind.Wander));
			Assert.IsFalse(AIStateTransitions.NeedsMove(AIStateKind.Idle, AIStateKind.Idle), "changed and changed back: stays");
		}

		[Test]
		public void Kinds_AreTheExactType_AndASubclassRunsThroughTheAdapter()
		{
			Assert.AreEqual(AIStateKind.Idle, AIStateRegistry.ResolveKind(Asset<IdleState>()));
			Assert.AreEqual(AIStateKind.Wander, AIStateRegistry.ResolveKind(Asset<WanderState>()));
			Assert.AreEqual(AIStateKind.Patrol, AIStateRegistry.ResolveKind(Asset<PatrolState>()));
			Assert.AreEqual(AIStateKind.ReturnHome, AIStateRegistry.ResolveKind(Asset<ReturnHomeState>()));
			Assert.AreEqual(AIStateKind.Retreat, AIStateRegistry.ResolveKind(Asset<RetreatState>()));
			Assert.AreEqual(AIStateKind.Orbit, AIStateRegistry.ResolveKind(Asset<OrbitState>()));
			Assert.AreEqual(AIStateKind.GetBehind, AIStateRegistry.ResolveKind(Asset<GetBehindState>()));
			Assert.AreEqual(AIStateKind.SeekShelter, AIStateRegistry.ResolveKind(Asset<SeekShelterState>()));
			Assert.AreEqual(AIStateKind.Custom, AIStateRegistry.ResolveKind(Asset<SubclassedIdle>()),
				"a subclass may override Enter or the update; the adapter runs its overrides");
			Assert.AreEqual(AIStateKind.None, AIStateRegistry.ResolveKind(null));
		}

		[Test]
		public void TheAttackingFamily_IsOneKind_WithAVariantPerFlavour()
		{
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<BaseAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<TownGuardAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<TownsfolkFleeState>()));
			Assert.AreEqual((byte)AIAttackVariant.Base, Asset<BaseAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.Melee, Asset<MeleeAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.Ranged, Asset<RangedAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.Caster, Asset<CasterAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.Rogue, Asset<RogueAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.Defender, Asset<DefenderAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.TownGuard, Asset<TownGuardAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.Healer, Asset<HealerAttackingState>().StateVariant);
			Assert.AreEqual((byte)AIAttackVariant.TownsfolkFlee, Asset<TownsfolkFleeState>().StateVariant);
			Assert.IsTrue(AIStateDispatch.IsPorted(AIStateKind.Attacking), "the attacking family is data: AttackingStateLogic by variant");
			for (int v = 0; v <= (int)AIAttackVariant.TownsfolkFlee; v++)
			{
				Assert.IsTrue(AttackingStateLogic.IsBuiltInVariant((byte)v), ((AIAttackVariant)v).ToString());
				Assert.IsFalse(AIStateDispatch.AttackingVariantOnAdapter((byte)v), "a built-in variant never runs through the adapter");
			}
			Assert.IsFalse(AttackingStateLogic.IsBuiltInVariant((byte)AIAttackVariant.PetAttacking), "the Pets module's own");
			Assert.IsFalse(AttackingStateLogic.IsBuiltInVariant((byte)AIAttackVariant.WildlifeFlee), "the Wildlife module's own");
		}

		/// <summary>An attacking subclass a designer might make on a built-in flavour; its overrides must still run.</summary>
		private sealed class SubclassedMelee : MeleeAttackingState
		{
		}

		/// <summary>An attacking state a module adds as a variant of its own.</summary>
		private sealed class ModuleAttacking : BaseAttackingState
		{
			public override byte StateVariant => 12;
		}

		[Test]
		public void TheExactAttackingTypes_RunBuiltIn_ASubclassThroughTheAdapter_AModuleVariantAsAttacking()
		{
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<MeleeAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<RangedAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<CasterAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<RogueAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<DefenderAttackingState>()));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<HealerAttackingState>()));
			Assert.AreEqual(AIStateKind.Custom, AIStateRegistry.ResolveKind(Asset<SubclassedMelee>()),
				"a subclass of a built-in flavour may override Enter, Exit, the update or the pick; the adapter runs them");
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(Asset<ModuleAttacking>()),
				"a module's own variant is the attacking kind, run by the hooks its module registers");
		}

		[Test]
		public void ThePortedKinds_AreTheMovementStates()
		{
			for (int k = 0; k < BrainStateTags.Count; k++)
			{
				AIStateKind kind = (AIStateKind)k;
				bool movement = kind >= AIStateKind.Idle && kind <= AIStateKind.SeekShelter;
				/* A module's own kind (the Pets module's idle) is ported once its module registers it, which a test or a
				 * world install in the same domain may already have done; PetIdleStateLogicTests pins that side. */
				bool registeredWhole = !AIStateDispatch.IsBuiltIn(kind) &&
					AIStateDispatch.TryGetHooks(kind, (byte)AIStateDispatch.VariantSlots, out _);
				bool attacking = kind == AIStateKind.Attacking;
				Assert.AreEqual(movement || attacking || registeredWhole, AIStateDispatch.IsPorted(kind), kind.ToString());
			}
		}

		[Test]
		public void AModulesRegisteredLogic_RunsBeforeTheAdapter_AVariantsBeforeItsKinds()
		{
			int kindCalls = 0;
			int variantCalls = 0;
			int picks = 0;
			var kindHooks = new AIStateHooks
			{
				Enter = (c, s) => kindCalls++,
				Exit = (c, s) => kindCalls++,
				Update = (c, s, dt) => kindCalls++,
			};
			var variantHooks = new AIStateHooks
			{
				Enter = (c, s) => variantCalls++,
				Exit = (c, s) => variantCalls++,
				Update = (c, s, dt) => variantCalls++,
				PickTarget = (c, s, targets) => picks++,
			};
			const int ModuleVariant = 12;
			Assert.IsFalse(AIStateDispatch.Register(AIStateKind.Idle, kindHooks), "a built-in kind is not replaced");
			Assert.IsFalse(AIStateDispatch.Register(AIStateKind.Custom, new AIStateHooks { Update = (c, s, dt) => { } }), "all three hooks or none");
			Assert.IsFalse(AIStateDispatch.Register(AIStateKind.Attacking, kindHooks), "the attacking kind is built in: not replaced whole");
			Assert.IsFalse(AIStateDispatch.Register(AIStateKind.Attacking, variantHooks, (int)AIAttackVariant.Melee), "nor a built-in variant");
			Assert.IsFalse(AIStateDispatch.Register(AIStateKind.Attacking, variantHooks, AIStateDispatch.VariantSlots), "a variant in range");
			Assert.IsTrue(AIStateDispatch.AttackingVariantOnAdapter(ModuleVariant), "a module variant nobody registered runs through the adapter");
			try
			{
				// The controller is not touched by these hooks; null stands in for it.
				Assert.IsTrue(AIStateDispatch.Register(AIStateKind.Attacking, variantHooks, ModuleVariant));
				Assert.IsFalse(AIStateDispatch.AttackingVariantOnAdapter(ModuleVariant));
				BaseAttackingState asset = Asset<BaseAttackingState>();
				AIStateDispatch.Update(null, asset, AIStateKind.Attacking, ModuleVariant, 0.1f);
				AIStateDispatch.Enter(null, asset, AIStateKind.Attacking, ModuleVariant);
				AIStateDispatch.PickTarget(null, asset, AIStateKind.Attacking, ModuleVariant, new List<FishMMO.Shared.Core.ICharacter>());
				Assert.AreEqual(2, variantCalls, "the module variant's own hooks");
				Assert.AreEqual(1, picks, "and its own target pick");

				// A kind registered whole, and one variant of it: the variant's hooks win, any other variant has the kind's.
				Assert.IsTrue(AIStateDispatch.Register(AIStateKind.Custom, kindHooks));
				Assert.IsTrue(AIStateDispatch.Register(AIStateKind.Custom, variantHooks, 3));
				Assert.IsTrue(AIStateDispatch.IsPorted(AIStateKind.Custom), "a kind registered whole is ported");
				AIStateDispatch.Update(null, asset, AIStateKind.Custom, 3, 0.1f);
				Assert.AreEqual(3, variantCalls, "the variant's own hooks");
				AIStateDispatch.Update(null, asset, AIStateKind.Custom, 4, 0.1f);
				AIStateDispatch.Exit(null, asset, AIStateKind.Custom, 4);
				Assert.AreEqual(2, kindCalls, "a variant with none falls back on the kind's");
			}
			finally
			{
				AIStateDispatch.Unregister(AIStateKind.Attacking, ModuleVariant);
				AIStateDispatch.Unregister(AIStateKind.Custom);
				AIStateDispatch.Unregister(AIStateKind.Custom, 3);
			}
			Assert.IsFalse(AIStateDispatch.IsPorted(AIStateKind.Custom), "unregistered: back on the adapter");
			Assert.IsTrue(AIStateDispatch.AttackingVariantOnAdapter(ModuleVariant));
			Assert.IsFalse(AIStateDispatch.TryGetHooks(AIStateKind.Attacking, ModuleVariant, out _));
		}

		[Test]
		public void TheRegistry_GivesEachAssetOneStableIndex()
		{
			IdleState idle = Asset<IdleState>();
			MeleeAttackingState melee = Asset<MeleeAttackingState>();
			int first = AIStateRegistry.Resolve(idle, out AIStateKind kind, out byte variant);
			Assert.AreEqual(AIStateKind.Idle, kind);
			Assert.AreEqual(0, variant);
			Assert.AreEqual(first, AIStateRegistry.Resolve(idle, out _, out _), "the same asset, the same index");
			Assert.AreSame(idle, AIStateRegistry.AssetAt(first));
			int second = AIStateRegistry.Resolve(melee, out kind, out variant);
			Assert.AreNotEqual(first, second);
			Assert.AreEqual(AIStateKind.Attacking, kind);
			Assert.AreEqual((byte)AIAttackVariant.Melee, variant);
			Assert.AreEqual(-1, AIStateRegistry.Resolve(null, out kind, out _));
			Assert.AreEqual(AIStateKind.None, kind);
			Assert.IsNull(AIStateRegistry.AssetAt(-1));
		}

		[Test]
		public void EveryKind_HasItsOwnTable()
		{
			var signatures = new HashSet<TableSignature>();
			for (int t = 0; t < BrainTables.TierCount; t++)
			{
				for (int k = 0; k < BrainStateTags.Count; k++)
				{
					Assert.IsTrue(signatures.Add(BrainTables.Of((BrainTier)t, (AIStateKind)k)), $"{(BrainTier)t} x {(AIStateKind)k} is a table of its own");
				}
			}
		}

		// --- The NPC's own random picks ------------------------------------------------------------

		[Test]
		public void RandomPicks_ReplayFromTheNpcsSeed_AndStayInRange()
		{
			var a = new DeterministicRNG(1234);
			var b = new DeterministicRNG(1234);
			for (int i = 0; i < 200; i++)
			{
				int pick = AIRandom.Index(a, 4);
				Assert.AreEqual(pick, AIRandom.Index(b, 4), "the same seed, the same picks");
				Assert.That(pick, Is.InRange(0, 3));
			}
			Assert.AreEqual(0, AIRandom.Index(a, 1));
			Assert.AreEqual(0, AIRandom.Index(a, 0));
			Assert.IsNull(AIRandom.Pick(a, new List<BaseAIState>()));

			var c = new DeterministicRNG(99);
			var d = new DeterministicRNG(99);
			Vector3 center = new Vector3(10f, 3f, -4f);
			for (int i = 0; i < 100; i++)
			{
				Vector3 p = AIRandom.PointWithinRadius(c, center, 15f);
				Assert.AreEqual(p, AIRandom.PointWithinRadius(d, center, 15f));
				Assert.AreEqual(center.y, p.y, "on the centre's height");
				Assert.LessOrEqual(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(center.x, center.z)), 15.0001f);
			}
		}

		[Test]
		public void TheCalmPool_IsWanderPatrolReturnIdle_LeavingOutWhatTheArchetypeHasNot()
		{
			var pool = new List<BaseAIState>();
			WanderState wander = Asset<WanderState>();
			IdleState idle = Asset<IdleState>();
			AIStateTransitions.FillMovementPool(pool, wander, null, null, idle);
			CollectionAssert.AreEqual(new BaseAIState[] { wander, idle }, pool);
			PatrolState patrol = Asset<PatrolState>();
			ReturnHomeState home = Asset<ReturnHomeState>();
			AIStateTransitions.FillMovementPool(pool, wander, patrol, home, idle);
			CollectionAssert.AreEqual(new BaseAIState[] { wander, patrol, home, idle }, pool, "refilled, not appended");
		}

		// --- The ported states' decisions ----------------------------------------------------------

		[Test]
		public void Idle_WatchesCloseLookTargets_AndAPetOrCharmedNpcHolds()
		{
			Assert.IsTrue(IdleStateLogic.KeepsWatching(4.9f, 10f));
			Assert.IsTrue(IdleStateLogic.KeepsWatching(5f, 10f), "half the detection radius, inclusive");
			Assert.IsFalse(IdleStateLogic.KeepsWatching(5.1f, 10f));
			Assert.IsTrue(IdleStateLogic.HoldsAtHeel(isPet: true, charmed: false));
			Assert.IsTrue(IdleStateLogic.HoldsAtHeel(isPet: false, charmed: true));
			Assert.IsFalse(IdleStateLogic.HoldsAtHeel(isPet: false, charmed: false));
		}

		[Test]
		public void Wander_ArrivesRepicksOrPicks_ByProgress()
		{
			Assert.AreEqual(WanderStep.Arrive, WanderStateLogic.Decide(AIMovementProgress.Arrived));
			Assert.AreEqual(WanderStep.Repick, WanderStateLogic.Decide(AIMovementProgress.Stuck));
			Assert.AreEqual(WanderStep.Pick, WanderStateLogic.Decide(AIMovementProgress.Idle));
			Assert.AreEqual(WanderStep.Walk, WanderStateLogic.Decide(AIMovementProgress.Moving));
			Assert.AreEqual(WanderStep.Walk, WanderStateLogic.Decide(AIMovementProgress.Computing));
			Assert.IsTrue(WanderStateLogic.IdlesOnArrival(0.5f, 0.5f), "the chance is inclusive");
			Assert.IsFalse(WanderStateLogic.IdlesOnArrival(0.51f, 0.5f));
			Assert.IsFalse(WanderStateLogic.IdlesOnArrival(0.01f, 0f), "no chance: never pauses");
		}

		[Test]
		public void Patrol_SkipsUnreachableWaypoints_ButNotForever()
		{
			float skipped = 0f;
			Assert.AreEqual(PatrolStep.Advance, PatrolStateLogic.Step(AIMovementProgress.Stuck, ref skipped, 3));
			Assert.AreEqual(PatrolStep.Advance, PatrolStateLogic.Step(AIMovementProgress.Idle, ref skipped, 3));
			Assert.AreEqual(2f, skipped);
			Assert.AreEqual(PatrolStep.Walk, PatrolStateLogic.Step(AIMovementProgress.Moving, ref skipped, 3));
			Assert.AreEqual(2f, skipped, "walking leaves the count alone");
			Assert.AreEqual(PatrolStep.GiveUp, PatrolStateLogic.Step(AIMovementProgress.Stuck, ref skipped, 3), "the third in a row gives up");

			skipped = 2f;
			Assert.AreEqual(PatrolStep.Advance, PatrolStateLogic.Step(AIMovementProgress.Arrived, ref skipped, 3));
			Assert.AreEqual(0f, skipped, "an arrival resets the count");

			for (int i = 0; i < 20; i++)
			{
				Assert.AreEqual(PatrolStep.Advance, PatrolStateLogic.Step(AIMovementProgress.Stuck, ref skipped, 0), "0: never give up");
			}
		}

		[Test]
		public void ReturnHome_CompletesRecoversOrReissues_ByProgress()
		{
			Assert.AreEqual(ReturnHomeStep.Complete, ReturnHomeStateLogic.Decide(AIMovementProgress.Arrived));
			Assert.AreEqual(ReturnHomeStep.Recover, ReturnHomeStateLogic.Decide(AIMovementProgress.Stuck));
			Assert.AreEqual(ReturnHomeStep.Reissue, ReturnHomeStateLogic.Decide(AIMovementProgress.Idle));
			Assert.AreEqual(ReturnHomeStep.Walk, ReturnHomeStateLogic.Decide(AIMovementProgress.Moving));
		}

		[Test]
		public void Retreat_PatienceRunsOut_AndTheRollWaitsForItsMoment()
		{
			float timer = 1f;
			Assert.IsFalse(RetreatStateLogic.TickPatience(ref timer, 0.5f, 1f));
			Assert.IsTrue(RetreatStateLogic.TickPatience(ref timer, 0.5f, 1f), "at zero: out of patience");
			timer = 3f;
			Assert.IsFalse(RetreatStateLogic.TickPatience(ref timer, 100f, 0f), "no limit: never");
			Assert.AreEqual(3f, timer, "and the timer is left alone");

			Assert.AreEqual(2f, RetreatStateLogic.SecondsRetreating(6f, 8f));
			Assert.IsTrue(float.IsPositiveInfinity(RetreatStateLogic.SecondsRetreating(6f, 0f)));

			var context = new AIRetreatContext { SecondsRetreating = 2f, MinRetreatSeconds = 1.5f };
			Assert.IsTrue(RetreatStateLogic.MayRoll(context));
			context.SecondsRetreating = 1f;
			Assert.IsFalse(RetreatStateLogic.MayRoll(context), "too early to turn back");
			context.SecondsRetreating = 2f;
			context.PathBlocked = true;
			Assert.IsFalse(RetreatStateLogic.MayRoll(context), "cornered decides by itself");
			context.PathBlocked = false;
			context.CumulativeCapSpent = true;
			Assert.IsFalse(RetreatStateLogic.MayRoll(context));
			context.CumulativeCapSpent = false;
			context.OutOfPatience = true;
			Assert.IsFalse(RetreatStateLogic.MayRoll(context));

			Assert.AreEqual(new Vector3(10f, 0f, 0f), RetreatStateLogic.LegPoint(Vector3.zero, Vector3.right, 10f));
		}

		[Test]
		public void Orbit_StartsFromItsSlotOrBearing_AndAdvancesUnlessThePackSteers()
		{
			Assert.AreEqual(1.25f, OrbitStateLogic.StartAngle(true, 1.25f, new Vector3(5f, 0f, 5f)), "a pack slot wins");
			Assert.AreEqual(Mathf.Atan2(5f, -5f), OrbitStateLogic.StartAngle(false, 1.25f, new Vector3(-5f, 0f, 5f)), 1e-6f, "the bearing from the target");
			Assert.AreEqual(0f, OrbitStateLogic.StartAngle(false, 1.25f, Vector3.zero), "standing on the target");

			Assert.AreEqual(1.5f, OrbitStateLogic.NextAngle(1f, false, 9f, 2f, 0.25f), 1e-6f);
			Assert.AreEqual(9f, OrbitStateLogic.NextAngle(1f, true, 9f, 2f, 0.25f), "a pack member steers to its slot");

			float timer = 0.5f;
			Assert.IsFalse(OrbitStateLogic.TickDuration(ref timer, 0.25f, 2f));
			Assert.IsTrue(OrbitStateLogic.TickDuration(ref timer, 0.25f, 2f));
			timer = 1f;
			Assert.IsFalse(OrbitStateLogic.TickDuration(ref timer, 5f, 0f), "0 orbits until interrupted");

			Vector3 ring = OrbitStateLogic.RingOffset(Mathf.PI * 0.5f, 10f);
			Assert.AreEqual(0f, ring.x, 1e-4f);
			Assert.AreEqual(10f, ring.z, 1e-4f);
			Assert.AreEqual(0f, ring.y);
		}

		[Test]
		public void GetBehind_AimsBehindTheTarget_AndRejoinsWhenDoneOrStuckOrLate()
		{
			Assert.AreEqual(new Vector3(0f, 0f, -5f), GetBehindStateLogic.BehindPoint(Vector3.zero, Vector3.forward, 5f));
			Assert.IsTrue(GetBehindStateLogic.RejoinsOn(AIMovementProgress.Arrived));
			Assert.IsTrue(GetBehindStateLogic.RejoinsOn(AIMovementProgress.Stuck));
			Assert.IsTrue(GetBehindStateLogic.RejoinsOn(AIMovementProgress.Idle));
			Assert.IsFalse(GetBehindStateLogic.RejoinsOn(AIMovementProgress.Moving));
			Assert.IsFalse(GetBehindStateLogic.RejoinsOn(AIMovementProgress.Computing));
			float timer = 1f;
			Assert.IsTrue(GetBehindStateLogic.TickManoeuvre(ref timer, 1f, 3f));
			timer = 1f;
			Assert.IsFalse(GetBehindStateLogic.TickManoeuvre(ref timer, 1f, 0f), "0: no limit");
		}

		[Test]
		public void SeekShelter_StandsUnderCover_AndRetriesForASpot()
		{
			Assert.AreEqual(SeekShelterStep.Stand, SeekShelterStateLogic.Decide(AIMovementProgress.Arrived));
			Assert.AreEqual(SeekShelterStep.RetryAfterClear, SeekShelterStateLogic.Decide(AIMovementProgress.Stuck));
			Assert.AreEqual(SeekShelterStep.Retry, SeekShelterStateLogic.Decide(AIMovementProgress.Idle));
			Assert.AreEqual(SeekShelterStep.Walk, SeekShelterStateLogic.Decide(AIMovementProgress.Moving));

			Vector3 at = new Vector3(1f, 2f, 3f);
			Assert.AreEqual(at, SeekShelterStateLogic.Scatter(at, 0f, 0.9f, 0.1f), "no spread, no scatter");
			Vector3 scattered = SeekShelterStateLogic.Scatter(at, 2f, 1f, 0f);
			Assert.AreEqual(3f, scattered.x, 1e-5f, "a draw of 1 is the full spread one way");
			Assert.AreEqual(1f, scattered.z, 1e-5f, "a draw of 0 the full spread the other");
			Assert.AreEqual(2f, scattered.y);
		}
	}
}
