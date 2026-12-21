using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using FishMMO.DiscordBot.Data;

namespace FishMMO.DiscordBot.Services
{
	/// <summary>
	/// Manages bridge bans — prevents specific game characters or accounts
	/// from having their messages forwarded between Discord and the game.
	/// </summary>
	/// <remarks>
	/// Character names and account names are separate namespaces, so each ban is keyed by its kind as well as its
	/// name ("character:bob", "account:bob"). With one shared key, banning the character "bob" also silenced
	/// whoever owned the account "bob", and unbanning one lifted the other. Bans saved under a bare name by older
	/// bots are re-keyed by their <see cref="BridgeBanEntry.IsAccountBan"/> flag the first time the bans are read.
	/// </remarks>
	public class BridgeBanService
	{
		private readonly BotConfigurationService botConfigService;
		private readonly ILogger<BridgeBanService> logger;

		/// <summary>
		/// Initializes a new instance of the <see cref="BridgeBanService"/> class.
		/// </summary>
		public BridgeBanService(
			BotConfigurationService botConfigService,
			ILogger<BridgeBanService> logger)
		{
			this.botConfigService = botConfigService;
			this.logger = logger;
			logger.LogInformation("BridgeBanService initialized.");
		}

		/// <summary>
		/// Checks whether a character name or account name is bridge-banned.
		/// </summary>
		/// <param name="characterName">The character name to check.</param>
		/// <param name="accountName">The account name to check.</param>
		/// <returns>True if either the character or account is bridge-banned.</returns>
		public bool IsBridgeBanned(string? characterName, string? accountName)
		{
			// The relay reads on its own timer while commands change the bans: under the data lock.
			lock (botConfigService.PersistentDataLock)
			{
				var bans = Bans();

				if (!string.IsNullOrEmpty(characterName) && bans.ContainsKey(KeyFor(characterName, isAccount: false)))
				{
					return true;
				}

				if (!string.IsNullOrEmpty(accountName) && bans.ContainsKey(KeyFor(accountName, isAccount: true)))
				{
					return true;
				}

				return false;
			}
		}

		/// <summary>The ban key for a name of one kind.</summary>
		internal static string KeyFor(string name, bool isAccount)
		{
			return (isAccount ? "account:" : "character:") + name.Trim().ToLowerInvariant();
		}

		/// <summary>The bans, with any bare-name keys from older bots re-keyed. Call under the data lock.</summary>
		private Dictionary<string, BridgeBanEntry> Bans()
		{
			var bans = botConfigService.GetPersistentData().BridgeBans;
			List<string>? legacy = null;
			foreach (string key in bans.Keys)
			{
				if (!key.StartsWith("account:") && !key.StartsWith("character:"))
				{
					(legacy ??= new List<string>()).Add(key);
				}
			}
			if (legacy != null)
			{
				foreach (string key in legacy)
				{
					BridgeBanEntry entry = bans[key];
					bans.Remove(key);
					bans.TryAdd(KeyFor(string.IsNullOrEmpty(entry.Name) ? key : entry.Name, entry.IsAccountBan), entry);
				}
			}
			return bans;
		}

		/// <summary>
		/// Adds a bridge ban for the specified name.
		/// </summary>
		/// <param name="name">The character or account name to ban.</param>
		/// <param name="isAccountBan">True if this bans an account name; false for character name.</param>
		/// <param name="bannedBy">Who issued the ban.</param>
		/// <param name="reason">Reason for the ban.</param>
		/// <returns>True if the ban was added; false if already banned.</returns>
		public bool AddBridgeBan(string name, bool isAccountBan, string bannedBy, string reason)
		{
			string key = KeyFor(name, isAccountBan);
			lock (botConfigService.PersistentDataLock)
			{
				var bans = Bans();

				if (bans.ContainsKey(key))
				{
					return false;
				}

				bans[key] = new BridgeBanEntry
				{
					Name = name,
					IsAccountBan = isAccountBan,
					BannedBy = bannedBy,
					Reason = reason,
					CreatedAtUtc = DateTime.UtcNow
				};
			}

			logger.LogInformation(
				"Bridge ban added: '{Name}' (Account: {IsAccount}) by '{BannedBy}'. Reason: {Reason}",
				name, isAccountBan, bannedBy, reason);

			return true;
		}

		/// <summary>
		/// Removes a bridge ban for the specified name.
		/// </summary>
		/// <param name="name">The character or account name to unban.</param>
		/// <param name="isAccountBan">True to lift an account ban; false for a character ban.</param>
		/// <returns>True if the ban was removed; false if not found.</returns>
		public bool RemoveBridgeBan(string name, bool isAccountBan)
		{
			string key = KeyFor(name, isAccountBan);
			bool removed;
			lock (botConfigService.PersistentDataLock)
			{
				removed = Bans().Remove(key);
			}

			if (removed)
			{
				logger.LogInformation("Bridge ban removed for '{Name}'.", name);
			}

			return removed;
		}

		/// <summary>
		/// Returns all current bridge bans.
		/// </summary>
		public IReadOnlyCollection<BridgeBanEntry> GetAllBans()
		{
			// A copy: the live collection can change under the caller's enumeration.
			lock (botConfigService.PersistentDataLock)
			{
				return new List<BridgeBanEntry>(Bans().Values);
			}
		}
	}
}