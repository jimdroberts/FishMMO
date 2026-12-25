using FishMMO.Server.Core;
using Nucleus.Connections;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Remembers the data container last found for each type, until the registry it came from changes. Main thread only.
	/// </summary>
	internal static class KeptContainers
	{
		/// <summary>What <paramref name="registry"/> holds for <typeparamref name="T"/>; false when it holds nothing, or is null.</summary>
		internal static bool TryGet<T>(IServerComponentRegistry<INetworkManagerWrapper, Connection, IRuntimeDataContainer> registry,
			out T container) where T : class, IRuntimeDataContainer
		{
			if (registry == null)
			{
				container = null;
				return false;
			}
			int version = registry.Version;
			if (ReferenceEquals(Kept<T>.Registry, registry) && Kept<T>.Version == version)
			{
				container = Kept<T>.Container;
				return true;
			}
			if (!registry.TryGet(out container))
			{
				return false;
			}
			Kept<T>.Registry = registry;
			Kept<T>.Version = version;
			Kept<T>.Container = container;
			return true;
		}

		private static class Kept<T> where T : class
		{
			public static object Registry;
			public static int Version;
			public static T Container;
		}
	}
}
