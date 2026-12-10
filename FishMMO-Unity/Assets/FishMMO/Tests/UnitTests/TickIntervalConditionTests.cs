using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="TickIntervalCondition"/>: an interval authored in seconds pulses on whole ticks of the clock, the same span
	/// in seconds at any tick rate, still on the tick number itself.
	/// </summary>
	[TestFixture]
	public class TickIntervalConditionTests
	{
		[TestCase(30, 30)]
		[TestCase(20, 20)]
		public void TheShippedSecond_IsThirtyTicksAtThirty_AndTwentyAtTwenty(int ticksPerSecond, int expectedTicks)
		{
			var condition = new TickIntervalCondition();
			Assert.AreEqual(1f, condition.IntervalSeconds, "a second by default");
			Assert.AreEqual(0, condition.IntervalTicks, "no tick count by default");
			Assert.AreEqual(expectedTicks,
				TickIntervalCondition.ResolveIntervalTicks(condition.IntervalTicks, condition.IntervalSeconds, 1f / ticksPerSecond));
		}

		[Test]
		public void ATickCount_OverridesTheSeconds()
		{
			Assert.AreEqual(7, TickIntervalCondition.ResolveIntervalTicks(7, 1f, 1f / 20f));
			Assert.AreEqual(1, TickIntervalCondition.ResolveIntervalTicks(1, 1f, 1f / 20f), "one tick passes every tick");
		}

		[Test]
		public void NoSeconds_PassesEveryTick()
		{
			Assert.AreEqual(0, TickIntervalCondition.ResolveIntervalTicks(0, 0f, 1f / 20f));
			Assert.IsTrue(TickIntervalCondition.Passes(TickIntervalCondition.ResolveIntervalTicks(0, 0f, 1f / 20f), 7u));
		}

		[Test]
		public void AtTwentyTicksASecond_ASecondPulsesOnEveryTwentiethTickNumber()
		{
			int interval = TickIntervalCondition.ResolveIntervalTicks(0, 1f, 1f / 20f);
			int passes = 0;
			for (uint tick = 1; tick <= 60; tick++)
			{
				if (TickIntervalCondition.Passes(interval, tick))
				{
					passes++;
					Assert.AreEqual(0u, tick % 20u, $"tick {tick}");
				}
			}
			Assert.AreEqual(3, passes, "three seconds, three pulses");
		}

		/// <summary>An initiator with no clock counts the second at 30 ticks a second, as the condition always pulsed.</summary>
		[Test]
		public void Evaluate_WithNoClock_PulsesEveryThirtiethTick()
		{
			var condition = new TickIntervalCondition();
			Assert.IsTrue(condition.Evaluate(null, At(60u)));
			Assert.IsFalse(condition.Evaluate(null, At(61u)));
			Assert.IsFalse(condition.Evaluate(null, At(80u)), "not on a twentieth tick");
			Assert.IsTrue(condition.Evaluate(null, At(90u)));
			Assert.IsFalse(condition.Evaluate(null, new EventData(null)), "no tick, no pulse");
		}

		private static EventData At(uint tick)
		{
			var eventData = new EventData(null);
			eventData.Add(new TickEventData(null, new PredictionTick(tick)));
			return eventData;
		}
	}
}
