using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// Holds the client's portal states (<see cref="PortalClientStates"/>), which the portals themselves read to choose how
	/// they look, for the length of a connection.
	/// </summary>
	/// <remarks>
	/// The states arrive as state, not messages: the portals open for the world with each scene's
	/// <see cref="PortalSceneState"/>, and those open for the local character alone with its <see cref="PortalController"/>.
	/// Each writes its layer into <see cref="PortalClientStates"/> itself. A portal's state is world state, and a
	/// <see cref="SceneTeleporter"/> portal has no network object of its own, so the states are kept by scene and index,
	/// outside any panel and any character; what is left here is forgetting them when the client stops.
	/// </remarks>
	public static class ClientPortalStateSystem
	{
		private static Client client;

		/// <summary>Notes the client, so <see cref="Destroy"/> forgets the states once.</summary>
		public static void Initialize(Client client)
		{
			if (client == null || ClientPortalStateSystem.client != null)
			{
				return;
			}

			ClientPortalStateSystem.client = client;
		}

		/// <summary>Forgets every reported state.</summary>
		public static void Destroy()
		{
			if (client == null)
			{
				return;
			}

			PortalClientStates.Clear();
			client = null;
		}
	}
}
