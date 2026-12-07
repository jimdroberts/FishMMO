using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Ability objects stepped from one list: when each takes its first step, in what order, and what a step that ends or makes
	/// objects does to the rest.
	/// </summary>
	[TestFixture]
	public class AbilityObjectTickListTests
	{
		private readonly List<GameObject> made = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject go in made)
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
			made.Clear();
		}

		/// <summary>An object detached from its ability: it only counts its steps.</summary>
		private AbilityObject Make(string name)
		{
			var go = new GameObject(name);
			made.Add(go);
			AbilityObject o = go.AddComponent<AbilityObject>();
			var snapshot = (AbilityObjectSnapshot)FormatterServices.GetUninitializedObject(typeof(AbilityObjectSnapshot));
			typeof(AbilityObject).GetField("<Snapshot>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(o, snapshot);
			typeof(AbilityObject).GetField("Snapshot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.SetValue(o, snapshot);
			Assert.IsNotNull(o.Snapshot);
			return o;
		}

		[Test]
		public void AnObjectMadeDuringTheCharactersTick_TakesItsFirstStepOnTheNext()
		{
			var list = new AbilityObjectTickList(null);
			AbilityObject early = Make("early"), cast = Make("cast");
			list.Add(early, duringOnTick: false);
			list.Add(cast, duringOnTick: true);

			list.Walk();
			Assert.AreEqual(1u, early.ElapsedTicks, "made before the tick: stepped on it");
			Assert.AreEqual(0u, cast.ElapsedTicks, "made during it: not yet");
			list.Walk();
			Assert.AreEqual(2u, early.ElapsedTicks);
			Assert.AreEqual(1u, cast.ElapsedTicks);
		}

		[Test]
		public void ObjectsLeaving_AreNotSteppedAgain_AndTheRestKeepTheirPlaces()
		{
			var list = new AbilityObjectTickList(null);
			var objects = new List<AbilityObject>();
			for (int i = 0; i < 9; i++)
			{
				objects.Add(Make("o" + i));
				list.Add(objects[i], false);
			}
			list.Walk();
			list.Leave(objects[0]);
			list.Leave(objects[4]);
			list.Leave(objects[4]);
			Assert.AreEqual(7, list.Count);
			Assert.IsNull(objects[4].TickList);
			list.Walk();
			int slot = 0;
			for (int i = 0; i < 9; i++)
			{
				bool left = i == 0 || i == 4;
				Assert.AreEqual(left ? 1u : 2u, objects[i].ElapsedTicks, "object " + i);
				Assert.AreEqual(left ? -1 : slot++, objects[i].TickSlot, "places close up in order: object " + i);
			}

			// Joining again is leaving first: never stepped twice a tick.
			list.Add(objects[8], false);
			Assert.AreEqual(7, list.Count);
			list.Walk();
			Assert.AreEqual(3u, objects[8].ElapsedTicks);

			foreach (AbilityObject o in objects)
			{
				list.Leave(o);
			}
			Assert.AreEqual(0, list.Count);
			list.Walk();
			list.Add(objects[3], false);
			list.Walk();
			Assert.AreEqual(4u, objects[3].ElapsedTicks, "an emptied list is used again");
		}

		[Test]
		public void AnObjectDestroyedWithoutLeaving_IsDropped()
		{
			var list = new AbilityObjectTickList(null);
			AbilityObject gone = Make("gone"), stays = Make("stays");
			list.Add(gone, false);
			list.Add(stays, false);
			Object.DestroyImmediate(gone.gameObject);
			list.Walk();
			Assert.AreEqual(1, list.Count);
			Assert.AreEqual(1u, stays.ElapsedTicks);
		}

		/// <summary>One object's failing step is reported once the others have had theirs.</summary>
		[Test]
		public void AFailingStep_DoesNotStopTheOthers()
		{
			var list = new AbilityObjectTickList(null);
			AbilityObject before = Make("before"), fails = Make("fails"), after = Make("after");
			// A held spawn effect that is null throws as it is played.
			FieldInfo held = typeof(AbilityObject).GetField("heldSpawnEffects", BindingFlags.Instance | BindingFlags.NonPublic);
			object effects = System.Activator.CreateInstance(held.FieldType);
			System.Type element = held.FieldType.GetGenericArguments()[0];
			held.FieldType.GetMethod("Add").Invoke(effects, new[] { element.IsValueType ? System.Activator.CreateInstance(element) : null });
			held.SetValue(fails, effects);
			list.Add(before, false);
			list.Add(fails, false);
			list.Add(after, false);
			bool threw = false;
			try
			{
				list.Walk();
			}
			catch (System.InvalidOperationException ex)
			{
				threw = ex.InnerException != null;
			}
			Assert.AreEqual(1u, before.ElapsedTicks);
			Assert.AreEqual(1u, after.ElapsedTicks);
			if (fails.ElapsedTicks == 0u)
			{
				Assert.IsTrue(threw, "the clock is told");
			}
			list.Walk();
			Assert.AreEqual(2u, after.ElapsedTicks, "and the list still works");
		}
	}
}
