using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// Entity configuration for <see cref="WorldSettlementEntity"/>.
	/// </summary>
	public class WorldSettlementEntityConfiguration : IEntityTypeConfiguration<WorldSettlementEntity>
	{
		/// <inheritdoc/>
		public void Configure(EntityTypeBuilder<WorldSettlementEntity> builder)
		{
			builder.ToTable("world_settlements");

			/* (world, scene, site) is the identity. The scene load reads one world's rows for the
			 * scenes it hosts, a prefix of the key; and the upsert in SettlementService.SetAsync names
			 * these columns in its ON CONFLICT clause, so the key is load-bearing for that statement. */
			builder.HasKey(e => new { e.WorldServerID, e.SceneName, e.SiteID });

			builder.Property(e => e.WorldServerID)
				.IsRequired();

			builder.Property(e => e.SceneName)
				.IsRequired()
				.HasMaxLength(100);

			builder.Property(e => e.SiteID)
				.IsRequired();

			builder.Property(e => e.Condition)
				.IsRequired()
				.HasDefaultValue((byte)0);

			builder.Property(e => e.HolderRaceID)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.HolderFactionID)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.Name)
				.IsRequired(false)
				.HasMaxLength(128);

			builder.Property(e => e.Revision)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.UpdatedAt)
				.IsRequired()
				.HasDefaultValueSql("timezone('UTC', CURRENT_TIMESTAMP)");

			builder.Property(e => e.UpdatedBy)
				.IsRequired()
				.HasMaxLength(64)
				.HasDefaultValue(string.Empty);

			/* The poll: one world's rows changed at or after a watermark,
			 *   WHERE world_server_id = @world AND updated_at >= @since AND scene_name = ANY(@scenes)
			 * The world is an equality and leads; the time is the range scanned inside it. The scene
			 * filter is left to the heap: a poll window holds a handful of rows. */
			builder.HasIndex(e => new { e.WorldServerID, e.UpdatedAt });

			/* Held = 0, Occupied = 1, Sacked = 2 (FishMMO.Shared.SettlementCondition). The race and
			 * faction columns take no sign check: template IDs are deterministic string hashes and
			 * half of them are negative; zero alone means none. */
			builder.HasCheckConstraint("ck_world_settlements_condition", "condition BETWEEN 0 AND 2");
		}
	}
}
