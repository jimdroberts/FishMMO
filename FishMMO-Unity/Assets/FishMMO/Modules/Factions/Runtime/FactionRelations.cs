using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// How every faction stands toward every other, as a standing on the same -10000..10000 scale players earn on: worked
	/// out from the template data alone, so no matrix is authored and adding a faction is adding one asset.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The score.</b> <see cref="BaselineLimit"/> for a faction with itself. Otherwise 10000 less
	/// <see cref="FalloffPerUnit"/> per unit of distance between the two in affinity space
	/// (<see cref="FactionTemplate.Affinity"/>: Order..Chaos, Civilised..Wild, Light..Dark; the distance is taken to a
	/// hundredth), plus, when their kin differ, the lore bond between their kin groups (<see cref="FactionKinTemplate.Bonds"/>)
	/// and both sides' dispositions (the lawless sit near -4000 and so are hostile to nearly everyone), plus the bond between
	/// the two factions (<see cref="FactionTemplate.Bonds"/>, to the other faction or to its whole kin). Bonds and
	/// dispositions are in standing units. Symmetric: either side may declare a bond, and a bond declared on both sides
	/// counts the first side's only.
	/// </para>
	/// <para>
	/// <b>Fitting the range.</b> The sum is softened (<see cref="Soften"/>): up to <see cref="Knee"/> either way it is kept,
	/// beyond it is squeezed so that <see cref="SoftSpan"/> lands on <see cref="BaselineLimit"/>. So no race starts at the
	/// very ends: the last 2000 each way is earned only, and the strongest bonds still differ rather than all piling onto one
	/// value. When either kin is neutral to others, the result is scaled into the neutral band (order kept).
	/// </para>
	/// <para>
	/// <b>As a standing.</b> The score is the standing a member of one faction starts with toward the other
	/// (<see cref="BaselineStanding"/>): above <see cref="FactionTemplate.NeutralBand"/> allied, below its negation hostile.
	/// </para>
	/// <para>
	/// <b>Determinism.</b> Integer arithmetic over integer positions (the one square root is of an exact integer below
	/// 2^53, which IEEE rounds the same on every peer), so the server and every client derive the same table from the
	/// same assets and nothing about relations ever travels.
	/// </para>
	/// <para>
	/// <b>Cache.</b> The table for every loaded faction is built once, on first use after a faction loads or unloads, into
	/// an immutable snapshot that readers on any thread share without locking.
	/// </para>
	/// </remarks>
	public static class FactionRelations
	{
		/// <summary>The furthest a derived standing goes either way, and a faction's standing with itself: the last
		/// stretch to <see cref="FactionTemplate.Maximum"/> is earned only.</summary>
		public const int BaselineLimit = 8000;

		/// <summary>Up to this either way a relation is kept as summed; beyond it is squeezed toward <see cref="BaselineLimit"/>.</summary>
		public const int Knee = 6000;

		/// <summary>The summed relation that lands on <see cref="BaselineLimit"/> (anything past it too).</summary>
		public const int SoftSpan = 16000;

		/// <summary>Standing lost per unit of distance in affinity space.</summary>
		public const int FalloffPerUnit = 85;

		/// <summary>How many of a faction's closest allies and worst enemies a kill moves (see <see cref="StrongestAllies"/>).</summary>
		public const int StrongestCount = 6;

		private sealed class Snapshot
		{
			public int SourceCount;
			public FactionTemplate[] All;
			public Dictionary<int, int> IndexOf;
			public short[] Scores;
			public FactionTemplate[][] Allies;
			public FactionTemplate[][] Enemies;
		}

		private static volatile Snapshot current;
		private static readonly object buildLock = new object();
		private static readonly FactionTemplate[] none = Array.Empty<FactionTemplate>();

		/// <summary>Forgets the table; it is rebuilt on next use. Called whenever a faction loads or unloads.</summary>
		public static void Invalidate()
		{
			current = null;
		}

		/// <summary>Every loaded faction, by kin (display order, then name) and then name.</summary>
		public static IReadOnlyList<FactionTemplate> All => Current().All;

		/// <summary>The relation between two factions as a standing, within <see cref="BaselineLimit"/> (0 when either is missing).</summary>
		public static int Score(FactionTemplate a, FactionTemplate b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			if (ReferenceEquals(a, b))
			{
				return BaselineLimit;
			}
			Snapshot snapshot = Current();
			if (snapshot.IndexOf.TryGetValue(a.ID, out int ia) && snapshot.IndexOf.TryGetValue(b.ID, out int ib) &&
				ReferenceEquals(snapshot.All[ia], a) && ReferenceEquals(snapshot.All[ib], b))
			{
				return snapshot.Scores[ia * snapshot.All.Length + ib];
			}
			// A faction outside the cache (a test's, an editor preview's): worked out directly.
			return Compute(a, b);
		}

		/// <summary>The standing a member of <paramref name="from"/> starts with toward <paramref name="to"/>: their <see cref="Score"/>.</summary>
		public static int BaselineStanding(FactionTemplate from, FactionTemplate to)
		{
			return Score(from, to);
		}

		/// <summary>The relation between two factions as an alliance level (the baseline standing's band).</summary>
		public static FactionAllianceLevel Level(FactionTemplate a, FactionTemplate b)
		{
			return LevelForScore(Score(a, b));
		}

		/// <summary>A score's alliance level: above <see cref="FactionTemplate.NeutralBand"/> allied, below its negation hostile.</summary>
		public static FactionAllianceLevel LevelForScore(int score)
		{
			return score > FactionTemplate.NeutralBand ? FactionAllianceLevel.Ally
				: score < -FactionTemplate.NeutralBand ? FactionAllianceLevel.Enemy
				: FactionAllianceLevel.Neutral;
		}

		/// <summary>
		/// Fits a summed relation into the range: kept up to <see cref="Knee"/> either way, beyond it squeezed so that
		/// <see cref="SoftSpan"/> lands on <see cref="BaselineLimit"/> (and nothing passes it). Sign kept.
		/// </summary>
		public static int Soften(long raw)
		{
			long magnitude = raw < 0 ? -raw : raw;
			if (magnitude > Knee)
			{
				magnitude = Math.Min(BaselineLimit, Knee + (magnitude - Knee) * (BaselineLimit - Knee) / (SoftSpan - Knee));
			}
			return (int)(raw < 0 ? -magnitude : magnitude);
		}

		/// <summary>
		/// A faction's closest allies (other factions only, highest score first, at most <see cref="StrongestCount"/>):
		/// those a kill of one of its members also costs standing with.
		/// </summary>
		public static IReadOnlyList<FactionTemplate> StrongestAllies(FactionTemplate faction)
		{
			Snapshot snapshot = Current();
			return faction != null && snapshot.IndexOf.TryGetValue(faction.ID, out int i) ? snapshot.Allies[i] : none;
		}

		/// <summary>A faction's worst enemies (lowest score first, at most <see cref="StrongestCount"/>): those a kill of one of its members earns standing with.</summary>
		public static IReadOnlyList<FactionTemplate> StrongestEnemies(FactionTemplate faction)
		{
			Snapshot snapshot = Current();
			return faction != null && snapshot.IndexOf.TryGetValue(faction.ID, out int i) ? snapshot.Enemies[i] : none;
		}

		/// <summary>The score worked out from the two templates, without the cache (see the class remarks).</summary>
		public static int Compute(FactionTemplate a, FactionTemplate b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			if (ReferenceEquals(a, b))
			{
				return BaselineLimit;
			}
			long dx = a.Affinity.x - b.Affinity.x;
			long dy = a.Affinity.y - b.Affinity.y;
			long dz = a.Affinity.z - b.Affinity.z;
			// The distance in hundredths of a unit, as an exact integer square root.
			long distance = ISqrt((dx * dx + dy * dy + dz * dz) * 10000L);
			long score = FactionTemplate.Maximum - distance * FalloffPerUnit / 100;

			FactionKinTemplate kinA = a.Kin;
			FactionKinTemplate kinB = b.Kin;
			bool sameKin = kinA != null && ReferenceEquals(kinA, kinB);
			if (!sameKin)
			{
				score += KinBond(kinA, kinB);
				score += a.Disposition + b.Disposition + (kinA != null ? kinA.Disposition : 0) + (kinB != null ? kinB.Disposition : 0);
			}
			score += FactionBond(a, b);
			int standing = Soften(score);
			if (!sameKin && ((kinA != null && kinA.NeutralToOthers) || (kinB != null && kinB.NeutralToOthers)))
			{
				// Scaled into the neutral band (inside its edge), so the order among outsiders is kept.
				standing = standing * NeutralToOthersReach / BaselineLimit;
			}
			return standing;
		}

		/// <summary>The furthest a kin neutral to others stands from anyone outside it, inside the neutral band.</summary>
		public const int NeutralToOthersReach = FactionTemplate.NeutralBand - 100;

		/// <summary>The floor of the square root of a non-negative integer, exactly, on every peer.</summary>
		public static long ISqrt(long value)
		{
			if (value <= 0)
			{
				return 0;
			}
			long root = (long)Math.Sqrt(value);
			while (root * root > value)
			{
				--root;
			}
			while ((root + 1) * (root + 1) <= value)
			{
				++root;
			}
			return root;
		}

		/// <summary>The bond between two kin groups: the first's to the second if it declares one, else the second's to the first.</summary>
		public static int KinBond(FactionKinTemplate a, FactionKinTemplate b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			if (TryKinBond(a, b, out int shift) || TryKinBond(b, a, out shift))
			{
				return shift;
			}
			return 0;
		}

		/// <summary>The bond between two factions: the first's to the second if it declares one, else the second's to the first.</summary>
		public static int FactionBond(FactionTemplate a, FactionTemplate b)
		{
			if (TryFactionBond(a, b, out int shift) || TryFactionBond(b, a, out shift))
			{
				return shift;
			}
			return 0;
		}

		private static bool TryKinBond(FactionKinTemplate from, FactionKinTemplate to, out int shift)
		{
			if (from.Bonds != null)
			{
				for (int i = 0; i < from.Bonds.Count; ++i)
				{
					if (ReferenceEquals(from.Bonds[i].Kin, to))
					{
						shift = from.Bonds[i].Shift;
						return true;
					}
				}
			}
			shift = 0;
			return false;
		}

		private static bool TryFactionBond(FactionTemplate from, FactionTemplate to, out int shift)
		{
			shift = 0;
			if (from?.Bonds == null || to == null)
			{
				return false;
			}
			bool found = false;
			for (int i = 0; i < from.Bonds.Count; ++i)
			{
				FactionBond bond = from.Bonds[i];
				if (bond.Faction != null)
				{
					if (ReferenceEquals(bond.Faction, to))
					{
						shift = bond.Shift;
						return true;
					}
				}
				else if (!found && bond.Kin != null && ReferenceEquals(bond.Kin, to.Kin))
				{
					shift = bond.Shift;
					found = true;
				}
			}
			return found;
		}

		/// <summary>The kin-then-name order of <see cref="All"/>.</summary>
		public static int CompareForDisplay(FactionTemplate a, FactionTemplate b)
		{
			int ka = a.Kin != null ? a.Kin.DisplayOrder : int.MaxValue;
			int kb = b.Kin != null ? b.Kin.DisplayOrder : int.MaxValue;
			if (ka != kb)
			{
				return ka.CompareTo(kb);
			}
			int byKin = string.CompareOrdinal(a.Kin != null ? a.Kin.name : string.Empty, b.Kin != null ? b.Kin.name : string.Empty);
			return byKin != 0 ? byKin : string.CompareOrdinal(a.name, b.name);
		}

		private static Snapshot Current()
		{
			Dictionary<int, FactionTemplate> cache = FactionTemplate.GetCache<FactionTemplate>();
			int count = cache != null ? cache.Count : 0;
			Snapshot snapshot = current;
			if (snapshot != null && snapshot.SourceCount == count)
			{
				return snapshot;
			}
			lock (buildLock)
			{
				snapshot = current;
				if (snapshot != null && snapshot.SourceCount == count)
				{
					return snapshot;
				}
				snapshot = Build(cache, count);
				current = snapshot;
				return snapshot;
			}
		}

		private static Snapshot Build(Dictionary<int, FactionTemplate> cache, int count)
		{
			var list = new List<FactionTemplate>(count);
			if (cache != null)
			{
				foreach (FactionTemplate faction in cache.Values)
				{
					if (faction != null)
					{
						list.Add(faction);
					}
				}
			}
			list.Sort(CompareForDisplay);
			FactionTemplate[] all = list.ToArray();
			int n = all.Length;
			var indexOf = new Dictionary<int, int>(n, FishMMO.Core.KeyComparers.Int);
			for (int i = 0; i < n; ++i)
			{
				indexOf[all[i].ID] = i;
			}
			var scores = new short[n * n];
			for (int i = 0; i < n; ++i)
			{
				scores[i * n + i] = BaselineLimit;
				for (int j = i + 1; j < n; ++j)
				{
					short score = (short)Compute(all[i], all[j]);
					scores[i * n + j] = score;
					scores[j * n + i] = score;
				}
			}
			var allies = new FactionTemplate[n][];
			var enemies = new FactionTemplate[n][];
			var order = new List<int>(n);
			for (int i = 0; i < n; ++i)
			{
				order.Clear();
				for (int j = 0; j < n; ++j)
				{
					if (j != i)
					{
						order.Add(j);
					}
				}
				int row = i * n;
				// Highest first; ties by the display order so every peer picks the same few.
				order.Sort((x, y) => scores[row + y] != scores[row + x] ? scores[row + y].CompareTo(scores[row + x]) : x.CompareTo(y));
				allies[i] = Pick(all, order, scores, row, s => s > FactionTemplate.NeutralBand, fromEnd: false);
				enemies[i] = Pick(all, order, scores, row, s => s < -FactionTemplate.NeutralBand, fromEnd: true);
			}
			return new Snapshot { SourceCount = count, All = all, IndexOf = indexOf, Scores = scores, Allies = allies, Enemies = enemies };
		}

		private static FactionTemplate[] Pick(FactionTemplate[] all, List<int> order, short[] scores, int row, Func<int, bool> keep, bool fromEnd)
		{
			var picked = new List<FactionTemplate>(StrongestCount);
			for (int k = 0; k < order.Count && picked.Count < StrongestCount; ++k)
			{
				int j = order[fromEnd ? order.Count - 1 - k : k];
				if (!keep(scores[row + j]))
				{
					break;
				}
				picked.Add(all[j]);
			}
			return picked.ToArray();
		}
	}
}
