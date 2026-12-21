using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Integrations.Unity;
using Nucleus.Managers.Messages;
using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Core;
using GuildControllerOwnerComponentFlags = FishMMO.Shared.GuildControllerOwnerComponent.GuildControllerOwnerComponentFlags;
using GuildControllerComponentFlags = FishMMO.Shared.GuildControllerComponent.GuildControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// Character guild controller. Manages guild membership, events, and synchronization for a character. The guild ID
	/// reaches every observer, and the roster, ladder, standing, guild text, log and creation fee the owner's panel shows
	/// reach the owner, as state (<see cref="GuildControllerComponent"/>); the invitation, the results, the directory and the
	/// application queue stay messages.
	/// </summary>
	public class GuildController : CharacterPart<GuildControllerComponent>, IGuildMembership
	{
		/* A flag bit alone does not prove its member changed. The identity read is told by its value, and a roster read with
		 * no changes restates the roster. */

		/// <summary>The component's member that carries the guild ID.</summary>
		private const ulong IdentityFlags = (ulong)GuildControllerComponentFlags.ID;

		/// <summary>The component's members that carry the character's standing.</summary>
		private const ulong StandingFlags = (ulong)(GuildControllerOwnerComponentFlags.RankOrder | GuildControllerOwnerComponentFlags.Permissions |
			GuildControllerOwnerComponentFlags.LeaderRankOrder);

		/// <summary>The component's members that carry the roster.</summary>
		private const ulong MemberFlags = (ulong)GuildControllerOwnerComponentFlags.Members;

		/// <summary>The component's members that carry the ladder: the ladder itself, and the character's standing in it.</summary>
		private const ulong RankFlags = (ulong)GuildControllerOwnerComponentFlags.Ranks | StandingFlags;

		/// <summary>The component's members that carry the guild's descriptive text.</summary>
		private const ulong InfoFlags = (ulong)(GuildControllerOwnerComponentFlags.InfoGuildID | GuildControllerOwnerComponentFlags.Name |
			GuildControllerOwnerComponentFlags.Notice | GuildControllerOwnerComponentFlags.MessageOfTheDay);

		/// <summary>The component's members that carry the guild's own advertisement.</summary>
		private const ulong RecruitmentFlags = (ulong)(GuildControllerOwnerComponentFlags.Blurb | GuildControllerOwnerComponentFlags.Tags |
			GuildControllerOwnerComponentFlags.IsRecruiting);

		/// <summary>The component's member that carries the activity log.</summary>
		private const ulong LogFlags = (ulong)GuildControllerOwnerComponentFlags.Log;

		/// <summary>The component's members that carry the creation fee.</summary>
		private const ulong CreationCostFlags = (ulong)(GuildControllerOwnerComponentFlags.CreationCostCurrencyTemplateID |
			GuildControllerOwnerComponentFlags.CreationCost);

		/// <summary>
		/// Event triggered when a guild invite is received. Parameter: inviter's character ID.
		/// </summary>
		public event Action<long> OnReceiveGuildInvite;

		/// <summary>
		/// Event triggered when a guild member is added, or their roster row changes. Parameters: guild ID, the row.
		/// </summary>
		public event Action<long, GuildAddEntry> OnAddGuildMember;

		/// <summary>
		/// Event triggered to validate the set of guild members. Parameter: set of member IDs.
		/// </summary>
		public event Action<HashSet<long>> OnValidateGuildMembers;

		/// <summary>
		/// Event triggered when a guild member is removed. Parameter: member ID.
		/// </summary>
		public event Action<long> OnRemoveGuildMember;

		/// <summary>
		/// Event triggered when leaving a guild.
		/// </summary>
		public event Action OnLeaveGuild;

		/// <summary>
		/// Event triggered when a guild result is received. Parameter: result type.
		/// </summary>
		public event Action<GuildResultType> OnReceiveGuildResult;

		/// <summary>
		/// Event triggered when the guild's descriptive text arrives.
		/// Parameters: guild ID, name, notice, message of the day.
		/// </summary>
		public event Action<long, string, string, string> OnReceiveGuildInfo;

		/// <summary>
		/// Event triggered when the guild's recent activity log arrives.
		/// Parameters: entries (newest first).
		/// </summary>
		public event Action<GuildLogEntry[]> OnReceiveGuildLog;

		/// <summary>
		/// Event triggered when the guild's rank ladder, or the character's standing in it, arrives or changes.
		/// </summary>
		public event Action<IReadOnlyList<GuildRankEntry>> OnReceiveGuildRanks;

		/// <summary>
		/// Event triggered when the guild's own recruitment advertisement arrives.
		/// Parameters: guild ID, blurb, comma-separated tags, whether the guild is listed.
		/// </summary>
		public event Action<long, string, string, bool> OnReceiveGuildRecruitmentInfo;

		/// <summary>
		/// Event triggered when a page of the recruitment directory arrives.
		/// </summary>
		public event Action<GuildDirectoryEntry[]> OnReceiveGuildDirectory;

		/// <summary>
		/// Event triggered when the guild's pending application queue arrives.
		/// </summary>
		public event Action<GuildApplicationEntry[]> OnReceiveGuildApplications;

		[Header("ECA - Guild")]
		[Tooltip("Triggers invoked when the character joins a guild.")]
		[SerializeField]
		private List<Trigger> onGuildJoinTriggers = new List<Trigger>();
		[Tooltip("Triggers invoked when the character leaves a guild.")]
		[SerializeField]
		private List<Trigger> onGuildLeaveTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnGuildJoinTriggers => onGuildJoinTriggers;
		/// <inheritdoc />
		public List<Trigger> OnGuildLeaveTriggers => onGuildLeaveTriggers;

		/// <summary>
		/// The unique guild ID for this character. Synchronized over the network.
		/// </summary>
		/// <remarks>
		/// Set on the server, which writes it to every observer (<see cref="GuildControllerComponent.ID"/>); a change of guild
		/// there also empties the guild state the owner receives, for the guild system to write the new guild's. A receiving
		/// client sets it from what it reads.
		/// </remarks>
		public long ID { get { return guildID; } set { SetGuildID(value); } }

		/// <summary>
		/// The character's position on the guild's rank ladder. Zero means "not in a guild".
		/// </summary>
		/// <remarks>Set on the server, which writes it to the owner's client; a receiving client sets it from what it reads.</remarks>
		public byte RankOrder
		{
			get { return rankOrder; }
			set
			{
				rankOrder = value;
				WriteStanding();
			}
		}

		/// <inheritdoc />
		public event Action<int, long> OnReceiveGuildCreationCost;

		/// <inheritdoc />
		public int CreationCostCurrencyTemplateID { get; private set; }

		/// <inheritdoc />
		public long CreationCost { get; private set; }

		/// <inheritdoc />
		public long InfoGuildID { get; private set; }

		/// <inheritdoc />
		public string MessageOfTheDay { get; private set; } = string.Empty;

		/// <inheritdoc />
		public IReadOnlyList<GuildRankEntry> Ranks
		{
			get
			{
				GuildControllerComponent component = base.Component;
				return component != null ? component.Ranks.Values : Array.Empty<GuildRankEntry>();
			}
		}

		/// <summary>Backing value of <see cref="RankOrder"/>.</summary>
		private byte rankOrder;

		/// <summary>
		/// Storage for <see cref="Permissions"/>, held as the underlying <see cref="long"/>: the mask is stored in a
		/// <c>bigint</c> column and travels as a <c>long</c> (<see cref="GuildControllerOwnerComponent.Permissions"/>).
		/// </summary>
		private long permissionsMask;

		/// <summary>Backing value of <see cref="LeaderRankOrder"/>.</summary>
		private byte leaderRankOrder;

		/// <summary>
		/// The permissions the character's rank holds, as computed by the server.
		/// </summary>
		/// <remarks>Set on the server, which writes it to the owner's client; a receiving client sets it from what it reads.</remarks>
		public GuildPermissions Permissions
		{
			get { return (GuildPermissions)this.permissionsMask; }
			set
			{
				this.permissionsMask = (long)value;
				WriteStanding();
			}
		}

		/// <summary>
		/// The highest rank order that exists in this guild — the leader's seat.
		/// </summary>
		/// <remarks>Set on the server, which writes it to the owner's client; a receiving client sets it from what it reads.</remarks>
		public byte LeaderRankOrder
		{
			get { return leaderRankOrder; }
			set
			{
				leaderRankOrder = value;
				WriteStanding();
			}
		}

		/// <summary>
		/// Client: the guild ID as last read.
		/// </summary>
		/// <remarks>
		/// Kept apart from <see cref="ID"/>, which on a host is the server's own value: the server has already changed it by the
		/// time the host's client reads the same change, so a test against it would find nothing to raise.
		/// </remarks>
		private long readGuildID;

		/// <summary>Client: the roster as last read, member character ID to row.</summary>
		private readonly Dictionary<long, GuildAddEntry> readMembers = new Dictionary<long, GuildAddEntry>();

		/// <summary>Scratch: row keys found gone, on either peer.</summary>
		private readonly List<long> removedRows = new List<long>();

		/// <summary>Server scratch: the row keys a roster write lists.</summary>
		private readonly HashSet<long> listedRows = new HashSet<long>();

		/// <summary>Client scratch: roster rows found new or changed.</summary>
		private readonly List<GuildAddEntry> changedMembers = new List<GuildAddEntry>();

		/// <inheritdoc />
		/// <remarks>
		/// <c>HasFlag</c> is avoided deliberately: it boxes on the enum and this is called once
		/// per row per roster refresh, which for a full guild is a hundred allocations for a
		/// bitwise AND.
		/// </remarks>
		public bool HasGuildPermission(GuildPermissions permission)
		{
			return (Permissions & permission) == permission;
		}

		/// <summary>
		/// Whether an announced membership is a join: a guild the client did not already hold.
		/// </summary>
		/// <param name="heldGuildID">The guild the client holds now, or 0.</param>
		/// <param name="announcedGuildID">The guild the server's state now names.</param>
		/// <returns>True when the change moves the client into a guild it was not in.</returns>
		/// <remarks>
		/// Applied to a CHANGE of the guild ID only, never to the spawn's state: a character loads on every login and zone
		/// change holding its guild, and that is its membership, not a join (see <see cref="ReadIdentity"/>).
		/// </remarks>
		public static bool IsNewMembership(long heldGuildID, long announcedGuildID)
		{
			return announcedGuildID > 0 && heldGuildID != announcedGuildID;
		}

		/// <summary>
		/// Clears every cached component of the character's guild standing.
		/// </summary>
		/// <remarks>
		/// One method because forgetting one of the three is a real defect and not a visible one:
		/// a stale <see cref="Permissions"/> mask left behind after leaving a guild would draw a
		/// disband button for a player with no guild, and the refusal would arrive from the server
		/// with no explanation the panel could render.
		/// </remarks>
		private void ClearGuildStanding()
		{
			rankOrder = 0;
			permissionsMask = 0;
			leaderRankOrder = 0;

			// The cached text belongs to the guild that was left, as the standing does.
			InfoGuildID = 0;
			MessageOfTheDay = string.Empty;
		}

		/// <summary>
		/// Drops the character's guild standing and every UI subscriber before the object is
		/// pooled.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <see cref="ID"/> is cleared here directly (not through its setter, which would write the state). The three
		/// standing fields do not reset either: <see cref="RankOrder"/>, <see cref="Permissions"/> and
		/// <see cref="LeaderRankOrder"/> are set from the guild state and were left exactly as the previous occupant of
		/// this pool slot last saw them. A guildless character inheriting a leader's permission
		/// mask draws every officer control in the guild panel, and the server refuses each one
		/// with a result the panel has no way to explain.
		/// </para>
		/// <para>
		/// <see cref="ClearGuildStanding"/> is reused rather than repeated here — it is the same
		/// three fields the leave path already clears, and keeping one writer is what stops the
		/// two copies drifting.
		/// </para>
		/// </remarks>
		/// <param name="asServer">True if called on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			guildID = 0;
			ClearGuildStanding();
			readGuildID = 0;
			readMembers.Clear();

			/* Subscribers are per-spawn. Every one of these is held by an owner-side panel bound
			 * to the character being torn down, and a recycled controller that kept them would
			 * push the next character's roster into the previous character's UI. */
			OnReceiveGuildInvite = null;
			OnAddGuildMember = null;
			OnGuildMemberAdded = null;
			OnValidateGuildMembers = null;
			OnRemoveGuildMember = null;
			OnLeaveGuild = null;
			OnReceiveGuildResult = null;
			OnReceiveGuildCreationCost = null;
			CreationCostCurrencyTemplateID = 0;
			CreationCost = 0;
			OnReceiveGuildInfo = null;
			OnReceiveGuildLog = null;
			OnReceiveGuildRanks = null;
			OnReceiveGuildRecruitmentInfo = null;
			OnReceiveGuildDirectory = null;
			OnReceiveGuildApplications = null;
		}

		/// <summary>The guild ID. Every observer holds it (nameplates, the harm rule); see <see cref="SetGuildID"/>.</summary>
		private long guildID;

		/// <inheritdoc />
		public event Action<long> OnGuildMemberAdded;

		/// <summary>
		/// Server: the opening values of the guild state, which the spawn payload carried: the membership and standing the
		/// character loaded with, and nothing of the guild yet (the guild system writes the roster, ladder and text once the
		/// character has spawned). The character forwards its server start, after this part's own system has started.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();

			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.ID.Value = guildID;
			component.RankOrder.Value = rankOrder;
			component.Permissions.Value = permissionsMask;
			component.LeaderRankOrder.Value = leaderRankOrder;
			component.CreationCostCurrencyTemplateID.Value = CreationCostCurrencyTemplateID;
			component.CreationCost.Value = CreationCost;
			ClearGuildState(component);
		}

		/// <summary>
		/// Sets the guild ID. On the server the change is written to every observer, the owner included; a change of guild
		/// also empties the guild state the owner receives, which described the guild the character was in, as the leave
		/// broadcast emptied the client's panel.
		/// </summary>
		/// <remarks>
		/// This was a SyncVar (ExcludeOwner) while the controller was a NetworkBehaviour on the player prefab, then a payload
		/// field and an identity broadcast. It is a member now, which the owner receives too: its change is the join and the
		/// leave.
		/// </remarks>
		private void SetGuildID(long value)
		{
			bool moved = guildID != value;
			guildID = value;

			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.ID.Value = value;
			if (moved)
			{
				ClearGuildState(component);
			}
		}

		/// <summary>Server: writes the character's standing to the component the owner's client receives.</summary>
		private void WriteStanding()
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.RankOrder.Value = rankOrder;
			component.Permissions.Value = permissionsMask;
			component.LeaderRankOrder.Value = leaderRankOrder;
		}

		/// <summary>Server: empties the guild state that describes one guild: the roster, the ladder, the text and the log.</summary>
		private static void ClearGuildState(GuildControllerComponent component)
		{
			component.Members.Clear();
			component.Ranks.Clear();
			component.Log.Clear();
			component.InfoGuildID.Value = 0;
			component.Name.Value = string.Empty;
			component.Notice.Value = string.Empty;
			component.MessageOfTheDay.Value = string.Empty;
			component.Blurb.Value = string.Empty;
			component.Tags.Value = string.Empty;
			component.IsRecruiting.Value = false;
		}

		/// <inheritdoc />
		public void WriteMember(GuildAddEntry member)
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.Members[member.CharacterID] = member;
		}

		/// <inheritdoc />
		public void WriteMembers(IReadOnlyList<GuildAddEntry> members)
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || members == null)
			{
				return;
			}

			listedRows.Clear();
			for (int i = 0; i < members.Count; ++i)
			{
				listedRows.Add(members[i].CharacterID);
			}
			removedRows.Clear();
			foreach (KeyValuePair<long, GuildAddEntry> member in component.Members)
			{
				if (!listedRows.Contains(member.Key))
				{
					removedRows.Add(member.Key);
				}
			}
			for (int i = 0; i < removedRows.Count; ++i)
			{
				component.Members.Remove(removedRows[i]);
			}
			removedRows.Clear();
			listedRows.Clear();

			// An unchanged row is discarded by the member itself, so only what moved rides the wire.
			for (int i = 0; i < members.Count; ++i)
			{
				component.Members[members[i].CharacterID] = members[i];
			}
		}

		/// <inheritdoc />
		public void WriteRanks(IReadOnlyList<GuildRankEntry> ranks)
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			WriteList(component.Ranks, ranks);
		}

		/// <inheritdoc />
		public void WriteInfo(long guildID, string name, string notice, string messageOfTheDay)
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || guildID < 1 || guildID != this.guildID)
			{
				return;
			}
			component.Name.Value = name ?? string.Empty;
			component.Notice.Value = notice ?? string.Empty;
			component.MessageOfTheDay.Value = messageOfTheDay ?? string.Empty;
			component.InfoGuildID.Value = guildID;
		}

		/// <inheritdoc />
		public void WriteRecruitmentInfo(long guildID, string blurb, string tags, bool isRecruiting)
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || guildID < 1 || guildID != this.guildID)
			{
				return;
			}
			component.Blurb.Value = blurb ?? string.Empty;
			component.Tags.Value = tags ?? string.Empty;
			component.IsRecruiting.Value = isRecruiting;
		}

		/// <inheritdoc />
		public void WriteLog(long guildID, IReadOnlyList<GuildLogEntry> entries)
		{
			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || guildID < 1 || guildID != this.guildID)
			{
				return;
			}
			WriteList(component.Log, entries);
		}

		/// <inheritdoc />
		public void WriteCreationCost(int currencyTemplateID, long amount)
		{
			CreationCostCurrencyTemplateID = currencyTemplateID;
			CreationCost = amount;

			GuildControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}
			component.CreationCostCurrencyTemplateID.Value = currencyTemplateID;
			component.CreationCost.Value = amount;
		}

		/// <summary>
		/// Server: makes <paramref name="list"/> hold <paramref name="values"/>, each entry overwritten where it stands (an
		/// unchanged one is discarded by the member), the shortfall appended and the surplus removed.
		/// </summary>
		private static void WriteList<T>(NetworkListMember<T> list, IReadOnlyList<T> values)
		{
			int count = values != null ? values.Count : 0;
			for (int i = 0; i < count; ++i)
			{
				if (i < list.Count)
				{
					list[i] = values[i];
				}
				else
				{
					list.Add(values[i]);
				}
			}
			for (int i = list.Count - 1; i >= count; --i)
			{
				list.RemoveAt(i);
			}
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
				ReadGuild(ulong.MaxValue);
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>A client reacts to the guild state arriving or changing; only what was read from the wire is taken.</summary>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			ReadGuild(memberFlags);
		}

		/// <summary>
		/// Client: raises what changed in the guild state, as the identity, roster, rank list, info, recruitment, log and
		/// creation cost broadcasts did: the guild ID first (every observer's), then the owner's state.
		/// </summary>
		/// <param name="memberFlags">The members that changed; <see cref="ulong.MaxValue"/> for all of them (a spawn).</param>
		private void ReadGuild(ulong memberFlags)
		{
			GuildControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}
			bool isChange = memberFlags != ulong.MaxValue;

			if ((memberFlags & IdentityFlags) != 0)
			{
				ReadIdentity(component, isChange);
			}

			// The rest goes to nobody but the owner, and a host, which holds every character's, must not raise another player's panel.
			if (!base.IsOwner)
			{
				return;
			}

			if ((memberFlags & CreationCostFlags) != 0)
			{
				ReadCreationCost(component);
			}
			if ((memberFlags & StandingFlags) != 0 && !base.IsStarted(NetworkRole.Server))
			{
				rankOrder = component.RankOrder.Value;
				permissionsMask = component.Permissions.Value;
				leaderRankOrder = component.LeaderRankOrder.Value;
			}

			// Out of a guild the panel has already been emptied (OnLeaveGuild), and there is nothing to show.
			if (readGuildID == 0)
			{
				return;
			}

			if ((memberFlags & MemberFlags) != 0)
			{
				ReadMembers(component, isChange);
			}
			if ((memberFlags & RankFlags) != 0)
			{
				OnReceiveGuildRanks?.Invoke(component.Ranks.Values);
			}
			if ((memberFlags & InfoFlags) != 0)
			{
				ReadInfo(component);
			}
			if ((memberFlags & RecruitmentFlags) != 0)
			{
				OnReceiveGuildRecruitmentInfo?.Invoke(readGuildID, component.Blurb.Value ?? string.Empty, component.Tags.Value ?? string.Empty, component.IsRecruiting.Value);
			}
			if ((memberFlags & LogFlags) != 0 && (isChange || component.Log.Count > 0))
			{
				ReadLog(component);
			}
		}

		/// <summary>
		/// Client: takes the guild ID, re-reading the nameplate's guild, and for the owner raises <see cref="OnLeaveGuild"/> and
		/// the triggers as the add and leave broadcasts did.
		/// </summary>
		/// <param name="component">The component read.</param>
		/// <param name="isChange">True for a change the server made after the spawn; the spawn's state raises no trigger.</param>
		/// <remarks>
		/// <b>The spawn's guild is never a join.</b> A character loads on every login and zone change holding its guild, and
		/// firing the join triggers for it fired them on every load. The one join no change announces is an application
		/// accepted while the applicant was offline or on another scene server; they find the guild on their next load, and
		/// it is presented as what it is by then — their membership, not an event.
		/// </remarks>
		private void ReadIdentity(GuildControllerComponent component, bool isChange)
		{
			long value = component.ID.Value;
			if (value == readGuildID)
			{
				return;
			}

			long previousID = readGuildID;
			readGuildID = value;
			if (!base.IsStarted(NetworkRole.Server))
			{
				guildID = value;
			}

#if !UNITY_SERVER
			if (PlayerCharacter != null)
			{
				IGuildController.OnReadID?.Invoke(value, PlayerCharacter);
			}
#endif

			if (!base.IsOwner)
			{
				return;
			}

			// A roster read for one guild is not the next guild's.
			readMembers.Clear();

			if (value == 0)
			{
				if (!base.IsStarted(NetworkRole.Server))
				{
					ClearGuildStanding();
				}
				else
				{
					// A host's standing is the server's own, cleared where the server took the character out; the text is the reader's.
					InfoGuildID = 0;
					MessageOfTheDay = string.Empty;
				}
				OnLeaveGuild?.Invoke();
				if (isChange)
				{
					Trigger.InvokeAll(onGuildLeaveTriggers, new GuildEventData(Character, 0, 0, GuildPermissions.None));
				}
				return;
			}

			if (isChange && IsNewMembership(previousID, value))
			{
				Trigger.InvokeAll(onGuildJoinTriggers, new GuildEventData(Character, value, component.RankOrder.Value, (GuildPermissions)component.Permissions.Value));
			}
		}

		/// <summary>
		/// Client: raises the roster. A whole roster (the spawn, or the panel binding late) raises
		/// <see cref="OnValidateGuildMembers"/> with every row, as the roster broadcast did; a change raises
		/// <see cref="OnRemoveGuildMember"/> for each row gone, as the delta did. Each new or changed row then raises
		/// <see cref="OnAddGuildMember"/> and <see cref="OnGuildMemberAdded"/>.
		/// </summary>
		/// <remarks>
		/// Diffed against <see cref="readMembers"/> rather than taken from the collection's change list: the whole roster can
		/// arrive with no change list at all.
		/// </remarks>
		private void ReadMembers(GuildControllerComponent component, bool isChange)
		{
			IReadOnlyDictionary<long, GuildAddEntry> members = component.Members.Values;

			removedRows.Clear();
			foreach (long key in readMembers.Keys)
			{
				if (!members.ContainsKey(key))
				{
					removedRows.Add(key);
				}
			}
			changedMembers.Clear();
			foreach (KeyValuePair<long, GuildAddEntry> member in members)
			{
				if (readMembers.TryGetValue(member.Key, out GuildAddEntry held) && SameRow(held, member.Value))
				{
					continue;
				}
				changedMembers.Add(member.Value);
			}
			if (isChange && removedRows.Count == 0 && changedMembers.Count == 0)
			{
				return;
			}

			for (int i = 0; i < removedRows.Count; ++i)
			{
				readMembers.Remove(removedRows[i]);
			}

			if (!isChange)
			{
				HashSet<long> newIds = new HashSet<long>(members.Count);
				foreach (KeyValuePair<long, GuildAddEntry> member in members)
				{
					newIds.Add(member.Key);
				}
				OnValidateGuildMembers?.Invoke(newIds);
			}
			else
			{
				for (int i = 0; i < removedRows.Count; ++i)
				{
					OnRemoveGuildMember?.Invoke(removedRows[i]);
				}
			}
			removedRows.Clear();

			for (int i = 0; i < changedMembers.Count; ++i)
			{
				GuildAddEntry member = changedMembers[i];
				readMembers[member.CharacterID] = member;
				OnAddGuildMember?.Invoke(readGuildID, member);
				OnGuildMemberAdded?.Invoke(member.CharacterID);
			}
			changedMembers.Clear();
		}

		/// <summary>True when two roster rows say the same thing.</summary>
		private static bool SameRow(GuildAddEntry a, GuildAddEntry b)
		{
			return a.CharacterID == b.CharacterID &&
				a.RankOrder == b.RankOrder &&
				a.Location == b.Location &&
				a.RaceID == b.RaceID &&
				a.PublicNote == b.PublicNote &&
				a.OfficerNote == b.OfficerNote &&
				a.LastOnlineUnixSeconds == b.LastOnlineUnixSeconds;
		}

		/// <summary>
		/// Client: raises the guild's descriptive text, as the info broadcast did, once the server has written it.
		/// </summary>
		/// <remarks>
		/// Kept on the controller as well as raised (<see cref="InfoGuildID"/>, <see cref="MessageOfTheDay"/>): the chat panel
		/// is usually bound after it arrives, reads the stored values when it binds and listens for changes after.
		/// </remarks>
		private void ReadInfo(GuildControllerComponent component)
		{
			long infoGuildID = component.InfoGuildID.Value;
			if (infoGuildID < 1)
			{
				return;
			}
			InfoGuildID = infoGuildID;
			MessageOfTheDay = component.MessageOfTheDay.Value ?? string.Empty;
			OnReceiveGuildInfo?.Invoke(infoGuildID, component.Name.Value ?? string.Empty, component.Notice.Value ?? string.Empty, MessageOfTheDay);
		}

		/// <summary>Client: raises the guild's activity log, newest first, as the log broadcast did.</summary>
		private void ReadLog(GuildControllerComponent component)
		{
			IReadOnlyList<GuildLogEntry> log = component.Log.Values;
			GuildLogEntry[] entries = new GuildLogEntry[log.Count];
			for (int i = 0; i < log.Count; ++i)
			{
				entries[i] = log[i];
			}
			OnReceiveGuildLog?.Invoke(entries);
		}

		/// <summary>
		/// Client: takes the creation fee the server stated. Issue #186.
		/// </summary>
		/// <remarks>
		/// Kept on the controller as well as raised, because the guild panel is usually bound
		/// after this arrives: it reads the stored values when it binds and listens for changes
		/// after.
		/// </remarks>
		private void ReadCreationCost(GuildControllerComponent component)
		{
			CreationCostCurrencyTemplateID = component.CreationCostCurrencyTemplateID.Value;
			CreationCost = component.CreationCost.Value;
			OnReceiveGuildCreationCost?.Invoke(CreationCostCurrencyTemplateID, CreationCost);
		}

#if !UNITY_SERVER
		/// <summary>
		/// Client: the character started, after the UI bound to it. Shows the guild on the nameplate, which the guild ID may
		/// have been read before; and on the owning client registers the guild messages and raises the guild state again from
		/// the start, because this part's system may have linked, and its state been read, before anything was listening.
		/// </summary>
		public override void OnStartCharacter()
		{
			base.OnStartCharacter();

			if (!base.IsOwner)
			{
				if (PlayerCharacter != null && ID != 0)
				{
					IGuildController.OnReadID?.Invoke(ID, PlayerCharacter);
				}
				return;
			}

			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GuildInviteBroadcast>(OnClientGuildInviteBroadcastReceived);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GuildResultBroadcast>(OnClientGuildResultBroadcastReceived);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GuildDirectoryBroadcast>(OnClientGuildDirectoryBroadcastReceived);
			NucleusUnity.CoreManager.MessageManager.RegisterMessageHandler<GuildApplicationListBroadcast>(OnClientGuildApplicationListBroadcastReceived);

			readGuildID = 0;
			readMembers.Clear();
			ReadGuild(ulong.MaxValue);

			// A guild read again above re-read the nameplate already; no guild clears its row.
			if (readGuildID == 0 && PlayerCharacter != null)
			{
				IGuildController.OnReadID?.Invoke(0, PlayerCharacter);
			}
		}

		/// <summary>
		/// Called when the character stops. Unregisters guild message handlers on the owning client.
		/// </summary>
		public override void OnStopCharacter()
		{
			base.OnStopCharacter();

			if (base.IsOwner)
			{
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GuildInviteBroadcast>(OnClientGuildInviteBroadcastReceived);
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GuildResultBroadcast>(OnClientGuildResultBroadcastReceived);
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GuildDirectoryBroadcast>(OnClientGuildDirectoryBroadcastReceived);
				NucleusUnity.CoreManager.MessageManager.UnregisterMessageHandler<GuildApplicationListBroadcast>(OnClientGuildApplicationListBroadcastReceived);
			}
		}

		/// <summary>
		/// When the character receives an invitation to join a guild.
		/// *Note* msg.targetClientID should be our own connection Id but it doesn't matter if it changes. Server has authority.
		/// </summary>
		public void OnClientGuildInviteBroadcastReceived(in MessageContext context, GuildInviteBroadcast msg)
		{
			OnReceiveGuildInvite?.Invoke(msg.InviterCharacterID);
		}

		/// <summary>
		/// Handles a guild result broadcast from the server (e.g., creation success, name taken).
		/// </summary>
		/// <param name="msg">The guild result broadcast message.</param>
		/// <param name="context">The message context.</param>
		public void OnClientGuildResultBroadcastReceived(in MessageContext context, GuildResultBroadcast msg)
		{
			OnReceiveGuildResult?.Invoke(msg.Result);
		}

		/// <summary>
		/// Handles a page of the recruitment directory.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The directory broadcast message.</param>
		public void OnClientGuildDirectoryBroadcastReceived(in MessageContext context, GuildDirectoryBroadcast msg)
		{
			OnReceiveGuildDirectory?.Invoke(msg.Entries != null ? msg.Entries.ToArray() : Array.Empty<GuildDirectoryEntry>());
		}

		/// <summary>
		/// Handles the guild's pending application queue.
		/// </summary>
		/// <param name="context">The message context.</param>
		/// <param name="msg">The application list broadcast message.</param>
		/// <remarks>
		/// Only ever delivered to a client whose rank holds <c>ManageApplications</c> — the server
		/// does not send the queue to anybody else, so there is nothing to filter here.
		/// </remarks>
		public void OnClientGuildApplicationListBroadcastReceived(in MessageContext context, GuildApplicationListBroadcast msg)
		{
			OnReceiveGuildApplications?.Invoke(msg.Entries != null ? msg.Entries.ToArray() : Array.Empty<GuildApplicationEntry>());
		}
#endif

	}

	/// <summary>
	/// The guild state only a character's owner receives (<see cref="GuildController"/>): what the add, add-multiple,
	/// roster delta, rank list, info, recruitment info, log and creation cost broadcasts carried.
	/// </summary>
	/// <remarks>
	/// The server writes it. The controlling client could otherwise write a member of a system it controls, so every
	/// client write is rejected.
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class GuildControllerOwnerComponent : NetworkComponent,
		IMemberWriteValidator<byte>,
		IMemberWriteValidator<int>,
		IMemberWriteValidator<long>,
		IMemberWriteValidator<bool>,
		IMemberWriteValidator<string>,
		ICollectionWriteValidator<NetworkDictionaryMember<long, GuildAddEntry>, Dictionary<long, GuildAddEntry>>,
		ICollectionWriteValidator<NetworkListMember<GuildRankEntry>, List<GuildRankEntry>>,
		ICollectionWriteValidator<NetworkListMember<GuildLogEntry>, List<GuildLogEntry>>
	{
		/// <summary>The guild's roster: member character ID to the member's row, officer notes filtered for the owner.</summary>
		public readonly NetworkDictionaryMember<long, GuildAddEntry> Members = new();

		/// <summary>The guild's rank ladder, ordered by rank order ascending.</summary>
		public readonly NetworkListMember<GuildRankEntry> Ranks = new();

		/// <summary>The character's own rank order on the ladder.</summary>
		public readonly NetworkMember<byte> RankOrder = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The character's own permission mask, as computed by the server.</summary>
		public readonly NetworkMember<long> Permissions = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The highest rank order that exists in the guild — the leader's seat.</summary>
		public readonly NetworkMember<byte> LeaderRankOrder = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild the text below describes; 0 until the server has written it.</summary>
		public readonly NetworkMember<long> InfoGuildID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild's display name.</summary>
		public readonly NetworkMember<string> Name = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild's notice text.</summary>
		public readonly NetworkMember<string> Notice = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild's message of the day.</summary>
		public readonly NetworkMember<string> MessageOfTheDay = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild's own recruitment advertisement text.</summary>
		public readonly NetworkMember<string> Blurb = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The advertisement's comma-separated tags.</summary>
		public readonly NetworkMember<string> Tags = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Whether the guild is listed in the recruitment directory.</summary>
		public readonly NetworkMember<bool> IsRecruiting = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild's recent activity log, newest first, as the owner last asked for it.</summary>
		public readonly NetworkListMember<GuildLogEntry> Log = new();

		/// <summary>Template ID of the currency attribute founding a guild is paid in, or 0 for no fee. Issue #186.</summary>
		public readonly NetworkMember<int> CreationCostCurrencyTemplateID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The guild creation fee, or 0 for none.</summary>
		public readonly NetworkMember<long> CreationCost = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<byte> networkMember, byte proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<long> networkMember, long proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<string> networkMember, string proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<long, GuildAddEntry> networkMember, Dictionary<long, GuildAddEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<GuildRankEntry> networkMember, List<GuildRankEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkListMember<GuildLogEntry> networkMember, List<GuildLogEntry> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// A character's guild (<see cref="GuildController"/>): the guild ID every observer holds (nameplates, the harm rule),
	/// which the payload and the identity broadcast carried, over the owner's layer.
	/// </summary>
	/// <remarks>The server writes it; client writes are rejected (<see cref="GuildControllerOwnerComponent"/>'s validators).</remarks>
	public partial class GuildControllerComponent : GuildControllerOwnerComponent
	{
		/// <summary>The guild's ID; 0 when the character is in no guild.</summary>
		public readonly NetworkMember<long> ID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);
	}
}