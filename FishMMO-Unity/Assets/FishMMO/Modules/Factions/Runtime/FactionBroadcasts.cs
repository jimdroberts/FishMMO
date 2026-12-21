using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// One group's number as the component carries it (<see cref="FactionControllerOwnerComponent.GroupStandings"/>,
	/// <see cref="FactionControllerObserverComponent.GroupSteps"/>), handed to <see cref="FactionController.ApplyGroupUpdates"/>.
	/// </summary>
	public struct FactionGroupUpdate
	{
		/// <summary>The group's place in <see cref="FactionRelations.Groups"/>.</summary>
		public byte Place;
		/// <summary>The exact number for the owner; whole steps (<see cref="FactionGroupStanding.Step"/>) for anyone else.</summary>
		public short Value;
	}

	/// <summary>
	/// Client-to-server: the owner asks to turn their aggression on or off. On, they may harm neutral and allied targets
	/// (and anyone may harm them); off, only enemies. The server decides, and the answer is the controller's component
	/// (<see cref="FactionControllerComponent.AggressionEnabled"/>), never this message echoed back.
	/// </summary>
	[NetworkType]
	public struct FactionAggressionBroadcast : IMessage
	{
		/// <summary>The state asked for.</summary>
		public bool Enabled;
	}
}
