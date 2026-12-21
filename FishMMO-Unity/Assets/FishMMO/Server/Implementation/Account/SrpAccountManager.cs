using Nucleus.Connections;
using FishMMO.Auth.Implementation;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Unity/Nucleus concrete SRP account manager for <see cref="Connection"/>.
	/// All logic lives in <see cref="SrpAccountManager{TConnection}"/> in FishMMO-Auth.
	/// </summary>
	public class SrpAccountManager : SrpAccountManager<Connection>
	{
	}
}