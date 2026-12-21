using System;
using System.IO;
using System.Threading.Tasks;

namespace FishMMO.DiscordBot
{
	/// <summary>
	/// Loads the bot's secrets file and waits until it holds a token.
	/// </summary>
	/// <remarks>
	/// <para>The token is a full credential for the bot, so it never lives in an appsettings file. It comes from the
	/// <c>FISHMMO_DISCORD_TOKEN</c> environment variable, or from a secrets file: the path in
	/// <c>FISHMMO_DISCORD_TOKEN_FILE</c>, else <see cref="DefaultSecretsPath"/>. The file holds <c>KEY=value</c> lines;
	/// only <c>FISHMMO_DISCORD_TOKEN</c> and <c>Discord__DefaultGuildId</c> are read from it, and they are put into the
	/// process environment before the host's configuration is built, so the guild ID reaches
	/// <c>Discord:DefaultGuildId</c>.</para>
	/// <para>A file other users can read is refused: on Unix it must not grant group or other permissions.</para>
	/// <para>Until a token is found the bot waits, reading the file again every <see cref="RecheckInterval"/>, so a
	/// supervisor keeps one quiet process instead of restarting a failing one, and dropping the token into the file is
	/// enough to start it.</para>
	/// </remarks>
	internal static class BotSecrets
	{
		internal const string DefaultSecretsPath = "/etc/fishmmo/discord-bot.env";
		internal const string TokenKey = "FISHMMO_DISCORD_TOKEN";
		internal const string GuildKey = "Discord__DefaultGuildId";
		private static readonly TimeSpan RecheckInterval = TimeSpan.FromSeconds(30);
		private static readonly TimeSpan RepeatLogInterval = TimeSpan.FromMinutes(10);

		internal static async Task WaitForTokenAsync()
		{
			DateTime lastLog = DateTime.MinValue;
			while (true)
			{
				string? problem = TryLoad();
				if (problem == null)
				{
					return;
				}
				if (DateTime.UtcNow - lastLog > RepeatLogInterval)
				{
					lastLog = DateTime.UtcNow;
					Console.Error.WriteLine($"{DateTime.UtcNow:u} FishMMO-DiscordBot is waiting for its token: {problem} Checking again every {RecheckInterval.TotalSeconds} s.");
				}
				await Task.Delay(RecheckInterval);
			}
		}

		/// <summary>Loads the secrets; returns null when a token is set, else why not.</summary>
		internal static string? TryLoad()
		{
			if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TokenKey)))
			{
				return null;
			}

			string path = Environment.GetEnvironmentVariable("FISHMMO_DISCORD_TOKEN_FILE") is { Length: > 0 } configured
				? configured
				: DefaultSecretsPath;
			if (!File.Exists(path))
			{
				return $"{TokenKey} is not set and the secrets file {path} does not exist.";
			}
			if (!OperatingSystem.IsWindows())
			{
				UnixFileMode mode = File.GetUnixFileMode(path);
				const UnixFileMode shared = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
					UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
				if ((mode & shared) != 0)
				{
					return $"the secrets file {path} can be read by other users; run chmod 600 on it.";
				}
			}

			string? token = null;
			string? guild = null;
			try
			{
				foreach (string raw in File.ReadAllLines(path))
				{
					string line = raw.Trim();
					if (line.Length == 0 || line.StartsWith('#'))
					{
						continue;
					}
					int eq = line.IndexOf('=');
					if (eq <= 0)
					{
						continue;
					}
					string key = line.Substring(0, eq).Trim();
					string value = line.Substring(eq + 1).Trim().Trim('"', '\'');
					if (key == TokenKey)
					{
						token = value;
					}
					else if (key == GuildKey)
					{
						guild = value;
					}
				}
			}
			catch (Exception ex)
			{
				return $"the secrets file {path} could not be read ({ex.GetType().Name}).";
			}

			if (string.IsNullOrWhiteSpace(token))
			{
				return $"the secrets file {path} has no {TokenKey} value yet.";
			}
			Environment.SetEnvironmentVariable(TokenKey, token);
			if (!string.IsNullOrWhiteSpace(guild) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(GuildKey)))
			{
				Environment.SetEnvironmentVariable(GuildKey, guild);
			}
			return null;
		}
	}
}
