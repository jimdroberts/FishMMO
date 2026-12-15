#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// How every two groups of factions stand, worked out from the assets as they are, and the edits that change it. The
	/// numbers are the game's own (<see cref="FactionRelations.GroupScore"/>); the Dashboard's Faction Groups page shows them.
	/// </summary>
	public sealed class FactionGroupMatrix
	{
		/// <summary>Two groups as the matrix holds them.</summary>
		public struct Cell
		{
			/// <summary>The average relation: what a kill goes by.</summary>
			public int Score;
			/// <summary>The lowest and highest relation between any two of their factions.</summary>
			public int Lowest, Highest;
			/// <summary>How many pairs of their factions are allied, neutral and hostile.</summary>
			public int Allied, Neutral, Hostile;
		}

		/// <summary>The groups in display order, the ones with no faction included.</summary>
		public readonly List<FactionKinTemplate> Groups = new List<FactionKinTemplate>();

		/// <summary>Each group's factions, by name.</summary>
		public readonly List<List<FactionTemplate>> Members = new List<List<FactionTemplate>>();

		/// <summary>Factions in no group: a kill of one moves nothing but itself.</summary>
		public readonly List<FactionTemplate> Ungrouped = new List<FactionTemplate>();

		private Cell[] cells = Array.Empty<Cell>();

		public Cell this[int a, int b] => cells[a * Groups.Count + b];

		public FactionGroupMatrix(IEnumerable<FactionKinTemplate> groups, IEnumerable<FactionTemplate> factions)
		{
			var places = new Dictionary<FactionKinTemplate, int>();
			Groups.AddRange(groups);
			Groups.Sort((x, y) => x.DisplayOrder != y.DisplayOrder ? x.DisplayOrder.CompareTo(y.DisplayOrder) : string.CompareOrdinal(x.name, y.name));
			for (int i = 0; i < Groups.Count; ++i)
			{
				places[Groups[i]] = i;
				Members.Add(new List<FactionTemplate>());
			}
			foreach (FactionTemplate faction in factions)
			{
				if (faction.Kin != null && places.TryGetValue(faction.Kin, out int place))
				{
					Members[place].Add(faction);
				}
				else
				{
					Ungrouped.Add(faction);
				}
			}
			foreach (List<FactionTemplate> members in Members)
			{
				members.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
			}
			Refresh();
		}

		/// <summary>Works every cell out again from the assets.</summary>
		public void Refresh()
		{
			int n = Groups.Count;
			cells = new Cell[n * n];
			for (int a = 0; a < n; ++a)
			{
				for (int b = a; b < n; ++b)
				{
					Cell cell = WorkOut(a, b);
					cells[a * n + b] = cell;
					cells[b * n + a] = cell;
				}
			}
		}

		private Cell WorkOut(int a, int b)
		{
			var cell = new Cell { Lowest = int.MaxValue, Highest = int.MinValue };
			int average = FactionRelations.AverageRelation(Places(a), Places(b), (x, y) =>
			{
				int score = FactionRelations.Compute(Members[a][x], Members[b][y]);
				cell.Lowest = Math.Min(cell.Lowest, score);
				cell.Highest = Math.Max(cell.Highest, score);
				switch (FactionRelations.LevelForScore(score))
				{
					case FactionAllianceLevel.Ally: ++cell.Allied; break;
					case FactionAllianceLevel.Enemy: ++cell.Hostile; break;
					default: ++cell.Neutral; break;
				}
				return score;
			});
			cell.Score = a == b ? FactionRelations.BaselineLimit : average;
			if (cell.Lowest > cell.Highest)
			{
				cell.Lowest = cell.Highest = 0;
			}
			return cell;
		}

		private int[] Places(int group)
		{
			var places = new int[Members[group].Count];
			for (int i = 0; i < places.Length; ++i)
			{
				places[i] = i;
			}
			return places;
		}

		/// <summary>The lore bond between two groups as the game reads it.</summary>
		public static int Bond(FactionKinTemplate a, FactionKinTemplate b) => FactionRelations.KinBond(a, b);

		/// <summary>
		/// Sets the lore bond between two groups: on whichever already declares one (both, if both do), else on the first;
		/// zero removes it.
		/// </summary>
		public static void SetBond(FactionKinTemplate a, FactionKinTemplate b, int shift)
		{
			if (a == null || b == null || ReferenceEquals(a, b))
			{
				return;
			}
			bool declared = Declares(a, b);
			bool mirrored = Declares(b, a);
			if (declared || !mirrored)
			{
				Declare(a, b, shift);
			}
			if (mirrored)
			{
				Declare(b, a, shift);
			}
		}

		private static bool Declares(FactionKinTemplate from, FactionKinTemplate to)
		{
			return from.Bonds != null && from.Bonds.Exists(bond => bond.Kin == to);
		}

		private static void Declare(FactionKinTemplate from, FactionKinTemplate to, int shift)
		{
			Undo.RecordObject(from, "Faction group bond");
			from.Bonds ??= new List<FactionKinBond>();
			int at = from.Bonds.FindIndex(bond => bond.Kin == to);
			if (shift == 0)
			{
				if (at >= 0)
				{
					from.Bonds.RemoveAt(at);
				}
			}
			else if (at >= 0)
			{
				from.Bonds[at] = new FactionKinBond(to, shift);
			}
			else
			{
				from.Bonds.Add(new FactionKinBond(to, shift));
			}
			EditorUtility.SetDirty(from);
		}

		/// <summary>
		/// Moves a faction into a group. Its place in affinity space becomes one near the new group's centre, as the roster
		/// builder would give it: a faction left where it was would go on standing as its old group does.
		/// </summary>
		public static void MoveFaction(FactionTemplate faction, FactionKinTemplate group)
		{
			if (faction == null || group == null || faction.Kin == group)
			{
				return;
			}
			Undo.RecordObject(faction, "Move faction to group");
			faction.Kin = group;
			faction.Affinity = FactionRosterBuilder.RaceAffinity(group.Centre, faction.name);
			EditorUtility.SetDirty(faction);
		}
	}
}
#endif
