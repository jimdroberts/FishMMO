using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Core;
using FishMMO.Logging;
using Nucleus.Connections;
using Nucleus.Integrations.Unity.Interest;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Managers.Interest;
using Nucleus.Managers.NetworkLoop;
using Nucleus.Managers.Systems;
using Nucleus.Systems;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Interest for network objects placed in a world scene (doors, housing plots, dungeon entrances, regions): each one
	/// replicates to a player only while that player's character is near it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why scene objects need their own rule.</b> Prefabs author theirs on a <see cref="NetworkInterestObject"/>. Objects
	/// placed in a scene carry none, so without this every player in a scene copy is served every door, plot and entrance in
	/// it at any distance. <see cref="Install"/> gives each scene object without its own rules a
	/// <see cref="SceneObjectInterestCondition"/> in the tick it starts on the server, before that tick's interest pass.
	/// </para>
	/// <para>
	/// <b>Taken away, but left standing.</b> A scene can hold more doors than players, and an object a player still holds is
	/// asked about on every look, however far away it is. So a far object is taken from the player altogether
	/// (<see cref="InterestEffect.Spawn"/>), and the broadphase then skips the pair until the player is near again. The object
	/// exists once in the client's own copy of the scene, so the client must leave it standing as it was last seen for the
	/// server to spawn it again: our copy of the engine's Unity side does (<see cref="IsCullingSafe"/>).
	/// </para>
	/// <para>
	/// <b>With an engine that destroys it instead</b>, the object is only ever stopped (<see cref="InterestEffect.Start"/>),
	/// which keeps it standing on any engine: the same result for the player, at the cost of asking about every pair.
	/// </para>
	/// <para>
	/// <b>The reach.</b> An object starts for a player within <see cref="StartMetres"/> of it along the ground, and stays until
	/// the player is more than <see cref="StayMetres"/> away, so walking along the edge does not start and stop it over and
	/// over. Server-side parking of scene objects counts in cells of <see cref="CellSize"/> metres and wakes them within two
	/// (<see cref="WithinReachCells"/>), which covers every object in reach: one is always awake on the server before it starts
	/// for anyone, and never parks while it is started.
	/// </para>
	/// <para>
	/// A player whose character has not spawned yet cannot be measured, and the rule abstains for them: an arriving player is
	/// served the scene's objects as they stand, and the far ones go once the character is in the world.
	/// </para>
	/// </remarks>
	public static class SceneObjectInterest
	{
		/// <summary>An object starts for a player this close to it, along the ground.</summary>
		public const float StartMetres = 225f;

		/// <summary>An object stays started for a player this close to it, and goes beyond.</summary>
		public const float StayMetres = 250f;

		/// <summary>Cell size of the parking grid in metres: half the scene server's grid accuracy of 250, rounded up.</summary>
		public const int CellSize = 125;

		/// <summary>No object within <see cref="StayMetres"/> of a player is more than this many cells from them.</summary>
		public const int WithinReachCells = 2;

		/// <summary>
		/// True while the engine's Unity side leaves a scene object standing on a client it is taken from. Looked up by name:
		/// it is an edit of ours, and the game must build and run with an engine that does not have it.
		/// </summary>
		public static bool IsCullingSafe { get; } = FindCullingSafe();

		private static bool FindCullingSafe()
		{
			Type spawnHandler = typeof(NetworkSystemObject).Assembly.GetType("Nucleus.Integrations.Unity.Managers.Systems.UnitySystemSpawnHandler");
			return spawnHandler?.GetField("AreCulledSceneObjectsKept", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is true;
		}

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

		/// <summary>Whether an object is started for a player at a position, by the distance along the ground.</summary>
		/// <param name="viewer">Where the player's character is.</param>
		/// <param name="placed">Where the object is.</param>
		/// <param name="isStreamed">True while the object is already started for the player.</param>
		/// <returns>True to start it, or keep it started, for the player.</returns>
		public static bool IsStarted(Vector3 viewer, Vector3 placed, bool isStreamed)
		{
			float dx = viewer.x - placed.x;
			float dz = viewer.z - placed.z;
			float reach = isStreamed ? StayMetres : StartMetres;
			return dx * dx + dz * dz <= reach * reach;
		}

		/// <summary>Systems that started since the last interest pass, whose objects were not linked to them yet.</summary>
		private static readonly List<NetworkSystem> started = new List<NetworkSystem>();

		/// <summary>The scene copies whose objects were given the rule, so each is reported once.</summary>
		private static readonly HashSet<uint> reportedScenes = new HashSet<uint>(KeyComparers.UInt);

		private static readonly BeforeInterestPass beforeInterestPass = new BeforeInterestPass();

		/// <summary>How many systems of scene objects were given the rule since it was installed.</summary>
		public static int AttachedCount { get; private set; }

		/// <summary>Gives the scene objects that started this tick their rule before the engine decides who sees what.</summary>
		private sealed class BeforeInterestPass : INetworkLoopStepCallback
		{
			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlySerialize;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => AttachStarted();
		}

		/// <summary>Starts a new play session with nothing waiting.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetState()
		{
			started.Clear();
			reportedScenes.Clear();
			AttachedCount = 0;
		}

		/// <summary>Gives every scene object that starts on <paramref name="networkManager"/>'s server the scene object rule.</summary>
		/// <param name="networkManager">The scene server.</param>
		/// <remarks>Safe to call more than once; pair it with <see cref="Uninstall"/>.</remarks>
		public static void Install(CoreManager networkManager)
		{
			Uninstall(networkManager);
			SystemManager systemManager = networkManager?.SystemManager;
			if (systemManager == null)
			{
				return;
			}
			foreach (CoreManager coreManager in NetworkLanes.Managers(networkManager))
			{
				coreManager.SystemManager.SystemStarted += OnSystemStarted;
			}
			NetworkLanes.Register(networkManager.NetworkLoopManager, beforeInterestPass);
			_ = Log.Info("SceneObjectInterest", IsCullingSafe
				? $"Objects placed in a scene are taken from players more than {StayMetres:0} m away."
				: $"Objects placed in a scene pause for players more than {StayMetres:0} m away; this engine would destroy them if they were taken away.");
		}

		/// <summary>Stops giving scene objects the rule. Objects already given it keep it until they stop.</summary>
		/// <param name="networkManager">The scene server.</param>
		public static void Uninstall(CoreManager networkManager)
		{
			SystemManager systemManager = networkManager?.SystemManager;
			if (systemManager != null)
			{
				foreach (CoreManager coreManager in NetworkLanes.Managers(networkManager))
				{
					coreManager.SystemManager.SystemStarted -= OnSystemStarted;
				}
				NetworkLanes.Unregister(networkManager.NetworkLoopManager, beforeInterestPass);
			}
			ResetState();
		}

		/// <summary>
		/// A system started. The engine's Unity side starts a server's system before it links it to its object, so whose
		/// system it is cannot be told yet: it waits for <see cref="AttachStarted"/>.
		/// </summary>
		/// <param name="networkSystem">The system that started.</param>
		private static void OnSystemStarted(NetworkSystem networkSystem)
		{
			if (networkSystem != null && networkSystem.IsServerStarted)
			{
				started.Add(networkSystem);
			}
		}

		/// <summary>Gives the rule to every scene object without rules of its own that started since the last call.</summary>
		internal static void AttachStarted()
		{
			if (started.Count == 0)
			{
				return;
			}
			for (int i = 0; i < started.Count; ++i)
			{
				NetworkSystem networkSystem = started[i];
				// Stopped again already, or stopped and rented anew, which put it in the list a second time.
				if (!networkSystem.IsServerStarted || started.IndexOf(networkSystem, i + 1) >= 0 ||
					!NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject) ||
					!networkObject.IsSceneObject ||
					networkObject.TryGetComponent(out NetworkInterestObject _))
				{
					continue;
				}
				Attach(networkSystem, networkObject);
				++AttachedCount;
				if (reportedScenes.Add(NetworkLanes.KeyFor(Math.Max(0, NetworkLanes.IndexOf(networkSystem.CoreManager)), networkSystem.SceneHandle)))
				{
					_ = Log.Info("SceneObjectInterest", $"The objects placed in '{networkObject.gameObject.scene.name}' ({networkSystem.SceneHandle}) replicate only to players near them.");
				}
			}
			started.Clear();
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
		/// <summary>The object's position, read once: scene objects stay where they were placed.</summary>
		private readonly Vector3 position;
		private readonly bool hasPosition;

		/// <summary>Who the object was last kept started for.</summary>
		private ShownTo shownTo;

		/// <summary>Creates the rule for one scene object.</summary>
		/// <param name="networkObject">The scene object.</param>
		public SceneObjectInterestCondition(NetworkSystemObject networkObject)
		{
			hasPosition = networkObject != null;
			position = hasPosition ? networkObject.transform.position : default;
		}

		/// <inheritdoc/>
		public InterestEffect Effects => SceneObjectInterest.IsCullingSafe ? InterestEffect.Spawn : InterestEffect.Start;

		/// <inheritdoc/>
		/// <remarks>
		/// Nobody farther off than an object can be held is asked about. Where it can only be stopped it is held at any distance,
		/// so everyone in its own scene copy is asked about and nobody else.
		/// </remarks>
		public float BroadphaseCutoff => SceneObjectInterest.IsCullingSafe
			? SceneObjectInterest.StayMetres + InterestBroadphase.CutoffMargin
			: InterestBroadphase.SceneCutoff;

		/// <inheritdoc/>
		public bool PrepareBroadphase(NetworkSystem networkSystem, NetworkSystemObject networkSystemObject, out Vector3 standsAt)
		{
			standsAt = position;
			return hasPosition;
		}

		/// <inheritdoc/>
		public InterestResult Evaluate(NetworkSystem networkSystem, Connection connection)
		{
			if (networkSystem is null || connection is null || !hasPosition)
			{
				return InterestResult.None;
			}
			CoreManager coreManager = networkSystem.CoreManager;
			ref InterestViewers.Viewer viewer = ref InterestViewers.Of(coreManager, connection, coreManager.NetworkLoopManager.Tick);
			if (!viewer.Found)
			{
				return InterestResult.None;
			}
			int slot = InterestViewers.SlotOf(connection);
			bool wasStarted = shownTo[slot];
			bool isStarted = SceneObjectInterest.IsStarted(viewer.Position, position, wasStarted);
			if (isStarted != wasStarted)
			{
				shownTo.Set(slot, isStarted);
			}
			return SceneObjectInterest.IsCullingSafe ? InterestResult.Spawn(isStarted) : InterestResult.Start(isStarted);
		}
	}
}
