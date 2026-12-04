using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The character's lifecycle calls reach every registered behaviour exactly once, however many registry interfaces it has.
	/// </summary>
	/// <remarks>
	/// They used to walk the interface-to-behaviour map, which lists a behaviour once per registry interface: the ability
	/// controller (three interfaces) was started three times per spawn, rebuilding the ability UI each time, and a part with
	/// no registry interface (the Gate spell's owner part) was never started at all, so its broadcast handlers never existed.
	/// </remarks>
	[TestFixture]
	public class CharacterBehaviourLifecycleTests
	{
		public interface ILifecycleProbeA : ICharacterBehaviour { }
		public interface ILifecycleProbeB : ICharacterBehaviour { }
		public interface ILifecycleProbeC : ILifecycleProbeA { }

		private class Counting : ICharacterBehaviour
		{
			public int Starts;
			public int Stops;
			public ICharacter Character => null;
			public bool Initialized => true;
			public void InitializeOnce(ICharacter character) { }
			public virtual void OnStartCharacter() => ++Starts;
			public virtual void OnStopCharacter() => ++Stops;
		}

		/// <summary>No registry interface of its own.</summary>
		private class NoInterface : Counting { }

		/// <summary>One registry interface.</summary>
		private class OneInterface : Counting, ILifecycleProbeB { }

		/// <summary>Three registry interfaces (C, and A through C), like the ability controller.</summary>
		private class ThreeInterfaces : Counting, ILifecycleProbeC, ILifecycleProbeB { }

		private class Throws : Counting, ILifecycleProbeA
		{
			public override void OnStartCharacter() => throw new System.InvalidOperationException("probe");
		}

		private GameObject host;
		private PlayerCharacter character;

		[SetUp]
		public void SetUp()
		{
			// A PlayerCharacter stood up by hand logs FishNet edit-mode noise for its RequireComponents (see CharacterBehaviourSlotTests).
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
			host = new GameObject("LifecycleProbeCharacter");
			host.SetActive(false);
			character = host.AddComponent<PlayerCharacter>();
		}

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
		}

		[Test]
		public void EveryBehaviourStartsAndStopsOnce()
		{
			var none = new NoInterface();
			var one = new OneInterface();
			var three = new ThreeInterfaces();
			character.RegisterCharacterBehaviour(none);
			character.RegisterCharacterBehaviour(one);
			character.RegisterCharacterBehaviour(three);

			character.StartCharacterBehaviours();
			LogAssert.AreEqual(1, none.Starts, "a behaviour with no registry interface starts");
			LogAssert.AreEqual(1, one.Starts, "a behaviour with one interface starts once");
			LogAssert.AreEqual(1, three.Starts, "a behaviour with three interfaces starts once, not three times");

			character.StopCharacterBehaviours();
			LogAssert.AreEqual(1, none.Stops, "and stops once");
			LogAssert.AreEqual(1, one.Stops, "and stops once");
			LogAssert.AreEqual(1, three.Stops, "and stops once");
		}

		[Test]
		public void RegisteringTwiceStillStartsOnce()
		{
			var three = new ThreeInterfaces();
			character.RegisterCharacterBehaviour(three);
			character.RegisterCharacterBehaviour(three);

			character.StartCharacterBehaviours();
			LogAssert.AreEqual(1, three.Starts, "a repeated registration is one behaviour");
		}

		[Test]
		public void AnUnregisteredBehaviourIsNotStarted()
		{
			var one = new OneInterface();
			var none = new NoInterface();
			character.RegisterCharacterBehaviour(one);
			character.RegisterCharacterBehaviour(none);
			character.UnregisterCharacterBehaviour(one);
			character.UnregisterCharacterBehaviour(none);

			character.StartCharacterBehaviours();
			LogAssert.AreEqual(0, one.Starts, "unregistering removes it from the lifecycle calls");
			LogAssert.AreEqual(0, none.Starts, "including one with no registry interface");
		}

		[Test]
		public void OneThatThrowsDoesNotStopTheRest()
		{
			var first = new OneInterface();
			var throws = new Throws();
			var last = new NoInterface();
			character.RegisterCharacterBehaviour(first);
			character.RegisterCharacterBehaviour(throws);
			character.RegisterCharacterBehaviour(last);

			character.StartCharacterBehaviours();
			LogAssert.AreEqual(1, first.Starts, "the one before starts");
			LogAssert.AreEqual(1, last.Starts, "and so does the one after the throw");
		}

		[Test]
		public void LookupsAreUnchanged()
		{
			var three = new ThreeInterfaces();
			character.RegisterCharacterBehaviour(three);
			LogAssert.IsTrue(ReferenceEquals(character.Get<ILifecycleProbeA>(), three), "found under an inherited interface");
			LogAssert.IsTrue(ReferenceEquals(character.Get<ILifecycleProbeB>(), three), "and a direct one");
			LogAssert.IsTrue(ReferenceEquals(character.Get<ILifecycleProbeC>(), three), "and its own");
		}
	}
}
