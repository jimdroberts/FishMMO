using System;
using System.IO;
using FishMMO.Server.Implementation;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// FishNet's ShareIds sends every client a message on every other client's join and leave, and the joiner the whole
	/// list: quadratic in players. Clients now learn the owners they need from the objects they are sent (a client-side
	/// cache of remote connections, FishNet edit), so the servers can turn it off by configuration.
	/// </summary>
	[TestFixture]
	public class SharedConnectionIdsTests
	{
		private const string FishNetRuntime = "Assets/Plugins/FishNet/Runtime/";

		[TestCase("false", true, false)]
		[TestCase(" False ", true, false)]
		[TestCase("true", false, true)]
		[TestCase(null, true, true)]
		[TestCase("", false, false)]
		[TestCase("off", true, true)]
		public void TheCfgSwitch_FallsBackToTheScene(string value, bool sceneDefault, bool expected)
		{
			Assert.AreEqual(expected, FishNetNetworkWrapper.ShareConnectionIds(value, sceneDefault));
		}

		[Test]
		public void TheSwitch_IsAppliedBeforeTheServerStarts()
		{
			string wrapper = File.ReadAllText("Assets/FishMMO/Server/Implementation/FishNetNetworkWrapper.cs");
			int set = wrapper.IndexOf("NetworkManager.ServerManager.SetShareIds(ShareConnectionIds(config.GetString(\"ShareConnectionIds\", null)", StringComparison.Ordinal);
			int start = wrapper.IndexOf("NetworkManager.ServerManager.StartConnection();", StringComparison.Ordinal);
			Assert.That(set, Is.GreaterThan(0));
			Assert.That(start, Is.GreaterThan(set), "set before the first connection can join");
		}

		/// <summary>
		/// With ShareIds off FishNet left another client's objects with an empty owner on this client, and a state-forwarded
		/// character read its owner's replicate tick from it. The spawn now names a cached connection for the owner.
		/// </summary>
		[Test]
		public void ASpawnedObjectsUnknownOwner_IsLearnedFromTheSpawn()
		{
			string caching = File.ReadAllText(FishNetRuntime + "Managing/Client/Object/ObjectCaching.cs");
			StringAssert.Contains("owner = _networkManager.ClientManager.GetRemoteConnection(ownerId);", caching);
			StringAssert.DoesNotContain("owner = NetworkManager.EmptyConnection;", caching, "no empty owner for an unknown id");
		}

		/// <summary>A connection read on a client made a new server-side connection (send buffers, ping) every time.</summary>
		[Test]
		public void AClientConnectionRead_UsesTheCache_NotANewServerConnection()
		{
			string reader = File.ReadAllText(FishNetRuntime + "Serializing/Reader.cs");
			int method = reader.IndexOf("public NetworkConnection ReadNetworkConnection()", StringComparison.Ordinal);
			string body = reader.Substring(method, reader.IndexOf("public ", method + 40, StringComparison.Ordinal) - method);
			StringAssert.Contains("return NetworkManager.ClientManager.GetRemoteConnection(value);", body);
			int clientPart = body.IndexOf("FISHMMO EDIT: client only.", StringComparison.Ordinal);
			Assert.That(clientPart, Is.GreaterThan(0));
			StringAssert.DoesNotContain("new(NetworkManager, value, -1, true)", body.Substring(clientPart));
		}

		[Test]
		public void CachedOwners_AreSweptAtATicksEnd_AndClearedWhenTheClientStops()
		{
			string client = File.ReadAllText(FishNetRuntime + "Managing/Client/ClientManager.cs");
			StringAssert.Contains("NetworkManager.TimeManager.OnPostTick += SweepRemoteOwners;", client, "never mid spawn batch");
			StringAssert.Contains("foreach (NetworkObject nob in Objects.Spawned.Values)", client, "kept while a spawned object references it");
			StringAssert.Contains("ClearRemoteOwners(); // FISHMMO EDIT: cached owners go with the session.", client);
			StringAssert.Contains("Clients[args.Id] = TakeSharedConnection(args.Id);", client, "a shared id adopts the cached instance");
			StringAssert.Contains("Clients[id] = TakeSharedConnection(id);", client);
		}

		[Test]
		public void TheServerSetter_Exists()
		{
			string server = File.ReadAllText(FishNetRuntime + "Managing/Server/ServerManager.cs");
			StringAssert.Contains("public void SetShareIds(bool value) => _shareIds = value;", server);
		}
	}
}
