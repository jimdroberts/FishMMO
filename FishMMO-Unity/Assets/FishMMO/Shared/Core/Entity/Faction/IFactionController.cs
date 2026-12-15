using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Core
{
	/// <summary>The standing bands the faction rules share with core code (the Factions module's FactionTemplate uses the same).</summary>
	public static class FactionStandingBands
	{
		/// <summary>Standings from -NeutralBand to NeutralBand are neutral; above allied, below hostile.</summary>
		public const int NeutralBand = 2500;

		/// <summary>The furthest a standing goes either way.</summary>
		public const int Maximum = 10000;
	}

	/// <summary>
	/// A character's standing toward others, as the rest of the game asks it: alliance level and its colour, the
	/// aggression toggle and its lock, setting a standing by template id. Core: implemented by the Factions module's
	/// <c>FactionController</c> (a character part); without the module a character has none and every caller treats that
	/// as "no relation" (the harm rule allows, AI sees no enemy but the aggressive).
	/// </summary>
	/// <remarks>The standings themselves (the <c>Faction</c> rows and templates) are the module's: <c>IFactionStandings</c>.</remarks>
	public interface IFactionController : ICharacterBehaviour
	{
		/// <summary>
		/// Gets or sets whether the character is aggressive (treats others as enemies).
		/// </summary>
		bool IsAggressive { get; }

		/// <summary>
		/// A player's aggression toggle, as the server last set it: while on, they may harm neutral and allied targets, and
		/// anyone may harm them. Off by default; always off for a character that has no toggle.
		/// </summary>
		bool AggressionEnabled => false;

		/// <summary>Seconds before the aggression toggle may be turned off again (a hit made or taken restarts it).</summary>
		float AggressionLockRemaining => 0f;

		/// <summary>
		/// Server: sets the aggression toggle when the rules allow it. False, with the seconds left, when turning it off is
		/// still locked.
		/// </summary>
		bool TrySetAggression(bool enabled, out float lockedSeconds)
		{
			lockedSeconds = 0f;
			return false;
		}

		/// <summary>
		/// The race template associated with this character, used for initial faction setup.
		/// </summary>
		RaceTemplate RaceTemplate { get; }

		/// <summary>
		/// The non-race faction (a Factions module template: brigands, corsairs...) an NPC fights for instead of its race's,
		/// or null. Set by the spawner before the NPC spawns (<see cref="SetAllegiance"/>).
		/// </summary>
		FishMMO.Shared.CachedScriptableObject AllegianceTemplate => null;

		/// <summary>
		/// The name of the faction this character fights for (its allegiance, else its race's own), or null when it has none
		/// or the faction module is absent. The same string each time until the faction changes, so it may be polled.
		/// </summary>
		string FactionName => null;

		/// <summary>
		/// Swears an NPC to a non-race faction before it spawns (null clears it): it fights for that faction instead of its
		/// race's, and a kill of it moves standing with that faction. Anything that is not a faction template is ignored.
		/// </summary>
		void SetAllegiance(FishMMO.Shared.CachedScriptableObject faction) { }

		/// <summary>
		/// This character's standing with the faction <paramref name="other"/> fights for (its own faction), from
		/// -10000 to 10000; 0 when either side has no faction module. Used where core code needs a standing rather than an
		/// alliance level, such as a town's services serving, surcharging or refusing a customer.
		/// </summary>
		int StandingToward(IFactionController other) => 0;

		/// <summary>
		/// This character's standing with a race's own faction, from -10000 to 10000; 0 when the faction module is absent or
		/// the race has no faction. Used where there is a place to judge but no one to ask, such as a town held by a race.
		/// </summary>
		int StandingTowardRace(RaceTemplate race) => 0;

		/// <summary>
		/// Triggers invoked when a faction standing changes for this character.
		/// </summary>
		List<Trigger> OnFactionChangeTriggers { get; }

		/// <summary>
		/// Copies all faction data from another faction controller.
		/// </summary>
		/// <param name="factionController">The source faction controller to copy from.</param>
		void CopyFrom(IFactionController factionController);

		/// <summary>
		/// Sets the value for a specific faction by template ID.
		/// Optionally skips event notification.
		/// </summary>
		/// <param name="templateID">Template ID of the faction.</param>
		/// <param name="value">New value to set.</param>
		/// <param name="skipEvent">If true, skips event notification.</param>
		void SetFaction(int templateID, int value, bool skipEvent = false);

		/// <summary>
		/// A kill's effect on this character's standings: the defender's faction and its closest allies lose a share of the
		/// maximum standing, its worst enemies gain one.
		/// </summary>
		/// <param name="defenderFactionController">The other faction controller to compare against.</param>
		/// <param name="alliedPercentToSubtract">Percentage of allied standing to subtract.</param>
		/// <param name="hostilePercentToAdd">Percentage of hostile standing to add.</param>
		void AdjustFaction(IFactionController defenderFactionController, float alliedPercentToSubtract, float hostilePercentToAdd);

		/// <summary>
		/// Gets the alliance level (Ally, Neutral, Enemy) between this character and another faction controller.
		/// </summary>
		/// <param name="otherFactionController">The other faction controller to compare against.</param>
		/// <returns>Alliance level (Ally, Neutral, Enemy).</returns>
		FactionAllianceLevel GetAllianceLevel(IFactionController otherFactionController);

		/// <summary>
		/// Gets the color representing the alliance level between this character and another faction controller.
		/// </summary>
		/// <param name="otherFactionController">The other faction controller to compare against.</param>
		/// <returns>Color representing the alliance level.</returns>
		Color GetAllianceLevelColor(IFactionController otherFactionController);

		/// <summary>
		/// The standing this character's client shows for another: <see cref="GetAllianceLevel"/>, except that a player
		/// whose aggression is on reads as an enemy to everyone but their companions (party, guild), as
		/// HarmRule treats them, and one whose standing is above the neutral band reads as an ally, where the rules
		/// (which need only companions, enemies and everyone else) say neutral. What the nameplate's colour and mark both follow.
		/// </summary>
		FactionAllianceLevel GetDisplayedAllianceLevel(IFactionController otherFactionController) => GetAllianceLevel(otherFactionController);

		/// <summary>
		/// The level <see cref="GetDisplayedAllianceLevel"/> gives, with the rule that decided it and the faction and
		/// standing that rule read. For display (it reads faction names): rules ask for the level alone.
		/// </summary>
		AllianceReason GetAllianceReason(IFactionController otherFactionController) =>
			new AllianceReason(GetDisplayedAllianceLevel(otherFactionController), AllianceCause.None);

		/// <summary>
		/// The standing between the two as it is, without the aggression toggle: <see cref="GetAllianceLevel"/> reads any pair
		/// where either side's aggression is on as Enemy (so hostile effects reach neutrals), and that widening is for HOSTILE
		/// reach only. Beneficial targeting (a heal or cleanse that reaches neutral players) reads this, so turning aggression
		/// on does not stop a player healing the neutral player beside them.
		/// </summary>
		FactionAllianceLevel GetStandingAllianceLevel(IFactionController otherFactionController) => GetAllianceLevel(otherFactionController);
	}
}