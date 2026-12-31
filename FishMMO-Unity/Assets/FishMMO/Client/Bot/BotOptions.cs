using System;
using System.Globalization;
using FishMMO.Shared;

namespace FishMMO.Bot
{
	/// <summary>Whether a bot loads the real world scenes or stands in empty ones.</summary>
	public enum BotWorldMode : byte
	{
		/// <summary>
		/// The default. Each world scene the server sends is loaded as an empty scene, with a flat ground that follows the
		/// character (BotSceneProcessor, BotGround). The server sees exactly what a player sends; the bot spends tens of
		/// megabytes instead of a world's worth, and its own prediction mispredicts on slopes (the server corrects it).
		/// </summary>
		Empty = 0,
		/// <summary>The real world scenes (stripped like the server's): faithful prediction, hundreds of megabytes a bot.</summary>
		Full = 1,
	}

	/// <summary>One bot's settings, read from its command line by <see cref="BotArgs"/>.</summary>
	public sealed class BotOptions
	{
		/// <summary>The bot account (a <see cref="BotAccounts"/> name; any other account is refused).</summary>
		public string Account;

		/// <summary>The account password.</summary>
		public string Password;

		/// <summary>Seeds everything the bot decides, so the same seed makes the same choices.</summary>
		public int Seed;

		/// <summary>The character to play; created on first sign-in when the account has none of that name.</summary>
		public string CharacterName;

		/// <summary>Game host override for every hop, or null for the build's host.</summary>
		public string LoginHost;

		/// <summary>The login server's port, or 0 to take one from the API host's list as a player does.</summary>
		public ushort LoginPort;

		/// <summary>API host override (login server list and connection tokens), or null for the build's.</summary>
		public string ApiHost;

		/// <summary>Empty or real world scenes.</summary>
		public BotWorldMode World = BotWorldMode.Empty;

		/// <summary>Frames per second the bot runs at. The game ticks at 30 Hz whatever this is.</summary>
		public int FrameRate = BotArgs.DefaultFrameRate;

		/// <summary>Casts at nearby NPCs from the hotbar.</summary>
		public bool Cast = true;

		/// <summary>Says a line in local chat now and then.</summary>
		public bool Chat = true;

		/// <summary>
		/// Stands still in the world: no movement input and no casts. Measures what the netcode sends for a player who does
		/// nothing.
		/// </summary>
		public bool Idle;

		/// <summary>Race to create the character as (by name), or null for a seeded choice.</summary>
		public string Race;

		/// <summary>Plays its race's tutorial from start to finish and quits (0: finished, 6: stuck). Other bots skip it.</summary>
		public bool Tutorial;

		/// <summary>Starting location to create the character at (spawner name), or null for a seeded choice.</summary>
		public string Spawner;

		/// <summary>Quits this many seconds after first entering the world; 0 runs until stopped.</summary>
		public int QuitAfterSeconds;
	}

	/// <summary>
	/// Reads a bot's command line:
	/// <c>-bot -botAccount &lt;name&gt; -botPassword &lt;pw&gt; -botSeed &lt;n&gt; -botCharacter &lt;name&gt; -loginHost &lt;host:port&gt;</c>
	/// and the optional <c>-apiHost &lt;url&gt;</c>, <c>-botWorld empty|full</c>, <c>-botFps &lt;n&gt;</c>, <c>-botNoCast</c>,
	/// <c>-botNoChat</c>, <c>-botIdle</c>, <c>-botTutorial</c>, <c>-botRace &lt;name&gt;</c>, <c>-botSpawner &lt;name&gt;</c>, <c>-botQuitAfter &lt;seconds&gt;</c>.
	/// </summary>
	/// <remarks>
	/// Pure: no Unity, no environment read except through the password fallback the caller passes in, so it is tested
	/// as plain arguments. Only <see cref="BotAccounts"/> names are accepted: a bot never signs in to a player's account,
	/// which keeps the login server's AllowBotAccounts switch the one thing that decides whether bots may play.
	/// </remarks>
	public static class BotArgs
	{
		/// <summary>The flag that makes a bot client process a bot.</summary>
		public const string BotFlag = "-bot";

		/// <summary>Environment variable read for the password when <c>-botPassword</c> is not given.</summary>
		public const string PasswordEnvironmentVariable = "FISHMMO_BOT_PASSWORD";

		/// <summary>Frames per second when <c>-botFps</c> is not given: the tick rate.</summary>
		public const int DefaultFrameRate = 30;

		/// <summary>The lowest frame rate allowed; below it the client falls behind its own ticks.</summary>
		public const int MinFrameRate = 10;

		/// <summary>The highest frame rate allowed.</summary>
		public const int MaxFrameRate = 120;

		/// <summary>True when <paramref name="args"/> holds <see cref="BotFlag"/>.</summary>
		public static bool IsBotRequested(string[] args)
		{
			if (args == null)
			{
				return false;
			}
			for (int i = 0; i < args.Length; ++i)
			{
				if (string.Equals(args[i], BotFlag, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Parses a bot's arguments. False with <paramref name="error"/> saying what is missing or wrong.
		/// </summary>
		/// <param name="args">The process arguments (the first, the executable, is ignored like any unknown word).</param>
		/// <param name="readEnvironment">Reads an environment variable, for the password fallback; null reads none.</param>
		/// <param name="options">The settings when true.</param>
		/// <param name="error">Why not, when false.</param>
		public static bool TryParse(string[] args, Func<string, string> readEnvironment, out BotOptions options, out string error)
		{
			options = null;
			error = null;
			if (!IsBotRequested(args))
			{
				error = $"{BotFlag} is missing.";
				return false;
			}

			var parsed = new BotOptions();
			bool seedGiven = false;
			for (int i = 0; i < args.Length; ++i)
			{
				string arg = args[i];
				if (Is(arg, "-botNoCast"))
				{
					parsed.Cast = false;
					continue;
				}
				if (Is(arg, "-botNoChat"))
				{
					parsed.Chat = false;
					continue;
				}
				if (Is(arg, "-botTutorial"))
				{
					parsed.Tutorial = true;
					continue;
				}
				if (Is(arg, "-botIdle"))
				{
					parsed.Idle = true;
					parsed.Cast = false;
					continue;
				}
				if (!TakesValue(arg))
				{
					continue;
				}
				if (i + 1 >= args.Length)
				{
					error = $"{arg} needs a value.";
					return false;
				}
				string value = args[++i];
				if (Is(arg, "-botAccount"))
				{
					parsed.Account = value.Trim();
				}
				else if (Is(arg, "-botPassword"))
				{
					parsed.Password = value;
				}
				else if (Is(arg, "-botSeed"))
				{
					if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed.Seed))
					{
						error = $"-botSeed '{value}' is not a whole number.";
						return false;
					}
					seedGiven = true;
				}
				else if (Is(arg, "-botCharacter"))
				{
					parsed.CharacterName = value.Trim();
				}
				else if (Is(arg, "-loginHost"))
				{
					if (!TryParseHostPort(value, out parsed.LoginHost, out parsed.LoginPort, out error))
					{
						return false;
					}
				}
				else if (Is(arg, "-apiHost"))
				{
					if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri uri) ||
						(uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
					{
						error = $"-apiHost '{value}' is not an http(s) URL.";
						return false;
					}
					parsed.ApiHost = value.Trim();
				}
				else if (Is(arg, "-botWorld"))
				{
					if (Is(value, "empty"))
					{
						parsed.World = BotWorldMode.Empty;
					}
					else if (Is(value, "full"))
					{
						parsed.World = BotWorldMode.Full;
					}
					else
					{
						error = $"-botWorld '{value}' is not 'empty' or 'full'.";
						return false;
					}
				}
				else if (Is(arg, "-botFps"))
				{
					if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fps) || fps < MinFrameRate || fps > MaxFrameRate)
					{
						error = $"-botFps '{value}' must be {MinFrameRate} to {MaxFrameRate}.";
						return false;
					}
					parsed.FrameRate = fps;
				}
				else if (Is(arg, "-botRace"))
				{
					parsed.Race = value.Trim();
				}
				else if (Is(arg, "-botSpawner"))
				{
					parsed.Spawner = value.Trim();
				}
				else if (Is(arg, "-botQuitAfter"))
				{
					if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed.QuitAfterSeconds) || parsed.QuitAfterSeconds < 0)
					{
						error = $"-botQuitAfter '{value}' must be 0 or more seconds.";
						return false;
					}
				}
			}

			if (string.IsNullOrEmpty(parsed.Account))
			{
				error = "-botAccount is missing.";
				return false;
			}
			if (!BotAccounts.TryParseIndex(parsed.Account, out int index))
			{
				error = $"-botAccount '{parsed.Account}' is not a bot account ({BotAccounts.AccountPrefix}00001 to {BotAccounts.AccountName(BotAccounts.MaxIndex)}). A bot signs in to bot accounts only.";
				return false;
			}
			if (string.IsNullOrEmpty(parsed.Password) && readEnvironment != null)
			{
				parsed.Password = readEnvironment(PasswordEnvironmentVariable);
			}
			if (string.IsNullOrEmpty(parsed.Password))
			{
				error = $"-botPassword is missing (or set {PasswordEnvironmentVariable}).";
				return false;
			}
			if (!seedGiven)
			{
				parsed.Seed = index;
			}
			if (string.IsNullOrEmpty(parsed.CharacterName))
			{
				parsed.CharacterName = BotAccounts.CharacterName(index);
			}
			options = parsed;
			return true;
		}

		/// <summary>
		/// Splits <c>host:port</c> (an IPv6 host in brackets: <c>[::1]:7770</c>). False with <paramref name="error"/>
		/// when either half is missing or the port is not 1 to 65535.
		/// </summary>
		public static bool TryParseHostPort(string value, out string host, out ushort port, out string error)
		{
			host = null;
			port = 0;
			error = null;
			string text = value?.Trim();
			int colon = string.IsNullOrEmpty(text) ? -1 : text.LastIndexOf(':');
			if (colon <= 0 || colon == text.Length - 1)
			{
				error = $"-loginHost '{value}' is not host:port.";
				return false;
			}
			string hostPart = text.Substring(0, colon);
			if (hostPart.StartsWith("[", StringComparison.Ordinal))
			{
				if (!hostPart.EndsWith("]", StringComparison.Ordinal) || hostPart.Length < 3)
				{
					error = $"-loginHost '{value}' has an unclosed IPv6 bracket.";
					return false;
				}
				hostPart = hostPart.Substring(1, hostPart.Length - 2);
			}
			else if (hostPart.IndexOf(':') >= 0)
			{
				error = $"-loginHost '{value}': put an IPv6 host in brackets, [::1]:7770.";
				return false;
			}
			if (!int.TryParse(text.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int number) || number < 1 || number > ushort.MaxValue)
			{
				error = $"-loginHost '{value}': the port must be 1 to {ushort.MaxValue}.";
				return false;
			}
			host = hostPart;
			port = (ushort)number;
			return true;
		}

		private static bool Is(string arg, string name) => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase);

		private static bool TakesValue(string arg) =>
			Is(arg, "-botAccount") || Is(arg, "-botPassword") || Is(arg, "-botSeed") || Is(arg, "-botCharacter") ||
			Is(arg, "-loginHost") || Is(arg, "-apiHost") || Is(arg, "-botWorld") || Is(arg, "-botFps") ||
			Is(arg, "-botRace") || Is(arg, "-botSpawner") || Is(arg, "-botQuitAfter");
	}
}
