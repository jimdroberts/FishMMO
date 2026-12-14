using System.Collections.Generic;
using System.Reflection;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A brain's flat list of the abilities its NPC knows (AIController.RebuildAbilityCacheIfDirty) follows the known set
	/// itself, not only its size: one ability swapped for another is picked up.
	/// </summary>
	[TestFixture]
	public class AIAbilityCacheTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

		private readonly List<Object> objects = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object o in objects)
			{
				if (o is AbilityTemplate template)
				{
					template.RemoveFromCache();
				}
				if (o != null)
				{
					Object.DestroyImmediate(o);
				}
			}
			objects.Clear();
		}

		private AbilityTemplate MakeTemplate(string name)
		{
			AbilityTemplate template = ScriptableObject.CreateInstance<AbilityTemplate>();
			template.name = name;
			template.AddToCache(template.name);
			objects.Add(template);
			return template;
		}

		private static List<Ability> Rebuilt(AIController brain, IAbilityKnowledgeController abilities)
		{
			typeof(AIController).GetMethod("RebuildAbilityCacheIfDirty", Private).Invoke(brain, new object[] { abilities });
			return (List<Ability>)typeof(AIController).GetField("cachedAbilities", Private).GetValue(brain);
		}

		[Test]
		public void TheCache_FollowsAnAbilitySwappedForAnother_AtTheSameCount()
		{
			AbilityTemplate first = MakeTemplate("AIAbilityCache_First");
			AbilityTemplate second = MakeTemplate("AIAbilityCache_Second");

			var go = new GameObject("AIAbilityCache_NPC");
			objects.Add(go);
			AbilityController abilities = go.AddComponent<AbilityController>();
			if (abilities.KnownAbilities == null)
			{
				abilities.OnAwake();
			}
			AIController brain = go.AddComponent<AIController>();

			abilities.RegisterObservedAbility(100L, first, null);
			List<Ability> cached = Rebuilt(brain, abilities);
			Assert.That(cached.Count, Is.EqualTo(1));
			Assert.That(cached[0].Template, Is.SameAs(first));

			uint before = abilities.KnownAbilitiesVersion;
			abilities.RemoveAbility(100L);
			abilities.RegisterObservedAbility(200L, second, null);
			Assert.That(abilities.KnownAbilitiesVersion, Is.Not.EqualTo(before), "a removal and a learn move the version");
			Assert.That(abilities.KnownAbilities.Count, Is.EqualTo(1), "the count did not change");

			cached = Rebuilt(brain, abilities);
			Assert.That(cached.Count, Is.EqualTo(1));
			Assert.That(cached[0].Template, Is.SameAs(second), "the swap is seen: the brain chooses from what it knows now");
			Assert.That(cached[0].ID, Is.EqualTo(200L));

			// Nothing changed since: the same list, not rebuilt.
			Ability kept = cached[0];
			cached = Rebuilt(brain, abilities);
			Assert.That(cached[0], Is.SameAs(kept));

			// A write straight on the dictionary that changes the count is still seen.
			abilities.KnownAbilities[300L] = new Ability(300L, first, null);
			cached = Rebuilt(brain, abilities);
			Assert.That(cached.Count, Is.EqualTo(2));
		}
	}
}
