using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server → owner: the account's explored chunks for one scene (<see cref="FogCodec"/>), when the character spawns in it
	/// and in answer to a <see cref="FogOfWarRequestBroadcast"/>.
	/// </summary>
	/// <remarks>
	/// A message rather than a member of the character: it answers for whichever scene the map shows, the character's own
	/// included, and the client keeps what it was sent and extends it by exploring as it walks, so nothing follows it.
	/// </remarks>
	[NetworkType]
	public struct FogOfWarSceneBroadcast : IMessage
	{
		/// <summary>The scene the fog belongs to.</summary>
		public string SceneName;

		/// <summary><see cref="FogCodec.Encode"/> of the explored chunks; empty when nothing is explored there.</summary>
		public byte[] Data;
	}

	/// <summary>
	/// Server → owner: every scene the account has entered at least once (it has fog there), with how many chunks are
	/// explored in each. Sent at spawn; the map's scene dropdown lists these.
	/// </summary>
	[NetworkType]
	public struct FogOfWarScenesBroadcast : IMessage
	{
		public List<string> SceneNames;

		public int[] ExploredCounts;
	}

	/// <summary>Owner → server: send me my fog for this scene (the map is showing a scene the character is not in).</summary>
	[NetworkType]
	public struct FogOfWarRequestBroadcast : IMessage
	{
		public string SceneName;
	}
}
