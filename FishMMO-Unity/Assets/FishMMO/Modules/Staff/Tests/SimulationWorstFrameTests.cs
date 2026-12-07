using FishMMO.Server.Implementation.World.SceneServer;
using NUnit.Framework;

namespace FishMMO.UnitTests.Staff
{
	/// <summary>
	/// The simulation report's worst frame counts only after the load has settled: the first seconds after the window opens
	/// (new players' first visibility passes, their spawns going out) are reported apart, as the load's worst.
	/// </summary>
	[TestFixture]
	public class SimulationWorstFrameTests
	{
		[Test]
		public void Settle_IsTenSeconds_AtMostAQuarterOfTheRun()
		{
			Assert.AreEqual(10.0, StaffSystem.SettleSecondsFor(120.0), 1e-9);
			Assert.AreEqual(10.0, StaffSystem.SettleSecondsFor(3600.0), 1e-9);
			Assert.AreEqual(5.0, StaffSystem.SettleSecondsFor(20.0), 1e-9, "a short run keeps three quarters of itself for the steady state");
			Assert.AreEqual(0.0, StaffSystem.SettleSecondsFor(0.0), 1e-9);
		}

		[Test]
		public void Report_GivesTheWorstAfterLoad_AndTheLoadsWorstApart()
		{
			string text = StaffSystem.DescribeWorstFrames(settled: true, settleSeconds: 10.0, steadyWorst: 0.0312, loadWorst: 0.0611);
			StringAssert.StartsWith("worst 31.2 ms after load", text);
			StringAssert.Contains("from 10 s in", text);
			StringAssert.Contains("the load's worst 61.1 ms", text);
		}

		[Test]
		public void Report_SaysSo_WhenTheRunEndedBeforeTheLoadSettled()
		{
			string text = StaffSystem.DescribeWorstFrames(settled: false, settleSeconds: 10.0, steadyWorst: 0.0611, loadWorst: 0.0);
			StringAssert.StartsWith("worst 61.1 ms, all of it in the load", text);
		}

		[Test]
		public void Report_SaysWhetherTheServerHadToCatchUp()
		{
			Assert.AreEqual("never had to catch up", StaffSystem.DescribeCatchUp(settled: true, frames: 0, mostTicks: 0));
			Assert.AreEqual("caught up in 4 frames (at most 3 ticks in one)", StaffSystem.DescribeCatchUp(settled: true, frames: 4, mostTicks: 3));
			StringAssert.Contains("not counted", StaffSystem.DescribeCatchUp(settled: false, frames: 4, mostTicks: 3));
		}
	}
}
