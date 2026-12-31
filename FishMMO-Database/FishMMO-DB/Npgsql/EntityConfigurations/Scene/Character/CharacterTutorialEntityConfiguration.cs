using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishMMO.Database.Npgsql.Entities
{
	/// <summary>
	/// Entity configuration for <see cref="CharacterTutorialEntity"/>.
	/// </summary>
	public class CharacterTutorialEntityConfiguration : IEntityTypeConfiguration<CharacterTutorialEntity>
	{
		/// <inheritdoc/>
		public void Configure(EntityTypeBuilder<CharacterTutorialEntity> builder)
		{
			builder.ToTable("character_tutorial");

			// One row per character: the character IS the key, and the upsert arbitrates on it.
			builder.HasKey(e => e.CharacterID);

			builder.Property(e => e.CharacterID)
				.IsRequired()
				.ValueGeneratedNever();

			builder.Property(e => e.State).IsRequired();
			builder.Property(e => e.Step).IsRequired();
			builder.Property(e => e.Granted).IsRequired().HasDefaultValue(0);
			builder.Property(e => e.TipsSeen).IsRequired().HasDefaultValue(0L);

			builder.Property(e => e.TimeUpdated)
				.IsRequired()
				.HasDefaultValueSql("timezone('UTC', CURRENT_TIMESTAMP)");

			builder.HasOne(e => e.Character)
				.WithOne()
				.HasForeignKey<CharacterTutorialEntity>(e => e.CharacterID)
				.OnDelete(DeleteBehavior.NoAction);
		}
	}
}
