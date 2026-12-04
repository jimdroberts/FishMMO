using System;
using System.Collections.Generic;
using FishMMO.Server.Core;
using FishMMO.Server.Implementation;
using FishMMO.Shared;
using FishMMO.Shared.CustomBuildTool;
using NUnit.Framework;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Load-test bot accounts: the reserved prefix, the names the seeding tool gives, and the login server rule that
	/// refuses them unless AllowBotAccounts is on, so seeded rows on a production database are inert.
	/// </summary>
	[TestFixture]
	public class BotAccountsTests
	{
		private sealed class Config : IServerConfiguration
		{
			private readonly Dictionary<string, string> values = new Dictionary<string, string>();

			public Config(params string[] pairs)
			{
				for (int i = 0; i + 1 < pairs.Length; i += 2)
				{
					values[pairs[i]] = pairs[i + 1];
				}
			}

			public void SaveDefaultsIfMissing(string serverTypeName, string serverType, string workingDirectory) { }
			public string GetString(string key, string defaultValue) => values.TryGetValue(key, out string v) ? v : defaultValue;
			public bool TryGetString(string key, out string value) => values.TryGetValue(key, out value);
			public ushort GetUShort(string key, ushort defaultValue) => defaultValue;
			public bool TryGetUShort(string key, out ushort value) { value = 0; return false; }
			public int GetInt(string key, int defaultValue) => defaultValue;
			public bool TryGetInt(string key, out int value) { value = 0; return false; }
		}

		[TestCase("loadbot_00001", true)]
		[TestCase("LOADBOT_00001", true)]
		[TestCase("  loadbot_7  ", true)]
		[TestCase("loadbot_", true)]
		[TestCase("loadbot", false)]
		[TestCase("myloadbot_1", false)]
		[TestCase("alice", false)]
		[TestCase("", false)]
		[TestCase(null, false)]
		public void BotNames_AreThePrefix(string name, bool isBot)
		{
			LogAssert.AreEqual(isBot, BotAccounts.IsBotAccountName(name), $"'{name}'");
		}

		[Test]
		public void SignIn_Rule_RefusesBots_UnlessAllowed()
		{
			LogAssert.IsTrue(BotAccounts.MaySignIn("alice", false), "a player always may");
			LogAssert.IsTrue(BotAccounts.MaySignIn("alice", true));
			LogAssert.IsFalse(BotAccounts.MaySignIn("loadbot_00001", false), "a bot may not while the switch is off");
			LogAssert.IsFalse(BotAccounts.MaySignIn("LoadBot_00001", false), "in any case");
			LogAssert.IsTrue(BotAccounts.MaySignIn("loadbot_00001", true), "and may when it is on");
		}

		[Test]
		public void TheBetaGate_IsSkipped_OnlyForBotsTheSwitchAdmits()
		{
			LogAssert.IsTrue(BotAccounts.AdmittedBySwitch("loadbot_00001", true));
			LogAssert.IsFalse(BotAccounts.AdmittedBySwitch("loadbot_00001", false));
			LogAssert.IsFalse(BotAccounts.AdmittedBySwitch("alice", true), "a player still needs a beta code");
		}

		[Test]
		public void TheSwitch_IsOff_UnlessReadablyTrue()
		{
			LogAssert.IsFalse(LoginSecurityPolicy.IsBotAccountsEnabled(null), "no configuration");
			LogAssert.IsFalse(LoginSecurityPolicy.IsBotAccountsEnabled(new Config()), "missing key");
			LogAssert.IsFalse(LoginSecurityPolicy.IsBotAccountsEnabled(new Config(LoginSecurityPolicy.AllowBotAccountsKey, "false")));
			LogAssert.IsFalse(LoginSecurityPolicy.IsBotAccountsEnabled(new Config(LoginSecurityPolicy.AllowBotAccountsKey, "yes")), "misspelt");
			LogAssert.IsFalse(LoginSecurityPolicy.IsBotAccountsEnabled(new Config(LoginSecurityPolicy.AllowBotAccountsKey, "")));
			LogAssert.IsTrue(LoginSecurityPolicy.IsBotAccountsEnabled(new Config(LoginSecurityPolicy.AllowBotAccountsKey, "true")));
			LogAssert.IsTrue(LoginSecurityPolicy.IsBotAccountsEnabled(new Config(LoginSecurityPolicy.AllowBotAccountsKey, " True ")));
		}

		[Test]
		public void SeededNames_AreValid_Unique_AndReadBack()
		{
			var characters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (int index in new[] { 1, 2, 19, 20, 21, 399, 400, 600, 1000, 2000, 5000, 7999, 8000, 99999 })
			{
				string account = BotAccounts.AccountName(index);
				LogAssert.IsTrue(Authentication.IsAllowedUsername(account), $"{account} is a valid account name");
				LogAssert.IsTrue(BotAccounts.IsBotAccountName(account));
				LogAssert.IsTrue(BotAccounts.TryParseIndex(account, out int back) && back == index, $"{account} reads back as {index}");

				string character = BotAccounts.CharacterName(index);
				LogAssert.IsTrue(Authentication.IsAllowedCharacterName(character), $"'{character}' is a valid character name");
				LogAssert.IsTrue(characters.Add(character), $"'{character}' is unique");
			}
			LogAssert.AreEqual("loadbot_00042", BotAccounts.AccountName(42));
			LogAssert.AreEqual("Loadbot Bbbc", BotAccounts.CharacterName(1));
		}

		[Test]
		public void EveryCharacterName_UpToFiveThousand_IsUnique()
		{
			var characters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (int index = 1; index <= 5000; ++index)
			{
				LogAssert.IsTrue(characters.Add(BotAccounts.CharacterName(index)), $"bot {index}");
			}
		}

		[Test]
		public void OutOfRangeIndices_Throw_AndDoNotParse()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => BotAccounts.AccountName(0));
			Assert.Throws<ArgumentOutOfRangeException>(() => BotAccounts.CharacterName(BotAccounts.MaxIndex + 1));
			LogAssert.IsFalse(BotAccounts.TryParseIndex("loadbot_00000", out _));
			LogAssert.IsFalse(BotAccounts.TryParseIndex("loadbot_-1", out _));
			LogAssert.IsFalse(BotAccounts.TryParseIndex("alice", out _));
		}

		[Test]
		public void BuildTypes_ThatStripRendering_AreServerAndBot()
		{
			LogAssert.IsTrue(FishMMO.Shared.CustomBuildTool.Core.CustomBuildTool.StripsRendering(CustomBuildType.Server));
			LogAssert.IsTrue(FishMMO.Shared.CustomBuildTool.Core.CustomBuildTool.StripsRendering(CustomBuildType.BotClient));
			LogAssert.IsFalse(FishMMO.Shared.CustomBuildTool.Core.CustomBuildTool.StripsRendering(CustomBuildType.Client),
				"a player's client keeps its shaders and UI");
		}
	}
}
