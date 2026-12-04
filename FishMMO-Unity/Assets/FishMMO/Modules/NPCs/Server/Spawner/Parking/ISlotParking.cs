using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.Spawner
{
	/// <summary>Whether a spawner's occupants may be parked as data when nobody is near.</summary>
	public enum SpawnerParkingPolicy
	{
		/// <summary>Parked beyond the park distance, woken within the wake distance.</summary>
		Default = 0,

		/// <summary>Always in the world, as before parking: scripted events, escort targets, anything read by object.</summary>
		AlwaysLive = 1,
	}

	/// <summary>
	/// What a <see cref="SpawnerRuntime"/> asks of slot parking. <see cref="SlotParkingHost"/> is the real one; tests pass
	/// their own.
	/// </summary>
	public interface ISlotParking
	{
		/// <summary>True when <paramref name="runtime"/>'s occupants may be parked.</summary>
		/// <param name="runtime">The spawner.</param>
		/// <returns>Whether parking applies.</returns>
		bool Applies(SpawnerRuntime runtime);

		/// <summary>
		/// Parks a new occupant at <paramref name="position"/> instead of spawning it, when no player is within its wake
		/// distance.
		/// </summary>
		/// <param name="runtime">The spawner.</param>
		/// <param name="isStatic">Whether the occupant never moves (shorter distances).</param>
		/// <param name="position">Where it would stand.</param>
		/// <param name="slotId">The new slot's id when parked.</param>
		/// <returns>True when it was parked; false means spawn it now.</returns>
		bool TryParkNew(SpawnerRuntime runtime, bool isStatic, Vector3 position, out int slotId);

		/// <summary>A view spawned directly (a player was near) gets its live slot.</summary>
		/// <param name="runtime">The spawner.</param>
		/// <param name="view">The spawned object.</param>
		/// <param name="isStatic">Whether it never moves.</param>
		/// <param name="position">Where it stands.</param>
		void OnLiveSpawned(SpawnerRuntime runtime, ISpawnable view, bool isStatic, Vector3 position);

		/// <summary>A live view left the world for good (died, picked up): its slot ends.</summary>
		/// <param name="runtime">The spawner.</param>
		/// <param name="view">The object.</param>
		void OnViewGone(SpawnerRuntime runtime, ISpawnable view);

		/// <summary>The spawner stopped (its scene unloaded): every slot it had ends.</summary>
		/// <param name="runtime">The spawner.</param>
		void ForgetRuntime(SpawnerRuntime runtime);
	}
}
