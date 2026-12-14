using System.Collections.Generic;
using FishMMO.Logging;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Rewards at a raid's end: the players of the fighting copy who killed a raider, or stood near the centre during the
	/// hold and are alive at the end, earn standing and coins with the side that won, if it is theirs. The raiders' loot is
	/// their normal loot and their kills the normal credit; nothing here changes that.
	/// </summary>
	/// <remarks>
	/// Coins are the game's currency attribute (the <c>Currency</c> template), credited and saved the way a corpse's coins
	/// are (<see cref="CharacterCurrency.TryAdd"/>, then the attribute save, undone if the save is refused). Like looted
	/// coins it is new money, so no ledger row (the ledger records what leaves the economy).
	/// </remarks>
	public partial class RaidSystem
	{
		/// <summary>The currency attribute template's name.</summary>
		public const string CurrencyTemplateName = "Currency";

		private readonly List<IPlayerCharacter> rewardPlayers = new List<IPlayerCharacter>();
		private CharacterAttributeTemplate currencyTemplate;
		private bool warnedNoCurrency;

		/// <summary>
		/// Rewards a raid's participants by its outcome, telling each what they earned. Returns how many took part (for the
		/// log), rewarded or not.
		/// </summary>
		private int RewardParticipants(ActiveRaid raid)
		{
			if (raid.Copy == null || !raid.Copy.Scene.IsValid() || !raid.Copy.Scene.isLoaded || !GatherPlayers(raid.Copy.Scene, rewardPlayers))
			{
				rewardPlayers.Clear();
				return raid.Killers.Count;
			}
			int involved = 0;
			for (int i = 0; i < rewardPlayers.Count; ++i)
			{
				IPlayerCharacter player = rewardPlayers[i];
				bool alive = IsAlive(player);
				if (!RaidServerRules.IsParticipant(raid.Killers.Contains(player.ID), raid.Near.Contains(player.ID), alive))
				{
					continue;
				}
				++involved;
				if (!player.TryGet(out IFactionStandings standings))
				{
					continue;
				}
				FactionAllianceLevel towardHolders = raid.HolderFaction != null
					? RaidServerRules.LevelForStanding(standings.GetStanding(raid.HolderFaction))
					: FactionAllianceLevel.Neutral;
				FactionAllianceLevel towardRaiders = raid.RaiderFaction != null
					? RaidServerRules.LevelForStanding(standings.GetStanding(raid.RaiderFaction))
					: FactionAllianceLevel.Neutral;
				switch (RaidServerRules.RewardFor(raid.Outcome, towardHolders, towardRaiders, raid.HolderFaction != null, raid.RaiderFaction != null))
				{
					case RaidServerRules.Reward.Defence:
						standings.Add(raid.HolderFaction, RaidRules.DefendStanding);
						Tell(player, $"{raid.TownName} held. +{RaidRules.DefendStanding} standing with the {raid.HolderFaction.Name}" +
							(GrantCoins(player, RaidRules.DefendCoins) ? $", {RaidRules.DefendCoins} coins." : "."));
						break;
					case RaidServerRules.Reward.Raid:
						standings.Add(raid.RaiderFaction, RaidRules.RaidStanding);
						Tell(player, $"{raid.TownName} fell to your allies. +{RaidRules.RaidStanding} standing with the {raid.RaiderFaction.Name}" +
							(GrantCoins(player, RaidRules.RaidCoins) ? $", {RaidRules.RaidCoins} coins." : "."));
						break;
				}
			}
			rewardPlayers.Clear();
			return involved;
		}

		/// <summary>The currency attribute template, found by name among the loaded attribute templates; null when not loaded.</summary>
		private CharacterAttributeTemplate CurrencyTemplate
		{
			get
			{
				if (currencyTemplate != null)
				{
					return currencyTemplate;
				}
				Dictionary<int, CharacterAttributeTemplate> all = CharacterAttributeTemplate.GetCache<CharacterAttributeTemplate>();
				if (all != null)
				{
					foreach (CharacterAttributeTemplate template in all.Values)
					{
						if (template != null && template.name == CurrencyTemplateName)
						{
							currencyTemplate = template;
							break;
						}
					}
				}
				if (currencyTemplate == null && !warnedNoCurrency)
				{
					warnedNoCurrency = true;
					Log.Warning("RaidSystem", $"No '{CurrencyTemplateName}' attribute template is loaded: raid rewards give standing only.");
				}
				return currencyTemplate;
			}
		}

		/// <summary>
		/// Credits coins to a player and saves the change; undone (and false) when the balance has no room or the save is
		/// refused, as the corpse-loot path does.
		/// </summary>
		internal bool GrantCoins(IPlayerCharacter player, int amount)
		{
			CharacterAttributeTemplate template = CurrencyTemplate;
			if (player == null || template == null || amount <= 0 ||
				!CharacterCurrency.TryGetBalance(player, template, out long balance) || (long)int.MaxValue - balance < amount)
			{
				return false;
			}
			if (!CharacterCurrency.TryAdd(player, template, amount))
			{
				return false;
			}
			if (!TryPersistCharacterAttributes(player))
			{
				// A refused save: the grant is taken back rather than left to a save that may never come.
				if (!CharacterCurrency.TrySpend(player, template, amount))
				{
					Log.Warning("RaidSystem", $"Raid reward of {amount} to CharID={player.ID} could not be saved or taken back; it stays on the character.");
				}
				return false;
			}
			return true;
		}
	}
}
