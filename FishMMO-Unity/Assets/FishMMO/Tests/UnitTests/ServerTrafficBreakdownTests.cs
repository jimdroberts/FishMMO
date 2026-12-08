using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Server.Implementation;
using FishNet.Connection;
using FishNet.Transporting;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>The traffic counts are exact however the connections and kinds of message are interleaved.</summary>
	[TestFixture]
	public class ServerTrafficBreakdownTests
	{
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

		private static NetworkConnection Connection(int id)
		{
			var connection = new NetworkConnection();
			FieldInfo field = typeof(NetworkConnection).GetField("ClientId", Hidden);
			if (field != null)
			{
				field.SetValue(connection, id);
			}
			else
			{
				typeof(NetworkConnection).GetProperty("ClientId", Hidden).SetValue(connection, id);
			}
			return connection;
		}

		private static object Breakdown() =>
			typeof(ServerTrafficBreakdown).GetConstructors(Hidden)[0].Invoke(new object[] { null, null, 0f });

		/// <summary>(connection, broadcast key) to (bytes, messages, reliable bytes), as the report reads them.</summary>
		private static Dictionary<(NetworkConnection, ushort), (long, long, long)> Counts(object breakdown)
		{
			var counts = new Dictionary<(NetworkConnection, ushort), (long, long, long)>();
			var byConnection = (IDictionary)typeof(ServerTrafficBreakdown).GetField("byConnection", Hidden).GetValue(breakdown);
			foreach (DictionaryEntry connection in byConnection)
			{
				var tallies = (IDictionary)connection.Value.GetType().GetField("ByCategory", Hidden).GetValue(connection.Value);
				foreach (DictionaryEntry tally in tallies)
				{
					long Read(string name) => (long)tally.Value.GetType().GetField(name, Hidden).GetValue(tally.Value);
					ushort key = (ushort)tally.Key.GetType().GetField("BroadcastKey", Hidden).GetValue(tally.Key);
					counts[((NetworkConnection)connection.Key, key)] = (Read("Bytes"), Read("Messages"), Read("ReliableBytes"));
				}
			}
			return counts;
		}

		[Test]
		public void EveryMessage_IsCountedUnderItsConnectionAndKind()
		{
			object breakdown = Breakdown();
			MethodInfo queued = typeof(ServerTrafficBreakdown).GetMethod("OnMessageQueued", Hidden);
			// Ids past the first index size, and two connections that were given the same id one after the other.
			var connections = new[] { Connection(0), Connection(1), Connection(700), Connection(1), Connection(1 << 20) };
			var expected = new Dictionary<(NetworkConnection, ushort), (long, long, long)>();
			var random = new Random(5);
			for (int i = 0; i < 6000; i++)
			{
				NetworkConnection connection = connections[random.Next(connections.Length)];
				// More kinds than the quick slots, so they are shared and taken back again and again.
				ushort key = (ushort)(random.Next(90) * 37);
				bool reliable = random.Next(3) == 0;
				var data = new byte[4 + random.Next(60)];
				data[0] = (byte)((ushort)PacketId.Broadcast & 0xFF);
				data[1] = (byte)((ushort)PacketId.Broadcast >> 8);
				data[2] = (byte)(key & 0xFF);
				data[3] = (byte)(key >> 8);
				queued.Invoke(breakdown, new object[] { (byte)(reliable ? Channel.Reliable : Channel.Unreliable), new ArraySegment<byte>(data), connection });
				expected.TryGetValue((connection, key), out (long bytes, long messages, long reliableBytes) sum);
				expected[(connection, key)] = (sum.bytes + data.Length, sum.messages + 1, sum.reliableBytes + (reliable ? data.Length : 0));
			}
			CollectionAssert.AreEquivalent(expected, Counts(breakdown));

			typeof(ServerTrafficBreakdown).GetMethod("ClearCounts", Hidden).Invoke(breakdown, null);
			queued.Invoke(breakdown, new object[] { (byte)Channel.Reliable, new ArraySegment<byte>(new byte[] { (byte)PacketId.Broadcast, 0, 9, 0 }), connections[1] });
			CollectionAssert.AreEquivalent(new Dictionary<(NetworkConnection, ushort), (long, long, long)> { [(connections[1], 9)] = (4, 1, 4) }, Counts(breakdown),
				"a new window starts from nothing");
		}

		[Test]
		public void AReport_ListsAFewConnections_AndCountsThemAll()
		{
			object breakdown = Breakdown();
			MethodInfo queued = typeof(ServerTrafficBreakdown).GetMethod("OnMessageQueued", Hidden);
			const int connections = ServerTrafficBreakdown.MaximumListedConnections + 5;
			for (int i = 0; i < connections; i++)
			{
				queued.Invoke(breakdown, new object[] { (byte)Channel.Reliable, new ArraySegment<byte>(new byte[] { (byte)PacketId.Broadcast, 0, 9, 0 }), Connection(i) });
			}
			string report = (string)typeof(ServerTrafficBreakdown).GetMethod("BuildReport", Hidden).Invoke(breakdown, new object[] { 1.0 });
			StringAssert.Contains("(5 more connections, counted in the totals)", report);
			StringAssert.Contains($"ALL {connections} connections:", report);
		}
	}
}
