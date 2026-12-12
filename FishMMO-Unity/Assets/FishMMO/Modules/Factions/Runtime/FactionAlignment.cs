namespace FishMMO.Shared
{
	/// <summary>
	/// The side of the world a faction stands on (<see cref="FactionTemplate.Alignment"/>). The faction matrix starts from it:
	/// good and evil are enemies, everything else neutral; alliances and other enmities are set pair by pair on top.
	/// </summary>
	public enum FactionAlignment : byte
	{
		Good = 0,
		Neutral = 1,
		Evil = 2,
	}
}
