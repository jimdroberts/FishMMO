using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Core.World.SceneServer
{
	/// <summary>The tutorial system's main-thread queue.</summary>
	public interface ITutorialSystemMainThreadQueueData : IMainThreadQueueData
	{
	}
}

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>Main-thread queue for <see cref="TutorialSystem"/>'s database replies.</summary>
	public class TutorialSystemMainThreadQueueData : SystemMainThreadQueueData, ITutorialSystemMainThreadQueueData
	{
	}
}
