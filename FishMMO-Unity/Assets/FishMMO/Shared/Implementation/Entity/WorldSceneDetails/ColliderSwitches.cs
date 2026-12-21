using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Says when something in a scene has switched a collider on or off, or made it a trigger or solid, so the copies of the
	/// world made for the character motors (SceneCopyCollisionWorld) ask their colliders at the next check, instead of asking
	/// every one of them every check in case one had been.
	/// </summary>
	/// <remarks>
	/// Whatever switches a collider, or an object that may have one under it, calls <see cref="Note"/> after. Network objects
	/// (spawned, despawned, pooled), animated ones and <see cref="ISwitchesOwnColliders"/> need not: their colliders are asked
	/// every check. A switch nobody announced is still seen, within a few checks. A collider that moves needs no call.
	/// </remarks>
	public static class ColliderSwitches
	{
		/// <summary>Changes with every <see cref="Note"/>.</summary>
		public static int Version { get; private set; }

		/// <summary>A collider may have been switched (main thread).</summary>
		public static void Note() => Version++;

		/// <summary>Whether a collider may be switched with no announcement: what is on it or above it says so.</summary>
		public static bool MayBeSwitchedSilently(Collider collider) =>
			collider.GetComponentInParent<Nucleus.Integrations.Unity.Systems.NetworkSystemObject>(true) != null ||
			collider.GetComponentInParent<Animator>(true) != null ||
			collider.GetComponentInParent<ISwitchesOwnColliders>(true) != null;
	}

	/// <summary>
	/// A component whose own object, or colliders under it, are switched often: they are asked every check
	/// (<see cref="ColliderSwitches"/>) rather than every collider of the scene each time one is.
	/// </summary>
	public interface ISwitchesOwnColliders
	{
	}
}
