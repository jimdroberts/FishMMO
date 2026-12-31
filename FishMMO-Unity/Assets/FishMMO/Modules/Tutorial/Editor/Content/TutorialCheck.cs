#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using FishMMO.Client;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;

namespace FishMMO.Tutorials
{
	/// <summary>Whether a tutorial can be played from its first step to its last.</summary>
	public static class TutorialCheck
	{
		/// <summary>What is wrong with a tutorial's data, one line each. The scene is only looked at when <paramref name="stage"/> is given.</summary>
		public static List<string> Problems(TutorialTemplate tutorial, TutorialSystem system, TutorialStage stage = null)
		{
			var problems = new List<string>();
			void Say(string problem) => problems.Add($"{tutorial.name}: {problem}");
			if (tutorial.Race == null)
			{
				Say("it is for no race.");
			}
			if (tutorial.Weapon == null)
			{
				Say("it hands out no weapon.");
			}
			if (tutorial.StartingAbilities.Count == 0 || tutorial.StartingAbilities.Any(option => option?.Ability == null))
			{
				Say("a starting ability is missing.");
			}
			if (!tutorial.HasScene)
			{
				return problems;
			}

			var ids = new HashSet<string>(StringComparer.Ordinal);
			int phase = 1;
			for (int i = 0; i < tutorial.Steps.Count; ++i)
			{
				TutorialStep step = tutorial.Steps[i];
				string at = $"step {i} ({step.Id})";
				if (string.IsNullOrEmpty(step.Id) || !ids.Add(step.Id))
				{
					Say($"{at} has no name of its own.");
				}
				if (step.Phase < phase)
				{
					Say($"{at} goes back to part {step.Phase}.");
				}
				phase = Math.Max(phase, step.Phase);
				bool silent = step.Goal == TutorialGoal.WatchFilm || step.Goal == TutorialGoal.ReadCards || step.Goal == TutorialGoal.Leave;
				if (!silent && string.IsNullOrWhiteSpace(step.Text))
				{
					Say($"{at} says nothing.");
				}
				if (NeedsSubject(step.Goal) && step.Subject == null)
				{
					Say($"{at} is about nothing.");
				}
				if (step.Goal == TutorialGoal.Reach && string.IsNullOrEmpty(step.Marker))
				{
					Say($"{at} has no place to reach.");
				}
				if (step.Goal == TutorialGoal.ReadCards && step.Cards.Count == 0)
				{
					Say($"{at} has no cards.");
				}
				if (step.Goal == TutorialGoal.OpenWindows && step.Windows.Count < step.Count)
				{
					Say($"{at} asks for {step.Count} windows and names {step.Windows.Count}.");
				}
				if ((step.Goal == TutorialGoal.Hit || step.Goal == TutorialGoal.Defeat) && !step.Brings.Contains(step.Encounter))
				{
					Say($"{at} is about the enemy '{step.Encounter}', which it does not bring.");
				}
				foreach (string enemy in step.Brings)
				{
					TutorialEncounter found = system != null ? system.Encounters.FirstOrDefault(encounter => encounter.Id == enemy) : null;
					if (found == null)
					{
						Say($"{at} brings '{enemy}', which the tutorial system does not have.");
					}
					else if (stage != null && stage.Find(found.Marker) == null)
					{
						Say($"the enemy '{enemy}' stands at '{found.Marker}', which the scene does not have.");
					}
				}
				foreach (string marker in new[] { step.Marker, step.ReturnTo })
				{
					if (stage != null && !string.IsNullOrEmpty(marker) && stage.Find(marker) == null)
					{
						Say($"{at} names the place '{marker}', which the scene does not have.");
					}
				}
				foreach (string text in step.Cards.Select(card => card.Text).Append(step.Text).Append(step.Hint))
				{
					TutorialText.Split(text, action =>
					{
						if (!IsAction(action))
						{
							Say($"{at} names the key [{action}], which no action has.");
						}
						return action;
					});
				}
			}
			if (tutorial.Steps[0].Goal != TutorialGoal.WatchFilm)
			{
				Say("it does not begin with its film.");
			}
			if (tutorial.Steps[tutorial.Steps.Count - 1].Goal != TutorialGoal.Leave)
			{
				Say("it does not end with the way out.");
			}
			return problems;
		}

		private static bool NeedsSubject(TutorialGoal goal)
		{
			switch (goal)
			{
				case TutorialGoal.HaveItem:
				case TutorialGoal.WearItem:
				case TutorialGoal.SellItem:
				case TutorialGoal.ItemOnBar:
				case TutorialGoal.KnowTemplate:
				case TutorialGoal.KnowEffect:
				case TutorialGoal.CraftAbility:
					return true;
				default:
					return false;
			}
		}

		private static bool IsAction(string action)
		{
			var controls = new PlayerControls();
			try
			{
				int slash = action.IndexOf('/');
				UnityEngine.InputSystem.InputAction found = controls.asset.FindAction("Player/" + (slash > 0 ? action.Substring(0, slash) : action));
				return found != null && (slash < 0 || found.bindings.Any(binding => binding.isPartOfComposite && binding.name == action.Substring(slash + 1)));
			}
			finally
			{
				// Its own Dispose is for play mode.
				UnityEngine.Object.DestroyImmediate(controls.asset);
			}
		}
	}
}
#endif
