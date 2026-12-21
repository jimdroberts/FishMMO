using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using Nucleus.Connections;
using Nucleus.Transports;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>A send from an effect waits while its scene copy is being worked, keeps its place, and is dropped when nobody is left to tell.</summary>
	[TestFixture]
	public class OwnerSendsTests
	{
		private Scene scene;

		[SetUp]
		public void Open() => scene = EditorSceneManager.NewPreviewScene();

		[TearDown]
		public void Close()
		{
			SceneCopy.Forget(scene);
			EditorSceneManager.ClosePreviewScene(scene);
		}

		private static Connection Connection(uint id)
		{
			Connection connection = new Connection();
			typeof(Connection).GetProperty("Id", BindingFlags.Instance | BindingFlags.Public).SetValue(connection, id);
			typeof(Connection).GetProperty("RemoteState", BindingFlags.Instance | BindingFlags.Public).SetValue(connection, RemoteConnectionState.Connected);
			return connection;
		}

		private static void Disconnect(Connection connection)
		{
			typeof(Connection).GetProperty("RemoteState", BindingFlags.Instance | BindingFlags.Public)
				.SetValue(connection, RemoteConnectionState.Disconnected);
		}

		[Test]
		public void InAPass_ItWaitsInItsPlace([Values] CopyPassMode mode)
		{
			SceneCopy copy = SceneCopy.For(scene);
			Connection owner = Connection(7);
			var order = new List<string>();
			int waiting = -1;
			CopyPass.Run(new List<SceneCopy> { copy }, worked =>
			{
				CopyOutbox.Post(state => state.Add("before"), order);
				OwnerSends.Send(owner, new ToastBroadcast { Text = "hello" });
				CopyOutbox.Post(state => state.Add("after"), order);
				waiting = worked.Outbox.Count;
				// Nothing has touched the network yet; gone by the time it would, it is dropped without a word.
				Disconnect(owner);
			}, mode);
			Assert.AreEqual(3, waiting, "the send waited between the other two");
			CollectionAssert.AreEqual(new[] { "before", "after" }, order);
			Assert.AreEqual(0, copy.Outbox.Count);
		}

		[Test]
		public void ToNobody_IsNothing()
		{
			SceneCopy copy = SceneCopy.For(scene);
			Connection gone = Connection(8);
			Disconnect(gone);
			int waiting = -1;
			CopyPass.Run(new List<SceneCopy> { copy }, worked =>
			{
				OwnerSends.Send(null, new ToastBroadcast());
				OwnerSends.Send(new Connection(), new ToastBroadcast());
				OwnerSends.Send(gone, new ToastBroadcast());
				waiting = worked.Outbox.Count;
			}, CopyPassMode.Main);
			Assert.AreEqual(0, waiting);
			Assert.DoesNotThrow(() => OwnerSends.Send(gone, new ToastBroadcast()), "nor outside a pass");
		}
	}
}
