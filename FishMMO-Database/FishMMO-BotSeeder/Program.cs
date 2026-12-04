using System.Globalization;
using System.Security.Cryptography;
using FishMMO.Auth.Implementation;
using FishMMO.Database;
using FishMMO.Database.Npgsql;
using FishMMO.Database.Npgsql.Services;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Shared;
using SecureRemotePassword;

/*
 * FishMMO bot seeder (development only).
 *
 * Creates load-test bot accounts loadbot_00001 .. loadbot_NNNNN, all with one known password, verified, so the bot
 * client (a BotClient build started with -bot) can sign in. Characters are not made here: each bot creates its own on
 * first sign-in through the game's character creation, which is what fills in the race's starting kit.
 *
 * Safe by construction: a bot account can sign in only where the login server's AllowBotAccounts switch is on (no
 * shipped configuration sets it), and players cannot register the prefix. Still, this tool writes only after the
 * database it would write to is named back to it with --database, and only with --yes.
 *
 * Connection: the same settings the servers use. Host/port/name/schema from appsettings.json beside the tool (copied
 * from FishMMO-Setup/Development) or FISHMMO_DB_HOST / FISHMMO_DB_PORT / FISHMMO_DB_NAME; credentials from
 * FISHMMO_DB_USERNAME / FISHMMO_DB_PASSWORD or the platform secrets file.
 */

const string Usage = @"FishMMO bot seeder (development only)

  names --count N [--start S]
      Print the account and character names bots S..S+N-1 use. Touches nothing.

  seed --count N [--start S] --database NAME [--password PW] [--dry-run] [--yes]
      Create (or re-password) bot accounts S..S+N-1, verified, all with one password
      (--password, or the FISHMMO_BOT_PASSWORD environment variable).
      --database must name the database the connection settings point at.
      --dry-run derives one verifier and prints the plan without connecting.
      Without --yes it connects, prints where it would write, and stops.

Bots can only sign in where the login server has AllowBotAccounts=true.";

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
	Console.WriteLine(Usage);
	return args.Length == 0 ? 1 : 0;
}

string command = args[0].ToLowerInvariant();
if (!TryReadOptions(args, out SeedOptions options, out string? problem))
{
	Console.Error.WriteLine(problem);
	Console.Error.WriteLine();
	Console.Error.WriteLine(Usage);
	return 2;
}

switch (command)
{
	case "names":
		for (int index = options.Start; index < options.Start + options.Count; ++index)
		{
			Console.WriteLine($"{index}\t{BotAccounts.AccountName(index)}\t{BotAccounts.CharacterName(index)}");
		}
		return 0;
	case "seed":
		return await SeedAsync(options);
	default:
		Console.Error.WriteLine($"Unknown command '{args[0]}'.");
		Console.Error.WriteLine(Usage);
		return 2;
}

static async Task<int> SeedAsync(SeedOptions options)
{
	string? password = options.Password ?? Environment.GetEnvironmentVariable("FISHMMO_BOT_PASSWORD");
	if (string.IsNullOrEmpty(password) || !Authentication.IsAllowedPassword(password))
	{
		Console.Error.WriteLine("A password is required (--password or FISHMMO_BOT_PASSWORD), 8 to 32 characters of the allowed set.");
		return 2;
	}
	if (string.IsNullOrWhiteSpace(options.Database))
	{
		Console.Error.WriteLine("--database is required: name the database you mean to write to.");
		return 2;
	}

	string first = BotAccounts.AccountName(options.Start);
	string last = BotAccounts.AccountName(options.Start + options.Count - 1);
	if (options.DryRun)
	{
		Derive(password, out string salt, out string verifier);
		Console.WriteLine($"Dry run: would create or re-password {options.Count} bot account(s), {first} .. {last}, verified, " +
			$"in database '{options.Database}'. A verifier is {verifier.Length} hex digits (salt {salt.Length}). Nothing was written.");
		return 0;
	}

	NpgsqlDbConfiguration configuration = new NpgsqlDbConfiguration(DatabaseConfigurationHelper.BuildDesignTimeConfiguration());
	string where = $"{configuration.Settings.Host}:{configuration.Settings.Port}/{configuration.Database} (schema {configuration.Schema})";
	if (!string.Equals(configuration.Database, options.Database, StringComparison.Ordinal))
	{
		Console.Error.WriteLine($"The connection settings point at {where}, not '{options.Database}'. Nothing was written.");
		return 3;
	}
	Console.WriteLine($"Target: {where}. Bot accounts {first} .. {last} ({options.Count}).");
	if (!options.Yes)
	{
		Console.WriteLine("Add --yes to write. Nothing was written.");
		return 0;
	}

	var factory = new NpgsqlDbContextFactory(configuration);
	IAccountService accounts = new AccountService(factory);
	int created = 0, repassworded = 0, failed = 0;
	for (int index = options.Start; index < options.Start + options.Count; ++index)
	{
		string name = BotAccounts.AccountName(index);
		Derive(password, out string salt, out string verifier);
		DatabaseResult result = await accounts.PersistAsync(name, salt, verifier, $"{name}@bots.invalid", 0);
		if (result.IsSuccess)
		{
			created++;
		}
		else if (result.ErrorCode == DatabaseErrorCodes.UniqueViolation)
		{
			// Already seeded: give it this run's password, so every bot of the run signs in with one.
			DatabaseResult reset = await accounts.PersistSrpCredentialsAsync(name, salt, verifier);
			if (!reset.IsSuccess)
			{
				failed++;
				Console.Error.WriteLine($"{name}: could not set the password: [{reset.ErrorCode}] {reset.ErrorMessage}");
				continue;
			}
			repassworded++;
		}
		else
		{
			failed++;
			Console.Error.WriteLine($"{name}: could not create: [{result.ErrorCode}] {result.ErrorMessage}");
			continue;
		}

		DatabaseResult verified = await accounts.PersistAutoVerifiedAsync(name);
		if (!verified.IsSuccess)
		{
			failed++;
			Console.Error.WriteLine($"{name}: could not mark verified: [{verified.ErrorCode}] {verified.ErrorMessage}");
		}
		if ((index - options.Start + 1) % 100 == 0)
		{
			Console.WriteLine($"  {index - options.Start + 1} of {options.Count}...");
		}
	}

	Console.WriteLine($"Done: {created} created, {repassworded} already there (password set), {failed} failed. " +
		"Characters are created by each bot on its first sign-in. Bots sign in only where AllowBotAccounts=true.");
	return failed == 0 ? 0 : 1;
}

// The client's own registration derivation (ClientSrpData), so a seeded verifier is exactly what registering would store.
static void Derive(string password, out string salt, out string verifier)
{
	var srp = new ClientSrpData(SrpParameters.Create2048<SHA512>());
	srp.GetSaltAndVerifier(password, out salt, out verifier);
	srp.Clear();
}

static bool TryReadOptions(string[] args, out SeedOptions options, out string? problem)
{
	options = new SeedOptions();
	problem = null;
	for (int i = 1; i < args.Length; ++i)
	{
		string arg = args[i];
		switch (arg)
		{
			case "--dry-run":
				options.DryRun = true;
				continue;
			case "--yes":
				options.Yes = true;
				continue;
		}
		if (i + 1 >= args.Length)
		{
			problem = $"{arg} needs a value, or is not an option.";
			return false;
		}
		string value = args[++i];
		switch (arg)
		{
			case "--count":
				if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out options.Count) || options.Count < 1)
				{
					problem = "--count must be 1 or more.";
					return false;
				}
				break;
			case "--start":
				if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out options.Start) || options.Start < 1)
				{
					problem = "--start must be 1 or more.";
					return false;
				}
				break;
			case "--database":
				options.Database = value;
				break;
			case "--password":
				options.Password = value;
				break;
			default:
				problem = $"Unknown option '{arg}'.";
				return false;
		}
	}
	if (options.Count < 1)
	{
		problem = "--count is required.";
		return false;
	}
	if ((long)options.Start + options.Count - 1 > BotAccounts.MaxIndex)
	{
		problem = $"Bots go up to {BotAccounts.MaxIndex}: --start {options.Start} --count {options.Count} goes past it.";
		return false;
	}
	return true;
}

/// <summary>The command line.</summary>
internal sealed class SeedOptions
{
	public int Count;
	public int Start = 1;
	public string? Database;
	public string? Password;
	public bool DryRun;
	public bool Yes;
}
