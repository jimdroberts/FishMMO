using System;
using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SortedDictionaryMirror{TKey, TValue}"/>: the dictionary's entries in key order, re-read only when the key
	/// set changed, and walked without allocating (a SortedDictionary's own enumerator allocates a Stack every time).
	/// </summary>
	[TestFixture]
	public class SortedDictionaryMirrorTests
	{
		private static void AssertMirrors(SortedDictionary<int, string> source, SortedDictionaryMirror<int, string> mirror)
		{
			List<string> values = mirror.Sync(source);
			var expectedKeys = new List<int>(source.Keys);
			var expectedValues = new List<string>(source.Values);
			CollectionAssert.AreEqual(expectedKeys, mirror.Keys);
			CollectionAssert.AreEqual(expectedValues, values);
		}

		[Test]
		public void FollowsAddsRemovesAndValueChanges_InKeyOrder()
		{
			var source = new SortedDictionary<int, string> { { 5, "e" }, { 1, "a" }, { 3, "c" } };
			var mirror = new SortedDictionaryMirror<int, string>();
			AssertMirrors(source, mirror);

			source[3] = "C";
			AssertMirrors(source, mirror);
			LogAssert.AreEqual(1, mirror.Rebuilds, "a changed value is re-read by lookup, not by enumerating again");

			source.Remove(1);
			source.Add(2, "b");
			AssertMirrors(source, mirror);
			LogAssert.AreEqual(2, mirror.Rebuilds, "a swapped key (same count) is noticed");

			source.Clear();
			AssertMirrors(source, mirror);
			source.Add(9, "i");
			AssertMirrors(source, mirror);
		}

		[Test]
		public void AnUnchangedSet_SyncsWithoutAllocating()
		{
			var source = new SortedDictionary<int, string>();
			for (int i = 0; i < 16; i++)
			{
				source[i * 7 % 31] = "v" + i;
			}
			var mirror = new SortedDictionaryMirror<int, string>();
			mirror.Sync(source);
			long before = GC.GetAllocatedBytesForCurrentThread();
			int total = 0;
			for (int i = 0; i < 1000; i++)
			{
				List<string> values = mirror.Sync(source);
				for (int v = 0; v < values.Count; v++)
				{
					total += values[v].Length;
				}
			}
			LogAssert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
			LogAssert.IsTrue(total > 0);
		}
	}
}
