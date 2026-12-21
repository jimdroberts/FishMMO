using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server → one game master's client: draw (or stop drawing) the baked per-bone hitboxes over every humanoid in view.
	/// Sent only in answer to <c>/gm hitboxes</c>, which the server's access gate checks.
	/// </summary>
	/// <remarks>
	/// <see cref="PerBoneHits"/> carries the server's own switch, so the view can say whether what it draws is what hits
	/// are decided by on this server, or only what they would be.
	/// </remarks>
	[NetworkType]
	public struct HitboxDebugBroadcast : IMessage
	{
		/// <summary>True to draw the hitboxes, false to stop.</summary>
		public bool Show;

		/// <summary>Whether this server decides hits by them (<see cref="HitboxQuery.PerBoneHits"/>).</summary>
		public bool PerBoneHits;
	}
}
