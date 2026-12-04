using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.SceneParking
{
	/// <summary>
	/// A network object placed in a world scene that may be parked: one row, in the parked table while it is out of the
	/// world and in the live table while it is spawned.
	/// </summary>
	/// <remarks>
	/// Engine-free table components. Both tables hold <see cref="SceneObjectSlot"/> and <see cref="SceneObjectCell"/>; the
	/// parked one adds <see cref="ParkedSceneObject"/> (what the object comes back with), the live one
	/// <see cref="LiveSceneObject"/> (how long nobody has been near).
	/// </remarks>
	public struct SceneObjectSlot
	{
		/// <summary>The slot's id in the parking host: its index in the host's per-object arrays and the cell indexes.</summary>
		public int Id;

		/// <summary>The scene instance the object is in (the shared viewer feed's partition).</summary>
		public int Partition;
	}

	/// <summary>
	/// The observer grid cell the object stands in, worked out as FishNet's hash grid works it out, so the wake and park
	/// rules count in the same cells the observer condition admits by.
	/// </summary>
	public struct SceneObjectCell
	{
		/// <summary>Cell across (x).</summary>
		public int X;

		/// <summary>Cell along (z).</summary>
		public int Z;
	}

	/// <summary>A parked object's row: what it must come back with.</summary>
	public struct ParkedSceneObject
	{
		/// <summary>The state its carrier wrote as it parked.</summary>
		public ParkedSceneState State;

		/// <summary>Which of the object's parkable behaviours wrote <see cref="State"/>; -1 for none.</summary>
		public int Carrier;
	}

	/// <summary>A live object's row.</summary>
	public struct LiveSceneObject
	{
		/// <summary>How long no player has been within the park reach, in seconds.</summary>
		public float FarSeconds;
	}
}
