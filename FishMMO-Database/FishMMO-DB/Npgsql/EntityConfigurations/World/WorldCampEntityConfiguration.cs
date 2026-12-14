using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// Entity configuration for <see cref="WorldCampEntity"/>.
	/// </summary>
	public class WorldCampEntityConfiguration : IEntityTypeConfiguration<WorldCampEntity>
	{
		/// <inheritdoc/>
		public void Configure(EntityTypeBuilder<WorldCampEntity> builder)
		{
			builder.ToTable("world_camps");

			/* (world, scene, site) is the identity. The scene load reads one world's rows for the
			 * scenes it hosts, a prefix of the key; and the upsert in RaidService.AdjustCampAsync
			 * names these columns in its ON CONFLICT clause, so the key is load-bearing for it. */
			builder.HasKey(e => new { e.WorldServerID, e.SceneName, e.SiteID });

			builder.Property(e => e.WorldServerID)
				.IsRequired();

			builder.Property(e => e.SceneName)
				.IsRequired()
				.HasMaxLength(100);

			builder.Property(e => e.SiteID)
				.IsRequired();

			builder.Property(e => e.Strength)
				.IsRequired()
				.HasDefaultValue(0);

			builder.Property(e => e.AtUtc)
				.IsRequired()
				.HasDefaultValueSql("timezone('UTC', CURRENT_TIMESTAMP)");

			builder.Property(e => e.UpdatedBy)
				.IsRequired()
				.HasMaxLength(64)
				.HasDefaultValue(string.Empty);

			builder.HasCheckConstraint("ck_world_camps_strength", "strength >= 0");
		}
	}
}
