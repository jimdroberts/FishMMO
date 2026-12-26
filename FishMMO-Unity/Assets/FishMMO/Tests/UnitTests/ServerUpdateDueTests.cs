using FishMMO.Server.Implementation;
using NUnit.Framework;
using GameServer = FishMMO.Server.Implementation.Server;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server updates its systems once a network tick, not once a frame, and at once when an action waits for the main
	/// thread: what a system asked the database for is answered no later for the frames passed over.
	/// </summary>
	[TestFixture]
	public class ServerUpdateDueTests
	{
		private sealed class Queue : MainThreadQueueData
		{
		}

		[Test]
		public void AFrameWithNoTickAndNothingQueued_IsPassedOver()
		{
			Assert.IsFalse(GameServer.IsUpdateDue(ticked: false, frames: 1, queued: false));
			Assert.IsTrue(GameServer.IsUpdateDue(ticked: true, frames: 1, queued: false));
			Assert.IsTrue(GameServer.IsUpdateDue(ticked: false, frames: 1, queued: true));
		}

		/// <summary>Before the network has started, or if its clock stops, the systems are still updated.</summary>
		[Test]
		public void AStoppedClock_HoldsUpNothing()
		{
			int frames = 1;
			while (!GameServer.IsUpdateDue(ticked: false, frames: frames, queued: false))
			{
				frames++;
				Assert.Less(frames, 10, "never updated");
			}
		}

		[Test]
		public void TheSumOverAllQueues_FollowsEachQueue()
		{
			int before = MainThreadQueueData.PendingInAll;
			var first = new Queue();
			var second = new Queue();
			first.InitializeOnce();
			second.InitializeOnce();

			first.TryEnqueue(() => { });
			first.TryEnqueue(() => { });
			second.TryEnqueue(() => { });
			Assert.AreEqual(before + 3, MainThreadQueueData.PendingInAll);
			Assert.IsTrue(MainThreadQueueData.AnyPending);

			first.Drain(1);
			Assert.AreEqual(before + 2, MainThreadQueueData.PendingInAll, "one of the first queue's two ran");
			first.Drain();
			second.Clear();
			Assert.AreEqual(before, MainThreadQueueData.PendingInAll);
		}
	}
}
