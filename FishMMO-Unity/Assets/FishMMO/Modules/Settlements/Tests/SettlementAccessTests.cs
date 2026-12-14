using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementAccess"/>: the service a standing earns, at the edges of the neutral band, and the surcharge.
	/// </summary>
	[TestFixture]
	public class SettlementAccessTests
	{
		[TestCase(-10000, SettlementAccessLevel.Refused)]
		[TestCase(-2501, SettlementAccessLevel.Refused)]
		[TestCase(-2500, SettlementAccessLevel.Surcharged)]
		[TestCase(0, SettlementAccessLevel.Surcharged)]
		[TestCase(2500, SettlementAccessLevel.Surcharged)]
		[TestCase(2501, SettlementAccessLevel.Full)]
		[TestCase(10000, SettlementAccessLevel.Full)]
		public void StandingBands(int standing, SettlementAccessLevel expected)
		{
			Assert.AreEqual(expected, SettlementAccess.ForStanding(standing));
		}

		[Test]
		public void TheBandsAreTheCoresNeutralBand()
		{
			Assert.AreEqual(2500, FactionStandingBands.NeutralBand);
			Assert.AreEqual(SettlementAccessLevel.Refused, SettlementAccess.ForStanding(-FactionStandingBands.NeutralBand - 1));
			Assert.AreEqual(SettlementAccessLevel.Full, SettlementAccess.ForStanding(FactionStandingBands.NeutralBand + 1));
		}

		[TestCase(0L, 0L)]
		[TestCase(1L, 2L)]
		[TestCase(4L, 5L)]
		[TestCase(5L, 7L)]
		[TestCase(100L, 125L)]
		[TestCase(101L, 127L)]
		public void TheSurchargeRoundsUp(long price, long surcharged)
		{
			Assert.AreEqual(surcharged, SettlementAccess.SurchargedPrice(price));
			Assert.AreEqual(1.25f, SettlementAccess.SurchargeMultiplier);
		}

		[Test]
		public void OnlyTheSurchargedPayMore()
		{
			Assert.AreEqual(125L, SettlementAccess.PriceFor(SettlementAccessLevel.Surcharged, 100L));
			Assert.AreEqual(100L, SettlementAccess.PriceFor(SettlementAccessLevel.Full, 100L));
			Assert.AreEqual(100L, SettlementAccess.PriceFor(SettlementAccessLevel.Refused, 100L));
		}
	}
}
