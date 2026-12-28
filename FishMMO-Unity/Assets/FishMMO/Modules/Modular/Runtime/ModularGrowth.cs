using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Modular
{
	/// <summary>
	/// What a building has besides its pieces: surfaces worked out from numbers when it is put together, like the rock of a
	/// cave. They are joined into the same meshes and colliders as the pieces of their group.
	/// </summary>
	public abstract class ModularGrowth
	{
		/// <summary>The faces of one at a level of detail, a list of triangles for each material.</summary>
		public struct Part
		{
			public int Level;
			public ModularPrefab.Faces Faces;
		}

		/// <summary>How many there are.</summary>
		public abstract int Count { get; }

		/// <summary>How many levels of detail each has.</summary>
		public abstract int LevelCount { get; }

		/// <summary>The group its faces are joined with.</summary>
		public abstract int Group(int index);

		/// <summary>The kit it is worn in.</summary>
		public abstract ModularKit Kit(int index);

		/// <summary>The kit's material for one of its lists of triangles, or null to leave that out. Main thread only.</summary>
		public abstract Material Wears(int index, int list);

		/// <summary>Adds what stops a body, once for each. Any thread.</summary>
		public abstract void Solid(int index, List<Vector3> positions, List<int> triangles);

		/// <summary>Makes what is seen, in steps of a few milliseconds. Any thread.</summary>
		public abstract IEnumerator<int> Look(int index, List<Part> into);
	}
}
