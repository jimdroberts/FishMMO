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

		/// <summary>The standings this character has earned (those that differ from its baseline), keyed by template ID.</summary>
		Dictionary<int, Faction> Factions { get; }

		/// <summary>The faction this character fights for and is judged as: its allegiance if sworn to one, else its race's own.</summary>
		FactionTemplate OwnFaction { get; }

		/// <summary>The faction whose relations give every standing not earned (a player's race faction, a pet's owner's).</summary>
		FactionTemplate BaselineFaction { get; }

		/// <summary>True for a character whose standings are its own (a player, a pet holding its owner's); false for an ordinary NPC.</summary>
		bool HasOwnStandings { get; }

		/// <summary>The standing with <paramref name="faction"/>: earned if there is a row, else the baseline faction's relation.</summary>
		int GetStanding(FactionTemplate faction);

		/// <summary>Adds an amount to the standing with a faction (from the current standing, earned or derived).</summary>
		void Add(FactionTemplate template, int amount = 1);
	}
}
