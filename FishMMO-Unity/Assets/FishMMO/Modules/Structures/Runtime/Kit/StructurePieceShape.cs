using System;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What a kit prefab cannot say by its meshes and colliders. A prefab without openings and flames needs none.</summary>
	[DisallowMultipleComponent]
	public sealed class StructurePieceShape : MonoBehaviour
	{
		[Tooltip("Doorways, arches and unglazed lookouts, as flat boxes in the prefab's own space: the check counts them as shut when it looks for daylight through a wall.")]
		public SolidBox[] Openings = Array.Empty<SolidBox>();

		[Tooltip("Flames, lamps and smoke in the prefab's own space: a building with this piece burns there.")]
		public StructureMark[] Marks = Array.Empty<StructureMark>();
	}
}
