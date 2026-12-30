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

		/// <summary>
		/// Works out what there is, from what was read of the design as it was made: once, before anything else is asked of it. Any
		/// thread, so a large one holds nobody up.
		/// </summary>
		public virtual void Ripen()
		{
		}

		/// <summary>How many there are.</summary>
		public abstract int Count { get; }

		/// <summary>How many levels of detail each has.</summary>
		public abstract int LevelCount { get; }

		/// <summary>The group its faces are joined with.</summary>
		public abstract int Group(int index);

		/// <summary>The part of the building it belongs to (<see cref="ModularDesign.PartOf"/>); its group where that is not cut into several.</summary>
		public virtual int PartAt(int index) => Group(index);

		/// <summary>The kit it is worn in.</summary>
		public abstract ModularKit Kit(int index);

		/// <summary>The kit's material for one of its lists of triangles, or null to leave that out. Main thread only.</summary>
		public abstract Material Wears(int index, int list);

		/// <summary>Reads what <see cref="Look"/> needs of the project's assets, before it is asked for. Main thread only.</summary>
		public virtual void Prepare()
		{
		}

		/// <summary>
		/// Another that gives the same, and shares what this one has read and worked out, so both can be at work at the same time on
		/// two threads; null where there is no such thing. Any thread, but not while this one is at work.
		/// </summary>
		public virtual ModularGrowth Twin() => null;

		/// <summary>Adds what stops a body. Any thread, one at a time.</summary>
		public abstract void Solid(int index, List<Vector3> positions, List<int> triangles);

		/// <summary>Makes what is seen at one level of detail, in steps of a few milliseconds. Any thread, one at a time.</summary>
		public abstract IEnumerator<int> Look(int index, int level, List<Part> into);
	}
}
