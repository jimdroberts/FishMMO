using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The main object of the file that holds a kit's meshes. A file is written the way its main object asks for, and this one
	/// asks for binary: as text the meshes would take twice the room and far longer to save. Prefabs name the meshes, never
	/// this, so no build carries it.
	/// </summary>
	[PreferBinarySerialization]
	public sealed class StructureMeshes : ScriptableObject
	{
	}
}
