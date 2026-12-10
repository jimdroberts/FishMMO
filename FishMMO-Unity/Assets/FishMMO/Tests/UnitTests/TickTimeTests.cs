using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary><see cref="TickTime"/>: seconds as whole ticks, the same span in seconds at any tick rate.</summary>
	[TestFixture]
	public class TickTimeTests
	{
		[TestCase(20f, 30, 600)]
		[TestCase(20f, 20, 400)]
		[TestCase(0.4f, 30, 12)]
		[TestCase(0.4f, 20, 8)]
		[TestCase(0.6f, 20, 12)]
		[TestCase(1f, 20, 20)]
		[TestCase(0.2f, 30, 6)]
		[TestCase(0.33f, 20, 7)]
		[TestCase(0.01f, 20, 1)]
		public void WholeSpans_LandOnTheirTick_AndPartsRoundUp(float seconds, int rate, int expected)
		{
			Assert.AreEqual(expected, TickTime.SecondsToTicks(seconds, 1f / rate));
		}

		[TestCase(0f)]
		[TestCase(-1f)]
		[TestCase(float.NaN)]
		public void NoSpan_IsNoTicks(float seconds)
		{
			Assert.AreEqual(0, TickTime.SecondsToTicks(seconds, 1f / 30f));
		}

		[Test]
		public void NoClock_CountsThirtyASecond()
		{
			Assert.AreEqual(30, TickTime.SecondsToTicks(1f, 0f));
			Assert.AreEqual(30, TickTime.TicksPerSecond(0f));
			Assert.AreEqual(20, TickTime.TicksPerSecond(1f / 20f));
		}
	}
}
