using NUnit.Framework;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// The brain host's once-a-minute cost line: what it samples, when it is due, and that an interval starts clean.
	/// </summary>
	public class AIBrainHostTimingsTests
	{
		[Test]
		public void SingleCalls_AreTimedOnOneTickInThirtyTwo()
		{
			int sampled = 0;
			for (int tick = 1; tick <= 320; tick++)
			{
				if (AIBrainHostTimings.IsSampleTick(tick))
				{
					sampled++;
				}
			}
			Assert.AreEqual(10, sampled);
		}

		[TestCase(30, 1795, 1800)]
		[TestCase(20, 1195, 1200)]
		public void ASummary_IsDueAfterAMinuteOfTicks(int ticksPerSecond, int fewest, int most)
		{
			var timings = new AIBrainHostTimings();
			int ticks = 0;
			while (!timings.Advance(1f / ticksPerSecond))
			{
				ticks++;
				Assert.Less(ticks, 2000, "never came due");
			}
			Assert.That(ticks, Is.InRange(fewest, most), "a minute in seconds, whatever the tick rate");
		}

		[Test]
		public void NoBrains_NoLine()
		{
			var timings = new AIBrainHostTimings();
			timings.AddHostTick(100);
			Assert.IsNull(timings.Summarize(new int[4], 0));
		}

		[Test]
		public void TheLine_CountsTiersAndCalls_ThenTheNextIntervalStartsClean()
		{
			var timings = new AIBrainHostTimings();
			for (int i = 0; i < 1800; i++)
			{
				timings.Advance(1f / 30f);
			}
			timings.AgentsParked = 7;
			for (int i = 0; i < 600; i++)
			{
				timings.CountBody(i % 2 == 0, 10);
			}
			timings.CountThink(true, 20);
			timings.AddHostTick(50);
			timings.Paths = new NpcMovementSystem.PathCounts
			{
				Complete = 90, Partial = 25, Failed = 5, Long = 11,
				NodesInTick = 1800 * 40, NodesBetweenTicks = 1800 * 30, NodesUnreached = 1800 * 20,
			};

			string line = timings.Summarize(new[] { 3, 4, 5, 6 }, 2);
			StringAssert.Contains("AI brains: 20 (active 3, nearby 4, far 5, dormant 6)", line);
			StringAssert.Contains("self-scheduled 2, agents parked 7", line);
			StringAssert.Contains("body steps 10/s", line);
			StringAssert.Contains("brain runs 0/s", line);
			StringAssert.Contains("paths: 2.0/s (25 part way, 5 failed, 11 long)", line);
			StringAssert.Contains("for goals not reached", line);

			timings.Advance(1f);
			string next = timings.Summarize(new[] { 1, 0, 0, 0 }, 0);
			StringAssert.Contains("body steps 0/s", next);
			StringAssert.DoesNotContain("µs each", next);
		}
	}
}
