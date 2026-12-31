using System;
using System.Collections.Generic;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>The tutorial's decisions that need no scene: what a returning player goes on with, what is owed, what is lent.</summary>
	public static class TutorialRules
	{
		/// <summary>The enemies that stand there for a player at <paramref name="step"/>: brought by then, and still to be met.</summary>
		public static void EnemiesAt(TutorialTemplate tutorial, int step, List<string> into)
		{
			into.Clear();
			for (int i = 0; i <= step && i < tutorial.Steps.Count; ++i)
			{
				List<string> brings = tutorial.Steps[i]?.Brings;
				if (brings == null)
				{
					continue;
				}
				foreach (string id in brings)
				{
					if (!into.Contains(id) && IsStillNeeded(tutorial, step, id))
					{
						into.Add(id);
					}
				}
			}
		}

		/// <summary>Whether a step from <paramref name="step"/> on is about the enemy <paramref name="id"/>.</summary>
		private static bool IsStillNeeded(TutorialTemplate tutorial, int step, string id)
		{
			for (int i = step; i < tutorial.Steps.Count; ++i)
			{
				TutorialStep later = tutorial.Steps[i];
				if (later != null && (later.Goal == TutorialGoal.Hit || later.Goal == TutorialGoal.Defeat) &&
					string.Equals(later.Encounter, id, StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether a player may pick (or pick again) a starting ability at <paramref name="step"/>: from the choice until they have practised with it.</summary>
		public static bool MayChooseAt(TutorialTemplate tutorial, int step)
		{
			int choice = tutorial.Steps.FindIndex(s => s != null && s.Goal == TutorialGoal.ChooseAbility);
			if (choice < 0 || step < choice)
			{
				return false;
			}
			int practised = tutorial.Steps.FindIndex(choice, s => s != null && s.Goal == TutorialGoal.Hit);
			return step <= (practised < 0 ? choice : practised);
		}

		/// <summary>Where a character stands once it leaves the tutorial, with what it has been given so far.</summary>
		public static TutorialState StateOnLeaving(TutorialGrants granted)
		{
			const TutorialGrants all = TutorialGrants.Weapon | TutorialGrants.Ability;
			return (granted & all) == all ? TutorialState.Done : TutorialState.ChoiceOwed;
		}

		/// <summary>The coins to lend for something that costs <paramref name="price"/>: what is missing, once.</summary>
		public static long Loan(long balance, long price, TutorialGrants granted, TutorialGrants loan)
		{
			return (granted & loan) != 0 || balance >= price ? 0L : price - Math.Max(0L, balance);
		}
	}
}
