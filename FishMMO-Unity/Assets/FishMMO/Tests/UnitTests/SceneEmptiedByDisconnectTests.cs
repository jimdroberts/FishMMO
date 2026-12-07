using System.Collections.Generic;
using System.Reflection;
using FishNet.Connection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishSceneManager = FishNet.Managing.Scened.SceneManager;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A scene that unloads manually, as every world scene and instance here does, must be unloadable after its last player
	/// disconnects. FishNet kept an empty connection entry for it, which its unload reads as "still occupied".
	/// </summary>
	[TestFixture]
	public class SceneEmptiedByDisconnectTests
	{
		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

		private GameObject host;
		private FishSceneManager manager;
		private Scene scene;

		[SetUp]
		public void SetUp()
		{
			host = new GameObject("SceneEmptiedByDisconnect");
			manager = host.AddComponent<FishSceneManager>();
			scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
			((HashSet<Scene>)typeof(FishSceneManager).GetField("_manualUnloadScenes", Private).GetValue(manager)).Add(scene);
		}

		[TearDown]
		public void TearDown()
		{
			Object.DestroyImmediate(host);
		}

		private void Disconnect(NetworkConnection connection) =>
			typeof(FishSceneManager).GetMethod("ClientDisconnected", Private).Invoke(manager, new object[] { connection });

		private bool MayUnload()
		{
			List<Scene> scenes = new List<Scene> { scene };
			typeof(FishSceneManager).GetMethod("RemoveOccupiedScenes", Private).Invoke(manager, new object[] { scenes });
			return scenes.Count == 1;
		}

		[Test]
		public void LastPlayerDisconnecting_LeavesTheSceneUnloadable()
		{
			NetworkConnection first = new NetworkConnection { ClientId = 1 };
			NetworkConnection last = new NetworkConnection { ClientId = 2 };
			manager.SceneConnections[scene] = new HashSet<NetworkConnection> { first, last };

			Disconnect(first);
			LogAssert.IsFalse(MayUnload(), "one player is still in the scene");

			Disconnect(last);
			LogAssert.IsTrue(MayUnload(), "nobody is left in the scene");
			LogAssert.IsFalse(manager.SceneConnections.ContainsKey(scene), "its entry went with the last player");
		}

		[Test]
		public void APlayerOfAnotherSceneDisconnecting_LeavesTheEntryAlone()
		{
			NetworkConnection here = new NetworkConnection { ClientId = 1 };
			manager.SceneConnections[scene] = new HashSet<NetworkConnection> { here };

			Disconnect(new NetworkConnection { ClientId = 2 });

			LogAssert.IsTrue(manager.SceneConnections[scene].Contains(here), "the player in the scene stays in it");
			LogAssert.IsFalse(MayUnload(), "the scene is occupied");
		}
	}
}
