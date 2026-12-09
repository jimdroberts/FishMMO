using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using FishNet.Transporting;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests.Staff
{
	/// <summary>
	/// The connected load harness (<c>/admin simulate &lt;count&gt; ... connected</c>): real FishNet connections on an
	/// in-process transport, each owning a player character driven by input queued as if read from its client.
	/// </summary>
	[TestFixture]
	public class ConnectedSimulationTests
	{
		private const string StaffServer = "Assets/FishMMO/Modules/Staff/Server/";
		private GameObject host;
		private LoadHarnessTransport transport;
		private List<RemoteConnectionStateArgs> raised;

		[SetUp]
		public void SetUp()
		{
			host = new GameObject("harness transport");
			transport = host.AddComponent<LoadHarnessTransport>();
			transport.Initialize(null, 3);
			raised = new List<RemoteConnectionStateArgs>();
			transport.OnRemoteConnectionState += raised.Add;
		}

		[TearDown]
		public void TearDown() => UnityEngine.Object.DestroyImmediate(host);

		[Test]
		public void Connect_RaisesAStartedConnection_OnItsMultipassIndex_AtOnce()
		{
			int first = transport.Connect();
			int second = transport.Connect();
			Assert.AreNotEqual(first, second);
			Assert.AreEqual(2, raised.Count, "raised inside Connect: the caller is handed FishNet's connection straight away");
			Assert.AreEqual(RemoteConnectionState.Started, raised[0].ConnectionState);
			Assert.AreEqual(3, raised[0].TransportIndex);
			Assert.AreEqual(first, raised[0].ConnectionId);
			Assert.AreEqual(RemoteConnectionState.Started, transport.GetConnectionState(second));
			Assert.AreEqual(2, transport.Count);
		}

		[Test]
		public void Sends_AreCountedAndDropped_OnlyForOpenConnections()
		{
			int id = transport.Connect();
			transport.SendToClient((byte)Channel.Reliable, new ArraySegment<byte>(new byte[300]), id);
			transport.SendToClient((byte)Channel.Unreliable, new ArraySegment<byte>(new byte[700], 0, 120), id);
			transport.SendToClient((byte)Channel.Unreliable, new ArraySegment<byte>(new byte[50]), id + 99);
			Assert.AreEqual(420, transport.BytesSent);
			Assert.AreEqual(2, transport.SegmentsSent);
		}

		/// <summary>FishNet kicks from inside its loops over the connections: a stop is raised on the next incoming pass.</summary>
		[Test]
		public void Stops_AreRaisedOnTheNextIncomingPass_Once()
		{
			int a = transport.Connect();
			int b = transport.Connect();
			raised.Clear();

			Assert.IsTrue(transport.StopConnection(a, true));
			Assert.AreEqual(0, raised.Count, "not inside the call");
			Assert.AreEqual(RemoteConnectionState.Stopped, transport.GetConnectionState(a));
			transport.SendToClient(0, new ArraySegment<byte>(new byte[10]), a);
			Assert.AreEqual(0, transport.BytesSent, "a closed connection is written nothing");

			transport.IterateIncoming(false);
			Assert.AreEqual(0, raised.Count, "the client side has no connections");
			transport.IterateIncoming(true);
			Assert.AreEqual(1, raised.Count);
			Assert.AreEqual(RemoteConnectionState.Stopped, raised[0].ConnectionState);
			Assert.AreEqual(a, raised[0].ConnectionId);
			transport.IterateIncoming(true);
			Assert.AreEqual(1, raised.Count, "once");

			transport.Shutdown();
			transport.IterateIncoming(true);
			Assert.AreEqual(2, raised.Count);
			Assert.AreEqual(b, raised[1].ConnectionId);
			Assert.AreEqual(0, transport.Count);
		}

		[Test]
		public void TheConnectedWord_IsParsed_AndNamedInTheReport()
		{
			Assert.IsTrue(StaffSystem.TryParseSimulationOptions("2500 300 connected".Split(' '), out int seconds, out StaffSystem.SimulatedSettings settings, out string problem), problem);
			Assert.AreEqual(300, seconds);
			Assert.IsTrue(settings.Connected);
			StringAssert.Contains("connected players", settings.Describe());
			Assert.IsTrue(StaffSystem.TryParseSimulationOptions("50".Split(' '), out _, out StaffSystem.SimulatedSettings plain, out _));
			Assert.IsFalse(plain.Connected, "off by default: walking NPC players");
		}

		/// <summary>
		/// The injector finds the generated replicate queue by type, so the character must have one of each (FishNet's code
		/// generation adds them to the replicate's behaviour); before the object is initialized it hands back no injector.
		/// </summary>
		[Test]
		public void TheCharacter_HasTheGeneratedReplicateQueue_TheInjectorFinds()
		{
			FieldInfo[] fields = typeof(CharacterPredictionController).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
			Assert.IsTrue(Array.Exists(fields, f => f.Name.StartsWith("_replicatesQueue___", StringComparison.Ordinal)), "generated replicate queue");
			Assert.IsTrue(Array.Exists(fields, f => f.Name.StartsWith("_replicatesHistory___", StringComparison.Ordinal)), "generated replicate history");

			var go = new GameObject("uninitialized character");
			try
			{
				CharacterPredictionController prediction = go.AddComponent<CharacterPredictionController>();
				Assert.IsNull(prediction.CreateReplicateInjector<CharacterReplicateData>(), "not initialized: no queue yet, no injector");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void TheInjector_GoesThroughEveryCheckOfARead_Replicate()
		{
			string prediction = File.ReadAllText("Assets/Plugins/FishNet/Runtime/Object/NetworkBehaviour/NetworkBehaviour.Prediction.cs");
			StringAssert.Contains("public ReplicateInjector<T> CreateReplicateInjector<T>()", prediction);
			int harness = prediction.IndexOf("internal void HarnessEnqueueReplicate<T>", StringComparison.Ordinal);
			Assert.That(harness, Is.GreaterThan(0));
			StringAssert.Contains("Replicate_EnqueueReceivedReplicate(datas, queue, history);", prediction.Substring(harness, 600),
				"the read path's own enqueue: order, the tick guard, the queue cap");

			string multipass = File.ReadAllText("Assets/Plugins/FishNet/Runtime/Transporting/Transports/Multipass/Multipass.cs");
			StringAssert.Contains("public int AddTransport(Transport transport)", multipass);
		}

		/// <summary>
		/// Harness characters must never reach the database: a negative id, and never in the online character maps the
		/// periodic save, the lease refresh and the session tokens read.
		/// </summary>
		[Test]
		public void HarnessCharacters_StayOutOfTheCharacterMaps()
		{
			string harness = File.ReadAllText(StaffServer + "StaffSystem.ConnectedSimulation.cs");
			StringAssert.Contains("private const long HarnessCharacterIdBase = -1_000_000_000L;", harness);
			StringAssert.Contains("character.ID = HarnessCharacterIdBase - number;", harness);
			StringAssert.DoesNotContain("CharactersByID", harness);
			StringAssert.DoesNotContain("ConnectionCharacters", harness);
			StringAssert.DoesNotContain("SessionToken", harness);
			StringAssert.DoesNotContain("OnSpawnCharacter", harness);
			Assert.Less(harness.IndexOf("networkManager.ServerManager.Spawn(instance, connection, scene);", StringComparison.Ordinal),
				harness.IndexOf("prediction.CreateReplicateInjector<CharacterReplicateData>()", StringComparison.Ordinal),
				"the injector is made after the spawn, when FishNet has made the queue");
		}

		[Test]
		public void APlayerThatWalksIntoAGate_WalksOn()
		{
			string harness = File.ReadAllText(StaffServer + "StaffSystem.ConnectedSimulation.cs");
			int tick = harness.IndexOf("private void Harness_OnPreTick()", StringComparison.Ordinal);
			int release = harness.IndexOf("player.Character.TeleporterName = string.Empty;", tick, StringComparison.Ordinal);
			Assert.Greater(release, tick);
			Assert.Less(release, harness.IndexOf("player.Input.Enqueue(data, inputTick);", tick, StringComparison.Ordinal), "before its input for the tick");
		}

		[Test]
		public void APlayerItsInputNoLongerMoves_CountsAsStopped()
		{
			Assert.IsFalse(StaffSystem.IsStopped(1000u, 1003u), "the few ticks its queue holds");
			Assert.IsFalse(StaffSystem.IsStopped(1003u, 1000u));
			Assert.IsTrue(StaffSystem.IsStopped(1000u, 1100u));
			Assert.IsTrue(StaffSystem.IsStopped(KCCPlayer.NoTickAimOrigin, 1000u), "never stepped");
		}

		[Test]
		public void TheSimulateRun_SpawnsAndReleasesConnectedPlayers()
		{
			string simulation = File.ReadAllText(StaffServer + "StaffSystem.AdminCommands.Simulation.cs");
			StringAssert.Contains("? SpawnConnectedPlayer(batch.NetworkManager, target, batch.Origin, batch.Settings, number, batch.Run)", simulation);
			StringAssert.Contains("SendConnectedPlayersOff(run);", simulation, "a run's connected players go with it");
			StringAssert.Contains("int removed = ReleaseConnectedPlayers();", simulation, "simclear and shutdown remove them all");
			StringAssert.Contains("DescribeHarnessTraffic(run, seconds)", simulation, "the report says what was written to them");
		}
	}
}
