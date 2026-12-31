using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>Where a character stands with its tutorial. Stored as a number: only add at the end.</summary>
	public enum TutorialState : byte
	{
		/// <summary>Made without a choice about the tutorial (before there was one): never sent into it, shown no tips.</summary>
		None = 0,
		/// <summary>Playing it.</summary>
		Playing = 1,
		/// <summary>Skipped it, or its race has none: owed the weapon and a starting ability, handed over with the choice.</summary>
		ChoiceOwed = 2,
		/// <summary>Finished, or skipped with the choice made.</summary>
		Done = 3,
	}

	/// <summary>What the client tells the server it has done (the goals that are its word).</summary>
	public enum TutorialReport : byte
	{
		/// <summary>The step is done: the film is over, the windows were opened, the cards were read, the crossing is over.</summary>
		StepDone = 0,
	}

	/// <summary>Client to server: this character's tutorial window is ready; answered with a <see cref="TutorialStateBroadcast"/>.</summary>
	[NetworkType]
	public struct TutorialReadyBroadcast : IMessage
	{
	}

	/// <summary>Server to client: where the character stands now.</summary>
	[NetworkType]
	public struct TutorialStateBroadcast : IMessage
	{
		/// <summary>The race's <see cref="TutorialTemplate"/>.</summary>
		public int TemplateID;
		public TutorialState State;
		/// <summary>The step to do, while playing.</summary>
		public int Step;
		/// <summary>How much of a counted goal is done (hits landed).</summary>
		public int Progress;
		/// <summary>The first-meeting tips already shown, a bit each.</summary>
		public long TipsSeen;
	}

	/// <summary>Client to server: something of the client's word is done.</summary>
	[NetworkType]
	public struct TutorialReportBroadcast : IMessage
	{
		/// <summary>The step it is about; ignored unless the player is at it.</summary>
		public int Step;
		public TutorialReport Report;
	}

	/// <summary>Client to server: the starting ability picked.</summary>
	[NetworkType]
	public struct TutorialChooseAbilityBroadcast : IMessage
	{
		public int AbilityTemplateID;
	}

	/// <summary>Client to server: leave the tutorial now, unfinished. The starting choice is owed on arrival if it was not made.</summary>
	[NetworkType]
	public struct TutorialLeaveBroadcast : IMessage
	{
	}

	/// <summary>Client to server: a first-meeting tip was shown.</summary>
	[NetworkType]
	public struct TutorialTipSeenBroadcast : IMessage
	{
		/// <summary>The tip's bit (0 to 62).</summary>
		public byte Tip;
	}
}
