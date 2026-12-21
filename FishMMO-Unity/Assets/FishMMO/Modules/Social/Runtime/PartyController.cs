using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Messages;
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using PartyControllerComponentFlags = FishMMO.Shared.PartyControllerComponent.PartyControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controller for managing party membership, invites, and rank for a character. The membership, the roster and the live
	/// vitals reach the owner's client as state (<see cref="PartyControllerComponent"/>); the invitation and the creation reply
	/// stay messages.
	/// </summary>
	public class PartyController : CharacterPart<PartyControllerComponent>, IPartyMembership
	{
		/// <summary>The component's members that carry the roster.</summary>
		private const ulong MemberFlags = (ulong)PartyControllerComponentFlags.Members;

		/// <summary>The component's members that carry the live vitals.</summary>
		private const ulong VitalsFlags = (ulong)(PartyControllerComponentFlags.Vitals | PartyControllerComponentFlags.Buffs);

		/// <summary>
		/// Event triggered when a party is created.
		/// </summary>
		public event Action OnPartyCreated;

		/// <summary>
		/// Event triggered when a party invite is received. Provides the inviter's ID.
		/// </summary>
		public event Action<long> OnReceivePartyInvite;

		/// <summary>
		/// Event triggered when a party member is added. Provides member ID, rank, and health percent.
		/// </summary>
		public event Action<long, PartyRank, float> OnAddPartyMember;

		/// <summary>
		/// Event triggered when the scene server writes live state for the party members sharing
		/// the local character's scene. See <see cref="IPartyMembership.OnUpdatePartyVitals"/>.
		/// </summary>
		public event Action<PartyMemberVitalsEntry[]> OnUpdatePartyVitals;

		/// <summary>
		/// Event triggered to validate the current set of party members.
		/// </summary>
		public event Action<HashSet<long>> OnValidatePartyMembers;

		/// <summary>
		/// Event triggered when a party member is removed. Provides member ID.
		/// </summary>
		public event Action<long> OnRemovePartyMember;

		/// <summary>
		/// Event triggered when the character leaves the party.
		/// </summary>
		public event Action OnLeaveParty;

		/// <inheritdoc />
		public event Action<long, int, string> OnPartyMercenarySeat;

		[Header("ECA - Party")]
		[Tooltip("Triggers invoked when the character joins or creates a party.")]
		[SerializeField]
		private List<Trigger> onPartyJoinTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when the character leaves a party.")]
		[SerializeField]
		private List<Trigger> onPartyLeaveTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnPartyJoinTriggers => onPartyJoinTriggers;
		/// <inheritdoc />
		public List<Trigger> OnPartyLeaveTriggers => onPartyLeaveTriggers;

		/// <summary>
		/// The unique ID of the party or party member.
		/// </summary>
		/// <remarks>
		/// Set on the server, which writes it to the owner's client (<see cref="PartyControllerComponent.ID"/>); a change of
		/// party there also empties the roster and the live vitals that client receives, for the party system to write the new
		/// party's. A receiving client sets it from what it reads.
		/// </remarks>
		public long ID
		{
			get => id;
			set
			{
				bool moved = id != value;
				id = value;
				WriteMembership(moved);
			}
		}

		/// <summary>
		/// The rank of the character within the party (e.g., leader, member).
		/// </summary>
		/// <remarks>Set on the server, which writes it to the owner's client; a receiving client sets it from what it reads.</remarks>
		public PartyRank Rank
		{
			get => rank;
			set
			{
				rank = value;
				WriteMembership(false);
			}
		}

		/// <summary>Backing value of <see cref="ID"/>.</summary>
		private long id;

		/// <summary>Backing value of <see cref="Rank"/>.</summary>
		private PartyRank rank;

		/// <summary>
		/// Client: the party ID as last read (or as the creation reply gave it).
		/// </summary>
		/// <remarks>
		/// Kept apart from <see cref="ID"/>, which on a host is the server's own value: the server has already changed it by the
		/// time the host's client reads the same change, so a test against it would find nothing to raise.
		/// </remarks>
		private long readPartyID;

		/// <summary>Client: the rank as last read, for the same reason as <see cref="readPartyID"/>.</summary>
		private PartyRank readRank;

		/// <summary>Client: the roster as last read, row key (character ID) to row.</summary>
		private readonly Dictionary<long, PartyAddEntry> readMembers = new Dictionary<long, PartyAddEntry>();

		/// <summary>Client: each row's buffs as last raised, row key to its entries in order.</summary>
		private readonly Dictionary<long, List<PartyMemberBuffEntry>> readBuffs = new Dictionary<long, List<PartyMemberBuffEntry>>();

		/// <summary>Scratch: row keys found gone, on either peer.</summary>
		private readonly List<long> removedRows = new List<long>();

		/// <summary>Client scratch: roster rows found new or changed.</summary>
		private readonly List<PartyAddEntry> changedMembers = new List<PartyAddEntry>();

		/// <summary>Client scratch: one row's buff entries as the component holds them.</summary>
		private readonly List<PartyMemberBuffEntry> rowBuffs = new List<PartyMemberBuffEntry>();

		/// <summary>
		/// Drops the character's party membership and every UI subscriber before the object is
		/// pooled.
		/// </summary>
		/// <remarks>
		/// Nothing else returns these fields to their defaults. A recycled object that kept <see cref="ID"/> reports the previous
		/// occupant's party to every caller that asks whether this character is grouped —
		/// friendly-fire and loot-eligibility checks among them — until the party state happens
		/// to arrive and overwrite it, which for a character that never joins a party is never.
		/// </remarks>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			id = 0;
			rank = PartyRank.None;
			readPartyID = 0;
			readRank = PartyRank.None;
			readMembers.Clear();
			readBuffs.Clear();

			/* Subscribers are per-spawn; see GuildController.ResetState for the same reasoning. */
			OnPartyCreated = null;
			OnReceivePartyInvite = null;
			OnAddPartyMember = null;
			OnUpdatePartyVitals = null;
			OnValidatePartyMembers = null;
			OnRemovePartyMember = null;
			OnLeaveParty = null;
			OnPartyMercenarySeat = null;
		}

		/// <summary>
		/// Server: the opening values of the party state, which the spawn payload carried: the membership the character loaded
		/// with, and no roster or vitals yet (the party system writes those once the character has spawned). The character
		/// forwards its server start, after this part's own system has started.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();

			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.ID.Value = id;
			component.Rank.Value = rank;
			component.Members.Clear();
			component.Vitals.Clear();
			component.Buffs.Clear();
		}

		/// <summary>
		/// Server: writes the membership to the component the owner's client receives. A change of party also empties the roster
		/// and the live vitals, which described the party the character was in, as the leave broadcast emptied the client's panel.
		/// </summary>
		/// <param name="moved">True when <see cref="ID"/> changed.</param>
		private void WriteMembership(bool moved)
		{
			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.ID.Value = id;
			component.Rank.Value = rank;
			if (moved)
			{
				component.Members.Clear();
				component.Vitals.Clear();
				component.Buffs.Clear();
			}
		}

		/// <inheritdoc />
		public void WriteMember(PartyAddEntry member)
		{
			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Members[member.CharacterID] = member;
		}

		/// <inheritdoc />
		public void WriteMembers(IReadOnlyList<PartyAddEntry> members)
		{
			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || members == null)
			{
				return;
			}

			removedRows.Clear();
			foreach (KeyValuePair<long, PartyAddEntry> member in component.Members)
			{
				if (!ListsRow(members, member.Key))
				{
					removedRows.Add(member.Key);
				}
			}
			for (int i = 0; i < removedRows.Count; ++i)
			{
				component.Members.Remove(removedRows[i]);
			}
			removedRows.Clear();

			for (int i = 0; i < members.Count; ++i)
			{
				component.Members[members[i].CharacterID] = members[i];
			}

			// The live state of a row that left the roster (a member, or a mercenary no longer seated) goes with it.
			foreach (KeyValuePair<long, PartyMemberVitalsEntry> row in component.Vitals)
			{
				if (!ListsRow(members, row.Key))
				{
					removedRows.Add(row.Key);
				}
			}
			for (int i = 0; i < removedRows.Count; ++i)
			{
				component.Vitals.Remove(removedRows[i]);
			}
			removedRows.Clear();

			for (int i = component.Buffs.Count - 1; i >= 0; --i)
			{
				if (!ListsRow(members, component.Buffs[i].CharacterID))
				{
					component.Buffs.RemoveAt(i);
				}
			}
		}

		/// <inheritdoc />
		public void WriteVitals(IReadOnlyList<PartyMemberVitalsEntry> vitals)
		{
			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || vitals == null)
			{
				return;
			}

			// A row missing from the set is somewhere the recipient cannot see: the set is complete for the recipient's scene.
			removedRows.Clear();
			foreach (KeyValuePair<long, PartyMemberVitalsEntry> row in component.Vitals)
			{
				if (!ListsVitals(vitals, row.Key))
				{
					removedRows.Add(row.Key);
				}
			}
			for (int i = 0; i < removedRows.Count; ++i)
			{
				component.Vitals.Remove(removedRows[i]);
			}
			removedRows.Clear();

			// An unchanged row is discarded by the member itself, so only what moved rides the wire.
			for (int i = 0; i < vitals.Count; ++i)
			{
				component.Vitals[vitals[i].CharacterID] = vitals[i];
			}
		}

		/// <inheritdoc />
		public void WriteBuffs(long characterID, IReadOnlyList<ObservedBuffEntry> buffs)
		{
			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}

			// The row's entries are overwritten where they stand, the surplus removed and the shortfall appended.
			int count = buffs != null ? buffs.Count : 0;
			int written = 0;
			for (int i = 0; i < component.Buffs.Count; ++i)
			{
				if (component.Buffs[i].CharacterID != characterID)
				{
					continue;
				}
				if (written < count)
				{
					component.Buffs[i] = ToBuffEntry(characterID, buffs[written]);
					++written;
					continue;
				}
				component.Buffs.RemoveAt(i);
				--i;
			}
			while (written < count)
			{
				component.Buffs.Add(ToBuffEntry(characterID, buffs[written]));
				++written;
			}
		}

		/// <summary>One buff as a row's entry in <see cref="PartyControllerComponent.Buffs"/>.</summary>
		private static PartyMemberBuffEntry ToBuffEntry(long characterID, ObservedBuffEntry buff)
		{
			return new PartyMemberBuffEntry()
			{
				CharacterID = characterID,
				TemplateID = buff.TemplateID,
				Stacks = (byte)Mathf.Clamp(buff.Stacks, 0, ObservedBuffEntry.MaxEncodableStacks),
				RemainingDeciseconds = ObservedBuffEntry.EncodeSeconds(buff.RemainingSeconds),
			};
		}

		/// <summary>
		/// True when <paramref name="members"/> lists the row <paramref name="key"/>: a member, or a member's seated mercenary
		/// (<see cref="PartySeatCompanions.RosterKey"/>).
		/// </summary>
		private static bool ListsRow(IReadOnlyList<PartyAddEntry> members, long key)
		{
			for (int i = 0; i < members.Count; ++i)
			{
				if (members[i].CharacterID == key ||
					(members[i].MercenaryKitID != 0 && PartySeatCompanions.RosterKey(members[i].CharacterID) == key))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>True when <paramref name="vitals"/> holds a row keyed <paramref name="key"/>.</summary>
		private static bool ListsVitals(IReadOnlyList<PartyMemberVitalsEntry> vitals, long key)
		{
			for (int i = 0; i < vitals.Count; ++i)
			{
				if (vitals[i].CharacterID == key)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also reads the state the spawn carried at once: its values
		/// arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadParty(ulong.MaxValue);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>A client reacts to the party state arriving or changing; only what was read from the wire is taken.</summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			ReadParty(memberFlags);
		}

		/// <summary>
		/// Client: raises what changed in the party state, as the leave, add, add-multiple and vitals broadcasts did: the
		/// membership first, then the roster, then the live vitals.
		/// </summary>
		/// <param name="memberFlags">The members that changed; <see cref="ulong.MaxValue"/> for all of them (a spawn).</param>
		/// <remarks>
		/// Only the owner's: the state goes to nobody else, and a host, which holds every character's, must not raise another
		/// player's triggers.
		/// </remarks>
		private void ReadParty(ulong memberFlags)
		{
			PartyControllerComponent component = base.Component;
			if (component == null || !base.IsOwner)
			{
				return;
			}

			ReadMembership(component, memberFlags != ulong.MaxValue);

			// Out of a party the panel has already been emptied (OnLeaveParty), and there is nothing to list.
			if (readPartyID == 0)
			{
				return;
			}

			if ((memberFlags & MemberFlags) != 0)
			{
				ReadMembers(component);
			}
			if ((memberFlags & VitalsFlags) != 0)
			{
				ReadVitals(component);
			}
		}

		/// <summary>
		/// Client: takes the party ID and rank, raising <see cref="OnLeaveParty"/> and the triggers as the add and leave
		/// broadcasts did.
		/// </summary>
		/// <param name="component">The component read.</param>
		/// <param name="isChange">True for a change the server made after the spawn; the spawn's state raises no trigger.</param>
		private void ReadMembership(PartyControllerComponent component, bool isChange)
		{
			long partyID = component.ID.Value;
			PartyRank partyRank = component.Rank.Value;
			if (partyID == readPartyID && partyRank == readRank)
			{
				return;
			}

			long previousID = readPartyID;
			readPartyID = partyID;
			readRank = partyRank;
			if (!base.IsStarted(NetworkRole.Server))
			{
				id = partyID;
				rank = partyRank;
			}

			if (partyID == 0)
			{
				readMembers.Clear();
				readBuffs.Clear();
				if (previousID == 0)
				{
					return;
				}
				OnLeaveParty?.Invoke();
				if (isChange)
				{
					Trigger.InvokeAll(onPartyLeaveTriggers, new PartyEventData(Character, 0, PartyRank.None));
				}
				return;
			}

			/* The JOIN triggers fire on an actual join, not on every refresh.
			 *
			 * The roster used to arrive as a payload each time anything about the party changed, and
			 * firing the triggers for every one of those meant "the character joined a party" was
			 * raised again while the player stood still. The ID changing is the join.
			 *
			 * Rank changes are deliberately NOT a join. Being promoted is not joining, and the
			 * event data carries the rank precisely so a listener that cares can read it. */
			if (previousID != partyID && isChange)
			{
				Trigger.InvokeAll(onPartyJoinTriggers, new PartyEventData(Character, partyID, partyRank));
			}
		}

		/// <summary>
		/// Client: raises the roster as the add-multiple broadcast did: <see cref="OnValidatePartyMembers"/> with every row the
		/// party now lists, then <see cref="OnAddPartyMember"/> and <see cref="OnPartyMercenarySeat"/> for each row that is new
		/// or changed.
		/// </summary>
		/// <remarks>
		/// Diffed against <see cref="readMembers"/> rather than taken from the collection's change list: the whole roster can
		/// arrive with no change list at all.
		/// </remarks>
		private void ReadMembers(PartyControllerComponent component)
		{
			IReadOnlyDictionary<long, PartyAddEntry> members = component.Members.Values;

			removedRows.Clear();
			foreach (long key in readMembers.Keys)
			{
				if (!members.ContainsKey(key))
				{
					removedRows.Add(key);
				}
			}
			changedMembers.Clear();
			foreach (KeyValuePair<long, PartyAddEntry> member in members)
			{
				if (readMembers.TryGetValue(member.Key, out PartyAddEntry held) && SameRow(held, member.Value))
				{
					continue;
				}
				changedMembers.Add(member.Value);
			}
			if (removedRows.Count == 0 && changedMembers.Count == 0)
			{
				return;
			}

			for (int i = 0; i < removedRows.Count; ++i)
			{
				readMembers.Remove(removedRows[i]);
				readBuffs.Remove(removedRows[i]);
				readBuffs.Remove(PartySeatCompanions.RosterKey(removedRows[i]));
			}
			removedRows.Clear();

			HashSet<long> newIds = new HashSet<long>(members.Count);
			foreach (KeyValuePair<long, PartyAddEntry> member in members)
			{
				newIds.Add(member.Key);
				// A seated mercenary is a row of its own, so the set that keeps rows names it too.
				if (member.Value.MercenaryKitID != 0)
				{
					newIds.Add(PartySeatCompanions.RosterKey(member.Key));
				}
			}

			OnValidatePartyMembers?.Invoke(newIds);

			for (int i = 0; i < changedMembers.Count; ++i)
			{
				PartyAddEntry member = changedMembers[i];
				readMembers[member.CharacterID] = member;
				if (member.MercenaryKitID == 0)
				{
					// A mercenary seated again later is a new row, whose buffs are raised afresh.
					readBuffs.Remove(PartySeatCompanions.RosterKey(member.CharacterID));
				}
				OnAddPartyMember?.Invoke(member.CharacterID, member.Rank, PartyVitalsQuantiser.ByteToFraction(member.HealthPCT));
				OnPartyMercenarySeat?.Invoke(member.CharacterID, member.MercenaryKitID, member.MercenaryName);
			}
			changedMembers.Clear();
		}

		/// <summary>True when two roster rows say the same thing.</summary>
		private static bool SameRow(PartyAddEntry a, PartyAddEntry b)
		{
			return a.CharacterID == b.CharacterID &&
				a.Rank == b.Rank &&
				a.HealthPCT == b.HealthPCT &&
				a.MercenaryKitID == b.MercenaryKitID &&
				a.MercenaryName == b.MercenaryName;
		}

		/// <summary>
		/// Client: raises the live vitals as the vitals broadcast did, the whole set at once, each row carrying its buffs only
		/// when they changed since they were last raised.
		/// </summary>
		/// <remarks>
		/// Raised whole rather than split per member. The set is complete for the recipient's scene, so a roster member
		/// missing from it is a member in another zone — a fact that only exists as a set and would be destroyed by iterating
		/// it away here. An empty set is not raised: it holds the recipient's own row from the server's first write for the
		/// party on, so empty means nothing has been written yet, and raising it would read as everybody being elsewhere.
		/// </remarks>
		private void ReadVitals(PartyControllerComponent component)
		{
			IReadOnlyDictionary<long, PartyMemberVitalsEntry> vitals = component.Vitals.Values;
			if (vitals.Count == 0)
			{
				return;
			}

			PartyMemberVitalsEntry[] entries = new PartyMemberVitalsEntry[vitals.Count];
			int index = 0;
			foreach (KeyValuePair<long, PartyMemberVitalsEntry> row in vitals)
			{
				PartyMemberVitalsEntry entry = row.Value;
				entry.BuffsChanged = ReadBuffs(component, row.Key, out ObservedBuffEntry[] buffs);
				entry.Buffs = buffs;
				entries[index] = entry;
				++index;
			}

			OnUpdatePartyVitals?.Invoke(entries);
		}

		/// <summary>
		/// Client: one row's buffs, when they differ from what was last raised for the row (or nothing has been raised for it
		/// yet, so the first set always arrives, as the server's per-recipient ledger made sure of).
		/// </summary>
		/// <param name="component">The component read.</param>
		/// <param name="rowKey">The row: a member's character ID, or a companion's roster key.</param>
		/// <param name="buffs">The row's buffs when they changed, with the full duration resolved from the template; null for none.</param>
		/// <returns>True when the row's buffs changed.</returns>
		private bool ReadBuffs(PartyControllerComponent component, long rowKey, out ObservedBuffEntry[] buffs)
		{
			buffs = null;

			rowBuffs.Clear();
			IReadOnlyList<PartyMemberBuffEntry> entries = component.Buffs.Values;
			for (int i = 0; i < entries.Count; ++i)
			{
				if (entries[i].CharacterID == rowKey)
				{
					rowBuffs.Add(entries[i]);
				}
			}

			if (readBuffs.TryGetValue(rowKey, out List<PartyMemberBuffEntry> held) && SameBuffs(held, rowBuffs))
			{
				rowBuffs.Clear();
				return false;
			}
			if (held == null)
			{
				held = new List<PartyMemberBuffEntry>(rowBuffs.Count);
				readBuffs.Add(rowKey, held);
			}
			held.Clear();
			held.AddRange(rowBuffs);

			if (rowBuffs.Count > 0)
			{
				buffs = new ObservedBuffEntry[rowBuffs.Count];
				for (int i = 0; i < rowBuffs.Count; ++i)
				{
					PartyMemberBuffEntry entry = rowBuffs[i];
					buffs[i] = new ObservedBuffEntry()
					{
						TemplateID = entry.TemplateID,
						Stacks = entry.Stacks,
						RemainingSeconds = ObservedBuffEntry.DecodeSeconds(entry.RemainingDeciseconds),
						// Authored data, not runtime state: a template the receiver cannot resolve leaves 0, "nothing to fill".
						TotalSeconds = CachedScriptableObject.TryGetByID(entry.TemplateID, out CachedScriptableObject cached) &&
							cached is IBuffTemplateInfo template ? template.Duration : 0f,
					};
				}
			}
			rowBuffs.Clear();
			return true;
		}

		/// <summary>True when two runs of buff entries hold the same entries in the same order.</summary>
		private static bool SameBuffs(List<PartyMemberBuffEntry> a, List<PartyMemberBuffEntry> b)
		{
			if (a.Count != b.Count)
			{
				return false;
			}
			for (int i = 0; i < a.Count; ++i)
			{
				if (a[i].CharacterID != b[i].CharacterID ||
					a[i].TemplateID != b[i].TemplateID ||
					a[i].Stacks != b[i].Stacks ||
					a[i].RemainingDeciseconds != b[i].RemainingDeciseconds)
				{
					return false;
				}
			}
			return true;
		}

#if !UNITY_SERVER
		/// <summary>
		/// Client: the owner's character started, after the UI bound to it. Registers the party messages, and raises the party
		/// state again from the start, because this part's system may have linked, and its state been read, before anything
		/// was listening.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!base.IsOwner)
			{
				return;
			}

			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<PartyCreateBroadcast>(OnClientPartyCreateBroadcastReceived);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<PartyInviteBroadcast>(OnClientPartyInviteBroadcastReceived);

			readPartyID = 0;
			readRank = PartyRank.None;
			readMembers.Clear();
			readBuffs.Clear();
			ReadParty(ulong.MaxValue);
		}

		/// <summary>
		/// Called when the character stops. Unregisters the party messages if owner.
		/// </summary>
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (base.IsOwner)
			{
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<PartyCreateBroadcast>(OnClientPartyCreateBroadcastReceived);
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<PartyInviteBroadcast>(OnClientPartyInviteBroadcastReceived);
			}
		}

		/// <summary>
		/// Handles the reply when the server successfully creates the character's party: invokes OnPartyCreated.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The broadcast message containing party info.</param>
		/// <remarks>
		/// The membership also arrives as state, and a message can be read before the state the server wrote on the same tick.
		/// The panel this opens reads the rank at once, so the reply takes the party and rank itself when the state has not
		/// yet, and the state that follows finds nothing new; the join triggers fire once, from whichever comes first.
		/// </remarks>
		public void OnClientPartyCreateBroadcastReceived(in MessageContext context, PartyCreateBroadcast msg)
		{
			bool joined = readPartyID != msg.PartyID;
			if (joined)
			{
				readPartyID = msg.PartyID;
				readRank = PartyRank.Leader;
				if (!base.IsStarted(NetworkRole.Server))
				{
					id = msg.PartyID;
					rank = PartyRank.Leader;
				}
			}

			OnPartyCreated?.Invoke();
			if (joined)
			{
				Trigger.InvokeAll(onPartyJoinTriggers, new PartyEventData(Character, msg.PartyID, PartyRank.Leader));
			}
		}

		/// <summary>
		/// Handles broadcast when the character receives an invitation to join a party.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The broadcast message containing inviter info.</param>
		public void OnClientPartyInviteBroadcastReceived(in MessageContext context, PartyInviteBroadcast msg)
		{
			OnReceivePartyInvite?.Invoke(msg.InviterCharacterID);
		}

#endif
	}

	/// <summary>
	/// A character's party (<see cref="PartyController"/>): what the create, add, add-multiple, leave and vitals broadcasts
	/// carried. The server writes it; only the owner receives it.
	/// </summary>
	/// <remarks>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class PartyControllerComponent : NetworkComponent,
		IMemberWriteValidator<long>,
		IMemberWriteValidator<PartyRank>,
		ICollectionWriteValidator<NetworkDictionaryMember<long, PartyAddEntry>, Dictionary<long, PartyAddEntry>>,
		ICollectionWriteValidator<NetworkDictionaryMember<long, PartyMemberVitalsEntry>, Dictionary<long, PartyMemberVitalsEntry>>,
		ICollectionWriteValidator<NetworkListMember<PartyMemberBuffEntry>, List<PartyMemberBuffEntry>>
	{
		/// <summary>The party's ID; 0 when the character is in no party.</summary>
		public readonly NetworkMember<long> ID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The character's rank in its party.</summary>
		public readonly NetworkMember<PartyRank> Rank = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The party's roster: member character ID to the member's row.</summary>
		public readonly NetworkDictionaryMember<long, PartyAddEntry> Members = new();

		/// <summary>
		/// Live state of the party members sharing the character's scene, the character included: row key (a member's character
		/// ID, or a seated companion's <c>PartySeatCompanions.RosterKey</c>) to the row. A roster row missing from it is elsewhere.
		/// </summary>
		public readonly NetworkDictionaryMember<long, PartyMemberVitalsEntry> Vitals = new();

		/// <summary>The buffs and debuffs each vitals row shows, as the server chose them, every row's in one list.</summary>
		public readonly NetworkListMember<PartyMemberBuffEntry> Buffs = new();

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<PartyRank> networkMember, PartyRank proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, PartyAddEntry> networkMember, Dictionary<long, PartyAddEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, PartyMemberVitalsEntry> networkMember, Dictionary<long, PartyMemberVitalsEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<PartyMemberBuffEntry> networkMember, List<PartyMemberBuffEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}