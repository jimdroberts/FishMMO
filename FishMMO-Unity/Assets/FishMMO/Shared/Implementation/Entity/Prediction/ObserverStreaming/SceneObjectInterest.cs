using System;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Managers.Systems;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Interest for network objects placed in a world scene (doors, housing plots, dungeon entrances, regions): each one keeps
	/// replicating to a player only while that player's character is near it, on the scene server's 125 m grid.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why scene objects need their own rule.</b> Prefabs author theirs on a <see cref="NetworkInterestObject"/>. Objects
	/// placed in a scene carry none, so without this every player in a scene copy is served every door, plot and entrance in
	/// it at any distance. <see cref="Install"/> gives each scene object without its own rules a
	/// <see cref="SceneObjectInterestCondition"/> as it starts on the server.
	/// </para>
	/// <para>
	/// <b>Stopped, never culled.</b> The rule only speaks to <see cref="InterestEffect.Start"/>, and the object is set not to
	/// despawn once stopped. A scene object exists once in the client's own copy of the scene: culling it takes it away for
	/// good, while stopping keeps it standing as it was last seen and serves it again when the player comes back in range.
	/// </para>
	/// <para>
	/// <b>The reach.</b> Measured in cells of <see cref="CellSize"/> metres, each coordinate truncated to whole metres and
	/// divided toward zero, counting the larger of the two ground axes. An object starts for a player within
	/// <see cref="StartCells"/> cells (the 3 x 3 block around the player's cell: 125 m to 250 m along each axis) and stops once
	/// the player is more than <see cref="StayCells"/> cells away, so walking along a cell edge does not start and stop it over
	/// and over. Server-side parking of scene objects wakes them at the same two cells, so an object is always awake on the
	/// server before it starts for anyone.
	/// </para>
	/// <para>
	/// A player whose character has not spawned yet cannot be measured, and the rule abstains for them: an arriving player is
	/// served the scene's objects as they stand, and the far ones stop once the character is in the world.
	/// </para>
	/// </remarks>
	public static class SceneObjectInterest
	{
		/// <summary>Cell size in metres: half the scene server's grid accuracy of 250, rounded up.</summary>
		public const int CellSize = 125;

		/// <summary>An object starts for a player within this many cells of it.</summary>
		public const int StartCells = 1;

		/// <summary>An object stays started for a player within this many cells of it, and stops beyond.</summary>
		public const int StayCells = 2;

		/// <summary>The cell a coordinate is in: truncated to whole metres, then divided toward zero.</summary>
		/// <param name="coordinate">A world coordinate, in metres.</param>
		/// <returns>The cell index on that axis.</returns>
		public static int GridCell(float coordinate) => (int)Math.Truncate(coordinate) / CellSize;

		/// <summary>How many cells apart two ground positions are, the larger of the two axes.</summary>
		/// <param name="a">One position.</param>
		/// <param name="b">The other position.</param>
		/// <returns>The cell distance.</returns>
		public static int CellDistance(Vector3 a, Vector3 b)
		{
			int dx = Math.Abs(GridCell(a.x) - GridCell(b.x));
			int dz = Math.Abs(GridCell(a.z) - GridCell(b.z));
			return Math.Max(dx, dz);
		}

		/// <summary>Whether an object stays started for a player this many cells away.</summary>
		/// <param name="cellDistance">The cell distance between the player's character and the object.</param>
		/// <param name="isStreamed">True while the object is already started for the player.</param>
		/// <returns>True to keep the object started for the player.</returns>
		public static bool IsStarted(int cellDistance, bool isStreamed) => cellDistance <= (isStreamed ? StayCells : StartCells);

		/// <summary>Gives every scene object that starts on <paramref name="networkManager"/>'s server the scene object rule.</summary>
		/// <param name="networkManager">The scene server.</param>
		/// <remarks>Safe to call more than once; pair it with <see cref="Uninstall"/>.</remarks>
		public static void Install(CoreManager networkManager)
		{
			SystemManager systemManager = networkManager?.SystemManager;
			if (systemManager == null)
			{
				return;
			}
			systemManager.SystemStarted -= OnSystemStarted;
			systemManager.SystemStarted += OnSystemStarted;
		}

		/// <summary>Stops giving scene objects the rule. Objects already given it keep it until they stop.</summary>
		/// <param name="networkManager">The scene server.</param>
		public static void Uninstall(CoreManager networkManager)
		{
			SystemManager systemManager = networkManager?.SystemManager;
			if (systemManager != null)
			{
				systemManager.SystemStarted -= OnSystemStarted;
			}
		}

		/// <summary>A system started: a server-side scene object with no rules of its own gets the scene object rule.</summary>
		/// <param name="networkSystem">The system that started.</param>
		private static void OnSystemStarted(NetworkSystem networkSystem)
		{
			if (networkSystem == null || !networkSystem.IsServerStarted)
			{
				return;
			}
			if (!NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject) ||
				networkObject == null ||
				!networkObject.IsSceneObject ||
				networkObject.TryGetComponent(out NetworkInterestObject _))
			{
				return;
			}
			Attach(networkSystem, networkObject);
		}

		/// <summary>Registers the scene object rule on one system of a scene object and keeps a stop from despawning it.</summary>
		/// <param name="networkSystem">One of the scene object's systems.</param>
		/// <param name="networkObject">The scene object.</param>
		public static void Attach(NetworkSystem networkSystem, NetworkSystemObject networkObject)
		{
			networkSystem.DespawnOnInterestStopEnabled = false;
			networkSystem.RegisterInterestCondition(InterestBroadphase.Wrap(new SceneObjectInterestCondition(networkObject)));
		}
	}

	/// <summary>
	/// Keeps a scene-placed object started for a player only while the player's character is within the reach of
	/// <see cref="SceneObjectInterest"/>; see there for the rules.
	/// </summary>
	/// <remarks>One instance per system, as Nucleus expects of a condition that remembers anything about its system.</remarks>
	public sealed class SceneObjectInterestCondition : IBroadphaseRule
	{
		private readonly NetworkSystemObject networkObject;

		/// <summary>The object's position, read once: scene objects stay where they were placed.</summary>
		private Vector3 position;
		private bool hasPosition;

		/// <summary>Creates the rule for one scene object.</summary>
		/// <param name="networkObject">The scene object.</param>
		public SceneObjectInterestCondition(NetworkSystemObject networkObject)
		{
			this.networkObject = networkObject;
		}

		/// <inheritdoc/>
		public InterestEffect Effects => InterestEffect.Start;

		/// <inheritdoc/>
		/// <remarks>
		/// Everyone in the object's own scene copy is asked about, and nobody else: within a copy the object is only ever
		/// stopped, so it must never be skipped there, and the scene gate keeps it from every other copy.
		/// </remarks>
		public float BroadphaseCutoff => InterestBroadphase.SceneCutoff;

		/// <inheritdoc/>
		public bool PrepareBroadphase(NetworkSystem networkSystem, NetworkSystemObject networkSystemObject) => true;

		/// <inheritdoc/>
		public InterestResult Evaluate(NetworkSystem networkSystem, Connection connection)
		{
			if (networkSystem == null || connection == null)
			{
				return InterestResult.None;
			}
			if (!hasPosition)
			{
				if (networkObject == null)
				{
					return InterestResult.None;
				}
				position = networkObject.transform.position;
				hasPosition = true;
			}
			if (!ClassifiedDistanceInterestCondition.TryGetViewerPosition(networkSystem.CoreManager, connection, out Vector3 viewerPosition))
			{
				return InterestResult.None;
			}
			bool isStreamed = networkSystem.GetInterestMembership(connection) == InterestMembership.Streamed;
			return InterestResult.Start(SceneObjectInterest.IsStarted(SceneObjectInterest.CellDistance(viewerPosition, position), isStreamed));
		}
	}
}
