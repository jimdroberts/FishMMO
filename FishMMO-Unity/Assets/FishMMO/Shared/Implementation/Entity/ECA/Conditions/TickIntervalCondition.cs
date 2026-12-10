using System;
using UnityEngine;
using FishNet.Managing.Timing;
using FishNet.Object;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// Passes on one tick in every <see cref="IntervalSeconds"/> (or every <see cref="IntervalTicks"/>, when that is set),
	/// read from the event's <see cref="TickEventData"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// For triggers raised every tick, a region's <c>OnRegionStay</c> above all: an action there runs on every tick, so a
	/// "poison mist" doing one point a tick takes a point per tick of the clock and nothing between can be authored. This
	/// turns the stay into a pulse.
	/// </para>
	/// <para>
	/// The phase is the tick number itself, so every character in the region pulses on the same tick rather than each on
	/// its own schedule from the moment it walked in. Nothing is remembered between ticks, which is what lets one
	/// condition instance serve every character and every replay alike. The interval in seconds is counted in whole ticks of
	/// the initiator's clock (<see cref="TickTime.SecondsToTicks"/>), so both peers pulse on the same ticks.
	/// </para>
	/// <para>
	/// An event without tick data fails the condition (when the interval is above one tick): a pulse with no clock to pace
	/// it would otherwise fire on every call, which is the very thing it exists to stop.
	/// </para>
	/// </remarks>
	[Serializable]
	public class TickIntervalCondition : BaseCondition
	{
		/// <summary>Seconds between passes, used when <see cref="IntervalTicks"/> is zero. Zero (or less) passes every tick.</summary>
		[Tooltip("Seconds between passes; 1 is once a second. 0 passes every tick. Used when Interval Ticks is 0.")]
		[Min(0f)]
		public float IntervalSeconds = 1f;

		/// <summary>
		/// Ticks between passes, for a caller that means a tick count (a staff test region's pulse). Zero uses
		/// <see cref="IntervalSeconds"/>; one passes every tick.
		/// </summary>
		[Tooltip("Ticks between passes, overriding Interval Seconds. 0 uses Interval Seconds; 1 passes every tick.")]
		[Min(0)]
		public int IntervalTicks = 0;

		/// <inheritdoc />
		public override bool Evaluate(ICharacter initiator, EventData eventData)
		{
			int intervalTicks = ResolveIntervalTicks(IntervalTicks, IntervalSeconds, TickDeltaOf(initiator));
			return Passes(intervalTicks, eventData != null && eventData.TryGet(out TickEventData tick) ? tick.Tick.Value : (uint?)null);
		}

		/// <summary>
		/// The interval in ticks: <paramref name="intervalTicks"/> when it is above zero, otherwise
		/// <paramref name="intervalSeconds"/> as whole ticks of <paramref name="tickDelta"/>, rounded up (no clock counts as
		/// 30 ticks a second).
		/// </summary>
		public static int ResolveIntervalTicks(int intervalTicks, float intervalSeconds, float tickDelta)
		{
			return intervalTicks > 0 ? intervalTicks : TickTime.SecondsToTicks(intervalSeconds, tickDelta);
		}

		/// <summary>The tick length of <paramref name="initiator"/>'s clock, or zero when it has none.</summary>
		private static float TickDeltaOf(ICharacter initiator)
		{
			NetworkObject networkObject = initiator?.NetworkObject;
			TimeManager timeManager = networkObject is not null ? networkObject.TimeManager : null;
			return timeManager is not null ? (float)timeManager.TickDelta : 0f;
		}

		/// <summary>The rule on its own: whether <paramref name="tick"/> falls on the interval.</summary>
		/// <param name="intervalTicks">Ticks between passes.</param>
		/// <param name="tick">The event's tick, or null when it carried none.</param>
		public static bool Passes(int intervalTicks, uint? tick)
		{
			if (intervalTicks <= 1)
			{
				return true;
			}
			return tick.HasValue && tick.Value % (uint)intervalTicks == 0;
		}

		/// <inheritdoc />
		public override string GetTooltipContribution()
		{
			if (IntervalTicks > 1)
			{
				return $"Every {IntervalTicks} ticks";
			}
			if (IntervalTicks == 1 || !(IntervalSeconds > 0f))
			{
				return null;
			}
			return IntervalSeconds == 1f ? "Every second" : $"Every {IntervalSeconds:0.##} seconds";
		}
	}
}
