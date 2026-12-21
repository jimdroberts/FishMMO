using Discord;
using Discord.Commands;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using FishMMO.DiscordBot.Modules;

namespace FishMMO.DiscordBot.Services
{
	/// <summary>
	/// Handles incoming Discord messages: routes commands to modules and
	/// delegates non-command messages in managed channels to <see cref="GameChatBridgeService"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Off the gateway.</b> The gateway's message event only queues the message. One worker runs the queue
	/// in order, so a command that waits on the database or on Discord never holds up the gateway's heartbeat
	/// and events, and commands never run at the same time as each other (the modules share plain collections).
	/// The queue is bounded; a flood beyond it is dropped, not buffered.
	/// </para>
	/// <para>
	/// <b>Bounded replies.</b> Every command is a reply the bot sends, so commands are rate limited per user
	/// and across everyone before anything is run or answered — the "disabled" and "missing role" refusals
	/// included. A user over the limit is ignored; they are told with one reaction per window, not a reply
	/// per message.
	/// </para>
	/// </remarks>
	public class CommandHandlingService
	{
		/// <summary>Messages waiting for the worker. Past this, new messages are dropped.</summary>
		private const int QueueCapacity = 256;

		/// <summary>Commands one user may run in <see cref="UserCommandWindow"/>.</summary>
		private const int UserCommandLimit = 4;
		private static readonly TimeSpan UserCommandWindow = TimeSpan.FromSeconds(20);

		/// <summary>Commands everyone together may run in <see cref="GlobalCommandWindow"/>.</summary>
		private const int GlobalCommandLimit = 30;
		private static readonly TimeSpan GlobalCommandWindow = TimeSpan.FromSeconds(30);

		/// <summary>The shortest gap between two notices (a reaction) of the same kind to the same user.</summary>
		private static readonly TimeSpan NoticeInterval = TimeSpan.FromMinutes(1);

		/// <summary>The gap between two notices that a Discord user must link before talking to the game.</summary>
		private static readonly TimeSpan NotLinkedNoticeInterval = TimeSpan.FromMinutes(10);

		private readonly DiscordSocketClient discord;
		private readonly CommandService commands;
		private readonly ILogger<CommandHandlingService> logger;
		private readonly IServiceProvider serviceProvider;
		private readonly GameChatBridgeService gameChatBridge;
		private readonly BotConfigurationService botConfigService;
		private readonly ulong defaultGuildId;

		private readonly Channel<SocketUserMessage> queue = Channel.CreateBounded<SocketUserMessage>(
			new BoundedChannelOptions(QueueCapacity)
			{
				FullMode = BoundedChannelFullMode.DropWrite,
				SingleReader = true,
			});
		private readonly SlidingWindowLimiter<ulong> userCommands = new SlidingWindowLimiter<ulong>(UserCommandLimit, UserCommandWindow);
		private readonly SlidingWindowLimiter<int> globalCommands = new SlidingWindowLimiter<int>(GlobalCommandLimit, GlobalCommandWindow);
		private readonly ConcurrentDictionary<(ulong User, string Kind), DateTime> lastNotice = new ConcurrentDictionary<(ulong, string), DateTime>();
		private long droppedMessages;
		private DateTime lastDropLogUtc = DateTime.MinValue;
		private int started;

		/// <summary>
		/// Initializes a new instance of the <see cref="CommandHandlingService"/> class.
		/// </summary>
		/// <param name="discord">The Discord socket client.</param>
		/// <param name="commands">The command service for slash/prefix commands.</param>
		/// <param name="logger">Logger instance.</param>
		/// <param name="serviceProvider">Service provider for dependency resolution.</param>
		/// <param name="gameChatBridge">Service that bridges Discord messages to the game database.</param>
		/// <param name="botConfigService">Holds the per-guild command settings.</param>
		/// <param name="configuration">Application configuration (Discord:DefaultGuildId).</param>
		public CommandHandlingService(
			DiscordSocketClient discord,
			CommandService commands,
			ILogger<CommandHandlingService> logger,
			IServiceProvider serviceProvider,
			GameChatBridgeService gameChatBridge,
			BotConfigurationService botConfigService,
			IConfiguration configuration)
		{
			this.discord = discord;
			this.commands = commands;
			this.logger = logger;
			this.serviceProvider = serviceProvider;
			this.gameChatBridge = gameChatBridge;
			this.botConfigService = botConfigService;
			ulong.TryParse(configuration.GetSection("Discord")["DefaultGuildId"], out defaultGuildId);

			discord.MessageReceived += MessageReceivedAsync;
			commands.CommandExecuted += CommandExecutedAsync;
		}

		/// <summary>
		/// Discovers and loads all command modules from the entry assembly, and starts the message worker.
		/// Must be called once during application startup.
		/// </summary>
		public async Task InitializeAsync()
		{
			await commands.AddModulesAsync(Assembly.GetEntryAssembly(), serviceProvider);
			if (Interlocked.Exchange(ref started, 1) == 0)
			{
				_ = Task.Run(RunWorkerAsync);
			}
			logger.LogInformation("Command modules initialized.");
		}

		/// <summary>
		/// The gateway's message event: queues the message and returns at once.
		/// </summary>
		private Task MessageReceivedAsync(SocketMessage rawMessage)
		{
			if (rawMessage.Source != MessageSource.User || !(rawMessage is SocketUserMessage message))
			{
				return Task.CompletedTask;
			}

			if (!queue.Writer.TryWrite(message))
			{
				long dropped = Interlocked.Increment(ref droppedMessages);
				DateTime now = DateTime.UtcNow;
				if (now - lastDropLogUtc > TimeSpan.FromMinutes(1))
				{
					lastDropLogUtc = now;
					logger.LogWarning("Message queue full ({Capacity}); dropping new messages ({Dropped} dropped since start).", QueueCapacity, dropped);
				}
			}
			return Task.CompletedTask;
		}

		/// <summary>Runs the queue, one message at a time, for the life of the process.</summary>
		private async Task RunWorkerAsync()
		{
			await foreach (SocketUserMessage message in queue.Reader.ReadAllAsync())
			{
				try
				{
					await ProcessAsync(message);
				}
				catch (Exception ex)
				{
					logger.LogError(ex, "Unhandled error processing a message from {User}.", message.Author.Username);
				}
			}
		}

		/// <summary>
		/// Routes one message: commands to the command service, other messages in managed channels to the bridge.
		/// </summary>
		private async Task ProcessAsync(SocketUserMessage message)
		{
			int argPos = 0;
			bool isCommand = message.HasCharPrefix('/', ref argPos) ||
							 message.HasMentionPrefix(discord.CurrentUser, ref argPos);

			var context = new SocketCommandContext(discord, message);

			if (isCommand)
			{
				var searchResult = commands.Search(context, argPos);
				if (!searchResult.IsSuccess || searchResult.Commands.Count == 0)
				{
					// Not one of ours ("/shrug", another bot's prefix): no reply, and it costs nothing.
					return;
				}

				if (!userCommands.TryAcquire(context.User.Id) || !globalCommands.TryAcquire(0))
				{
					await NoticeAsync(message, "commands", NoticeInterval, new Emoji("\u23F3")); // hourglass
					return;
				}

				/* The guild's command settings. In a DM there is no guild, so the bot's own guild's settings apply:
				 * a command disabled or role-gated there used to work unchecked when sent to the bot directly. */
				ulong settingsGuildId = context.Guild?.Id ?? defaultGuildId;
				var cmdInfo = searchResult.Commands[0].Command;
				string cmdKey = CommandListModule.BuildCommandKey(cmdInfo);
				var permConfig = settingsGuildId != 0 ? botConfigService.GetCommandPermissionConfig(settingsGuildId) : null;

				if (permConfig != null)
				{
					if (permConfig.DisabledCommands.Contains(cmdKey))
					{
						logger.LogInformation(
							"Blocked disabled command '{CommandKey}' from {User}.", cmdKey, context.User.Username);
						await context.Channel.SendMessageAsync("This command is disabled in this server.", allowedMentions: AllowedMentions.None);
						return;
					}

					if (permConfig.RoleRequirements.TryGetValue(cmdKey, out ulong requiredRoleId) &&
						!HasRole(context, settingsGuildId, requiredRoleId))
					{
						logger.LogInformation(
							"Blocked command '{CommandKey}' from {User} — missing required role {RoleId}.",
							cmdKey, context.User.Username, requiredRoleId);
						await context.Channel.SendMessageAsync("You don't have the required role to use this command.", allowedMentions: AllowedMentions.None);
						return;
					}
				}

				logger.LogInformation(
					"Processing command '{CommandText}' from {User} in channel {ChannelName}.",
					message.Content, context.User.Username, context.Channel.Name);

				var result = await commands.ExecuteAsync(context, argPos, serviceProvider);

				if (!result.IsSuccess && result.Error != CommandError.UnknownCommand)
				{
					logger.LogError(
						"Command execution failed for '{CommandText}': {ErrorReason} (Type: {ErrorType})",
						message.Content, result.ErrorReason, result.Error);
					// Do not expose internal error details to users
					await context.Channel.SendMessageAsync(result.Error == CommandError.UnmetPrecondition
						? "You don't have permission to use this command."
						: "An error occurred while processing the command.");
				}
				return;
			}

			if (context.Channel is SocketTextChannel textChannel && textChannel.Guild != null)
			{
				try
				{
					var bridgeResult = await gameChatBridge.BridgeMessageAsync(message, textChannel);

					switch (bridgeResult)
					{
						case BridgeResult.RateLimited:
							await NoticeAsync(message, "bridge-rate", NoticeInterval, new Emoji("\u23F3")); // hourglass
							break;
						case BridgeResult.BridgeBanned:
							await NoticeAsync(message, "bridge-ban", NoticeInterval, new Emoji("\uD83D\uDEAB")); // prohibited sign
							break;
						case BridgeResult.NotLinked:
							await NoticeAsync(message, "bridge-link", NotLinkedNoticeInterval, new Emoji("\uD83D\uDD17")); // link
							break;
						case BridgeResult.Success:
						case BridgeResult.NotManagedChannel:
						case BridgeResult.EmptyMessage:
						case BridgeResult.Disabled:
							break;
						case BridgeResult.ParseFailure:
						case BridgeResult.Error:
							logger.LogWarning(
								"Bridge returned {Result} for message by {User} in {Channel}.",
								bridgeResult, context.User.Username, textChannel.Name);
							break;
					}
				}
				catch (Exception ex)
				{
					logger.LogError(ex,
						"Unexpected error bridging message from {User} in channel {Channel}.",
						context.User.Username, textChannel.Name);
				}
			}
		}

		/// <summary>Whether the user holds the role in the settings guild (looked up there for a DM).</summary>
		private bool HasRole(SocketCommandContext context, ulong guildId, ulong roleId)
		{
			if (context.User is IGuildUser guildUser && context.Guild != null)
			{
				return guildUser.RoleIds.Contains(roleId);
			}
			SocketGuildUser? member = discord.GetGuild(guildId)?.GetUser(context.User.Id);
			return member != null && member.Roles.Any(r => r.Id == roleId);
		}

		/// <summary>
		/// Reacts to the message, at most once per <paramref name="interval"/> for this user and kind of notice.
		/// Reactions are API calls too: one per refused message let a flood of messages become a flood of calls.
		/// </summary>
		private async Task NoticeAsync(SocketUserMessage message, string kind, TimeSpan interval, IEmote emote)
		{
			DateTime now = DateTime.UtcNow;
			var key = (message.Author.Id, kind);
			if (lastNotice.TryGetValue(key, out DateTime last) && now - last < interval)
			{
				return;
			}
			lastNotice[key] = now;
			if (lastNotice.Count > 10000)
			{
				foreach (var entry in lastNotice)
				{
					if (now - entry.Value > NotLinkedNoticeInterval)
					{
						lastNotice.TryRemove(entry.Key, out _);
					}
				}
			}

			try
			{
				await message.AddReactionAsync(emote);
			}
			catch (Exception ex)
			{
				logger.LogDebug(ex, "Could not react to a message from {User}.", message.Author.Username);
			}
		}

		/// <summary>
		/// Logs the outcome of executed commands.
		/// </summary>
		private Task CommandExecutedAsync(Optional<CommandInfo> command, ICommandContext context, IResult result)
		{
			string commandName = command.IsSpecified ? command.Value.Name : "Unknown";
			string guildName = context.Guild?.Name ?? "DM";

			logger.LogInformation(
				"Command '{CommandName}' executed in '{GuildName}' by '{User}': Success={Success}, Reason='{Reason}'",
				commandName, guildName, context.User.Username, result.IsSuccess, result.ErrorReason);

			return Task.CompletedTask;
		}
	}

	/// <summary>
	/// A sliding-window limit per key: at most <c>limit</c> acquisitions in any <c>window</c>.
	/// </summary>
	/// <typeparam name="TKey">What the limit is counted per.</typeparam>
	internal sealed class SlidingWindowLimiter<TKey> where TKey : notnull
	{
		private readonly int limit;
		private readonly TimeSpan window;
		private readonly ConcurrentDictionary<TKey, long[]> stamps = new ConcurrentDictionary<TKey, long[]>();
		private readonly ConcurrentDictionary<TKey, int> next = new ConcurrentDictionary<TKey, int>();
		private readonly object syncRoot = new object();

		internal SlidingWindowLimiter(int limit, TimeSpan window)
		{
			this.limit = Math.Max(1, limit);
			this.window = window;
		}

		/// <summary>Takes one use for the key now, or returns false when it has used its limit in the window.</summary>
		internal bool TryAcquire(TKey key)
		{
			return TryAcquire(key, DateTime.UtcNow);
		}

		/// <summary>As <see cref="TryAcquire(TKey)"/>, at a given time (for tests).</summary>
		internal bool TryAcquire(TKey key, DateTime nowUtc)
		{
			lock (syncRoot)
			{
				long now = nowUtc.Ticks;
				if (stamps.Count > 10000)
				{
					// Forget keys idle for a whole window, so a stream of new users cannot grow this without end.
					foreach (var entry in stamps)
					{
						int newest = (next.TryGetValue(entry.Key, out int n) ? n - 1 + limit : limit - 1) % limit;
						if (now - entry.Value[newest] > window.Ticks)
						{
							stamps.TryRemove(entry.Key, out _);
							next.TryRemove(entry.Key, out _);
						}
					}
				}
				long[] ring = stamps.GetOrAdd(key, _ => new long[limit]);
				int index = next.GetOrAdd(key, 0);
				long oldest = ring[index];
				if (oldest != 0 && now - oldest < window.Ticks)
				{
					return false;
				}
				ring[index] = now;
				next[key] = (index + 1) % limit;
				return true;
			}
		}
	}
}
