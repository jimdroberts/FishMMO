using System.Collections.Generic;
using System.Linq;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The raid commands' table entries hold to the operator command rules: filed under World, every summary and usage line
	/// fits a chat line, every spec parses, the /admin set is destructive, and only it starts, stops or sets anything.
	/// </summary>
	[TestFixture]
	public class RaidOperatorCommandsTests
	{
		private static List<OperatorCommand> GameMaster() => new RaidOperatorCommands().GameMasterCommands(null).ToList();

		private static List<OperatorCommand> Administrator() => new RaidOperatorCommands().AdministratorCommands(null).ToList();

		/// <summary>The words of the first Choice argument in a spec such as "action:Choice=a,b,c?;rest:Text?".</summary>
		private static HashSet<string> ChoicesOf(string spec)
		{
			const string marker = "Choice=";
			int start = spec.IndexOf(marker, System.StringComparison.Ordinal) + marker.Length;
			int end = spec.IndexOf(';', start);
			string list = (end < 0 ? spec.Substring(start) : spec.Substring(start, end - start)).TrimEnd('?');
			return new HashSet<string>(list.Split(','));
		}

		[Test]
		public void BothSetsAreFiledUnderWorld()
		{
			List<OperatorCommand> gm = GameMaster();
			List<OperatorCommand> admin = Administrator();
			Assert.AreEqual(1, gm.Count);
			Assert.AreEqual(1, admin.Count);
			Assert.AreEqual("raid", gm[0].Name);
			Assert.AreEqual("raid", admin[0].Name);
			Assert.AreEqual("World", gm[0].Category);
			Assert.AreEqual("World", admin[0].Category);
			Assert.IsFalse(gm[0].Destructive, "the /gm set only reads");
			Assert.IsTrue(admin[0].Destructive, "the console must confirm before a raid starts or a camp changes");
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
		public void OnlyTheAdministratorSetChangesAnything()
		{
			HashSet<string> gmChoices = ChoicesOf(GameMaster()[0].Arguments);
			HashSet<string> adminChoices = ChoicesOf(Administrator()[0].Arguments);
			foreach (string action in new[] { "start", "stop", "camp", "START" })
			{
				Assert.IsTrue(RaidOperatorCommands.IsAdministratorAction(action), action);
				Assert.IsFalse(gmChoices.Contains(action.ToLowerInvariant()), $"the /gm spec must not offer {action}");
				Assert.IsTrue(adminChoices.Contains(action.ToLowerInvariant()), $"the /admin spec must offer {action}");
			}
			foreach (string choice in gmChoices)
			{
				Assert.IsTrue(adminChoices.Contains(choice), $"/admin raid must also offer {choice}");
			}
			foreach (string action in new[] { "list", "camps", "log", "help", "", null })
			{
				Assert.IsFalse(RaidOperatorCommands.IsAdministratorAction(action), action ?? "null");
			}
		}
	}
}
