#if UNITY_EDITOR
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The room on the designer's table, as text, in something the editor's undo can keep steps of.</summary>
	public sealed class RoomDrawingState : ScriptableObject
	{
		public string Text = string.Empty;
		/// <summary>The level that was being drawn on, so that undoing goes back to where it was done.</summary>
		public int Level;
	}
}
#endif
