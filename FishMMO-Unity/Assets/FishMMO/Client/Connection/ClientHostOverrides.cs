using FishMMO.Shared;

namespace FishMMO.Client
{
	/// <summary>
	/// Hosts a client connects to in place of the ones baked into the build (<see cref="HostConfig"/>).
	/// </summary>
	/// <remarks>
	/// Set only by code, before the first connection: the load-test bot client points itself at a test stack with its
	/// <c>-loginHost</c> and <c>-apiHost</c> arguments. A player's client never sets them, so it always uses the build's
	/// hosts. Unset (null or empty) means the build's host.
	/// </remarks>
	public static class ClientHostOverrides
	{
		private static string gameHost;
		private static string apiHost;

		/// <summary>The game server host every hop connects to: the override, or the build's.</summary>
		public static string GameHost => string.IsNullOrWhiteSpace(gameHost) ? Constants.Configuration.GameHost : gameHost;

		/// <summary>The API host override (IPFetch, for the login server list and connection tokens), or null.</summary>
		public static string ApiHost => string.IsNullOrWhiteSpace(apiHost) ? null : apiHost;

		/// <summary>Points every hop at <paramref name="host"/>. Null or empty restores the build's host.</summary>
		public static void SetGameHost(string host)
		{
			gameHost = host;
		}

		/// <summary>Points the login server list and token fetch at <paramref name="host"/>. Null or empty restores the build's.</summary>
		public static void SetApiHost(string host)
		{
			apiHost = host;
		}

		/// <summary>Clears both overrides at the start of every play session (editor with domain reload off).</summary>
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStaticState()
		{
			gameHost = null;
			apiHost = null;
		}
	}
}
