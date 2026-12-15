using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Logging;
using FishMMO.Server.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;

[assembly: FishMMO.Server.Implementation.World.SceneServer.CharacterPersistence(typeof(FishMMO.Server.Implementation.World.SceneServer.FactionPersistence))]

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Faction standings in the character load and save (Factions module), over the existing <c>character_factions</c>
	/// table. Was hard-coded in <c>CharacterSystem.Loading</c>/<c>Saving</c>; removing the module leaves the table and its
	/// rows as they are.
	/// </summary>
	/// <remarks>
	/// Same shape as achievements: <see cref="Faction.MarkChanged"/> on mutation, a version bump at capture, and a
	/// confirmation that clears only a still-matching version. Restored as persisted, so nothing is dirty after a login.
	/// </remarks>
	public sealed class FactionPersistence : CharacterPersistenceParticipant
	{
		public override string Name => "factions";

		public override CharacterRows CreateRows() => new CharacterRows<CharacterFactionData>(row => row.CharacterID, 8);

		public override async Task<CharacterFetch> FetchAsync(ICharacterPersistenceHost host, long characterID)
		{
			if (host.Services == null || !host.Services.TryGet<ICharacterFactionService>(out var factionService))
			{
				return CharacterFetch.Ok(null);
			}
			var result = await factionService.FetchAsync(characterID);
			return result.IsSuccess
				? CharacterFetch.Ok(result.Data)
				: CharacterFetch.Failed(result.ErrorCode.ToString(), result.ErrorMessage);
		}

		public override void Apply(ICharacter character, object fetched)
		{
			if (!character.TryGet(out IFactionStandings factionController))
			{
				return;
			}
			if (fetched is IReadOnlyList<CharacterFactionData> factionData)
			{
				foreach (CharacterFactionData faction in factionData)
				{
					// A number with a whole group is a row under the group's ID.
					FactionGroupStanding group = factionController.RestoreGroupStanding(faction.TemplateID, faction.Value);
					if (group != null)
					{
						group.Version = faction.Version;
						group.MarkPersisted(faction.Version);
						continue;
					}
					factionController.SetFaction(faction.TemplateID, faction.Value, true);
					if (factionController.Factions.TryGetValue(faction.TemplateID, out Faction fac))
					{
						fac.Version = faction.Version;
						// Restored, not changed: the database already holds this.
						fac.MarkPersisted(faction.Version);
					}
				}
			}
		}

		public override void Capture(ICharacter character, CharacterRows rows)
		{
			if (!character.TryGet(out IFactionStandings factionController))
			{
				return;
			}
			List<CharacterFactionData> factions = ((CharacterRows<CharacterFactionData>)rows).Items;
			foreach (var kvp in factionController.Factions)
			{
				Faction faction = kvp.Value;
				if (faction == null || !faction.PersistenceDirty)
				{
					continue;
				}
				faction.Version++;
				factions.Add(new CharacterFactionData(
					id: 0,
					version: faction.Version,
					characterID: character.ID,
					templateID: kvp.Key,
					value: faction.Value));
			}
			if (factionController.GroupStandings == null)
			{
				return;
			}
			foreach (KeyValuePair<int, FactionGroupStanding> kvp in factionController.GroupStandings)
			{
				FactionGroupStanding group = kvp.Value;
				if (!group.PersistenceDirty)
				{
					continue;
				}
				group.Version++;
				// Settled: kills of a fight still under way are counted, so a crash or a logout in it loses none.
				factions.Add(new CharacterFactionData(
					id: 0,
					version: group.Version,
					characterID: character.ID,
					templateID: kvp.Key,
					value: group.Settled));
			}
		}

		public override async Task<bool> SaveAsync(ICharacterPersistenceHost host, CharacterRows rows, IReadOnlyCollection<CharacterSessionLeaseData> claims)
		{
			List<CharacterFactionData> factions = ((CharacterRows<CharacterFactionData>)rows).Items;
			try
			{
				if (factions.Count == 0 || host.Services == null || !host.Services.TryGet<ICharacterFactionService>(out var factionService))
				{
					return true;
				}
				DatabaseResult<BulkWriteResult> result = await factionService.PersistOwnedAsync(factions, claims);
				bool written = await BulkWriteReporting.ReportAsync("CharacterSystem", "Faction save", result);
				if (BulkWriteReporting.MayClearDirtyMarks(result))
				{
					host.TryEnqueueMainThread(() => MarkPersisted(host, factions));
				}
				return written || !result.IsTransient;
			}
			catch (Exception ex)
			{
				await Log.Error("CharacterSystem", $"Faction save failed: {ex}");
				return false;
			}
		}

		private static void MarkPersisted(ICharacterPersistenceHost host, List<CharacterFactionData> factions)
		{
			for (int i = 0; i < factions.Count; ++i)
			{
				CharacterFactionData saved = factions[i];
				if (!host.TryGetResidentCharacter(saved.CharacterID, out IPlayerCharacter character) ||
					!character.TryGet(out IFactionStandings factionController))
				{
					continue;
				}
				if (factionController.Factions.TryGetValue(saved.TemplateID, out Faction faction) && faction != null)
				{
					faction.MarkPersisted(saved.Version);
				}
				else if (factionController.GroupStandings != null && factionController.GroupStandings.TryGetValue(saved.TemplateID, out FactionGroupStanding group))
				{
					group.MarkPersisted(saved.Version);
				}
			}
		}
	}
}
