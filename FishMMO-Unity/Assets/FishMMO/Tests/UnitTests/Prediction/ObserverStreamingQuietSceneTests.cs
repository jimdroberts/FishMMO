using System;
using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Object;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A scene instance with no player in it costs the observer streaming pass nothing per entry: its entries are stamped
	/// "no viewer" once, and read again only once a player is there.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A scene server keeps whole scenes loaded with nobody in them, some with well over a thousand NPCs, and the pass
	/// used to read every entry's spawn state, transform and scene, and run density and the grid, in every one of them
	/// every half second. The AI still reads those NPCs' nearest-player distance, and must keep reading "no player"
	/// rather than "not measured", which it treats as a player being near.
	/// </para>
	/// <para>
	/// Driven with probe entries (no object behind them: the entry's test constructor) and with the scene computation
	/// replaced by a recorder, so the tests run without a server. Pure: no Unity native calls.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class ObserverStreamingQuietSceneTests
	{
		private readonly List<SceneHandle> computedScenes = new List<SceneHandle>();
		private readonly List<int> computedCounts = new List<int>();
		private Action<List<ObserverStreamingEntry>> recorder;

		private static SceneHandle Scene(ulong raw) => SceneHandle.FromRawData(raw);

		private static ObserverStreamingEntry Npc(SceneHandle scene)
		{
			ObserverStreamingEntry entry = new ObserverStreamingEntry(scene, false);
			ObserverStreamingRegistry.AdoptProbe(entry);
			return entry;
		}

		private static ObserverStreamingEntry Player(SceneHandle scene)
		{
			ObserverStreamingEntry entry = new ObserverStreamingEntry(scene, true);
			ObserverStreamingRegistry.AdoptProbe(entry);
			return entry;
		}

		[SetUp]
		public void SetUp()
		{
			ObserverStreamingRegistry.Clear();
			computedScenes.Clear();
			computedCounts.Clear();
			recorder ??= sceneEntries =>
			{
				computedScenes.Add(sceneEntries[0].SceneHandle);
				computedCounts.Add(sceneEntries.Count);
			};
			ObserverStreamingRegistry.ComputeSceneOverride = recorder;
		}

		[TearDown]
		public void TearDown()
		{
			ObserverStreamingRegistry.Clear();
		}

		private static void AssertNoViewer(ObserverStreamingEntry entry, string message)
		{
			LogAssert.IsTrue(entry.HasViewerMeasurement, message + " (measured, so the AI reads it as an answer)");
			LogAssert.AreEqual(ObserverStreamingEntry.NoViewerDistance, entry.NearestViewerDistance, message + " (no viewer)");
		}

		[Test]
		public void AnEmptyScene_IsStampedNoViewerOnce_AndThenNotReadAtAll()
		{
			SceneHandle scene = Scene(11);
			ObserverStreamingEntry[] npcs = { Npc(scene), Npc(scene), Npc(scene) };
			for (int i = 0; i < npcs.Length; ++i)
			{
				LogAssert.IsFalse(npcs[i].HasViewerMeasurement, "Nothing has measured a scene no pass has seen yet.");
			}

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "The scene has no player, so it is quiet.");
			LogAssert.AreEqual(3, ObserverStreamingRegistry.LastPassEntriesStamped, "The pass that finds it empty stamps every entry.");
			LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassEntriesRefreshed, "No entry of an empty scene is read.");
			LogAssert.AreEqual(0, computedScenes.Count, "No density, grid or ranking for a scene nobody can see.");
			for (int i = 0; i < npcs.Length; ++i)
			{
				AssertNoViewer(npcs[i], "An NPC in an empty scene");
			}

			/* Change what a read would pick up: the transform and the spawn state. A pass that read either would move the
			 * cached position or drop the despawned one. Despawning unregisters through the budget condition and the
			 * character's own stop callback, not through the pass. */
			npcs[0].ProbePosition = new Vector3(100f, 0f, 0f);
			npcs[1].ProbeLive = false;
			for (int pass = 0; pass < 3; ++pass)
			{
				ObserverStreamingRegistry.RunPassCore();
				LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "Still quiet.");
				LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassEntriesStamped, "Stamped once, not every pass.");
				LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassEntriesRefreshed, "Still not read.");
			}
			LogAssert.AreEqual(Vector3.zero, npcs[0].Position, "The transform was never read while the scene was empty.");
			LogAssert.AreEqual(3, ObserverStreamingRegistry.Count, "The spawn state was never read while the scene was empty.");
			LogAssert.AreEqual(0, computedScenes.Count, "Never computed.");
			for (int i = 0; i < npcs.Length; ++i)
			{
				AssertNoViewer(npcs[i], "The stamp holds while the scene stays empty");
			}
		}

		[Test]
		public void ThePassThatStampsAnEmptyScene_DropsEntriesWhoseObjectIsGone()
		{
			SceneHandle scene = Scene(15);
			ObserverStreamingEntry kept = Npc(scene);
			ObserverStreamingEntry gone = Npc(scene);
			gone.ProbeLive = false;
			ObserverStreamingEntry alone = Npc(Scene(16));
			alone.ProbeLive = false;

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(1, ObserverStreamingRegistry.Count, "Both despawned entries are dropped by the stamping pass.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.SceneCount, "A scene left with nothing registered is released.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "Only the scene still holding an entry counts as quiet.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassEntriesStamped, "Only the live entry is stamped.");
			LogAssert.IsNull(gone.Group, "The dropped entry is no longer filed.");
			AssertNoViewer(kept, "The live NPC");
		}

		[Test]
		public void APlayerArriving_RestoresTheFullPass_AndLeavingQuietsTheSceneAgain()
		{
			SceneHandle scene = Scene(21);
			ObserverStreamingEntry[] npcs = { Npc(scene), Npc(scene), Npc(scene) };
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "Empty to begin with.");

			npcs[2].ProbePosition = new Vector3(5f, 0f, 7f);
			ObserverStreamingEntry player = Player(scene);
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassQuietScenes, "A player makes the scene occupied.");
			LogAssert.AreEqual(4, ObserverStreamingRegistry.LastPassEntriesRefreshed, "The next pass reads every entry of the scene.");
			LogAssert.AreEqual(1, computedScenes.Count, "And computes the scene.");
			LogAssert.AreEqual(scene, computedScenes[0], "That scene.");
			LogAssert.AreEqual(4, computedCounts[0], "With every entry in it, the player included.");
			LogAssert.AreEqual(new Vector3(5f, 0f, 7f), npcs[2].Position, "Reads resume: the move made while it was empty is picked up.");
			LogAssert.IsTrue(player.HasViewerMeasurement, "The player was refreshed with the rest.");

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(4, ObserverStreamingRegistry.LastPassEntriesRefreshed, "Every pass over an occupied scene reads it in full.");
			LogAssert.AreEqual(2, computedScenes.Count, "And computes it.");

			// The player despawns: the next pass drops it, finds the scene empty and stamps it in the same pass.
			player.ProbeLive = false;
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(3, ObserverStreamingRegistry.Count, "The despawned player was pruned by the occupied pass.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "Without its player the scene is quiet again.");
			LogAssert.AreEqual(3, ObserverStreamingRegistry.LastPassEntriesStamped, "Its NPCs are stamped no viewer.");
			LogAssert.AreEqual(2, computedScenes.Count, "And not computed.");
			for (int i = 0; i < npcs.Length; ++i)
			{
				AssertNoViewer(npcs[i], "An NPC whose last player left");
			}

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassEntriesRefreshed, "And the scene is no longer read.");
		}

		[Test]
		public void AnEntryFiledInAnEmptyScene_ReadsNoViewerAtOnce()
		{
			SceneHandle scene = Scene(31);
			Npc(scene);
			ObserverStreamingRegistry.RunPassCore();

			ObserverStreamingEntry late = Npc(scene);
			AssertNoViewer(late, "An NPC spawned into a scene a pass found empty, before any further pass");
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassEntriesRefreshed, "It is not read either.");
			AssertNoViewer(late, "And the stamp holds");

			// A scene no pass has seen is not known to be empty: an entry there stays unmeasured until a pass.
			SceneHandle fresh = Scene(32);
			ObserverStreamingEntry first = Npc(fresh);
			LogAssert.IsFalse(first.HasViewerMeasurement, "Nothing has measured a scene no pass has seen.");
			ObserverStreamingRegistry.RunPassCore();
			AssertNoViewer(first, "Its first pass stamps it");

			// With a player filed in the empty scene, a new NPC is not stamped: the next pass measures it.
			Player(scene);
			ObserverStreamingEntry withPlayer = Npc(scene);
			LogAssert.IsFalse(withPlayer.HasViewerMeasurement, "A player is in the scene now, so no-viewer would be false.");
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.IsTrue(withPlayer.HasViewerMeasurement, "The pass measured it.");
			LogAssert.AreEqual(1, computedScenes.Count, "Only the occupied scene was computed.");
			LogAssert.AreEqual(scene, computedScenes[0], "The one the player joined.");
		}

		[Test]
		public void StackedInstancesOfOneScene_AreIndependent()
		{
			// Two loaded copies of the same scene: same content, different handles.
			SceneHandle first = Scene(41);
			SceneHandle second = Scene(42);
			ObserverStreamingEntry[] firstNpcs = { Npc(first), Npc(first) };
			ObserverStreamingEntry[] secondNpcs = { Npc(second), Npc(second), Npc(second) };
			ObserverStreamingEntry player = Player(first);

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(2, ObserverStreamingRegistry.SceneCount, "Each instance is its own group.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "Only the copy without a player is quiet.");
			LogAssert.AreEqual(3, ObserverStreamingRegistry.LastPassEntriesStamped, "Its entries are stamped.");
			LogAssert.AreEqual(3, ObserverStreamingRegistry.LastPassEntriesRefreshed, "The occupied copy's are read.");
			LogAssert.AreEqual(1, computedScenes.Count, "Only the occupied copy is computed.");
			LogAssert.AreEqual(first, computedScenes[0], "The one the player is in.");
			LogAssert.AreEqual(3, computedCounts[0], "With its own entries only.");
			for (int i = 0; i < secondNpcs.Length; ++i)
			{
				AssertNoViewer(secondNpcs[i], "An NPC in the empty copy");
			}

			// The player turns up in the other copy, as an object moved between scenes would: the occupied pass notices.
			player.ProbeScene = second;
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(2, computedScenes.Count, "One scene computed this pass.");
			LogAssert.AreEqual(second, computedScenes[1], "The copy the player is in now.");
			LogAssert.AreEqual(4, computedCounts[1], "Its NPCs and the player.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.LastPassQuietScenes, "The copy it left is quiet.");
			LogAssert.AreEqual(2, ObserverStreamingRegistry.LastPassEntriesStamped, "Its NPCs are stamped.");
			LogAssert.AreEqual(2 + 4, ObserverStreamingRegistry.LastPassEntriesRefreshed,
				"The copy it left was read once more (the pass found the move there), the copy it joined in full.");
			for (int i = 0; i < firstNpcs.Length; ++i)
			{
				AssertNoViewer(firstNpcs[i], "An NPC in the copy the player left");
			}

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(4, ObserverStreamingRegistry.LastPassEntriesRefreshed, "From then on only the occupied copy is read.");
		}

		[Test]
		public void APassOverEmptyAndOccupiedScenes_AllocatesNothing()
		{
			int computed = 0;
			ObserverStreamingRegistry.ComputeSceneOverride = sceneEntries => computed++;
			for (int s = 0; s < 4; ++s)
			{
				for (int i = 0; i < 50; ++i)
				{
					Npc(Scene(100 + (ulong)s));
				}
			}
			Player(Scene(100));

			for (int i = 0; i < 20; ++i)
			{
				ObserverStreamingRegistry.RunPassCore();
			}
			long before = GC.GetAllocatedBytesForCurrentThread();
			for (int i = 0; i < 100; ++i)
			{
				ObserverStreamingRegistry.RunPassCore();
			}
			long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

			LogAssert.AreEqual(3, ObserverStreamingRegistry.LastPassQuietScenes, "Three empty copies, one occupied.");
			LogAssert.AreEqual(120, computed, "The occupied one is computed every pass.");
			LogAssert.AreEqual(0L, bytes, "Bytes allocated by steady-state passes.");
		}
	}

	/// <summary>
	/// The same behaviour with real objects in real scenes: the scene an entry is filed under is read from the object when
	/// it registers. Needs the editor (preview scenes, GameObjects), so it does not run outside Unity.
	/// </summary>
	[TestFixture]
	public class ObserverStreamingQuietSceneObjectTests
	{
		private readonly List<GameObject> objects = new List<GameObject>();
		private readonly List<Scene> scenes = new List<Scene>();

		[TearDown]
		public void TearDown()
		{
			ObserverStreamingRegistry.Clear();
			for (int i = 0; i < objects.Count; ++i)
			{
				if (objects[i] != null)
				{
					UnityEngine.Object.DestroyImmediate(objects[i]);
				}
			}
			objects.Clear();
			for (int i = 0; i < scenes.Count; ++i)
			{
				EditorSceneManager.ClosePreviewScene(scenes[i]);
			}
			scenes.Clear();
		}

		/// <summary>An object in <paramref name="scene"/> that reads as spawned (an object id, set as a spawn would).</summary>
		private NetworkObject ObjectIn(Scene scene, string name, int objectId)
		{
			GameObject go = new GameObject(name);
			objects.Add(go);
			SceneManager.MoveGameObjectToScene(go, scene);
			NetworkObject nob = go.AddComponent<NetworkObject>();
			System.Reflection.FieldInfo id = typeof(NetworkObject).GetField("<ObjectId>k__BackingField",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			LogAssert.IsNotNull(id, "NetworkObject.ObjectId must be an auto property.");
			id.SetValue(nob, objectId);
			System.Reflection.FieldInfo deinitializing = typeof(NetworkObject).GetField("<IsDeinitializing>k__BackingField",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			LogAssert.IsNotNull(deinitializing, "NetworkObject.IsDeinitializing must be an auto property.");
			deinitializing.SetValue(nob, false);
			LogAssert.IsTrue(nob.IsSpawned, "The probe object must read as spawned, or the pass that stamps it drops it.");
			return nob;
		}

		[Test]
		public void ObjectsInTwoEmptyPreviewScenes_AreFiledApart_AndBothReadNoViewer()
		{
			Scene first = EditorSceneManager.NewPreviewScene();
			Scene second = EditorSceneManager.NewPreviewScene();
			scenes.Add(first);
			scenes.Add(second);
			NetworkObject a = ObjectIn(first, "QuietSceneProbeA", 7001);
			NetworkObject b = ObjectIn(second, "QuietSceneProbeB", 7002);
			NetworkObject c = ObjectIn(second, "QuietSceneProbeC", 7003);

			ObserverStreamingRegistry.Register(a, null);
			ObserverStreamingRegistry.Register(b, null);
			ObserverStreamingRegistry.Register(c, null);
			LogAssert.AreEqual(2, ObserverStreamingRegistry.SceneCount, "Filed by the scene each object is in.");
			LogAssert.IsFalse(ObserverStreamingRegistry.TryGetNearestViewerDistance(a, out _), "Unmeasured before a pass.");

			ObserverStreamingRegistry.RunPass();
			LogAssert.AreEqual(2, ObserverStreamingRegistry.LastPassQuietScenes, "Neither scene has a player.");
			LogAssert.AreEqual(3, ObserverStreamingRegistry.LastPassEntriesStamped, "Every entry stamped.");
			LogAssert.AreEqual(0, ObserverStreamingRegistry.LastPassEntriesRefreshed, "None read.");
			foreach (NetworkObject nob in new[] { a, b, c })
			{
				LogAssert.IsTrue(ObserverStreamingRegistry.TryGetNearestViewerDistance(nob, out float distance), "Measured: no viewer.");
				LogAssert.AreEqual(ObserverStreamingEntry.NoViewerDistance, distance, "No viewer.");
			}

			ObserverStreamingRegistry.Unregister(b);
			ObserverStreamingRegistry.Unregister(c);
			LogAssert.AreEqual(1, ObserverStreamingRegistry.SceneCount, "A scene with nothing registered is released.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.Count, "One left.");
		}
	}
}
