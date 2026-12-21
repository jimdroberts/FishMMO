using System;
using System.Threading.Tasks;
using Discord;
using Discord.Commands;
using Discord.WebSocket;

namespace FishMMO.DiscordBot.Modules
{
	/// <summary>
	/// Marks a module whose replies carry private details (account names, emails, addresses, links between Discord
	/// users and game accounts). Its replies go to the caller's DMs, never the channel the command was typed in.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class, Inherited = true)]
	public sealed class PrivateRepliesAttribute : Attribute
	{
	}

	/// <summary>
	/// The base of every command module. Replies never ping anyone unless a command asks for it, and a module marked
	/// <see cref="PrivateRepliesAttribute"/> replies by DM.
	/// </summary>
	/// <remarks>
	/// <para>Discord.Net has no client-wide default for allowed mentions, and replies echo text users typed (names,
	/// reasons, search terms). Without this, "/char search @everyone" would ping the whole server from the bot.</para>
	/// <para>Private replies: a staff command typed in a public channel used to answer there, so anyone reading the
	/// channel saw the account's email, login name or address. Now the answer goes to the caller's DMs, the channel
	/// gets one short note, and the typed command itself is deleted when the bot may manage messages there (it can
	/// name an account). If the caller's DMs are closed, nothing private is posted: they are told to open them.</para>
	/// </remarks>
	public abstract class BotModuleBase : ModuleBase<SocketCommandContext>
	{
		private bool privateNoteSent;
		private bool privateBlocked;
		private IDMChannel? privateChannel;

		/// <summary>True when this module's replies go by DM (see <see cref="PrivateRepliesAttribute"/>).</summary>
		protected bool RepliesArePrivate => GetType().IsDefined(typeof(PrivateRepliesAttribute), true);

		/// <inheritdoc />
		protected override void BeforeExecute(CommandInfo command)
		{
			base.BeforeExecute(command);
			if (!RepliesArePrivate || Context.Channel is not SocketTextChannel textChannel)
			{
				return;
			}
			// Only when allowed: refused requests count toward Discord's invalid-request limit.
			if (Context.Guild?.CurrentUser?.GetPermissions(textChannel).ManageMessages == true)
			{
				_ = DeleteQuietlyAsync(Context.Message);
			}
		}

		private static async Task DeleteQuietlyAsync(IMessage message)
		{
			try
			{
				await message.DeleteAsync();
			}
			catch
			{
				// Best effort: the reply still goes by DM.
			}
		}

		/// <inheritdoc />
		protected override async Task<IUserMessage> ReplyAsync(
			string? message = null,
			bool isTTS = false,
			Embed? embed = null,
			RequestOptions? options = null,
			AllowedMentions? allowedMentions = null,
			MessageReference? messageReference = null,
			MessageComponent? components = null,
			ISticker[]? stickers = null,
			Embed[]? embeds = null,
			MessageFlags flags = MessageFlags.None)
		{
			allowedMentions ??= AllowedMentions.None;
			if (!RepliesArePrivate || Context.Channel is IDMChannel)
			{
				return await base.ReplyAsync(message, false, embed, options, allowedMentions,
					messageReference, components, stickers, embeds, flags);
			}

			if (privateBlocked)
			{
				return null!;
			}
			try
			{
				privateChannel ??= await Context.User.CreateDMChannelAsync();
				IUserMessage sent = await privateChannel.SendMessageAsync(message, false, embed, options, allowedMentions,
					null, components, stickers, embeds, flags);
				if (!privateNoteSent)
				{
					privateNoteSent = true;
					await Context.Channel.SendMessageAsync($"{Context.User.Mention}, I've sent you the answer by DM.",
						allowedMentions: new AllowedMentions { UserIds = { Context.User.Id } });
				}
				return sent;
			}
			catch (Discord.Net.HttpException)
			{
				privateBlocked = true;
				await Context.Channel.SendMessageAsync(
					$"{Context.User.Mention}, this answer has private details, so it only goes by DM, and I can't DM you. Allow DMs from server members and try again.",
					allowedMentions: new AllowedMentions { UserIds = { Context.User.Id } });
				return null!;
			}
		}
	}
}
