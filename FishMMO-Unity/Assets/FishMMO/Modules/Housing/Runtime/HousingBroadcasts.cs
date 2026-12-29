using System.Collections.Generic;
using UnityEngine;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Why a housing request was refused.
	/// </summary>
	/// <remarks>
	/// Sent back rather than letting a refusal be silence. Housing refuses things for reasons the
	/// player cannot see — somebody claimed the plot on another channel a second ago, the owner
	/// revoked a key, the land is mid-reclamation — and a request that produces no answer at all is
	/// indistinguishable from one that was dropped. The client would have nothing to show and
	/// nothing to retry against.
	///
	/// <para>Values are explicit because they cross the wire; renumbering would change what an
	/// already-built client displays.</para>
	/// </remarks>
	public enum HousingResult : byte
	{
		/// <summary>The request was accepted.</summary>
		Success = 0,

		/// <summary>Housing is switched off on this server.</summary>
		Disabled = 1,

		/// <summary>The plot named does not exist, or has not been resolved yet.</summary>
		UnknownPlot = 2,

		/// <summary>The requester does not own the plot.</summary>
		NotTheOwner = 3,

		/// <summary>The requester lacks the permission the request needs.</summary>
		NotPermitted = 4,

		/// <summary>The plot is not in a state where this makes sense.</summary>
		WrongState = 5,

		/// <summary>The requester cannot pay.</summary>
		CannotAfford = 6,

		/// <summary>Somebody else got there first.</summary>
		AlreadyClaimed = 7,

		/// <summary>The requester already owns land, and may only own one plot.</summary>
		AlreadyOwnsLand = 8,

		/// <summary>The placement would not fit.</summary>
		DoesNotFit = 9,

		/// <summary>The vault entry named is not there.</summary>
		NothingStored = 10,

		/// <summary>Something failed on the server. Nothing was changed.</summary>
		Failed = 11,

		/// <summary>The price changed since the panel showed it. Nothing was bought.</summary>
		PriceChanged = 12,

		/// <summary>The requester is too far from the plot's deed post.</summary>
		TooFar = 13,

		/// <summary>No character of that name lives on this world.</summary>
		NoSuchCharacter = 14,

		/// <summary>There is no room in the bank or the bags for it.</summary>
		NoRoom = 15,

		/// <summary>This cannot be taken out of the vault (yet): it has no item form.</summary>
		NotRetrievable = 16,

		/// <summary>The gate that brought the player to this plot has closed.</summary>
		GateClosed = 17,

		/// <summary>Another structure already stands there.</summary>
		SpaceTaken = 18,

		/// <summary>The ground there is too uneven to build on.</summary>
		GroundNotLevel = 19,

		/// <summary>The request made no sense: a position that is not a number, a turn nobody can pick.</summary>
		BadRequest = 20,

		/// <summary>The plot already holds as many structures as it may (<see cref="PlotBuildRules.MaxStructuresPerPlot"/>).</summary>
		PlotFull = 21,

		/// <summary>The request came too soon after the last one of its kind. Nothing was done.</summary>
		TooFast = 22,

		/// <summary>The requester's character can do nothing right now: it is dead, loading or travelling.</summary>
		CannotAct = 23,

		/// <summary>The structure would stand on the plot's deed post.</summary>
		BlocksPost = 24,

		/// <summary>Somebody else is building on the plot.</summary>
		SomeoneBuilding = 25,

		/// <summary>The requester has no build session on the plot: none was opened, or it has closed.</summary>
		NotBuilding = 26,

		/// <summary>The requester carries no kit of that structure.</summary>
		NoKit = 27,

		/// <summary>No such structure stands on the plot.</summary>
		NoSuchStructure = 28,
	}

	/// <summary>
	/// Which request a <see cref="HousingResultBroadcast"/> answers, for the windows that must tell them apart.
	/// </summary>
	/// <remarks>
	/// The plot window reads the plot again after any answer, and the build window acts on the answers to its own requests
	/// alone. Without this a refused placement would also bring the plot window back over the build window.
	/// </remarks>
	public enum HousingRequest : byte
	{
		/// <summary>Any request the build window does not make.</summary>
		Other = 0,

		/// <summary><see cref="HousingBeginBuildingBroadcast"/>.</summary>
		BeginBuilding = 1,

		/// <summary><see cref="HousingEndBuildingBroadcast"/>.</summary>
		EndBuilding = 2,

		/// <summary><see cref="HousingPlaceStructureBroadcast"/>.</summary>
		PlaceStructure = 3,

		/// <summary><see cref="HousingRemoveStructureBroadcast"/>.</summary>
		RemoveStructure = 4,
	}

	/// <summary>
	/// The server's answer to a housing request.
	/// </summary>
	/// <remarks>
	/// One reply type for every request rather than one per operation. The client needs to know
	/// which plot and whether it worked; giving each operation its own shape would be several
	/// near-identical structs and several near-identical handlers.
	/// </remarks>
	[NetworkType]
	public struct HousingResultBroadcast : IMessage
	{
		/// <summary>The plot the request was about, or zero when it was about a vault entry.</summary>
		public long PlotID;

		/// <summary>How it went.</summary>
		public HousingResult Result;

		/// <summary>Which request this answers.</summary>
		public HousingRequest Request;
	}

	/// <summary>
	/// Asks to open a build session on a plot the sender owns, or may place or remove things on.
	/// </summary>
	/// <remarks>
	/// The plot is named by its database identity rather than by a network object. A foundation is a
	/// scene object, and scene object identifiers are handed out fresh on every load and never
	/// persisted — so one would name a different foundation after a restart.
	/// </remarks>
	[NetworkType]
	public struct HousingBeginBuildingBroadcast : IMessage
	{
		/// <summary>The plot to open.</summary>
		public long PlotID;
	}

	/// <summary>
	/// Asks to close a build session.
	/// </summary>
	[NetworkType]
	public struct HousingEndBuildingBroadcast : IMessage
	{
		/// <summary>The plot to close.</summary>
		public long PlotID;
	}

	/// <summary>
	/// Declares a house finished, moving the plot to occupied.
	/// </summary>
	[NetworkType]
	public struct HousingFinishBuildingBroadcast : IMessage
	{
		/// <summary>The plot being finished.</summary>
		public long PlotID;
	}

	/// <summary>
	/// Turns a finished house back into a building site, so its owner can go on building.
	/// </summary>
	/// <remarks>
	/// Not <see cref="HousingBeginBuildingBroadcast"/>: that opens an editing session, which lasts as
	/// long as somebody stands there with the editor open. This changes the plot's stored state, and
	/// holds until the owner finishes again.
	/// </remarks>
	[NetworkType]
	public struct HousingReopenBuildingBroadcast : IMessage
	{
		/// <summary>The plot being built on again.</summary>
		public long PlotID;
	}

	/// <summary>
	/// Asks to place a structure on a plot.
	/// </summary>
	/// <remarks>
	/// Names a template by identifier and nothing else. The client never says which prefab to spawn,
	/// only which of the pieces the server offers it wants — so a forged request can only ever ask
	/// for something that already exists in shipped content. Everything here is a wish: the server
	/// measures the ground itself, and works out the height and the exact turn from its own rules
	/// (<see cref="PlotBuildRules"/>).
	/// </remarks>
	[NetworkType]
	public struct HousingPlaceStructureBroadcast : IMessage
	{
		/// <summary>The plot being built on.</summary>
		public long PlotID;

		/// <summary>Which structure to place.</summary>
		public int TemplateID;

		/// <summary>Where to put it, relative to the plot's origin.</summary>
		/// <remarks>
		/// Plot-relative rather than world-space, so moving a foundation in the editor carries the
		/// house with it instead of leaving it standing in a field. The height is ignored: a structure
		/// stands on the ground the server finds under it.
		/// </remarks>
		public Vector3 LocalPosition;

		/// <summary>Which way it faces, in degrees about the vertical axis (<see cref="PlotBuildRules.TurnStep"/>).</summary>
		public float Yaw;

		/// <summary>
		/// The price the window showed; refused with <see cref="HousingResult.PriceChanged"/> when it is not the
		/// structure's. Ignored for a kit.
		/// </summary>
		public long QuotedPrice;

		/// <summary>True to use a kit from the bags instead of paying (<see cref="PlotStructureTemplate.Kit"/>).</summary>
		public bool UseKit;
	}

	/// <summary>
	/// One structure standing on a plot, as everybody near it sees it (<see cref="PlotFoundationComponent.Structures"/>).
	/// </summary>
	[NetworkType]
	public struct HousingPlacedStructure
	{
		/// <summary>The structure's row, named when removing it.</summary>
		public long StructureID;

		/// <summary>Which structure it is.</summary>
		public int TemplateID;

		/// <summary>Where it stands, relative to the plot's origin.</summary>
		public Vector3 LocalPosition;

		/// <summary>Which way it faces, in degrees about the vertical axis.</summary>
		public float Yaw;
	}

	/// <summary>
	/// Asks to take a structure back off a plot. It goes to the plot owner's house vault, whoever asks.
	/// </summary>
	[NetworkType]
	public struct HousingRemoveStructureBroadcast : IMessage
	{
		/// <summary>The plot being changed.</summary>
		public long PlotID;

		/// <summary>Which structure to remove.</summary>
		public long StructureID;
	}

	/// <summary>
	/// Asks to give somebody access to a plot, or to change what they hold.
	/// </summary>
	[NetworkType]
	public struct HousingGrantAccessBroadcast : IMessage
	{
		/// <summary>The plot being shared.</summary>
		public long PlotID;

		/// <summary>Who is being let in, or zero to name them by <see cref="CharacterName"/>.</summary>
		public long CharacterID;

		/// <summary>
		/// Who is being let in, by name, when <see cref="CharacterID"/> is zero: the guest list window
		/// knows names, not IDs. Resolved on the server against characters of the sender's own world.
		/// </summary>
		public string CharacterName;

		/// <summary>
		/// What they may do, as a <see cref="PlotPermission"/> bitmask.
		/// </summary>
		/// <remarks>
		/// Clamped server-side to what the sender holds themselves, so this number is a request
		/// rather than an instruction. A client asking for more than its sender can give gets the
		/// intersection, not a refusal — the sender may simply have ticked a box they do not have.
		/// </remarks>
		public int Permissions;
	}

	/// <summary>
	/// Asks to take somebody's access away.
	/// </summary>
	[NetworkType]
	public struct HousingRevokeAccessBroadcast : IMessage
	{
		/// <summary>The plot being closed.</summary>
		public long PlotID;

		/// <summary>Who is being shut out.</summary>
		public long CharacterID;
	}

	/// <summary>
	/// One person on a plot's guest list (<see cref="HousingControllerComponent.AccessListEntries"/>).
	/// </summary>
	[NetworkType]
	public struct HousingAccessEntry
	{
		/// <summary>The character granted access.</summary>
		public long CharacterID;

		/// <summary>Their name, or empty when it could not be read (a deleted character).</summary>
		public string Name;

		/// <summary>What they hold, as a <see cref="PlotPermission"/> bitmask.</summary>
		public int Permissions;
	}

	/// <summary>
	/// Asks for a plot's guest list. Answered only to somebody who may let people in, in their
	/// <see cref="HousingController"/> (<see cref="HousingControllerComponent.AccessListEntries"/>).
	/// </summary>
	[NetworkType]
	public struct HousingAccessListRequestBroadcast : IMessage
	{
		/// <summary>The plot whose list is wanted.</summary>
		public long PlotID;
	}

	/// <summary>
	/// Asks for the sender's house vault, with today's fee against each entry. Answered in their
	/// <see cref="HousingController"/> (<see cref="HousingControllerComponent.VaultEntries"/>).
	/// </summary>
	[NetworkType]
	public struct HousingVaultRequestBroadcast : IMessage
	{
	}

	/// <summary>
	/// One stack held in a house vault (<see cref="HousingControllerComponent.VaultEntries"/>).
	/// </summary>
	[NetworkType]
	public struct HousingVaultEntry
	{
		/// <summary>The vault row, named when retrieving or forfeiting it.</summary>
		public long VaultID;

		/// <summary>Which structure is stored.</summary>
		public int TemplateID;

		/// <summary>How many are held.</summary>
		public int Amount;

		/// <summary>
		/// What retrieving it costs right now.
		/// </summary>
		/// <remarks>
		/// Computed by the server and sent, rather than left for the client to work out from a base
		/// fee and a rate. The client would have to reimplement the formula, and the moment the two
		/// drifted the player would be quoted one price and charged another.
		/// </remarks>
		public long Fee;
	}

	/// <summary>
	/// Asks to buy one stack back out of the vault.
	/// </summary>
	[NetworkType]
	public struct HousingVaultRetrieveBroadcast : IMessage
	{
		/// <summary>The entry to retrieve.</summary>
		public long VaultID;
	}

	/// <summary>
	/// Gives one stack up permanently, for nothing.
	/// </summary>
	[NetworkType]
	public struct HousingVaultForfeitBroadcast : IMessage
	{
		/// <summary>The entry to give up.</summary>
		public long VaultID;
	}

	/// <summary>
	/// How the player asking about a plot stands with it.
	/// </summary>
	public enum PlotRelation : byte
	{
		/// <summary>A passer-by.</summary>
		None = 0,

		/// <summary>The owner.</summary>
		Owner = 1,

		/// <summary>Somebody the owner has let in.</summary>
		Guest = 2,
	}

	/// <summary>
	/// Everything the plot panel shows about one plot, sent to the player who asked.
	/// </summary>
	/// <remarks>
	/// Sent in answer to walking up to a deed post (<see cref="OpenPlotPanelAction"/>) or to
	/// <see cref="HousingPlotInfoRequestBroadcast"/>. Rent dates are sent to the owner only: when
	/// somebody else's house falls due is nobody else's business.
	/// <para>A message, not state: it is the deed post's answer, which opens the panel each time (a second visit to an
	/// unchanged plot would change no state), and a description of one moment, read from the database for one asker, with
	/// its timers counted from the moment it was sent.</para>
	/// </remarks>
	[NetworkType]
	public struct HousingPlotInfoBroadcast : IMessage
	{
		/// <summary>The plot described.</summary>
		public long PlotID;

		/// <summary>Where the plot is in its lifecycle (<see cref="PlotState"/>).</summary>
		public byte State;

		/// <summary>What claiming it costs; the claim request must quote this.</summary>
		public long Price;

		/// <summary>Footprint width (X) in metres.</summary>
		public float Width;

		/// <summary>Footprint depth (Z) in metres.</summary>
		public float Depth;

		/// <summary>The owner's name, or empty for unowned land or a guild.</summary>
		public string OwnerName;

		/// <summary>How the asking player stands with this plot.</summary>
		public PlotRelation Relation;

		/// <summary>What the asking player may do here (<see cref="PlotPermission"/>).</summary>
		public int Permissions;

		/// <summary>The currency attribute prices are paid in, or 0 when none is set.</summary>
		public int CurrencyTemplateID;

		/// <summary>Rent per period; zero when the server charges none.</summary>
		public long RentPerPeriod;

		/// <summary>Length of a rent period in hours.</summary>
		public float RentPeriodHours;

		/// <summary>Grace after a missed payment before the land is taken back, in hours.</summary>
		public float RentGraceHours;

		/// <summary>Seconds until rent falls due; owner only, negative when overdue, 0 when none.</summary>
		public double RentDueInSeconds;

		/// <summary>Seconds since the first missed payment; owner only, 0 when paid up.</summary>
		public double UnpaidForSeconds;

		/// <summary>True when the asking player already owns land somewhere (one house each).</summary>
		public bool OwnsLand;

		/// <summary>How many periods the owner may pay ahead right now (<see cref="PlotRentPrepay"/>); 0 for anyone else.</summary>
		public int PrepayPeriodsAllowed;

		/// <summary>
		/// Seconds the player may still go back through the gate that brought it to this plot; 0 for a player no gate brought here.
		/// </summary>
		public float GateReturnSeconds;
	}

	/// <summary>A traveller at a deed post: take me back through the gate that brought me here.</summary>
	[NetworkType]
	public struct HousingGateReturnBroadcast : IMessage
	{
		/// <summary>The plot.</summary>
		public long PlotID;
	}

	/// <summary>
	/// The owner pays rent ahead, at the amount the panel quoted.
	/// </summary>
	[NetworkType]
	public struct HousingPrepayRentBroadcast : IMessage
	{
		/// <summary>The plot.</summary>
		public long PlotID;

		/// <summary>How many periods to pay.</summary>
		public int Periods;

		/// <summary>What the panel said it would cost; refused with <see cref="HousingResult.PriceChanged"/> if not.</summary>
		public long QuotedAmount;
	}

	/// <summary>
	/// Asks the server to describe a plot again, after an action changed it.
	/// </summary>
	[NetworkType]
	public struct HousingPlotInfoRequestBroadcast : IMessage
	{
		/// <summary>The plot to describe.</summary>
		public long PlotID;
	}

	/// <summary>
	/// Asks to buy a plot at the price the panel showed.
	/// </summary>
	/// <remarks>
	/// The quoted price is checked against the plot's own before anything is charged, so a price
	/// changed under an open panel is refused (<see cref="HousingResult.PriceChanged"/>) rather than
	/// charged.
	/// </remarks>
	[NetworkType]
	public struct HousingClaimBroadcast : IMessage
	{
		/// <summary>The plot to buy.</summary>
		public long PlotID;

		/// <summary>The price the player agreed to.</summary>
		public long QuotedPrice;
	}

	/// <summary>
	/// The owner gives their land up. Whatever stands on it goes to their vault.
	/// </summary>
	[NetworkType]
	public struct HousingReleaseBroadcast : IMessage
	{
		/// <summary>The plot to give up.</summary>
		public long PlotID;
	}

	/// <summary>One plot for sale, as the map marks it.</summary>
	[NetworkType]
	public struct HousingPlotForSale
	{
		/// <summary>The deed post's position.</summary>
		public Vector3 Position;

		/// <summary>What claiming it costs.</summary>
		public long Price;
	}

	/// <summary>
	/// Asks for the plots for sale in the sender's scene (the "Plot for sale" map markers). Sent by the client each
	/// time its character starts in a scene.
	/// </summary>
	[NetworkType]
	public struct HousingPlotsForSaleRequestBroadcast : IMessage
	{
	}

	/// <summary>
	/// The unclaimed plots of a scene, for the map's "Plot for sale" markers. The answer to a request, and pushed again to
	/// everybody in the scene whenever one of its plots is claimed or released. The whole list each time: a scene holds tens.
	/// </summary>
	/// <remarks>
	/// A message, not state: the list is the scene's, and housing has no scene-wide network object to carry it. A plot's own
	/// object reaches a client only near it, and the map wants every plot of the scene.
	/// </remarks>
	[NetworkType]
	public struct HousingPlotsForSaleBroadcast : IMessage
	{
		/// <summary>The scene the list is for; a client in another scene by the time it lands ignores it.</summary>
		public string SceneName;

		/// <summary>Every plot of the scene that may be claimed now.</summary>
		public List<HousingPlotForSale> Plots;
	}
}
