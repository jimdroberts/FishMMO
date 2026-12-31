using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Entities;
using FishMMO.Database.Npgsql.Services.Interfaces;

namespace FishMMO.Database.Npgsql.Services
{
	/// <summary>
	/// Persists how far a character is in its race's tutorial (<c>character_tutorial</c>): one row, replaced on every save.
	/// </summary>
	public sealed class CharacterTutorialService : BaseService<CharacterTutorialEntity>, ICharacterTutorialService
	{
		public CharacterTutorialService(INpgsqlDbContextFactory dbContextFactory) : base(dbContextFactory)
		{
		}

		/// <inheritdoc/>
		public async Task<DatabaseResult> SaveAsync(CharacterTutorialData progress, CancellationToken cancellationToken = default)
		{
			if (progress.CharacterID <= 0)
			{
				return DatabaseResult.Failure(DatabaseErrorCodes.ValidationError, "Character ID must be greater than 0.");
			}
			if (progress.State < 0 || progress.Step < 0)
			{
				return DatabaseResult.Failure(DatabaseErrorCodes.ValidationError, "The tutorial's state and step cannot be negative.");
			}

			return await ExecuteWriteAsync(async dbContext =>
			{
				var sql = $@"
					INSERT INTO {TableName}
						(character_id, state, step, granted, tips_seen, time_updated)
					VALUES ({{0}}, {{1}}, {{2}}, {{3}}, {{4}}, {{5}})
					ON CONFLICT (character_id)
					DO UPDATE SET
						state = EXCLUDED.state,
						step = EXCLUDED.step,
						granted = EXCLUDED.granted,
						tips_seen = EXCLUDED.tips_seen,
						time_updated = EXCLUDED.time_updated;";

				await dbContext.Database
					.ExecuteSqlRawAsync(sql, new object[]
					{
						progress.CharacterID, progress.State, progress.Step, progress.Granted, progress.TipsSeen, DateTime.UtcNow,
					}, cancellationToken)
					.ConfigureAwait(false);
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		/// <remarks>Null when the character was made without a choice about the tutorial.</remarks>
		public async Task<DatabaseResult<CharacterTutorialData?>> FetchAsync(long characterId, CancellationToken cancellationToken = default)
		{
			if (characterId <= 0)
			{
				return DatabaseResult<CharacterTutorialData?>.Failure(DatabaseErrorCodes.ValidationError, "Character ID must be greater than 0.");
			}

			return await ExecuteReadAsync(async dbContext =>
			{
				CharacterTutorialEntity entity = await dbContext.Set<CharacterTutorialEntity>()
					.AsNoTracking()
					.FirstOrDefaultAsync(t => t.CharacterID == characterId, cancellationToken)
					.ConfigureAwait(false);
				return entity == null
					? (CharacterTutorialData?)null
					: new CharacterTutorialData(entity.CharacterID, entity.State, entity.Step, entity.Granted, entity.TipsSeen);
			}, cancellationToken: cancellationToken).ConfigureAwait(false);
		}

		/// <inheritdoc/>
		/// <remarks>Character deletion only.</remarks>
		public async Task<DatabaseResult> DeleteAsync(long characterId, CancellationToken cancellationToken = default)
		{
			if (characterId <= 0)
			{
				return DatabaseResult.Failure(DatabaseErrorCodes.ValidationError, "Character ID must be greater than 0.");
			}

			return await ExecuteWriteAsync(async dbContext =>
			{
				var sql = $@"DELETE FROM {TableName} WHERE character_id = {{0}}";
				await dbContext.Database
					.ExecuteSqlRawAsync(sql, new object[] { characterId }, cancellationToken)
					.ConfigureAwait(false);
			}, saveChanges: false, cancellationToken: cancellationToken).ConfigureAwait(false);
		}
	}
}
