using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The town commands' table entries hold to the operator command rules (OperatorCommandBoundaryTests): a /gm command
	/// is never filed as Economy or Character, every summary and usage line fits a chat line, every spec parses, and the
	/// changing set is marked destructive.
	/// </summary>
	[TestFixture]
	public class SettlementOperatorCommandsTests
	{
		private const string SourcePath = "Assets/FishMMO/Modules/Settlements/Server/SettlementOperatorCommands.cs";

		private static List<OperatorCommand> GameMaster() => new SettlementOperatorCommands().GameMasterCommands(null).ToList();

		private static List<OperatorCommand> Administrator() => new SettlementOperatorCommands().AdministratorCommands(null).ToList();

		[Test]
		public void TheGameMasterCommandIsFiledUnderWorld()
		{
			List<OperatorCommand> gm = GameMaster();
			Assert.AreEqual(1, gm.Count);
			Assert.AreEqual("town", gm[0].Name);
			Assert.AreEqual("World", gm[0].Category);
			Assert.IsFalse(gm.Any(c => c.Category == "Economy" || c.Category == "Character"),
				"no game master command may be filed as economy or character state");
			Assert.IsFalse(gm[0].Destructive, "the /gm set only reads");
		}

		[Test]
		public void TheGameMasterSourceNamesNoForbiddenCategory()
		{
			string path = Path.Combine(Directory.GetCurrentDirectory(), SourcePath);
			Assert.IsTrue(ProjectFiles.Exists(path), $"{SourcePath} not found");
			string source = ProjectFiles.ReadAllText(path).Replace("\r\n", "\n");
			int start = source.IndexOf("public override IEnumerable<OperatorCommand> GameMasterCommands(", StringComparison.Ordinal);
			int end = source.IndexOf("public override IEnumerable<OperatorCommand> AdministratorCommands(", StringComparison.Ordinal);
			Assert.IsTrue(start >= 0 && end > start, "both command sets must still be declared, game master first");
			string gameMaster = source.Substring(start, end - start);
			StringAssert.Contains("Category = CommandCategory", gameMaster);
			StringAssert.DoesNotContain("\"Economy\"", gameMaster);
			StringAssert.DoesNotContain("\"Character\"", gameMaster);
			StringAssert.Contains("public const string CommandCategory = \"World\";", source);
		}

		[Test]
		public void TheAdministratorCommandIsDestructive()
		{
			List<OperatorCommand> admin = Administrator();
			Assert.AreEqual(1, admin.Count);
			Assert.AreEqual("town", admin[0].Name);
			Assert.AreEqual("World", admin[0].Category);
			Assert.IsTrue(admin[0].Destructive, "the console must confirm before a town changes hands");
		}

		[Test]
		public void EveryEntryFitsAChatLineAndItsSpecParses()
		{
			foreach ((string set, List<OperatorCommand> commands) in new[] { ("/gm", GameMaster()), ("/admin", Administrator()) })
			{
				foreach (OperatorCommand command in commands)
				{
					string label = $"{set} {command.Name}";
					Assert.IsFalse(string.IsNullOrWhiteSpace(command.Summary), $"{label} has no summary");
					Assert.LessOrEqual(command.Summary.Length, ChatBroadcast.MaxTextLength, $"{label}'s summary would be cut");
					Assert.IsTrue(OperatorCommandParsing.TryParseSpec(command.Arguments, out _, out string error), $"{label}: {error}");
					string usage = "Usage: " + OperatorCommandParsing.FormatUsage(set, command.Name, command.Arguments);
					Assert.LessOrEqual(usage.Length, ChatBroadcast.MaxTextLength, $"{label}'s usage line is {usage.Length} long");
					Assert.IsNotNull(command.Run);
				}
			}
		}

		[Test]
		public void OnlyTheAdministratorSetChangesATown()
		{
			foreach (string action in new[] { "occupy", "sack", "restore", "rename", "OCCUPY" })
			{
				Assert.IsTrue(SettlementOperatorCommands.IsAdministratorAction(action), action);
				StringAssert.DoesNotContain(action.ToLowerInvariant(), GameMaster()[0].Arguments, "the /gm spec must not offer it");
				StringAssert.Contains(action.ToLowerInvariant(), Administrator()[0].Arguments);
			}
			foreach (string action in new[] { "list", "info", "help", "", null })
			{
				Assert.IsFalse(SettlementOperatorCommands.IsAdministratorAction(action), action ?? "null");
			}
		}
	}
}
