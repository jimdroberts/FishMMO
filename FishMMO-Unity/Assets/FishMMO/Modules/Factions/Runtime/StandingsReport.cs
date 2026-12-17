using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>One thing a <see cref="StandingsReport"/> says moved: a group of factions, or a single faction.</summary>
	public readonly struct StandingShift
	{
		/// <summary>The group's name, or the faction's.</summary>
		public readonly string Name;

		/// <summary>How far the standing moved, in standing units; never zero.</summary>
		public readonly int Change;

		public StandingShift(string name, int change)
		{
			Name = name;
			Change = change;
		}
	}

	/// <summary>A faction that became an ally, an enemy, or neither.</summary>
	public readonly struct StandingCrossing
	{
		/// <summary>The faction.</summary>
		public readonly FactionTemplate Faction;

		/// <summary>What it is now.</summary>
		public readonly FactionAllianceLevel Level;

		public StandingCrossing(FactionTemplate faction, FactionAllianceLevel level)
		{
			Faction = faction;
			Level = level;
		}
	}

	/// <summary>
	/// What one message from the server changed about the local player's standings: raised once, when a fight's kills settle,
	/// a dungeon is completed, or a quest pays (<see cref="IFactionStandings.OnStandingsReported"/>).
	/// </summary>
	/// <remarks>
	/// Worked out by the owner's client from the numbers it held before and the ones it was sent, so nothing extra travels.
	/// </remarks>
	public sealed class StandingsReport
	{
		/// <summary>What moved, the furthest first.</summary>
		public readonly List<StandingShift> Shifts = new List<StandingShift>();

		/// <summary>The factions that changed sides toward the player, in roster order.</summary>
		public readonly List<StandingCrossing> Crossings = new List<StandingCrossing>();

		/// <summary>True when there is nothing to tell.</summary>
		public bool IsEmpty => Shifts.Count == 0 && Crossings.Count == 0;

		/// <summary>Puts the shifts in order: the furthest first, then by name.</summary>
		public void Sort()
		{
			Shifts.Sort((a, b) =>
			{
				int byChange = System.Math.Abs(b.Change).CompareTo(System.Math.Abs(a.Change));
				return byChange != 0 ? byChange : string.CompareOrdinal(a.Name, b.Name);
			});
		}
	}
}
