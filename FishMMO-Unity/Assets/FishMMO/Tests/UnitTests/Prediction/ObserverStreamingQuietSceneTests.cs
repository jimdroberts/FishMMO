using System;
using System.Collections.Generic;
using FishMMO.Shared;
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

		/// <summary>An entry registered before its object started, as a player's always is: held for its spawn, in the pool's scene.</summary>
		private static ObserverStreamingEntry Held(SceneHandle poolScene, bool isPlayer)
		{
			ObserverStreamingEntry entry = new ObserverStreamingEntry(poolScene, isPlayer) { ProbeStarted = false };
			ObserverStreamingRegistry.AdoptProbe(entry);
			return entry;
		}

		private static void Spawn(ObserverStreamingEntry entry, SceneHandle scene)
		{
			entry.ProbeScene = scene;
			entry.ProbeStarted = true;
		}

		[Test]
		public void APlayerRegisteredBeforeItsSpawn_IsAViewerOnceSpawned()
		{
			SceneHandle pool = Scene(51);
			SceneHandle world = Scene(52);
			ObserverStreamingEntry npc = Npc(world);
			ObserverStreamingEntry player = Held(pool, true);

			// Its client takes seconds to load the scene, so many passes run first. They dropped it as despawned.
			for (int pass = 0; pass < 5; ++pass)
			{
				ObserverStreamingRegistry.RunPassCore();
			}
			LogAssert.AreEqual(2, ObserverStreamingRegistry.Count, "The player is still registered while it waits for its spawn.");
			LogAssert.IsNull(player.Group, "It is in no scene yet.");
			LogAssert.IsFalse(player.HasViewerMeasurement, "Nor measured: nobody has asked about it.");
			LogAssert.AreEqual(0, computedScenes.Count, "A player still loading is nobody's viewer.");
			AssertNoViewer(npc, "The NPC, with the player still loading");

			Spawn(player, world);
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(1, computedScenes.Count, "The player's scene is computed, so its NPCs are measured and look for enemies.");
			LogAssert.AreEqual(world, computedScenes[0], "The scene it was spawned in, not the pool's.");
			LogAssert.AreEqual(2, computedCounts[0], "The NPC and the player.");
			LogAssert.AreEqual(1, ObserverStreamingRegistry.SceneCount, "Nothing was ever filed in the pool's scene.");

			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(2, computedScenes.Count, "And it stays a viewer.");
		}

		[Test]
		public void AnNpcRegisteredBeforeItsSpawn_IsMeasuredWhereItSpawned()
		{
			SceneHandle world = Scene(54);
			Player(world);
			ObserverStreamingEntry npc = Held(Scene(53), false);
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.IsFalse(npc.HasViewerMeasurement, "Unmeasured, which the AI reads as a player being near, never as nobody.");

			Spawn(npc, world);
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.IsTrue(npc.HasViewerMeasurement, "Measured with the scene it spawned in.");
			LogAssert.AreEqual(2, computedCounts[1], "It is in the player's scene.");
		}

		[Test]
		public void AnObjectDestroyedBeforeItsSpawn_IsDropped()
		{
			ObserverStreamingEntry failedLoad = Held(Scene(55), true);
			failedLoad.ProbeLive = false;
			ObserverStreamingRegistry.RunPassCore();
			LogAssert.AreEqual(0, ObserverStreamingRegistry.Count, "A load that failed leaves nothing behind.");

			Held(Scene(55), true);
			ObserverStreamingRegistry.Clear();
			LogAssert.AreEqual(0, ObserverStreamingRegistry.Count, "Nor does a shutdown with a player still loading.");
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
}
