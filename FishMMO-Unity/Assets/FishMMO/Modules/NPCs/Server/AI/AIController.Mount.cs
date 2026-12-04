using FishMMO.Shared;
using FishMMO.Shared.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Riding: an NPC whose spawn entry names a mount (<c>NPCSpawnableSettings.Mount</c>, a mount buff) rides it while it is
	/// not fighting, and gets off to fight.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The town watch calls <see cref="MountUp"/> when an NPC with a mount spawns or returns to its patrol, and
	/// <see cref="Dismount"/> when it enters combat. The rules are <see cref="NpcRiding"/>'s; riding is the mount buff, applied
	/// here on the server, so observers see it in the buff list they already receive and every client draws it under the NPC
	/// (the Mounts module's part).
	/// </para>
	/// <para>
	/// <b>Getting off by itself.</b> A hit that does damage, casting (the mount ends on action), death and a full buff pool
	/// take the buff away without this brain asking; so does the Mounts module's server check, which asks
	/// <see cref="IMountRider.RidingBlocked"/> and looks for a roof. However it goes, the module tells this brain
	/// (<see cref="IMountRider.OnMountChanged"/>) and the agent's pace follows.
	/// </para>
	/// <para>
	/// <b>MountUp refuses</b> while the NPC is dead, fighting or still flagged in combat (the flag outlasts a fight by a few
	/// seconds), swimming or climbing, or under a roof. It is cheap to call again (idempotent, and a roof that refused it is
	/// remembered for <see cref="NpcRiding.ShelterMemoMetres"/>), so a patrol can ask on every step until it is up.
	/// </para>
	/// </remarks>
	public partial class AIController : IMountRider
	{
		/// <summary>The mount this NPC rides when not fighting, or null for an NPC on foot. Set at spawn from its spawn entry.</summary>
		public BaseBuffTemplate RideMount;

		/// <summary>Where a roof last refused <see cref="MountUp"/>, and whether one did.</summary>
		private Vector3 shelterRefusedAt;
		private bool shelterRefused;

		/// <summary>True while this NPC holds its mount's buff. Allocation-free.</summary>
		public bool IsMounted => NpcRiding.Holds(Character, RideMount);

		/// <summary>How much faster than on foot this NPC moves: 1 on foot; the mount's ground speed factor while riding.</summary>
		public float MountSpeedMultiplier => NpcRiding.SpeedMultiplier(Character);

		/// <summary>
		/// Gets on <see cref="RideMount"/> if it has one and may ride here; does nothing otherwise, or when already riding.
		/// Server only, on a spawned NPC: the buff it applies has to reach the NPC's observers.
		/// </summary>
		public void MountUp()
		{
			if (RideMount == null || Character == null)
			{
				return;
			}
			FishNet.Object.NetworkObject networkObject = NetworkObject;
			if (networkObject == null || !networkObject.IsServerInitialized)
			{
				return;
			}
			Transform body = Character.Transform;
			Vector3 at = body != null ? body.position : Vector3.zero;
			bool knownSheltered = NpcRiding.ShelterRefusalHolds(shelterRefused, shelterRefusedAt, at);
			NpcRideRefusal refusal = NpcRiding.TryMountUp(Character, RideMount, IsInCombatState, RidingBlocked, knownSheltered);
			if (refusal == NpcRideRefusal.Sheltered && !knownSheltered)
			{
				// Asked the physics here: remembered, so asking again under the same roof costs nothing.
				shelterRefusedAt = at;
				shelterRefused = true;
			}
			else if (refusal == NpcRideRefusal.None)
			{
				shelterRefused = false;
			}
		}

		/// <summary>Gets off its mount, if riding.</summary>
		public void Dismount()
		{
			NpcRiding.Dismount(Character, RideMount);
		}

		/// <inheritdoc />
		/// <remarks>Deep water, the agent swimming, or a climbable off-mesh link under way.</remarks>
		public bool RidingBlocked => inDeepWater || agentSwimming || IsClimbingLink;

		/// <inheritdoc />
		/// <remarks>
		/// The states set the agent's pace (<see cref="WalkSpeed"/>, <see cref="RunSpeed"/>, a kite's) with the multiplier
		/// that held then; a mount gained or lost mid-state re-scales that pace instead of waiting for the next state change,
		/// so a guard knocked off its horse on patrol does not walk at a horse's pace.
		/// </remarks>
		public void OnMountChanged(float fromSpeedMultiplier, float toSpeedMultiplier)
		{
			if (!HasNavigator)
			{
				return;
			}
			Navigator.Speed = NpcRiding.RescaledSpeed(Navigator.Speed, fromSpeedMultiplier, toSpeedMultiplier);
		}
	}
}
