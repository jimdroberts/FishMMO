using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A hit on a character the caster may not harm, from an ability whose OnHit chain only harms, spends none of the
	/// object's hit count (<see cref="AbilityObject.HitIsSpared"/>): a guard's one-hit punch that overlaps a fellow guard and
	/// the player still reaches the player.
	/// </summary>
	[TestFixture]
	public class AbilityHitSparedTests
	{
		/// <summary>Refuses one defender, allows everybody else.</summary>
		private sealed class SparesOneRelation : IHarmRelation
		{
			public long SparedId;

			public int Order => int.MinValue;
			public HarmJudgement Judge(ICharacter attacker, ICharacter defender) =>
				defender.ID == SparedId ? HarmJudgement.Refuse : HarmJudgement.Allow;
			public void OnAllowed(ICharacter attacker, ICharacter defender) { }
			public void OnRefusedAttack(ICharacter attacker, ICharacter defender, long castKey, IHarmRelation refusedBy) { }
		}

		private readonly List<AbilityOnHitEvent> events = new List<AbilityOnHitEvent>();
		private List<IHarmRelation> installed;

		[SetUp]
		public void SetUp()
		{
			installed = new List<IHarmRelation>(HarmRule.Relations);
			foreach (IHarmRelation shipped in installed)
			{
				HarmRule.Uninstall(shipped.GetType());
			}
			HarmRule.Install(new SparesOneRelation { SparedId = 2 });
		}

		[TearDown]
		public void TearDown()
		{
			HarmRule.Uninstall(typeof(SparesOneRelation));
			foreach (IHarmRelation shipped in installed)
			{
				HarmRule.Install(shipped);
			}
			foreach (AbilityOnHitEvent hitEvent in events)
			{
				Object.DestroyImmediate(hitEvent);
			}
			events.Clear();
		}

		private AbilityOnHitEvent Event(params BaseAction[] met)
		{
			AbilityOnHitEvent hitEvent = ScriptableObject.CreateInstance<AbilityOnHitEvent>();
			hitEvent.OnConditionsMetActions = new List<BaseAction>(met);
			hitEvent.OnConditionsNotMetActions = new List<BaseAction>();
			events.Add(hitEvent);
			return hitEvent;
		}

		[Test]
		public void APunch_DamageOnly_OnlyHarms()
		{
			LogAssert.IsTrue(AbilityObject.ChainOnlyHarms(new[] { Event(new ApplyDamageAction()) }),
				"A chain of one damage action does nothing to a character the harm rule spares.");
		}

		[Test]
		public void DamageWithAnImpactEffect_OnlyHarms()
		{
			LogAssert.IsTrue(AbilityObject.ChainOnlyHarms(new[] { Event(new ApplyDamageAction(), new PlayFXAction()) }),
				"An effect that is only drawn does not make the hit matter to a friend.");
		}

		[Test]
		public void AHeal_DoesNotOnlyHarm()
		{
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(new[] { Event(new ApplyDamageAction()), Event(new ApplyHealAction()) }),
				"A heal anywhere in the chain does something to a friend, so the hit is spent as before.");
		}

		[Test]
		public void AnActionAimedElsewhere_DoesNotOnlyHarm()
		{
			var splash = new ApplyDamageAction { TargetSelector = new AreaTargetSelector() };
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(new[] { Event(splash) }),
				"Damage aimed by its own selector lands round the friend, not on them.");

			AbilityOnHitEvent aimedEvent = Event(new ApplyDamageAction());
			aimedEvent.TargetSelector = new AreaTargetSelector();
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(new[] { aimedEvent }),
				"The same goes for a selector on the event.");
		}

		[Test]
		public void TheStruckCharactersOwnSelector_IsTheSameAsNone()
		{
			var damage = new ApplyDamageAction { TargetSelector = new EventTargetSelector() };
			var impact = new PlayFXAction { TargetSelector = new EventTargetSelector() };
			AbilityOnHitEvent hitEvent = Event(damage, impact);
			hitEvent.TargetSelector = new EventTargetSelector();
			LogAssert.IsTrue(AbilityObject.ChainOnlyHarms(new[] { hitEvent }),
				"Crossbow Shot Impact's shape: damage and an impact aimed at the character struck, which is no selector at all.");
		}

		[Test]
		public void KnockbackTauntAndInterrupt_OnlyHarm()
		{
			LogAssert.IsTrue(AbilityObject.ChainOnlyHarms(new[] { Event(new ApplyDamageAction(), new KnockbackHitAction(), new InterruptAction()) }),
				"Each refuses a target the harm rule protects, so none does anything to a friend.");
		}

		/// <summary>The shipped hit events this rule was written for are the ones it covers.</summary>
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Physical Damage/Basic Physical Damage.asset", true)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Physical Damage/Orc Slam Damage.asset", true)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Projectile/Crossbow Shot Impact.asset", true)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Area/Area Knockback Event.asset", true)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Heal/Lesser Heal Impact.asset", false)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Over Time/Burn.asset", true)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Area/Area Minor Armor Event.asset", false)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Dispel/Dispel Magic Cleanse.asset", false)]
		[TestCase("Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Projectile/Chain Lightning Strike.asset", false)]
		public void ShippedHitEvents(string path, bool onlyHarms)
		{
#if UNITY_EDITOR
			AbilityOnHitEvent shipped = UnityEditor.AssetDatabase.LoadAssetAtPath<AbilityOnHitEvent>(path);
			LogAssert.IsTrue(shipped != null, $"{path} is not an OnHit event any more.");
			LogAssert.AreEqual(onlyHarms, AbilityObject.ChainOnlyHarms(new[] { shipped }), path);
#endif
		}

		/// <summary>
		/// A selector's own targets: Chain Lightning's hops feed damage and an arc, so friends are left out before the hop
		/// count, although the strike as a whole is not a miss on a friend (the chain may go on from there).
		/// </summary>
		[Test]
		public void AChainsHops_SelectForHarmOnly()
		{
#if UNITY_EDITOR
			const string path = "Assets/FishMMO/Modules/Abilities/Templates/Events/Hit/Projectile/Chain Lightning Strike.asset";
			AbilityOnHitEvent chain = UnityEditor.AssetDatabase.LoadAssetAtPath<AbilityOnHitEvent>(path);
			LogAssert.IsTrue(chain != null, $"{path} is not an OnHit event any more.");
			LogAssert.IsTrue(TriggerExecution.ActionsOnlyHarm(chain.OnConditionsMetActions, chain.OnConditionsNotMetActions),
				"Damage and an effect: the hops leave friends out before the cap.");
#endif
			LogAssert.IsFalse(TriggerExecution.ActionsOnlyHarm(new List<BaseAction> { new ApplyHealAction() }, null),
				"A heal's selection is left as it was.");
			LogAssert.IsFalse(TriggerExecution.ActionsOnlyHarm(
				new List<BaseAction> { new ApplyDamageAction { TargetSelector = new AreaTargetSelector() } }, null),
				"An action that re-selects from the target it is given may still reach an enemy round a friend.");
			LogAssert.IsTrue(TriggerExecution.ActionsOnlyHarm(
				new List<BaseAction> { new ApplyDamageAction { TargetSelector = new EventTargetSelector() } }, new List<BaseAction> { new PlayFXAction() }),
				"Aimed at the given target, in either branch.");
			LogAssert.IsFalse(TriggerExecution.ActionsOnlyHarm(null, null), "Nothing that harms is not a harmful list.");
		}

		[Test]
		public void AnUnknownAction_DoesNotOnlyHarm()
		{
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(new[] { Event(new ApplyDamageAction(), new AbilityHitCountAction()) }),
				"An action that is neither harm nor picture is assumed to matter.");
		}

		[Test]
		public void NoChain_OrOnlyPictures_DoesNotOnlyHarm()
		{
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(null), "No chain.");
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(new AbilityOnHitEvent[0]), "An empty chain.");
			LogAssert.IsFalse(AbilityObject.ChainOnlyHarms(new[] { Event(new PlayFXAction()) }),
				"A chain that harms nothing is not a harmful one.");
		}

		[Test]
		public void AFriend_IsSpared_AndTheEnemy_IsNot()
		{
			var guard = new StubCharacter { ID = 1 };
			var fellowGuard = new StubCharacter { ID = 2 };
			var player = new StubCharacter { ID = 3 };

			LogAssert.IsTrue(AbilityObject.HitIsSpared(guard, fellowGuard, chainOnlyHarms: true),
				"The fellow guard in the punch box spends none of the punch's one hit.");
			LogAssert.IsFalse(AbilityObject.HitIsSpared(guard, player, chainOnlyHarms: true),
				"The player the punch was aimed at is a real hit.");
			LogAssert.IsFalse(AbilityObject.HitIsSpared(guard, fellowGuard, chainOnlyHarms: false),
				"A chain that may do something to a friend spends the hit on them as before.");
			LogAssert.IsFalse(AbilityObject.HitIsSpared(guard, null, chainOnlyHarms: true),
				"Scenery is not a character the harm rule can spare.");
			LogAssert.IsFalse(AbilityObject.HitIsSpared(null, fellowGuard, chainOnlyHarms: true),
				"An object with no caster spends its hits as before.");
		}
	}
}
