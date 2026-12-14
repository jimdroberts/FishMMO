using System;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// One raid on a settlement, from its claim to its end. See <see cref="Data.RaidLogData"/>.
	/// </summary>
	/// <remarks>
	/// <para>The row is the claim: at most one row per (world, scene, target) may be Active
	/// (<see cref="Outcome"/> zero), enforced by a partial unique index, so two stacked copies or
	/// two scene servers cannot start the same raid. The row is then finished once with the
	/// outcome and the tallies, and kept as the staff audit.</para>
	/// <para><see cref="Kind"/> and <see cref="Outcome"/> are <c>FishMMO.Shared.RaidKind</c> and
	/// <c>FishMMO.Shared.RaidOutcome</c> values stored as their underlying values; this assembly
	/// cannot reference the shared enums. Do not renumber either side.</para>
	/// </remarks>
	public class RaidLogEntity
	{
		/// <summary>Primary key.</summary>
		public long ID { get; set; }

		/// <summary>The world server the raid belongs to.</summary>
		public long WorldServerID { get; set; }

		/// <summary>The scene the target settlement stands in.</summary>
		public string SceneName { get; set; }

		/// <summary>The raided settlement's point-of-interest id.</summary>
		public int TargetSiteID { get; set; }

		/// <summary>Where the raiders came from: the camp's site id, or the resettling town's.</summary>
		public int SourceSiteID { get; set; }

		/// <summary>Raid 0, Resettle 1 (<c>FishMMO.Shared.RaidKind</c>).</summary>
		public byte Kind { get; set; }

		/// <summary>The raiding faction's template ID; may be negative, zero for none.</summary>
		public int RaiderFactionID { get; set; }

		/// <summary>The raiders' race template ID; may be negative, zero for none.</summary>
		public int RaiderRaceID { get; set; }

		/// <summary>
		/// Active 0, Won 1, Repelled 2, TimedOut 3, Cancelled 4, Abandoned 5
		/// (<c>FishMMO.Shared.RaidOutcome</c>).
		/// </summary>
		public byte Outcome { get; set; }

		/// <summary>When the raid was claimed (UTC), stamped by the database clock.</summary>
		public DateTime StartedAt { get; set; }

		/// <summary>When the raid ended (UTC, database clock); null while Active.</summary>
		public DateTime? EndedAt { get; set; }

		/// <summary>The scene server that claimed and fights the raid.</summary>
		public string ClaimedBy { get; set; }

		/// <summary>How many raiders were mustered.</summary>
		public int Raiders { get; set; }

		/// <summary>How many raiders were killed.</summary>
		public int RaidersKilled { get; set; }

		/// <summary>How many of the town's people were killed.</summary>
		public int DefendersKilled { get; set; }

		/// <summary>How many players took part.</summary>
		public int PlayersInvolved { get; set; }

		/// <summary>Free text for the audit (who started or stopped it, why it was abandoned); null for none.</summary>
		public string? Note { get; set; }
	}
}
