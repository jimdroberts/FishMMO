using System;
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// The factions a character with standings of its own (a player) stands with: what two players are judged by. It starts
	/// as the character's race alone and changes with what they do, so an orc who turns on the horde leaves its side and
	/// joins the side of those they have won over.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Who is in it.</b> The home faction (the baseline: a player's race) while the character is still allied with it,
	/// which outweighs everyone else on the side two to one (and six of them at least), and every faction the character has
	/// BECOME allied with, counted once. A faction the home is allied with anyway adds nothing: it is already part of where the home stands. A character who has
	/// lost their home and won nobody over has an empty side.
	/// </para>
	/// <para>
	/// <b>How two sides stand</b> (<see cref="Relation"/>). Each toward the other: the relation between the factions of the
	/// two sides (<see cref="FactionRelations"/>), averaged by weight, with each of the other side's factions shifted by
	/// what this character has personally done to it (<see cref="DeedShift"/> per band crossed, so the killer of elves is
	/// the elves' enemy whatever side they are on). The lower of the two counts: hostility from either side is war. Two
	/// characters who have earned nothing stand exactly as their races do.
	/// </para>
	/// <para>
	/// <b>Only what observers hold.</b> It reads which band each earned row is in (allied, neutral, hostile) and the coarse
	/// number with each group (<see cref="FactionGroupStanding.Step"/>), never exact values, because that is all a client is
	/// told about another player. The server and every client therefore reach the same answer from what each already holds.
	/// </para>
	/// <para>Immutable: built when a standing changes band, and safe to share between threads.</para>
	/// </remarks>
	public sealed class FactionSide
	{
		/// <summary>
		/// The least the home faction counts for, where a won-over faction counts for one. Beyond it the home counts twice
		/// everyone else together (<see cref="HomeWeightFor"/>): a kill raises whole groups, a hundred factions or more, and
		/// a soldier's victories for their own people must not dilute them out of their own side.
		/// </summary>
		public const int MinimumHomeWeight = 6;

		/// <summary>What the home faction counts for beside <paramref name="joined"/> won-over ones.</summary>
		public static int HomeWeightFor(int joined) => Math.Max(MinimumHomeWeight, 2 * joined);

		/// <summary>What one band of personal standing (neutral to hostile, hostile to neutral...) is worth toward a faction.</summary>
		public const int DeedShift = 2 * FactionTemplate.NeutralBand;

		private readonly FactionRelations.Snapshot table;
		private readonly FactionTemplate[] members;
		private readonly int[] weights;
		private readonly int totalWeight;

		/// <summary>Bands moved from the home's relation, by faction ID; null when nothing has moved.</summary>
		private Dictionary<int, int> deeds;

		/// <summary>This side's regard for every faction in the table, by its place there.</summary>
		private readonly int[] regard;

		/// <summary>Each member's place in the table, or -1.</summary>
		private readonly int[] places;

		/// <summary>What each group counts for on this side, by its place in the table; made when a kill first asks.</summary>
		private int[] groupWeights;

		private int groupWeightTotal;

		private string names;

		/// <summary>The faction it started from, or null.</summary>
		public FactionTemplate Home { get; }

		/// <summary>The factions on this side: the home first while it holds, then the won-over ones in display order.</summary>
		public IReadOnlyList<FactionTemplate> Members => members;

		/// <summary>False once a faction has loaded or unloaded since it was built: relations may differ.</summary>
		internal bool IsCurrent => ReferenceEquals(table, FactionRelations.Current());

		private FactionSide(FactionTemplate home, Dictionary<int, Faction> earned, Dictionary<int, FactionGroupStanding> groups)
		{
			table = FactionRelations.Current();
			Home = home;

			// Steps by the group's place in the table; null when no kill has moved a name a whole step.
			int[] steps = null;
			if (groups != null)
			{
				foreach (FactionGroupStanding group in groups.Values)
				{
					int place = table.GroupPlace(group.Group);
					if (place >= 0 && group.Step != 0)
					{
						(steps ??= new int[table.Groups.Length])[place] = group.Step;
					}
				}
			}

			bool homeHolds = home != null;
			List<FactionTemplate> joined = null;
			void Judge(FactionTemplate faction, Faction row)
			{
				int place = steps != null ? table.GroupPlace(faction.Kin) : -1;
				int baseline = FactionRelations.BaselineStanding(home, faction);
				int held = row != null ? FactionController.ObserverStandIn(FactionController.StandingSign(row.Value)) : baseline;
				int before = FactionController.StandingSign(baseline);
				int now = FactionController.StandingSign(held + (place >= 0 ? steps[place] * FactionGroupStanding.StepSize : 0));
				if (now == before)
				{
					return;
				}
				deeds ??= new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);
				deeds[faction.ID] = now - before;
				if (ReferenceEquals(faction, home))
				{
					homeHolds = false;
				}
				else if (now > 0)
				{
					(joined ??= new List<FactionTemplate>()).Add(faction);
				}
			}

			if (steps != null)
			{
				foreach (FactionTemplate faction in table.All)
				{
					Faction row = null;
					earned?.TryGetValue(faction.ID, out row);
					Judge(faction, row);
				}
			}
			else if (earned != null)
			{
				foreach (Faction row in earned.Values)
				{
					if (row?.Template != null)
					{
						Judge(row.Template, row);
					}
				}
			}
			joined?.Sort(FactionRelations.CompareForDisplay);

			int first = homeHolds ? 1 : 0;
			members = new FactionTemplate[first + (joined != null ? joined.Count : 0)];
			weights = new int[members.Length];
			if (homeHolds)
			{
				members[0] = home;
				weights[0] = HomeWeightFor(members.Length - 1);
			}
			for (int i = first; i < members.Length; ++i)
			{
				members[i] = joined[i - first];
				weights[i] = 1;
			}
			for (int i = 0; i < weights.Length; ++i)
			{
				totalWeight += weights[i];
			}

			places = new int[members.Length];
			for (int i = 0; i < members.Length; ++i)
			{
				places[i] = table.Index(members[i]);
			}
			// Two unearned sides are their races' relation and need none of this (see Relation), so it waits for a deed.
			if (deeds != null)
			{
				regard = new int[table.All.Length];
				for (int i = 0; i < regard.Length; ++i)
				{
					regard[i] = WorkOutRegard(table.All[i], i);
				}
			}
		}

		/// <summary>This side's regard for a faction: its members' relation with it by weight, shifted by what this character has done to it.</summary>
		private int WorkOutRegard(FactionTemplate faction, int place)
		{
			long sum = 0;
			for (int i = 0; i < members.Length; ++i)
			{
				sum += (long)weights[i] * (places[i] >= 0 && place >= 0 ? table.At(places[i], place) : FactionRelations.Score(members[i], faction));
			}
			long value = totalWeight > 0 ? sum / totalWeight : 0;
			if (deeds != null && deeds.TryGetValue(faction.ID, out int bands))
			{
				value += bands * DeedShift;
			}
			return (int)Math.Max(FactionTemplate.Minimum, Math.Min(FactionTemplate.Maximum, value));
		}

		/// <summary>The side of a character whose unearned standings are <paramref name="home"/>'s and whose earned ones are <paramref name="earned"/>.</summary>
		/// <param name="groups">What kills have done to its name with each group; may be null.</param>
		public static FactionSide Of(FactionTemplate home, Dictionary<int, Faction> earned, Dictionary<int, FactionGroupStanding> groups = null)
		{
			return new FactionSide(home, earned, groups);
		}

		/// <summary>How two sides stand, as a standing: the lower of each one's regard for the other. Symmetric.</summary>
		public static int Relation(FactionSide a, FactionSide b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			// Two characters as they were created: their races' relation, which is what the sums below come to.
			if (a.deeds == null && b.deeds == null)
			{
				return FactionRelations.Score(a.Home, b.Home);
			}
			return Math.Min(Toward(a, b), Toward(b, a));
		}

		private static int Toward(FactionSide from, FactionSide to)
		{
			if (to.totalWeight == 0)
			{
				return 0;
			}
			bool known = from.regard != null && ReferenceEquals(from.table, to.table);
			long sum = 0;
			for (int i = 0; i < to.members.Length; ++i)
			{
				int place = to.places[i];
				sum += (long)to.weights[i] * (known && place >= 0 ? from.regard[place] : from.WorkOutRegard(to.members[i], from.table.Index(to.members[i])));
			}
			return (int)(sum / to.totalWeight);
		}

		/// <summary>
		/// How far killing someone of this side moves the killer's name with the group at <paramref name="group"/>: each of
		/// the side's groups' own effect (<see cref="FactionRelations.KillShift"/>), averaged by weight. A side of the home
		/// alone has exactly the home's effect; an empty side has none. Main thread only.
		/// </summary>
		internal int KillShift(int group, int lose, int gain)
		{
			if (groupWeights == null)
			{
				var counts = new int[table.Groups.Length];
				for (int i = 0; i < members.Length; ++i)
				{
					int place = table.GroupPlace(members[i].Kin);
					if (place >= 0)
					{
						counts[place] += weights[i];
						groupWeightTotal += weights[i];
					}
				}
				groupWeights = counts;
			}
			if (groupWeightTotal == 0)
			{
				return 0;
			}
			long sum = 0;
			for (int i = 0; i < groupWeights.Length; ++i)
			{
				if (groupWeights[i] != 0)
				{
					sum += (long)groupWeights[i] * FactionRelations.KillShift(table.GroupAt(i, group), lose, gain);
				}
			}
			int half = groupWeightTotal / 2;
			return (int)((sum >= 0 ? sum + half : sum - half) / groupWeightTotal);
		}

		/// <summary>
		/// The side in words, or null when it is empty: the home while it holds ("Orc", "Orc and 12 more"), else the two it
		/// is closest to ("Elf and Human", "Elf, Human and 37 more"). The same string each time. Main thread only: it reads
		/// asset names.
		/// </summary>
		public string Names
		{
			get
			{
				if (names == null && members.Length > 0)
				{
					names = Describe();
				}
				return names;
			}
		}

		private string Describe()
		{
			if (members.Length == 1 || ReferenceEquals(members[0], Home))
			{
				return members.Length == 1 ? members[0].Name : $"{members[0].Name} and {members.Length - 1} more";
			}
			int first = -1;
			int second = -1;
			for (int i = 0; i < members.Length; ++i)
			{
				if (first < 0 || RegardAt(i) > RegardAt(first))
				{
					second = first;
					first = i;
				}
				else if (second < 0 || RegardAt(i) > RegardAt(second))
				{
					second = i;
				}
			}
			return members.Length == 2
				? $"{members[first].Name} and {members[second].Name}"
				: $"{members[first].Name}, {members[second].Name} and {members.Length - 2} more";
		}

		private int RegardAt(int member)
		{
			return regard != null && places[member] >= 0 ? regard[places[member]] : 0;
		}
	}
}
