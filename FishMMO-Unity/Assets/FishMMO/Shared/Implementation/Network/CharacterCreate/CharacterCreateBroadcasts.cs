using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for creating a new character.
	/// Contains character name, race, gender, model, and spawn location details.
	/// </summary>
	[NetworkType]
	public struct CharacterCreateBroadcast : IMessage
	{
		/// <summary>Name of the character to create.</summary>
		public string CharacterName;
		/// <summary>Template ID for the character's race.</summary>
		public int RaceTemplateID;
		/// <summary>Male or Female: which of the race's bodies the character has. Anything else is refused.</summary>
		public CharacterGender Gender;
		/// <summary>Which of the race's models for that gender to use.</summary>
		public int ModelIndex;
		/// <summary>The body and face chosen. One the creation screen cannot ask for is refused.</summary>
		public CharacterFeatures Features;
		/// <summary>Name of the scene where the character will be spawned.</summary>
		public string SceneName;
		/// <summary>Name of the spawner to use for character placement.</summary>
		public string SpawnerName;
		/// <summary>Whether to start there at once instead of playing the race's tutorial first (the Tutorial module).</summary>
		public bool SkipTutorial;
	}

	/// <summary>
	/// Broadcast for reporting the result of a character creation attempt.
	/// Contains the result status.
	/// </summary>
	[NetworkType]
	public struct CharacterCreateResultBroadcast : IMessage
	{
		/// <summary>Result of the character creation operation.</summary>
		public CharacterCreateResult Result;
	}
}