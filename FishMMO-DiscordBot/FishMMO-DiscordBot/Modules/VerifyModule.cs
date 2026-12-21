using System.Threading.Tasks;
using Discord;
using Discord.Commands;
using Discord.WebSocket;
using FishMMO.DiscordBot.Services;

namespace FishMMO.DiscordBot.Modules
{
	/// <summary>
	/// <c>/verify &lt;account name&gt;</c>: a player asks the bot, in a DM, for their account's Discord verification
	/// code. See <see cref="VerificationRequestService"/>.
	/// </summary>
	public class VerifyModule : BotModuleBase
	{
		private readonly VerificationRequestService verificationRequests;

		public VerifyModule(VerificationRequestService verificationRequests)
		{
			this.verificationRequests = verificationRequests;
		}

		[Command("verify")]
		[Summary("DM me this to get your account's Discord verification code. Usage (in a DM): /verify [account name]")]
		public async Task VerifyAsync([Remainder] string? accountName = null)
		{
			if (Context.User.IsBot)
			{
				return;
			}

			if (Context.Channel is not IDMChannel dmChannel)
			{
				// An account name is half a login: take it out of the channel and point the player at a DM.
				if (Context.Channel is SocketTextChannel textChannel &&
					Context.Guild?.CurrentUser?.GetPermissions(textChannel).ManageMessages == true)
				{
					try
					{
						await Context.Message.DeleteAsync();
					}
					catch
					{
						// Best effort.
					}
				}
				await ReplyAsync($"{Context.User.Mention}, send `/verify [your account name]` to me in a **direct message**. Your account name is private, so don't type it here.",
					allowedMentions: new AllowedMentions { UserIds = { Context.User.Id } });
				return;
			}

			if (string.IsNullOrWhiteSpace(accountName) || accountName.Trim().Length > 64)
			{
				await ReplyAsync("Send `/verify [your account name]`, using the account name you signed up with.");
				return;
			}

			VerifyRequestOutcome outcome = await verificationRequests.HandleAsync(Context.User, dmChannel, accountName);
			switch (outcome)
			{
				case VerifyRequestOutcome.Sent:
					break;
				case VerifyRequestOutcome.NothingWaiting:
					await ReplyAsync(
						"I have no Discord verification waiting for that account under your Discord username.\n" +
						"Check the account name, and that the Discord username you gave at sign-up is exactly yours. " +
						"If I've already sent you the code, it's further up in this DM: I send each account's code only once.");
					break;
				case VerifyRequestOutcome.LinkedElsewhere:
					await ReplyAsync("Your Discord account is already linked to a different game account, so I can't verify this one with it.");
					break;
				case VerifyRequestOutcome.TooMany:
					await ReplyAsync($"You've asked {VerificationRequestService.RequestsPerHour} times this hour. Try again later.");
					break;
				case VerifyRequestOutcome.Unclear:
					await ReplyAsync("Discord didn't confirm whether your code arrived. If it isn't above, contact staff: I won't send it a second time on my own.");
					break;
				default:
					await ReplyAsync("Something went wrong on our side, and nothing was sent. Try again in a few minutes.");
					break;
			}
		}
	}
}
