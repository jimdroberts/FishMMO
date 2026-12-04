using System;
using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the ordered event arrays an ability object dispatches from (<see cref="Ability.Ordered{T}"/>). Walking the
	/// sorted event maps directly allocated an enumerator stack, and a box through the interface, for every live ability
	/// object every tick and for every hit.
	/// </summary>
	[TestFixture]
	public class AbilityEventDispatchGarbageTests
	{
		[Test]
		public void Ordered_FollowsTheMapsKeyOrder()
		{
			var map = new SortedDictionary<int, string> { [30] = "c", [10] = "a", [20] = "b" };
			string[] cache = null;

			string[] ordered = Ability.Ordered(map, ref cache);

			LogAssert.AreEqual("a,b,c", string.Join(",", ordered), "ascending event ID, the order every peer dispatches in");
			LogAssert.AreSame(ordered, cache, "kept for the next read");
		}

		[Test]
		public void Ordered_RebuildsIntoANewArray_WhenTheMapChanges()
		{
			var map = new SortedDictionary<int, string> { [1] = "a", [2] = "b" };
			string[] cache = null;
			string[] before = Ability.Ordered(map, ref cache);

			map[3] = "c";
			string[] after = Ability.Ordered(map, ref cache);

			LogAssert.AreEqual("a,b,c", string.Join(",", after));
			LogAssert.AreNotEqual(before, after, "a new array, so a holder of the old one is not written under");
			LogAssert.AreEqual("a,b", string.Join(",", before), "the old array is left as it was");
		}

		[Test]
		public void Ordered_OfNothing_IsEmpty()
		{
			string[] cache = null;
			LogAssert.AreEqual(0, Ability.Ordered<string>(null, ref cache).Length);
			LogAssert.AreEqual(0, Ability.Ordered(new SortedDictionary<int, string>(), ref cache).Length);
		}

		[Test]
		public void Ordered_WarmRead_AllocatesNothing()
		{
			var map = new SortedDictionary<int, string>();
			for (int i = 0; i < 6; i++)
			{
				map[i * 7] = i.ToString();
			}
			string[] cache = null;
			AllocationAssert.Nothing(() =>
			{
				string[] events = Ability.Ordered(map, ref cache);
				for (int i = 0; i < events.Length; i++)
				{
					GC.KeepAlive(events[i]);
				}
			}, "Ability.Ordered (every live ability object's tick dispatch)");
		}
	}
}
