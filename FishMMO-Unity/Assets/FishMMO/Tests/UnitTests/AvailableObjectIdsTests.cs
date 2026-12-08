using System;
using System.Collections.Generic;
using FishNet.Managing.Server;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>The network object ids free to use behave as the plain queue they replaced: first in, first out, each at most once.</summary>
	public class AvailableObjectIdsTests
	{
		[Test]
		public void AnyOrderOfChanges_MatchesAQueueThatIsSearched()
		{
			var random = new Random(11);
			var ids = new AvailableObjectIds();
			var queue = new Queue<int>();
			for (int step = 0; step < 50000; step++)
			{
				if (random.Next(5) < 2)
				{
					bool expected = queue.TryDequeue(out int next);
					Assert.AreEqual(expected, ids.TryDequeue(out int id));
					Assert.AreEqual(next, id);
				}
				else
				{
					// Some lie outside what an id can be: they are still kept once.
					int id = random.Next(-20, 400) + (random.Next(50) == 0 ? ushort.MaxValue : 0);
					bool expected = !queue.Contains(id);
					if (expected)
					{
						queue.Enqueue(id);
					}
					Assert.AreEqual(expected, ids.TryEnqueue(id));
				}
				Assert.AreEqual(queue.Count, ids.Count);
			}
		}

		[Test]
		public void Cleared_EveryIdCanBeAddedAgain()
		{
			var ids = new AvailableObjectIds();
			Assert.IsTrue(ids.TryEnqueue(5));
			Assert.IsFalse(ids.TryEnqueue(5));
			ids.Clear();
			Assert.AreEqual(0, ids.Count);
			Assert.IsFalse(ids.TryDequeue(out _));
			Assert.IsTrue(ids.TryEnqueue(5));
		}
	}
}
