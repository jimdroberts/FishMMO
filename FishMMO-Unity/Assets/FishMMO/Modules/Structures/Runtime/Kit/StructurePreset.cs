using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>A building's choices and colours, saved to start others from. It shows up in the page's gallery.</summary>
	[CreateAssetMenu(fileName = "New Structure Preset", menuName = "FishMMO/Structures/Structure Preset", order = 2)]
	public sealed class StructurePreset : ScriptableObject
	{
		public StructurePresetData Data = new StructurePresetData();
	}
}
