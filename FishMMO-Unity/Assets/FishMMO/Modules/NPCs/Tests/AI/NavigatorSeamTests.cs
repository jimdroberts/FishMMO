using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.AI;

namespace FishMMO.UnitTests.AI
{
	/// <summary>
	/// Pins the navigation seam: every NPC movement call goes through <see cref="INpcNavigator"/>, and the two
	/// navigators are the only runtime code that touches a <see cref="NavMeshAgent"/>: <see cref="NavMeshAgentNavigator"/>,
	/// which drives one (the fallback), and <see cref="NavWorldNavigator"/>, which only reads one's settings and switches it
	/// off so the batched movement system moves the NPC instead.
	/// </summary>
	/// <remarks>
	/// The seam is what lets the agent be replaced by steering of our own without a call site changing,
	/// so a direct agent use creeping back in is the regression this guards. Source-level, over the game's
	/// code with its modules: comments and string literals are stripped first (the agent is still talked
	/// about in both), editor tools are left out (they check prefabs at edit time), and tests are not game code.
	/// </remarks>
	[TestFixture]
	public class NavigatorSeamTests
	{
		private const string NavigatorFile = "NavMeshAgentNavigator.cs";
		private const string BatchedNavigatorFile = "NavWorldNavigator.cs";
		private const string BrainFile = "AIController.cs";

		private static readonly Regex AgentType = new Regex(@"\bNavMeshAgent\b", RegexOptions.Compiled);
		private static readonly Regex AgentProperty = new Regex(@"\.\s*Agent\b", RegexOptions.Compiled);

		[TearDown]
		public void TearDown()
		{
			LogAssert.ignoreFailingMessages = false;
		}

		[Test]
		public void OnlyTheNavigator_TouchesTheNavMeshAgent()
		{
			List<string> offenders = new List<string>();
			int scanned = 0;
			bool sawNavigator = false;
			bool sawBatchedNavigator = false;
			bool sawBrain = false;

			foreach (string file in ProjectFiles.GameSources())
			{
				string path = file.Replace('\\', '/');
				if (path.Contains("/Editor/"))
				{
					continue;
				}
				scanned++;
				string name = Path.GetFileName(path);
				string code = StripCommentsAndStrings(File.ReadAllText(file));

				if (name == NavigatorFile && path.Contains("/NPCs/Server/"))
				{
					sawNavigator = AgentType.IsMatch(code);
					continue;
				}
				if (name == BatchedNavigatorFile && path.Contains("/NPCs/Server/"))
				{
					// It copies the agent's settings and switches the component off; it never steers through it.
					sawBatchedNavigator = code.Contains("agent.enabled = false;");
					continue;
				}
				if (name == BrainFile && path.Contains("/NPCs/Server/AI/"))
				{
					// The brain requires the component and hands it to the navigator it creates; nothing more.
					sawBrain = code.Contains("[RequireComponent(typeof(NavMeshAgent))]") &&
							   code.Contains("new NavMeshAgentNavigator(GetComponent<NavMeshAgent>())") &&
							   code.Contains("new NavWorldNavigator(movement, GetComponent<NavMeshAgent>()");
					code = code.Replace("typeof(NavMeshAgent)", string.Empty)
							   .Replace("GetComponent<NavMeshAgent>()", string.Empty);
				}

				Report(path, code, AgentType, "names NavMeshAgent", offenders);
				Report(path, code, AgentProperty, "reaches for an Agent property", offenders);
			}

			Assert.That(scanned, Is.GreaterThan(100), "too few sources scanned; the pin is vacuous");
			Assert.That(sawNavigator, Is.True, "the NavMeshAgent navigator was not found; the pin is looking in the wrong place");
			Assert.That(sawBatchedNavigator, Is.True, "the batched navigator must switch the agent component off so the crowd never simulates it");
			Assert.That(sawBrain, Is.True, "AIController no longer creates its navigator over the required agent the way this pin expects");
			Assert.That(offenders, Is.Empty,
				"runtime code must move NPCs through INpcNavigator (AIController.Navigator), never a NavMeshAgent:\n" +
				string.Join("\n", offenders));
		}

		[Test]
		public void NullAgent_IsNotThereAndNotUsable()
		{
			INpcNavigator navigator = new NavMeshAgentNavigator(null);

			Assert.That(navigator.Exists, Is.False);
			Assert.That(navigator.IsUsable, Is.False);
		}

		[Test]
		public void DestroyedAgent_ReadsAsGone_WithoutThrowing()
		{
			LogAssert.ignoreFailingMessages = true;
			GameObject go = new GameObject("NavigatorSeamTests.Destroyed");
			INpcNavigator navigator = new NavMeshAgentNavigator(go.AddComponent<NavMeshAgent>());
			Object.DestroyImmediate(go);

			// Unity's destroyed-object null: the same answer an "agent == null" guard gave.
			Assert.That(navigator.Exists, Is.False);
			Assert.That(navigator.IsUsable, Is.False);
		}

		[Test]
		public void LiveAgentOffTheMesh_IsNotUsable_AndPassesSettingsStraightThrough()
		{
			// An edit-mode agent has no NavMesh to stand on; its complaints about that are expected.
			LogAssert.ignoreFailingMessages = true;
			GameObject go = new GameObject("NavigatorSeamTests.Live");
			try
			{
				NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
				INpcNavigator navigator = new NavMeshAgentNavigator(agent);

				Assert.That(navigator.Exists, Is.True);
				Assert.That(navigator.IsOnNavMesh, Is.False);
				Assert.That(navigator.IsUsable, Is.False, "off the mesh it cannot take path commands");

				navigator.Speed = 3.25f;
				navigator.Radius = 0.75f;
				navigator.Height = 1.5f;
				navigator.AvoidancePriority = 42;
				navigator.AreaMask = 1 << 3;
				Assert.That(agent.speed, Is.EqualTo(3.25f));
				Assert.That(agent.radius, Is.EqualTo(0.75f));
				Assert.That(agent.height, Is.EqualTo(1.5f));
				Assert.That(agent.avoidancePriority, Is.EqualTo(42));
				Assert.That(agent.areaMask, Is.EqualTo(1 << 3));
				Assert.That(navigator.Speed, Is.EqualTo(agent.speed));
				Assert.That(navigator.Radius, Is.EqualTo(agent.radius));

				navigator.Enabled = false;
				Assert.That(agent.enabled, Is.False, "parking switches the agent itself off");
				navigator.Enabled = true;
				Assert.That(agent.enabled, Is.True);
			}
			finally
			{
				Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void ConfigureForTickStepping_HandsTheBodyToTheTick()
		{
			LogAssert.ignoreFailingMessages = true;
			GameObject go = new GameObject("NavigatorSeamTests.Configure");
			try
			{
				NavMeshAgent agent = go.AddComponent<NavMeshAgent>();
				new NavMeshAgentNavigator(agent).ConfigureForTickStepping();

				Assert.That(agent.updatePosition, Is.False, "the tick step writes the transform (issue #220)");
				Assert.That(agent.updateRotation, Is.False, "the tick step writes the facing");
				Assert.That(agent.obstacleAvoidanceType, Is.EqualTo(ObstacleAvoidanceType.NoObstacleAvoidance),
					"the crowd is global across stacked scene instances");
				Assert.That(agent.autoTraverseOffMeshLink, Is.False, "links are walked by AIController.Climbing");
			}
			finally
			{
				Object.DestroyImmediate(go);
			}
		}

		private static void Report(string path, string code, Regex pattern, string what, List<string> offenders)
		{
			foreach (Match match in pattern.Matches(code))
			{
				offenders.Add($"  {path}:{LineOf(code, match.Index)} {what}");
			}
		}

		private static int LineOf(string code, int index)
		{
			int line = 1;
			for (int i = 0; i < index; i++)
			{
				if (code[i] == '\n')
				{
					line++;
				}
			}
			return line;
		}

		/// <summary>True when the run of <c>@</c> and <c>$</c> at <paramref name="start"/> opens a string literal.</summary>
		private static bool StringPrefixEnds(string source, int start, out bool verbatim)
		{
			verbatim = false;
			int i = start;
			while (i < source.Length && (source[i] == '@' || source[i] == '$'))
			{
				verbatim |= source[i] == '@';
				i++;
			}
			return i > start && i < source.Length && source[i] == '"';
		}

		/// <summary>
		/// Blanks comments, string and character literals, keeping every newline so line numbers still point
		/// at the source. Good enough for C# as this project writes it; raw string literals are not handled.
		/// </summary>
		private static string StripCommentsAndStrings(string source)
		{
			StringBuilder output = new StringBuilder(source.Length);
			int i = 0;
			int n = source.Length;
			while (i < n)
			{
				char c = source[i];
				char next = i + 1 < n ? source[i + 1] : '\0';
				if (c == '/' && next == '/')
				{
					while (i < n && source[i] != '\n')
					{
						i++;
					}
				}
				else if (c == '/' && next == '*')
				{
					i += 2;
					while (i < n && !(source[i] == '*' && i + 1 < n && source[i + 1] == '/'))
					{
						if (source[i] == '\n')
						{
							output.Append('\n');
						}
						i++;
					}
					i += 2;
				}
				else if (c == '"' || ((c == '@' || c == '$') && StringPrefixEnds(source, i, out _)))
				{
					bool verbatim = false;
					if (c != '"')
					{
						StringPrefixEnds(source, i, out verbatim);
						while (source[i] != '"')
						{
							i++;
						}
					}
					i++;
					while (i < n)
					{
						char s = source[i];
						if (s == '\n')
						{
							output.Append('\n');
						}
						if (!verbatim && s == '\\')
						{
							i += 2;
							continue;
						}
						if (s == '"')
						{
							if (verbatim && i + 1 < n && source[i + 1] == '"')
							{
								i += 2;
								continue;
							}
							i++;
							break;
						}
						i++;
					}
					output.Append("\"\"");
				}
				else if (c == '\'')
				{
					i++;
					while (i < n && source[i] != '\'' && source[i] != '\n')
					{
						i += source[i] == '\\' ? 2 : 1;
					}
					i++;
					output.Append("' '");
				}
				else
				{
					output.Append(c);
					i++;
				}
			}
			return output.ToString();
		}
	}
}
