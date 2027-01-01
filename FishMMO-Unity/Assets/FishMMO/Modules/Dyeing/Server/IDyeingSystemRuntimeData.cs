namespace FishMMO.Server.Core.World.SceneServer
{
	/// <summary>The dyeing system's runtime state: its request guard.</summary>
	public interface IDyeingSystemRuntimeData : IRuntimeDataContainer
	{
		/// <summary>Debounces and serialises each connection's dye requests.</summary>
		IngressGuard IngressGuard { get; }
	}
}
