using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// A character's faction standings, as the Factions module keeps them: the standings it has earned, the faction it
	/// fights for, and the standing with any faction (earned, else derived from its baseline faction's relations). What the
	/// rest of the game needs (alliance level, aggression) is the core <see cref="IFactionController"/>.
	/// </summary>
	public interface IFactionStandings : IFactionController
	{
		/// <summary>Raised when a standing changes. Parameters: character, updated faction.</summary>
		static Action<ICharacter, Faction> OnUpdateFaction;

		/// <summary>
		/// Raised when a character's whole set of standings was replaced at once (its spawn payload was read), which raises
		/// no <see cref="OnUpdateFaction"/> per row. Parameter: the character.
		/// </summary>
		static Action<ICharacter> OnStandingsReloaded;

		/// <summary>
		/// Raised once when a character's name with groups of factions has moved, which changes the standing with every
		/// faction in them, in place of an <see cref="OnUpdateFaction"/> for each. Parameter: the character.
		/// </summary>
		static Action<ICharacter> OnStandingsShifted;

		/// <summary>
		/// Raised on the owner's client once per message from the server that moved its standings, with what changed, for the
		/// player to be told. Not raised for the standings a spawn brings. Parameters: the character, what moved.
		/// </summary>
		static Action<ICharacter, StandingsReport> OnStandingsReported;

		/// <summary>
		/// The standings this character has earned one faction at a time (quests, staff), keyed by template ID, before the
		/// number with the faction's group (<see cref="GroupStandings"/>) is added.
		/// </summary>
		Dictionary<int, Faction> Factions { get; }

		/// <summary>The faction this character fights for and is judged as: its allegiance if sworn to one, else its race's own.</summary>
		FactionTemplate OwnFaction { get; }

		/// <summary>The faction whose relations give every standing not earned (a player's race faction, a pet's owner's).</summary>
		FactionTemplate BaselineFaction { get; }

		/// <summary>True for a character whose standings are its own (a player, a pet holding its owner's); false for an ordinary NPC.</summary>
		bool HasOwnStandings { get; }

		/// <summary>What kills have done to this character's name with each group of factions, by <see cref="FactionKinTemplate.ID"/>; null for none.</summary>
		Dictionary<int, FactionGroupStanding> GroupStandings => null;

		/// <summary>Sets the number this character has with a whole group (added to the standing with every faction in it).</summary>
		void SetGroupStanding(FactionKinTemplate group, int value) { }

		/// <summary>Installs a saved group number by its ID, changing nothing else. Null when no loaded group has it.</summary>
		FactionGroupStanding RestoreGroupStanding(int groupID, int value) => null;

		/// <summary>
		/// The standing with <paramref name="faction"/>: earned if there is a row, else the baseline faction's relation; and
		/// the number with its group on top.
		/// </summary>
		int GetStanding(FactionTemplate faction);

		/// <summary>The factions a character with its own standings stands with now; what two players are judged by.</summary>
		FactionSide Side => FactionSide.Of(BaselineFaction, Factions, GroupStandings);

		/// <summary>Adds an amount to the standing with a faction (from the current standing, earned or derived).</summary>
		void Add(FactionTemplate template, int amount = 1);
	}
}
