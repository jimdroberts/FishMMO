namespace FishMMO.Core
{
	/// <summary>
	/// A <see cref="ComponentStore{T}"/>'s backing arrays at one moment (<see cref="ComponentStore{T}.Arrays"/>), for an
	/// engine adapter that pins them and hands the store to a native job without copying.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Layout.</b> <see cref="Components"/>[i] belongs to <see cref="Entities"/>[i] for i below <see cref="Count"/>; the
	/// arrays are longer than that, and the rest is unused. <see cref="Sparse"/> maps an entity's index to its position plus
	/// one (0 = none); an index at or past its length has none. A position found there is the entity's only if the entity
	/// stored at it is the same entity (same generation): <see cref="IndexOf"/> is the whole rule, and a native job repeats
	/// exactly it.
	/// </para>
	/// <para>
	/// <b>Rules for a job that holds them.</b>
	/// </para>
	/// <list type="number">
	/// <item>Only for a blittable component (<see cref="ComponentStore{T}.IsBlittable"/>); a reference inside a pinned array
	/// is invisible to the garbage collector.</item>
	/// <item>No structural change to the store while the job runs: no component of this type added for a new entity, none
	/// removed, no entity holding one destroyed. Any of them may move components between positions or replace the arrays.
	/// Take the arrays after the tick's structural changes are applied (a stage's systems run with the world ticking, so
	/// their own changes are queued), and compare <see cref="ComponentStore{T}.StructureVersion"/> with
	/// <see cref="Version"/> when the job is done.</item>
	/// <item>Each worker writes only the positions it was given; the entity and sparse arrays are read-only.</item>
	/// <item>The job completes before control returns to code that may change the store: pin, run, complete, release, all
	/// in one call.</item>
	/// </list>
	/// </remarks>
	/// <typeparam name="T">The component type.</typeparam>
	public readonly struct StoreArrays<T> where T : struct
	{
		/// <summary>The components; the first <see cref="Count"/> are in use.</summary>
		public readonly T[] Components;

		/// <summary>The entity each component belongs to; the first <see cref="Count"/> are in use.</summary>
		public readonly Entity[] Entities;

		/// <summary>Entity index to position plus one; 0, or an index past the end, means none.</summary>
		public readonly int[] Sparse;

		/// <summary>Components in use.</summary>
		public readonly int Count;

		/// <summary>The store's <see cref="ComponentStore{T}.StructureVersion"/> when these were taken.</summary>
		public readonly int Version;

		/// <summary>Captures a store's arrays.</summary>
		internal StoreArrays(T[] components, Entity[] entities, int[] sparse, int count, int version)
		{
			Components = components;
			Entities = entities;
			Sparse = sparse;
			Count = count;
			Version = version;
		}

		/// <summary>
		/// The position of <paramref name="entity"/>'s component, or -1: the store's own lookup, written out so a native
		/// job can repeat it over the pinned arrays.
		/// </summary>
		/// <param name="entity">The entity.</param>
		/// <returns>Its position, below <see cref="Count"/>, or -1.</returns>
		public int IndexOf(Entity entity)
		{
			if (entity.Generation == 0 || (uint)entity.Index >= (uint)Sparse.Length)
			{
				return -1;
			}
			int slot = Sparse[entity.Index] - 1;
			return slot >= 0 && slot < Count && Entities[slot].Index == entity.Index && Entities[slot].Generation == entity.Generation
				? slot
				: -1;
		}
	}
}
