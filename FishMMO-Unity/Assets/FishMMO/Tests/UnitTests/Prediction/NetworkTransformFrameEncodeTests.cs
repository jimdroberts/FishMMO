using System;
using System.Collections.Generic;
using System.Reflection;
using FishNet.Connection;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// NetworkTransform frames encoded on the job workers (NetworkTransformFrames.EncodeOnWorkers): every connection's frame
	/// messages must be the bytes the main thread writes for the same entries, frame for frame, whichever thread encoded them.
	/// Reached by reflection, as FishNet keeps it internal.
	/// </summary>
	public class NetworkTransformFrameEncodeTests
	{
		private const byte FirstTransform = byte.MaxValue;
		private static readonly Type Frames = Type.GetType("FishNet.Component.Transforming.NetworkTransformFrames, FishNet.Runtime");

		private static MethodInfo Method(string name, Type firstParameter = null)
		{
			foreach (MethodInfo m in Frames.GetMethods(BindingFlags.Static | BindingFlags.NonPublic))
			{
				if (m.Name == name && (firstParameter == null || m.GetParameters()[0].ParameterType == firstParameter))
				{
					return m;
				}
			}
			LogAssert.Fail($"NetworkTransformFrames.{name} must exist.");
			return null;
		}

		/// <summary>The main thread's encoding of one connection's updates (sorted as the flush sorts them).</summary>
		private static List<byte[]> EncodeOnMain(List<(int ObjectId, byte ComponentIndex, int Slot, byte[] Payload)> updates) =>
			(List<byte[]>)Method("EncodeForTests", typeof(IList<(int, byte, int, byte[])>)).Invoke(null, new object[] { updates });

		/// <summary>Random updates for one connection: slotted and by object id, other components, payloads up to a frame's limit.</summary>
		private static List<(int ObjectId, byte ComponentIndex, int Slot, byte[] Payload)> RandomUpdates(Random random, int count)
		{
			var updates = new List<(int, byte, int, byte[])>(count);
			var usedSlots = new HashSet<int>();
			var usedIds = new HashSet<(int, byte)>();
			while (updates.Count < count)
			{
				int kind = random.Next(3);
				byte[] payload = new byte[1 + random.Next(random.Next(10) == 0 ? 128 : 12)];
				random.NextBytes(payload);
				if (kind == 0)
				{
					int slot = random.Next(4000);
					if (usedSlots.Add(slot))
					{
						updates.Add((10000 + slot, FirstTransform, slot, payload));
					}
					continue;
				}
				int objectId = random.Next(1 << (random.Next(2) == 0 ? 8 : 24));
				byte component = kind == 1 ? FirstTransform : (byte)random.Next(8);
				if (usedIds.Add((objectId, component)))
				{
					updates.Add((objectId, component, -1, payload));
				}
			}
			return updates;
		}

		private static string Describe(List<byte[]> frames)
		{
			var parts = new List<string>(frames.Count);
			foreach (byte[] frame in frames)
			{
				parts.Add(BitConverter.ToString(frame));
			}
			return string.Join(" | ", parts);
		}

		/// <summary>
		/// Encoded on the workers and on the main thread by the same encoder, each connection's frames are the main thread's
		/// frames for its entries: small updates, updates that fill several frames, slotted and by id, and a connection with one.
		/// </summary>
		[TestCase(1, false)]
		[TestCase(1, true)]
		[TestCase(7, true)]
		[TestCase(23, false)]
		public void EncodedOnWorkers_IsWhatTheMainThreadWrites(int seed, bool onWorkers)
		{
			var random = new Random(seed);
			var connections = new List<NetworkConnection>();
			var perConnection = new List<List<(int, byte, int, byte[])>>();
			int[] sizes = { 1, 0, 3, 40, 160, 400, 17, 2 };
			for (int c = 0; c < sizes.Length; c++)
			{
				var connection = new NetworkConnection { ClientId = 300 + c };
				List<(int, byte, int, byte[])> updates = RandomUpdates(random, sizes[c]);
				foreach ((int objectId, byte component, int slot, byte[] payload) in updates)
				{
					Method("AddEntryForTests").Invoke(null, new object[] { connection, objectId, component, slot, payload });
				}
				connections.Add(connection);
				perConnection.Add(updates);
			}

			var encoded = (List<List<byte[]>>)Method("EncodeOnWorkersForTests").Invoke(null, new object[] { connections, onWorkers });
			Method("ClearPayloadsForTests").Invoke(null, null);

			for (int c = 0; c < connections.Count; c++)
			{
				List<byte[]> expected = perConnection[c].Count == 0 ? new List<byte[]>() : EncodeOnMain(perConnection[c]);
				LogAssert.AreEqual(Describe(expected), Describe(encoded[c]), $"Connection {c} ({sizes[c]} updates) gets the same frames.");
			}
			LogAssert.IsTrue(encoded[4].Count > 1, "The large connection's updates fill more than one frame.");
		}
	}
}
