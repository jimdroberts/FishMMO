using System.Collections.Generic;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Managers.Core;
using Nucleus.Systems;

namespace FishMMO.Shared
{
	/// <summary>
	/// Finds networked objects by their system Id, and a connection's own object.
	/// </summary>
	public static class NetworkObjects
	{
		/// <summary>
		/// The object whose system has <paramref name="id"/> on this peer (server or client), from the CoreManager at work.
		/// False for <see cref="NetworkSystem.UnsetId"/>, an Id no started system holds, or a system no object carries.
		/// </summary>
		/// <remarks>
		/// For clients. A server may have several CoreManagers, each numbering its systems from 1 (<see cref="NetworkLanes"/>):
		/// it names the one the Id came from. Without a name the calling thread's lane answers.
		/// </remarks>
		public static bool TryGetSpawned(uint id, out NetworkSystemObject networkObject) => TryGetSpawned(NetworkLanes.CurrentManager(NucleusUnity.CoreManager), id, out networkObject);

		/// <summary>
		/// The object whose system has <paramref name="id"/> on <paramref name="coreManager"/>'s peer. False for
		/// <see cref="NetworkSystem.UnsetId"/>, an Id no started system holds, or a system no object carries.
		/// </summary>
		public static bool TryGetSpawned(CoreManager coreManager, uint id, out NetworkSystemObject networkObject)
		{
			networkObject = null;
			if (coreManager == null ||
				!coreManager.SystemManager.TryGetSystemReference(id, out NetworkSystem networkSystem) ||
				networkSystem == null)
			{
				return false;
			}
			return NetworkSystemObject.TryGetLinkedObject(networkSystem, out networkObject);
		}

		/// <summary>
		/// The object of a system <paramref name="connection"/> controls, or null when it controls none. Only player characters
		/// are client controlled, and every system a character holds is on its one object, so this is the connection's character.
		/// </summary>
		/// <remarks>Answered on the server, from the connection's own CoreManager.</remarks>
		public static NetworkSystemObject FirstObject(this Connection connection)
		{
			CoreManager coreManager = connection?.CoreManager;
			if (coreManager == null ||
				!coreManager.InterestManager.TryGetControlledSystems(connection, out IReadOnlyCollection<NetworkSystem> controlledSystems))
			{
				return null;
			}
			foreach (NetworkSystem networkSystem in controlledSystems)
			{
				if (NetworkSystemObject.TryGetLinkedObject(networkSystem, out NetworkSystemObject networkObject))
				{
					return networkObject;
				}
			}
			return null;
		}
	}
}
