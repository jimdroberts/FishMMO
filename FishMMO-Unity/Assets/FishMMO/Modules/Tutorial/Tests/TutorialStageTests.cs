using FishMMO.Client;
using FishMMO.Shared;
using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>The jump course's ledges, the scene's markers and the films' camera.</summary>
	[TestFixture]
	public class TutorialStageTests
	{
		private GameObject root;
		private TutorialStage stage;

		[SetUp]
		public void SetUp()
		{
			root = new GameObject("Stage");
			stage = root.AddComponent<TutorialStage>();
			for (int i = 0; i < 5; ++i)
			{
				stage.Ledges.Add(new TutorialMarker { Id = "Ledge" + i, Place = At(new Vector3(0f, 10f, i * 6f)), Radius = 1.5f });
			}
		}

		[TearDown]
		public void TearDown() => Object.DestroyImmediate(root);

		private Transform At(Vector3 position)
		{
			var place = new GameObject("Place").transform;
			place.SetParent(root.transform);
			place.position = position;
			return place;
		}

		[Test]
		public void ALedgeCounts_WhenItIsStoodOn_NotWhenItIsPassedBelow()
		{
			Assert.AreEqual(0, stage.LedgeReached(-1, new Vector3(0.5f, 10f, 0f)));
			Assert.AreEqual(-1, stage.LedgeReached(-1, new Vector3(0f, 8.5f, 0f)), "Falling past it is not reaching it.");
			Assert.AreEqual(1, stage.LedgeReached(1, new Vector3(0f, 10f, 9f)), "In the air between two.");
			Assert.AreEqual(2, stage.LedgeReached(1, new Vector3(0f, 10f, 12f)));
		}

		[Test]
		public void ALedgeFarAhead_DoesNotCount_AndNoneIsLostByGoingBack()
		{
			Assert.AreEqual(0, stage.LedgeReached(0, new Vector3(0f, 10f, 24f)), "Four ledges on is not a jump.");
			Assert.AreEqual(3, stage.LedgeReached(3, new Vector3(0f, 10f, 6f)), "Going back keeps what was reached.");
		}

		[Test]
		public void ARunnerSetDownHalfway_FallsBackToWhereTheyWereSetDown()
		{
			int ledge = stage.LedgeAt(new Vector3(0f, 10.2f, 18f));
			Assert.AreEqual(3, ledge);
			Assert.IsTrue(stage.HasFallen(ledge, new Vector3(0f, 5f, 21f)));
			Assert.AreEqual(-1, stage.LedgeAt(new Vector3(40f, 10f, 0f)));
		}

		[Test]
		public void AFall_IsBelowTheLowerOfTwoLedges()
		{
			Assert.IsFalse(stage.HasFallen(-1, Vector3.zero), "Before the first ledge nobody falls.");
			Assert.IsFalse(stage.HasFallen(1, new Vector3(0f, 8f, 8f)), "Two metres down is a jump's own dip.");
			Assert.IsTrue(stage.HasFallen(1, new Vector3(0f, 7f, 8f)));
			stage.Ledges[2].Place.position += Vector3.down * 3f;
			Assert.IsFalse(stage.HasFallen(1, new Vector3(0f, 7f, 10f)), "The way itself steps down here.");
		}

		[Test]
		public void AMarker_IsReachedOnItsGround_NotAboveIt()
		{
			var marker = new TutorialMarker { Id = "Sword", Place = At(Vector3.zero), Radius = 3f };
			stage.Markers.Add(marker);
			Assert.AreSame(marker, stage.Find("Sword"));
			Assert.IsNull(stage.Find("Shield"));
			Assert.IsTrue(TutorialStage.IsAt(marker, new Vector3(2f, 1f, 2f)));
			Assert.IsFalse(TutorialStage.IsAt(marker, new Vector3(3f, 0f, 2f)));
			Assert.IsFalse(TutorialStage.IsAt(marker, new Vector3(0f, 6f, 0f)), "The floor above.");
		}

		[Test]
		public void TheFilm_StartsAndEndsOnItsShots_AndNeverJumps()
		{
			var shots = new List<Transform> { At(Vector3.zero), At(new Vector3(20f, 5f, 0f)), At(new Vector3(30f, 5f, 25f)), At(new Vector3(0f, 2f, 40f)) };
			TutorialFilm.View(shots, 0f, out Vector3 first, out _);
			TutorialFilm.View(shots, 1f, out Vector3 last, out _);
			Assert.Less(Vector3.Distance(first, shots[0].position), 0.01f);
			Assert.Less(Vector3.Distance(last, shots[3].position), 0.01f);
			Vector3 before = first;
			for (int i = 1; i <= 500; ++i)
			{
				TutorialFilm.View(shots, i / 500f, out Vector3 now, out _);
				Assert.Less(Vector3.Distance(before, now), 0.6f, $"The camera jumps at {i / 500f:P0}.");
				before = now;
			}
		}

		[Test]
		public void TheFilmsLines_AreSaidInOrder_AfterTheTitle()
		{
			string[] lines = { "one", "two", "three" };
			Assert.AreEqual(string.Empty, TutorialFilm.LineAt(lines, 0.05f, out _), "The title has the first tenth.");
			Assert.AreEqual("one", TutorialFilm.LineAt(lines, 0.25f, out float solid));
			Assert.AreEqual(1f, solid, 0.001f);
			Assert.AreEqual("two", TutorialFilm.LineAt(lines, 0.55f, out _));
			Assert.AreEqual("three", TutorialFilm.LineAt(lines, 1f, out float end));
			Assert.AreEqual(0f, end, 0.001f);
			Assert.AreEqual(string.Empty, TutorialFilm.LineAt(null, 0.5f, out _));
		}
	}
}
