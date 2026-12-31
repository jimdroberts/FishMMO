using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What finishes a step. The server judges everything that hands something out or changes the character; the rest (a
	/// window opened, a card read) is the client's word, which gains a player nothing.
	/// </summary>
	public enum TutorialGoal : byte
	{
		/// <summary>The opening film is over or skipped (the client's word).</summary>
		WatchFilm = 0,
		/// <summary>The player stands at the step's marker.</summary>
		Reach = 1,
		/// <summary>The player holds or wears the step's item.</summary>
		HaveItem = 2,
		/// <summary>The player wears the step's item.</summary>
		WearItem = 3,
		/// <summary>The player has got rid of the step's item (sold it).</summary>
		SellItem = 4,
		/// <summary>The step's item is on the hotkey bar.</summary>
		ItemOnBar = 5,
		/// <summary>The player has picked a starting ability.</summary>
		ChooseAbility = 6,
		/// <summary>The starting ability is on the hotkey bar.</summary>
		AbilityOnBar = 7,
		/// <summary>The step's enemy has been hit <see cref="TutorialStep.Count"/> times.</summary>
		Hit = 8,
		/// <summary>The step's enemy is beaten.</summary>
		Defeat = 9,
		/// <summary>The player knows the step's ability template (a part of an ability of their own).</summary>
		KnowTemplate = 10,
		/// <summary>The player knows the step's effect.</summary>
		KnowEffect = 11,
		/// <summary>The player has crafted the step's ability.</summary>
		CraftAbility = 12,
		/// <summary><see cref="TutorialStep.Count"/> of the step's windows have been opened (the client's word).</summary>
		OpenWindows = 13,
		/// <summary>The step's cards have been read (the client's word).</summary>
		ReadCards = 14,
		/// <summary>The crossing to the starting location: the tutorial is done once it is over.</summary>
		Leave = 15,
	}

	/// <summary>One card of a <see cref="TutorialGoal.ReadCards"/> step.</summary>
	[Serializable]
	public class TutorialCard
	{
		public string Title;
		[TextArea(2, 5)] public string Text;
		[Tooltip("The part of the screen that lights up with it: health, mana, stamina, hotbar, minimap or chat; empty for none.")]
		public string Highlight;
	}

	/// <summary>One instruction: what is said, and what the player has to do before the next one.</summary>
	/// <remarks>
	/// In the texts, <c>[Action]</c> is drawn as the key that action is bound to now (an action of the Player input map:
	/// <c>[Jump]</c>, <c>[Inventory]</c>; <c>[Move/up]</c> for one direction of a composite).
	/// </remarks>
	[Serializable]
	public class TutorialStep
	{
		[Tooltip("The step's name in code, logs and tests. Unique in its tutorial.")]
		public string Id;

		[Tooltip("Which of the five parts it belongs to (1 to 5).")]
		[Range(1, 5)] public int Phase = 1;

		[Tooltip("A player who comes back, or dies, goes on from the last checkpoint they reached.")]
		public bool Checkpoint;

		[Tooltip("Where a player going on from this checkpoint is set down: a marker. Empty: the start.")]
		public string ReturnTo;

		public TutorialGoal Goal;

		[Tooltip("Where it happens: a marker of the scene's TutorialStage. The instruction points there.")]
		public string Marker;

		[Tooltip("A ring drawn on the ground around the marker, metres: how far the enemy standing there sees. 0 for none.")]
		[Min(0f)] public float Ring;

		[TextArea(2, 4)] public string Text;

		[Tooltip("Said as well when the player has not done it after HintSeconds.")]
		[TextArea(2, 4)] public string Hint;

		[Min(0f)] public float HintSeconds = 20f;

		[Tooltip("How many hits, or windows.")]
		[Min(1)] public int Count = 1;

		[Tooltip("The item, ability template or effect the goal is about.")]
		public CachedScriptableObject Subject;

		[Tooltip("The enemy the goal is about: an encounter of the Tutorial System.")]
		public string Encounter;

		[Tooltip("Enemies that stand there from this step on, until they are beaten: encounters of the Tutorial System.")]
		public List<string> Brings = new List<string>();

		[Tooltip("The windows the goal is about, by the name of their control (UIInventory).")]
		public List<string> Windows = new List<string>();

		public List<TutorialCard> Cards = new List<TutorialCard>();

		[Tooltip("The part of the screen that lights up: health, mana, stamina, hotbar, or a window's control name.")]
		public string Highlight;
	}
}
