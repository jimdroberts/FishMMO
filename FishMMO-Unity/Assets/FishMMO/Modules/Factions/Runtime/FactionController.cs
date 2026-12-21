using Nucleus.Components;
using Nucleus.Connections;
using Nucleus.Managers.NetworkLoop;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Shared.Core;
using FactionControllerOwnerComponentFlags = FishMMO.Shared.FactionControllerOwnerComponent.FactionControllerOwnerComponentFlags;
using FactionControllerObserverComponentFlags = FishMMO.Shared.FactionControllerObserverComponent.FactionControllerObserverComponentFlags;
using FactionControllerComponentFlags = FishMMO.Shared.FactionControllerComponent.FactionControllerComponentFlags;

namespace FishMMO.Shared
{
	/// <summary>
	/// Controls faction reputation, alliance grouping, and relationship queries for a character.
	/// Its standings reach the owner and observers as the members of its component (<see cref="FactionControllerComponent"/>).
	/// </summary>
	public class FactionController : CharacterPart<FactionControllerComponent>, IFactionStandings
	{
#if UNITY_SERVER
		/// <summary>
		/// Whether this controller currently holds the tick registration (<see cref="FlushTickStep"/>) that watches for the
		/// end of a fight.
		/// </summary>
		/// <remarks>
		/// The registration belongs to the held kills, not to the lifetime: it is taken when kills wait for a fight to end
		/// and dropped as soon as they are settled. A settled character — which is nearly every character, nearly all of the
		/// time — then costs no per-tick callback at all.
		/// </remarks>
		private bool flushTickSubscribed;

		/// <summary>The tick registration (<see cref="TimeManager_OnTick"/>), made on first use.</summary>
		private FlushTickStep flushTickStep;
#endif

		/// <summary>
		/// The standings this character has EARNED, keyed by template ID: every standing that differs from what its baseline
		/// faction's relations give it (<see cref="BaselineFaction"/>). Every other standing is that relation, worked out on
		/// demand (<see cref="GetStanding(FactionTemplate)"/>), so a character holds rows only for what it has done.
		/// </summary>
		private Dictionary<int, Faction> factions = new Dictionary<int, Faction>(FishMMO.Core.KeyComparers.Int);

		/// <summary>What kills have done to this character's name with each group of factions, by <see cref="FactionKinTemplate.ID"/>.</summary>
		private readonly Dictionary<int, FactionGroupStanding> groupStandings = new Dictionary<int, FactionGroupStanding>(FishMMO.Core.KeyComparers.Int);

		/// <summary>Groups whose number has moved since <see cref="AnnounceGroups"/> last ran, and those of them whose coarse number did.</summary>
		private readonly List<FactionKinTemplate> movedGroups = new List<FactionKinTemplate>();
		private readonly List<FactionKinTemplate> steppedGroups = new List<FactionKinTemplate>();

		/// <summary>True while kills wait for the fight to end (<see cref="SettleKills"/>).</summary>
		private bool killsHeld;

		/// <summary>The non-race faction an NPC fights for instead of its race's (see <see cref="SetAllegiance"/>); null for none.</summary>
		private FactionTemplate allegiance;

		/// <summary>The faction whose relations are this character's unearned standings; see <see cref="BaselineFaction"/>.</summary>
		private FactionTemplate baselineFaction;

		/// <summary>
		/// If true, this character is aggressive and will treat others as enemies regardless of faction standing.
		/// </summary>

		[Header("ECA - Faction")]
		[Tooltip("Triggers invoked when a faction standing changes for this character.")]
		[SerializeField]
		private List<Trigger> onFactionChangeTriggers = new List<Trigger>();

		/// <inheritdoc />
		public List<Trigger> OnFactionChangeTriggers => onFactionChangeTriggers;

		/// <summary>
		/// Gets or sets whether the character is aggressive (treats others as enemies).
		/// </summary>
		public bool IsAggressive => Character is NPC npc && npc.IsAggressive;

		/// <summary>
		/// How long the aggression toggle stays locked on after the character, with aggression on, hits or kills anything, or
		/// is hit by anything. Every such hit starts the full time again.
		/// </summary>
		/// <remarks>
		/// Without it a player could strike a neutral, turn aggression off, and be beyond the reach of its retaliation (an
		/// NPC may only harm an enemy or a player whose aggression is on), or start a fight with aggression on and drop it the
		/// moment the fight turned.
		/// </remarks>
		public const float AggressionLockSeconds = 300f;

		/// <summary>Attack casts refused at one character (only aggression would have let them land) that turn aggression on.</summary>
		public const int AutoAggressionAttacks = 3;

		/// <summary>Seconds within which the <see cref="AutoAggressionAttacks"/> casts must fall.</summary>
		public const float AutoAggressionWindowSeconds = 10f;

		/// <summary>
		/// How far the server's lock may run ahead of what the owner was last sent before it is sent again: a lock refreshed by
		/// every hit of a long fight is sent at most this often, not per hit. The owner's countdown is at most this short.
		/// </summary>
		public const float AggressionLockSyncSlackSeconds = 5f;

		/// <summary>
		/// The player's aggression toggle: written only by the server, read by the owner and every observer (and by a player
		/// who arrives later), so every peer applies the same harm rule (<see cref="HarmRule"/>) and draws the same
		/// nameplate.
		/// </summary>
		/// <remarks>
		/// Was a SyncVar; a part has none. It is <see cref="FactionControllerComponent.AggressionEnabled"/>, which every
		/// observer receives (so a later arrival has it) with each change.
		/// </remarks>
		private bool aggressionEnabled;

		/// <summary>When, in <see cref="Time.time"/>, this character last refreshed its aggression lock (see <see cref="RefreshAggressionLock"/>).</summary>
		private float lastAggressiveHarm = float.NegativeInfinity;

		/// <summary>
		/// The server's lock end as a tick, for the owner's countdown: a hit TAKEN refreshes the lock too, and only the server
		/// sees those. Owner-only, and sent only when it moved by <see cref="AggressionLockSyncSlackSeconds"/> or more.
		/// </summary>
		/// <remarks>Was an owner-only SyncVar: now <see cref="FactionControllerOwnerComponent.AggressionLockedUntilTick"/>.</remarks>
		private uint aggressionLockedUntilTick;

		/// <summary>Server: refused attack casts counting toward turning aggression on (see <see cref="NoteRefusedAttack"/>).</summary>
		private AggressionProvocation provocation;

		/// <inheritdoc />
		public bool AggressionEnabled => aggressionEnabled;

		/// <summary>Raised on every peer when the toggle changes: the character and its new state.</summary>
		public static event Action<ICharacter, bool> OnAggressionChanged;

		/// <summary>Seconds until the toggle may be turned off (0 when it may now).</summary>
		/// <remarks>
		/// The server's own clock on the server. On the owner, the later of its own prediction (its hits) and the server's
		/// last word (which also counts hits it took).
		/// </remarks>
		public float AggressionLockRemaining
		{
			get
			{
				float local = Mathf.Max(0f, lastAggressiveHarm + AggressionLockSeconds - Time.time);
				NetworkLoopManager networkLoopManager = NetworkLoopManager;
				// The lock end is a server tick, so the owner measures it against its estimate of the server's tick.
				if (IsServerStarted || networkLoopManager == null || !NetworkManager.TryGetServerTick(out uint now))
				{
					return local;
				}
				uint until = aggressionLockedUntilTick;
				int left = until == 0u ? 0 : (int)(until - now);
				return left > 0 ? Mathf.Max(local, (float)networkLoopManager.TicksToTime((uint)left)) : local;
			}
		}

		/// <summary>
		/// Restarts the full <see cref="AggressionLockSeconds"/>: this character, with aggression on, hit or killed something
		/// or was hit (run where the hit is applied; see <see cref="HarmRule.Allows"/>).
		/// </summary>
		public void RefreshAggressionLock()
		{
			lastAggressiveHarm = Time.time;
			NetworkLoopManager networkLoopManager = NetworkLoopManager;
			if (!IsServerStarted || networkLoopManager == null)
			{
				return;
			}
			uint until = networkLoopManager.Tick + networkLoopManager.TimeToTicks(AggressionLockSeconds);
			uint synced = aggressionLockedUntilTick;
			uint slack = networkLoopManager.TimeToTicks(AggressionLockSyncSlackSeconds);
			if (synced == 0u || (int)(until - synced) >= (int)slack)
			{
				aggressionLockedUntilTick = until;
				SendLockToOwner();
			}
		}

		/// <summary>
		/// Server: an attack cast of this player's was refused at <paramref name="target"/>, and only aggression would have
		/// let it land. <see cref="AutoAggressionAttacks"/> different casts at the same character within
		/// <see cref="AutoAggressionWindowSeconds"/> turn aggression on: attacking a neutral on purpose is choosing to fight it.
		/// </summary>
		/// <param name="target">The character the cast struck (its principal, for a pet).</param>
		/// <param name="castKey">Identifies the cast, so the projectiles or ticks of one cast count once.</param>
		public void NoteRefusedAttack(ICharacter target, long castKey)
		{
			if (!IsServerStarted || target == null || aggressionEnabled)
			{
				return;
			}
			if (provocation.Note(target.ID, castKey, Time.time, AutoAggressionAttacks, AutoAggressionWindowSeconds))
			{
				TrySetAggression(true, out _);
			}
		}

		/// <summary>
		/// Server: sets the toggle when the rules allow it. False, with the seconds left, when turning it off is still locked
		/// by a recent aggressive hit.
		/// </summary>
		public bool TrySetAggression(bool enabled, out float lockedSeconds)
		{
			lockedSeconds = 0f;
			if (!IsServerStarted || aggressionEnabled == enabled)
			{
				return IsServerStarted;
			}
			if (!enabled && AggressionLockRemaining > 0f)
			{
				lockedSeconds = AggressionLockRemaining;
				return false;
			}
			SetAggressionState(enabled);
			return true;
		}

		/// <summary>
		/// Applies a new toggle state, raises <see cref="OnAggressionChanged"/>, and on the server writes it to the component,
		/// which carries it to the owner and every observer.
		/// </summary>
		private void SetAggressionState(bool enabled)
		{
			if (aggressionEnabled == enabled)
			{
				return;
			}
			aggressionEnabled = enabled;
			OnAggressionChanged?.Invoke(Character, enabled);
			FactionControllerComponent component = base.Component;
			if (component != null && base.IsStarted(NetworkRole.Server))
			{
				component.AggressionEnabled.Value = enabled;
			}
		}

		/// <summary>Server: writes the owner's lock end (only the server sees a hit taken).</summary>
		private void SendLockToOwner()
		{
			FactionControllerComponent component = base.Component;
			if (component != null && base.IsStarted(NetworkRole.Server))
			{
				component.AggressionLockedUntilTick.Value = aggressionLockedUntilTick;
			}
		}

		/// <summary>
		/// The standings this character has earned (see <see cref="factions"/>), keyed by template ID.
		/// </summary>
		public Dictionary<int, Faction> Factions { get { return factions; } }

		/// <inheritdoc />
		public Dictionary<int, FactionGroupStanding> GroupStandings => groupStandings;

		/// <summary>The character's race (a player's, or the NPC's own; see <see cref="FishMMO.Shared.RaceTemplate.Of"/>).</summary>
		public RaceTemplate RaceTemplate => RaceTemplate.Of(Character);

		/// <summary>The race's own faction (<see cref="FactionTemplate.InitialFor"/>), or null.</summary>
		public FactionTemplate RaceFaction => FactionTemplate.InitialFor(RaceTemplate);

		/// <summary>The non-race faction this NPC fights for instead of its race's, or null.</summary>
		public FactionTemplate Allegiance => allegiance;

		/// <inheritdoc />
		public CachedScriptableObject AllegianceTemplate => allegiance;

		/// <summary>
		/// The faction this character fights for and is judged as: its allegiance if it has one, else its race's own. Killing
		/// it costs standing with this faction (<see cref="AdjustFaction"/>); NPCs of one faction are one side.
		/// </summary>
		public FactionTemplate OwnFaction => allegiance != null ? allegiance : RaceFaction;

		/// <summary>The faction <see cref="factionName"/> was read from: reading an asset's name allocates, so it is read once.</summary>
		private FactionTemplate factionNameOf;
		private string factionName;

		/// <inheritdoc />
		public string FactionName
		{
			get
			{
				FactionTemplate own = OwnFaction;
				if (!ReferenceEquals(own, factionNameOf))
				{
					factionNameOf = own;
					factionName = own != null ? own.Name : null;
				}
				return factionName;
			}
		}

		/// <summary>
		/// The faction whose relations give this character every standing it has not earned: an NPC's own faction, a
		/// player's race faction, a pet's owner's (copied with the owner's standings).
		/// </summary>
		public FactionTemplate BaselineFaction => baselineFaction != null ? baselineFaction : OwnFaction;

		/// <summary>The side as last built; null when a standing has changed since (see <see cref="Side"/>).</summary>
		private volatile FactionSide side;

		/// <inheritdoc />
		public FactionSide Side
		{
			get
			{
				FactionSide current = side;
				if (current == null || !current.IsCurrent)
				{
					side = current = FactionSide.Of(BaselineFaction, factions, groupStandings);
				}
				return current;
			}
		}

		/// <summary>True when every standing is derived (an ordinary NPC): nothing is earned, stored or sent.</summary>
		public bool HasOwnStandings => !FactionsAreTemplateDerived;

		/// <inheritdoc />
		public int StandingToward(IFactionController other)
		{
			return other is IFactionStandings theirs ? GetStanding(theirs.OwnFaction) : 0;
		}

		/// <inheritdoc />
		public int StandingTowardRace(RaceTemplate race)
		{
			return race != null ? GetStanding(FactionTemplate.InitialFor(race)) : 0;
		}

		/// <summary>
		/// This character's standing with <paramref name="faction"/>: the earned row if it has one, else its baseline
		/// faction's relation (<see cref="FactionRelations.BaselineStanding"/>); and its number with the faction's group on top.
		/// </summary>
		public int GetStanding(FactionTemplate faction)
		{
			if (faction == null)
			{
				return 0;
			}
			int own = factions.TryGetValue(faction.ID, out Faction earned)
				? earned.Value
				: FactionRelations.BaselineStanding(BaselineFaction, faction);
			return (own + GroupValue(faction)).Clamp(FactionTemplate.Minimum, FactionTemplate.Maximum);
		}

		/// <summary>This character's number with the group <paramref name="faction"/> belongs to; 0 for none.</summary>
		private int GroupValue(FactionTemplate faction)
		{
			return groupStandings.Count > 0 && faction.Kin != null && groupStandings.TryGetValue(faction.Kin.ID, out FactionGroupStanding standing)
				? standing.Value
				: 0;
		}

		/// <summary>This character's standing with the faction <paramref name="templateID"/> names (0 for an unknown ID).</summary>
		public int GetStanding(int templateID)
		{
			return GetStanding(FactionTemplate.Get<FactionTemplate>(templateID));
		}

		/// <summary>
		/// Swears an NPC to a non-race faction (brigands, corsairs...) before it spawns: it fights for that faction instead of
		/// its race's, and a kill of it moves standing with that faction. The spawner sets it from the spawn entry; the
		/// component carries it to clients. Null (or anything that is not a faction) clears it.
		/// </summary>
		public void SetAllegiance(CachedScriptableObject faction)
		{
			allegiance = faction as FactionTemplate;
			side = null;
			if (FactionsAreTemplateDerived)
			{
				baselineFaction = null;
			}
			WriteStandings();
		}

		/// <summary>A spawner overrode the NPC's race before its spawn: its derived standings follow the new race.</summary>
		private void Npc_RaceChanged(NPC npc)
		{
			if (FactionsAreTemplateDerived)
			{
				InitializeTemplateFactions();
			}
		}

		/// <summary>
		/// True while this character's standings are all DERIVED (an ordinary NPC): it has earned nothing, so every standing
		/// is its own faction's relation and nothing about them is stored or sent.
		/// </summary>
		/// <remarks>
		/// <para>
		/// This is the difference between the two kinds of character in the faction system. A player earns standings that
		/// change during play and are persisted per character, so they are authored by the server and must travel. An NPC
		/// never changes faction — <see cref="SetFaction"/> and <see cref="Add"/> refuse to move an NPC's standing on
		/// purpose — so its standings are a pure function of immutable template data that every peer already holds.
		/// </para>
		/// <para>
		/// A pet is the exception: <see cref="CopyFrom"/> installs its owner's standings, which are not derivable from any
		/// template, so copying clears this flag and the rows travel like a player's.
		/// </para>
		/// </remarks>
		public bool FactionsAreTemplateDerived { get; private set; }

		/// <summary>
		/// Makes every standing derived from this character's own faction (an NPC's): no earned rows. Runs on every peer,
		/// from <see cref="InitializeOnce"/> on the server and from <see cref="ReadStandings"/> on a client.
		/// </summary>
		public void InitializeTemplateFactions()
		{
			factions.Clear();
			ClearGroups();
			side = null;
			baselineFaction = null;
			FactionsAreTemplateDerived = true;
			WriteStandings();
		}

		/// <summary>Forgets every group number and any kills still held.</summary>
		private void ClearGroups()
		{
			groupStandings.Clear();
			movedGroups.Clear();
			steppedGroups.Clear();
			killsHeld = false;
			StopAwaitingDungeon();
		}

		/// <summary>
		/// Seeds an NPC's derived roster as soon as the character is assembled, before any network
		/// activity, so the server holds the same table a client will build for itself.
		/// </summary>
		public override void InitializeOnce()
		{
			base.InitializeOnce();

			if (Character is NPC npc)
			{
				npc.RaceChanged -= Npc_RaceChanged;
				npc.RaceChanged += Npc_RaceChanged;
				InitializeTemplateFactions();
			}
		}

#if UNITY_SERVER
		/// <summary>
		/// Server: the opening values of the faction state, which the spawn payload carried. The character forwards its
		/// server start, after this part's own system has started.
		/// </summary>
		public override void OnStartServer()
		{
			base.OnStartServer();
			WriteStandings();
			AwaitDungeon();
		}

		/// <summary>
		/// Drops the tick registration.
		/// </summary>
		public override void OnStopServer()
		{
			base.OnStopServer();

			UnsubscribeFromFlushTick();
			StopAwaitingDungeon();
		}

		/// <summary>
		/// Takes the tick registration if it is not already held.
		/// </summary>
		private void SubscribeToFlushTick()
		{
			if (flushTickSubscribed)
			{
				return;
			}

			// Null on a controller that has never been spawned: a pooled instance before its first spawn, or a test.
			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			if (networkLoopManager == null)
			{
				return;
			}

			flushTickStep ??= new FlushTickStep { Controller = this };
			networkLoopManager.RegisterNetworkLoopStepCallbacks(flushTickStep);
			flushTickSubscribed = true;
		}

		/// <summary>
		/// Drops the tick registration if it is held. Idempotent.
		/// </summary>
		private void UnsubscribeFromFlushTick()
		{
			if (!flushTickSubscribed)
			{
				return;
			}

			flushTickSubscribed = false;

			NetworkLoopManager networkLoopManager = base.NetworkLoopManager;
			if (networkLoopManager != null)
			{
				networkLoopManager.UnregisterNetworkLoopStepCallbacks(flushTickStep);
			}
		}

		/// <summary>
		/// Called on each tick while kills are held: settles them once the fight is over, then hands the registration back.
		/// </summary>
		private void TimeManager_OnTick()
		{
			if (killsHeld && !IsInFight)
			{
				SettleKills();
			}

			if (!killsHeld)
			{
				UnsubscribeFromFlushTick();
			}
		}

		/// <summary>Calls <see cref="TimeManager_OnTick"/> on each tick (<see cref="NetworkLoopSteps.EarlyFixedUpdate"/>, FishNet's <c>OnTick</c>).</summary>
		private sealed class FlushTickStep : INetworkLoopStepCallback
		{
			public FactionController Controller;

			public NetworkLoopSteps GetNetworkLoopSteps() => NetworkLoopSteps.EarlyFixedUpdate;

			public void OnNetworkLoopStep(NetworkLoopSteps networkLoopStep, StepDelta stepDelta) => Controller.TimeManager_OnTick();
		}
#endif

		/// <summary>
		/// Server: writes the whole of the faction state to the component, replacing what it held: the opening values, and
		/// after anything that replaces the standings wholesale (<see cref="CopyFrom"/>, <see cref="SetAllegiance"/>,
		/// <see cref="InitializeTemplateFactions"/>).
		/// </summary>
		/// <remarks>
		/// A derived roster (every ordinary NPC) writes no rows: every peer builds it from the same template. Owned standings
		/// (a player's earned rows, a pet's copy of its owner's) are written twice over, on the two terms the two audiences
		/// consume: the exact rows and group numbers for the owner, the sign of each row and the coarse number of each group
		/// for everyone else (see <see cref="WriteRow"/>).
		/// </remarks>
		private void WriteStandings()
		{
			FactionControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server))
			{
				return;
			}

			component.AllegianceID.Value = allegiance != null ? allegiance.ID : 0;
			component.AggressionEnabled.Value = aggressionEnabled;
			component.AggressionLockedUntilTick.Value = aggressionLockedUntilTick;
			component.FactionsAreTemplateDerived.Value = FactionsAreTemplateDerived;
			FactionTemplate baseline = FactionsAreTemplateDerived ? null : BaselineFaction;
			component.BaselineFactionID.Value = baseline != null ? baseline.ID : 0;

			component.Factions.Clear();
			component.FactionSigns.Clear();
			component.GroupStandings.Clear();
			component.GroupSteps.Clear();
			if (FactionsAreTemplateDerived)
			{
				return;
			}

			foreach (KeyValuePair<int, Faction> faction in factions)
			{
				WriteRow(faction.Key);
			}
			FactionRelations.Snapshot table = FactionRelations.Current();
			foreach (FactionGroupStanding standing in groupStandings.Values)
			{
				WriteGroup(standing, table);
			}
		}

		/// <summary>
		/// Server: writes one earned row to the component: the exact standing for the owner, its sign for everyone else.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>A sign, not a value, for observers.</b> The sign is the whole of what an observer consumes: the only
		/// observer-side reader of a peer's factions is <see cref="GetAllianceLevel"/>, which asks which band the peer's
		/// standing is in. <c>UITKFactions</c> renders only the local character's rows, and refuses any other character's by
		/// identity.
		/// </para>
		/// <para>
		/// <b>Why that matters.</b> Every mob kill credits standing, so the exact integer used to go out reliably to every
		/// observer on every reputation tick to be reduced to a band on arrival, and it handed a packet-inspecting client a
		/// peer's precise progression. A member discards a write of the value it already holds, so the sign reaches
		/// observers only when a standing actually crosses a band, which is when the relationship it describes changes.
		/// </para>
		/// </remarks>
		/// <param name="templateID">The faction's template ID.</param>
		private void WriteRow(int templateID)
		{
			FactionControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || FactionsAreTemplateDerived)
			{
				return;
			}

			if (factions.TryGetValue(templateID, out Faction faction) && faction?.Template != null)
			{
				component.Factions[templateID] = faction.Value;
				component.FactionSigns[templateID] = EncodeStandingSign(faction.Value);
			}
			else
			{
				component.Factions.Remove(templateID);
				component.FactionSigns.Remove(templateID);
			}
		}

		/// <summary>
		/// Server: writes one group's number to the component: exact for the owner, whole steps for everyone else. A number
		/// at zero is what a receiver assumes, so it is removed rather than written (<see cref="Travels"/>).
		/// </summary>
		/// <param name="standing">The group's number.</param>
		/// <param name="table">The groups' places.</param>
		private void WriteGroup(FactionGroupStanding standing, FactionRelations.Snapshot table)
		{
			FactionControllerComponent component = base.Component;
			if (component == null || !base.IsStarted(NetworkRole.Server) || FactionsAreTemplateDerived || standing == null)
			{
				return;
			}
			int place = table.GroupPlace(standing.Group);
			if (place < 0)
			{
				return;
			}

			byte key = (byte)place;
			if (Travels(standing, exact: true, table))
			{
				component.GroupStandings[key] = (short)standing.Value;
			}
			else
			{
				component.GroupStandings.Remove(key);
			}
			if (Travels(standing, exact: false, table))
			{
				component.GroupSteps[key] = (sbyte)standing.Step;
			}
			else
			{
				component.GroupSteps.Remove(key);
			}
		}

		/// <summary>
		/// Subscribes to the component's changes. A receiving client also installs the state the spawn carried at once: its
		/// values arrive before the link.
		/// </summary>
		protected override void OnSystemLinked()
		{
			base.Component.MembersChanged += OnComponentMembersChanged;
			if (!base.IsStarted(NetworkRole.Server))
			{
				ReadStandings();
			}
		}

		/// <summary>Unsubscribes from the component's changes.</summary>
		protected override void OnSystemUnlinked()
		{
			base.Component.MembersChanged -= OnComponentMembersChanged;
		}

		/// <summary>The wholesale members as <see cref="ReadStandings"/> last installed them.</summary>
		private int readAllegianceID;
		private bool readFactionsAreTemplateDerived;
		private int readBaselineFactionID;

		/// <summary>True when a wholesale member differs from what <see cref="ReadStandings"/> last installed.</summary>
		private bool IsWholesaleChanged(FactionControllerComponent component)
		{
			return component.AllegianceID.Value != readAllegianceID ||
				component.FactionsAreTemplateDerived.Value != readFactionsAreTemplateDerived ||
				component.BaselineFactionID.Value != readBaselineFactionID;
		}

		/// <summary>
		/// A client reacts to the faction state arriving: the whole component on a spawn (<see cref="ulong.MaxValue"/>), or a
		/// change the server made. Only what arrived from the wire (<see cref="MemberChangeDirection.Read"/>) is taken; the
		/// server's own writes are raised as <see cref="MemberChangeDirection.Write"/>.
		/// </summary>
		/// <remarks>
		/// Who the character fights for and whose relations its unearned standings are (the allegiance, the baseline, the
		/// derived flag) change only when the standings are replaced wholesale, so a change to any of them, like a spawn, is
		/// a restore of everything. The owner's exact rows and group numbers are reported as the owner's update messages
		/// were; an observer's signs and coarse group numbers are restored, raising nothing.
		/// </remarks>
		private void OnComponentMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection)
		{
			if (memberChangeDirection != MemberChangeDirection.Read)
			{
				return;
			}
			FactionControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			/* A bit below does not prove its member changed. A flagged collection with no changes is restored whole, and the
			 * wholesale members are told by their values, so a bit set for anything else costs at most a silent restore. */
			const ulong wholesaleFlags = (ulong)(FactionControllerComponentFlags.AllegianceID | FactionControllerComponentFlags.FactionsAreTemplateDerived | FactionControllerComponentFlags.BaselineFactionID);
			if (memberFlags == ulong.MaxValue || ((memberFlags & wholesaleFlags) != 0 && IsWholesaleChanged(component)))
			{
				ReadStandings();
				return;
			}

			if ((memberFlags & (ulong)FactionControllerComponentFlags.AggressionEnabled) != 0)
			{
				SetAggressionState(component.AggressionEnabled.Value);
			}
			if ((memberFlags & (ulong)FactionControllerOwnerComponentFlags.AggressionLockedUntilTick) != 0)
			{
				aggressionLockedUntilTick = component.AggressionLockedUntilTick.Value;
			}

			/* The owner's exact numbers, and everyone else's signs and coarse numbers. Chosen by who this peer is rather than
			 * by what arrived. */
			bool isOwner = base.IsOwner;
			const ulong ownerFlags = (ulong)(FactionControllerOwnerComponentFlags.Factions | FactionControllerOwnerComponentFlags.GroupStandings);
			if (isOwner && (memberFlags & ownerFlags) != 0)
			{
				List<KeyValuePair<int, int>> rows = null;
				List<FactionGroupUpdate> groups = null;
				/* A row is never taken away one at a time, so a removal or a clear is the standings replaced wholesale. A
				 * flagged member with no changes was restated whole, which says what it is and not what moved.
				 * Either is restored rather than reported. */
				bool wholesale = false;
				if ((memberFlags & (ulong)FactionControllerOwnerComponentFlags.Factions) != 0)
				{
					IReadOnlyList<NetworkDictionaryChange<int, int>> changes = component.Factions.Changes;
					wholesale = changes.Count == 0;
					for (int i = 0; i < changes.Count; i++)
					{
						NetworkDictionaryChange<int, int> change = changes[i];
						if (change.Operation == NetworkDictionaryOperation.Set)
						{
							rows ??= new List<KeyValuePair<int, int>>(changes.Count);
							rows.Add(new KeyValuePair<int, int>(change.Key, change.Value));
						}
						else
						{
							wholesale = true;
						}
					}
				}
				if ((memberFlags & (ulong)FactionControllerOwnerComponentFlags.GroupStandings) != 0)
				{
					IReadOnlyList<NetworkDictionaryChange<byte, short>> changes = component.GroupStandings.Changes;
					wholesale |= changes.Count == 0;
					for (int i = 0; i < changes.Count; i++)
					{
						NetworkDictionaryChange<byte, short> change = changes[i];
						if (change.Operation == NetworkDictionaryOperation.Clear)
						{
							wholesale = true;
							continue;
						}
						// A removed number went back to zero.
						groups ??= new List<FactionGroupUpdate>(changes.Count);
						groups.Add(new FactionGroupUpdate { Place = change.Key, Value = change.Operation == NetworkDictionaryOperation.Set ? change.Value : (short)0 });
					}
				}
				if (wholesale)
				{
					ReadStandings();
					return;
				}
				ReportChanges(rows, groups);
			}

			if (isOwner)
			{
				return;
			}
			if ((memberFlags & (ulong)FactionControllerObserverComponentFlags.FactionSigns) != 0)
			{
				IReadOnlyList<NetworkDictionaryChange<int, byte>> changes = component.FactionSigns.Changes;
				if (changes.Count == 0)
				{
					ReadStandings();
					return;
				}
				for (int i = 0; i < changes.Count; i++)
				{
					NetworkDictionaryChange<int, byte> change = changes[i];
					if (change.Operation != NetworkDictionaryOperation.Set)
					{
						ReadStandings();
						return;
					}
					/* A SIGN, not a standing (see WriteRow), installed as a stand-in just past the neutral band so this peer
					 * can never end up holding a number that reads as somebody's real reputation. The restore path. */
					SetFaction(change.Key, ObserverStandIn(DecodeStandingSign(change.Value)), true);
				}
			}
			if ((memberFlags & (ulong)FactionControllerObserverComponentFlags.GroupSteps) != 0)
			{
				IReadOnlyList<NetworkDictionaryChange<byte, sbyte>> changes = component.GroupSteps.Changes;
				if (changes.Count == 0)
				{
					ReadStandings();
					return;
				}
				List<FactionGroupUpdate> steps = new List<FactionGroupUpdate>(changes.Count);
				for (int i = 0; i < changes.Count; i++)
				{
					NetworkDictionaryChange<byte, sbyte> change = changes[i];
					if (change.Operation == NetworkDictionaryOperation.Clear)
					{
						ReadStandings();
						return;
					}
					// A removed number went back to zero.
					steps.Add(new FactionGroupUpdate { Place = change.Key, Value = change.Operation == NetworkDictionaryOperation.Set ? change.Value : (short)0 });
				}
				ApplyGroupUpdates(steps, exact: false);
			}
		}

		/// <summary>
		/// Installs the whole of the faction state the component carries: what the spawn payload carried. The restore path:
		/// no per-row event (this runs for every character that comes into range); one event says the whole set changed.
		/// </summary>
		/// <remarks>
		/// The owner receives its exact rows and group numbers, everyone else the sign of each row and the coarse number of
		/// each group (<see cref="FactionControllerComponent"/>), so the owner installs the first and everyone else the second.
		/// </remarks>
		private void ReadStandings()
		{
			FactionControllerComponent component = base.Component;
			if (component == null)
			{
				return;
			}

			readAllegianceID = component.AllegianceID.Value;
			readFactionsAreTemplateDerived = component.FactionsAreTemplateDerived.Value;
			readBaselineFactionID = component.BaselineFactionID.Value;

			factions.Clear();
			ClearGroups();
			side = null;

			int allegianceID = component.AllegianceID.Value;
			allegiance = allegianceID != 0 ? FactionTemplate.Get<FactionTemplate>(allegianceID) : null;

			// The aggression toggle and (owner only, else 0) the lock end. No event: nothing has drawn this character yet.
			aggressionEnabled = component.AggressionEnabled.Value;
			aggressionLockedUntilTick = component.AggressionLockedUntilTick.Value;

			if (component.FactionsAreTemplateDerived.Value)
			{
				/* Nothing else is carried: every standing is the NPC's own faction's relation, worked out from data this peer
				 * already holds. See FactionsAreTemplateDerived. */
				InitializeTemplateFactions();
				IFactionStandings.OnStandingsReloaded?.Invoke(Character);
				return;
			}

			FactionsAreTemplateDerived = false;

			/* Whose relations the unearned standings are: the player's race faction, or (a pet) its owner's. */
			int baselineID = component.BaselineFactionID.Value;
			baselineFaction = baselineID != 0 ? FactionTemplate.Get<FactionTemplate>(baselineID) : null;

			bool exactValues = base.IsOwner;
			if (exactValues)
			{
				foreach (KeyValuePair<int, int> row in component.Factions)
				{
					/* The restore path, not SetFaction: no NPC guard (a pet's copied rows must land) and no events. */
					ApplyFactionValue(row.Key, row.Value);
				}
			}
			else
			{
				foreach (KeyValuePair<int, byte> row in component.FactionSigns)
				{
					ApplyFactionValue(row.Key, ObserverStandIn(DecodeStandingSign(row.Value)));
				}
			}

			/* Then the number with each group: exact for the owner, whole steps for anyone else. */
			FactionRelations.Snapshot table = FactionRelations.Current();
			if (exactValues)
			{
				foreach (KeyValuePair<byte, short> group in component.GroupStandings)
				{
					if (group.Key < table.Groups.Length)
					{
						GroupStandingFor(table.Groups[group.Key]).Value = GroupValueFromWire(group.Value, exact: true);
					}
				}
			}
			else
			{
				foreach (KeyValuePair<byte, sbyte> group in component.GroupSteps)
				{
					if (group.Key < table.Groups.Length)
					{
						GroupStandingFor(table.Groups[group.Key]).Value = GroupValueFromWire(group.Value, exact: false);
					}
				}
			}

			IFactionStandings.OnStandingsReloaded?.Invoke(Character);
		}

		/// <summary>Installs one faction's number from the owner's rows.</summary>
		private void ApplyOwnerUpdate(KeyValuePair<int, int> row)
		{
			FactionTemplate template = FactionTemplate.Get<FactionTemplate>(row.Key);
			if (template != null)
			{
				// The row as the server keeps it, without the group's number, which travels on its own.
				SetRow(template.ID, row.Value);
			}
			else
			{
				Log.Debug("FactionController", $"Faction Template not found while Updating: {row.Key}");
			}
		}

		/// <summary>
		/// Client (owner): installs the numbers of one change and raises <see cref="IFactionStandings.OnStandingsReported"/>
		/// with the difference they made.
		/// </summary>
		private void ReportChanges(IReadOnlyList<KeyValuePair<int, int>> rows, IReadOnlyList<FactionGroupUpdate> groups)
		{
			StandingsReport report = ApplyAndReport(rows, groups, out bool shifted);
			if (shifted)
			{
				IFactionStandings.OnStandingsShifted?.Invoke(Character);
			}
			if (!report.IsEmpty)
			{
				IFactionStandings.OnStandingsReported?.Invoke(Character, report);
			}
		}

		/// <summary>Installs numbers sent to the owner and works out what they changed: the standings before against after.</summary>
		/// <param name="rows">Single factions' numbers, template ID to row; may be null.</param>
		/// <param name="groups">Whole groups' numbers; may be null.</param>
		/// <param name="shifted">Whether a group's number was installed.</param>
		public StandingsReport ApplyAndReport(IReadOnlyList<KeyValuePair<int, int>> rows, IReadOnlyList<FactionGroupUpdate> groups, out bool shifted)
		{
			FactionRelations.Snapshot table = FactionRelations.Current();
			IReadOnlyList<FactionTemplate> all = table.All;
			var before = new int[all.Count];
			for (int i = 0; i < before.Length; i++)
			{
				before[i] = GetStanding(all[i]);
			}
			var groupBefore = new int[table.Groups.Length];
			for (int i = 0; i < groupBefore.Length; i++)
			{
				groupBefore[i] = groupStandings.TryGetValue(table.Groups[i].ID, out FactionGroupStanding held) ? held.Value : 0;
			}

			for (int i = 0; rows != null && i < rows.Count; i++)
			{
				ApplyOwnerUpdate(rows[i]);
			}
			shifted = ApplyGroupUpdates(groups, exact: true);

			var report = new StandingsReport();
			for (int i = 0; i < groupBefore.Length; i++)
			{
				int change = (groupStandings.TryGetValue(table.Groups[i].ID, out FactionGroupStanding held) ? held.Value : 0) - groupBefore[i];
				if (change != 0)
				{
					report.Shifts.Add(new StandingShift(table.Groups[i].Name, change));
				}
			}
			for (int i = 0; i < before.Length; i++)
			{
				int now = GetStanding(all[i]);
				if (now == before[i])
				{
					continue;
				}
				// A faction is named on its own only when the change did: its group says the rest.
				if (rows != null && NamesFaction(rows, all[i].ID))
				{
					report.Shifts.Add(new StandingShift(all[i].Name, now - before[i]));
				}
				FactionAllianceLevel level = FactionRelations.LevelForScore(now);
				if (level != FactionRelations.LevelForScore(before[i]))
				{
					report.Crossings.Add(new StandingCrossing(all[i], level));
				}
			}
			report.Sort();
			return report;
		}

		/// <summary>Whether <paramref name="rows"/> holds a row for the faction <paramref name="templateID"/> names.</summary>
		private static bool NamesFaction(IReadOnlyList<KeyValuePair<int, int>> rows, int templateID)
		{
			for (int i = 0; i < rows.Count; i++)
			{
				if (rows[i].Key == templateID)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Resets the faction state for this character, clearing all standing data.
		/// </summary>
		/// <param name="asServer">Whether the reset is being performed on the server.</param>
		public override void ResetState(bool asServer)
		{
			base.ResetState(asServer);

			Factions.Clear();
			ClearGroups();
			side = null;
			FactionsAreTemplateDerived = false;
			allegiance = null;
			baselineFaction = null;

			lastAggressiveHarm = float.NegativeInfinity;
			provocation = default;
			aggressionLockedUntilTick = 0u;
			aggressionEnabled = false;

#if UNITY_SERVER
			// A pooled instance must not keep ticking for kills it no longer holds.
			UnsubscribeFromFlushTick();
#endif
		}

		/// <summary>
		/// The three-state standing an observer acts on: +1 allied, 0 neutral, -1 hostile. Neutral is the band
		/// <see cref="FactionTemplate.NeutralBand"/> either side of zero, not zero alone.
		/// </summary>
		/// <remarks>
		/// The whole of what a non-owner consumes: two players are judged by which band each of their standings is in
		/// (<see cref="FactionSide"/>), so a copy holding nothing but the sign answers every observer-side
		/// question identically to one holding the real integer.
		/// </remarks>
		/// <param name="value">A standing.</param>
		/// <returns>-1, 0 or +1.</returns>
		public static int StandingSign(int value)
		{
			return value > FactionTemplate.NeutralBand ? 1 : (value < -FactionTemplate.NeutralBand ? -1 : 0);
		}

		/// <summary>
		/// The <see cref="FactionAllianceLevel"/> a standing expresses: above <see cref="FactionTemplate.NeutralBand"/> is
		/// <see cref="FactionAllianceLevel.Ally"/>, within the band either side of zero is <see cref="FactionAllianceLevel.Neutral"/>,
		/// below it is <see cref="FactionAllianceLevel.Enemy"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Spelled out rather than folded through <see cref="StandingSign"/>: that returns
		/// +1 for allied, so <c>StandingSign(value) + 1</c> is the INVERSE mapping — it would name
		/// every ally an enemy, and the enum's own numeric order (<c>Ally</c>, <c>Neutral</c>,
		/// <c>Enemy</c>) is the display order a caller can index an array by.
		/// </para>
		/// <para>
		/// Pure and static so a UI panel can group by it without a live controller.
		/// </para>
		/// </remarks>
		/// <param name="standing">A standing value.</param>
		/// <returns>The alliance level that standing expresses.</returns>
		public static FactionAllianceLevel GetAllianceLevelForStanding(int standing)
		{
			if (standing > FactionTemplate.NeutralBand)
			{
				return FactionAllianceLevel.Ally;
			}
			if (standing < -FactionTemplate.NeutralBand)
			{
				return FactionAllianceLevel.Enemy;
			}
			return FactionAllianceLevel.Neutral;
		}

		/// <summary>
		/// Encodes a standing's sign as the single unsigned byte the observer payload carries:
		/// 0 hostile, 1 neutral, 2 allied.
		/// </summary>
		/// <param name="value">A standing.</param>
		public static byte EncodeStandingSign(int value)
		{
			return (byte)(StandingSign(value) + 1);
		}

		/// <summary>
		/// Decodes an observer sign byte back to a stand-in standing of -1, 0 or +1.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Truth table: 0 → -1, 1 → 0, 2 → +1, anything else → 0.
		/// </para>
		/// <para>
		/// An out-of-range byte reads as NEUTRAL deliberately. The permissive-looking answer is the
		/// hostile one — <see cref="GetAllianceLevel"/> turns "allied with my enemy" into
		/// <c>Enemy</c> — and an unknown relationship must not flash a red marker on a stranger, the
		/// same rule <c>MapRelationshipTracker</c> documents for a character whose faction state has
		/// not arrived.
		/// </para>
		/// <para>
		/// The installed value is ±1 rather than ±<see cref="FactionTemplate.Maximum"/> on purpose: an
		/// observer holds a SIGN, and a number that looks like a real standing would invite somebody
		/// to read one out of it.
		/// </para>
		/// </remarks>
		/// <param name="encoded">The byte from the wire.</param>
		public static int DecodeStandingSign(byte encoded)
		{
			switch (encoded)
			{
				case 0: return -1;
				case 2: return 1;
				default: return 0;
			}
		}

		/// <summary>
		/// The standing an observer installs for a sign: just past the neutral band on the sign's side, zero for neutral.
		/// </summary>
		/// <remarks>
		/// An observer holds a sign, never the real number. It used to install the sign itself (±1), which read correctly
		/// while neutral was exactly zero; with the neutral band (<see cref="FactionTemplate.NeutralBand"/>) ±1 is neutral,
		/// so every observed ally and enemy would have read as neutral. The edge of the band is the smallest value that
		/// still files into the right table, and is plainly not anyone's real reputation.
		/// </remarks>
		/// <param name="sign">-1, 0 or +1 (anything else is clamped to its sign).</param>
		public static int ObserverStandIn(int sign)
		{
			return sign > 0 ? FactionTemplate.NeutralBand + 1 : (sign < 0 ? -(FactionTemplate.NeutralBand + 1) : 0);
		}

		/// <summary>
		/// Whether observers have to be told about a standing that has moved to
		/// <paramref name="currentValue"/>.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Truth table:
		/// <list type="bullet">
		/// <item><description>never sent → true (observers hold nothing for this faction)</description></item>
		/// <item><description>sent, sign unchanged → false (a reputation tick inside one band)</description></item>
		/// <item><description>sent, sign crossed → true</description></item>
		/// </list>
		/// </para>
		/// <para>
		/// Pure so the rule can be tested without a NetworkManager. The component applies the same rule itself: a write
		/// of the sign observers already hold is discarded. See <see cref="WriteRow"/> for why the sign is the whole message.
		/// </para>
		/// </remarks>
		/// <param name="previouslySent">True when observers have already been given a sign for this faction.</param>
		/// <param name="previousSign">The sign they were given; meaningless when <paramref name="previouslySent"/> is false.</param>
		/// <param name="currentValue">The standing now.</param>
		public static bool ObserverNeedsSignUpdate(bool previouslySent, int previousSign, int currentValue)
		{
			return !previouslySent || previousSign != StandingSign(currentValue);
		}


		/// <summary>Whether a group's number is anything to the receiver: one at zero is what they assume.</summary>
		private static bool Travels(FactionGroupStanding standing, bool exact, FactionRelations.Snapshot table)
		{
			return (exact ? standing.Value : standing.Step) != 0 && table.GroupPlace(standing.Group) >= 0;
		}

		/// <summary>
		/// Gives this character (a pet) its owner's standings: the owner's earned rows, and the owner's baseline faction for
		/// every other. Replaces whatever it held.
		/// </summary>
		/// <param name="factionController">The source faction controller to copy from.</param>
		public void CopyFrom(IFactionController factionController)
		{
			if (!(factionController is IFactionStandings source))
			{
				return;
			}
			Factions.Clear();
			ClearGroups();
			side = null;

			/* These standings are the owner's, not this character's race's, so nothing can rederive
			 * them — they have to travel in the component like a player's. */
			FactionsAreTemplateDerived = false;
			baselineFaction = source.BaselineFaction;

			// Keyed by the dictionary key: an entry whose template failed to resolve would NRE on faction.Template.ID.
			foreach (KeyValuePair<int, Faction> faction in source.Factions)
			{
				Factions.Add(faction.Key, faction.Value);
			}
			if (source.GroupStandings != null)
			{
				foreach (KeyValuePair<int, FactionGroupStanding> group in source.GroupStandings)
				{
					groupStandings.Add(group.Key, group.Value);
				}
			}
			WriteStandings();
		}

		/// <summary>
		/// Sets the faction to value.
		/// </summary>
		/// <remarks>
		/// As a change, the standing becomes <paramref name="value"/> whatever the number with the faction's group is: the
		/// row makes up the difference. As a restore (<paramref name="skipEvent"/>), the value is the row itself.
		/// </remarks>
		/// <param name="templateID">The faction template ID to modify.</param>
		/// <param name="value">The new reputation or standing value.</param>
		/// <param name="skipEvent">If true, faction change events will not be invoked.</param>
		public void SetFaction(int templateID, int value, bool skipEvent = false)
		{
			// NPCs don't get faction adjustments. This would make them eventually attack each other.
			if (Character as NPC != null)
			{
				return;
			}

			/* skipEvent doubles as "this is a restore": the load path installs rows the database
			 * already holds and stamps their versions afterwards, and the observer update path on
			 * a client has nothing to persist. Anything else is a change the database has not seen. */
			if (skipEvent)
			{
				ApplyFactionValue(templateID, value);
				return;
			}
			FactionTemplate template = FactionTemplate.Get<FactionTemplate>(templateID);
			SetRow(templateID, value.Clamp(FactionTemplate.Minimum, FactionTemplate.Maximum) - (template != null ? GroupValue(template) : 0));
		}

		/// <summary>Changes a row (the standing before the group's number) and says so: saved, sent, and raised as an event.</summary>
		private void SetRow(int templateID, int value)
		{
			if (Character as NPC != null)
			{
				return;
			}
			Faction faction = ApplyFactionValue(templateID, value);
			if (faction == null)
			{
				return;
			}
			faction.MarkChanged();
			IFactionStandings.OnUpdateFaction?.Invoke(Character, faction);
			Trigger.InvokeAll(onFactionChangeTriggers, new FactionEventData(Character, faction.Template, GetStanding(faction.Template)));
		}

		/// <summary>
		/// Installs a standing without the NPC guard and without events; the server writes it to the component. The restore
		/// path: the component's state arriving, <see cref="CopyFrom"/> and the database load.
		/// </summary>
		/// <param name="templateID">The faction template ID.</param>
		/// <param name="value">The standing to install.</param>
		/// <returns>The faction entry, or null when the template ID is unknown.</returns>
		private Faction ApplyFactionValue(int templateID, int value)
		{
			side = null;
			if (factions.TryGetValue(templateID, out Faction faction))
			{
				faction.Value = value.Clamp(-Faction.RowLimit, Faction.RowLimit);
			}
			else
			{
				faction = new Faction(templateID, value);
				/* Faction resolves its template through the cache in its constructor. A miss is a faction that no longer
				 * exists (a stored row of a retired faction) or a wrong id: keeping it would put a null Template where
				 * everything reads one. Quietly dropped: retired factions' rows are expected after a roster change. */
				if (faction.Template == null)
				{
					Log.Debug("FactionController",
						$"ApplyFactionValue: no FactionTemplate is registered for id {templateID}; the standing was discarded.");
					return null;
				}
				factions.Add(templateID, faction);
			}

			WriteRow(templateID);
			return faction;
		}

		/// <summary>
		/// Adds amount to the faction value (from the current standing, earned or derived).
		/// </summary>
		/// <param name="template">The faction template to adjust.</param>
		/// <param name="amount">The amount to add to the faction standing (can be negative).</param>
		public void Add(FactionTemplate template, int amount = 1)
		{
			// NPCs don't get faction adjustments. This would make them eventually attack each other.
			if (Character as NPC != null)
			{
				return;
			}

			if (template == null || amount == 0)
			{
				return;
			}

			// The first change to an unearned standing starts from the derived one.
			int before = factions.TryGetValue(template.ID, out Faction faction)
				? faction.Value
				: FactionRelations.BaselineStanding(BaselineFaction, template);
			// The standing is held to the scale, so the row is held to what is left of it beside the group's number.
			int group = GroupValue(template);
			int from = (before + group).Clamp(FactionTemplate.Minimum, FactionTemplate.Maximum);
			int after = (int)Math.Max(FactionTemplate.Minimum, Math.Min(FactionTemplate.Maximum, (long)from + amount)) - group;
			if (faction != null)
			{
				faction.Value = after;
			}
			else
			{
				factions.Add(template.ID, faction = new Faction(template.ID, after));
				if (faction.Template == null)
				{
					factions.Remove(template.ID);
					return;
				}
			}
			faction.MarkChanged();
			// The side reads bands only, so most kills leave it as it was.
			if (StandingSign(before) != StandingSign(after))
			{
				side = null;
			}

			WriteRow(template.ID);

			IFactionStandings.OnUpdateFaction?.Invoke(Character, faction);
			Trigger.InvokeAll(onFactionChangeTriggers, new FactionEventData(Character, template, GetStanding(template)));
		}

		/// <summary>
		/// A kill's effect on standing. It moves groups (<see cref="FactionKinTemplate"/>), never single factions: the killer's
		/// name with the victim's group and every ally of it falls, with every enemy of it rises, each by its share of the
		/// relation (<see cref="FactionRelations.KillShift"/>). Who the killer is makes no difference: an orc who kills an orc
		/// rises with the elves as an elf would. A player killed counts as the side they are on now (<see cref="Side"/>), not
		/// as their race: the orc who went over to the elves costs the killer the elves' goodwill.
		/// </summary>
		/// <remarks>
		/// In a fight the kills are only added up; <see cref="SettleKills"/> puts them into effect when it ends, so nobody
		/// changes sides in the middle of one and any number of kills is one message. In a dungeon they count only for
		/// who is there when the run is completed (<see cref="DungeonKillLedger"/>). Arenas and duels move nothing (<see cref="IsSport"/>).
		/// </remarks>
		/// <param name="defenderFactionController">The defender's faction controller to reference.</param>
		/// <param name="alliedPercentToSubtract">Share of the maximum standing the victim's group loses.</param>
		/// <param name="hostilePercentToAdd">Share of the maximum standing a sworn enemy of it gains.</param>
		public void AdjustFaction(IFactionController defenderFactionController, float alliedPercentToSubtract, float hostilePercentToAdd)
		{
			// NPCs don't get faction adjustments. This would make them eventually attack each other.
			if (Character as NPC != null)
			{
				return;
			}
			if (defenderFactionController == null)
			{
				return;
			}
			// Wildlife stands outside the factions (see ResolveAllianceLevel): hunting a deer of an orc-built prefab is not a blow to the horde.
			if (WildlifeRules.RoleOf(defenderFactionController.Character) != WildlifeRole.None)
			{
				return;
			}
			if (IsSport(Character, defenderFactionController.Character))
			{
				return;
			}
			IFactionStandings defender = defenderFactionController as IFactionStandings;
			// Null for anyone judged by one faction: an NPC, and a pet, which has standings but is not a player.
			FactionSide victimSide = defender != null && defender.HasOwnStandings && defender.Character as NPC == null ? defender.Side : null;
			if (victimSide != null && victimSide.Members.Count == 0)
			{
				// An outcast: no side has lost anyone.
				return;
			}
			FactionTemplate victim = victimSide != null ? victimSide.Members[0]
				: defender != null ? defender.OwnFaction
				: FactionTemplate.InitialFor(defenderFactionController.RaceTemplate);
			if (victim == null)
			{
				return;
			}

			int lose = Mathf.RoundToInt(FactionTemplate.Maximum * alliedPercentToSubtract);
			int gain = Mathf.RoundToInt(FactionTemplate.Maximum * hostilePercentToAdd);
			FactionRelations.Snapshot table = FactionRelations.Current();
			int group = table.GroupPlace(victim.Kin);
			bool inDungeon = TryGetDungeonRun(out SceneHandle dungeon);
			if (group < 0 && (victimSide == null || victimSide.Members.Count == 1))
			{
				// A faction in no group (an unfinished asset): its own standing is all there is to move, and a dungeon's
				// tally, which is by group, has no place for it.
				if (!inDungeon)
				{
					Add(victim, -lose);
				}
				return;
			}
			for (int i = 0; i < table.Groups.Length; ++i)
			{
				int shift = victimSide != null
					? victimSide.KillShift(i, lose, gain)
					: FactionRelations.KillShift(table.GroupAt(group, i), lose, gain);
				if (shift == 0)
				{
					continue;
				}
				if (inDungeon)
				{
					DungeonKillLedger.Add(dungeon, Character.ID, table.Groups[i], shift);
				}
				else
				{
					Hold(table.Groups[i], shift);
				}
			}
			if (inDungeon)
			{
				AwaitDungeon();
				return;
			}
			SettleAfterFight();
		}

		/// <summary>Adds a kill's effect on a group to what waits for the end of the fight, and to what a save writes.</summary>
		private void Hold(FactionKinTemplate group, int shift)
		{
			FactionGroupStanding standing = GroupStandingFor(group);
			int before = standing.Settled;
			standing.Pending += shift;
			// Nothing to save at the end of the scale: a veteran's kills would otherwise write the same rows for ever.
			if (standing.Settled != before)
			{
				standing.MarkChanged();
			}
			killsHeld = true;
		}

		/// <summary>Puts the held kills into effect now, or when the fight under way is over.</summary>
		private void SettleAfterFight()
		{
			if (!IsInFight)
			{
				SettleKills();
				return;
			}
#if UNITY_SERVER
			// Watches for the end of the fight; dropped again once the kills are settled.
			SubscribeToFlushTick();
#endif
		}

		/// <summary>Whether this character is in combat, so that its kills wait.</summary>
		private bool IsInFight => Character != null && Character.IsFlagged(CharacterFlags.IsInCombat);

		/// <summary>Whether this character stands in a dungeon that is not completed yet, and in which scene.</summary>
		private bool TryGetDungeonRun(out SceneHandle sceneHandle)
		{
			GameObject body = Character?.GameObject;
			sceneHandle = body != null ? body.scene.handle : SceneHandle.None;
			return DungeonRunRegistry.IsUnderWay(sceneHandle);
		}

		/// <summary>True while this controller is subscribed to <see cref="DungeonRunRegistry.OnCompleted"/>.</summary>
		private bool awaitsDungeon;

		/// <summary>
		/// Listens for the completion of the dungeon this character stands in, if it stands in one. From the spawn and not
		/// only from the first kill: a player back after losing their connection may have made all of theirs before it.
		/// </summary>
		public void AwaitDungeon()
		{
			if (!awaitsDungeon && Character as NPC == null && TryGetDungeonRun(out _))
			{
				awaitsDungeon = true;
				DungeonRunRegistry.OnCompleted += DungeonRuns_OnCompleted;
			}
		}

		private void StopAwaitingDungeon()
		{
			if (awaitsDungeon)
			{
				awaitsDungeon = false;
				DungeonRunRegistry.OnCompleted -= DungeonRuns_OnCompleted;
			}
		}

		/// <summary>The dungeon is completed and this character is there: its kills count now, or once the last fight in it is over.</summary>
		private void DungeonRuns_OnCompleted(SceneHandle sceneHandle)
		{
			GameObject body = Character?.GameObject;
			if (body == null || body.scene.handle != sceneHandle)
			{
				return;
			}
			StopAwaitingDungeon();
			if (!DungeonKillLedger.TryTake(sceneHandle, Character.ID, out Dictionary<FactionKinTemplate, int> tally))
			{
				return;
			}
			foreach (KeyValuePair<FactionKinTemplate, int> entry in tally)
			{
				Hold(entry.Key, entry.Value);
			}
			SettleAfterFight();
		}

		/// <summary>
		/// Whether a kill between two characters is sport and no faction's business: anything in an arena, and the opponents of
		/// a duel (each side's owner, for a pet). Someone else killing a duellist is a kill like any other.
		/// </summary>
		private static bool IsSport(ICharacter killer, ICharacter victim)
		{
			GameObject where = victim?.GameObject;
			if (where != null && ArenaTeamRegistry.IsArena(where.scene.handle))
			{
				return true;
			}
			// A relation that decides a pair's alliance outright is a match between them; party, guild and faction never do.
			return HarmRule.TryResolveAlliance(killer, victim, out _);
		}

		/// <summary>
		/// Puts the kills of a finished fight, or a completed dungeon, into effect: each group's number moves once, by
		/// everything done to it, and the owner and observers are told once.
		/// </summary>
		public void SettleKills()
		{
			if (!killsHeld)
			{
				return;
			}
			killsHeld = false;
			foreach (FactionGroupStanding standing in groupStandings.Values)
			{
				if (standing.Pending == 0)
				{
					continue;
				}
				// Settled is what the save already counted, so this is no new change to the database.
				int value = standing.Settled;
				standing.Pending = 0;
				MoveGroup(standing, value);
			}
			AnnounceGroups();
		}

		/// <summary>The number kept for a group, made at zero the first time.</summary>
		private FactionGroupStanding GroupStandingFor(FactionKinTemplate group)
		{
			if (!groupStandings.TryGetValue(group.ID, out FactionGroupStanding standing))
			{
				groupStandings.Add(group.ID, standing = new FactionGroupStanding(group));
			}
			return standing;
		}

		/// <summary>Gives a group its new number and notes who has to hear of it; <see cref="AnnounceGroups"/> tells them.</summary>
		private void MoveGroup(FactionGroupStanding standing, int value)
		{
			if (standing.Value == value)
			{
				return;
			}
			int step = standing.Step;
			standing.Value = value;
			movedGroups.Add(standing.Group);
			// Two players are judged by the coarse number alone (FactionSide), as observers hold no other.
			if (standing.Step != step)
			{
				side = null;
				steppedGroups.Add(standing.Group);
			}
		}

		/// <summary>
		/// Tells the owner the new numbers and observers the new coarse ones (the component carries both; a coarse number
		/// that did not move is no write), and raises the local event.
		/// </summary>
		private void AnnounceGroups()
		{
			if (movedGroups.Count == 0)
			{
				return;
			}
			// Before the spawn there is nobody to tell: the opening values carry the numbers as they are then.
			FactionRelations.Snapshot table = FactionRelations.Current();
			foreach (FactionKinTemplate group in movedGroups)
			{
				if (groupStandings.TryGetValue(group.ID, out FactionGroupStanding standing))
				{
					WriteGroup(standing, table);
				}
			}
			movedGroups.Clear();
			steppedGroups.Clear();
			IFactionStandings.OnStandingsShifted?.Invoke(Character);
			if (onFactionChangeTriggers != null && onFactionChangeTriggers.Count > 0)
			{
				// Once for the fight, not once per faction: the trigger is told the standing with the character's own people.
				FactionTemplate own = BaselineFaction;
				Trigger.InvokeAll(onFactionChangeTriggers, new FactionEventData(Character, own, GetStanding(own)));
			}
		}

		/// <summary>Client: installs the numbers a change carries. False when none of them is a group this peer knows.</summary>
		public bool ApplyGroupUpdates(IReadOnlyList<FactionGroupUpdate> updates, bool exact)
		{
			if (updates == null)
			{
				return false;
			}
			bool any = false;
			FactionRelations.Snapshot table = FactionRelations.Current();
			for (int i = 0; i < updates.Count; i++)
			{
				FactionGroupUpdate update = updates[i];
				if (update.Place < table.Groups.Length)
				{
					GroupStandingFor(table.Groups[update.Place]).Value = GroupValueFromWire(update.Value, exact);
					any = true;
				}
			}
			if (any)
			{
				side = null;
			}
			return any;
		}

		/// <summary>A group number from the wire: the owner's exact, an observer's the middle of its step.</summary>
		private static int GroupValueFromWire(int value, bool exact)
		{
			return (exact ? value : value * FactionGroupStanding.StepSize).Clamp(-FactionGroupStanding.Limit, FactionGroupStanding.Limit);
		}

		/// <inheritdoc />
		public void SetGroupStanding(FactionKinTemplate group, int value)
		{
			if (group == null || Character as NPC != null)
			{
				return;
			}
			FactionGroupStanding standing = GroupStandingFor(group);
			value = value.Clamp(-FactionGroupStanding.Limit, FactionGroupStanding.Limit);
			if (standing.Settled == value && standing.Pending == 0)
			{
				return;
			}
			standing.Pending = 0;
			standing.MarkChanged();
			MoveGroup(standing, value);
			AnnounceGroups();
		}

		/// <inheritdoc />
		public FactionGroupStanding RestoreGroupStanding(int groupID, int value)
		{
			if (Character as NPC != null || !FactionRelations.Current().GroupsByID.TryGetValue(groupID, out FactionKinTemplate group))
			{
				return null;
			}
			FactionGroupStanding standing = GroupStandingFor(group);
			standing.Value = value.Clamp(-FactionGroupStanding.Limit, FactionGroupStanding.Limit);
			standing.Pending = 0;
			side = null;
			WriteGroup(standing, FactionRelations.Current());
			return standing;
		}

		/// <summary>
		/// Gets the alliance level between this character and another faction controller.
		/// Checks party, guild, aggression, and faction standings to determine the relationship.
		/// </summary>
		/// <param name="otherFactionController">The other faction controller to evaluate against.</param>
		/// <returns>The <see cref="FactionAllianceLevel"/> between the two characters.</returns>
		public FactionAllianceLevel GetAllianceLevel(IFactionController otherFactionController)
		{
			return ResolveAllianceLevel(otherFactionController, includeAggression: true, out _);
		}

		/// <inheritdoc />
		public FactionAllianceLevel GetStandingAllianceLevel(IFactionController otherFactionController)
		{
			return ResolveAllianceLevel(otherFactionController, includeAggression: false, out _);
		}

		/// <summary>The alliance level; <paramref name="includeAggression"/> false leaves out the toggle's widening.
		/// <paramref name="cause"/> is the rule that decided it, named as it decides so the two never disagree.</summary>
		private FactionAllianceLevel ResolveAllianceLevel(IFactionController otherFactionController, bool includeAggression, out AllianceCause cause)
		{
			cause = AllianceCause.None;
			if (otherFactionController == null)
			{
				return FactionAllianceLevel.Neutral;
			}

			/* Arenas first. Inside an arena the side a character is on is the team the match
			 * seated them on, and nothing else: two guildmates on opposite teams are enemies, two
			 * strangers on one team are allies, and nobody is anybody's enemy until the match is
			 * live. Party, guild and faction are the open world's rules and are consulted only
			 * when no arena has a say. */
			if (ArenaTeamRegistry.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel arenaLevel))
			{
				cause = AllianceCause.Arena;
				return arenaLevel;
			}

			/* Then any relation that decides an alliance outright — a duel makes its two sides enemies while it is
			 * fought, partymates or not — so targeting agrees with who the harm rule lets them hit. */
			if (HarmRule.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel relationLevel))
			{
				cause = AllianceCause.Duel;
				return relationLevel;
			}

			/* A pet answers as its owner (HarmRule.Principal), as it does for who may harm whom.
			 * A pet and its owner share no party or guild of their own, so they used to read as
			 * neutral — or as enemies whenever the owner's aggression was on — and an ally-only
			 * heal cast by a pet bounced off the owner it was meant for. Its owner, and its owner's
			 * other pets, are its own side; the party and guild it belongs to are its owner's. */
			ICharacter side = HarmRule.Principal(Character);
			ICharacter otherSide = HarmRule.Principal(otherFactionController.Character);
			if (side != null && ReferenceEquals(side, otherSide))
			{
				cause = AllianceCause.Companion;
				return FactionAllianceLevel.Ally;
			}

			// Same party?
			if (side != null && otherSide != null &&
				side.TryGet(out IPartyController partyController) &&
				otherSide.TryGet(out IPartyController otherPartyController) &&
				partyController.ID != 0 &&
				partyController.ID == otherPartyController.ID)
			{
				cause = AllianceCause.Party;
				return FactionAllianceLevel.Ally;
			}

			// Same guild?
			if (side != null && otherSide != null &&
				side.TryGet(out IGuildController guildController) &&
				otherSide.TryGet(out IGuildController otherGuildController) &&
				guildController.ID != 0 &&
				guildController.ID == otherGuildController.ID)
			{
				cause = AllianceCause.Guild;
				return FactionAllianceLevel.Ally;
			}

			/* Two NPCs that answer to no player (a pet or a hireling answers as its owner, above). Between them the
			 * aggressive flag means less than it does against a player: see AggressionMakesEnemies. */
			bool npcPair = side is NPC && otherSide is NPC;

			// Is aggression toggled on either?
			/* Wildlife stands outside the factions (WildlifeRules decides who it may harm, and its nameplate its look). The
			 * builder cloned the wildlife prefabs from "an orc", race included, so without this a deer took the Orc Horde's
			 * standing: an Enemy to everyone hostile to orcs, out of reach of a cleanse (Dispel must free
			 * wildlife) and a target for guards. Neutral, widened to Enemy only by aggression against a player's side: an
			 * aggressive monster does not hunt deer (it fights back if one strikes it, through the threat path). */
			if (WildlifeRules.RoleOf(Character) != WildlifeRole.None || WildlifeRules.RoleOf(otherFactionController.Character) != WildlifeRole.None)
			{
				cause = AllianceCause.Wildlife;
				return includeAggression && !npcPair && (IsAggressive || otherFactionController.IsAggressive)
					? FactionAllianceLevel.Enemy
					: FactionAllianceLevel.Neutral;
			}

			/* Faction questions are asked of each side's PRINCIPAL (a pet or hireling answers as its owner, as for harm):
			 * the owner's standings are the side's. */
			IFactionStandings mine = StandingsOf(side) ?? this;
			IFactionStandings theirs = StandingsOf(otherSide) ?? otherFactionController as IFactionStandings;

			/* Two NPCs of one side are allies, aggressive or not (a camp's raiders are aggressive so they attack every
			 * player, and "aggressive" made every one of them an enemy of the others too). One side is one faction: the
			 * allegiance if sworn to one, else the race's own. */
			if (npcPair)
			{
				RaceTemplate otherRace = otherFactionController.RaceTemplate;
				if (AreOneNpcSide(mine?.OwnFaction, theirs?.OwnFaction, RaceTemplate, otherRace))
				{
					cause = AllianceCause.SameFaction;
					return FactionAllianceLevel.Ally;
				}
			}

			if (includeAggression && AggressionMakesEnemies(npcPair, IsAggressive, otherFactionController.IsAggressive))
			{
				cause = AllianceCause.AttacksOnSight;
				return FactionAllianceLevel.Enemy;
			}

			if (mine == null || theirs == null)
			{
				return FactionAllianceLevel.Neutral;
			}
			cause = AllianceCause.Standing;
			return StandingsMakeEnemies(mine, theirs) ? FactionAllianceLevel.Enemy : FactionAllianceLevel.Neutral;
		}

		/// <summary>The standings of a side's principal, or null.</summary>
		private static IFactionStandings StandingsOf(ICharacter principal)
		{
			return principal != null && principal.TryGet(out IFactionController controller) ? controller as IFactionStandings : null;
		}

		/// <summary>
		/// Whether two sides' standings make them enemies (<see cref="StandingBetween"/> below the neutral band), asked only
		/// after every relation that decides outright (arena, duel, party, guild, wildlife, one NPC side, aggression).
		/// </summary>
		public static bool StandingsMakeEnemies(IFactionStandings a, IFactionStandings b)
		{
			return StandingBetween(a, b) < -FactionTemplate.NeutralBand;
		}

		/// <summary>How two sides stand, as one standing; 0 when either is missing or has no faction. Symmetric.</summary>
		/// <remarks>
		/// <list type="bullet">
		/// <item><description>Two NPCs (their standings never change): their factions' relation (<see cref="FactionRelations"/>).</description></item>
		/// <item><description>A player and an NPC: the PLAYER's standing with the NPC's faction, whichever side asks. A player
		/// who has earned a faction's goodwill is left alone by its members even when the player's race is their enemy,
		/// and one who has made it an enemy is attacked whatever their race.</description></item>
		/// <item><description>Two players: the factions each stands with NOW (<see cref="FactionSide"/>), not the race either
		/// began as. A player who has turned on their own people is their enemy and can become their enemies' friend.</description></item>
		/// </list>
		/// </remarks>
		public static int StandingBetween(IFactionStandings a, IFactionStandings b)
		{
			if (a == null || b == null)
			{
				return 0;
			}
			if (a.HasOwnStandings)
			{
				return b.HasOwnStandings ? FactionSide.Relation(a.Side, b.Side) : a.GetStanding(b.OwnFaction);
			}
			return b.HasOwnStandings ? b.GetStanding(a.OwnFaction) : FactionRelations.Score(a.OwnFaction, b.OwnFaction);
		}

		/// <summary>
		/// Whether two NPCs (neither answering to a player) are one side: of one faction (allegiance, else race's own), or,
		/// when neither has a faction (a race the roster has not reached), of one race. One NPC with a faction and one
		/// without are not one side.
		/// </summary>
		public static bool AreOneNpcSide(FactionTemplate faction, FactionTemplate otherFaction, RaceTemplate race, RaceTemplate otherRace)
		{
			if (faction != null || otherFaction != null)
			{
				return faction == otherFaction;
			}
			return race != null && race == otherRace;
		}

		/// <summary>
		/// Whether the aggressive flag alone makes two characters enemies (the faction tables are asked after it).
		/// </summary>
		/// <remarks>
		/// Against a player's side (a player, or their pet or hireling), either side's aggression does: an aggressive monster
		/// attacks every player on sight. Between two NPCs it does only when exactly one is aggressive: a monster still
		/// goes for townsfolk and guards (the town watch's rescue and invader rules rely on that, and so do guards' blows
		/// landing on it), but two aggressive NPCs of different sides (two camps, a camp and a lair) leave each other alone
		/// unless their factions are hostile.
		/// </remarks>
		/// <param name="npcPair">Both characters are NPCs that answer to no player.</param>
		public static bool AggressionMakesEnemies(bool npcPair, bool aggressive, bool otherAggressive)
		{
			return npcPair ? aggressive != otherAggressive : aggressive || otherAggressive;
		}

		/// <inheritdoc />
		public FactionAllianceLevel GetDisplayedAllianceLevel(IFactionController otherFactionController)
		{
			return ResolveDisplayedAllianceLevel(otherFactionController, out _);
		}

		/// <inheritdoc />
		public AllianceReason GetAllianceReason(IFactionController otherFactionController)
		{
			if (otherFactionController == null || ReferenceEquals(otherFactionController, this))
			{
				return default;
			}
			FactionAllianceLevel level = ResolveDisplayedAllianceLevel(otherFactionController, out AllianceCause cause);
			if (cause != AllianceCause.Standing && cause != AllianceCause.AttacksOnSight)
			{
				return new AllianceReason(level, cause);
			}

			SidesOf(otherFactionController, out IFactionStandings mine, out IFactionStandings theirs);
			int standing = StandingBetween(mine, theirs);
			if (theirs != null && theirs.HasOwnStandings)
			{
				FactionSide theirSide = theirs.Side;
				return theirSide.Home == null && theirSide.Members.Count == 0
					? new AllianceReason(level, AllianceCause.None)
					: new AllianceReason(level, cause == AllianceCause.Standing ? AllianceCause.Side : cause, theirSide.Names, standing);
			}
			if (theirs?.OwnFaction == null)
			{
				return new AllianceReason(level, cause == AllianceCause.Standing ? AllianceCause.None : cause);
			}
			return new AllianceReason(level, cause, theirs.FactionName, standing);
		}

		/// <summary>Whose standings decide between this character and another: each side's principal's (a pet answers as its owner).</summary>
		private void SidesOf(IFactionController other, out IFactionStandings mine, out IFactionStandings theirs)
		{
			mine = StandingsOf(HarmRule.Principal(Character)) ?? this;
			theirs = StandingsOf(HarmRule.Principal(other.Character)) ?? other as IFactionStandings;
		}

		/// <summary>The displayed level (see <see cref="GetDisplayedAllianceLevel"/>) and the rule that decided it.</summary>
		private FactionAllianceLevel ResolveDisplayedAllianceLevel(IFactionController otherFactionController, out AllianceCause cause)
		{
			cause = AllianceCause.None;
			if (otherFactionController == null)
			{
				return FactionAllianceLevel.Neutral;
			}
			// Inside an arena the teams decide, whatever anyone's toggle says (as HarmRule).
			if (ArenaTeamRegistry.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel arenaLevel))
			{
				cause = AllianceCause.Arena;
				return arenaLevel;
			}
			// As are a duel's sides while it is fought (see ResolveAllianceLevel).
			if (HarmRule.TryResolveAlliance(Character, otherFactionController.Character, out FactionAllianceLevel relationLevel))
			{
				cause = AllianceCause.Duel;
				return relationLevel;
			}
			// A player whose aggression is on may be struck by anyone outside their party and guild (HarmRule), so
			// everyone but those companions sees them as hostile.
			if (IsAggressive || otherFactionController.IsAggressive ||
				(otherFactionController.AggressionEnabled && !ReferenceEquals(otherFactionController, this) &&
				 !HarmRule.AreCompanions(Character, otherFactionController.Character)))
			{
				cause = IsAggressive || otherFactionController.IsAggressive ? AllianceCause.AttacksOnSight : AllianceCause.AggressionOn;
				return FactionAllianceLevel.Enemy;
			}
			FactionAllianceLevel level = ResolveAllianceLevel(otherFactionController, includeAggression: true, out cause);
			/* Goodwill is shown and changes nothing about who may harm or help whom: the rules know companions, enemies and
			 * everyone else (see ResolveAllianceLevel). */
			if (level == FactionAllianceLevel.Neutral && cause == AllianceCause.Standing)
			{
				SidesOf(otherFactionController, out IFactionStandings mine, out IFactionStandings theirs);
				return GetAllianceLevelForStanding(StandingBetween(mine, theirs));
			}
			return level;
		}

		/// <summary>
		/// Gets the color representing the alliance level between this character and another faction controller.
		/// Green for Ally, Sky Blue for Neutral, Red for Enemy or Aggressive.
		/// </summary>
		/// <param name="otherFactionController">The other faction controller to evaluate against.</param>
		/// <returns>A <see cref="Color"/> representing the alliance level.</returns>
		public Color GetAllianceLevelColor(IFactionController otherFactionController)
		{
			/* Inside an arena a seated character is drawn in their team's colour, whichever side the
			 * viewer is on, so both teams read the same colours on nameplates, target frames and
			 * scoreboards. Whether they may be attacked is still the alliance's question, answered
			 * by GetAllianceLevel; this is only what they look like. */
			if (otherFactionController?.Character != null &&
				ArenaTeamRegistry.TryGetTeamColor(otherFactionController.Character, out Color teamColor))
			{
				return teamColor;
			}

			/* The colours follow the player's colour vision (ColorVision): red against green, the game's
			 * own pair, is exactly the pair red-green colour blindness cannot tell apart. */
			FactionAllianceLevel allianceLevel = GetDisplayedAllianceLevel(otherFactionController);

			switch (allianceLevel)
			{
				case FactionAllianceLevel.Ally:
					return ColorVision.Friendly;
				case FactionAllianceLevel.Neutral:
					return ColorVision.Neutral;
				case FactionAllianceLevel.Enemy:
					return ColorVision.Hostile;
				default: return Color.white;
			}
		}
	}

	/// <summary>
	/// The owner's layer of a character's faction state (<see cref="FactionController"/>): what the owner's spawn payload and
	/// update messages carried and no one else is sent, its exact earned rows, its exact number with each group, and the
	/// server's aggression lock end. The server writes it; only the controlling client receives it.
	/// </summary>
	/// <remarks>
	/// A peer's precise reputation is not a bystander's business, so the exact numbers stay in this layer and everyone else
	/// gets the signs and coarse numbers of <see cref="FactionControllerObserverComponent"/>. The controlling client could
	/// otherwise write a member of a system it controls, so every client write is rejected.
	/// </remarks>
	[Audience(ComponentAudience.ControllerOnly)]
	public partial class FactionControllerOwnerComponent : NetworkComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<int, int>, Dictionary<int, int>>,
		ICollectionWriteValidator<NetworkDictionaryMember<byte, short>, Dictionary<byte, short>>,
		IMemberWriteValidator<uint>
	{
		/// <summary>The earned rows (the standing before the group's number), template ID to row.</summary>
		public readonly NetworkDictionaryMember<int, int> Factions = new();

		/// <summary>The number with each group whose number is not zero, the group's place (<see cref="FactionRelations.Snapshot.GroupPlace"/>) to the number.</summary>
		public readonly NetworkDictionaryMember<byte, short> GroupStandings = new();

		/// <summary>The server's aggression lock end as a server tick, or 0 for none (<see cref="FactionController.AggressionLockRemaining"/>).</summary>
		public readonly NetworkMember<uint> AggressionLockedUntilTick = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, int> networkMember, Dictionary<int, int> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<byte, short> networkMember, Dictionary<byte, short> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<uint> networkMember, uint proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// The observers' layer of a character's faction state (<see cref="FactionController"/>): what the observers' spawn payload
	/// and update messages carried, the sign of each earned row and the coarse number (<see cref="FactionGroupStanding.Step"/>)
	/// of each group. The server writes it; every observer but the owner receives it.
	/// </summary>
	/// <remarks>
	/// The sign is the whole of what a non-owner consumes (see <see cref="FactionController.StandingSign"/>). A write of the
	/// value a member already holds is discarded, so a reputation tick inside one band sends observers nothing.
	/// </remarks>
	[Audience(ComponentAudience.ObserversExceptController)]
	public partial class FactionControllerObserverComponent : FactionControllerOwnerComponent,
		ICollectionWriteValidator<NetworkDictionaryMember<int, byte>, Dictionary<int, byte>>,
		ICollectionWriteValidator<NetworkDictionaryMember<byte, sbyte>, Dictionary<byte, sbyte>>
	{
		/// <summary>The sign of each earned row, template ID to <see cref="FactionController.EncodeStandingSign"/>.</summary>
		public readonly NetworkDictionaryMember<int, byte> FactionSigns = new();

		/// <summary>The coarse number with each group whose coarse number is not zero, the group's place to the number.</summary>
		public readonly NetworkDictionaryMember<byte, sbyte> GroupSteps = new();

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<int, byte> networkMember, Dictionary<int, byte> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateCollectionWrite(NetworkDictionaryMember<byte, sbyte> networkMember, Dictionary<byte, sbyte> proposedValues, Connection writingClientConnection) => MemberWriteAction.Reject;
	}

	/// <summary>
	/// A character's faction state (<see cref="FactionController"/>): what its spawn payload and the aggression message carried
	/// for every reader, the owner included. Who it fights for (<see cref="AllegianceID"/>), whether its standings are all
	/// derived (<see cref="FactionsAreTemplateDerived"/>), whose relations its unearned standings are
	/// (<see cref="BaselineFactionID"/>) and its aggression toggle. The server writes it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Three layers.</b> The owner's exact numbers are in the <c>ControllerOnly</c> base layer
	/// (<see cref="FactionControllerOwnerComponent"/>), everyone else's signs and coarse numbers in the
	/// <c>ObserversExceptController</c> layer (<see cref="FactionControllerObserverComponent"/>), and what every reader gets
	/// is here.
	/// </para>
	/// <para>
	/// <b>An ordinary NPC</b> carries the derived flag and, when a spawner swore it to a non-race faction, the allegiance:
	/// every peer works the rest out from the race, which travels with the NPC.
	/// </para>
	/// <para>The controlling client could otherwise write a member of a system it controls, so every client write is rejected.</para>
	/// </remarks>
	public partial class FactionControllerComponent : FactionControllerObserverComponent, IMemberWriteValidator<int>, IMemberWriteValidator<bool>
	{
		/// <summary>The non-race faction an NPC is sworn to, or 0 for none.</summary>
		public readonly NetworkMember<int> AllegianceID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The aggression toggle (<see cref="FactionController.AggressionEnabled"/>).</summary>
		public readonly NetworkMember<bool> AggressionEnabled = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>True when every standing is derived (<see cref="FactionController.FactionsAreTemplateDerived"/>): nothing else is carried.</summary>
		public readonly NetworkMember<bool> FactionsAreTemplateDerived = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>The faction whose relations are the unearned standings (<see cref="FactionController.BaselineFaction"/>), or 0 for none.</summary>
		public readonly NetworkMember<int> BaselineFactionID = new(options: MemberOptionPresets.ExtrapolationDisabled);

		/// <summary>Raised from <see cref="OnMembersChanged"/>, for the controller.</summary>
		public event Action<ulong, MemberChangeDirection> MembersChanged;

		/// <inheritdoc />
		public override void OnMembersChanged(ulong memberFlags, MemberChangeDirection memberChangeDirection) => MembersChanged?.Invoke(memberFlags, memberChangeDirection);

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<int> networkMember, int proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;

		/// <inheritdoc />
		public MemberWriteAction ValidateMemberWrite(NetworkMember<bool> networkMember, bool proposedValue, Connection writingClientConnection) => MemberWriteAction.Reject;
	}
}