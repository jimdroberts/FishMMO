using FishMMO.Bot;
using FishMMO.Shared;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The bot client's command line: <c>-bot -botAccount -botPassword -botSeed -botCharacter -loginHost</c> and the optional
	/// switches. Only bot accounts are accepted, so the login server's AllowBotAccounts switch stays the one gate.
	/// </summary>
	[TestFixture]
	public class BotOptionsTests
	{
		private static string[] Args(string line) => ("FishMMOBot " + line).Split(' ');

		private static BotOptions Parse(string line, string environmentPassword = null)
		{
			LogAssert.IsTrue(BotArgs.TryParse(Args(line), name => name == BotArgs.PasswordEnvironmentVariable ? environmentPassword : null,
				out BotOptions options, out string error), $"'{line}' parses ({error})");
			return options;
		}

		private static string Refuse(string line)
		{
			LogAssert.IsFalse(BotArgs.TryParse(Args(line), null, out BotOptions options, out string error), $"'{line}' is refused");
			LogAssert.IsNull(options, "and gives no options");
			LogAssert.IsFalse(string.IsNullOrEmpty(error), "and says why");
			return error;
		}

		[Test]
		public void TheFullCommandLine_IsRead()
		{
			BotOptions options = Parse("-batchmode -nographics -bot -botAccount loadbot_00042 -botPassword hunter2hunter2 -botSeed 7 " +
				"-botCharacter Someone -loginHost 127.0.0.1:7770");
			LogAssert.AreEqual("loadbot_00042", options.Account);
			LogAssert.AreEqual("hunter2hunter2", options.Password);
			LogAssert.AreEqual(7, options.Seed);
			LogAssert.AreEqual("Someone", options.CharacterName);
			LogAssert.AreEqual("127.0.0.1", options.LoginHost);
			LogAssert.AreEqual((ushort)7770, options.LoginPort);
			LogAssert.AreEqual(BotWorldMode.Empty, options.World, "empty world scenes unless asked");
			LogAssert.AreEqual(BotArgs.DefaultFrameRate, options.FrameRate);
			LogAssert.IsTrue(options.Cast);
			LogAssert.IsTrue(options.Chat);
		}

		[Test]
		public void ACharacterNameWithASpace_IsOneArgument()
		{
			// The fleet script quotes it, so the process sees "Loadbot Bbbc" as one argument.
			string[] args = { "FishMMOBot", "-bot", "-botAccount", "loadbot_00001", "-botPassword", "hunter2hunter2", "-botCharacter", "Loadbot Bbbc" };
			LogAssert.IsTrue(BotArgs.TryParse(args, null, out BotOptions options, out string error), error);
			LogAssert.AreEqual("Loadbot Bbbc", options.CharacterName);
		}

		[Test]
		public void SeedAndCharacter_DefaultFromTheAccountIndex()
		{
			BotOptions options = Parse("-bot -botAccount loadbot_00042 -botPassword hunter2hunter2");
			LogAssert.AreEqual(42, options.Seed);
			LogAssert.AreEqual(BotAccounts.CharacterName(42), options.CharacterName);
			LogAssert.IsNull(options.LoginHost, "the build's host");
			LogAssert.AreEqual((ushort)0, options.LoginPort, "a port from the API host's list");
		}

		[Test]
		public void Password_FallsBackToTheEnvironment()
		{
			BotOptions options = Parse("-bot -botAccount loadbot_00001", environmentPassword: "fromtheenvironment");
			LogAssert.AreEqual("fromtheenvironment", options.Password);
			LogAssert.IsTrue(Refuse("-bot -botAccount loadbot_00001").Contains(BotArgs.PasswordEnvironmentVariable));
		}

		[Test]
		public void OptionalSwitches_AreRead()
		{
			BotOptions options = Parse("-bot -botAccount loadbot_00003 -botPassword hunter2hunter2 -botWorld FULL -botFps 20 " +
				"-botNoCast -botNoChat -botRace Human -botSpawner Gate -botQuitAfter 600 -apiHost https://api.example.test/");
			LogAssert.AreEqual(BotWorldMode.Full, options.World);
			LogAssert.AreEqual(20, options.FrameRate);
			LogAssert.IsFalse(options.Cast);
			LogAssert.IsFalse(options.Chat);
			LogAssert.AreEqual("Human", options.Race);
			LogAssert.AreEqual("Gate", options.Spawner);
			LogAssert.AreEqual(600, options.QuitAfterSeconds);
			LogAssert.AreEqual("https://api.example.test/", options.ApiHost);
		}

		[Test]
		public void Idle_StandsStill_AndCastsNothing()
		{
			BotOptions options = Parse("-bot -botAccount loadbot_00004 -botPassword hunter2hunter2 -botIdle");
			LogAssert.IsTrue(options.Idle);
			LogAssert.IsFalse(options.Cast, "an idle bot casts nothing");
			LogAssert.IsFalse(Parse("-bot -botAccount loadbot_00004 -botPassword hunter2hunter2").Idle, "off unless asked for");
		}

		[Test]
		public void APlayersAccount_IsRefused()
		{
			// A bot signs in to bot accounts only: the login server's switch must be the thing that decides.
			string error = Refuse("-bot -botAccount alice -botPassword hunter2hunter2");
			LogAssert.IsTrue(error.Contains("bot account"), error);
			Refuse("-bot -botAccount loadbot_ -botPassword hunter2hunter2");
			Refuse("-bot -botAccount loadbot_x1 -botPassword hunter2hunter2");
			Refuse("-bot -botAccount loadbot_00000 -botPassword hunter2hunter2");
		}

		[Test]
		public void Malformed_IsRefused()
		{
			Refuse("-botAccount loadbot_00001 -botPassword hunter2hunter2");
			Refuse("-bot -botPassword hunter2hunter2");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -botSeed seven");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -loginHost 127.0.0.1");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -loginHost 127.0.0.1:0");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -loginHost 127.0.0.1:70000");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -botWorld some");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -botFps 5");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -apiHost ftp://x");
			Refuse("-bot -botAccount loadbot_00001 -botPassword hunter2hunter2 -botQuitAfter -1");
			Refuse("-bot -botAccount loadbot_00001 -botPassword");
		}

		[Test]
		public void HostPort_HandlesNamesAndIPv6()
		{
			LogAssert.IsTrue(BotArgs.TryParseHostPort("game.example.test:7771", out string host, out ushort port, out _));
			LogAssert.AreEqual("game.example.test", host);
			LogAssert.AreEqual((ushort)7771, port);
			LogAssert.IsTrue(BotArgs.TryParseHostPort("[::1]:7770", out host, out port, out _));
			LogAssert.AreEqual("::1", host);
			LogAssert.AreEqual((ushort)7770, port);
			LogAssert.IsFalse(BotArgs.TryParseHostPort("::1:7770", out _, out _, out _), "an IPv6 host needs brackets");
			LogAssert.IsFalse(BotArgs.TryParseHostPort(":7770", out _, out _, out _));
			LogAssert.IsFalse(BotArgs.TryParseHostPort("host:", out _, out _, out _));
		}

		[Test]
		public void WithoutTheBotFlag_NothingIsABot()
		{
			LogAssert.IsFalse(BotArgs.IsBotRequested(Args("-batchmode -nographics")));
			LogAssert.IsFalse(BotArgs.IsBotRequested(null));
			LogAssert.IsTrue(BotArgs.IsBotRequested(Args("-BOT")));
		}
	}
}
