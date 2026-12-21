using System;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Who holds a settlement, against how it was cut.
	/// </summary>
	/// <remarks>Values are explicit because they cross the wire and are stored in the database.</remarks>
	public enum SettlementCondition : byte
	{
		/// <summary>Held by the race it was cut for (<see cref="SettlementSite.OriginalRaceKey"/>).</summary>
		Held = 0,

		/// <summary>Taken by another race: its people are that race, and it carries a name in that race's style.</summary>
		Occupied = 1,

		/// <summary>
		/// Sacked: none of its people live there. A ruin may be held by squatters (the raiders who sacked it, a garrison
		/// only): see <see cref="SettlementState.HolderRaceID"/> and <see cref="SettlementState.HolderFactionID"/>.
		/// </summary>
		Sacked = 2,
	}

	/// <summary>
	/// A settlement's override: how it differs from the scene as cut. No override means held by its original race under its
	/// original name.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Kept per scene NAME (<see cref="SettlementStates"/>), not per loaded copy: every stacked copy of a scene, on every
	/// scene server, shows the same holder. Only overrides travel (<see cref="SettlementSceneState"/>); everything else
	/// about a site is read from the scene on both peers (<see cref="SettlementRegistry"/>).
	/// </para>
	/// <para>
	/// An override that reads <see cref="SettlementCondition.Held"/> with no holder and no name (<see cref="IsRestore"/>) is
	/// the same as none: a restored town is written that way rather than deleted, so every peer polling for changes sees
	/// the restore.
	/// </para>
	/// </remarks>
	[Serializable]
	[NetworkType]
	public struct SettlementState
	{
		/// <summary>The site (<see cref="SettlementSite.SiteId"/>).</summary>
		public int SiteId;

		/// <summary>Held, occupied or sacked.</summary>
		public SettlementCondition Condition;

		/// <summary>
		/// The holder's <see cref="RaceTemplate"/> ID; 0 when held by the original race. When sacked, the squatters' race
		/// (the raiders who took it), 0 for nobody: a ruin's squatters are not its holders (<see cref="SettlementStates.HolderRace"/>
		/// stays null for it; <see cref="SettlementStates.SquatterRace"/> reads them).
		/// </summary>
		public int HolderRaceID;

		/// <summary>
		/// The squatters' sworn faction (a <c>FactionTemplate</c> ID) when a sacked settlement is held by a non-race faction
		/// (brigands, corsairs...); 0 otherwise, and always 0 unless sacked: an occupier fights for its race's own faction.
		/// </summary>
		public int HolderFactionID;

		/// <summary>The settlement's name now; null or empty for its original name.</summary>
		public string Name;

		/// <summary>Bumped on every change of this site; a state older than the one held is ignored.</summary>
		public int Revision;

		/// <summary>True when this override changes nothing: held, no holder named, no faction named, no new name.</summary>
		public bool IsRestore => Condition == SettlementCondition.Held && HolderRaceID == 0 && HolderFactionID == 0 && string.IsNullOrEmpty(Name);

		/// <summary>Whether two states say the same thing.</summary>
		public bool SameAs(SettlementState other)
			=> SiteId == other.SiteId && Condition == other.Condition && HolderRaceID == other.HolderRaceID && HolderFactionID == other.HolderFactionID
				&& string.Equals(Name ?? string.Empty, other.Name ?? string.Empty, StringComparison.Ordinal) && Revision == other.Revision;

		/// <inheritdoc />
		public override string ToString() => $"site {SiteId}: {Condition} race {HolderRaceID} faction {HolderFactionID} \"{Name}\" r{Revision}";
	}
}
