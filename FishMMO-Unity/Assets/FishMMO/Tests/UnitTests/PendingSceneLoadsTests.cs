using System;
using System.Reflection;
using FishNet.Connection;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// FishNet's record of who has been told to load what and has not answered: a client that leaves first is in none of it
	/// afterwards. It used to stay for good, with every buffer its connection had.
	/// </summary>
	[TestFixture]
	public class PendingSceneLoadsTests
	{
		private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
		private static readonly Type Pending = typeof(FishNet.Managing.Scened.SceneManager.PendingClientSceneLoads);

		private static int Held(object pending) => (int)Pending.GetProperty("ClientsHeld", Members).GetValue(pending);

		private static void Call(object pending, string method, NetworkConnection connection) =>
			Pending.GetMethod(method, Members).Invoke(pending, new object[] { connection });

		/// <summary>FishNet keeps a scene's handle as a plain number; no scene is looked up here.</summary>
		private const int AScene = 7;

		[Test]
		public void AClientThatLeavesBeforeItAnswers_IsInNoTable()
		{
			var pending = new FishNet.Managing.Scened.SceneManager.PendingClientSceneLoads();
			var leaving = new NetworkConnection() { ClientId = 1 };
			var staying = new NetworkConnection() { ClientId = 2 };
			foreach (NetworkConnection connection in new[] { leaving, staying })
			{
				pending.AddClientToDefaultLoad(connection);
				pending.AddClientToScene(connection, AScene);
			}
			Assert.AreEqual(6, Held(pending), "each of two in all three tables");

			Call(pending, "ForgetClient", leaving);
			Assert.AreEqual(3, Held(pending));
			Assert.IsFalse(pending.RemoveClientFromDefaultLoad(leaving));
			Assert.IsTrue(pending.RemoveClientFromDefaultLoad(staying), "the other still owes its answer");
		}

		[Test]
		public void AClientTakenOutOfItsScenes_LeavesNoEmptyEntry()
		{
			var pending = new FishNet.Managing.Scened.SceneManager.PendingClientSceneLoads();
			var connection = new NetworkConnection() { ClientId = 1 };
			pending.AddClientToScene(connection, AScene);
			Call(pending, "RemoveClientFromAllScenes", connection);
			Assert.AreEqual(0, Held(pending));
		}

		[Test]
		public void ADisconnect_ForgetsTheClient()
		{
			string source = System.IO.File.ReadAllText("Assets/Plugins/FishNet/Runtime/Managing/Scened/SceneManager.cs");
			int handler = source.IndexOf("private void ClientDisconnected(NetworkConnection conn)", StringComparison.Ordinal);
			Assert.Greater(handler, 0);
			int forget = source.IndexOf("_pendingClientSceneLoads.ForgetClient(conn);", handler, StringComparison.Ordinal);
			Assert.Greater(forget, 0);
			Assert.Less(forget, source.IndexOf("#endregion", handler, StringComparison.Ordinal));
		}
	}
}
