using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Every symbol a window, a staff command or the server's text shows must be one the web build can draw.
	/// </summary>
	/// <remarks>
	/// The interface uses the Liberation Sans inside Unity, a cut-down copy: Latin letters and a few marks, with no long
	/// dash, ellipsis, arrow, bullet or minus sign. On a desktop a symbol it lacks is borrowed from the system's fonts
	/// (whose own, fuller Liberation Sans has them), so it looks right there; a browser has none to borrow and draws a
	/// blank. The race and biome descriptions keep their long dashes: no window shows them, and the name builders split
	/// on them.
	/// </remarks>
	[TestFixture]
	public class WebFontSymbolTests
	{
		/// <summary>What Unity's copy has beyond Latin-1 and Latin Extended-A (U+0100 to U+017F).</summary>
		private const string Drawable = "\u02C6\u02C7\u02C9\u02D8\u02D9\u02DA\u02DB\u02DC\u02DD\u2019\u2044\u2074\u2219";

		private static readonly Regex XmlComment = new Regex("<!--.*?-->", RegexOptions.Singleline);
		private static readonly Regex XmlAttribute = new Regex("(?:text|label|tooltip|placeholder-text)=\"([^\"]*)\"");
		private static readonly Regex Literal = new Regex("\"((?:[^\"\\\\]|\\\\.)*)\"");
		private static readonly Regex TrailingComment = new Regex("^((?:[^\"/]|\"(?:[^\"\\\\]|\\\\.)*\"|/(?!/))*)//.*$");
		private static readonly Regex Escape = new Regex("\\\\u([0-9a-fA-F]{4})");

		private static string Root => Path.Combine(Directory.GetCurrentDirectory(), "Assets/FishMMO");

		private static bool CanDraw(char c) => c <= 0x017F ? c < 0x7F || c >= 0xA0 : Drawable.IndexOf(c) >= 0;

		private static bool IsEditorOrTest(string file)
		{
			string path = file.Replace('\\', '/');
			return path.Contains("/Editor/") || path.Contains("/Tests/");
		}

		private static void Check(string file, int line, string text, List<string> offenders)
		{
			string shown = Escape.Replace(text, m => ((char)System.Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
			foreach (char c in shown)
			{
				if (!CanDraw(c))
				{
					offenders.Add($"{Path.GetFileName(file)}:{line} U+{(int)c:X4} in \"{shown}\"");
					return;
				}
			}
		}

		/// <summary>Checks every string literal of a source file, leaving out comments and attributes.</summary>
		private static void CheckSource(string file, List<string> offenders)
		{
			string[] lines = File.ReadAllLines(file);
			for (int i = 0; i < lines.Length; ++i)
			{
				string code = lines[i].TrimStart();
				if (code.StartsWith("//") || code.StartsWith("*") || code.StartsWith("/*") || code.StartsWith("["))
				{
					continue;
				}
				foreach (Match m in Literal.Matches(TrailingComment.Replace(code, "$1")))
				{
					Check(file, i + 1, m.Groups[1].Value, offenders);
				}
			}
		}

		/// <summary>The sources whose text reaches a window: the client's, and what the server sends to be shown.</summary>
		private static IEnumerable<string> ShownSources()
		{
			foreach (string file in Directory.GetFiles(Path.Combine(Root, "Client"), "*.cs", SearchOption.AllDirectories))
			{
				yield return file;
			}
			foreach (string module in Directory.GetDirectories(Path.Combine(Root, "Modules")))
			{
				string client = Path.Combine(module, "Client");
				if (Directory.Exists(client))
				{
					foreach (string file in Directory.GetFiles(client, "*.cs", SearchOption.AllDirectories))
					{
						yield return file;
					}
				}
				string server = Path.Combine(module, "Server");
				if (Directory.Exists(server))
				{
					foreach (string file in Directory.GetFiles(server, "*Commands*.cs", SearchOption.AllDirectories))
					{
						yield return file;
					}
				}
			}
			yield return Path.Combine(Root, "Modules/Settlements/Runtime/RaidNoticeBroadcast.cs");
			yield return Path.Combine(Root, "Modules/WorldInteractables/Runtime/Actions/BindstoneAction.cs");
			yield return Path.Combine(Root, "Modules/Housing/Server/HousingSystem.Staff.cs");
			yield return Path.Combine(Root, "Modules/WorldTestBed/Scene/WorldSimPanel.cs");
			yield return Path.Combine(Root, "Shared/Implementation/Entity/Dungeon/DungeonDifficultyDefinition.cs");
		}

		[Test]
		public void EverySymbolInAWindowIsInTheWebFont()
		{
			List<string> offenders = new List<string>();
			int layouts = 0;
			foreach (string file in Directory.GetFiles(Root, "*.uxml", SearchOption.AllDirectories))
			{
				if (IsEditorOrTest(file))
				{
					continue;
				}
				++layouts;
				foreach (Match m in XmlAttribute.Matches(XmlComment.Replace(File.ReadAllText(file), string.Empty)))
				{
					Check(file, 0, m.Groups[1].Value, offenders);
				}
			}

			int sources = 0;
			foreach (string file in ShownSources())
			{
				// An editor tool's log text is never in a build.
				if (!IsEditorOrTest(file))
				{
					++sources;
					CheckSource(file, offenders);
				}
			}

			Assert.Greater(layouts, 40, "the layouts must be where this test looks");
			Assert.Greater(sources, 200, "and the sources");
			Assert.IsEmpty(offenders, "a browser draws these blank; use a symbol the built-in font has, or a word:\n" +
				string.Join("\n", offenders));
		}
	}
}
