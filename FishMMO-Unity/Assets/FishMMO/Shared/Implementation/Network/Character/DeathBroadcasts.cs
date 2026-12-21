using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Sent server to client when a player dies. Triggers the death dialog UI.
	/// </summary>
	[NetworkType]
	public struct DeathBroadcast : IMessage
	{
	}

	/// <summary>
	/// Sent server to client when another player offers a resurrect.
	/// The client adds an "Accept Resurrect" button to the death dialog.
	/// </summary>
	[NetworkType]
	public struct ResurrectOfferBroadcast : IMessage
	{
		/// <summary>Character ID of the player offering the resurrect.</summary>
		public long ResurrectorID;
	}

	/// <summary>
	/// Sent client to server when the dead player accepts a resurrect.
	/// </summary>
	[NetworkType]
	public struct ResurrectAcceptBroadcast : IMessage
	{
		/// <summary>Character ID of the resurrector (must match the offer).</summary>
		public long ResurrectorID;
	}

	/// <summary>
	/// Sent client to server when the dead player chooses to respawn at their bind point.
	/// </summary>
	[NetworkType]
	public struct RespawnAtBindPointBroadcast : IMessage
	{
	}
}
