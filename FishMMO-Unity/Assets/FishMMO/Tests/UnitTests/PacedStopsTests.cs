using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using FishNet.Transporting;
using FishNet.Transporting.WebTransport.Server;
using WebTransportTransport = FishNet.Transporting.WebTransport.WebTransport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Connections that close in numbers are told to the server a few milliseconds' worth at a time: in one frame, every player
	/// still connected waited for the saves and despawns of all the others.
	/// </summary>
	[TestFixture]
	public class PacedStopsTests
	{
		private GameObject host;
		private WebTransportTransport transport;
		private List<int> raised;
		private double clock;
		private double cost;

		[SetUp]
		public void SetUp()
		{
			host = new GameObject("transport");
			transport = host.AddComponent<WebTransportTransport>();
			raised = new List<int>();
			clock = 1000d;
			cost = 1d;
			transport.OnRemoteConnectionState += args =>
			{
				Assert.AreEqual(RemoteConnectionState.Stopped, args.ConnectionState);
				Assert.AreEqual(7, args.TransportIndex);
				raised.Add(args.ConnectionId);
				clock += cost;
			};
		}

		[TearDown]
		public void TearDown() => UnityEngine.Object.DestroyImmediate(host);

		private PacedStops Waiting(int count)
		{
			var stops = new PacedStops(() => clock);
			for (int i = 0; i < count; ++i)
			{
				stops.Add(i, 7);
			}
			return stops;
		}

		[Test]
		public void APass_StopsAtTheBudget_AndTheRestFollowInOrder()
		{
			PacedStops stops = Waiting(10);
			stops.Raise(transport);
			Assert.AreEqual((int)PacedStops.BudgetMilliseconds, raised.Count);

			int passes = 1;
			while (stops.Count > 0)
			{
				int before = raised.Count;
				stops.Raise(transport);
				Assert.LessOrEqual(raised.Count - before, (int)PacedStops.BudgetMilliseconds);
				passes++;
			}
			Assert.AreEqual(4, passes);
			CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, raised, "each once, in the order they closed");
		}

		[Test]
		public void AStopDearerThanTheBudget_IsStillRaised()
		{
			cost = 50d;
			PacedStops stops = Waiting(2);
			stops.Raise(transport);
			Assert.AreEqual(1, raised.Count);
			stops.Raise(transport);
			Assert.AreEqual(2, raised.Count);
			stops.Raise(transport);
			Assert.AreEqual(2, raised.Count, "nothing left");
		}

		[Test]
		public void AShutdown_RaisesThemAll()
		{
			cost = 50d;
			PacedStops stops = Waiting(20);
			stops.RaiseAll(transport);
			Assert.AreEqual(20, raised.Count);
			Assert.AreEqual(0, stops.Count);
		}

		[Test]
		public void AHandlerThatThrows_LosesNeitherTheNextConnectionNorComesAgain()
		{
			bool thrown = false;
			transport.OnRemoteConnectionState += args =>
			{
				if (args.ConnectionId == 0)
				{
					thrown = true;
					throw new InvalidOperationException("handler");
				}
			};
			LogAssert.Expect(LogType.Exception, new Regex("handler"));
			PacedStops stops = Waiting(2);
			stops.RaiseAll(transport);
			Assert.IsTrue(thrown);
			CollectionAssert.AreEqual(new[] { 0, 1 }, raised);
		}

		/// <summary>
		/// The real transport: a disconnect that arrives while the incoming queue is full still reaches the server. It used to be
		/// thrown away, and the player stayed in the world.
		/// </summary>
		[Test]
		public void TheServerSocket_KeepsADisconnect_WhenItsQueueIsFull()
		{
			const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
			Type type = typeof(ServerSocket);
			transport.Initialize(null, 7);
			var socket = new ServerSocket();
			type.GetMethod("Initialize", Any).Invoke(socket, new object[] { transport, 1024, "", "" });
			((Dictionary<ulong, int>)type.GetField("idMapFromNative", Any).GetValue(socket)).Add(42UL, 5);
			type.GetField("incomingEventCount", Any).SetValue(socket, (long)(int)type.GetField("MaxIncomingEvents", Any).GetRawConstantValue());

			type.GetMethod("HandleNativeDisconnect", Any).Invoke(socket, new object[] { IntPtr.Zero, 42UL, 0 });
			Assert.AreEqual(0, raised.Count, "not on the thread that heard of it");
			socket.Dispose();
			CollectionAssert.AreEqual(new[] { 5 }, raised);
		}
	}
}
