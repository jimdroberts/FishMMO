using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The modifier scaling reads an ability's events on every cast, once per scaled property. The events are kept in a
	/// sorted map so every peer walks them in the same order, but enumerating a sorted map allocates each time, which the
	/// live allocation profile showed at the cast rate. The scaling walks <see cref="Ability.OrderedAbilityEvents"/> instead:
	/// the same order, cached, rebuilt when the events change.
	/// </summary>
	[TestFixture]
	public class AbilityOrderedEventsTests
	{
		private AbilityTemplate template;
		private readonly List<AbilityEvent> events = new List<AbilityEvent>();

		[SetUp]
		public void SetUp()
		{
			template = ScriptableObject.CreateInstance<AbilityTemplate>();
			template.name = "OrderedEventsAbility";
			template.AddToCache(template.name);
		}

		[TearDown]
		public void TearDown()
		{
			foreach (AbilityEvent e in events)
			{
				e.RemoveFromCache();
				Object.DestroyImmediate(e);
			}
			events.Clear();
			template.RemoveFromCache();
			Object.DestroyImmediate(template);
		}

		private AbilityOnHitEvent NewEvent(string name)
		{
			var e = ScriptableObject.CreateInstance<AbilityOnHitEvent>();
			e.name = name;
			e.AddToCache(e.name);
			events.Add(e);
			return e;
		}

		[Test]
		public void TheOrderedEvents_AreTheMapsOwnOrder_AndFollowItsChanges()
		{
			var ability = new Ability(1, template, new List<int>());
			AbilityOnHitEvent a = NewEvent("OrderedEventsA");
			AbilityOnHitEvent b = NewEvent("OrderedEventsB");
			AbilityOnHitEvent c = NewEvent("OrderedEventsC");
			Assume.That(ability.AddEvent(c) && ability.AddEvent(a) && ability.AddEvent(b), "the test events are compatible");

			CollectionAssert.AreEqual(ability.AbilityEvents.Values.ToArray(), ability.OrderedAbilityEvents, "key order, as the map walks");

			ability.RemoveAbilityEvent(a.ID);
			CollectionAssert.AreEqual(ability.AbilityEvents.Values.ToArray(), ability.OrderedAbilityEvents, "a removal rebuilds it");
			ability.AddEvent(a);
			CollectionAssert.AreEqual(ability.AbilityEvents.Values.ToArray(), ability.OrderedAbilityEvents, "an addition rebuilds it");
		}

		[Test]
		public void ReadingTheOrderedEvents_AllocatesNothing()
		{
			var ability = new Ability(1, template, new List<int>());
			ability.AddEvent(NewEvent("OrderedEventsAllocA"));
			ability.AddEvent(NewEvent("OrderedEventsAllocB"));
			int seen = 0;
			FishMMO.UnitTests.Harness.AllocationAssert.Nothing(() =>
			{
				AbilityEvent[] ordered = ability.OrderedAbilityEvents;
				for (int i = 0; i < ordered.Length; ++i)
				{
					if (ordered[i] != null)
					{
						seen++;
					}
				}
			}, "reading an ability's ordered events");
			Assert.That(seen, Is.GreaterThan(0));
		}

		[Test]
		public void TheModifierScaling_NeverWalksTheSortedMap()
		{
			string code = File.ReadAllText("Assets/FishMMO/Modules/Abilities/Runtime/Ability/Modifiers/AbilityModifiers.cs");
			StringAssert.DoesNotContain("in ability.AbilityEvents", code, "enumerating the sorted map allocates on every cast");
			StringAssert.Contains("ability.OrderedAbilityEvents", code);
		}
	}
}
