using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Server → one game master's client: draw (or stop drawing) debug spheres around their own character at the server's
	/// observer and parking distances. Sent only in answer to <c>/gm observer</c>, which the server's access gate checks.
	/// </summary>
	/// <remarks>
	/// The distances come from the server's own observer conditions and parking settings, so the spheres show what the
	/// server actually does, not what a client build happens to contain.
	/// </remarks>
	[NetworkType]
	public struct ObserverDebugBroadcast : IMessage
	{
		/// <summary>True to draw the spheres, false to remove them.</summary>
		public bool Show;

		/// <summary>Each sphere's radius, in metres.</summary>
		public float[] Radii;

		/// <summary>Each sphere's colour, as packed RGBA (red in the highest byte).</summary>
		public uint[] Colors;
	}
}
