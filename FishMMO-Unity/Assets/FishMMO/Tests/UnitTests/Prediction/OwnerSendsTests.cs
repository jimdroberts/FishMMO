using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishNet.Connection;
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

		private static NetworkConnection Connection(int id)
		{
			return new NetworkConnection { ClientId = id };
		}

		private static void Disconnect(NetworkConnection connection)
		{
			typeof(NetworkConnection).GetProperty(nameof(NetworkConnection.Disconnecting), BindingFlags.Instance | BindingFlags.Public)
				.GetSetMethod(true).Invoke(connection, new object[] { true });
		}

		[Test]
		public void InAPass_ItWaitsInItsPlace([Values] CopyPassMode mode)
		{
			SceneCopy copy = SceneCopy.For(scene);
			NetworkConnection owner = Connection(7);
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
			NetworkConnection gone = Connection(8);
			Disconnect(gone);
			int waiting = -1;
			CopyPass.Run(new List<SceneCopy> { copy }, worked =>
			{
				OwnerSends.Send(null, new ToastBroadcast());
				OwnerSends.Send(new NetworkConnection(), new ToastBroadcast());
				OwnerSends.Send(gone, new ToastBroadcast());
				waiting = worked.Outbox.Count;
			}, CopyPassMode.Main);
			Assert.AreEqual(0, waiting);
			Assert.DoesNotThrow(() => OwnerSends.Send(gone, new ToastBroadcast()), "nor outside a pass");
		}
	}
}
