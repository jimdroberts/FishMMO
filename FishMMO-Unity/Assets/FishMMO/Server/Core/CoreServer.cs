using System;
using FishMMO.Shared;
using FishMMO.Logging;

namespace FishMMO.Server.Core
{
	/// <summary>
	/// Core, engine-agnostic server logic: configuration and lifecycle event dispatching.
	/// </summary>
	public class CoreServer : ICoreServer
	{
		/// <summary>
		/// Gets the remote address of the server.
		/// </summary>
		public string RemoteAddress { get; private set; }

		/// <summary>
		/// Gets the local address of the server.
		/// </summary>
		public string Address { get; private set; }

		/// <summary>
		/// Gets the port number the server is listening on.
		/// </summary>
		public ushort Port { get; private set; }

		private readonly IServerConfiguration config;
		private readonly IServerEvents events;

		private ServerType serverType = ServerType.Invalid;

		/// <summary>
		/// Initializes a new instance of the <see cref="CoreServer"/> class.
		/// </summary>
		/// <param name="config">The server configuration provider.</param>
		/// <param name="events">The server events handler.</param>
		public CoreServer(IServerConfiguration config, IServerEvents events)
		{
			this.config = config ?? throw new ArgumentNullException(nameof(config));
			this.events = events ?? throw new ArgumentNullException(nameof(events));
		}

		/// <summary>
		/// Loads the configuration of a server type, for what must be known before <see cref="Initialize"/>. Loading it again changes nothing.
		/// </summary>
		/// <param name="serverTypeName">The name of the server type.</param>
		/// <returns>The type, or <see cref="ServerType.Invalid"/> when the name is not one, and nothing was loaded.</returns>
		public ServerType LoadConfiguration(string serverTypeName)
		{
			ServerType type = GetServerType(serverTypeName);
			if (type != ServerType.Invalid)
			{
				config.SaveDefaultsIfMissing(serverTypeName, type.ToString(), Constants.GetWorkingDirectory());
			}
			return type;
		}

		/// <summary>
		/// Initializes the core server with the specified remote address and server type name.
		/// </summary>
		/// <param name="remoteAddress">The remote address to use for initialization.</param>
		/// <param name="serverTypeName">The name of the server type.</param>
		/// <exception cref="InvalidOperationException">Thrown if the server type is invalid.</exception>
		public void Initialize(string remoteAddress, string serverTypeName)
		{
			RemoteAddress = remoteAddress;
			serverType = GetServerType(serverTypeName);

			if (serverType == ServerType.Invalid)
			{
				throw new InvalidOperationException($"Invalid server type: {serverTypeName}");
			}

			string workingDirectory = Constants.GetWorkingDirectory();
			Log.Debug("Server", $"Working directory: {workingDirectory}");

			config.SaveDefaultsIfMissing(serverTypeName, serverType.ToString(), workingDirectory);

			Address = config.GetString("Address", "127.0.0.1");
			Port = config.GetUShort("Port", 7777);

			RaiseLifecycleEvent();
		}

		/// <summary>
		/// Deinitializes the core server, releasing resources as needed.
		/// </summary>
		public void Deinitialize()
		{
		}

		/// <summary>
		/// Determines the <see cref="ServerType"/> based on the server type name string.
		/// </summary>
		/// <param name="serverTypeName">The name of the server type.</param>
		/// <returns>The corresponding <see cref="ServerType"/> enum value.</returns>
		internal static ServerType GetServerType(string serverTypeName)
		{
			string upper = serverTypeName.ToUpperInvariant();
			if (upper.StartsWith("LOGIN"))
			{
				return ServerType.Login;
			}
			if (upper.StartsWith("WORLD"))
			{
				return ServerType.World;
			}
			if (upper.StartsWith("SCENE"))
			{
				return ServerType.Scene;
			}
			return ServerType.Invalid;
		}

		/// <summary>
		/// Raises the appropriate server lifecycle event based on the current server type.
		/// </summary>
		private void RaiseLifecycleEvent()
		{
			switch (serverType)
			{
				case ServerType.Login:
					events.OnLoginServerInitialized?.Invoke();
					break;
				case ServerType.World:
					events.OnWorldServerInitialized?.Invoke();
					break;
				case ServerType.Scene:
					events.OnSceneServerInitialized?.Invoke();
					break;
			}
		}
	}
}