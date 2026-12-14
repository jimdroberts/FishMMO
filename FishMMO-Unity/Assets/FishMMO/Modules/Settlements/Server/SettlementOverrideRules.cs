using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The rules behind settlement control on the server, as pure functions: what a settlement's condition does to its
	/// people's spawners, which revisions are news, and which changes a settlement refuses.
	/// </summary>
	public static class SettlementOverrideRules
	{
		/// <summary>
		/// What a settlement's condition does to its town-people spawners: Held changes nothing (the spawners' entries were
		/// cut as the original race), Occupied spawns everyone as the holder, Sacked spawns nobody.
		/// </summary>
		/// <param name="condition">The settlement's effective condition.</param>
		/// <param name="holder">The holding race (the occupier); read only when Occupied. Null there changes nothing (a race
		/// this server has not loaded: better the original people than an empty town).</param>
		public static SiteSpawnOverride ForSpawn(SettlementCondition condition, RaceTemplate holder)
		{
			switch (condition)
			{
				case SettlementCondition.Occupied:
					return holder != null ? new SiteSpawnOverride { Race = holder } : default;
				case SettlementCondition.Sacked:
					return new SiteSpawnOverride { Suppressed = true };
				default:
					return default;
			}
		}

		/// <summary>
		/// What a settlement's condition does to its town-people spawners, ruins included: as
		/// <see cref="ForSpawn(SettlementCondition, RaceTemplate)"/>, except that a sacked settlement with squatters (the
		/// raiders who sacked it) keeps a garrison: its guards and patrols spawn as the squatter race, sworn to the squatters'
		/// faction when they have one of their own, and its civilians (townsfolk, services) spawn nobody. A ruin nobody squats
		/// in spawns nobody at all.
		/// </summary>
		/// <param name="condition">The settlement's effective condition.</param>
		/// <param name="holder">The occupier; read only when Occupied.</param>
		/// <param name="squatterRace">The squatters' race; read only when Sacked. Null: nobody squats there.</param>
		/// <param name="squatterAllegiance">The squatters' sworn non-race faction (brigands, corsairs...), or null for their
		/// race's own; read only when Sacked with squatters.</param>
		public static SiteSpawnOverride ForSpawn(SettlementCondition condition, RaceTemplate holder, RaceTemplate squatterRace,
			CachedScriptableObject squatterAllegiance)
		{
			if (condition != SettlementCondition.Sacked || squatterRace == null)
			{
				return ForSpawn(condition, holder);
			}
			return new SiteSpawnOverride
			{
				Race = squatterRace,
				Allegiance = squatterAllegiance,
				GarrisonOnly = true,
			};
		}

		/// <summary>Whether a revision read from the database is news: newer than the one already applied, if any.</summary>
		/// <param name="hasApplied">Whether a revision of this settlement has been applied.</param>
		/// <param name="applied">That revision.</param>
		/// <param name="incoming">The row's revision.</param>
		public static bool IsNewer(bool hasApplied, int applied, int incoming)
		{
			return !hasApplied || incoming > applied;
		}

		/// <summary>What a staff change does to a settlement.</summary>
		public enum StaffChange : byte
		{
			/// <summary>Another race takes it.</summary>
			Occupy = 0,

			/// <summary>Its people are driven out.</summary>
			Sack = 1,

			/// <summary>Back to its original race and name.</summary>
			Restore = 2,

			/// <summary>A new name, the holder unchanged.</summary>
			Rename = 3,
		}

		/// <summary>
		/// Why a settlement refuses a staff change, or null when it may be made. A capital never changes hands (occupy,
		/// sack); restoring or renaming one is allowed.
		/// </summary>
		/// <param name="site">The settlement.</param>
		/// <param name="displayName">Its current name, for the reply.</param>
		/// <param name="change">The change asked for.</param>
		/// <param name="current">Its current condition.</param>
		public static string Refusal(SettlementSite site, string displayName, StaffChange change, SettlementCondition current)
		{
			if (site == null)
			{
				return "No such settlement.";
			}
			bool changesHands = change == StaffChange.Occupy || change == StaffChange.Sack;
			if (changesHands && (site.IsCapital || site.Kind == POIType.Capital))
			{
				return $"{displayName} is a capital; a capital never changes hands.";
			}
			if (change == StaffChange.Sack && current == SettlementCondition.Sacked)
			{
				return $"{displayName} is already sacked.";
			}
			return null;
		}
	}
}
