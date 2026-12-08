using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static FishMMO.UnitTests.CopyProbes;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Ability objects of several scene copies on one list: each copy's are stepped together and in the order they were made, and
	/// nothing another copy does changes that.
	/// </summary>
	[TestFixture]
	public class AbilityObjectTickLaneTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

		/// <summary>Writes down each object as it is stepped, and does what the test gives it to do.</summary>
		private sealed class Witness : AbilityOnTickEvent
		{
			public readonly List<AbilityObject> Stepped = new List<AbilityObject>();
			public System.Action<AbilityObject> During;

			public override void Execute(EventData eventData)
			{
				AbilityObject o = ((AbilityTickEventData)eventData).AbilityObject;
				Stepped.Add(o);
				During?.Invoke(o);
			}
		}

		private readonly List<Scene> scenes = new List<Scene>();
		private Witness witness;
		private CopyProbeCharacter caster;

		[SetUp]
		public void SetUp()
		{
			for (int i = 0; i < 3; i++)
			{
				scenes.Add(EditorSceneManager.NewPreviewScene());
				SceneCopy.For(scenes[i]);
			}
			witness = ScriptableObject.CreateInstance<Witness>();
			caster = new GameObject("Caster").AddComponent<CopyProbeCharacter>();
		}

		[TearDown]
		public void TearDown()
		{
			foreach (Scene scene in scenes)
			{
				SceneCopy.Forget(scene);
				EditorSceneManager.ClosePreviewScene(scene);
			}
			scenes.Clear();
			Object.DestroyImmediate(witness);
			Object.DestroyImmediate(caster.gameObject);
		}

		private AbilityObject Make(int copy, string name)
		{
			var go = new GameObject(name);
			SceneManager.MoveGameObjectToScene(go, scenes[copy]);
			AbilityObject o = go.AddComponent<AbilityObject>();
			var snapshot = (AbilityObjectSnapshot)FormatterServices.GetUninitializedObject(typeof(AbilityObjectSnapshot));
			typeof(AbilityObjectSnapshot).GetField("OrderedOnTickEvents", Hidden).SetValue(snapshot, new AbilityOnTickEvent[] { witness });
			typeof(AbilityObject).GetField("<Snapshot>k__BackingField", Hidden)?.SetValue(o, snapshot);
			typeof(AbilityObject).GetField("Snapshot", Hidden | BindingFlags.Public)?.SetValue(o, snapshot);
			Assert.IsNotNull(o.Snapshot);
			o.Caster = caster;
			return o;
		}

		private List<string> Walk(AbilityObjectTickList list)
		{
			witness.Stepped.Clear();
			list.Walk();
			return witness.Stepped.Select(o => o.name).ToList();
		}

		[Test]
		public void EachCopyIsWalkedWhole_InTheCopiesOrder_AndItsOwnInTheOrderMade()
		{
			var list = new AbilityObjectTickList(null);
			foreach (string name in new[] { "2a", "0a", "1a", "0b", "2b", "0c", "1b" })
			{
				list.Add(Make(name[0] - '0', name), false);
			}
			Assert.AreEqual(3, list.LaneCount);
			CollectionAssert.AreEqual(new[] { "0a", "0b", "0c", "1a", "1b", "2a", "2b" }, Walk(list));
		}

		/// <summary>Two copies' objects, made, ended and stepped at random: each copy's steps are what they are without the other.</summary>
		[Test]
		public void ACopysSteps_AreTheSame_WhateverAnotherHasInFlight()
		{
			List<string> Run(bool withOther)
			{
				var random = new System.Random(5);
				var other = new System.Random(6);
				var list = new AbilityObjectTickList(null);
				var mine = new List<AbilityObject>();
				var others = new List<AbilityObject>();
				var steps = new List<string>();
				for (int tick = 0; tick < 120; tick++)
				{
					if (withOther)
					{
						for (int i = other.Next(3); i > 0; i--)
						{
							others.Add(Make(other.Next(2) * 2, "other"));
							list.Add(others[others.Count - 1], other.Next(2) == 0);
						}
						for (int i = other.Next(3); i > 0 && others.Count > 0; i--)
						{
							int at = other.Next(others.Count);
							list.Leave(others[at]);
							others.RemoveAt(at);
						}
					}
					if (random.Next(2) == 0)
					{
						mine.Add(Make(1, "m" + tick));
						list.Add(mine[mine.Count - 1], random.Next(2) == 0);
					}
					if (random.Next(3) == 0 && mine.Count > 0)
					{
						int at = random.Next(mine.Count);
						list.Leave(mine[at]);
						mine.RemoveAt(at);
					}
					steps.AddRange(Walk(list).Where(name => name[0] == 'm').Select(name => tick + " " + name));
					Assert.AreEqual(mine.Count + others.Count, list.Count);
				}
				return steps;
			}
			List<string> alone = Run(false);
			Assert.Greater(alone.Count, 200);
			CollectionAssert.AreEqual(alone, Run(true));
		}

		[Test]
		public void WhatAStepMakes_WaitsForTheNextWalk_InWhicheverCopy()
		{
			var list = new AbilityObjectTickList(null);
			AbilityObject first = Make(1, "1a"), ended = Make(1, "1b");
			list.Add(first, false);
			list.Add(ended, false);
			list.Add(Make(2, "2a"), false);
			bool done = false;
			witness.During = o =>
			{
				if (done)
				{
					return;
				}
				done = true;
				// A copy with nothing in flight until now, the copy being walked, and one still to come.
				list.Add(Make(0, "0new"), false);
				list.Add(Make(1, "1new"), false);
				list.Add(Make(2, "2new"), false);
				list.Leave(ended);
			};
			CollectionAssert.AreEqual(new[] { "1a", "2a" }, Walk(list), "made during the walk: not yet; ended during it: no more");
			CollectionAssert.AreEqual(new[] { "0new", "1a", "1new", "2a", "2new" }, Walk(list));
		}

		[Test]
		public void ACopyWithNothingLeft_GivesItsPlaceUp()
		{
			var list = new AbilityObjectTickList(null);
			AbilityObject zero = Make(0, "0a"), one = Make(1, "1a");
			list.Add(zero, false);
			list.Add(one, false);
			list.Leave(zero);
			Assert.AreEqual(1, list.LaneCount);
			// The last one of a copy ended by its own step.
			witness.During = o => list.Leave(o);
			CollectionAssert.AreEqual(new[] { "1a" }, Walk(list));
			Assert.AreEqual(0, list.LaneCount);
			Assert.AreEqual(0, list.Count);
			witness.During = null;
			list.Add(Make(2, "2a"), false);
			list.Add(Make(0, "0b"), false);
			CollectionAssert.AreEqual(new[] { "0b", "2a" }, Walk(list), "and one taken up again holds nothing of the last");
		}

		/// <summary>Steps are counted by copy, and the totals keep those of a copy that is gone.</summary>
		[Test]
		public void CountsAreKept_WhenACopyUnloads()
		{
			long before = AbilityObject.ServerObjectSteps;
			var list = new AbilityObjectTickList(null);
			AbilityObject zero = Make(0, "0a"), one = Make(1, "1a");
			foreach (AbilityObject o in new[] { zero, one })
			{
				typeof(AbilityObject).GetField("isServer", Hidden).SetValue(o, true);
				list.Add(o, false);
			}
			list.Walk();
			list.Walk();
			Assert.AreEqual(2, SceneCopy.For(scenes[0]).Part<AbilityObjectCopy>().Steps);
			Assert.AreEqual(4, AbilityObject.ServerObjectSteps - before);
			list.Leave(zero);
			SceneCopy.Forget(scenes[0]);
			Assert.AreEqual(4, AbilityObject.ServerObjectSteps - before);
		}
	}
}
