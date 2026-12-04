using FishMMO.Server.Implementation.World.SceneServer.Clock;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;

namespace FishMMO.UnitTests.Server
{
	/// <summary>
	/// The world clock's tick runs every server frame and almost always has nothing to do. Its database measurement is
	/// started through a lambda; with the lambda's captured locals declared in the tick itself, the compiler built their
	/// closure at the top of every call, which the live allocation profile showed at the tick rate. The start lives in its
	/// own method so an idle tick allocates nothing.
	/// </summary>
	[TestFixture]
	public class WorldClockHostTickAllocationTests
	{
		[Test]
		public void AnIdleTick_AllocatesNothing()
		{
			// No database: the first tick schedules the next check and returns; every later one is the idle path.
			var host = new WorldClockHost(null, null, 0L);
			host.Tick(0.016f);
			Assert.That(host.SecondsUntilCheck, Is.GreaterThan(1f), "the idle path was not reached");
			AllocationAssert.Nothing(() => host.Tick(0.0001f), "an idle world clock tick");
		}

		[Test]
		public void AnEmptyServer_PollsTheControlRowSlowly()
		{
			Assert.AreEqual(WorldClockHost.IdleControlPollSeconds, WorldClockHost.ControlPollFor(0));
			Assert.AreEqual(WorldClockHost.ControlPollSeconds, WorldClockHost.ControlPollFor(1));
			Assert.That(WorldClockHost.IdleControlPollSeconds, Is.GreaterThan(WorldClockHost.ControlPollSeconds));
			StringAssert.Contains("worldClockHost?.CheckNow();",
				System.IO.File.ReadAllText("Assets/FishMMO/Server/Implementation/World/SceneServer/SceneServer/SceneServerSystem.WorldClock.cs"),
				"an arriving player must read the control row at once, or a change made while idle reaches them up to a poll late");
		}
	}
}
