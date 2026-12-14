namespace FishMMO.Shared
{
	/// <summary>How a raid ended, or that it has not.</summary>
	/// <remarks>Values are explicit because they cross the wire and are stored in the raid log.</remarks>
	public enum RaidOutcome : byte
	{
		/// <summary>Still on.</summary>
		Active = 0,

		/// <summary>The raiders held the town centre long enough: the town is sacked or occupied.</summary>
		Won = 1,

		/// <summary>Every raider died.</summary>
		Repelled = 2,

		/// <summary>The deadline passed before the raiders held the centre long enough.</summary>
		TimedOut = 3,

		/// <summary>Stopped by staff.</summary>
		Cancelled = 4,

		/// <summary>The copy fighting it unloaded or its server stopped (or crashed: closed by the next claim).</summary>
		Abandoned = 5,
	}

	/// <summary>What a raid is for.</summary>
	/// <remarks>Values are explicit because they are stored in the raid log.</remarks>
	public enum RaidKind : byte
	{
		/// <summary>A hostile camp marches on an enemy town.</summary>
		Raid = 0,

		/// <summary>A settling race's town sends its garrison to take back a ruin.</summary>
		Resettle = 1,
	}

	/// <summary>Where a raid is in its life.</summary>
	/// <remarks>Values are explicit because they cross the wire (<see cref="RaidNoticeBroadcast.Phase"/>).</remarks>
	public enum RaidPhase : byte
	{
		/// <summary>The raiders are gathering at the muster point.</summary>
		Mustering = 0,

		/// <summary>The raiders are walking to the town centre.</summary>
		Marching = 1,

		/// <summary>The raiders are at the centre, trying to hold it.</summary>
		Holding = 2,

		/// <summary>Over (<see cref="RaidNoticeBroadcast.Outcome"/> says how).</summary>
		Ended = 3,
	}

	/// <summary>What becomes of one of a won town's civilians (<see cref="RaidRules.CivilianFate"/>).</summary>
	public enum RaidCivilianFate : byte
	{
		/// <summary>Gone quietly.</summary>
		Fade = 0,

		/// <summary>Runs to a friendly town, or away from the raiders.</summary>
		Flee = 1,

		/// <summary>Stands bound where they were until a player frees them.</summary>
		Captive = 2,
	}
}
