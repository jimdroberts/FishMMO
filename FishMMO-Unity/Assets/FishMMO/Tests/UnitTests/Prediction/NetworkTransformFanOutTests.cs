using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Observing;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The NetworkTransform frame fan-out: a transform's send only queues its update, and at the flush each connection
	/// collects the updates of the objects it observes, on the job workers. Who receives what must not depend on where it
	/// ran, the owner is skipped when the transform says so, and the send filter sees an observer's first send exactly once
	/// per object until that observer stops and starts observing again. Reached by reflection, as FishNet keeps it internal.
	/// </summary>
	public class NetworkTransformFanOutTests
	{
		private const byte FirstTransform = byte.MaxValue;
		private static readonly Type Frames = Type.GetType("FishNet.Component.Transforming.NetworkTransformFrames, FishNet.Runtime");
		private readonly List<GameObject> created = new List<GameObject>();

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject go in created)
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
			created.Clear();
		}

		/// <summary>Sends an observer an object's update only on its first send, and the owner always.</summary>
		private sealed class FirstSendOnly : IFramedObserverSendFilter
		{
			public bool ShouldSendFramed(NetworkObject networkObject, NetworkConnection connection, bool firstSend, uint tick) =>
				firstSend || connection == networkObject.Owner;
		}

		/// <summary>A throttle that depends only on its inputs, so any thread answers the same.</summary>
		private sealed class Throttle : IFramedObserverSendFilter
		{
			public bool ShouldSendFramed(NetworkObject networkObject, NetworkConnection connection, bool firstSend, uint tick) =>
				firstSend || ((tick + (uint)connection.ClientId + (uint)networkObject.ObjectId) % 3u) == 0u;
		}

		private static object Call(string name, params object[] args)
		{
			foreach (MethodInfo m in Frames.GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
			{
				if (m.Name == name && m.GetParameters().Length == args.Length)
				{
					return m.Invoke(null, args);
				}
			}
			LogAssert.Fail($"NetworkTransformFrames.{name} must exist.");
			return null;
		}

		private NetworkObject MakeObject(int objectId, NetworkConnection owner)
		{
			GameObject go = new GameObject($"FanOut{objectId}");
			created.Add(go);
			NetworkObject nob = go.AddComponent<NetworkObject>();
			SetField(nob, "<ObjectId>k__BackingField", objectId);
			if (owner != null)
			{
				SetField(nob, "_owner", owner);
			}
			return nob;
		}

		private static void SetField(object target, string fieldName, object value)
		{
			for (Type type = target.GetType(); type != null; type = type.BaseType)
			{
				FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
				if (field != null)
				{
					field.SetValue(target, value);
					return;
				}
			}
			LogAssert.Fail($"{target.GetType().Name}.{fieldName} must exist.");
		}

		private static void Observe(NetworkConnection connection, NetworkObject nob) => Call("NoteObserverAdded", connection, nob);
		private static void Unobserve(NetworkConnection connection, NetworkObject nob) => Call("NoteObserverRemoved", connection, nob);

		private static void Queue(NetworkObject nob, IFramedObserverSendFilter filter, NetworkConnection skipOwner, byte component, uint tick)
		{
			byte[] payload = { (byte)nob.ObjectId, (byte)(nob.ObjectId >> 8), component, (byte)tick };
			Call("Queue", nob, filter, skipOwner, component, new ArraySegment<byte>(payload), tick);
		}

		private static string FanOut(List<NetworkConnection> connections, bool onWorkers)
		{
			var result = (List<List<(int ObjectId, byte ComponentIndex, int Slot, byte[] Payload)>>)Call("FanOutForTests", connections, onWorkers);
			var text = new StringBuilder();
			for (int c = 0; c < connections.Count; c++)
			{
				text.Append(connections[c].ClientId).Append(':');
				foreach ((int objectId, byte component, int slot, byte[] payload) in result[c])
				{
					text.Append($" {objectId}/{component}/{slot}/{BitConverter.ToString(payload)}");
				}
				text.Append('\n');
			}
			return text.ToString();
		}

		/// <summary>
		/// Builds the same world twice (connections, objects, who observes what, owners, two transforms on some objects) and
		/// fans one tick out on the main thread, then on the workers.
		/// </summary>
		private string BuildAndFanOut(bool onWorkers, uint tick)
		{
			var connections = new List<NetworkConnection>();
			for (int c = 0; c < 40; c++)
			{
				connections.Add(new NetworkConnection { ClientId = 100 + c });
			}
			var throttle = new Throttle();
			for (int o = 0; o < 60; o++)
			{
				NetworkConnection owner = o % 4 == 0 ? connections[o % connections.Count] : null;
				NetworkObject nob = MakeObject(1000 + o * 7, owner);
				for (int c = 0; c < connections.Count; c++)
				{
					if ((c * 31 + o * 17) % 5 < 3 || connections[c] == owner)
					{
						Observe(connections[c], nob);
					}
				}
				IFramedObserverSendFilter filter = o % 3 == 0 ? null : throttle;
				NetworkConnection skip = o % 8 == 0 ? owner : null;
				Queue(nob, filter, skip, FirstTransform, tick);
				if (o % 5 == 0)
				{
					Queue(nob, filter, skip, 2, tick);
				}
			}
			return FanOut(connections, onWorkers);
		}

		[Test]
		public void TheWorkers_DecideExactlyWhatTheMainThreadDecides()
		{
			string onMain = BuildAndFanOut(onWorkers: false, tick: 41);
			TearDown();
			long workersBefore = (long)Frames.GetField("FanOutsOnWorkers").GetValue(null);
			long faultsBefore = (long)Frames.GetField("FanOutFaults").GetValue(null);
			string onWorkers = BuildAndFanOut(onWorkers: true, tick: 41);
			LogAssert.AreEqual(workersBefore + 1, (long)Frames.GetField("FanOutsOnWorkers").GetValue(null), "The second fan-out ran on the job workers.");
			LogAssert.AreEqual(faultsBefore, (long)Frames.GetField("FanOutFaults").GetValue(null), "No connection's fan-out threw.");
			LogAssert.IsTrue(onMain.Contains("/"), "Some updates went out.");
			LogAssert.AreEqual(onMain, onWorkers, "Each connection gets the same updates, in the same order, from either.");
		}

		[Test]
		public void TheOwnerIsSkipped_WhenTheTransformSaysSo_AndOtherwiseGetsItsOwnUpdate()
		{
			var owner = new NetworkConnection { ClientId = 7 };
			var other = new NetworkConnection { ClientId = 8 };
			var connections = new List<NetworkConnection> { owner, other };
			NetworkObject skipped = MakeObject(500, owner);
			NetworkObject kept = MakeObject(501, owner);
			foreach (NetworkConnection c in connections)
			{
				Observe(c, skipped);
				Observe(c, kept);
			}
			Queue(skipped, null, owner, FirstTransform, 5);
			Queue(kept, null, null, FirstTransform, 5);
			string sent = FanOut(connections, onWorkers: false);
			LogAssert.AreEqual("7: 501/255/-1/F5-01-FF-05\n8: 500/255/-1/F4-01-FF-05 501/255/-1/F5-01-FF-05\n", sent,
				"The owner misses only the update its transform excludes it from; the other observer gets both, sorted by object.");
		}

		[Test]
		public void TheFirstSend_IsOncePerObject_UntilTheObserverLeavesAndComesBack()
		{
			var owner = new NetworkConnection { ClientId = 20 };
			var watcher = new NetworkConnection { ClientId = 21 };
			var connections = new List<NetworkConnection> { owner, watcher };
			NetworkObject nob = MakeObject(600, owner);
			Observe(owner, nob);
			Observe(watcher, nob);
			var firstOnly = new FirstSendOnly();

			// Two transforms on the object: only the first one offered to the watcher is its first send.
			Queue(nob, firstOnly, null, FirstTransform, 1);
			Queue(nob, firstOnly, null, 3, 1);
			string first = FanOut(connections, onWorkers: false);
			LogAssert.AreEqual(1, Count(first, "21:"), "listed");
			LogAssert.AreEqual(1, CountUpdates(first, 21), "The watcher's first send is one update, not one per transform.");
			LogAssert.AreEqual(2, CountUpdates(first, 20), "The owner gets every update.");

			Queue(nob, firstOnly, null, FirstTransform, 2);
			string second = FanOut(connections, onWorkers: false);
			LogAssert.AreEqual(0, CountUpdates(second, 21), "A later send is not a first send.");

			Unobserve(watcher, nob);
			Observe(watcher, nob);
			Queue(nob, firstOnly, null, FirstTransform, 3);
			string again = FanOut(connections, onWorkers: false);
			LogAssert.AreEqual(1, CountUpdates(again, 21), "Observing again earns a first send again.");

			Unobserve(watcher, nob);
			Queue(nob, null, null, FirstTransform, 4);
			string gone = FanOut(connections, onWorkers: false);
			LogAssert.AreEqual(0, CountUpdates(gone, 21), "A connection that stopped observing gets nothing.");
		}

		private static int Count(string text, string part)
		{
			int count = 0;
			for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
			{
				count++;
			}
			return count;
		}

		private static int CountUpdates(string fanOut, int clientId)
		{
			foreach (string line in fanOut.Split('\n'))
			{
				if (line.StartsWith(clientId + ":", StringComparison.Ordinal))
				{
					return Count(line, "/") / 3;
				}
			}
			return 0;
		}
	}
}
