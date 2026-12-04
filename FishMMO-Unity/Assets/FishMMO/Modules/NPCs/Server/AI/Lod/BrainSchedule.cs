namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The scheduling rules the brain host applies to each tier row every network tick, as pure functions so they can be
	/// pinned against the brain's own counters.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A brain used to count network ticks to its AI tick (<c>aiTickCounter</c>, started at <c>staggerID % T</c>), count
	/// AI ticks (<c>AiTickIndex</c>), and run its pipeline when <c>(AiTickIndex + staggerID / T) % interval == 0</c>, where
	/// <c>T</c> is network ticks per AI tick and <c>interval</c> the tier's interval in AI ticks. Those two gates together
	/// are one: the pipeline runs on network tick <c>t</c> exactly when <c>(t + staggerID) % (T * interval) == 0</c>,
	/// because <c>staggerID % T + (staggerID / T) * T</c> is <c>staggerID</c>. The host keeps one network tick count and
	/// asks that, so a brain keeps no counters of its own and the spread over ticks is the one the counters gave.
	/// </para>
	/// </remarks>
	public static class BrainSchedule
	{
		/// <summary>True when a brain with <paramref name="stagger"/> runs its pipeline on network tick <paramref name="tick"/>.</summary>
		/// <param name="tick">The host's network tick count.</param>
		/// <param name="stagger">The brain's stagger slot (not negative).</param>
		/// <param name="period">Network ticks between runs at its tier: AI tick length times the tier's interval.</param>
		/// <returns>Whether it thinks this tick.</returns>
		public static bool IsDue(long tick, int stagger, int period)
		{
			return period > 0 && (tick + stagger) % period == 0;
		}

		/// <summary>Network ticks between runs at <paramref name="tier"/>; 0 for Dormant, which never runs.</summary>
		public static int PeriodOf(in BrainCadence cadence, BrainTier tier)
		{
			switch (tier)
			{
				case BrainTier.Active: return cadence.ActivePeriod;
				case BrainTier.Nearby: return cadence.NearbyPeriod;
				case BrainTier.Far: return cadence.FarPeriod;
				default: return 0;
			}
		}

		/// <summary>
		/// The cadence of a brain with <paramref name="stagger"/> and <paramref name="ticksPerAiUpdate"/> network ticks per AI
		/// tick, at the given tier intervals (in AI ticks, each at least 1).
		/// </summary>
		public static BrainCadence CadenceOf(int stagger, int ticksPerAiUpdate, int activeInterval, int nearbyInterval, int farInterval)
		{
			int t = ticksPerAiUpdate < 1 ? 1 : ticksPerAiUpdate;
			return new BrainCadence
			{
				Stagger = stagger < 0 ? -stagger : stagger,
				ActivePeriod = t * (activeInterval < 1 ? 1 : activeInterval),
				NearbyPeriod = t * (nearbyInterval < 1 ? 1 : nearbyInterval),
				FarPeriod = t * (farInterval < 1 ? 1 : farInterval),
			};
		}

		/// <summary>
		/// Whether a player may see the brain: within <paramref name="viewSqr"/>, or unmeasured (an unanswered question never
		/// lets a body stop).
		/// </summary>
		public static bool WithinView(in BrainLod lod, float viewSqr)
		{
			return lod.Measured == 0 || lod.NearestSqr <= viewSqr;
		}

		/// <summary>
		/// Whether the brain rests: Dormant, or Far with nobody within view. The same rule as
		/// <c>AIController.ShouldRest</c>.
		/// </summary>
		public static bool Rests(BrainTier tier, bool withinView)
		{
			return tier == BrainTier.Dormant || (tier == BrainTier.Far && !withinView);
		}

		/// <summary>
		/// The tier a measurement calls for: Active when unmeasured, otherwise the innermost band holding the nearest
		/// player, Dormant past them all. The same rule as <c>AIController.ResolveLodTier</c> over <c>AILodSettings.GetTier</c>.
		/// </summary>
		public static BrainTier Resolve(in BrainLodBands bands, bool measured, float nearestSqr)
		{
			if (!measured)
			{
				return BrainTier.Active;
			}
			if (nearestSqr <= bands.ActiveSqr) return BrainTier.Active;
			if (nearestSqr <= bands.NearbySqr) return BrainTier.Nearby;
			if (nearestSqr <= bands.FarSqr) return BrainTier.Far;
			return BrainTier.Dormant;
		}

		/// <summary>What the host does with one row this network tick.</summary>
		public struct Step
		{
			/// <summary>Step the body (agent, swimming, facing, aim), resting or not.</summary>
			public bool Body;

			/// <summary>Whether the body rests (an idle resting body parks its agent; one with a path still walks).</summary>
			public bool Resting;

			/// <summary>Run the brain's pipeline.</summary>
			public bool Think;

			/// <summary>The network ticks the run covers.</summary>
			public int Period;
		}

		/// <summary>
		/// One row's work on network tick <paramref name="tick"/>. A resting body whose agent is parked is skipped: for it the
		/// body step does nothing (no path, nothing to park), so the host need not touch the brain at all.
		/// </summary>
		public static Step Plan(BrainTier tier, long tick, in BrainCadence cadence, in BrainLod lod, in BrainBody body, float viewSqr)
		{
			bool resting = Rests(tier, tier == BrainTier.Far && WithinView(lod, viewSqr));
			int period = PeriodOf(cadence, tier);
			return new Step
			{
				Body = !resting || body.AgentParked == 0,
				Resting = resting,
				Think = tier != BrainTier.Dormant && IsDue(tick, cadence.Stagger, period),
				Period = period,
			};
		}
	}
}
