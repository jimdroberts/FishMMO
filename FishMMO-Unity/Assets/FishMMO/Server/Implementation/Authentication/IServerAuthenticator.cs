using Nucleus.Connections;
using Nucleus.Managers.Core;
using FishMMO.Auth.Core;
using FishMMO.Server.Core;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Common interface for server authenticators (both SRP-based and token-based).
	/// Provides the Server reference and worker lifecycle methods needed by
	/// <see cref="NucleusNetworkWrapper.AttachLoginAuthenticator"/>.
	/// </summary>
	public interface IServerAuthenticator
	{
		/// <summary>
		/// The server instance providing access to AccountManager and other infrastructure.
		/// </summary>
		IServer<INetworkManagerWrapper, Connection, IServerBehaviour> Server { get; set; }

		/// <summary>
		/// Stores the network manager, registers the authentication message handlers and subscribes to
		/// connection events. Called once by the network wrapper, before the authenticator is set on the
		/// server manager.
		/// </summary>
		/// <param name="networkManager">The Nucleus CoreManager this authenticator serves.</param>
		void InitializeOnce(CoreManager networkManager);

		/// <summary>
		/// Initializes bounded channels and starts async workers for processing auth requests.
		/// Called after the Server reference is assigned and infrastructure is ready.
		/// </summary>
		void InitializeWorkers();

		/// <summary>
		/// Gracefully shuts down all async workers and disposes channel resources.
		/// </summary>
		void ShutdownWorkers();

		/// <summary>
		/// Creates the appropriate <see cref="IAccountManager{TConnection}"/> for this
		/// authenticator type. SRP authenticators return an <see cref="SrpAccountManager"/>,
		/// token authenticators return a <see cref="TokenAccountManager"/>.
		/// </summary>
		IAccountManager<Connection> CreateAccountManager();

		/// <summary>
		/// Returns true when all bounded channels are empty and no worker tasks
		/// are still running. Used by the server shutdown coroutine to poll for
		/// completion without blocking the main thread.
		/// </summary>
		bool AreWorkersDrained();
	}
}