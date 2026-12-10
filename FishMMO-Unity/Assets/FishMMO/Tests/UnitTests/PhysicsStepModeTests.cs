using System.Collections.Generic;
using System.IO;
using FishMMO.Server.Implementation;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Stage 1b of the connection plan: the scene server stops stepping physics. The tick timer showed a full
	/// PhysicsScene.Simulate per hosted scene holding the main thread for about 7.5 ms a tick at 20 players while doing
	/// next to nothing (no dynamic bodies anywhere); now moved colliders are synced once a tick and scene teleporters,
	/// the only trigger users, are polled. PhysicsStep=Simulate in SceneServer.cfg brings the old step back.
	/// </summary>
	[TestFixture]
	public class PhysicsStepModeTests
	{
		private PhysicsTicker.StepMode before;

		[SetUp]
		public void SetUp() => before = PhysicsTicker.Mode;

		[TearDown]
		public void TearDown() => PhysicsTicker.Configure(before.ToString());

		[TestCase(null, PhysicsTicker.StepMode.Simulate)]
		[TestCase("", PhysicsTicker.StepMode.Simulate)]
		[TestCase("SyncOnly", PhysicsTicker.StepMode.SyncOnly)]
		[TestCase("nonsense", PhysicsTicker.StepMode.Simulate)]
		[TestCase(" synconly ", PhysicsTicker.StepMode.SyncOnly)]
		[TestCase("Simulate", PhysicsTicker.StepMode.Simulate)]
		[TestCase(" simulate ", PhysicsTicker.StepMode.Simulate)]
		public void TheSetting_PicksTheMode_SimulateUnlessItSaysSyncOnly(string value, PhysicsTicker.StepMode expected)
		{
			Assert.AreEqual(expected, PhysicsTicker.Configure(value));
			Assert.AreEqual(expected, PhysicsTicker.Mode);
		}

		[Test]
		public void TeleportersPoll_ExactlyWhenPhysicsIsNotStepped()
		{
			PhysicsTicker.Configure("SyncOnly");
			Assert.IsTrue(SceneTeleporter.PollWithoutPhysics, "no step, no trigger callbacks: the server polls");
			PhysicsTicker.Configure("Simulate");
			Assert.IsFalse(SceneTeleporter.PollWithoutPhysics, "a stepped world fires the trigger itself: polling would fire twice");
		}

		[Test]
		public void APoll_FiresOncePerEntry_NotEveryTickInside()
		{
			string a = "a", b = "b", c = "c";
			var entered = new List<string>();

			SceneTeleporter.Entered(new List<string>(), new List<string> { a }, entered);
			CollectionAssert.AreEqual(new[] { a }, entered, "a steps in");

			SceneTeleporter.Entered(new List<string> { a }, new List<string> { a, b }, entered);
			CollectionAssert.AreEqual(new[] { b }, entered, "a is still inside and does not fire again; b enters");

			SceneTeleporter.Entered(new List<string> { a, b }, new List<string> { b }, entered);
			CollectionAssert.IsEmpty(entered, "leaving fires nothing");

			SceneTeleporter.Entered(new List<string> { b }, new List<string> { a, b, c }, entered);
			CollectionAssert.AreEqual(new[] { a, c }, entered, "stepping back in fires again, in the order found");
		}

		/// <summary>A 1 m thick teleporter (the thinnest, a dungeon entrance) across the x axis, 4 m wide and 3 m tall.</summary>
		private static readonly SceneTeleporter.SweepBox ThinGate =
			new SceneTeleporter.SweepBox(new Vector3(0f, 1.5f, 0f), Quaternion.identity, new Vector3(0.5f, 1.5f, 2f));

		/// <summary>A standing character's capsule (0.3 m radius, 1.6 m tall) as world half extents.</summary>
		private static readonly Vector3 Capsule = new Vector3(0.3f, 0.8f, 0.3f);

		private static void Poll(SceneTeleporter.SweptEntries<string> entries, List<string> entered, string who, float x, bool overlapping = false, bool teleporting = false)
		{
			entries.Begin();
			entries.Note(who, new Vector3(x, 0.8f, 0f), Capsule, overlapping, teleporting, ThinGate);
			entries.End(entered);
		}

		/// <summary>
		/// A GM flying at 20 ticks a second moves 1.8 m a tick: from x = -0.9 to x = 0.9 across a gate spanning -0.5..0.5, its
		/// 0.3 m capsule touching the gate at neither poll. The move passed through the box, so it enters, once.
		/// </summary>
		[Test]
		public void AFastMover_ThatSkipsTheBoxBetweenPolls_EntersOnce()
		{
			var entries = new SceneTeleporter.SweptEntries<string>();
			var entered = new List<string>();

			Poll(entries, entered, "gm", -2.7f);
			CollectionAssert.IsEmpty(entered, "approaching");
			Poll(entries, entered, "gm", -0.9f);
			CollectionAssert.IsEmpty(entered, "just before the gate: not touching it");
			Poll(entries, entered, "gm", 0.9f);
			CollectionAssert.AreEqual(new[] { "gm" }, entered, "1.8 m later, past it: the move went through");
			Poll(entries, entered, "gm", 2.7f);
			CollectionAssert.IsEmpty(entered, "flying on beyond it does not fire again");
			Poll(entries, entered, "gm", 4.5f);
			CollectionAssert.IsEmpty(entered, "nor later");
		}

		/// <summary>A pass that ends inside the box fires on that poll and not again while the character stays inside.</summary>
		[Test]
		public void ASweptEntry_ThenStandingInside_DoesNotFireTwice()
		{
			var entries = new SceneTeleporter.SweptEntries<string>();
			var entered = new List<string>();

			Poll(entries, entered, "rider", -2f);
			Poll(entries, entered, "rider", 0.6f);
			CollectionAssert.AreEqual(new[] { "rider" }, entered, "swept in (the overlap missed it this poll)");
			Poll(entries, entered, "rider", 0.2f, overlapping: true);
			CollectionAssert.IsEmpty(entered, "now seen inside: already counted");
			Poll(entries, entered, "rider", 0.2f, overlapping: true);
			CollectionAssert.IsEmpty(entered, "still inside");
		}

		/// <summary>A teleport across the gate is a jump, not travel: it never passes through the box on the way.</summary>
		[Test]
		public void ALongJump_AcrossTheBox_DoesNotEnter()
		{
			var entries = new SceneTeleporter.SweptEntries<string>();
			var entered = new List<string>();

			Poll(entries, entered, "traveller", -3f);
			Poll(entries, entered, "traveller", 3f);
			CollectionAssert.IsEmpty(entered, "6 m in one tick is longer than any tick's travel: a teleport");

			Poll(entries, entered, "traveller", -1.5f, teleporting: true);
			Poll(entries, entered, "traveller", 1.5f);
			CollectionAssert.IsEmpty(entered, "a teleporting character is not remembered, so its jump is no segment");

			LogAssert.IsTrue(SceneTeleporter.IsSweptEntry(new Vector3(-3f, 0.8f, 0f), new Vector3(3f, 0.8f, 0f), Capsule, ThinGate, 50f),
				"the same segment counts when the bound allows it");
			LogAssert.IsFalse(SceneTeleporter.IsSweptEntry(new Vector3(-30f, 0.8f, 0f), new Vector3(30f, 0.8f, 0f), Capsule, ThinGate, SceneTeleporter.MaxSweepStepMeters));
		}

		/// <summary>Leaving the box, passing beside it, and a character forgotten when it was not near on the last poll.</summary>
		[Test]
		public void LeavingOrMissingTheBox_DoesNotEnter()
		{
			LogAssert.IsFalse(SceneTeleporter.SegmentEntersBox(new Vector3(0f, 0.8f, 0f), new Vector3(1.8f, 0.8f, 0f), ThinGate, Capsule), "starting inside: leaving");
			LogAssert.IsFalse(SceneTeleporter.SegmentEntersBox(new Vector3(-1f, 0.8f, 3f), new Vector3(0.9f, 0.8f, 3f), ThinGate, Capsule), "beside it (3 m off its middle, 2 m half width + 0.3 m radius)");
			LogAssert.IsTrue(SceneTeleporter.SegmentEntersBox(new Vector3(-1f, 0.8f, 2.2f), new Vector3(0.9f, 0.8f, 2.2f), ThinGate, Capsule), "its edge, within the character's radius");
			LogAssert.IsFalse(SceneTeleporter.SegmentEntersBox(new Vector3(-1f, 0.8f, 0f), new Vector3(-0.9f, 0.8f, 0f), ThinGate, Capsule), "short of it");

			// Turned a quarter about y, the same box lies along x: a move along x beside it now passes through it lengthwise.
			var turned = new SceneTeleporter.SweepBox(ThinGate.Center, Quaternion.Euler(0f, 90f, 0f), ThinGate.HalfExtents);
			LogAssert.IsFalse(SceneTeleporter.SegmentEntersBox(new Vector3(-1f, 0.8f, 0f), new Vector3(0.8f, 0.8f, 0f), turned, Capsule), "starts inside the turned box");
			LogAssert.IsTrue(SceneTeleporter.SegmentEntersBox(new Vector3(0f, 0.8f, -1.5f), new Vector3(0f, 0.8f, 0.3f), turned, Capsule), "across the turned box's thin side");

			var entries = new SceneTeleporter.SweptEntries<string>();
			var entered = new List<string>();
			Poll(entries, entered, "walker", -1f);
			entries.Clear();
			Poll(entries, entered, "walker", 0.9f);
			CollectionAssert.IsEmpty(entered, "no position from the last poll (no player near, volume off): nothing to sweep");
			entries.Begin();
			entries.End(entered);
			LogAssert.AreEqual(0, entries.Remembered, "a character not seen on a poll is forgotten by it");
		}

		[Test]
		public void TheTicker_SyncsOncePerTick_AndStepsSyncOnlyScenesOccasionally()
		{
			string ticker = File.ReadAllText("Assets/FishMMO/Server/Implementation/PhysicsTicker.cs");
			StringAssert.Contains("Physics.SyncTransforms();", ticker, "colliders moved by transform are synced for queries");
			StringAssert.Contains("SceneTeleporter.PollAll();", ticker);
			StringAssert.Contains("if (tick != lastSyncTick)", ticker, "one sync serves every hosted scene");
			StringAssert.Contains("if ((tick + stagger) % interval == 0u)", ticker, "SyncOnly scenes still step occasionally, staggered so they never step on the same tick");
			StringAssert.Contains("if (Mode == StepMode.Simulate)", ticker);

			string sceneServer = File.ReadAllText("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.cs");
			StringAssert.Contains("PhysicsTicker.Configure(physicsStep)", sceneServer, "the mode comes from SceneServer.cfg PhysicsStep");
		}
	}
}
