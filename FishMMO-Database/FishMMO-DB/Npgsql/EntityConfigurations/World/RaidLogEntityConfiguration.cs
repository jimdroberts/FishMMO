using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// Entity configuration for <see cref="RaidLogEntity"/>.
	/// </summary>
	public class RaidLogEntityConfiguration : IEntityTypeConfiguration<RaidLogEntity>
	{
		/// <inheritdoc/>
		public void Configure(EntityTypeBuilder<RaidLogEntity> builder)
		{
			builder.ToTable("raid_log");

			// Primary Key
			builder.HasKey(e => e.ID);

			builder.Property(e => e.ID)
				.ValueGeneratedOnAdd();

			builder.Property(e => e.WorldServerID)
				.IsRequired();

			builder.Property(e => e.SceneName)
				.IsRequired()
				.HasMaxLength(100);

			builder.Property(e => e.TargetSiteID)
				.IsRequired();

			builder.Property(e => e.SourceSiteID)
				.IsRequired();

			builder.Property(e => e.Kind)
				.IsRequired()
				.HasDefaultValue((byte)0);

			builder.Property(e => e.RaiderFactionID)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.RaiderRaceID)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.Outcome)
				.IsRequired()
				.HasDefaultValue((byte)0);

			builder.Property(e => e.StartedAt)
				.IsRequired()
				.HasDefaultValueSql("timezone('UTC', CURRENT_TIMESTAMP)");

			builder.Property(e => e.EndedAt)
				.IsRequired(false);

			builder.Property(e => e.ClaimedBy)
				.IsRequired()
				.HasMaxLength(64)
				.HasDefaultValue(string.Empty);

			builder.Property(e => e.Raiders)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.RaidersKilled)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.DefendersKilled)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.PlayersInvolved)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.Note)
				.IsRequired(false)
				.HasMaxLength(256);

			/* The claim: at most one Active raid per (world, scene, target). RaidService.TryClaimAsync
			 * inserts with ON CONFLICT (world_server_id, scene_name, target_site_id) WHERE outcome = 0
			 * DO NOTHING, which infers this index, so the column list and the predicate are
			 * load-bearing for that statement. It also serves the read of the active raids. */
			builder.HasIndex(e => new { e.WorldServerID, e.SceneName, e.TargetSiteID })
				.IsUnique()
				.HasFilter("outcome = 0")
				.HasDatabaseName("ix_raid_log_one_active");

			/* The staff log, newest first:
			 *   WHERE world_server_id = @world AND scene_name = @scene ORDER BY started_at DESC
			 * Two equalities then the order column, so the read is an index range walked backwards;
			 * a town filter is left to the heap. */
			builder.HasIndex(e => new { e.WorldServerID, e.SceneName, e.StartedAt });

			/* Raid 0, Resettle 1 (FishMMO.Shared.RaidKind); Active 0, Won 1, Repelled 2, TimedOut 3,
			 * Cancelled 4, Abandoned 5 (FishMMO.Shared.RaidOutcome). An ended raid has its end time. */
			builder.HasCheckConstraint("ck_raid_log_kind", "kind BETWEEN 0 AND 1");
			builder.HasCheckConstraint("ck_raid_log_outcome", "outcome BETWEEN 0 AND 5");
			builder.HasCheckConstraint("ck_raid_log_ended_at", "outcome = 0 OR ended_at IS NOT NULL");
		}
	}
}
