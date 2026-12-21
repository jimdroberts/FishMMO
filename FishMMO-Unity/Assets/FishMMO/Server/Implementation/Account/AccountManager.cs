using Nucleus.Connections;
using FishMMO.Auth.Implementation;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Unity/Nucleus concrete account manager for <see cref="Connection"/>.
	/// All logic lives in <see cref="AccountManager{TConnection}"/> in FishMMO-Auth.
	/// </summary>
	public class AccountManager : AccountManager<Connection>
	{
	}
}