using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Discord;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FishMMO.DiscordBot.Services
{
	/// <summary>The answer to a player's <c>/verify</c> request.</summary>
	internal enum VerifyRequestOutcome
	{
		/// <summary>The code was sent in the player's DM.</summary>
		Sent,
		/// <summary>Nothing is waiting for that account under this Discord user's name (or it does not exist).</summary>
		NothingWaiting,
		/// <summary>This Discord user is already linked to another game account.</summary>
		LinkedElsewhere,
		/// <summary>Too many requests from this Discord user.</summary>
		TooMany,
		/// <summary>The database or Discord failed; nothing was sent, and the player may ask again later.</summary>
		TryLater,
		/// <summary>The send may or may not have arrived; it is left for staff, never sent twice.</summary>
		Unclear,
	}

	/// <summary>
	/// Hands a player their Discord verification code when they ask for it in a DM to the bot.
	/// </summary>
	/// <remarks>
	/// <para><b>Why the player asks.</b> The bot used to DM the code, unasked, to whichever member had the Discord
	/// username typed at sign-up. Anyone signing up could type a stranger's username, so strangers received
	/// verification DMs (one per account an abuser made) and could be talked into reading the code back. Now the bot
	/// sends nothing on its own: the player DMs it <c>/verify &lt;account name&gt;</c>, and the code comes back in
	/// that same DM only when that account was registered with the asker's own Discord username. A Discord user can
	/// only ever receive the code of an account that named them, and only by asking.</para>
	/// <para>The answer for an account that does not exist is the same as for one registered under another Discord
	/// name, so the command cannot be used to test which account names exist.</para>
	/// <para>The database rules are unchanged: the delivery is claimed before the send and marked delivered after,
	/// a code goes out once per account, an unclear send (timeout, 5xx) stays claimed for staff rather than risk a
	/// second copy, and a Discord user linked to another account is refused.</para>
	/// <para>Each Discord user may ask <see cref="RequestsPerHour"/> times an hour, and every send is spaced at least
	/// <c>DiscordVerification:MinDmIntervalMs</c> after the last one.</para>
	/// </remarks>
	public sealed class VerificationRequestService
	{
		internal const int RequestsPerHour = 5;

		private readonly IDiscordAccountService accountService;
		private readonly ILogger<VerificationRequestService> logger;
		private readonly TimeSpan minDmInterval;
		private readonly SlidingWindowLimiter<ulong> limiter = new SlidingWindowLimiter<ulong>(RequestsPerHour, TimeSpan.FromHours(1));
		private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
		private long lastDmTimestamp;

		public VerificationRequestService(
			IDiscordAccountService accountService,
			IConfiguration configuration,
			ILogger<VerificationRequestService> logger)
		{
			this.accountService = accountService;
			this.logger = logger;
			int ms = DiscordVerificationRules.ReadClamped(
				configuration.GetSection("DiscordVerification")["MinDmIntervalMs"],
				DiscordVerificationRules.DefaultMinDmIntervalMs,
				DiscordVerificationRules.MinDmIntervalFloorMs,
				DiscordVerificationRules.MaxDmIntervalMs);
			minDmInterval = TimeSpan.FromMilliseconds(ms);
		}

		/// <summary>
		/// Answers one request. The code is sent to <paramref name="dmChannel"/>, the asker's own DM, and nowhere
		/// else.
		/// </summary>
		internal async Task<VerifyRequestOutcome> HandleAsync(IUser asker, IDMChannel dmChannel, string accountName)
		{
			if (!limiter.TryAcquire(asker.Id))
			{
				return VerifyRequestOutcome.TooMany;
			}

			await gate.WaitAsync();
			try
			{
				return await HandleLockedAsync(asker, dmChannel, accountName.Trim());
			}
			finally
			{
				gate.Release();
			}
		}

		private async Task<VerifyRequestOutcome> HandleLockedAsync(IUser asker, IDMChannel dmChannel, string accountName)
		{
			// The pending delivery for that account, registered under one of the asker's own username forms.
			DiscordVerificationDelivery? found = null;
			foreach (string key in DiscordVerificationRules.UsernameKeysForMember(asker.Username, asker.Discriminator))
			{
				var pending = await accountService.FetchPendingDeliveriesForUsernameAsync(key);
				if (!pending.IsSuccess)
				{
					logger.LogWarning("Could not read pending Discord verifications ({ErrorCode}: {ErrorMessage}).", pending.ErrorCode, pending.ErrorMessage);
					return VerifyRequestOutcome.TryLater;
				}
				foreach (DiscordVerificationDelivery delivery in pending.Data)
				{
					if (string.Equals(delivery.AccountName, accountName, StringComparison.OrdinalIgnoreCase))
					{
						found = delivery;
						break;
					}
				}
				if (found.HasValue)
				{
					break;
				}
			}
			if (!found.HasValue)
			{
				return VerifyRequestOutcome.NothingWaiting;
			}
			DiscordVerificationDelivery target = found.Value;

			var claim = await accountService.ClaimDeliveryAsync(target.AccountName, CancellationToken.None);
			if (!claim.IsSuccess)
			{
				logger.LogWarning("Could not claim the Discord delivery for account '{AccountName}' ({ErrorCode}: {ErrorMessage}).",
					target.AccountName, claim.ErrorCode, claim.ErrorMessage);
				return VerifyRequestOutcome.TryLater;
			}
			if (!claim.Data)
			{
				// Verified another way, or taken by a request a moment ago.
				return VerifyRequestOutcome.NothingWaiting;
			}

			long signedUserId = unchecked((long)asker.Id);
			var link = await accountService.FetchLinkByDiscordUserAsync(signedUserId, CancellationToken.None);
			if (!link.IsSuccess)
			{
				await ReleaseAsync(target, DiscordVerificationRules.LinkCheckFailedReason, countAttempt: false);
				return VerifyRequestOutcome.TryLater;
			}
			if (link.Data.HasValue &&
				!string.Equals(link.Data.Value.AccountName, target.AccountName, StringComparison.OrdinalIgnoreCase))
			{
				await ReleaseAsync(target, DiscordVerificationRules.LinkedElsewhereReason, countAttempt: true);
				return VerifyRequestOutcome.LinkedElsewhere;
			}

			await WaitForDmSlotAsync();
			try
			{
				/* Discord.Net retries timeouts and 502s by default, and a timed-out message may already have been
				 * delivered: only rate limits are retried, since a rate-limited request was never processed. */
				await dmChannel.SendMessageAsync(
					DiscordVerificationRules.BuildDmText(target.Code),
					allowedMentions: AllowedMentions.None,
					options: new RequestOptions { RetryMode = RetryMode.RetryRatelimit });
			}
			catch (Exception ex)
			{
				MarkDmAttempted();
				switch (DiscordVerificationRules.ClassifySendFailure(ex))
				{
					case SendFailure.Refused:
						await ReleaseAsync(target, DiscordVerificationRules.RefusalReason(ex), countAttempt: true);
						return VerifyRequestOutcome.TryLater;
					case SendFailure.NotSent:
						await ReleaseAsync(target, DiscordVerificationRules.NotSentReason, countAttempt: false);
						return VerifyRequestOutcome.TryLater;
					default:
						logger.LogError(ex,
							"The verification code for account '{AccountName}' may or may not have reached Discord user {DiscordUserId}. " +
							"It is left CLAIMED and will not be sent again automatically: staff must check with the player.",
							target.AccountName, asker.Id);
						return VerifyRequestOutcome.Unclear;
				}
			}
			MarkDmAttempted();

			var delivered = await accountService.MarkDeliveredAsync(target.AccountName, signedUserId, CancellationToken.None);
			if (!delivered.IsSuccess)
			{
				logger.LogError(
					"The verification code reached Discord user {DiscordUserId} for account '{AccountName}', but recording it failed ({ErrorCode}: {ErrorMessage}). " +
					"It stays claimed and will not be sent again; staff should mark it delivered.",
					asker.Id, target.AccountName, delivered.ErrorCode, delivered.ErrorMessage);
			}
			else
			{
				logger.LogInformation("Discord verification code sent for account '{AccountName}' to Discord user {DiscordUserId}, at their request.",
					target.AccountName, asker.Id);
			}
			return VerifyRequestOutcome.Sent;
		}

		private async Task ReleaseAsync(DiscordVerificationDelivery delivery, string reason, bool countAttempt)
		{
			var result = await accountService.ReleaseDeliveryAsync(delivery.AccountName, reason, countAttempt, CancellationToken.None);
			if (!result.IsSuccess)
			{
				logger.LogError(
					"Could not release the unsent Discord delivery for account '{AccountName}' ({ErrorCode}: {ErrorMessage}). " +
					"No code was sent, but it stays claimed until staff release it.",
					delivery.AccountName, result.ErrorCode, result.ErrorMessage);
			}
		}

		private async Task WaitForDmSlotAsync()
		{
			long last = Interlocked.Read(ref lastDmTimestamp);
			if (last == 0)
			{
				return;
			}
			TimeSpan remaining = minDmInterval - Stopwatch.GetElapsedTime(last);
			if (remaining > TimeSpan.Zero)
			{
				await Task.Delay(remaining);
			}
		}

		private void MarkDmAttempted()
		{
			Interlocked.Exchange(ref lastDmTimestamp, Stopwatch.GetTimestamp());
		}
	}
}
