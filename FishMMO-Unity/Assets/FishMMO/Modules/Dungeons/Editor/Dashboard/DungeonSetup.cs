#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How one part of the setup stands.</summary>
	public struct DungeonSetupState
	{
		public bool Done;
		/// <summary>In a line: how many there are, or what is missing.</summary>
		public string Words;

		public DungeonSetupState(bool done, string words)
		{
			Done = done;
			Words = words;
		}
	}

	/// <summary>One thing that has to be there before dungeons can be built.</summary>
	public sealed class DungeonSetupStep
	{
		public string Name, About, Button;
		/// <summary>Dungeons work without it, so making everything leaves it out.</summary>
		public bool Optional;
		public Func<DungeonSetupState> Look;
		/// <summary>
		/// Makes it: told what it is at and how far it is (0 to 1), and to stop when that answers false; notes go in the list.
		/// Returns why it could not, or null. Itself null when nothing in the project can make it.
		/// </summary>
		public Func<Func<string, float, bool>, List<string>, string> Do;
		/// <summary>What to do instead when there is nothing to press.</summary>
		public string ByHand;
	}

	/// <summary>
	/// What dungeons need, in the order it has to be made: each step uses what the ones before it left.
	/// </summary>
	public sealed class DungeonSetup
	{
		/// <summary>What the step that makes the kits is called.</summary>
		public const string Kits = "The kits";

		public readonly IReadOnlyList<DungeonSetupStep> Steps;

		public DungeonSetup(IReadOnlyList<DungeonSetupStep> steps) => Steps = steps;

		/// <summary>The first step that is needed and not done, or -1.</summary>
		public int Next()
		{
			for (int i = 0; i < Steps.Count; i++)
			{
				if (!Steps[i].Optional && !Steps[i].Look().Done)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>Why a step cannot be made now, or null: one before it is not done, or nothing here makes it.</summary>
		public string WhyNot(int step)
		{
			if (Steps[step].Do == null)
			{
				return Steps[step].ByHand;
			}
			// What can be left out can also be made at any time.
			for (int i = 0; i < step && !Steps[step].Optional; i++)
			{
				if (!Steps[i].Optional && !Steps[i].Look().Done)
				{
					return $"First: {Steps[i].Name.ToLowerInvariant()}.";
				}
			}
			return null;
		}

		/// <summary>Makes one step. Returns why it is not done, or null.</summary>
		public string Make(int step, Func<string, float, bool> progress, List<string> notes)
		{
			string why = WhyNot(step);
			if (why != null)
			{
				return why;
			}
			bool stopped = false;
			string problem;
			try
			{
				problem = Steps[step].Do((words, done) =>
				{
					stopped |= !progress(words, done);
					return !stopped;
				}, notes);
			}
			catch (Exception e)
			{
				UnityEngine.Debug.LogException(e);
				problem = e.Message;
			}
			if (stopped)
			{
				return "Stopped. What was made so far stays; press it again to go on.";
			}
			if (problem == null)
			{
				DungeonSetupState now = Steps[step].Look();
				problem = now.Done || Steps[step].Optional ? null : $"It ran, and something is still missing. {now.Words}";
			}
			return problem;
		}

		/// <summary>Makes everything that is missing, in order, and stops at the first that fails. Returns its problem, or null.</summary>
		public string MakeAll(Func<string, float, bool> progress, List<string> notes)
		{
			var missing = new List<int>();
			for (int i = 0; i < Steps.Count; i++)
			{
				if (!Steps[i].Optional && !Steps[i].Look().Done)
				{
					missing.Add(i);
				}
			}
			for (int i = 0; i < missing.Count; i++)
			{
				int at = i;
				DungeonSetupStep step = Steps[missing[i]];
				string problem = Make(missing[i], (words, done) => progress($"{step.Name}: {words}", (at + done) / missing.Count), notes);
				if (problem != null)
				{
					return $"{step.Name}: {problem}";
				}
			}
			return null;
		}
	}
}
#endif
