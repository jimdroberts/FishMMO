using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>One finished building: what it was made from, and every piece as it was left after editing by hand.</summary>
	public sealed class StructureDesign : ScriptableObject
	{
		public StructurePresetData Data = new StructurePresetData();
		public StructureKit Kit;
		public List<StructurePiece> Pieces = new List<StructurePiece>();
		public List<MovingPiece> Moving = new List<MovingPiece>();

		[Tooltip("True once a piece was changed by hand: making it again would throw that away.")]
		public bool Edited;
	}
}
