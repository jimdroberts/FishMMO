using System;

namespace FishMMO.Shared.Core
{
	/// <summary>Which rule decided the alliance level between two characters (the rules are asked in this order).</summary>
	public enum AllianceCause : byte
	{
		/// <summary>Nothing to name: the same character, or a side with no faction.</summary>
		None = 0,
		/// <summary>An arena match's teams.</summary>
		Arena,
		/// <summary>A harm relation that decides outright: a duel, counting down or being fought.</summary>
		Duel,
		/// <summary>The other side's aggression toggle is on.</summary>
		AggressionOn,
		/// <summary>One of the two is an aggressive NPC: it attacks on sight, whatever the standings say.</summary>
		AttacksOnSight,
		/// <summary>One side: a companion and its owner, or two companions of one owner.</summary>
		Companion,
		/// <summary>The same party.</summary>
		Party,
		/// <summary>The same guild.</summary>
		Guild,
		/// <summary>One of the two is wildlife, outside the factions.</summary>
		Wildlife,
		/// <summary>Two NPCs of one faction (or, with none, of one race).</summary>
		SameFaction,
		/// <summary>The viewer's standing with the faction the other side (an NPC) fights for.</summary>
		Standing,
		/// <summary>Two players: the factions each stands with now, which began as their race and change with what they do.</summary>
		Side,
	}

	/// <summary>
	/// Why one character is shown as another's ally, neutral or enemy: the level, the rule that decided it, and the faction
	/// and standing that rule read. Answered by <see cref="IFactionController.GetAllianceReason"/>.
	/// </summary>
	public readonly struct AllianceReason : IEquatable<AllianceReason>
	{
		/// <summary>The displayed level this explains.</summary>
		public readonly FactionAllianceLevel Level;

		/// <summary>The rule that decided it.</summary>
		public readonly AllianceCause Cause;

		/// <summary>
		/// The faction the other side fights for (an NPC), or the factions it stands with, in words (a player). Null when it
		/// has none, and for causes that are not about standings.
		/// </summary>
		public readonly string FactionName;

		/// <summary>
		/// The standing that decided: the viewer's with <see cref="FactionName"/>, or (<see cref="AllianceCause.Side"/>) how
		/// the two players' sides stand.
		/// </summary>
		public readonly int Standing;

		public AllianceReason(FactionAllianceLevel level, AllianceCause cause, string factionName = null, int standing = 0)
		{
			Level = level;
			Cause = cause;
			FactionName = factionName;
			Standing = standing;
		}

		/// <inheritdoc />
		public bool Equals(AllianceReason other)
		{
			return Level == other.Level && Cause == other.Cause && Standing == other.Standing && FactionName == other.FactionName;
		}

		/// <inheritdoc />
		public override bool Equals(object obj)
		{
			return obj is AllianceReason other && Equals(other);
		}

		/// <inheritdoc />
		public override int GetHashCode()
		{
			return HashCode.Combine((int)Level, (int)Cause, Standing, FactionName);
		}
	}
}
