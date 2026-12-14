using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>What a town's people will do for somebody, by that somebody's standing with them.</summary>
	/// <remarks>Values are explicit: they may be logged and compared.</remarks>
	public enum SettlementAccessLevel : byte
	{
		/// <summary>An enemy: no service at all.</summary>
		Refused = 0,

		/// <summary>Neither friend nor enemy: served, at a surcharge on what they buy.</summary>
		Surcharged = 1,

		/// <summary>A friend: full service.</summary>
		Full = 2,
	}

	/// <summary>
	/// The service rule of settlements: a standing with the holders' faction below the neutral band is refused, inside it is
	/// surcharged, above it is served in full (<see cref="FactionStandingBands.NeutralBand"/>).
	/// </summary>
	public static class SettlementAccess
	{
		/// <summary>What a surcharged customer pays for what they buy, as a multiple of the price.</summary>
		public const float SurchargeMultiplier = 1.25f;

		/// <summary>The service a standing earns: below -NeutralBand refused, above NeutralBand full, else surcharged.</summary>
		public static SettlementAccessLevel ForStanding(int standing)
		{
			if (standing < -FactionStandingBands.NeutralBand)
			{
				return SettlementAccessLevel.Refused;
			}
			return standing > FactionStandingBands.NeutralBand ? SettlementAccessLevel.Full : SettlementAccessLevel.Surcharged;
		}

		/// <summary>
		/// A price with the surcharge on (<see cref="SurchargeMultiplier"/>), rounded up, in whole currency units, so a
		/// surcharged price is never below the plain one. A negative or zero price is returned as it is.
		/// </summary>
		public static long SurchargedPrice(long price)
		{
			if (price <= 0)
			{
				return price;
			}
			// price × 1.25, rounded up, without floating point: price + ceil(price / 4).
			return price + (price + 3) / 4;
		}

		/// <summary>The price a customer at <paramref name="level"/> pays: surcharged when <see cref="SettlementAccessLevel.Surcharged"/>, else the price.</summary>
		public static long PriceFor(SettlementAccessLevel level, long price)
			=> level == SettlementAccessLevel.Surcharged ? SurchargedPrice(price) : price;
	}
}
