using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>A sword's physical damage is added to physical hits, once a hit, and to nothing else.</summary>
	[TestFixture]
	public class AttributeDamageTests
	{
		private readonly List<Object> made = new List<Object>();
		private DamageAttributeTemplate physical, fire;
		private StubCharacter attacker, target;

		[SetUp]
		public void SetUp()
		{
			physical = Type("AttributeDamageTestPhysical");
			fire = Type("AttributeDamageTestFire");
			var body = new GameObject("Attacker");
			made.Add(body);
			var attributes = body.AddComponent<CharacterAttributeController>();
			// One point of physical damage from the sword; no fire.
			attributes.AddAttribute(new CharacterAttribute(attributes, physical.ID, 0, 1));
			attributes.AddAttribute(new CharacterAttribute(attributes, fire.ID, 0, 0));
			attacker = new StubCharacter { ID = 1, Behaviour = attributes };
			target = new StubCharacter { ID = 2 };
		}

		[TearDown]
		public void TearDown()
		{
			physical.RemoveFromCache();
			fire.RemoveFromCache();
			foreach (Object thing in made)
			{
				Object.DestroyImmediate(thing);
			}
			made.Clear();
		}

		private DamageAttributeTemplate Type(string name)
		{
			var type = ScriptableObject.CreateInstance<DamageAttributeTemplate>();
			type.name = name;
			type.AddToCache(name);
			made.Add(type);
			return type;
		}

		[Test]
		public void ThePoint_GoesToHitsOfItsOwnType()
		{
			Assert.AreEqual(1, ApplyDamageAction.AttributeDamage(attacker, new AbilityCollisionEventData(attacker, target), physical));
			Assert.AreEqual(0, ApplyDamageAction.AttributeDamage(attacker, new AbilityCollisionEventData(attacker, target), fire));
		}

		[Test]
		public void OneHitOfTwoEffects_GetsItOnce_AndTheNextHitAgain()
		{
			var hit = new AbilityCollisionEventData(attacker, target);
			Assert.AreEqual(1, ApplyDamageAction.AttributeDamage(attacker, hit, physical));
			Assert.AreEqual(0, ApplyDamageAction.AttributeDamage(attacker, hit, physical), "Stab with Backstab crafted onto it is one blow.");
			Assert.AreEqual(1, ApplyDamageAction.AttributeDamage(attacker, new AbilityCollisionEventData(attacker, target), physical));
		}

		[Test]
		public void AReusedHit_IsANewHit()
		{
			var hit = new AbilityCollisionEventData(attacker, target);
			ApplyDamageAction.AttributeDamage(attacker, hit, physical);
			hit.Reuse(attacker, target, null, Vector3.zero, Vector3.up, null, false);
			Assert.AreEqual(1, ApplyDamageAction.AttributeDamage(attacker, hit, physical));
		}

		[Test]
		public void NobodyOrNothing_AddsNothing()
		{
			Assert.AreEqual(0, ApplyDamageAction.AttributeDamage(null, null, physical));
			Assert.AreEqual(0, ApplyDamageAction.AttributeDamage(attacker, null, null));
			Assert.AreEqual(0, ApplyDamageAction.AttributeDamage(target, null, physical), "Somebody without attributes.");
		}
	}
}
