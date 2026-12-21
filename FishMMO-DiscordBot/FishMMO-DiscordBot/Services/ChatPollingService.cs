using Discord;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql;
using FishMMO.Database.Npgsql.Services;
using FishMMO.Database.Npgsql.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FishMMO.DiscordBot.Services
{
	/// <summary>
	/// Background service that polls the game database for new chat messages
	/// and forwards them to the appropriate Discord channels.
	/// Uses a reentrancy guard to prevent overlapping polls.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>A window, not an ID cursor.</b> The relay used to read <c>id &gt; last id seen</c>. Chat
	/// IDs are taken when a row is INSERTed and the row becomes visible when its transaction
	/// commits, so a row that committed after a higher ID had already been read was skipped for
	/// good (hot-path audit H5). It now reads through <see cref="ChatReadWindow"/>, the same window
	/// the scene servers' pump keeps: each read starts a commit window behind what it has settled
	/// and skips by ID what it has already handled, so no row is skipped and none is relayed twice.
	/// </para>
	/// <para>
	/// <b>Bounded.</b> Each poll reads at most <see cref="RelayMaxPagesPerPoll"/> pages of
	/// <see cref="RelayPageSize"/> rows. A relay that has fallen behind — Discord was unreachable
	/// for a while — catches up over several polls instead of in one query of unbounded size.
	/// </para>
	/// <para>
	/// <b>No replay at startup.</b> The first read starts at the database's own "now", and nothing
	/// stamped before it is ever read, so a restarted bot does not republish history.
	/// </para>
	/// </remarks>
	public class ChatPollingService : IHostedService, IDisposable
	{
		/// <summary>Rows per page of one relay read.</summary>
		private const int RelayPageSize = 200;

		/// <summary>
		/// Most pages one poll reads. With <see cref="RelayPageSize"/>, the most rows one poll
		/// handles; the rest wait for the next poll.
		/// </summary>
		private const int RelayMaxPagesPerPoll = 5;

		/// <summary>The most characters the relay puts in one Discord message (Discord's limit is 2,000).</summary>
		private const int MaxBatchLength = 1900;

		/// <summary>
		/// The shortest gap between two relay messages to the same channel. Discord allows 5 messages per 5 s per
		/// channel; the relay stays under it itself rather than leaning on the library to wait out 429s.
		/// </summary>
		private static readonly TimeSpan ChannelSendGap = TimeSpan.FromMilliseconds(1250);

		/// <summary>The shortest gap between any two relay messages, whatever the channel.</summary>
		private static readonly TimeSpan GlobalSendGap = TimeSpan.FromMilliseconds(300);

		/// <summary>How long a channel the bot may not post in (or that is gone) is skipped before trying again.</summary>
		private static readonly TimeSpan BrokenChannelBackoff = TimeSpan.FromMinutes(10);

		private readonly DiscordSocketClient discordClient;
		private readonly NpgsqlDbContextFactory dbContextFactory;
		private readonly IChatService chatService;
		private readonly ILogger<ChatPollingService> logger;
		private readonly DynamicChannelManagerService dynamicChannelManager;
		private readonly BridgeBanService bridgeBanService;
		private readonly AccountLinkingService accountLinkingService;
		private readonly ChatRelayPolicy relayPolicy;
		private readonly SemaphoreSlim pollLock = new SemaphoreSlim(1, 1);
		private Timer? timer;
		private readonly int pollingIntervalSeconds;

		/// <summary>
		/// Where the relay has got to in the chat table. Touched only inside a poll, which
		/// <see cref="pollLock"/> keeps to one at a time.
		/// </summary>
		private readonly ChatReadWindow readWindow = new ChatReadWindow(TimeSpan.FromSeconds(ChatService.PumpCommitWindowSeconds));
		private readonly ulong? defaultGuildId;
		private readonly BotConfigurationService botConfigService;
		private readonly Dictionary<ulong, DateTime> lastChannelSendUtc = new Dictionary<ulong, DateTime>();
		private readonly Dictionary<ulong, DateTime> brokenChannelUntilUtc = new Dictionary<ulong, DateTime>();
		private DateTime lastSendUtc = DateTime.MinValue;
		private int disposed;

		/// <summary>
		/// Initializes a new instance of the <see cref="ChatPollingService"/> class.
		/// </summary>
		/// <param name="discordClient">The Discord socket client.</param>
		/// <param name="dbContextFactory">Factory for creating database contexts.</param>
		/// <param name="chatService">Chat persistence; the relay reads new rows through it.</param>
		/// <param name="logger">Logger instance.</param>
		/// <param name="configuration">Application configuration.</param>
		/// <param name="dynamicChannelManager">Service managing dynamic Discord channels.</param>
		/// <param name="relayPolicy">Allowlist deciding which game channels may reach Discord.</param>
		public ChatPollingService(
			DiscordSocketClient discordClient,
			NpgsqlDbContextFactory dbContextFactory,
			IChatService chatService,
			ILogger<ChatPollingService> logger,
			IConfiguration configuration,
			DynamicChannelManagerService dynamicChannelManager,
			BridgeBanService bridgeBanService,
			AccountLinkingService accountLinkingService,
			ChatRelayPolicy relayPolicy,
			BotConfigurationService botConfigService)
		{
			this.botConfigService = botConfigService;
			this.discordClient = discordClient;
			this.dbContextFactory = dbContextFactory;
			this.chatService = chatService;
			this.logger = logger;
			this.dynamicChannelManager = dynamicChannelManager;
			this.bridgeBanService = bridgeBanService;
			this.accountLinkingService = accountLinkingService;
			this.relayPolicy = relayPolicy;

			if (!int.TryParse(configuration["ChatPollingIntervalSeconds"], out int parsedInterval) || parsedInterval <= 0)
			{
				parsedInterval = 5;
				logger.LogWarning(
					"ChatPollingIntervalSeconds not found or invalid in appsettings.json. Defaulting to {DefaultInterval} seconds.",
					parsedInterval);
			}
			pollingIntervalSeconds = parsedInterval;

			if (ulong.TryParse(configuration.GetSection("Discord")["DefaultGuildId"], out ulong parsedDefaultGuildId) &&
				parsedDefaultGuildId != 0)
			{
				defaultGuildId = parsedDefaultGuildId;
			}
			else
			{
				defaultGuildId = null;
				logger.LogWarning(
					"DefaultGuildId not found or invalid in appsettings.json. Dynamic channel creation from game chat may fail.");
			}

			logger.LogInformation("ChatPollingService initialized with polling interval: {PollingInterval} seconds.", pollingIntervalSeconds);
		}

		/// <inheritdoc />
		public Task StartAsync(CancellationToken cancellationToken)
		{
			logger.LogInformation("ChatPollingService is starting.");
			timer = new Timer(OnTimerElapsed, null, TimeSpan.Zero, TimeSpan.FromSeconds(pollingIntervalSeconds));
			return Task.CompletedTask;
		}

		/// <summary>
		/// Timer callback with reentrancy guard. Skips execution if a previous poll is still running.
		/// </summary>
		private async void OnTimerElapsed(object? state)
		{
			if (!pollLock.Wait(0))
			{
				return;
			}

			try
			{
				await PollAndForwardAsync();
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Error occurred during chat polling.");
			}
			finally
			{
				pollLock.Release();
			}
		}

		/// <summary>
		/// Polls the database for new chat messages and forwards them to Discord.
		/// Uses batch queries for world/scene servers and character names to avoid N+1.
		/// </summary>
		private async Task PollAndForwardAsync()
		{
			if (discordClient.ConnectionState != ConnectionState.Connected)
			{
				return;
			}

			if (!defaultGuildId.HasValue)
			{
				return;
			}

			ulong guildId = defaultGuildId.Value;

			bool firstRead = !readWindow.LastReadStartedUtc.HasValue;
			DatabaseResult<ChatPumpPage> read = await chatService.FetchRelayAsync(new ChatRelayQuery
			{
				FromUtc = readWindow.Watermark,
				ExcludeIds = readWindow.SnapshotSeenIds(),
				PageSize = RelayPageSize,
				MaxPages = RelayMaxPagesPerPoll,
			});

			// A failed read settles nothing: the next poll reads the same window again.
			if (!read.IsSuccess || read.Data == null)
			{
				logger.LogError("Could not read new chat messages: [{ErrorCode}] {ErrorMessage}", read.ErrorCode, read.ErrorMessage);
				return;
			}

			ChatPumpPage page = read.Data;
			List<ChatData> newChatMessages = page.Messages ?? new List<ChatData>();
			if (firstRead)
			{
				logger.LogInformation("Relaying game chat stamped from {ReadStartedUtc:o} (database clock) on; nothing earlier is replayed.", page.ReadStartedUtc);
			}

			// Batch-collect IDs for entities we need from the DB
			var worldIdsNeeded = new HashSet<long>();
			var sceneIdsNeeded = new HashSet<long>();
			var charIdsNeeded = new HashSet<long>();

			foreach (var msg in newChatMessages)
			{
				if (dynamicChannelManager.GetManagedChannelState(guildId, msg.WorldServerID, msg.SceneServerID) == null)
				{
					worldIdsNeeded.Add(msg.WorldServerID);
					sceneIdsNeeded.Add(msg.SceneServerID);
				}
				if (msg.CharacterID != 0 && string.IsNullOrEmpty(msg.CharacterName))
				{
					charIdsNeeded.Add(msg.CharacterID);
				}
			}

			var worldServerNames = new Dictionary<long, string>();
			var sceneServerNames = new Dictionary<long, string>();
			var characterNames = new Dictionary<long, string>();
			try
			{
				await ReadLabelsAsync(worldIdsNeeded, sceneIdsNeeded, charIdsNeeded, worldServerNames, sceneServerNames, characterNames);
			}
			catch (Exception) when (firstRead)
			{
				/* The first read's start is where the relay begins, even though its rows go
				 * unhandled this time: without it the next poll would start at a new "now" and
				 * begin after them. Settling a read that handled nothing moves the start no
				 * further than the floor, so they are read again. */
				readWindow.CompleteRead(page.ReadStartedUtc, drained: false, lastRowTimeUtc: null);
				throw;
			}

			/* Every read this batch needs has succeeded. A read above that threw left the window
			 * unsettled and every row unrecorded, so the next poll reads the batch again. From here
			 * each row is recorded as handled BEFORE anything is done with it, so a row whose
			 * verification or send fails costs that row once and is never relayed twice; and each
			 * is caught on its own, so one refusal costs one message. */
			DateTime? lastRowTime = null;
			// The admins' switch for this direction (/admin relay). Link codes are still read when it is off.
			bool relayOn = botConfigService.GetChatRelaySwitches().GameToDiscord;
			var batches = new Dictionary<ulong, RelayBatch>();
			foreach (ChatData chatMessage in newChatMessages)
			{
				lastRowTime = chatMessage.TimeCreated;
				if (!readWindow.Admit(chatMessage.ID, chatMessage.TimeCreated))
				{
					continue;
				}

				// Account link verification codes can be typed in any channel.
				if (!string.IsNullOrEmpty(chatMessage.CharacterName) && !string.IsNullOrEmpty(chatMessage.Message))
				{
					try
					{
						var verification = await accountLinkingService.TryVerifyFromChatAsync(
							chatMessage.CharacterName, chatMessage.AccountName ?? string.Empty, chatMessage.Message);

						if (verification != null)
						{
							await NotifyLinkOutcomeAsync(verification);
						}
					}
					catch (Exception ex)
					{
						logger.LogError(ex, "Could not check chat message {ChatId} for an account link code; continuing with the rest of the batch.", chatMessage.ID);
					}
				}

				if (!relayOn)
				{
					continue;
				}
				try
				{
					await CollectAsync(chatMessage, guildId, worldServerNames, sceneServerNames, characterNames, batches);
				}
				catch (Exception ex)
				{
					logger.LogError(ex, "Could not forward chat message {ChatId} to Discord; continuing with the rest of the batch.", chatMessage.ID);
				}
			}

			// Settled even when the read returned nothing: an idle relay's window still moves on.
			readWindow.CompleteRead(page.ReadStartedUtc, page.Drained, lastRowTime);

			await SendBatchesAsync(batches);
		}

		/// <summary>The lines one poll has for one Discord channel, in the order they were said.</summary>
		private sealed class RelayBatch
		{
			internal RelayBatch(IMessageChannel channel, long worldId, long sceneId)
			{
				Channel = channel;
				WorldId = worldId;
				SceneId = sceneId;
			}

			internal IMessageChannel Channel { get; }
			internal long WorldId { get; }
			internal long SceneId { get; }
			internal List<string> Lines { get; } = new List<string>();
		}

		/// <summary>
		/// Sends each channel's lines joined into as few messages as fit, paced under Discord's per-channel limit.
		/// </summary>
		/// <remarks>
		/// One message per chat line made a busy channel a queue of hundreds of sends, each waiting out Discord's
		/// limit. Joined, a poll's lines for a channel are usually one message. Nothing is dropped for volume: under
		/// a real flood the sends are paced and the relay falls behind the game instead. A channel the bot may not
		/// post in, or that has gone, is skipped for <see cref="BrokenChannelBackoff"/> rather than refused once per
		/// line: repeated 403s and 404s count against Discord's invalid-request limit, which bans the bot's address.
		/// </remarks>
		private async Task SendBatchesAsync(Dictionary<ulong, RelayBatch> batches)
		{
			foreach (var entry in batches)
			{
				ulong channelId = entry.Key;
				RelayBatch batch = entry.Value;
				foreach (string text in JoinLines(batch.Lines, MaxBatchLength))
				{
					DateTime now = DateTime.UtcNow;
					if (brokenChannelUntilUtc.TryGetValue(channelId, out DateTime until) && now < until)
					{
						break;
					}

					TimeSpan wait = TimeSpan.Zero;
					if (lastChannelSendUtc.TryGetValue(channelId, out DateTime lastChannel) && now - lastChannel < ChannelSendGap)
					{
						wait = ChannelSendGap - (now - lastChannel);
					}
					if (now - lastSendUtc < GlobalSendGap && GlobalSendGap - (now - lastSendUtc) > wait)
					{
						wait = GlobalSendGap - (now - lastSendUtc);
					}
					if (wait > TimeSpan.Zero)
					{
						await Task.Delay(wait);
					}

					try
					{
						// No link previews: a URL typed in game never unfurls into an embed in Discord.
						await batch.Channel.SendMessageAsync(text, allowedMentions: AllowedMentions.None, flags: MessageFlags.SuppressEmbeds);
						dynamicChannelManager.UpdateChannelActivity(defaultGuildId ?? 0, batch.WorldId, batch.SceneId);
					}
					catch (Discord.Net.HttpException ex) when (ex.HttpCode == System.Net.HttpStatusCode.NotFound)
					{
						// The channel was deleted. It is made again for the next poll's lines; this batch is lost.
						logger.LogWarning("Relay channel {ChannelId} no longer exists; it will be made again.", channelId);
						await dynamicChannelManager.ForgetChannelAsync(defaultGuildId ?? 0, batch.WorldId, batch.SceneId, channelId);
						break;
					}
					catch (Discord.Net.HttpException ex) when (ex.HttpCode == System.Net.HttpStatusCode.Forbidden)
					{
						brokenChannelUntilUtc[channelId] = DateTime.UtcNow + BrokenChannelBackoff;
						logger.LogError("Discord refused the relay in channel {ChannelId}; skipping that channel for {Minutes} minutes. Check the bot's permissions there.",
							channelId, BrokenChannelBackoff.TotalMinutes);
						break;
					}
					catch (Exception ex)
					{
						logger.LogError(ex, "Could not send relayed chat to Discord channel {ChannelId}.", channelId);
					}
					finally
					{
						lastChannelSendUtc[channelId] = DateTime.UtcNow;
						lastSendUtc = DateTime.UtcNow;
					}
				}
			}
		}

		/// <summary>Joins lines into texts of at most <paramref name="maxLength"/> characters; a longer line is cut.</summary>
		internal static IEnumerable<string> JoinLines(IReadOnlyList<string> lines, int maxLength)
		{
			var builder = new System.Text.StringBuilder();
			foreach (string raw in lines)
			{
				string line = raw.Length > maxLength ? raw.Substring(0, maxLength - 3) + "..." : raw;
				if (builder.Length > 0 && builder.Length + 1 + line.Length > maxLength)
				{
					yield return builder.ToString();
					builder.Clear();
				}
				if (builder.Length > 0)
				{
					builder.Append('\n');
				}
				builder.Append(line);
			}
			if (builder.Length > 0)
			{
				yield return builder.ToString();
			}
		}

		/// <summary>
		/// Reads the world, scene and character names a batch needs to label its lines, in one
		/// query each. Throws on a failed read, leaving the batch unhandled.
		/// </summary>
		private async Task ReadLabelsAsync(
			HashSet<long> worldIdsNeeded,
			HashSet<long> sceneIdsNeeded,
			HashSet<long> charIdsNeeded,
			Dictionary<long, string> worldServerNames,
			Dictionary<long, string> sceneServerNames,
			Dictionary<long, string> characterNames)
		{
			if (worldIdsNeeded.Count == 0 && sceneIdsNeeded.Count == 0 && charIdsNeeded.Count == 0)
			{
				return;
			}

			using var dbContext = dbContextFactory.CreateDbContext();

			// Batch-fetch world servers
			if (worldIdsNeeded.Count > 0)
			{
				var worldServers = await dbContext.WorldServers.AsQueryable()
					.Where(w => worldIdsNeeded.Contains(w.ID))
					.ToListAsync();
				foreach (var ws in worldServers)
				{
					worldServerNames[ws.ID] = ws.Name;
				}
			}

			// Batch-fetch scene servers
			if (sceneIdsNeeded.Count > 0)
			{
				var sceneServers = await dbContext.SceneServers.AsQueryable()
					.Where(s => sceneIdsNeeded.Contains(s.ID))
					.ToListAsync();
				foreach (var ss in sceneServers)
				{
					sceneServerNames[ss.ID] = ss.Name;
				}
			}

			// Batch-fetch character names
			if (charIdsNeeded.Count > 0)
			{
				var characters = await dbContext.Characters.AsQueryable()
					.Where(c => charIdsNeeded.Contains(c.ID))
					.ToListAsync();
				foreach (var ch in characters)
				{
					characterNames[ch.ID] = ch.Name ?? "Unknown Character";
				}
			}
		}

		/// <summary>Adds one chat row's line to its Discord channel's batch, if it passes the relay gate.</summary>
		private async Task CollectAsync(
			ChatData chatMessage,
			ulong guildId,
			Dictionary<long, string> worldServerNames,
			Dictionary<long, string> sceneServerNames,
			Dictionary<long, string> characterNames,
			Dictionary<ulong, RelayBatch> batches)
		{
			/* THE relay gate. Nothing reaches Discord without passing an explicit allowlist.
			 *
			 * This check used to be the `Channel != Discord` filter on the relay's query and
			 * nothing else, which meant every channel the game has — including whispers,
			 * guild chat and party chat — was published to a public Discord channel. See
			 * ChatRelayPolicy for what the allowlist contains and why private channels cannot
			 * be added to it from configuration.
			 *
			 * The gate is here rather than in the query on purpose: the query still has to
			 * return every row so the account-link verification pass can spot a verification
			 * code wherever a player typed it. That pass republishes nothing. */
			if (!relayPolicy.IsRelayable(chatMessage.Channel))
			{
				return;
			}

			// Skip bridge-banned characters/accounts
			if (bridgeBanService.IsBridgeBanned(chatMessage.CharacterName, chatMessage.AccountName))
			{
				logger.LogDebug(
					"Skipping bridge-banned message from '{CharacterName}' (Account: '{AccountName}').",
					chatMessage.CharacterName, chatMessage.AccountName);
				return;
			}

			var channelState = dynamicChannelManager.GetManagedChannelState(
				guildId,
				chatMessage.WorldServerID,
				chatMessage.SceneServerID);

			if (channelState == null)
			{
				if (!worldServerNames.TryGetValue(chatMessage.WorldServerID, out string? worldName))
				{
					logger.LogError(
						"WorldServer with ID {WorldId} not found in database. Cannot create Discord channel.",
						chatMessage.WorldServerID);
					return;
				}
				if (!sceneServerNames.TryGetValue(chatMessage.SceneServerID, out string? sceneName))
				{
					logger.LogError(
						"SceneServer with ID {SceneId} not found in database. Cannot create Discord channel.",
						chatMessage.SceneServerID);
					return;
				}

				channelState = await dynamicChannelManager.GetOrCreateChannelState(
					guildId,
					chatMessage.WorldServerID,
					worldName,
					chatMessage.SceneServerID,
					sceneName);

				if (channelState == null)
				{
					logger.LogError(
						"Failed to create Discord channel for World {WorldId}, Scene {SceneId}.",
						chatMessage.WorldServerID, chatMessage.SceneServerID);
					return;
				}
			}

			string characterName = chatMessage.CharacterName ?? "System";
			if (chatMessage.CharacterID != 0 && string.IsNullOrEmpty(chatMessage.CharacterName))
			{
				if (characterNames.TryGetValue(chatMessage.CharacterID, out string? resolvedName))
				{
					characterName = resolvedName;
				}
				else
				{
					characterName = "Unknown Character";
				}
			}

			string messageText = chatMessage.Message ?? string.Empty;
			string worldPrefix = $"{chatMessage.WorldServerID} ";
			if (messageText.StartsWith(worldPrefix))
			{
				messageText = messageText.Substring(worldPrefix.Length).Trim();
			}

			/* Game chat is untrusted text in Discord too. Markdown is escaped, so a player cannot post a masked
			 * link ("[free gold](phishing site)"), a heading or a spoiler through the bot; mentions are escaped as
			 * well as suppressed (AllowedMentions.None), so @everyone does not even show as one. */
			messageText = EscapeForDiscord(messageText);
			characterName = EscapeForDiscord(characterName);

			var discordChannel = discordClient.GetChannel(channelState.DiscordChannelId) as IMessageChannel;
			if (discordChannel != null)
			{
				string channelLabel = ((ChatChannel)chatMessage.Channel).ToString();
				if (!batches.TryGetValue(discordChannel.Id, out RelayBatch? batch))
				{
					batch = new RelayBatch(discordChannel, chatMessage.WorldServerID, chatMessage.SceneServerID);
					batches[discordChannel.Id] = batch;
				}
				batch.Lines.Add($"`{chatMessage.TimeCreated:HH:mm:ss}` [{channelLabel}] **{characterName}**: {messageText}");
			}
			else
			{
				logger.LogWarning(
					"Discord channel ID {ChannelId} for World {WorldId}/Scene {SceneId} not found or not a message channel.",
					channelState.DiscordChannelId, chatMessage.WorldServerID, chatMessage.SceneServerID);
			}
		}

		/// <summary>Escapes Discord markdown and mentions in text that came from the game.</summary>
		internal static string EscapeForDiscord(string text)
		{
			// Format.Sanitize leaves brackets alone, and "[text](url)" is a masked link.
			return Format.Sanitize(text ?? string.Empty)
				.Replace("[", "\\[")
				.Replace("]", "\\]")
				.Replace("@", "@\u200B");
		}

		/// <summary>
		/// Tells the Discord user how their chat-code link ended. The link itself is already in the database.
		/// </summary>
		private async Task NotifyLinkOutcomeAsync(ChatLinkVerification verification)
		{
			string text = verification.Outcome switch
			{
				ChatLinkOutcome.Linked =>
					$"Your Discord account has been successfully linked to **{verification.CharacterName}**!",
				ChatLinkOutcome.AccountLinkedToAnother =>
					$"Your code was typed by **{Format.Sanitize(verification.CharacterName)}**, but that game account is already linked to a different Discord account, so nothing was changed. " +
					"The account must `/unlink` first.",
				ChatLinkOutcome.LinkedToAnotherAccount =>
					$"Your code was typed by **{verification.CharacterName}**, but this Discord account is already linked to another game account, so nothing was changed. " +
					"Use `/unlink` first if you want to link it to a different account.",
				_ =>
					"Your code was received, but the link could not be saved. Please run `/link` again.",
			};

			try
			{
				var discordUser = discordClient.GetUser(verification.DiscordUserId);
				if (discordUser != null)
				{
					var dmChannel = await discordUser.CreateDMChannelAsync();
					await dmChannel.SendMessageAsync(text, allowedMentions: AllowedMentions.None);
				}
			}
			catch (Exception ex)
			{
				logger.LogWarning(ex, "Could not DM Discord user {UserId} about their account link ({Outcome}).",
					verification.DiscordUserId, verification.Outcome);
			}
		}

		/// <inheritdoc />
		public Task StopAsync(CancellationToken cancellationToken)
		{
			logger.LogInformation("ChatPollingService is stopping.");
			timer?.Change(Timeout.Infinite, 0);
			return Task.CompletedTask;
		}

		/// <inheritdoc />
		public void Dispose()
		{
			if (Interlocked.Exchange(ref disposed, 1) == 0)
			{
				timer?.Dispose();
				pollLock.Dispose();
			}
		}
	}
}