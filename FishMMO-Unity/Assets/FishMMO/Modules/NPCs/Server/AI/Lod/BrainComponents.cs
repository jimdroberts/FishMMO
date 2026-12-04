namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// A brain's LOD tier as table membership: the same four tiers, in the same order, as <c>AILodTier</c>.
	/// </summary>
	public enum BrainTier : byte
	{
		/// <summary>A player within the Active band: every AI tick.</summary>
		Active = 0,

		/// <summary>Within the Nearby band: a simplified pipeline at a lower rate.</summary>
		Nearby = 1,

		/// <summary>Within the Far band: the minimal pipeline, and the body rests out of everyone's view.</summary>
		Far = 2,

		/// <summary>Nobody within the Far band: no thinking, a resting body.</summary>
		Dormant = 3,
	}

	/// <summary>
	/// A ticking brain: which of the brain host's brains the row is.
	/// </summary>
	/// <remarks>
	/// Engine-free table components. Every ticking brain is one Core entity in one of the brain tables
	/// (<see cref="BrainTables"/>), each holding <see cref="BrainRef"/>, <see cref="BrainPosition"/>, <see cref="BrainLod"/>,
	/// <see cref="BrainLodBands"/>, <see cref="BrainCadence"/> and <see cref="BrainBody"/>, the state components
	/// (<see cref="BrainState"/> and the rest, states as data), one tier tag (<see cref="TierActive"/>,
	/// <see cref="TierNearby"/>, <see cref="TierFar"/>, <see cref="TierDormant"/>) and one state tag
	/// (<see cref="BrainStateTags"/>). The tier and the state are the table: a change of either is a move, and a loop over
	/// one tier or one state never sees a brain of another.
	/// </remarks>
	public struct BrainRef
	{
		/// <summary>The brain's index in the host's brain array; also its id in the LOD pass's grid.</summary>
		public int Index;
	}

	/// <summary>Where the brain's body stood at the last pass, and in which scene instance.</summary>
	public struct BrainPosition
	{
		/// <summary>Position across.</summary>
		public float X;

		/// <summary>Height.</summary>
		public float Y;

		/// <summary>Position along.</summary>
		public float Z;

		/// <summary>The scene instance (the viewer feed's partition).</summary>
		public int Partition;
	}

	/// <summary>The last pass's measurement: how far the nearest player is.</summary>
	public struct BrainLod
	{
		/// <summary>Squared distance to the nearest player in the brain's scene instance; infinity for none in reach.</summary>
		public float NearestSqr;

		/// <summary>1 when the pass measured it; 0 when nothing records player positions (an unanswered question).</summary>
		public byte Measured;
	}

	/// <summary>
	/// The brain's authored LOD bands, squared metres, copied from its LOD settings when it starts ticking. A brain with
	/// no LOD settings has every band infinite, so it is always Active, as before.
	/// </summary>
	public struct BrainLodBands
	{
		/// <summary>Nearest player within this: Active.</summary>
		public float ActiveSqr;

		/// <summary>Within this: Nearby.</summary>
		public float NearbySqr;

		/// <summary>Within this: Far; beyond it: Dormant.</summary>
		public float FarSqr;
	}

	/// <summary>
	/// When the brain thinks: its stagger and, per tier, the network ticks between its brain runs (the AI tick times the
	/// tier's interval). It thinks on network tick <c>t</c> when <c>(t + Stagger) % period == 0</c>; see
	/// <see cref="BrainSchedule"/>.
	/// </summary>
	public struct BrainCadence
	{
		/// <summary>The brain's stagger slot, the same one its own counters used.</summary>
		public int Stagger;

		/// <summary>Network ticks between Active runs.</summary>
		public int ActivePeriod;

		/// <summary>Network ticks between Nearby runs.</summary>
		public int NearbyPeriod;

		/// <summary>Network ticks between Far runs.</summary>
		public int FarPeriod;
	}

	/// <summary>The body's state the host needs without touching the brain: whether its agent is parked out of the crowd.</summary>
	public struct BrainBody
	{
		/// <summary>1 while the agent is parked; a resting body with a parked agent has nothing to step.</summary>
		public byte AgentParked;
	}

	/// <summary>Tag: the brain is in the Active tier.</summary>
	public struct TierActive
	{
	}

	/// <summary>Tag: the brain is in the Nearby tier.</summary>
	public struct TierNearby
	{
	}

	/// <summary>Tag: the brain is in the Far tier.</summary>
	public struct TierFar
	{
	}

	/// <summary>Tag: the brain is Dormant.</summary>
	public struct TierDormant
	{
	}
}
