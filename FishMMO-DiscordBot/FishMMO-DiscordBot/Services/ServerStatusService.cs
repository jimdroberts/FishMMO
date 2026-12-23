using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using Discord.Net;
using Discord.WebSocket;
using FishMMO.Database.Npgsql;
using FishMMO.DiscordBot.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FishMMO.DiscordBot.Services
{
	/// <summary>What a server's status message shows.</summary>
	internal enum ServerStatusKind
	{
		Offline = 0,
		Online = 1,
		ShuttingDown = 2,
		Maintenance = 3,
	}

	/// <summary>One login or world server as the database last described it.</summary>
	internal sealed class ServerStatusSnapshot
	{
		internal string Kind = string.Empty;
		internal string Name = string.Empty;
		internal bool Online;
		internal int Players;
		internal bool Locked;
		internal DateTime? ShutdownAtUtc;
		internal string? MaintenanceReason;
	}

	/// <summary>
	/// Keeps one message per login and world server in a read-only #server-status channel, edited in place when a
	/// server comes up, goes down, is shutting down or is under maintenance.
	/// </summary>
	/// <remarks>
	/// <para>Status comes from the database the servers already pulse into: a server whose pulse is older than
	/// <c>OfflineAfterSeconds</c> (by the database's clock) is offline, and a login server's row is deleted when it
	/// stops, so a server the board knows but the database no longer lists is offline too.</para>
	/// <para>The board can never flood Discord. It only ever edits its own messages; it posts a new one only when a
	/// server has none (first sight, or its message was deleted, at most once every <see cref="RepostGap"/> per
	/// server); it edits a message only when what it shows changes, and a players-count change waits
	/// <c>CountEditMinutes</c>; every request is spaced <see cref="RequestGap"/> apart; and a refusal (403) pauses
	/// the whole board for <see cref="ForbiddenPause"/> instead of repeating, since repeated 401/403/404s count
	/// toward Discord's invalid-request limit, which bans the bot's address. "Since" times use Discord's own
	/// relative timestamps, which count up in the client without any edit.</para>
	/// </remarks>
	public sealed class ServerStatusService : BackgroundService
	{
		internal const string LoginKind = "login";
		internal const string WorldKind = "world";

		private static readonly TimeSpan RequestGap = TimeSpan.FromMilliseconds(1250);
		private static readonly TimeSpan StatusEditGap = TimeSpan.FromSeconds(15);
		private static readonly TimeSpan RepostGap = TimeSpan.FromMinutes(10);
		private static readonly TimeSpan ForbiddenPause = TimeSpan.FromMinutes(15);
		private static readonly TimeSpan ChannelFailurePause = TimeSpan.FromMinutes(30);
		private static readonly TimeSpan LogRepeatGap = TimeSpan.FromMinutes(10);
		/// <summary>How long the last check at shutdown may take; the monitor allows the bot more than this to exit.</summary>
		private static readonly TimeSpan FinalCheckTimeout = TimeSpan.FromSeconds(10);

		private readonly DiscordSocketClient discord;
		private readonly NpgsqlDbContextFactory dbContextFactory;
		private readonly BotConfigurationService botConfigService;
		private readonly ILogger<ServerStatusService> logger;

		private readonly bool enabled;
		private readonly ulong? guildId;
		private readonly string channelName;
		private readonly TimeSpan pollInterval;
		private readonly int offlineAfterSeconds;
		private readonly TimeSpan countEditGap;
		private readonly int maxServers;
		private readonly TimeSpan removeAfterOffline;

		private readonly Dictionary<string, DateTime> lastEditUtc = new Dictionary<string, DateTime>();
		private readonly Dictionary<string, DateTime> lastPostUtc = new Dictionary<string, DateTime>();
		private Dictionary<string, ulong>? adoptableMessages;
		private DateTime lastRequestUtc = DateTime.MinValue;
		private DateTime pausedUntilUtc = DateTime.MinValue;
		private DateTime lastDbErrorLogUtc = DateTime.MinValue;
		private DateTime lastCapLogUtc = DateTime.MinValue;

		public ServerStatusService(
			DiscordSocketClient discord,
			NpgsqlDbContextFactory dbContextFactory,
			BotConfigurationService botConfigService,
			IConfiguration configuration,
			ILogger<ServerStatusService> logger)
		{
			this.discord = discord;
			this.dbContextFactory = dbContextFactory;
			this.botConfigService = botConfigService;
			this.logger = logger;

			IConfigurationSection section = configuration.GetSection("ServerStatus");
			enabled = !bool.TryParse(section["Enabled"], out bool parsedEnabled) || parsedEnabled;
			channelName = string.IsNullOrWhiteSpace(section["ChannelName"]) ? "server-status" : section["ChannelName"]!.Trim();
			pollInterval = TimeSpan.FromSeconds(Math.Max(15, ReadInt(section, "PollSeconds", 30)));
			offlineAfterSeconds = Math.Max(30, ReadInt(section, "OfflineAfterSeconds", 60));
			countEditGap = TimeSpan.FromMinutes(Math.Max(1, ReadInt(section, "CountEditMinutes", 5)));
			maxServers = Math.Clamp(ReadInt(section, "MaxServers", 10), 1, 25);
			removeAfterOffline = TimeSpan.FromDays(Math.Max(1, ReadInt(section, "RemoveAfterOfflineDays", 7)));

			if (ulong.TryParse(configuration.GetSection("Discord")["DefaultGuildId"], out ulong parsedGuild) && parsedGuild != 0)
			{
				guildId = parsedGuild;
			}
		}

		private static int ReadInt(IConfigurationSection section, string key, int fallback)
		{
			return int.TryParse(section[key], out int value) ? value : fallback;
		}

		/// <inheritdoc />
		protected override async Task ExecuteAsync(CancellationToken stoppingToken)
		{
			if (!enabled)
			{
				logger.LogInformation("Server status board is off (ServerStatus:Enabled).");
				return;
			}
			if (!guildId.HasValue)
			{
				logger.LogWarning("Server status board is off: Discord:DefaultGuildId is not set.");
				return;
			}

			logger.LogInformation("Server status board: #{Channel}, checked every {Seconds} s.", channelName, pollInterval.TotalSeconds);
			while (!stoppingToken.IsCancellationRequested)
			{
				try
				{
					await PollOnceAsync(stoppingToken);
				}
				catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
				{
					break;
				}
				catch (Exception ex)
				{
					logger.LogError(ex, "Server status board update failed; trying again next check.");
				}

				try
				{
					await Task.Delay(pollInterval, stoppingToken);
				}
				catch (OperationCanceledException)
				{
					break;
				}
			}
		}

		/// <summary>
		/// Stops the board, then checks once more before the bot goes, so the board shows the state it leaves behind.
		/// </summary>
		/// <remarks>
		/// The monitor stops the bot after the game servers (StopAfterOthers), and a server marks itself stopped as it
		/// exits (a world server ages its pulse, a login server deletes its row), so this check is what turns their
		/// messages offline. Without it the last regular check, up to a poll interval earlier, still showed them online.
		/// A stop of the bot alone leaves the servers running, and this check then shows them as they are.
		/// </remarks>
		public override async Task StopAsync(CancellationToken cancellationToken)
		{
			await base.StopAsync(cancellationToken);
			if (!enabled || !guildId.HasValue)
			{
				return;
			}

			using CancellationTokenSource finalCheck = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			finalCheck.CancelAfter(FinalCheckTimeout);
			try
			{
				await PollOnceAsync(finalCheck.Token, isFinal: true);
			}
			catch (OperationCanceledException)
			{
				logger.LogWarning("Server status board: the last check before shutdown did not finish in time.");
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Server status board: the last check before shutdown failed.");
			}
		}

		/// <summary>Reads every server's state and brings the board's messages up to date.</summary>
		/// <param name="ct">Cancels the check.</param>
		/// <param name="isFinal">True for the last check before the bot stops: a status change is shown at once.</param>
		private async Task PollOnceAsync(CancellationToken ct, bool isFinal = false)
		{
			if (discord.ConnectionState != ConnectionState.Connected || DateTime.UtcNow < pausedUntilUtc)
			{
				return;
			}
			SocketGuild? guild = discord.GetGuild(guildId!.Value);
			if (guild == null || !guild.IsConnected)
			{
				return;
			}

			List<ServerStatusSnapshot>? snapshots = await ReadServersAsync(ct);
			if (snapshots == null)
			{
				// The database could not be read: say nothing rather than call every server offline.
				return;
			}

			ITextChannel? channel = await GetOrCreateChannelAsync(guild);
			if (channel == null)
			{
				return;
			}

			ServerStatusBoardState board = botConfigService.GetStatusBoard();
			DateTime now = DateTime.UtcNow;

			// Every server the database lists, plus every server already on the board (a stopped login server's row
			// is gone, but its message should say it is offline, not stay "online").
			var byKey = new Dictionary<string, ServerStatusSnapshot>();
			foreach (ServerStatusSnapshot snapshot in snapshots)
			{
				string key = snapshot.Kind + ":" + snapshot.Name;
				if (!byKey.TryGetValue(key, out ServerStatusSnapshot? existing) || (!existing.Online && snapshot.Online))
				{
					byKey[key] = snapshot;
				}
			}
			List<string> boardKeys;
			lock (botConfigService.PersistentDataLock)
			{
				boardKeys = board.Entries.Keys.ToList();
			}
			foreach (string key in boardKeys)
			{
				if (!byKey.ContainsKey(key))
				{
					int split = key.IndexOf(':');
					byKey[key] = new ServerStatusSnapshot
					{
						Kind = split > 0 ? key.Substring(0, split) : WorldKind,
						Name = split > 0 ? key.Substring(split + 1) : key,
						Online = false,
					};
				}
			}

			// Logins first, then worlds, each by name; past MaxServers the rest are left off the board.
			List<string> keys = byKey.Keys
				.OrderBy(k => k.StartsWith(LoginKind + ":") ? 0 : 1)
				.ThenBy(k => k, StringComparer.OrdinalIgnoreCase)
				.ToList();
			List<string> kept = keys.Where(k => boardKeys.Contains(k)).ToList();
			foreach (string key in keys)
			{
				if (kept.Count >= maxServers)
				{
					break;
				}
				if (!kept.Contains(key))
				{
					kept.Add(key);
				}
			}
			if (kept.Count < keys.Count && now - lastCapLogUtc > LogRepeatGap)
			{
				lastCapLogUtc = now;
				logger.LogWarning("Server status board shows {Max} servers (ServerStatus:MaxServers); {Count} more are left off.", maxServers, keys.Count - kept.Count);
			}

			bool changed = false;
			foreach (string key in kept.OrderBy(k => keys.IndexOf(k)))
			{
				if (DateTime.UtcNow < pausedUntilUtc)
				{
					break;
				}
				changed |= await UpdateEntryAsync(channel, key, byKey[key], isFinal, ct);
			}

			if (changed)
			{
				await botConfigService.SavePersistentDataAsync();
			}
		}

		/// <summary>Brings one server's message up to date. Returns true when the saved board changed.</summary>
		/// <param name="isFinal">
		/// The last check before the bot stops: a status change skips <see cref="StatusEditGap"/>, since no later check
		/// would show it. A players-count change still waits.
		/// </param>
		private async Task<bool> UpdateEntryAsync(ITextChannel channel, string key, ServerStatusSnapshot snapshot, bool isFinal, CancellationToken ct)
		{
			ServerStatusBoardState board = botConfigService.GetStatusBoard();
			DateTime now = DateTime.UtcNow;
			ServerStatusEntryState entry;
			bool isNew;
			lock (botConfigService.PersistentDataLock)
			{
				isNew = !board.Entries.TryGetValue(key, out ServerStatusEntryState? found);
				entry = found ?? new ServerStatusEntryState { Status = -1, SinceUtc = now };
			}

			ServerStatusKind status = StatusOf(snapshot);
			bool wasOnline = entry.Status > (int)ServerStatusKind.Offline;
			bool isOnline = status != ServerStatusKind.Offline;
			DateTime since = entry.Status < 0 || wasOnline != isOnline ? now : entry.SinceUtc;

			// A server offline long enough (renamed, or retired) leaves the board.
			if (!isOnline && !wasOnline && entry.Status >= 0 && now - entry.SinceUtc > removeAfterOffline)
			{
				if (entry.MessageId != 0)
				{
					await PaceAsync(ct);
					try
					{
						await channel.DeleteMessageAsync(entry.MessageId);
					}
					catch (HttpException ex) when (ex.HttpCode == HttpStatusCode.NotFound)
					{
					}
					catch (HttpException ex) when (ex.HttpCode == HttpStatusCode.Forbidden)
					{
						Pause("delete a message");
						return false;
					}
				}
				lock (botConfigService.PersistentDataLock)
				{
					board.Entries.Remove(key);
				}
				logger.LogInformation("Server status board: removed {Key}, offline since {Since:u}.", key, entry.SinceUtc);
				return true;
			}

			int players = status == ServerStatusKind.Offline || snapshot.Kind != WorldKind ? -1 : snapshot.Players;
			string core = RenderCore(snapshot, status, since);
			bool coreChanged = core != entry.Rendered;
			bool playersChanged = players != entry.Players;

			if (entry.MessageId != 0 && !coreChanged && !playersChanged)
			{
				return false;
			}

			lastEditUtc.TryGetValue(key, out DateTime lastEdit);
			if (entry.MessageId != 0)
			{
				TimeSpan gap = coreChanged ? (isFinal ? TimeSpan.Zero : StatusEditGap) : countEditGap;
				if (now - lastEdit < gap)
				{
					return false;
				}
			}

			Embed embed = BuildEmbed(snapshot, status, since, players);
			ulong messageId = entry.MessageId;

			if (messageId == 0)
			{
				// A message of ours from before the board's state was lost: take it over instead of posting another.
				adoptableMessages ??= await FindOwnMessagesAsync(channel);
				if (adoptableMessages.TryGetValue(FooterFor(snapshot), out ulong adopted))
				{
					messageId = adopted;
					adoptableMessages.Remove(FooterFor(snapshot));
				}
			}

			try
			{
				if (messageId != 0)
				{
					await PaceAsync(ct);
					await channel.ModifyMessageAsync(messageId, p =>
					{
						p.Content = string.Empty;
						p.Embed = embed;
						p.AllowedMentions = AllowedMentions.None;
					});
				}
				else
				{
					if (lastPostUtc.TryGetValue(key, out DateTime lastPost) && now - lastPost < RepostGap)
					{
						return false;
					}
					lastPostUtc[key] = now;
					await PaceAsync(ct);
					IUserMessage posted = await channel.SendMessageAsync(embed: embed, allowedMentions: AllowedMentions.None);
					messageId = posted.Id;
				}
			}
			catch (HttpException ex) when (ex.HttpCode == HttpStatusCode.NotFound)
			{
				// The message was deleted. A new one is posted on a later check (RepostGap keeps that to one).
				lock (botConfigService.PersistentDataLock)
				{
					entry.MessageId = 0;
					board.Entries[key] = entry;
				}
				lastPostUtc.TryAdd(key, now);
				return true;
			}
			catch (HttpException ex) when (ex.HttpCode == HttpStatusCode.Forbidden)
			{
				Pause("post or edit in #" + channel.Name);
				return false;
			}

			lastEditUtc[key] = DateTime.UtcNow;
			int previousStatus = entry.Status;
			lock (botConfigService.PersistentDataLock)
			{
				entry.MessageId = messageId;
				entry.Status = (int)status;
				entry.SinceUtc = since;
				entry.Rendered = core;
				entry.Players = players;
				board.Entries[key] = entry;
			}
			if (isNew || previousStatus != (int)status)
			{
				logger.LogInformation("Server status board: {Key} is {Status}.", key, status);
			}
			return true;
		}

		internal static ServerStatusKind StatusOf(ServerStatusSnapshot snapshot)
		{
			if (!snapshot.Online)
			{
				return ServerStatusKind.Offline;
			}
			if (snapshot.MaintenanceReason != null)
			{
				return ServerStatusKind.Maintenance;
			}
			if (snapshot.ShutdownAtUtc.HasValue)
			{
				return ServerStatusKind.ShuttingDown;
			}
			return ServerStatusKind.Online;
		}

		internal static string FooterFor(ServerStatusSnapshot snapshot)
		{
			return (snapshot.Kind == LoginKind ? "Login server" : "World server") + " · " + snapshot.Name;
		}

		/// <summary>
		/// Everything the message shows except the players count, so a count-only change can be told apart and
		/// held back.
		/// </summary>
		internal static string RenderCore(ServerStatusSnapshot snapshot, ServerStatusKind status, DateTime sinceUtc)
		{
			var lines = new List<string>();
			string sinceText = $"<t:{new DateTimeOffset(DateTime.SpecifyKind(sinceUtc, DateTimeKind.Utc)).ToUnixTimeSeconds()}:R>";
			switch (status)
			{
				case ServerStatusKind.Offline:
					lines.Add($"🔴 **Offline** · since {sinceText}");
					break;
				case ServerStatusKind.Online:
					lines.Add($"🟢 **Online** · since {sinceText}");
					break;
				case ServerStatusKind.ShuttingDown:
					lines.Add($"🟠 **Shutting down** · online since {sinceText}");
					break;
				case ServerStatusKind.Maintenance:
					lines.Add($"🛠️ **Maintenance** · online since {sinceText}");
					break;
			}
			if (status == ServerStatusKind.ShuttingDown && snapshot.ShutdownAtUtc.HasValue)
			{
				long at = new DateTimeOffset(DateTime.SpecifyKind(snapshot.ShutdownAtUtc.Value, DateTimeKind.Utc)).ToUnixTimeSeconds();
				lines.Add($"Going down <t:{at}:R>.");
			}
			if (status == ServerStatusKind.Maintenance && !string.IsNullOrWhiteSpace(snapshot.MaintenanceReason))
			{
				string reason = snapshot.MaintenanceReason!.Trim();
				if (reason.Length > 300)
				{
					reason = reason.Substring(0, 297) + "...";
				}
				lines.Add("Reason: " + Format.Sanitize(reason));
			}
			if (status != ServerStatusKind.Offline && snapshot.Locked)
			{
				lines.Add("🔒 Not taking new logins.");
			}
			return string.Join("\n", lines);
		}

		internal static Embed BuildEmbed(ServerStatusSnapshot snapshot, ServerStatusKind status, DateTime sinceUtc, int players)
		{
			string description = RenderCore(snapshot, status, sinceUtc);
			if (players >= 0)
			{
				description += $"\nPlayers online: **{players}**";
			}
			Color color = status switch
			{
				ServerStatusKind.Online => new Color(0x2ECC71),
				ServerStatusKind.ShuttingDown => new Color(0xE67E22),
				ServerStatusKind.Maintenance => new Color(0xF1C40F),
				_ => new Color(0xE74C3C),
			};
			string title = snapshot.Name.Length > 200 ? snapshot.Name.Substring(0, 200) : snapshot.Name;
			return new EmbedBuilder()
				.WithTitle(Format.Sanitize(title))
				.WithDescription(description)
				.WithColor(color)
				.WithFooter(FooterFor(snapshot))
				.Build();
		}

		/// <summary>
		/// Reads every login and world server, with pulse ages measured on the database's own clock (the servers
		/// stamp their pulses with it too), and the world servers under an active maintenance operation.
		/// Returns null when the database cannot be read.
		/// </summary>
		private async Task<List<ServerStatusSnapshot>?> ReadServersAsync(CancellationToken ct)
		{
			try
			{
				using var dbContext = dbContextFactory.CreateDbContext();
				DbConnection connection = dbContext.Database.GetDbConnection();
				await connection.OpenAsync(ct);

				var result = new List<ServerStatusSnapshot>();
				using (DbCommand command = connection.CreateCommand())
				{
					// Pulses are UTC values in "timestamp without time zone" columns, so "now" must be UTC as well.
					command.CommandText =
						"SELECT 'login', name, EXTRACT(EPOCH FROM (now() AT TIME ZONE 'utc') - last_pulse)::float8, 0, false, NULL::float8 FROM login_servers " +
						"UNION ALL " +
						"SELECT 'world', name, EXTRACT(EPOCH FROM (now() AT TIME ZONE 'utc') - last_pulse)::float8, character_count, locked, " +
						"EXTRACT(EPOCH FROM shutdown_at_utc - (now() AT TIME ZONE 'utc'))::float8 FROM world_servers";
					using DbDataReader reader = await command.ExecuteReaderAsync(ct);
					DateTime now = DateTime.UtcNow;
					while (await reader.ReadAsync(ct))
					{
						if (reader.IsDBNull(1))
						{
							continue;
						}
						double pulseAge = reader.IsDBNull(2) ? double.MaxValue : reader.GetDouble(2);
						result.Add(new ServerStatusSnapshot
						{
							Kind = reader.GetString(0),
							Name = reader.GetString(1),
							Online = pulseAge <= offlineAfterSeconds,
							Players = Math.Max(0, reader.GetInt32(3)),
							Locked = reader.GetBoolean(4),
							ShutdownAtUtc = reader.IsDBNull(5) ? null : now.AddSeconds(Math.Max(0, reader.GetDouble(5))),
						});
					}
				}

				using (DbCommand command = connection.CreateCommand())
				{
					// Draining (0) and ShuttingDown (1) are the active maintenance states.
					command.CommandText =
						"SELECT t.server_name, o.reason FROM maintenance_targets t " +
						"JOIN maintenance_operations o ON o.id = t.operation_id " +
						"WHERE o.status IN (0, 1) AND t.kind = 'world'";
					using DbDataReader reader = await command.ExecuteReaderAsync(ct);
					while (await reader.ReadAsync(ct))
					{
						if (reader.IsDBNull(0))
						{
							continue;
						}
						string name = reader.GetString(0);
						string reason = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
						foreach (ServerStatusSnapshot snapshot in result)
						{
							if (snapshot.Kind == WorldKind && snapshot.Name == name)
							{
								snapshot.MaintenanceReason = reason;
							}
						}
					}
				}
				return result;
			}
			catch (OperationCanceledException) when (ct.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception ex)
			{
				if (DateTime.UtcNow - lastDbErrorLogUtc > LogRepeatGap)
				{
					lastDbErrorLogUtc = DateTime.UtcNow;
					logger.LogError(ex, "Server status board could not read the servers from the database; the board is left as it is.");
				}
				return null;
			}
		}

		/// <summary>
		/// The board's channel: the saved one, else one with the configured name, else a new read-only one.
		/// </summary>
		private async Task<ITextChannel?> GetOrCreateChannelAsync(SocketGuild guild)
		{
			ServerStatusBoardState board = botConfigService.GetStatusBoard();
			SocketTextChannel? channel = board.ChannelId != 0 ? guild.GetTextChannel(board.ChannelId) : null;
			channel ??= guild.TextChannels.FirstOrDefault(c => string.Equals(c.Name, channelName, StringComparison.OrdinalIgnoreCase));
			if (channel != null)
			{
				if (channel.Id != board.ChannelId || board.GuildId != guild.Id)
				{
					SetChannel(board, guild.Id, channel.Id);
					await botConfigService.SavePersistentDataAsync();
				}
				return channel;
			}

			try
			{
				await PaceAsync(CancellationToken.None);
				var overwrites = new List<Overwrite>
				{
					new Overwrite(guild.EveryoneRole.Id, PermissionTarget.Role, new OverwritePermissions(
						viewChannel: PermValue.Allow,
						readMessageHistory: PermValue.Allow,
						sendMessages: PermValue.Deny,
						addReactions: PermValue.Deny,
						createPublicThreads: PermValue.Deny,
						createPrivateThreads: PermValue.Deny,
						sendMessagesInThreads: PermValue.Deny)),
					new Overwrite(discord.CurrentUser.Id, PermissionTarget.User, new OverwritePermissions(
						viewChannel: PermValue.Allow,
						sendMessages: PermValue.Allow,
						embedLinks: PermValue.Allow,
						readMessageHistory: PermValue.Allow)),
				};
				ITextChannel created = await guild.CreateTextChannelAsync(channelName, p =>
				{
					p.Topic = "Live status of the game's login and world servers. Updated by the bot.";
					p.PermissionOverwrites = overwrites;
				});
				SetChannel(board, guild.Id, created.Id);
				await botConfigService.SavePersistentDataAsync();
				logger.LogInformation("Server status board: made #{Channel} ({ChannelId}).", channelName, created.Id);
				return created;
			}
			catch (Exception ex)
			{
				pausedUntilUtc = DateTime.UtcNow + ChannelFailurePause;
				logger.LogError(ex, "Server status board could not make #{Channel}; trying again in {Minutes} minutes. The bot needs Manage Channels and Manage Roles.",
					channelName, ChannelFailurePause.TotalMinutes);
				return null;
			}
		}

		/// <summary>Points the board at a channel; messages saved for another channel are forgotten.</summary>
		private void SetChannel(ServerStatusBoardState board, ulong guildIdValue, ulong channelId)
		{
			lock (botConfigService.PersistentDataLock)
			{
				if (board.ChannelId != channelId)
				{
					foreach (ServerStatusEntryState entry in board.Entries.Values)
					{
						entry.MessageId = 0;
					}
					adoptableMessages = null;
				}
				board.GuildId = guildIdValue;
				board.ChannelId = channelId;
			}
		}

		/// <summary>
		/// The bot's own status messages among the channel's last 50, by footer. Read once per run, so a lost
		/// botdata.json does not leave a second set of messages under the first.
		/// </summary>
		private async Task<Dictionary<string, ulong>> FindOwnMessagesAsync(ITextChannel channel)
		{
			var found = new Dictionary<string, ulong>();
			try
			{
				await PaceAsync(CancellationToken.None);
				IEnumerable<IMessage> messages = await channel.GetMessagesAsync(50).FlattenAsync();
				foreach (IMessage message in messages)
				{
					if (message.Author.Id != discord.CurrentUser.Id)
					{
						continue;
					}
					foreach (IEmbed embed in message.Embeds)
					{
						string? footer = embed.Footer?.Text;
						if (!string.IsNullOrEmpty(footer) && !found.ContainsKey(footer))
						{
							found[footer] = message.Id;
						}
					}
				}
			}
			catch (Exception ex)
			{
				logger.LogWarning(ex, "Server status board could not read #{Channel}'s history; new messages will be posted.", channel.Name);
			}
			return found;
		}

		private void Pause(string what)
		{
			pausedUntilUtc = DateTime.UtcNow + ForbiddenPause;
			logger.LogError("Server status board: Discord refused to let the bot {What}; pausing the board for {Minutes} minutes. Check the bot's permissions in #{Channel}.",
				what, ForbiddenPause.TotalMinutes, channelName);
		}

		/// <summary>Spaces the board's requests at least <see cref="RequestGap"/> apart.</summary>
		private async Task PaceAsync(CancellationToken ct)
		{
			TimeSpan since = DateTime.UtcNow - lastRequestUtc;
			if (since < RequestGap)
			{
				await Task.Delay(RequestGap - since, ct);
			}
			lastRequestUtc = DateTime.UtcNow;
		}
	}
}
