using FishMMO.Server.Implementation;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>The per-frame shortcuts of the server's systems: the remembered data containers and the queue that knows it is empty.</summary>
	public class KeptContainersTests
	{
		private sealed class Queue : MainThreadQueueData
		{
		}

		[Test]
		public void AContainer_IsFound_ReplacedAndForgotten_WithTheRegistry()
		{
			var registry = new RuntimeDataContainerRegistry();
			Assert.IsFalse(KeptContainers.TryGet(registry, out Queue found), "nothing is registered yet");

			var first = new Queue();
			registry.Register(first);
			Assert.IsTrue(KeptContainers.TryGet(registry, out found), "a miss is not remembered");
			Assert.AreSame(first, found);
			Assert.IsTrue(KeptContainers.TryGet(registry, out found));
			Assert.AreSame(first, found, "the remembered one");

			registry.Unregister(first);
			Assert.IsFalse(KeptContainers.TryGet(registry, out found), "gone from the registry, gone from here");
			var second = new Queue();
			registry.Register(second);
			Assert.IsTrue(KeptContainers.TryGet(registry, out found));
			Assert.AreSame(second, found);
		}

		[Test]
		public void AnotherRegistry_NeverGetsTheFirstOnesContainer()
		{
			var one = new RuntimeDataContainerRegistry();
			var two = new RuntimeDataContainerRegistry();
			var ofOne = new Queue();
			var ofTwo = new Queue();
			one.Register(ofOne);
			two.Register(ofTwo);
			Assert.IsTrue(KeptContainers.TryGet(one, out Queue found));
			Assert.AreSame(ofOne, found);
			Assert.IsTrue(KeptContainers.TryGet(two, out found));
			Assert.AreSame(ofTwo, found);
			Assert.IsFalse(KeptContainers.TryGet(null, out found));
			Assert.IsNull(found);
		}

		[Test]
		public void AQueue_SaysWhetherAnythingWaits()
		{
			var queue = new Queue();
			int ran = 0;
			Assert.IsFalse(queue.HasPending);
			queue.TryEnqueue(() => ran++);
			queue.TryEnqueue(() => queue.TryEnqueue(() => ran++));
			Assert.IsTrue(queue.HasPending);
			queue.Drain(1);
			Assert.IsTrue(queue.HasPending, "one of two is left");
			queue.Drain(1);
			Assert.AreEqual(1, ran);
			Assert.IsTrue(queue.HasPending, "an action that queues another leaves it for the next drain");
			queue.Drain();
			Assert.AreEqual(2, ran);
			Assert.IsFalse(queue.HasPending);
			queue.TryEnqueue(() => ran++);
			queue.Clear();
			Assert.IsFalse(queue.HasPending);
		}
	}
}
