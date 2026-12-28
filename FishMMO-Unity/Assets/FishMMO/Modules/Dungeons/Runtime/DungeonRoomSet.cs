using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The project's own room presets, besides those that come with the game: each as the text a room is written in. A dungeon
	/// takes them into its own settings when it is designed, so that whoever makes it from those settings, a server or a
	/// client, has the very same rooms without asking for this.
	/// </summary>
	[CreateAssetMenu(fileName = "Dungeon Rooms", menuName = "FishMMO/World/Dungeon Rooms", order = 5)]
	public sealed class DungeonRoomSet : ScriptableObject
	{
		/// <summary>The address it is asked for by.</summary>
		public const string Address = "Dungeons/Rooms";

		[Tooltip("One room to an entry, as text. The Dungeons page draws them and checks them.")]
		[TextArea(4, 24)] public List<string> Rooms = new List<string>();
	}
}
