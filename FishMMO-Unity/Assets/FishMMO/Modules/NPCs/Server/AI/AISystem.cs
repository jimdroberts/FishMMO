using FishMMO.Server.Core;
using Nucleus.Managers.Core;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// The scene server's NPC brain system: runs one <see cref="AIBrainHost"/> for the process.
	/// </summary>
	/// <remarks>
	/// Every NPC the scene server spawns gets its <see cref="AIController"/> from here, with the
	/// archetype the <see cref="Catalogue"/> names for its prefab. Spawners and the pet system
	/// reach the host through <see cref="AIBrainHost.TryGet"/>.
	/// </remarks>
	[CreateAssetMenu(fileName = "AISystem", menuName = "FishMMO/Server/Scene Server/AI System", order = 1)]
	public class AISystem : ServerBehaviour
	{
		/// <summary>
		/// Which brain each NPC prefab runs.
		/// </summary>
		[Tooltip("Which brain each NPC prefab runs.")]
		public AIBrainCatalogue Catalogue;

		/// <summary>
		/// The running host, or null before initialisation.
		/// </summary>
		public AIBrainHost Host { get; private set; }

		/// <inheritdoc />
		public override ServerComponentInitializationStatus InitializeOnce()
		{
			if (Server == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServer;
			}

			CoreManager networkManager = Server.NetworkWrapper?.NetworkManager;
			if (networkManager == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServerManager;
			}

			if (Catalogue == null)
			{
				FishMMO.Logging.Log.Warning("AISystem", "No AI brain catalogue is assigned; NPCs will spawn without a brain unless a spawner names one.");
			}

			/* Which movement the NPCs run, for this process: the batched movement system unless the configuration falls back
			 * to the NavMeshAgent crowd (NpcNavWorld=0), which a live server can do without a rebuild. */
			if (Server.Configuration != null)
			{
				if (Server.Configuration.TryGetInt(NpcNavigation.UseNavWorldKey, out int useNavWorld))
				{
					NpcNavigation.UseNavWorld = useNavWorld != 0;
				}
				/* The path search budget: per second (spread over the ticks of each second, so a change of tick rate keeps
				 * it), or the older fixed per-tick key when no per-second budget is set. */
				if (Server.Configuration.TryGetInt(NpcNavigation.PathNodesPerSecondKey, out int nodesPerSecond) && nodesPerSecond > 0)
				{
					NpcNavigation.PathNodesPerSecond = nodesPerSecond;
					NpcNavigation.PathNodesPerTick = 0;
				}
				else if (Server.Configuration.TryGetInt(NpcNavigation.PathNodesPerTickKey, out int nodesPerTick) && nodesPerTick > 0)
				{
					NpcNavigation.PathNodesPerTick = nodesPerTick;
				}
				// The soft cap on full-rate brains (0 turns it off); past it the farthest Active brains run at the Nearby rate.
				if (Server.Configuration.TryGetInt(AIBrainHost.MaxActiveBrainsKey, out int maxActive))
				{
					AIBrainHost.MaxActiveBrains = maxActive;
				}
			}

			Host = new AIBrainHost(networkManager, Catalogue);
			Host.Start();

			return ServerComponentInitializationStatus.Initialized;
		}

		/// <inheritdoc />
		public override void OnDeinitialize()
		{
			Host?.Stop();
			Host = null;
			AggressionDispatcher.Clear();
		}
	}
}
