using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Puts an NPC's body on the real ground under the point its NavMesh agent stands on.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why the NavMesh height is not enough.</b> The agent's height is the NavMesh's: a simplified surface built from
	/// voxels. Over structures the baked height mesh carries the detail, but over terrain the NavMesh kept that detail only by
	/// referencing the terrain's heightmaps, and the server's NavMeshes no longer reference them (each reference pulled a full
	/// copy of the scene's original terrain into server memory). On hills the simplified surface sits up to about a metre
	/// above or below the real ground, so NPCs drawn by clients walked in the air and sank into slopes.
	/// </para>
	/// <para>
	/// <b>The ground is what players stand on.</b> One short ray down through the agent's point, against the same layers a
	/// client's ground probe reads (Default and Ground, never the Player layer every character's capsule is on), finds the
	/// highest world surface within <see cref="ProbeAbove"/> above and <see cref="ProbeBelow"/> below it: the terrain on a
	/// hill, a floor or a deck where the NavMesh runs over a structure. With nothing in reach (a hole in the collision) the
	/// NavMesh height stands.
	/// </para>
	/// <para>
	/// <b>Cost.</b> It runs only where the body is written from the agent: a moving NPC's tick step and a warp (spawn, wake,
	/// stuck recovery). A standing NPC is not re-probed.
	/// </para>
	/// </remarks>
	public static class NpcGround
	{
		/// <summary>
		/// How far above the NavMesh point the ray starts: more than the simplified surface sinks below a hill, and kept short so
		/// a body under a bridge or a low roof is never lifted onto it.
		/// </summary>
		public const float ProbeAbove = 1.5f;

		/// <summary>
		/// How far below the NavMesh point the ray reaches: more than the simplified surface rises above the terrain on almost
		/// every column (the world scenes measure 0.4–0.6 m at the 95th percentile, steep scenes up to about 3.3 m; see
		/// NavMeshTerrainAgreementTests). Reaching further down than up is safe: the NavMesh is inset from ledge edges by the
		/// agent's radius, so the ray under a body meets the ledge it stands on before anything lower.
		/// </summary>
		public const float ProbeBelow = 3.5f;

		private static int mask;
		private static bool maskReady;

		/// <summary>The layers the probe reads: Default and Ground, without the Player layer characters are on.</summary>
		public static int Mask
		{
			get
			{
				if (!maskReady)
				{
					mask = BuildMask(LayerMask.GetMask("Default", "Ground"), LayerMask.NameToLayer("Player"));
					maskReady = true;
				}
				return mask;
			}
		}

		/// <summary>
		/// The probe mask from the solid layers and the character layer. Pure, so the rule can be pinned: no solid layers
		/// means every default raycast layer, and the character layer is never in it.
		/// </summary>
		/// <param name="solidLayers">The Default and Ground layers' mask.</param>
		/// <param name="characterLayer">The Player layer's index, or -1 when it does not exist.</param>
		public static int BuildMask(int solidLayers, int characterLayer)
		{
			int result = solidLayers != 0 ? solidLayers : Physics.DefaultRaycastLayers;
			if (characterLayer >= 0)
			{
				result &= ~(1 << characterLayer);
			}
			return result;
		}

		/// <summary>
		/// <paramref name="onMesh"/> with its height moved to the ground under it, or unchanged when no ground is in reach.
		/// </summary>
		/// <param name="physics">The NPC's scene's physics.</param>
		/// <param name="onMesh">The agent's point on the NavMesh.</param>
		/// <returns>Where the body stands.</returns>
		public static Vector3 Settle(PhysicsScene physics, Vector3 onMesh)
		{
			if (!physics.IsValid())
			{
				return onMesh;
			}
			Vector3 origin = onMesh;
			origin.y += ProbeAbove;
			if (physics.Raycast(origin, Vector3.down, out RaycastHit hit, ProbeAbove + ProbeBelow, Mask, QueryTriggerInteraction.Ignore))
			{
				onMesh.y = hit.point.y;
			}
			return onMesh;
		}
	}
}
