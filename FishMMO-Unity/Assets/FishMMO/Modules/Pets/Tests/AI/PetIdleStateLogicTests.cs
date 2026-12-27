using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Server;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The pets' AI states as data: the follow band, the stance sweep clock and the stuck timer as pure decisions; the Pets
	/// module's server half registering the pet idle kind and the pet attacking variant; and the registered logic running
	/// on a real brain's row.
	/// </summary>
	[TestFixture]
	public class PetIdleStateLogicTests
	{
		private const string ORC = "Assets/Prefabs/Shared/Entity/NPCs/Monsters/Orcs/an orc.prefab";
		private const string PET = "Assets/Prefabs/Shared/Entity/NPCs/Pets/a lesser fire elemental.prefab";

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

		[Test]
		public void TheFollowBand_TeleportsHoldsOrCatchesUp()
		{
			float follow = PetIdleStateLogic.FollowDistanceFor(3f, 0.5f);
			Assert.AreEqual(3f, follow);
			Assert.AreEqual(PetIdleStateLogic.FollowStep.Hold, PetIdleStateLogic.Decide(2.9f * 2.9f, 40f, follow));
			Assert.AreEqual(PetIdleStateLogic.FollowStep.Hold, PetIdleStateLogic.Decide(3f * 3f, 40f, follow), "the band's edge holds");
			Assert.AreEqual(PetIdleStateLogic.FollowStep.CatchUp, PetIdleStateLogic.Decide(3.1f * 3.1f, 40f, follow));
			Assert.AreEqual(PetIdleStateLogic.FollowStep.CatchUp, PetIdleStateLogic.Decide(40f * 40f, 40f, follow), "the leash's edge still walks");
			Assert.AreEqual(PetIdleStateLogic.FollowStep.Teleport, PetIdleStateLogic.Decide(41f * 41f, 40f, follow));
			Assert.AreEqual(PetIdleStateLogic.FollowStep.CatchUp, PetIdleStateLogic.Decide(500f * 500f, 0f, follow), "no hard leash: always walk");
		}

		[Test]
		public void APetLeftBehind_IsPastTheHardLeash_UnlessItWasToldToStay()
		{
			Assert.IsTrue(PetIdleStateLogic.IsLeftBehind(PetMovementOrder.Follow, 41f * 41f, 40f));
			Assert.IsFalse(PetIdleStateLogic.IsLeftBehind(PetMovementOrder.Follow, 40f * 40f, 40f), "the leash's edge still walks");
			Assert.IsFalse(PetIdleStateLogic.IsLeftBehind(PetMovementOrder.Follow, 0f, 40f));
			Assert.IsFalse(PetIdleStateLogic.IsLeftBehind(PetMovementOrder.Stay, 500f * 500f, 40f), "it holds its spot");
			Assert.IsFalse(PetIdleStateLogic.IsLeftBehind(PetMovementOrder.Follow, 500f * 500f, 0f), "no hard leash");
		}

		[Test]
		public void TheFollowDistances_NeverShrinkBelowTheAgent()
		{
			Assert.AreEqual(4f, PetIdleStateLogic.FollowDistanceFor(1f, 2f), "a big pet follows at its own width");
			Assert.AreEqual(2f, PetIdleStateLogic.Standoff(3f, 1f, 0.5f), "closes inside the band by the hysteresis");
			Assert.AreEqual(1.5f, PetIdleStateLogic.Standoff(3f, 2.9f, 1f), "but never into the owner");
			Assert.AreEqual(1.5f, PetIdleStateLogic.ArrivalRadius(3f, 0.5f), "a teleport lands beside the owner");
			Assert.AreEqual(4f, PetIdleStateLogic.ArrivalRadius(3f, 2f));
		}

		[Test]
		public void TheStanceSweep_RunsOnItsOwnClock()
		{
			float clock = 0f;
			Assert.IsTrue(PetIdleStateLogic.SweepDue(ref clock, 0.125f, 1f), "a fresh clock sweeps at once");
			Assert.AreEqual(1f, clock, "and re-arms at the rate");
			Assert.IsFalse(PetIdleStateLogic.SweepDue(ref clock, 0.5f, 1f));
			Assert.AreEqual(0.5f, clock, 1e-6f);
			Assert.IsTrue(PetIdleStateLogic.SweepDue(ref clock, 0.5f, 1f), "due when it runs out");
		}

		[Test]
		public void TheStuckTimer_CountsFailuresStucksAndPartialPaths_AndClearsOnProgress()
		{
			float stuck = PetIdleStateLogic.AdvanceStuck(1f, true, AIMovementProgress.Moving, false, 0.25f, out bool recover);
			Assert.AreEqual(1.25f, stuck, "a failed request counts");
			Assert.IsFalse(recover, "with nothing to walk out of");

			stuck = PetIdleStateLogic.AdvanceStuck(1f, false, AIMovementProgress.Stuck, false, 0.25f, out recover);
			Assert.AreEqual(1.25f, stuck);
			Assert.IsTrue(recover, "a stuck agent tries to walk out first");

			stuck = PetIdleStateLogic.AdvanceStuck(1f, false, AIMovementProgress.Moving, true, 0.25f, out recover);
			Assert.AreEqual(1.25f, stuck, "a partial path is stuck from the outset");
			Assert.IsTrue(recover);

			Assert.AreEqual(1f, PetIdleStateLogic.AdvanceStuck(1f, false, AIMovementProgress.Computing, false, 0.25f, out recover), "a path in the works changes nothing");
			Assert.AreEqual(0f, PetIdleStateLogic.AdvanceStuck(1f, false, AIMovementProgress.Moving, false, 0.25f, out recover), "progress clears it");

			Assert.IsTrue(PetIdleStateLogic.StuckTeleports(4f, 4f));
			Assert.IsFalse(PetIdleStateLogic.StuckTeleports(3.9f, 4f));
			Assert.IsFalse(PetIdleStateLogic.StuckTeleports(100f, 0f), "0 disables the soft leash");
		}

		[Test]
		public void ThePetsServerModule_IsDeclared_AndRegistersThePetStates()
		{
			var problems = new List<string>();
			List<GameModule> found = ModuleCatalog.Discover(new[] { typeof(PetsServerModule).Assembly }, problems);
			GameModule module = found.FirstOrDefault(m => m.Id == PetsServerModule.ModuleId);
			Assert.IsNotNull(module, "the module declares itself ([assembly: GameModule])");
			CollectionAssert.Contains(module.Dependencies.ToList(), NpcsServerModule.ModuleId, "it installs after the brain it registers with");

			Assert.IsTrue(PetsServerModule.RegisterStates());
			Assert.IsTrue(AIStateDispatch.IsPorted(AIStateKind.PetIdle), "the pet idle kind runs its static logic, not the adapter");
			Assert.IsTrue(AIStateDispatch.TryGetHooks(AIStateKind.PetIdle, 0, out AIStateHooks idle));
			Assert.AreEqual(PetIdleStateLogic.Hooks.Update, idle.Update, "the registered update is the pet idle logic");
			Assert.IsTrue(AIStateDispatch.TryGetHooks(AIStateKind.Attacking, (byte)AIAttackVariant.PetAttacking, out AIStateHooks attacking));
			Assert.AreEqual(PetAttackingState.Hooks.Update, attacking.Update, "the pet attacking variant runs the attacking family's own logic");
			Assert.AreEqual(PetAttackingState.Hooks.PickTarget, attacking.PickTarget, "and its own target pick, with no virtual call");
			Assert.IsTrue(PetsServerModule.RegisterStates(), "registering again replaces");
		}

		[Test]
		public void ThePetStates_ResolveToTheirKindAndVariant()
		{
			PetIdleState idle = ScriptableObject.CreateInstance<PetIdleState>();
			PetAttackingState attacking = ScriptableObject.CreateInstance<PetAttackingState>();
			created.Add(idle);
			created.Add(attacking);
			Assert.AreEqual(AIStateKind.PetIdle, AIStateRegistry.ResolveKind(idle));
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(attacking));
			Assert.AreEqual((byte)AIAttackVariant.PetAttacking, attacking.StateVariant);
		}

		[Test]
		public void ThePetStateAssets_HoldNoPerPetState()
		{
			/* One asset is shared by every pet that uses it, so a field on it is one value for all of them. Everything per
			 * pet is in the brain's row; the assets declare only their serialized tuning. */
			foreach (System.Type type in new[] { typeof(PetIdleState), typeof(PetAttackingState) })
			{
				foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				{
					Assert.IsTrue(field.IsPublic || field.GetCustomAttribute<SerializeField>() != null,
						$"{type.Name}.{field.Name} is not tuning: per-pet data belongs in the brain's row");
				}
			}
		}

		[Test]
		public void ThePetIdleLogic_RunsOnABrainsRow_AndAPlainNpcDriftsOff()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			PetsServerModule.RegisterStates();
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogueYaml.CataloguePath));
			Assert.IsNotNull(catalogue);
			catalogue.Invalidate();
			AIBrainHost host = new AIBrainHost(null, catalogue);
			Assert.IsTrue(host.AttachScheduler(new FishMMO.Core.World(), new ViewerFeed(8), null, 16));

			GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(ORC)));
			created.Add(instance);
			NPC npc = instance.GetComponent<NPC>();
			BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.GameObject), flags).SetValue(npc, instance);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.Transform), flags).SetValue(npc, instance.transform);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.NetworkObject), flags).SetValue(npc, instance.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>());
			AIController brain = host.Prepare(npc, Vector3.zero);
			Assert.IsNotNull(brain);
			host.FlushPendingRows();

			PetIdleState follow = ScriptableObject.CreateInstance<PetIdleState>();
			created.Add(follow);
			brain.SubStateTimer = 2f;
			brain.PetStuckTimer = 5f;
			brain.ChangeState(follow);

			Assert.AreEqual(AIStateKind.PetIdle, brain.CurrentStateKind);
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out int row));
			Assert.AreEqual(0f, table.Cell<BrainTimers>(row).SubState, "entering clears the sweep clock in the row");
			Assert.AreEqual(0f, table.Cell<BrainTimers>(row).PetStuck, "and the wedge timer");

			// No companion behind it: it behaves like a plain idle state and drifts into a calm movement state.
			AIStateDispatch.Update(brain, brain.CurrentState, brain.CurrentStateKind, brain.StateData.Variant, 0.25f);
			Assert.AreNotEqual(AIStateKind.PetIdle, brain.CurrentStateKind);
			Assert.AreNotEqual(AIStateKind.None, brain.CurrentStateKind);
		}

		/// <summary>
		/// Following is the pet's own think, so a pet asleep because its owner had left it far behind never came back to them.
		/// </summary>
		[Test]
		public void APet_IsNeverPutToSleep_HoweverFarItsOwnerIs()
		{
			Assert.AreEqual(AILodTier.Nearby, AIController.ClampCompanionTier(true, AILodTier.Dormant));
			Assert.AreEqual(AILodTier.Nearby, AIController.ClampCompanionTier(true, AILodTier.Far));
			Assert.AreEqual(AILodTier.Active, AIController.ClampCompanionTier(true, AILodTier.Active));
			Assert.AreEqual(AILodTier.Dormant, AIController.ClampCompanionTier(false, AILodTier.Dormant), "anyone else sleeps as before");

			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			AIBrainCatalogue catalogue = AssetDatabase.LoadAssetAtPath<AIBrainCatalogue>(ProjectFiles.Path(BrainCatalogueYaml.CataloguePath));
			catalogue.Invalidate();
			AIBrainHost host = new AIBrainHost(null, catalogue);
			Assert.IsTrue(host.AttachScheduler(new FishMMO.Core.World(), new ViewerFeed(8), null, 16));

			const float farAway = 5000f * 5000f;
			Assert.AreEqual(BrainTier.Nearby, BrainSchedule.Resolve(BandsOf(host, PET), true, farAway), "the pet's row keeps thinking");
			Assert.AreEqual(BrainTier.Dormant, BrainSchedule.Resolve(BandsOf(host, ORC), true, farAway), "an orc's sleeps");
		}

		private BrainLodBands BandsOf(AIBrainHost host, string prefab)
		{
			GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectFiles.Path(prefab)));
			created.Add(instance);
			NPC npc = instance.GetComponent<NPC>();
			BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.GameObject), flags).SetValue(npc, instance);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.Transform), flags).SetValue(npc, instance.transform);
			typeof(BaseCharacter).GetProperty(nameof(BaseCharacter.NetworkObject), flags).SetValue(npc, instance.GetComponent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>());
			AIController brain = host.Prepare(npc, Vector3.zero);
			Assert.IsNotNull(brain, prefab);
			host.FlushPendingRows();
			Assert.IsTrue(host.TryGetRow(brain.BrainIndex, out Table table, out int row), prefab);
			return table.Cell<BrainLodBands>(row);
		}
	}
}
