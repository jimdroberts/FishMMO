namespace FishMMO.Database.Data
{
	/// <summary>
	/// How far a character is in its race's tutorial.
	/// </summary>
	/// <remarks>
	/// <para><b>One row per character made with a choice about the tutorial.</b> A character without a row was made before
	/// there was one: it is never sent into a tutorial and is shown none of the first-meeting tips.</para>
	/// <para>No version column, as <see cref="CharacterMarkData"/>: a character is resident on one scene server at a time,
	/// and its saves run on its own keyed lane before its release.</para>
	/// </remarks>
	public struct CharacterTutorialData
	{
		/// <summary>The character.</summary>
		public readonly long CharacterID;

		/// <summary>Where the character stands: in the tutorial, still owed its starting choice, or done.</summary>
		public readonly short State;

		/// <summary>The step last reached, in the race's own tutorial.</summary>
		public readonly short Step;

		/// <summary>What has been handed out once and must never be handed out again, a bit each.</summary>
		public readonly int Granted;

		/// <summary>The first-meeting tips already shown, a bit each.</summary>
		public readonly long TipsSeen;

		public CharacterTutorialData(long characterID, short state, short step, int granted, long tipsSeen)
		{
			CharacterID = characterID;
			State = state;
			Step = step;
			Granted = granted;
			TipsSeen = tipsSeen;
		}
	}
}
