using System.Text.RegularExpressions;
using FishMMO.Shared;
using FishNet.Connection;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests.Prediction
{
	/// <summary>
	/// A resource interest scan cut short when its records are known empty (CharacterAttributeController.ResourceScanQuickOut):
	/// the counts it reads in place of the records, and that the short scan does what the full one does when they are empty.
	/// </summary>
	[TestFixture]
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
			var viewer = new NetworkConnection() { ClientId = 9 };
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
					ObserverStreamingRegistry.NoteResourceWant(new NetworkConnection() { ClientId = random.Next(1, 20) }, ObjectId);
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

		// ── The short scan and the full one (source pins) ───────────────────────────

		private const string AttributesPath = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterAttributeController.cs";
		private const string QuickOutPath = "Assets/FishMMO/Shared/Implementation/Entity/Prediction/CharacterAttribute/CharacterAttributeController.ResourceScan.cs";
		private const string ObserversPath = "Assets/Plugins/FishNet/Runtime/Object/NetworkObject/NetworkObject.Observers.cs";

		[Test]
		public void EveryObserverAddition_IsCounted()
		{
			string code = SourceScanPins.ReadCode(ObserversPath);
			LogAssert.AreEqual(1, Regex.Matches(code, @"ObserverAdditions\.Add\(").Count, "one place records an addition");
			LogAssert.IsTrue(Regex.IsMatch(code, @"ObserverAdditions\.Add\(connection\);\s*unchecked\s*\{\s*ObserverAdditionsLogged\+\+;\s*\}"), "and counts it");
		}

		[Test]
		public void TheShortScan_DoesWhatTheFullScanDoes_WhenItsRecordsAreEmpty()
		{
			string code = SourceScanPins.ReadCode(AttributesPath);
			string run = SourceScanPins.Body(code, "private void RunResourceInterestScan(bool hasSent, CharacterResourcesBroadcast lastSent)");
			LogAssert.IsTrue(run.IndexOf("!nob.IsSpawned", System.StringComparison.Ordinal) < run.IndexOf("ResourceScanFindsNothing(", System.StringComparison.Ordinal),
				"judged on a spawned object only, as the full scan returns first otherwise");
			LogAssert.IsTrue(Regex.IsMatch(run, @"resourceScansSinceWalk\+\+;\s*return;"), "the short scan counts itself towards the walk, and only that");

			string full = SourceScanPins.Body(code, "private void ScanResourceObservers(NetworkObject nob, bool hasSent, CharacterResourcesBroadcast lastSent)");
			LogAssert.IsTrue(full.Contains("++resourceScansSinceWalk >= ResourceInterestScansPerWalk"), "the full scan's walk count, which the rule keeps below the walk");

			string take = SourceScanPins.Body(code, "private void TakeResourceCandidates(NetworkObject nob)");
			int emptied = take.IndexOf("ObserverStreamingRegistry.UnrankedViewersSince(", System.StringComparison.Ordinal);
			LogAssert.IsTrue(take.IndexOf("resourceAdditionsSeen = nob.ObserverAdditionsLogged;", System.StringComparison.Ordinal) > emptied &&
				take.IndexOf("resourceWantsSeen = ObserverStreamingRegistry.ResourceWantsRecorded(resourceWantListenID);", System.StringComparison.Ordinal) > emptied,
				"the counts are taken once both records are emptied");
			string stop = SourceScanPins.Body(code, "private void StopRecordingResourceInterest()");
			LogAssert.IsTrue(stop.Contains("resourceRecordsSeen = false;"), "a stopped recording is not trusted again until a scan has emptied the records");

			string rule = SourceScanPins.Body(SourceScanPins.ReadCode(QuickOutPath), "private bool ResourceScanFindsNothing(NetworkObject nob, bool hasSent)");
			foreach (string part in new[]
			{
				"hasSent", "resourceRecordsSeen", "resourceInterestRecording", "nob.LogObserverAdditions", "resourceWantListenID == nob.ObjectId",
				"nob.ObserverRemovals == resourceObserversPrunedAt", "!resourceWalkNeeded", "resourceScansSinceWalk + 1 < ResourceInterestScansPerWalk",
				"resourceWantGenerationSeen == ObserverStreamingRegistry.ResourceWantGeneration",
				"resourceUnrankedSequenceSeen == ObserverStreamingRegistry.UnrankedSequence",
				"nob.ObserverAdditionsLogged == resourceAdditionsSeen",
				"ObserverStreamingRegistry.ResourceWantsRecorded(resourceWantListenID) == resourceWantsSeen",
			})
			{
				LogAssert.IsTrue(rule.Contains(part), $"the rule asks {part}");
			}
		}
	}
}
