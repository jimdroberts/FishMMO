using FishMMO.Shared.NameGeneration;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// A raid's progress, server to every client in every copy of the raid's scene on the server: sent as the party
	/// marches, as the hold advances (at most every <see cref="RaidRules.ProgressNoticeSeconds"/>) and when it ends.
	/// </summary>
	/// <remarks>
	/// Names travel because a client may not hold what they are derived from (the camp's spawners are server-only, and the
	/// town's present name may change in the same moment). Whether a won town was occupied or sacked is not sent: the
	/// client derives it from the raiders' race and faction (<see cref="RaidRules.Settles"/>).
	/// </remarks>
	[NetworkType]
	public struct RaidNoticeBroadcast : IMessage
	{
		/// <summary>The scene (by name: every copy reads the same).</summary>
		public string SceneName;

		/// <summary>The town raided (<see cref="SettlementSite.SiteId"/>).</summary>
		public int TargetSiteId;

		/// <summary>The town's name as the raid began.</summary>
		public string TownName;

		/// <summary>Where the raiders came from: the camp's name, or the source town's for a resettlement.</summary>
		public string RaiderName;

		/// <summary>The raiders' <see cref="RaceTemplate"/> ID, 0 when unknown.</summary>
		public int RaiderRaceID;

		/// <summary>The raiders' <see cref="FactionTemplate"/> ID, 0 when unknown.</summary>
		public int RaiderFactionID;

		/// <summary>A <see cref="RaidPhase"/>.</summary>
		public byte Phase;

		/// <summary>A <see cref="RaidOutcome"/>; <see cref="RaidOutcome.Active"/> until <see cref="Phase"/> is Ended.</summary>
		public byte Outcome;

		/// <summary>How far the hold has got, 0..100 (<see cref="RaidRules.HoldPercent"/>).</summary>
		public byte HoldPercent;

		/// <summary>Seconds left before the deadline.</summary>
		public float SecondsLeft;
	}

	/// <summary>The lines a raid notice is told to players with (chat and toast).</summary>
	public static class RaidNoticeText
	{
		/// <summary>What a town's map label carries after its name while it is raided.</summary>
		public const string UnderAttackSuffix = " - under attack";

		/// <summary>"Raiders from &lt;camp&gt; march on &lt;town&gt;!"</summary>
		public static string Marching(string raiderName, string townName)
			=> string.IsNullOrWhiteSpace(raiderName) ? $"Raiders march on {Town(townName)}!" : $"Raiders from {raiderName} march on {Town(townName)}!";

		/// <summary>"&lt;town&gt; is under attack!"</summary>
		public static string UnderAttack(string townName) => $"{Town(townName)} is under attack!";

		/// <summary>
		/// The line for a raid that ended: "&lt;town&gt; has fallen to the &lt;people&gt;." (occupied), "&lt;town&gt; was
		/// sacked." (won by those who do not settle), "&lt;town&gt; held against the raiders." (repelled or timed out); null
		/// for a raid that was stopped or abandoned (nothing to tell).
		/// </summary>
		/// <param name="outcome">How it ended.</param>
		/// <param name="townName">The town.</param>
		/// <param name="raiderRace">The raiders' race, or null.</param>
		/// <param name="raiderFaction">The raiders' faction, or null.</param>
		public static string Ended(RaidOutcome outcome, string townName, RaceTemplate raiderRace, FactionTemplate raiderFaction)
		{
			switch (outcome)
			{
				case RaidOutcome.Won:
					if (RaidRules.Settles(raiderFaction, raiderRace))
					{
						string people = RaceNaming.PluralOf(raiderRace);
						if (string.IsNullOrWhiteSpace(people))
						{
							people = raiderFaction != null ? raiderFaction.Name : "raiders";
						}
						return $"{Town(townName)} has fallen to the {people}.";
					}
					return $"{Town(townName)} was sacked.";
				case RaidOutcome.Repelled:
				case RaidOutcome.TimedOut:
					return $"{Town(townName)} held against the raiders.";
				default:
					return null;
			}
		}

		/// <summary>A town's map label while it is raided: "&lt;label&gt; — under attack".</summary>
		public static string UnderAttackLabel(string label) => string.IsNullOrEmpty(label) ? label : label + UnderAttackSuffix;

		private static string Town(string townName) => string.IsNullOrWhiteSpace(townName) ? "A town" : townName;
	}
}
