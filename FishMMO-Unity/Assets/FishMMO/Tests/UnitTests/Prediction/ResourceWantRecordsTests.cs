using System.Collections.Generic;
using FishMMO.Shared;
using Nucleus.Connections;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The streaming registry's resource-want records (ObserverStreamingRegistry.ResourceWants): what a character's
	/// interest scan looks at instead of walking every observer.
	/// </summary>
	[NucleusStandInSession]
	public class ResourceWantRecordsTests
	{
		private const int ObjectId = 424242;
		private const int OtherObjectId = 424243;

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
			ObserverStreamingRegistry.StopListeningForResourceWants(OtherObjectId);
			ObserverStreamingRegistry.Clear();
			ObserverStreamingPolicy.ResourceInterest = true;
		}

		[Test]
		public void AWant_IsRecordedOnlyForAListeningObject()
		{
			Connection viewer = NucleusStandIns.Peer(7);
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			Assert.IsNull(ObserverStreamingRegistry.ResourceWantAdditions(ObjectId), "nothing is kept for an object that does not listen");

			ObserverStreamingRegistry.ListenForResourceWants(ObjectId);
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			List<Connection> wanted = ObserverStreamingRegistry.ResourceWantAdditions(ObjectId);
			Assert.IsNotNull(wanted);
			CollectionAssert.AreEqual(new[] { viewer }, wanted);

			ObserverStreamingRegistry.StopListeningForResourceWants(ObjectId);
			Assert.IsNull(ObserverStreamingRegistry.ResourceWantAdditions(ObjectId), "stopping drops what was recorded");
		}

		[Test]
		public void WithResourceInterestOff_NothingIsRecorded()
		{
			ObserverStreamingRegistry.ListenForResourceWants(ObjectId);
			ObserverStreamingPolicy.ResourceInterest = false;
			ObserverStreamingRegistry.NoteResourceWant(NucleusStandIns.Peer(7), ObjectId);
			Assert.IsNull(ObserverStreamingRegistry.ResourceWantAdditions(ObjectId));
		}

		[Test]
		public void Clearing_ChangesTheGeneration_SoReadersWalkTheirObservers()
		{
			uint before = ObserverStreamingRegistry.ResourceWantGeneration;
			ObserverStreamingRegistry.Clear();
			Assert.AreNotEqual(before, ObserverStreamingRegistry.ResourceWantGeneration);
		}

		[Test]
		public void NoUnrankedViewers_MeansNothingSinceTheCurrentSequence()
		{
			var into = new List<Connection>();
			ObserverStreamingRegistry.UnrankedViewersSince(ObserverStreamingRegistry.UnrankedSequence, into);
			Assert.AreEqual(0, into.Count);
			Assert.AreEqual(ObserverStreamingRegistry.UnrankedSequence + 1u, ObserverStreamingRegistry.OldestUnrankedSequence,
				"with none kept, a reader that has seen the current sequence has missed nothing");
		}
	}
}
