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
	/// Prey's flight as data: the leg order, the safe distance and the leg length as pure decisions; the Wildlife module's
	/// server half registering the flee variant; the shared asset holding no per-NPC scratch; and the registered logic on a
	/// real brain.
	/// </summary>
	[TestFixture]
	public class WildlifeFleeStateLogicTests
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

		[Test]
		public void AFlight_TriesStraightAwayThenTheDiagonalsThenTheSides()
		{
			Vector3 away = Vector3.forward;
			Vector3 right = Vector3.Cross(Vector3.up, away);
			Assert.AreEqual(5, WildlifeFleeStateLogic.FleeTries, "five ways out before the generic stuck recovery");
			AssertDirection(away, WildlifeFleeStateLogic.FleeDirection(away, 0), "straight away first");
			AssertDirection((away + right).normalized, WildlifeFleeStateLogic.FleeDirection(away, 1), "then one diagonal");
			AssertDirection((away - right).normalized, WildlifeFleeStateLogic.FleeDirection(away, 2), "then the other");
			AssertDirection(right, WildlifeFleeStateLogic.FleeDirection(away, 3), "then a side");
			AssertDirection(-right, WildlifeFleeStateLogic.FleeDirection(away, 4), "then the other side");
			for (int i = 0; i < WildlifeFleeStateLogic.FleeTries; i++)
			{
				Vector3 d = WildlifeFleeStateLogic.FleeDirection(away, i);
				Assert.AreEqual(1f, d.magnitude, 1e-5f, "every leg is a full leg");
				Assert.AreEqual(0f, d.y, 1e-6f, "on the ground plane");
				Assert.GreaterOrEqual(Vector3.Dot(d, away), -1e-5f, "never back toward the threats");
			}
		}

		private static void AssertDirection(Vector3 expected, Vector3 actual, string message)
		{
			Assert.Less((expected - actual).sqrMagnitude, 1e-8f, message);
		}

		[Test]
		public void ALeg_IsOverWhenItArrivesNeverStartedOrSticks()
		{
			Assert.IsTrue(WildlifeFleeStateLogic.NeedsNextLeg(AIMovementProgress.Arrived));
			Assert.IsTrue(WildlifeFleeStateLogic.NeedsNextLeg(AIMovementProgress.Idle));
			Assert.IsTrue(WildlifeFleeStateLogic.NeedsNextLeg(AIMovementProgress.Stuck));
			Assert.IsFalse(WildlifeFleeStateLogic.NeedsNextLeg(AIMovementProgress.Moving), "still running the current leg");
			Assert.IsFalse(WildlifeFleeStateLogic.NeedsNextLeg(AIMovementProgress.Computing), "its path is still being found");
		}

		[Test]
		public void WithoutASpecies_TheSafeDistanceAndLegFallBack()
		{
			Assert.AreEqual(WildlifeFleeStateLogic.MinimumDefaultSafeMetres, WildlifeFleeStateLogic.SafeMetres(null, 10f), "never under the floor");
			Assert.AreEqual(45f, WildlifeFleeStateLogic.SafeMetres(null, 30f), "half again the detection radius");
			Assert.AreEqual(WildlifeFleeStateLogic.DefaultLegMetres, WildlifeFleeStateLogic.LegMetres(null));
		}

		[Test]
		public void TheWildlifeServerModule_IsDeclared_AndRegistersTheFleeVariant()
		{
			var problems = new List<string>();
			List<GameModule> found = ModuleCatalog.Discover(new[] { typeof(WildlifeServerModule).Assembly }, problems);
			GameModule module = found.FirstOrDefault(m => m.Id == WildlifeServerModule.ModuleId);
			Assert.IsNotNull(module, "the module declares itself ([assembly: GameModule])");
			CollectionAssert.Contains(module.Dependencies.ToList(), NpcsServerModule.ModuleId, "it installs after the brain it registers with");

			Assert.IsTrue(WildlifeServerModule.RegisterStates());
			Assert.IsTrue(AIStateDispatch.TryGetHooks(AIStateKind.Attacking, (byte)AIAttackVariant.WildlifeFlee, out AIStateHooks hooks),
				"the flee variant's own hooks, ahead of the attacking kind's");
			Assert.AreEqual(WildlifeFleeStateLogic.Hooks.Update, hooks.Update);
			Assert.AreEqual(WildlifeFleeStateLogic.Hooks.Enter, hooks.Enter);
			Assert.AreEqual(WildlifeFleeStateLogic.Hooks.Exit, hooks.Exit);
			Assert.AreEqual(WildlifeFleeStateLogic.Hooks.PickTarget, hooks.PickTarget, "the nearest threat, not the attacking family's pick");
		}

		[Test]
		public void TheFleeState_ResolvesToTheAttackingKind_InEitherSlot()
		{
			WildlifeFleeState flee = ScriptableObject.CreateInstance<WildlifeFleeState>();
			created.Add(flee);
			// Slotted as a prey archetype's attacking state AND its retreat state: the kind follows the asset, not the slot.
			Assert.AreEqual(AIStateKind.Attacking, AIStateRegistry.ResolveKind(flee));
			Assert.AreEqual((byte)AIAttackVariant.WildlifeFlee, flee.StateVariant);
		}

		[Test]
		public void TheFleeAsset_HoldsNoPerNpcScratch()
		{
			/* It kept a list of threat positions on the asset, which every prey of its kind shares. The positions are now
			 * per-call scratch in the logic; the asset declares nothing that is not serialized tuning. */
			foreach (FieldInfo field in typeof(WildlifeFleeState).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
			{
				Assert.IsTrue(field.IsPublic || field.GetCustomAttribute<SerializeField>() != null,
					$"WildlifeFleeState.{field.Name} is not tuning: per-NPC data belongs in the brain's row");
			}
		}

		[Test]
		public void PreyWithNothingInRange_CalmsDown_AndLeavesTheFight()
		{
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			WildlifeServerModule.RegisterStates();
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

			WildlifeFleeState flee = ScriptableObject.CreateInstance<WildlifeFleeState>();
			created.Add(flee);
			brain.ChangeState(flee);
			Assert.AreEqual(AIStateKind.Attacking, brain.CurrentStateKind);
			Assert.AreEqual((byte)AIAttackVariant.WildlifeFlee, brain.StateData.Variant, "the row carries the variant the dispatch reads");

			// Nothing in sight and no target: whichever way it ends (calm, or an NPC that cannot run), it is out of the fight.
			AIStateDispatch.Update(brain, brain.CurrentState, brain.CurrentStateKind, brain.StateData.Variant, 0.25f);
			Assert.AreNotEqual(AIStateKind.Attacking, brain.CurrentStateKind);
			Assert.AreNotEqual(AIStateKind.None, brain.CurrentStateKind);
			Assert.IsNull(brain.Target);
		}
	}
}
