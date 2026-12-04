namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>
	/// A spawn slot: one place a spawner keeps filled, whether its occupant is parked as data or live in the world.
	/// </summary>
	/// <remarks>
	/// Engine-free table components. A parked slot's entity sits in a parked table (<see cref="SpawnSlot"/>,
	/// <see cref="SlotPosition"/>, and <see cref="StaticSlot"/> for things that never move); a live one sits in a live table
	/// that adds <see cref="LiveSlot"/>. Systems that work on live NPCs therefore never see a parked slot.
	/// </remarks>
	public struct SpawnSlot
	{
		/// <summary>The slot's id in the parking host: its spatial grid id and its index in the host's slot arrays.</summary>
		public int Id;

		/// <summary>The spawner that owns the slot, by its parking id.</summary>
		public int Spawner;

		/// <summary>The scene instance the slot is in.</summary>
		public int Partition;
	}

	/// <summary>Where a slot's occupant stands: parked, where it will appear; live, where it was at the last pass.</summary>
	public struct SlotPosition
	{
		/// <summary>Position across.</summary>
		public float X;

		/// <summary>Height.</summary>
		public float Y;

		/// <summary>Position along.</summary>
		public float Z;
	}

	/// <summary>Tag: the occupant never moves (a gathering node, a container), so it wakes and parks at the shorter static distances.</summary>
	public struct StaticSlot
	{
	}

	/// <summary>A slot whose occupant is in the world.</summary>
	public struct LiveSlot
	{
		/// <summary>How long no player has been within the park distance, in seconds.</summary>
		public float FarSeconds;
	}
}
