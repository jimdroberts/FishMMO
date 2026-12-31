using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>An ability a new character may start with, and the line that says what it is good for.</summary>
	[Serializable]
	public class TutorialAbilityOption
	{
		public AbilityTemplate Ability;
		[Tooltip("What it is good for, in a few words.")]
		public string GoodFor;
	}

	/// <summary>Somebody who is only drawn by the player's own client: one of the chasers.</summary>
	[Serializable]
	public class TutorialFigure
	{
		public RaceTemplate Race;
		public CharacterGender Gender;
		public int ModelIndex;
		[Tooltip("An animal instead of somebody of a race: its species. The rest is not read then.")]
		public WildlifeTemplate Animal;
		public List<EquippableItemTemplate> Wears = new List<EquippableItemTemplate>();
	}

	/// <summary>
	/// A race's tutorial: its scene, its steps, and what a new character starts with. One asset for each race that has one.
	/// </summary>
	/// <remarks>
	/// Loaded with the shared templates on every peer (the <c>Shared_Static_Permanent</c> label). A race without a scene
	/// (<see cref="SceneName"/> empty) has no prologue yet: its new characters go straight to their starting location, with
	/// the same starting choice as a player who skips.
	/// </remarks>
	[CreateAssetMenu(fileName = "New Tutorial", menuName = "FishMMO/Tutorial/Tutorial", order = 1)]
	public class TutorialTemplate : CachedScriptableObject<TutorialTemplate>, ICachedObject
	{
		[Tooltip("The race it is for.")]
		public RaceTemplate Race;

		[Tooltip("The tutorial's name, shown as it begins.")]
		public string Title;

		[Tooltip("The scene it is played in; empty for a race that has none yet.")]
		public string SceneName;

		[Tooltip("The weapon the tutorial hands out. A player who skips gets it with the starting ability.")]
		public BaseItemTemplate Weapon;

		public List<TutorialAbilityOption> StartingAbilities = new List<TutorialAbilityOption>();

		public List<TutorialStep> Steps = new List<TutorialStep>();

		[Header("Story")]
		[Tooltip("The lines under the opening film, one after the other.")]
		public List<string> OpeningLines = new List<string>();

		[Tooltip("The lines under the crossing.")]
		public List<string> LeavingLines = new List<string>();

		[Tooltip("Who runs after the player in the first part. Never catches up.")]
		public List<TutorialFigure> Chasers = new List<TutorialFigure>();

		[Tooltip("What they shout.")]
		public List<string> Shouts = new List<string>();

		/// <summary>Whether there is a prologue to play.</summary>
		public bool HasScene => !string.IsNullOrEmpty(SceneName) && Steps.Count > 0;

		/// <summary>The tutorial of a race, or null.</summary>
		public static TutorialTemplate ForRace(int raceTemplateID)
		{
			Dictionary<int, TutorialTemplate> all = GetCache<TutorialTemplate>();
			if (all == null || raceTemplateID == 0)
			{
				return null;
			}
			foreach (TutorialTemplate template in all.Values)
			{
				if (template != null && template.Race != null && template.Race.ID == raceTemplateID)
				{
					return template;
				}
			}
			return null;
		}

		/// <summary>The step at <paramref name="index"/>, or null past the end.</summary>
		public TutorialStep StepAt(int index)
		{
			return index >= 0 && index < Steps.Count ? Steps[index] : null;
		}

		/// <summary>The place of the step called <paramref name="id"/>, or -1.</summary>
		public int IndexOf(string id)
		{
			return Steps.FindIndex(step => step != null && string.Equals(step.Id, id, StringComparison.Ordinal));
		}

		/// <summary>The checkpoint a player at <paramref name="index"/> goes on from: that step if it is one, else the last before it.</summary>
		public int CheckpointFor(int index)
		{
			for (int i = Mathf.Min(index, Steps.Count - 1); i > 0; --i)
			{
				if (Steps[i] != null && Steps[i].Checkpoint)
				{
					return i;
				}
			}
			return 0;
		}

		/// <summary>Whether <paramref name="abilityTemplateID"/> is one of the starting abilities.</summary>
		public bool IsStartingAbility(int abilityTemplateID)
		{
			foreach (TutorialAbilityOption option in StartingAbilities)
			{
				if (option != null && option.Ability != null && option.Ability.ID == abilityTemplateID)
				{
					return true;
				}
			}
			return false;
		}
	}
}
