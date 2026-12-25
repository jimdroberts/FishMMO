using Nucleus.Connections;
using FishMMO.Auth.Implementation;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Unity/Nucleus concrete token account manager for <see cref="Connection"/>.
	/// All logic lives in <see cref="TokenAccountManager{TConnection}"/> in FishMMO-Auth.
	/// </summary>
	public class TokenAccountManager : TokenAccountManager<Connection>
	{
		/// <summary>
		/// Initializes the token account manager using <see cref="Nucleus.Connections.Connection.Id"/>
		/// as the connection identifier delegate.
		/// </summary>
		public TokenAccountManager()
			: base(conn => conn?.Key().ToString() ?? "0") { }
	}
}