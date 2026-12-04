namespace FishMMO.Shared.Core
{
	/// <summary>
	/// The state a parked scene object keeps in its parked row: a few plain values whose meaning belongs to the behaviour
	/// that wrote them (<see cref="IParkableSceneBehaviour"/>).
	/// </summary>
	/// <remarks>
	/// Unmanaged and fixed in size, so it lives in a Core table row beside the slot and costs nothing to keep. A switch
	/// writes what a late arrival needs to pose its target: whether it is activated, the server tick its last change began
	/// at, how far along the travel it stood then, and the tick its resting pose turned solid.
	/// </remarks>
	public struct ParkedSceneState
	{
		/// <summary>A yes/no state (a switch: activated).</summary>
		public bool Flag;

		/// <summary>A server tick (a switch: when its last change began; 0 for settled since the scene loaded).</summary>
		public uint Tick;

		/// <summary>A second server tick (a switch: when its resting pose turned solid; 0 while undecided).</summary>
		public uint SecondTick;

		/// <summary>A value (a switch: how far along the travel it stood when the change began, 0 to 1).</summary>
		public float Value;
	}
}
