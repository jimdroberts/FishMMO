using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Observing;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// What an object remembers of its observer sets per connection (<see cref="ObserverPairMemory"/>): always the sets' own
	/// answer, whatever joins, leaves, changes slot or is cleared in between.
	/// </summary>
	public class ObserverPairMemoryTests
	{
		[Test]
		public void ARememberedAnswer_IsAlwaysTheSets()
		{
			var random = new Random(7);
			var memory = new ObserverPairMemory();
			var observers = new HashSet<NetworkConnection>();
			var nonTimed = new HashSet<NetworkConnection>();
			var connections = new List<NetworkConnection>();
			uint stamp = 0u;
			for (int i = 0; i < 40; i++)
			{
				connections.Add(new NetworkConnection { ClientId = i, ObserverSlot = i, ObserverSlotStamp = ++stamp });
			}

			int remembered = 0;
			for (int step = 0; step < 50000; step++)
			{
				NetworkConnection connection = connections[random.Next(connections.Count)];
				switch (random.Next(40))
				{
					case 0:
						if (observers.Add(connection)) memory.Forget(connection);
						break;
					case 1:
						if (observers.Remove(connection)) memory.Forget(connection);
						break;
					case 2:
						if (nonTimed.Add(connection)) memory.Forget(connection);
						break;
					case 3:
						if (nonTimed.Remove(connection)) memory.Forget(connection);
						break;
					case 4:
						// Two connections trade slots, as freed slots are taken again: each holding has a stamp of its own.
						NetworkConnection other = connections[random.Next(connections.Count)];
						(connection.ObserverSlot, other.ObserverSlot) = (other.ObserverSlot, connection.ObserverSlot);
						connection.ObserverSlotStamp = ++stamp;
						other.ObserverSlotStamp = ++stamp;
						break;
					case 5:
						if (random.Next(50) == 0)
						{
							observers.Clear();
							memory.Clear();
						}
						break;
				}

				if (memory.TryRead(connection, out bool added, out bool met))
				{
					remembered++;
					LogAssert.AreEqual(observers.Contains(connection), added, $"step {step}: observes");
					LogAssert.AreEqual(nonTimed.Contains(connection), met, $"step {step}: non-timed met");
				}
				else
				{
					memory.Remember(connection, observers.Contains(connection), nonTimed.Contains(connection));
				}
			}
			LogAssert.IsTrue(remembered > 25000, $"Most answers were remembered ({remembered}), or this proves nothing.");
		}

		[Test]
		public void AConnectionWithoutASlot_IsNeverRemembered()
		{
			var memory = new ObserverPairMemory();
			var connection = new NetworkConnection { ClientId = 3 };
			memory.Remember(connection, true, true);
			LogAssert.IsFalse(memory.TryRead(connection, out _, out _));
			memory.Forget(connection);
			memory.Forget(null);
		}

		[Test]
		public void SceneMembership_MovesItsVersionOnEveryChange()
		{
			var index = new SceneConnectionIndex<int, object>();
			var a = new object();
			uint version = index.Version;
			LogAssert.AreNotEqual(0u, version, "0 is an object's \"not known\"");

			void Moved(string what)
			{
				LogAssert.AreNotEqual(version, index.Version, what);
				version = index.Version;
			}

			index.Add(1, a);
			Moved("listed");
			index.Add(1, a);
			LogAssert.AreEqual(version, index.Version, "already listed: nothing changed");
			index.Add(2, a);
			Moved("listed under a second scene");
			index.Remove(1, a);
			Moved("taken off one");
			index.Remove(1, a);
			LogAssert.AreEqual(version, index.Version, "not listed: nothing changed");
			index.RemoveConnection(a);
			Moved("gone");
			index.Add(1, a);
			Moved("back");
			index.Clear();
			Moved("cleared");
		}
	}
}
