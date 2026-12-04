namespace FishMMO.Shared.Core
{
	/// <summary>
	/// A rider the motor does not move: an NPC's server brain, which walks its body on a NavMesh agent instead of the
	/// character motor. The Mounts module asks it what the motor would otherwise tell it, and tells it when its mount comes or
	/// goes so it can re-pace its walk.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A player never has one: its motor reads the mount (<see cref="ICharacterMount"/>) on every step and gets off by itself
	/// when it swims or takes hold of a ladder. An NPC's brain lives in the server assembly, which the Mounts module cannot
	/// name, so the two meet here, in the core, resolved through <see cref="ICharacter"/>'s behaviour registry
	/// (<c>character.TryGet(out IMountRider rider)</c>).
	/// </para>
	/// <para>
	/// Server only: a client never has an NPC brain, so the lookup answers false there.
	/// </para>
	/// </remarks>
	public interface IMountRider : ICharacterBehaviour
	{
		/// <summary>
		/// True while the rider's own movement rules riding out: swimming, or on a climb. The server gets it off its mount
		/// when this holds, as the motor does for a player.
		/// </summary>
		bool RidingBlocked { get; }

		/// <summary>
		/// Its mount came or went, by any path (mounting, a hit, casting, a roof overhead, a removal): the ground speed
		/// multiplier its pace was set with, and the one that holds now (1 on foot).
		/// </summary>
		/// <param name="fromSpeedMultiplier">The multiplier before the change.</param>
		/// <param name="toSpeedMultiplier">The multiplier after it.</param>
		void OnMountChanged(float fromSpeedMultiplier, float toSpeedMultiplier);
	}
}
