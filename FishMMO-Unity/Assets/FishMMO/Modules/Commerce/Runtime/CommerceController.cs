using System;
using System.Collections.Generic;
using Nucleus.Components;
using Nucleus.Connections;
using CommerceControllerComponentFlags = FishMMO.Shared.CommerceControllerComponent.CommerceControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// A player's commerce windows as the server keeps them: the inbox the last mailbox fetch read, the open trade, and the
	/// open corpse loot window (<see cref="CommerceControllerComponent"/>, which only the owner receives).
	/// </summary>
	/// <remarks>
	/// <para>
	/// This is the state <c>MailListBroadcast</c>, <c>TradeOpenedBroadcast</c>, <c>TradeStateBroadcast</c>,
	/// <c>CorpseLootBroadcast</c> and <c>CorpseLootCloseWindowBroadcast</c> carried. The server writes it through the Set,
	/// Open, Close and Clear methods below (the commerce and trade systems), each only while the part is started on the
	/// server. A client hears a change through <see cref="OnMailEntriesChanged"/>, <see cref="OnTradeStateChanged"/> and
	/// <see cref="OnCorpseLootChanged"/> and reads the values back here.
	/// </para>
	/// <para>
	/// Requests, replies and one-shot events stay messages (a refused trade change, a trade closing and why, a loot take
	/// that failed). A reply can arrive before the state it reports.
	/// </para>
	/// </remarks>
	public class CommerceController : CharacterPart<CommerceControllerComponent>
	{
		/// <summary>The component's mail members.</summary>
		private const ulong MailFlags = (ulong)CommerceControllerComponentFlags.MailEntries;

		/// <summary>The component's trade members.</summary>
		private const ulong TradeFlags = (ulong)(CommerceControllerComponentFlags.TradeSessionID |
			CommerceControllerComponentFlags.TradePartnerCharacterID |
			CommerceControllerComponentFlags.TradePartnerName |
			CommerceControllerComponentFlags.TradeMaxDistance |
			CommerceControllerComponentFlags.TradeVersion |
			CommerceControllerComponentFlags.TradeOwnOffer |
			CommerceControllerComponentFlags.TradeOwnCurrency |
			CommerceControllerComponentFlags.TradeOwnConfirmed |
			CommerceControllerComponentFlags.TradeOwnAccepted |
			CommerceControllerComponentFlags.TradePartnerOffer |
			CommerceControllerComponentFlags.TradePartnerCurrency |
			CommerceControllerComponentFlags.TradePartnerConfirmed |
			CommerceControllerComponentFlags.TradePartnerAccepted);

		/// <summary>The component's corpse loot members.</summary>
		private const ulong CorpseLootFlags = (ulong)(CommerceControllerComponentFlags.CorpseLootVersion |
			CommerceControllerComponentFlags.CorpseLootInteractableID |
			CommerceControllerComponentFlags.CorpseName |
			CommerceControllerComponentFlags.CorpseLootItems |
			CommerceControllerComponentFlags.CorpseLootCurrency);

		/// <summary>Client: the inbox changed (<see cref="GetMailEntries"/>).</summary>
		public event Action OnMailEntriesChanged;

		/// <summary>Client: the trade session or its table changed (<see cref="TradeSessionID"/>, <see cref="GetTradeState"/>).</summary>
		public event Action OnTradeStateChanged;

		/// <summary>Client: the corpse loot window opened, changed or closed (<see cref="CorpseLootVersion"/>, <see cref="CorpseLootInteractableID"/>).</summary>
		public event Action OnCorpseLootChanged;

		/// <summary>The open trade session, or 0 when none is open. A new session is a new number.</summary>
		public long TradeSessionID => base.Component != null ? base.Component.TradeSessionID.Value : 0;

		/// <summary>The other party of the open trade.</summary>
		public long TradePartnerCharacterID => base.Component != null ? base.Component.TradePartnerCharacterID.Value : 0;

		/// <summary>The other party's display name.</summary>
		public string TradePartnerName => base.Component != null ? base.Component.TradePartnerName.Value ?? string.Empty : string.Empty;

		/// <summary>The range, in metres, beyond which the server closes the trade.</summary>
		public float TradeMaxDistance => base.Component != null ? base.Component.TradeMaxDistance.Value : 0.0f;

		/// <summary>Counts the server's opens of the corpse loot window, so opening the same corpse again is a change.</summary>
		public uint CorpseLootVersion => base.Component != null ? base.Component.CorpseLootVersion.Value : 0;

		/// <summary>The corpse the loot window shows, or 0 when it is closed.</summary>
		public long CorpseLootInteractableID => base.Component != null ? base.Component.CorpseLootInteractableID.Value : 0;

		/// <summary>The name of the corpse the loot window shows.</summary>
		public string CorpseName => base.Component != null ? base.Component.CorpseName.Value ?? string.Empty : string.Empty;

		/// <summary>The currency left on the corpse the loot window shows.</summary>
		public long CorpseLootCurrency => base.Component != null ? base.Component.CorpseLootCurrency.Value : 0;

		/// <summary>The inbox as the last fetch read it.</summary>
		public MailEntryData[] GetMailEntries()
		{
			return base.Component != null ? ToArray(base.Component.MailEntries.Values) : new MailEntryData[0];
		}

		/// <summary>The items left on the corpse the loot window shows. Emptied slots are omitted; each entry names its slot.</summary>
		public CorpseLootSlotData[] GetCorpseLootItems()
		{
			return base.Component != null ? ToArray(base.Component.CorpseLootItems.Values) : new CorpseLootSlotData[0];
		}

		/// <summary>The open trade's table, as seen from this character's side, or default when none is open.</summary>
		public TradeStateBroadcast GetTradeState()
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || component.TradeSessionID.Value == 0)
			{
				return default;
			}
			return new TradeStateBroadcast
			{
				Version = component.TradeVersion.Value,
				OwnOffer = ToArray(component.TradeOwnOffer.Values),
				OwnCurrency = component.TradeOwnCurrency.Value,
				OwnConfirmed = component.TradeOwnConfirmed.Value,
				OwnAccepted = component.TradeOwnAccepted.Value,
				PartnerOffer = ToArray(component.TradePartnerOffer.Values),
				PartnerCurrency = component.TradePartnerCurrency.Value,
				PartnerConfirmed = component.TradePartnerConfirmed.Value,
				PartnerAccepted = component.TradePartnerAccepted.Value,
			};
		}

		// ── Server ──────────────────────────────────────────────────────────────────────────

		/// <summary>Server: replaces the inbox with what a fetch read.</summary>
		public void SetMailEntries(IReadOnlyList<MailEntryData> entries)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			SetList(component.MailEntries, entries);
		}

		/// <summary>
		/// Server: opens the corpse loot window on <paramref name="interactableID"/> with its contents. Every open counts
		/// (<see cref="CorpseLootVersion"/>), the same corpse again included, so the client opens its window even when nothing
		/// else differs.
		/// </summary>
		public void OpenCorpseLoot(long interactableID, string corpseName, IReadOnlyList<CorpseLootSlotData> items, long currency)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.CorpseLootVersion.Value = unchecked(component.CorpseLootVersion.Value + 1);
			component.CorpseLootInteractableID.Value = interactableID;
			component.CorpseName.Value = corpseName ?? string.Empty;
			SetList(component.CorpseLootItems, items);
			component.CorpseLootCurrency.Value = currency;
		}

		/// <summary>
		/// Server: the current contents of corpse <paramref name="interactableID"/>, written only while the window shows it.
		/// </summary>
		public void SetCorpseLoot(long interactableID, IReadOnlyList<CorpseLootSlotData> items, long currency)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || component.CorpseLootInteractableID.Value != interactableID)
			{
				return;
			}
			SetList(component.CorpseLootItems, items);
			component.CorpseLootCurrency.Value = currency;
		}

		/// <summary>Server: closes the corpse loot window when it shows corpse <paramref name="interactableID"/>.</summary>
		public void CloseCorpseLoot(long interactableID)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || component.CorpseLootInteractableID.Value != interactableID)
			{
				return;
			}
			component.CorpseLootInteractableID.Value = 0;
			component.CorpseName.Value = string.Empty;
			component.CorpseLootItems.Clear();
			component.CorpseLootCurrency.Value = 0;
		}

		/// <summary>Server: opens the trade window for session <paramref name="sessionID"/> with its other party.</summary>
		public void SetTradeOpened(long sessionID, long partnerCharacterID, string partnerName, float maxDistance)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.TradeSessionID.Value = sessionID;
			component.TradePartnerCharacterID.Value = partnerCharacterID;
			component.TradePartnerName.Value = partnerName ?? string.Empty;
			component.TradeMaxDistance.Value = maxDistance;
		}

		/// <summary>Server: the open trade's table, as seen from this character's side.</summary>
		public void SetTradeState(TradeStateBroadcast state)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || component.TradeSessionID.Value == 0)
			{
				return;
			}
			component.TradeVersion.Value = state.Version;
			SetList(component.TradeOwnOffer, state.OwnOffer);
			component.TradeOwnCurrency.Value = state.OwnCurrency;
			component.TradeOwnConfirmed.Value = state.OwnConfirmed;
			component.TradeOwnAccepted.Value = state.OwnAccepted;
			SetList(component.TradePartnerOffer, state.PartnerOffer);
			component.TradePartnerCurrency.Value = state.PartnerCurrency;
			component.TradePartnerConfirmed.Value = state.PartnerConfirmed;
			component.TradePartnerAccepted.Value = state.PartnerAccepted;
		}

		/// <summary>Server: clears the trade window when it shows session <paramref name="sessionID"/>.</summary>
		public void ClearTrade(long sessionID)
		{
			CommerceControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || component.TradeSessionID.Value != sessionID)
			{
				return;
			}
			component.TradeSessionID.Value = 0;
			component.TradePartnerCharacterID.Value = 0;
			component.TradePartnerName.Value = string.Empty;
			component.TradeMaxDistance.Value = 0.0f;
			component.TradeVersion.Value = 0;
			component.TradeOwnOffer.Clear();
			component.TradeOwnCurrency.Value = 0;
			component.TradeOwnConfirmed.Value = false;
			component.TradeOwnAccepted.Value = false;
			component.TradePartnerOffer.Clear();
			component.TradePartnerCurrency.Value = 0;
			component.TradePartnerConfirmed.Value = false;
			component.TradePartnerAccepted.Value = false;
		}

		// ── Client ──────────────────────────────────────────────────────────────────────────

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reports what the spawn carried at once: its values
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				RaiseChanged(ulong.MaxValue);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>
		/// A client reacts to state arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a change the
		/// server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the server's own
		/// writes are raised as <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read || base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			RaiseChanged(memberFlags);
		}

		/// <summary>Raises the event of each window whose members are in <paramref name="memberFlags"/>.</summary>
		private void RaiseChanged(ulong memberFlags)
		{
			if ((memberFlags & MailFlags) != 0)
			{
				OnMailEntriesChanged?.Invoke();
			}
			if ((memberFlags & TradeFlags) != 0)
			{
				OnTradeStateChanged?.Invoke();
			}
			if ((memberFlags & CorpseLootFlags) != 0)
			{
				OnCorpseLootChanged?.Invoke();
			}
		}

		/// <summary>
		/// Makes <paramref name="member"/> hold <paramref name="values"/> (null is empty). A list of the same length is written
		/// element by element, and the member discards an element equal to the one it holds, so an unchanged list sends
		/// nothing; a list of another length is replaced.
		/// </summary>
		private static void SetList<T>(NetworkListMember<T> member, IReadOnlyList<T> values)
		{
			int count = values != null ? values.Count : 0;
			if (member.Count != count)
			{
				member.Clear();
				if (count > 0)
				{
					member.AddRange(values);
				}
				return;
			}
			for (int i = 0; i < count; ++i)
			{
				member[i] = values[i];
			}
		}

		/// <summary>A copy of a list member's values.</summary>
		private static T[] ToArray<T>(IReadOnlyList<T> values)
		{
			T[] copy = new T[values != null ? values.Count : 0];
			for (int i = 0; i < copy.Length; ++i)
			{
				copy[i] = values[i];
			}
			return copy;
		}
	}

	/// <summary>
	/// A player's commerce state (<see cref="CommerceController"/>): the inbox, the open trade and the open corpse loot
	/// window. The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>
	/// <para>One layer, owner only: none of it is anyone else's business, and a trade's partner hears the other side of the
	/// same session on their own character.</para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class CommerceControllerComponent : NetworkComponent,
		IMemberWriteValidator<long>, IMemberWriteValidator<uint>, IMemberWriteValidator<bool>, IMemberWriteValidator<float>, IMemberWriteValidator<string>,
		ICollectionWriteValidator<NetworkListMember<MailEntryData>, List<MailEntryData>>,
		ICollectionWriteValidator<NetworkListMember<TradeOfferEntry>, List<TradeOfferEntry>>,
		ICollectionWriteValidator<NetworkListMember<CorpseLootSlotData>, List<CorpseLootSlotData>>
	{
		/// <summary>The inbox, as the last mailbox fetch read it.</summary>
		public readonly NetworkListMember<MailEntryData> MailEntries = new();

		/// <summary>The open trade session, or 0 when none is open. The window opens as it changes.</summary>
		public readonly NetworkMember<long> TradeSessionID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The other party of the open trade.</summary>
		public readonly NetworkMember<long> TradePartnerCharacterID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The other party's display name.</summary>
		public readonly NetworkMember<string> TradePartnerName = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>
		/// The range, in metres, beyond which the server closes the trade, so the client can close its own window the moment
		/// the players separate; the server's check is the one that counts.
		/// </summary>
		public readonly NetworkMember<float> TradeMaxDistance = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.Version"/>.</summary>
		public readonly NetworkMember<uint> TradeVersion = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.OwnOffer"/>.</summary>
		public readonly NetworkListMember<TradeOfferEntry> TradeOwnOffer = new();

		/// <summary><see cref="TradeStateBroadcast.OwnCurrency"/>.</summary>
		public readonly NetworkMember<long> TradeOwnCurrency = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.OwnConfirmed"/>.</summary>
		public readonly NetworkMember<bool> TradeOwnConfirmed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.OwnAccepted"/>.</summary>
		public readonly NetworkMember<bool> TradeOwnAccepted = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.PartnerOffer"/>.</summary>
		public readonly NetworkListMember<TradeOfferEntry> TradePartnerOffer = new();

		/// <summary><see cref="TradeStateBroadcast.PartnerCurrency"/>.</summary>
		public readonly NetworkMember<long> TradePartnerCurrency = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.PartnerConfirmed"/>.</summary>
		public readonly NetworkMember<bool> TradePartnerConfirmed = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary><see cref="TradeStateBroadcast.PartnerAccepted"/>.</summary>
		public readonly NetworkMember<bool> TradePartnerAccepted = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Counts the server's opens of the corpse loot window.</summary>
		public readonly NetworkMember<uint> CorpseLootVersion = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Scene object ID of the corpse the loot window shows, or 0 when the window is closed.</summary>
		public readonly NetworkMember<long> CorpseLootInteractableID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Display name of the corpse.</summary>
		public readonly NetworkMember<string> CorpseName = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Filled item slots. Emptied slots are omitted.</summary>
		public readonly NetworkListMember<CorpseLootSlotData> CorpseLootItems = new();

		/// <summary>Currency remaining on the corpse.</summary>
		public readonly NetworkMember<long> CorpseLootCurrency = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<float> networkMember, float proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<string> networkMember, string proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<MailEntryData> networkMember, List<MailEntryData> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<TradeOfferEntry> networkMember, List<TradeOfferEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<CorpseLootSlotData> networkMember, List<CorpseLootSlotData> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}
