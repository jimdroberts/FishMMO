using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// No code may decide anything by the sign of a template's ID.
	/// </summary>
	/// <remarks>
	/// Template IDs are hashes of the template's type and name (<c>CachedScriptableObject.AddToCache</c>), so about half
	/// are negative. A check such as <c>templateID &lt;= 0</c> compiles, works for the templates somebody happened to
	/// try, and silently drops the rest: it kept a third of the archetypes off every client, kept pets from learning some
	/// abilities and stopped half the factions' standings from updating. Only zero, or a marker compared for equality,
	/// means "none". Database, instance and character IDs do start at 1, so a sign check on those is right; a name that
	/// could be either is judged by what is done with it nearby.
	/// </remarks>
	[TestFixture]
	public class TemplateIdSignTests
	{
		/// <summary>A value that names a template: SomethingTemplateID, factionID, template.ID, raceIDs[i].</summary>
		private const string TemplateId =
			@"(?:\w*(?:template|faction|race|archetype|biome|allegiance)ids?|(?:\w*(?:template|faction|race|archetype|biome))\.id)(?:\[[^\]]*\])?";

		private const string Sign = @"\s*(?:<=|>=|<|>)\s*";
		private const string ZeroOrOne = @"-?[01]\b(?![.\w])";

		private static readonly Regex NamedCheck = new Regex(
			$@"\b{TemplateId}{Sign}{ZeroOrOne}|(?<![\w.]){ZeroOrOne}{Sign}(?:\w+\.)*{TemplateId}\b", RegexOptions.IgnoreCase);

		/// <summary>A plain variable looked up as a template: whatever it is called, it holds a template's ID.</summary>
		private static readonly Regex Lookup = new Regex(@"\.Get<\w*Template>\((\w+)\)|\bTryGetByID\((\w+),");

		/// <summary>How far from the look-up a sign check still concerns the same variable.</summary>
		private const int LookupReach = 20;

		private static readonly Regex TrailingComment = new Regex("^((?:[^\"/]|\"(?:[^\"\\\\]|\\\\.)*\"|/(?!/))*)//.*$");

		private static string CodeOf(string line)
		{
			string code = line.TrimStart();
			if (code.StartsWith("//") || code.StartsWith("*") || code.StartsWith("/*"))
			{
				return string.Empty;
			}
			return TrailingComment.Replace(code, "$1");
		}

		private static List<string> Check(string name, string[] source)
		{
			var offenders = new List<string>();
			string[] lines = Array.ConvertAll(source, CodeOf);
			for (int i = 0; i < lines.Length; ++i)
			{
				if (NamedCheck.IsMatch(lines[i]))
				{
					offenders.Add($"{name}:{i + 1} {lines[i]}");
				}
				foreach (Match lookup in Lookup.Matches(lines[i]))
				{
					string variable = lookup.Groups[1].Success ? lookup.Groups[1].Value : lookup.Groups[2].Value;
					var check = new Regex($@"(?<![\w.]){variable}{Sign}{ZeroOrOne}");
					int end = Math.Min(lines.Length - 1, i + LookupReach);
					for (int j = Math.Max(0, i - LookupReach); j <= end; ++j)
					{
						string offender = $"{name}:{j + 1} {lines[j]}";
						if (check.IsMatch(lines[j]) && !offenders.Contains(offender))
						{
							offenders.Add(offender);
						}
					}
				}
			}
			return offenders;
		}

		[Test]
		public void NoCode_TestsTheSignOfATemplateID()
		{
			var files = new List<string>(ProjectFiles.GameSources());
			Assert.Greater(files.Count, 1000, "The scan found too few files to be looking at the game's code.");

			// The database layer sits beside the Unity project; a checkout of the project alone does not have it.
			string database = Path.Combine(ProjectFiles.ProjectRoot, "..", "FishMMO-Database", "FishMMO-DB");
			if (Directory.Exists(database))
			{
				foreach (string file in Directory.GetFiles(database, "*.cs", SearchOption.AllDirectories))
				{
					string path = file.Replace('\\', '/');
					if (!path.Contains("/obj/") && !path.Contains("/bin/") && !path.Contains("/Migrations/"))
					{
						files.Add(file);
					}
				}
			}

			var offenders = new List<string>();
			foreach (string file in files)
			{
				offenders.AddRange(Check(Path.GetFileName(file), File.ReadAllLines(file)));
			}
			Assert.IsEmpty(offenders,
				"About half of all template IDs are negative. Compare with 0 (or the marker) for equality instead:\n" + string.Join("\n", offenders));
		}

		[TestCase("if (templateID <= 0)")]
		[TestCase("if (templateID >= 0)")]
		[TestCase("if (templateID > 0)")]
		[TestCase("if (entry.FactionID < 1 || other)")]
		[TestCase("if (template.ID > 0)")]
		[TestCase("if (raceIDs[i] > -1)")]
		[TestCase("if (0 < row.ItemTemplateID)")]
		public void TheScan_FindsASignCheck(string line)
		{
			Assert.AreEqual(1, Check("Sample.cs", new[] { line }).Count, line);
		}

		[TestCase("if (templateID == 0)")]
		[TestCase("if (templateID != -1)")]
		[TestCase("if (characterID <= 0 || itemID <= 0)")]
		[TestCase("if (templateIDs.Count > 0)")]
		[TestCase("if (Array.IndexOf(removed, templateID) >= 0)")]
		[TestCase("// templateID <= 0 is wrong")]
		[TestCase("int n = a; // templateID > 0")]
		public void TheScan_LeavesTheRestAlone(string line)
		{
			Assert.IsEmpty(Check("Sample.cs", new[] { line }), line);
		}

		[Test]
		public void TheScan_FollowsAVariableThatIsLookedUpAsATemplate()
		{
			Assert.AreEqual(1, Check("Sample.cs", new[] { "if (chosen <= 0)", "{", "return;", "}", "var a = AbilityTemplate.Get<AbilityTemplate>(chosen);" }).Count);
			Assert.IsEmpty(Check("Sample.cs", new[] { "if (count <= 0)", "{", "return;", "}", "var a = AbilityTemplate.Get<AbilityTemplate>(chosen);" }));
		}
	}
}
