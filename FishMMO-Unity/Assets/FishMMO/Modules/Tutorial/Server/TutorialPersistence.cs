using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;

[assembly: FishMMO.Server.Implementation.World.SceneServer.CharacterPersistence(typeof(FishMMO.Server.Implementation.World.SceneServer.TutorialPersistenceParticipant))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Loads and saves a character's tutorial progress (<c>character_tutorial</c>) with the character, so what it has been
	/// given and how far it has come are written together.
	/// </summary>
	/// <remarks>
	/// A character without a row was made before there was a choice: its state is <see cref="TutorialState.None"/> and nothing
	/// is ever written for it.
	/// </remarks>
	public sealed class TutorialPersistenceParticipant : CharacterPersistenceParticipant
	{
		public override string Name => "tutorial";

		public override CharacterRows CreateRows() => new CharacterRows<CharacterTutorialData>(row => row.CharacterID);

		public override async Task<CharacterFetch> FetchAsync(ICharacterPersistenceHost host, long characterID)
		{
			if (host.Services == null || !host.Services.TryGet<ICharacterTutorialService>(out var service))
			{
				return CharacterFetch.Ok(null);
			}
			DatabaseResult<CharacterTutorialData?> result = await service.FetchAsync(characterID);
			return result.IsSuccess
				? CharacterFetch.Ok(result.Data)
				: CharacterFetch.Failed(result.ErrorCode.ToString(), result.ErrorMessage);
		}

		public override void Apply(ICharacter character, object fetched)
		{
			if (character == null)
			{
				return;
			}
			character.Component<TutorialProgress>() = fetched is CharacterTutorialData row
				? new TutorialProgress
				{
					State = (TutorialState)row.State,
					Step = row.Step,
					Granted = (TutorialGrants)row.Granted,
					TipsSeen = row.TipsSeen,
				}
				: default;
		}

		public override void Capture(ICharacter character, CharacterRows rows)
		{
			if (character == null)
			{
				return;
			}
			ref TutorialProgress progress = ref character.Component<TutorialProgress>();
			if (!progress.Dirty || progress.State == TutorialState.None)
			{
				return;
			}
			((CharacterRows<CharacterTutorialData>)rows).Items.Add(RowOf(character.ID, in progress));
		}

		public override async Task<bool> SaveAsync(ICharacterPersistenceHost host, CharacterRows rows, IReadOnlyCollection<CharacterSessionLeaseData> claims)
		{
			List<CharacterTutorialData> items = ((CharacterRows<CharacterTutorialData>)rows).Items;
			if (items.Count == 0 || host.Services == null || !host.Services.TryGet<ICharacterTutorialService>(out var service))
			{
				return true;
			}

			bool allLanded = true;
			var landed = new List<CharacterTutorialData>(items.Count);
			foreach (CharacterTutorialData row in items)
			{
				try
				{
					DatabaseResult result = await service.SaveAsync(row);
					if (result.IsSuccess)
					{
						landed.Add(row);
					}
					else
					{
						allLanded = false;
						await Log.Warning("CharacterSystem", $"Tutorial save failed for character {row.CharacterID}: [{result.ErrorCode}] {result.ErrorMessage}");
					}
				}
				catch (Exception ex)
				{
					allLanded = false;
					await Log.Error("CharacterSystem", $"Tutorial save threw for character {row.CharacterID}: {ex}");
				}
			}

			if (landed.Count > 0)
			{
				host.TryEnqueueMainThread(() =>
				{
					foreach (CharacterTutorialData row in landed)
					{
						if (host.TryGetResidentCharacter(row.CharacterID, out IPlayerCharacter character))
						{
							ref TutorialProgress progress = ref character.Component<TutorialProgress>();
							// Moved on while the write was under way: the next save takes it.
							if (SameAs(in progress, in row))
							{
								progress.Dirty = false;
							}
						}
					}
				});
			}
			return allLanded;
		}

		private static CharacterTutorialData RowOf(long characterID, in TutorialProgress progress)
		{
			return new CharacterTutorialData(characterID, (short)progress.State, progress.Step, (int)progress.Granted, progress.TipsSeen);
		}

		private static bool SameAs(in TutorialProgress progress, in CharacterTutorialData row)
		{
			return (short)progress.State == row.State && progress.Step == row.Step &&
				(int)progress.Granted == row.Granted && progress.TipsSeen == row.TipsSeen;
		}
	}
}
