using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishNet.Connection;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The streaming registry's resource-want records (ObserverStreamingRegistry.ResourceWants): what a character's
	/// interest scan looks at instead of walking every observer.
	/// </summary>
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

		private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

		/// <summary>What a character's scan does when it starts recording under <paramref name="objectId"/>.</summary>
		private static void StartRecording(CharacterAttributeController character, int objectId)
		{
			typeof(CharacterAttributeController).GetField("resourceWantListenID", Private).SetValue(character, objectId);
			typeof(CharacterAttributeController).GetField("resourceInterestRecording", Private).SetValue(character, true);
			ObserverStreamingRegistry.ListenForResourceWants(objectId);
		}

		/// <summary>What a character's scan does first when its recording is not for the id it holds now.</summary>
		private static void StopRecording(CharacterAttributeController character)
		{
			typeof(CharacterAttributeController).GetMethod("StopRecordingResourceInterest", Private).Invoke(character, null);
		}

		private static bool IsRecording(CharacterAttributeController character) =>
			(bool)typeof(CharacterAttributeController).GetField("resourceInterestRecording", Private).GetValue(character);

		/// <summary>
		/// A character stops recording when its spawn ends, so the next object given its id keeps the records made for it:
		/// start, the spawn ends (a parked scene object, which the pool never resets), the id goes to another character that
		/// records under it, the first wakes under another id and starts again.
		/// </summary>
		[Test]
		public void StartAndStop_PairOnTheSameId_ThroughAReuseUnderAnotherId()
		{
			var go = new UnityEngine.GameObject("ResourceWantPairing");
			try
			{
				CharacterAttributeController parked = go.AddComponent<CharacterAttributeController>();
				StartRecording(parked, ObjectId);

				parked.OnStopServer();
				Assert.IsFalse(IsRecording(parked), "the spawn ended: the recording ended with it");
				var early = new NetworkConnection() { ClientId = 6 };
				ObserverStreamingRegistry.NoteResourceWant(early, ObjectId);
				Assert.IsNull(ObserverStreamingRegistry.ResourceWantAdditions(ObjectId), "nothing listens under the freed id");

				// The id goes to another character, which records under it.
				ObserverStreamingRegistry.ListenForResourceWants(ObjectId);

				// The parked one wakes under another id: its first scan stops what it recorded before, then starts again.
				StopRecording(parked);
				StartRecording(parked, OtherObjectId);

				var viewer = new NetworkConnection() { ClientId = 7 };
				ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
				List<NetworkConnection> wanted = ObserverStreamingRegistry.ResourceWantAdditions(ObjectId);
				Assert.IsNotNull(wanted, "the id's new holder still listens");
				CollectionAssert.AreEqual(new[] { viewer }, wanted, "and keeps its records");

				ObserverStreamingRegistry.NoteResourceWant(viewer, OtherObjectId);
				CollectionAssert.AreEqual(new[] { viewer }, ObserverStreamingRegistry.ResourceWantAdditions(OtherObjectId), "the woken one records under its new id");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void AWant_IsRecordedOnlyForAListeningObject()
		{
			var viewer = new NetworkConnection() { ClientId = 7 };
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			Assert.IsNull(ObserverStreamingRegistry.ResourceWantAdditions(ObjectId), "nothing is kept for an object that does not listen");

			ObserverStreamingRegistry.ListenForResourceWants(ObjectId);
			ObserverStreamingRegistry.NoteResourceWant(viewer, ObjectId);
			List<NetworkConnection> wanted = ObserverStreamingRegistry.ResourceWantAdditions(ObjectId);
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
			ObserverStreamingRegistry.NoteResourceWant(new NetworkConnection() { ClientId = 7 }, ObjectId);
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
			var into = new List<NetworkConnection>();
			ObserverStreamingRegistry.UnrankedViewersSince(ObserverStreamingRegistry.UnrankedSequence, into);
			Assert.AreEqual(0, into.Count);
			Assert.AreEqual(ObserverStreamingRegistry.UnrankedSequence + 1u, ObserverStreamingRegistry.OldestUnrankedSequence,
				"with none kept, a reader that has seen the current sequence has missed nothing");
		}
	}
}
