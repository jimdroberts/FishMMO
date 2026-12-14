using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// Entity configuration for <see cref="SettlementHistoryEntity"/>.
	/// </summary>
	public class SettlementHistoryEntityConfiguration : IEntityTypeConfiguration<SettlementHistoryEntity>
	{
		/// <inheritdoc/>
		public void Configure(EntityTypeBuilder<SettlementHistoryEntity> builder)
		{
			builder.ToTable("settlement_history");

			// Primary Key
			builder.HasKey(e => e.ID);

			builder.Property(e => e.ID)
				.ValueGeneratedOnAdd();

			builder.Property(e => e.WorldServerID)
				.IsRequired();

			builder.Property(e => e.SceneName)
				.IsRequired()
				.HasMaxLength(100);

			builder.Property(e => e.SiteID)
				.IsRequired();

			builder.Property(e => e.FromCondition)
				.IsRequired();

			builder.Property(e => e.FromRaceID)
				.IsRequired();

			builder.Property(e => e.FromFactionID)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.ToCondition)
				.IsRequired();

			builder.Property(e => e.ToRaceID)
				.IsRequired();

			builder.Property(e => e.ToFactionID)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.Name)
				.IsRequired(false)
				.HasMaxLength(128);

			builder.Property(e => e.Cause)
				.IsRequired()
				.HasMaxLength(32);

			builder.Property(e => e.Actor)
				.IsRequired()
				.HasMaxLength(64)
				.HasDefaultValue(string.Empty);

			builder.Property(e => e.At)
				.IsRequired()
				.HasDefaultValueSql("timezone('UTC', CURRENT_TIMESTAMP)");

			/* One settlement's history, newest first:
			 *   WHERE world_server_id = @world AND scene_name = @scene AND site_id = @site ORDER BY at DESC
			 * Three equalities then the order column, so the read is an index range walked backwards. */
			builder.HasIndex(e => new { e.WorldServerID, e.SceneName, e.SiteID, e.At });
		}
	}
}
