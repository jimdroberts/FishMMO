using System.Collections.Generic;
using System.IO;
using FishMMO.Server.Implementation;
using FishMMO.Shared;
using NUnit.Framework;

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
