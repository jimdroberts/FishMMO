using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The recorded grid behind <see cref="LagCompensationRegistry.AnyWithin"/> and
	/// <see cref="LagCompensationRegistry.AnyPlayerWithin"/>: what ships and regions ask instead of reading every character's
	/// transform each tick.
	/// </summary>
	public class LagCompensationGridTests
	{
		private GameObject npcGo;
		private GameObject playerGo;
		private CharacterPositionHistory npc;
		private CharacterPositionHistory player;
		private Scene scene;

		[SetUp]
		public void SetUp()
		{
			LagCompensationRegistry.Clear();
			npcGo = new GameObject("GridNpc");
			playerGo = new GameObject("GridPlayer");
			npc = npcGo.AddComponent<CharacterPositionHistory>();
			player = playerGo.AddComponent<CharacterPositionHistory>();
			typeof(CharacterPositionHistory).GetProperty("IsPlayer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
				.SetValue(player, true);
			scene = npcGo.scene;
		}

		[TearDown]
		public void TearDown()
		{
			LagCompensationRegistry.Clear();
			Object.DestroyImmediate(npcGo);
			Object.DestroyImmediate(playerGo);
		}

		/// <summary>Every copy opened has a handle of its own: what is kept for one must go when it closes.</summary>
		[Test]
		public void AClosedScene_IsForgotten_AndTheOthersKept()
		{
			Scene closing = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			try
			{
				LagCompensationRegistry.Register(npc);
				LagCompensationRegistry.NoteRecorded(npc, scene.handle, Vector3.zero);
				SceneManager.MoveGameObjectToScene(playerGo, closing);
				LagCompensationRegistry.Register(player);
				LagCompensationRegistry.NoteRecorded(player, closing.handle, Vector3.zero);
				Assert.AreEqual((2, 2), LagCompensationRegistry.ScenesHeld);

				LagCompensationRegistry.Forget(closing.handle);
				Assert.AreEqual((1, 1), LagCompensationRegistry.ScenesHeld);
				Assert.IsFalse(LagCompensationRegistry.AnyPlayerIn(closing));
				Assert.AreEqual(1, LagCompensationRegistry.RegisteredIn(scene));
				Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, Vector3.zero, 1f));
			}
			finally
			{
				SceneManager.MoveGameObjectToScene(playerGo, scene);
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(closing);
			}
		}

		[Test]
		public void AnyWithin_FindsARecordedCharacterInReach_AndNothingBeyond()
		{
			LagCompensationRegistry.NoteRecorded(npc, scene.handle, new Vector3(100f, 5f, 100f));

			Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, new Vector3(130f, 0f, 100f), 31f), "30 m away, 31 m reach.");
			Assert.IsFalse(LagCompensationRegistry.AnyWithin(scene, new Vector3(130f, 0f, 100f), 29f), "30 m away, 29 m reach.");
			// Across the ground only: height never counts, as before.
			Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, new Vector3(100f, 500f, 100f), 1f));
			// The corner of the reach's square is outside its circle.
			Assert.IsFalse(LagCompensationRegistry.AnyWithin(scene, new Vector3(125f, 0f, 125f), 30f), "35 m away diagonally.");
		}

		/// <summary>
		/// The trusted player query answers only while something records, sees players and not other characters, and
		/// reads an empty grid as "no player" rather than "no answer".
		/// </summary>
		[Test]
		public void TryAnyPlayerWithin_AnswersOnlyWhileRecording_AndCountsPlayersOnly()
		{
			Assert.IsFalse(LagCompensationRegistry.TryAnyPlayerWithin(scene, Vector3.zero, 100f, false, out _),
				"Nothing recording: no answer, so the caller keeps its unmeasured rule.");

			Assert.IsTrue(LagCompensationRegistry.TryAnyPlayerWithin(scene, Vector3.zero, 100f, true, out bool emptyAny),
				"Recording with nobody recorded is an answer.");
			Assert.IsFalse(emptyAny, "...and the answer is no player.");

			LagCompensationRegistry.NoteRecorded(npc, scene.handle, new Vector3(10f, 0f, 0f));
			Assert.IsTrue(LagCompensationRegistry.TryAnyPlayerWithin(scene, Vector3.zero, 100f, true, out bool npcOnly));
			Assert.IsFalse(npcOnly, "An NPC in reach is not a player.");

			LagCompensationRegistry.NoteRecorded(player, scene.handle, new Vector3(0f, 0f, 60f));
			Assert.IsTrue(LagCompensationRegistry.TryAnyPlayerWithin(scene, Vector3.zero, 61f, true, out bool inReach));
			Assert.IsTrue(inReach, "A player 60 m away is within 61 m.");
			Assert.IsTrue(LagCompensationRegistry.TryAnyPlayerWithin(scene, Vector3.zero, 59f, true, out bool outOfReach));
			Assert.IsFalse(outOfReach, "...and not within 59 m.");
		}

		/// <summary>"Any player in this scene at all" counts players alone, and starts from nothing each pass.</summary>
		[Test]
		public void AnyPlayerIn_CountsPlayersOfTheLastPass()
		{
			Assert.IsFalse(LagCompensationRegistry.AnyPlayerIn(scene), "nobody recorded");
			LagCompensationRegistry.NoteRecorded(npc, scene.handle, Vector3.zero);
			Assert.IsFalse(LagCompensationRegistry.AnyPlayerIn(scene), "an NPC is not a player");
			LagCompensationRegistry.NoteRecorded(player, scene.handle, new Vector3(9000f, 0f, 0f));
			Assert.IsTrue(LagCompensationRegistry.AnyPlayerIn(scene), "wherever it stands");
			LagCompensationRegistry.BeginRecordingPass();
			Assert.IsFalse(LagCompensationRegistry.AnyPlayerIn(scene), "each pass starts from nothing");
		}

		[Test]
		public void AnyWithin_FindsNeighboursAcrossCellBorders()
		{
			float cell = LagCompensationRegistry.RecordedGrid.CellSize;
			LagCompensationRegistry.NoteRecorded(npc, scene.handle, new Vector3(cell - 0.5f, 0f, -0.5f));

			Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, new Vector3(cell + 0.5f, 0f, 0.5f), 2f));
			Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, new Vector3(-cell * 4f, 0f, 0f), cell * 5f), "A query wider than the crowd scans the list.");
		}

		[Test]
		public void BeginRecordingPass_EmptiesTheGrid()
		{
			LagCompensationRegistry.NoteRecorded(npc, scene.handle, Vector3.zero);
			LagCompensationRegistry.BeginRecordingPass();

			Assert.IsFalse(LagCompensationRegistry.AnyWithin(scene, Vector3.zero, 10f), "Each pass starts from nothing.");
		}

		[Test]
		public void AnyPlayerWithin_CountsOnlyPlayers_InsideTheGrownBounds()
		{
			Bounds region = new Bounds(new Vector3(0f, 0f, 0f), new Vector3(20f, 10f, 20f));
			LagCompensationRegistry.NoteRecorded(npc, scene.handle, new Vector3(0f, 0f, 0f));

			Assert.IsFalse(LagCompensationRegistry.AnyPlayerWithin(scene, region, 4f), "An NPC inside never wakes a region.");

			LagCompensationRegistry.NoteRecorded(player, scene.handle, new Vector3(13f, 0f, 0f));
			Assert.IsTrue(LagCompensationRegistry.AnyPlayerWithin(scene, region, 4f), "3 m outside, 4 m margin.");
			Assert.IsFalse(LagCompensationRegistry.AnyPlayerWithin(scene, region, 2f), "3 m outside, 2 m margin.");

			LagCompensationRegistry.BeginRecordingPass();
			LagCompensationRegistry.NoteRecorded(player, scene.handle, new Vector3(0f, 30f, 0f));
			Assert.IsFalse(LagCompensationRegistry.AnyPlayerWithin(scene, region, 4f), "Height counts for a region: 25 m above.");
		}

		/// <summary>The scan that passes bodies on one axis visits exactly those the whole check says yes to, in the same order.</summary>
		[Test]
		public void NextTouched_VisitsExactlyWhatReachTouchesAccepts()
		{
			var grid = new LagCompensationRegistry.RecordedGrid();
			const int bodies = 60;
			for (int i = 0; i < bodies; i++)
			{
				grid.Add(npc, Vector3.zero, false);
			}
			const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
			System.Type type = typeof(LagCompensationRegistry.RecordedGrid);
			var low = (Vector3[])type.GetField("reachMin", hidden).GetValue(grid);
			var high = (Vector3[])type.GetField("reachMax", hidden).GetValue(grid);
			var reach = (float[])type.GetField("bodyReach", hidden).GetValue(grid);
			var random = new System.Random(7);
			float Next(float span) => ((float)random.NextDouble() - 0.5f) * span;
			int touched = 0, passed = 0;
			for (int round = 0; round < 300; round++)
			{
				for (int i = 0; i < bodies; i++)
				{
					low[i] = new Vector3(Next(40f), Next(10f), Next(40f));
					high[i] = low[i] + new Vector3(Mathf.Abs(Next(6f)), Mathf.Abs(Next(2f)), Mathf.Abs(Next(6f)));
					reach[i] = i % 11 == 0 ? float.NegativeInfinity : Mathf.Abs(Next(4f));
				}
				var center = new Vector3(Next(40f), Next(10f), Next(40f));
				float radius = round % 10 == 0 ? float.PositiveInfinity : round % 7 == 0 ? -1f : Mathf.Abs(Next(16f));
				int next = grid.NextTouched(0, center, radius);
				for (int i = 0; i < bodies; i++)
				{
					bool expected = grid.ReachTouches(i, center, radius);
					Assert.AreEqual(expected, next == i, $"round {round}, body {i}");
					if (expected)
					{
						touched++;
						next = grid.NextTouched(i + 1, center, radius);
					}
					else
					{
						passed++;
					}
				}
				Assert.AreEqual(bodies, next, "none left");
			}
			Assert.Greater(touched, 500);
			Assert.Greater(passed, 500);
		}

		/// <summary>The ray scan that passes bodies on their boxes visits exactly those the full ray test says yes to, in the same order.</summary>
		[Test]
		public void NextTouchedByRay_VisitsExactlyWhatReachTouchesRayAccepts()
		{
			var grid = new LagCompensationRegistry.RecordedGrid();
			const int bodies = 60;
			for (int i = 0; i < bodies; i++)
			{
				grid.Add(npc, Vector3.zero, false);
			}
			const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
			System.Type type = typeof(LagCompensationRegistry.RecordedGrid);
			var low = (Vector3[])type.GetField("reachMin", hidden).GetValue(grid);
			var high = (Vector3[])type.GetField("reachMax", hidden).GetValue(grid);
			var reach = (float[])type.GetField("bodyReach", hidden).GetValue(grid);
			var random = new System.Random(11);
			float Next(float span) => ((float)random.NextDouble() - 0.5f) * span;
			int touched = 0, passed = 0;
			for (int round = 0; round < 600; round++)
			{
				// Far from the origin on some rounds, where rounding is largest.
				Vector3 offset = round % 3 == 0 ? new Vector3(1800f, 120f, -1900f) : Vector3.zero;
				for (int i = 0; i < bodies; i++)
				{
					low[i] = offset + new Vector3(Next(60f), Next(10f), Next(60f));
					high[i] = low[i] + new Vector3(Mathf.Abs(Next(6f)), Mathf.Abs(Next(2f)), Mathf.Abs(Next(6f)));
					reach[i] = i % 11 == 0 ? float.NegativeInfinity : Mathf.Abs(Next(4f));
				}
				Vector3 origin = offset + new Vector3(Next(60f), Next(10f), Next(60f));
				// Some along an axis exactly, where the full test takes its parallel branch.
				Vector3 direction = round % 5 == 0 ? Vector3.right : round % 5 == 1 ? Vector3.back
					: new Vector3(Next(2f), Next(0.5f), Next(2f)).normalized;
				if (direction == Vector3.zero)
				{
					direction = Vector3.forward;
				}
				float distance = Mathf.Abs(Next(80f)) + 0.1f;
				float margin = round % 7 == 0 ? 0f : 0.25f;
				int next = grid.NextTouchedByRay(0, origin, direction, distance, margin);
				for (int i = 0; i < bodies; i++)
				{
					bool expected = grid.ReachTouchesRay(i, origin, direction, distance, margin);
					Assert.AreEqual(expected, next == i, $"round {round}, body {i}");
					if (expected)
					{
						touched++;
						next = grid.NextTouchedByRay(i + 1, origin, direction, distance, margin);
					}
					else
					{
						passed++;
					}
				}
				Assert.AreEqual(bodies, next, "none left");
			}
			// Rays are thin: a few hundred touches in all (216 with this seed), every one checked against the full test.
			Assert.Greater(touched, 100);
			Assert.Greater(passed, 500);
		}

		[Test]
		public void TheGridGrows_PastItsFirstCapacity()
		{
			for (int i = 0; i < 200; i++)
			{
				LagCompensationRegistry.NoteRecorded(npc, scene.handle, new Vector3(i * 10f, 0f, 0f));
			}

			Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, new Vector3(1990f, 0f, 0f), 1f), "The 200th entry.");
			Assert.IsTrue(LagCompensationRegistry.AnyWithin(scene, new Vector3(0f, 0f, 0f), 1f), "The first entry.");
		}
	}
}
