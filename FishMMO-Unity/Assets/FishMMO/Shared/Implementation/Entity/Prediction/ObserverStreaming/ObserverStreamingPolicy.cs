using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Tunables and pure decision functions for per-observer streaming: how far a character is
	/// visible from (scaled by local density), which observed characters a client receives at
	/// full rate, and what reduced rate the rest get.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Two levers, both server-side.</b> The first is the observer <i>range</i>: each object's
	/// <see cref="ObserverStreamingEntry.AppliedRange"/>, which its <see cref="ClassifiedDistanceInterestCondition"/>
	/// measures against, so its distance can be changed at runtime per character. It is left at the authored value by default — a crowd is bounded by
	/// <see cref="VisibilityBudget"/>, which cuts by relevance rather than by distance — but can
	/// still be shrunk with local density; see <see cref="RangeScaleAtHighDensity"/>.
	/// The second is the observer <i>cap</i>: of everything a client can see, only the
	/// <see cref="FullRateObserverCap"/> most relevant characters send every unreliable update;
	/// the rest are sent every Nth, with N chosen by distance. Relevance favours characters in
	/// combat, then party and guild members, then proximity.
	/// </para>
	/// <para>
	/// <b>The cap is inert.</b> There is no per-observer send filter for it to act through.
	/// The cap's intervals are still decided and recorded per observer (<see cref="ObserverStreamingEntry.GetEffectiveInterval"/>),
	/// but nothing applies them: every observer receives every update. The range and the visibility budget, which decide
	/// existence, are applied in full.
	/// </para>
	/// <para>
	/// Everything here is pure and static so it can be unit-tested without a network, and so the
	/// scene server can override the numbers from its configuration at startup
	/// (<see cref="ApplySetting"/>). Reliable sends are never rate limited — see
	/// <see cref="ShouldSendToObserver"/>.
	/// </para>
	/// </remarks>
	public static class ObserverStreamingPolicy
	{
		/// <summary>A distance band and the send interval (in ticks) applied inside it.</summary>
		public readonly struct LodBand
		{
			/// <summary>Band applies to distances up to and including this, in metres.</summary>
			public readonly float MaxDistance;
			/// <summary>Send every Nth unreliable update. 1 is full rate.</summary>
			public readonly byte Interval;

			public LodBand(float maxDistance, byte interval)
			{
				MaxDistance = maxDistance;
				Interval = interval < 1 ? (byte)1 : interval;
			}
		}

		// ── Observer cap ──

		/// <summary>
		/// How many observed characters a single client receives at full rate. Everyone else it
		/// can see is rate limited by <see cref="LodBands"/>.
		/// </summary>
		public static int FullRateObserverCap { get; set; } = 24;

		/// <summary>
		/// Relevance weight for a character currently in combat: at the default <see cref="DistanceWeight"/> over a 100 m
		/// range, a fight counts as 20 m nearer. Kept well below <see cref="DistanceWeight"/>, so nearness decides who the
		/// visibility budgets keep and the farthest character leaves first. At 120 it outweighed all of proximity: a monster
		/// fighting someone else at the edge of view outranked an idle one beside the viewer, so in a busy area the near
		/// monsters were the ones the budgets left out while the far fighters stayed. A fight the viewer is in is pinned
		/// (party, target, blows) and needs no weight.
		/// </summary>
		public static float CombatWeight { get; set; } = 10f;

		/// <summary>Relevance weight for a character in the viewer's party.</summary>
		public static float PartyWeight { get; set; } = 60f;

		/// <summary>Relevance weight for a character in the viewer's guild.</summary>
		public static float GuildWeight { get; set; } = 30f;

		/// <summary>
		/// Relevance weight for proximity: a character at distance 0 scores this, one at the
		/// viewer's full observer range scores 0.
		/// </summary>
		public static float DistanceWeight { get; set; } = 50f;

		// ── LOD rates ──

		/// <summary>
		/// Largest send interval, in ticks, any observer may be handed — by the cap bands here, by
		/// the engaged overflow, or by <c>NetworkTransformDistanceLod</c>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Mirrors the client's observed playback delay (<c>LagCompensationTick.SpectatorInterpolationTicks</c>, 2). The client
		/// buffers that many received goals before it starts moving and waits for that many again
		/// whenever the buffer runs dry, so an observer fed every Nth tick stands still for up to
		/// 2N ticks at every restart; and when the buffer overflows the client drops to the newest
		/// goals and snaps, a jump of everything it skipped. Both scale with the interval, which is
		/// how the 4- and 8-tick bands this table used to carry rendered as characters "teleporting"
		/// beyond the near field while the distance LOD's own table was being retuned to no effect.
		/// </para>
		/// <para>
		/// Every interval read out of this class is clamped to it. Raise it only together with the
		/// prefab interpolation (config key <c>ObserverMaxSendInterval</c>).
		/// </para>
		/// </remarks>
		public static byte MaxSendInterval { get; set; } = 2;

		private static readonly List<LodBand> lodBands = new List<LodBand>
		{
			new LodBand(float.PositiveInfinity, 2),
		};

		/// <summary>
		/// Distance bands applied to characters beyond the cap, ascending by distance. The last
		/// band should have an infinite distance so every character matches one. Intervals are
		/// clamped to <see cref="MaxSendInterval"/> when read.
		/// </summary>
		/// <remarks>
		/// One band by default: with the ceiling at 2 there is no room for the table to get coarser
		/// with distance, and bandwidth beyond the near field is <see cref="VisibilityBudget"/>'s
		/// job. The banding stays configurable (<c>ObserverLodBands</c>) for a deployment that
		/// raises the interpolation buffer.
		/// </remarks>
		public static IReadOnlyList<LodBand> LodBands => lodBands;

		/// <summary>Clamps a configured interval into [1, <see cref="MaxSendInterval"/>].</summary>
		public static byte ClampInterval(byte interval)
		{
			byte max = MaxSendInterval < 1 ? (byte)1 : MaxSendInterval;
			if (interval < 1)
			{
				return 1;
			}
			return interval > max ? max : interval;
		}

		/// <summary>Replaces the LOD bands. Bands are sorted by distance; an empty list means "never limit".</summary>
		public static void SetLodBands(IEnumerable<LodBand> bands)
		{
			lodBands.Clear();
			if (bands != null)
			{
				lodBands.AddRange(bands);
				lodBands.Sort((a, b) => a.MaxDistance.CompareTo(b.MaxDistance));
			}
		}

		// ── Density-scaled range ──

		/// <summary>Radius, in metres, within which other characters count towards local density.</summary>
		/// <remarks>
		/// The count is taken from a 3×3 block of cells this size — a deliberate superset of the
		/// disc, but roughly 2.9× its area, so <see cref="LowDensity"/> and <see cref="HighDensity"/>
		/// are reached by a crowd about a third as dense as their names suggest. That bias is part of
		/// why the shrink is off by default; anyone re-enabling it should calibrate against the box,
		/// not the radius.
		/// </remarks>
		public static float DensityRadius { get; set; } = 40f;

		/// <summary>
		/// Admitting range, metres, above which an object is ranked against every viewer in its scene rather than looked
		/// up in the registry's proximity grid (Titans, 1000 m). Performance only: the grid's cell is the widest range
		/// below this, so one Titan in the grid would make every viewer's query the whole scene.
		/// </summary>
		public static float WideRangeThreshold { get; set; } = 250f;

		/// <summary>Neighbour count at or below which a character keeps its full configured range.</summary>
		public static int LowDensity { get; set; } = 8;

		/// <summary>Neighbour count at or above which a character's range is fully scaled down.</summary>
		public static int HighDensity { get; set; } = 40;

		/// <summary>
		/// Fraction of the configured range applied at <see cref="HighDensity"/>. <b>1 disables the
		/// density shrink</b>, which is the default.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This was a third existence cull, and the weakest of the three. It hides by DISTANCE and
		/// per OBJECT — a character in a crowd loses range symmetrically towards everyone, including
		/// the viewers who most needed to see it — whereas <see cref="VisibilityBudget"/> hides by
		/// RELEVANCE and per VIEWER, bounding exactly the same quantity (pairs = viewers × budget)
		/// while keeping the party members, targets and opponents the shrink was blind to.
		/// </para>
		/// <para>
		/// With the budget in place the shrink bought no bandwidth a crowd could notice and cost the
		/// authored 100 m range: at scale 0.5 a busy town quietly became a 50 m world, then a 25 m
		/// one at the old floor, which is the culling the audit was asked to remove. The
		/// machinery stays — set <c>ObserverRangeScaleAtHighDensity</c> below 1 to bring it back for
		/// a deployment that measures a need for it.
		/// </para>
		/// </remarks>
		public static float RangeScaleAtHighDensity { get; set; } = 1f;

		/// <summary>
		/// Absolute floor on any scaled range, in metres, so combat never happens out of sight.
		/// Inert while <see cref="RangeScaleAtHighDensity"/> is 1.
		/// </summary>
		/// <remarks>
		/// Raised from 25 m with the shrink's retirement: 25 m was below every ability reach and
		/// below the engagement radius that lag compensation assumes, so a re-enabled shrink hitting
		/// its floor would have despawned characters from inside the range they were being shot at.
		/// The floor is now half the authored range rather than a quarter of it.
		/// </remarks>
		public static float MinimumRange { get; set; } = 50f;

		/// <summary>
		/// Radius, in metres, inside which a character's transform is sent to an observer at FULL
		/// rate regardless of any distance or cap throttling.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is what makes lag compensation honest. A throttled transform reaches the observer
		/// every 3, 6 or 8 ticks, and the client interpolates across that gap — so what it renders is
		/// a position that existed on no server tick, and no rewind can reproduce it. Inside this
		/// radius the observer receives every tick, so the pose it saw IS a tick sample and the
		/// rewind lands exactly on it.
		/// </para>
		/// <para>
		/// It is a floor, not the whole rule: <see cref="ResolveEngagementRange"/> widens it to cover
		/// a character's own longest ability, up to <see cref="EngagementRangeCeiling"/>. Everything
		/// beyond keeps the bandwidth saving, which is where most of it lives — exempting a 40 m disc
		/// out of a 100 m observer range leaves 84% of the observed area still throttled.
		/// </para>
		/// </remarks>
		public static float EngagementRange { get; set; } = 40f;

		/// <summary>
		/// Hard cap on how many CHARACTERS one viewer may observe at once.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The difference between this and <see cref="FullRateObserverCap"/> is existence versus
		/// fidelity. The full-rate cap slows the 25th character down; this one makes the 41st not
		/// exist on that client at all — no transform, no vitals, no buffs, no spawn. It is what
		/// bounds a client's cost in a town, where distance alone bounds nothing.
		/// </para>
		/// <para>
		/// Applies only to registered characters. Interactables, world items and scene objects are
		/// governed by their own distance conditions and are not budgeted — they are cheap and their
		/// absence is far more confusing than a missing distant stranger.
		/// </para>
		/// </remarks>
		public static int VisibilityBudget { get; set; } = 40;

		private static readonly Dictionary<ObserverClassification, int> visibilityBudgetOverrides =
			new Dictionary<ObserverClassification, int>(FishMMO.Core.KeyComparers.For<ObserverClassification>());

		/// <summary>
		/// The budget in force for <paramref name="classification"/>: the server override when one
		/// is configured, otherwise <paramref name="authored"/> from the condition asset.
		/// 0 means unlimited.
		/// </summary>
		/// <remarks>
		/// Every read of a classification's budget goes through here, so an operator's
		/// <c>ObserverVisibilityBudgets</c> entry and a designer's asset value can never disagree
		/// about which one is in force.
		/// </remarks>
		/// <param name="classification">The classification being budgeted.</param>
		/// <param name="authored">The value authored on the classification's condition asset.</param>
		public static int ResolveVisibilityBudget(ObserverClassification classification, int authored)
		{
			if (visibilityBudgetOverrides.TryGetValue(classification, out int configured))
			{
				return configured < 0 ? 0 : configured;
			}
			return authored < 0 ? 0 : authored;
		}

		/// <summary>Overrides one classification's budget. 0 is unlimited.</summary>
		public static void SetVisibilityBudget(ObserverClassification classification, int budget)
		{
			visibilityBudgetOverrides[classification] = budget < 0 ? 0 : budget;
		}

		/// <summary>Drops every per-classification override, restoring the authored asset values.</summary>
		public static void ClearVisibilityBudgetOverrides() => visibilityBudgetOverrides.Clear();

		/// <summary>True when <paramref name="classification"/> has a configured override.</summary>
		public static bool HasVisibilityBudgetOverride(ObserverClassification classification)
			=> visibilityBudgetOverrides.ContainsKey(classification);

		/// <summary>
		/// How far past <see cref="VisibilityBudget"/> an ALREADY VISIBLE character keeps its slot,
		/// as a fraction of the budget.
		/// </summary>
		/// <remarks>
		/// Rank hysteresis, not distance hysteresis. Two characters of near-identical score sitting
		/// either side of the boundary would otherwise swap every pass, and each swap is a spawn and
		/// a despawn — far more expensive than any rate change, and visible as flicker.
		/// </remarks>
		public static float VisibilityBudgetHysteresis { get; set; } = 0.25f;

		/// <summary>
		/// How many characters inside the engagement radius receive every tick.
		/// </summary>
		/// <remarks>
		/// The engagement exemption exists so lag compensation can rewind to a real tick sample, and
		/// without a budget it is unbounded: thirty players inside 40 m is thirty full-rate streams.
		/// The top entries by relevance keep every tick; the rest inside the radius fall to every
		/// second tick, which costs them a compensation accuracy of one tick — around 3 cm at walking
		/// speed, against the six ticks the distance band would otherwise have given them.
		/// </remarks>
		public static int EngagedFullRateBudget { get; set; } = 12;

		/// <summary>Interval applied to engaged characters beyond <see cref="EngagedFullRateBudget"/>. Clamped to <see cref="MaxSendInterval"/>.</summary>
		public static byte EngagedOverflowInterval
		{
			get => ClampInterval(engagedOverflowInterval);
			set => engagedOverflowInterval = value;
		}
		private static byte engagedOverflowInterval = 2;

		/// <summary>
		/// Hard ceiling on the engagement radius: no attack or ability in this project reaches
		/// further, so nothing beyond it can ever need tick-exact compensation.
		/// </summary>
		public static float EngagementRangeCeiling { get; set; } = 100f;

		/// <summary>
		/// Whether a viewer's target puts the viewer near combat (full send rate): only when the viewer may harm it, or it is
		/// already fighting. A friendly character under the crosshair is not a fight.
		/// </summary>
		public static bool TargetMeansCombat(bool targetInCombat, bool viewerMayHarm) => targetInCombat || viewerMayHarm;

		/// <summary>
		/// Metres added to a character's longest ability range when resolving its engagement radius,
		/// covering the ground both parties can close during the compensation window.
		/// </summary>
		/// <remarks>
		/// The rewind reaches up to <c>LagCompensationTick.MaximumCompensationTicks</c> into the past;
		/// at a closing speed of roughly 12 m/s that is a few metres, and a target that is about to
		/// come into range needs to already be at full rate when it does.
		/// </remarks>
		public static float EngagementRangeMargin { get; set; } = 10f;

		/// <summary>
		/// The full-rate radius for an observer whose longest usable ability reaches
		/// <paramref name="longestAbilityRange"/>.
		/// </summary>
		/// <remarks>
		/// Melee characters keep almost all of the LOD saving; a long-range caster pays for exactly
		/// the reach it has. Note that every ability authored today resolves to a range of 0
		/// (<c>Ability.Range</c> is <c>Speed * LifeTime</c>, and no template sets Speed), so the
		/// floor is currently doing all the work — this widens automatically once ranges are authored.
		/// </remarks>
		/// <param name="longestAbilityRange">Longest range among the character's known abilities.</param>
		/// <returns>The radius inside which throttling is suspended.</returns>
		public static float ResolveEngagementRange(float longestAbilityRange)
		{
			float wanted = longestAbilityRange > 0f ? longestAbilityRange + EngagementRangeMargin : 0f;
			float range = wanted > EngagementRange ? wanted : EngagementRange;
			if (range > EngagementRangeCeiling)
			{
				range = EngagementRangeCeiling;
			}
			return range < 0f ? 0f : range;
		}

		/// <summary>Range changes smaller than this, in metres, are not applied — avoids churning the observer rebuild.</summary>
		public static float RangeChangeThreshold { get; set; } = 2f;

		// ── Scheduling ──

		/// <summary>Ticks between scheduling passes. 15 is half a second at 30 Hz.</summary>
		public static uint RescheduleIntervalTicks { get; set; } = 15;

		/// <summary>
		/// True while the server is busy: who sees whom is settled half as often (<see cref="PassIntervalTicks"/>). Ranking the
		/// viewers and looking at the pairs is a fifth of a full server's work, and a crowd's answers seldom change in between.
		/// A blow still pins at once, whatever the pace. Set by the scene server from its measured load.
		/// </summary>
		public static bool IsBusy { get; set; }

		/// <summary>Ticks between scheduling passes now: <see cref="RescheduleIntervalTicks"/>, twice that while <see cref="IsBusy"/>.</summary>
		public static uint PassIntervalTicks => IsBusy ? RescheduleIntervalTicks * 2 : RescheduleIntervalTicks;

		/// <summary>
		/// Whether a ranking records the send interval it gives each pair (<see cref="ObserverStreamingEntry.GetEffectiveInterval"/>).
		/// Off: Nucleus sends an object to all who see it at one pace, so nothing reads them. The byte budget still counts with
		/// them when it decides who is left out.
		/// </summary>
		public static bool RecordsSendIntervals { get; set; }

		/// <summary>
		/// Spreads each scheduling pass over its <see cref="RescheduleIntervalTicks"/> ticks: the pass refreshes every entry,
		/// applies density and builds each scene's grid on its first tick, then ranks a share of the viewers on every tick
		/// until the last one, which publishes what readers see (nearest viewer distances, the pass's counts). Off runs the
		/// whole pass in one tick, as it always did: at 350 players walking in one crowd that was a ~40 ms tick every half second.
		/// Cfg ObserverSpreadPass (1/0).
		/// </summary>
		public static bool SpreadPass { get; set; } = true;

		/// <summary>
		/// Ranks each tick's viewers on the job worker threads, the main thread helping while it waits. Each viewer's ranking
		/// is independent, and what viewers share is applied on the main thread after, in order, so the result is the same
		/// either way. Cfg ObserverParallelRanking (1/0).
		/// </summary>
		public static bool ParallelRanking { get; set; } = true;

		/// <summary>Fewest viewers in a tick's batch worth handing to the workers. Cfg ObserverParallelMinimumViewers.</summary>
		public static int ParallelRankingMinimumViewers { get; set; } = 8;

		/// <summary>Viewers a worker takes at a time. Cfg ObserverParallelBatchSize.</summary>
		public static int ParallelRankingBatchSize { get; set; } = 2;

		/// <summary>
		/// Ticks a blow keeps the two characters pinned into each other's view (each side that is a player). 300 is ten
		/// seconds at 30 Hz: long enough to span the pauses of a fight, short enough that an attacker who ran away is let go.
		/// </summary>
		public static uint BlowMemoryTicks { get; set; } = 300;

		/// <summary>
		/// Metres from a caster within which observers are told of its casts and ability objects (CombatEffectAudience):
		/// activations, cast starts, and the hits, redirects and ends of what they launched. 0 = every observer. Everything that
		/// follows a start also reaches every player the start reached, so nothing launched on a screen is left without its end.
		/// </summary>
		public static float CombatEffectRange { get; set; } = 100f;

		// ── Byte budget ─────────────────────────────────────────────

		/// <summary>
		/// Bytes per second each viewer may spend on observed characters' unreliable updates (their transforms); 0 = no byte
		/// budget (counts and intervals alone, as before). See <see cref="FitByteBudget"/>.
		/// </summary>
		public static int ByteBudget { get; set; } = 0;

		/// <summary>
		/// Estimated bytes one unreliable update of an observed character costs its viewer. Read the real figure off the
		/// scene server's traffic breakdown (the NetworkTransform rows' average size) and set it here.
		/// </summary>
		public static int UpdateCostBytes { get; set; } = 16;

		/// <summary>
		/// Share of a full update's cost charged for a character that has not moved since the last pass: a still transform
		/// sends nothing after it settles, so charging it in full would hide crowds of idle characters for no saving.
		/// </summary>
		public static float IdleCostShare { get; set; } = 0.1f;

		/// <summary>One observed character in a viewer's byte budget, in priority order.</summary>
		public struct BudgetSlot
		{
			/// <summary>The interval the relevance rules gave it (1 = every tick).</summary>
			public byte DesiredInterval;
			/// <summary>Never dropped: party in reach, the viewer's target, an active fight.</summary>
			public bool Pinned;
			/// <summary>Within the viewer's engagement reach: kept at its desired interval (lag compensation's fidelity).</summary>
			public bool Engaged;
			/// <summary>Moved since the last pass (charged in full; a still one at <see cref="IdleCostShare"/>).</summary>
			public bool Moving;
			/// <summary>The viewer already observes it: it keeps its place against a budget widened by the hysteresis.</summary>
			public bool CurrentlyVisible;
			/// <summary>Out: inside the budget (else the viewer stops observing it).</summary>
			public bool Admitted;
			/// <summary>Out: the interval to send at.</summary>
			public byte Interval;
		}

		/// <summary>Bytes per second one observed character costs at <paramref name="interval"/>.</summary>
		public static float UpdateCostPerSecond(byte interval, bool moving, int tickRate)
		{
			float perSecond = UpdateCostBytes * (float)tickRate / Math.Max(1, (int)interval);
			return moving ? perSecond : perSecond * IdleCostShare;
		}

		/// <summary>
		/// Fits one viewer's observed characters (in priority order) into <paramref name="budgetBytesPerSecond"/>: who stays
		/// visible, then how often each is sent. Returns the bytes per second it plans to spend.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Visibility before fidelity.</b> First every character is charged at the slowest interval allowed
		/// (<paramref name="slowestInterval"/>), in priority order, so as many as possible stay visible; then the budget left
		/// over upgrades them, still in priority order, to the interval the relevance rules wanted. A greedy single pass would
		/// give the first few full rate and drop everyone else.
		/// </para>
		/// <para>
		/// <b>What is never cut.</b> Pinned characters are always admitted. Engaged characters are always admitted at their
		/// desired interval and charged first: lag compensation rewinds to the pose the viewer saw, so a character the viewer
		/// can hit is never slowed by the budget.
		/// </para>
		/// <para>
		/// <b>Hysteresis.</b> A character the viewer already sees is measured against the budget widened by
		/// <see cref="VisibilityBudgetHysteresis"/>, so one at the edge does not flicker in and out from pass to pass.
		/// </para>
		/// <para>
		/// <b>Priority order holds.</b> A character left out still counts against every less relevant one after it, as if it
		/// had been admitted. Skipping it instead let whatever came later and fit take the room: an idle far monster (charged
		/// its idle share) or a far one already in view (the widened budget) stayed while a nearer one that moved was left out,
		/// so the near monsters popped and the far ones did not. Now a less relevant character is only kept within the
		/// hysteresis band past the more relevant ones, never ahead of them.
		/// </para>
		/// </remarks>
		public static float FitByteBudget(List<BudgetSlot> slots, int budgetBytesPerSecond, int tickRate, byte slowestInterval)
		{
			byte slowest = (byte)Math.Max(1, (int)slowestInterval);
			float spent = 0f;
			// What the slots left out so far would have cost: charged to every later slot's test, never spent.
			float refused = 0f;
			float widened = budgetBytesPerSecond * (1f + Mathf.Max(0f, VisibilityBudgetHysteresis));
			// Engaged first: charged at their desired interval, never cut.
			for (int i = 0; i < slots.Count; ++i)
			{
				BudgetSlot slot = slots[i];
				if (!slot.Engaged)
				{
					continue;
				}
				byte desired = (byte)Math.Max(1, (int)slot.DesiredInterval);
				slot.Admitted = true;
				slot.Interval = desired;
				spent += UpdateCostPerSecond(desired, slot.Moving, tickRate);
				slots[i] = slot;
			}
			// Visibility: everyone else at the slowest interval, in priority order.
			for (int i = 0; i < slots.Count; ++i)
			{
				BudgetSlot slot = slots[i];
				if (slot.Engaged)
				{
					continue;
				}
				byte floor = (byte)Math.Max(slowest, (int)slot.DesiredInterval);
				float cost = UpdateCostPerSecond(floor, slot.Moving, tickRate);
				float limit = slot.CurrentlyVisible ? widened : budgetBytesPerSecond;
				// Measured with what the more relevant ones left out would have cost (see the remarks): priority order holds.
				if (slot.Pinned || spent + refused + cost <= limit)
				{
					slot.Admitted = true;
					slot.Interval = floor;
					spent += cost;
				}
				else
				{
					slot.Admitted = false;
					slot.Interval = floor;
					refused += cost;
				}
				slots[i] = slot;
			}
			// Fidelity: upgrade toward the desired interval with what is left, in priority order.
			for (int i = 0; i < slots.Count; ++i)
			{
				BudgetSlot slot = slots[i];
				if (slot.Engaged || !slot.Admitted || slot.DesiredInterval >= slot.Interval)
				{
					continue;
				}
				byte desired = (byte)Math.Max(1, (int)slot.DesiredInterval);
				float extra = UpdateCostPerSecond(desired, slot.Moving, tickRate) - UpdateCostPerSecond(slot.Interval, slot.Moving, tickRate);
				if (spent + extra <= budgetBytesPerSecond)
				{
					slot.Interval = desired;
					spent += extra;
					slots[i] = slot;
				}
			}
			return spent;
		}

		/// <summary>
		/// Relevance of an observed character to a viewer. Higher is more relevant.
		/// </summary>
		/// <param name="inCombat">Observed character is in combat.</param>
		/// <param name="sameParty">Observed character shares the viewer's party.</param>
		/// <param name="sameGuild">Observed character shares the viewer's guild.</param>
		/// <param name="distance">Distance from viewer to observed, in metres.</param>
		/// <param name="maxRange">Distance at which proximity contributes nothing.</param>
		public static float Score(bool inCombat, bool sameParty, bool sameGuild, float distance, float maxRange)
		{
			float score = 0f;
			if (inCombat) score += CombatWeight;
			if (sameParty) score += PartyWeight;
			if (sameGuild) score += GuildWeight;

			float proximity = maxRange > 0f ? 1f - Mathf.Clamp01(distance / maxRange) : 0f;
			score += DistanceWeight * proximity;
			return score;
		}

		/// <summary>
		/// Send interval, in ticks, for a character beyond the cap at the given distance.
		/// Returns 1 (full rate) when no band matches.
		/// </summary>
		public static byte LodInterval(float distance)
		{
			for (int i = 0; i < lodBands.Count; ++i)
			{
				if (distance <= lodBands[i].MaxDistance)
				{
					return ClampInterval(lodBands[i].Interval);
				}
			}
			return 1;
		}

		/// <summary>
		/// Observer range for a character with <paramref name="neighbourCount"/> other characters
		/// within <see cref="DensityRadius"/>: the full <paramref name="baseRange"/> at or below
		/// <see cref="LowDensity"/>, scaled linearly to <see cref="RangeScaleAtHighDensity"/> at
		/// <see cref="HighDensity"/>, never below <see cref="MinimumRange"/> (or the base range,
		/// whichever is smaller).
		/// </summary>
		public static float ScaledRange(float baseRange, int neighbourCount)
		{
			if (baseRange <= 0f)
			{
				return baseRange;
			}

			float t;
			if (HighDensity <= LowDensity)
			{
				t = neighbourCount > LowDensity ? 1f : 0f;
			}
			else
			{
				t = Mathf.Clamp01((neighbourCount - LowDensity) / (float)(HighDensity - LowDensity));
			}

			float scale = Mathf.Lerp(1f, Mathf.Clamp01(RangeScaleAtHighDensity), t);
			float scaled = baseRange * scale;
			float floor = Mathf.Min(MinimumRange, baseRange);
			return Mathf.Max(scaled, floor);
		}

		/// <summary>
		/// True when an update should be sent on <paramref name="tick"/> to an observer whose
		/// interval is <paramref name="interval"/>. <paramref name="phase"/> (typically the
		/// connection id) spreads different observers' send ticks so a cap of limited observers
		/// does not all fire on the same tick.
		/// </summary>
		public static bool ShouldSendThisTick(uint tick, byte interval, int phase)
		{
			if (interval <= 1)
			{
				return true;
			}
			return ((tick + (uint)(phase & 0xFFFF)) % interval) == 0u;
		}

		/// <summary>
		/// The whole per-observer send decision, as a pure function of its inputs. It is the rule
		/// <see cref="ObserverStreamingEntry.ShouldSendFramed"/> answers with, kept in one place
		/// for <c>ObserverStreamingEntry</c> and <c>NetworkTransformDistanceLod</c> alike, so there
		/// is one rule rather than two copies of it that can drift.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Truth table, first matching row wins:
		/// <list type="table">
		/// <item><description>reliable channel → send. The settle after a stop, a teleport, and the
		/// spawn baseline must reach every observer.</description></item>
		/// <item><description>owner → send. A transform its owner would discard is excluded before
		/// the filter runs; anything else the owner is entitled to.</description></item>
		/// <item><description>first send since this connection became an observer → send. The
		/// receiver's previous goal is the reliable spawn baseline, so a skipped first packet
		/// would make the next one carry N ticks of motion and play them in one, an N× lurch on
		/// every spawn into observation, every range entry and every budget re-admit. The rule is
		/// per observer, so it also covers an observer being ADDED.</description></item>
		/// <item><description>interval of 1 or 0 → send. Nothing is throttling this observer.</description></item>
		/// <item><description>otherwise → every <paramref name="interval"/>th tick, phase-shifted by
		/// <paramref name="clientId"/>.</description></item>
		/// </list>
		/// </para>
		/// </remarks>
		/// <param name="isReliable">True when the send goes out reliably.</param>
		/// <param name="isOwner">True when the recipient owns the object.</param>
		/// <param name="firstSendToObserver">True when nothing has been sent to this connection since it became an observer.</param>
		/// <param name="interval">Composed send interval for this observer; 1 is every tick.</param>
		/// <param name="tick">Server tick the send is happening on.</param>
		/// <param name="clientId">Recipient's client id, used as the modulo phase.</param>
		public static bool ShouldSendToObserver(bool isReliable, bool isOwner, bool firstSendToObserver, byte interval, uint tick, int clientId)
		{
			if (isReliable || isOwner || firstSendToObserver)
			{
				return true;
			}
			return ShouldSendThisTick(tick, interval, clientId);
		}

		/// <summary>
		/// Applies one <c>key=value</c> server setting. Unknown keys are ignored; malformed
		/// values are rejected. Returns true when a setting was applied.
		/// </summary>
		/// <remarks>
		/// Keys: <c>ObserverFullRateCap</c>, <c>ObserverCombatWeight</c>, <c>ObserverPartyWeight</c>,
		/// <c>ObserverGuildWeight</c>, <c>ObserverDistanceWeight</c>, <c>ObserverDensityRadius</c>,
		/// <c>ObserverLowDensity</c>, <c>ObserverHighDensity</c>, <c>ObserverRangeScaleAtHighDensity</c>,
		/// <c>ObserverMinimumRange</c>, <c>ObserverRescheduleTicks</c>, <c>ObserverEngagementRange</c>,
		/// <c>ObserverVisibilityBudget</c>, <c>ObserverVisibilityBudgetHysteresis</c>,
		/// <c>ObserverEngagedFullRateBudget</c>, <c>ObserverEngagementRangeCeiling</c>,
		/// <c>ObserverEngagementRangeMargin</c>, <c>ObserverMaxSendInterval</c>, and
		/// <c>ObserverLodBands</c> as <c>distance:interval,distance:interval,...</c>
		/// (e.g. <c>60:1,inf:2</c>; intervals above <see cref="MaxSendInterval"/> are clamped).
		/// </remarks>
		public static bool ApplySetting(string key, string value)
		{
			if (string.IsNullOrEmpty(key) || value == null)
			{
				return false;
			}

			switch (key)
			{
				case "ObserverFullRateCap": return TryInt(value, v => FullRateObserverCap = Math.Max(0, v));
				case "ObserverEngagementRange": return TryFloat(value, v => EngagementRange = Mathf.Max(0f, v));
				case "ObserverVisibilityBudget": return TryInt(value, v => VisibilityBudget = Math.Max(0, v));
				case "ObserverVisibilityBudgetHysteresis": return TryFloat(value, v => VisibilityBudgetHysteresis = Mathf.Max(0f, v));
				case "ObserverEngagedFullRateBudget": return TryInt(value, v => EngagedFullRateBudget = Math.Max(0, v));
				case "ObserverMaxSendInterval": return TryInt(value, v => MaxSendInterval = (byte)Mathf.Clamp(v, 1, 255));
				case "ObserverEngagementRangeCeiling": return TryFloat(value, v => EngagementRangeCeiling = Mathf.Max(0f, v));
				case "ObserverEngagementRangeMargin": return TryFloat(value, v => EngagementRangeMargin = Mathf.Max(0f, v));
				case "ObserverCombatWeight": return TryFloat(value, v => CombatWeight = v);
				case "ObserverPartyWeight": return TryFloat(value, v => PartyWeight = v);
				case "ObserverGuildWeight": return TryFloat(value, v => GuildWeight = v);
				case "ObserverDistanceWeight": return TryFloat(value, v => DistanceWeight = v);
				case "ObserverDensityRadius": return TryFloat(value, v => DensityRadius = Mathf.Max(1f, v));
				case "ObserverLowDensity": return TryInt(value, v => LowDensity = Math.Max(0, v));
				case "ObserverHighDensity": return TryInt(value, v => HighDensity = Math.Max(0, v));
				case "ObserverRangeScaleAtHighDensity": return TryFloat(value, v => RangeScaleAtHighDensity = Mathf.Clamp01(v));
				case "ObserverMinimumRange": return TryFloat(value, v => MinimumRange = Mathf.Max(0f, v));
				case "ObserverRescheduleTicks": return TryInt(value, v => RescheduleIntervalTicks = (uint)Math.Max(1, v));
				case "ObserverSpreadPass": return TryInt(value, v => SpreadPass = v != 0);
				case "ObserverParallelRanking": return TryInt(value, v => ParallelRanking = v != 0);
				case "ObserverParallelMinimumViewers": return TryInt(value, v => ParallelRankingMinimumViewers = System.Math.Max(1, v));
				case "ObserverParallelBatchSize": return TryInt(value, v => ParallelRankingBatchSize = System.Math.Max(1, v));
				case "ObserverBlowMemoryTicks": return TryInt(value, v => BlowMemoryTicks = (uint)Math.Max(0, v));
				case "ObserverCombatEffectRange": return TryFloat(value, v => CombatEffectRange = Mathf.Max(0f, v));
				case "ObserverMinimumVisibleTicks": return TryInt(value, v => ObserverStreamingRegistry.MinimumVisibleTicks = (uint)Math.Max(0, v));
				case "ObserverMinimumHiddenTicks": return TryInt(value, v => ObserverStreamingRegistry.MinimumHiddenTicks = (uint)Math.Max(0, v));
				case "ObserverHoldStandingMargin": return TryFloat(value, v => ObserverStreamingRegistry.HoldStandingMargin = Mathf.Clamp(v, 0f, 1f));
				case "ObserverLodBands": return TryParseLodBands(value);
				case "ObserverVisibilityBudgets": return TryParseVisibilityBudgets(value);
				case "ObserverByteBudget": return TryInt(value, v => ByteBudget = Math.Max(0, v));
				case "ObserverUpdateCostBytes": return TryInt(value, v => UpdateCostBytes = Math.Max(1, v));
				case "ObserverIdleCostShare": return TryFloat(value, v => IdleCostShare = Mathf.Clamp01(v));
				default: return false;
			}
		}

		private static bool TryInt(string value, Action<int> apply)
		{
			if (int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int v))
			{
				apply(v);
				return true;
			}
			return false;
		}

		private static bool TryFloat(string value, Action<float> apply)
		{
			if (float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
			{
				apply(v);
				return true;
			}
			return false;
		}

		private static bool TryParseLodBands(string value)
		{
			List<LodBand> bands = new List<LodBand>();
			foreach (string part in value.Split(','))
			{
				string[] pair = part.Trim().Split(':');
				if (pair.Length != 2)
				{
					return false;
				}
				float distance;
				string d = pair[0].Trim();
				if (string.Equals(d, "inf", StringComparison.OrdinalIgnoreCase))
				{
					distance = float.PositiveInfinity;
				}
				else if (!float.TryParse(d, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out distance))
				{
					return false;
				}
				if (!byte.TryParse(pair[1].Trim(), out byte interval))
				{
					return false;
				}
				bands.Add(new LodBand(distance, interval));
			}
			SetLodBands(bands);
			return true;
		}

		/// <summary>
		/// Parses <c>Classification:budget,Classification:budget,...</c> — e.g.
		/// <c>Player:40,Monster:30,Titan:0</c> — into per-classification overrides. 0 is unlimited.
		/// </summary>
		/// <remarks>
		/// All or nothing: a malformed entry leaves every override untouched, so a typo in one
		/// classification cannot silently apply the others and leave the server running a
		/// configuration nobody wrote.
		/// </remarks>
		private static bool TryParseVisibilityBudgets(string value)
		{
			Dictionary<ObserverClassification, int> parsed = new Dictionary<ObserverClassification, int>();
			foreach (string part in value.Split(','))
			{
				string trimmed = part.Trim();
				if (trimmed.Length == 0)
				{
					continue;
				}
				string[] pair = trimmed.Split(':');
				if (pair.Length != 2)
				{
					return false;
				}
				if (!Enum.TryParse(pair[0].Trim(), true, out ObserverClassification classification) ||
					!Enum.IsDefined(typeof(ObserverClassification), classification))
				{
					return false;
				}
				if (!int.TryParse(pair[1].Trim(), System.Globalization.NumberStyles.Integer,
						System.Globalization.CultureInfo.InvariantCulture, out int budget) ||
					budget < 0)
				{
					return false;
				}
				parsed[classification] = budget;
			}

			foreach (KeyValuePair<ObserverClassification, int> entry in parsed)
			{
				SetVisibilityBudget(entry.Key, entry.Value);
			}
			return true;
		}
	}
}
