using FishMMO.Shared;
using Nucleus.Connections;
using NUnit.Framework;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// The streaming registry's resource-want counts, which a resource interest scan reads in place of its records to cut
	/// itself short when they are known empty (CharacterAttributeController.ResourceScanQuickOut).
	/// </summary>
	[TestFixture]
	[NucleusStandInSession]
	public class ResourceScanQuickOutTests
	{
		private const int ObjectId = 434343;

		[SetUp]
		public void SetUp()
		{
			ObserverStreamingRegistry.Clear();
			ObserverStreamingPolicy.ResourceInterest = true;
		}

		[TearDown]
		public void TearDown()
		{
			ObserverStreamingRegistry.StopListeningForResourceWants(ObjectId);
			ObserverStreamingRegistry.Clear();
			ObserverStreamingPolicy.ResourceInterest = true;
		}

		[Test]
		public void TheWantCount_MovesWithEveryWantRecorded_AndOnlyThen()
		{
			Connection viewer = NucleusStandIns.Peer(9);
			uint before = ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId);
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			Assert.AreEqual(before, ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId), "nothing recorded for an object that does not listen");

			ObserverStreamingRegistry.ListenForResourceWants(ObjectId);
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			Assert.AreEqual(before + 2u, ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId), "one per want recorded");
			Assert.AreEqual(2, ObserverStreamingRegistry.ResourceWantAdditions(ObjectId).Count, "the same as the record holds");

			ObserverStreamingPolicy.ResourceInterest = false;
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			Assert.AreEqual(before + 2u, ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId), "nothing recorded with resource interest off");
		}

		[Test]
		public void TheWantCount_OfAnIdNeverSeen_IsZero()
		{
			Assert.AreEqual(0u, ObserverStreamingRegistry.ResourceWantsRecorded(-1));
			Assert.AreEqual(0u, ObserverStreamingRegistry.ResourceWantsRecorded(int.MaxValue));
		}

		[Test]
		public void ARecordedWant_IsNeverMissed_ByComparingCounts()
		{
			// The scan's rule: the count unchanged since the record was emptied means the record is still empty.
			var random = new System.Random(11);
			ObserverStreamingRegistry.ListenForResourceWants(ObjectId);
			uint seen = ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId);
			for (int step = 0; step < 500; step++)
			{
				if (random.Next(0, 3) == 0)
				{
					ObserverStreamingRegistry.NoteResourceWant(NucleusStandIns.Peer((uint)random.Next(1, 20)), ObjectId);
				}
				var record = ObserverStreamingRegistry.ResourceWantAdditions(ObjectId);
				bool empty = record == null || record.Count == 0;
				bool countSaysEmpty = ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId) == seen;
				Assert.IsTrue(!countSaysEmpty || empty, $"step {step}: the count said empty over a want");
				if (random.Next(0, 2) == 0)
				{
					// A scan empties the record and remembers the count.
					record?.Clear();
					seen = ObserverStreamingRegistry.ResourceWantsRecorded(ObjectId);
				}
			}
		}
	}
}
