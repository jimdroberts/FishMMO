using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server to Client broadcast presenting available quests from a QuestInteractable.
	/// </summary>
	[NetworkType]
	public struct QuestOfferBroadcast : IMessage
	{
		/// <summary>Scene object ID of the quest interactable.</summary>
		public long InteractableID;

		/// <summary>CachedScriptableObject IDs of the available QuestTemplates.</summary>
		public int[] TemplateIDs;
	}

	/// <summary>
	/// Client to Server broadcast requesting to accept a quest from a quest interactable.
	/// </summary>
	[NetworkType]
	public struct QuestAcceptBroadcast : IMessage
	{
		/// <summary>Scene object ID of the quest interactable.</summary>
		public long InteractableID;

		/// <summary>CachedScriptableObject ID of the QuestTemplate to accept.</summary>
		public int TemplateID;
	}

	/// <summary>
	/// Client to Server broadcast requesting to turn in a completed quest.
	/// </summary>
	[NetworkType]
	public struct QuestTurnInBroadcast : IMessage
	{
		/// <summary>Scene object ID of the quest interactable.</summary>
		public long InteractableID;

		/// <summary>CachedScriptableObject ID of the QuestTemplate to turn in.</summary>
		public int TemplateID;
	}

	/// <summary>
	/// Client to Server broadcast requesting to abandon a quest.
	/// </summary>
	[NetworkType]
	public struct QuestAbandonBroadcast : IMessage
	{
		/// <summary>CachedScriptableObject ID of the QuestTemplate to abandon.</summary>
		public int TemplateID;
	}
}