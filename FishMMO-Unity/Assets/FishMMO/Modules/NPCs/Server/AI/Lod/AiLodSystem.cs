using System;
using System.Collections.Generic;
using FishMMO.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Decides every ticking brain's LOD tier from how far the nearest player is, once per pass.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Runs when the brain host has refreshed the shared <see cref="ViewerFeed"/> and the brains' positions and set
	/// <see cref="AiLodState.PassDue"/> (every <see cref="AiLodPassSettings.PassIntervalSeconds"/>). One pass replaces the
	/// look each brain used to take on its own every two seconds:
	/// </para>
	/// <list type="number">
	/// <item>every brain row is filed in a grid by its brain index (a move only when it changed cell);</item>
	/// <item>each player marks the brains within reach of it, so the cost follows players and the cells around them;
	/// the distance is the full three-dimensional one the observer registry measured, exact within the reach;</item>
	/// <item>each row resolves its tier from its own bands (<see cref="BrainSchedule.Resolve"/>); a row whose tier changed
	/// is queued to move to that tier's table and recorded in <see cref="AiLodState.Changes"/>, where the host runs the
	/// brain's transition (leash reset rules, agent wake, separation reset) on the main thread.</item>
	/// </list>
	/// <para>
	/// The honesty rule is kept: while <see cref="ViewerFeed.Known"/> is false (nothing records player positions) every
	/// brain is unmeasured and so Active, and nothing goes Dormant on an unanswered question. Engine-free; no engine object
	/// is read here.
	/// </para>
	/// </remarks>
	public sealed class AiLodSystem : GameSystem
	{
		/// <inheritdoc />
		public override SystemPhase Phase => SystemPhase.Input;

		/// <inheritdoc />
		public override int Order => 10;

		/// <inheritdoc />
		public override void Update(FishMMO.Core.World world, in TickContext tick)
		{
			if (!world.TryGetResource(out AiLodState state) || !state.PassDue)
			{
				return;
			}
			state.PassDue = false;
			RunPass(state, world.Tables);
		}

		/// <summary>One pass over the given state; the rule, callable without a scheduler. Moves are queued, not made.</summary>
		/// <param name="state">The LOD state.</param>
		/// <param name="tables">The world's tables.</param>
		public static void RunPass(AiLodState state, TableStorage tables)
		{
			if (tables == null || state.Tables == null)
			{
				return;
			}
			state.Passes++;
			ViewerFeed feed = state.Feed;
			bool known = feed != null && feed.Known;
			float reachSqr = File(state);
			float maxReach = state.Settings.MaxReach;
			reachSqr = Math.Min(reachSqr, maxReach * maxReach);
			if (known)
			{
				Measure(state, feed, (float)Math.Sqrt(reachSqr));
			}
			Resolve(state, tables, known, reachSqr);
		}

		/// <summary>Files every row in the grid, clears its nearest distance, and returns the squared reach the bands need.</summary>
		private static float File(AiLodState state)
		{
			float reachSqr = state.Settings.ViewDistanceSqr;
			SpatialGrid grid = state.Brains;
			float[] nearest = state.NearestByIndex;
			BrainPosition[] filed = state.PositionByIndex;
			Table[] all = state.Tables.All;
			for (int t = 0; t < all.Length; t++)
			{
				Table table = all[t];
				for (int b = 0; b < table.BlockCount; b++)
				{
					Span<BrainRef> refs = table.Column<BrainRef>(b);
					Span<BrainPosition> positions = table.Column<BrainPosition>(b);
					Span<BrainLodBands> bands = table.Column<BrainLodBands>(b);
					for (int i = 0; i < refs.Length; i++)
					{
						int index = refs[i].Index;
						if ((uint)index >= (uint)nearest.Length)
						{
							continue;
						}
						BrainPosition p = positions[i];
						grid.Set(index, p.X, p.Z, p.Partition);
						filed[index] = p;
						nearest[index] = float.PositiveInfinity;
						float far = MaxFinite(bands[i]);
						if (far > reachSqr)
						{
							reachSqr = far;
						}
					}
				}
			}
			return reachSqr;
		}

		/// <summary>Each player marks every brain within <paramref name="reach"/> of it in its own scene instance.</summary>
		private static void Measure(AiLodState state, ViewerFeed feed, float reach)
		{
			SpatialGrid grid = state.Brains;
			float[] nearest = state.NearestByIndex;
			BrainPosition[] filed = state.PositionByIndex;
			List<int> hits = state.Hits;
			for (int v = 0; v < feed.Count; v++)
			{
				ViewerPoint viewer = feed.Points[v];
				hits.Clear();
				grid.QueryCircle(viewer.X, viewer.Z, reach, hits, viewer.Partition);
				for (int h = 0; h < hits.Count; h++)
				{
					int index = hits[h];
					BrainPosition p = filed[index];
					float dx = p.X - viewer.X, dy = p.Y - viewer.Y, dz = p.Z - viewer.Z;
					float d2 = dx * dx + dy * dy + dz * dz;
					if (d2 < nearest[index])
					{
						nearest[index] = d2;
					}
				}
			}
		}

		/// <summary>
		/// Resolves each row's tier and writes its measurement, applies the Active cap, and queues a move for each change.
		/// </summary>
		/// <remarks>
		/// Two walks over the rows: the first resolves every tier from its bands and gathers the Active brains' distances, so
		/// the cap's cut-off is known before any move is queued; the second demotes the Active brains past it to Nearby and
		/// queues the changes.
		/// </remarks>
		private static void Resolve(AiLodState state, TableStorage tables, bool known, float reachSqr)
		{
			float[] nearest = state.NearestByIndex;
			BrainTier[] resolved = state.ResolvedByIndex;
			float[] activeDistances = state.ActiveDistances;
			int activeCount = 0;
			BrainTableSet set = state.Tables;
			Table[] all = set.All;
			for (int t = 0; t < all.Length; t++)
			{
				Table table = all[t];
				for (int b = 0; b < table.BlockCount; b++)
				{
					Span<BrainRef> refs = table.Column<BrainRef>(b);
					Span<BrainLodBands> bands = table.Column<BrainLodBands>(b);
					Span<BrainLod> lods = table.Column<BrainLod>(b);
					for (int i = 0; i < refs.Length; i++)
					{
						int index = refs[i].Index;
						if ((uint)index >= (uint)nearest.Length)
						{
							continue;
						}
						float d2 = known ? nearest[index] : float.PositiveInfinity;
						/* Nobody within the reach is an answer only for bands the reach covers: a band past it cannot be
						 * compared against a player the pass did not look for. */
						bool measured = known && !(float.IsPositiveInfinity(d2) && MaxFinite(bands[i]) > reachSqr);
						lods[i] = new BrainLod { NearestSqr = measured ? d2 : float.PositiveInfinity, Measured = measured ? (byte)1 : (byte)0 };
						BrainTier tier = BrainSchedule.Resolve(bands[i], measured, d2);
						resolved[index] = tier;
						if (tier == BrainTier.Active && activeCount < activeDistances.Length)
						{
							activeDistances[activeCount++] = lods[i].NearestSqr;
						}
					}
				}
			}

			// The cap only applies while positions are known: with none, every brain is honestly Active.
			int maxActive = state.Settings.MaxActive;
			bool capped = known && maxActive > 0 && activeCount > maxActive;
			float cutoff = capped ? ActiveCap.Cutoff(activeDistances, activeCount, maxActive) : float.PositiveInfinity;
			int keepAtCutoff = capped ? ActiveCap.KeptAtCutoff(activeDistances, activeCount, maxActive, cutoff) : 0;
			int demoted = 0;

			for (int t = 0; t < all.Length; t++)
			{
				Table table = all[t];
				int from = set.TierOf(table);
				AIStateKind kind = (AIStateKind)set.KindOf(table);
				for (int b = 0; b < table.BlockCount; b++)
				{
					ReadOnlySpan<Entity> entities = table.EntitiesIn(b);
					Span<BrainRef> refs = table.Column<BrainRef>(b);
					Span<BrainLod> lods = table.Column<BrainLod>(b);
					for (int i = 0; i < refs.Length; i++)
					{
						int index = refs[i].Index;
						if ((uint)index >= (uint)nearest.Length)
						{
							continue;
						}
						BrainTier tier = resolved[index];
						if (capped && tier == BrainTier.Active)
						{
							float d2 = lods[i].NearestSqr;
							// Farther than the cut-off, or past the brains the cut-off distance itself may keep.
							if (d2 > cutoff || (d2 == cutoff && keepAtCutoff-- <= 0))
							{
								tier = BrainTier.Nearby;
								demoted++;
							}
						}
						if ((int)tier == from)
						{
							continue;
						}
						// The same state kind in the new tier: the tier is one tag, the state the other.
						tables.QueueMove(entities[i], set.TableFor(tier, kind));
						state.Changes.Add(new BrainTierChange { Entity = entities[i], Index = index, From = (BrainTier)from, To = tier });
					}
				}
			}
			state.CappedLastPass = demoted;
			state.CappedTotal += demoted;
		}

		/// <summary>The largest finite band; 0 when every band is infinite (no LOD settings: always Active).</summary>
		private static float MaxFinite(in BrainLodBands bands)
		{
			float max = 0f;
			if (!float.IsInfinity(bands.ActiveSqr) && bands.ActiveSqr > max) max = bands.ActiveSqr;
			if (!float.IsInfinity(bands.NearbySqr) && bands.NearbySqr > max) max = bands.NearbySqr;
			if (!float.IsInfinity(bands.FarSqr) && bands.FarSqr > max) max = bands.FarSqr;
			return max;
		}
	}

	/// <summary>The Active cap's cut-off, apart from the pass so it can be pinned. Allocates nothing.</summary>
	public static class ActiveCap
	{
		/// <summary>
		/// The <paramref name="keep"/>-th smallest of the first <paramref name="count"/> distances: Active brains no farther
		/// than it keep full rate. Reorders <paramref name="distances"/> (a scratch buffer).
		/// </summary>
		/// <param name="distances">Squared distances; the first <paramref name="count"/> are used.</param>
		/// <param name="count">How many there are.</param>
		/// <param name="keep">How many keep full rate (at least 1, below <paramref name="count"/>).</param>
		/// <returns>The cut-off distance.</returns>
		public static float Cutoff(float[] distances, int count, int keep)
		{
			int k = keep - 1;
			int lo = 0, hi = count - 1;
			while (lo < hi)
			{
				float pivot = distances[(lo + hi) >> 1];
				int i = lo, j = hi;
				while (i <= j)
				{
					while (distances[i] < pivot) i++;
					while (distances[j] > pivot) j--;
					if (i <= j)
					{
						float swap = distances[i];
						distances[i] = distances[j];
						distances[j] = swap;
						i++;
						j--;
					}
				}
				if (k <= j) hi = j;
				else if (k >= i) lo = i;
				else break;
			}
			return distances[k];
		}

		/// <summary>
		/// How many brains exactly at <paramref name="cutoff"/> keep full rate: <paramref name="keep"/> less those strictly
		/// nearer, so ties at the cut-off do not let the cap be exceeded.
		/// </summary>
		public static int KeptAtCutoff(float[] distances, int count, int keep, float cutoff)
		{
			int nearer = 0;
			for (int i = 0; i < count; i++)
			{
				if (distances[i] < cutoff)
				{
					nearer++;
				}
			}
			return keep - nearer;
		}
	}
}
