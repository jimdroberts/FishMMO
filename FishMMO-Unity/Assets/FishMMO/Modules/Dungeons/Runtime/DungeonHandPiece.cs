using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// On a dungeon's piece while it stands as a prefab of its own to be changed by hand: which kit, slot and room it came
	/// from, since a prefab may be in several. Never in a build.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class DungeonHandPiece : MonoBehaviour
	{
		/// <summary>The dungeon's kit and its slot; a slot of 0 marks the holder of a room's pieces.</summary>
		public int Kit, Slot;
		public int Space;
		/// <summary>Which of the dungeon's pieces it was when it was taken apart, counted from 1; 0 for one that somebody added. A copy of a piece says the same as the piece.</summary>
		public int Made;
	}
}
